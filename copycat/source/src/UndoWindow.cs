using static Copycat.Paths;
namespace Copycat;
sealed partial class MainWindow {
    static readonly UndoHistory undos=new();
    static bool undoing;
    static void UndoState(){
        var last=undos.Latest;
        Broadcast(new{type="undoState",ticket=last?.Id,action=last?.Action,name=last?.Name,busy=undoing});
    }
    static void Remember(UndoBatch? batch){
        if(batch?.Any!=true)return;
        undos.Push(batch);UndoState();
    }
    async Task<string?> UndoLast(string ticket,bool skip){
        if(undoing||pumping||deleting!=null||applying||windows.Any(w=>w.confirmingExit||w.closing))
            throw new IOException("진행 중인 작업이 끝나면 다시 시도하세요.");
        var batch=undos.Latest;
        if(batch==null||ticket!=batch.Id)throw new IOException("최근 작업이 바뀌었습니다. 다시 확인하세요.");
        if(skip){undos.Pop(ticket);UndoState();return null;}
        if(batch.Blocked!=null)return batch.Blocked;
        undoing=true;UndoState();
        var finished=new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try{
            var worker=new Thread(()=>{
                try{
                    long last=Environment.TickCount64;
                    batch.Run((done,total)=>{
                        long now=Environment.TickCount64;
                        if(now-last<300)return;
                        last=now;
                        BeginInvoke(()=>{
                            if(undoing&&undos.Latest==batch)Broadcast(new{type="undoProgress",done,total});
                        });
                    });
                    finished.SetResult();
                }catch(Exception e){finished.TrySetException(e);}
            }){IsBackground=true,Name="Copycat undo"};
            worker.SetApartmentState(ApartmentState.STA);
            worker.Start();
            try{await finished.Task;}
            catch(Exception e){Broadcast(new{type="undoRefresh"});return Describe(e);}
            undos.Pop(ticket);
            int index=history.FindIndex(r=>r.Id==batch.TransferId);
            if(index>=0){
                history[index]=history[index] with {State="실행 취소됨"};
                try{Save("history.json",history);}catch(Exception e){Broadcast(new{type="error",error=e.Message});}
                Status();
            }
            Broadcast(new{type="undoRefresh",action=batch.Action,name=batch.Name});
            return null;
        }finally{
            undoing=false;UndoState();Current?.ApplyIfReady();
        }
    }
}
