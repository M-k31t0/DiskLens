using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace DiskLens {
    [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IOperations {
        void Advise(IRecycleGuard sink,out uint cookie);
        void Unadvise(uint cookie);
        void SetOperationFlags(uint flags);
        void SetProgressMessage(IntPtr msg);
        void SetProgressDialog(IntPtr progress);
        void SetProperties(IntPtr props);
        void SetOwnerWindow(IntPtr hwnd);
        void ApplyPropertiesToItem(IntPtr p);
        void ApplyPropertiesToItems(IntPtr p);
        void RenameItem(IntPtr p,IntPtr name,IntPtr sink);
        void RenameItems(IntPtr p,IntPtr name);
        void MoveItem(IntPtr p,IntPtr to,IntPtr name,IntPtr sink);
        void MoveItems(IntPtr p,IntPtr to);
        void CopyItem(IntPtr p,IntPtr to,IntPtr name,IntPtr sink);
        void CopyItems(IntPtr p,IntPtr to);
        void DeleteItem(IntPtr item,IntPtr sink);
        void DeleteItems(IntPtr p);
        void NewItem(IntPtr to,uint attr,IntPtr name,IntPtr template,IntPtr sink);
        void PerformOperations();
        void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
    }
    [ComVisible(true),Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IRecycleGuard {
        void StartOperations();
        void FinishOperations(int hr);
        void PreRenameItem(uint flags,IntPtr item,IntPtr name);
        void PostRenameItem(uint flags,IntPtr item,IntPtr name,int hr,IntPtr result);
        void PreMoveItem(uint flags,IntPtr item,IntPtr dest,IntPtr name);
        void PostMoveItem(uint flags,IntPtr item,IntPtr dest,IntPtr name,int hr,IntPtr result);
        void PreCopyItem(uint flags,IntPtr item,IntPtr dest,IntPtr name);
        void PostCopyItem(uint flags,IntPtr item,IntPtr dest,IntPtr name,int hr,IntPtr result);
        [PreserveSig] int PreDeleteItem(uint flags,IntPtr item);
        void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr result);
        void PreNewItem(uint flags,IntPtr dest,IntPtr name);
        void PostNewItem(uint flags,IntPtr dest,IntPtr name,IntPtr template,uint attrs,int hr,IntPtr result);
        void UpdateProgress(uint total,uint done);
        void ResetTimer();
        void PauseTimer();
        void ResumeTimer();
    }
    [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
    public sealed class RecycleGuard : IRecycleGuard {
        internal bool Refused,Failed;
        public void StartOperations(){}
        public void FinishOperations(int hr){Failed|=hr<0;}
        public void PreRenameItem(uint f,IntPtr i,IntPtr n){}
        public void PostRenameItem(uint f,IntPtr i,IntPtr n,int hr,IntPtr r){}
        public void PreMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n){}
        public void PostMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r){}
        public void PreCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n){}
        public void PostCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r){}
        public int PreDeleteItem(uint flags,IntPtr item){
            if((flags&0x80)!=0)return 0;
            Refused=true;return unchecked((int)0x80004004);
        }
        public void PostDeleteItem(uint f,IntPtr i,int hr,IntPtr r){Failed|=hr<0;}
        public void PreNewItem(uint f,IntPtr d,IntPtr n){}
        public void PostNewItem(uint f,IntPtr d,IntPtr n,IntPtr t,uint a,int hr,IntPtr r){}
        public void UpdateProgress(uint t,uint d){}
        public void ResetTimer(){}
        public void PauseTimer(){}
        public void ResumeTimer(){}
    }
    internal static class Shell {
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
        static extern void SHCreateItemFromParsingName(string path,IntPtr bc,ref Guid iid,out IntPtr item);
        [DllImport("shell32.dll",CharSet=CharSet.Unicode)]
        static extern IntPtr ILCreateFromPathW(string path);
        [DllImport("shell32.dll")]
        static extern int SHOpenFolderAndSelectItems(IntPtr id,uint count,IntPtr items,uint flags);
        public static void Reveal(string path){
            if(!NativeFiles.AccessibleChain(path))throw new IOException("項目を開けません。再スキャンしてください。");
            var pidl=ILCreateFromPathW(path);
            if(pidl==IntPtr.Zero)throw new IOException("エクスプローラーで表示できません。");
            try{Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(pidl,0,IntPtr.Zero,0));}
            finally{Marshal.FreeCoTaskMem(pidl);}
        }
        // Queue only individually reviewed, local, unchanged entries. No permanent-delete fallback.
        public static bool Recycle(IntPtr owner,IList<Entry> items){
            if(items.Count==0)return false;
            var cls=new Guid("3AD05575-8857-4850-9277-11B85BDB8E09");
            var iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            var op=(IOperations)Activator.CreateInstance(Type.GetTypeFromCLSID(cls,true));
            var guard=new RecycleGuard();
            try{
                op.SetOwnerWindow(owner);
                // RECYCLEONDELETE | ADDUNDORECORD | WANTNUKEWARNING | NO_CONNECTED_ELEMENTS | EARLYFAILURE | NOERRORUI
                op.SetOperationFlags(0x00080000|0x20000000|0x4000|0x2000|0x00100000|0x0400);
                uint cookie;
                op.Advise(guard,out cookie);
                try{
                    foreach(var e in items){
                        if(!e.CanStage || !NativeFiles.AccessibleChain(e.Full))return false;
                        IntPtr item;
                        SHCreateItemFromParsingName(e.Full,IntPtr.Zero,ref iid,out item);
                        try{op.DeleteItem(item,IntPtr.Zero);}
                        finally{Marshal.Release(item);}
                    }
                    op.PerformOperations();
                    bool aborted;op.GetAnyOperationsAborted(out aborted);
                    return !guard.Refused&&!guard.Failed&&!aborted;
                }finally{op.Unadvise(cookie);}
            }finally{Marshal.FinalReleaseComObject(op);GC.KeepAlive(guard);}
        }
        public static bool Confirm(Form owner,IList<Entry> selected){
            using(var dialog=new Form()){
                dialog.Text="DiskLens  —  ごみ箱に移動";
                dialog.StartPosition=FormStartPosition.CenterParent;
                dialog.Font=new System.Drawing.Font("Yu Gothic UI",10);
                dialog.ClientSize=new System.Drawing.Size(640,370);
                dialog.FormBorderStyle=FormBorderStyle.FixedDialog;dialog.MinimizeBox=false;dialog.MaximizeBox=false;
                dialog.ShowInTaskbar=false;
                var list=new TextBox{Multiline=true,ReadOnly=true,WordWrap=false,ScrollBars=ScrollBars.Both,BackColor=System.Drawing.SystemColors.Window};
                list.SetBounds(20,61,600,174);
                var lines=new List<string>();
                int count=0;
                foreach(var item in selected){lines.Add((item.IsDir?"[フォルダー]  ":"[ファイル]  ")+item.Full);count+=item.Count;}
                list.Lines=lines.ToArray();
                var title=new Label{Text=selected.Count+" 項目をごみ箱に移動しますか？（ファイル合計 "+count.ToString("N0")+" 件）",AutoSize=true};
                title.SetBounds(20,21,600,30);
                var info=new Label{Text="フォルダーは中身も移動します。同期中の場所では他の端末にも反映される場合があります。"+Environment.NewLine+"空き容量の増加は、ごみ箱を空にした後に反映されます。"};
                info.SetBounds(20,244,600,55);
                var cancel=new Button{Text="キャンセル",DialogResult=DialogResult.Cancel};
                var accept=new Button{Text="ごみ箱に移動",DialogResult=DialogResult.OK};
                cancel.SetBounds(352,313,125,36);accept.SetBounds(490,313,130,36);
                dialog.Controls.AddRange(new Control[]{cancel,accept,list,title,info});
                dialog.AcceptButton=cancel;dialog.CancelButton=cancel;
                return dialog.ShowDialog(owner)==DialogResult.OK;
            }
        }
    }
}
