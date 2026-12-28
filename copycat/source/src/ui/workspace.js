'use strict';
let savedPrefs={},tabs=[],activeTab,closedTabs=[],cutSet=new Set(),gesture=null;
const pathKey=p=>p.toLowerCase();
function rememberPrefs(){savedPrefs=structuredClone(pref)}
function save(){
 theme();
 const patch={};
 for(const [k,v] of Object.entries(pref))if(JSON.stringify(savedPrefs[k])!==JSON.stringify(v))patch[k]=v;
 rememberPrefs();
 if(Object.keys(patch).length)return rpc('save',{patch});
 return Promise.resolve();
}
function workspaceEvent(d){
 if(d.type==='cut'){cutSet=new Set(d.paths.map(pathKey));if(cur)paint();return}
 if(d.type==='dragEnd'){stopDrag();return}
 if(d.type!=='preferences'||!pref)return;
 const {last,...patch}=d.patch;
 Object.assign(pref,patch);Object.assign(savedPrefs,structuredClone(patch));
 theme();if(!cur)return;
 if('hidden' in patch)refresh();
 else if('sort' in patch||'view' in patch)filter(false);
 else if('thumbs' in patch)paint();
 if('pins' in patch)side();
 updateSpeed();
}
function tabState(path){return {path,back:[],forward:[],term:'',sel:new Set(),top:0,anchor:-1,cursor:-1}}
function stash(){
 if(!activeTab||!cur)return;
 Object.assign(activeTab,{path:cur.path,back,forward,term:$('search').value,sel,top:files.scrollTop,anchorPath:entries[anchor]?.path,cursorPath:entries[cursor]?.path});
}
function drawTabs(){
 const list=$('tabs'),offset=list.scrollLeft;
 list.replaceChildren();
 for(const t of tabs){
  const holder=document.createElement('div'),current=t===activeTab;
  holder.className='pathTab'+(current?' current':'');
  holder.dataset.target=t.path;
  holder.innerHTML=btn('Folder',label(t.path),t.path,'tabOpen')+btn('X','','탭 닫기  Ctrl+W','tabClose');
  const b=holder.firstChild;
  b.innerHTML=ico(current?'FolderOpen':'Folder')+'<span class="cut">'+esc(label(t.path))+'</span>';
  b.setAttribute('role','tab');b.setAttribute('aria-selected',current);b.tabIndex=current?0:-1;
  b.onclick=()=>switchTab(t);
  b.onkeydown=e=>{
   if(['ArrowRight','ArrowLeft'].includes(e.key)){
    e.preventDefault();e.stopPropagation();cycleTab(e.key==='ArrowRight'?1:-1);
    $('tabs').querySelector('.current .tabOpen')?.focus();
   }
  };
  holder.lastChild.onclick=()=>closeTab(t);
  holder.onauxclick=e=>{if(e.button===1)closeTab(t)};
  holder.oncontextmenu=e=>{
   e.preventDefault();
   popup(e.clientX,e.clientY,[['Plus','탭 복제',()=>openTabs([t.path])],['AppWindow','새 창에서 열기',()=>openWindows([t.path])],['Clipboard','경로 복사',()=>rpc('clipboard',{path:t.path})],['X','탭 닫기',()=>closeTab(t)]]);
  };
  list.append(holder);
 }
 list.scrollLeft=offset;
 list.querySelector('.current')?.scrollIntoView({inline:'nearest',block:'nearest'});
}
function switchTab(t,discard=false){
 if(!t||t===activeTab)return;
 if(!discard)stash();
 hideMenu();stopDrag();++rev;activeTab=t;
 cur=null;entries=[];back=t.back;forward=t.forward;sel=t.sel;cursor=anchor=-1;
 $('search').value=t.term;$('crumbs').replaceChildren();$('title').textContent=label(t.path);
 $('count').textContent='';$('items').replaceChildren();$('items').style.height='100%';
 $('back').disabled=$('forward').disabled=$('up').disabled=true;
 lastIndex=-1;lastClick=0;drawTabs();bottom();files.focus({preventScroll:true});
 return navigate(t.path,'restore');
}
function openTabs(paths){
 if(!paths.length)return;
 const opened=paths.map(tabState);tabs.push(...opened);
 return switchTab(opened[0]);
}
function openWindows(paths){if(paths.length)return rpc('window',{paths})}
function closeTab(t=activeTab){
 if(!t)return;
 const i=tabs.indexOf(t);if(i<0)return;
 if(tabs.length===1)return rpc('close');
 if(t===activeTab)stash();
 closedTabs.push(t);if(closedTabs.length>16)closedTabs.shift();
 tabs.splice(i,1);
 if(t===activeTab)switchTab(tabs[Math.min(i,tabs.length-1)],true);
 else drawTabs();
}
function cycleTab(delta){switchTab(tabs[(tabs.indexOf(activeTab)+tabs.length+delta)%tabs.length])}
function folderPaths(){return entries.filter(f=>f.dir&&sel.has(f.path)).map(f=>f.path)}
function openSelection(asWindow=false){
 const paths=folderPaths();
 if(!paths.length&&cur)paths.push(cur.path);
 return asWindow?openWindows(paths):openTabs(paths);
}
function openItems(paths){
 const count=paths.length>1?paths.length+'개 폴더를 ':'';
 return [['Layers',count+'새 탭에서 열기',()=>openTabs(paths)],['AppWindow',count+'새 창에서 열기',()=>openWindows(paths)]];
}
function pathActions(b,p,original){
 b.dataset.target=p;if(b.classList.contains('drive'))b.dataset.letter=p[0];b.setAttribute('aria-label',p);
 b.onclick=e=>e.ctrlKey?openTabs([p]):e.shiftKey?openWindows([p]):original();
 b.onauxclick=e=>{if(e.button===1)openTabs([p])};
 b.oncontextmenu=e=>{e.preventDefault();popup(e.clientX,e.clientY,openItems([p]))};
}
function tabKeys(e,k){
 if(!e.ctrlKey||e.altKey||e.isComposing)return false;
 if(k==='tab')cycleTab(e.shiftKey?-1:1);
 else if(k==='w'){if(!e.repeat)closeTab()}
 else if(k==='t'&&e.shiftKey){const t=closedTabs.pop();if(t){tabs.push(t);switchTab(t)}}
 else if(k==='t'){if(!e.repeat)openTabs([cur?.path||info.home])}
 else if(k==='n'&&!e.shiftKey){if(!e.repeat)openWindows([cur?.path||info.home])}
 else if(k==='enter'&&cur&&e.target.tagName!=='INPUT')openSelection(e.shiftKey);
 else if(/^[1-9]$/.test(k))switchTab(k==='9'?tabs.at(-1):tabs[+k-1]);
 else return false;
 e.preventDefault();hideMenu();return true;
}
async function copySelection(move){
 const paths=[...sel];if(!paths.length||!cur)return;
 await rpc('copyFiles',{paths,move});
 toast(paths.length.toLocaleString()+'개 '+(move?'잘라내기':'복사')+' · Ctrl+V로 붙여넣기');
}
async function pasteFiles(target=cur?.path){
 if(!target||dlg.open)return;
 const {paths,move,ticket}=await rpc('pasteFiles');
 return quickTransfer(paths,target,move,ticket);
}
async function quickTransfer(paths,target,move,ticket){
 if(!paths?.length||!target||dlg.open)return;
 const targetKey=pathKey(target).replace(/\\$/,'');
 if(move&&paths.some(p=>pathKey(p.slice(0,p.lastIndexOf('\\')))===targetKey)){
  toast('이미 이 폴더에 있습니다.');return;
 }
 if(pref.conflict==='replace'){
  pending={paths,target,move,ticket,conflict:'replace',drop:false};
  destination();return;
 }
 await submitTransfer({paths,target,move,ticket,conflict:pref.conflict});
}
async function submitTransfer(p){
 await rpc('start',{ticket:p.ticket,request:{sources:p.paths,target:p.target,move:p.move,conflict:p.conflict,verify:pref.verify,mode:pref.mode,limit:pref.limit}});
 pref.recent=[p.target,...pref.recent.filter(x=>x!==p.target)].slice(0,5);save();
}
function fileMenu(e){
 e.preventDefault();if(!cur)return;
 const el=e.target.closest('.file');
 if(!el)return popup(e.clientX,e.clientY,[...(undoState.ticket?[['Undo2',undoState.action+' 실행 취소',undoLast]]:[]),['Clipboard','붙여넣기',()=>pasteFiles()],['FolderPlus','새 폴더',()=>edit()],['AppWindow','새 창',()=>openWindows([cur.path])],['RefreshCw','새로 고침',refresh],['CheckSquare','전체 선택',selectAll]]);
 const i=+el.dataset.n,f=entries[i];if(!sel.has(f.path))choose(i);
 const paths=folderPaths();
 const items=[['FolderOpen','열기',()=>openFile(f)]];
 if(paths.length)items.push(...openItems(paths));
 items.push(['Copy','복사',()=>copySelection(false)],['Scissors','잘라내기',()=>copySelection(true)]);
 if(f.dir&&sel.size===1)items.push(['Clipboard','이 폴더에 붙여넣기',()=>pasteFiles(f.path)]);
 items.push(['Files','다른 위치에 복사…',()=>transfer(false)],['FolderInput','다른 위치로 이동…',()=>transfer(true)]);
 if(sel.size===1)items.push(['Pencil','이름 변경',()=>edit(f)],['Clipboard','경로 복사',()=>rpc('clipboard',{path:f.path}).then(()=>toast('경로를 복사했습니다'))]);
 items.push(['Trash2','삭제',()=>confirmRemoval(false)]);
 popup(e.clientX,e.clientY,items);
 menu.lastChild.classList.add('removeAction');menu.lastChild.insertAdjacentHTML('beforeend','<kbd>Del</kbd>');
}
let markedTarget=null,dragScroll,dragTimer;
function clearDrop(){
 markedTarget?.classList.remove('dropHere');markedTarget=null;
 $('drop').style.display='none';clearInterval(dragScroll?.id);dragScroll=null;clearTimeout(dragTimer);
}
function stopDrag(){gesture=null;clearDrop()}
function dropAt(x,y){
 const el=document.elementFromPoint(x,y);
 if(!el||dlg.open)return;
 const direct=el.closest('[data-target]');
 if(direct)return [direct,direct.dataset.target];
 if(!el.closest('#files')||!cur||loading)return;
 const item=el.closest('.file'),f=item&&entries[+item.dataset.n];
 if(f?.dir)return [item,f.path];
 return [files,cur.path];
}
function dragHint(x,y,copy,count){
 if(gesture)gesture.copy=copy;
 const hit=dropAt(x,y);if(!hit){clearDrop();return}
 const [el,target]=hit;
 if(el!==markedTarget){
  markedTarget?.classList.remove('dropHere');el.classList.add('dropHere');markedTarget=el;
 }
 const bubble=$('drop');
 const title=(count>1?count+'개 ':'')+(copy?'복사':'이동')+' → '+label(target);
 if(bubble.textContent!==title)bubble.textContent=title;
 bubble.style.display='block';
 bubble.style.left=Math.max(6,Math.min(x+15,innerWidth-bubble.offsetWidth-8))+'px';
 bubble.style.top=(y>innerHeight-52?y-45:y+17)+'px';
 const region=el.closest('#files,#tabs,#places');
 if(region){
  const r=region.getBoundingClientRect(),h=region.id==='tabs';
  const step=(h?x-r.left:y-r.top)<25?-16:(h?r.right-x:r.bottom-y)<25?16:0;
  if(step){
   if(!dragScroll||dragScroll.region!==region||dragScroll.step!==step){
    clearInterval(dragScroll?.id);
    dragScroll={region,step,id:setInterval(()=>{region.scrollBy(h?step:0,h?0:step);if(gesture)dragHint(gesture.px,gesture.py,gesture.copy,gesture.paths.length)},70)};
   }
  }else{clearInterval(dragScroll?.id);dragScroll=null}
 }else{clearInterval(dragScroll?.id);dragScroll=null}
 return target;
}
function wireWorkspace(){
 shapes.Scissors='<circle cx="6" cy="6" r="3"/><circle cx="6" cy="18" r="3"/><path d="M8.2 8.2 20 20M8.2 15.8 20 4"/>';
 $('activity').title='전송 내역';$('settings').title='설정';
 $('activity').setAttribute('aria-label','전송 내역');$('settings').setAttribute('aria-label','설정');
 $('addTab').onclick=()=>openTabs([cur?.path||info.home]);
 $('addWindow').onclick=()=>openWindows([cur?.path||info.home]);
 $('tabs').onwheel=e=>{if(e.deltaY){e.preventDefault();$('tabs').scrollLeft+=e.deltaY}};
 files.oncontextmenu=fileMenu;
 files.onauxclick=e=>{const el=e.target.closest('.file'),f=el&&entries[+el.dataset.n];if(f?.dir&&e.button===1)openTabs([f.path])};
 files.onpointerdown=e=>{
  if(e.button!==0||!cur||loading||e.target.closest('.check')||e.pointerType==='touch')return;
  const item=e.target.closest('.file');if(!item)return;
  files.setPointerCapture(e.pointerId);
  const path=entries[+item.dataset.n].path;
  gesture={x:e.clientX,y:e.clientY,id:e.pointerId,path,paths:sel.has(path)?[...sel]:[path]};
 };
 window.addEventListener('pointermove',e=>{
  const g=gesture;if(!g||e.pointerId!==g.id)return;
  if(!(e.buttons&1)){stopDrag();return}
  const x=e.clientX,y=e.clientY;
  if(!g.drag){
   if(Math.hypot(x-g.x,y-g.y)<5)return;
   g.drag=true;lastIndex=-1;$('toast').textContent='';
   if(!sel.has(g.path)){sel=new Set(g.paths);paint();bottom()}
  }
  g.px=x;g.py=y;
  if(x<0||x>=innerWidth||y<0||y>=innerHeight){
   if(files.hasPointerCapture(g.id))files.releasePointerCapture(g.id);
   stopDrag();rpc('dragFiles',{paths:g.paths,copy:e.ctrlKey});return;
  }
  dragHint(x,y,e.ctrlKey,g.paths.length);
 });
 window.addEventListener('pointerup',e=>{
  const g=gesture;if(!g||e.pointerId!==g.id)return;
  const target=g.drag&&dropAt(e.clientX,e.clientY)?.[1];stopDrag();
  if(!g.drag)return;
  blockClick();
  if(target)quickTransfer(g.paths,target,!e.ctrlKey);
 });
 window.addEventListener('mouseup',e=>{
  if(!cur||dlg.open)return;
  if(e.button===3||e.button===4){e.preventDefault();$(e.button===3?'back':'forward').click()}
 });
 window.addEventListener('pointercancel',stopDrag);
 window.addEventListener('blur',stopDrag);
 for(const evt of ['keydown','keyup'])window.addEventListener(evt,e=>{
  if(!gesture?.drag)return;
  if(e.key==='Escape'){const id=gesture.id;stopDrag();if(files.hasPointerCapture(id))files.releasePointerCapture(id);blockClick();e.stopImmediatePropagation();e.preventDefault()}
  else if(e.key==='Control')dragHint(gesture.px,gesture.py,e.ctrlKey,gesture.paths.length);
 },true);
 window.addEventListener('dragstart',e=>e.preventDefault());
 window.addEventListener('dragover',e=>{
  e.preventDefault();
  if(!e.dataTransfer.types.includes('Files')){e.dataTransfer.dropEffect='none';return}
  const target=dragHint(e.clientX,e.clientY,e.ctrlKey,e.dataTransfer.items.length);
  // The transfer engine owns deletion after verification. Do not tell an
  // external drag source to remove its originals when the drop is queued.
  e.dataTransfer.dropEffect=target?'copy':'none';
  clearTimeout(dragTimer);dragTimer=setTimeout(clearDrop,700);
 });
 window.addEventListener('dragleave',e=>{if(!e.relatedTarget)clearDrop()});
 window.addEventListener('drop',async e=>{
  e.preventDefault();clearDrop();
  const target=dropAt(e.clientX,e.clientY)?.[1];if(!target)return;
  const files=[...e.dataTransfer.files];if(!files.length)return;
  const paths=await rpc('drop',{},files);
  if(paths.length!==files.length)throw Error('일부 항목의 Windows 경로를 읽지 못했습니다.');
  quickTransfer(paths,target,!e.ctrlKey);
 });
}
function blockClick(){
 const skip=e=>{e.preventDefault();e.stopImmediatePropagation()};
 window.addEventListener('click',skip,{capture:true,once:true});
 setTimeout(()=>window.removeEventListener('click',skip,true),0);
}
