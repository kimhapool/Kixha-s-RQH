(()=>{
const log=s=>window.ipc.postMessage('qa\t'+s),$=id=>document.getElementById(id);
window.addEventListener('error',e=>log(e.message));
window.addEventListener('unhandledrejection',e=>log(e.reason));
const sleep=n=>new Promise(r=>setTimeout(r,n));
async function wait(fn,n=600){
 while(--n>0){if(fn())return;await sleep(100)}
 throw Error('Timeout '+fn+' '+$('problem').textContent+' '+$('vpnAsk').textContent+' '+$('state').textContent+' '+$('log').textContent)
}
window.addEventListener('DOMContentLoaded',async()=>{
log('ready '+location.href);
 await wait(()=>$('folderPath').textContent);
 $('settingsBtn').click();$('startupToggle').click();await sleep(300);
 await wait(()=>$('startupToggle').checked);$('startupToggle').click();$('settingsClose').click();
 if(role==='b')await wait(()=>!$('autoFlag').hidden)
 await wait(()=>$('roster').querySelector('button:not(:disabled)'));
 log('roster '+$('state').textContent);
 if(role==='a')$('roster').querySelector('button:not(:disabled)').click();
 await wait(()=>!$('transfer').hidden);log('channel '+$('verify').textContent);
 await sleep(450);log('lanes '+$('mode').textContent);
 if(testShort){
   const original=window.sidewireMessage;
   window.sidewireMessage=data=>{if(testDelay&&data.includes('progress\t')&&!window.firstByte){
       window.firstByte=true;log('first batch '+data.split('|').pop()+' B')}
     if(testDelay&&data.includes('"cmd":"ack"')){setTimeout(()=>original(data),180);return}
     if(data.startsWith('test\t')){window.omitted=true;log(data.split('|').pop())}original(data)};
 }
 if(testShort&&role==='a')await sleep(550);
 for(const sender of ['a','b']){
 const total=testBytes[sender==='a'?0:1]/1048576;
 const file=sender==='a'?'sample.bin':'b.bin',start=performance.now();
 if(role===sender&&sender==='a')$('drop').click();
 else if(role===sender)window.ipc.postMessage('test-drop');
 else if(role==='a'){await wait(()=>$('acceptRam'));$('acceptRam').click()}
 if(!testRate&&!testShort&&sender==='a'&&role==='a'){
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
 if(testRate){
   // Reuse the same names in both directions to exercise full-duplex I/O and safe naming.
   await sleep(450);
   if(role==='a')$('drop').click();
   else window.ipc.postMessage('test-drop');
   if(role==='a'){await wait(()=>$('acceptRam'));$('acceptRam').click()}
   await wait(()=>$('entries').children.length===4,1200);
   log('duplex PASS');
 }
 if(testShort)log('diagnostics '+$('log').textContent);
 log('PASS');await sleep(window.omitted?6000:1200);window.ipc.postMessage('quit');
})
})();


