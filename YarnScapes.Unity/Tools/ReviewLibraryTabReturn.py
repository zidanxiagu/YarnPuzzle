#!/usr/bin/env python3
"""Verify normal-density Bootstrap captures across tab returns and archive an offline optical comparison."""
import argparse
import hashlib
import json
import shutil
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

GROUPS = {'editor':[(2160,4680),(1080,2340),(1290,2796),(1272,2812)],
          'player':[(720,1600),(752,1336),(780,1688),(1152,1536),(1400,1480)]}
ROUTES = ['entry','daily-1','collection-1','daily-2','collection-2']
POINTERS = ['TabDaily','TabLibrary','TabMy','TabLibrary']*2


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def inspect(source, dest, kind, size, fixed):
    w,h=size; key=f'{w}x{h}'; side='after' if fixed else 'before'
    path=source/(key+'.json')
    j=json.loads(path.read_text())
    visits=j['visits']
    if ((j['width'],j['height'])!=size or (j['actualWidth'],j['actualHeight'])!=size or
        j['scene']!='Bootstrap' or j['approvedDprOverride'] or not j['windowAvailable'] or
        j['source']!=('unity-editor-game-view' if kind=='editor' else 'unity-standalone-bootstrap') or
        j['pointerTargets']!=POINTERS or [v['route'] for v in visits]!=ROUTES):
        raise ValueError('Invalid runtime or route observations: '+str(path))
    folder=dest/kind/side; folder.mkdir(parents=True,exist_ok=True)
    for image in {v['capture'] for v in visits}:
        with Image.open(source/image) as raw:
            if raw.format!='PNG' or raw.size!=size:raise ValueError('Native buffer size mismatch')
        shutil.copy2(source/image,folder/image)
    for v in visits:
        if v['sha256']!=sha(folder/v['capture']) or v['totalCards']!=14 or v['tab']!='Library' or v['featured']!='River Otter':
            raise ValueError('Unexpected PNG digest or library fixture: '+str(path))
    shutil.copy2(path,folder/path.name)
    first=visits[0]
    stable_frames=len({v['sha256'] for v in visits})==1
    stable_roots=all(v.get('sameRootAcrossSettledFrames') for v in visits) if fixed else None
    mobile_shape=any(v['contentWidthFraction'] < (.94 if w==1400 else .97) or
                     v['firstCardWidthFraction']<.4 or v['visibleCards']>6 or
                     v['footerPixels']['height']<=0 for v in visits)
    observed=dict(file=(folder/path.name).relative_to(dest).as_posix(),
        screenshot=(folder/first['capture']).relative_to(dest).as_posix(), widthFraction=first['contentWidthFraction'],
        realScale=first['canvasScale'], visible=first['visibleCards'], fullyVisible=first['fullyVisibleCards'],
        firstCardFraction=first['firstCardWidthFraction'], identicalAfterFourReturns=stable_frames,
        stableCanvasDuringSettledFrames=stable_roots,lastCardHitAfterDrag=j.get('lastCardHitAfterDrag'),
        dragCount=j.get('dragCount'),scrollEnd=j['scrollAfter'])
    if fixed and (mobile_shape or not stable_frames or not stable_roots or not j['lastCardHitAfterDrag'] or
                  not j['firstCardMovedOnDrag'] or not j['scrollAfter']<j['scrollBefore']):
        raise ValueError('Normal route responsive/interaction regression at '+key+': '+str(observed))
    return observed


def pair(folder,case):
    before=case['before'];after=case['after'];w,h=case['size']
    height=610 if h/w>1.65 else 500
    width=round(w*height/h)
    pad=18;gap=18;bar=62
    img=Image.new('RGB',(width*2+2*pad+gap,height+bar+pad),'#F6F5F0')
    local=Path('/System/Library/Fonts/STHeiti Medium.ttc')
    fallback=Path(__file__).resolve().parents[1]/'Assets/Resources/Fonts/Rubik-Medium.ttf'
    f=ImageFont.truetype(str(local if local.is_file() else fallback),18)
    info=ImageFont.truetype(str(local if local.is_file() else fallback),14)
    pen=ImageDraw.Draw(img)
    for i,v in enumerate([before,after]):
        x=pad+i*(width+gap)
        label=(['修复前','修复后'] if local.is_file() else ['Before','After'])[i]
        pen.text((x,8),label,font=f,fill='#283a30')
        text=f"{v['widthFraction']:.1%} width · {v['visible']} visible" if not local.is_file() else f"占宽 {v['widthFraction']:.1%} · 首屏 {v['visible']} 件"
        pen.text((x,34),text,font=info,fill='#526356')
        with Image.open(folder/v['screenshot']) as raw:
            img.paste(raw.convert('RGB').resize((width,height),Image.Resampling.LANCZOS),(x,bar))
    filename=f'{w}x{h}-comparison.webp'
    img.save(folder/filename,'WEBP',lossless=True)
    return filename


