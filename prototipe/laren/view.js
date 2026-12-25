'use strict';
// Original procedural art; fixed elevated 2.5D view for readable combat shapes.
function createView(canvas){
  const g=canvas.getContext('2d');let W=0,H=0,scale=1,ys=.76,cx=0,cy=0,dpr=1,zoom=false;
  const TAU=Math.PI*2, C=Math.cos,S=Math.sin,cos=C,sin=S;
  const random=(i)=>{let v=Math.sin(i*127.1+311.7)*43758.5453;return v-Math.floor(v);};
  function size(){const r=canvas.getBoundingClientRect();dpr=Math.min(2,window.devicePixelRatio||1);W=r.width;H=r.height;canvas.width=Math.round(W*dpr);canvas.height=Math.round(H*dpr);scale=Math.min((W-16)/25.4,(H-20)/18.5);cx=W*.5;cy=H*.49;g.setTransform(dpr,0,0,dpr,0,0);}
  const p=(x,z,h=0)=>[cx+x*scale,cy+z*scale*ys-h*scale];
  function path(points,fill,stroke,width=1){g.beginPath();points.forEach((q,i)=>{const a=p(...q);i?g.lineTo(...a):g.moveTo(...a)});g.closePath();if(fill){g.fillStyle=fill;g.fill()}if(stroke){g.strokeStyle=stroke;g.lineWidth=width;g.stroke()}}
  function ellipse(x,z,rx,rz,fill,stroke=null,width=1,h=0){const q=p(x,z,h);g.beginPath();g.ellipse(...q,rx*scale,rz*scale*ys,0,0,TAU);if(fill){g.fillStyle=fill;g.fill()}if(stroke){g.strokeStyle=stroke;g.lineWidth=width;g.stroke()}}
  function ring(x,z,r,col,width=1){ellipse(x,z,r,r,null,col,width)}
  function rock(x,z,r,h){const pts=Array.from({length:6},(_,i)=>[x+C(i*TAU/6)*r,z+S(i*TAU/6)*r,0]);const top=pts.map(([a,b])=>[x+(a-x)*.72,z+(b-z)*.7,h]);ellipse(x+.12,z+.12,r*1.15,r*.9,'#273c2f4b');for(let i of [0,1,2,3,4,5])path([pts[i],pts[(i+1)%6],top[(i+1)%6],top[i]],['#708074','#829183','#758274','#65766a','#929b86','#68796d'][i]);path(top,'#b4bba3','#c4c7b0',.6);}
  function sector(o,face,reach,arc,fill,stroke){const points=[[o.x,o.z,.015]];for(let i=0;i<=36;i++){const a=face-arc+2*arc*i/36;points.push([o.x+C(a)*reach,o.z+S(a)*reach,.015]);}path(points,fill,stroke,1.5)}
  function rectangle(o,face,length,half,fill,stroke){const dx=C(face),dz=S(face),sx=-dz,sz=dx;const pts=[[0,-half],[length,-half],[length,half],[0,half]].map(([l,r])=>[o.x+dx*l+sx*r,o.z+dz*l+sz*r,.02]);path(pts,fill,stroke,1.5);for(let i=1;i<4;i++){const l=length*i/4;path([[o.x+dx*l+sx*.4,o.z+dz*l+sz*.4,.022],[o.x+dx*(l+.30),o.z+dz*(l+.30),.022],[o.x+dx*l-sx*.4,o.z+dz*l-sz*.4,.022]],'#ffdda4b0')}}
  function txt(x,z,h,text,color,size=11){g.font=`600 ${size}px system-ui`;g.textAlign='center';g.textBaseline='middle';const q=p(x,z,h);g.strokeStyle='#16322c';g.lineWidth=3;g.strokeText(text,...q);g.fillStyle=color;g.fillText(text,...q);}
  function tree(x,z,r){ellipse(x+.3,z+.1,r*.9,r*.55,'#172e2860');path([[x-.12,z,0],[x+.17,z,0],[x+.13,z,2.05],[x-.12,z,2.05]],'#614e3c');for(let i=0;i<3;i++){const h=.48+i*.54,a=r*(1-i*.18);path([[x-a,z+.15,h],[x+a,z+.15,h],[x+.25,z-.12,h+1.5]],i%2?'#4a7858':'#38654c');path([[x-a,z+.15,h],[x+.25,z-.12,h+1.5],[x,z-.14,h]],'#599165')}}
  function actor(a,enemy,s){const th=a.act?.face??a.face,dx=C(th),dz=S(th),sx=-dz,sz=dx;const pt=(l,r,h)=>[a.x+dx*l+sx*r,a.z+dz*l+sz*r,h+(a.y||0)];const draw=(points,col,stroke)=>path(points.map(v=>pt(...v)),col,stroke);const dodge=!enemy&&a.act?.kind==='dodge',stun=a.stun>0;
    ellipse(a.x,a.z,enemy?.82:.43,enemy?.56:.35,'#26362966');ring(a.x,a.z,enemy?.72:.50,enemy?'#8b5149':'#376f66',2);
    if(enemy){const bob=stun?.07:Math.sin(s.t*5)*.035;const low=a.act&&a.act.time<Combat.monster[a.act.kind].wind?.13:0;
      for(let j of [-1,1])for(let k of [-1,1])draw([[j*.37,k*.27,0],[j*.37,k*.45,0],[j*.48,k*.44,.49],[j*.18,k*.27,.61]],'#565b4e','#424d43');
      draw([[-.77,-.32,.53],[-.6,.5,.51],[.53,.5,.5],[.77,-.33,.56],[.22,-.43,1.04+bob-low],[-.35,-.37,.98+bob-low]],'#6d7967','#505d50');
      draw([[-.77,-.32,.53],[-.35,-.37,.98+bob-low],[.22,-.43,1.04+bob-low],[.7,-.26,.79-low],[.2,.48,.83-low],[-.6,.5,.51]],'#a6ae92','#7d876e');
      draw([[-.55,-.3,.92],[.25,-.37,1.06-low],[.06,.29,1.11-low],[-.39,.35,.92]],'#c1c1a1');
      draw([[.42,-.39,.6-low],[1.03,-.25,.52-low],[1.12,.18,.53-low],[.48,.38,.64-low],[.74,.26,.94-low],[.7,-.22,.96-low]],'#747e6b','#505d50');
      for(const j of [-1,1]){draw([[.74,j*.19,.85-low],[.92,j*.36,.82-low],[1.48,j*.54,1.02-low]],'#e4d5ab','#bcb28f');draw([[.86,j*.19,.75-low],[.98,j*.18,.75-low],[.91,j*.13,.79-low]],'#ffbf69');}
      for(let i=0;i<3;i++)draw([[-.55+i*.27,-.20,.98-low],[-.42+i*.27,0,1.24-low],[-.25+i*.27,.20,.97-low]],'#ddd7b4','#a5ac91');
      if(stun){txt(a.x,a.z,1.8,'TERBUKA','#ffe3a0',12);for(let i=0;i<3;i++){const q=p(a.x+C(s.t*3+i*2)*.43,a.z+S(s.t*3+i*2)*.35,1.42);g.fillStyle='#ffe2a0';g.beginPath();g.arc(...q,2.8,0,TAU);g.fill();}}
    }else{const lean=dodge?.34:0,bob=dodge?.05:Math.sin(s.t*9)*.025;const height=dodge?.62:1;
      for(let j of [-1,1])draw([[-.13,j*.14,0],[.12,j*.16,0],[.04,j*.20,.52*height],[-.17,j*.17,.52*height]],'#463e35','#273b32');
      draw([[-.28,-.26,.40*height],[-.28,.26,.40*height],[.18,.23,.47*height],[.28,-.16,.47*height],[.18+lean,-.21,.99*height],[-.19+lean,-.20,.96*height]],a.other?'#886b9a':'#34776f','#26564d');
      draw([[-.28,-.26,.40*height],[-.19+lean,-.2,.96*height],[.18+lean,-.21,.99*height],[.28,-.16,.47*height]],a.other?'#b291c4':'#4c9785');
      draw([[-.23,-.25,.71*height],[-.23,.26,.71*height],[.21,.25,.77*height],[.21,-.25,.77*height]],'#d1a164');
      const head=pt(lean,0,1.18*height+bob);ellipse(head[0],head[1],.19,.18,'#d4aa82','#4b4c3d',1,head[2]);ellipse(head[0]-.03,head[1],.22,.20,'#365c60',null,1,head[2]+.13);draw([[-.16,-.28,.99*height],[-.45,-.26,.81*height],[-.16,-.15,.82*height]],'#d48750');
      if(a.guard){draw([[.45,-.38,.36],[.52,-.40,.93],[.62,0,1.13],[.52,.4,.93],[.45,.38,.36],[.48,0,.21]],'#7c9394','#f0c68a');draw([[.52,-.29,.62],[.61,0,.85],[.52,.29,.62],[.51,0,.41]],'#d6b175');if(s.t<=a.parryUntil)ring(a.x,a.z,.8,'#fff0b8',3)}
      else {let swing=a.act?.kind==='attack'?Math.max(-1,Math.min(1,(a.act.time-.16)*5)):0;const arm=pt(.22,.26,.77*height);const tip=pt(.76+swing*.24,.51-swing*.67,.40+Math.max(0,-swing)*.52);g.beginPath();g.moveTo(...p(...arm));g.lineTo(...p(...tip));g.strokeStyle='#3b443d';g.lineWidth=4.5;g.stroke();g.strokeStyle='#f0e5ce';g.lineWidth=2.6;g.stroke();}
      if(dodge)ring(a.x,a.z,.65,'#e8efb0',2);if(stun)txt(a.x,a.z,1.55,'TERHUYUNG','#ffe1af',11);
    }
  }
  const places=Laren.places;
  function quad(x,z,w,d,c,h=0){path([[x-w/2,z-d/2,h],[x+w/2,z-d/2,h],[x+w/2,z+d/2,h],[x-w/2,z+d/2,h]],c);}
  function house(x,z,w,d,c){quad(x,z,w,d,'#314b3d70');path([[x-w/2,z-d/2,0],[x+w/2,z-d/2,0],[x+w/2,z-d/2,1.5],[x-w/2,z-d/2,1.5]],'#d3bd8c');path([[x-w/2,z+d/2,0],[x+w/2,z+d/2,0],[x+w/2,z+d/2,1.5],[x-w/2,z+d/2,1.5]],c,'#77634c');path([[x-w/2-.2,z-d/2-.12,1.5],[x,z-d/2-.12,2.35],[x,z+d/2+.12,2.35],[x-w/2-.2,z+d/2+.12,1.5]],'#b46545','#713d32');path([[x,z-d/2-.12,2.35],[x+w/2+.2,z-d/2-.12,1.5],[x+w/2+.2,z+d/2+.12,1.5],[x,z+d/2+.12,2.35]],'#8c4a36','#713d32');path([[x-.28,z+d/2+.01,0],[x+.28,z+d/2+.01,0],[x+.28,z+d/2+.01,.92],[x-.28,z+d/2+.01,.92]],'#74513a');}
  function board(o){for(let j of [-1,1])path([[o.x+j*.34-.045,o.z,0],[o.x+j*.34+.045,o.z,0],[o.x+j*.34+.045,o.z,1.27],[o.x+j*.34-.045,o.z,1.27]],'#715039');path([[o.x-.49,o.z,.66],[o.x+.49,o.z,.66],[o.x+.49,o.z,1.34],[o.x-.49,o.z,1.34]],'#99704b','#e8cb92');path([[o.x-.34,o.z,.76],[o.x+.32,o.z,.76],[o.x+.32,o.z,1.21],[o.x-.34,o.z,1.21]],'#f2dbab');}
  function background(s){const bg=g.createLinearGradient(0,0,0,H);bg.addColorStop(0,'#456b58');bg.addColorStop(1,'#354e3c');g.fillStyle=bg;g.fillRect(0,0,W,H);
    quad(0,-6.1,24,8.8,'#8da66b');quad(0,5.5,24,7.6,'#a6b676');
    for(let i=0;i<150;i++){const x=(random(i+43)-.5)*23,z=(random(i+211)-.5)*19;if(Math.abs(z)>1.85)ellipse(x,z,.08+random(i+11)*.35,.05+random(i+64)*.22,i%3?'#6d925b48':'#d5ca8a6b');}
    quad(-7,-5.2,1.8,7,'#c5b788');quad(-7,5,1.8,6.6,'#c5b788');quad(-3.5,4.1,7,1.5,'#d5c295');quad(-2,-5.3,7.5,1.15,'#c8b88d');quad(-2,-7.25,2.0,4.8,'#c8b88d');quad(0,2.45,1.65,1.5,'#cdbb8a');quad(0,-2.65,1.65,2.0,'#cdbb8a');
    for(const j of [-1,1]){const high=j<0?s.tideNorth:s.tideSouth;quad(0,j*.85,24,1.7,high?'#337c94':'#5ca4a3');for(let i=0;i<29;i++){const x=((i*2.33+s.t*1.5)%24)-12;quad(x,j*(.12+(i*.71)%1.49),.35+i%3*.12,.035,high?'#c2e7df':'#d3f0dc99');}}
    for(let i=0;i<19;i++){let x=-11+i*1.22;if(Math.abs(x+7)<1.4||Math.abs(x)<1.4)continue;for(let j of [-1,1])rock(x,j*1.8,.19+random(i+18)*.19,.13);}
    // Old bridge and newly repaired shortcut are actual walkable surfaces.
    quad(-7,0,2.23,3.6,'#b88250',.10);for(let i=0;i<12;i++)quad(-7,-1.64+i*.30,2.18,.035,'#875633',.105);
    for(let j of [-1,1]){path([[-7+j*1.09,-1.8,.20],[-7+j*1.09,1.8,.20],[-7+j*1.09,1.8,.68],[-7+j*1.09,-1.8,.68]],'#9c6c4599','#684b37');}
    if(s.pub.repaired){quad(0,0,2.1,3.48,'#d5aa70',.045);for(let i=0;i<9;i++)quad(0,-1.6+i*.40,2.05,.035,'#795138',.07);for(const j of [-1,1])path([[j*1.02,-1.8,.2],[j*1.02,1.8,.2],[j*1.02,1.8,.65],[j*1.02,-1.8,.65]],'#c6a86d5d','#f3deb0');}
    else{for(const j of [-1,1])if(!(j<0?s.tideNorth:s.tideSouth)){quad(0,j*1.015,1.8,.65,'#c1ba9c');quad(0,j*1.015,1.5,.49,'#d4c5a3');}quad(0,0,1.8,.72,'#bdb591');quad(0,0,1.57,.52,'#88a060');}
    ellipse(places.pool.x,places.pool.z,1.6,1.35,'#428c91aa','#b2d7ca',1.5);for(let i=0;i<3;i++)ellipse(7,-3.8,.4+i*.4,.27+i*.34,null,'#d1e9d399',1);
    // Northern fence aligns with the gate collider; southern opening is deliberately inviting.
    for(let x=-10.8;x<11;x+=.65){if(Math.abs(x+2)<1.18)continue;rock(x,-8.35,.38,.62);}
    quad(7,-5.7,7.7,5.1,'#a29a6455');
    for(let i=0;i<12;i++){let x=3.6+random(i+78)*6.8,z=-7.7+random(i+101)*4.1;if(Math.hypot(x-7,z+3.8)>1.7)ellipse(x,z,.25,.14,'#b18e5a77');}
    // Sparse scenery outside walkable objects; no invisible decorative colliders.
    for(let i=0;i<8;i++){tree(-12.5, -9+i*2.5,1.0);tree(12.5,-9+i*2.5,1.0);}
    house(-10.2,7.8,2.7,1.8,'#e4c996');house(8.9,7.6,2.6,1.8,'#d9c08a');
    for(let i=0;i<35;i++){const x=4.2+i%7*.64,z=3.7+Math.floor(i/7)*.62;path([[x-.10,z,0],[x+.10,z,0],[x+.17,z,.50],[x,z,.67]],i%2?'#dfbd63':'#e5ca78');}
    const o=places.wick;house(-5.7,-6.6,2.15,1.7,'#e6d0a4');const wheel=p(-4.65,-6.6,.95);g.strokeStyle='#745039';g.lineWidth=3;g.beginPath();g.ellipse(...wheel,.7*scale,.70*scale,0,0,TAU);g.stroke();for(let i=0;i<8;i++){let a=i*TAU/8+s.t*.5;g.beginPath();g.moveTo(...wheel);g.lineTo(wheel[0]+cos(a)*.69*scale,wheel[1]+sin(a)*.69*scale);g.stroke();}
    const lit=s.pub.lit,dry=s.pub.dryUntil>s.t;if(lit){const q=p(o.x,o.z,.4),r=scale*2.0;const gr=g.createRadialGradient(...q,0,...q,r);gr.addColorStop(0,'#ffc86aaa');gr.addColorStop(1,'#ffbe6700');g.fillStyle=gr;g.fillRect(q[0]-r,q[1]-r,r*2,r*2);}
    rock(o.x,o.z,.43,.63);ellipse(o.x,o.z,.30,.25,'#453d32','#e0b888',1.5,.69);if(lit)path([[o.x-.22,o.z,.72],[o.x+.21,o.z,.72],[o.x+.05,o.z,1.3+sin(s.t*8)*.13],[o.x-.04,o.z,1.02]],'#ffc663','#ffdc8b',1);else ellipse(o.x,o.z,.14,.12,dry?'#e9d09e':'#78bccb',null,1,.73);
    const pan=places.panel;rock(pan.x,pan.z,.53,.8);ellipse(pan.x,pan.z,.38,.30,s.pub.revealed?'#378a88':'#4f6259','#d6cb9d',1.5,.84);if(s.pub.revealed)path([[pan.x-.18,pan.z,.90],[pan.x,pan.z-.16,.90],[pan.x+.18,pan.z,.90],[pan.x,pan.z+.16,.90]],'#b5eece');
    const gate=places.gate;for(const j of [-1,1])rock(gate.x+j*1.22,-8.35,.39,1.6);path([[gate.x-1.45,-8.35,1.45],[gate.x+1.45,-8.35,1.45],[gate.x+1.45,-8.35,1.85],[gate.x-1.45,-8.35,1.85]],'#b8b9a2','#e4d9bb');if(!s.pub.gate){for(let j=-2;j<=2;j++)path([[gate.x+j*.40-.06,-8.35,0],[gate.x+j*.40+.06,-8.35,0],[gate.x+j*.40+.06,-8.35,1.45],[gate.x+j*.40-.06,-8.35,1.45]],'#66766c','#a5b0a1',.5);}else ellipse(gate.x,-8.48,1.03,.36,'#85efb87d');
    rock(places.cache.x,places.cache.z,.43,.77);board(places.north);board(places.south);board(places.mentor);
    const b=places.bench;quad(b.x,b.z,1.5,.73,'#6e533c',.05);path([[b.x-.75,b.z+.31,0],[b.x+.75,b.z+.31,0],[b.x+.75,b.z+.31,.7],[b.x-.75,b.z+.31,.7]],'#896448');quad(b.x,b.z,1.65,.88,'#c3935d',.71);
    for(let i=0;i<3;i++){const a=places.wood;quad(a.x+i*.18-.2,a.z+i*.17,.95,.14,'#835539',.16+i*.13);}
    const cargo=places.cargo;for(let i=0;i<3;i++){quad(cargo.x+i*.28-.3,cargo.z,.30,.46,'#a7814e',.2+i*.08);}
    const child=places.child;ellipse(child.x,child.z,.27,.2,'#374b3b66');path([[child.x-.20,child.z,0],[child.x+.2,child.z,0],[child.x+.13,child.z,.65],[child.x-.13,child.z,.65]],'#b27b4b');ellipse(child.x,child.z,.15,.14,'#e1b88d',null,1,.77);quad(child.x+.57,child.z,.9,.30,'#6aa5af');for(let i=0;i<3;i++)path([[child.x+.24+i*.23,child.z-.1,.02],[child.x+.42+i*.23,child.z-.1,.02],[child.x+.33+i*.23,child.z+.06,.02]],i===2?'#74c6e1':'#f5d278');
    // Courier walks the old bridge until the repaired route is public.
    const routeX=s.pub.repaired?0:-7, f=(s.t%16)/16, cz=5-10*(f<.5?f*2:2-f*2);ellipse(routeX+.5,cz,.24,.16,'#3a503966');path([[routeX+.32,cz,0],[routeX+.68,cz,0],[routeX+.65,cz,.69],[routeX+.35,cz,.69]],'#c48a48');ellipse(routeX+.5,cz,.14,.13,'#e0b38a',null,1,.83);
    if(scale>12){txt(routeX+.5,cz,1.18,'Kurir','#ffe2aa',10);}
    const labels={child:'Perahu',launch:'Kisi air',mentor:'Latihan',wood:'Kayu',bench:'Bengkel',cargo:'Gudang',south:'Balai selatan',north:'Balai utara',wick:lit?'Suar menyala':dry?'Sumbu kering':'Sumbu basah',panel:s.pub.revealed?'Ukiran terbaca':'Panel',gate:s.pub.gate?'Pintu terbuka':'Pintu air',cache:'Batu penanda',watch:'Jejak tanduk'};
    for(const [key,name] of Object.entries(labels)){const a=places[key];if(key==='cache'&&!s.pub.gate)continue;const labelH=key==='gate'?2.05:key==='north'||key==='south'||key==='mentor'?1.60:key==='wick'?1.53:key==='panel'?1.16:key==='child'?1.10:.70;if(scale>=15||Laren.dist(s.me,a)<2.6)txt(a.x,a.z,labelH,name,'#fff0cf',scale<17?9:10);}
  }
  let rendered=null;
  function render(s,near=false){if(!s?.me)return;if(canvas.getBoundingClientRect().width!==W||canvas.getBoundingClientRect().height!==H)size();const fit=Math.min((W-16)/25.4,(H-20)/18.5);scale=near?Math.max(fit*1.55,27):fit;cx=W*.5-(near?s.me.x*scale:0);cy=H*.51-(near?s.me.z*scale*ys:0);if(near){if(24*scale>W)cx=Math.max(W-12*scale,Math.min(12*scale,cx));if(20.1*scale*ys>H)cy=Math.max(H-9.6*scale*ys,Math.min(10.5*scale*ys,cy));}rendered=s;g.setTransform(dpr,0,0,dpr,0,0);background(s);const e=s.enemy,q=s.me;
    if(e.act){const a=e.act,v=Combat.monster[a.kind],wind=a.time<v.wind,active=a.time<v.wind+v.active,fill=wind?'#e797426c':active?'#df745eaa':'#ffdc7910',outline=wind?'#ffe1a4':active?'#ffe6bd':'#d9b77b66';if(a.kind==='charge')rectangle(a.origin,a.face,v.reach,v.width,fill,outline);else sector(a.origin,a.face,v.reach,v.arc,fill,outline);}
    if(q.act?.kind==='attack'){const a=q.act,v=Combat.attack[a.i];if(a.time<v.wind+v.active)sector(q,a.face,v.reach,v.arc,a.time<v.wind?'#72b9c04b':'#e5f4be8b','#e1e9bd');}
    if(q.act?.kind==='spell'){const a=q.act,v=Combat.spells[a.spell],o=a.target==='enemy'?e:places[a.target],col={ember:'#ffb65c',gust:'#c5ebbe',pulse:'#95d7f3'}[a.spell];ring(q.x,q.z,.77,col,3);if(a.time<v.wind){ring(q.x,q.z,v.reach,col+'80',1);if(o)ring(o.x,o.z,.88,col,2);}}
    const selected=q.target==='enemy'?e:places[q.target];if(selected)ring(selected.x,selected.z,.95,'#fff7bd',2);
    const arr=[[q,false],...s.others.map(a=>[{...a,other:true,stun:0},false]),...(e.hp>0?[[e,true]]:[])].sort((a,b)=>a[0].z-b[0].z);for(const [a,enm] of arr){actor(a,enm,s);if(!enm)txt(a.x,a.z,1.66+(a.y||0),a.name,a.other?'#eed6ff':'#e1f6d5',11);}
    if(e.hp>0){txt(e.x,e.z,1.78,'Tanduk · '+Math.ceil(e.hp)+' HP','#ffd4a7',10);if(e.wet>s.t)txt(e.x,e.z,1.48,'BASAH','#afe9f6',9);if(e.markedUntil>s.t)ring(e.x,e.z,.96,'#a1dbf5',3);}
  }
  function pick(clientX,clientY){if(!rendered)return null;const r=canvas.getBoundingClientRect(),x=(clientX-r.left-cx)/scale,z=(clientY-r.top-cy)/(scale*ys);let all=Object.entries({...places,enemy:rendered.enemy}).filter(([k])=>k!=='pool'&&(k!=='cache'||rendered.pub.gate));all.sort((a,b)=>Math.hypot(a[1].x-x,a[1].z-z)-Math.hypot(b[1].x-x,b[1].z-z));return all.length&&Math.hypot(all[0][1].x-x,all[0][1].z-z)<2.1?all[0][0]:null;}
  size();window.addEventListener('resize',size);return {render,pick};
}
