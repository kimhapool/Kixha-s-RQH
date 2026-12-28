using System.Runtime.InteropServices;

namespace Copycat;

// Bind to the filesystem's recycle operation directly. Never ask the shell
// to delete with an "allow undo if possible" option.
sealed class RecycleBin : IDisposable {
    [ComImport,Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IShellItem {
        void BindToHandler(nint ctx,in Guid handler,in Guid iid,out ITransferSource result);
    }
    [ComImport,Guid("00ADB003-BDE9-45C6-8E29-D09F9353E108"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ITransferSource {
        void Advise(nint sink,out uint cookie);
        void Unadvise(uint cookie);
        void SetProperties(nint properties);
        void OpenItem(IShellItem item,uint flags,in Guid iid,out nint result);
        void MoveItem(IShellItem item,IShellItem destination,nint name,uint flags,out IShellItem result);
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
    public void Send(string path){
        var item=Item(path);
        try{
            int hr=source.RecycleItem(item,bin,0,out var result);
            if(result!=null)Marshal.ReleaseComObject(result);
            if(hr<0)throw new IOException(unchecked((uint)hr) switch {
                0x80270036 or 0x8027003A=>"이 위치에서는 Windows 휴지통을 사용할 수 없습니다.",
                0x80270037=>"휴지통에 담기에는 너무 큰 항목입니다.",
                0x80270038=>"휴지통으로 보내기에는 경로가 너무 깁니다.",
                0x80070020 or 0x80070021=>"다른 프로그램에서 사용 중인 파일입니다.",
                0x80070005=>"이 항목에 접근할 권한이 없습니다.",
                _=>$"휴지통 이동 실패 (0x{hr:X8})"
            });
            if(result==null||File.Exists(path)||Directory.Exists(path))
                throw new IOException($"휴지통으로 보내지 못했습니다. (0x{hr:X8})");
        }finally{Marshal.ReleaseComObject(item);}
    }
    public void Dispose(){
        Marshal.ReleaseComObject(source);
        Marshal.ReleaseComObject(bin);
    }
}
