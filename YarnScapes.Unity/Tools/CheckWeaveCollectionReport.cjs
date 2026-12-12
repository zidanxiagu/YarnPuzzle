#!/usr/bin/env node
// Exercise the archived report offline, decode both displayed images and validate every reported crop.
const {mkdtempSync, readFileSync, existsSync, rmSync, writeFileSync} = require('node:fs');
const path = require('node:path');
const os = require('node:os');
const {pathToFileURL} = require('node:url');
const Chrome = require('./WarmChromePipe.cjs');
async function inspect(page,width,region,pair) {
  const $=id=>document.getElementById(id);
  $('page').value=page;choices();$('width').value=width;$('region').value=region;$('pair').value=pair;
  await show();
  const raw=R.stages.before.cases.find(c=>c.page===page && c.width===width);
  const [x,y,right,bottom]=raw.regions[region].bounds;
  const expectedLabels=pair.split(',').map(s=>s==='reference'?'原确认图':S[s]);
  for (const [i,id] of ['left','right'].entries()) {
    const canvas=$(id);
    if (canvas.width!==right-x || canvas.height!==bottom-y || $(id+'title').textContent!==expectedLabels[i])
      throw Error([page,width,region,pair,id].join(' '));
  }
}
async function main() {
  if(!process.argv[2])throw Error('Usage: node CheckWeaveCollectionReport.cjs REPORT_DIRECTORY');
  const out=path.resolve(process.argv[2]);
  const {stages}=JSON.parse(readFileSync(path.join(out,'result.json')));
  const links=new Set(Object.values(stages).flatMap(s=>s.cases.flatMap(c=>[c.reference,c.actual,c.delta].filter(Boolean))));
  for(const url of links)if(!existsSync(path.join(out,url)))throw Error('Missing '+url);
  const profile=mkdtempSync(path.join(os.tmpdir(),'yarn-compare-'));
  const browser=new Chrome(profile,process.env.CHROME||'/Applications/Google Chrome.app/Contents/MacOS/Google Chrome');
  const checks=[];
  try {
    await browser.start();await browser.tab('Page.navigate',{url:pathToFileURL(path.join(out,'index.html')).href});
    for (const page of ['weave','collection']) {
      const cases=stages.before.cases.filter(c=>c.page===page);
      for (const c of cases) {
        const regions=page==='weave'?['full','art','ground','spool-images','spool-glyphs','selected-ring','number-6']:
            ['full','camera','mat','caption','segment','detail-link','footer'];
        const ret=await browser.tab('Runtime.evaluate',{awaitPromise:true,returnByValue:true,expression:`(async()=>{
          while(!document.getElementById('pair')?.options.length)await new Promise(r=>setTimeout(r,16));
          const run=(${inspect.toString()});
          document.getElementById('page').value=${JSON.stringify(page)};choices();
          const pairs=Array.from(document.getElementById('pair').options,o=>o.value);
          const regions=${JSON.stringify(regions)};
          for(const region of regions)await run(${JSON.stringify(page)},${c.width},region,pairs[0]);
          for(const pair of pairs.slice(1))await run(${JSON.stringify(page)},${c.width},'full',pair);
          return regions.length+pairs.length-1;})()`});
        if(ret.exceptionDetails)throw Error(ret.exceptionDetails.exception?.description||ret.exceptionDetails.text);
        checks.push({page,width:c.width,passed:ret.result.value});
      }
    }
  } finally {await browser.stop();rmSync(profile,{recursive:true,force:true});}
  const result={cases:checks.reduce((s,c)=>s+c.passed,0),linkedImages:links.size,checks,failures:[]};
  writeFileSync(path.join(out,'browser-check.json'),JSON.stringify(result,null,2)+'\n');
  console.log(result.cases+' local comparison checks, '+result.linkedImages+' source files, all passed');
}
main().catch(e=>{console.error(e);process.exitCode=1});
