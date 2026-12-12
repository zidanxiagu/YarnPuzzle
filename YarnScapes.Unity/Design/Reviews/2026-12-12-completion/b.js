(() => {
  "use strict";
  const TAU = Math.PI * 2;
  const clamp = n => Math.max(0, Math.min(1, n));
  const mix = (a, b, k) => a + (b - a) * k;
  const step = (a, b, t) => clamp((t - a) / (b - a));
  const smooth = (a, b, t) => {
    const x = step(a, b, t);
    return x * x * (3 - 2 * x);
  };
  const out = x => 1 - (1 - x) ** 3;
  const point = (x, y) => [x, y];
  const cubic = (a, b, c, d, t) => {
    const s = 1 - t;
    return [
      s*s*s*a[0] + 3*s*s*t*b[0] + 3*s*t*t*c[0] + t*t*t*d[0],
      s*s*s*a[1] + 3*s*s*t*b[1] + 3*s*t*t*c[1] + t*t*t*d[1]
    ];
  };
  const sample = (fn, lo = 0, hi = 1, count = 22) =>
    Array.from({length: count + 1}, (_, i) => fn(mix(lo, hi, i / count)));
  function withAlpha(ctx, alpha, draw) {
    if (alpha <= .002) return;
    ctx.save();
    ctx.globalAlpha *= clamp(alpha);
    draw();
    ctx.restore();
  }

  // The three bobbins feed the actual loops. Nothing is spawned at random on a frame.
  const flowers = [
    {src:[65,788], at:[65,357], bob:[47,409], side:-1, delay:0, start:-2.89,
      lengths:[39,49,45,34,47,42], ink:["#D9635B","#E88879","#C95659","#EE9A7E","#D75C65","#C65E64"],
      thread:"#D97568", deep:"#9E4140", glint:"#FFD3B0"},
    {src:[195,788], at:[322,316], bob:[344,368], side:1, delay:.105, start:-2.82,
      lengths:[32,43,50,39,46,32], ink:["#DB943E","#E8A74E","#CF8236","#EEB962","#D58A3E","#E8AA55"],
      thread:"#DEA148", deep:"#976126", glint:"#FFE3A0"},
    {src:[325,788], at:[254,527], bob:[310,554], side:1, delay:.205, start:-2.56,
      lengths:[36,33,48,42,37], ink:["#488F7F","#69A98E","#398577","#70AE98","#478F83"],
      thread:"#589F8C", deep:"#356C60", glint:"#BCE2BC"}
  ];

  function flow(f, t) {
    const age = t - f.delay;
    const lift = step(.24, .86, age);
    const eject = out(lift);
    const drop = smooth(1.38, 1.97, age);
    const gather = smooth(1.72, 2.43, age);
    const base=point(f.at[0]+f.side*5*drop,f.at[1]+23*drop);
    const root=cubic(base,[base[0]+f.side*22,base[1]+52],
      [base[0]+f.side*5,Math.max(530,base[1]+39)],[219+f.side*15,506],gather);
    const center = cubic(f.src, [f.src[0]+f.side*54,637],
      [f.bob[0]+f.side*18,f.bob[1]-62], f.bob, eject);
    center[0] = mix(center[0] + f.side*4*drop, 253 + f.side*48, gather);
    center[1] = mix(center[1] + 24*drop, 552, gather);
    return {age, lift, drop, gather, root, center};
  }

  function bobbin(g, f, state) {
    const {ctx} = g;
    const {age, lift, drop, gather, center} = state;
    const visible = smooth(.24,.31,age) * (1-smooth(1.98,2.37,age));
    withAlpha(ctx,visible,() => {
      ctx.translate(...center);
      ctx.rotate(f.side * (-.15 + .68 * Math.sin(lift*Math.PI) + .23 * drop + gather*.65));
      const size = .82 + .2*Math.sin(lift*Math.PI) - .22*gather;
      ctx.scale(size,size);
      const lip = (y,top) => {
        ctx.fillStyle = top ? "#E6BC80" : "#BC8B52";
        ctx.beginPath(); ctx.ellipse(0,y,10.8,3.35,0,0,TAU); ctx.fill();
        ctx.strokeStyle=top?"#A37A4B":"#A17345";ctx.lineWidth=.7;ctx.stroke();
      };
      lip(10,false);
      const band = ctx.createLinearGradient(-9,0,9,0);
      band.addColorStop(0,f.deep);band.addColorStop(.27,f.thread);
      band.addColorStop(.52,f.glint);band.addColorStop(.72,f.thread);band.addColorStop(1,f.deep);
      ctx.fillStyle=band;
      ctx.beginPath();ctx.moveTo(-8.8,-8);ctx.quadraticCurveTo(0,-4,8.8,-8);
      ctx.lineTo(8.8,8);ctx.quadraticCurveTo(0,12,-8.8,8);ctx.closePath();ctx.fill();
      ctx.lineWidth=.83;
      for(let i=0;i<8;i++) {
        const y=-8+i*2.04;
        ctx.strokeStyle=i%3===0?f.glint:f.deep;
        ctx.beginPath();ctx.moveTo(-8.4,y+.45);ctx.quadraticCurveTo(.5,y+3.15,8.55,y-.42);ctx.stroke();
      }
      lip(-9,true);ctx.fillStyle="#89613E";
      ctx.beginPath();ctx.ellipse(0,-9,2.5,.95,0,0,TAU);ctx.fill();
    });
  }

  function stem(g, f, state) {
    const {age, root, center, gather} = state;
    const u = smooth(.5,.86,age);
    const visible=smooth(.37,.53,age) * (1-smooth(2.05,2.42,age));
    withAlpha(g.ctx,visible,() => {
      const top = [mix(center[0],root[0],u),mix(center[1],root[1],u)];
      const bow=14*(1-gather);
      const c1=[center[0]+f.side*(bow+3),mix(center[1],top[1],.42)];
      const c2=[top[0]-f.side*bow,top[1]+12];
      g.yarn(sample(k=>cubic(center,c1,c2,top,k),0,1,14),f.thread,2.35);
    });
  }

  function looseEnd(g,f,state) {
    // The same working yarn continues into a loose scroll beyond the tied loops.
    const {age,root,gather}=state;
    const trace=smooth(.71,1.24,age)*(1-smooth(1.5,2.04,age));
    if(trace<.015) return;
    const low=f.delay>.18, rise=low?28:-41;
    const stemEnd=[root[0]+f.side*(low?28:4),root[1]+rise];
    const curl=u=>{
      const a=u*Math.PI*1.45, radius=12*(1-.78*u);
      return [stemEnd[0]+f.side*radius*Math.sin(a),
        stemEnd[1]+Math.sign(rise)*radius*(1-Math.cos(a))];
    };
    const path=u=>u<.62
      ?cubic(root,[root[0]+f.side*25,root[1]+rise*.25],
        [stemEnd[0]-f.side*12,stemEnd[1]],stemEnd,u/.62)
      :curl((u-.62)/.38);
    withAlpha(g.ctx,.88,()=>g.yarn(sample(path,0,trace,32),f.thread,2.6*(1-gather)));
  }

  function petals(g, f, state) {
    const {age, root, drop, gather} = state;
    const visible=smooth(.64,.8,age)*(1-smooth(2.09,2.45,age));
    withAlpha(g.ctx,visible,() => {
      const n=f.lengths.length;
      for(let i=0;i<n;i++) {
        // Each bight has two separate sides, a rounded outer bend and a shared tied base.
        // The free tip lags the knot: it droops and twists as the end is drawn in.
        const beat=.69 + (i%3)*.035 + (i%2)*.018;
        const open=step(beat,beat+.48,age);
        if(open<=.001) continue;
        const pop=out(open)+.19*Math.sin(Math.PI*open);
        const fold=gather**1.32;
        const radius=f.lengths[i]*pop*(1-.98*fold);
        const width=radius*(.32+.033*(i%3));
        const progress=smooth(beat,beat+.42,age);
        const a=f.start + TAU*i/n + .13*Math.sin(i*2.1) +
          f.side*(.44*(1-open) - .09*Math.sin(open*Math.PI) + .19*drop);
        const dx=Math.cos(a),dy=Math.sin(a);
        const bend=(i%2===0?1:-1)*radius*(.10+.13*drop);
        const loop=u=>{
          const phi=TAU*u;
          const axial=(1-Math.cos(phi))*.5;
          const lateral=Math.sin(phi)*width*(.7+.42*axial) + bend*axial*axial;
          const along=radius*axial;
          return [
            root[0] + dx*along - dy*lateral,
            root[1] + dy*along + dx*lateral*.89 + (8+10*(i%2))*drop*axial*axial*(1-fold)
          ];
        };
        g.yarn(sample(loop,0,progress,26),f.ink[i],(i%2?5.25:4.45)*(1-.61*fold));
        if(i%2===0 && progress>.35) {
          const nested=u=>{
            const p=loop(u);
            return [mix(root[0],p[0],.72),mix(root[1],p[1],.72)+Math.sin(Math.PI*u)*1.4];
          };
          g.yarn(sample(nested,0,(progress-.35)/.65,22),f.ink[(i+1)%n],2.45*(1-.6*fold));
        }
      }
      const coil=smooth(.72,.98,age)*(1-gather);
      if(coil>.02) {
        g.yarn(sample(u=>{
          const a=TAU*(2.15*u+.15),r=(1+5.1*u)*coil;
          return [root[0]+Math.cos(a)*r,root[1]+Math.sin(a)*r*.83];
        },0,1,34),f.thread,2.65);
      }
    });
  }

  function catchingThread(g,t) {
    // The working end makes a final stitch, then travels around the sides of the picture.
    const stitch=[246,476], tie=[248,483];
    const lift=smooth(.015,.16,t), tuck=smooth(.14,.34,t);
    withAlpha(g.ctx,(1-smooth(.28,.42,t))*smooth(0,.055,t),()=>{
      const a=[stitch[0]-11*(1-tuck),stitch[1]+6*(1-tuck)];
      g.yarn(sample(u=>cubic(a,[stitch[0]-10,stitch[1]-18*lift*(1-tuck)],
        [tie[0]+16*(1-tuck),tie[1]-22*lift*(1-tuck)],tie,u),0,1,15),"#D8954E",3.85);
    });
    // Two continuous travelling portions, one around each edge, never streaming across the face.
    for(let i=0;i<2;i++){
      const curve=i?[[248,485],[310,482],[358,379],[322,317]]
                   :[[245,485],[123,549],[32,469],[65,357]];
      const head=smooth(.21+i*.09,.81+i*.09,t);
      const tail=smooth(.43+i*.07,1.00+i*.07,t);
      if(head-tail>.012) {
        withAlpha(g.ctx,.83,()=>g.yarn(sample(u=>cubic(...curve,u),tail,head,23),i?"#DFA951":"#DC8474",2.6));
      }
    }
  }

  function bindEdges(g,t) {
    const begin=smooth(2.04,2.34,t), end=smooth(2.42,2.80,t);
    if(begin-end<.01) return;
    const curve=[[216,500],[227,514],[254,510],[250,491]];
    withAlpha(g.ctx,.85*(1-end),()=>g.yarn(sample(u=>cubic(...curve,u),end,begin,16),"#C69963",2.45));
  }

  function draw(g,t) {
    t=Math.max(0,Math.min(3.4,t));
    const {ctx,artBox}=g;
    const destination=g.finishArtBox || {x:195,y:389,w:244,h:242};
    const finish=smooth(2.44,3.19,t);
    const ui=1-.74*smooth(.21,.90,t)-.26*smooth(2.05,2.43,t);
    ctx.save();
    g.stage(t,ui);
    withAlpha(ctx,smooth(.42,.98,t)*(1-smooth(1.74,2.55,t))*.23,()=>{
      const halo=ctx.createRadialGradient(186,387,54,190,395,213);
      halo.addColorStop(0,"#FFEBC6");halo.addColorStop(.72,"rgba(255,223,151,.48)");halo.addColorStop(1,"rgba(255,223,151,0)");
      ctx.fillStyle=halo;ctx.fillRect(0,186,390,430);
    });
    if(finish>0)g.finish(finish);
    const states=flowers.map(f=>flow(f,t));
    for(let i=0;i<flowers.length;i++){stem(g,flowers[i],states[i]);looseEnd(g,flowers[i],states[i]);}
    const squeeze = Math.sin(Math.PI*step(.05,.23,t))*.033;
    const hop = Math.sin(Math.PI*step(.25,.94,t)) + .32*Math.sin(Math.PI*step(.94,1.25,t));
    const breathe = Math.sin(Math.PI*step(.72,1.92,t));
    g.art(mix(artBox.x,destination.x,finish),mix(artBox.y,destination.y,finish)-hop*12,
      mix(artBox.w,destination.w,finish),mix(artBox.h,destination.h,finish),
      {scaleX:1+squeeze+.026*breathe,scaleY:1-squeeze+.025*breathe,rotation:-.024*hop,opacity:1,shadow:0});
    catchingThread(g,t);
    for(let i=0;i<flowers.length;i++) {
      petals(g,flowers[i],states[i]);
      bobbin(g,flowers[i],states[i]);
    }
    bindEdges(g,t);
    ctx.restore();
  }

  window.variants=window.variants||{};
  window.variants.b={duration:3.4,peak:1.35,draw};
})();
