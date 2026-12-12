'use strict';
const { spawn } = require('node:child_process');
const { once } = require('node:events');

class ChromePipe {
  constructor(profile, chrome) {
    this.seq = 0;
    this.pending = new Map();
    const options = ['--headless=new','--disable-gpu','--no-first-run','--no-default-browser-check',
      '--disable-extensions','--disable-sync','--disable-background-networking','--metrics-recording-only',
      '--noerrdialogs','--user-data-dir='+profile,'--remote-debugging-pipe','about:blank'];
    this.proc = spawn(chrome,options,{stdio:['ignore','ignore','ignore','pipe','pipe']});
    this.proc.once('error',err => this.fail(err));
    this.proc.once('exit',(code,signal) => this.fail(Error('Chrome exited: '+(signal || code))));
    this.proc.stdio[3].on('error',err => this.fail(err));
    this.proc.stdio[4].setEncoding('utf8');
    let buffer = '';
    this.proc.stdio[4].on('data',chunk => {
      buffer += chunk;
      let sep;
      while ((sep=buffer.indexOf('\0')) !== -1) {
        const packet = JSON.parse(buffer.slice(0,sep));
        buffer = buffer.slice(sep+1);
        const entry = this.pending.get(packet.id);
        if (!entry) continue;
        this.pending.delete(packet.id);
        clearTimeout(entry.timer);
        if (packet.error) entry.reject(Error(entry.method+': '+packet.error.message));
        else entry.resolve(packet.result);
      }
    });
  }
  fail(err) {
    this.error = err;
    for (const entry of this.pending.values()) {clearTimeout(entry.timer); entry.reject(err);}
    this.pending.clear();
  }
  send(method,params={},sessionId) {
    if (this.error) return Promise.reject(this.error);
    return new Promise((resolve,reject) => {
      const id = ++this.seq;
      const timer = setTimeout(() => {
        this.pending.delete(id); reject(Error('Timed out: '+method));
      },15000);
      this.pending.set(id,{resolve,reject,method,timer});
      this.proc.stdio[3].write(JSON.stringify({id,method,params,sessionId})+'\0');
    });
  }
  tab(method,params) {return this.send(method,params,this.session);}
  async start() {
    const {targetId} = await this.send('Target.createTarget',{url:'about:blank'});
    this.session=(await this.send('Target.attachToTarget',{targetId,flatten:true})).sessionId;
    await this.tab('DOM.enable');
    await this.tab('CSS.enable');
  }
  async stop() {
    if (this.proc.exitCode !== null || this.proc.signalCode !== null || !this.proc.pid) return;
    const done=once(this.proc,'exit');
    await this.send('Browser.close').catch(()=>this.proc.kill());
    await done;
  }
}

module.exports = ChromePipe;
