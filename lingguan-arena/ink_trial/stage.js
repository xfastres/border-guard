const $=s=>document.querySelector(s), cv=$('#stage'), c=cv.getContext('2d');
const img={},keys=new Set(),pi=Math.PI,tau=2*pi;
const clamp=(a,l,h)=>Math.min(Math.max(a,l),h);
const mix=(a,b,t)=>a+(b-a)*t;
const len=(x,z)=>Math.hypot(x,z);
const dist=(a,b)=>len(a.x-b.x,a.z-b.z);
const hero={x:0,z:0,dir:1,hp:5,action:0,cd:0,dodge:0,immune:0,stride:0,moving:false};
let outfit=0,weapon=0,pair=false,far=false,mode='study',clock=0,flash=0;
let kills=0,fx=[],enemies=[],msgTime=0,drag=null,cut=false,pressed=false,serial=0;
const cam={x:0,z:0,zoom:0};
function sync(){
  const fight=mode==='fight';
  $('#name').textContent=fight?'试炼 · '+(kills===3?'镇守山门':'驱散山魇 '+kills+'/3'):
    (pair?'双衣同招':outfit?'玄鹤':'远山')+'  /  '+(weapon?'赤霄重剑':'青霜细剑');
  $('#hp').hidden=!fight;
  $('#hp i').style.width=20*hero.hp+'%';
  $('#info span').textContent=(matchMedia('(pointer:coarse)').matches?'拖动行走 · 点按出剑':'WASD 移动　长按 J 连斩')+(fight?'　·　避开红圈':'');
  $('#pair').classList.toggle('active',pair);
  $('#pair').disabled=fight;
  $('#view').classList.toggle('active',far);
  $('#start span').textContent= fight?'退出试炼':mode==='study'?'开启试炼':'再试一次';
}
function message(s,t=1.4){
  $('#message span').textContent=s;msgTime=t;$('#message').hidden=false;
}
function clearStage(){
  enemies=[];fx=[];drag=null;cut=false;pressed=false;
  Object.assign(hero,{x:0,z:0,dir:1,hp:5,action:0,cd:0,dodge:0,immune:0,moving:false});
  mode='study';kills=0;pair=false;far=false;msgTime=0;sync();
}
function spawn(x,z,boss=false){
  const hp=boss?8:2;
  enemies.push({x,z,boss,hp,max:hp,wait:.7,wind:0,hit:0,id:serial++,range:boss?355:225});
}
function battle(){
  const active=mode==='fight';clearStage();if(active)return;
  mode='fight';far=true;hero.x=-220;
  spawn(540,-280);spawn(-990,85);spawn(950,245);
  message('山魇来袭 · 红圈落下前闪避',2);sync();
}
function act(key){
  switch(key){
    case 'Digit1':outfit^=1;break;
    case 'Digit2':weapon^=1;break;
    case 'KeyC':if(mode!=='fight'){pair=!pair;hero.x=hero.z=0;hero.dir=1}break;
    case 'KeyV':far=!far;break;
    case 'Enter':battle();break;
    case 'Space':dash();break;
    case 'KeyJ':attack();break;
    case 'Escape':clearStage();break;
  }sync();
}
for(const [id,key] of Object.entries({suit:'Digit1',blade:'Digit2',pair:'KeyC',view:'KeyV',start:'Enter',dash:'Space'})){
  $('#'+id).onclick=()=>act(key);
}
$('#slash').onpointerdown=e=>{e.currentTarget.setPointerCapture(e.pointerId);pressed=true;attack()};
$('#slash').onlostpointercapture=()=>pressed=false;
$('#slash').onclick=e=>{if(!e.detail)attack()};
window.addEventListener('keydown',e=>{
  if(e.metaKey||e.altKey||e.ctrlKey)return;
  if(e.code==='Tab')return;
  if(e.code==='Space'||e.code==='Enter'||e.code.startsWith('Arrow'))e.preventDefault();
  keys.add(e.code);if(!e.repeat)act(e.code);
});
window.onkeyup=e=>keys.delete(e.code);
window.onblur=()=>{keys.clear();drag=null;pressed=false};
function pos(e){const r=cv.getBoundingClientRect();return [(e.clientX-r.left)*1440/r.width,(e.clientY-r.top)*810/r.height]}
cv.onpointerdown=e=>{
  cv.setPointerCapture(e.pointerId);const [x,y]=pos(e);
  drag={x,y,u:0,v:0,id:e.pointerId};
};
cv.onpointermove=e=>{
  if(!drag||drag.id!==e.pointerId)return;
  const [x,y]=pos(e);drag.u=x-drag.x;drag.v=y-drag.y;
};
cv.onpointerup=e=>{
  if(drag&&len(drag.u,drag.v)<14){
    if(mode!=='fight')hero.dir=drag.x<720?-1:1; attack();
  }
  drag=null;
};
cv.onlostpointercapture=()=>drag=null;
function motion(){
  let x=Number(keys.has('KeyD')||keys.has('ArrowRight'))-Number(keys.has('KeyA')||keys.has('ArrowLeft'));
  let z=Number(keys.has('KeyS')||keys.has('ArrowDown'))-Number(keys.has('KeyW')||keys.has('ArrowUp'));
  if(drag&&len(drag.u,drag.v)>12){x=drag.u;z=drag.v}
  const d=len(x,z)||1;return [x/d,z/d];
}
function dash(){
  if(hero.cd>0)return;
  let [x,z]=motion();if(!x&&!z)x=hero.dir;
  Object.assign(hero,{dx:x,dz:z,dir:Math.sign(x)||hero.dir,dodge:.19,cd:.69,immune:.32,action:0});
}
function attack(){
  if(hero.action>0||hero.dodge>0)return;
  const nearest=enemies.reduce((a,b)=>!a||dist(hero,b)<dist(hero,a)?b:a,null);
  if(nearest)hero.dir=Math.sign(nearest.x-hero.x)||hero.dir;
  hero.period=weapon?.64:.49;hero.action=hero.period;hero.swing=weapon;cut=false;
}
function burst(x,z,n,tint){
  for(let i=0;i<n;i++)fx.push({x,z,h:120+Math.random()*80,vx:(Math.random()-.5)*960,vh:Math.random()*750-220,t:.24+Math.random()*.34,tint});
}
function strike(){
  const heavy=hero.swing;
  for(const e of enemies){
    const dx=(e.x-hero.x)*hero.dir,dz=e.z-hero.z;
    if(dx< -100||len(dx,1.38*dz)>(heavy?552:475)+(e.boss?80:0))continue;
    e.hp-=heavy?2:1;e.hit=.19;e.x+=hero.dir*(e.boss?24:82);
    burst(e.x,e.z,16,heavy?'#ffb353':'#aefffa');flash=.09;
    if(e.hp<=0){kills++;burst(e.x,e.z,28,'#ffd997')}
  }
  enemies=enemies.filter(e=>e.hp>0);
  if(mode==='fight'&&!enemies.length){
    if(kills===3){spawn(hero.x>0?-850:850,0,true);message('守关者 · 破阵')}
    else {mode='won';message('试炼已过 · 云开见山',3);far=false}
  }
  sync();
}
function update(dt){
  clock+=dt;msgTime-=dt;$('#message').hidden=msgTime<=0;flash=Math.max(0,flash-dt);
  for(const k of ['immune','cd','dodge','action'])hero[k]=Math.max(0,hero[k]-dt);
  if(pressed||keys.has('KeyJ'))attack();
  let [x,z]=motion();
  if(hero.dodge>0){x=hero.dx;z=hero.dz}
  hero.moving=!!(x||z);
  if(x&&!hero.action)hero.dir=Math.sign(x);
  if(hero.moving)hero.stride+=dt*9.5;
  let speed=hero.dodge>0?2020:hero.action?155:540;
  if(hero.action>0&&!cut&&hero.action<=hero.period*.62){
    cut=true;if(mode==='fight')hero.x+=hero.dir*66;strike();
  }
  hero.x=clamp(hero.x+x*dt*speed,pair?-455:-1300,pair?455:1300);
  hero.z=clamp(hero.z+z*dt*speed,-470,410);
  for(const e of enemies){
    e.wait-=dt;e.hit-=dt;
    const d=dist(hero,e)||1;
    if(e.wind>0){
      e.wind-=dt;
      if(e.wind<=0){
        burst(e.x,e.z,9,'#fc5539');e.wait=1.1;
        if(d<e.range&&!hero.immune){
          hero.hp--;hero.immune=.9;flash=.14;sync();
          if(!hero.hp){mode='lost';enemies=[];message('暂退一步 · 再试一剑',3);sync();break}
        }
      }
    }else if(d<e.range*.83&&e.wait<=0){e.wind=e.delay=e.boss?.8:.66}
    else if(d>e.range*.61&&e.hit<=0){
      const step=(e.boss?222:158)*dt/d;
      e.x+=(hero.x-e.x)*step;e.z+=(hero.z-e.z)*step;
    }
    e.x=clamp(e.x,-1340,1340);
  }
  for(const p of fx){p.t-=dt;p.x+=p.vx*dt;p.h+=p.vh*dt;p.vh-=1480*dt}
  fx=fx.filter(p=>p.t>0);
  const t=1-Math.exp(-dt*7);
  cam.zoom=mix(cam.zoom,far?1:(pair?.24:0),t);cam.x=mix(cam.x,hero.x*(far?.73:.92),t);cam.z=mix(cam.z,hero.z*.78,t);
}
// Perspective projection of world space (X, height, Z). Billboards stay upright.
function proj(x,z,h=0){
  const a=mix(.315,.68,cam.zoom),d=z-cam.z;
  const s=1550/(mix(1570,2830,cam.zoom)-d*Math.cos(a)-h*Math.sin(a));
  return {x:720+(x-cam.x)*s,y:mix(650,544,cam.zoom)+(d*Math.sin(a)-h*Math.cos(a))*s,s};
}
function path(points,fill,stroke,width=1){
  c.beginPath();for(const [x,y] of points)c.lineTo(x,y);c.closePath();
  if(fill){c.fillStyle=fill;c.fill()}if(stroke){c.strokeStyle=stroke;c.lineWidth=width;c.stroke()}
}
function poly3(points,color,line){
  path(points.map(([x,h,z])=>{const p=proj(x,z,h);return [p.x,p.y]}),color,line);
}
function block(x,z,w,d,h,y=0){
  const l=x-w/2,r=x+w/2,f=z+d/2,b=z-d/2,t=y+h;
  poly3([[l,y,f],[r,y,f],[r,t,f],[l,t,f]],'#47555a','#303b43');
  const u=x>cam.x?l:r;
  poly3([[u,y,f],[u,y,b],[u,t,b],[u,t,f]],'#636e70','#384449');
  poly3([[l,t,b],[r,t,b],[r,t,f],[l,t,f]],'#c3bfb0','#626969');
}
function oval(x,y,rx,ry,fill,line,w=1){
  c.beginPath();c.ellipse(x,y,rx,ry,0,0,tau);
  if(fill){c.fillStyle=fill;c.fill()}if(line){c.lineWidth=w;c.strokeStyle=line;c.stroke()}
}
function glow(x,y,r,col){
  const g=c.createRadialGradient(x,y,0,x,y,r);g.addColorStop(0,col);g.addColorStop(1,'transparent');
  c.fillStyle=g;c.fillRect(x-r,y-r,2*r,2*r);
}
function shadow(p,size){
  c.save();c.translate(p.x,p.y);c.scale(p.s,p.s*.22);glow(0,0,size,'#0c1624bc');c.restore();
}
function arena(){
  const back=proj(0,-715);
  c.drawImage(img.clouds,-68-cam.x*.042,-45-cam.z*.044-55*cam.zoom,1580,889);
  // Project the stone texture in horizontal bands, with perspective foreshortening.
  const edge=Math.floor(back.y);
  let start=edge;
  for(let i=0;i<112;i++){
    const v=i/112,p=proj(-3000,-715+1925*v);
    const end=Math.ceil(proj(0,-715+1925*(i+1)/112).y);
    if(end>0&&end>start)c.drawImage(img.floor,0,v*768,1344,768/112+.4,p.x,start,6000*p.s,end-start+1);
    start=end;if(start>810)break;
  }
  const tint=c.createLinearGradient(0,edge,0,810);
  tint.addColorStop(0,'#fff4d294');tint.addColorStop(.33,'#e9d2b523');tint.addColorStop(1,'#1d303f44');
  c.fillStyle=tint;c.fillRect(0,edge,1440,810-edge);
  block(0,-717,6000,55,23);
  for(let i=-8;i<=8;i++){
    const x=360*i;
    if(Math.abs(x-cam.x)>2400)continue;
    if(i<8)block(x+180,-718,360,14,14,66);
    block(x,-712,36,40,91);block(x,-712,53,54,15,88);block(x,-712,40,40,10,103);
  }
  for(const x of [-1800,-900,900,1800]){
    const p=proj(x,-655),s=p.s;
    shadow(p,180);c.save();c.translate(p.x,p.y);c.scale((x<0?1:-1)*s,s);
    c.drawImage(img.lamp,-71,-307,163,312);
    glow(66,-163,86+4*Math.sin(clock*3),'#ffb84489');c.restore();
  }
  // Inlaid practice circle on the same plane as the telegraphs.
  for(const rad of [448,460,517]){
    const ring=[];
    for(let i=0;i<112;i++){
      const p=proj(rad*Math.cos(i*tau/112),rad*Math.sin(i*tau/112));
      ring.push([p.x,p.y]);
    }
    path(ring,null,rad===460?'#f1dfac99':'#51596270',rad===460?2:1.5);
  }
  for(let i=0;i<32;i++){
    const a=i*tau/32,b=i%4?.009:.023;
    const diamond=[[a,472],[a-b,490],[a,506],[a+b,490]].map(([t,r])=>{
      const p=proj(r*Math.cos(t),r*Math.sin(t));return [p.x,p.y]
    });
    path(diamond,i%4?'#61594766':'#e4cd9bcc');
  }
  for(let i=0;i<85;i++){
    const p=proj((i*3797%3640)-1820,(i*791%1510)-630);
    c.save();c.translate(p.x,p.y);c.rotate(Math.sin(i)*.48);c.scale(p.s,p.s);
    path([[-8,0],[1,-4],[10,1],[1,3]],i%3?'#873d2899':'#e0a44fce');c.restore();
  }
}
// The guard and pommel stop on either side of the painted knuckles.
function sword(x,y,a,heavy){
  c.save();c.translate(x,y);c.rotate(a*pi/180);
  const r=heavy?13:5,L=heavy?239:201,edge='#262c39';
  path([[7,-4],[30,-5],[30,5],[7,4]],'#293344',edge);
  path([[-7,-4],[-46,-4],[-46,4],[-7,4]],'#242833',edge);
  for(let i=-43;i< -14;i+=6)path([[i,-4],[i+4,4]],null,'#ac834b',1.8);
  path([[27,-r],[L-26,-r*.75],[L,0],[L-26,r*.75],[27,r]],heavy?'#253347':'#c3ebeb',edge,2.2);
  path([[29,0],[L-1,0],[L-26,r*.7],[29,r-1]],heavy?'#805044':'#598393');
  path([[31,-r+1],[L-26,-r*.75+1],[L,0]],null,heavy?'#ffc985':'#ffffff',2.1);
  path([[34,0],[L-23,0]],null,heavy?'#fb9456':'#eef9fa',1.6);
  for(let side of [-1,1]){
    path([[21,0],[16,side*12],[22,side*(r+13)],[27,side*(r+15)],[27,side*11],[37,0]],'#b69153','#473728',1.6);
  }
  for(let i of [-47,25])oval(i,0,5,5,heavy?'#a43824':'#296e72','#e6c787',2);
  c.translate(-50,0);c.rotate(-a*pi/180);
  const wind=8*Math.sin(clock*3)-7;
  c.beginPath();c.moveTo(0,0);c.quadraticCurveTo(wind,19,wind*.65,35);
  c.lineWidth=2.6;c.strokeStyle='#92251c';c.stroke();
  path([[wind*.65-3,32],[wind*.65+3,32],[wind+5,53],[wind-5,58]],'#b63722','#752420');
  c.restore();
}
function pose(){
  if(hero.dodge>0)return 7;
  if(hero.action>0){let t=1-hero.action/hero.period;return t<.11?4:t<.38?5:t<.61?6:t<.86?7:4}
  if(hero.moving)return [1,2,3,2][Math.floor(hero.stride)%4];
  return mode==='fight'?4:0;
}
function actor(x,z,suit,hand,dir,frame,opacity=1){
  const p=proj(x,z),s=p.s;
  let [sx,sy,w,h,cx,cy,gx,gy,a]=poses[frame];
  const bob=frame===2?-6:frame===0||frame===4?-Math.sin(clock*2)*1.8:0;
  c.save();c.translate(p.x,p.y+bob*s);c.scale(dir*s,s);c.globalAlpha=opacity;
  if(hero.immune>0&&!hero.dodge&&Math.sin(clock*37)>0)c.globalAlpha*=.52;
  const atlas=suit?img.crane:img.snow;
  c.drawImage(atlas,sx,sy,w,h,sx-cx,sy-cy,w,h);
  if(hero.action>0){
    const progress=1-hero.action/hero.period;
    if(frame===5)a+=74*clamp((progress-.2)/.18,0,1);
    if(frame===6)a+=mix(-22,18,(progress-.38)/.23);
    if(frame===7)a+=mix(-12,42,(progress-.61)/.25);
  }
  sword(gx-cx,gy-cy,a,hand);
  c.restore();
}
function arc(p,dir,heavy){
  const u=(1-hero.action/hero.period-.32)/.62;
  if(u<0||u>1)return;
  c.save();c.translate(p.x,p.y-172*p.s);c.scale(dir*p.s,p.s);
  const angle=-1.32+2.55*(1-(1-u)**2.3);
  const end=angle-(1.3+u)*Math.min(1,u*6);
  for(let i=0;i<3;i++){
    const r=(heavy?451:410)+i*13;
    const pts=[];
    for(let k=0;k<=36;k++){
      const a=mix(end,angle,k/36);
      pts.push([r*Math.cos(a),.68*r*Math.sin(a)]);
    }
    for(let k=36;k>=0;k--){
      const f=k/36,a=mix(end,angle,f),b=r-(i?4:55)*Math.sin(f*pi);
      pts.push([b*Math.cos(a),.68*b*Math.sin(a)]);
    }
    c.globalAlpha=(1-u)*.94;
    path(pts,i?'#fffadd':heavy?'#ffab54bb':'#abfffbaf',i?'#fff7db':'#ffffec',1.5);
  }c.restore();
}
function danger(e){
  const p=proj(e.x,e.z);
  shadow(p,e.boss?236:150);
  if(e.wind<=0)return;
  const steps=54;
  for(const f of [1,1-e.wind/e.delay]){
    const ring=[];
    for(let i=0;i<steps;i++){
      const a=i*tau/steps,q=proj(e.x+e.range*f*Math.cos(a),e.z+e.range*f*Math.sin(a));
      ring.push([q.x,q.y]);
    }
    path(ring,'#d428183d','#a32116',2.5);
  }
}
function enemy(e){
  const p=proj(e.x,e.z),s=p.s*(e.boss?411:218),x=p.x,y=p.y-(e.boss?0:23+8*Math.sin(4*clock+e.id));
  c.save();c.translate(x+(e.hit>0?6*Math.sin(95*clock):0),y);c.scale(e.x<hero.x?-1:1,1);
  if(e.hit>0)c.filter='brightness(1.85)';
  c.drawImage(e.boss?img.boss:img.wisp,-s/2,-s,s,s);c.restore();
  const w=.46*s;
  c.fillStyle='#1e1a1b';c.fillRect(x-w/2-2,y-s-14,w+4,8);
  c.fillStyle='#dc5741';c.fillRect(x-w/2,y-s-12,w*e.hp/e.max,4);
  if(x<8||x>1432){
    const d=x<8?-1:1,a=720+d*691,b=clamp(y-50,150,680);
    path([[a+13*d,b],[a-6*d,b+10],[a-6*d,b-10]],'#a72f24','#ffe398',1.7);
  }
}
function draw(){
  c.save();if(flash>0)c.translate(62*flash*Math.cos(clock*248),25*flash*Math.sin(clock*200));
  arena();
  const actors=pair?[hero.x-345,hero.x+345]:[hero.x];
  const figures=[];
  for(const e of enemies){danger(e);figures.push([e.z,()=>enemy(e)])}
  actors.forEach((x,i)=>{
    const z=hero.z,p=proj(x,z),dir=hero.dir,s=outfit^i,frame=pose();
    shadow(p,193);
    figures.push([z,()=>{
      if(hero.dodge>0)for(let n=3;n>0;n--)actor(x-hero.dx*52*n,z-hero.dz*52*n,s,weapon,dir,frame,.32/n);
      actor(x,z,s,weapon,dir,frame);
      if(hero.action)arc(p,dir,weapon);
    }]);
  });
  figures.sort((a,b)=>a[0]-b[0]).forEach(v=>v[1]());
  for(const f of fx){
    const p=proj(f.x,f.z,Math.max(0,f.h));
    c.globalAlpha=clamp(f.t*4,0,1);
    path([[p.x,p.y],[p.x-f.vx*.029,p.y+f.vh*.02]],null,f.tint,3.6*p.s);
  }c.globalAlpha=1;
  for(let i=0;i<25;i++){
    const y=(169*i+clock*(25+i%8*4))%870-40,x=((i*317+clock*42+32*Math.sin(i+clock))%1580)-70;
    c.save();c.translate(x,y);c.rotate(clock*1.72+i);c.scale(.6+.42*Math.sin(i+clock*2),1);
    path([[-11,0],[1,-4],[8,-1],[12,1],[1,3]],i%3?'#a43320cd':'#d58131c0');c.restore();
  }
  if(drag&&len(drag.u,drag.v)>12){
    oval(drag.x,drag.y,57,57,'#14293255','#ffeacb99',2);
    let [u,v]=motion();oval(drag.x+u*43,drag.y+v*43,19,19,'#fff5d7ae');
  }
  c.restore();
}
let last=0;
function loop(ms){
  let dt=Math.min(.09,(ms-last)/1000);last=ms;
  while(dt>0){update(Math.min(dt,1/90));dt-=1/90}
  draw();requestAnimationFrame(loop);
}
Promise.all(Object.entries(art).map(async ([k,data])=>{
  const image=new Image();image.src=data;await image.decode();img[k]=image;
})).then(()=>{$('#loading').hidden=true;sync();requestAnimationFrame(loop)})
.catch(()=>{$('#loading').textContent='画卷加载失败，请重新打开文件'});
