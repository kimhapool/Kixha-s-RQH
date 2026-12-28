using System.Runtime.InteropServices;

namespace Copycat;

// Bind to the filesystem's recycle operation directly. Never ask the shell
// to delete with an "allow undo if possible" option.
sealed class RecycleBin : IDisposable {
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(nint ctx,in Guid handler,in Guid iid,out ITransferSource result);
        void GetParent(out IShellItem parent);
        void GetDisplayName(uint type,[MarshalAs(UnmanagedType.LPWStr)]out string name);
    }
    [ComImport,Guid("00ADB003-BDE9-45C6-8E29-D09F9353E108"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITransferSource {
        void Advise(nint sink,out uint cookie);
        void Unadvise(uint cookie);
        void SetProperties(nint properties);
        void OpenItem(IShellItem item,uint flags,in Guid iid,out nint result);
        [PreserveSig]int MoveItem(IShellItem item,IShellItem destination,[MarshalAs(UnmanagedType.LPWStr)]string name,uint flags,out IShellItem? result);
        [PreserveSig]int RecycleItem(IShellItem item,IShellItem bin,uint flags,out IShellItem? result);
    }
    [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false)]
    static extern void SHCreateItemFromParsingName(string path,nint context,in Guid iid,out IShellItem item);
    static IShellItem Item(string path){
        SHCreateItemFromParsingName(path,0,typeof(IShellItem).GUID,out var item);
        return item;
    }
    readonly IShellItem bin;
    readonly ITransferSource source;
    public RecycleBin(string folder){
        var parent=Item(folder);
        try{
            parent.BindToHandler(0,new Guid("d5e346a1-f753-4932-b403-4574800e2498"),typeof(ITransferSource).GUID,out source);
            bin=Item("::{645FF040-5081-101B-9F08-00AA002F954E}");
        }finally{Marshal.ReleaseComObject(parent);}
    }
    // A shell ID identifies the exact deleted instance even if several
    // recycled items have the same original path. Never match by name.
    [DllImport("shell32.dll",PreserveSig=false)]
    static extern void SHGetIDListFromObject(IShellItem item,out nint list);
    [DllImport("shell32.dll")] static extern int ILGetSize(nint list);
    [DllImport("shell32.dll",PreserveSig=false)]
    static extern void SHCreateItemFromIDList(byte[] list,in Guid iid,out IShellItem item);
    static byte[] Identity(IShellItem item){
        SHGetIDListFromObject(item,out var list);
        try{
            var bytes=new byte[ILGetSize(list)];
            Marshal.Copy(list,bytes,0,bytes.Length);
            return bytes;
        }finally{Marshal.FreeCoTaskMem(list);}
    }
    public static void Validate(byte[] key){
        SHCreateItemFromIDList(key,typeof(IShellItem).GUID,out var item);
        try{
            item.GetDisplayName(0x80058000,out var path); // SIGDN_FILESYSPATH
            if(!Paths.Exists(path))throw new IOException("휴지통에서 원래 항목을 찾을 수 없습니다.");
        }finally{Marshal.ReleaseComObject(item);}
    }
    public static void Restore(string path,byte[] key){
        Validate(key);
        string folder=Path.GetDirectoryName(path)!;
        Paths.Check(folder);
        if(Paths.Exists(path))throw new IOException("원래 위치에 같은 이름의 항목이 있습니다.");
        using var recycler=new RecycleBin(folder);
        var target=Item(folder);
        try{
            SHCreateItemFromIDList(key,typeof(IShellItem).GUID,out var recycled);
            try{
                recycler.bin.BindToHandler(0,new Guid("d5e346a1-f753-4932-b403-4574800e2498"),typeof(ITransferSource).GUID,out var fromBin);
                try{
                    int hr=fromBin.MoveItem(recycled,target,Path.GetFileName(path),0,out var result);
                    if(result!=null)Marshal.ReleaseComObject(result);
                    if(hr<0||result==null||!Paths.Exists(path))throw new IOException($"휴지통에서 복원할 수 없습니다. (0x{hr:X8})");
                }finally{Marshal.ReleaseComObject(fromBin);}
            }finally{Marshal.ReleaseComObject(recycled);}
        }finally{Marshal.ReleaseComObject(target);}
    }
    public byte[] Send(string path){
        var item=Item(path);
        try{
            int hr=source.RecycleItem(item,bin,0,out var result);
            if(hr<0)throw new IOException(unchecked((uint)hr) switch {
                0x80270036 or 0x8027003A=>"이 위치에서는 Windows 휴지통을 사용할 수 없습니다.",
                0x80270037=>"휴지통에 담기에는 너무 큰 항목입니다.",
                0x80270038=>"휴지통으로 보내기에는 경로가 너무 깁니다.",
                0x80070020 or 0x80070021=>"다른 프로그램에서 사용 중인 파일입니다.",
                0x80070005=>"이 항목에 접근할 권한이 없습니다.",
                _=>$"휴지통 이동 실패 (0x{hr:X8})"
            });
            if(result==null)
                throw new IOException($"휴지통으로 보내지 못했습니다. (0x{hr:X8})");
            try{return Identity(result);}finally{Marshal.ReleaseComObject(result);}
        }finally{Marshal.ReleaseComObject(item);}
    }
    public void Dispose(){
        Marshal.ReleaseComObject(source);
        Marshal.ReleaseComObject(bin);
    }
}
