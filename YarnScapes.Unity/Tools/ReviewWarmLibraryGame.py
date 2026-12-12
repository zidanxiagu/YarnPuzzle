#!/usr/bin/env python3
"""Create a portable offline visual and interaction review from a fresh production Bootstrap library capture."""
import argparse
import json
from pathlib import Path
import shutil

from PIL import Image, ImageDraw, ImageFont

from ReviewApprovedWarmGallery import physical_box
from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, compare_pixels, inspect_case, sha

REGIONS = [('full','整页'),('heading','图库标题'),('categories','分类栏'),('hero','续玩区域'),
           ('card','首张作品卡'),('nav','底部导航'),('icons','三个导航图标')]


def crop_group(image, boxes):
    chunks = [image.crop(b).convert('RGBA') for b in boxes]
    if len(chunks)==1:
        return chunks[0]
    strip = Image.new('RGBA',(sum(t.width for t in chunks),max(t.height for t in chunks)),(255,255,255,255))
    x=0
    for t in chunks:
        strip.paste(t,(x,0))
        x+=t.width
    return strip


def preview_pair(folder, key, reference, actual, width, height):
    # Overview copies use one pixel per logical unit. All metrics and downloadable captures use the native @2x files.
    pad, gap, bar = 15, 12, 44
    sheet = Image.new('RGB',(width*2+gap+pad*2,height+bar+pad),'#f4f4ed')
    visual=ImageDraw.Draw(sheet)
    local=Path('/System/Library/Fonts/STHeiti Medium.ttc')
    font=ImageFont.truetype(str(local if local.is_file() else PROJECT/'Assets/Resources/Fonts/Rubik-Medium.ttf'),18)
    labels=('确认稿','正式游戏实屏') if local.is_file() else ('Approved','Bootstrap Player')
    for i,f in enumerate((reference,actual)):
        x=pad+i*(width+gap)
        visual.text((x,13),labels[i],font=font,fill='#293c31')
        with Image.open(f) as frame:
            sheet.paste(frame.convert('RGB').resize((width,height),Image.Resampling.LANCZOS),(x,bar))
    sheet.save(folder/(key+'-comparison.webp'),'WEBP',lossless=True)


