#!/usr/bin/env node
'use strict';
const path=require('node:path'),fs=require('node:fs'),os=require('node:os');
const project=path.resolve(process.argv[3]||path.join(__dirname,'..')),dest=path.resolve(process.argv[2]||path.join(project,'Assets/Resources/WarmControlSurfaces'));
const source=path.join(project,'Design/UIFidelity/ApprovedWarm/nav-icons'),Chrome=require(path.join(project,'Tools/WarmChromePipe.cjs'));
const tmp=fs.mkdtempSync(path.join(os.tmpdir(),'warm-nav-density-')),b=new Chrome(tmp,process.env.CHROME_BIN||'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
(async()=>{try {
 await b.start();fs.mkdirSync(dest,{recursive:true});
 const frame=(await b.tab('Page.getFrameTree')).frameTree.frame.id;
 let tiles='';
 for(const [row,state] of ['idle','active'].entries()) for(const [col,role] of ['library','daily','collection'].entries()){
   let svg=fs.readFileSync(path.join(source,role+'-'+state+'.svg'),'utf8');
   tiles+='<div style="left:'+(col*53+2)+'px;top:'+(row*35+2)+'px">'+svg+'</div>';
 }
 const html='<!doctype html><meta name=viewport content="width=device-width,initial-scale=1"><style>*{margin:0}html{background:white}div{position:absolute}svg{display:block}</style>'+tiles;
 for(let density=3;density<=6;density++){
   await b.tab('Emulation.setDeviceMetricsOverride',{width:159,height:70,deviceScaleFactor:density,mobile:true,screenWidth:159,screenHeight:70});
   await b.tab('Page.setDocumentContent',{frameId:frame,html});
   await b.tab('Runtime.evaluate',{expression:'new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))',awaitPromise:true});
   const shot=await b.tab('Page.captureScreenshot',{format:'png'});fs.writeFileSync(path.join(dest,'Nav'+density+'.png.bytes'),Buffer.from(shot.data,'base64'));
 }
}finally{await b.stop();fs.rmSync(tmp,{recursive:true,force:true});}})().catch(e=>{console.error(e);process.exitCode=1});
