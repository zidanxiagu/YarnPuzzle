'use strict';
// Internal renderer for CalibrateApprovedWarmNav.py. Only standalone artwork is present.
const fs = require('node:fs');
const path = require('node:path');
const { spawn } = require('node:child_process');
const { once } = require('node:events');
const { pathToFileURL } = require('node:url');

async function render(chrome, folder) {
  const config = JSON.parse(fs.readFileSync(path.join(folder,'cases.json')));
  const browser = spawn(chrome, ['--headless=new','--disable-gpu','--disable-extensions',
    '--disable-background-networking','--no-first-run','--no-default-browser-check',
    '--user-data-dir='+path.join(folder,'capture-profile'),'--remote-debugging-pipe','about:blank'],
    { stdio:['ignore','ignore','ignore','pipe','pipe'] });
  const pending = new Map();
  let seq = 0, buffer = '', sessionId, loaded;
  function send(method, params={}, tab) {
    return new Promise((resolve,reject) => {
      const id = ++seq;
      const timer = setTimeout(() => reject(new Error(method+' timed out')),15000);
      pending.set(id,{ resolve, reject, timer });
      browser.stdio[3].write(JSON.stringify({ id, method, params, sessionId:tab })+'\0');
    });
  }
  const cmd = (method, params) => send(method,params,sessionId);
  browser.stdio[4].setEncoding('utf8');
  browser.stdio[4].on('data', chunk => {
    buffer += chunk;
    let split;
    while ((split=buffer.indexOf('\0')) >= 0) {
      const packet = JSON.parse(buffer.slice(0,split));
      buffer = buffer.slice(split+1);
      const entry = pending.get(packet.id);
      if (entry) {
        pending.delete(packet.id);
        clearTimeout(entry.timer);
        if (packet.error) entry.reject(new Error(packet.error.message));
        else entry.resolve(packet.result);
      } else if (packet.method==='Page.loadEventFired' && packet.sessionId===sessionId && loaded) loaded();
    }
  });
  const exited = once(browser,'exit');
  try {
    const { targetId } = await send('Target.createTarget',{ url:'about:blank' });
    ({ sessionId } = await send('Target.attachToTarget',{ targetId,flatten:true }));
    await cmd('Page.enable');
    for (const { name, width, height } of config) {
      await cmd('Emulation.setDeviceMetricsOverride',{ width,height,deviceScaleFactor:2,
        mobile:true,screenWidth:width,screenHeight:height });
      let timer;
      const ready = new Promise((resolve,reject) => {
        timer=setTimeout(() => reject(new Error('Page load timed out: '+name)),15000);
        loaded=resolve;
      });
      try {
        await cmd('Page.navigate',{url:pathToFileURL(path.join(folder,name+'.html')).href});
        await ready;
      } finally { clearTimeout(timer); loaded=null; }
      const wait = await cmd('Runtime.evaluate',{ expression:`(async () => {
        await Promise.all([...document.images].map(image=>image.decode()));
        await new Promise(resolve=>requestAnimationFrame(()=>requestAnimationFrame(resolve)));
      })()`, awaitPromise:true });
      if (wait.exceptionDetails) throw new Error('Image could not decode: '+name);
      const { data } = await cmd('Page.captureScreenshot',{
        format:'png',fromSurface:true,captureBeyondViewport:false });
      fs.writeFileSync(path.join(folder,name+'.png'),Buffer.from(data,'base64'));
    }
  } finally {
    browser.kill();
    await exited;
    for (const entry of pending.values()) clearTimeout(entry.timer);
  }
}
render(process.argv[2],process.argv[3]).catch(error=>{console.error(error);process.exitCode=1;});
