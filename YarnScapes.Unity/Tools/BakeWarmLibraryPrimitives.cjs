#!/usr/bin/env node
// Independently render reusable CSS surfaces and vector symbols. No page image inputs.
'use strict';
const fs=require('node:fs'), os=require('node:os'), path=require('node:path'), vm=require('node:vm');
const ChromePipe=require('./WarmChromePipe.cjs');
const {spawnSync}=require('node:child_process');
const root=path.resolve(__dirname,'..');
const html=fs.readFileSync(path.join(root,'Design/Reviews/2026-12-12-ui-and-levels/selected/friendly.html'),'utf8');
const symbols=vm.runInNewContext('('+html.match(/const paths = (\{[\s\S]*?\n      \});/)[1]+')');
const tiles=[
  [25,25,'background:#fff;border:1px solid #dbddd6;border-radius:9px'],
  [21,21,'background:#fff;border:1px solid #dbddd6;border-radius:7px'],
  [15,15,'background:#f6f6f2;border-radius:5px'],
  [13,13,'background:#f6f6f2;border-radius:4px'],
  [44,44,'background:linear-gradient(#387851,#26704d 58%,#246344);border:1px solid #255a3e;border-radius:12px;box-shadow:inset 0 1px 0 #91b699,0 2px 0 #204f36'],
  [12,4,'background:#d5e5da;border-radius:3px'],
  [12,4,'background:#26704d;border-radius:3px 0 0 3px'],
];
for(const [icon,size,color,stroke] of [['yarn',25,'#26704d',1.7],['settings',21,'#536258',1.7],
  ['arrow',17,'white',1.7],['fresh',13,'#536258',1.9],['progress',13,'#26704d',1.9],
  ['complete',13,'#26704d',1.9],['daily',20,'#26704d',1.7]]) {
  tiles.push([size,size,'',`<svg viewBox="0 0 24 24" width="${size}" height="${size}" style="display:block;color:${color}" fill="none" stroke="currentColor" stroke-width="${stroke}" stroke-linecap="round" stroke-linejoin="round">${symbols[icon]}</svg>`]);
}
tiles.push([12,4,'background:#26704d;border-radius:3px']);
tiles.push(
  [21,21,'background:#e7f2eb;border:1px solid #dbddd6;border-radius:7px'],
  require('./CollectionSegmentSurface.cjs'),
  [23,23,'background:#fff;border:1px solid #dbddd6;border-radius:8px'],
  [17,17,'border:1px solid #26704d;border-radius:5px'],
);
(async()=>{
 const dir=fs.mkdtempSync(path.join(os.tmpdir(),'warm-primitives-'));
 const browser=new ChromePipe(dir, process.env.CHROME || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
 try {
  await browser.start();
  await browser.tab('Emulation.setDeviceMetricsOverride',{width:256,height:64*Math.ceil(tiles.length/4),deviceScaleFactor:2,mobile:true});
  await browser.tab('Emulation.setDefaultBackgroundColorOverride',{color:{r:0,g:0,b:0,a:0}});
  const doc='<!doctype html><meta name="viewport" content="width=device-width,initial-scale=1"><style>*{box-sizing:border-box}html,body{margin:0;background:transparent}</style>'+
    tiles.map(([w,h,style,inner],i)=>`<div style="position:absolute;left:${i%4*64+4}px;top:${Math.floor(i/4)*64+4}px;width:${w}px;height:${h}px;${style}">${inner||''}</div>`).join('');
  await browser.tab('Page.navigate',{url:'data:text/html;base64,'+Buffer.from(doc).toString('base64')});
  await browser.tab('Runtime.evaluate',{expression:'new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)))',awaitPromise:true});
  const shot=await browser.tab('Page.captureScreenshot',{format:'png'});
  const dest=path.resolve(process.argv[2]||path.join(root,'Assets/Resources/ApprovedWarmLibraryUI/Primitives.png.bytes'));
  fs.mkdirSync(path.dirname(dest),{recursive:true});
  // Bilinear filtering must sample the edge's own RGB outside a glyph.
  // Chrome's fully transparent pixels default to black. Dilate their RGB only.
  const feather = `
import sys,io
from PIL import Image
image=Image.open(io.BytesIO(sys.stdin.buffer.read())).convert("RGBA")
pixels=image.load()
for _ in range(2):
 updates={}
 for y in range(1,image.height-1):
  for x in range(1,image.width-1):
   if pixels[x,y]!=(0,0,0,0): continue
   for px,py in ((x,y-1),(x,y+1),(x-1,y),(x+1,y)):
    r,g,b,a=pixels[px,py]
    if a or r or g or b:
     updates[(x,y)]=(r,g,b,0)
     break
 for xy,rgba in updates.items(): pixels[xy]=rgba
image.save(sys.argv[1],format="PNG")
`;
  const saved=spawnSync('python3',['-c',feather,dest],{input:Buffer.from(shot.data,'base64')});
  if(saved.status!==0) throw Error(saved.stderr.toString());
 } finally {await browser.stop(); fs.rmSync(dir,{recursive:true,force:true});}
})().catch(e=>{console.error(e);process.exitCode=1;});
