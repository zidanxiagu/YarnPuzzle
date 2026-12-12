#!/usr/bin/env python3
"""Measure genuine Bootstrap before/stage/after captures against the pinned design. All masks depend on the reference only."""
import argparse
import json
from pathlib import Path
import shutil

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from VerifyApprovedWarmUI import PROJECT, LOCK, LOCK_SHA256, baseline_errors, inspect_case, sha
from ReviewApprovedWarmGallery import physical_box

ARCHIVE=PROJECT/"Acceptance/2026-12-12/weave-collection-alignment"
PREVIOUS=ARCHIVE.parent/"warm-game-complete/actual"
PAGES=("weave","collection")
LABELS={"full":"整页","mast":"顶部导航","title":"页面标题","progress":"针数和进度条","progress-text":"针数文字","progress-meter":"进度轨道","progress-fill":"已织进度填充","spool-title":"线轴标题","selection-text":"选中提示","ongoing-control":"进行中按钮","done-control":"已完成按钮","frame":"画板外框及内边距","board":"画板整体",
        "ground":"板内底色","art":"作品可视针脚","neutral":"低彩度针脚","colored":"彩色针脚","spools":"线轴区整体","spool-heading":"线轴标题与提示",
        "spool-images":"六枚线轴图形","spool-numbers":"六枚编号区域","spool-glyphs":"编号中心字形","selected-ring":"4号选中外环",
        "segment":"收藏切换控件","counter":"完成数量","card":"整张作品卡","card-frame":"卡片边框和留白","mat":"卡片图垫底色",
        "camera":"相机图案","caption":"卡片文字区","art-title":"作品标题","category":"类型","detail-link":"打开作品",
        "browse":"浏览图库按钮","footer":"底栏"}
BASIS={'weave':['full','mast','title','progress','progress-text','progress-meter','progress-fill','frame','board','ground','art','neutral','colored','spools','spool-heading','spool-title','selection-text','spool-images','spool-numbers','spool-glyphs','selected-ring'],
       'collection':['full','mast','title','segment','ongoing-control','done-control','counter','card','card-frame','mat','camera','caption','art-title','category','detail-link','browse','footer']}
STAGES={"before":"替换前","stage1":"编织第一阶段","before-figures":"编号更新前","final":"本轮最终实屏"}

def load(path):
    return json.loads(path.read_text())

def write(path,value):
    path.write_text(json.dumps(value,ensure_ascii=False,indent=2)+"\n")

def box_for(nodes,name,w,h):
    x,y,x2,y2=physical_box(nodes[name]['box'],2)
    return (max(0,x),max(0,y),min(w,x2),min(h,y2))