def make(folder):
    if sha(LOCK)!=LOCK_SHA256:
        raise ValueError('Reference lock changed')
    spec=json.loads(LOCK.read_text())
    issues=baseline_errors(spec,PROJECT)
    if issues: raise ValueError(issues)
    layout=json.loads((LOCK.parent/'layout.json').read_text())
    media=folder/'comparison'; media.mkdir(exist_ok=True)
    data=[]; builds=set()
    for view in spec['viewports']:
        w,h=view['width'],view['height']; name=f'library-{w}'
        actual=folder/'actual'/(name+'.png')
        meta=json.loads(actual.with_suffix('.json').read_text())
        interactions=json.loads((folder/'actual'/(name+'.interactions.json')).read_text())
        builds.add(meta.get('buildGUID'))
        if meta.get('developmentBuild') or not meta.get('localFontPreviewBuild') or not interactions.get('localFontPreview'):
            raise ValueError(f'{name}: expected an explicit local-font preview without a development watermark')
        if interactions['regularFont']!='macOS CoreText / Baskerville' or interactions['boldFont']!='macOS CoreText / Baskerville-SemiBold':
            raise ValueError(f'{name}: the two installed preview typefaces were not used')
        if not meta['state'].get('nativeHeadingLayers') or meta['state'].get('libraryRoot')!='WarmLibraryCanvas':
            raise ValueError(f'{name}: no native title layers on the live gallery')
        full=inspect_case(spec,PROJECT,folder/'actual',media,'library',view)
        full['errors']=[x for x in full['errors'] if x!='pixels differ']
        if full['errors']: raise ValueError(f'{name} metadata: {full["errors"]}')
        if meta['buildGUID']!=interactions['buildGUID'] or not interactions['rootVisible']:
            raise ValueError(f'{name}: interaction report from different runtime')
        reference=PROJECT/spec['screens'][name]['path']
        golden_name=name+'-reference'+reference.suffix
        shutil.copy2(reference,media/golden_name)
        preview_pair(folder,name,reference,actual,w,h)
        nodes=layout['screens'][name]['nodes']; d=spec['dpr']
        sections={key:[physical_box(nodes[css]['box'],d)] for key,css in [('heading','title'),('categories','filters'),
                  ('hero','hero'),('card','piece-card'),('nav','footer')]}
        sections['icons']=[physical_box(nodes[node]['box'],d) for node in ('nav-art','nav-art:2','nav-art:3')]
        regions={}
        common=dict(pixels=full['pixels'],differentPixels=full['differentPixels'],maxChannelDelta=full['maxChannelDelta'])
        regions['full']=dict(reference='comparison/'+golden_name,actual='actual/'+actual.name,
            diff='comparison/'+full['difference'] if full.get('difference') else None,**common)
        with Image.open(reference) as ref,Image.open(actual) as rendered:
            for key,boxes in sections.items():
                a,b=crop_group(ref,boxes),crop_group(rendered,boxes)
                rel=name+'-'+key
                a.save(media/(rel+'-reference.png')); b.save(media/(rel+'-game.png'))
                comparison=compare_pixels(a,b,media/(rel+'-diff.png'))
                regions[key]=dict(reference='comparison/'+rel+'-reference.png',actual='comparison/'+rel+'-game.png',
                   diff='comparison/'+comparison['difference'] if comparison.get('difference') else None,
                   pixels=comparison['pixels'],differentPixels=comparison['differentPixels'],maxChannelDelta=comparison['maxChannelDelta'],
                   referenceBoxes=boxes)
        controls=interactions['checks']
        required={'bootstrap','catalog-order','settings-open','settings-return','daily','collection','resume','card-open','returned-to-library'}
        required.update('category-'+name for name in ['Animals','Nature','Objects','Mandala','All'])
        if h==668:required.update(['short-scroll','last-card-open','extra-category','exit-dialog','exit-cancel','completed-card','completed-return','hide-completed','restore-completed','restore-scroll'])
        if not required.issubset(c['id'] for c in controls):
            raise ValueError(f'{name}: incomplete interaction trace')
        data.append(dict(width=w,height=h,regions=regions,controls=controls,
                         fontRegular=interactions['regularFont'],fontBold=interactions['boldFont'],nativeMetadata='actual/'+actual.with_suffix('.json').name,
                         trace='actual/'+name+'.interactions.json'))
    if len(builds)!=1 or not all(builds):raise ValueError('Mixed or missing Unity build GUID')
    report=dict(scope='Bootstrap local-font preview macOS Player library, five DPR2 viewports. All crops use unmodified ScreenCapture PNGs.',
         buildGUID=builds.pop(),baselineSha256=LOCK_SHA256,views=data)
    (folder/'report.json').write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n')
    (folder/'index.html').write_text(html(data),encoding='utf-8')
    return data


