using System.Runtime.InteropServices;
using System.Text.Json;
using static Copycat.Paths;

namespace Copycat;
sealed partial class MainWindow {
    // All windows and the queue run on the same STA. Closing the first window
    // must not tear down the message loop while other browsers are open.
    static readonly List<MainWindow> windows=[];
    static readonly System.Windows.Forms.Timer updates=new(){Interval=4*60*60*1000};
    static MainWindow? Current=>windows.FirstOrDefault(w=>!w.closing&&!w.IsDisposed);
    readonly string? startPath;
    static void Broadcast(object message){
        foreach(var w in windows.ToArray())if(!w.closing)w.Send(message);
    }
    void RegisterWindow(){
        windows.Add(this);
        FormClosed+=(_,_)=>{
            timer.Dispose();
            windows.Remove(this);
            if(windows.Count==0)Application.ExitThread();
            else Current?.ApplyIfReady();
        };
        Activated+=(_,_)=>RefreshCut();
    }
    void OpenWindows(string[] paths){
        var targets=paths.Select(Full).Distinct(Names).ToArray();
        if(targets.Length+windows.Count>24)throw new IOException("창은 최대 24개까지 열 수 있습니다. 새 탭으로 열어 주세요.");
        foreach(string p in targets){
            var area=Screen.FromControl(this).WorkingArea;
            var w=new MainWindow(p);
#if !QA
            w.StartPosition=FormStartPosition.Manual;
            int delta=32*(1+Array.IndexOf(targets,p)%6);
            w.Location=new Point(Math.Clamp(Left+delta,area.Left,Math.Max(area.Left,area.Right-w.Width)),
                                 Math.Clamp(Top+delta,area.Top,Math.Max(area.Top,area.Bottom-w.Height)));
#endif
            w.Show();
        }
    }
    void SavePreferences(JsonElement patch){
        var map=JsonSerializer.SerializeToElement(prefs,json).EnumerateObject()
            .ToDictionary(x=>x.Name,x=>x.Value);
        foreach(var field in patch.EnumerateObject())
            if(map.ContainsKey(field.Name))map[field.Name]=field.Value;
        var next=JsonSerializer.Deserialize<Preferences>(JsonSerializer.Serialize(map),json)!;
        Save("settings.json",next);
        prefs=next;
        if(!prefs.Auto&&!manual)pending=null;
        foreach(var w in windows)if(w!=this)w.Send(new{type="preferences",patch});
    }

    const string Preferred="Preferred DropEffect";
    [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
    [DllImport("user32.dll")] static extern bool OpenClipboard(IntPtr owner);
    [DllImport("user32.dll")] static extern bool EmptyClipboard();
    [DllImport("user32.dll")] static extern bool CloseClipboard();
    static uint cutSequence;
    static string[] cutPaths=[];
    static readonly Dictionary<string,uint> moving=new();
    static DataObject FileData(string[] paths,bool move){
        var files=paths.Select(Full).Distinct(Names).ToArray();
        if(files.Length==0)throw new IOException("선택한 파일이 없습니다.");
        var data=new DataObject();
        data.SetData(DataFormats.FileDrop,true,files);
        data.SetData(Preferred,false,new MemoryStream(BitConverter.GetBytes(move?2:1)));
        return data;
    }
    static uint Sequence(){
#if QA
        return testSequence;
#else
        return GetClipboardSequenceNumber();
#endif
    }
    static void WriteFiles(string[] paths,bool move){
        var files=FileData(paths,move);
#if QA
        testClip=files;testSequence++;
#else
        Clipboard.SetDataObject(files,true,5,35);
#endif
        cutSequence=Sequence();cutPaths=move?paths:[];
        Broadcast(new{type="cut",paths=cutPaths});
    }
    static (string[] Paths,bool Move,uint Version) ReadFiles(){
        var ticket=Sequence();
#if QA
        IDataObject? files=testClip;
#else
        var files=Clipboard.GetDataObject();
#endif
        if(files?.GetData(DataFormats.FileDrop,false) is not string[] paths||paths.Length==0)
            throw new IOException("클립보드에 붙여넣을 파일이 없습니다.");
        var effect=files.GetData(Preferred,false);
        byte[] bytes=effect is MemoryStream ms?ms.ToArray():effect as byte[]??[];
        bool move=bytes.Length>=4&&BitConverter.ToInt32(bytes)==2;
        if(ticket!=Sequence())throw new IOException("클립보드가 바뀌었습니다. 다시 붙여넣어 주세요.");
        return (paths.Select(Full).Distinct(Names).ToArray(),move,ticket);
    }
    static void RefreshCut(){
        if(cutPaths.Length>0&&cutSequence!=Sequence()){
            cutPaths=[];Broadcast(new{type="cut",paths=cutPaths});
        }
    }
    static void ClearCut(uint ticket){
        if(ticket!=Sequence())return;
        try{
#if QA
            testClip=null;testSequence++;
#else
            if(!OpenClipboard(IntPtr.Zero))return;
            try{if(ticket==Sequence())EmptyClipboard();}
            finally{CloseClipboard();}
#endif
        }catch(ExternalException){return;}
        RefreshCut();
    }
    void BeginFileDrag(string[] paths,bool copy){
        var files=FileData(paths,!copy);
        BeginInvoke(()=>{
            if(IsDisposed||closing||!MouseButtons.HasFlag(MouseButtons.Left))return;
            try{
                nativeDrag=paths;
                DoDragDrop(files,DragDropEffects.Copy|DragDropEffects.Move);
            }catch(Exception ex){Send(new{type="error",error=ex.Message});}
            finally{nativeDrag=null;Broadcast(new{type="dragEnd"});}
        });
    }
    static string[]? nativeDrag;
    void StartRequest(Request request,uint? ticket){
        if(request.Sources.Length==0||closing||applying||request.Conflict is not ("keep" or "skip" or "replace"))
            throw new IOException("새 전송을 시작할 수 없습니다.");
        var paths=request.Sources.Select(Full).Distinct(Names).ToArray();
        var target=Full(request.Target);
        EnsureIdlePath(target);
        if(deleting!=null)foreach(var path in paths)EnsureIdlePath(path);
        if(ticket.HasValue){
            var clip=ReadFiles();
            if(clip.Version!=ticket||clip.Move!=request.Move||!clip.Paths.SequenceEqual(paths,Names))
                throw new IOException("클립보드가 바뀌었습니다. 다시 붙여넣어 주세요.");
            if(clip.Move&&moving.ContainsValue(clip.Version))throw new IOException("이미 이동 중인 항목입니다.");
        }
        foreach(var path in paths){
            if(request.Move&&Names.Equals(Path.GetDirectoryName(path),target))throw new IOException("이미 이 폴더에 있습니다.");
            if(Inside(target,path))throw new IOException("자기 자신이나 하위 폴더로 전송할 수 없습니다.");
        }
        var job=new Transfer(request with{Sources=paths,Target=target});
        if(ticket.HasValue&&request.Move)moving[job.Id]=ticket.Value;
        queue.Add(job);Pump();Status();
    }
#if QA
    static DataObject? testClip;
    static uint testSequence=1;
#endif
}
