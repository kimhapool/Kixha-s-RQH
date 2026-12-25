import {sha256} from '@noble/hashes/sha2.js';
const $=id=>document.getElementById(id);
const enc=new TextEncoder(), hex=b=>Array.from(b,x=>x.toString(16).padStart(2,'0')).join('');
const nonce=()=>hex(crypto.getRandomValues(new Uint8Array(16)));
const MiB=1048576, ramLimit=128*MiB, FRAME=32768;
import {pulse} from './pulse.js';
const icons={
  signal:'M12 12h.1M8 8a6 6 0 0 0 0 8M16 8a6 6 0 0 1 0 8M5 5a10 10 0 0 0 0 14M19 5a10 10 0 0 1 0 14M9 22l3-10 3 10',
  clock:'M3 12a9 9 0 1 0 2-6M3 3v5h5m4-1v5l4 2',
  upRight:'M5 19 18 6M6 6h12v12',downLeft:'M19 5 6 18M6 6v12h12',
  settings:'M3 6h4m4 0h10M3 12h10m4 0h4M3 18h4m4 0h10M11 6a2 2 0 1 1-4 0 2 2 0 1 1 4 0M17 12a2 2 0 1 1-4 0 2 2 0 1 1 4 0M11 18a2 2 0 1 1-4 0 2 2 0 1 1 4 0',
  help:'M9 9a3 3 0 1 1 4 2.8Q12 12 12 14m0 3h.01M22 12a10 10 0 1 1-20 0 10 10 0 1 1 20 0',
  plus:'M12 4v16M4 12h16',enter:'M14 4h6v16h-6M3 12h12m-5-5 5 5-5 5',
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
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
let timer;
function note(msg){set('note',msg);show('note');clearTimeout(timer);timer=setTimeout(()=>show('note',false),2800)}
const size=n=>{const i=Math.max(0,Math.min(4,Math.floor(Math.log2(n||1)/10)));return (n/1024**i).toFixed(i?2:0)+' '+['B','KiB','MiB','GiB','TiB'][i]};
const logs=[];
const native=location.hostname==='sw.localhost'&&window.ipc;
let vpn=false,tag='',pending='',autoAccepted='',roster=[],snapshot='',probeTimer;
let link=null,tx=null,rx=null,view='start',lastStats='',artifacts=new Set(),unsaved=new Set();
function log(msg){
  logs.push(new Date().toTimeString().slice(0,8)+'  '+msg);
  if(logs.length>60)logs.shift();
  report();
}
function report(){set('log',['Sidewire 1.4.0',vpn?'Radmin VPN · UDP 43867 / TCP 43867 · TLS':'WebRTC / DTLS · 직접 연결만 허용 (TURN 없음)','디스크 저장 API  '+(window.showSaveFilePicker?'지원':'미지원, 다운로드 128 MiB 이하'),lastStats,...logs].filter(Boolean).join('\n'))}
function pop(help){
  set('dialogTitle',help?'사용 방법':'연결 진단');
  show('manual',help);show('report',!help);report();$('dialog').showModal();
}
$('how').onclick=()=>pop(true);$('diagnose').onclick=()=>pop(false);
$('close').onclick=()=>$('dialog').close();
$('logCopy').onclick=async()=>{try{await navigator.clipboard.writeText($('log').textContent);action('logCopy','복사 완료');setTimeout(()=>action('logCopy','진단 내용 복사'),1300)}catch{const r=document.createRange();r.selectNodeContents($('log'));getSelection().removeAllRanges();getSelection().addRange(r);action('logCopy','직접 복사하세요')}};
$('copy').onclick=async()=>{try{await navigator.clipboard.writeText($('localCode').value);note('코드를 복사했습니다.')}catch{$('localCode').select();note('선택한 코드를 직접 복사하세요.')}};
function screen(v){
  view=v;document.body.dataset.view=v;for(const id of ['start','pair','transfer','vpn'])show(id,id===v);
  show('tabs',!!native&&(v==='start'||v==='vpn'));
  $('scene').classList.toggle('tight',v!=='start');err();
  show('restore',!!(tx||rx)&&v!=='transfer');
}
function status(s,c=''){set('state',s);$('state').className='chip '+c}
function busy(v){$('apply').disabled=$('remoteCode').disabled=v}
function blank(){
  $('localCode').value=$('remoteCode').value='';show('outBox',false);show('inBox',false);busy(false);set('hint','');
}
function shutdown(reason=''){
  $('scene').classList.remove('flowing');
  const a=link;link=null;
  if(a){clearTimeout(a.deadline);clearInterval(a.stats);a.dc?.close();a.pc.close()}
  if(tx){tx.phase='held';tx.run=null}
  if(rx)rx.phase='held';
  blank();screen(vpn?'vpn':'start');
  if(vpn)waiting();else status(reason?'연결 종료':'연결 전',reason?'warn':'');
  set('mode',vpn?'Radmin VPN':'WebRTC · P2P');
  if(reason){log(reason);err(reason)}else if(a)log('연결 닫음');
}
$('back').onclick=()=>shutdown();
$('leave').onclick=()=>{if(!(tx||rx)||confirm('전송을 보관하고 연결을 끊을까요? 창을 닫으면 진행 내역을 잃습니다.'))shutdown()};
$('forget').onclick=()=>{if(confirm('보관 중인 양쪽 전송을 취소할까요?')){cancel('rx');cancel('tx');show('restore',false)}};
window.sidewirePending=()=>!!(tx||rx||unsaved.size);
let installing=false;
window.sidewirePrepareUpdate=()=>{
  if(installing||choosing||link||pending||window.sidewirePending()||view==='pair'||document.querySelector('dialog[open]'))return false;
  installing=true;document.body.inert=true;return true;
};
window.sidewireReleaseUpdate=()=>{installing=false;document.body.inert=false};
window.addEventListener('beforeunload',e=>{if(window.sidewirePending()){e.preventDefault();e.returnValue=true}});
async function codePack(obj){
  const compressed=new Blob([JSON.stringify(obj)]).stream().pipeThrough(new CompressionStream('gzip'));
  const b=new Uint8Array(await new Response(compressed).arrayBuffer());
  return (obj.type==='offer'?'SW1I.':'SW1R.')+btoa(String.fromCharCode(...b)).replaceAll('+','-').replaceAll('/','_').replace(/=+$/,'');
}
async function codeRead(text,type){
  const code=text.replace(/[\s`]/g,'');
  if(code.length>16000||!code.startsWith(type==='offer'?'SW1I.':'SW1R.'))throw Error(type==='offer'?'초대 코드(SW1I.)를 붙여넣으세요.':'응답 코드(SW1R.)를 붙여넣으세요.');
  try {
    const b=Uint8Array.from(atob(code.slice(5).replaceAll('-','+').replaceAll('_','/')),v=>v.charCodeAt(0));
    const stream=new Blob([b]).stream().pipeThrough(new DecompressionStream('gzip')).getReader();
    let bytes=0,parts=[];
    while(true){const {done,value}=await stream.read();if(done)break;
      bytes+=value.length;if(bytes>32768){stream.cancel();throw Error()}parts.push(value)}
    const v=JSON.parse(await new Blob(parts).text());
    if(v.type!==type||!/^[a-f0-9]{32}$/.test(v.id)||typeof v.sdp!=='string'||!v.sdp.startsWith('v=0')||
       (v.sdp.match(/^m=/gm)||[]).length!==1||!/^m=application /m.test(v.sdp)||!/^a=fingerprint:sha-256 /im.test(v.sdp))throw Error();
    return v;
  }catch{throw Error('코드를 읽을 수 없습니다. 처음부터 끝까지 다시 복사하세요.')}
}
function setup(id,role){
  const pc=new RTCPeerConnection({iceServers:[{urls:'stun:stun.cloudflare.com:3478'}],bundlePolicy:'max-bundle'});
  const a=link={id,role,pc,local:{host:0,srflx:0},ready:false,inbox:Promise.resolve()};
  lastStats='';log(role==='offer'?'초대 생성 시작':'초대 수신');
  pc.onicecandidate=e=>{if(link===a&&e.candidate){const t=e.candidate.type;a.local[t]=(a.local[t]||0)+1}};
  pc.onicecandidateerror=e=>{if(link===a)log('STUN 응답 오류 '+e.errorCode)};
  pc.oniceconnectionstatechange=()=>{if(a===link)log('ICE '+pc.iceConnectionState)};
  pc.onconnectionstatechange=()=>{
    if(link!==a)return;
    const s=pc.connectionState;
    log('WebRTC '+s);
    if(s==='failed')shutdown('직접 연결이 끊겼습니다. 두 기기에서 새 초대 코드로 다시 연결하세요. 계속 실패하면 다른 허용된 네트워크에서 시도하세요.');
    if(s==='disconnected'){status('복구 대기','wait');deadline(a,25000,'연결을 복구하지 못했습니다. 새 초대 코드로 다시 연결하세요.')}
    if(s==='connected'&&a.ready){clearTimeout(a.deadline);status('직접 연결됨','live')}
  };
  if(role==='offer')attach(a,pc.createDataChannel('sidewire-1',{ordered:true}));
  else pc.ondatachannel=({channel})=>{if(a===link&&!a.dc&&channel.label==='sidewire-1')attach(a,channel);else channel.close()};
  return a;
}
function deadline(a,ms,msg){clearTimeout(a.deadline);a.deadline=setTimeout(()=>{if(link===a)shutdown(msg)},ms)}
async function generate(a){
  const pc=a.pc;
  await pc.setLocalDescription(a.role==='offer'?await pc.createOffer():await pc.createAnswer());
  let readyAt=0;
  for(let i=0;i<90&&pc.iceGatheringState!=='complete'&&link===a;i++){
    if(a.local.srflx){if(!readyAt)readyAt=performance.now();else if(performance.now()-readyAt>700)break}
    await sleep(100);
  }
  if(link!==a||a.ready)return;
  const sdp=pc.localDescription.sdp;
  log('내 후보 · 로컬 '+a.local.host+' / 외부 '+a.local.srflx);
  if(!/^a=candidate:/m.test(sdp))throw Error('연결 주소를 찾지 못했습니다. 네트워크와 WebRTC 설정을 확인하세요.');
  const code=await codePack({id:a.id,type:a.role,sdp});
  if(link!==a||a.ready)return;
  $('localCode').value=code;show('outBox');
  const host=a.role==='offer';
  set('outLabel',host?'내 초대 코드':'내 응답 코드');show('inBox',host);busy(false);
  set('inLabel','상대방의 응답 코드');action('apply','연결하기');status('응답 대기','wait');
  set('hint',host?'초대 코드를 보낸 뒤 상대방의 응답 코드를 입력하세요.':'응답 코드를 복사해 초대한 사람에게 보내세요.');
  deadline(a,host?600000:150000,'연결 시간이 지났습니다. 새 초대 코드로 다시 시작하세요.');
}
$('invite').onclick=async()=>{
  blank();screen('pair');status('주소 확인 중','wait');set('pairTitle','초대 만들기');set('hint','연결할 수 있는 경로를 찾고 있습니다…');
  let a;try{a=setup(nonce(),'offer');await generate(a)}catch(e){if(!a||link===a)shutdown(e.message)}
};
$('join').onclick=()=>{
  blank();screen('pair');set('pairTitle','초대받기');show('inBox');set('inLabel','상대방의 초대 코드');action('apply','응답 만들기');status('초대받기');$('remoteCode').focus();
};
$('apply').onclick=async()=>{
  const old=link,host=!!old;err();busy(true);
  const text=$('remoteCode').value;
  let a;
  try {
    const remote=await codeRead(text,host?'answer':'offer');
    if(view!=='pair'||link!==old||$('remoteCode').value!==text)return;
    if(host&&remote.id!==old.id)throw Error('다른 초대에 대한 응답입니다. 현재 초대의 응답 코드를 받으세요.');
    a=host?old:setup(remote.id,'answer');
    status('연결 중','wait');set('hint',host?'두 기기를 직접 연결하고 있습니다…':'응답 코드를 만들고 있습니다…');
    await a.pc.setRemoteDescription({type:remote.type,sdp:remote.sdp});
    if(link!==a)return;
    if(!host)await generate(a);
    else if(!a.ready)deadline(a,40000,'직접 연결에 실패했습니다. 양쪽의 연결 진단에서 외부 후보 수와 네트워크 상태를 확인하세요.');
  }catch(e){if(a&&a===link)shutdown('연결 정보를 적용하지 못했습니다. 양쪽에서 새 초대 코드로 시작하세요.');else if(!a&&old===link){busy(false);err(e.message)}}
};
async function stats(a){
  if(a!==link)return;
  try{const r=await a.pc.getStats();if(a!==link)return;
    const list=Array.from(r.values()),tr=list.find(v=>v.type==='transport'&&v.selectedCandidatePairId);
    const pair=r.get(tr?.selectedCandidatePairId)||list.find(v=>v.nominated&&v.state==='succeeded');
    if(!pair)return;
    const l=r.get(pair.localCandidateId),p=r.get(pair.remoteCandidateId);
    const proto=(l?.protocol||'').toUpperCase();
    set('route','P2P · '+proto);
    set('ping',Number.isFinite(pair.currentRoundTripTime)?Math.round(pair.currentRoundTripTime*1000)+' ms':'');
    lastStats='경로  '+l?.candidateType+' ↔ '+p?.candidateType+' / '+proto+' '+$('ping').textContent;report();
  }catch{}
}
function attach(a,dc){
  a.dc=dc;dc.binaryType='arraybuffer';
  dc.onopen=()=>{
    if(link!==a)return;
    a.ready=true;clearTimeout(a.deadline);
    const fingerprints=[a.pc.localDescription,a.pc.remoteDescription].map(d=>d.sdp.match(/a=fingerprint:sha-256 ([0-9a-f:]+)/i)[1]).sort();
    set('verify',hex(sha256(enc.encode(fingerprints.join('|')))).slice(0,8).toUpperCase().match(/.{4}/g).join(' '));
    blank();screen('transfer');status('직접 연결됨','live');set('mode','DTLS · 암호화됨');
    set('ping','');set('route','P2P');stats(a);a.stats=setInterval(()=>stats(a),2500);
    render();log('데이터 채널 열림');
  };
  dc.onclose=()=>{if(link===a)shutdown('상대방과 연결이 종료됐습니다. 다시 연결하려면 새 초대를 만드세요.')};
  dc.onerror=()=>{if(link===a)log('데이터 채널 오류')};
  dc.onmessage=e=>{
    a.inbox=a.inbox.then(async()=>{if(link===a&&a.ready)await onPacket(a,e.data)}).catch(()=>{
      if(a===link)shutdown('잘못된 전송 데이터로 연결을 중단했습니다.')});
  };
}
function post(cmd,id='',value=''){native.postMessage(cmd+'\t'+id+'\t'+value)}
let automatic=false,retryVpn,shared=null;
const chunks=new Map();
if(native)window.chrome.webview.addEventListener('sharedbufferreceived',e=>{shared=new Uint8Array(e.getBuffer())});
async function saveBytes(key,bytes){
 if(!shared)return pipe('chunk',key,bytes);
 shared.set(bytes);
 return new Promise((resolve,reject)=>{
   const timer=setTimeout(()=>{chunks.delete(key);reject(Error('timeout'))},60000);
   chunks.set(key,ok=>{clearTimeout(timer);ok?resolve():reject(Error('disk'))});
   post('chunks',key,String(bytes.length))
 })
}

async function pipe(op,id,body=''){
 const r=await fetch('/'+op+'/'+id,{method:'POST',headers:{'X-Sidewire':'1'},body,cache:'no-store'});
 const value=await r.text();
 if(!r.ok){if(value==='cancel')throw new DOMException('취소','AbortError');throw Error(value)}
 return value;
}
function nativeWriter(f,pick){
 const id=nonce(),buf=new Uint8Array(MiB);
 let used=0;
 async function flush(){
   if(!used)return;
   await saveBytes(id,buf.subarray(0,used));used=0;
 }
 return {
   begin:()=>pipe(pick?'pick':'begin',id,f.size+'|'+f.name),
   async bind(session){await flush();f.offset=Number(await pipe('bind',id,session))},
   async write(data){
     if(used+data.length>buf.length)await flush();
     buf.set(data,used);used+=data.length;
     if(used===buf.length)await flush();
   },
   async close(hash){await flush();f.name=await pipe('commit',id,hash)},
   async abort(){await pipe('abort',id)}
 }
}
function desktopMessage(data){
 if(data.startsWith('write\t')){
    const [,id,v]=data.split('\t');chunks.get(id)?.(v==='true');chunks.delete(id);return true
 }
 if(data.startsWith('update\t')){set('updatesText',data.slice(7));$('check').disabled=false;return true}
  if(!data.startsWith('prefs\t'))return false;
  const p=JSON.parse(data.split('\t')[2]);
  automatic=p.automatic;
 $('updatesToggle').checked=p.updates;$('updatesToggle').disabled=!p.installed;
 if(!p.installed)set('updatesText','자동 설치는 MSI 설치본에서 지원합니다.');
  $('autoToggle').checked=automatic;$('startupToggle').checked=p.autostart;
  show('autoFlag',automatic);set('folderPath',p.folder);set('settingsError',p.error);
  if(p.error&&!$('settings').open)note(p.error);
  if(p.initial&&p.lastVpn&&view==='start')$('tabVpn').click();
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
    else chip.title='라드민 온라인 · Sidewire 응답 없음';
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
  const dc={
    readyState:'open',bufferedAmount:0,
    close(){this.readyState='closed';post('hang',id)},
    send(data){
      if(typeof data==='string')return post('text',id,data);
      throw Error('Use binary transport');
    }
  };
  link={id,dc,vpn:true,ready:true,inbox:Promise.resolve(),pc:{close(){}}};
  blank();screen('transfer');status('라드민 연결됨','live');
  set('verify',code.slice(0,4)+' '+code.slice(4));set('route',peerLabel(ip));set('ping','');
  set('mode','Radmin · TLS');lastStats='Radmin VPN · TCP / TLS';
  render();log('라드민 전송 채널 열림');
  if(accepted){post('notice','connected',peerLabel(ip));log('라드민 연결 자동 수락')}
}
function vpnMessage({data}){
  if(installing)return;
  if(typeof data!=='string'||desktopMessage(data)||!vpn)return;
  const [kind,source,body]=data.split('\t');
  if(!source||!body||(tag&&tag!==source&&kind!=='fault'))return;
  tag=source;
  if(kind==='fault'){
    if(link)shutdown();
    clearRoster();status('연결 확인','warn');show('vpnEmpty',false);log(body);err(body);
    clearTimeout(retryVpn);retryVpn=setTimeout(()=>{if(vpn&&!tag&&view==='vpn')post('start')},15000);return;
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
  if(kind==='progress'){
    if(rx&&['active','paused'].includes(rx.phase)){
      rx.offset=Number(value);send({cmd:'ack',id:rx.id,offset:rx.offset},a);meter('rx');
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
  show('tabs');show('vpnHelp');
  $('updatesToggle').onchange=e=>post('pref','updates',e.target.checked?'1':'0');
  $('check').onclick=()=>{$('check').disabled=true;post('check')};
  $('autoToggle').onchange=e=>post('pref','auto',e.target.checked?'1':'0');
  $('startupToggle').onchange=e=>post('pref','startup',e.target.checked?'1':'0');
  $('openFolder').onclick=()=>post('pref','folder','1');
  window.sidewireMessage=data=>vpnMessage({data});
  function switchMode(on){
    if(vpn===on)return;
    clearTimeout(retryVpn);post('pref','vpn',on?'1':'0');
    vpn=on;lastStats='';clearRoster();
    $('tabVpn').setAttribute('aria-pressed',String(on));$('tabDirect').setAttribute('aria-pressed',String(!on));
    screen(on?'vpn':'start');set('mode',on?'Radmin VPN':'WebRTC · P2P');
    if(on){status('확인 중','wait');post('start')}else{post('stop');status('연결 전')}
  }
  $('tabVpn').onclick=()=>switchMode(true);$('tabDirect').onclick=()=>switchMode(false);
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
      else err('응답이 없습니다. 상대방의 라드민 주소와 Sidewire 실행 상태를 확인하세요.');
    },3500);
  };
}
function send(msg,a=link){
  if(!a?.ready||link!==a||a.dc.readyState!=='open')return false;
  try{a.dc.send(JSON.stringify(msg));return true}catch{shutdown('전송 경로를 잃었습니다. 다시 연결하세요.');return false}
}
const current=dir=>dir==='rx'?rx:tx;
function button(parent,id,title,fn,style=''){
  const b=document.createElement('button');b.id=id;b.textContent=title;b.className='small '+style;b.onclick=fn;parent.append(b);
}
const phases={offered:'받을 파일',waiting:'상대방 수락 대기',held:'연결 중단',verify:'확인 중',saving:'저장 준비',active:'전송 중',paused:'일시 정지',prefix:'이전 구간 확인 중',finish:'저장 확인 중',resume:'이어받기 요청'};
function render(){
  show('drop',!tx);$('scene').classList.toggle('flowing',!!(tx?.phase==='active'||rx?.phase==='active'));
  for(const dir of ['rx','tx']){
    const f=current(dir),el=$(dir),inb=dir==='rx';show(dir,!!f);el.replaceChildren();if(!f)continue;
    el.innerHTML='<div class="row"><div class="symbol">'+icon(inb?'down':'upload')+'</div><div class="space"><div class="name" dir="auto"></div><div class="muted desc"></div></div></div><div class="track"><div class="bar"></div></div><div class="measures"><span class="count"></span><span class="speed"></span></div><div class="tools"></div>';
    el.querySelector('.name').textContent=f.name;
    el.querySelector('.desc').textContent=(inb?'수신':'발신')+' · '+phases[f.phase];
    const tools=el.querySelector('.tools');
    if(f.phase==='offered'){
      if(native||window.showSaveFilePicker)button(tools,'acceptDisk','저장 위치 선택',()=>accept(f,true),'primary');
      if(native||f.size<=ramLimit)button(tools,'acceptRam',native?'바로 저장':'다운로드로 받기',()=>accept(f,false),native||!window.showSaveFilePicker?'primary':'');
    }
    if(f.phase==='resume')button(tools,'resumeRx','이어서 받기',()=>accept(f,false,true),'primary');
    if(!inb&&f.phase==='held')button(tools,'resumeTx','다시 전송 요청',()=>offer(f),'primary');
    if(!inb&&['active','paused'].includes(f.phase))button(tools,'pause',f.phase==='active'?'일시 정지':'계속 보내기',()=>{
      f.phase=f.phase==='active'?'paused':'active';send({cmd:'pause',id:f.id,v:f.phase==='paused'});resetRate(f);render()
    });
    if(!['verify','saving'].includes(f.phase))button(tools,'cancel'+dir,f.phase==='offered'?'거절':'취소',()=>cancel(dir),'danger');
    if(!tools.children.length)tools.style.display='none';
    if(!tools.children.length&&inb&&f.phase==='verify')el.querySelector('.desc').textContent='SHA-256 검증 및 저장 중';
    meter(dir,true);
  }
}
function resetRate(f){f.mark=f.offset;f.tick=performance.now();f.rate=0}
function meter(dir,force=false){
  const f=current(dir),el=$(dir);if(!f||el.hidden)return;
  const now=performance.now();
  if(!force&&now-(f.draw||0)<180)return;
  f.draw=now;
  if(!f.tick)resetRate(f);
  if(now-f.tick>=700){f.rate=(f.offset-f.mark)*1000/(now-f.tick);f.tick=now;f.mark=f.offset}
  const pct=f.size?f.offset/f.size:0;
  el.querySelector('.bar').style.transform='scaleX('+pct+')';
  el.querySelector('.count').textContent=size(f.offset)+' / '+size(f.size)+' · '+(pct*100).toFixed(1)+'%';
  el.querySelector('.speed').textContent=f.phase==='active'&&f.rate>0?Math.ceil((f.size-f.offset)/f.rate)+'초 남음':'';
}
setInterval(()=>{if(view==='transfer'){meter('rx');meter('tx')}},500);
function record(f,dir,hash,url){
  const entry=document.createElement('div');entry.className='entry';
  entry.innerHTML=icon(dir==='rx'?'down':'upload')+'<div class="space"><bdi></bdi><small></small></div><span class="live muted">검증 완료</span>';
  entry.querySelector('bdi').textContent=f.name;
  const elapsed=(performance.now()-f.started)/1000;
  const rate=f.size&&elapsed>=.3?' · 평균 '+(f.size/elapsed/1e6).toFixed(1)+' MB/s':'';
  entry.querySelector('small').textContent=(dir==='rx'?'수신':'발신')+' · '+size(f.size)+rate;
  entry.querySelector('small').style.whiteSpace='normal';
  entry.title='SHA-256 '+hash;
  button(entry,'hash'+f.id,'SHA-256',async()=>{
    try{await navigator.clipboard.writeText(hash);note('SHA-256을 복사했습니다.')}catch{prompt('SHA-256',hash)}
  });
  if(url){
    const save=document.createElement('a');save.textContent='다운로드';save.className='small button primary';save.download=f.name;save.href=url;entry.append(save);artifacts.add(url);
    unsaved.add(url);save.onclick=()=>{unsaved.delete(url);save.textContent='다시 저장'};
  }
  if(native&&dir==='rx'&&!f.pick)button(entry,'folder'+f.id,'폴더 열기',()=>post('pref','folder','1'));
  $('entries').prepend(entry);show('history');log((dir==='rx'?'수신':'발신')+' 완료 · '+size(f.size)+rate+' · SHA-256 일치');
}
$('clear').onclick=()=>{if(unsaved.size&&!confirm('아직 저장하지 않은 다운로드도 사라집니다. 기록을 지울까요?'))return;
  artifacts.forEach(url=>URL.revokeObjectURL(url));artifacts.clear();unsaved.clear();$('entries').replaceChildren();show('history',false)};
function cancel(dir,remote=false,why=''){
  const f=current(dir);if(!f)return;
  if(dir==='rx'){
    rx=null;f.writer?.abort().catch(()=>{});f.parts=[];
  }else{if(f.file.key)pipe('release',f.file.key).catch(()=>{});tx=null;f.run=null}
  if(!remote)send({cmd:dir==='rx'?'reject':'stop',id:f.id,why});
  if(why){log(why);if(f.auto)post('notice','failed',f.name+' · '+why)}
  if(view==='transfer')render();
}
function offer(f){
  if(f.file.key&&!link?.vpn)return err('라드민으로 다시 연결해 주세요.');
  err();f.phase='waiting';f.run=null;
  if(!send({cmd:'offer',id:f.id,name:f.name,size:f.size}))f.phase='held';
  render();
}
function selected(file){
  if(!file||tx||view!=='transfer'||!link?.ready)return;
  tx={file,name:file.name,size:file.size,id:nonce(),offset:0};
  offer(tx);
}
let choosing=false;
$('drop').onclick=async()=>{
 if(!link?.vpn)return $('picker').click();
 if(choosing||tx)return;
 const session=link,key=nonce();choosing=true;$('drop').disabled=true;
 try{
   const info=JSON.parse(await pipe('choose',key));
   if(session===link&&!tx)selected({...info,key});else await pipe('release',key);
 }catch(e){if(e.name!=='AbortError')err('파일을 열지 못했습니다. 사용 중인 파일은 저장 후 다시 선택하세요.')}
 finally{choosing=false;$('drop').disabled=false}
};
$('picker').onchange=e=>{selected(e.target.files[0]);e.target.value=''};
window.addEventListener('dragover',e=>e.preventDefault());
window.addEventListener('drop',e=>e.preventDefault());
$('drop').ondragover=e=>{e.preventDefault();$('drop').classList.add('over')};
$('drop').ondragleave=()=>$('drop').classList.remove('over');
$('drop').ondrop=e=>{
  e.preventDefault();$('drop').classList.remove('over');
  if(e.dataTransfer.files.length!==1||e.dataTransfer.items[0]?.webkitGetAsEntry?.()?.isDirectory)return err('파일을 한 개씩 선택하세요.');
  selected(e.dataTransfer.files[0]);
};
async function accept(f,disk,resume=false,auto=false){
  const a=link;
  if(!a||rx!==f||!['offered','resume'].includes(f.phase))return;
  err();f.phase='saving';render();
  try {
    if(!resume){
      if(native){
        f.pick=!auto&&disk;f.writer=nativeWriter(f,f.pick);f.auto=auto;
        await f.writer.begin();
        if(rx!==f){await f.writer.abort().catch(()=>{});return}
        if(link!==a){await f.writer.abort().catch(()=>{});f.writer=null;return}
      }else if(disk){
        const handle=await window.showSaveFilePicker({suggestedName:f.name});
        if(link!==a||rx!==f)return;
        const stream=await handle.createWritable();
        if(link!==a||rx!==f){await stream.abort();return}
        f.writer=stream;
      }else if(f.size>ramLimit)throw Error();
      f.hash=native?true:sha256.create();f.parts=[];f.offset=0;
    }
    if(f.writing)await f.writing;
    if(native)await f.writer.bind(a.vpn?a.id:'');
    if(link!==a||rx!==f)return;
    f.started??=performance.now();f.phase='active';f.ack=f.offset;resetRate(f);render();
    send({cmd:'ok',id:f.id,offset:f.offset},a);
  }catch(e){
    if(native){
      f.writer?.abort().catch(()=>{});f.writer=null;f.auto=false;
      if(auto&&rx===f)post('notice','failed','받을 위치를 직접 선택하세요.');
    }
    if(link!==a||rx!==f)return;
    f.phase='offered';render();
    if(e.name!=='AbortError')err(e.message==='space'?'저장 공간이 부족합니다.':'저장 위치를 열 수 없습니다. 다른 폴더나 다운로드를 선택하세요.');
  }
}
async function drain(a,f){
 if(f.phase==='paused')return sleep(60);
 if(a.dc.bufferedAmount<=4*MiB)return sleep(2);
 a.dc.bufferedAmountLowThreshold=MiB;
 await new Promise(resolve=>{
   const finish=()=>{clearTimeout(timer);a.dc.removeEventListener('bufferedamountlow',finish);resolve()};
   const timer=setTimeout(finish,80);
   a.dc.addEventListener('bufferedamountlow',finish,{once:true});
 });
}
async function pump(a,f,offset){
  const run=f.run=nonce(),valid=()=>link===a&&tx===f&&f.run===run;
  const hash=sha256.create();
  f.started??=performance.now();f.offset=offset;f.sent=offset;f.phase=offset?'prefix':'active';render();resetRate(f);
  try{
    if(f.file.key){
      if(!a.vpn){f.phase='held';err('라드민으로 다시 연결해 주세요.');render();return}
      let pos=0,digest='';
      do{
        if(!valid())return;
        if(pos===offset&&f.phase==='prefix'){f.phase='active';render()}
        while(valid()&&(f.phase==='paused'||f.sent-f.offset>=32*MiB))await sleep(f.phase==='paused'?65:2);
        if(!valid())return;
        const next=Math.min(pos+MiB,pos<offset?offset:f.size);
        if(pos>=offset)f.sent=next;
        digest=await pipe('stream',f.file.key,JSON.stringify({session:a.id,pos,skip:offset}));
        pos=next;
      }while(pos<f.size);
      if(!valid())return;
      if(!digest)throw Error('hash');
      f.digest=digest;f.phase='finish';render();
      send({cmd:'end',id:f.id,hash:digest},a);return
    }
    for(let pos=0;pos<offset&&valid();pos+=4*MiB){
      const block=await f.file.slice(pos,Math.min(pos+4*MiB,offset)).arrayBuffer();
      hash.update(new Uint8Array(block));
    }
    if(!valid())return;
    if(f.phase==='prefix'){f.phase='active';render()}
    const limit=a.vpn?MiB:Math.min(FRAME,a.pc.sctp?.maxMessageSize||FRAME);
    while(valid()&&f.sent<f.size){
      const data=new Uint8Array(await f.file.slice(f.sent,f.sent+MiB).arrayBuffer());
      if(!data.length)throw Error();
      if(!valid())return;
      hash.update(data);
      for(let i=0;i<data.length;i+=limit){
        while(valid()&&(f.phase==='paused'||a.dc.bufferedAmount>4*MiB||f.sent-f.offset>=32*MiB))await drain(a,f);
        if(!valid())return;
        const chunk=data.subarray(i,i+limit);f.sent+=chunk.length;
        if(a.vpn)await pipe('send',a.id,chunk);else a.dc.send(chunk);
      }
    }
    if(!valid())return;
    f.digest=hex(hash.digest());f.phase='finish';render();
    send({cmd:'end',id:f.id,hash:f.digest},a);
  }catch{
    if(valid()){
      if(a.dc.readyState!=='open'){shutdown('채널이 닫혔습니다. 다시 연결하세요.');return}
      cancel('tx',false,'원본을 읽거나 전송할 수 없습니다.');err('원본 파일이 변경됐거나 전송에 실패했습니다. 파일을 다시 선택하세요.');
    }
  }
}
async function receive(a,buffer){
  const f=rx;
  if(!f||!['active','paused'].includes(f.phase))return;
  if(!buffer.byteLength||buffer.byteLength>65536||f.offset+buffer.byteLength>f.size)throw Error();
  const data=new Uint8Array(buffer);
  try{
    f.writing=(async()=>{
      if(f.writer)await f.writer.write(data);else f.parts.push(data);
      if(!native)f.hash.update(data);
      f.offset+=data.length;
    })();
    await f.writing;
  }catch{if(rx===f){cancel('rx',false,'디스크 기록 실패');err('파일 저장에 실패했습니다. 남은 공간과 쓰기 권한을 확인하세요.')}return}
  if(a!==link||rx!==f)return;
  if(f.offset-f.ack>=(f.offset<MiB?65536:512*1024)||f.offset===f.size){
    f.ack=f.offset;send({cmd:'ack',id:f.id,offset:f.offset},a);
  }
  meter('rx');
}
const done=new Map();
async function finish(a,f,m){
  f.phase='verify';render();
  const digest=native?m.hash:hex(f.hash.digest());
  if(f.offset!==f.size||typeof digest!=='string'||!/^[a-f0-9]{64}$/.test(digest)||digest!==m.hash){cancel('rx',false,'SHA-256 불일치');err('파일 검증에 실패해 저장을 취소했습니다.');return}
  let url;
  try{
    if(f.writer)await f.writer.close(digest);
    else url=URL.createObjectURL(new Blob(f.parts));
  }catch(e){if(rx===f){const why=e.message==='SHA-256'?'SHA-256 불일치':'저장 실패';cancel('rx',false,why);err(why+' · 파일을 저장하지 않았습니다.')}return}
  if(rx!==f){if(url)URL.revokeObjectURL(url);return}
  rx=null;done.set(f.id,digest);record(f,'rx',digest,url);render();
  if(native)post('notice','saved',f.name+' · '+size(f.size));
  if(send({cmd:'done',id:f.id,hash:digest},a))note(url?'검증 완료 · 다운로드를 눌러 저장하세요.':'검증과 저장이 완료됐습니다.');
}
async function onPacket(a,data){
  if(data instanceof ArrayBuffer)return receive(a,data);
  if(typeof data!=='string'||data.length>4096)throw Error();
  const m=JSON.parse(data);
  if(!m||typeof m.id!=='string'||!/^[0-9a-f]{32}$/.test(m.id))throw Error();
  if(m.cmd==='offer'){
    if(!Number.isSafeInteger(m.size)||m.size<0||typeof m.name!=='string'||!m.name||m.name.length>512)throw Error();
    const name=m.name.replace(/[\\/:*?"<>|\x00-\x1f\x7f\u202a-\u202e\u2066-\u2069]/g,'_').replace(/[. ]+$/,'')||'file';
    if(done.has(m.id))return send({cmd:'done',id:m.id,hash:done.get(m.id)});
    if(rx&&rx.id===m.id&&rx.phase==='held'&&rx.size===m.size&&rx.name===name){
      rx.phase=rx.hash?'resume':'offered';render();
      if(native)post('notice','file','다시 전송 요청 · '+name);
      if(automatic&&(!rx.hash||rx.auto))await accept(rx,true,!!rx.hash,!rx.hash);
      return;
    }
    if(rx){send({cmd:'reject',id:m.id,why:'busy'});return}
    if(!native&&m.size>ramLimit&&!window.showSaveFilePicker&&!automatic){send({cmd:'reject',id:m.id,why:'large'});err('128 MiB를 넘는 파일은 PC용 Chrome 또는 Edge에서 받으세요.');return}
    rx={id:m.id,name,size:m.size,offset:0,phase:'offered'};err();render();note('파일 수신 요청이 도착했습니다.');
    if(native)post('notice','file',(automatic?'자동 수신 · ':'')+name+' · '+size(m.size));
    if(automatic)await accept(rx,true,false,true);
    return;
  }
  if(rx&&rx.id===m.id){
    if(m.cmd==='stop'){cancel('rx',true);note('상대방이 전송을 취소했습니다.');return}
    if(['active','paused'].includes(rx.phase)){
      if(m.cmd==='end')return finish(a,rx,m);
      if(m.cmd==='pause'){rx.phase=m.v?'paused':'active';resetRate(rx);render();return}
    }
  }
  if(!tx||tx.id!==m.id)return;
  if(m.cmd==='reject'){
    const why=m.why==='large'?'상대방이 128 MiB 초과 파일을 저장할 수 없습니다.':m.why==='busy'?'상대방이 다른 파일을 받고 있습니다.':m.why==='SHA-256 불일치'?'파일 검증에 실패했습니다.':m.why?'상대방이 저장하지 못했습니다.':'상대방이 수신을 거절하거나 취소했습니다.';
    cancel('tx',true);err(why);return;
  }
  if(m.cmd==='ok'&&tx.phase==='waiting'){
    if(!Number.isSafeInteger(m.offset)||m.offset<0||m.offset>(tx.sent||0))throw Error();
    log('발신 시작 · '+size(tx.size)+' / 시작점 '+size(m.offset));
    void pump(a,tx,m.offset);return;
  }
  if(m.cmd==='ack'&&Number.isSafeInteger(m.offset)&&m.offset>=tx.offset&&m.offset<=tx.sent){
    tx.offset=m.offset;meter('tx');return;
  }
  if(m.cmd==='done'&&tx.digest&&tx.digest===m.hash){
    record(tx,'tx',m.hash);if(tx.file.key)pipe('release',tx.file.key).catch(()=>{});tx=null;render();note('상대방이 파일을 받고 검증했습니다.');
  }
}
if(!window.RTCPeerConnection||!window.CompressionStream||!window.DecompressionStream||!window.isSecureContext){
  $('invite').disabled=$('join').disabled=true;
  err('최신 Chrome 또는 Edge에서 로컬 파일을 직접 열어 주세요.');
}
log('준비 완료');
if(native)post('ready');


pulse($,()=>[tx,rx]);


