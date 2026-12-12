'use strict';
window.variants = {};
const clamp = v => Math.max(0, Math.min(1,v));
const ease = (a,b,t) => {const v=clamp((t-a)/(b-a));return v*v*(3-2*v);};
const paper='#f5f5f0', ink='#232925', muted='#536258', green='#26704d';
function panel(c,x,y,w,h,r,fill,stroke){
  c.beginPath();c.roundRect(x,y,w,h,r);
  if(fill){c.fillStyle=fill;c.fill();} if(stroke){c.lineWidth=1;c.strokeStyle=stroke;c.stroke();}
}
function words(c,value,x,y,font,color=ink,align='left'){
  c.font=font;c.fillStyle=color;c.textAlign=align;c.textBaseline='middle';c.fillText(value,x,y);
}
function stroke(c,points,color,width){
  if(points.length<2)return;
  c.beginPath();c.moveTo(...points[0]);for(const p of points.slice(1))c.lineTo(...p);
  c.strokeStyle=color;c.lineWidth=width;c.lineJoin='round';c.lineCap='round';c.stroke();
}
function spool(c,x,y,col){
  const shade=c.createLinearGradient(x-10,y,x+10,y);shade.addColorStop(0,'#64442e');shade.addColorStop(.15,col);shade.addColorStop(.46,col);shade.addColorStop(1,'#694831');
  panel(c,x-9,y-16,18,32,4,shade);
  for(let j=-14;j<=14;j+=2.1){stroke(c,[[x-8,y+j+1.5],[x+8,y+j-1]],'rgba(255,218,158,.47)',.75);}
  for(const yy of [y+16,y-16]){c.fillStyle=yy<y?'#efd6a6':'#be8048';c.beginPath();c.ellipse(x,yy,12,3.6,0,0,2*Math.PI);c.fill();}
}
function colorParts(color){
  if(/^#[\da-f]{3}$/i.test(color))color='#'+[...color.slice(1)].map(v=>v+v).join('');
  if(/^#[\da-f]{6}$/i.test(color))return [1,3,5].map(n=>parseInt(color.slice(n,n+2),16));
  return [179,120,62];
}
function mixRGB(rgb,shade,mix){return 'rgb('+rgb.map(n=>Math.round(n*(1-mix)+shade*mix)).join(',')+')';}
function cord(c,points,color,width){
  if(points.length<2 || width<=0)return;
  c.save();const rgb=colorParts(color);stroke(c,points,mixRGB(rgb,25,.27),width);
  stroke(c,points,color,width*.78);
  let traveled=0,step=Math.max(2.6,width*1.1),next=step*.5;
  c.beginPath();
  for(let i=1;i<points.length;i++){
    const [x,y]=points[i-1],[xx,yy]=points[i];const d=Math.hypot(xx-x,yy-y);
    if(!d)continue;const dx=(xx-x)/d,dy=(yy-y)/d;
    for(;next<traveled+d;next+=step){const offset=next-traveled;const px=x+dx*offset,py=y+dy*offset;
      c.moveTo(px-dx*.14*width+dy*.29*width,py-dy*.14*width-dx*.29*width);
      c.lineTo(px+dx*.20*width-dy*.23*width,py+dy*.20*width+dx*.23*width);}
    traveled+=d;
  }
  c.strokeStyle=mixRGB(rgb,255,.34);c.lineWidth=Math.max(.5,width*.16);c.lineCap='round';c.stroke();c.restore();
}
function createStage(canvas,image){
  const c=canvas.getContext('2d');
  const g={ctx:c,image,artBox:{x:195,y:389,w:244,h:242},finishArtBox:{x:195,y:389,w:244,h:242}};
  g.stage=(t,uiOpacity=1)=>{
    c.save();c.fillStyle=paper;c.fillRect(0,0,390,844);c.globalAlpha*=clamp(uiOpacity);
    stroke(c,[[30,36],[24,42],[30,48]],muted,1.6);words(c,'Library',43,42,'14px Rubik',muted);
    c.save();c.translate(351,42);c.lineWidth=1.6;c.strokeStyle=muted;const gear=new Path2D();for(let i=0;i<32;i++){const angle=i*Math.PI/16;const r=(i%4===1||i%4===2)?11:9;const x=Math.cos(angle)*r,y=Math.sin(angle)*r;if(i)gear.lineTo(x,y);else gear.moveTo(x,y);}gear.closePath();c.stroke(gear);c.beginPath();c.arc(0,0,3.6,0,2*Math.PI);c.stroke();c.restore();
    words(c,'Ginger Kitten',20,101,'41px Baskerville, Georgia, serif');
    words(c,(t<.26?'534':'535')+' / 535 stitches',20,148,'14px Rubik',muted);
    panel(c,20,165,350,4,2,'#d5e4d8');panel(c,20,165,t<.26?347:350,4,2,green);
    panel(c,16,189,358,515,8,'#fff','#dbddd6');panel(c,23,196,344,501,5,'#f6f6f2');
    c.fillStyle='#fff';c.fillRect(0,722,390,122);stroke(c,[[0,722],[390,722]],'#dbddd6',1);
    words(c,'Yarn colors',18,745,'500 20px Rubik');
    const colors=['#df712e','#efad57','#633c30'];colors.forEach((col,i)=>{
      const x=65+130*i;if(i===1){c.strokeStyle=green;c.lineWidth=2;c.beginPath();c.arc(x,788,24,0,2*Math.PI);c.stroke();}spool(c,x,788,col);words(c,''+(i+1),x,826,'500 16px Rubik',ink,'center');
    });c.restore();
  };
  g.art=(x,y,w,h,opts={})=>{
    const s=Math.min(w/image.naturalWidth,h/image.naturalHeight);const aw=s*image.naturalWidth,ah=s*image.naturalHeight;
    c.save();c.translate(x,y);c.rotate(opts.rotation||0);c.scale(opts.scaleX??1,opts.scaleY??1);c.globalAlpha*=opts.opacity??1;
    if(opts.shadow){c.shadowColor='rgba(77,54,35,.24)';c.shadowBlur=6;c.shadowOffsetY=3;}
    c.drawImage(image,-aw/2,-ah/2,aw,ah);c.restore();
  };
  g.yarn=(points,color,width)=>cord(c,points,color,width);
  g.finish=(frame,saved=frame,actions=frame)=>{
    if(!frame&&!saved&&!actions)return;
    c.save();const alpha=c.globalAlpha;c.globalAlpha=alpha*clamp(frame);
    words(c,'Ginger Kitten',195,122,'40px Baskerville, Georgia, serif',ink,'center');
    // A transparent card surround lets every design bring its own artwork to rest.
    panel(c,18,175,354,419,9,null,'#d7d9ce');
    c.globalAlpha=alpha*clamp(saved);
    words(c,'Saved to collection',208,562,'500 17px Rubik',green,'center');
    stroke(c,[[113,561],[117,565],[124,557]],green,2.1);
    c.globalAlpha=alpha*clamp(actions);
    const grad=c.createLinearGradient(0,693,0,746);grad.addColorStop(0,'#367c56');grad.addColorStop(1,'#226144');
    panel(c,22,693,346,51,8,grad,'#295f44');stroke(c,[[29,695],[360,695]],'#72a088',1);
    words(c,'Next artwork',195,720,'500 16px Rubik','#fff','center');
    panel(c,22,758,346,46,7,null,'#76a087');words(c,'View collection',195,782,'500 16px Rubik',green,'center');c.restore();
  };
  return g;
}
