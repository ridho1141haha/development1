'use strict';
// Original procedural art; fixed elevated 2.5D view for readable combat shapes.
function createView(canvas){
  const g=canvas.getContext('2d');let W=0,H=0,scale=1,ys=.76,cx=0,cy=0,dpr=1;
  const TAU=Math.PI*2, C=Math.cos,S=Math.sin;
  const random=(i)=>{let v=Math.sin(i*127.1+311.7)*43758.5453;return v-Math.floor(v);};
  function size(){const r=canvas.getBoundingClientRect();dpr=Math.min(2,window.devicePixelRatio||1);W=r.width;H=r.height;canvas.width=Math.round(W*dpr);canvas.height=Math.round(H*dpr);scale=Math.min(W/20.9,(H-76)/17.1);cx=W*.5;cy=H*.49;g.setTransform(dpr,0,0,dpr,0,0);}
  const p=(x,z,h=0)=>[cx+x*scale,cy+z*scale*ys-h*scale];
  function path(points,fill,stroke,width=1){g.beginPath();points.forEach((q,i)=>{const a=p(...q);i?g.lineTo(...a):g.moveTo(...a)});g.closePath();if(fill){g.fillStyle=fill;g.fill()}if(stroke){g.strokeStyle=stroke;g.lineWidth=width;g.stroke()}}
  function ellipse(x,z,rx,rz,fill,stroke=null,width=1,h=0){const q=p(x,z,h);g.beginPath();g.ellipse(...q,rx*scale,rz*scale*ys,0,0,TAU);if(fill){g.fillStyle=fill;g.fill()}if(stroke){g.strokeStyle=stroke;g.lineWidth=width;g.stroke()}}
  function ring(x,z,r,col,width=1){ellipse(x,z,r,r,null,col,width)}
  function rock(x,z,r,h){const pts=Array.from({length:6},(_,i)=>[x+C(i*TAU/6)*r,z+S(i*TAU/6)*r,0]);const top=pts.map(([a,b])=>[x+(a-x)*.72,z+(b-z)*.7,h]);ellipse(x+.12,z+.12,r*1.15,r*.9,'#273c2f4b');for(let i of [0,1,2,3,4,5])path([pts[i],pts[(i+1)%6],top[(i+1)%6],top[i]],['#708074','#829183','#758274','#65766a','#929b86','#68796d'][i]);path(top,'#b4bba3','#c4c7b0',.6);}
  function sector(o,face,reach,arc,fill,stroke){const points=[[o.x,o.z,.015]];for(let i=0;i<=36;i++){const a=face-arc+2*arc*i/36;points.push([o.x+C(a)*reach,o.z+S(a)*reach,.015]);}path(points,fill,stroke,1.5)}
  function rectangle(o,face,length,half,fill,stroke){const dx=C(face),dz=S(face),sx=-dz,sz=dx;const pts=[[0,-half],[length,-half],[length,half],[0,half]].map(([l,r])=>[o.x+dx*l+sx*r,o.z+dz*l+sz*r,.02]);path(pts,fill,stroke,1.5);for(let i=1;i<4;i++){const l=length*i/4;path([[o.x+dx*l+sx*.4,o.z+dz*l+sz*.4,.022],[o.x+dx*(l+.30),o.z+dz*(l+.30),.022],[o.x+dx*l-sx*.4,o.z+dz*l-sz*.4,.022]],'#ffdda4b0')}}
  function txt(x,z,h,text,color,size=11){g.font=`600 ${size}px system-ui`;g.textAlign='center';g.textBaseline='middle';const q=p(x,z,h);g.strokeStyle='#16322c';g.lineWidth=3;g.strokeText(text,...q);g.fillStyle=color;g.fillText(text,...q);}
  function tree(x,z,r){ellipse(x+.3,z+.1,r*.9,r*.55,'#172e2860');path([[x-.12,z,0],[x+.17,z,0],[x+.13,z,2.05],[x-.12,z,2.05]],'#614e3c');for(let i=0;i<3;i++){const h=.48+i*.54,a=r*(1-i*.18);path([[x-a,z+.15,h],[x+a,z+.15,h],[x+.25,z-.12,h+1.5]],i%2?'#4a7858':'#38654c');path([[x-a,z+.15,h],[x+.25,z-.12,h+1.5],[x,z-.14,h]],'#599165')}}
  function background(){const grad=g.createLinearGradient(0,0,0,H);grad.addColorStop(0,'#5e8468');grad.addColorStop(1,'#4d674c');g.fillStyle=grad;g.fillRect(0,0,W,H);
    for(let i=0;i<105;i++){const x=(random(i+7)-.5)*32,z=(random(i+119)-.5)*26;ellipse(x,z,.17+random(i+31)*.8,.18+random(i+52)*.48,i%3?'#76906c55':'#36583d44');}
    ellipse(.25,.3,8.85,8.85,'#354f3b80');ellipse(0,0,8.75,8.75,'#9fa68b');ellipse(0,0,8.48,8.48,'#d0c1a0');ellipse(0,0,8.21,8.21,'#b2ab8c','#e2d0a8',2);ellipse(0,0,7.83,7.83,'#c2b795');
    for(let i=0;i<24;i++){const a=i*TAU/24,b=(i+.97)*TAU/24,r=8.48,k=7.9;path([[C(a)*r,S(a)*r],[C(b)*r,S(b)*r],[C(b)*k,S(b)*k],[C(a)*k,S(a)*k]],i%2?'#a59c81':'#b9ae90','#7e8573',.65)}
    for(let i=0;i<92;i++){const a=random(i+418)*TAU,r=Math.sqrt(random(i+212))*7.45,x=C(a)*r,z=S(a)*r;ellipse(x,z,.07+random(i+392)*.3,.04+random(i+131)*.18,i%2?'#a59d806b':'#e7d5ae74');}
    ring(0,0,3.15,'#9a967f70',1.4);ring(0,0,2.91,'#e5d5ac90',1);for(let i=0;i<8;i++){const a=i*TAU/8;path([[C(a)*3.2,S(a)*3.2],[C(a+.12)*3.46,S(a+.12)*3.46],[C(a)*3.68,S(a)*3.68],[C(a-.12)*3.46,S(a-.12)*3.46]],'#8e907d95')}
    for(let i=0;i<19;i++){const a=(i+.26)*TAU/19;const r=9+random(i+630)*.9,x=C(a)*r,z=S(a)*r;if(i%3===0)tree(x,z,.9+random(i+120)*.45);else rock(x,z,.34+random(i+45)*.35,.25+random(i+51)*.55)}
  }
  function actor(a,enemy,s){const th=a.act?.face??a.face,dx=C(th),dz=S(th),sx=-dz,sz=dx;const pt=(l,r,h)=>[a.x+dx*l+sx*r,a.z+dz*l+sz*r,h];const draw=(points,col,stroke)=>path(points.map(v=>pt(...v)),col,stroke);const dodge=!enemy&&a.act?.kind==='dodge',stun=a.stun>0;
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
      draw([[-.28,-.26,.40*height],[-.28,.26,.40*height],[.18,.23,.47*height],[.28,-.16,.47*height],[.18+lean,-.21,.99*height],[-.19+lean,-.20,.96*height]],'#34776f','#26564d');
      draw([[-.28,-.26,.40*height],[-.19+lean,-.2,.96*height],[.18+lean,-.21,.99*height],[.28,-.16,.47*height]],'#4c9785');
      draw([[-.23,-.25,.71*height],[-.23,.26,.71*height],[.21,.25,.77*height],[.21,-.25,.77*height]],'#d1a164');
      const head=pt(lean,0,1.18*height+bob);ellipse(head[0],head[1],.19,.18,'#d4aa82','#4b4c3d',1,head[2]);ellipse(head[0]-.03,head[1],.22,.20,'#365c60',null,1,head[2]+.13);draw([[-.16,-.28,.99*height],[-.45,-.26,.81*height],[-.16,-.15,.82*height]],'#d48750');
      if(a.guard){draw([[.45,-.38,.36],[.52,-.40,.93],[.62,0,1.13],[.52,.4,.93],[.45,.38,.36],[.48,0,.21]],'#7c9394','#f0c68a');draw([[.52,-.29,.62],[.61,0,.85],[.52,.29,.62],[.51,0,.41]],'#d6b175');if(s.t<=a.parryUntil)ring(a.x,a.z,.8,'#fff0b8',3)}
      else {let swing=a.act?.kind==='attack'?Math.max(-1,Math.min(1,(a.act.time-.16)*5)):0;const arm=pt(.22,.26,.77*height);const tip=pt(.76+swing*.24,.51-swing*.67,.40+Math.max(0,-swing)*.52);g.beginPath();g.moveTo(...p(...arm));g.lineTo(...p(...tip));g.strokeStyle='#3b443d';g.lineWidth=4.5;g.stroke();g.strokeStyle='#f0e5ce';g.lineWidth=2.6;g.stroke();}
      if(dodge)ring(a.x,a.z,.65,'#e8efb0',2);if(stun)txt(a.x,a.z,1.55,'TERHUYUNG','#ffe1af',11);
    }
  }
  function props(s){const w=s.world;
    ellipse(w.pool.x,w.pool.z,w.pool.r,w.pool.r*.85,'#468c91aa','#b2d7ca',1.5);
    for(let i=0;i<4;i++)ellipse(w.pool.x,w.pool.z,w.pool.r*(.25+i*.17),w.pool.r*(.18+i*.14),null,'#d0f0de55',1);
    if(s.mode!=='expedition')return;
    const o=w.wick,pan=w.panel,gate=w.gate,lit=o.lit,dry=o.dryUntil>s.t;
    if(lit){const q=p(o.x,o.z,.4),r=scale*2.5;const gr=g.createRadialGradient(...q,0,...q,r);gr.addColorStop(0,'#ffc86a99');gr.addColorStop(1,'#ffbe6700');g.fillStyle=gr;g.fillRect(q[0]-r,q[1]-r,r*2,r*2);}
    rock(o.x,o.z,.57,.68);ellipse(o.x,o.z,.35,.3,'#453d32','#e0b888',2,.77);
    if(lit){path([[o.x-.23,o.z,.79],[o.x+.23,o.z,.79],[o.x+.05,o.z,1.47+Math.sin(s.t*8)*.13],[o.x-.03,o.z,1.15]],'#ffb757','#ffdc8b',1);}
    else{ellipse(o.x,o.z,.13,.13,dry?'#e9d09e':'#78bccb',null,1,.83);}
    txt(o.x,o.z,1.8,lit?'SUAR MENYALA':dry?'SUMBU KERING':'SUMBU BASAH','#fff0c9',11);
    rock(pan.x,pan.z,.75,.95);ellipse(pan.x,pan.z,.53,.4,'#2d5555','#d6cb9d',1.5,1.0);
    if(pan.revealed){const q=p(pan.x,pan.z,1.03);g.strokeStyle='#b3edec';g.lineWidth=2;g.beginPath();g.moveTo(q[0]-9,q[1]);g.lineTo(q[0],q[1]-8);g.lineTo(q[0]+9,q[1]);g.lineTo(q[0],q[1]+8);g.closePath();g.stroke();}
    txt(pan.x,pan.z,1.8,pan.unlocked?'PANEL TERBUKA':pan.revealed?'UKIRAN TERBACA':'PANEL','#e7f8dc',11);
    for(const dx of [-1.25,1.25])rock(gate.x+dx,gate.z,.49,1.85);
    path([[-1.65,gate.z,1.7],[1.65,gate.z,1.7],[1.65,gate.z,2.12],[-1.65,gate.z,2.12]],'#bcb9a0','#e4e0c1');
    if(!pan.unlocked)for(let i=-2;i<=2;i++){const x=gate.x+i*.38;path([[x-.06,gate.z,0],[x+.06,gate.z,0],[x+.06,gate.z,1.72],[x-.06,gate.z,1.72]],'#5c6e64','#9aa899',.7);}
    else ellipse(gate.x,gate.z,.94,.62,'#7be7bc62','#c4ffe0',2);
    txt(gate.x,gate.z,2.45,pan.unlocked?'PINTU TERBUKA':'PINTU AIR','#fff1c4',11);
  }
  function render(s){if(canvas.getBoundingClientRect().width!==W||canvas.getBoundingClientRect().height!==H)size();g.setTransform(dpr,0,0,dpr,0,0);background();props(s);const e=s.enemy,q=s.player;
    if(e.act){const a=e.act,v=Combat.monster[a.kind],wind=a.time<v.wind,active=a.time<v.wind+v.active;const fill=wind?'#e7974260':active?'#df745e9c':'#ffdc7910',outline=wind?'#ffe1a4':active?'#ffe6bd':'#d9b77b66';if(a.kind==='charge')rectangle(a.origin,a.face,v.reach,v.width,fill,outline);else sector(a.origin,a.face,v.reach,v.arc,fill,outline);}
    if(q.act?.kind==='attack'){const a=q.act,v=Combat.attack[a.i];if(a.time<v.wind+v.active)sector(q,a.face,v.reach,v.arc,a.time<v.wind?'#72b9c03b':'#e5f4be8b','#e1e9bd');}
    if(q.act?.kind==='spell'){const a=q.act,v=Combat.spells[a.spell],o=a.target==='enemy'?e:s.world[a.target];const col={ember:'#ffb65c',gust:'#c5ebbe',pulse:'#95d7f3'}[a.spell];ring(q.x,q.z,.77,col,3);if(a.time<v.wind){ring(q.x,q.z,v.reach,col+'80',1);if(o)ring(o.x,o.z,.88,col,2);}}
    const selected=s.target==='enemy'?e:s.world[s.target];if(selected&&Combat.targetValid(s,s.target))ring(selected.x,selected.z,1.04,'#fff6c5',2);
    const arr=(e.hp>0?[[q,false],[e,true]]:[[q,false]]).sort((a,b)=>a[0].z-b[0].z);for(const [a,enemy] of arr)actor(a,enemy,s);
    if(e.hp>0){if(Combat.wet(e,s))txt(e.x,e.z,1.52,'BASAH','#afe9f6',10);if(e.markedUntil>s.t)ring(e.x,e.z,.96,'#a1dbf5',3);}
    if(s.effect&&s.t-s.effect.t<.45){const a=s.effect,alpha=1-(s.t-a.t)/.45;const col={ember:'#ffcc75',gust:'#c8f3d2',pulse:'#a0e4ff'}[a.spell];const v=p(a.sx,a.sz,.68),w=p(a.x,a.z,.65);g.save();g.globalAlpha=alpha;g.strokeStyle=col;g.lineWidth=4;g.beginPath();g.moveTo(...v);g.lineTo(...w);g.stroke();ring(a.x,a.z,.3+2*(1-alpha),col,2);g.restore();}
    if(s.flash&&s.t-s.flash.t<.72&&s.flash.type==='hit')txt(e.x,e.z,1.8+(s.t-s.flash.t)*.55,s.flash.text.split(' ').pop(),'#ffe4a3',15);
  }
  size();window.addEventListener('resize',size);return render;
}
