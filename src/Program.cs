using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using System.Linq;

[assembly: AssemblyTitle("DiskLens")]
[assembly: AssemblyProduct("DiskLens")]
[assembly: AssemblyVersion("0.9.0.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace DiskLens {
    internal static class Program {
        [STAThread]
        static int Main(string[] args){
            AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
            AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            if(args.Length>0&&args[0]=="--apply-update")return UpdateInstall.Run(args);
            RunApp();
            return 0;
        }
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static void RunApp(){
            Application.Run(new Lens(ScanStore.Local(),updates:new GitHubUpdates()));
        }
    }
    internal partial class Lens:Form {
        internal readonly WebView2 browser=new WebView2();
        private readonly JavaScriptSerializer json=new JavaScriptSerializer { MaxJsonLength=10485760 };
        internal Presentation state;
        private CancellationTokenSource task;
        private ChangeLog changes;
        private bool closing,operating;
        private bool busy {get{return task!=null||operating||download!=null;}}
        readonly ScanStore store;
        readonly string initialRoot;
        internal Task<bool> PendingSave=Task.FromResult(true);
        private bool started;
        internal Lens(ScanStore storage=null,string firstRoot=null,GitHubUpdates updates=null){
            store=storage;
            updater=updates;
            initialRoot=firstRoot??Path.GetPathRoot(Environment.SystemDirectory);
            Text="DiskLens";
            StartPosition=FormStartPosition.CenterScreen;
            FormBorderStyle=FormBorderStyle.FixedSingle;
            MaximizeBox=false;
            SizeGripStyle=SizeGripStyle.Hide;
            var work=Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
            Size=new System.Drawing.Size(Math.Min(1120,work.Width),Math.Min(800,work.Height));
            MinimumSize=MaximumSize=Size;
            Icon=System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            browser.Dock=DockStyle.Fill;browser.AllowExternalDrop=false;
            browser.KeyDown+=(sender,e)=>{
                if(e.KeyCode==Keys.BrowserBack||e.KeyData==(Keys.Alt|Keys.Left)){
                    e.Handled=true;
                    QueueParent();
                }
            };
            Controls.Add(browser);
            Shown+=async delegate{await Initialize();};
            FormClosing+=async delegate(object sender,FormClosingEventArgs args){
                if(operating){args.Cancel=true;return;}
                closing=true;if(task!=null)task.Cancel();
                StopUpdates();
                StopWatching();
                if(!PendingSave.IsCompleted){
                    args.Cancel=true;Hide();
                    await PendingSave;
                    if(!IsDisposed)Close();
                }
            };
        }
        private void QueueParent(){
            if(!closing&&!busy&&state!=null&&IsHandleCreated)
                BeginInvoke((Action)(()=>{if(!busy)Send(new{type="parent"});}));
        }
        protected override void WndProc(ref Message message){
            const int AppCommand=0x0319,XButtonUp=0x020c;
            if((message.Msg==AppCommand&&((message.LParam.ToInt64()>>16)&0xfff)==1)||
               (message.Msg==XButtonUp&&((message.WParam.ToInt64()>>16)&0xffff)==1)){
                QueueParent();
                message.Result=new IntPtr(1);
                return;
            }
            base.WndProc(ref message);
        }
        private async Task Initialize(){
            try{
                string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),@"DiskLens\WebView");
                var env=await CoreWebView2Environment.CreateAsync(null,folder);
                if(closing)return;
                await browser.EnsureCoreWebView2Async(env);
                var w=browser.CoreWebView2;
                w.Settings.AreDevToolsEnabled=false;
                w.Settings.AreDefaultContextMenusEnabled=false;
                w.Settings.AreBrowserAcceleratorKeysEnabled=false;
                w.Settings.AreHostObjectsAllowed=false;
                w.Settings.IsZoomControlEnabled=false;
                w.Settings.IsStatusBarEnabled=false;
                w.Settings.IsPasswordAutosaveEnabled=false;
                w.Settings.IsGeneralAutofillEnabled=false;
                w.NewWindowRequested+=(s,e)=>e.Handled=true;
                w.PermissionRequested+=(s,e)=>e.State=CoreWebView2PermissionState.Deny;
                bool initial=true;
                w.NavigationStarting+=(s,e)=>{
                    bool allow=initial&&e.Uri.StartsWith("data:text/html",StringComparison.OrdinalIgnoreCase);
                    if(allow)initial=false;else e.Cancel=true;
                };
                w.WebMessageReceived+=OnMessage;
                string scripts=Resource("caption-catalog.js")+"\n"+Resource("folder-captions.js")+"\n"+Resource("app.js");
                string page=Resource("index.html").Replace("/*STYLES*/",Resource("styles.css")).Replace("/*SCRIPT*/",scripts);
                w.NavigateToString(page);
            }catch(Exception ex){
                if(!closing)MessageBox.Show(this,"画面の起動に失敗しました。WebView2 ランタイムとアプリの同梱ファイルを確認してください。"+Environment.NewLine+ex.Message,"DiskLens");
                Close();
            }
        }
        private static string Resource(string name){
            using(var reader=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream(name),Encoding.UTF8))return reader.ReadToEnd();
        }
        internal void Send(object data){
            if(closing||IsDisposed||browser.CoreWebView2==null)return;
            browser.CoreWebView2.PostWebMessageAsJson(json.Serialize(data));
        }
        private void Error(string message){Send(new{type="error",text=message});}
        private bool ConfirmReplace(){
            return state==null||state.Staged.Count==0||MessageBox.Show(this,"再スキャンすると整理リストが空になります。続けますか？","DiskLens",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)==DialogResult.OK;
        }
        private async void OnMessage(object sender,CoreWebView2WebMessageReceivedEventArgs ev){
            if(closing||ev.Source!="about:blank"||ev.WebMessageAsJson.Length>12000)return;
            try{
                var q=json.Deserialize<Query>(ev.WebMessageAsJson);
                if(q==null||closing)return;
                if(q.action=="updateCheck"){await CheckForUpdate(false);return;}
                if(q.action=="updateApply"){await ApplyUpdate(q.mode);return;}
                if(q.action=="updateCancel"){if(download!=null)download.Cancel();return;}
                if(q.action=="updateNotes"){
                    try{Process.Start(new ProcessStartInfo(GitHubUpdates.Releases+"/latest"){UseShellExecute=true});}
                    catch(Exception){Send(new{type="notice",text="ブラウザーを開けませんでした。"});}
                    return;
                }
                if(q.action=="cancel"){if(task!=null)task.Cancel();return;}
                if(busy)return;
                if(q.action=="ready"||q.action=="drives"){
                    bool startup=q.action=="ready"&&!started&&store!=null;
                    if(startup)started=true;
                    Send(new{type=q.action,drives=Presentation.DriveList(),system=Path.GetPathRoot(Environment.SystemDirectory),startup=startup});
                    if(q.action=="ready")StartUpdates();
                    if(startup){
                        var last=await Task.Run(()=>store.Last());
                        if(closing||busy)return;
                        string root=last==null?initialRoot:last.Path;
                        if(!Directory.Exists(root)||new DriveInfo(root.Substring(0,3)).DriveType!=DriveType.Fixed){
                            Error("前回の場所を開けません。ドライブかフォルダーを選んでください。");
                            return;
                        }
                        await Scan(root);
                    }
                    return;
                }
                if(q.action=="folder"){
                    using(var chooser=new FolderBrowserDialog{Description="集計するフォルダーを選択",ShowNewFolderButton=false}){
                        if(chooser.ShowDialog(this)==DialogResult.OK&&ConfirmReplace())await Scan(chooser.SelectedPath);
                    }
                    return;
                }
                if(q.action=="scan"){
                    var d=Presentation.Drives().FirstOrDefault(x=>x.Name==q.drive);
                    if(d==null){Error("ドライブが見つかりません。");return;}
                    if(ConfirmReplace())await Scan(d.Name);
                    return;
                }
                if(state==null||q.token!=state.Index.Token)return;
                switch(q.action){
                    case "refresh":
                        if(ConfirmReplace())await Scan(state.Index.Root.Name,q.mode=="full");
                        break;
                    case "view":Send(state.View(q.id));break;
                    case "page":Send(state.Page(q));break;
                    case "reveal":Shell.Reveal(state.Index.Get(q.id).Full);break;
                    case "toggle":state.Toggle(q.id);Send(new{type="staged",info=state.Summary()});break;
                    case "clear":state.Staged.Clear();Send(new{type="staged",info=state.Summary()});break;
                    case "addPage":state.AddPage(q.ids);Send(new{type="staged",info=state.Summary()});break;
                    case "recycle":await Recycle();break;
                }
            }catch(OperationCanceledException){Send(new{type="cancelled"});}
            catch(IOException ex){Error(ex.Message);}
            catch(InvalidOperationException ex){Error(ex.Message);}
            catch(UnauthorizedAccessException){Error("この場所にアクセスできません。別のフォルダーを選んでください。");}
            catch(Exception ex){Error("処理を完了できませんでした。"+ex.Message);}
        }
        private void StopWatching(){
            var log=changes;
            changes=null;
            if(log!=null)log.Dispose();
        }
        internal async Task Scan(string path,bool force=false){
            if(busy)return;
            path=NativeFiles.Clean(path);
            var previous=state!=null&&state.Index.Root.Name==path?state.Index:null;
            var source=new CancellationTokenSource();task=source;
            var ui=SynchronizationContext.Current;
            bool published=false;
            try {
                bool reuse=previous!=null&&!force&&changes!=null&&changes.Usable;
                Send(new {type="scanning",path=path,incremental=reuse});
                // Let notifications queued by a just-finished write reach the watcher.
                if(reuse)await Task.Delay(ChangeLog.SettleMilliseconds,source.Token);
                Changes dirty=reuse?changes.Take():null;
                if(dirty==null){
                    StopWatching();
                    changes=ChangeLog.TryStart(path);
                }
                var watcher=changes;
                Action<int,long,int,long?> report=(count,bytes,skipped,seconds)=>{
                    ui.Post(unused=>{
                        if(!closing&&task==source&&!source.IsCancellationRequested)
                            Send(new {type="progress",count=count,bytes=bytes,skipped=skipped,seconds=seconds});
                    },null);
                };
                bool persist=store!=null&&new DriveInfo(path.Substring(0,3)).DriveType==DriveType.Fixed;
                long work=previous==null?0:previous.ScanWork;
                Journal cursor=null;
                Listings cache=null;
                if(persist&&dirty==null){
                    cursor=Journal.Capture(path);
                    if(!force&&cursor!=null){
                        long storedWork=0;
                        cache=await Task.Run(()=>store.Load(path,cursor,source.Token,out storedWork));
                        source.Token.ThrowIfCancellationRequested();
                        if(cache!=null){
                            work=storedWork;
                            Send(new {type="incremental"});
                        }
                    }
                }
                var data=await Task.Run(()=>DiskIndex.Build(path,source.Token,report,work,previous,dirty,cache:cache));
                source.Token.ThrowIfCancellationRequested();
                cache=null;
                if(dirty!=null&&!watcher.Usable){
                    StopWatching();
                    changes=ChangeLog.TryStart(path);
                    dirty=null;
                    if(persist)cursor=Journal.Capture(path);
                    Send(new {type="scanning",path=path,incremental=false});
                    data=await Task.Run(()=>DiskIndex.Build(path,source.Token,report,work));
                    source.Token.ThrowIfCancellationRequested();
                }
                if(closing)return;
                var next=new Presentation(data);
                var payload=next.View(0);
                state=next;published=true;Send(payload);
                if(persist&&dirty==null){
                    // The watcher-only refresh remains covered by the older
                    // journal cursor. Serialize disk writers in publication order.
                    var prior=PendingSave;
                    PendingSave=Task.Run(async ()=>{
                        await prior.ConfigureAwait(false);
                        return store.Save(data,cursor,CancellationToken.None);
                    });
                    ObserveSave(PendingSave,next);
                }
            }finally{
                if(!published)StopWatching();
                task=null;source.Dispose();
            }
        }
        private async void ObserveSave(Task<bool> save,Presentation owner){
            bool saved=await save;
            if(!saved&&!closing&&state==owner)
                Send(new{type="notice",text="今回の集計を保存できませんでした。"});
        }
        private async Task Recycle(){
            if(state.Staged.Count==0)return;
            var items=state.Staged.ToArray();
            if(!Shell.Confirm(this,items))return;
            string path=state.Index.Root.Name;
            var source=new CancellationTokenSource();
            task=source;
            Send(new {type="checking"});
            try{
                bool safe=await Task.Run(()=>items.All(x=>DiskIndex.Unchanged(x,source.Token)));
                source.Token.ThrowIfCancellationRequested();
                if(!safe){Error("変更、移動、または読み取れない項目があります。処理を中止しました。再スキャンしてください。");return;}
            }finally{task=null;source.Dispose();}
            if(closing)return;
            operating=true;
            bool ok=false;
            try{
                Send(new {type="moving"});
                ok=Shell.Recycle(Handle,items);
            }catch(Exception){ok=false;}
            finally{operating=false;}
            state=null;Send(new {type="invalidate"});
            await Scan(path);
            Send(new{type="notice",text=ok?"ごみ箱へ移動しました。空き容量はごみ箱を空にした後に変わります。":"未処理の項目がある可能性があります。再スキャン結果を確認してください。"});
        }
    }
}