def region_masks(page,golden,nodes):
    h,w=golden.shape[:2]
    def region(name):
        result=np.zeros((h,w),dtype=bool)
        x,y,x2,y2=box_for(nodes,name,w,h)
        result[y:y2,x:x2]=True
        return result
    regions={"full":np.ones((h,w),dtype=bool),"mast":region("mast"),"title":region("title")}
    mat=np.all(golden[:,:,:3] == (246,246,242),axis=2)
    ink=region("img") & ~mat
    if page=="collection":
        regions.update(segment=region("segment"),counter=region("pieces-count"),card=region("widecard"),
            mat=region("piece-mat") & ~ink,camera=ink,caption=region("widecopy"),category=region("span"),
            browse=region("secondary"),footer=region("footer"))
        regions['ongoing-control']=region("button")
        regions['done-control']=region("button:2")
        regions['card-frame']=region("widecard") & ~(region("piece-mat")|region("widecopy"))
        regions['art-title']=region("h2")
        regions['detail-link']=region("inline")
        return regions
    regions.update(progress=region("weave-track"),frame=region("board-frame") & ~region("board"),board=region("board"),
        ground=region("board") & ~ink,art=ink,spools=region("spool-tray"))
    regions['progress-text']=region("span")
    regions['progress-meter']=region("meter")
    regions['progress-fill']=region("b")
    regions['spool-title']=region("h2")
    regions['selection-text']=region("selection")
    regions['spool-heading']=region("spool-head")
    chroma=np.ptp(golden[:,:,:3],axis=2)
    regions['colored']=ink & (chroma>28)
    regions['neutral']=ink & (chroma<=28)
    bodies=np.zeros((h,w),dtype=bool);numbers=np.zeros_like(bodies);glyphs=np.zeros_like(bodies)
    yy,xx=np.ogrid[:h,:w]
    for i in range(6):
        number = region("spool-number"+(f":{i+1}" if i else ""))
        number_box=nodes["spool-number"+(f":{i+1}" if i else "")]['box']
        # Text is black/white over a flat yarn badge. Restrict to the central 65% of the badge radius
        # to exclude its outer edge. Infer the design's fill from an adjacent inner patch, subject to AA.
        x,y,bw,bh=number_box
        cx,cy=2*(x+bw/2),2*(y+bh/2)
        center=(np.square((xx+.5-cx)/bw)+np.square((yy+.5-cy)/bh))<.65**2
        badge=golden[int(cy),int(cx-bw*.75),:3]
        letter=number & center & np.any(golden[:,:,:3]!=badge, axis=2)
        image=region("img:"+str(i+2))
        regions["spool-"+str(i+1)]=image
        regions["number-"+str(i+1)]=number
        bodies|=image;numbers|=number;glyphs|=letter
    regions['spool-images'],regions['spool-numbers'],regions['spool-glyphs']=bodies,numbers,glyphs
    x,y,bw,bh=nodes["spool-material:4"]["box"]
    cx,cy=2*(x+bw/2),2*(y+bh/2)
    radius=np.sqrt(np.square((xx+.5-cx)/bw)+np.square((yy+.5-cy)/bh))
    # CSS outline is an inset 2 logical pixels. Include the physical edge antialiasing pixel on each side.
    regions['selected-ring']=(radius>=1-5/min(bw,bh)) & (radius<=1+1/min(bw,bh))
    return regions

def measurements(gold,actual,regions):
    delta=np.abs(gold.astype(np.int16)-actual.astype(np.int16))
    peak=delta.max(axis=2)
    peak_rgb=delta[:,:,:3].max(axis=2)
    alpha=delta[:,:,3]
    total_rgb=delta[:,:,:3].sum(axis=2,dtype=np.int16)
    out={}
    for key,mask in regions.items():
        px=int(np.count_nonzero(mask)); v=peak[mask]
        yy,xx=np.nonzero(mask)
        if not px: raise ValueError('Empty mask '+key)
        exact=px-int(np.count_nonzero(v))
        rgb_same=int(np.count_nonzero(total_rgb[mask]==0))
        # Keep integer numerators so cross-viewport aggregate values are pixel weighted and reproducible.
        out[key]={"pixels":px,"equalRGBA":exact,"equalRGB":rgb_same,"sumRGBDelta":int(total_rgb[mask].sum()),
              "equalAlpha":int(np.count_nonzero(alpha[mask]==0)),"sumAlphaDelta":int(alpha[mask].sum()),
              "significantRGB":int(np.count_nonzero(peak_rgb[mask]>=16)),"significant":int(np.count_nonzero(v>=16)),"maxDelta":int(v.max()),"maeRGB":float(total_rgb[mask].mean()/3),
              "bounds":[int(xx.min()),int(yy.min()),int(xx.max())+1,int(yy.max())+1]}
    return out

def total(cases):
    out={}
    for case in cases:
        for key,mask in case["regions"].items():
            row=out.setdefault(case['page']+':'+key,dict.fromkeys(['pixels','equalRGBA','equalRGB','equalAlpha','sumRGBDelta','sumAlphaDelta','significantRGB','significant','maxDelta'],0))
            for name in ['pixels','equalRGBA','equalRGB','equalAlpha','sumRGBDelta','sumAlphaDelta','significantRGB','significant']:row[name]+=mask[name]
            row['maxDelta']=max(row['maxDelta'],mask['maxDelta'])
    for row in out.values():
        row['exactPct']=100*row['equalRGBA']/row['pixels'];row['exactRGBPct']=100*row['equalRGB']/row['pixels'];row['maeRGB']=row['sumRGBDelta']/row['pixels']/3
        row['significantPct']=100*row['significant']/row['pixels']
    return out

