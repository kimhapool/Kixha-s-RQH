'use strict';
const $=id=>document.getElementById(id),esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const ico=k=>`<svg aria-hidden="true" class="ico" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.85" stroke-linecap="round" stroke-linejoin="round">${shapes[k]||shapes.File}</svg>`;
const btn=(key,label='',title='',cls='',id='')=>`<button class="${cls}" title="${esc(title||label)}" ${id?'id="'+id+'"':''}>${key?ico(key):''}${esc(label)}</button>`;
const folder=`<span class="art"><svg viewBox="0 0 86 68"><defs>
<linearGradient id="backF" x2=".35" y2="1"><stop stop-color="#92ebff"/><stop offset=".32" stop-color="#3397f1"/><stop offset="1" stop-color="#2458ce"/></linearGradient>
<linearGradient id="faceF" x1=".25" x2=".56" y2="1"><stop stop-color="#9eeeff"/><stop offset=".4" stop-color="#5bc5ff"/><stop offset="1" stop-color="#3c91f9"/></linearGradient>
</defs><path d="M4 55V13Q4 6 11 6H30C36 6 37 13 43 13H75Q82 13 82 20V55Z" fill="url(#backF)" stroke="#b2eeff" stroke-width=".65"/>
<rect x="9" y="18" width="68" height="34" rx="4" fill="#b6dcff"/><rect x="8" y="20" width="70" height="33" rx="4" fill="#eefbff"/>
<path d="M3 29Q2 23 9 23H77Q84 23 83 30L81 56Q80.5 63 74 63H12Q5.5 63 5 56Z" fill="url(#faceF)" stroke="#9cdfff" stroke-width=".8"/>
<path d="M4 30Q3 24 10 24H76Q82 24 82 29" stroke="#dafeff" fill="none" stroke-width="1.2"/><path d="M6 55Q6 62 13 62H73Q80 62 80 55" stroke="#2575f1" opacity=".6" fill="none"/></svg></span>`;
const types=[['jpg jpeg png heic webp gif bmp svg ico tiff raw avif','Image',160,'이미지'],['pdf','FileText',353,'PDF'],['mp4 mkv mov webm avi wmv','Film',262,'동영상'],['mp3 flac wav ogg m4a','Music',322,'오디오'],['zip rar 7z gz tar iso','Archive',34,'압축 파일'],['xls xlsx csv','FileSpreadsheet',145,'스프레드시트'],['js py cs html css json xml ts cpp','FileCode',199,'코드'],['exe msi appx','AppWindow',235,'응용 프로그램'],['ppt pptx','Layers',14,'프레젠테이션'],['txt hwp hwpx doc docx md','AlignLeft',216,'문서']];
const ext=f=>f.name.split('.').pop().toLowerCase(),kind=f=>types.find(t=>t[0].split(' ').includes(ext(f)))||['','File',214,'파일'];
const cache=new Map();
function art(f){
 if(f.dir)return folder;
 const thumb=pref.thumbs&&/\.(jpg|jpeg|png|gif|bmp)$/i.test(f.name);
 const k=thumb?f.path+'|'+f.date:'ext:'+ext(f);
 const wrap=url=>url?`<img class="shell ${thumb?'photo':''}" src="${url}" draggable="false">`:ico(kind(f)[1]);
 if(!cache.has(k)){
  if(cache.size>450)cache.delete(cache.keys().next().value);
  cache.set(k,null);
  rpc('art',{path:f.path,thumb}).then(url=>{
   cache.set(k,url);document.querySelectorAll('[data-art]').forEach(el=>{if(el.dataset.art===k)el.innerHTML=wrap(url)});
  }).catch(()=>cache.delete(k));
 }
 return `<span class="art" data-art="${esc(k)}">${wrap(cache.get(k))}</span>`;
}
function theme(){
 document.body.classList.toggle('light',pref.theme==='light'||(pref.theme==='system'&&matchMedia('(prefers-color-scheme:light)').matches));
 document.body.classList.toggle('calm',!pref.effects);
}
matchMedia('(prefers-color-scheme:light)').addEventListener('change',()=>pref&&theme());
const fmt=n=>{let i=0;while(n>=1024&&i<4){n/=1024;i++}return n.toLocaleString('ko',{maximumFractionDigits:n<10?2:1})+' '+['B','KB','MB','GB','TB'][i]};
const clock=n=>[Math.floor(n/3600),Math.floor(n/60)%60,Math.floor(n)%60].map(x=>('0'+x).slice(-2)).join(':');
const date=n=>{const d=new Date(n),z=x=>('0'+x).slice(-2);return d.getFullYear()+'.'+z(d.getMonth()+1)+'.'+z(d.getDate())+' '+z(d.getHours())+':'+z(d.getMinutes())};
const short=p=>p.split('\\').filter(Boolean).pop()||p;
const collator=new Intl.Collator('ko',{numeric:true,sensitivity:'base'}),cmp=(a,b)=>collator.compare(a.name,b.name);
let seq=0,requests=new Map(),jobs=[],info,pref,places=[],drives=[],cur,entries=[],sel=new Set(),anchor=-1,cursor=-1,back=[],forward=[],rev=0,loading=false,toastTimer,updateMsg='',mode='',pending,fetchId=0;
const modes={auto:'자동 최적화',max:'최대 성능',robo:'Robocopy',robo32:'Robocopy /MT:32',quiet:'저부하'},conflicts={keep:'둘 다 유지',skip:'건너뛰기',replace:'덮어쓰기'},sorts={name:'이름순',date:'최근 수정순',size:'큰 파일순',type:'종류순'};
const dlg=$('dialog'),files=$('files'),menu=$('menu');
function rpc(cmd,args={},objects){
 return new Promise((resolve,reject)=>{
  const id=++seq;requests.set(id,{resolve,reject});const data={id,cmd,...args};
  if(objects)chrome.webview.postMessageWithAdditionalObjects(data,objects);else chrome.webview.postMessage(data);
 });
}
function toast(msg){
 const t=$('toast');if(dlg.open)dlg.append(t);else document.body.append(t);
 t.textContent=msg;clearTimeout(toastTimer);toastTimer=setTimeout(()=>t.textContent='',3500);
}
window.onunhandledrejection=e=>toast(e.reason?.message||String(e.reason));
window.onerror=msg=>toast(msg);
// The splash and the initial directory listing run independently.
const reducedMotion=matchMedia('(prefers-reduced-motion: reduce)');
const intro=$('intro');
let introStarted=false;
function endIntro(){
 if(!intro.isConnected)return;
 intro.remove();
 window.removeEventListener('keydown',endIntro,true);
 window.removeEventListener('dragenter',endIntro,true);
 reducedMotion.removeEventListener('change',endIntro);
}
function beginIntro(){
 if(!intro.isConnected||introStarted)return;
 introStarted=true;
 if(reducedMotion.matches){endIntro();return}
 const out='cubic-bezier(.23,1,.32,1)', glide='cubic-bezier(.32,.72,0,1)';
 const logo=intro.querySelector('.cat-mark'),title=intro.querySelector('.brand-mask span');
 const wordmark=intro.querySelector('.wordmark');
 const move=(el,frames,duration,delay=0,easing=out)=>el.animate(frames,{duration,delay,easing,fill:'both'});
 // Keep the icon centred until the actual font metrics are known.
 const start=(wordmark.offsetWidth-logo.offsetWidth)/2;
 move(logo,[{transform:'translateX('+start+'px)'},{transform:'translateX(0)'}],420,55,glide);
 move(logo.firstElementChild,[{transform:'scale(1)'},{transform:'scale(1.045) rotate(-3deg)',offset:.42},{transform:'scale(1) rotate(0)'}],400,20,'ease-in-out');
 move(intro.querySelector('.intro-glow'),[{opacity:0},{opacity:1}],390);
 move(title,[{opacity:0,transform:'translateX(-24px)'},{opacity:1,transform:'translateX(0)'}],340,175);
 const glint=logo.lastElementChild;
 glint.style.opacity='1';
 glint.animate([{transform:'translateX(-95px)'},{transform:'translateX(95px)'}],{duration:360,delay:255,easing:'ease-in-out',fill:'both',pseudoElement:'::after'});
 move(wordmark,[{transform:'scale(1)',opacity:1},{transform:'scale(.96)',opacity:0}],190,750,'ease-out');
 const finish=move(intro,[{opacity:1},{opacity:0}],200,785,'ease-out');
 finish.onfinish=endIntro;
 setTimeout(endIntro,1300);
}
intro.addEventListener('pointerdown',e=>{e.preventDefault();endIntro()});
window.addEventListener('keydown',endIntro,true);
window.addEventListener('dragenter',endIntro,true);
reducedMotion.addEventListener('change',endIntro);
setTimeout(endIntro,2400);
function leaving(){
 if(reducedMotion.matches)return;
 document.body.classList.add('leaving');
 document.body.animate([{transform:'scale(1)'},{transform:'translateY(5px) scale(.982)'}],{duration:180,easing:'cubic-bezier(.32,.72,0,1)',fill:'forwards'});
}

