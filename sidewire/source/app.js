const $=id=>document.getElementById(id);
const hex=b=>Array.from(b,x=>x.toString(16).padStart(2,'0')).join('');
const nonce=()=>hex(crypto.getRandomValues(new Uint8Array(16)));
const MiB=1048576;
import {pulse} from './pulse.js';
const icons={
  signal:'M12 12h.1M8 8a6 6 0 0 0 0 8M16 8a6 6 0 0 1 0 8M5 5a10 10 0 0 0 0 14M19 5a10 10 0 0 1 0 14M9 22l3-10 3 10',
  clock:'M3 12a9 9 0 1 0 2-6M3 3v5h5m4-1v5l4 2',
  upRight:'M5 19 18 6M6 6h12v12',downLeft:'M19 5 6 18M6 6v12h12',
  settings:'M3 6h4m4 0h10M3 12h10m4 0h4M3 18h4m4 0h10M11 6a2 2 0 1 1-4 0 2 2 0 1 1 4 0M17 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0M11 18a2 2 0 1 1-4 0 2 2 0 1 1 4 0',
  help:'M9 9a3 3 0 1 1 4 2.8Q12 12 12 14m0 3h.01M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0',
  plus:'M12 4v16M4 12h16',
  x:'M6 6l12 12M18 6 6 18',reset:'M3 4v6h6M3 10a9 9 0 1 1 2 8',
  copy:'M9 9h12v12H9zM15 6V3H3v12h3',off:'M12 3v9M6 6a9 9 0 1 0 12 0',
  pulse:'M2 12h5l3-8 4 16 3-8h5',link:'M9 15l6-6m-4-2 2-2a4.25 4.25 0 0 1 6 6l-2 2m-4 4-2 2a4.25 4.25 0 0 1-6-6l2-2',
  upload:'M12 16V3m-5 5 5-5 5 5M4 15v5h16v-5',down:'M12 3v13m-5-5 5 5 5-5M4 17v4h16v-4'
};
const icon=n=>'<svg class="i" viewBox="0 0 24 24" aria-hidden="true"><path d="'+icons[n]+'"/></svg>';
document.querySelectorAll('[data-i]').forEach(b=>b.insertAdjacentHTML('afterbegin',icon(b.dataset.i)));
const show=(id,v=true)=>$(id).hidden=!v, set=(id,v)=>$(id).textContent=v;
const action=(id,text)=>$(id).innerHTML=icon($(id).dataset.i)+text;
const err=s=>set('problem',s||'');
let timer;
function note(msg){set('note',msg);show('note');clearTimeout(timer);timer=setTimeout(()=>show('note',false),2800)}
const size=n=>{const i=Math.max(0,Math.min(4,Math.floor(Math.log2(n||1)/10)));return (n/1024**i).toFixed(i?2:0)+' '+['B','KiB','MiB','GiB','TiB'][i]};
const logs=[];
const native=location.hostname==='sw.localhost'&&window.ipc;
let tag='',pending='',autoAccepted='',roster=[],snapshot='',probeTimer;
let link=null,tx=null,rx=null,view='vpn';
function log(msg){
  logs.push(new Date().toTimeString().slice(0,8)+'  '+msg);
  if(logs.length>60)logs.shift();
  report();
}
function report(){set('log',['Sunken NAS 1.7.0','Radmin VPN · UDP 43867 / TCP 43867 · TLS',...logs].filter(Boolean).join('\n'))}
function pop(help){
  set('dialogTitle',help?'사용 방법':'연결 진단');
  show('manual',help);show('report',!help);report();$('dialog').showModal();
}
$('how').onclick=()=>pop(true);$('diagnose').onclick=()=>pop(false);
$('close').onclick=()=>$('dialog').close();
$('logCopy').onclick=async()=>{try{await navigator.clipboard.writeText($('log').textContent);action('logCopy','복사 완료');setTimeout(()=>action('logCopy','진단 내용 복사'),1300)}catch{const r=document.createRange();r.selectNodeContents($('log'));getSelection().removeAllRanges();getSelection().addRange(r);action('logCopy','직접 복사하세요')}};
function screen(v){
  view=v;document.body.dataset.view=v;for(const id of ['transfer','vpn'])show(id,id===v);err();
  show('restore',!!(tx||rx)&&v!=='transfer');
}
function status(s,c=''){set('state',s);$('state').className='chip '+c}
function shutdown(reason=''){
  $('scene').classList.remove('flowing');
  const a=link;link=null;
  if(a)post('hang',a.id);
  if(tx){tx.wake?.();tx.phase='held';tx.run=null}
  if(rx&&rx.phase!=='verify')rx.phase='held';
  screen('vpn');waiting();set('mode','Radmin VPN');
  if(reason){log(reason);err(reason)}else if(a)log('연결 닫음');
}
$('leave').onclick=()=>{if(!(tx||rx)||confirm('전송을 보관하고 연결을 끊을까요? 창을 닫으면 진행 내역을 잃습니다.'))shutdown()};
$('forget').onclick=()=>{if(confirm('보관 중인 양쪽 전송을 취소할까요?')){cancel('rx');cancel('tx');show('restore',false)}};
window.sidewirePending=()=>!!(tx||rx);
let installing=false;
window.sidewirePrepareUpdate=()=>{
  if(installing||choosing||link||pending||window.sidewirePending()||document.querySelector('dialog[open]:not(#settings)'))return false;
  installing=true;document.body.inert=true;return true;
};
window.sidewireReleaseUpdate=()=>{installing=false;document.body.inert=false};
window.addEventListener('beforeunload',e=>{if(window.sidewirePending()){e.preventDefault();e.returnValue=true}});
function post(cmd,id='',value=''){native.postMessage(cmd+'\t'+id+'\t'+value)}
let automatic=false,retryVpn;
async function pipe(op,id,body=''){
 const r=await fetch('/'+op+'/'+id,{method:'POST',headers:{'X-Sidewire':'1'},body,cache:'no-store'});
 const value=await r.text();
 if(!r.ok){if(value==='cancel')throw new DOMException('취소','AbortError');throw Error(value)}
 return value;
}
function nativeWriter(f,pick){
 const id=nonce();
 return {
   begin:()=>pipe(pick?'pick':'begin',id,f.size+'|'+f.name),
   async bind(session){f.offset=Number(await pipe('bind',id,session))},
   async close(hash){f.name=await pipe('commit',id,hash)},
   abort:()=>pipe('abort',id)
 }
}
function desktopMessage(data){
 if(data.startsWith('drag\t')){
   const value=data.slice(5);
   const canDrop=link&&!tx&&!choosing&&!document.querySelector('dialog[open]');
   $('drop').classList.toggle('over',!!canDrop&&value==='enter');
   if(value==='enter'||value==='leave')return true;
   if(!canDrop){note(link?'지금은 파일을 보낼 수 없습니다.':'먼저 라드민 멤버와 연결하세요.');return true}
   if(value==='invalid')err('폴더가 아닌 파일 하나를 끌어 놓으세요.');
   else void choose(value);
   return true
 }
 if(data.startsWith('update\t')){set('updatesText',data.slice(7));$('check').disabled=false;return true}
  if(!data.startsWith('prefs\t'))return false;
  const p=JSON.parse(data.split('\t')[2]);
  automatic=p.automatic;
 $('updatesToggle').checked=p.updates;
 if(p.initial)set('updatesText','Sunken NAS 1.7.0 · '+(p.installed?'MSI':'포터블'));
  $('autoToggle').checked=automatic;$('startupToggle').checked=p.autostart;
  show('autoFlag',automatic);set('folderPath',p.folder);set('settingsError',p.error);
  if(p.error&&!$('settings').open)note(p.error);
  if(p.initial){clearRoster();status('확인 중','wait');post('start')}
  return true;
}
function peerLabel(ip){
  const name=roster.find(r=>r.ip===ip)?.name;
  return name&&name!==ip?name+' · '+ip:ip;
}
function waiting(id='',ip='',incoming=false){
  pending=id;
  autoAccepted='';
  show('vpnRequest',!!id);show('vpnList',!id);$('refreshVpn').disabled=!!id;
  if(!id){status('라드민 연결됨','live');return}
  err();status(incoming?'연결 요청':'수락 대기','wait');
  if(incoming&&automatic){
    autoAccepted=id;
    status('연결 중','wait');set('vpnWho',peerLabel(ip));
    set('vpnAsk','연결 요청을 자동으로 수락했습니다.');
    show('vpnAccept',false);set('vpnDecline','연결 취소');
    $('vpnDecline').onclick=()=>post('hang',id);
    post('yes',id);return;
  }
  set('vpnWho',peerLabel(ip));show('vpnAccept',incoming);$('vpnAccept').disabled=false;
  set('vpnAsk',incoming?'이 멤버의 연결 요청을 수락할까요?':'상대방의 수락을 기다리고 있습니다.');
  set('vpnDecline',incoming?'거절':'요청 취소');
  $('vpnAccept').onclick=()=>{$('vpnAccept').disabled=true;post('yes',id)};
  $('vpnDecline').onclick=()=>post(incoming&&!$('vpnAccept').disabled?'no':'hang',id);
}
function drawRoster(){
  const group=$('vpnGroup').value;
  const rows=roster.filter(x=>!group||x.groups.includes(group));
  const list=$('roster'),active=document.activeElement?.id;
  list.replaceChildren();show('vpnEmpty',!rows.length);
  set('vpnEmpty','확인된 온라인 멤버가 없습니다.');
  set('vpnSummary','온라인 '+rows.length+'명 · 전송 가능 '+rows.filter(x=>x.state==='ready').length+'명');
  show('vpnSummary',!!rows.length);
  for(const r of rows){
    const ready=r.state==='ready',occupied=r.state==='busy';
    const row=document.createElement('div');row.className='peer '+r.state;
    row.innerHTML='<div class="mark">'+icon(ready?'link':'pulse')+'</div><div class="space"><div class="peerName" dir="auto"></div><small></small></div><span class="chip"></span>';
    row.querySelector('.peerName').textContent=r.name;
    row.querySelector('small').textContent=[r.ip,...r.groups].join(' · ');
    const chip=row.querySelector('.chip');
    chip.textContent=ready?'전송 가능':occupied?'사용 중':'전송 불가';
    if(ready)chip.classList.add('live');else if(occupied)chip.classList.add('wait');
    else chip.title='라드민 온라인 · Sunken NAS 응답 없음';
    button(row,'dial-'+r.ip,'연결',()=>{err();post('dial','',r.ip)},ready?'primary':'');
    row.lastChild.disabled=!ready;
    list.append(row);
  }
  if(active?.startsWith('dial-'))$(active)?.focus({preventScroll:true});
}
function updateRoster(data){
  if(data===snapshot)return;
  snapshot=data;
  const r=JSON.parse(data),order={ready:0,busy:1,online:2};
  roster=r.rows.filter(x=>Object.hasOwn(order,x.state)).sort((a,b)=>order[a.state]-order[b.state]||a.name.localeCompare(b.name,'ko'));
  set('selfLine',(r.self||'내 PC')+' · '+r.ip);
  const menu=$('vpnGroup'),selected=menu.value,groups=[...new Set(roster.flatMap(x=>x.groups))].sort();
  menu.replaceChildren(new Option('모든 네트워크',''),...groups.map(g=>new Option(g,g)));
  if(groups.includes(selected))menu.value=selected;
  menu.disabled=!groups.length;$('addVpn').disabled=false;
  if(view==='vpn'&&!pending)status('라드민 연결됨','live');
  drawRoster();
}
function clearRoster(){
  roster=[];tag=snapshot='';clearTimeout(probeTimer);
  waiting();set('selfLine','');$('roster').replaceChildren();show('vpnSummary',false);
  $('vpnGroup').replaceChildren(new Option('모든 네트워크',''));$('vpnGroup').disabled=$('addVpn').disabled=true;
  $('vpnIp').value='';show('vpnAdd',false);$('addVpn').setAttribute('aria-expanded','false');
  show('vpnEmpty');set('vpnEmpty','라드민 연결 확인 중…');
}
function openVpn(id,ip,code){
  const accepted=autoAccepted===id;
  waiting();
  link={id,inbox:Promise.resolve()};
  screen('transfer');status('라드민 연결됨','live');
  set('verify',code.slice(0,4)+' '+code.slice(4));set('route',peerLabel(ip));
  set('mode','Radmin · TLS');
  render();log('라드민 전송 채널 열림');
  if(accepted){post('notice','connected',peerLabel(ip));log('라드민 연결 자동 수락')}
}
function vpnMessage({data}){
  if(typeof data!=='string'||desktopMessage(data)||installing)return;
  const [kind,source,body]=data.split('\t');
  if(!source||!body||(tag&&tag!==source&&kind!=='fault'))return;
  tag=source;
  if(kind==='fault'){
    if(link)shutdown();
    clearRoster();status('연결 확인','warn');show('vpnEmpty',false);log(body);err(body);
    clearTimeout(retryVpn);retryVpn=setTimeout(()=>{if(!tag&&view==='vpn')post('start')},15000);return;
  }
  if(kind==='error'){clearTimeout(probeTimer);err(body);return}
  if(kind==='list'){if(!snapshot&&view==='vpn')err();clearTimeout(retryVpn);return updateRoster(body)}
  const cut=body.indexOf('|'),id=body.slice(0,cut),value=body.slice(cut+1);
  if(kind==='request'&&!automatic)post('notice','request',peerLabel(value)+' · 연결 요청');
  if(kind==='calling'||kind==='request')return waiting(id,value,kind==='request');
  if(kind==='connected'&&id===pending)return openVpn(id,...value.split('|'));
  const a=link;
  if(kind==='ended'&&id===pending){waiting();note(value);return}
  if(id!==a?.id)return;
  if(kind==='ended')return shutdown(value);
  if(kind==='adaptive'){a.adaptive=true;return}
  if(kind==='packed'){
    const [raw,wire]=value.split(',').map(Number);
    if(raw>wire)log('전송 압축 절감 · '+size(raw-wire)+' ('+((1-wire/raw)*100).toFixed(1)+'%)');
    return;
  }
  if(kind==='lanes'){set('mode','Radmin · TLS × '+value);log('라드민 병렬 연결 '+value+'개');return}
  if(kind==='progress'){
    if(rx&&['active','paused'].includes(rx.phase)){
      const n=Number(value);
      if(!Number.isSafeInteger(n)||n<rx.offset||n>rx.size)return;
      rx.offset=n;rx.progressAt=performance.now();
      send({cmd:'ack',id:rx.id,offset:n},a);
      if(n===rx.size){
        const f=rx;
        f.phase='tail';armReceipt(f);render();
        a.inbox=a.inbox.then(async()=>{
          if(rx===f&&f.phase==='tail'&&f.seal)await finish(a,f,f.seal);
        }).catch(()=>{if(link===a)shutdown('저장 확인에 실패했습니다. 다시 연결하세요.')});
      }else meter('rx');
    }
    return
  }
  if(kind!=='text')return;
  a.inbox=a.inbox.then(async()=>{
    if(link===a)await onPacket(a,value);
  }).catch(()=>{if(link===a)shutdown('전송 데이터가 올바르지 않습니다.')});
}
window.openPrefs=$('settingsBtn').onclick=()=>{if(!$('settings').open)$('settings').showModal()};
$('settingsClose').onclick=()=>$('settings').close();
$('desktopOptions').hidden=!native;
if(native){
  show('vpnHelp');
  $('updatesToggle').onchange=e=>post('pref','updates',e.target.checked?'1':'0');
  $('check').onclick=()=>{$('check').disabled=true;post('check')};
  $('autoToggle').onchange=e=>post('pref','auto',e.target.checked?'1':'0');
  $('startupToggle').onchange=e=>post('pref','startup',e.target.checked?'1':'0');
  $('openFolder').onclick=()=>post('pref','folder','1');
  window.sidewireMessage=data=>vpnMessage({data});
  $('vpnGroup').onchange=drawRoster;
  $('refreshVpn').onclick=()=>{
    err();snapshot='';
    if(!tag){clearRoster();status('확인 중','wait');post('start')}
    else{post('refresh');note('온라인 멤버를 다시 확인합니다.')}
  };
  $('addVpn').onclick=()=>{
    const open=$('vpnAdd').hidden;show('vpnAdd',open);$('addVpn').setAttribute('aria-expanded',String(open));
    if(open)$('vpnIp').focus();
  };
  $('vpnIp').onkeydown=e=>{if(e.key==='Enter')$('probeIp').click()};
  $('probeIp').onclick=()=>{
    const ip=$('vpnIp').value.trim();
    err();clearTimeout(probeTimer);$('vpnGroup').value='';drawRoster();
    post('add','',ip);
    probeTimer=setTimeout(()=>{
      if(view!=='vpn'||pending)return;
      const target=$('dial-'+ip);
      if(target){target.closest('.peer').scrollIntoView({block:'nearest'});note('멤버를 찾았습니다.')}
      else err('응답이 없습니다. 상대방의 라드민 주소와 Sunken NAS 실행 상태를 확인하세요.');
    },3500);
  };
}
function send(msg,a=link){
  if(!a||link!==a)return false;
  try{post('text',a.id,JSON.stringify(msg));return true}catch{shutdown('전송 경로를 잃었습니다. 다시 연결하세요.');return false}
}
const current=dir=>dir==='rx'?rx:tx;
function button(parent,id,title,fn,style=''){
  const b=document.createElement('button');b.id=id;b.textContent=title;b.className='small '+style;b.onclick=fn;parent.append(b);
}
const phases={offered:'받을 파일',waiting:'상대방 수락 대기',held:'연결 중단',verify:'SHA-256 검증 및 저장 중',saving:'저장 준비',active:'전송 중',paused:'일시 정지',prefix:'이전 구간 확인 중',finish:'전송 중',tail:'검증 정보 확인 중',receipt:'상대방 저장 확인 중',resume:'이어받기 요청'};
function render(){
  show('drop',!tx);$('scene').classList.toggle('flowing',!!(tx?.phase==='active'||rx?.phase==='active'));
  for(const dir of ['rx','tx']){
    const f=current(dir),el=$(dir),inb=dir==='rx';show(dir,!!f);el.replaceChildren();if(!f)continue;
    el.innerHTML='<div class="row"><div class="symbol">'+icon(inb?'down':'upload')+'</div><div class="space"><div class="name" dir="auto"></div><div class="muted desc"></div></div></div><div class="track"><div class="bar"></div></div><div class="measures"><span class="count"></span><span class="speed"></span></div><div class="tools"></div>';
    el.querySelector('.name').textContent=f.name;el.querySelector('.name').title=f.name;
    el.querySelector('.desc').textContent=(inb?'수신':'발신')+' · '+phases[f.phase];
    const tools=el.querySelector('.tools');
    if(f.phase==='offered'){
      button(tools,'acceptDisk','저장 위치 선택',()=>accept(f,true));
      button(tools,'acceptRam','바로 저장',()=>accept(f,false),'primary');
    }
    if(f.phase==='resume')button(tools,'resumeRx','이어서 받기',()=>accept(f,false,true),'primary');
    if(!inb&&f.phase==='held')button(tools,'resumeTx','다시 전송 요청',()=>offer(f),'primary');
    if(!inb&&['active','paused'].includes(f.phase))button(tools,'pause',f.phase==='active'?'일시 정지':'계속 보내기',()=>{
      f.phase=f.phase==='active'?'paused':'active';f.progressAt=performance.now();f.wake?.();if(f.phase==='active')f.flow=startFlow(f.offset);send({cmd:'pause',id:f.id,v:f.phase==='paused'});resetRate(f);render()
    });
    if(!['verify','saving'].includes(f.phase))button(tools,'cancel'+dir,f.phase==='offered'?'거절':'취소',()=>cancel(dir),'danger');
    if(!tools.children.length)tools.style.display='none';
    if(!tools.children.length&&inb&&f.phase==='verify')el.querySelector('.desc').textContent='SHA-256 검증 및 저장 중';
    meter(dir,true);
  }
}
function resetRate(f){f.mark=f.offset;f.tick=performance.now();f.rate=0}
function remaining(secs){
  if(secs<60)return secs+'초 남음';
  const min=Math.ceil(secs/60);
  if(min<60)return min+'분 남음';
  return Math.floor(min/60)+'시간 '+(min%60?min%60+'분 ':'')+'남음';
}
function meter(dir,force=false){
  const f=current(dir),el=$(dir);if(!f||el.hidden)return;
  const now=performance.now();
  if(!force&&now-(f.draw||0)<180)return;
  f.draw=now;
  if(!f.tick)resetRate(f);
  if(now-f.tick>=700){f.rate=(f.offset-f.mark)*1000/(now-f.tick);f.wake?.();f.tick=now;f.mark=f.offset}
  // Reserve the last fraction for a verified, persisted file.
  const pct=Math.min(.999,f.size?f.offset/f.size:0);
  const finalizing=['tail','receipt','verify'].includes(f.phase);
  if(finalizing)el.querySelector('.desc').textContent=(dir==='rx'?'수신':'발신')+' · '+(f.retryCount?'완료 확인 재시도 '+f.retryCount+'회':phases[f.phase]);
  el.querySelector('.bar').style.transform='scaleX('+pct+')';
  el.querySelector('.count').textContent=size(f.offset)+' / '+size(f.size)+' · '+(finalizing?phases[f.phase]:pct>0&&pct<.001?'0.1% 미만':(pct*100).toFixed(1)+'%');
  el.querySelector('.speed').textContent=['active','finish'].includes(f.phase)&&f.rate>0&&f.offset<f.size?remaining(Math.ceil((f.size-f.offset)/f.rate)):'';
}
setInterval(()=>{if(view==='transfer'){meter('rx');meter('tx')}},500);
function record(f,dir,hash){
  const entry=document.createElement('div');entry.className='entry';
  entry.innerHTML=icon(dir==='rx'?'down':'upload')+'<div class="space"><bdi></bdi><small></small></div><span class="live muted">검증 완료</span>';
  entry.querySelector('bdi').textContent=f.name;
  const elapsed=(performance.now()-f.started)/1000;
  const bps=f.size/Math.max(.001,elapsed);
  const rate=f.size&&elapsed>=.3?' · 평균 '+(bps<500000?(bps/1000).toFixed(1)+' KB/s':(bps/1e6).toFixed(1)+' MB/s'):'';
  entry.querySelector('small').textContent=(dir==='rx'?'수신':'발신')+' · '+size(f.size)+rate;
  entry.querySelector('small').style.whiteSpace='normal';
  entry.title='SHA-256 '+hash;
  button(entry,'hash'+f.id,'SHA-256',async()=>{
    try{await navigator.clipboard.writeText(hash);note('SHA-256을 복사했습니다.')}catch{prompt('SHA-256',hash)}
  });
  if(dir==='rx'&&!f.pick)button(entry,'folder'+f.id,'폴더 열기',()=>post('pref','folder','1'));
  $('entries').prepend(entry);show('history');log((dir==='rx'?'수신':'발신')+' 완료 · '+size(f.size)+rate+' · SHA-256 일치');
}
$('clear').onclick=()=>{$('entries').replaceChildren();show('history',false)};
function cancel(dir,remote=false,why=''){
  const f=current(dir);if(!f)return;
  if(dir==='rx'){
    rx=null;f.writer?.abort().catch(()=>{});
  }else{pipe('release',f.file.key).catch(()=>{});tx=null;f.run=null;f.wake?.()}
  if(!remote)send({cmd:dir==='rx'?'reject':'stop',id:f.id,why});
  if(why){log(why);if(f.auto)post('notice','failed',f.name+' · '+why)}
  if(view==='transfer')render();
}
function offer(f){
  if(!link)return err('라드민으로 다시 연결해 주세요.');
  err();f.phase='waiting';f.run=null;
  if(!send({cmd:'offer',id:f.id,name:f.name,size:f.size}))f.phase='held';
  render();
}
function selected(file){
  if(!file||tx||view!=='transfer'||!link)return;
  tx={file,name:file.name,size:file.size,id:nonce(),offset:0};
  offer(tx);
}
let choosing=false;
$('drop').onclick=()=>choose();
async function choose(dropped){
 if(!link||choosing||tx)return;
 const session=link,key=dropped||nonce();choosing=true;$('drop').disabled=true;
 try{
   const info=JSON.parse(await pipe(dropped?'dropped':'choose',key));
   if(session===link&&!tx)selected({...info,key});else await pipe('release',key);
 }catch(e){if(e.name!=='AbortError')err('파일을 열지 못했습니다. 사용 중인 파일은 저장 후 다시 선택하세요.')}
 finally{choosing=false;$('drop').disabled=false}
}
async function accept(f,disk,resume=false,auto=false){
  const a=link;
  if(!a||rx!==f||!['offered','resume'].includes(f.phase))return;
  err();f.phase='saving';render();
  try {
    if(!resume){
        f.pick=!auto&&disk;f.writer=nativeWriter(f,f.pick);f.auto=auto;
        await f.writer.begin();
        if(rx!==f){await f.writer.abort().catch(()=>{});return}
        if(link!==a){await f.writer.abort().catch(()=>{});f.writer=null;return}
        f.offset=0;
    }
    f.seal=null;
    await f.writer.bind(a.id);
    if(link!==a||rx!==f)return;
    f.started??=performance.now();f.phase=f.offset===f.size?'tail':'active';f.progressAt=performance.now();resetRate(f);
    if(f.phase==='tail')armReceipt(f);
    render();
    send({cmd:'ok',id:f.id,offset:f.offset},a);
  }catch(e){
      f.writer?.abort().catch(()=>{});f.writer=null;f.auto=false;
      if(auto&&rx===f)post('notice','failed','받을 위치를 직접 선택하세요.');
    if(link!==a||rx!==f)return;
    f.phase='offered';render();
    if(e.name!=='AbortError')err(e.message==='space'?'저장 공간이 부족합니다.':'저장 위치를 열 수 없습니다. 다른 폴더나 다운로드를 선택하세요.');
  }
}
// Measure accepted bytes independently of the chart and UI timer. Start small,
// grow on sustained progress, and keep short queues on slow shared uplinks.
function startFlow(offset,now=performance.now()){
  return {mark:offset,tick:now,rate:0,window:512*1024,piece:32768};
}
function tuneFlow(flow,offset,now=performance.now()){
  const elapsed=now-flow.tick,delta=offset-flow.mark;
  if(delta<=0||elapsed<=0||(elapsed<145&&delta<384*1024))return;
  const sample=delta*1000/Math.max(5,elapsed);
  const k=sample>flow.rate ? .72 : .32;
  flow.rate=flow.rate?flow.rate*(1-k)+sample*k:sample;
  flow.tick=now;flow.mark=offset;
  const bps=flow.rate;
  flow.piece=bps<512*1024?16384:bps<2*MiB?32768:bps<6*MiB?65536:bps<14*MiB?131072:262144;
  const goal=Math.max(128*1024,Math.ceil(bps*.85/65536)*65536);
  flow.window=Math.min(32*MiB,flow.window*4,goal);
}
function sendLimit(f){
  const quantum=Math.min(f.flow.piece*2,Math.max(32768,2**Math.floor(Math.log2(f.flow.window/8))));
  return Math.floor(f.offset/quantum)*quantum+f.flow.window;
}


