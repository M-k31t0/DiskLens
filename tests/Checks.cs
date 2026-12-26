using System;
using System.Linq;
using System.IO;
using System.Windows.Forms;
using System.Drawing;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace DiskLens {
    internal static partial class Checks {
        static string dir;
        static string build=AppDomain.CurrentDomain.BaseDirectory;
        static string log=Path.Combine(build,"results.log");
        static Lens window;
        static int result=1;
        static void Log(string text){File.AppendAllText(log,text+Environment.NewLine,Encoding.UTF8);}
        static void Require(bool ok,string label){if(!ok)throw new Exception("FAILED: "+label);Log("PASS: "+label);}
        static string Put(string name,int length){
            string path=Path.Combine(dir,name);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            using(var f=File.Create(path))f.SetLength(length);
            return path;
        }
        static void EstimateChecks(){
            var eta=new ScanEstimate(0,0);
            int count=100;
            eta.Begin(0);
            for(int i=0;i<100;i++)eta.Discover(1);
            Require(eta.Seconds(.6,count,0)==null,"no invented startup ETA");
            long first=0;
            for(int i=1;i<=90;i++){
                eta.Begin(1);
                count+=76;
                eta.End(1,100);
                if(i==10){
                    first=eta.Seconds(10,count,1000)??0;
                    Require(first>=79&&first<=90,"ETA predicts remaining sibling work");
                }
                if(i==90){
                    var seconds=eta.Seconds(90,count,9000);
                    Require(seconds.HasValue&&seconds<=12&&seconds>0&&seconds<first,"ETA converges as folders complete");
                }
            }
            var repeat=new ScanEstimate(10000,0);
            repeat.Begin(0);
            Require(repeat.Seconds(20,1976,0)==80,"rescan uses previous workload");
            Require(repeat.Seconds(21,11000,0)==null,"outgrown prior scan does not show negative time");
            var sparse=new ScanEstimate(0,200);
            sparse.Begin(0);sparse.Discover(1);
            Require(sparse.Seconds(3,300,400)>0,"logical size above used space");
            var flat=new ScanEstimate(0,0);
            flat.Begin(0);
            Require(flat.Seconds(3,5000,0)==null,"unknown flat folder stays indeterminate");
        }
        static void Engine(){
            Put(@"映像\A.MOV",3400000);Put(@"映像\新作.mp4",700000);Put(@"映像\memo.txt",900000);
            Put(@"資料\notes.pdf",2100000);Put(@"インストーラー\setup.exe",1800000);
            Put(@"設計\新規.psd",900000);Put(@"設計\A&B's.txt",50000);
            Put(@"録音\voice.wav",820000);Put(@"テスト\side.js",400000);
            Put(@"アーカイブ\archive.zip",320000);Put(@"アーカイブ\旧.zip",320000);
            var a=Put("old.tmp",410000);
            File.SetLastWriteTimeUtc(a,DateTime.UtcNow.AddDays(-45));
            Put("recent.tmp",100000);
            Put(@"不可\library.dll",10000);
            Put("unknown.zzz",25);
            Directory.CreateDirectory(Path.Combine(dir,"empty"));
            for(int i=0;i<75;i++)Put(@"many\sample"+i+".docx",4096);
            var data=DiskIndex.Build(dir,CancellationToken.None,null);
            Require(data.Root.Count==90 && data.Root.Size==data.Bytes,"logical byte total and recursive count");
            var movies=data.Entries.Single(e=>e.Name=="映像");
            Require(movies.Format==Format.Video&&movies.Share==82&&Captions.Describe(movies)[0].Contains("82%"),"caption from weighted file types");
            Require(Captions.TypeOf("model.gguf")==Format.Model && Captions.TypeOf("main.db")==Format.Data,"model and database captions");
            Require(data.Candidates.Count==1&&data.Candidates[0].Name=="old.tmp","age and temp location");
            Require(data.Entries.Single(e=>e.Name=="unknown.zzz").Kind=="review","unknown is not a candidate");
            Require(!data.Entries.Single(e=>e.Name=="不可").CanStage,"protected descendant");
            Require(Captions.ResolveRoot(Environment.SystemDirectory)==Area.Windows,"Windows protection");
            Require(Captions.ResolveRoot(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles))==Area.Programs,"application protection");
            Require(DiskIndex.Unchanged(movies,CancellationToken.None),"fresh snapshot");
            Put(@"映像\memo.txt",900001);
            Require(!DiskIndex.Unchanged(movies,CancellationToken.None),"changed folder rejected");
            var model=new Presentation(data);
            model.Toggle(movies.Id);
            bool blocked=false;
            try{model.Toggle(movies.Children[0].Id);}catch(InvalidOperationException){blocked=true;}
            Require(blocked&&model.Staged.Count==1,"overlapping selections rejected");
            blocked=false;
            try{model.Toggle(data.Root.Id);}catch(InvalidOperationException){blocked=true;}
            Require(blocked,"scan root rejected");
            var guard=new RecycleGuard();
            Require(guard.PreDeleteItem(0,IntPtr.Zero)<0&&guard.PreDeleteItem(0x80,IntPtr.Zero)==0,"non-recycling operation rejected");
            var op=(IOperations)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09"),true));
            uint cookie;op.Advise(guard,out cookie);op.Unadvise(cookie);Marshal.FinalReleaseComObject(op);
            Log("PASS: Windows shell guard registration");
            var cts=new CancellationTokenSource();cts.Cancel();
            try{DiskIndex.Build(dir,cts.Token,null);throw new Exception("cancellation failed");}catch(OperationCanceledException){Log("PASS: cancellation");}
        }
        static async Task<string> JS(string code){
            return await window.browser.CoreWebView2.ExecuteScriptAsync(code);
        }
        static async Task Wait(string cond){
            for(int i=0;i<100;i++){
                if(window.browser.CoreWebView2!=null&&await JS("Boolean("+cond+")")=="true")return;
                await Task.Delay(80);
            }
            if(window.browser.CoreWebView2!=null)Log(await JS("[location.href.slice(0,80),document.body.innerText.slice(0,800),document.scripts.length,document.querySelectorAll('button').length]"));
            throw new Exception("timeout "+cond);
        }
        static async Task Hit(string selector){
            var name=new JavaScriptSerializer().Serialize(selector);
            await Wait("document.querySelector("+name+")");
            await JS("document.querySelector("+name+").click()");
            await Task.Delay(150);
        }
        static async Task Shot(string name){
            await Task.Delay(760);
            using(var file=File.Create(Path.Combine(build,name+".png")))
                await window.browser.CoreWebView2.CapturePreviewAsync(Microsoft.Web.WebView2.Core.CoreWebView2CapturePreviewImageFormat.Png,file);
        }
        static async Task CheckPanel(string name){
            Require(await JS("document.documentElement.scrollHeight<=innerHeight+1&&document.documentElement.scrollWidth<=innerWidth+1&&document.querySelector('.dl-side').getBoundingClientRect().bottom<=innerHeight&&document.querySelector('.dl-side').scrollWidth<=document.querySelector('.dl-side').clientWidth+1")=="true",name+" fits the window");
        }
        static async Task ReducedMotion(){
            // The emulation is scoped to this disposable WebView.
            var browser=window.browser.CoreWebView2;
            await browser.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia",
                @"{""features"":[{""name"":""prefers-reduced-motion"",""value"":""reduce""}]}");
            await Wait("matchMedia('(prefers-reduced-motion:reduce)').matches");
            window.Send(new{type="scanning",path=@"C:\"});
            await Wait("document.querySelector('.dl-scan')");
            Require(await JS("document.getAnimations().length===0&&!!document.querySelector('.dl-cancel')")=="true","reduced motion retains the stop control without rotation");
            window.Send(new{type="cancelled"});
            await Wait("document.querySelector('.dl-meter')");
            Require(await JS("document.getAnimations().length===0")=="true","reduced motion skips the usage animation");
            await browser.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia",@"{""features"":[]}");
        }
        static async Task ProgressWindow(){
            int requests=0;
            window.browser.CoreWebView2.WebMessageReceived+=(s,e)=>{
                if(e.WebMessageAsJson.Contains("\"cancel\""))requests++;
            };
            window.Send(new{type="scanning",path=@"C:\"});
            await Wait("document.querySelector('#dl-eta')?.textContent.includes('計算中')");
            Require(await JS("document.querySelector('.dl-address').textContent==='C:'+String.fromCharCode(92)")=="true","absolute path during scan");
            await Hit("#dl-eta");
            Require(requests==0,"time label does not trigger cancellation");
            await Shot("calculating");
            window.Send(new{type="progress",count=128472,bytes=92600000000L,seconds=80});
            await Wait("document.querySelector('#dl-eta').textContent==='残り約1分20秒'");
            Require(await JS("document.querySelector('[data-act=cancel]').innerText==='スキャンを中止'")=="true","visible stop action");
            await Shot("scan-time");
            var initial=window.ClientSize;
            window.ClientSize=new Size(550,480);
            await Task.Delay(300);
            window.Send(new{type="progress",count=129136,bytes=95400000000L,seconds=3780});
            await Wait("document.querySelector('#dl-eta').textContent==='残り約1時間5分'");
            await Shot("scan-compact");
            await Hit("[data-act=cancel]");
            Require(requests==1&&await JS("document.querySelector('.dl-cancel').disabled")=="true","button stops once and acknowledges the request");
            window.Send(new{type="cancelled"});
            await Wait("document.querySelector('.dl-start')&&!document.querySelector('#dl-eta')");
            window.ClientSize=initial;
            window.Send(new{type="scanning",path=@"C:\"});
            window.Send(new{type="progress",count=129400,bytes=98000000000L,seconds=4});
            await Wait("document.querySelector('#dl-eta')?.textContent==='残り数秒'");
            await JS("document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))");
            await Task.Delay(160);
            Require(requests==2,"Escape requests cancellation");
            window.Send(new{type="cancelled"});
            window.Send(new{type="checking"});
            await Wait("document.querySelector('.dl-cancel')?.textContent==='確認を中止'&&!document.querySelector('#dl-eta')");
            window.Send(new{type="moving"});
            await Wait("!document.querySelector('[data-act=cancel]')&&!document.querySelector('#dl-eta')");
            window.Send(new{type="cancelled"});
            await Wait("document.querySelector('.dl-start')");
            Log("PASS: estimates in seconds, minutes and hours, no ETA on non-scan tasks");
        }
        static async Task CandidateChecks(){
            const string sample="整理の例";
            var target=Path.Combine(dir,sample);
            Captions.TestDownloads(Path.Combine(target,"Downloads"));
            Action<string,int> old=(name,bytes)=>File.SetLastWriteTimeUtc(Put(Path.Combine(sample,name),bytes),DateTime.UtcNow.AddDays(-45));
            old("render.tmp",1200000);old("preview.cache",820000);
            old("app.LOG",3300000);old("app.dmp",9200000);old("trace.etl",180000);
            old(@"Downloads\素材.zip",32000000);old(@"Downloads\PhotoSetup.exe",21000000);
            old(@"Downloads\動画.mp4.crdownload",15000000);old(@"Downloads\Editor.msi",10000000);
            old(@"Downloads\原本\保管.zip",1024);old(@"Downloads\自作.exe",1024);
            old(@"Downloads\uninstall.exe",1024);old(@"Downloads\書類.pdf",1024);
            old(@"Downloads\main.log",1024);old("empty.log",0);old("outside.zip",1024);
            old(@"Backup\app.log",1024);old(@"OneDrive\app.log",1024);old(".private.log",1024);
            Put(Path.Combine(sample,"recent.log"),4096);
            for(int i=0;i<50;i++)old("history"+i+".log",100);
            await window.Scan(target);
            await Wait("document.querySelector('.dl-drive b')?.textContent==='整理の例'");
            var index=window.state.Index;
            var items=index.Candidates;
            Require(items.Count==59&&items.Count(e=>e.CanBatch)==1&&items[0].Name=="素材.zip","only eligible ages, locations, extensions and positive sizes enter suggestions");
            Require(items.Count(e=>e.Kind=="review")==58&&items.Single(e=>e.CanBatch).Name=="render.tmp","all new reasons retain review status");
            var batch=new Presentation(index);
            batch.AddPage(items.Take(20).Select(e=>e.Id).ToArray());
            Require(batch.Staged.Count==1&&batch.Staged[0].Name=="render.tmp","native bulk staging excludes review items");
            await Hit("[data-act=safe]");
            await Wait("document.querySelectorAll('.dl-groups button').length===4 && document.querySelectorAll('.dl-row').length===50");
            await CheckPanel("mixed cleanup suggestions");
            await Hit("[data-act=addPage]");
            await Wait("document.querySelector('#dl-count').innerText==='1'");
            Require(window.state.Staged.Single().Name=="render.tmp","batch in mixed page only stages green items");
            await Hit("[data-act=group][data-id='3']");
            await Wait("document.querySelectorAll('.dl-row').length===4 && !document.querySelector('[data-act=addPage]')");
            Require(await JS("document.querySelector('.dl-overview strong').innerText==='74.4 MB'&&document.querySelectorAll('.dl-row .dl-review').length===4")=="true","downloads have a separate size and manual review");
            await Hit(".dl-rowmain");
            await Wait("document.querySelector('.dl-callout')?.innerText.includes('展開済み')");
            await Hit(".dl-dismiss");
            await Wait("document.querySelector('.dl-groups [aria-pressed=true]')?.textContent==='ダウンロード'");
            await Hit("[data-act=group][data-id='2']");
            await Wait("document.querySelector('.dl-pager')&&document.querySelector('.dl-caption')?.innerText.includes('診断記録')");
            await Hit("[data-act=next]");
            await Wait("document.querySelectorAll('.dl-row').length===3");
            await Hit("[data-act=group][data-id='1']");
            await Wait("document.querySelectorAll('.dl-row').length===2 && document.querySelector('.dl-row .dl-safe')");
            await Hit("[data-act=basket]");
            await Hit("[data-act=clear]");
            await Wait("!document.querySelector('[data-act=recycle]')");
            await Hit(".dl-view");
            await Wait("!document.querySelector('.dl-open')");
        }
        static async Task FolderCaptions(){
            Put(@"用途の例\撮影原本\IMG_001.NEF",9000000);
            Put(@"用途の例\撮影原本\IMG_001.XMP",300);
            Put(@"用途の例\画面の記録\スクリーンショット 01.png",7500000);
            Put(@"用途の例\編集\短編.prproj",800);
            for(int i=0;i<40;i++)Put(@"用途の例\編集\clip"+i+".mp4",150000);
            Put(@"用途の例\素材\映像\海.mp4",2700000);
            Put(@"用途の例\素材\音声\波.wav",1800000);
            Put(@"用途の例\収録\ナレーション.wav",3000000);
            Put(@"用途の例\見積\見積書.xlsx",1500000);
            await window.Scan(Path.Combine(dir,"用途の例"));
            await Wait("document.querySelectorAll('.dl-label').length===6");
            await Hit(".dl-view");
            await Wait("document.querySelectorAll('.dl-row').length===6");
            string captions="[...document.querySelectorAll('.dl-row .dl-caption')].map(el=>el.textContent)";
            Log(await JS(captions));
            Require(await JS(captions+".join('|')==='RAW写真と現像設定|画面のスクリーンショット|Premiere Pro の編集プロジェクト|映像と音声の素材|ナレーションの音声|見積書・費用の試算'")=="true","folder captions in WebView include a small project file and nested media");
            Require(await JS("[...document.querySelectorAll('.dl-rowmain')].every(el=>el.getAttribute('aria-label').includes(el.querySelector('.dl-caption').textContent))")=="true","accessible labels include captions");
            await Shot("folder-captions");
        }
        static async Task NavigationChecks(){
            var size=window.ClientSize;
            string sub=@"写真と映像\2026年\京都 & 奈良\撮影プロジェクト\素材\撮影データ";
            string longer="春の旅行記録とイベント📷撮影素材・記念写真・編集用プロジェクト・未整理の元データ2026年のバックアップ最終版";
            Put(Path.Combine(sub,@"街並み\動画.mov"),2500000);
            Put(Path.Combine(sub,@"風景\写真.jpg"),1900000);
            Put(Path.Combine(sub,@"料理\写真.jpg"),1000000);
            Put(Path.Combine(sub,@"編集ツール\library.dll"),700000);
            var scratch=Put(Path.Combine(sub,"変換作業.tmp"),570000);
            File.SetLastWriteTimeUtc(scratch,DateTime.UtcNow.AddDays(-45));
            Put(Path.Combine(sub,"夜景",longer,"raw.jpg"),350000);
            await window.Scan(dir);
            var data=window.state.Index;
            var leaf=data.Entries.Single(e=>e.Full==Path.Combine(dir,sub));
            var last=data.Entries.Single(e=>e.Name==longer);
            await Wait("document.querySelector('.dl-address')&&!document.querySelector('.dl-parent')");
            window.Send(window.state.View(leaf.Id));
            await Wait("document.querySelector('.dl-return svg')&&document.querySelector('.dl-parent svg')");
            Require(await JS("['.dl-parent','.dl-return'].every(s=>{const el=document.querySelector(s), b=el.closest('button');return !el.textContent.trim()&&b.getAttribute('aria-label')==='「素材」に戻る'&&b.getAttribute('aria-keyshortcuts')==='Alt+ArrowUp'})")=="true","matching icon-only parent controls have accessible destinations");
            await Shot("location");
            Require(await JS(@"document.querySelector('button.dl-core').getAttribute('aria-describedby')==='dl-core-status' &&
                document.querySelector('#dl-core-status .dl-protect') &&
                !document.querySelector('#dl-middle').innerText.includes('削除不可') &&
                document.querySelector('#dl-core-status').getBoundingClientRect().bottom<=document.querySelector('.dl-corename').getBoundingClientRect().top")=="true","protected folder has a separate icon above the title");
            await JS("document.querySelector('#dl-core-status svg').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
            await Wait("!document.querySelector('#tip').hidden&&document.querySelector('#tip').textContent.includes('削除不可')");
            foreach(var state in new[]{"review","safe","protect"}){
                var id=leaf.Children.First(e=>e.Kind==state).Id;
                await JS("document.querySelector('[data-node=\""+id+"\"]').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
                await Wait("document.querySelector('#dl-core-status .dl-"+state+"') && document.querySelector('#dl-middle').innerText.includes('%')");
                Require(await JS(@"((label)=>!!label&&!document.querySelector('#dl-middle').innerText.includes(label))(
                    document.querySelector('#dl-core-status').getAttribute('aria-label'))")=="true","icon-only chart preview for "+state);
            }
            await JS("document.querySelector('.dl-head').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
            await Wait("document.querySelector('.dl-return svg')");
            foreach(var target in new[]{".dl-parent svg",".dl-return svg"}){
                await JS("document.querySelector('"+target+"').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
                await Wait("!document.querySelector('#tip').hidden&&document.querySelector('#tip').textContent==='「素材」に戻る'");
                var anchor=target==".dl-parent svg"?"#dl-info":".dl-return";
                Require(await JS("document.querySelector('#tip').getBoundingClientRect().top>=document.querySelector('"+anchor+"').getBoundingClientRect().bottom")=="true","destination appears below "+anchor);
                await JS("document.querySelector('.dl-core .dl-big').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
                await Wait("document.querySelector('#tip').hidden");
            }
            Require(await JS("document.documentElement.scrollHeight<=innerHeight+1&&document.documentElement.scrollWidth<=innerWidth")=="true","navigation fits the main window");
            Require(await JS("document.querySelector('.dl-address').textContent.startsWith('"+dir[0]+":')&&document.querySelector('.dl-address').textContent.endsWith('撮影データ')")=="true","root and leaf stay visible");
            await Hit(".dl-address");
            await Wait("document.querySelectorAll('.dl-jump').length===6");
            var full=new JavaScriptSerializer().Serialize(leaf.Full);
            Require(await JS("document.querySelector('.dl-complete textarea').value==="+full)=="true","expanded path is the exact absolute path");
            await Shot("path-menu");
            // Verify the actual selected text without replacing the user's clipboard.
            await JS("document.execCommand=cmd=>{const field=document.activeElement;window.copyProbe=field.value.slice(field.selectionStart,field.selectionEnd);return cmd==='copy'}");
            await Hit("[data-act=copy-path]");
            Require(await JS("window.copyProbe==="+full+"&&!document.querySelector('.dl-address-popup')")=="true","copy selects the full path, not the short label");
            await JS("delete document.execCommand;delete window.copyProbe;document.querySelector('#dl-notice').hidden=true");
            await Hit(".dl-address");
            await Hit(".dl-jump[data-id='"+leaf.Parent.Parent.Id+"']");
            await Wait("document.querySelector('.dl-destination h2')?.textContent==='撮影プロジェクト'");
            await Hit(".dl-parent");
            await Wait("document.querySelector('.dl-destination h2')?.textContent==='京都 & 奈良'");
            await JS("document.dispatchEvent(new KeyboardEvent('keydown',{key:'ArrowUp',altKey:true}))");
            await Wait("document.querySelector('.dl-destination h2')?.textContent==='2026年'");
            var view=window.browser.CoreWebView2;
            await view.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mousePressed\",\"x\":55,\"y\":120,\"button\":\"back\",\"buttons\":8,\"clickCount\":1}");
            await view.CallDevToolsProtocolMethodAsync("Input.dispatchMouseEvent","{\"type\":\"mouseReleased\",\"x\":55,\"y\":120,\"button\":\"back\",\"buttons\":0,\"clickCount\":1}");
            await Wait("document.querySelector('.dl-destination h2')?.textContent==='写真と映像'");
            await Task.Delay(220);
            Require(await JS("document.querySelector('.dl-destination h2')?.textContent==='写真と映像'")=="true","mouse back returns exactly one level");
            await JS("document.dispatchEvent(new KeyboardEvent('keydown',{key:'BrowserBack'}))");
            await Wait("!document.querySelector('.dl-parent')");
            await JS("document.dispatchEvent(new MouseEvent('mouseup',{button:3,bubbles:true}))");
            await Task.Delay(150);
            Require(await JS("!document.querySelector('.dl-parent')&&!!document.querySelector('.dl-drive')")=="true","mapped browser back stops at scan root");
            window.ClientSize=new Size(550,510);
            await Task.Delay(220);
            window.Send(window.state.View(last.Id));
            await Wait("document.querySelector('.dl-destination h2')?.textContent.includes('📷')");
            await Shot("path-small");
            Require(await JS("const a=document.querySelector('.dl-address');a.textContent.includes('…')&&a.textContent.endsWith('最終版')&&a.scrollWidth<=a.clientWidth+1&&a.getBoundingClientRect().right<=document.querySelector('.dl-tools').getBoundingClientRect().left")=="true","compact paths keep suffix and avoid toolbar");
            await Hit(".dl-address");
            await JS("document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))");
            await Wait("!document.querySelector('.dl-address-popup')&&document.querySelector('.dl-destination h2')?.textContent.includes('📷')");
            await JS("document.documentElement.style.colorScheme='light'");
            window.ClientSize=new Size(1100,760);
            await Task.Delay(280);
            await Hit(".dl-parent");
            await Wait("document.querySelector('.dl-destination h2')?.textContent==='夜景'&&document.querySelector('button.dl-core')?.getAttribute('aria-label')==='「撮影データ」に戻る'");
            await Hit("button.dl-core");
            await Wait("document.querySelector('.dl-destination h2')?.textContent==='撮影データ'");
            await Shot("location-light");
            window.Send(new{type="update",status="available",current="0.5.0",latest="0.6.0",installed=true,percent=0,bytes=500000,text=""});
            await Hit(".dl-update");
            await Shot("updates-available");
            await Hit("#dl-update-later");
            await Hit(".dl-view");
            await Wait("document.querySelectorAll('.dl-row .dl-itemicon').length===6");
            await Shot("inspector-light");
            await CheckPanel("folder list");
            Require(await JS("['safe','review','protect'].every(k=>document.querySelector('.dl-row .dl-verdict .dl-'+k+' svg'))&&[...document.querySelectorAll('.dl-row')].every(r=>!r.innerText.includes('要確認')&&!r.innerText.includes('削除不可'))")=="true","icons replace repeated status labels");
            Require(await JS(@"[...document.querySelectorAll('.dl-row .dl-symbol')].every(el=>{
                const mark=el.getBoundingClientRect(), target=el.closest('.dl-verdict').getBoundingClientRect();
                const status=document.querySelector('.dl-legend .'+el.classList[1]);
                return mark.width===mark.height && mark.width<=target.width && mark.height<=target.height &&
                  status && el.querySelector('svg').isEqualNode(status.querySelector('svg')) &&
                  el.closest('button').getAttribute('aria-label').includes(status.parentElement.textContent);
            })")=="true","row symbols fit, match the legend and retain accessible status labels");
            var lightColor=await JS("getComputedStyle(document.querySelector('.dl-verdict .dl-review')).color");
            await JS("document.documentElement.style.colorScheme='dark'");
            await Shot("inspector-dark");
            Require(await JS("getComputedStyle(document.querySelector('.dl-verdict .dl-review')).color")!=lightColor,"review symbol adapts to dark mode");
            await JS("document.documentElement.style.colorScheme='light'");
            Require(await JS("!document.querySelector('.dl-row .dl-protect').closest('.dl-row').querySelector('[data-act=toggle]')&&document.querySelector('.dl-row .dl-safe').closest('button').getAttribute('aria-label').includes('削除候補')")=="true","locked rows cannot be added and candidate labels are accessible");
            await JS("document.querySelector('.dl-verdict .dl-review svg').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
            await Wait("!document.querySelector('#tip').hidden&&document.querySelector('#tip').textContent.includes('要確認')&&document.querySelector('#dl-middle .dl-review')");
            await JS("document.querySelector('.dl-verdict .dl-protect').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
            await Wait("!document.querySelector('#tip').hidden&&document.querySelector('#tip').textContent.includes('削除不可')");
            await JS("document.querySelector('.dl-head').dispatchEvent(new PointerEvent('pointermove',{bubbles:true,pointerType:'mouse'}))");
            // Windows can clamp forms to the virtual desktop on smaller CI runners.
            // Use the actual WebView2 viewport to test the same 1920 x 1080 layout everywhere.
            Log("Host viewport: "+await JS("[innerWidth,innerHeight,devicePixelRatio]"));
            await view.CallDevToolsProtocolMethodAsync("Emulation.setDeviceMetricsOverride",
                @"{""width"":1920,""height"":1080,""deviceScaleFactor"":1,""mobile"":false}");
            await Wait("innerWidth===1920&&innerHeight===1080");
            await Shot("inspector-wide");
            Log("Wide viewport, chart and toolbar: "+await JS("[innerWidth,innerHeight,document.querySelector('.dl-disk').clientWidth,document.querySelector('.dl-tools').getBoundingClientRect().right]"));
            await CheckPanel("wide inspector");
            Require(await JS("document.querySelector('.dl-disk').clientWidth>820&&document.querySelector('.dl-tools').getBoundingClientRect().right>innerWidth-65")=="true","wide layout uses the screen edges and expands the chart");
            await Hit(".dl-dismiss");
            await Wait("!document.querySelector('.dl-open')");
            await Shot("map-wide");
            Require(await JS("document.querySelector('.dl-disk').clientWidth>820&&document.documentElement.scrollWidth===innerWidth&&document.documentElement.scrollHeight<=innerHeight+1&&[...document.querySelectorAll('.dl-label')].every(l=>l.getBoundingClientRect().left>=0&&l.getBoundingClientRect().right<=innerWidth+1)")=="true","wide chart and labels stay in view");
            await view.CallDevToolsProtocolMethodAsync("Emulation.clearDeviceMetricsOverride","{}");
            window.ClientSize=size;
            await Task.Delay(250);
            await Hit(".dl-address");
            await Hit(".dl-jump[data-id='0']");
            await Wait("!document.querySelector('.dl-parent')&&document.querySelector('.dl-drive')");
            window.ClientSize=size;
            await Task.Delay(400);
            await Hit(".dl-address");
            Require(await JS("document.querySelectorAll('.dl-jump').length===0")=="true","navigation cannot leave scan root");
            await Hit(".dl-address");
            Log("PASS: ancestor selection, up button and Alt+Up");
        }
        static async Task TestWindow(){
            await Wait("document.querySelector('.dl-start')");
            Require(window.state==null,"no initial scan");
            Require(await JS("document.querySelector('.dl-address').textContent.endsWith(':'+String.fromCharCode(92))")=="true","absolute drive root before scanning");
            await Shot("start");
            await UpdateChecks();
            await Hit(".dl-drive");
            await Wait("document.querySelector('.dl-drivemenu .dl-volume-track')");
            await Shot("drive-menu");
            await JS("document.dispatchEvent(new KeyboardEvent('keydown',{key:'Escape'}))");
            await ProgressWindow();
            await ReducedMotion();
            await window.Scan(dir);
            await Wait("document.querySelectorAll('.dl-label').length===6");
            await Shot("overview");
            Require(await JS("document.querySelectorAll('[data-node]').length>6")=="true","animated sunburst rendered");
            var baseline=window.state.Index;
            await Hit("[data-act=rescan]");
            await Wait("document.querySelectorAll('.dl-label').length===6");
            var second=window.state.Index;
            Require(second!=baseline&&second.ReusedFolders>0&&second.Bytes==baseline.Bytes&&second.Root.Count==baseline.Root.Count,
                "refresh reused a matching previous scan");
            var original=Path.Combine(dir,@"many\sample20.docx");
            var renamed=Path.Combine(dir,@"many\renamed.txt");
            File.Move(original,renamed);
            var created=Put(@"資料\extra.txt",8192);
            File.SetLastWriteTimeUtc(Path.Combine(dir,"old.tmp"),DateTime.UtcNow);
            await Task.Delay(170);
            await window.Scan(dir);
            var changed=window.state.Index;
            Require(changed.ReusedFolders>0&&changed.Root.Size==baseline.Root.Size+8192&&changed.Root.Count==91&&changed.Candidates.Count==0
                &&changed.Entries.Any(e=>e.Name=="renamed.txt")&&!changed.Entries.Any(e=>e.Name=="sample20.docx"),"changed, new, and renamed entries invalidate only affected branches");
            Require(baseline.Root.Size==second.Root.Size&&baseline.Entries.Any(e=>e.Name=="sample20.docx"),"refresh cannot modify previous snapshot");
            File.Delete(created);
            File.Move(renamed,original);
            File.SetLastWriteTimeUtc(Path.Combine(dir,"old.tmp"),DateTime.UtcNow.AddDays(-45));
            await Task.Delay(170);
            await window.Scan(dir);
            Require(window.state.Index.Root.Size==baseline.Root.Size&&window.state.Index.Candidates.Count==1,"deleted entry removed on refresh");
            await Wait("document.querySelectorAll('.dl-label').length===6");
            await JS("document.dispatchEvent(new KeyboardEvent('keydown',{key:'F5',shiftKey:true}))");
            await Task.Delay(300);
            await Wait("document.querySelectorAll('.dl-label').length===6");
            Require(window.state.Index.ReusedFolders==0&&window.state.Index.Root.Count==90,"Shift+F5 requests full scan");
            var movies=window.state.Index.Entries.Single(e=>e.Name=="映像");
            await Hit(".dl-label[data-id='"+movies.Id+"']");
            await Wait("document.querySelector('#dl-middle').innerText.includes('動画と関連資料')");
            await Shot("movies");
            await Hit(".dl-view");
            await Wait("document.querySelector('.dl-callout')?.innerText.includes('動画が82%、文書が18%')");
            await Hit(".dl-view");
            await Hit("button.dl-core");
            await Wait("document.querySelectorAll('.dl-label').length===6");
            await Hit("[data-act=safe]");
            await Wait("document.querySelector('#dl-pane').innerText.includes('old.tmp')");
            await Shot("suggestions");
            await CheckPanel("suggestions");
            await Hit("[data-act=help]");
            await Wait("document.querySelector('.dl-explain')");
            await Hit(".dl-dismiss");
            await Wait("document.querySelector('.dl-clean').getAttribute('aria-pressed')==='true'&&document.querySelector('.dl-row')");
            await Hit("[data-act=toggle]");
            await Wait("document.querySelector('#dl-count').innerText==='1'");
            await Hit("[data-act=basket]");
            await Wait("document.querySelector('[data-act=recycle]')");
            await Shot("basket");
            await CheckPanel("basket");
            Require(window.state.Staged.Count==1,"staging");
            await Hit(".dl-update");
            Require(await JS("document.querySelector('#dl-update-go').disabled&&document.querySelector('#dl-update-message').innerText.includes('整理リスト')")=="true","updates never discard staged files");
            await Hit("#dl-update-later");
            var timer=new System.Windows.Forms.Timer{Interval=160};
            bool cancelled=false;
            timer.Tick+=(s,e)=>{
                foreach(Form form in Application.OpenForms.Cast<Form>().ToArray()){
                    if(form!=window&&form.Text.Contains("ごみ箱")){
                        form.DialogResult=DialogResult.Cancel;cancelled=true;timer.Stop();
                    }
                }
            };
            timer.Start();
            await Hit("[data-act=recycle]");
            for(int i=0;!cancelled&&i<20;i++)await Task.Delay(100);
            timer.Dispose();
            Require(cancelled&&File.Exists(Path.Combine(dir,"old.tmp")),"native confirmation cancel leaves file unchanged");
            await Hit("[data-act=clear]");
            await Hit(".dl-view");
            await Task.Delay(500);
            await Hit(".dl-view");
            await Wait("document.querySelector('#filter')");
            await Shot("list");
            await CheckPanel("list with search");
            await JS("var t=document.querySelector('#filter');t.value='many';t.dispatchEvent(new Event('input',{bubbles:true}));");
            await Wait("document.querySelectorAll('.dl-row').length===1");
            await Hit(".dl-rowmain");
            await Wait("document.querySelector('#dl-location').innerText.includes('many')");
            await Shot("skew");
            await Hit(".dl-view");
            await Wait("document.querySelectorAll('.dl-row').length===50");
            await Shot("pagination");
            await CheckPanel("long list");
            Require(await JS("document.querySelector('.dl-scroll').scrollHeight>document.querySelector('.dl-scroll').clientHeight")=="true","long lists scroll independently");
            var beforeResize=window.ClientSize;
            window.ClientSize=new Size(550,480);
            await Shot("list-small");
            await CheckPanel("compact list");
            Require(await JS("document.querySelector('.dl-main').clientWidth===0&&document.querySelector('.dl-pager').getBoundingClientRect().bottom<=innerHeight&&document.querySelector('.dl-scroll').clientHeight>=65")=="true","compact list keeps paging available");
            window.ClientSize=beforeResize;
            await Task.Delay(280);
            await Hit("[data-act=next]");
            await Wait("document.querySelectorAll('.dl-row').length===25");
            await JS("document.querySelector('.dl-scroll').scrollTop=320");
            await Hit(".dl-row:nth-child(7) .dl-rowmain");
            await Wait("document.querySelector('.dl-details')");
            await Shot("detail");
            await CheckPanel("file details");
            await Hit(".dl-dismiss");
            await Wait("document.querySelectorAll('.dl-row').length===25");
            Require(await JS("document.querySelector('.dl-scroll').scrollTop>300")=="true","returning from details preserves scroll position");
            await Hit(".dl-view");
            await Wait("!document.querySelector('.dl-exit')&&!document.querySelector('.dl-open')");
            await window.Scan(Path.Combine(dir,"empty"));
            await Wait("document.querySelector('.dl-empty')");
            Require(window.state.Index.Root.Size==0,"empty folder");
            await NavigationChecks();
            await CandidateChecks();
            await FolderCaptions();
            Log("PASS: real WebView navigation, search, pagination, details");
        }
        [STAThread]
        static int Main(){
            File.WriteAllText(log,"DiskLens native integration"+Environment.NewLine);
            try{
                AppContext.SetSwitch("Switch.System.IO.UseLegacyPathHandling",false);
                AppContext.SetSwitch("Switch.System.IO.BlockLongPaths",false);
                dir=Path.Combine(Path.GetTempPath(),"DiskLens-test-"+Guid.NewGuid().ToString("N"),"サンプル");
                Directory.CreateDirectory(dir);
                EstimateChecks();
                Engine();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                window=new Lens(updates:new GitHubUpdates(updates));
                var initialSize=window.Size;
                window.Size=new Size(initialSize.Width+50,initialSize.Height+50);
                Require(window.Size==initialSize&&window.MinimumSize==initialSize&&window.MaximumSize==initialSize&&
                    !window.MaximizeBox&&window.MinimizeBox&&window.FormBorderStyle==FormBorderStyle.FixedSingle,
                    "fixed initial window with minimize and no maximize");
                // Simulate smaller displays in the remaining layout tests.
                window.MaximumSize=Size.Empty;
                window.MinimumSize=new Size(540,495);
                window.ShowInTaskbar=false;
                window.Opacity=0;
                window.StartPosition=FormStartPosition.Manual;
                window.Location=new Point(-4500,-3000);
                window.ClientSize=new Size(1060,732);
                window.Shown+=async delegate{
                    try{await TestWindow();result=0;Log("ALL PASSED");}
                    catch(Exception ex){Log(ex.ToString());}
                    finally{window.Close();}
                };
                Application.Run(window);
            }catch(Exception ex){Log(ex.ToString());}
            finally{
                if(!String.IsNullOrEmpty(dir)){
                    string tmp=Path.GetDirectoryName(Path.GetFullPath(dir));
                    if(Path.GetDirectoryName(tmp).TrimEnd('\\')==Path.GetTempPath().TrimEnd('\\')&&Path.GetFileName(tmp).StartsWith("DiskLens-test-")&&Directory.Exists(tmp))Directory.Delete(tmp,true);
                }
            }
            return result;
        }
    }
}
