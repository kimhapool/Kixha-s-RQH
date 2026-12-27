const R=require('@dimforge/rapier3d-compat'),fs=require('fs')
const fps=300, dt=1/fps, sq=Math.sqrt,pi=Math.PI;
function axes({x,y,z,w}){return [[1-2*(y*y+z*z),2*(x*y+z*w),2*(x*z-y*w)],[2*(x*y-z*w),1-2*(x*x+z*z),2*(y*z+x*w)],[2*(x*z+y*w),2*(y*z-x*w),1-2*(x*x+y*y)]]}
function up(q){let a=axes(q).map(k=>k[1]);let j=a.map(Math.abs).indexOf(Math.max(...a.map(Math.abs)));return [[3,1,2],[4,6,5]][+(a[j]<0)][j]}
let seed=398516; function r(){seed=(1664525*seed+1013904223)>>>0;return seed/4294967296}
function sim(q,dir){
 let w=new R.World({x:0,y:-83,z:0});w.timestep=dt;
 let floor=w.createRigidBody(R.RigidBodyDesc.fixed().setTranslation(0,-1,0))
 let bounce=.25+r()*.18
 w.createCollider(R.ColliderDesc.cuboid(100,1,100).setFriction(.72).setRestitution(bounce),floor)
 const b=w.createRigidBody(R.RigidBodyDesc.dynamic().setTranslation(0,1.002,0).setRotation(q).setAngularDamping(1.12).setLinearDamping(.37))
 w.createCollider(R.ColliderDesc.roundCuboid(.64,.64,.64,.36).setFriction(.65).setRestitution(bounce),b)
 let a=r()*2*pi,v=24+r()*14
 let params=[dir*(3+r()*6),10.6+r()*3.25,(r()-.52)*10,Math.sin(a)*v,(r()-.5)*20,Math.cos(a)*v]
 b.setLinvel({x:params[0],y:params[1],z:params[2]},true)
 let frames=[],t=0,turn=0,contacts=[],prev=0,max=0
 for(let i=0;i<=fps*1.3;i++){
  if(i>=3&&i<=10){let k=(i-2)/8;b.setAngvel({x:k*params[3],y:k*params[4],z:k*params[5]},true)};let p=b.translation(),rot=b.rotation(),vel=b.linvel(),spin=b.angvel(),av=Math.hypot(spin.x,spin.y,spin.z)
  let gap=p.y-.36-.64*axes(rot).reduce((s,e)=>s+Math.abs(e[1]),0)
  if(vel.y>prev+1.6&&prev<-.8&&gap<.03)contacts.push(i/fps)
  prev=vel.y; turn+=av*dt;max=Math.max(max,p.y)
  if(av>.25||Math.abs(vel.y)>.38)t=i/fps
  frames.push([p.x,p.y,p.z,rot.x,rot.y,rot.z,rot.w,gap,av])
  w.step()
 }
 let rot=b.rotation(),p=b.translation(),num=up(rot),axis=axes(rot)
 let xaxis=axis[[0,0,0,2,2,0,0][num]],theta=Math.atan2(xaxis[2],xaxis[0])
 let yaw=Math.atan2(Math.sin(2*theta),Math.cos(2*theta))*.5
 if([4,5].includes(num))yaw=Math.atan2(Math.sin(4*theta),Math.cos(4*theta))*.25
 let res={frames,t,turn,contacts,max,rot:{x:rot.x,y:rot.y,z:rot.z,w:rot.w},num,params,yaw,end:[p.x,p.y,p.z]}
 w.free();return res
}
async function bank(){
 await R.init()
 let buckets=Array.from({length:6},()=>[])
 const count=97
 for(let i=0;i<4600;i++){
  const u=sim({x:0,y:0,z:0,w:1},r()>.5?1:-1)
  if(u.turn<8.2||u.t<.55||u.t>.99||u.contacts.length<2||Math.abs(u.end[1]-1)>.007||Math.abs(u.yaw)>.72||Math.hypot(u.end[0],u.end[2])>6.2)continue
  if(buckets[u.num-1].length>=12)continue
  let rows=[]
  for(let j=0;j<count;j++){
    const t=j/(count-1),m=t-.27*Math.sin(Math.PI*t)/Math.PI
    let k=m*(u.t+.07)*300, i=Math.floor(k), a=u.frames[i], b=u.frames[i+1]
    let values=a.slice(0,7).map((v,n)=>v+(b[n]-v)*(k-i))
    let mag=Math.hypot(...values.slice(3))
    for(let l=3;l<7;l++)values[l]/=mag
    if(j&&rows[j-1].slice(3).reduce((s,v,l)=>s+v*values[l+3],0)<0)for(let l=3;l<7;l++)values[l]*=-1
    rows.push(values)
  }
  buckets[u.num-1].push(rows)
  if(buckets.every(b=>b.length===12))break
 }
 console.log(buckets.map(b=>b.length))
 if(buckets.some(b=>b.length<12))throw Error("insufficient samples")
 let f=Buffer.alloc(6*12*count*7*4)
 buckets.flat(3).forEach((v,i)=>f.writeFloatBE(v,i*4))
 fs.writeFileSync(require('path').resolve(__dirname,'../app/src/main/assets/toss.bin'),f)
}
bank().catch(e=>{console.error(e);process.exit(1)})
