/* The very last V. All poses are a function of the playhead, including the yarn twist. */
(() => {
  'use strict';
  const clamp = x => Math.max(0, Math.min(1, x));
  const ease = (t, a, b) => { const u = clamp((t-a)/(b-a)); return u*u*(3-2*u); };
  const lerp = (a, b, p) => a+(b-a)*p;
  const mix = (a, b, p) => [lerp(a[0],b[0],p), lerp(a[1],b[1],p)];
  const focus = [.64,.414];
  const patches = new WeakMap();
  const left = [-6.2,-4.1], heel = [0,4.8], right = [6.1,-4.25];
  const direction = -.59;
  const shade = 'rgba(84,43,12,';
  const strandMaps = new WeakMap();

  function path(ctx, points) {
    ctx.beginPath();
    points.forEach(([x,y],i) => i ? ctx.lineTo(x,y) : ctx.moveTo(x,y));
  }

  function bezier(a,b,c,d,n=18) {
    return Array.from({length:n+1},(_,i)=>{
      const t=i/n, s=1-t;
      return [s*s*s*a[0]+3*s*s*t*b[0]+3*s*t*t*c[0]+t*t*t*d[0],
              s*s*s*a[1]+3*s*s*t*b[1]+3*s*t*t*c[1]+t*t*t*d[1]];
    });
  }

  // A continuous cylinder of spun fibres. Fine detail is sampled from a real knitted leg;
  // the two broad plies and feathered silhouette are shaded around its cross section.
  function strandMap(img) {
    if(strandMaps.has(img)) return strandMaps.get(img);
    const sw=384,sh=72,tile=document.createElement('canvas');
    tile.width=sw;tile.height=sh;
    const c=tile.getContext('2d',{willReadFrequently:true});
    c.drawImage(img,img.width*.535,img.height*.405,img.width*.12,img.height*.073,0,0,sw,sh);
    let source=null;
    try {source=c.getImageData(0,0,sw,sh).data;} catch(_) { /* Local-file preview can omit the source grain. */ }
    c.clearRect(0,0,sw,sh);
    const output=c.createImageData(sw,sh);
    const real=(x,y)=>source?source[(Math.min(sh-1,Math.max(0,y))*sw+((x%sw+sw)%sw))*4+1]:0;
    const noise=(x,y)=>{const v=Math.sin(x*71.73+y*193.51)*13753.179;return v-Math.floor(v);};
    for(let y=0;y<sh;y++)for(let x=0;x<sw;x++){
      const a=x/sw*8*Math.PI, n=(y+.5-sh/2)/(sh*.412);
      const ridge=Math.cos(a+n*3.1+.21*Math.sin(a*.5));
      const r=Math.abs(n)/(1+.041*Math.cos(a*2)+.016*Math.cos(a*4));
      const alpha=clamp((1.04-r)*10+(noise(x,y)-.5)*.48);
      const dome=Math.sqrt(Math.max(0,1-r*r));
      const grain=source?(real(x,y)-.25*(real(x-6,y)+real(x+6,y)+real(x,y-4)+real(x,y+4)))*.83:0;
      const hair=Math.sin(y*2.85+Math.sin(x*.034+y*.11)*1.7+x*.026)*3.2;
      const light=-27+42*dome-18*n+11*ridge+grain+hair+(noise(x+41,y)-.5)*8;
      const j=(y*sw+x)*4;
      output.data[j]=242+light*.68;output.data[j+1]=153+light;output.data[j+2]=59+light*.86;
      output.data[j+3]=alpha*255;
    }
    c.putImageData(output,0,0);
    // Fine strands catch light along the twist; most are smaller than one device pixel.
    for(let i=0;i<560;i++){
      const x=noise(i,3)*sw, y=noise(i,8)*sh, n=(y-sh/2)/(sh*.41);
      if(Math.abs(n)>1.035)continue;
      const len=1.6+10*noise(i,19), drift=(noise(i,11)-.64)*3;
      c.beginPath();c.moveTo(x,y);c.quadraticCurveTo(x+len*.45,y+drift+1.2,x+len,y+drift);
      c.lineWidth=.32+.62*noise(i,31);c.strokeStyle=i%4?'rgba(255,220,163,.34)':'rgba(114,58,20,.26)';c.stroke();
    }
    strandMaps.set(img,tile);return tile;
  }

  function yarn(ctx, points, width, phase, textile) {
    ctx.save();ctx.lineCap='round';ctx.lineJoin='round';
    ctx.translate(.12,.26);path(ctx,points);ctx.strokeStyle='rgba(115,62,20,.20)';
    ctx.lineWidth=width*1.03;ctx.stroke();ctx.translate(-.12,-.26);
    const period=width*7.0, sw=textile.width, sh=textile.height;
    const total=points.slice(1).reduce((sum,p,i)=>sum+Math.hypot(p[0]-points[i][0],p[1]-points[i][1]),0);
    let travel=0;
    for(let i=1;i<points.length;i++){
      const p=points[i-1],q=points[i], dx=q[0]-p[0],dy=q[1]-p[1],d=Math.hypot(dx,dy);
      if(d<.001)continue;
      ctx.save();ctx.translate(p[0],p[1]);ctx.rotate(Math.atan2(dy,dx));
      let along=0;
      while(along<d-.0001){
        const u=((travel/period+phase*.0143)%1+1)%1;
        const piece=Math.min(d-along,.55,Math.max(.001,(1-u)*period));
        const mid=travel+piece*.5;
        const taper=.30+.70*ease(Math.min(mid,total-mid),0,width*.85);
        const body=width*taper;
        const sourceWidth=Math.min(sw-u*sw+.00001,Math.max(.001,piece/period*sw));
        ctx.drawImage(textile,u*sw,0,sourceWidth,sh,along-.045,-body*.58,piece+.09,body*1.16);
        along+=piece;travel+=piece;
      }
      ctx.restore();
    }
    ctx.restore();
  }

  // A feathered extract of the actual weave lets a few adjacent rows follow the pull.
  function patchFor(img) {
    if (!img || !img.width || !img.height) return null;
    if (patches.has(img)) return patches.get(img);
    const size=384, radius=img.width*.17;
    const surface=document.createElement('canvas'); surface.width=surface.height=size;
    const c=surface.getContext('2d');
    c.drawImage(img,img.width*focus[0]-radius,img.height*focus[1]-radius,radius*2,radius*2,0,0,size,size);
    c.globalCompositeOperation='destination-in';
    const v=c.createRadialGradient(size/2,size/2,0,size/2,size/2,size/2);
    v.addColorStop(0,'white');v.addColorStop(.44,'white');v.addColorStop(1,'transparent');
    c.fillStyle=v; c.fillRect(0,0,size,size);
    patches.set(img,surface); return surface;
  }

  function softHole(ctx,x,y,opacity) {
    ctx.save(); ctx.translate(x,y);ctx.scale(1.52,1);
    const grad=ctx.createRadialGradient(0,0,.23,0,0,2.85);
    grad.addColorStop(0,shade+(.80*opacity)+')');grad.addColorStop(.40,shade+(.56*opacity)+')');
    grad.addColorStop(1,shade+'0)');ctx.fillStyle=grad;
    ctx.fillRect(-3,-3,6,6);ctx.restore();
  }

  function needle(ctx,travel) {
    if(travel<=0) return;
    const length=29.5;
    ctx.save();ctx.translate(right[0],right[1]);ctx.rotate(direction);
    // Only the portion of the needle which has passed through the knit is above the surface.
    ctx.beginPath();ctx.rect(0,-10,115,20);ctx.clip();ctx.translate(travel-length,0);
    function shape(){
      ctx.beginPath();ctx.moveTo(0,0);
      ctx.bezierCurveTo(0,-1.3,1.2,-1.66,3.1,-1.55);
      ctx.bezierCurveTo(7,-1.33,9,-.76,18,-.72);
      ctx.bezierCurveTo(23,-.65,28,-.28,length,0);
      ctx.bezierCurveTo(28,.38,23,.7,18,.74);ctx.bezierCurveTo(9,.85,7,1.4,3.1,1.56);
      ctx.bezierCurveTo(1.1,1.65,0,1.1,0,0);ctx.closePath();
      ctx.moveTo(5.2,0);ctx.ellipse(3.2,0,2.0,.61,0,0,Math.PI*2);
    }
    ctx.save();ctx.translate(0,.95);shape();ctx.fillStyle='rgba(70,38,20,.36)';ctx.fill('evenodd');ctx.restore();
    const metal=ctx.createLinearGradient(0,-1.6,0,1.6);
    [[0,'#776e60'],[.22,'#fbf7e9'],[.42,'#fffdf3'],[.60,'#b7b8aa'],[.83,'#666b64'],[1,'#aaa79b']].forEach(([p,c])=>metal.addColorStop(p,c));
    shape();ctx.fillStyle=metal;ctx.fill('evenodd');ctx.strokeStyle='rgba(71,69,55,.85)';ctx.lineWidth=.20;ctx.stroke();
    ctx.beginPath();ctx.moveTo(7,-.53);ctx.quadraticCurveTo(16,-.50,26,-.17);
    ctx.strokeStyle='rgba(255,255,249,.9)';ctx.lineWidth=.23;ctx.stroke();
    ctx.restore();
  }

  function stitch(ctx,t,opacity,textile) {
    const lock=ease(t,1.035,1.37), open=ease(t,.14,.79)*(1-lock);
    const travel=53*ease(t,.30,1.40)+32*ease(t,1.18,1.53), threadPull=ease(t,1.24,1.56);
    const leftLeg=bezier(left,[-5,-1.0],[-2.2,3.3],heel);
    const rightLeg=bezier(heel,[1.6,3.6],[5.0,-1.8],right);
    ctx.save();ctx.globalAlpha*=opacity;
    // Recess only this stitch. Texture on either side stays at original resolution.
    ctx.save();ctx.lineCap='round';ctx.lineJoin='round';
    path(ctx,leftLeg.concat(rightLeg.slice(1)));
    ctx.strokeStyle='rgba(92,41,14,.21)';ctx.lineWidth=3.95;ctx.stroke();
    ctx.strokeStyle='rgba(84,40,14,.19)';ctx.lineWidth=2.1;ctx.stroke();ctx.restore();
    softHole(ctx,right[0],right[1],1-lock*.58);
    yarn(ctx,leftLeg,3.55,0,textile);
    // The open bight has the same endpoints as the final right-hand leg.
    const far=mix([2.7,.75],[-6.1,-19.6],open);
    const loop=bezier(heel,mix([.8,3.7],[-14,1.7],open),mix([2.1,2.0],[-17.6,-18.5],open),far)
      .concat(bezier(far,mix([3.6,-.4],[3.3,-23],open),mix([5.4,-2.9],[15.8,-12.2],open),right).slice(1));
    yarn(ctx,loop,3.00+.65*lock,5.7*lock,textile);
    if(travel>26){
      const eye=travel-26.35;
      const xe=right[0]+Math.cos(direction)*eye,ye=right[1]+Math.sin(direction)*eye;
      const tension=ease(t,.75,1.3), slack=3.5*(1-tension);
      ctx.save();ctx.globalAlpha*=1-threadPull;
      yarn(ctx,bezier(right,[right[0]+eye*.23,right[1]+slack],[xe-eye*.22,ye+slack], [xe,ye]),1.48,travel*.28,textile);
      ctx.restore();
    }
    ctx.save();ctx.globalAlpha*=1-ease(t,1.44,1.67);needle(ctx,travel);ctx.restore();
    ctx.restore();
  }

  function draw(g,t) {
    const c=g.ctx, box=g.artBox, img=g.image;
    const close=ease(t,.045,.64)*(1-ease(t,1.60,2.34));
    const finish=ease(t,3.55,3.95), saved=ease(t,3.55,3.77), actions=ease(t,3.73,4.00);
    const leaving=ease(t,1.69,2.08);
    g.stage(t,(1-.55*close)*(1-finish));
    if(!img || !img.width){g.finish(finish,saved,actions);return;}
    const fit=Math.min(box.w/img.width,box.h/img.height);
    const w=fit*img.width, h=fit*img.height;
    const z=1+2.62*close;
    const sx=lerp(box.x+(focus[0]-.5)*w,194.5,close);
    const sy=lerp(box.y+(focus[1]-.5)*h,385,close);
    const cx=sx-(focus[0]-.5)*w*z, cy=sy-(focus[1]-.5)*h*z;
    c.save();
    // The camera crops against the shared board's real inner mat.
    c.beginPath();c.roundRect(23,196,344,501,5);c.clip();
    const waveStart=2.46, waveEnd=3.55;
    const waveProgress=(t-waveStart)/(waveEnd-waveStart);
    const moving=waveProgress>0 && waveProgress<1 && window.ClothWave?.draw(c,img,{
      x:cx-w/2,y:cy-h/2,width:w,height:h
    },waveProgress);
    if(!moving)g.art(cx,cy,w*z,h*z,{shadow:false});
    c.translate(sx,sy);c.scale(z,z);
    const p=patchFor(img), elapsed=Math.max(0,t-1.345);
    const pull=ease(t,.93,1.36)*(1-ease(t,1.40,1.76));
    const bounce=t>1.345?Math.exp(-elapsed*8.8)*Math.sin(elapsed*27):0;
    if(p && (pull>.0005 || Math.abs(bounce)>.0005)){
      const patchWidth=w*.34;
      c.save();c.translate(1.25*pull+.40*bounce,-.76*pull);
      c.scale(1-.055*pull+.031*bounce,1+.033*pull-.026*bounce);
      c.drawImage(p,-patchWidth/2,-patchWidth/2,patchWidth,patchWidth);c.restore();
    }
    if(leaving<1) stitch(c,t,1-leaving,strandMap(img));
    c.restore();
    g.finish(finish,saved,actions);
    if(window.drawCelebrationRibbons)window.drawCelebrationRibbons(g,t);
  }

  window.variants=window.variants||{};
  window.variants.a={duration:4.60,peak:3.01,draw};
})();
