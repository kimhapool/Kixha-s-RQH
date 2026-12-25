(()=>{
const log=s=>window.ipc.postMessage('qa\t'+s),$=id=>document.getElementById(id);
window.addEventListener('error',e=>log(e.message));
window.addEventListener('unhandledrejection',e=>log(e.reason));
const sleep=n=>new Promise(r=>setTimeout(r,n));
async function wait(fn,n=600){
 while(--n>0){if(fn())return;await sleep(100)}
 throw Error('Timeout '+fn+' '+$('problem').textContent+' '+$('log').textContent)
}
window.addEventListener('DOMContentLoaded',async()=>{
 window.chrome.webview.addEventListener('sharedbufferreceived',()=>log('shared'));log('ready '+location.href);
 await wait(()=>$('folderPath').textContent);
 $('settingsBtn').click();$('startupToggle').click();await sleep(300);
 await wait(()=>$('startupToggle').checked);$('startupToggle').click();$('settingsClose').click();
 if(testRTC){
   if(role==='a'){$('invite').click();await wait(()=>$('localCode').value);window.ipc.postMessage('exchange\t\t'+$('localCode').value)}
   else $('join').click();
   await wait(()=>{if(!window.remote)window.ipc.postMessage('exchange');return window.remote});
   $('remoteCode').value=window.remote;$('apply').click();
   if(role==='b'){await wait(()=>$('localCode').value);window.ipc.postMessage('exchange\t\t'+$('localCode').value)}
 }else{
 $('tabVpn').click();
 if(role==='b'){$('autoToggle').click();await wait(()=>!$('autoFlag').hidden)}
 await wait(()=>$('roster').querySelector('button:not(:disabled)'));
 log('roster');
 if(role==='a')$('roster').querySelector('button:not(:disabled)').click();
 }
 await wait(()=>!$('transfer').hidden);log('channel '+$('verify').textContent);
 if(testRTC)setInterval(()=>log("meter "+$("txSpeed").textContent+" "+$("rxSpeed").textContent),1000);const block=new Uint8Array(1048576);
 for(let i=0;i<block.length;i++)block[i]=i%251;
 for(const sender of ['a','b']){
 const total=sender==='a'?256:64;
 const file=sender==='a'?'sample.bin':'b.bin',start=performance.now();
 if(role===sender&&sender==='a'&&!testRTC){$('drop').click()}
 else if(role===sender){
 const d=new DataTransfer();d.items.add(new File(Array(total).fill(block),file));
 $('picker').files=d.files;$('picker').dispatchEvent(new Event('change'));
 }else if(role==='a'||testRTC){await wait(()=>$('acceptRam'));$('acceptRam').click()}
 if(!testRTC&&sender==='a'&&role==='a'){
   await wait(()=>$('pause')&&$('tx').innerText.includes('MiB /'));
   $('pause').click();await sleep(350);$('pause').click();log('pause+resume');
   window.confirm=()=>true;
   $('leave').click();
   await wait(()=>!$('vpn').hidden);
   await sleep(1800);
   $('refreshVpn').click();
   await wait(()=>$('roster').querySelector('button:not(:disabled)'));
   $('roster').querySelector('button:not(:disabled)').click();
   await wait(()=>$('resumeTx'));$('resumeTx').click();log('reconnected');
 }
 await wait(()=>$('entries').innerText.includes(file),1800);
 log(file+' '+(total*1048.576/(performance.now()-start)).toFixed(2)+' MB/s '+$('entries').firstChild.innerText);
 }
 log('PASS');await sleep(1200);window.ipc.postMessage('quit');
})
})();


