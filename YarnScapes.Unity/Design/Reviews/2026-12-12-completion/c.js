'use strict';
(()=>{
  const duration=3.55;
  const e=(a,b,t)=>ease(a,b,t);
  const palette={linen:'#f2e7ca',cover:'#32604e',edge:'#c7af81',thread:'#b96939'};
  let textile;
  function fabric(c){
    if(!textile){const tile=document.createElement('canvas');tile.width=tile.height=48;const b=tile.getContext('2d');
      for(let i=0;i<48;i+=3){b.fillStyle='rgba(255,251,217,.11)';b.fillRect(i,0,.7,48);b.fillStyle='rgba(40,48,31,.075)';b.fillRect(0,i,48,.8);}
      for(let i=0;i<60;i++){b.fillStyle=i%2?'rgba(253,245,211,.19)':'rgba(58,48,37,.13)';b.fillRect((i*13)%47,(i*17)%47,1.9,.6);}textile=tile;}
    return c.createPattern(textile,'repeat');
  }
  function shadowCard(c,x,y,w,h,r,fill,blur,dy){c.save();c.shadowColor='rgba(54,48,28,.23)';c.shadowBlur=blur;c.shadowOffsetY=dy;panel(c,x,y,w,h,r,fill);c.restore();}
  function album(c,t){
    // Cover, pages and gutter are individually drawn so the turning edge throws its own shadow.
    c.fillStyle='#ab6d48';c.beginPath();c.moveTo(303,544);c.lineTo(320,544);c.lineTo(320,579);c.lineTo(311,573);c.lineTo(303,579);c.closePath();c.fill();
    shadowCard(c,34,219,321,348,13,palette.cover,14,8);panel(c,34,219,321,348,13,fabric(c));
    for(let i=0;i<3;i++)panel(c,44+i*1.5,228-i*1.5,301,328-i,8,['#aa9471','#d9c69f','#fff2d6'][i]);
    panel(c,48,223,299,326,6,palette.linen);panel(c,48,223,299,326,6,fabric(c));
    let gutter=c.createLinearGradient(48,0,66,0);gutter.addColorStop(0,'#9d8a69');gutter.addColorStop(.35,'#d5c8aa');gutter.addColorStop(1,'rgba(244,230,199,0)');c.fillStyle=gutter;c.fillRect(48,224,25,323);
    c.save();c.setLineDash([3,4]);c.lineWidth=.9;c.strokeStyle='#a49477';c.strokeRect(67,242,263,280);c.restore();
    for(const y of [261,502]){c.fillStyle='#6e7055';c.beginPath();c.ellipse(53,y,3,2,0,0,Math.PI*2);c.fill();stroke(c,[[39,y-2],[46,y+1],[52,y]],'#bdac7b',1.6);}
    const turn=e(.44,1.18,t);if(turn<.999){const edge=344-295*turn;const curl=42*Math.sin(Math.PI*turn);
      c.save();c.beginPath();c.moveTo(46,224);c.lineTo(edge,222);c.bezierCurveTo(edge-curl,287,edge+curl,433,edge-curl*.34,549);c.lineTo(46,549);c.closePath();c.clip();
      c.fillStyle='#e2cfa5';c.fillRect(40,218,309,337);c.fillStyle=fabric(c);c.fillRect(40,218,309,337);
      const roll=c.createLinearGradient(edge-curl-22,0,edge+10,0);roll.addColorStop(0,'rgba(91,70,43,0)');roll.addColorStop(.47,'rgba(91,70,43,.17)');roll.addColorStop(.84,'rgba(255,253,228,.80)');roll.addColorStop(1,'rgba(151,133,87,.32)');c.fillStyle=roll;c.fillRect(edge-curl-22,220,curl+42,330);c.restore();
    }
  }
  function threadLabel(g,t,alpha){const c=g.ctx,s=e(1.86,2.25,t);if(!s)return;c.save();c.globalAlpha*=s*alpha;c.translate(196,505+(1-s)*14);c.rotate((1-s)*-.09);
    shadowCard(c,-73,-13,146,26,3,'#fcf4dc',2,1.8);panel(c,-73,-13,146,26,3,fabric(c));
    c.save();c.setLineDash([2.7,2.4]);c.strokeStyle='#98856a';c.lineWidth=1;c.strokeRect(-67,-9,134,18);c.restore();
    words(c,'Ginger Kitten',-4,0,'500 13px Rubik','#443b2f','center');
    const seal=e(2.13,2.40,t);if(seal){c.save();c.beginPath();c.rect(43,-9,17*seal,18);c.clip();g.yarn([[45,-.2],[49,4],[58,-6]],'#467552',2.7);c.restore();}c.restore();}
  function corner(g,x,y,dir,t,start){const p=e(start,start+.18,t);if(!p)return;const c=g.ctx;c.save();c.translate(x,y);c.scale(dir,1);
    for(let k=0;k<2;k++){const a=[k*4,-7],b=[k*4+9*p,-7+10*p];g.yarn([a,b],'#c58b50',2.9);}c.restore();}
  window.variants.c={duration,peak:2.42,draw(g,t){const c=g.ctx,opening=e(.36,.92,t),leave=e(2.63,3.12,t),finish=e(2.67,3.18,t);
    g.stage(t,1-e(.28,.62,t));
    c.save();c.globalAlpha*=opening*(1-leave);c.translate(0,64*(1-e(.36,1.02,t)));album(c,t);c.restore();
    const lift=e(.38,.87,t)-e(1.17,1.59,t),mount=e(.80,1.58,t)*(1-leave);
    const impact=t<1.51?0:Math.sin((t-1.51)*23)*Math.exp(-(t-1.51)*10);
    const size=244-32*mount+11*lift;const y=389-36*lift-12*mount+2*impact;
    g.art(195+7*lift,y,size,size,{rotation:-.055*lift,shadow:opening*(1-leave)>.1,scaleY:1-.024*impact});
    if(t<.43){c.save();c.globalAlpha*=1-e(.26,.43,t);const p=e(.02,.26,t);const pts=[];for(let i=0;i<25;i++){const u=i/24;pts.push([253+(1-p)*31*u,404+(1-p)*(18*u-26*Math.sin(Math.PI*u))]);}g.yarn(pts,'#e99c46',3.5);c.restore();}
    c.save();c.globalAlpha*=1-leave;corner(g,85,331,1,t,1.66);corner(g,306,331,-1,t,1.84);threadLabel(g,t,1);c.restore();g.finish(finish);
  }};
})();
