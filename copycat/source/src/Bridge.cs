using System.Diagnostics;
using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using static Copycat.Paths;
namespace Copycat;
sealed partial class MainWindow {
    async void Receive(object? sender,CoreWebView2WebMessageReceivedEventArgs e){
        if(closing||e.Source!="about:blank")return;
        int id=0;
        try{
            var o=JsonSerializer.Deserialize<JsonElement>(e.WebMessageAsJson);
            id=o.GetProperty("id").GetInt32();
            string S(string key)=>o.GetProperty(key).GetString()!;
            string P()=>Full(S("path"));
            object? value=null;
            string command=S("cmd");
            if(undoing&&command is "start" or "folder" or "rename" or "prepareRemoval" or "remove" or "dragFiles" or "clear")
                throw new IOException("실행 취소가 끝나면 다시 시도하세요.");
            switch(command){
                case "undo":case "skipUndo":value=await UndoLast(S("ticket"),command=="skipUndo");break;
                case "init":
                    ready=true;timer.Start();
                    value=new{prefs,startPath,cutPaths,places=Places(),home,drives=await Task.Run(Drives),version=VersionText,cpu=Environment.ProcessorCount,ram=Math.Round(GC.GetGCMemoryInfo().TotalAvailableMemoryBytes/1073741824d,1)};
                    Status();UndoState();StartUpdates();
#if QA
                    if(startPath==null)_=Screens();
#endif
                    break;
                case "save":
                    SavePreferences(o.GetProperty("patch"));
                    break;
                case "art":value=await Task.Run(()=>Artwork.Load(P(),o.GetProperty("thumb").GetBoolean()));break;
                case "list":value=await Task.Run(()=>Listing(P(),prefs.Hidden,o.GetProperty("folders").GetBoolean()));break;
                case "caption":Text=Path.GetFileName(P()) is {Length:>0} leaf?leaf+" — Copycat":P()+" — Copycat";break;
                case "drives":value=await Task.Run(Drives);break;
                case "pick":
                    using(var dialog=new FolderBrowserDialog{InitialDirectory=P(),Description="대상 폴더 선택",UseDescriptionForTitle=true})
                        if(dialog.ShowDialog(this)==DialogResult.OK)value=dialog.SelectedPath;
                    break;
                case "folder":{
                    EnsureIdlePath(P());string name=Child(P(),S("name"));
                    if(Exists(name))throw new IOException("같은 이름이 있습니다.");
                    value=Directory.CreateDirectory(name).FullName;break;}
                case "rename":{
                    string path=P();string next=Child(Path.GetDirectoryName(path)!,S("name"));
                    EnsureIdlePath(path);EnsureIdlePath(next);
                    if(Directory.Exists(path))Directory.Move(path,next);else File.Move(path,next);
                    value=next;break;}
                case "prepareRemoval":
                    value=await PrepareRemoval(P(),o.GetProperty("paths").Deserialize<string[]>()!,o.GetProperty("permanent").GetBoolean());break;
                case "discardRemoval":preparation++;prepared=null;break;
                case "remove":value=await RemoveSelection(S("ticket"));break;
                case "stopRemoval":stopDeleting?.Cancel();break;
                case "open":Process.Start(new ProcessStartInfo(P()){UseShellExecute=true});break;
                case "window":OpenWindows(o.GetProperty("paths").Deserialize<string[]>()!);break;
                case "clipboard":Clipboard.SetText(P());RefreshCut();break;
                case "copyFiles":WriteFiles(o.GetProperty("paths").Deserialize<string[]>()!,o.GetProperty("move").GetBoolean());break;
                case "pasteFiles":{
                    var clip=ReadFiles();
                    value=new{paths=clip.Paths,move=clip.Move,ticket=clip.Version};break;}
                case "escapeCut":if(cutPaths.Length>0)ClearCut(cutSequence);break;
                case "dragFiles":BeginFileDrag(o.GetProperty("paths").Deserialize<string[]>()!,o.GetProperty("copy").GetBoolean());break;
                case "drop":value=nativeDrag??e.AdditionalObjects.OfType<CoreWebView2File>().Select(f=>f.Path).ToArray();break;
                case "start":{
                    var r=o.GetProperty("request").Deserialize<Request>(json)!;
                    StartRequest(r,o.TryGetProperty("ticket",out var ticket)?ticket.GetUInt32():null);break;}
                case "pause":queue.FirstOrDefault(t=>t.Id==S("key"))?.Pause(o.GetProperty("pause").GetBoolean());Status();break;
                case "cancel":queue.FirstOrDefault(t=>t.Id==S("key"))?.Cancel();Status();break;
                case "omissions":{
                    var record=history.Find(r=>r.Id==S("key"));
                    var list=record?.Omissions??[];
                    var offset=Math.Clamp(o.GetProperty("offset").GetInt32(),0,list.Length);
                    value=new{count=list.Length,items=list.Skip(offset).Take(50).ToArray()};
                    break;
                }
                case "clear":undos.Clear();UndoState();history.Clear();Save("history.json",history);Status();break;
                case "update":_=CheckUpdate(true);break;
                case "min":WindowState=FormWindowState.Minimized;break;
                case "max":MaximizedBounds=Screen.FromControl(this).WorkingArea;WindowState=WindowState==FormWindowState.Maximized?FormWindowState.Normal:FormWindowState.Maximized;break;
                case "resize":
                    int hit=o.GetProperty("hit").GetInt32();if(hit>=10&&hit<=17&&WindowState==FormWindowState.Normal){ReleaseCapture();SendMessage(Handle,0xA1,hit,0);}break;
                case "close":Close();return;
            }
            Send(new{id,value});
        }catch(Exception err){Send(new{id,error=Describe(err)});}
    }
}
