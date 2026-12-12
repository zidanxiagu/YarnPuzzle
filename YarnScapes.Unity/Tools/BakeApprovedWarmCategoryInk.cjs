#!/usr/bin/env node
// Independently typeset a single category label at a time. No full page, screenshot,
// or reference bitmap is an input. Pack only reusable foreground ink into the atlas.
'use strict';
const fs = require('node:fs');
const path = require('node:path');
const os = require('node:os');
const {createHash} = require('node:crypto');
const {spawnSync} = require('node:child_process');
const {parseArgs} = require('node:util');
const ChromePipe = require('./WarmChromePipe.cjs');
const root = path.resolve(__dirname,'..');
const {values} = parseArgs({options:{output:{type:'string'},chrome:{type:'string'}}});
if (!values.output) throw Error('Supply --output DIRECTORY for the two atlas files.');
const output = path.resolve(values.output);
const chrome = values.chrome || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome';
const digest = buffer => createHash('sha256').update(buffer).digest('hex');

async function bake() {
  const temp = fs.mkdtempSync(path.join(os.tmpdir(),'warm-category-ink-'));
  const profile = path.join(temp,'profile');
  const browser = new ChromePipe(profile,chrome);
  const layout = JSON.parse(fs.readFileSync(path.join(root,'Design/UIFidelity/ApprovedWarm/layout.json')));
  const art = path.join(root,'Design/Reviews/2026-12-12-ui-and-levels/selected/assets');
  const sources = ['rubik.woff2','rubik-medium.woff2'].map(name=>[name,fs.readFileSync(path.join(art,name))]);
  const fontCSS = sources.map(([name,file],i)=>`@font-face{font-family:Rubik;src:url(data:font/woff2;base64,${file.toString('base64')});font-weight:${i?500:400}}`).join('');
  const entries = [];
  try {
    await browser.start();
    const product = (await browser.send('Browser.getVersion')).product;
    if (product !== layout.browser) throw Error('Source rasterizer version changed: '+product);
    await browser.tab('Emulation.setDeviceMetricsOverride',{width:120,height:52,deviceScaleFactor:2,mobile:true,screenWidth:120,screenHeight:52});
    const html = `<!DOCTYPE html><meta name="viewport" content="width=device-width,initial-scale=1"><style>${fontCSS}
      *{box-sizing:border-box}html,body{margin:0;background:${layout.tokens.paper};-webkit-text-size-adjust:100%}
      #ink{position:absolute;font:400 15px Rubik;text-align:left;white-space:nowrap;border:0;background:none;margin:0;padding:0}
      </style><div style="position:absolute;inset:0;will-change:transform"><button id="ink"></button></div>`;
    await browser.tab('Page.navigate',{url:'data:text/html;base64,'+Buffer.from(html).toString('base64')});
    async function draw(spec, entry) {
      const expression = `(async s=>{
        const el=document.getElementById("ink"); el.textContent=s.caption;
        el.style.cssText=s.style; if (s.caption) await document.fonts.load((s.active ? '500' : '400') + ' 15px Rubik',s.caption);
        await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
        return [el.clientWidth,el.clientHeight];
      })(${JSON.stringify(spec)})`;
      const result=await browser.tab('Runtime.evaluate',{expression,awaitPromise:true,returnByValue:true});
      if (result.exceptionDetails) throw Error(result.exceptionDetails.exception?.description || result.exceptionDetails.text);
      const shot=await browser.tab('Page.captureScreenshot',{format:'png',captureBeyondViewport:false});
      const file = 'sample-'+entries.length+'.png';
      fs.writeFileSync(path.join(temp,file),Buffer.from(shot.data,'base64'));
      entries.push({...entry,file});
    }
    for (const [key,page] of Object.entries(layout.screens).filter(([k])=>k.startsWith('library-'))) {
      const [width,,dpr] = page.viewport;
      if (dpr!==2) throw Error('Unexpected density');
      for (let i=0;i<5;i++) {
        const tab=page.nodes[i?'button:'+(i+1):'button'];
        // Recover 1/64 CSS-pixel positions from the decimal layout contract.
        const [x,y,w,h]=tab.box.map(v=>Math.round(v*64)/64);
        const pad=Math.round((tab.textRects[0][0]-x)*64)/64;
        const fx=x-Math.floor(x), fy=y-Math.floor(y);
        for (const active of [false,true]) {
          const style=`left:${4+fx}px;top:${2+fy}px;width:${w}px;height:${h}px;padding-left:${pad}px;font-weight:${active?500:400};color:${active?layout.tokens.accent:layout.tokens.ink}`;
          await draw({caption:tab.text,active,style},{width,caption:tab.text,active,buttonX:x,buttonY:y,buttonWidth:w});
        }
      }
    }
    // One analytic 18×3 logical-pixel pill. Central solid columns may be stretched.
    await draw({caption:'',style:`left:4px;top:2px;width:18px;height:3px;border-radius:3px;background:${layout.tokens.accent}`},
      {caption:'',active:true,width:0,buttonX:0,buttonY:0,buttonWidth:18});
    fs.writeFileSync(path.join(temp,'samples.json'),JSON.stringify({browser:product,paper:layout.tokens.paper,
      sources:sources.map(([name,data])=>({name,sha256:digest(data)})),entries}));
    const pack=spawnSync('python3',[path.join(__dirname,'PackApprovedWarmCategoryInk.py'),temp,output],{stdio:'inherit'});
    if (pack.error) throw pack.error;
    if (pack.status!==0) throw Error('Category ink packing failed');
  } finally {
    await browser.stop();
    fs.rmSync(temp,{recursive:true,force:true});
  }
}
bake().catch(err=>{console.error(err.message);process.exitCode=1;});
