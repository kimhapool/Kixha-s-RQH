'use strict';
shapes.Undo2='<path d="M9 14 4 9l5-5M4 9h10a6 6 0 0 1 0 12h-3"/>';
let undoState={},undoPending=false,undoTimer;
function undoEvent(d){
 if(d.type==='undoState'){
  clearTimeout(undoTimer);
  if(d.busy)undoTimer=setTimeout(()=>toast(d.action+' 실행 취소 중…'),450);
  undoState=d;renderUndo();
 }
 if(d.type==='undoProgress'){clearTimeout(undoTimer);toast('실행 취소 중 · '+d.done.toLocaleString()+' / '+d.total.toLocaleString())}
 if(d.type==='undoRefresh'){
  if(d.action)toast(d.name+' · '+d.action+' 실행 취소됨');
  else if($('toast').textContent.includes('실행 취소 중'))$('toast').textContent='';
  if(cur&&!loading)navigate(cur.path,'undo');
  updateDrives();
 }
}
function renderUndo(){
 const b=$('undoLast');
 if(!b)return;
 const {ticket,action,name,busy}=undoState;
 b.disabled=!ticket||busy||jobs.some(live);
 b.innerHTML=ico('Undo2')+esc(busy?'실행 취소 중':(action?action+' ':'')+'실행 취소');
 b.title=(name?name+' · ':'')+'Ctrl+Z';
 b.setAttribute('aria-keyshortcuts','Control+z');
 b.onclick=undoLast;
}
async function undoLast(){
 hideMenu();
 if(undoPending||undoState.busy)return;
 const {ticket,action,name}=undoState;
 if(jobs.some(live))return toast('전송이 끝나면 다시 시도하세요.');
 if(!ticket)return toast('실행 취소할 작업이 없습니다.');
 undoPending=true;
 try{
  const message=await rpc('undo',{ticket});
  if(!message)return;
  if(dlg.open&&mode!=='jobs')return toast(message);
  show('undoError',action+' 실행 취소 불가','CircleAlert',
   '<div class="inner"><b class="cut" style="display:block">'+esc(name)+'</b><p id="removeFailure" role="alert">'+esc(message.startsWith(name+' · ')?message.slice(name.length+3):message)+'</p></div>'+
   '<div class="foot"><button id="forgetUndo">이 기록 건너뛰기</button><div class="grow"></div><button id="undoClose" class="secondary">닫기</button></div>','removalDialog');
  $('forgetUndo').onclick=async()=>{await rpc('skipUndo',{ticket});dlg.close()};
  $('undoClose').onclick=()=>dlg.close();$('undoClose').focus();
 }finally{undoPending=false}
}
function undoKey(e){
 if(!e.ctrlKey||e.altKey||e.shiftKey||e.metaKey||e.isComposing||(e.key.toLowerCase()!=='z'&&e.code!=='KeyZ'))return false;
 if((dlg.open&&mode!=='jobs')||e.target.closest?.('input,textarea,select,[contenteditable=true]'))return false;
 e.preventDefault();
 if(!e.repeat)undoLast();
 return true;
}