def collect(stage,source,archive):
    spec=load(LOCK);problems=baseline_errors(spec,PROJECT)
    if sha(LOCK)!=LOCK_SHA256 or problems:raise ValueError('Golden lock changed: '+str(problems))
    layout=load(LOCK.with_name("layout.json"))
    dest=archive/stage;dest.mkdir(parents=True,exist_ok=True)
    (archive/'reference').mkdir(exist_ok=True)
    cases=[]
    for page in (('weave',) if stage=='stage1' else PAGES):
        for view in spec["viewports"]:
            w=view['width'];id=f'{page}-{w}';file=id+'.png';actual=source/file;meta=source/(id+'.json')
            case=inspect_case(spec,PROJECT,source,dest,page,view)
            err=[k for k in case['errors'] if k!='pixels differ']
            if err:raise ValueError(f'{id} invalid provenance: {err}')
            ref=PROJECT/spec['screens'][id]['path'];state=load(meta)
            shutil.copy2(ref,archive/'reference'/ref.name);shutil.copy2(actual,dest/file);shutil.copy2(meta,dest/meta.name)
            with Image.open(ref) as im: gold=np.asarray(im.convert('RGBA'))
            with Image.open(actual) as im: native=np.asarray(im.convert('RGBA'))
            reg=region_masks(page,gold,layout["screens"][id]['nodes'])
            metric=measurements(gold,native,reg)
            cases.append({'id':id,'page':page,'width':w,'height':view['height'],'regions':metric,'frameSha256':sha(actual),
                'buildGUID':state['buildGUID'],'reference':'reference/'+ref.name,'actual':stage+'/'+file,
                'delta':stage+'/'+case['difference'] if case.get('difference') else None})
    if len({case['buildGUID'] for case in cases})!=1:
        raise ValueError("Mixed player builds in one stage")
    report={'stage':stage,'referenceLock':LOCK_SHA256,'cases':cases,'summary':total(cases)}
    write(dest/'metrics.json',report)
    return report

