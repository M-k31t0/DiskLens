using System;
using System.Linq;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;
using System.Drawing;
using System.Threading.Tasks;
namespace DiskLens {
    // Run the two passes as separate processes with a private temporary fixture.
    internal static class Restart {
        static string root,home,log;
        static ScanStore store;
        static bool first;
        static int result=1;
        static void Log(string message){File.AppendAllText(log,message+Environment.NewLine);}
        static void Check(bool condition,string name){
            if(!condition)throw new Exception("FAILED: "+name);
            Log("PASS: "+name);
        }
        static void Write(string name,long size){
            string p=Path.Combine(root,name);
            Directory.CreateDirectory(Path.GetDirectoryName(p));
            using(var f=File.Create(p))f.SetLength(size);
        }
        static void Prepare(){
            if(first){
                for(int n=0;n<2400;n++)
                    for(int j=0;j<12;j++)Write(@"グループ"+(n/100)+@"\写真"+n+@"\画像"+j+".jpg",1024);
                Write(@"整理\削除.txt",531);Write(@"整理\元の名前\項目.pdf",1048576);
                Write(@"整理\診断.log",2048);
                File.SetLastWriteTimeUtc(Path.Combine(root,@"整理\診断.log"),DateTime.UtcNow.AddDays(-45));
                Write(@"長い名前\調査資料と旅行の計画書と写真の整理 2026年春 🌸.txt",91);
            }else{
                Write(@"グループ2\写真230\画像1.jpg",45177);
                Write(@"整理\追加.txt",111);
                File.Delete(Path.Combine(root,@"整理\削除.txt"));
                Directory.Move(Path.Combine(root,@"整理\元の名前"),Path.Combine(root,@"整理\変更後"));
            }
        }
        static string Fingerprint(Entry e){
            return e.Full+"|"+e.Size+"|"+e.Count+"|"+e.Kind+"|"+e.Format+"|"+e.Share+"|"+e.SecondFormat+"|"+e.SecondShare+"|"+e.Reason;
        }
        static async Task Exercise(Lens w){
            var clock=Stopwatch.StartNew();
            for(int i=0;i<600&&w.state==null;i++)await Task.Delay(50);
            Check(w.state!=null&&w.state.Index.Root.Name==root,"automatic scan of the expected root");
            var scan=w.state.Index;
            Log("Startup through presentation: "+clock.ElapsedMilliseconds+" ms, reused: "+scan.ReusedFolders);
            Check(await w.PendingSave,"snapshot published");
            Check(scan.Root.Count==28804&&scan.Skipped==0,"all fixture files counted");
            Check(scan.Candidates.Single().Reason==Suggestion.Log,"log candidate survives cache and restart");
            Check(store.Last().Path==root,"remembered scan location");
            if(first){Check(scan.ReusedFolders==0,"first run enumerated the tree");return;}
            Check(scan.Entries.Any(e=>e.Name=="変更後")&&scan.Entries.Any(e=>e.Name=="追加.txt")&&!scan.Entries.Any(e=>e.Name=="削除.txt"||e.Name=="元の名前"),"offline rename, create and delete");
            var cursor=Journal.Capture(root);
            if(cursor!=null)Check(scan.ReusedFolders>2300,"offline changes limited to affected listings");
            var token=CancellationToken.None;
            var timer=Stopwatch.StartNew();
            var full=DiskIndex.Build(root,token,null);
            double fullMs=timer.Elapsed.TotalMilliseconds;
            Check(scan.Entries.Select(Fingerprint).SequenceEqual(full.Entries.Select(Fingerprint)),"all paths, byte counts, protections and formats agree with manual full scan");
            if(cursor!=null){
                var stable=DiskIndex.Build(root,token,null,scan.ScanWork,scan,new Changes());
                Check(stable!=scan&&stable.Token!=scan.Token&&stable.Entries==scan.Entries&&stable.Bytes==scan.Bytes,
                      "clean refresh retains the immutable tree with a new token");
                Check(new FileInfo(Path.Combine(home,@"cache\LastScan.bin")).Length>1048576,"cache spans multiple protected blocks");
                Check(!cursor.Read(root,cursor.Serial,cursor.Id+1,cursor.Next,token),"foreign journal rejected");
                Check(!cursor.Read(root,cursor.Serial,cursor.Id,cursor.First-1,token),"lost journal history rejected");
                long work;
                timer.Restart();
                var lists=store.Load(root,Journal.Capture(root),token,out work);
                var delta=DiskIndex.Build(root,token,null,work,cache:lists);
                var deltaMs=timer.Elapsed.TotalMilliseconds;
                Check(delta.ReusedFolders>2300&&delta.Bytes==full.Bytes,"repeat with encrypted cache");
                Check(delta.Entries.Select(Fingerprint).SequenceEqual(full.Entries.Select(Fingerprint)),"unchanged reload matches every record");
                Log(String.Format("Full {0:F1} ms, reload including decryption {1:F1} ms, reused {2}",fullMs,deltaMs,delta.ReusedFolders));
                string path=Path.Combine(home,@"cache\LastScan.bin");
                using(var file=File.Open(path,FileMode.Open,FileAccess.ReadWrite)){
                    file.Position=file.Length-1;
                    int end=file.ReadByte();
                    file.Position=file.Length-1;
                    file.WriteByte((byte)(end^1));
                }
                Check(store.Load(root,Journal.Capture(root),token,out work)==null,"authentication failure rejects the entire cache");
                using(var file=File.OpenWrite(path))file.SetLength(file.Length-13);
                Check(store.Load(root,Journal.Capture(root),token,out work)==null,"damaged cache ignored");
            }
            await w.Scan(root,true);
            Check(w.state.Index.ReusedFolders==0&&w.state.Index.Bytes==full.Bytes,"forced scan bypasses both caches");
            await w.PendingSave;
        }
        [STAThread] static int Main(string[] args){
            if(args.Length!=2||args[0].Length!=32||!args[0].All(Uri.IsHexDigit)||(args[1]!="first"&&args[1]!="again"))return 2;
            first=args[1]=="first";
            home=Path.Combine(Path.GetTempPath(),"DiskLens-Restart-"+args[0]);
            root=Path.Combine(home,"サンプル");
            log=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"restart.log");
            try{
                if(first){
                    if(Directory.Exists(home))return 2;
                    File.WriteAllText(log,"Cross-process startup test"+Environment.NewLine);
                }else if(!File.Exists(Path.Combine(home,@"cache\LastScan.bin")))return 2;
                store=new ScanStore(Path.Combine(home,"cache"));
                Prepare();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                var w=new Lens(store,first?root:Path.Combine(home,"unused")){
                    ClientSize=new Size(1020,720),StartPosition=FormStartPosition.Manual,
                    Location=new Point(-4500,-3000),Opacity=0,ShowInTaskbar=false};
                w.Shown+=async delegate{
                    try{await Exercise(w);result=0;Log(first?"INITIAL OK":"RESTART OK");}
                    catch(Exception ex){Log(ex.ToString());}
                    finally{w.Close();}
                };
                Application.Run(w);
                if(!first&&result==0&&Path.GetDirectoryName(home)==Path.GetTempPath().TrimEnd('\\'))Directory.Delete(home,true);
            }catch(Exception ex){Log(ex.ToString());return 1;}
            return result;
        }
    }
}
