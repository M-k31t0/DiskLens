using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;

namespace DiskLens {
    // A watcher covers just the current root, from before the full scan
    // through the last refresh. Only ScanStore persists listings between runs.
    internal sealed class Changes {
        internal readonly HashSet<string> Dirty=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal readonly HashSet<string> Replaced=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal void Mark(string path,bool replace){
            if(replace)Replaced.Add(path);
            for(string p=path;!String.IsNullOrEmpty(p)&&Dirty.Add(p);p=Path.GetDirectoryName(p)){}
        }
    }
    internal sealed class ChangeLog : IDisposable {
        readonly object gate=new object();
        readonly Stopwatch age=Stopwatch.StartNew();
        readonly FileSystemWatcher watcher;
        Changes updates=new Changes();
        bool lost;
        internal const int Limit=16384;
        internal const int SettleMilliseconds=16;
        internal bool Usable {
            get {lock(gate)return !lost&&age.Elapsed.TotalMinutes<30;}
        }
        private ChangeLog(string path){
            watcher=new FileSystemWatcher(path);
            try{
                watcher.IncludeSubdirectories=true;
                watcher.InternalBufferSize=65536;
                watcher.NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.Size|
                    NotifyFilters.LastWrite|NotifyFilters.Attributes|NotifyFilters.CreationTime|NotifyFilters.Security;
                watcher.Error+=(s,e)=>{lock(gate)lost=true;};
                watcher.Created+=Changed;
                watcher.Changed+=Changed;
                watcher.Deleted+=Changed;
                watcher.Renamed+=(s,e)=>{
                    try{Record(e.OldFullPath,true);Record(e.FullPath,true);}
                    catch(Exception){lock(gate)lost=true;}
                };
                watcher.EnableRaisingEvents=true;
            }catch{watcher.Dispose();throw;}
        }
        private void Changed(object s,FileSystemEventArgs e){
            try{Record(e.FullPath,e.ChangeType!=WatcherChangeTypes.Changed);}
            catch(Exception){lock(gate)lost=true;}
        }
        void Record(string path,bool replaced){
            lock(gate){
                if(lost)return;
                // Short aliases can refer to a different long path. Fall back
                // rather than wrongly treating the long path as clean.
                if(path.IndexOf('~')>=0){
                    for(int i=0;i<path.Length-1;i++)
                        if(path[i]=='~'&&char.IsDigit(path[i+1])){lost=true;return;}
                }
                updates.Mark(path,replaced);
                if(updates.Dirty.Count>Limit)lost=true;
            }
        }
        internal static ChangeLog TryStart(string path){
            try{
                if(new DriveInfo(path.Substring(0,3)).DriveType!=DriveType.Fixed)return null;
                return new ChangeLog(path);
            }catch(Exception){return null;}
        }
        internal Changes Take(){
            lock(gate){
                if(lost||age.Elapsed.TotalMinutes>=30)return null;
                var result=updates;
                updates=new Changes();
                return result;
            }
        }
        public void Dispose(){
            lock(gate)lost=true;
            watcher.Dispose();
        }
    }
}