def html(views):
    rows=[]; names=[v['width'] for v in views]
    keys=[k for k,_ in REGIONS]
    exact=sum(v['regions']['full']['differentPixels']==0 for v in views)
    checks=[c for v in views for c in v['controls']]
    passed=sum(c['passed'] for c in checks)
    for v in views:
        r=v['regions']['full']
        counts=[f'{v["regions"][k]["differentPixels"]:,}' for k in ('categories','icons')]
        rows.append(f'<tr><th>{v["width"]} × {v["height"]}</th><td>{r["differentPixels"]:,}</td><td>{r["differentPixels"]/r["pixels"]:.2%}</td>'
                    f'<td>{counts[0]}</td><td>{counts[1]}</td><td>{sum(c["passed"] for c in v["controls"])}/{len(v["controls"])}</td></tr>')
    short=next(v for v in views if v['height']==668)
    last=next(c for c in short['controls'] if c['id']=='short-scroll')
    states=''.join(f'<option value="{w}" {"selected" if w==390 else ""}>{w} × {v["height"]}</option>' for w,v in zip(names,views))
    tabs=''.join(f'<button type="button" data-key="{k}" aria-pressed="{"true" if k=="full" else "false"}">{title}</button>' for k,title in REGIONS)
    script_data=json.dumps({str(v['width']):v for v in views},ensure_ascii=False).replace('<','\\u003c')
    return f'''<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>图库 · 正式游戏实屏对照</title>
<style>*{{box-sizing:border-box}}body{{margin:0;background:#f6f5ef;color:#273c32;font:16px/1.5 system-ui,sans-serif}}main{{max-width:1320px;margin:auto;padding:clamp(16px,3vw,42px)}}h1{{margin:0;font-size:clamp(1.6rem,3.8vw,3rem);line-height:1.15}}h2{{font-size:1.2rem;margin:1.5rem 0 .5rem}}p{{margin:.5rem 0}}.status{{font-weight:700}}a{{color:#226445}}.chooser{{display:flex;gap:.6rem 1.2rem;align-items:center;flex-wrap:wrap;margin:1.5rem 0 .75rem}}select,button{{font:inherit}}select{{padding:.35rem .65rem}}.tabs{{display:flex;flex-wrap:wrap;gap:.25rem}}button{{border:1px solid #b5beb5;background:#fff;border-radius:5px;color:#273c32;padding:.28rem .6rem;cursor:pointer}}button[aria-pressed=true]{{background:#285b3e;color:white;border-color:#285b3e}}.triptych{{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:clamp(.35rem,1.6vw,1.3rem)}}figure{{margin:.45rem 0}}figcaption{{font-weight:700;margin-bottom:.35rem}}.art{{display:flex;justify-content:center;align-items:flex-start;padding:.35rem;background:#e8e8de;border:1px solid #d6d9cd;border-radius:4px;min-height:5rem}}.art img{{display:block;max-width:100%;max-height:66vh;width:auto;height:auto}}.art p{{padding:.5rem;text-align:center}}.scroll{{overflow:auto}}table{{border-collapse:collapse;width:100%;background:#fff;white-space:nowrap}}th,td{{padding:.55rem;text-align:right;border-bottom:1px solid #dee3d8}}th:first-child{{text-align:left}}.detail{{color:#48584f}}small{{font-size:.86em}}@media(max-width:640px){{main{{padding:14px}} .triptych{{gap:.3rem}}.art{{padding:0}}figcaption{{font-size:.8rem}}}}</style>
<main><h1>图库 · 正式游戏实屏对照</h1><p class="status">整页逐像素通过 {exact}/5　·　交互检查通过 {passed}/{len(checks)}</p>
<p>从 Bootstrap 启动正式图库，采用同一存档状态，以 2 倍像素密度采集五种视口。</p>
<div class="chooser"><label>屏幕 <select id="view">{states}</select></label><div class="tabs" aria-label="对比区域">{tabs}</div></div>
<p id="measure" class="detail"></p><div class="triptych"><figure><figcaption>确认稿</figcaption><div class="art"><a id="refLink"><img id="ref" alt="确认稿"></a></div></figure>
<figure><figcaption>游戏实屏</figcaption><div class="art"><a id="gameLink"><img id="game" alt="游戏实屏"></a></div></figure>
<figure><figcaption>像素差异 ×4</figcaption><div class="art"><a id="diffLink"><img id="diff" alt="像素差异"></a><p id="identical" hidden>全部像素一致</p></div></figure></div>
<p><small>点图查看原尺寸。差异图按通道放大四倍，黑色表示一致。图标局部仅拼接三个原始取样区域。</small></p>
<h2>五种视口</h2><div class="scroll"><table><thead><tr><th>逻辑视口</th><th>整页不同像素</th><th>差异占比</th><th>分类栏不同像素</th><th>三枚图标不同像素</th><th>交互通过</th></tr></thead><tbody>{''.join(rows)}</tbody></table></div>
<h2>运行记录</h2><p>核验分类筛选、作品列表、续玩、卡片、设置和底部导航。短屏滑动检查{'通过' if last['passed'] else '未通过'}。</p>
<p><a id="trace">所选尺寸交互记录</a>　<a id="meta">所选尺寸捕获信息</a>　<a href="report.json">完整测量数据</a></p><p id="font" class="detail"></p>
<script>const views={script_data};const labels={json.dumps(dict(REGIONS),ensure_ascii=False)};let key='full';const $=s=>document.getElementById(s);function show(){{const v=views[$('view').value],r=v.regions[key];$('measure').textContent=labels[key]+' · '+r.differentPixels.toLocaleString()+' / '+r.pixels.toLocaleString()+' 个像素不同 · 最大通道差 '+r.maxChannelDelta;for(const [id,value] of [['ref',r.reference],['game',r.actual],['diff',r.diff]]){{$(id+'Link').hidden=!value;if(value){{$(id).src=value;$(id+'Link').href=value}}}}$('identical').hidden=Boolean(r.diff);$('meta').href=v.nativeMetadata;$('trace').href=v.trace;$('font').textContent='标题字体 · '+v.fontRegular+' / '+v.fontBold;document.querySelectorAll('[data-key]').forEach(b=>b.setAttribute('aria-pressed',b.dataset.key===key))}}$('view').onchange=show;document.querySelectorAll('[data-key]').forEach(b=>b.onclick=()=>{{key=b.dataset.key;show()}});show();</script></main></html>'''


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('archive',type=Path,help='folder containing actual/ CaptureScreenshot PNG, sidecars and interaction traces')
    args=parser.parse_args()
    views=make(args.archive.resolve())
    print('Five captured Bootstrap viewports:',[(v['width'],v['regions']['full']['differentPixels']) for v in views])
