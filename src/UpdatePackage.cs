using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DiskLens {
    // The release key is independent of the GitHub account and of Authenticode.
    // Only the public modulus is in the application. The exponent is 65537.
    internal static class UpdatePackage {
        internal const string Name="DiskLens-Setup-x64.msi";
        internal const int MaxSize=64*1024*1024;
        internal const int SignatureSize=384;
        internal const string PublicModulus="6kKSSRrpZpyKGDxluV4MjFiZlhDsOHlvrcyQGpbLeetAWxQ0psDWWZz0WtMacXY25frCR+WjWiVZ+QziZTJw5XSJ5Cu1xSd2xJthetYchPB8Aq0wuAf4mF8gHCyzoaNPR3ubYGemeQOesBxY0kkMZ6cs4OXvEz5hTrrUyyYAAIU1vzVNR3xidE+1dyN//A32+RxpSfnWzpEh2j1YEidlKU1zAeA2bp9PjE8FRKdNpz+0STJZ62XEjgAsoVhXscZmHW2TCj3PfkFpQtZFJZbOsvAcrWP81muOlpthrUXa3HseASMd9enhCKagq0DZOjV4B6Ta4tXDp+xnNdI/Y/liyUNVb9DCcFFIjAZ/KgyEulXec8s27+wXkMPtwuvK7kRkLvm1b9ISEg3xx70Ej4j/j8EXABqHn+nXI9Zr00odYhB22pIRQZgIZ2I/1fmNs22WvtCU5gm452OEXVM2d7d7ftla0TR2o57qW1GOjtvaBm3suC0SfrNyM47lczzRBCEZ";
#if DISKLENS_TESTS
        // Mock downloads must never share the live updater's files or install path.
        internal static readonly string Home=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"MockUpdates");
#else
        internal static readonly string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"DiskLens");
#endif
        internal static readonly string Installation=Path.Combine(Home,@"App\DiskLens.exe");
        internal static readonly string Inbox=Path.Combine(Home,"Updates");
        internal static readonly Version Current=Version.Parse(Assembly.GetExecutingAssembly().GetName().Version.ToString(3));

        internal static Version ParseTag(string tag){
            Version v;
            if(tag==null||!Regex.IsMatch(tag,@"\Av[0-9]{1,3}\.[0-9]{1,3}\.[0-9]{1,5}\z")||
               !Version.TryParse(tag.Substring(1),out v)||"v"+v!=tag||v.Major>255||v.Minor>255||v.Build>65535)return null;
            return v;
        }
        internal static string Hash(Stream stream){
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
        }
        internal static bool Authentic(Version version,string digest,byte[] signature){
            if(version==null||digest==null||!Regex.IsMatch(digest,@"\A[0-9a-f]{64}\z")||
               signature==null||signature.Length!=SignatureSize)return false;
            var signed=Encoding.ASCII.GetBytes(Name+"\nv"+version+"\n"+digest+"\n");
            using(var rsa=new RSACng()){
                rsa.ImportParameters(new RSAParameters{Modulus=Convert.FromBase64String(PublicModulus),Exponent=new byte[]{1,0,1}});
                return rsa.VerifyData(signed,signature,HashAlgorithmName.SHA256,RSASignaturePadding.Pkcs1);
            }
        }
        internal static bool IsWorkspace(string path){
            Guid unused;
            var dir=new DirectoryInfo(path);
            return dir.Exists&&dir.Parent!=null&&String.Equals(dir.Parent.FullName,Inbox,StringComparison.OrdinalIgnoreCase)&&
                Guid.TryParseExact(dir.Name,"N",out unused)&&
                ((dir.Attributes|dir.Parent.Attributes|new DirectoryInfo(Home).Attributes)&FileAttributes.ReparsePoint)==0;
        }
        internal static void Clear(string path){
            try{
                if(!IsWorkspace(path))return;
                foreach(string file in new[]{Name,Name+".sig","DiskLens.Update.exe"})
                    File.Delete(Path.Combine(path,file));
                Directory.Delete(path,false);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
        internal static void CleanOldDownloads(){
            try{
                var folder=new DirectoryInfo(Inbox);
                if(!folder.Exists||(folder.Attributes&FileAttributes.ReparsePoint)!=0)return;
                foreach(var dir in folder.EnumerateDirectories())
                    if(dir.LastWriteTimeUtc<DateTime.UtcNow.AddDays(-1))Clear(dir.FullName);
            }catch(IOException){}catch(UnauthorizedAccessException){}
        }
    }
}