def comparison_sheets(archive,reports):
    if 'final' not in reports:
        return
    font_path=Path('/System/Library/Fonts/Hiragino Sans GB.ttc')
    font=ImageFont.truetype(str(font_path),18) if font_path.exists() else ImageFont.load_default()
    for page,caption in [('weave','编织'),('collection','收藏')]:
        sheet=Image.new('RGB',(1160,1228),'#f4f5ee'); draw=ImageDraw.Draw(sheet)
        cases=[c for c in reports['final']['cases'] if c['page']==page]
        for col,case in enumerate(cases):
            x=col*232
            draw.text((x+7,6),caption+'  '+str(case['width'])+'×'+str(case['height']),font=font,fill='#25352a')
            prior=next(r for r in reports['before']['cases'] if r['id']==case['id'])
            for index,(label,source) in enumerate([('原确认图',case['reference']),('替换前',prior['actual']),('本轮实屏',case['actual'])]):
                y=31+index*396
                draw.text((x+7,y),label,font=font,fill='#345440')
                with Image.open(archive/source) as im:
                    thumb=im.convert('RGB');thumb.thumbnail((216,357),Image.Resampling.LANCZOS)
                sheet.paste(thumb,(x+(232-thumb.width)//2,y+27))
        sheet.save(archive/(page+'-five.png'))
    regions=[('weave','spools','线轴与编号'),('weave','art','向日葵针脚'),('collection','camera','相机图案'),('collection','segment','收藏切换控件')]
    sheet=Image.new('RGB',(1098,816),'#f4f5ee'); draw=ImageDraw.Draw(sheet)
    for col,stage in enumerate(['reference','before','final']):
        caption={'reference':'原确认图','before':'替换前','final':'本轮实屏'}[stage]
        draw.text((col*366+8,8),caption+'  ·  390×844',font=font,fill='#24372a')
        for idx,(page,region,label) in enumerate(regions):
            case=next(c for c in reports['final' if stage=='reference' else stage]['cases'] if c['id']==page+'-390')
            y=(39,210,468,721)[idx]
            draw.text((col*366+8,y),label,font=font,fill='#345440')
            with Image.open(archive/case['reference' if stage=='reference' else 'actual']) as im:
                thumb=im.crop(case['regions'][region]['bounds']).convert('RGB');thumb.thumbnail((352,213),Image.Resampling.LANCZOS)
            sheet.paste(thumb,(col*366+(366-thumb.width)//2,y+25))
    sheet.save(archive/'details-390.png')
    if 'before-figures' in reports:
        sheet=Image.new('RGB',(784,476),'#f4f5ee');draw=ImageDraw.Draw(sheet)
        draw.text((12,6),'390×844 · 六枚编号 · 原生像素放大两倍',font=font,fill='#24372a')
        for row,stage in enumerate(('reference','before','before-figures','final')):
            rec=next(r for r in reports['final' if stage=='reference' else stage]['cases'] if r['id']=='weave-390')
            y=35+row*109
            label={'reference':'原确认图','before':'替换前','before-figures':'编号更新前','final':'最终实屏'}[stage]
            draw.text((12,y+38),label,font=font,fill='#345440')
            with Image.open(archive/rec['reference' if stage=='reference' else 'actual']) as frame:
                for n in range(1,7):
                    crop=frame.crop(rec['regions']['number-'+str(n)]['bounds']).convert('RGB')
                    crop=crop.resize((crop.width*2,crop.height*2),Image.Resampling.NEAREST)
                    sheet.paste(crop,(117+(n-1)*110,y+4))
        sheet.save(archive/'numbers-390.png')


def record_journey(archive,source,actual):
    dest=archive/'final'; flowdir=dest/'interactions';flowdir.mkdir(exist_ok=True)
    result=load(dest/'metrics.json');guid=result['cases'][0]['buildGUID'];checks=[];hashes=[]
    from ReviewWarmGame import EXPECTED_CHECKS
    for view in load(LOCK)['viewports']:
        file=f"flow-{view['width']}.json";flow=load(source/file)
        passed={c['id'] for c in flow['checks'] if c['passed']}
        if (flow['buildGUID']!=guid or flow['scene']!='Bootstrap' or len(passed)!=len(flow['checks'])
                or not EXPECTED_CHECKS.issubset(passed) or flow['logicalWidth']!=view['width']):
            raise ValueError(f"Independent interaction failure: {file}")
        shutil.copy2(source/file,flowdir/file)
        checks.append({'width':view['width'],'checks':len(flow['checks']),'passed':len(passed),'file':'interactions/'+file})
    for case in result['cases']:
        name=case['id']+'.png';normal_sha=sha(actual/name);repeat_sha=sha(source/name)
        sidecar=load(source/(case['id']+'.json'))
        if sidecar['buildGUID']!=guid or sidecar['sha256']!=repeat_sha or sidecar['referenceOverlayVisible']:
            raise ValueError('Independent data changed: '+case['id'])
        hashes.append({'id':case['id'],'ordinaryCaptureSHA256':normal_sha,'eventSystemJourneySHA256':repeat_sha,'samePNG':normal_sha==repeat_sha})
    write(dest/'journey.json',{'buildGUID':guid,'checks':checks,'cases':hashes})


def compare_figure_candidate(archive):
    prior=archive/'before-figures';current=archive/'final';layout=load(LOCK.with_name('layout.json'))
    if not (prior/'metrics.json').is_file():return
    cases=[]
    for c in load(current/'metrics.json')['cases']:
        name=c['id']+'.png'
        with Image.open(prior/name) as im:old=np.asarray(im.convert('RGBA'))
        with Image.open(current/name) as im:new=np.asarray(im.convert('RGBA'))
        with Image.open(archive/c['reference']) as im:gold=np.asarray(im.convert('RGBA'))
        masks={'full':np.ones(old.shape[:2],dtype=bool)}
        if c['page']=='weave':
            nodes=layout['screens'][c['id']]['nodes']
            partition=region_masks('weave',gold,nodes)
            badges,ring=partition['spool-numbers'],partition['selected-ring']
            material=np.zeros_like(badges)
            x,y,x2,y2=box_for(nodes,'spool-material:4',old.shape[1],old.shape[0])
            material[y:y2,x:x2]=True
            material_edge=np.zeros_like(badges)
            material_edge[max(y-1,0):min(old.shape[0],y2+1),max(x-1,0):min(old.shape[1],x2+1)]=True
            masks.update(numberBadges=badges,selectedRingBand=ring,selectedMaterial=material,
                         outsideBadges=~badges,outsideBadgesAndRing=~(badges|ring),
                         outsideBadgesAndSelectedMaterial=~(badges|material),outsideBadgesAndMaterialOnePixel=~(badges|material_edge))
        cases.append({'id':c['id'],'previousPNG':sha(prior/name),'finalPNG':sha(current/name),
            'againstPrevious':measurements(old,new,masks)})
    write(current/'figure-regression.json',{'cases':cases})


def write_summary(archive,reports):
    if 'final' not in reports:return
    old,new=reports['before']['summary'],reports['final']['summary']
    cases=reports['final']['cases'];by_id={c['id']:c for c in reports['before']['cases']}
    exact=sum(c['regions']['full']['pixels']==c['regions']['full']['equalRGBA'] for c in cases)
    improved=sum(c['regions']['full']['maeRGB']<by_id[c['id']]['regions']['full']['maeRGB'] for c in cases)
    lines=[f"已核对 {len(cases)} 张独立 Unity 实屏的尺寸、存档状态和构建来源。RGB 平均色差下降 {improved}/{len(cases)}，整页 RGBA 完全相同 {exact}/{len(cases)}。",
        '', '|五屏加权区域|严格相同率，前 → 后|RGB 平均色差，前 → 后|显著差异占比，前 → 后|','|---|---:|---:|---:|']
    rows=[('weave:full','编织整页'),('weave:art','可见针脚'),('weave:frame','画板外框'),('weave:spool-images','线轴图形'),
          ('weave:spool-numbers','六枚编号'),('weave:spool-glyphs','编号中心字形'),('weave:selected-ring','选中环'),
          ('weave:progress-meter','进度轨道'),('collection:full','收藏整页'),('collection:camera','相机图案'),
          ('collection:card','整张收藏卡'),('collection:segment','收藏分组'),('collection:art-title','相机标题'),('collection:browse','Browse 按钮')]
    for key,label in rows:
        a,b=old[key],new[key]
        lines.append(f"|{label}|{a['exactPct']:.2f}% → {b['exactPct']:.2f}%|{a['maeRGB']:.3f} → {b['maeRGB']:.3f}|{a['significantPct']:.2f}% → {b['significantPct']:.2f}%|")
    if 'stage1' in reports:
        lines+=['',f"进度轨道的平均色差从第一阶段的 {reports['stage1']['summary']['weave:progress-meter']['maeRGB']:.3f} 降至 {new['weave:progress-meter']['maeRGB']:.3f}。"]
    diff=archive/'final/figure-regression.json'
    if 'before-figures' in reports and diff.exists():
        ds=load(diff)['cases'];g=reports['before-figures']['summary']
        outside=sum(r['againstPrevious']['outsideBadges']['pixels']-r['againstPrevious']['outsideBadges']['equalRGBA'] for r in ds if 'outsideBadges' in r['againstPrevious'])
        outer=sum(r['againstPrevious']['outsideBadgesAndSelectedMaterial']['pixels']-r['againstPrevious']['outsideBadgesAndSelectedMaterial']['equalRGBA']
                  for r in ds if 'outsideBadgesAndSelectedMaterial' in r['againstPrevious'])
        ring=sum(r['againstPrevious']['selectedRingBand']['pixels']-r['againstPrevious']['selectedRingBand']['equalRGBA']
                 for r in ds if 'selectedRingBand' in r['againstPrevious'])
        beyond=sum(r['againstPrevious']['outsideBadgesAndMaterialOnePixel']['pixels']-r['againstPrevious']['outsideBadgesAndMaterialOnePixel']['equalRGBA']
                   for r in ds if 'outsideBadgesAndMaterialOnePixel' in r['againstPrevious'])
        coll=[r for r in ds if r['id'].startswith('collection-')]
        lines+=['',f"从编号更新前到最终构建，六枚徽章的平均色差由 {g['weave:spool-numbers']['maeRGB']:.3f} 变为 {new['weave:spool-numbers']['maeRGB']:.3f}，字形掩膜由 {g['weave:spool-glyphs']['maeRGB']:.3f} 变为 {new['weave:spool-glyphs']['maeRGB']:.3f}。五种编织画面的编号矩形外共 {outside:,} 像素变化，其中 {ring:,} 个在选中环边带。选中素材框以外的 {outer:,} 个变化像素中，有 {outer-beyond:,} 个在紧邻的一物理像素边带，边带外余 {beyond:,} 个。收藏 PNG 字节相同 {sum(r['previousPNG']==r['finalPNG'] for r in coll)}/{len(coll)}。[两次候选直接比较](final/figure-regression.json) · [六枚编号放大图](numbers-390.png)"]
    lines+=['','|原生逻辑视口|编织整页 RGB 色差，前 → 后|收藏整页 RGB 色差，前 → 后|','|---|---:|---:|']
    for view in load(LOCK)['viewports']:
        cells=[]
        for pg in PAGES:
            id=f"{pg}-{view['width']}";c=next(c for c in cases if c['id']==id)
            cells.append(f"{by_id[id]['regions']['full']['maeRGB']:.3f} → {c['regions']['full']['maeRGB']:.3f}")
        lines.append(f"|{view['width']}×{view['height']}|"+'|'.join(cells)+'|')
    shared=archive/'shared/regression.json'
    if shared.exists():
        checks=load(shared)['cases'];gallery=[r for r in checks if r['id'].startswith('library-')];daily=[r for r in checks if r['id'].startswith('daily-')]
        outside=sum(r['finalAgainstOriginal']['outsideBrowse']['pixels']-r['finalAgainstOriginal']['outsideBrowse']['equalRGBA'] for r in daily)
        de=lambda key:sum(r[key]['borderBand']['sumRGBDelta'] for r in daily)/sum(r[key]['borderBand']['pixels'] for r in daily)/3
        lines+=['',f"图库 PNG 与上一轮游戏字节相同 {sum(r['originalSha256']==r['finalSha256'] for r in gallery)}/{len(gallery)}。每日页 Browse 按钮以外变化 {outside:,} 像素。按钮四物理像素边带的平均色差从 {de('originalAgainstDesign'):.3f} 变为 {de('finalAgainstDesign'):.3f}。[共享界面回归](shared/regression.json)"]
    journey=archive/'final/journey.json'
    if journey.exists():
        j=load(journey)
        if j['buildGUID']==cases[0]['buildGUID']:
            checks=j['checks'];matched=sum(r['samePNG'] for r in j['cases'])
            lines+=['',f"独立主流程交互通过 {sum(r['passed'] for r in checks)}/{sum(r['checks'] for r in checks)}。两次独立游戏进程的原始 PNG 字节相同 {matched}/{len(j['cases'])}。[主流程和复拍](final/journey.json)"]
    lines+=['','本机预览使用 macOS 已安装的 Baskerville，采集窗口四侧安全区均为零。',
        '', '[阶段一原生数据](stage1/metrics.json) · [最终原生数据](final/metrics.json) · [离线交互检查](browser-check.json)']
    links=[(url,name) for url,name in [('stitches/verification.json','针脚玩法'),('spool-supply/verification.json','线轴耗线与恢复'),('thumbnail/verification.json','缩略图状态')] if (archive/url).is_file()]
    if links:lines+=['',' · '.join(f'[{label}]({url})' for url,label in links)]
    template=(Path(__file__).parent/'Templates/WeaveCollectionReadme.md').read_text()
    (archive/'README.md').write_text(template.replace('{{MEASUREMENTS}}','\n'.join(lines)))


def render(archive):
    reports={stage:load(archive/stage/'metrics.json') for stage in STAGES if (archive/stage/'metrics.json').is_file()}
    result={'stages':reports,'referenceLock':LOCK_SHA256}
    write(archive/'result.json',result)
    template=(Path(__file__).parent/'Templates/WeaveCollectionComparison.html').read_text()
    for token,obj in [('__REPORT__',result),('__LABELS__',LABELS),('__BASIS__',BASIS),('__STAGES__',STAGES)]:
        template=template.replace(token,json.dumps(obj,ensure_ascii=False,separators=(',',':')))
    if 'final' in reports:
        links='<p><a href="weave-five.png">编织五屏并排</a> · <a href="collection-five.png">收藏五屏并排</a> · <a href="details-390.png">390 局部对照</a> · <a href="shared/regression.json">图库和每日回归</a></p>'
        if 'before-figures' in reports:
            links=links.replace(' · <a href="shared/regression.json">',' · <a href="numbers-390.png">六枚编号放大图</a> · <a href="shared/regression.json">')
        template=template.replace('<p id="sources"></p>',links+'<p id="sources"></p>')
    (archive/'index.html').write_text(template)
    comparison_sheets(archive,reports)
    write_summary(archive,reports)


def check_shared(source,archive):
    spec=load(LOCK);layout=load(LOCK.with_name('layout.json')); rows=[]
    out=archive/'shared';out.mkdir(exist_ok=True)
    for view in spec['viewports']:
        for page in ('library','daily'):
            id=f"{page}-{view['width']}";name=id+'.png'
            ref=PROJECT/spec['screens'][id]['path'];new=source/name;old=PREVIOUS/name
            frame=load(source/(id+'.json'))
            if frame['sha256']!=sha(new) or frame['page']!=page or frame['referenceOverlayVisible'] or frame['scene']!='Bootstrap':
                raise ValueError('Invalid shared capture '+id)
            row={'id':id,'originalSha256':sha(old),'finalSha256':sha(new),'buildGUID':frame['buildGUID']}
            with Image.open(ref) as im:a=np.asarray(im.convert('RGBA'))
            with Image.open(old) as im:b=np.asarray(im.convert('RGBA'))
            with Image.open(new) as im:c=np.asarray(im.convert('RGBA'))
            h,w=a.shape[:2]
            masks={'full':np.ones((h,w),dtype=bool)}
            if page=='daily':
                x,y,x2,y2=box_for(layout['screens'][id]['nodes'],'secondary',w,h)
                crop=(x,y,x2,y2)
                browse=np.zeros((h,w),dtype=bool);browse[y:y2,x:x2]=True
                border=browse.copy();border[y+4:y2-4,x+4:x2-4]=False
                masks.update(browse=browse,borderBand=border,outsideBrowse=~browse)
                if id.endswith('-390'):
                    previews=[]
                    for img in (a,b,c):
                        previews.append(Image.fromarray(img).crop(crop).convert('RGB'))
                    sheet=Image.new('RGB',(x2-x,3*(y2-y)+12),'#f4f5ef')
                    for n,im in enumerate(previews):sheet.paste(im,(0,n*(y2-y+6)))
                    sheet.save(out/'daily-browse-390.png')
            row['originalAgainstDesign']=measurements(a,b,masks)
            row['finalAgainstDesign']=measurements(a,c,masks)
            row['finalAgainstOriginal']=measurements(b,c,masks)
            rows.append(row)
    write(out/'regression.json',{'cases':rows,'dailyBorderBand':'Outermost four physical pixels of the measured Browse button rectangle'})


def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--stage',choices=STAGES,required=True)
    p.add_argument('--actual',type=Path);p.add_argument('--output',type=Path,default=ARCHIVE)
    p.add_argument("--journey",type=Path,help="Independent --warm-game-review run from the same final player")
    args=p.parse_args()
    if args.actual is None and args.stage!='before':p.error('a native --actual capture directory is required')
    r=collect(args.stage,args.actual or PREVIOUS,args.output)
    if args.stage=='final':
        check_shared(args.actual,args.output)
        compare_figure_candidate(args.output)
        if args.journey is not None: record_journey(args.output,args.journey,args.actual)
    render(args.output)
    for id in ('weave:full','weave:frame','weave:ground','weave:art','weave:spool-images','weave:spool-numbers','weave:selected-ring','collection:full','collection:camera','collection:mat','collection:card-frame','collection:segment'):
        if id in r['summary']:
            s=r['summary'][id];print(f"{id:25s} exact {s['exactPct']:6.2f}% MAE {s['maeRGB']:7.3f} significant {s['significantPct']:6.2f}%")

if __name__=="__main__":main()
