using System.Runtime.InteropServices;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using WinRT;
namespace Pixmellow;

[ComImport, Guid("3A3DCD6C-3EAB-43DC-BCDE-45671CE800C8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IShareWindow
{
    nint GetForWindow(nint window, in Guid iid);
    void ShowShareUIForWindow(nint window);
}
sealed partial class MainWindow
{
    DataTransferManager? shareManager;
    string? sharedFile;
    void StartShare(string file)
    {
        sharedFile = file;
        var interop = DataTransferManager.As<IShareWindow>();
        if (shareManager == null)
        {
            var id = new Guid("A5CAEE9B-8708-49D1-8D36-67D25A8DA00C");
            nint ptr = interop.GetForWindow(Handle, in id);
            try { shareManager = DataTransferManager.FromAbi(ptr); } finally { Marshal.Release(ptr); }
            shareManager.DataRequested += async (_, e) =>
            {
                var d = e.Request.GetDeferral();
                try
                {
                    var f = await StorageFile.GetFileFromPathAsync(sharedFile);
                    e.Request.Data.Properties.Title = f.Name;
                    e.Request.Data.SetStorageItems(new[] { f }, true);
                }
                catch { e.Request.FailWithDisplayText("사진을 공유할 수 없습니다."); }
                finally { d.Complete(); }
            };
        }
        interop.ShowShareUIForWindow(Handle);
    }
}
