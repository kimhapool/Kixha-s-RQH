using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Copycat;
static class Program {
    [STAThread]
    static void Main(){
        ApplicationConfiguration.Initialize();
        using var mutex=new Mutex(true,@"Local\Kixha.Copycat."+Environment.UserName,out bool first);
        if(!first){
            foreach(var p in Process.GetProcessesByName("Copycat"))
                if(p.MainWindowHandle!=0){ShowWindow(p.MainWindowHandle,9);SetForegroundWindow(p.MainWindowHandle);}
            return;
        }
        var firstWindow=new MainWindow();
        firstWindow.Show();
        Application.Run();
    }
    [DllImport("user32")]static extern bool ShowWindow(IntPtr h,int command);
    [DllImport("user32")]static extern bool SetForegroundWindow(IntPtr h);
}
