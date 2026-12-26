using System;
using System.IO;
using System.Collections.Generic;

namespace DiskLens {
    internal enum Suggestion : byte { None, Temporary, Cache, Log, Crash, Partial, Installer, Archive }
    internal enum Format { Other,Video,Photo,Sound,Document,Archive,Code,Program,Setup,Temp,Image,Design,Font,Log,Model,Data,End }
    internal enum Area { Ordinary, Windows, Programs, AppData, Temp, Browser, Protected, Source, Cloud, Profile, Downloads, Pictures, Desktop, Documents, Videos, Music, Backup, SystemData, UserBase, Library }
    internal static class Captions {
        static readonly Dictionary<string,Format> types=new Dictionary<string,Format>(StringComparer.OrdinalIgnoreCase);
        static readonly string[] labels={"その他","動画","写真・画像","音声","文書","圧縮ファイル","ソースコード","アプリの部品","インストーラー","一時ファイル","ディスクイメージ","制作データ","フォント","ログ","AIモデル","データベース"};
        static readonly string[] purposes={
            "用途を特定できないファイル","映像や画面録画","写真や画像","音楽や録音","文書や表、プレゼン資料","複数のファイルをまとめた書庫","プログラムや設定のソース","アプリの実行や動作に使うファイル","ソフトのセットアップ用ファイル","作業途中のデータに使われる形式","ディスクや仮想環境のイメージ","編集可能な制作データ","文字の表示に使うフォント","アプリの動作記録","AIモデルや学習済みパラメーター","データベースやメールの保存ファイル"
        };
        static readonly string[] caution={
            "名前や形式だけでは判断できません。エクスプローラーで保存場所と作成元を確認してください。",
            "動画編集で参照中の素材や、撮り直せない映像が含まれる場合があります。原本とバックアップを確認してください。",
            "撮影した写真や編集用の原本かもしれません。別の場所にコピーがあるか確認してください。",
            "録音の原本や、制作中の作品から参照する音源が含まれることがあります。",
            "自分で作成した資料が含まれる可能性があります。内容とバックアップを確認してください。",
            "展開した内容がすべて残っているか、再入手できるかを確認してください。",
            "編集中のコードや設定が含まれることがあります。未保存の変更とバックアップを確認してください。",
            "削除するとソフトが動作しなくなることがあります。不要な場合はアプリの管理画面を使ってください。",
            "再インストールの際に必要になることがあります。再入手できるか確認してください。",
            "作業中や復元用のファイルの可能性があります。作成元のアプリで不要か確認してください。",
            "仮想マシンや復元用の原本の可能性があります。利用中の環境とバックアップを確認してください。",
            "完成品から復元できないレイヤーや編集履歴が含まれることがあります。",
            "書類のレイアウトや文字の表示が変わることがあります。利用中のアプリを確認してください。",
            "不具合の調査に必要な場合があります。保管期限を確認してください。",
            "利用中のツールや学習作業が参照していないか、再入手や復元ができるか確認してください。",
            "アプリ内の履歴や作業データが含まれる場合があります。作成元でバックアップを確認してください。"
        };
        static string Env(string name){return Environment.GetEnvironmentVariable(name)??"";}
        static string Special(Environment.SpecialFolder which){return Environment.GetFolderPath(which);}
        static readonly string profile=Special(Environment.SpecialFolder.UserProfile);
        static readonly string local=Special(Environment.SpecialFolder.LocalApplicationData);
        static readonly string temp=Path.GetTempPath().TrimEnd('\\');
        static readonly string appHome=AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\');
        static readonly string store=Path.Combine(local,"DiskLens");
        static readonly Dictionary<string,Area> known=new Dictionary<string,Area>(StringComparer.OrdinalIgnoreCase);
        static void Pin(string path,Area area){if(!String.IsNullOrEmpty(path)&&path.Length>3)known[path.TrimEnd('\\')]=area;}
#if DISKLENS_TESTS
        internal static void TestDownloads(string path){Pin(path,Area.Downloads);}
#endif
        static void Register(Format format,string list){foreach(string ext in list.Split(' '))types["."+ext]=format;}
        static Captions(){
            Register(Format.Video,"mp4 m4v mov mkv wmv avi webm mpg mpeg mts m2ts flv 3gp r3d braw");
            Register(Format.Sound,"wav flac m4a aac mp3 wma ogg opus aiff m4b");
            Register(Format.Photo,"jpg jpeg png gif bmp tiff tif heic heif webp avif raw cr2 cr3 dng arw nef raf svg ico");
            Register(Format.Document,"pdf txt rtf doc docx docm xls xlsx ppt pptx csv odt ods epub md pages numbers key");
            Register(Format.Archive,"zip rar 7z tar gz xz bz2 tgz cab lzh zst");
            Register(Format.Program,"exe dll sys ocx drv mui appx msix jar cpl pak dat");
            Register(Format.Setup,"msi msu msp appxbundle msixbundle");
            Register(Format.Temp,"tmp temp crdownload part partial");
            Register(Format.Code,"cs cpp c h rs py js mjs jsx ts tsx json css html java go rb php swift ps1 toml xml ini yaml yml sql ipynb");
            Register(Format.Image,"vhd vhdx iso vmdk img vdi qcow2");
            Register(Format.Design,"psd psb ai aep prproj blend clip indd dwg kra fig afdesign drp c4d");
            Register(Format.Font,"ttf otf woff woff2");Register(Format.Log,"log etl dmp");
            Register(Format.Model,"gguf safetensors onnx ckpt tflite");
            Register(Format.Data,"db sqlite sqlite3 mdb accdb pst ost db3");
            Pin(profile,Area.Profile);Pin(Path.Combine(profile,"Downloads"),Area.Downloads);
            Pin(Special(Environment.SpecialFolder.DesktopDirectory),Area.Desktop);
            Pin(Special(Environment.SpecialFolder.MyVideos),Area.Videos);
            Pin(Special(Environment.SpecialFolder.MyDocuments),Area.Documents);
            Pin(Special(Environment.SpecialFolder.MyMusic),Area.Music);
            Pin(Special(Environment.SpecialFolder.MyPictures),Area.Pictures);
            Pin(Path.Combine(profile,"AppData"),Area.AppData);
            Pin(local,Area.AppData);Pin(Special(Environment.SpecialFolder.ApplicationData),Area.AppData);
            Pin(Special(Environment.SpecialFolder.Windows),Area.Windows);
            Pin(Special(Environment.SpecialFolder.ProgramFiles),Area.Programs);
            Pin(Special(Environment.SpecialFolder.ProgramFilesX86),Area.Programs);
            Pin(Special(Environment.SpecialFolder.CommonApplicationData),Area.SystemData);
            Pin(Env("OneDrive"),Area.Cloud);Pin(Env("OneDriveConsumer"),Area.Cloud);Pin(Env("OneDriveCommercial"),Area.Cloud);
            if(temp.StartsWith(local+@"\",StringComparison.OrdinalIgnoreCase))Pin(temp,Area.Temp);
            Pin(appHome,Area.Protected);Pin(store,Area.Protected);
        }
        static bool Equal(string x,string y){return String.Equals(x,y,StringComparison.OrdinalIgnoreCase);}
        public static Format TypeOf(string name){
            int dot=name.LastIndexOf('.');
            if(dot<0||name.Length-dot>13)return Format.Other;
            Format f;
            if(!types.TryGetValue(name.Substring(dot),out f))return Format.Other;
            if(f==Format.Program&&name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)&&
              (name.IndexOf("setup",StringComparison.OrdinalIgnoreCase)>=0||name.IndexOf("install",StringComparison.OrdinalIgnoreCase)>=0))return Format.Setup;
            return f;
        }
        static bool Structural(Area a){
            return a==Area.Windows||a==Area.Programs||a==Area.SystemData||a==Area.Source||a==Area.Cloud||a==Area.Protected||a==Area.Backup||a==Area.Library;
        }
        public static Area ResolveRoot(string path){
            Area a=Area.Ordinary; string p=path.Substring(0,3);
            foreach(var name in path.Substring(3).Split(new[]{'\\'},StringSplitOptions.RemoveEmptyEntries)){
                p=Path.Combine(p,name);a=Resolve(p,name,a);
            }
            return a;
        }
        public static Area Resolve(string path,string name,Area inherited){
            if(Structural(inherited))return inherited;
            Area a;
            if(known.TryGetValue(path,out a))return a;
            string s=name.ToLowerInvariant();
            if(path.Length==name.Length+3){
                switch(s){
                  case "windows":case "windows.old":case "boot":case "efi":case "recovery":return Area.Windows;
                  case "program files":case "program files (x86)":case "windowsapps":case "xboxgames":return Area.Programs;
                  case "programdata":case "$recycle.bin":case "system volume information":case "config.msi":case "msocache":return Area.SystemData;
                  case "users":return Area.UserBase;
                }
            }
            if(s==".git"||s==".svn"||s==".hg"||s=="node_modules"||s==".venv"||s==".gradle"||s==".nuget")return Area.Source;
            if(s==".ssh"||s==".aws"||s==".gnupg"||s==".azure"||s==".kube"||s==".codex"||s==".config")return Area.Protected;
            if(s=="steamapps"||s=="epic games")return Area.Library;
            if(s=="windowsimagebackup"||s=="filehistory"||s=="backup"||s=="backups")return Area.Backup;
            if(s=="onedrive"||s.StartsWith("onedrive - ")||s=="dropbox"||s=="google drive"||s=="icloud drive")return Area.Cloud;
            if(inherited==Area.UserBase)return Area.Profile;
            if(s=="appdata"&&inherited==Area.Profile)return Area.AppData;
            if(inherited==Area.AppData){
                if(s=="cache"||s=="code cache"||s=="gpucache"||s=="cache2"){
                    if(path.StartsWith(local+@"\Google\Chrome\User Data\",StringComparison.OrdinalIgnoreCase)||
                       path.StartsWith(local+@"\Microsoft\Edge\User Data\",StringComparison.OrdinalIgnoreCase)||
                       path.StartsWith(local+@"\Mozilla\Firefox\Profiles\",StringComparison.OrdinalIgnoreCase))return Area.Browser;
                }
                return Area.AppData;
            }
            if(inherited==Area.Temp||inherited==Area.Browser)return inherited;
            return Area.Ordinary;
        }
        public static bool Locked(Entry n,string full){
            if((n.Attr&(FileAttributes.System|FileAttributes.Hidden|FileAttributes.ReadOnly|FileAttributes.Encrypted))!=0)return true;
            if(Structural(n.Area)||n.Area==Area.AppData||n.Area==Area.Browser)return true;
            if(n.IsDir){
                if(n.Area!=Area.Ordinary&&n.Area!=Area.Temp)return true;
                if(Equal(full,temp)||Equal(full,appHome)||Equal(full,store))return true;
            }else{
                if(n.Parent!=null&&n.Parent.Parent==null&&n.Parent.Name.Length==3)return true;
                if(n.Name.EndsWith(".sys",StringComparison.OrdinalIgnoreCase)||n.Name.EndsWith(".dll",StringComparison.OrdinalIgnoreCase)||
                   n.Name.EndsWith(".pfx",StringComparison.OrdinalIgnoreCase)||n.Name.EndsWith(".key",StringComparison.OrdinalIgnoreCase)||
                   n.Name.EndsWith(".pem",StringComparison.OrdinalIgnoreCase)||n.Name.StartsWith("NTUSER.",StringComparison.OrdinalIgnoreCase))return true;
            }
            return n.Name.StartsWith(".",StringComparison.Ordinal);
        }
        // Only consider unprotected files. Downloads applies to direct children
        // of the user's known folder, never an arbitrary folder named Downloads.
        public static Suggestion Suggest(Entry n){
            if(n.IsDir||n.Block||n.Size<=0||n.Stamp<=0)return Suggestion.None;
            int dot=n.Name.LastIndexOf('.');
            if(dot<=0||n.Name.Length-dot>13)return Suggestion.None;
            string ext=n.Name.Substring(dot).ToLowerInvariant();
            if(n.Area==Area.Temp){
                switch(ext){
                    case ".tmp":case ".temp":return Suggestion.Temporary;
                    case ".cache":return Suggestion.Cache;
                    case ".log":case ".etl":return Suggestion.Log;
                    case ".dmp":return Suggestion.Crash;
                }
            }else if(n.Area==Area.Downloads){
                switch(ext){
                    case ".crdownload":case ".part":case ".partial":return Suggestion.Partial;
                    case ".msi":case ".msix":case ".msixbundle":case ".appx":case ".appxbundle":return Suggestion.Installer;
                    case ".exe":
                        if(n.Format==Format.Setup&&n.Name.IndexOf("uninstall",StringComparison.OrdinalIgnoreCase)<0)return Suggestion.Installer;
                        break;
                    case ".zip":case ".7z":case ".rar":case ".tgz":return Suggestion.Archive;
                    case ".gz":if(n.Name.EndsWith(".tar.gz",StringComparison.OrdinalIgnoreCase))return Suggestion.Archive;break;
                }
            }
            return Suggestion.None;
        }
        public static int Group(Suggestion suggestion){
            switch(suggestion){
                case Suggestion.Temporary:case Suggestion.Cache:return 1;
                case Suggestion.Log:case Suggestion.Crash:return 2;
                case Suggestion.Partial:case Suggestion.Installer:case Suggestion.Archive:return 3;
                default:return 0;
            }
        }
        public static string[] Describe(Entry n){
            string tip=null,detail=null;
            switch(n.Area){
                case Area.Windows: tip="Windows の起動・更新・復元用";detail="システムが管理する領域です。不要な更新ファイルは Windows のストレージ設定で確認してください。";break;
                case Area.Programs:case Area.Library:tip="インストール済みのアプリやゲーム";detail="動作や修復に必要なファイルです。空きを増やすにはアプリのアンインストール機能を使ってください。";break;
                case Area.SystemData:tip="Windows やアプリの管理データ";detail="複数のユーザーやシステム機能が利用する保存場所のため、直接削除できません。";break;
                case Area.Browser:tip="ブラウザーのキャッシュ";detail="表示を速くする一時データです。ブラウザーの設定からキャッシュだけを消去してください。";break;
                case Area.AppData:tip="アプリの設定・保存データ";detail="アカウント情報やセーブデータが含まれる場合があります。アプリ側で管理してください。";break;
                case Area.Cloud:tip="同期フォルダーの可能性";detail="削除がクラウドや他の端末に反映されるおそれがあるため保護しています。";break;
                case Area.Source:
                    tip=Equal(n.Name,"node_modules")?"JavaScript の依存パッケージ":Equal(n.Name,".git")?"Git の変更履歴と設定":Equal(n.Name,".venv")?"Python の仮想環境":"開発ツールの履歴・依存関係・実行環境";
                    detail="プロジェクトや開発ツールが管理します。履歴を失ったりビルドできなくなるおそれがあります。";break;
                case Area.Backup:tip="バックアップの可能性";detail="復元に必要なデータが含まれる可能性があります。作成元の機能で整理してください。";break;
                case Area.Protected:tip="アプリの管理領域や個人設定";detail="設定や認証情報などを保護するため、直接の整理は無効です。";break;
                case Area.UserBase:tip="この PC のユーザーデータ";break;
                case Area.Profile:if(n.IsDir)tip="ユーザーの個人フォルダー";break;
                case Area.Downloads:if(n.IsDir)tip="ダウンロードしたファイル";break;
                case Area.Pictures:if(n.IsDir)tip="写真と画像の保存場所";break;
                case Area.Desktop:if(n.IsDir)tip="デスクトップの項目";break;
                case Area.Music:if(n.IsDir)tip="音声や音楽の保存場所";break;
                case Area.Videos:if(n.IsDir)tip="動画や画面録画の保存場所";break;
                case Area.Documents:if(n.IsDir)tip="作成した文書やアプリの保存先";break;
                case Area.Temp:if(n.IsDir&&n.Share<50)tip="一時作業用の保存場所";break;
            }
            int f=(int)n.Format;
            string stats=n.IsDir&&n.Share>=50&&n.Format!=Format.Other?labels[f]+"が容量の"+n.Share+"%":"";
            if(n.CanBatch){
                tip="30日以上前の一時ファイル";
                detail="ユーザーの一時フォルダー内にあり、拡張子は "+Path.GetExtension(n.Name)+" です。最終更新から30日以上経っています。使用中や復元用でないか確認してください。";
            }else if(tip==null){
                if(!n.IsDir)tip=purposes[f];
                else if(n.Count==0)tip=n.Incomplete?"一部を読み取れないフォルダー":"ファイルのないフォルダー";
                else tip=stats!=""?stats:"複数の形式または不明な用途";
            }
            if(detail==null){
                if(n.IsDir&&n.Count==0)detail="空のフォルダーもアプリが使う場合があります。保存場所を確認してください。";
                else if(n.IsDir&&stats=="")detail="ファイルの種類から主な用途を判断できません。中身を確認してください。";
                else detail=caution[f];
            }
            if(stats!=""&&tip!=stats)detail=stats+"を占めます。"+detail;
            if(n.Block&&n.Full.Length>247)detail+=" パスが長いため、このアプリでは整理できません。";
            else if(n.Incomplete)detail+=" 一部を集計できないため、フォルダー全体は保護されます。";
            else if(n.GuardedChild&&!n.Block)detail+=" 保護対象を含むため、フォルダー全体は整理できません。";
            else if(n.Block&&!Structural(n.Area)&&n.Area!=Area.AppData&&n.Area!=Area.Browser)detail+=" 保存場所や属性により保護されています。";
            return new[]{tip,detail};
        }
    }
}
