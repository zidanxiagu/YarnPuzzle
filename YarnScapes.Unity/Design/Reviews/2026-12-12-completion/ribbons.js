(() => {
  'use strict';
  const TAU = 2 * Math.PI;
  const first = 2.77, last = 4.42;
  const palettes = {
    coral: [[220,100,79],[149,65,59],[255,205,169]],
    honey: [[229,168,64],[155,103,43],[255,232,163]],
    leaf:  [[95,151,108],[54,97,75],[203,229,177]],
    blue:  [[103,159,178],[63,104,130],[207,236,232]],
    plum:  [[173,100,131],[111,65,95],[240,192,204]]
  };
  const sat = n => Math.min(1, Math.max(0,n));
  const lerp = (a,b,t) => a + (b-a)*t;
  const smooth = (a,b,x) => {
    const u = sat((x-a)/(b-a));
    return u*u*(3-2*u);
  };
  const rgb = (a,b,x) => 'rgb('+a.map((n,i)=>Math.round(lerp(n,b[i],x))).join(',')+')';

  // Composition in depth order. Mirrored launchers share a beat but each strip has its own
  // initial direction, apogee, curl count, free length, twist and landing path.
  const pieces = [
    // side, delay, life, apex seconds, launch y, rise, reach, outward drift, length, width, curl radius, turns, slant, tumble, phase, dye
    [-1,.105,1.24,.59,485,246,155,96,55,5.4, 7.4,1.53,-1.25, 1.38, .6,'honey'],
    [ 1,.063,1.30,.57,514,224,113,64,64,4.3, 7.0, .81,-.78, -1.43,2.5,'blue'],
    [-1,.176,1.23,.64,530,214, 58,21,46,4.5, 5.1, .66,-1.24,-1.33,1.5,'leaf'],
    [ 1,.160,1.25,.58,500,289,171,111,52,5.3, 6.3,1.37,-1.04, 1.42, .2,'honey'],
    [-1,.064,1.30,.54,512,313, 71,42,75,6.2,10.5,1.43,-.95, -1.18,4.7,'leaf'],
    [ 1,.013,1.38,.58,526,273, 73,43,83,7.5,11.6,1.72,-.69, -1.02,4.2,'coral'],
    [-1,.128,1.27,.62,520,225,141,85,55,5.6, 6.0, .67,-.76,  1.35,1.9,'plum'],
    [ 1,.114,1.28,.67,526,213, 43,28,60,5.7, 7.8, .88,-1.23, 1.56,2.3,'honey'],
    [-1,0,   1.53,.62,527,270, 92,61,104,10.7,13.3,1.72,-.96,  .94,3.1,'coral'],
    [ 1,.037,1.54,.61,515,298,106,73,103,10.1,13.0,1.62,-.98, 1.06, .5,'leaf'],
    [-1,.090,1.47,.72,545,195, 51,30,72,7.1, 9.6, .81,-.65, -1.40, .3,'honey'],
    [ 1,.177,1.40,.66,543,194, 91,54,69,6.3, 8.6,1.28,-.87, -1.35,1.2,'plum']
  ];

  function strip(ctx, settings, elapsed) {
    const [side,delay,life,apex,y0,rise,reach,outward,len,width,radius,turns,slant,spin,phase,dye] = settings;
    const age = elapsed-delay;
    if(age <= 0 || age >= life) return;
    const up = sat(age/apex), fall = sat((age-apex)/(life-apex));
    const launch = 1-(1-up)**2.45;
    const breeze = Math.sin(4.4*fall+phase) - Math.sin(phase);
    const fromLeft = side === -1;
    const inward = fromLeft ? 1 : -1;
    const x = (fromLeft?-18:408) + inward*(reach*launch-outward*smooth(0,1,fall))
      + 8*breeze*fall;
    const y = y0 - rise*(1-(1-up)**2) + (rise+58)*fall**1.72;
    const opened = smooth(0,.25,age);
    const long = len * lerp(.46,1,opened) * (1+.10*fall);
    const roll = radius * lerp(.36,1,opened) * (1-.18*fall);
    const angle = slant + spin*(age*.95) + .18*Math.sin(age*5+phase)*opened;
    const ax = inward*Math.cos(angle), ay = Math.sin(angle);
    const nx = -ay, ny = ax;
    const alpha = smooth(0,.062,age) * (1-smooth(life-.24,life,age));
    const [base,dark,light] = palettes[dye];
    const segments = Math.ceil(long/2);
    const centerline = [];
    for(let j=0;j<=segments;j++){
      const u=j/segments;
      const helix=TAU*turns*u+phase+age*(4.1+.52*turns);
      const z=Math.cos(helix)*roll;
      // An oblique view into the helix reveals both the forward and returning bend.
      const along=long*(u-.5)*.88+z*.73;
      const bow=long*.105*Math.sin(Math.PI*u)*(fall+.18);
      const across=Math.sin(helix)*roll+bow;
      const face=Math.cos(helix-.37+.42*Math.sin(u*Math.PI));
      centerline.push({ x:x+ax*along+nx*across,
        y:y+ay*along+ny*across+z*.12+(u*u-u)*11*fall,
        z,face });
    }
    const sections = centerline.map((p,j)=>{
      const a=centerline[Math.max(0,j-1)],b=centerline[Math.min(segments,j+1)];
      const d=Math.hypot(b.x-a.x,b.y-a.y)||1;
      const tx=(b.x-a.x)/d,ty=(b.y-a.y)/d;
      // A turned edge becomes a narrow foil. The two sides meet at the same cross-section.
      const half=width*(.13+.87*Math.abs(p.face))*.5;
      return {...p,tx,ty,lx:p.x-ty*half,ly:p.y+tx*half,rx:p.x+ty*half,ry:p.y-tx*half};
    });
    const order=Array.from({length:segments},(_,j)=>j).sort((a,b)=>
      sections[a].z+sections[a+1].z-sections[b].z-sections[b+1].z);
    ctx.save();
    ctx.globalAlpha *= alpha;
    for(const j of order){
      const p=sections[j], q=sections[j+1];
      const f=(p.face+q.face)*.5, facing=Math.abs(f);
      const ridge=Math.exp(-((f-.72)**2)/.075);
      const shadow=f>=0?.20*(1-facing):.28+.30*(1-facing);
      const grad=ctx.createLinearGradient(p.lx,p.ly,p.rx,p.ry);
      grad.addColorStop(0,rgb(base,dark,shadow+.20));
      grad.addColorStop(.28,rgb(base,dark,shadow*.60));
      grad.addColorStop(.69,rgb(base,light,f>0?.12+.60*ridge:.05+.15*facing));
      grad.addColorStop(1,rgb(base,dark,shadow+.08));
      ctx.fillStyle=grad;
      const overlap=j+1===segments?0:.42;
      ctx.beginPath();ctx.moveTo(p.lx,p.ly);ctx.lineTo(p.rx,p.ry);
      ctx.lineTo(q.rx+q.tx*overlap,q.ry+q.ty*overlap);
      ctx.lineTo(q.lx+q.tx*overlap,q.ly+q.ty*overlap);ctx.closePath();ctx.fill();
    }
    ctx.restore();
  }

  window.drawCelebrationRibbons = function drawCelebrationRibbons(g,t) {
    if(!Number.isFinite(t) || t<=first || t>=last) return;
    for(const part of pieces) strip(g.ctx,part,t-first);
  };
})();
