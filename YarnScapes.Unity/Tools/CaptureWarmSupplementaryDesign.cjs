// Render the approved interactive design, preserving the separate status of these newly exported views.
const fs = require('node:fs');
const path = require('node:path');
const os = require('node:os');
const {pathToFileURL} = require('node:url');
const {createHash} = require('node:crypto');
const Chrome = require('./WarmChromePipe.cjs');
const out = process.argv[2];
if (!out) throw Error('Usage: node CaptureWarmSupplementaryDesign.cjs OUTPUT');
const root = path.resolve(__dirname,'..');
const source = 'Design/Reviews/2026-12-12-ui-and-levels/selected/friendly.html';
const sha = value => createHash('sha256').update(value).digest('hex');
const routes = {settings:'view=settings&from=library',complete:'view=piece&id=camera&from=collection',
  'collection-ongoing':'view=collection&group=ongoing','game-settings':'view=settings&from=weave'};
const sizes = [[360,800],[376,668],[390,844],[576,768],[700,740]];
async function main() {
  fs.mkdirSync(out,{recursive:true});
  const profile=fs.mkdtempSync(path.join(os.tmpdir(),'yarn-design-'));
  const chrome=new Chrome(profile, process.env.CHROME || '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
  try {
    await chrome.start();
    const report={source,sourceSha256:sha(fs.readFileSync(path.join(root,source))),browser:(await chrome.send('Browser.getVersion')).product,frames:[]};
    for (const [width,height] of sizes) {
      await chrome.tab('Emulation.setDeviceMetricsOverride',{width,height,deviceScaleFactor:2,mobile:true,screenWidth:width,screenHeight:height});
      for(const [page,query] of Object.entries(routes)) {
        const url=pathToFileURL(path.join(root,source)).href+'?'+query;
        const navigation=await chrome.tab('Page.navigate',{url});
        if (navigation.errorText) throw Error(navigation.errorText);
        const result=await chrome.tab('Runtime.evaluate',{awaitPromise:true,returnByValue:true,expression:`(async()=>{
          for(let i=0;i<180 && (location.href!==${JSON.stringify(url)} || !document.querySelector('h1') || document.readyState!=='complete');i++)
            await new Promise(r=>setTimeout(r,16));
          await document.fonts.ready; await Promise.all([...document.images].map(i=>i.decode()));
          await new Promise(r=>requestAnimationFrame(()=>requestAnimationFrame(r)));
          return [location.href,document.querySelector('h1').textContent,innerWidth,innerHeight,devicePixelRatio]})()`});
        const got=result.result.value;
        if (!got || got[0]!==url || got[2]!==width || got[3]!==height || got[4]!==2) throw Error('Viewport or design route mismatch');
        const {data}=await chrome.tab('Page.captureScreenshot',{format:'png',captureBeyondViewport:false,fromSurface:true});
        const file=page+'-'+width+'.png', png=Buffer.from(data,'base64');
        fs.writeFileSync(path.join(out,file),png);
        report.frames.push({file,page,query,title:got[1],width,height,dpr:2,sha256:sha(png)});
      }
    }
    fs.writeFileSync(path.join(out,'source.json'),JSON.stringify(report,null,2)+'\n');
  } finally { await chrome.stop(); fs.rmSync(profile,{recursive:true,force:true}); }
}
main().catch(e=>{console.error(e);process.exitCode=1;});
