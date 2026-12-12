'use strict';
(()=>{
  const descriptions={
    a:{name:'A　收紧最后一针',goal:'针带着毛线穿过最后一个线圈。镜头停稳后，左上角先拱起，宽波峰把整片织物一段段带起。波峰近旁有轻微折射，右下缘最后回落。',beats:[[0,'看见最后一个针位'],[.32,'针穿过线圈'],[.85,'抽出线头'],[1.345,'线圈收紧，线头轻轻断开'],[2.34,'镜头停稳，看清整幅作品'],[2.72,'左上织边拱起'],[2.77,'木管响起，彩带扬起'],[3.02,'宽波峰经过中央织纹'],[3.25,'波峰传到右下缘，织片回落'],[3.55,'织片落定，「已收藏」开始淡入'],[3.73,'下一幅和查看收藏按钮开始淡入']],senses:'穿针与抽线沿用已选实录。织片起伏时，长笛与单簧管奏出短句，弦乐拨奏落在最后一拍。真机触感建议在作品完成时轻点一下。',use:'用于完成一幅作品。先看清最后一针与完整作品。织片落定后显示收录状态，再出现下一步按钮。'},
    b:{name:'B　线轴开花',goal:'让完成的一刻明显热闹起来。三枚线轴分拍弹起，在作品外缘放出三簇绕线花，花瓣依次张开，再沿两侧收线。',beats:[[0,'末针扣住，三枚线轴起跳'],[.69,'珊瑚、蜂蜜、青绿三簇线花依次展开'],[1.35,'花环全开，作品向上轻跳'],[2.04,'线花垂落、绕回作品下沿，入册']],senses:'三声上行拨线汇成短和弦；首拍轻触，盛开给一记中等触感，尾声轻收。',use:'三版中庆祝感最强。适合章节收尾、完成系列最后一幅等较少出现的时刻。'},
    c:{name:'C　缝进收藏册',goal:'把通关变成拥有一件手作。布面册翻开，作品像一块织片落在空页上；两侧固定线收紧，布签上绣出完成勾。',beats:[[0,'最后一针闭合，织片从画板抬起'],[.44,'布面册翻开，让出一张空页'],[1.57,'织片落页，左右各缝两道固定线'],[2.26,'布签绣勾，作品留在收藏中']],senses:'布页摩擦、落页木响、两声针钉；落页一记偏沉的短触感，绣勾一记轻触。',use:'更强调收集与纪念。适合首次完成某一类别，或玩家想细看成品的收藏型玩法。'}
  };
  const el=id=>document.getElementById(id),canvas=el('view');
  const png=new Image();png.src=window.kittenTextureURL || 'media/ginger-kitten.webp';const g=createStage(canvas,png);
  const params=new URLSearchParams(location.search),exporting=params.has('export');if(exporting)document.body.classList.add('export');
  let id='a',time=0,playing=false,previous=0,request=0,epoch=0;
  const audio=new Audio();audio.preload='auto';const rate=()=>Number(el('speed').value);
  const standard=()=>window.variants[id].duration;
  const shortened=()=>el('reduce').checked&&!exporting;
  const length=()=>shortened()?.35:standard();
  function updateReplay(){el('again').textContent=id==='a'&&!shortened()?'重播并试听':'重播';}
  const setTime=n=>{time=Math.max(0,Math.min(length(),n));};
  function stop(){playing=false;previous=0;cancelAnimationFrame(request);audio.pause();}
  function render(){const c=g.ctx;c.setTransform(2,0,0,2,0,0);c.globalAlpha=1;c.clearRect(0,0,390,844);c.save();
    if(shortened()){
      const p=ease(0,.35,time);g.stage(standard(),1-p);g.art(195,389,244,242);g.finish(p);
    }else window.variants[id].draw(g,time);
    c.restore();el('scrub').value=time;el('time').textContent=time.toFixed(2)+' s';el('play').textContent=playing?'暂停':'播放';
    const effective=shortened()?time/.35*standard():time;
    descriptions[id].beats.forEach(([begin],i,bs)=>el('beats').children[i]?.classList.toggle('active',effective>=begin&&(i===bs.length-1||effective<bs[i+1][0])));
  }
  function syncSound(){audio.pause();if(!playing||!el('sound').checked||shortened())return;audio.currentTime=Math.min(time,standard());audio.playbackRate=rate();audio.play().catch(()=>{});}
  function tick(now){if(!playing)return;if(previous)setTime(time+(now-previous)/1000*rate());previous=now;
    if(time>=length()){stop();}render();if(playing)request=requestAnimationFrame(tick);}
  function play(){if(time>=length()-.002)setTime(0);stop();playing=true;previous=performance.now();render();syncSound();request=requestAnimationFrame(tick);}
  function seek(t){stop();setTime(t);render();}
  function pick(key,automatic=false){stop();epoch++;id=key;const data=descriptions[id];audio.src='media/sound-'+id+'.wav';
    el('name').textContent=data.name;el('description').textContent=data.goal;el('senses').textContent=data.senses;el('use').textContent=data.use;
    el('tail').hidden=key!=='a'||shortened();updateReplay();
    el('auditions').hidden=key!=='a';
    el('waveDemo').hidden=key!=='a';
    el('movie').href='media/settlement-'+id+'.mp4';el('movie').textContent='打开 '+id.toUpperCase()+' 版带声音的视频';
    document.querySelectorAll('.choice').forEach(btn=>btn.setAttribute('aria-pressed',String(btn.dataset.id===id)));
    const beats=el('beats');beats.replaceChildren();for(const [sec,label] of data.beats){const btn=document.createElement('button');btn.type='button';
      const stamp=document.createElement('span');stamp.className='stamp';stamp.textContent=sec.toFixed(2)+' s';btn.append(stamp,document.createTextNode(label));btn.onclick=()=>seek(shortened()?sec/standard()*.35:sec);beats.append(btn);}
    el('scrub').max=length();setTime(0);render();if(automatic&&!exporting)play();
  }
  document.querySelectorAll('.choice').forEach(b=>b.onclick=()=>pick(b.dataset.id,true));
  el('play').onclick=()=>{if(playing){stop();render();}else play();};
  el('again').onclick=()=>{
    if(id==='a'&&!shortened())el('sound').checked=true;
    seek(0);play();
  };
  el('skip').onclick=()=>seek(length());
  el('tail').onclick=()=>{seek(2.34);play();};
  el('scrub').oninput=()=>seek(Number(el('scrub').value));el('speed').onchange=()=>{previous=0;audio.playbackRate=rate();};el('sound').onchange=syncSound;
  el('reduce').checked=!exporting&&window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  el('reduce').onchange=()=>{el('scrub').max=length();el('tail').hidden=id!=='a'||shortened();updateReplay();seek(0);play();};
  document.addEventListener('visibilitychange',()=>{if(document.hidden&&playing){stop();render();}});
  const ready=Promise.all([png.decode(),document.fonts.load('16px Rubik'),document.fonts.load('500 16px Rubik')]).then(()=>{
    const first=params.get('v');pick(descriptions[first]?first:'a');
    if(!exporting&&!shortened()){const seq=epoch;setTimeout(()=>{if(seq===epoch&&!document.hidden&&time===0&&!playing)play();},200);}
  });
  window.designReview={ready,select:key=>pick(key),seek,canvas,info:key=>({duration:window.variants[key].duration,peak:window.variants[key].peak}),state:()=>({id,time,playing,reduced:shortened(),sound:el('sound').checked})};
})();
