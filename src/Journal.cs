using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace DiskLens {
    // Use only an existing NTFS journal. No elevation, service or journal creation.
    internal sealed class Journal {
        const int Query=0x900f4, ReadUnprivileged=0x903ab;
        const int DirectoryInfo=10; // FileIdBothDirectoryInfo
        const uint BackupSemantics=0x02000000,OpenReparsePoint=0x00200000;
        internal long Id,Next,First;
        internal uint Serial;
        internal readonly HashSet<long> Dirty=new HashSet<long>();
        internal readonly HashSet<long> Changed=new HashSet<long>();
        internal readonly HashSet<long> Reset=new HashSet<long>();
        [ThreadStatic] static byte[] scratch;
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFileW(string name,uint access,int share,IntPtr sa,int open,uint flags,IntPtr temp);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool DeviceIoControl(SafeFileHandle handle,int code,byte[] input,int size,[Out]byte[] output,int capacity,out int length,IntPtr ov);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandleEx(SafeFileHandle handle,int type,[Out]byte[] data,int size);
        [DllImport("kernel32.dll",SetLastError=true)]
        static extern bool GetFileInformationByHandle(SafeFileHandle handle,[Out]byte[] data);
        static SafeFileHandle Open(string path,uint access){
            return CreateFileW(NativeFiles.Long(path),access,7,IntPtr.Zero,3,BackupSemantics|OpenReparsePoint,IntPtr.Zero);
        }
        internal static long FolderId(string path){
            using(var h=Open(path,1)){
                byte[] info=new byte[52];
                if(h.IsInvalid||!GetFileInformationByHandle(h,info))return 0;
                return ((long)BitConverter.ToUInt32(info,44)<<32)|BitConverter.ToUInt32(info,48);
            }
        }
        internal static Journal Capture(string path){
            try{
                var drive=new DriveInfo(path.Substring(0,3));
                if(drive.DriveType!=DriveType.Fixed||drive.DriveFormat!="NTFS")return null;
                using(var h=Open(drive.Name,0)){
                    var bytes=new byte[96];int n;
                    if(h.IsInvalid||!GetFileInformationByHandle(h,bytes))return null;
                    uint serial=BitConverter.ToUInt32(bytes,28);
                    if(!DeviceIoControl(h,Query,null,0,bytes,bytes.Length,out n,IntPtr.Zero)||n<56)return null;
                    return new Journal{Serial=serial,Id=BitConverter.ToInt64(bytes,0),Next=BitConverter.ToInt64(bytes,16),
                       First=Math.Max(BitConverter.ToInt64(bytes,8),BitConverter.ToInt64(bytes,24))};
                }
            }catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
        }
        // A saved cursor is the position BEFORE the earlier walk. Overlap is
        // intentional so writes racing that walk get replayed on reopening.
        internal bool Read(string path,uint serial,long id,long cursor,CancellationToken ct){
            if(serial!=Serial||id!=Id||cursor<First||cursor<=0||cursor>Next||Next-cursor>128L*1024*1024)return false;
            using(var h=Open(path.Substring(0,3),0)){
                if(h.IsInvalid)return false;
                byte[] input=new byte[48],buffer=new byte[131072];
                Array.Copy(BitConverter.GetBytes(UInt32.MaxValue),0,input,8,4);
                Array.Copy(BitConverter.GetBytes(Id),0,input,32,8);
                input[40]=input[42]=2; // Request USN_RECORD_V2 with 64-bit file IDs.
                while(cursor<Next){
                    ct.ThrowIfCancellationRequested();
                    Array.Copy(BitConverter.GetBytes(cursor),input,8);
                    int n;
                    if(!DeviceIoControl(h,ReadUnprivileged,input,input.Length,buffer,buffer.Length,out n,IntPtr.Zero)||n<8)return false;
                    long following=BitConverter.ToInt64(buffer,0);
                    if(following<=cursor)return false;
                    for(int pos=8;pos<n;){
                        if(n-pos<60)return false;
                        int length=BitConverter.ToInt32(buffer,pos);
                        if(length<60||length>n-pos||BitConverter.ToUInt16(buffer,pos+4)!=2)return false;
                        long file=BitConverter.ToInt64(buffer,pos+8),parent=BitConverter.ToInt64(buffer,pos+16);
                        uint reason=BitConverter.ToUInt32(buffer,pos+40);
                        if(file==0||parent==0)return false;
                        // Never need a name from the volume journal. Re-list the
                        // parent and every cached directory with this hard link.
                        Changed.Add(file);Dirty.Add(parent);
                        if((BitConverter.ToUInt32(buffer,pos+52)&16)!=0){
                            Dirty.Add(file);
                            // Security, rename, reparse and replacement changes
                            // can invalidate descendants as well.
                            if((reason&0x00103b00)!=0)Reset.Add(file);
                        }
                        if(Changed.Count>500000)return false;
                        pos+=length;
                    }
                    cursor=following;
                }
                return true;
            }
        }

        // FILE_ID_BOTH_DIR_INFO gives the file ID and all needed metadata in
        // one batched directory query. The scanner keeps its portable fallback.
        internal static bool List(string path,Entry directory,CancellationToken ct){
            var rows=directory.Children;
            using(var h=Open(path,1)){
                if(h.IsInvalid)return false;
                var buf=scratch??(scratch=new byte[65536]);
                while(GetFileInformationByHandleEx(h,DirectoryInfo,buf,buf.Length)){
                    ct.ThrowIfCancellationRequested();
                    for(int p=0;;){
                        if(p>buf.Length-104)return false;
                        int next=BitConverter.ToInt32(buf,p),bytes=BitConverter.ToInt32(buf,p+60);
                        if(bytes<=0||bytes>510||(bytes&1)!=0||bytes>buf.Length-p-104)return false;
                        string name=Encoding.Unicode.GetString(buf,p+104,bytes);
                        if(name.IndexOf('\uFFFD')>=0)return false;
                        // The parent entry's timestamp can lag a just-created
                        // child. Use the directory's own stamp for revalidation.
                        if(name=="."&&directory.Parent!=null)
                            directory.Stamp=BitConverter.ToInt64(buf,p+24);
                        else if(name!="."&&name!="..")rows.Add(new Entry{Name=name,FileId=BitConverter.ToInt64(buf,p+96),
                            Attr=(FileAttributes)BitConverter.ToInt32(buf,p+56),Stamp=BitConverter.ToInt64(buf,p+24),
                            Size=BitConverter.ToInt64(buf,p+40)});
                        if(next==0)break;
                        if(next<104+bytes||next>buf.Length-p)return false;
                        p+=next;
                    }
                }
                return Marshal.GetLastWin32Error()==18;
            }
        }
    }
}
