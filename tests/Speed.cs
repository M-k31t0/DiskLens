using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
namespace DiskLens {
    internal static class Speed {
        static string root;
        static object baseline;
        static MethodInfo original;
        static DiskIndex snapshot;
        static ChangeLog changes;
        static void Check(bool ok,string label){if(!ok)throw new Exception(label);}
        static double Test(int which){
            GC.Collect();GC.WaitForPendingFinalizers();
            var watch=Stopwatch.StartNew();
            if(which==0){
                baseline=original.Invoke(null,new object[]{root,CancellationToken.None,null});
            }else if(which==1){
                snapshot=DiskIndex.Build(root,CancellationToken.None,null);
            }else{
                Thread.Sleep(ChangeLog.SettleMilliseconds);
                var dirty=changes.Take();
                Check(dirty!=null,"watcher unavailable");
                snapshot=DiskIndex.Build(root,CancellationToken.None,null,snapshot.ScanWork,snapshot,dirty);
                Check(snapshot.ReusedFolders>1500,"reused folders expected");
            }
            watch.Stop();
            if(which!=0)Check(snapshot.Root.Count==10000&&snapshot.Root.Size==10000*1024L&&snapshot.Skipped==0,"wrong totals");
            else Check((long)baseline.GetType().GetField("Bytes").GetValue(baseline)==10000*1024L,"wrong baseline");
            var ms=watch.Elapsed.TotalMilliseconds;
            Console.WriteLine("mode {0}  {1:0.0} ms",which,ms);
            return ms;
        }
        static void Main(string[] args){
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
            original=Assembly.LoadFile(Path.GetFullPath(args[0])).GetType("DiskLens.DiskIndex").GetMethod("Build");
            string tmp=Path.GetFullPath(Path.GetTempPath());
            root=Path.Combine(tmp,"DiskLens-speed-"+Guid.NewGuid().ToString("N"));
            try{
                for(int i=0;i<2000;i++){
                    string dir=Path.Combine(root,"set"+(i/100),"folder"+i);
                    Directory.CreateDirectory(dir);
                    for(int j=0;j<5;j++)using(var f=File.Create(Path.Combine(dir,"item"+j+".txt")))f.SetLength(1024);
                }
                Console.WriteLine("2,020 subdirectories, 10,000 files. Building reference and warming the cache.");
                Test(0);
                changes=ChangeLog.TryStart(root);
                Check(changes!=null,"watcher init");
                Test(1);Test(2);
                var results=new[]{new List<double>(),new List<double>(),new List<double>()};
                for(int round=0;round<5;round++){
                    for(int step=0;step<3;step++){
                        int method=(round+step)%3;
                        results[method].Add(Test(method));
                    }
                }
                Console.WriteLine("Median baseline / new full / new repeat in ms (including event drain):");
                Console.WriteLine(String.Join(" / ",results.Select(x=>x.OrderBy(y=>y).ElementAt(2).ToString("0.0"))));
                string p=Path.Combine(root,@"set4\folder432\item2.txt");
                using(var f=File.OpenWrite(p))f.SetLength(7777);
                Thread.Sleep(120);
                var newData=DiskIndex.Build(root,CancellationToken.None,null,snapshot.ScanWork,snapshot,changes.Take());
                Check(newData.Root.Size==snapshot.Root.Size-1024+7777,"changed file not detected");
                Check(newData.ReusedFolders>1900,"lost all cache");
                Console.WriteLine("Changed file detected. Reused "+newData.ReusedFolders+" folders.");
            }finally{
                if(changes!=null)changes.Dispose();
                if(Path.GetDirectoryName(root).TrimEnd('\\')==tmp.TrimEnd('\\')&&Path.GetFileName(root).StartsWith("DiskLens-speed-")&&Directory.Exists(root))Directory.Delete(root,true);
            }
        }
    }
}
