#version 300 es
precision highp float;
precision highp int;
out vec4 frag;
uniform mat3 rot;
uniform vec2 offset, tile;
uniform float height, tilt, scale, amber, halo, whiteMode, idle, width, span;
uniform vec3 paper;
#define bg paper
#define ice mix(vec3(0.,229.,255.)/255.,vec3(.018,.46,.56),whiteMode)
#define gold mix(vec3(1.,.784,.341),vec3(.715,.355,.012),whiteMode)
float sat(float v){return clamp(v,0.,1.);}
float sq(float x){return x*x;}
float gauss(float x,float s){return exp(-.5*sq(x/s));}
float sd(vec3 p){
 vec3 d=abs(p)-.64;
 return length(max(d,0.))+min(max(d.x,max(d.y,d.z)),0.)-.36;
}
float pipDist(vec2 p,int n){
 vec2 v=abs(p);
 float d=length(v-vec2(.50));
 if(n==6) d=min(d,length(vec2(v.x-.50,v.y)));
 if(n<=3)d=(n==1)?2.:min(length(p-vec2(.5)),length(p+vec2(.5)));
 if((n&1)==1)d=min(d,length(p));
 return d;
}
vec3 shade(vec3 p,vec3 view,float floorH){
 vec3 cp=clamp(p,vec3(-.64),vec3(.64));
 vec3 ln=normalize(p-cp);
 vec3 N=rot*ln;
 vec3 al=abs(ln);
 vec2 uv; int face;
 if(al.y>max(al.x,al.z)){uv=p.xz;face=(p.y>0.?1:6);}
 else if(al.x>al.z){uv=vec2(p.z,p.y);face=(p.x>0.?3:4);}
 else{uv=vec2(p.x,-p.y);face=(p.z>0.?2:5);}
 float d=pipDist(uv,face);
 vec3 L=normalize(vec3(-.56,.93,-.62));
 vec3 H=normalize(L+view);
 float facing=sat(dot(view,N));
 float sky=sat(.50+.50*N.y);
 float light=sat(dot(N,L));
 float edge=1.-max(max(al.x,al.y),al.z);
 vec3 base=bg*mix(.37+.39*sky+.31*light,.58+.28*sky+.19*light,whiteMode);
 float rim=pow(1.-facing,3.);
 vec3 spec=vec3(.84,.91,1.);
 vec3 R=reflect(-view,N);
 float soft=pow(sat(dot(N,H)),16.);
 float silk=pow(sat(dot(N,normalize(view+vec3(-.94,.16,-.37)))),44.);
 float strip=pow(sat(dot(R,normalize(vec3(-.67,.39,-.63)))),36.);
 float btm=pow(sat(dot(R,normalize(vec3(.65,-.2,.73)))),16.);
 base+=spec*(.033*soft+.044*silk+.051*strip+.022*btm+.135*rim*(.24+light)+.062*pow(sat(dot(N,normalize(vec3(-.72,.38,-.71)))),6.));
 base*=mix(.65,.89,whiteMode)+mix(.35,.11,whiteMode)*smoothstep(-.04,.62,floorH);
 float top=smoothstep(.92,.99,N.y);
 vec3 tint=mix(ice,gold,amber*top);
 // White porcelain: cool bounce on side faces, broad studio key and a narrow rim.
 vec3 porcelain=vec3(.997,.999,1.) - vec3(.183,.139,.092)*(1.-sat(N.y));
 porcelain+=vec3(.043,.041,.035)*(light-.74)+.069*silk+.063*strip;
 porcelain+=vec3(.038,.047,.06)*rim;
 porcelain-=vec3(.045,.037,.022)*(1.-smoothstep(0.,.58,floorH));
 porcelain-=vec3(.046,.033,.019)*gauss(facing-.52,.24)*(1.-light);
 base=mix(base,porcelain,whiteMode);
 base+=mix(gold,vec3(.24,.116,-.09),whiteMode)*halo*.36*rim;
 if(d<.415){
  vec2 gradient=vec2(pipDist(uv+vec2(.001,0),face)-d,pipDist(uv+vec2(0,.001),face)-d)*1000.;
  vec3 tang=al.y>max(al.x,al.z)?vec3(gradient.x,0.,gradient.y):(al.x>al.z?vec3(0.,gradient.y,gradient.x):vec3(gradient.x,-gradient.y,0.));
  float side=dot(rot*tang,L);
  float dim=.47+.53*smoothstep(-.1,.92,N.y);
  float well=1.-smoothstep(.157,.177,d);
  base=mix(base,mix(vec3(.034,.046,.062),mix(vec3(.68,.76,.80),vec3(.87,.74,.54),amber),whiteMode)+max(-side,0.)*spec*.21,well*.95);
  base+=spec*(.022+.043*side)*gauss(d-.168,.008);
  base+=mix(tint,mix(vec3(-.34,-.13,-.09),vec3(.07,-.19,-.40),amber),whiteMode)*dim*(.185*gauss(max(d-.101,0.),.075)+.032*gauss(d,.175)*(1.-smoothstep(.31,.40,d)));
  float aa=span*.66/width/scale/max(.17,facing);
  float lens=1.-smoothstep(.118-aa,.118+aa,d);
  vec3 core=tint*dim*(1.025-.105*sq(min(1.,d/.113))+.062*side);
  core+=spec*(.045+.23*gauss(d-.086,.012)*pow(sat(side*1.37),4.))*dim;
  core=mix(core,mix(bg*.36,vec3(1.),whiteMode),idle*(1.-smoothstep(.063-aa,.063+aa,d)));
  base=mix(base,core,lens);
  // A recessed lens keeps a deep upper lip and a brighter pool of reflected light.
  if(whiteMode>.001) {
    float metal=amber*top;
    float aaW=aa*.95;
    float hole=1.-smoothstep(.140-aaW,.140+aaW,d);
    float inside=1.-smoothstep(.122-aaW,.122+aaW,d);
    float g=clamp(side*1.45,-1.,1.);
    float rr=min(d/.123,1.);
    vec3 lip=mix(vec3(.65,.72,.79),vec3(.99,1.,1.),.5-.5*g);
    vec3 body=mix(vec3(.025,.29,.57),vec3(.86,.356,.013),metal);
    vec3 bounce=mix(vec3(.0,.766,.94),vec3(1.,.805,.19),metal);
    vec3 bead=mix(body,bounce,sat(.33-.56*g*rr));
    bead*=1.-.37*smoothstep(.69,1.,rr)-.11*max(g,0.);
    bead+=vec3(.59,.79,.94)*(.42*gauss(rr-.62,.105)*pow(sat(g),11.)+.054*gauss(rr-.64,.3));
    bead+=vec3(.13,.12,.08)*gauss(rr-.82,.075)*sat(-g);
    bead=mix(bead,vec3(.995,.999,1.),idle*(1.-smoothstep(.071-aaW,.071+aaW,d)));
    vec3 enamel=mix(porcelain,lip,hole);
    enamel=mix(enamel,bead*(.72+.28*dim),inside);
    enamel+=halo*metal*vec3(.14,-.028,-.2)*gauss(d-.124,.081);
    base=mix(base,enamel,whiteMode);
  }
 }
 return base;
}
float lineDist(vec3 p,vec3 dir){
 float t=0.;
 for(int i=0;i<3;i++){
   vec3 q=p+dir*t;
   t-=dot(q-clamp(q,vec3(-.64),vec3(.64)),dir);
 }
 return length(max(abs(p+t*dir)-.64,0.))-.36;
}
vec3 scene(vec2 pixel, out bool hit){hit=false;
 float c=cos(tilt),s=sin(tilt);
 vec3 V=vec3(0.,c,s);
 vec2 uv=(pixel-offset)/scale;
 vec3 O=vec3(uv.x,-s*uv.y,c*uv.y);
 mat3 it=transpose(rot);
 vec3 origin=it*O,ray=it*(-V);
 // Intersect a convex rounded box using tangent-plane steps. Grazing
 // rays converge without the missing wedges of a fixed-distance march.
 float t=-1.49;
 if(dot(uv,uv)<2.21){
   for(int i=0;i<12;i++){
      vec3 p=origin+t*ray;
      vec3 v=p-clamp(p,vec3(-.64),vec3(.64));
      float len=length(v);
      float f=len-.36;
      if(f<.00010){hit=true;return shade(p,V,O.y-t*c+height);}
      float slope=-dot(v,ray);
      if(slope<.00001)break;
      t+=f*len/slope;
      if(t>1.49)break;
   }
 }
 vec3 floorPoint=vec3(uv.x,-height,(uv.y-s*height)/c);
 vec3 L=normalize(vec3(-.165,1.,-.175));
 vec3 lp=it*floorPoint,ld=it*L;
 float sh=lineDist(lp,ld);
 float contact=sd(lp);
 float diffuse=lineDist(lp,it*vec3(0,1,0));
 float gap=max(0.,height-.36-.64*(abs(rot[0].y)+abs(rot[1].y)+abs(rot[2].y)));
 float ao=exp(-3.9*max(0.,contact));
 float softness=.255+.46*gap;
 float shadowWeight=(1.-smoothstep(-softness,softness*1.42,sh))/(1.+gap*2.1);
 float ambient=gauss(max(0.,diffuse),.168+.21*gap)/(1.+1.8*gap);
 float lift=gauss(max(0.,diffuse),.144)*sat(-uv.x-uv.y)*exp(-2.*gap);
 vec3 color=bg*(1.-(.216*shadowWeight+.095*ambient+.21*ao)*mix(1.,.46,whiteMode))+vec3(.085,.087,.092)*lift;
 color-=whiteMode*vec3(.044,.026,.0)*shadowWeight;
 float edge=halo>.001?lineDist(origin,ray):1.;
 color+=mix(gold,vec3(.17,-.32,-.92),whiteMode)*halo*(.30*gauss(max(0.,edge),.235)+.050*gauss(max(0.,edge),.43));
 float floorDistance=max(0.,diffuse);
 float shortFall=gauss(floorDistance,.094+.21*gap)/(1.+gap*2.2);
 float spread=gauss(max(0.,sh),.137+.34*gap)/(1.+gap*1.4);
 vec3 drop=bg-vec3(.031,.024,.018)*shortFall-vec3(.077,.057,.034)*spread-vec3(.111,.088,.066)*ao;
 drop+=vec3(.067,.042,.020)*lift;
 drop+=vec3(.16,-.17,-.64)*halo*(.64*gauss(max(0.,edge),.163)+.20*gauss(max(0.,edge),.31));
 return mix(color,drop,whiteMode);
}

void main(){
 vec2 uvLocal=gl_FragCoord.xy-tile; vec2 coord=vec2(uvLocal.x,width-uvLocal.y)/width-.5;
 vec2 pt=coord*span;
 bool hit; vec3 result=scene(pt,hit);
 vec2 edge2=max(abs(coord)-.184,0.); float mask=1.-smoothstep(.185,.313,length(edge2)); if(hit) mask=1.;
 if(hit){frag=vec4(result,1.);return;}
 vec3 shadow=mix(bg,result,mask);
 float alpha=clamp(max(max(abs(shadow.r-bg.r),abs(shadow.g-bg.g)),abs(shadow.b-bg.b))*5.5,0.,1.);
 if(alpha<.003)discard;
 frag=vec4(clamp(bg+(shadow-bg)/alpha,0.,1.),alpha);
}
