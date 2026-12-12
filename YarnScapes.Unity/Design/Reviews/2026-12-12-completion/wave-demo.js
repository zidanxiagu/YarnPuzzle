'use strict';
(() => {
  const presets=[['姜色小猫',window.kittenTextureURL],['口袋相机',window.waveArtwork.camera],['向日葵',window.waveArtwork.sunflower],['莲花曼陀罗',window.waveArtwork.lotus]];
  const gallery=document.querySelector('.gallery'), status=document.querySelector('.status');
  const slider=document.getElementById('progress'), percent=document.getElementById('percent');
  const replay=document.getElementById('replay'), pause=document.getElementById('pause'), reduce=document.getElementById('reduce');
  const media=matchMedia('(prefers-reduced-motion: reduce)');
  const duration=1090;
  let progress=0, frame=0, playing=false, ready=false, start=0;

  function draw(card){
    const c=card.canvas, ctx=card.ctx, image=card.image;
    if(!image || !c.clientWidth || !c.clientHeight) return;
    const w=c.clientWidth, h=c.clientHeight, density=Math.min(devicePixelRatio||1,1.5);
    const px=Math.round(w*density), py=Math.round(h*density);
    if(c.width!==px || c.height!==py){c.width=px;c.height=py;}
    ctx.setTransform(px/w,0,0,py/h,0,0);ctx.clearRect(0,0,w,h);ctx.imageSmoothingQuality='high';
    const fit=Math.min(w*.89/image.naturalWidth,h*.89/image.naturalHeight), width=image.naturalWidth*fit, height=image.naturalHeight*fit;
    const rect={x:(w-width)/2,y:(h-height)/2,width,height};
    if(!window.ClothWave.draw(ctx,image,rect,progress,{refraction:true})) ctx.drawImage(image,rect.x,rect.y,width,height);
  }
  function show(p){
    progress=Math.max(0,Math.min(1,p));slider.value=Math.round(progress*1000);
    percent.value=Math.round(progress*100)+'%';cards.forEach(draw);
  }
  function stop(){playing=false;cancelAnimationFrame(frame);pause.disabled=!ready||reduce.checked||progress>=1;pause.textContent='继续';}
  function tick(now){
    if(!playing)return;
    show((now-start)/duration);
    if(progress>=1)stop();else frame=requestAnimationFrame(tick);
  }
  function play(from){
    if(!ready)return;
    stop();if(reduce.checked){show(.5);pause.disabled=true;return;}
    show(from);start=performance.now()-from*duration;playing=true;pause.disabled=false;pause.textContent='暂停';frame=requestAnimationFrame(tick);
  }
  function redraw(){if(ready)cards.forEach(draw);}
  function mode(){stop();replay.textContent=reduce.checked?'查看中间帧':'重播';pause.hidden=reduce.checked;}
  function tell(message){status.textContent=message;}
  async function decode(url){const im=new Image();im.src=url;await im.decode();return im;}
  function cardFor([title,url]){
    const elem=document.createElement('figure');elem.innerHTML='<canvas class="stage" role="img"></canvas><figcaption class="caption"><span class="name"></span><button class="restore" type="button" hidden>还原</button><button class="replace" type="button">替换</button><input type="file" accept="image/png,image/jpeg,image/webp" hidden></figcaption>';
    gallery.append(elem);const c=elem.querySelector('canvas'), name=elem.querySelector('.name'),restore=elem.querySelector('.restore'),replace=elem.querySelector('.replace'),input=elem.querySelector('input');
    const item={elem,canvas:c,ctx:c.getContext('2d'),image:null,original:null,localUrl:null,request:0};
    function caption(text){name.textContent=name.title=text;c.setAttribute('aria-label',text+'的织片波浪预览');replace.setAttribute('aria-label','替换'+text+'的图片');restore.setAttribute('aria-label','还原为'+title);}
    function discard(){if(item.localUrl){URL.revokeObjectURL(item.localUrl);item.localUrl=null;}}
    caption(title);replace.onclick=()=>input.click();
    input.onchange=async()=>{
      const file=input.files[0];if(!file)return;input.value='';const token=++item.request;
      if(!['image/png','image/jpeg','image/webp'].includes(file.type) && (file.type||!(/\.(png|jpe?g|webp)$/i).test(file.name))){tell('请选择 PNG、JPG 或 WebP 图片。');return;}
      const local=URL.createObjectURL(file);
      try{const im=await decode(local);if(item.request!==token){URL.revokeObjectURL(local);return;}
        discard();item.localUrl=local;item.image=im;caption(file.name);restore.hidden=false;draw(item);tell('已在本地替换“'+title+'”。');
      }catch(_){URL.revokeObjectURL(local);if(item.request===token)tell('这张图片无法读取，请选择其他图片。');}
    };
    restore.onclick=()=>{item.request++;discard();item.image=item.original;caption(title);restore.hidden=true;draw(item);tell('已还原“'+title+'”。');};
    item.loaded=decode(url).then(im=>{item.original=im;if(!item.localUrl)item.image=im;});return item;
  }
  const cards=presets.map(cardFor);
  const observer=new ResizeObserver(redraw);cards.forEach(card=>observer.observe(card.canvas));
  replay.onclick=()=>play(0);pause.onclick=()=>{if(playing)stop();else play(progress>=1?0:progress);};
  slider.oninput=()=>{stop();show(Number(slider.value)/1000);pause.disabled=reduce.checked||progress>=1;};
  reduce.checked=media.matches;reduce.onchange=mode;media.addEventListener('change',e=>{reduce.checked=e.matches;mode();});
  document.addEventListener('visibilitychange',()=>{if(document.hidden&&playing)stop();});
  Promise.all(cards.map(card=>card.loaded)).then(()=>{
    if(typeof window.ClothWave?.draw!=='function')throw Error('wave module missing');
    ready=true;mode();show(0);if(!reduce.checked && !document.hidden)play(0);
  }).catch(()=>{tell('预览资源未能加载。可使用下方短片查看。');replay.disabled=pause.disabled=slider.disabled=true;});
})();
