export function pulse($,read){
 const reduce=matchMedia('(prefers-reduced-motion: reduce)');
 const scene=$('scene'), data=[],tau=Math.PI*2;
 let range=60,last=0,lastSample=0,previous=[null,null],rates=[0,0];
 function canvas(id){
   const c=$(id),r=Math.min(devicePixelRatio,2),w=c.clientWidth,h=c.clientHeight;
   if(!w||!h)return;
   if(c.width!==Math.round(w*r)||c.height!==Math.round(h*r)){c.width=w*r;c.height=h*r}
   const ctx=c.getContext('2d');ctx.setTransform(r,0,0,r,0,0);ctx.clearRect(0,0,w,h);
   return {ctx,w,h}
 }
 function sample(t){
   const jobs=read();
   if(t-lastSample<400)return;
   rates=jobs.map((f,i)=>{
     const prev=previous[i];previous[i]=f?{id:f.id,pos:f.offset}:null;
     if(!['active','finish'].includes(f?.phase)||!prev||f.id!==prev.id)return 0;
     return Math.max(0,(f.offset-prev.pos)/(t-lastSample)/1000)
   });
   lastSample=t;data.push({t,rates});while(data[0]?.t<t-121000)data.shift();
   rates.forEach((v,i)=>{const el=$(i?'rxSpeed':'txSpeed');const slow=v>0&&v<.5;
     el.textContent=slow?String(Math.max(1,Math.round(v*1000))):v.toFixed(1);
     $(i?'rxUnit':'txUnit').textContent=slow?'KB/s':'MB/s';el.parentElement.classList.toggle('moving',v>0)})
 }
 let high=1;
 function chart(t){
   const a=canvas('plot');if(!a)return;
   const {ctx,w,h}=a,values=data.filter(v=>v.t>t-range*1000-500);
   const peak=Math.max(.05,...values.flatMap(p=>p.rates));
   high=reduce.matches?peak:high+(peak-high)*(peak>high?.32:.04);
   for(const [i,color]of [[1,'#94c3ff'],[0,'#5bf6b3']]){
     const points=values.map(v=>[w-5+(v.t-t)*w/(range*1000),h-6-Math.min(1,v.rates[i]/high)*(h-16)]);
     if(!points.length)continue;
     const line=new Path2D();line.moveTo(0,h-6);
     for(let j=0;j<points.length;j++){
       const [x,y]=points[j],prev=points[j-1];if(!prev)line.lineTo(x,y);
       else{const m=(prev[0]+x)*.5;line.bezierCurveTo(m,prev[1],m,y,x,y)}
     }
     const [x,y]=points.at(-1);
     line.lineTo(w-5,y);ctx.lineWidth=2;ctx.strokeStyle=color;ctx.shadowColor=color;ctx.shadowBlur=7;ctx.stroke(line);ctx.shadowBlur=0;
     const fill=ctx.createLinearGradient(0,0,0,h);fill.addColorStop(0,color+'46');fill.addColorStop(1,color+'02');
     line.lineTo(w,h);line.lineTo(0,h);ctx.fillStyle=fill;ctx.fill(line);
     ctx.fillStyle=color;ctx.beginPath();ctx.arc(w-5,y,3.3,0,tau);ctx.fill()
   }
 }
 $('range').onclick=()=>{
   range=range===60?15:range===15?120:60;
   $('range').textContent='최근 '+range+'초';
   document.querySelectorAll('.axis span').forEach((el,i)=>el.textContent=i===4?'현재':Math.round((4-i)*range/4)+'초'+(i?'':' 전'))
 };
 function animate(t){
   requestAnimationFrame(animate);
   if(t-last<(reduce.matches?500:33))return;last=t;
   if(document.body.dataset.view==='transfer'){sample(t);chart(t)}
 }
 requestAnimationFrame(animate);
 $('recent').onclick=()=>{
   const box=$('past');box.replaceChildren();
   if(!$('entries').childElementCount)box.textContent='아직 전송 기록이 없습니다.';
   for(const entry of $('entries').children){const copy=entry.cloneNode(true);
     copy.querySelectorAll('[id]').forEach(el=>{const orig=$(el.id);el.removeAttribute('id');el.onclick=()=>orig.click()});
     box.append(copy)}
   $('historyView').showModal()
 };
 $('exitHistory').onclick=()=>$('historyView').close();
 $('dashboard').onclick=()=>{scene.scrollIntoView({behavior:reduce.matches?'instant':'smooth'});(document.body.dataset.view==='transfer'?$('leave'):$('refreshVpn')).focus()};
 document.addEventListener('click',e=>{
  const btn=e.target.closest('button');if(!btn||reduce.matches)return;
  btn.animate([{transform:'scale(.96)'},{transform:'scale(1.02)'},{transform:'scale(1)'}],{duration:225,easing:'ease-out'})
 });
}
