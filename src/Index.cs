using System;
using System.Text;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace DiskLens {
    internal sealed class Entry {
        public int Id, Count;
        public long Size, Stamp, FileId;
        public string Name;
        public Entry Parent;
        public List<Entry> Children;
        public FileAttributes Attr;
        public Area Area;
        public Format Format;
        public bool Block, Incomplete, GuardedChild, Unidentified, FreshOnly;
        public Suggestion Reason;
        public bool CanBatch { get { return Reason==Suggestion.Temporary&&CanStage; } }
        public byte SecondFormat,SecondShare;
        public int Share;
        public bool IsDir { get { return Children != null; } }
        public bool CanStage { get { return Parent != null && !Block && !Incomplete && !GuardedChild; } }
        public string Kind { get { return Block || GuardedChild || Incomplete ? "protect" : CanBatch ? "safe" : "review"; } }
        public string Full { get { return Parent == null ? Name : Path.Combine(Parent.Full, Name); } }
        internal Entry CopyFor(Entry parent){
            var copy=new Entry{Name=Name,FileId=FileId,Attr=Attr,Stamp=Stamp,Parent=parent,
                Area=Area,Format=Format,Share=Share,SecondFormat=SecondFormat,SecondShare=SecondShare,Count=Count,Size=Size,Block=Block,
                GuardedChild=GuardedChild,Unidentified=Unidentified};
            if(IsDir)copy.Children=new List<Entry>(Children.Count);
            return copy;
        }
        public bool Contains(Entry other) {
            for (var x=other;x!=null;x=x.Parent) if (x==this) return true;
            return false;
        }
        public static int Compare(Entry x, Entry y) {
            int bySize=y.Size.CompareTo(x.Size);
            return bySize!=0 ? bySize : StringComparer.OrdinalIgnoreCase.Compare(x.Name,y.Name);
        }
    }

    internal static class NativeFiles {
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        internal struct Data {
            internal FileAttributes attrs;
            internal uint createLow,createHigh,accessLow,accessHigh,writeLow,writeHigh,hi,lo,res0,res1;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=260)] internal string name;
            [MarshalAs(UnmanagedType.ByValTStr,SizeConst=14)] internal string shortName;
            internal long Length {get{return ((long)hi<<32)|lo;}}
            internal long Stamp {get{return ((long)writeHigh<<32)|writeLow;}}
        }
        internal sealed class Search : SafeHandleZeroOrMinusOneIsInvalid {
            private Search():base(true){}
            protected override bool ReleaseHandle(){return FindClose(handle);}
        }
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        internal static extern Search FindFirstFileExW(string mask,int info,out Data d,int op,IntPtr filter,int flags);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        internal static extern bool FindNextFileW(Search h,out Data d);
        [DllImport("kernel32.dll")]
        static extern bool FindClose(IntPtr h);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern uint GetFileAttributesW(string path);
        internal static string Long(string path){return @"\\?\"+path;}
        const FileAttributes Skip = FileAttributes.ReparsePoint | FileAttributes.Offline | (FileAttributes)0x400000 | (FileAttributes)0x40000;
        internal static bool Excluded(FileAttributes a){return (a&Skip)!=0;}
        internal static string Clean(string value) {
            string p=Path.GetFullPath(value);
            if(p.Length<3 || p[1]!=':' || p[2]!='\\' || !char.IsLetter(p[0])) throw new IOException("ローカルドライブを選んでください。");
            return p.Length==3?p:p.TrimEnd('\\');
        }
        internal static bool Local(string path) {
            var kind=new DriveInfo(path.Substring(0,3)).DriveType;
            return kind==DriveType.Fixed || kind==DriveType.Removable;
        }
        internal static bool AccessibleChain(string path) {
            for(string p=path;!String.IsNullOrEmpty(p);p=Path.GetDirectoryName(p)){
                if(!Accessible(p))return false;
            }
            return true;
        }
        internal static bool Accessible(string path){
            uint a=GetFileAttributesW(Long(path));
            return a!=UInt32.MaxValue&&!Excluded((FileAttributes)a);
        }
        static readonly char[] DirectionMarks={'\u202E','\u202D','\u202A','\u202B','\u2066','\u2067','\u2068','\u2069'};
        internal static bool OddName(string name){
            return name.EndsWith(" ",StringComparison.Ordinal)||name.EndsWith(".",StringComparison.Ordinal)||name.IndexOfAny(DirectionMarks)>=0;
        }
    }

    internal sealed class DiskIndex {
        public readonly List<Entry> Entries;
        public readonly List<Entry> Candidates;
        private long nextCandidate=Int64.MaxValue;
        private DiskIndex(){
            Entries=new List<Entry>(8192);
            Candidates=new List<Entry>();
        }
        // A published tree is read-only. A new token and Presentation keep
        // navigation and staging independent even when no entries changed.
        private DiskIndex(DiskIndex snapshot){
            Entries=snapshot.Entries;Candidates=snapshot.Candidates;
            Root=snapshot.Root;Bytes=snapshot.Bytes;
            nextCandidate=snapshot.nextCandidate;
            estimate=snapshot.estimate;
            ReusedFolders=Entries.Count-Root.Count;
        }
        public int Skipped;
        public long Bytes;
        public Entry Root;
        public readonly long Cutoff=DateTime.UtcNow.AddDays(-30).ToFileTimeUtc();
        public readonly string Token=Guid.NewGuid().ToString("N");
        private CancellationToken cancel;
        private Action<int,long,int,long?> progress;
        private readonly Stopwatch clock=Stopwatch.StartNew();
        private readonly object gate=new object();
        private long last;
        private int items,slots;
        private ScanEstimate estimate;
        private bool fixedDisk;
        private Changes changes;
        private Listings listings;
        private bool nativeIds;
        public int ReusedFolders {get;private set;}
        public long ScanWork { get {return estimate.Work(Entries.Count-1);} }

        public Entry Get(int id){
            if(id<0||id>=Entries.Count)throw new InvalidOperationException("項目を再選択してください。");
            return Entries[id];
        }

        public static DiskIndex Build(string value,CancellationToken ct,Action<int,long,int,long?> notify,
                                     long previousWork=0,DiskIndex old=null,Changes updates=null,int workers=0,Listings cache=null){
            string path=NativeFiles.Clean(value);
            if(!NativeFiles.Local(path)||!NativeFiles.AccessibleChain(path)||!Directory.Exists(path))
                throw new IOException("この場所を開けません。リンクやオンライン専用の場所を避け、ローカルフォルダーを選んでください。");
            var drive=new DriveInfo(path.Substring(0,3));
            long occupied=path.Length==3?drive.TotalSize-drive.TotalFreeSpace:0;
            bool local=drive.DriveType==DriveType.Fixed;
            if(workers<=0)workers=local?Math.Min(4,Math.Max(1,Environment.ProcessorCount/2)):1;
            var index=new DiskIndex{cancel=ct,progress=notify,estimate=new ScanEstimate(previousWork,occupied),fixedDisk=local,slots=workers-1};
            var root=new Entry{Name=path,Children=new List<Entry>(),Area=Captions.ResolveRoot(path),Block=true,Attr=File.GetAttributes(path)};
            index.Root=root;
            index.nativeIds=local&&drive.DriveFormat=="NTFS";
            if(index.nativeIds)root.FileId=Journal.FolderId(path);
            index.listings=cache;
            if(local&&updates!=null&&old!=null&&old.Root.Name==path&&old.Root.Area==root.Area&&
               old.Root.Attr==root.Attr&&root.FileId==old.Root.FileId){
                index.changes=updates;
                if(root.FileId!=0&&updates.Dirty.Count==0&&updates.Replaced.Count==0&&!old.Root.Incomplete&&
                   old.Skipped==0&&index.Cutoff>=old.Cutoff&&index.Cutoff<=old.nextCandidate){
                    ct.ThrowIfCancellationRequested();
                    return new DiskIndex(old);
                }
            }
            index.Walk(root,path,0,index.changes==null?null:old.Root);
            if(root.Incomplete&&root.Children.Count==0&&index.Skipped>0)
                throw new IOException("読み取れる項目がありません。別のフォルダーを選んでください。");
            // Assign stable IDs after all workers have finished. No writer ever
            // mutates the previous index, even when a refresh is cancelled.
            index.Entries.Capacity=Math.Max(index.items+1,8192);
            index.Entries.Add(root);
            for(int i=0;i<index.Entries.Count;i++){
                if((i&2047)==0)ct.ThrowIfCancellationRequested();
                Entry dir=index.Entries[i];
                if(dir.IsDir)index.Entries.AddRange(dir.Children);
                dir.Id=i;
                // Apply the same age rules to live, cached and copied listings.
                if(dir.Area!=Area.Temp&&dir.Area!=Area.Downloads)continue;
                var reason=Captions.Suggest(dir);
                if(reason==Suggestion.None)continue;
                if(dir.Stamp<index.Cutoff){
                    dir.Reason=reason;
                    index.Candidates.Add(dir);
                }else if(dir.Stamp<index.nextCandidate)index.nextCandidate=dir.Stamp;
            }
            index.Candidates.Sort(Entry.Compare);
            ct.ThrowIfCancellationRequested();
            index.progress=null;index.changes=null;index.listings=null;
            return index;
        }

        private sealed class Totals {
            internal readonly long[] Sizes=new long[(int)Format.End];
            internal long Work=ScanEstimate.FolderWeight;
            internal void Merge(Totals child){
                Work+=child.Work;
                for(int i=0;i<Sizes.Length;i++)Sizes[i]+=child.Sizes[i];
            }
        }

        private void AddWork(int count,long bytes,int reused){
            lock(gate){
                items+=count;
                Bytes+=bytes;
                if(reused>0){
                    ReusedFolders+=reused;
                    estimate.Reuse(reused-1); // Begin already counted the first folder.
                }
                long ms=clock.ElapsedMilliseconds;
                if(progress==null||ms-last<220)return;
                last=ms;
                progress(items,Bytes,Skipped,estimate.Seconds(ms/1000.0,items,Bytes));
            }
        }
        private void Skip(Entry dir){Interlocked.Increment(ref Skipped);dir.Incomplete=true;}

        private Totals Walk(Entry dir,string path,int depth,Entry old){
            cancel.ThrowIfCancellationRequested();
            lock(gate)estimate.Begin(depth);
            var totals=new Totals();
            if(old!=null&&!old.Incomplete&&!changes.Dirty.Contains(path)&&depth>0){
                int copied=0;
                CopyBranch(old,dir,totals,ref copied);
                AddWork(dir.Count+copied-1,dir.Size,copied);
            }else{
                bool reused;
                int directoryCount=ReadListing(dir,path,depth,totals,out reused);
                if(directoryCount>0){
                    lock(gate)estimate.Discover(depth+1,directoryCount);
                    ScanChildren(dir,path,depth,old,totals,directoryCount);
                }
                if(dir.Size>0){
                    int top=0,second=0;
                    for(int i=1;i<totals.Sizes.Length;i++){
                        if(totals.Sizes[i]>totals.Sizes[top]){second=top;top=i;}
                        else if(second==top||totals.Sizes[i]>totals.Sizes[second])second=i;
                    }
                    dir.Share=(int)Math.Round(totals.Sizes[top]*100.0/dir.Size);
                    dir.Format=(Format)top;
                    dir.SecondFormat=(byte)second;
                    dir.SecondShare=(byte)Math.Round(totals.Sizes[second]*100.0/dir.Size);
                }
                // The cache preserves sort order. Only child directories can
                // have new totals without invalidating this listing.
                if(dir.Children.Count>1&&(!reused||directoryCount>0))dir.Children.Sort(Entry.Compare);
            }
            lock(gate)estimate.End(depth,totals.Work);
            return totals;
        }

        private void CopyBranch(Entry old,Entry dir,Totals totals,ref int copied){
            cancel.ThrowIfCancellationRequested();
            copied++;
            totals.Work+=old.Children.Count+(copied>1?ScanEstimate.FolderWeight:0);
            dir.Size=old.Size;dir.Count=old.Count;dir.Format=old.Format;dir.Share=old.Share;
            dir.SecondFormat=old.SecondFormat;dir.SecondShare=old.SecondShare;
            dir.GuardedChild=old.GuardedChild;dir.Unidentified=old.Unidentified;
            dir.Children.Capacity=old.Children.Count;
            foreach(var original in old.Children){
                cancel.ThrowIfCancellationRequested();
                var child=original.CopyFor(dir);
                dir.Children.Add(child);
                if(child.IsDir)CopyBranch(original,child,totals,ref copied);
                else{
                    totals.Sizes[(int)child.Format]+=child.Size;
                }
            }
        }

        private bool ReserveWorker(){
            int n=Volatile.Read(ref slots);
            return n>0 && Interlocked.CompareExchange(ref slots,n-1,n)==n;
        }
        private void ScanChildren(Entry dir,string path,int depth,Entry old,Totals totals,int left){
            Dictionary<string,Entry> previous=null;
            if(old!=null){
                previous=new Dictionary<string,Entry>(StringComparer.Ordinal);
                foreach(var existing in old.Children)if(existing.IsDir)previous[existing.Name]=existing;
            }
            List<Task<Totals>> running=null;
            try{
                foreach(var folder in dir.Children){
                    if(!folder.IsDir)continue;
                    cancel.ThrowIfCancellationRequested();
                    string full=path.Length==3?path+folder.Name:path+"\\"+folder.Name;
                    Entry prior=null;
                    if(previous!=null&&previous.TryGetValue(folder.Name,out prior)){
                        if(prior.FileId!=folder.FileId||prior.Area!=folder.Area||prior.Attr!=folder.Attr||changes.Replaced.Contains(full))prior=null;
                        else if(prior.Stamp!=folder.Stamp&&!changes.Dirty.Contains(full))prior=null;
                    }
                    // Keep one branch on this thread. A shared slot budget caps
                    // parallelism across all depths, even for very wide trees.
                    if(--left>0&&ReserveWorker()){
                        if(running==null)running=new List<Task<Totals>>();
                        running.Add(Task.Run(()=>{
                            try{return Walk(folder,full,depth+1,prior);}
                            finally{Interlocked.Increment(ref slots);}
                        }));
                        if(running.Count>=64)Join(running,totals);
                    }else totals.Merge(Walk(folder,full,depth+1,prior));
                }
            }finally{if(running!=null&&running.Count>0)Join(running,totals);}
            foreach(var child in dir.Children){
                if(!child.IsDir)continue;
                dir.Count+=child.Count;dir.Size+=child.Size;
                dir.Incomplete|=child.Incomplete;
                dir.GuardedChild|=child.GuardedChild||child.Block;
            }
        }
        private static void Join(List<Task<Totals>> tasks,Totals totals){
            var all=Task.WhenAll(tasks);
            tasks.Clear();
            foreach(var result in all.GetAwaiter().GetResult())totals.Merge(result);
        }

        private void FindListing(Entry dir,string path){
            var entries=dir.Children;
            if(nativeIds&&Journal.List(path,dir,cancel))return;
            entries.Clear();
            dir.Unidentified=true;
            NativeFiles.Data d;
            using(var search=NativeFiles.FindFirstFileExW(NativeFiles.Long(Path.Combine(path,"*")),1,out d,0,IntPtr.Zero,0)){
                if(search.IsInvalid){
                    if(Marshal.GetLastWin32Error()!=2)Skip(dir);
                    return;
                }
                do{
                    if(d.name=="."||d.name=="..")continue;
                    cancel.ThrowIfCancellationRequested();
                    entries.Add(new Entry{Name=d.name,Attr=d.attrs,Stamp=d.Stamp,Size=d.Length});
                }while(NativeFiles.FindNextFileW(search,out d));
                if(Marshal.GetLastWin32Error()!=18)Skip(dir);
            }
        }
        private int ReadListing(Entry dir,string path,int depth,Totals totals,out bool reused){
            reused=false;
            if(depth>ScanEstimate.MaxDepth||path.Length>32000){Skip(dir);return 0;}
            List<Entry> rows;
            if(listings!=null&&listings.Reset.Contains(dir.FileId))dir.FreshOnly=true;
            if(listings!=null&&!dir.FreshOnly&&listings.TryRead(dir.FileId,cancel,out rows)){
                dir.Children=rows;
                reused=true;
                lock(gate)ReusedFolders++;
            }else{
                if(!NativeFiles.Accessible(path)){Skip(dir);return 0;}
                FindListing(dir,path);
            }
            // Reapply current path, protection and age rules even on a cache hit.
            int folders=0,batch=0,kept=0;
            long bytes=0;
            for(int i=0;i<dir.Children.Count;i++){
                cancel.ThrowIfCancellationRequested();
                var child=dir.Children[i];
                if(NativeFiles.Excluded(child.Attr)||NativeFiles.OddName(child.Name)){Skip(dir);continue;}
                if(child.FileId==0)dir.Unidentified=true;
                child.Parent=dir;child.Area=dir.Area;
                if(kept!=i)dir.Children[kept]=child;
                kept++;
                if((child.Attr&FileAttributes.Directory)!=0){
                    child.Children=new List<Entry>();child.Size=0;
                    child.FreshOnly=dir.FreshOnly;
                    string full=path.Length==3?path+child.Name:path+"\\"+child.Name;
                    child.Area=Captions.Resolve(full,child.Name,dir.Area);
                    child.Block=full.Length>247||Captions.Locked(child,full)||!fixedDisk;
                    folders++;
                }else{
                    child.Count=1;child.Format=Captions.TypeOf(child.Name);
                    child.Block=path.Length+(path.Length==3?0:1)+child.Name.Length>247||Captions.Locked(child,null)||!fixedDisk;
                    totals.Sizes[(int)child.Format]+=child.Size;
                    dir.Size+=child.Size;dir.Count++;dir.GuardedChild|=child.Block;
                    bytes+=child.Size;
                }
                if(++batch>=512){AddWork(batch,bytes,0);batch=0;bytes=0;}
            }
            if(kept<dir.Children.Count)dir.Children.RemoveRange(kept,dir.Children.Count-kept);
            AddWork(batch,bytes,0);
            totals.Work+=dir.Children.Count;
            return folders;
        }
        // Never recycle an item if a file has changed, appeared or disappeared since the scan.
        public static bool Unchanged(Entry item,CancellationToken ct){
            if(!item.CanStage)return false;
            var path=item.Full;
            if(path.Length>247 || !NativeFiles.AccessibleChain(path) || new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return false;
            return Same(item,path,ct);
        }
        private static bool Same(Entry item,string path,CancellationToken ct){
            ct.ThrowIfCancellationRequested();
            if(!item.CanStage||path.Length>247||!NativeFiles.AccessibleChain(path))return false;
            NativeFiles.Data d;
            using(var h=NativeFiles.FindFirstFileExW(NativeFiles.Long(path),1,out d,0,IntPtr.Zero,0)){
                if(h.IsInvalid||d.name!=item.Name||d.attrs!=item.Attr||d.Stamp!=item.Stamp)return false;
                if(!item.IsDir)return d.Length==item.Size;
            }
            int count=0;
            using(var h=NativeFiles.FindFirstFileExW(NativeFiles.Long(Path.Combine(path,"*")),1,out d,0,IntPtr.Zero,0)){
                if(h.IsInvalid)return Marshal.GetLastWin32Error()==2&&item.Children.Count==0;
                do{if(d.name!="."&&d.name!="..")count++;}while(NativeFiles.FindNextFileW(h,out d));
                if(Marshal.GetLastWin32Error()!=18||count!=item.Children.Count)return false;
            }
            foreach(var child in item.Children)if(!Same(child,Path.Combine(path,child.Name),ct))return false;
            return true;
        }
    }
}
