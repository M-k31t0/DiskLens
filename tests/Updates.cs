using System;
using System.IO;
using System.Text;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DiskLens {
    internal static partial class Checks {
        static readonly MockGitHub updates=new MockGitHub();
        sealed class MockGitHub:HttpMessageHandler {
            internal string Mode="current";
            internal int Checks,Signatures,Packages;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct){
                if(req.RequestUri.AbsoluteUri==GitHubUpdates.Endpoint){
                    Checks++;
                    if(Mode=="offline")throw new HttpRequestException();
                    if(Mode=="limit")return new HttpResponseMessage((HttpStatusCode)429);
                    var text=Mode=="current"?Release("v"+UpdatePackage.Current):Release("v5.10.0");
                    return new HttpResponseMessage(HttpStatusCode.OK){Content=new StringContent(text)};
                }
                if(req.RequestUri.AbsoluteUri.EndsWith(".sig",StringComparison.Ordinal)){
                    Signatures++;
                    if(Mode=="slow")await Task.Delay(10000,ct);
                    if(Mode=="redirect")return new HttpResponseMessage(HttpStatusCode.Redirect){
                        Headers={Location=new Uri("https://malicious.invalid/file")}};
                    return new HttpResponseMessage(HttpStatusCode.OK){Content=new ByteArrayContent(new byte[UpdatePackage.SignatureSize])};
                }
                Packages++;
                throw new InvalidOperationException("Unverified package requested");
            }
        }
        static string Release(string tag,bool pre=false,bool draft=false){
            string url=GitHubUpdates.Releases+"/download/"+tag+"/"+UpdatePackage.Name;
            return new JavaScriptSerializer().Serialize(new{tag_name=tag,draft=draft,prerelease=pre,assets=new object[]{
                new{name=UpdatePackage.Name,state="uploaded",size=500000,browser_download_url=url,digest="sha256:"+new string('a',64)},
                new{name=UpdatePackage.Name+".sig",state="uploaded",size=384,browser_download_url=url+".sig"}
            }});
        }
        static async Task UpdateChecks(){
            var current=new Version(5,9,0);
            var valid=Release("v5.10.0");
            Require(GitHubUpdates.Parse(valid,current).Version==new Version(5,10,0),"numeric release ordering");
            Require(GitHubUpdates.Parse(Release("v5.9.0"),current)==null&&GitHubUpdates.Parse(Release("v5.8.0"),current)==null,"no reinstall or downgrade");
            Require(GitHubUpdates.Parse(Release("v5.10.0",true),current)==null&&GitHubUpdates.Parse(Release("v5.10.0",false,true),current)==null,"previews and drafts ignored");
            foreach(var bad in new[]{Release("v5.10.0-beta"),Release("v5.10.0/evil"),valid.Replace("sha256:","MD5:"),valid.Replace("500000","1000000000"),valid.Replace(".sig",".bad"),valid.Replace("https://github.com/","https://example.com/")}){
                bool rejected=false;
                try{GitHubUpdates.Parse(bad,current);}catch(InvalidDataException){rejected=true;}
                Require(rejected,"invalid release rejected");
            }
            await Wait("!document.querySelector('.dl-update').hidden&&document.querySelector('#dl-update-title').textContent.includes('最新バージョン')");
            Require(updates.Checks==1,"automatic check on startup");
            await Hit(".dl-update");
            await Wait("document.querySelector('#dl-updates').open");
            Require(await JS("document.querySelector('#dl-update-message').hidden&&!document.querySelector('#dl-update-message').textContent")=="true","current version hides extra copy");
            await Shot("updates-current");
            var sizes=await JS("[...document.querySelectorAll('.dl-update-actions button')].map(b=>[b.offsetWidth,b.offsetHeight])");
            Require(await JS("(()=>{const [a,b]=document.querySelectorAll('.dl-update-actions button');return a.offsetWidth===b.offsetWidth&&a.offsetHeight===b.offsetHeight&&a.offsetHeight>=40})()")=="true","equal update buttons "+sizes);
            updates.Mode="offline";
            await Hit("#dl-update-go");
            await Wait("document.querySelector('#dl-update-message').textContent.includes('接続')");
            updates.Mode="limit";
            await Hit("#dl-update-go");
            await Wait("document.querySelector('#dl-update-message').textContent.includes('利用制限')");
            updates.Mode="slow";
            await Hit("#dl-update-go");
            await Wait("document.querySelector('.dl-update.dl-new')");
            Require(updates.Signatures==0&&updates.Packages==0,"checking never downloads an installer");
            await Hit("#dl-update-go");
            await Wait("!document.querySelector('#dl-update-progress').hidden");
            await Hit("#dl-update-later");
            await Wait("document.querySelector('#dl-update-message').textContent.includes('中止')");
            foreach(string mode in new[]{"redirect","forged"}){
                updates.Mode=mode;
                await Hit("#dl-update-go");
                await Wait("document.querySelector('#dl-update-message').textContent.includes('検証')");
                Require(updates.Packages==0,"untrusted update blocked: "+mode);
                await Hit("#dl-update-go");
                await Wait("document.querySelector('.dl-update.dl-new')");
            }
            await Hit("#dl-update-later");
            Require(await JS("!document.querySelector('#dl-updates').open&&!!document.querySelector('.dl-start')")=="true","normal UI after failed download");
        }
    }
}
