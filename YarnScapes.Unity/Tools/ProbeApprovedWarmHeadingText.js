// Executed only by CheckApprovedWarmHeadings.py in a temporary offline browser.
(async () => {
  for (const [postScript, encoded] of Object.entries(fonts)) {
    const local='local("'+postScript+'")';
    const face = new FontFace('Candidate'+postScript, encoded ? Uint8Array.from(atob(encoded), c=>c.charCodeAt(0)) : local);
    const original = new FontFace('Reference'+postScript, local);
    for (const font of [face,original]) document.fonts.add(await font.load());
  }
  function measure(row, alias) {
    const span = document.createElement('span');
    span.style.cssText='position:absolute;display:inline-block;white-space:pre;font-synthesis:none';
    span.style.fontFamily=alias;
    span.style.fontSize=row.size;
    span.style.lineHeight=row.lineHeight;
    span.style.letterSpacing=row.tracking;
    span.textContent=row.text;
    document.body.append(span);
    const range=document.createRange();
    range.selectNodeContents(span);
    const rect=range.getBoundingClientRect(), box=span.getBoundingClientRect();
    const geometry=[rect.width,rect.height,rect.y-box.y,box.height];
    span.remove();
    const canvas=document.createElement('canvas');
    canvas.width=Math.ceil((row.viewport[0]+24)*2);
    canvas.height=Math.ceil((parseFloat(row.size)*3+10)*2);
    const ctx=canvas.getContext('2d',{willReadFrequently:true});
    ctx.scale(2,2);
    ctx.font=row.size+' '+alias;
    ctx.letterSpacing=row.tracking==='normal'?'0px':row.tracking;
    ctx.fontKerning='auto';
    ctx.fillStyle='black';
    ctx.fillText(row.text,4+row.textRect[0]%1,parseFloat(row.size)*1.5+row.textRect[1]%1);
    return {geometry,pixels:ctx.getImageData(0,0,canvas.width,canvas.height).data};
  }
  const results=rows.map(row=>{
    const a=measure(row,'Reference'+row.font), b=measure(row,'Candidate'+row.font);
    let differentPixels=0, maxAlphaDelta=0;
    for (let i=3;i<a.pixels.length;i+=4) {
      const diff=Math.abs(a.pixels[i]-b.pixels[i]);
      if (diff) differentPixels++;
      maxAlphaDelta=Math.max(diff,maxAlphaDelta);
    }
    return {screen:row.screen,node:row.node,text:row.text,localTextRange:a.geometry,candidateTextRange:b.geometry,
      domRangeEqual:a.geometry.every((value,i)=>value===b.geometry[i]),differentPixels,maxAlphaDelta};
  });
  document.querySelector('#result').textContent=JSON.stringify(results);
})().catch(error=>document.querySelector('#result').textContent=JSON.stringify({error:String(error)}));
