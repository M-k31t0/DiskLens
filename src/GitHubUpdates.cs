using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace DiskLens {
    internal sealed class UpdateOffer {
        internal Version Version;
        internal int Size;
        internal string Digest;
        internal string Url {get{return GitHubUpdates.Releases+"/download/v"+Version+"/"+UpdatePackage.Name;}}
    }

    internal sealed class GitHubUpdates : IDisposable {
        internal const string Releases="https://github.com/M-k31t0/DiskLens/releases";
        internal const string Endpoint="https://api.github.com/repos/M-k31t0/DiskLens/releases/latest";
        readonly HttpClient client;
        internal GitHubUpdates(HttpMessageHandler handler=null){
            client=new HttpClient(handler??new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false});
            client.DefaultRequestHeaders.UserAgent.ParseAdd("DiskLens/"+UpdatePackage.Current);
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        }
        public void Dispose(){client.Dispose();}
        class Release {
            public string tag_name { get; set; }
            public bool? draft { get; set; }
            public bool? prerelease { get; set; }
            public Asset[] assets { get; set; }
        }
        class Asset {
            public string name { get; set; }
            public string state { get; set; }
            public string digest { get; set; }
            public string browser_download_url { get; set; }
            public long size { get; set; }
        }
        internal static UpdateOffer Parse(string json,Version current){
            var release=new JavaScriptSerializer{MaxJsonLength=1024*1024,RecursionLimit=32}.Deserialize<Release>(json);
            if(release==null||release.draft==null||release.prerelease==null)throw new InvalidDataException();
            if(release.draft.Value||release.prerelease.Value)return null;
            var version=UpdatePackage.ParseTag(release.tag_name);
            if(version==null)throw new InvalidDataException();
            if(version<=current)return null;
            var offer=new UpdateOffer{Version=version};
            var assets=release.assets??new Asset[0];
            var setup=assets.SingleOrDefault(a=>a.name==UpdatePackage.Name);
            var sig=assets.SingleOrDefault(a=>a.name==UpdatePackage.Name+".sig");
            if(setup==null||setup.state!="uploaded"||setup.size<=0||setup.size>UpdatePackage.MaxSize||
               setup.browser_download_url!=offer.Url||setup.digest==null||!Regex.IsMatch(setup.digest,@"\Asha256:[a-f0-9]{64}\z")||
               sig==null||sig.state!="uploaded"||sig.size!=UpdatePackage.SignatureSize||sig.browser_download_url!=offer.Url+".sig")
                throw new InvalidDataException("Incomplete update");
            offer.Digest=setup.digest.Substring(7);
            offer.Size=(int)setup.size;
            return offer;
        }
        // No file names, scan data or account credentials are sent to GitHub.
        internal async Task<UpdateOffer> Check(CancellationToken token){
            using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
            using(var buffer=new MemoryStream()){
                timeout.CancelAfter(15000);
                await Fetch(Endpoint,buffer,1024*1024,false,null,timeout.Token).ConfigureAwait(false);
                return Parse(Encoding.UTF8.GetString(buffer.ToArray()),UpdatePackage.Current);
            }
        }
        static bool IsAssetHost(Uri uri){
            return uri!=null&&uri.IsAbsoluteUri&&uri.Scheme=="https"&&uri.IsDefaultPort&&uri.UserInfo==""&&
                (uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com"||
                 uri.Host=="github-releases.githubusercontent.com");
        }
        async Task Fetch(string address,Stream output,int limit,bool exact,Action<int> progress,CancellationToken ct){
            var target=new Uri(address);
            for(int i=0;i<4;i++){
                using(var response=await client.GetAsync(target,HttpCompletionOption.ResponseHeadersRead,ct).ConfigureAwait(false)){
                    int status=(int)response.StatusCode;
                    if(exact&&(status==301||status==302||status==303||status==307||status==308)){
                        target=response.Headers.Location;
                        if(!IsAssetHost(target))throw new InvalidDataException();
                        continue;
                    }
                    if(status==429||status==403)throw new UpdateLimitException();
                    if(response.StatusCode!=HttpStatusCode.OK)throw new HttpRequestException();
                    var length=response.Content.Headers.ContentLength;
                    if(length.HasValue&&(length>limit||(exact&&length!=limit)))throw new InvalidDataException();
                    int total=0,previous=-1;
                    byte[] bytes=new byte[32768];
                    using(var stream=await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using(ct.Register(()=>response.Dispose())){
                        for(;;){
                            int n=await stream.ReadAsync(bytes,0,bytes.Length,ct).ConfigureAwait(false);
                            if(n==0)break;
                            if(n>limit-total)throw new InvalidDataException();
                            output.Write(bytes,0,n);
                            total+=n;
                            int percent=100*total/limit;
                            if(progress!=null&&percent!=previous){previous=percent;progress(percent);}
                        }
                    }
                    ct.ThrowIfCancellationRequested();
                    if(exact&&total!=limit)throw new InvalidDataException();
                    return;
                }
            }
            throw new InvalidDataException();
        }
        internal async Task<string> Download(UpdateOffer offer,Action<int> progress,CancellationToken token){
            string path=Path.Combine(UpdatePackage.Inbox,Guid.NewGuid().ToString("N"));
            try{
                using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(token))
                using(var signature=new MemoryStream()){
                    timeout.CancelAfter(120000);
                    await Fetch(offer.Url+".sig",signature,UpdatePackage.SignatureSize,true,null,timeout.Token).ConfigureAwait(false);
                    if(!UpdatePackage.Authentic(offer.Version,offer.Digest,signature.ToArray()))throw new InvalidDataException();
                    Directory.CreateDirectory(path);
                    if(!UpdatePackage.IsWorkspace(path))throw new IOException();
                    string msi=Path.Combine(path,UpdatePackage.Name);
                    using(var file=new FileStream(msi,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                        await Fetch(offer.Url,file,offer.Size,true,progress,timeout.Token).ConfigureAwait(false);
                        file.Position=0;
                        if(offer.Digest!=UpdatePackage.Hash(file))throw new InvalidDataException();
                    }
                    using(var file=new FileStream(msi+".sig",FileMode.CreateNew,FileAccess.Write,FileShare.None))
                        file.Write(signature.ToArray(),0,UpdatePackage.SignatureSize);
                    timeout.Token.ThrowIfCancellationRequested();
                    return path;
                }
            }catch{
                UpdatePackage.Clear(path);
                token.ThrowIfCancellationRequested();
                throw;
            }
        }
    }
    internal sealed class UpdateLimitException:Exception {}
}
