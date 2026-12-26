using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;

namespace DiskLens {
    internal sealed class Query {
        public string action {get;set;}
        public string drive {get;set;}
        public string token {get;set;}
        public string mode {get;set;}
        public string filter {get;set;}
        public int id {get;set;}
        public int sort {get;set;}
        public int page {get;set;}
        public int group {get;set;}
        public int[] ids {get;set;}
    }
    internal sealed class Presentation {
        public DiskIndex Index;
        public List<Entry> Staged=new List<Entry>();
        public const int PerPage=50;
        public Presentation(DiskIndex index){Index=index;}
        public static object DriveData(DriveInfo drive){
            string label=drive.VolumeLabel;
            var key=drive.Name.Substring(0,2);
            return new {id=drive.Name,name=(label==""?"ローカル ディスク":label)+" ("+key+")",capacity=drive.TotalSize,free=drive.TotalFreeSpace};
        }
        public static IEnumerable<DriveInfo> Drives(){
            foreach(var d in DriveInfo.GetDrives()){
                if(d.DriveType!=DriveType.Fixed&&d.DriveType!=DriveType.Removable)continue;
                bool ok=false;
                try{ok=d.IsReady&&d.TotalSize>0;}catch{}
                if(ok)yield return d;
            }
        }
        public static object[] DriveList(){
            var list=new List<object>();
            foreach(var d in Drives())try{list.Add(DriveData(d));}catch{}
            return list.ToArray();
        }
        internal static bool CanAdd(Entry n){return n.CanStage&&n.Full.Length<=247;}
        public void Toggle(int id){
            var item=Index.Get(id);
            if(Staged.Remove(item))return;
            if(!CanAdd(item))throw new InvalidOperationException("保護された項目、またはパスが長すぎる項目です。");
            if(Staged.Any(x=>x.Contains(item)||item.Contains(x)))throw new InvalidOperationException("親または中の項目が追加済みです。先にリストから外してください。");
            if(Staged.Count>=500)throw new InvalidOperationException("一度に整理できるのは500項目までです。");
            Staged.Add(item);
        }
        public void AddPage(int[] ids){
            if(ids==null||ids.Length>PerPage)return;
            var batch=ids.Distinct().Select(id=>Index.Get(id)).Where(x=>x.CanBatch&&CanAdd(x)&&!Staged.Any(p=>p.Contains(x))).ToArray();
            if(Staged.Count+batch.Length>500)throw new InvalidOperationException("一度に整理できるのは500項目までです。");
            Staged.AddRange(batch);
        }
        public object Summary(){
            var root=Index.Root;
            DriveInfo d=new DriveInfo(root.Name.Substring(0,3));
            return new {token=Index.Token,root=root.Name,skipped=Index.Skipped,files=root.Count,bytes=root.Size,free=d.TotalFreeSpace,capacity=d.TotalSize,reused=Index.ReusedFolders,
              candidateCount=Index.Candidates.Count,candidateSize=Index.Candidates.Sum(c=>c.Size),
              staged=Staged.Select(n=>n.Id).ToArray(),stagedSize=Staged.Sum(n=>n.Size)};
        }
        // Only visible folders need caption clues. Sample both large items
        // and small project markers without a second filesystem walk.
        private static object CaptionFacts(Entry e){
            if(!e.IsDir)return null;
            int total=e.Children.Count,limit=Math.Min(32,total);
            var sample=new object[limit];
            for(int i=0;i<limit;i++){
                var item=e.Children[i<24?i:total-limit+i];
                sample[i]=new object[]{item.Name,item.IsDir?-1L:item.Size};
            }
            return new {area=e.Area.ToString(),primary=e.Format.ToString(),share=e.Share,
                secondary=((Format)e.SecondFormat).ToString(),mix=e.SecondShare,sample=sample};
        }
        private object Describe(Entry e,int depth){
            var caption=Captions.Describe(e);
            string name=e.Parent==null?(e.Name.Length==3?e.Name.Substring(0,2):Path.GetFileName(e.Name)):e.Name;
            List<object> children=null;
            if(depth>0&&e.IsDir){
                children=new List<object>();
                int pos=0;
                long sub=0;
                foreach(var item in e.Children){
                    if(pos==5&&e.Children.Count>6){
                        children.Add(new {id="more"+e.Id,more=true,owner=e.Id,size=e.Size-sub,name="その他",tip=(e.Children.Count-pos).ToString("N0")+" 項目",kind="review",dir=false,can=false});
                        break;
                    }
                    children.Add(Describe(item,depth-1));sub+=item.Size;pos++;
                }
            }
            string modified=e.Stamp>0?DateTime.FromFileTimeUtc(Math.Min(e.Stamp,2650467743999999999L)).ToLocalTime().ToString("yyyy/MM/dd"):"";
            return new {id=e.Id,name=name,size=e.Size,dir=e.IsDir,kind=e.Kind,can=CanAdd(e),tip=caption[0],detail=caption[1],count=e.Count,
              path=e.Full,parent=e.Parent==null?-1:e.Parent.Id,children=children,date=modified,partial=e.Incomplete,facts=CaptionFacts(e),
              reason=e.Reason==Suggestion.None?null:e.Reason.ToString().ToLowerInvariant()};
        }
        public object View(int id){
            Entry e=Index.Get(id);
            if(!e.IsDir)throw new InvalidOperationException("フォルダーを選択してください。");
            // Use snapshot IDs, not a path supplied by the view. The trail
            // ends at the selected scan root, including for a subfolder scan.
            var ancestors=new List<object>();
            for(var parent=e.Parent;parent!=null;parent=parent.Parent){
                string name=parent.Parent==null&&parent.Name.Length>3?Path.GetFileName(parent.Name):parent.Name;
                ancestors.Add(new { id=parent.Id,name=name });
            }
            return new {type="view",info=Summary(),node=Describe(e,2),ancestors=ancestors};
        }
        public object Page(Query q){
            Entry owner=Index.Get(q.id);
            IList<Entry> list;
            if(q.mode=="basket")list=Staged;
            else if(q.mode=="safe")list=q.group==0?Index.Candidates:Index.Candidates.Where(e=>Captions.Group(e.Reason)==q.group).ToList();
            else list=owner.Children??new List<Entry>();
            int start=q.mode=="other"&&list.Count>6?5:0;
            string find=(q.filter??"").Trim();
            IEnumerable<Entry> rows=list.Skip(start);
            int count=list.Count-start;
            if(find.Length!=0){
                var matching=rows.Where(x=>x.Name.IndexOf(find,StringComparison.OrdinalIgnoreCase)>=0).ToList();
                rows=matching;count=matching.Count;
            }
            if(q.sort==1)rows=rows.OrderBy(x=>x.Name,StringComparer.CurrentCultureIgnoreCase);
            else if(q.sort==2)rows=rows.OrderBy(x=>x.Kind=="safe"?0:x.Kind=="review"?1:2).ThenByDescending(x=>x.Size);
            int page=Math.Max(0,Math.Min(q.page,(count-1)/PerPage));
            if(q.sort==0&&find.Length==0)rows=list.Skip(start+page*PerPage);
            else rows=rows.Skip(page*PerPage);
            return new {type="page",mode=q.mode,page=page,pages=(count+PerPage-1)/PerPage,total=count,
                group=q.group,groupSize=q.mode=="safe"?list.Sum(e=>e.Size):0,
                rows=rows.Take(PerPage).Select(e=>Describe(e,0)).ToArray(),info=Summary()};
        }
    }
}
