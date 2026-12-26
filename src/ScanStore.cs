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
        // Keep the verified pages packed until a worker visits a directory.
        // Most of the startup thread's work is now a scan over integer IDs.
        internal struct Range {
            internal int Page,Start,Count;
        }
        internal readonly Dictionary<long,Range> Folders=new Dictionary<long,Range>();
        internal readonly HashSet<long> Reset;
        readonly List<byte[]> pages=new List<byte[]>();
        static readonly Encoding Utf8=new UTF8Encoding(false,true);
        static readonly char[] InvalidName=new[]{'\\','/',':','\0'};
        internal Listings(Journal log){Reset=log.Reset;}

        // BinaryWriter strings use a 7-bit length. A component is at most
        // 255 UTF-16 units, so a valid UTF-8 length takes at most two bytes.
        static int NameSize(byte[] page,ref int offset){
            int length=page[offset++];
            if(length>=128)length=length-128+(page[offset++]<<7);
            if(length<=0||length>765||length>page.Length-offset)throw new InvalidDataException();
            return length;
        }
        internal void Index(int count,Journal log,CancellationToken ct,Func<int,byte[]> next){
            int left=count,remaining=0;
            long id=0;
            Range range=new Range();
            bool skip=false;
            while(left>0){
                ct.ThrowIfCancellationRequested();
                var page=next(pages.Count+1);
                if(page.Length==0)throw new InvalidDataException();
                pages.Add(page);
                for(int offset=0;offset<page.Length;){
                    if(--left<0)throw new InvalidDataException();
                    if(remaining==0){
                        id=BitConverter.ToInt64(page,offset);
                        remaining=BitConverter.ToInt32(page,offset+8);
                        offset+=12;
                        if(id==0||remaining<0||remaining>left)throw new InvalidDataException();
                        range=new Range{Page=pages.Count-1,Start=offset,Count=remaining};
                        skip=log.Dirty.Contains(id);
                    }else{
                        remaining--;
                        if(!skip&&log.Changed.Contains(BitConverter.ToInt64(page,offset)))skip=true;
                        offset+=28;
                        int size=NameSize(page,ref offset);
                        offset+=size;
                    }
                    if(remaining==0&&!skip)Folders.Add(id,range);
                }
            }
            if(remaining!=0)throw new InvalidDataException();
        }
        internal bool TryRead(long id,CancellationToken ct,out List<Entry> rows){
            Range range;
            rows=null;
            if(!Folders.TryGetValue(id,out range))return false;
            var page=pages[range.Page];
            var list=new List<Entry>(range.Count);
            int p=range.Start;
            for(int n=0;n<range.Count;n++){
                if((n&1023)==0)ct.ThrowIfCancellationRequested();
                if(p==page.Length){page=pages[++range.Page];p=0;}
                var e=new Entry{FileId=BitConverter.ToInt64(page,p),Attr=(FileAttributes)BitConverter.ToInt32(page,p+8),
                    Stamp=BitConverter.ToInt64(page,p+12),Size=BitConverter.ToInt64(page,p+20)};
                p+=28;
                int bytes=NameSize(page,ref p);
                try{e.Name=Utf8.GetString(page,p,bytes);}catch(DecoderFallbackException){return false;}
                p+=bytes;
                if(e.Name.Length>255||e.Name=="."||e.Name==".."||e.Name.IndexOfAny(InvalidName)>=0||e.Size<0||e.FileId==0)return false;
                list.Add(e);
            }
            rows=list;
            return true;
        }
    }

    internal sealed class ScanStore {
        const int Version=2,PageSize=1024*1024;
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
            internal byte[] Secret;
            internal int Count;
        }
        // DPAPI protects the header and legacy v1 pages. New pages use the
        // per-snapshot AES-GCM key recovered from that header.
        static byte[] Context(Guid id,int page){
            byte[] data=new byte[20];
            Array.Copy(id.ToByteArray(),data,16);
            Array.Copy(BitConverter.GetBytes(page),0,data,16,4);
            return data;
        }
        static void WriteBlock(BinaryWriter output,MemoryStream block,CacheCipher cipher,int page){
            byte[] data=page==0?ProtectedData.Protect(block.ToArray(),Context(Guid.Empty,0),DataProtectionScope.CurrentUser):
                cipher.Seal(block.GetBuffer(),(int)block.Length,page);
            output.Write(data.Length);output.Write(data);
            block.SetLength(0);
        }
        static byte[] ReadBlock(BinaryReader input,Guid id,int page,CacheCipher cipher=null){
            int size=input.ReadInt32();
            if(size<=0||size>PageSize+65536)throw new InvalidDataException();
            byte[] data=input.ReadBytes(size);
            if(data.Length!=size)throw new EndOfStreamException();
            var plain=cipher==null?ProtectedData.Unprotect(data,Context(id,page),DataProtectionScope.CurrentUser):cipher.Open(data,page);
            return plain;
        }
        BinaryReader Open(){
            return new BinaryReader(new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read|FileShare.Delete,65536,FileOptions.SequentialScan));
        }
        static Header ReadHeader(BinaryReader raw){
            using(var b=new BinaryReader(new MemoryStream(ReadBlock(raw,Guid.Empty,0)),Utf8)){
                if(b.ReadString()!=Signature)throw new InvalidDataException();
                int version=b.ReadInt32();
                if(version!=1&&version!=Version)throw new InvalidDataException();
                var h=new Header{Path=b.ReadString(),Serial=b.ReadUInt32(),JournalId=b.ReadInt64(),Next=b.ReadInt64(),
                    Work=b.ReadInt64(),Generation=new Guid(b.ReadBytes(16)),Count=b.ReadInt32()};
                if(h.Path!=NativeFiles.Clean(h.Path)||h.Work<0||h.Count<0||h.Count>16000000)throw new InvalidDataException();
                if(version==Version)h.Secret=b.ReadBytes(32);
                return h;
            }
        }
        internal Header Last(){
            try{using(var raw=Open()){
                var h=ReadHeader(raw);
                if(h.Secret!=null){Array.Clear(h.Secret,0,h.Secret.Length);h.Secret=null;}
                return h;
            }}
            catch(Exception){return null;}
        }
        internal Listings Load(string path,Journal log,CancellationToken ct,out long work){
            work=0;
            if(log==null)return null;
            try{
                using(var raw=Open()){
                    var h=ReadHeader(raw);
                    using(var cipher=h.Secret==null?null:new CacheCipher(h.Secret)){
                        if(h.Path!=path||h.Count==0||!log.Read(path,h.Serial,h.JournalId,h.Next,ct))return null;
                        var result=new Listings(log);
                        result.Index(h.Count,log,ct,page=>ReadBlock(raw,h.Generation,page,cipher));
                        if(raw.BaseStream.Position!=raw.BaseStream.Length)return null;
                        work=h.Work;
                        return result;
                    }
                }
            }catch(OperationCanceledException){throw;}
            catch(Exception){return null;}
        }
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
                    var secret=CacheCipher.NewSecret();
                    writer.Write(secret);
                    using(var cipher=new CacheCipher(secret)){
                        WriteBlock(raw,buffer,null,0);
                        int page=0;
                        if(count>0)foreach(var dir in data.Entries){
                            if(!Eligible(dir))continue;
                            ct.ThrowIfCancellationRequested();
                            writer.Write(dir.FileId);writer.Write(dir.Children.Count);
                            if(buffer.Length>=PageSize)WriteBlock(raw,buffer,cipher,++page);
                            foreach(var e in dir.Children){
                                writer.Write(e.FileId);writer.Write((int)e.Attr);writer.Write(e.Stamp);
                                writer.Write(e.IsDir?0L:e.Size);writer.Write(e.Name);
                                if(buffer.Length>=PageSize){
                                    ct.ThrowIfCancellationRequested();
                                    WriteBlock(raw,buffer,cipher,++page);
                                }
                            }
                        }
                        if(buffer.Length>0)WriteBlock(raw,buffer,cipher,++page);
                    }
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