async function pump(a,f,offset){
  f.flow=startFlow(offset);
  // Older receivers have no delayed ACK and can withhold up to 2 MiB.
  const limit=a.adaptive?()=>sendLimit(f):()=>Math.floor(f.offset/MiB)*MiB+Math.max(4,Math.min(32,Math.ceil(f.rate/MiB)||8))*MiB;
  const run=f.run=nonce(),valid=()=>link===a&&tx===f&&f.run===run;
  f.started??=performance.now();f.progressAt=performance.now();f.retryCount=0;f.earlyDone=null;f.saving=false;f.nextProbe=0;f.offset=offset;f.sent=offset;f.phase=offset?'prefix':'active';render();resetRate(f);
  try{
      let pos=offset?Number(await pipe('resume',f.file.key,String(offset))):0,digest='';
      do{
        if(!valid())return;
        if(pos===offset&&f.phase==='prefix'){f.progressAt=performance.now();f.phase='active';render()}
        while(valid()&&(f.phase==='paused'||f.sent>=limit()))await new Promise(resolve=>{f.wake=resolve});
        if(!valid())return;
        f.wake=null;
        const next=Math.min(pos+8*MiB,pos<offset?offset:Math.min(f.size,limit()));
        if(pos>=offset)f.sent=next;
        digest=await pipe('stream',f.file.key,JSON.stringify({id:f.id,session:a.id,pos,skip:offset,end:next,piece:a.adaptive?f.flow.piece:262144}));
        pos=next;
      }while(pos<f.size);
      if(!valid()){if(tx===f&&digest)f.digest=digest;return}
      if(!digest)throw Error('hash');
      f.digest=digest;
      if(f.earlyDone===digest){confirmed(f);return}
      f.phase=f.offset===f.size?'receipt':'finish';
      if(f.phase==='receipt')armReceipt(f);
      render();
  }catch{
    if(valid()){
      cancel('tx',false,'원본을 읽거나 전송할 수 없습니다.');err('원본 파일이 변경됐거나 전송에 실패했습니다. 파일을 다시 선택하세요.');
    }
  }
}
const done=new Map();
function armReceipt(f){f.retryCount=0;f.nextReceipt=performance.now()+2000}
function confirmed(f){
  if(tx!==f)return;
  record(f,'tx',f.digest);pipe('release',f.file.key).catch(()=>{});tx=null;render();
  note('상대방이 파일을 받고 검증했습니다.');
}
function checkReceipt(f,now){
  if(!f||!link)return;
  if(f.phase==='verify'&&now>=f.nextSaving&&f.connection===link){
    f.nextSaving=now+4000;
    send({cmd:'saving',id:f.id},f.connection);
  }
  if(f.phase==='verify'&&now-f.verifyAt>12000&&!f.slowDisk){
    f.slowDisk=true;log('최종 파일 저장 대기 중');note('Windows에서 파일 저장을 마치는 중입니다.');
  }
  if((f.phase==='finish'||f.phase==='active')&&now-f.progressAt>90000){
    shutdown('90초 동안 전송이 진행되지 않았습니다. 같은 상대에게 다시 연결해 이어받으세요.');return;
  }
  // A delayed or missing final progress event must not suppress receipt recovery.
  if(f.phase==='finish'&&now-f.progressAt>4000&&now>=(f.nextProbe||0)){
    f.nextProbe=now+8000;
    send({cmd:'end',id:f.id,hash:f.digest});
  }
  if(!['tail','receipt'].includes(f.phase)||now<f.nextReceipt)return;
  if(f.retryCount>=6){
    shutdown('저장 확인 응답이 없습니다. 다시 연결해 전송을 재개하세요.');return;
  }
  f.nextReceipt=now+Math.min(12000,2000*2**f.retryCount);
  f.retryCount++;
  send(f===tx?{cmd:'end',id:f.id,hash:f.digest}:{cmd:'needEnd',id:f.id});
  log('완료 확인 재시도 '+f.retryCount+'회');
}
setInterval(()=>{const now=performance.now();checkReceipt(rx,now);checkReceipt(tx,now)},500);
async function finish(a,f,m){
  f.phase='verify';f.retryCount=0;f.verifyAt=performance.now();f.nextSaving=f.verifyAt+1000;f.connection=a;render();
  const digest=m.hash;
  if(typeof digest!=='string'||!/^[a-f0-9]{64}$/.test(digest)){cancel('rx',false,'SHA-256 불일치');err('파일 검증에 실패해 저장을 취소했습니다.');return}
  try{
    await f.writer.close(digest);
  }catch(e){if(rx===f){const why=e.message==='SHA-256'?'SHA-256 불일치':'저장 실패';cancel('rx',false,why);err(why+' · 파일을 저장하지 않았습니다.')}return}
  if(rx!==f)return;
  const wait=performance.now()-f.verifyAt;
  if(wait>=1000)log('최종 저장 소요 시간 · '+(wait/1000).toFixed(1)+'초');
  rx=null;f.offset=f.size;if(done.size>=256)done.delete(done.keys().next().value);done.set(f.id,digest);record(f,'rx',digest);render();
  post('notice','saved',f.name+' · '+size(f.size));
  if(send({cmd:'done',id:f.id,hash:digest},a))note('검증과 저장이 완료됐습니다.');
}
async function onPacket(a,data){
  if(typeof data!=='string'||data.length>4096)throw Error();
  const m=JSON.parse(data);
  if(!m||typeof m.id!=='string'||!/^[0-9a-f]{32}$/.test(m.id))throw Error();
  if(m.cmd==='end'&&done.get(m.id)===m.hash&&done.has(m.id))
    return send({cmd:'done',id:m.id,hash:m.hash},a);
  if(m.cmd==='needEnd'&&tx?.id===m.id&&tx.digest&&['finish','receipt'].includes(tx.phase))
    return send({cmd:'end',id:m.id,hash:tx.digest},a);
  if(m.cmd==='offer'){
    if(!Number.isSafeInteger(m.size)||m.size<0||typeof m.name!=='string'||!m.name||m.name.length>512)throw Error();
    const name=m.name.replace(/[\\/:*?"<>|\x00-\x1f\x7f\u202a-\u202e\u2066-\u2069]/g,'_').replace(/[. ]+$/,'')||'file';
    if(done.has(m.id))return send({cmd:'done',id:m.id,hash:done.get(m.id)});
    if(rx&&rx.id===m.id&&rx.phase==='held'&&rx.size===m.size&&rx.name===name){
      rx.phase=rx.writer?'resume':'offered';render();
      post('notice','file','다시 전송 요청 · '+name);
      if(automatic&&(!rx.writer||rx.auto))await accept(rx,true,!!rx.writer,!rx.writer);
      return;
    }
    if(rx){send({cmd:'reject',id:m.id,why:'busy'});return}
    rx={id:m.id,name,size:m.size,offset:0,phase:'offered'};err();render();note('파일 수신 요청이 도착했습니다.');
    post('notice','file',(automatic?'자동 수신 · ':'')+name+' · '+size(m.size));
    if(automatic)await accept(rx,true,false,true);
    return;
  }
  if(rx&&rx.id===m.id){
    if(m.cmd==='seal'&&['active','paused','tail'].includes(rx.phase)){
      if(!/^[a-f0-9]{64}$/.test(m.hash))throw Error();
      rx.seal=m;
      if(rx.offset===rx.size)return finish(a,rx,m);
      return;
    }
    if(m.cmd==='stop'){cancel('rx',true);note('상대방이 전송을 취소했습니다.');return}
    if(['active','paused','tail'].includes(rx.phase)){
      if(m.cmd==='end')return finish(a,rx,m);
      if(m.cmd==='pause'&&rx.phase!=='tail'){rx.progressAt=performance.now();rx.phase=m.v?'paused':'active';resetRate(rx);render();return}
    }
  }
  if(!tx||tx.id!==m.id)return;
  if(m.cmd==='reject'){
    const why=m.why==='busy'?'상대방이 다른 파일을 받고 있습니다.':m.why==='SHA-256 불일치'?'파일 검증에 실패했습니다.':m.why?'상대방이 저장하지 못했습니다.':'상대방이 수신을 거절하거나 취소했습니다.';
    cancel('tx',true);err(why);return;
  }
  if(m.cmd==='ok'&&tx.phase==='waiting'){
    if(!Number.isSafeInteger(m.offset)||m.offset<0||m.offset>(tx.sent||0))throw Error();
    log('발신 시작 · '+size(tx.size)+' / 시작점 '+size(m.offset));
    void pump(a,tx,m.offset);return;
  }
  if(m.cmd==='saving'&&['finish','receipt'].includes(tx.phase)&&tx.digest){
    tx.phase='receipt';tx.retryCount=0;tx.nextReceipt=performance.now()+8000;
    if(!tx.saving){tx.saving=true;log('상대방이 최종 파일을 저장하는 중');render()}
    return;
  }
  if(m.cmd==='ack'&&Number.isSafeInteger(m.offset)&&m.offset>=tx.offset&&m.offset<=tx.sent){
    if(m.offset>tx.offset){
      tx.progressAt=performance.now();
      if(tx.flow&&tx.phase!=='paused')tuneFlow(tx.flow,m.offset,tx.progressAt);
    }
    tx.offset=m.offset;tx.wake?.();
    if(tx.offset===tx.size&&tx.phase==='finish'){tx.phase='receipt';armReceipt(tx);render()}
    meter('tx');return;
  }
  if(m.cmd==='done'&&typeof m.hash==='string'){
    if(tx.digest&&tx.digest===m.hash)confirmed(tx);
    else if(tx.sent===tx.size)tx.earlyDone=m.hash;
  }
}
log('준비 완료');
if(native)post('ready');


pulse($,()=>[tx,rx]);