def main():
    p=argparse.ArgumentParser(description=__doc__)
    for kind in GROUPS:
        for side in ('before','after'):
            p.add_argument('--'+side+'-'+kind,required=True,type=Path)
    p.add_argument('--output',required=True,type=Path)
    a=p.parse_args()
    out=a.output.resolve();out.mkdir(parents=True,exist_ok=True)
    cases=[]
    for kind,sizes in GROUPS.items():
        for size in sizes:
            c=dict(source=kind,size=size)
            for side in ('before','after'):
                c[side]=inspect(getattr(a,side+'_'+kind),out,kind,size,side=='after')
            c['comparison']=pair(out,c);cases.append(c)
    (out/'report.json').write_text(json.dumps(dict(scope='Normal Bootstrap scaling; independent camera-free screen captures and native UGUI input.',
        flag='--library-tab-proof',layoutDensityOverridden=False,passed=True,viewportCount=len(cases),
        primaryRouteObservations=len(cases)*len(ROUTES),pageReturnCount=len(cases)*4,underlyingTabClicks=len(cases)*8,cases=cases),indent=2)+'\n')
    entries=[]
    for c in cases:
        w,h=c['size'];b,z=c['before'],c['after']
        entries.append(f'<tr><th>{w} × {h}</th><td>{"Game View" if c["source"]=="editor" else "Player"}</td>'
            f'<td>{b["realScale"]:g} → {z["realScale"]:g}</td><td>{b["widthFraction"]:.1%} → {z["widthFraction"]:.1%}</td>'
            f'<td>{b["visible"]} → {z["visible"]}</td><td>{z["dragCount"]} 次</td></tr>')
    options=''.join(f'<option value="{i}">{c["size"][0]} × {c["size"][1]}　{"Game View" if c["source"]=="editor" else "Player"}</option>' for i,c in enumerate(cases))
    main_case=cases[0]
    mb,ma=main_case['before'],main_case['after']
    html=f'''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>图库底栏返回 · 实屏对照</title><style>*{{box-sizing:border-box}}body{{margin:0;background:#f6f5f0;color:#253a2f;font:16px/1.55 system-ui,sans-serif}}main{{max-width:1080px;margin:auto;padding:clamp(16px,3vw,36px)}}h1{{font-size:clamp(25px,5vw,42px);margin:0}}h2{{margin:1.5rem 0 .5rem;font-size:21px}}p{{margin:.45rem 0}}.view{{display:flex;gap:1rem;align-items:center;flex-wrap:wrap;margin:1rem 0}}select{{font:inherit;padding:5px 8px}}.pair{{display:grid;grid-template-columns:1fr 1fr;gap:12px}}figure{{margin:0;background:#e8e9e1;text-align:center;padding:.6rem}}figcaption{{font-weight:650;margin-bottom:.4rem}}img{{display:block;max-width:100%;width:auto;max-height:60vh;margin:auto}}a{{color:#286043}}table{{border-collapse:collapse;width:100%;white-space:nowrap}}.scroll{{overflow:auto}}th,td{{padding:.5rem;border-bottom:1px solid #d5dacf;text-align:left}}small{{color:#536357}}</style>
<main><h1>图库底栏返回 · 实屏对照</h1><p>在复现反馈的 2160 × 4680 Game View 中，图库占宽从 {mb["widthFraction"]:.1%} 提升到 {ma["widthFraction"]:.0%}，首屏作品从 {mb["visible"]} 件恢复为 {ma["visible"]} 件。</p>
<div class="view"><label>物理视口 <select id="view">{options}</select></label><span id="stats"></span></div>
<div class="pair"><figure><figcaption>修复前</figcaption><a id="before"><img id="beforeImg" alt="修复前游戏实屏"></a></figure>
<figure><figcaption>修复后</figcaption><a id="after"><img id="afterImg" alt="修复后游戏实屏"></a></figure></div>
<p><small>点图查看原始 PNG。首屏件数包括局部可见卡片。图库、每日、收藏均走正式 Bootstrap 路由。</small></p>
<h2>九种物理视口</h2><div class="scroll"><table><thead><tr><th>分辨率</th><th>运行环境</th><th>Canvas 倍率</th><th>图库占宽</th><th>首屏件数</th><th>滑至末件</th></tr></thead><tbody>{''.join(entries)}</tbody></table></div>
<p>每个尺寸从图库进入每日或收藏，各返回两次。四次返回与初始图库的完整 PNG 字节一致；每次页面稳定后的连续帧没有重建 Canvas。真实指针手势均可滚动至第 14 件并命中卡片。</p>
<p><a id="trace">当前尺寸的实际测量和点击路线</a>　<a href="report.json">全部数据</a></p>
<script>const cases={json.dumps(cases)};const select=document.querySelector('#view');function show(){{const c=cases[Number(select.value)];for(const key of ['before','after']){{document.querySelector('#'+key).href=c[key].screenshot;document.querySelector('#'+key+'Img').src=c[key].screenshot}}document.querySelector('#stats').textContent='首屏 '+c.before.visible+' → '+c.after.visible+' 件';document.querySelector('#trace').href=c.after.file}}select.onchange=show;show()</script></main></html>'''
    (out/'index.html').write_text(html)
    print(f'{len(cases)} normal-density viewports passed; four stable tab returns each.')
if __name__=='__main__':main()
