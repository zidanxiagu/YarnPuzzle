#!/usr/bin/env node
'use strict';
// Reusable CSS caps, independently drawn at native device densities. No gameplay screenshots.
const path=require('node:path'),fs=require('node:fs'),os=require('node:os'),{spawnSync}=require('node:child_process');
const root=path.resolve(process.argv[3]||path.join(__dirname,'..')),dest=path.resolve(process.argv[2]||path.join(root,'Assets/Resources/WarmControlSurfaces'));
const Chrome=require(path.join(root,'Tools/WarmChromePipe.cjs'));
const tiles=[
  [44,44,'background:linear-gradient(#387851,#26704d 58%,#246344);border:1px solid #255a3e;border-radius:12px;box-shadow:inset 0 1px 0 #91b699,0 2px 0 #204f36'],
  [17,17,'border:1px solid #26704d;border-radius:5px'],
  [21,21,'background:#e7f2eb;border:1px solid #dbddd6;border-radius:7px'],
  require('./CollectionSegmentSurface.cjs')
];
const dir=fs.mkdtempSync(path.join(os.tmpdir(),'warm-control-caps-')),browser=new Chrome(path.join(dir,'profile'),process.env.CHROME_BIN||'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
(async()=>{
  try{
    await browser.start();fs.mkdirSync(dest,{recursive:true});
    await browser.tab('Emulation.setDefaultBackgroundColorOverride',{color:{r:0,g:0,b:0,a:0}});
    const frame=(await browser.tab('Page.getFrameTree')).frameTree.frame.id;
    for(let density=1;density<=6;density++){
      await browser.tab('Emulation.setDeviceMetricsOverride',{width:208,height:52,deviceScaleFactor:density,mobile:true,screenWidth:208,screenHeight:52});
      const html='<!doctype html><meta name=viewport content="width=device-width,initial-scale=1"><style>*{box-sizing:border-box}body{margin:0}i{position:absolute}</style>'+tiles.map(([w,h,css],i)=>'<i style="left:'+(i*52+3)+'px;top:3px;width:'+w+'px;height:'+h+'px;'+css+'"></i>').join('');
      await browser.tab('Page.setDocumentContent',{frameId:frame,html});
      await browser.tab('Runtime.evaluate',{expression:'new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))',awaitPromise:true});
      const shot=await browser.tab('Page.captureScreenshot',{format:'png'});
      const convert='from PIL import Image,ImageChops\nimport io,sys\nm=Image.open(io.BytesIO(sys.stdin.buffer.read())).convert("RGBA")\nr,g,b,a=m.split()\nImage.merge("RGBA",tuple(ImageChops.multiply(c,a) for c in (r,g,b))+(a,)).save(sys.argv[1],format="PNG",optimize=True)';
      const result=spawnSync('python3',['-c',convert,path.join(dest,'Caps'+density+'.png.bytes')],{input:Buffer.from(shot.data,'base64')});
      if(result.status) throw Error(result.stderr.toString());
    }
  }finally{ await browser.stop();fs.rmSync(dir,{recursive:true,force:true});}
})().catch(e=>{console.error(e);process.exitCode=1;});