const live=j=>['대기 중','분석 중','복사 중','이동 중'].includes(j.state);
chrome.webview.addEventListener('message',({data:d})=>{
 if(d.id){let r=requests.get(d.id);requests.delete(d.id);if(r)d.error?r.reject(Error(d.error)):r.resolve(d.value);return}
 removalEvent(d);workspaceEvent(d);undoEvent(d);
 if(d.type==='leaving'){leaving();return}
 if(d.type==='queue'){jobs=d.jobs;$('badge').textContent=jobs.filter(live).length||'';if(mode==='jobs')renderJobs();if(pref)updateSpeed()}
 if(d.type==='finish'){if(!dlg.open)toast(d.job.name+' · '+d.job.state+(d.job.skipped?' ('+d.job.skipped+'개)':''));if(!loading)refresh();updateDrives()}
 if(d.type==='update'){updateMsg=d.message;if($('updateMsg'))$('updateMsg').textContent=d.message}
 if(d.type==='error')toast(d.error);
 if(d.type==='window')document.querySelectorAll('.edge').forEach(el=>el.hidden=d.max);
});

function label(path){return places.find(x=>x.path===path)?.name||short(path)}
function go(path){return navigate(path)}
async function navigate(path,action='go'){
 if(!path)return;
 if(!cur&&action!=='restore')action='restore';
 const id=++rev;loading=action!=='refresh';files.setAttribute("aria-busy","true");
 try{
  const next=await rpc('list',{path,folders:false});if(id!==rev||((action==='refresh'||action==='undo')&&gesture))return;
  const changed=cur?.path!==next.path;
  if(changed&&action!=="restore"){
   lastClick=0;lastIndex=-1;
   if(cur&&action==='go'){back.push(cur.path);forward=[]}
   if(action==='back'){forward.push(cur.path);back.pop()}
   if(action==='forward'){back.push(cur.path);forward.pop()}
   files.scrollTop=0;$('search').value='';sel.clear();
  }else sel=new Set(next.entries.filter(f=>sel.has(f.path)).map(f=>f.path));
  cur=next;pref.last=cur.path;activeTab.path=cur.path;
  if(changed){drawTabs();save();rpc('caption',{path:cur.path})}
  document.title=label(cur.path)+' — Copycat';
  $('back').disabled=!back.length;$('forward').disabled=!forward.length;$('up').disabled=!cur.parent;
  $('title').textContent=label(cur.path);$('title').title=cur.path;
  crumbs();side();filter(false);
  if(action==='restore'){
   files.scrollTop=activeTab.top;cursor=entries.findIndex(f=>f.path===activeTab.cursorPath);anchor=entries.findIndex(f=>f.path===activeTab.anchorPath);
   paint();
  }
 }catch(e){if(id===rev){
  if(action==='undo'){
   const parent=path.replace(/\\[^\\]+\\?$/,'').replace(/^([a-z]:)$/i,'$1\\');
   if(parent&&parent!==path)return navigate(parent,'undo');
   if(path!==info.home)return navigate(info.home,'restore');
  }
  toast(e.message);if(!cur&&path!==info.home){activeTab.term='';$('search').value='';return navigate(info.home)}}}
 finally{if(id===rev){loading=false;files.removeAttribute('aria-busy')}}
}
function refresh(){if(cur)return navigate(cur.path,'refresh')}
function crumbs(){
 const c=$('crumbs');let p=cur.path,parts=[];
 while(p&&parts.length<3){
  parts.unshift(p);if(p===info.home||p.endsWith('\\'))break;
  const i=p.lastIndexOf('\\');if(i<2)break;
  p=p.slice(0,i===2?3:i);
 }
 c.innerHTML=parts.map((x,i)=>(i?ico('ChevronRight'):'')+`<button title="${esc(x)}"><span class="cut">${esc(label(x))}</span></button>`).join('');
 c.querySelectorAll('button').forEach((b,i)=>pathActions(b,parts[i],()=>i===parts.length-1?address():go(parts[i])));
}
function address(){
 $('crumbs').innerHTML='<input class="field" aria-label="경로" id="address">';
 const a=$('address');a.value=cur.path;a.focus();a.select();a.onblur=crumbs;
 a.onkeydown=e=>{if(e.key==='Enter'){e.stopPropagation();const p=a.value.trim();a.blur();if(e.altKey)openTabs([p]);else go(p)}if(e.key==='Escape'){e.stopPropagation();a.blur()}};
}
function placeList(target,active,choose,recent=false){
 let paths=[];
 const button=(p,k,n,extra='')=>{
  paths.push(p);return `<button title="${esc(p)}" class="${active===p?'active ':''}${extra?'drive':''}">${ico(k)}<span class="grow"><span class="cut" style="display:block">${esc(n)}</span>${extra}</span></button>`;
 };
 let html='';
 if(recent&&pref.recent.length)html+='<div class="sub">최근 대상</div>'+pref.recent.map(p=>button(p,'Clock',label(p))).join('');
 html+='<div class="sub">즐겨찾기</div>'+places.map(v=>button(v.path,v.icon,v.name)).join('')+pref.pins.map(p=>button(p,'FolderHeart',label(p))).join('');
 html+='<div class="sub">드라이브</div>'+drives.map(d=>button(d.path,d.kind==='USB'?'Usb':'HardDrive',d.name+' ('+d.path.slice(0,2)+')',recent?'':`<span class="meter ${d.free/d.total<.05?'low':''}"><em style="width:${100-100*d.free/d.total}%"></em></span><small>${fmt(d.free)} 여유</small>`)).join('');
 target.innerHTML=html;target.querySelectorAll('button').forEach((b,i)=>{if(recent)b.onclick=()=>choose(paths[i]);else pathActions(b,paths[i],()=>choose(paths[i]))});
}
function side(){
 placeList($('places'),cur?.path,go);
 const fixed=places.some(x=>x.path===cur?.path),pin=pref.pins.includes(cur?.path);$('pin').hidden=fixed;$('pin').style.display=fixed?'none':'';
 $('pin').classList.toggle('saved',pin);$('pin').title=pin?'즐겨찾기 해제':'즐겨찾기에 추가';
}
async function updateDrives(){drives=await rpc('drives');side();if($('quick'))placeList($('quick'),pending?.target,pick,true)}
function filter(reset=true){
 if(!cur)return;
 const term=$('search').value.toLowerCase(),sort=pref.sort;
 entries=cur.entries.filter(e=>e.name.toLowerCase().includes(term)).sort((a,b)=>Number(b.dir)-Number(a.dir)||(sort==='date'?b.date-a.date:sort==='size'?b.size-a.size:sort==='type'?ext(a).localeCompare(ext(b)):0)||cmp(a,b));
 if(reset){files.scrollTop=0;sel.clear()}cursor=anchor=-1;
 $('count').textContent=entries.length.toLocaleString()+'개';
 $('list').classList.toggle('on',pref.view==='list');$('grid').classList.toggle('on',pref.view==='grid');
 $('columns').classList.toggle('visible',pref.view==='list');
 $('columns').innerHTML=['name','type','size','date'].map(k=>btn(pref.sort===k?'ArrowDown':'',({name:'이름',type:'종류',size:'크기',date:'수정한 날짜'})[k])).join('');
 $('columns').querySelectorAll('button').forEach((b,i)=>b.onclick=()=>sortBy(['name','type','size','date'][i]));
 paint();bottom();
}
let cols=1,rh=126,raf;
function paint(){
 const grid=pref.view==='grid';const box=$('items');
 if(!entries.length){box.style.height='100%';box.innerHTML=`<div class="empty">${ico($('search').value?'Search':'FolderOpen')}${$('search').value?'검색 결과가 없습니다':'빈 폴더'}</div>`;return}
 cols=grid?Math.max(1,Math.floor(box.clientWidth/124)):1;rh=grid?126:43;
 box.style.height=Math.ceil(entries.length/cols)*rh+'px';
 let start=Math.max(0,(Math.floor(files.scrollTop/rh)-1)*cols),stop=Math.min(entries.length,(Math.ceil((files.scrollTop+files.clientHeight)/rh)+1)*cols),html='';
 for(let i=start;i<stop;i++){
  const f=entries[i],selected=sel.has(f.path),type=f.link?'연결 항목':f.dir?'폴더':kind(f)[3],size=f.dir?'—':fmt(f.size);
  const check=`<span class="check">${selected?ico('Check'):''}</span>`;
  const content=art(f)+`<span class="name cut" style="white-space:${grid?'normal':'nowrap'}">${esc(f.name)}</span>`;
  html+=`<div class="file ${cutSet.has(pathKey(f.path))?'cutFile':''} ${grid?'tile':'row'} ${selected?'sel':''} ${cursor===i?'focused':''}" data-n="${i}" role="option" aria-selected="${selected}" title="${esc(f.name)}&#10;${type} · ${size} · ${date(f.date)}" style="top:${Math.floor(i/cols)*rh}px;left:${i%cols*100/cols}%;width:${100/cols}%">${grid?content+check:`<div class="flex" style="gap:0">${check}${content}</div><small class="cut">${type}</small><small>${size}</small><small>${date(f.date)}</small>`}</div>`;
 }
 box.innerHTML=html;
}
function bottom(){
 document.body.classList.toggle('marked',!!sel.size);updateSpeed();
 $('remove').disabled=$('copy').disabled=$('move').disabled=!sel.size;
 $('select').classList.toggle('blue',sel.size>0);
 let size=0;let dirs=0;if(sel.size)for(const f of entries)if(sel.has(f.path)){size+=f.size;dirs+=+f.dir}
 $('selection').textContent=sel.size?sel.size.toLocaleString()+'개 선택'+(size&&!dirs?' · '+fmt(size):''):'전체 선택';
}
function updateSpeed(){
 const j=jobs.find(live);$('speed').innerHTML=ico(j?'Activity':'Gauge')+(j?(j.paused?'일시 정지':j.rate?fmt(j.rate)+'/s':j.state):modes[pref.mode]);
}
function choose(i,add=false,shift=false){
 if(!add)sel.clear();
 if(i>=0&&entries[i]){
  if(shift&&anchor>=0&&anchor<entries.length)for(let j=Math.min(i,anchor);j<=Math.max(i,anchor);j++)sel.add(entries[j].path);
  else{let p=entries[i].path;if(add&&sel.has(p))sel.delete(p);else sel.add(p);anchor=i}
 }else anchor=-1;
 cursor=-1;paint();bottom();
}
function selectAll(all=false){sel=all!==true&&sel.size===entries.length?new Set():new Set(entries.map(f=>f.path));paint();bottom()}
function openFile(f){if(!f)return;if(f.dir)go(f.path);else rpc('open',{path:f.path})}
let lastClick=0,lastIndex=-1;
files.onclick=e=>{
 let el=(e.target===files&&e.detail?document.elementFromPoint(e.clientX,e.clientY):e.target)?.closest('.file');files.focus({preventScroll:true});if(!el){choose(-1);return}
 let i=+el.dataset.n,add=e.ctrlKey||!!e.target.closest('.check');
 if(i===lastIndex&&!add&&!e.shiftKey&&performance.now()-lastClick<400){lastClick=0;openFile(entries[i]);return}
 lastIndex=i;lastClick=add?0:performance.now();choose(i,add,e.shiftKey);
};
files.onscroll=()=>{cancelAnimationFrame(raf);raf=requestAnimationFrame(paint);hideMenu()};
new ResizeObserver(()=>{if(pref)paint()}).observe(files);
function hideMenu(){menu.style.display='none'}
function popup(x,y,items){
 menu.innerHTML=items.map(([k,name])=>k==='Undo2'?btn(k,name).replace('</button>','<kbd>Ctrl+Z</kbd></button>'):btn(k,name)).join('');menu.style.display='block';menu.scrollTop=0;
 menu.style.left=Math.min(x,innerWidth-menu.offsetWidth-10)+'px';menu.style.top=Math.min(y,innerHeight-menu.offsetHeight-10)+'px';
 [...menu.children].forEach((b,i)=>b.onclick=()=>{hideMenu();items[i][2]()});
}
document.addEventListener('pointerdown',e=>{if(!menu.contains(e.target))hideMenu()});
function sortBy(k){pref.sort=k;save();filter(false)}
function view(v){pref.view=v;save();files.scrollTop=0;filter(false)}
function show(key,title,icon,body,cls=''){
 hideMenu();if($('toast')){document.body.append($('toast'));$('toast').textContent=''}
 mode=key;dlg.className=cls;dlg.innerHTML=`<div class="titlebar">${ico(icon)}<h2>${esc(title)}</h2>${btn('X','','닫기','','dismiss')}</div>`+body;
 $('dismiss').onclick=()=>dlg.close();if(!dlg.open)dlg.showModal();
}
dlg.onclose=()=>{finishRemovalDialog();mode='';pending=null;if($('toast')){document.body.append($('toast'));$('toast').textContent=''}dlg.innerHTML=''};
function opts(map,value){return Object.entries(map).map(([k,v])=>`<option value="${k}" ${String(value)===k?'selected':''}>${esc(v)}</option>`).join('')}
function edit(f,inside=false){
 const html=`<div class="inner"><input id="name" class="field" placeholder="폴더 이름" value="${esc(f?.name||'새 폴더')}"></div><div class="foot">${btn('','취소','','','abort')}${btn('Check',f?'변경':'만들기','','primary','submit')}</div>`;
 show('edit',f?'이름 변경':'새 폴더',f?'Pencil':'FolderPlus',html,'compact');
 const done=()=>inside?destination():dlg.close();
 $('name').focus();$('name').select();$('abort').onclick=$('dismiss').onclick=done;
 $('submit').onclick=async()=>{
  const result=await rpc(f?'rename':'folder',{path:f?.path||(inside?pending.target:cur.path),name:$('name').value});
  if(inside){pending.target=result;destination()}else{dlg.close();await refresh();choose(entries.findIndex(e=>e.path===result))}
 };
 $('name').onkeydown=e=>{if(e.key==='Enter')$('submit').click()};
}
function transfer(move,paths=[...sel],drop=false){
 if(!paths.length||!cur||loading)return;
 pending={move,paths,drop,target:drop?cur.path:pref.recent[0]||cur.path,conflict:pref.conflict};
 destination();
}
function destination(){
 const p=pending,action=p.move?'이동':'복사';
 show('pick','대상 폴더 선택',p.move?'FolderInput':'Copy',`<div class="pathbar">${btn('ArrowUp','','상위 폴더','','parent')}<input id="target" class="field" aria-label="대상 경로">${btn('ArrowRight','','경로 열기','','visit')}${btn('FolderPlus','','새 폴더','','create')}${btn('ExternalLink','','Windows 폴더 선택','','browse')}</div>
 <div class="split"><div class="quick scroll" id="quick"></div><div class="picklist grow scroll" id="picklist"></div></div>
 <div id="summary" class="flex"><b class="cut" title="${esc(p.paths[0])}">${esc(short(p.paths[0]))}</b><small style="flex:none">${p.paths.length>1?'외 '+(p.paths.length-1)+'개':''}</small><div class="grow"></div><small id="free"></small></div>
 <div id="notice" class="note"></div><div class="foot">${p.drop?'<select id="op">'+opts({copy:'복사',move:'이동'},p.move?'move':'copy')+'</select>':''}<span class="muted">같은 이름</span><select id="conflict">${opts(conflicts,p.conflict)}</select><div class="grow"></div>${btn('','취소','','','abort')}${btn('ArrowRight','여기에 '+action,'','primary','start')}</div>`,'wide');
 $('abort').onclick=()=>dlg.close();$('parent').onclick=()=>pick(p.parent);
 $('target').onkeydown=e=>{if(e.key==='Enter')pick(e.target.value.trim())};
 $('target').oninput=()=>{$('start').disabled=$('create').disabled=true};
 $('visit').onclick=()=>pick($('target').value.trim());
 $('browse').onclick=async()=>{let path=await rpc('pick',{path:p.target});if(path)pick(path)};
 $('create').onclick=()=>edit(null,true);
 $('conflict').onchange=e=>{p.conflict=e.target.value;notice()};
 if(p.drop)$('op').onchange=e=>{p.move=e.target.value==='move';$('start').innerHTML=ico('ArrowRight')+(p.move?'여기에 이동':'여기에 복사');notice()};
 $('start').onclick=async()=>{
  if(p.conflict==='replace'&&!confirmReplace())return;
  $('start').disabled=true;
  try{await submitTransfer(p);if(p===pending)activity()}finally{if(p===pending&&$('start'))$('start').disabled=false}
 };
 function confirmReplace(){
  if(p.confirmed)return true;
  p.confirmed=true;$('start').className='danger';$('start').textContent='덮어쓰기 확인';return false;
 }
 pick(p.target);updateDrives();
}
function notice(){
 pending.confirmed=false;
 $('start').className='primary';$('start').innerHTML=ico('ArrowRight')+(pending.move?'여기에 이동':'여기에 복사');
 $('notice').textContent=pending.conflict==='replace'?'같은 이름의 폴더는 병합하고 파일은 교체합니다.':pending.move?'이동이 완료된 항목은 원래 위치에서 사라집니다.':'';
}
async function pick(path){
 if(!path||mode!=='pick')return;
 const id=++fetchId,p=pending;$('target').value=path;$('start').disabled=$('create').disabled=true;
 placeList($('quick'),path,pick,true);$('picklist').textContent='불러오는 중…';
 try{
  const r=await rpc('list',{path,folders:true});if(id!==fetchId||mode!=='pick'||p!==pending)return;
  p.target=r.path;p.parent=r.parent;$('target').value=p.target;$('parent').disabled=!p.parent;$('create').disabled=$('start').disabled=false;
  const d=drives.find(x=>p.target.toLowerCase().startsWith(x.path.toLowerCase()));$('free').textContent=d?fmt(d.free)+' 여유':'';
  const list=$('picklist');list.scrollTop=0;r.entries.sort(cmp);
  list.innerHTML=r.entries.map(f=>`<button title="${esc(f.name)}">${folder}<span class="grow cut">${esc(f.name)}</span>${ico('ChevronRight')}</button>`).join('')||`<div class="empty">${ico('FolderOpen')}하위 폴더 없음</div>`;
  list.querySelectorAll('button').forEach((b,i)=>b.onclick=()=>pick(r.entries[i].path));notice();
 }catch(e){if(id===fetchId&&mode==='pick')$('picklist').textContent=e.message}
}
const omitPages=new Map();
async function showOmissions(panel,key,offset=0){
 const res=await rpc('omissions',{key,offset});
 if(!panel.isConnected)return;
 omitPages.set(key,offset);
 const rows=panel.querySelector('.omitted');
 rows.innerHTML=res.items.map(x=>`<div><b>${esc(x.reason)}</b><span>${esc(x.path)}</span></div>`).join('')||'<p>이전 버전의 기록에는 경로가 없습니다.</p>';
 const pages=panel.querySelector('.pages');
 pages.innerHTML=res.count>50?btn('ChevronLeft','','이전 목록')+`<small>${offset+1}–${offset+res.items.length} / ${res.count}</small>`+btn('ChevronRight','','다음 목록'):'';
 if(res.count>50){
  const [prev,next]=pages.querySelectorAll('button');
  prev.disabled=!offset;next.disabled=offset+50>=res.count;
  prev.onclick=()=>showOmissions(panel,key,offset-50);
  next.onclick=()=>showOmissions(panel,key,offset+50);
 }
 rows.scrollTop=0;
}
function activity(){
 show('jobs','전송 내역','ArrowRightLeft','<div class="inner scroll" id="jobs" style="max-height:min(59vh,500px);min-height:205px"></div><div class="foot">'+btn('Trash2','기록 지우기','전송 내역과 실행 취소 기록 지우기','','clear')+btn('Undo2','실행 취소','Ctrl+Z','','undoLast')+'<div class="grow"></div>'+btn('','닫기','','secondary','finish')+'</div>');
 $('clear').onclick=()=>rpc('clear');$('finish').onclick=()=>dlg.close();renderJobs();
}
function renderJobs(){
 const host=$('jobs');if(!host||host.matches(':active'))return;
 const oldPanels=new Map([...host.querySelectorAll('.omissions[open]')].map(el=>[el.dataset.key,el]));
 const saved=host.scrollTop,opened=[...host.querySelectorAll('details[open]')].map(x=>x.dataset.key);
 renderUndo();$('clear').disabled=undoState.busy||(!undoState.ticket&&!jobs.some(j=>!live(j)));
 host.innerHTML=jobs.map(j=>{
  const active=live(j),pct=j.state==='완료'?100:Math.min(100,j.total?100*j.bytes/j.total:j.files?100*j.done/j.files:0),err=j.state==='오류';
  const speed=j.rate?fmt(j.rate)+'/s':'',rem=j.rate&&j.total>j.bytes&&active?'약 '+clock((j.total-j.bytes)/j.rate)+' 남음':'';
  return `<div class="job" data-key="${j.id}"><div class="flex">${ico(j.move?'FolderInput':'Copy')}<b class="cut grow" title="${esc(j.name)}">${esc(j.name)}</b>
  <span class="${err||(!active&&j.skipped)?'warn':active?'blue':j.state==='완료'?'good':'muted'}">${j.paused?'일시 정지':esc(j.state)} ${active?Math.floor(pct)+'%':''}</span>
  ${active?btn(j.paused?'Play':'Pause','',j.paused?'계속':'일시 정지','pause')+btn('X','','취소','cancel'):btn('FolderOpen','','대상 열기','visit')}</div>
  <div class="stat"><span class="cut" title="${esc(j.target)}">${j.move?'이동':'복사'} → ${esc(j.target)}</span></div>
  ${active?`<div class="meter"><em style="width:${pct}%"></em></div><small class="cut" style="display:block">${esc(j.current)}</small>`:''}
  <div class="stat"><b class="blue">${speed}</b><span>${active&&!j.done&&j.route.includes('Robocopy')?'총 ':j.done.toLocaleString()+' / '}${j.files.toLocaleString()}개</span>${j.total?fmt(j.bytes)+' / '+fmt(j.total):''} ${active&&j.skipped?'건너뜀 '+j.skipped+'개':''} <span class="grow"></span>${rem||clock(j.elapsed)}</div>
  <div class="stat"><small>${esc(j.route)} · 동시 ${j.workers}개 ${j.checked?' · SHA-256':''}</small><div class="grow"></div><small>${esc(j.date)}</small></div>
  ${!active&&j.skipped?`<details class="omissions" data-key="omit-${j.id}"><summary class="warn">건너뛴 항목 ${j.skipped.toLocaleString()}개</summary><div class="omitted scroll"></div><div class="pages flex"></div></details>`:''}
  ${err?`<details data-key="${j.id}" ${opened.includes(j.id)?'open':''}><summary class="warn">오류 ${j.failed}개</summary>${j.errors.map(e=>'<p>'+esc(e)+'</p>').join('')}</details>`:''}</div>`;
 }).join('')||`<div class="empty">${ico('History')}전송 내역이 없습니다</div>`;
 host.scrollTop=saved;
 host.querySelectorAll('.job').forEach((el,i)=>{
  const j=jobs[i],key=j.id;
  const panel=el.querySelector('.omissions');
  if(panel){
   const prior=oldPanels.get(panel.dataset.key);
   if(prior)panel.replaceWith(prior);
   else panel.ontoggle=()=>{if(panel.open)showOmissions(panel,key,omitPages.get(key)||0)};
  }
  if(live(j)){
   el.querySelector('.pause').onclick=()=>rpc('pause',{key,pause:!j.paused});
   el.querySelector('.cancel').onclick=()=>rpc('cancel',{key});
  }else el.querySelector('.visit').onclick=()=>{dlg.close();go(j.target)};
 });
}
function settings(tab='transfer'){
 const tabs={transfer:'전송',general:'일반',updates:'업데이트',credits:'크레딧'};
 const line=(icon,text,control,detail='')=>`<div class="line">${ico(icon)}<span>${text}${detail?'<small>'+esc(detail)+'</small>':''}</span>${control}</div>`;
 const toggle=k=>`<input type="checkbox" id="${k}" aria-label="${k}" ${pref[k]?'checked':''}>`;
 const select=(k,optsMap)=>`<select id="${k}">${opts(optsMap,pref[k])}</select>`;
 const version='Copycat '+esc(info.version);
 const pages={
  transfer:line('Zap','성능 모드',select('mode',modes),info.cpu+'개 논리 프로세서 · 메모리 '+info.ram+' GB')+line('Gauge','속도 제한',select('limit',{0:'제한 없음',5:'5 MB/s',10:'10 MB/s',25:'25 MB/s',50:'50 MB/s',100:'100 MB/s',250:'250 MB/s',500:'500 MB/s'}))+line('Files','같은 이름의 항목',select('conflict',conflicts))+line('ShieldCheck','복사 후 SHA-256 검증',toggle('verify'),'다른 드라이브로 이동할 때는 항상 검증합니다.'),
  general:line('Sun','모양',select('theme',{light:'라이트',dark:'다크',system:'Windows 설정'}))+line('Image','사진 미리보기',toggle('thumbs'))+line('Eye','숨김 항목 표시',toggle('hidden'))+line('Sparkles','유리 효과',toggle('effects'))+line('History','최근 대상 폴더',btn('Trash2','비우기','','secondary','forget'))+line('Keyboard','단축키','<small>Ctrl+C 복사　Ctrl+X 잘라내기　Ctrl+V 붙여넣기<br>Ctrl+T 새 탭　Ctrl+N 새 창　F2 이름 변경<br>Delete 휴지통　Shift+Delete 영구 삭제<br>Ctrl+Z 실행 취소</small>'),
  updates:line('RefreshCw','자동 업데이트',toggle('auto'),'시작 시와 4시간마다 확인하고 전송이 끝나면 설치합니다.')+line('MonitorDown',version,btn('Download','확인 및 설치','','secondary','check'),updateMsg||'Windows x64 · MSI'),
  credits:`<div class="credits"><img src="${$('logo').src}"><h2>Copycat</h2><small>Version ${esc(info.version)}</small><div>Powered By Kixha's R.Q.H</div><small>Lucide Icons　·　Microsoft Edge WebView2　·　.NET</small></div>`
 };
 show('settings','설정','Settings',`<nav>${Object.entries(tabs).map(([k,v])=>btn('',v,'',k===tab?'on':'',k+'Tab')).join('')}</nav><div class="inner scroll" style="min-height:min(295px,55vh)">${pages[tab]}</div>`);
 Object.keys(tabs).forEach(k=>$(k+'Tab').onclick=()=>settings(k));
 dlg.querySelectorAll('input,select').forEach(el=>el.onchange=()=>{
  pref[el.id]=el.type==='checkbox'?el.checked:el.id==='limit'?+el.value:el.value;
  save();bottom();if(el.id==='thumbs')paint();if(el.id==='hidden')refresh();
 });
 if(tab==='updates'){$('check').parentElement.querySelector('small').id='updateMsg';$('check').onclick=()=>rpc('update')}
 if(tab==='general')$('forget').onclick=()=>{pref.recent=[];save();toast('최근 대상을 비웠습니다')};
}
async function init(){
 document.querySelectorAll('[data-i]').forEach(el=>el.insertAdjacentHTML('afterbegin',ico(el.dataset.i)));
 for(const [n,style,c] of [[10,'left:0;top:5px;bottom:5px;width:5px','ew'],[11,'right:0;top:5px;bottom:5px;width:5px','ew'],[12,'top:0;left:5px;right:5px;height:5px','ns'],[15,'bottom:0;left:5px;right:5px;height:5px','ns'],[13,'left:0;top:0','nwse'],[14,'right:0;top:0','nesw'],[16,'bottom:0;left:0','nesw'],[17,'bottom:0;right:0','nwse']]){
  const edge=document.createElement('div');edge.className='edge';edge.style.cssText=style+';cursor:'+c+'-resize;'+(n===13||n===14||n>15?'width:8px;height:8px':'');
  edge.onmousedown=()=>rpc('resize',{hit:n});document.body.append(edge);
 }
 for(const k of ['min','max','close'])$(k).onclick=()=>rpc(k);
 info=await rpc('init');pref=info.prefs;places=info.places;drives=info.drives;
 pref.pins=(pref.pins||[]).filter(Boolean);pref.recent=(pref.recent||[]).filter(Boolean);theme();rememberPrefs();wireWorkspace();cutSet=new Set(info.cutPaths.map(pathKey));
 const actions={back:()=>navigate(back.at(-1),'back'),forward:()=>navigate(forward.at(-1),'forward'),up:()=>go(cur?.parent),refresh:()=>{refresh();updateDrives()},grid:()=>view('grid'),list:()=>view('list'),new:()=>{if(cur)edit()},select:selectAll,copy:()=>transfer(false),move:()=>transfer(true),activity,settings:()=>settings(),speed:()=>jobs.some(live)?activity():settings(),pin:()=>{
  if(!cur)return;if(pref.pins.includes(cur.path))pref.pins=pref.pins.filter(x=>x!==cur.path);else pref.pins.push(cur.path);save();side();
 },sort:()=>{const r=$('sort').getBoundingClientRect();popup(r.left-80,r.bottom+4,Object.entries(sorts).map(([k,n])=>[k===pref.sort?'Check':'',n,()=>sortBy(k)]))}};
 for(const [k,f] of Object.entries(actions))$(k).onclick=f;
 $('remove').onclick=()=>confirmRemoval(false);
 $('selection').onclick=selectAll;$('selection').style.cursor='pointer';
 $('search').oninput=()=>filter();
 window.addEventListener('keydown',e=>{
  if(undoKey(e)||dlg.open||e.isComposing)return;
  const k=e.key.toLowerCase(),hot=e.ctrlKey;
  if(menu.style.display==='block'){
   const buttons=[...menu.children],i=buttons.indexOf(document.activeElement);
   if(['arrowup','arrowdown','home','end'].includes(k)){
    e.preventDefault();
    const next=k==='home'?0:k==='end'?buttons.length-1:k==='arrowup'?(i<=0?buttons.length-1:i-1):(i+1)%buttons.length;
    buttons[next]?.focus();return;
   }
   if(k==='escape'){hideMenu();files.focus();e.preventDefault();return}
   if(i>=0&&['enter',' '].includes(k))return;
   hideMenu();
  }
  if(tabKeys(e,k)||!cur)return;
  if(k==='escape'){if(cutSet.size&&e.target.tagName!=='INPUT'){rpc('escapeCut');$('toast').textContent=''}hideMenu();if($('search').value){$('search').value='';filter()}choose(-1);files.focus();return}
  if(hot&&k==='l'){e.preventDefault();address();return}
  if(hot&&k==='f'){e.preventDefault();$('search').focus();return}
  if(e.target.closest('input,textarea,select,[contenteditable=true]'))return;
  if(k==='contextmenu'||(e.shiftKey&&k==='f10')){const el=files.querySelector('.focused,.sel')||files;const r=el.getBoundingClientRect();fileMenu({target:el,clientX:r.x+30,clientY:r.y+25,preventDefault(){}});e.preventDefault();return}
  if(k==='delete'&&!hot&&!e.altKey&&!e.metaKey){if(!e.repeat)confirmRemoval(e.shiftKey)}
  else if(hot&&k==='a')selectAll(true);
  else if(hot&&['c','x'].includes(k)){if(!e.repeat)copySelection(k==='x')}
  else if(hot&&k==='v'){if(!e.repeat)pasteFiles()}
  else if(hot&&e.shiftKey&&k==='n')edit();
  else if(k==='f2'&&sel.size===1)edit(entries.find(f=>sel.has(f.path)));
  else if(k==='f5')actions.refresh();
  else if(k==='backspace'||(e.altKey&&k==='arrowup'))actions.up();
  else if(e.altKey&&k==='arrowleft')actions.back();
  else if(e.altKey&&k==='arrowright')actions.forward();
  else if(e.target.tagName==='BUTTON'&&['enter',' '].includes(k))return;
  else if(k==='enter'){if(folderPaths().length>1)openSelection();else openFile(entries[cursor]||entries.find(f=>sel.has(f.path)))}
  else if(k===' '&&cursor>=0){let i=cursor;choose(i,true);cursor=i;paint()}
  else if(k.startsWith('arrow')&&entries.length){
   const i=cursor<0?entries.findIndex(f=>sel.has(f.path)):cursor;
   const next=i<0?0:Math.min(entries.length-1,Math.max(0,i+({arrowdown:cols,arrowup:-cols,arrowleft:-1,arrowright:1}[k])));
   if(!hot)choose(next,false,e.shiftKey);cursor=next;
   const top=Math.floor(next/cols)*rh;
   if(top<files.scrollTop)files.scrollTop=top;
   if(top+rh>files.scrollTop+files.clientHeight)files.scrollTop=top+rh-files.clientHeight;
   paint();files.focus();
  }else return;
  e.preventDefault();
 });
 await openTabs([info.startPath||pref.last||places.find(p=>p.icon==='Download')?.path||info.home]);
 // Focus can precede pointerdown on the very first drag into a window.
 window.addEventListener('focus',()=>setTimeout(()=>{
  if(cur&&!dlg.open&&!loading&&!gesture&&!markedTarget){refresh();updateDrives()}
 },220));
}
init();
