using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace Copycat;

sealed partial class MainWindow {
    const int CornerPreference=33, RoundCorners=2, SquareCorners=1;
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
    bool nativeCorners;
    int lastCornerStyle;
    protected override void OnHandleCreated(EventArgs e){
        base.OnHandleCreated(e);
        nativeCorners=OperatingSystem.IsWindowsVersionAtLeast(10,0,22000);
        lastCornerStyle=0;
        RefreshCorners();
    }
    protected override void OnSizeChanged(EventArgs e){
        base.OnSizeChanged(e);
        RefreshCorners();
    }
    protected override void OnDpiChanged(DpiChangedEventArgs e){
        base.OnDpiChanged(e);
        RefreshCorners();
    }
    void RefreshCorners(){
        if(!IsHandleCreated||WindowState==FormWindowState.Minimized)return;
        bool maximized=WindowState==FormWindowState.Maximized;
        if(nativeCorners){
            int style=maximized?SquareCorners:RoundCorners;
            if(lastCornerStyle==style)return;
            if(DwmSetWindowAttribute(Handle,CornerPreference,ref style,sizeof(int))==0){
                lastCornerStyle=style;
                return;
            }
            nativeCorners=false;
        }
        // Windows 10에서는 배율에 맞춰 창 자체의 모서리를 자른다.
        if(maximized){Region=null;return;}
        int diameter=(int)Math.Round(16d*DeviceDpi/96);
        int w=Width,h=Height;
        if(w<diameter||h<diameter)return;
        using var outline=new GraphicsPath();
        outline.AddArc(0,0,diameter,diameter,180,90);
        outline.AddArc(w-diameter,0,diameter,diameter,270,90);
        outline.AddArc(w-diameter,h-diameter,diameter,diameter,0,90);
        outline.AddArc(0,h-diameter,diameter,diameter,90,90);
        outline.CloseFigure();
        Region=new Region(outline);
    }
}
