using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace DiskLens {
    internal partial class Lens {
        readonly GitHubUpdates updater;
        System.Windows.Forms.Timer updateTimer;
        CancellationTokenSource checking,download;
        UpdateOffer offer;

        void SendUpdate(string status,string text="",int percent=0){
            Send(new{type="update",status=status,text=text,percent=percent,
                current=UpdatePackage.Current.ToString(),installed=UpdateInstall.Installed,
                latest=offer==null?"":offer.Version.ToString(),bytes=offer==null?0:offer.Size});
        }
        async void StartUpdates(){
            if(updater==null||updateTimer!=null)return;
            updateTimer=new System.Windows.Forms.Timer{Interval=6*60*60*1000};
            updateTimer.Tick+=async (s,e)=>await CheckForUpdate(true);
            updateTimer.Start();
            await CheckForUpdate(true);
        }
        void StopUpdates(){
            if(updateTimer!=null){updateTimer.Dispose();updateTimer=null;}
            if(checking!=null)checking.Cancel();
            if(download!=null)download.Cancel();
            if(updater!=null)updater.Dispose();
        }
        async Task CheckForUpdate(bool automatic){
            if(closing||updater==null||checking!=null||download!=null)return;
            checking=new CancellationTokenSource();
            var token=checking.Token;
            if(offer==null||!automatic)SendUpdate("checking");
            try{
                var latest=await Task.Run(async ()=>{
                    if(automatic)UpdatePackage.CleanOldDownloads();
                    return await updater.Check(token).ConfigureAwait(false);
                },token);
                if(closing)return;
                offer=latest;
                SendUpdate(offer==null?"current":"available");
            }catch(Exception ex){
                if(!closing){
                    offer=null;
                    SendUpdate("error",ex is UpdateLimitException?"GitHub の利用制限に達しました。しばらくしてから再確認してください。":
                        ex is InvalidDataException?"更新の配布情報を確認できません。時間をおいて再確認してください。":
                        "GitHub に接続できません。通信環境を確認してください。");
                }
            }finally{checking.Dispose();checking=null;}
        }
        async Task ApplyUpdate(string requested){
            if(closing||updater==null||download!=null||offer==null||requested!=offer.Version.ToString())return;
            if(checking!=null){SendUpdate("available","確認が完了してからもう一度お試しください。");return;}
            if(busy){SendUpdate("available","スキャンや整理が完了してから更新できます。");return;}
            if(state!=null&&state.Staged.Count>0){SendUpdate("available","整理リストに項目が残っています。リストを空にしてから更新してください。");return;}
            string folder=null;
            var source=new CancellationTokenSource();
            download=source;
            SendUpdate("downloading");
            try{
                if(UpdateInstall.OtherInstance()){
                    SendUpdate("available","ほかの DiskLens を閉じてから更新してください。");
                    return;
                }
                var ui=SynchronizationContext.Current;
                Action<int> progress=value=>ui.Post(unused=>{
                    if(download==source&&!closing&&!source.IsCancellationRequested)SendUpdate("downloading","",value);
                },null);
                var selected=offer;
                folder=await Task.Run(()=>updater.Download(selected,progress,source.Token));
                await PendingSave;
                source.Token.ThrowIfCancellationRequested();
                if(closing)return;
                UpdateInstall.HandOff(folder,selected.Version);
                folder=null;
                SendUpdate("installing");
                Close();
            }catch(OperationCanceledException){
                if(!closing)SendUpdate("available","ダウンロードを中止しました。");
            }catch(Exception ex){
                if(!closing)SendUpdate("error",ex is InvalidDataException?
                    "更新ファイルを検証できなかったため、インストールを中止しました。":
                    "更新を準備できませんでした。通信環境と空き容量を確認してください。");
            }finally{
                if(folder!=null)UpdatePackage.Clear(folder);
                download=null;source.Dispose();
            }
        }
    }
}
