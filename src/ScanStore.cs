using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
using System.Collections.Generic;

namespace DiskLens {
    // Stored listings are metadata only. Captions, protections and the staging
    // list are never deserialized. Only fully enumerated directories qualify.
    internal sealed class Listings {
        internal readonly Dictionary<long,List<Entry>> Folders=new Dictionary<long,List<Entry>>();
        internal readonly HashSet<long> Reset;
        internal Listings(Journal log){Reset=log.Reset;}
    }

    internal sealed class ScanStore {
        const int Version=1,PageSize=1024*1024;
        const string Signature="DiskLens.Listings";
        readonly string file;
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        internal ScanStore(string directory){file=Path.Combine(directory,"LastScan.bin");}
        internal static ScanStore Local(){
            return new ScanStore(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"DiskLens\Cache"));
        }
        internal sealed class Header {
            internal string Path;
            internal uint Serial;
            internal long JournalId,Next,Work;
            internal Guid Generation;
            internal int Count;
        }
        // DPAPI authenticates each page for this Windows user. Bind it to the
        // snapshot and position to reject mixed or reordered pages.
        static byte[] Context(Guid id,int page){
            byte[] data=new byte[20];
            Array.Copy(id.ToByteArray(),data,16);
            Array.Copy(BitConverter.GetBytes(page),0,data,16,4);
            return data;
        }
        static void WriteBlock(BinaryWriter output,MemoryStream block,Guid id,int page){
            byte[] data=ProtectedData.Protect(block.ToArray(),Context(id,page),DataProtectionScope.CurrentUser);
            output.Write(data.Length);output.Write(data);
            block.SetLength(0);
        }
        static BinaryReader ReadBlock(BinaryReader input,Guid id,int page){
            int size=input.ReadInt32();
            if(size<=0||size>PageSize+65536)throw new InvalidDataException();
            byte[] data=input.ReadBytes(size);
            if(data.Length!=size)throw new EndOfStreamException();
            return new BinaryReader(new MemoryStream(ProtectedData.Unprotect(data,Context(id,page),DataProtectionScope.CurrentUser)),Utf8);
        }
        BinaryReader Open(){
            return new BinaryReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,65536,FileOptions.SequentialScan));
        }
        static Header ReadHeader(BinaryReader raw){
            using(var b=ReadBlock(raw,Guid.Empty,0)){
                if(b.ReadString()!=Signature||b.ReadInt32()!=Version)throw new InvalidDataException();
                var h=new Header{Path=b.ReadString(),Serial=b.ReadUInt32(),JournalId=b.ReadInt64(),Next=b.ReadInt64(),
                    Work=b.ReadInt64(),Generation=new Guid(b.ReadBytes(16)),Count=b.ReadInt32()};
                if(h.Path!=NativeFiles.Clean(h.Path)||h.Work<0||h.Count<0||h.Count>16000000)throw new InvalidDataException();
                return h;
            }
        }
        internal Header Last(){
            try{using(var raw=Open())return ReadHeader(raw);}
            catch(Exception){return null;}
        }
        internal Listings Load(string path,Journal log,CancellationToken ct,out long work){
            work=0;
            if(log==null)return null;
            try{
                using(var raw=Open()){
                    var h=ReadHeader(raw);
                    if(h.Path!=path||h.Count==0||!log.Read(path,h.Serial,h.JournalId,h.Next,ct))return null;
                    var result=new Listings(log);
                    int page=0,left=h.Count,remaining=0;
                    long id=0;
                    List<Entry> rows=null;
                    while(left>0){
                        ct.ThrowIfCancellationRequested();
                        using(var block=ReadBlock(raw,h.Generation,++page)){
                            var stream=block.BaseStream;
                            while(stream.Position<stream.Length){
                                if(remaining==0){
                                    if(--left<0)throw new InvalidDataException();
                                    id=block.ReadInt64();remaining=block.ReadInt32();
                                    if(id==0||remaining<0||remaining>left)throw new InvalidDataException();
                                    rows=log.Dirty.Contains(id)?null:new List<Entry>(Math.Min(remaining,8192));
                                }else{
                                    left--;remaining--;
                                    var e=new Entry{FileId=block.ReadInt64(),Attr=(FileAttributes)block.ReadInt32(),
                                        Stamp=block.ReadInt64(),Size=block.ReadInt64(),Name=block.ReadString()};
                                    if(e.Name.Length==0||e.Name.Length>255||e.Name=="."||e.Name==".."||e.Name.IndexOfAny(InvalidName)>=0||e.Size<0)
                                        throw new InvalidDataException();
                                    if(log.Changed.Contains(e.FileId))rows=null;
                                    if(rows!=null)rows.Add(e);
                                }
                                if(remaining==0&&rows!=null)result.Folders.Add(id,rows);
                            }
                        }
                    }
                    if(remaining!=0||raw.BaseStream.Position!=raw.BaseStream.Length)return null;
                    work=h.Work;return result;
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception){return null;}
        }
        static readonly char[] InvalidName=new[]{'\\','/',':','\0'};
        static bool Eligible(Entry dir){
            return dir.IsDir&&dir.FileId!=0&&!dir.Incomplete&&!dir.Unidentified;
        }
        internal bool Save(DiskIndex data,Journal log,CancellationToken ct){
            string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                int count=0;
                if(log!=null)foreach(var dir in data.Entries)if(Eligible(dir))count=checked(count+1+dir.Children.Count);
                Guid generation=Guid.NewGuid();
                using(var raw=new BinaryWriter(new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536)))
                using(var buffer=new MemoryStream(PageSize+4096))
                using(var writer=new BinaryWriter(buffer,Utf8)){
                    writer.Write(Signature);writer.Write(Version);writer.Write(data.Root.Name);
                    writer.Write(log==null?0u:log.Serial);writer.Write(log==null?0L:log.Id);writer.Write(log==null?0L:log.Next);
                    writer.Write(data.ScanWork);writer.Write(generation.ToByteArray());writer.Write(count);
                    WriteBlock(raw,buffer,Guid.Empty,0);
                    int page=0;
                    if(count>0)foreach(var dir in data.Entries){
                        if(!Eligible(dir))continue;
                        ct.ThrowIfCancellationRequested();
                        writer.Write(dir.FileId);writer.Write(dir.Children.Count);
                        if(buffer.Length>=PageSize)WriteBlock(raw,buffer,generation,++page);
                        foreach(var e in dir.Children){
                            writer.Write(e.FileId);writer.Write((int)e.Attr);writer.Write(e.Stamp);
                            writer.Write(e.IsDir?0L:e.Size);writer.Write(e.Name);
                            if(buffer.Length>=PageSize){
                                ct.ThrowIfCancellationRequested();
                                WriteBlock(raw,buffer,generation,++page);
                            }
                        }
                    }
                    if(buffer.Length>0)WriteBlock(raw,buffer,generation,++page);
                }
                ct.ThrowIfCancellationRequested();
                if(File.Exists(file))File.Replace(tmp,file,null);
                else File.Move(tmp,file);
                return true;
            }catch(OperationCanceledException){throw;}
            catch(Exception){return false;}
            finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch(IOException){}catch(UnauthorizedAccessException){}}
        }
    }
}
