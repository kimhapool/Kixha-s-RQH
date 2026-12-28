'use strict';
let removal=null;
function removalEvent(d){
 if(d.type==='removing'&&removal?.running){
  $('removeCount').textContent=d.done.toLocaleString()+' / '+d.total.toLocaleString()+'개';
  $('removeProgress').value=d.done;
 }
 if(d.type!=='removed'||!cur)return;
 const gone=new Set(d.paths.map(pathKey));
 const affected=p=>{
  if(!p)return false;
  const key=pathKey(p);
  if(gone.has(key))return true;
  const start=(pathKey(d.parent)+'\\').replace(/\\\\$/,'\\');
  return key.startsWith(start)&&gone.has(start+key.slice(start.length).split('\\')[0]);
 };
 const reset=affected(cur.path);
 for(const t of [...tabs,...closedTabs]){
  if(affected(t.path))Object.assign(t,tabState(d.parent));
  t.back=t.back.filter(p=>!affected(p));t.forward=t.forward.filter(p=>!affected(p));
 }
 back=back.filter(p=>!affected(p));forward=forward.filter(p=>!affected(p));
 if(reset){navigate(d.parent,'removed')}
 else if(pathKey(cur.path)===pathKey(d.parent))refresh();
 drawTabs();updateDrives();
}
function finishRemovalDialog(){
 if(!removal)return;
 if(!removal.running)rpc('discardRemoval');
 removal=null;
 dlg.oncancel=null;
 dlg.removeAttribute('aria-labelledby');
 dlg.removeAttribute('aria-describedby');
 files.focus({preventScroll:true});
}
function fillRemovalList(items){
 const list=$('removeList');
 let index=0;
 function more(){
  const fragment=document.createDocumentFragment();
  for(const item of items.slice(index,index+80)){
   const row=document.createElement('div');
   row.className='removeEntry';
   row.innerHTML=ico(item.reason?'CircleAlert':item.dir?'Folder':'File')+'<span>'+esc(item.name)+(item.reason?'<small>'+esc(item.reason)+'</small>':'')+'</span>';
   fragment.append(row);
  }
  index+=80;
  list.append(fragment);
 }
 more();
 list.onscroll=()=>{if(index<items.length&&list.scrollHeight-list.scrollTop-list.clientHeight<100)more()};
}
async function confirmRemoval(permanent){
 if(!cur||!sel.size||loading||dlg.open||gesture||removal)return;
 const items=entries.filter(f=>sel.has(f.path));
 if(!items.length||items.length!==sel.size)return;
 const count=items.length.toLocaleString(),parent=cur.path;
 const task=removal={permanent,running:false};
 const title=permanent?'영구 삭제할까요?':'휴지통으로 보낼까요?';
 const caption=permanent?(items.some(f=>f.dir)?'폴더 안의 항목도 영구 삭제되며 복원할 수 없습니다.':'휴지통을 거치지 않으며 복원할 수 없습니다.'):'Windows 휴지통에서 복원할 수 있습니다.';
 show('remove',title,permanent?'CircleAlert':'Trash2',
  '<div class="inner"><div id="removeWarning">'+caption+'</div>'+
  '<div class="removeFrom"><span class="cut" title="'+esc(parent)+'">'+esc(parent)+'</span><b>'+count+'개</b></div>'+
  '<div id="removeList" class="scroll" tabindex="0" aria-label="삭제할 항목"></div>'+
  '<div id="removeFailure" role="alert"></div></div>'+
  '<div class="foot"><button id="removeCancel">취소</button><button id="removeYes" disabled class="'+(permanent?'danger':'primary')+'">'+(permanent?'영구 삭제':'휴지통으로 이동')+'</button></div>',
  'removalDialog'+(permanent?' permanent':''));
 dlg.querySelector('h2').id='removeTitle';dlg.setAttribute('aria-labelledby','removeTitle');dlg.setAttribute('aria-describedby','removeWarning');
 fillRemovalList(items);
 $('removeCancel').onclick=()=>dlg.close();
 $('removeCancel').onkeydown=e=>{
  if(e.key==='Enter'){e.preventDefault();e.stopPropagation();dlg.close()}
 };
 $('removeCancel').focus();
 try{
  const ticket=await rpc('prepareRemoval',{path:parent,paths:items.map(f=>f.path),permanent});
  if(removal!==task||!dlg.open)return;
  $('removeYes').disabled=false;
  $('removeYes').onclick=async()=>{
   if(task.running||removal!==task)return;
   task.running=true;
   dlg.oncancel=e=>e.preventDefault();
   show('removing',permanent?'영구 삭제 중':'휴지통으로 이동 중','Trash2',
    '<div class="inner"><progress id="removeProgress" value="0" max="'+items.length+'"></progress><div id="removeCount">0 / '+count+'개</div></div>'+
    (items.length>1?'<div class="foot"><button id="stopRemoval">현재 항목 후 중단</button></div>':''),'removalDialog');
   dlg.removeAttribute('aria-describedby');dlg.querySelector('h2').id='removeTitle';
   $('dismiss').disabled=true;
   if($('stopRemoval'))$('stopRemoval').onclick=()=>{$('stopRemoval').disabled=true;rpc('stopRemoval')};
   try{
    const {removed,errors,remaining}=await rpc('remove',{ticket});
    task.running=false;dlg.oncancel=null;
    const message=removed.length.toLocaleString()+'개 '+(permanent?'영구 삭제':'휴지통으로 이동');
    if(!errors.length&&!remaining){
     dlg.addEventListener('close',()=>toast(message),{once:true});dlg.close();return;
    }
    removalResult(message,errors,remaining);
   }catch(err){
    task.running=false;dlg.oncancel=null;
    removalResult('삭제를 완료하지 못했습니다.',[{name:label(parent),reason:err.message}],0);
    refresh();
   }
  };
 }catch(err){
  if(removal!==task||!dlg.open)return;
  $('removeTitle').textContent='삭제할 수 없습니다';
  $('removeWarning').hidden=true;
  $('removeFailure').textContent=err.message;
  $('removeYes').remove();$('removeCancel').textContent='닫기';
 }
}
function removalResult(message,errors,remaining){
 const summary=message+(errors.length?' · 실패 '+errors.length+'개':'')+(remaining?' · 미처리 '+remaining+'개':'');
 show('removeResult','삭제 결과','CircleAlert','<div class="inner"><div id="removeWarning">'+esc(summary)+'</div><div id="removeList" class="scroll"></div></div><div class="foot"><button id="removeDone" class="primary">닫기</button></div>','removalDialog');
 dlg.querySelector('h2').id='removeTitle';
 fillRemovalList(errors);
 $('removeDone').onclick=()=>dlg.close();$('removeDone').focus();
}
