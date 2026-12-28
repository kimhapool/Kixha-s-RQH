using System.Runtime.InteropServices;
using static Copycat.Paths;

namespace Copycat;
sealed partial class MainWindow {
    Deletion? prepared;
    int preparation;
    static Deletion? deleting;
    CancellationTokenSource? stopDeleting;
    static void EnsureIdlePath(string path){
        if(deleting?.Intersects(path)==true)throw new IOException("삭제 중인 항목입니다.");
    }
    static void CheckBusy(Deletion plan){
        if(undoing||deleting!=null||applying||windows.Any(w=>w.confirmingExit))
            throw new IOException("다른 작업이 끝난 후 다시 시도하세요.");
        foreach(var t in queue){
            var r=t.Input;
            if(r.Sources.Any(plan.Intersects)||plan.Intersects(r.Target))
                throw new IOException("전송 중이거나 대기 중인 항목은 삭제할 수 없습니다.");
        }
    }
    async Task<string> PrepareRemoval(string parent,string[] paths,bool permanent){
        prepared=null;
        int number=++preparation;
        var plan=await Task.Run(()=>new Deletion(parent,paths,permanent));
        if(number!=preparation||closing||IsDisposed)throw new IOException("삭제를 취소했습니다.");
        CheckBusy(plan);
        prepared=plan;
        return plan.Ticket;
    }
    async Task<RemovalResult> RemoveSelection(string ticket){
        var plan=prepared;
        prepared=null;
        if(plan==null||ticket!=plan.Ticket)throw new IOException("삭제할 항목을 다시 선택하세요.");
        CheckBusy(plan);
        deleting=plan;
        using var cancel=new CancellationTokenSource();
        stopDeleting=cancel;
        try{
            var finished=new TaskCompletionSource<RemovalResult>(TaskCreationOptions.RunContinuationsAsynchronously);
            var worker=new Thread(()=>{
                try{
                    long last=0;
                    finished.SetResult(plan.Execute(cancel.Token,(done,total)=>{
                        long now=Environment.TickCount64;
                        if(done!=total&&now-last<110)return;
                        last=now;
                        if(!IsDisposed&&IsHandleCreated)BeginInvoke(()=>{
                            if(stopDeleting==cancel)Send(new{type="removing",done,total});
                        });
                    }));
                }catch(Exception e){finished.TrySetException(e);}
            }){IsBackground=true,Name="Copycat file removal"};
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            var result=await finished.Task;
            Remember(plan.Journal);
            if(result.Removed.Length>0){
                if(cutPaths.Length!=0){
                    var removed=new HashSet<string>(result.Removed,Names);
                    bool Affected(string path){
                        for(string? p=path;p!=null;p=Path.GetDirectoryName(p))if(removed.Contains(p))return true;
                        return false;
                    }
                    if(cutPaths.Any(Affected))ClearCut(cutSequence);
                }
                Broadcast(new{type="removed",parent=plan.Parent,paths=result.Removed});
            }
            return result;
        }catch(COMException e){
            throw new IOException("이 위치에서 휴지통을 열 수 없습니다.",e);
        }finally{
            deleting=null;stopDeleting=null;
            Current?.ApplyIfReady();
        }
    }
}
