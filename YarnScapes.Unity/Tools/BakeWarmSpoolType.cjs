#!/usr/bin/env node
// Rasterize the isolated selection ring directly from its CSS geometry.
'use strict';
const fs=require('node:fs'), os=require('node:os'), path=require('node:path');
const {spawnSync}=require('node:child_process');
const destination=process.argv[2], project=path.resolve(process.argv[3]||path.join(__dirname,'..'));
if (!destination) throw new Error('Supply the output Resources directory.');
const Chrome=require(path.join(project,'Tools/WarmChromePipe.cjs'));
const base='<!doctype html><meta name="viewport" content="width=device-width,initial-scale=1">';
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'warm-spool-type-'));
const browser=new Chrome(path.join(tmp,'profile'),process.env.CHROME_BIN||'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
(async()=>{
  try {
    await browser.start();
    const frame=(await browser.tab('Page.getFrameTree')).frameTree.frame.id;
    async function render(file,width,height,dpr,html) {
      await browser.tab('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:dpr,mobile:true,screenWidth:width,screenHeight:height});
      await browser.tab('Page.setDocumentContent',{frameId:frame,html});
      await browser.tab('Runtime.evaluate',{expression:'(async()=>{await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))})()',awaitPromise:true});
      const shot=await browser.tab('Page.captureScreenshot',{format:'png'});
      fs.writeFileSync(path.join(tmp,file),Buffer.from(shot.data,'base64'));
    }
    for (let density=1;density<=6;density++) {
      let rings='';
      for(let diameter=44;diameter<=54;diameter++){
        const i=diameter-44;
        rings+='<i style="left:'+(i%6*56)+'px;top:'+(Math.floor(i/6)*56)+'px;width:'+diameter+'px;height:'+diameter+'px"></i>';
      }
      await browser.tab('Emulation.setDefaultBackgroundColorOverride',{color:{r:0,g:0,b:0,a:0}});
      await render('rings-'+density+'.png',336,112,density,base+'<style>*{margin:0}i{position:absolute;border-radius:50%;box-shadow:inset 0 0 0 2px #26704d;background:#f1f4e9}</style>'+rings);
      await browser.tab('Emulation.setDefaultBackgroundColorOverride',{});
    }
    const result=spawnSync('python3',[path.join(__dirname,'PackWarmSpoolType.py'),tmp,destination],{stdio:'inherit'});
    if(result.status!==0) throw Error('Spool asset packing failed.');
  } finally {await browser.stop();fs.rmSync(tmp,{recursive:true,force:true});}
})().catch(e=>{console.error(e);process.exitCode=1;});
