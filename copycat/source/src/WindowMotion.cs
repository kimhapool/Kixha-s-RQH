using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Copycat;
sealed partial class MainWindow {
    [DllImport("user32.dll",EntryPoint="SystemParametersInfoW")]
    static extern bool ReadUiSetting(uint action,uint value,out int result,uint flags);
    static bool MotionEnabled(){
        const uint ClientAreaAnimation=0x1042;
        return !ReadUiSetting(ClientAreaAnimation,0,out int value,0)||value!=0;
    }
    bool IsLight(){
        if(prefs.Theme!="system")return prefs.Theme!="dark";
        try{return Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",1) is not 0;}
        catch{return true;}
    }
    // WebView2가 준비되기 전에도 첫 프레임과 같은 색과 로고를 보여준다.
    sealed class FirstFrame:Control {
        readonly Bitmap mark;
        public FirstFrame(Color surface){
            BackColor=surface;
            Dock=DockStyle.Fill;
            TabStop=false;
            DoubleBuffered=true;
            using var input=typeof(MainWindow).Assembly.GetManifestResourceStream("Copycat.ui.mark.png")!;
            using var image=Image.FromStream(input);
            mark=new Bitmap(image);
        }
        protected override void OnPaint(PaintEventArgs e){
            int size=(int)Math.Round(80d*DeviceDpi/96);
            e.Graphics.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
            e.Graphics.DrawImage(mark,(ClientSize.Width-size)/2,(ClientSize.Height-size)/2,size,size);
        }
        protected override void Dispose(bool disposing){
            if(disposing)mark.Dispose();
            base.Dispose(disposing);
        }
    }
    bool confirmingExit, fadingOut, exitAllowed;
    void HandleClose(object? sender,FormClosingEventArgs e){
        if(exitAllowed)return;
        bool userClose=e.CloseReason==CloseReason.UserClosing;
        if(undoing&&userClose){
            e.Cancel=true;Send(new{type="error",error="실행 취소가 끝나면 창을 닫을 수 있습니다."});return;
        }
        if(stopDeleting!=null&&userClose){
            e.Cancel=true;Send(new{type="error",error="삭제가 끝나면 창을 닫을 수 있습니다."});return;
        }
        if(fadingOut||confirmingExit){e.Cancel=userClose;return;}
        if(pumping&&!windows.Any(w=>w!=this&&!w.closing)){
            e.Cancel=true;
            if(closing)return;
            confirmingExit=true;
            DialogResult response;
            try{
                response=MessageBox.Show(this,"진행 중인 전송과 대기 작업을 취소하고 종료할까요?\n완료된 항목은 그대로 유지됩니다.",Text,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
            }finally{confirmingExit=false;}
            if(response!=DialogResult.Yes){
                if(!pumping&&pending!=null)BeginInvoke(ApplyIfReady);
                return;
            }
            closing=true;
            foreach(var job in queue)job.Cancel();
            // 대화상자가 열려 있는 동안 전송이 끝날 수도 있다.
            if(pumping)return;
            e.Cancel=false;
        }
        closing=true;
        if(!userClose||applying||!Visible||WindowState==FormWindowState.Minimized||!MotionEnabled())return;
        e.Cancel=true;
        fadingOut=true;
        BeginInvoke(FadeOut);
    }
    async void FadeOut(){
        if(IsDisposed)return;
        try{
            if(ready)Send(new{type="leaving"});
            if(Opacity==1)Opacity=.999;
            var watch=Stopwatch.StartNew();
            double initial=Opacity;
            // 프레임 수에 의존하지 않고 경과 시간에 맞춰 창 전체를 흐리게 한다.
            while(!IsDisposed){
                double t=Math.Clamp(watch.Elapsed.TotalMilliseconds/180d,0,1);
                Opacity=initial*(1-t*t*(3-2*t));
                if(t>=1||Opacity<.002)break;
                await Task.Delay(10);
            }
        }catch(Exception ex){Debug.WriteLine(ex.Message);}
        finally{
            exitAllowed=true;
            if(!IsDisposed)Close();
        }
    }
}
