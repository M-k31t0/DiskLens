using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace DiskLens {
    // The installed EXE and WebView DLLs must be unlocked before MSI can
    // replace them. A copy of the running EXE waits outside the install folder.
    internal static class UpdateInstall {
        internal static bool Installed {
            get{return String.Equals(Assembly.GetExecutingAssembly().Location,UpdatePackage.Installation,StringComparison.OrdinalIgnoreCase);}
        }
        internal static bool OtherInstance(){
            int thisId=Process.GetCurrentProcess().Id;
            foreach(var process in Process.GetProcessesByName("DiskLens")){
                using(process){
                    if(process.Id==thisId)continue;
                    try{
                        if(String.Equals(process.MainModule.FileName,UpdatePackage.Installation,StringComparison.OrdinalIgnoreCase))return true;
                    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
                }
            }
            return false;
        }
        internal static void HandOff(string directory,Version target){
            if(!UpdatePackage.IsWorkspace(directory)||target<=UpdatePackage.Current)throw new InvalidDataException();
            string helper=Path.Combine(directory,"DiskLens.Update.exe");
            File.Copy(Assembly.GetExecutingAssembly().Location,helper,false);
            using(var process=Process.Start(new ProcessStartInfo(helper,"--apply-update "+Process.GetCurrentProcess().Id+" v"+target){
                WorkingDirectory=directory,UseShellExecute=false
            })){
                if(process==null)throw new IOException();
            }
        }
        internal static int Run(string[] args){
            int pid;
            if(args.Length!=3||args[0]!="--apply-update"||!Int32.TryParse(args[1],out pid)||pid<=0)return 2;
            var target=UpdatePackage.ParseTag(args[2]);
            string folder=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
            if(target==null||target<=UpdatePackage.Current||!UpdatePackage.IsWorkspace(folder))return 2;
            try{
                try{
                    using(var old=Process.GetProcessById(pid)){
                        if(!old.WaitForExit(60000))throw new IOException();
                    }
                }catch(ArgumentException){} // The main window already exited.
                if(OtherInstance())throw new IOException();
                string path=Path.Combine(folder,UpdatePackage.Name);
                // Verify again after the process handoff. Keep the verified MSI
                // open read-only until Windows Installer has consumed it.
                using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                    if(file.Length>UpdatePackage.MaxSize||new FileInfo(path+".sig").Length!=UpdatePackage.SignatureSize||
                       !UpdatePackage.Authentic(target,UpdatePackage.Hash(file),File.ReadAllBytes(path+".sig")))
                        throw new InvalidDataException();
                    var start=new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),
                        "/i \""+path+"\" /passive /norestart MSIRESTARTMANAGERCONTROL=DisableShutdown"){
                        WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false
                    };
                    using(var installer=Process.Start(start)){
                        installer.WaitForExit();
                        if(installer.ExitCode==3010){
                            MessageBox.Show("更新を完了するには、Windows を再起動してください。","DiskLens");
                            return 3010;
                        }
                        if(installer.ExitCode!=0)throw new IOException();
                    }
                }
                string app=UpdatePackage.Installation;
                if(!File.Exists(app)||Version.Parse(FileVersionInfo.GetVersionInfo(app).FileVersion)<target)throw new IOException();
                Process.Start(new ProcessStartInfo(app){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(app)});
                return 0;
            }catch(Exception){
                MessageBox.Show("更新を完了できませんでした。ほかの DiskLens を閉じ、再度お試しください。必要な場合は GitHub のリリースからインストーラを取得してください。","DiskLens",MessageBoxButtons.OK,MessageBoxIcon.Warning);
                return 1;
            }
        }
    }
}
