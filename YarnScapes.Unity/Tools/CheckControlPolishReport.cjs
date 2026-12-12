const {readFileSync,existsSync,mkdtempSync,rmSync,writeFileSync}=require('node:fs');
const path=require('node:path'),os=require('node:os'),{pathToFileURL}=require('node:url');
const Chrome=require('./WarmChromePipe.cjs');
async function main(){
 if(!process.argv[2])throw Error('Usage: node CheckControlPolishReport.cjs REPORT_DIRECTORY');
 const root=path.resolve(process.argv[2]),data=JSON.parse(readFileSync(path.join(root,'result.json')));
 const links=new Set();
 for(const c of data.cases)for(const k of ['before','after'])for(const f of ['image','meta','bounds'])links.add(c[k][f]);
 for(const link of links)if(!existsSync(path.join(root,link)))throw Error('Missing '+link);
 const profile=mkdtempSync(path.join(os.tmpdir(),'yarn-polish-ui-'));
 const browser=new Chrome(profile,process.env.CHROME||'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
 const pageStats=[];
 try{await browser.start();await browser.tab('Page.navigate',{url:pathToFileURL(path.join(root,'index.html')).href});
 for(const page of [...new Set(data.cases.map(c=>c.page))]){
  const check=await browser.tab('Runtime.evaluate',{returnByValue:true,awaitPromise:true,expression:`(async()=>{
   while(!document.getElementById('region')?.options.length)await new Promise(r=>setTimeout(r,10));
   let count=0;const page=${JSON.stringify(page)};
   for(const c of R.cases.filter(c=>c.page===page)){
    document.getElementById('page').value=page;document.getElementById('width').value=c.width;options();
    const regions=c.width===390?Object.keys(c.regions):['full',Object.keys(c.regions).at(-1)].filter((v,i,a)=>a.indexOf(v)===i);
    for(const region of regions){
     document.getElementById('region').value=region;
     const zooms=region==='full'?['fit']:c.width===390?['1','3']:['fit'];
     for(const zoom of zooms){document.getElementById('zoom').value=zoom;await show();
      const [x,y,r,b]=c.regions[region].box;
      for(const side of ['before','after']){
       const canvas=document.getElementById(side);
       if(canvas.width!==r-x || canvas.height!==b-y || !canvas.parentElement.href.endsWith(c[side].image))throw Error([page,c.width,region,zoom,side].join(' '));
       if(zoom!=='fit'&&parseInt(canvas.style.width,10)!==(r-x)*Number(zoom))throw Error('Zoom mismatch');
      }count++;
     }
    }
   }return count;})()`});
  if(check.exceptionDetails)throw Error(check.exceptionDetails.exception?.description||check.exceptionDetails.text);
  pageStats.push({page,passed:check.result.value});
 }}finally{await browser.stop();rmSync(profile,{recursive:true,force:true});}
 const result={states:data.cases.length,linkedEvidence:links.size,checks:pageStats.reduce((t,x)=>t+x.passed,0),pageStats,failures:[]};
 writeFileSync(path.join(root,'browser-check.json'),JSON.stringify(result,null,2)+'\n');console.log(result.checks+' offline views passed');
}
main().catch(e=>{console.error(e);process.exitCode=1});
