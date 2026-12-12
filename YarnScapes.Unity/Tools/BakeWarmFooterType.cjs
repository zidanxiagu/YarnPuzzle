#!/usr/bin/env node
// Reproduce the archived mockup’s Rubik Bold captions. Production navigation uses live Rubik Text.
'use strict';
const fs=require('node:fs'),path=require('node:path'),os=require('node:os');
const {spawnSync}=require('node:child_process');
const Chrome=require('./WarmChromePipe.cjs');
const root=path.resolve(__dirname,'..');
const dest=process.argv[2]||path.join(root,'Design/UIFidelity/ApprovedWarm/nav-icons/historical-captions');
const chrome=process.argv[3]||'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const layout=JSON.parse(fs.readFileSync(path.join(root,'Design/UIFidelity/ApprovedWarm/layout.json')));
const font=fs.readFileSync(path.join(root,'Assets/Resources/Fonts/Rubik-Bold.ttf'));
(async()=>{
  const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'warm-nav-type-')), browser=new Chrome(path.join(tmp,'profile'),chrome);
  try {
    await browser.start();
    if ((await browser.send('Browser.getVersion')).product!==layout.browser) throw Error('Unexpected Chrome version');
    const cases=[];
    for (const [id,screen] of Object.entries(layout.screens)) {
      if (id.startsWith('weave-')) continue;
      const [w,h,d]=screen.viewport;
      await browser.tab('Emulation.setDeviceMetricsOverride',{width:w,height:h,deviceScaleFactor:d,mobile:true,screenWidth:w,screenHeight:h});
      const slots=Object.values(screen.nodes).filter(n=>n.href && ['Library','Daily','Collection'].includes(n.text));
      if(slots.length!==3) throw Error('Expected 3 captions');
      const elements=slots.map(n=>{
        const [x,y,bw,bh]=n.box.map(v=>Math.round(v*64)/64);
        const style=layout.styleTable[n.appearance],color=style.color, top=y+(bh-51)/2+33;
        return `<div style="left:${x}px;top:${top}px;width:${bw}px;color:${color}">${n.text}</div>`;
      }).join('');
      const doc=`<!doctype html><meta name=viewport content="width=device-width,initial-scale=1"><style>@font-face{font-family:RubikNav;src:url(data:font/ttf;base64,${font.toString('base64')});font-weight:700}*{margin:0}html{background:white;-webkit-text-size-adjust:100%}div{position:absolute;height:18px;display:flex;justify-content:center;align-items:center;font:700 15px/18px RubikNav;white-space:nowrap}</style>${elements}`;
      await browser.tab('Page.navigate',{url:'data:text/html;base64,'+Buffer.from(doc).toString('base64')});
      const result=await browser.tab('Runtime.evaluate',{expression:'(async()=>{await document.fonts.load("700 15px RubikNav");await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));return document.fonts.check("700 15px RubikNav")})()',awaitPromise:true,returnByValue:true});
      if(result.result.value!==true) throw Error('Bundled Rubik did not load');
      const shot=await browser.tab('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});
      fs.writeFileSync(path.join(tmp,id+'.png'),Buffer.from(shot.data,'base64'));
      cases.push({id,w,h,slots:slots.map(n=>({caption:n.text,box:n.box,active:n['aria-current']==='page'}))});
    }
    fs.writeFileSync(path.join(tmp,'cases.json'),JSON.stringify(cases));
    const pack=spawnSync('python3',[path.join(__dirname,'PackWarmFooterType.py'),tmp,dest],{stdio:'inherit'});
    if(pack.status!==0) throw Error('Independent caption did not match the approved foreground');
  } finally {await browser.stop();fs.rmSync(tmp,{recursive:true,force:true});}
})().catch(e=>{console.error(e);process.exitCode=1});
