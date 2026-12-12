#!/usr/bin/env python3
"""Archive real before/after Bootstrap renders and native control geometry for the control and replay review."""
import argparse
import colorsys
import json
import math
from pathlib import Path
import shutil

import numpy as np
from PIL import Image, ImageDraw, ImageFont
from ReviewWarmGame import PAGES, EXPECTED_CHECKS
from VerifyApprovedWarmUI import PROJECT, LOCK, LOCK_SHA256, baseline_errors, sha

ARCHIVE=PROJECT/'Acceptance/2026-12-12/control-polish-replay'
VIEWPORTS=[(360,800),(376,668),(390,844),(576,768),(700,740)]
EXTRA={'gallery-settings-edge','daily-settings-edge','daily-settings-open','daily-settings-return',
       'collection-settings-edge','collection-settings-open','collection-settings-return','weave-settings-edge'}
CATEGORIES={'BrandYarn':'品牌图形','OpenSettings':'设置入口','GameSettings':'编织设置入口','SettingsIcon':'设置齿轮',
            'ContinueLast':'续玩主按钮','Category_All':'分类选中态','TabLibrary':'图库导航','TabDaily':'每日导航','TabMy':'收藏导航',
            'BrowseLibrary':'浏览图库按钮','MyCompleted':'已完成分组','MyInProgress':'进行中分组','OpenDailyCalendar':'日历入口',
            'Color_4':'选中线轴','Setting_Music':'音乐开关','Setting_Sound':'声音开关','GameMusic':'游戏音乐开关',
            'CompleteHome':'回图库按钮','NextArtwork':'下一作品','ReplayArtwork':'重新编织','DialogConfirm':'确认按钮','DialogCancel':'取消按钮',
            'StayHere':'留在游戏内','RetrySave':'重试保存','SettingsBack':'从设置返回','GameSettingsBack':'从编织设置返回'}
MATCH={'startup':['BrandYarn'],'library':['BrandYarn','SettingsIcon','OpenSettings','ContinueLast','Category_All','TabLibrary'],
       'daily':['BrandYarn','SettingsIcon','OpenSettings','BrowseLibrary','OpenDailyCalendar','TabDaily'],
       'calendar':['BrandYarn','SettingsIcon','OpenSettings','BrowseLibrary'],'collection':['BrandYarn','SettingsIcon','OpenSettings','MyInProgress','MyCompleted','BrowseLibrary','TabMy'],
       'weave':['SettingsIcon','GameSettings','Color_4'],'settings':['Setting_Music','Setting_Sound','SettingsBack'],
       'game-settings':['GameMusic','GameSettingsBack'],'complete':['SettingsIcon','OpenSettings','CompleteHome','NextArtwork','ReplayArtwork'],
       'finished-now':['SettingsIcon','OpenSettings','CompleteHome','NextArtwork','ReplayArtwork'],
       'exit-confirm':['DialogCancel','DialogConfirm'],'replay-confirm':['DialogCancel','DialogConfirm'],'save-error':['StayHere','RetrySave'],
       'unavailable':['DialogCancel']}
for pg in ('collection-empty','collection-ongoing'):MATCH[pg]=MATCH['collection']
STRAIGHT={'ContinueLast','BrowseLibrary','CompleteHome','NextArtwork','ReplayArtwork','DialogConfirm','DialogCancel','RetrySave','StayHere'}

def read(path):return json.loads(path.read_text())
def write(path,data):path.write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')

def measure_rectangles(source,meta):
    if source['captureSHA256']!=meta['sha256'] or source['page']!=meta['page'] or source['buildGUID']!=meta['buildGUID']:
        raise ValueError('Unmatched native bounds for '+meta['page'])
    found={}
    permitted=set(MATCH[meta['page']])
    for item in source['controls']:
        if item['id'] not in permitted and not (item['button'] and item['reachable']):continue
        xy=item['pixels'];box=[xy['x'],xy['y'],xy['width'],xy['height']]
        if not all(math.isfinite(v) for v in box) or box[2]<=0 or box[3]<=0:raise ValueError(item['id'])
        found[item['id']]={'rect':box,'hit':item['reachable'],'button':item['button']}
    return found

def bounds(rect,w,h,pad=0):
    x,y,bw,bh=rect
    return (max(0,math.floor(x)-pad),max(0,math.floor(y)-pad),min(w,math.ceil(x+bw)+pad),min(h,math.ceil(y+bh)+pad))

def observe_ink(pixels,box):
    # Independent of any design mockup: segment this actual frame's ink against the local corner background.
    x,y,r,b=box
    region=pixels[y:b,x:r,:3]
    background=np.median([region[0,0],region[-1,0],region[0,-1],region[-1,-1]],axis=0)
    distance=np.abs(region.astype(np.int16)-background).max(axis=2)
    ink=distance>=20
    yy,xx=np.nonzero(ink)
    if len(xx)==0:return {'inkPixels':0,'bounds':None,'hueBands':[]}
    vals=region[ink].reshape(-1,3);colors,counts=np.unique(vals,axis=0,return_counts=True);bins=np.zeros(12,dtype=np.int64)
    for color,count in zip(colors,counts):
        h,s,v=colorsys.rgb_to_hsv(*(color/255))
        if s>=.22 and v>=.20:bins[int(h*12)%12]+=count
    keep=np.flatnonzero(bins>=max(2,bins.sum()*.01))
    sy,sx=np.nonzero(distance>40)
    strong=[int(x+sx.min()),int(y+sy.min()),int(x+sx.max()+1),int(y+sy.max()+1)] if len(sx) else None
    return {'strongInkBounds':strong,'inkPixels':len(xx),'bounds':[int(x+xx.min()),int(y+yy.min()),int(x+xx.max()+1),int(y+yy.max()+1)],
            'hueBands':[int(i*30) for i in keep]}

def flat_edge(pixels,rect):
    # Look only along the tangent of straight sides. Rounded ends, glyphs and coherent edge AA are excluded.
    x,y,r,b=bounds(rect,pixels.shape[1],pixels.shape[0]);w,h=r-x,b-y
    sx=max(7,round(w*.17));sy=max(7,round(h*.19))
    lines=[]
    for offset in (-1,0,1,2):
        for q in (y+offset,b-1-offset):
            if 0<=q<pixels.shape[0] and w>2*sx+2:lines.append(pixels[q,x+sx:r-sx,:3])
        for q in (x+offset,r-1-offset):
            if 0<=q<pixels.shape[1] and h>2*sy+2:lines.append(pixels[y+sy:b-sy,q,:3])
    count=sample=0
    for line in lines:
        line=line.astype(np.int16);left,mid,right=line[:-2],line[1:-1],line[2:]
        neighbors=np.max(np.abs(left-right),axis=1)<=2
        odd=(np.max(np.abs(mid-left),axis=1)>=12)&(np.max(np.abs(mid-right),axis=1)>=12)
        count+=int(np.count_nonzero(odd&neighbors));sample+=len(mid)
    return {'isolated':count,'samples':sample}

def ingest(stage,source,archive,frozen):
    spec=read(LOCK);errors=baseline_errors(spec,PROJECT)
    if sha(LOCK)!=LOCK_SHA256 or errors:raise ValueError('Previous golden lock changed')
    out=archive/stage;out.mkdir(parents=True,exist_ok=True);cases=[];flows=[];guids=set()
    for width,height in VIEWPORTS:
        flowfile=f'flow-{width}.json';flow=read(source/flowfile)
        passed={c['id'] for c in flow['checks'] if c['passed']}
        if not (EXPECTED_CHECKS|EXTRA).issubset(passed) or len(passed)!=len(flow['checks']):raise ValueError('Interaction failed '+flowfile)
        shutil.copy2(source/flowfile,out/flowfile);flows.append({'width':width,'passed':len(passed),'file':stage+'/'+flowfile})
        for page,label in PAGES.items():
            id=f'{page}-{width}';file=id+'.png';native=source/file; jsonfile=source/(id+'.json');other=source/(id+'.controls.json')
            side=read(jsonfile);guids.add(side['buildGUID'])
            if (side['source']!='unity-bootstrap' or side['scene']!='Bootstrap' or side['captureMethod']!='ScreenCapture.CaptureScreenshotAsTexture'
                or side['referenceOverlayVisible'] or side['page']!=page or side['sha256']!=sha(native) or side['buildGUID']!=flow['buildGUID']
                or (side['pixelWidth'],side['pixelHeight'],side['logicalWidth'],side['logicalHeight'],side['dpr'])!=(width*2,height*2,width,height,2)):
                raise ValueError('Native capture failed '+id)
            controls=measure_rectangles(read(other),side)
            with Image.open(native) as im:
                if im.size!=(width*2,height*2) or im.format!='PNG':raise ValueError(id)
                pix=np.asarray(im.convert('RGBA'))
                for name,item in controls.items():
                    rect=item['rect']
                    if name in ('SettingsIcon','BrandYarn'):item['ink']=observe_ink(pix,bounds(rect,im.width,im.height))
                    if name in STRAIGHT:item['straightEdge']=flat_edge(pix,rect)
            for f in (native,jsonfile,other):shutil.copy2(f,out/f.name)
            row={'id':id,'page':page,'title':label,'width':width,'height':height,'image':stage+'/'+file,'meta':stage+'/'+jsonfile.name,
                 'bounds':stage+'/'+other.name,'sha256':side['sha256'],'controls':controls}
            if frozen:
                old=frozen/file
                if not old.is_file():raise ValueError('No previous native frame '+id)
                row['previousPublishedBuildGUID']=read(old.with_suffix('.json'))['buildGUID']
                row['previousPublishedSHA256']=sha(old)
                row['matchesPreviousBuild']=row['previousPublishedSHA256']==side['sha256']
            cases.append(row)
    if len(guids)!=1:raise ValueError('Mixed player builds')
    data={'buildGUID':next(iter(guids)),'cases':cases,'flows':flows,'referenceLock':LOCK_SHA256}
    write(out/'index.json',data);return data

def region_clip(a,b,name):
    size=(a['width']*2,a['height']*2)
    if name=='full':return [0,0,*size]
    rectangles=[row['controls'][name]['rect'] for row in (a,b) if name in row['controls']]
    left=min(x for x,y,w,h in rectangles);top=min(y for x,y,w,h in rectangles)
    right=max(x+w for x,y,w,h in rectangles);bottom=max(y+h for x,y,w,h in rectangles)
    return list(bounds((left,top,right-left,bottom-top),*size,pad=5))

def compare(archive):
    before=read(archive/'before/index.json');after=read(archive/'after/index.json');rows=[]
    for a,b in zip(before['cases'],after['cases']):
        if a['id']!=b['id']:raise ValueError('Misaligned frames')
        with Image.open(archive/a['image']) as ai,Image.open(archive/b['image']) as bi:
            raw=np.abs(np.asarray(ai.convert('RGBA')).astype(np.int16)-np.asarray(bi.convert('RGBA')).astype(np.int16))
            prioritized=[k for k in MATCH[a['page']] if k in a['controls'] or k in b['controls']]
            extras=sorted((set(a['controls'])|set(b['controls']))-set(prioritized))
            ids=['full']+prioritized+extras
            counts={}
            for id in ids:
                x,y,r,bt=region_clip(a,b,id);region=raw[y:bt,x:r]
                counts[id]={'box':[x,y,r,bt],'different':int(np.count_nonzero(region.max(axis=2))),
                            'pixels':int(region.shape[0]*region.shape[1])}
        rows.append({'id':a['id'],'page':a['page'],'title':a['title'],'width':a['width'],'height':a['height'],
            'before':a,'after':b,'regions':counts})
    d={'oldBuildGUID':before['buildGUID'],'newBuildGUID':after['buildGUID'],'cases':rows,'beforeFlows':before['flows'],'afterFlows':after['flows']}
    write(archive/'result.json',d);return d

def font(size):
    path='/System/Library/Fonts/Hiragino Sans GB.ttc'
    return ImageFont.truetype(path,size) if Path(path).exists() else ImageFont.load_default()

def sheets(archive,report):
    rows=report['cases'];theme='#f5f5f0';ink='#253b2a'
    for width,height in VIEWPORTS:
        page='library';items=[r for r in rows if r['page'] in ('library','daily','collection','weave') and r['width']==width]
        sheet=Image.new('RGB',(1100,860),theme);draw=ImageDraw.Draw(sheet)
        for col,row in enumerate(items):
            draw.text((col*275+8,3),row['title']+'  '+str(width)+'×'+str(height),font=font(17),fill=ink)
            for side,label,y in [('before','改动前',30),('after','本轮实屏',440)]:
                draw.text((col*275+8,y),label,font=font(16),fill=ink)
                with Image.open(archive/row[side]['image']) as im:
                    thumb=im.convert('RGB');thumb.thumbnail((263,370),Image.Resampling.LANCZOS)
                    sheet.paste(thumb,(col*275+(275-thumb.width)//2,y+23))
        sheet.save(archive/f'pages-{width}.png')
    examples=[('startup','BrandYarn','启动标志'),('library','BrandYarn','图库标志'),('library','SettingsIcon','设置齿轮'),
              ('library','ContinueLast','续玩按钮'),('collection','MyCompleted','收藏分组'),('replay-confirm','DialogConfirm','重织确认')]
    # Keep the actual physical pixel scale for 1×. Nearest-neighbor enlargement intentionally exposes pixel boundaries.
    dest=archive/'crops';dest.mkdir(exist_ok=True)
    for page,entry,label in examples:
        row=next(r for r in rows if r['width']==390 and r['page']==page)
        box=row['regions'][entry]['box'];images=[]
        for side in ('before','after'):
            with Image.open(archive/row[side]['image']) as im:images.append(im.crop(box).convert('RGB'))
        for factor in (1,3):
            w,h=images[0].size;gap=14;canvas=Image.new('RGB',(max(w*factor,180)+2*gap,2*(h*factor+39)+12),theme);draw=ImageDraw.Draw(canvas)
            for idx,(im,tag) in enumerate(zip(images,('改动前','本轮实屏'))):
                top=idx*(h*factor+39);draw.text((gap,top+4),tag+' · '+str(factor)+'×',font=font(15),fill=ink)
                canvas.paste(im.resize((w*factor,h*factor),Image.Resampling.NEAREST),(gap,top+29))
            canvas.save(dest/f'{page}-{entry}-{factor}x.png')
    sheet=Image.new('RGB',(928,390),theme);draw=ImageDraw.Draw(sheet)
    for col,(page,entry,label) in enumerate(examples[:3]):
        x=col*309;draw.text((x+9,5),label,font=font(20),fill=ink)
        row=next(r for r in rows if r['width']==390 and r['page']==page);box=row['regions'][entry]['box']
        for idx,(side,tag) in enumerate([('before','改动前'),('after','本轮实屏')]):
            top=37+idx*171;draw.text((x+9,top),tag,font=font(16),fill=ink)
            with Image.open(archive/row[side]['image']) as im:
                part=im.crop(box).convert('RGB');part=part.resize((part.width*2,part.height*2),Image.Resampling.NEAREST)
                if part.height>132:part.thumbnail((285,132),Image.Resampling.NEAREST)
                sheet.paste(part,(x+(309-part.width)//2,top+24))
    sheet.save(archive/'brand-settings-390.png')

def header_and_button(archive,report):
    rows=[r for r in report['cases'] if r['width']==390]
    lib=next(r for r in rows if r['page']=='library')
    bar=[lib[side]['controls'][id]['rect'] for side in ('before','after') for id in ('BrandYarn','SettingsIcon','OpenSettings')]
    y0=max(0,math.floor(min(y for x,y,w,h in bar))-12);y1=math.ceil(max(y+h for x,y,w,h in bar))+12
    header_height=y1-y0;w=952;ink='#26362c';paper='#f4f5ef'
    row=next(r for r in rows if r['page']=='settings')
    id='Setting_Music'
    control=row['before']['controls'][id]['rect']
    with Image.open(archive/row['before']['image']) as source:
        pix=np.asarray(source.convert('RGB')).astype(np.int16)
        x,y,r,b=bounds(control,source.width,source.height);x+=(r-x)*3//4
        part=pix[y:b,x:r]
        green=(part[:,:,1]>part[:,:,0]+28)&(part[:,:,2]>part[:,:,0]+8)
        yy,xx=np.nonzero(green)
        if not len(xx):raise ValueError('Could not locate the painted music checkbox')
        tile=(x+int(xx.min())-2,y+int(yy.min())-2,x+int(xx.max())+3,y+int(yy.max())+3)
    anchor='白色勾线'
    bottom=75+2*(header_height+19)
    sheet=Image.new('RGB',(w,bottom+329),paper);draw=ImageDraw.Draw(sheet)
    draw.text((20,10),'图库页头与按钮边缘',font=font(27),fill=ink)
    draw.text((22,49),'390 × 844 · 游戏实屏',font=font(16),fill='#536655')
    for idx,(side,label) in enumerate([('before','改动前'),('after','本轮')]):
        y=77+idx*(header_height+19)
        draw.text((25,y+header_height//2-15),label,font=font(22),fill=ink)
        with Image.open(archive/lib[side]['image']) as im:sheet.paste(im.crop((0,y0,780,y1)).convert('RGB'),(146,y))
    draw.line((20,bottom+4,w-20,bottom+4),fill='#c4cdbf',width=1)
    draw.text((20,bottom+13),'按钮边缘 · '+CATEGORIES[id]+' · '+anchor,font=font(21),fill=ink)
    draw.text((20,bottom+47),f'同一处 {tile[2]-tile[0]} × {tile[3]-tile[1]} 原生像素，放大 5 倍',font=font(15),fill='#536655')
    for idx,(side,label) in enumerate([('before','改动前'),('after','本轮')]):
        col=23+idx*465
        draw.text((col,bottom+83),label,font=font(18),fill=ink)
        with Image.open(archive/row[side]['image']) as im:
            part=im.crop(tile).convert('RGB')
            crop=part.resize((part.width*5,part.height*5),Image.Resampling.NEAREST)
            sheet.paste(crop,(col+71,bottom+80))
            draw.text((col+337,bottom+97),'原倍',font=font(14),fill='#536655')
            sheet.paste(part,(col+337,bottom+128))
    sheet.save(archive/'header-buttons-390.png')
    write(archive/'header-detail.json',{'headerFrameHeight':header_height,'source':row['id'],'button':id,'corner':anchor,
            'nativeBox':list(tile),'enlargement':5,'selection':'Music checkbox, identified in the independent UI-edge review. Crop derived from the previous Settings/Music row and reused at exactly the same coordinates.'})


def render(archive,data):
    template=(Path(__file__).parent/'Templates/ControlPolishComparison.html').read_text()
    for key,obj in [('__REPORT__',data),('__PAGES__',PAGES),('__NAMES__',CATEGORIES)]:
        template=template.replace(key,json.dumps(obj,ensure_ascii=False,separators=(',',':')))
    (archive/'index.html').write_text(template)


def verify_build(archive,runroot,data):
    import re
    orig=read(archive/'before/index.json')
    reports={};source=runroot/'replay'
    brand=archive/'design';brand.mkdir(exist_ok=True)
    for name in ('YarnMark','SettingsGear'):
        shutil.copy2(PROJECT/'Assets/Resources/Brand'/(name+'.png'),brand/(name+'.png'))
        shutil.copy2(PROJECT/'Design/Brand'/(name+'.svg'),brand/(name+'.svg'))
    checks=read(source/'replay-checks.json')
    if checks['buildGUID']!=data['newBuildGUID'] or not all(c['passed'] for c in checks['checks']):
        raise ValueError('Replay was not proven by the final game')
    names={c['id'] for c in checks['checks']}
    if not {'confirmed-replay-starts-empty','actual-spool-numbers-own-renderers','saved-exact-replay-stitch','reopen-restores-exact-stitch'}.issubset(names):
        raise ValueError('Missing dedicated replay assertions')
    other=archive/'runtime';other.mkdir(exist_ok=True)
    for name in ('replay-checks.json','replay-reopened-390.png','replay-reopened-390.json'):
        shutil.copy2(source/name,other/name)
    for phase in ('game','replay','repeat'):
        log=runroot/(phase+'.log');text=log.read_text(errors='replace')
        exceptions=[line for line in text.splitlines() if re.search(r'^(?:[\w.]*Exception:|Assertion failed|Shader error|Metal: Error|Failed to create render texture)|CanvasRenderer.*TabularFigures|TabularFigures.*CanvasRenderer',line)]
        if 'Approved warm capture completed.' not in text or exceptions:raise ValueError(f'{phase} runtime: {exceptions}')
        warnings=[line for line in text.splitlines() if line.startswith('Progress save failed:')]
        reports[phase]={'sha256':sha(log),'exceptions':exceptions,'completed':True,'injectedSaveWarnings':len(warnings)}
        # Exclude allocator shutdown tables while preserving graphics details, captures, warnings and termination.
        (other/(phase+'.log')).write_text(text.split('[ALLOC_TEMP_TLS]')[0])
    build=runroot/'build.log';buildtext=build.read_text(errors='replace')
    if 'Exiting batchmode successfully now!' not in buildtext:raise ValueError('No successful build record')
    (other/'build.log').write_text('Bootstrap, standalone macOS, BuildOptions.None / local font preview\nFull source build log SHA-256 '+sha(build)+'\n'+
        '\n'.join(line for line in buildtext.splitlines() if 'Tundra build success' in line or 'Exiting batchmode successfully' in line)+'\n')
    repeats=[]
    for c in data['cases']:
        if c['page'] in ('library','daily','collection','weave'):
            extra=runroot/'repeat'/(c['id']+'.png');side=read(extra.with_suffix('.json'))
            repeatsha=sha(extra)
            if side['buildGUID']!=data['newBuildGUID'] or side['sha256']!=repeatsha:raise ValueError('Repeat provenance '+c['id'])
            repeats.append({'id':c['id'],'mainSHA256':c['after']['sha256'],'repeatSHA256':repeatsha,'identicalPNG':c['after']['sha256']==repeatsha})
    files=set()
    for pattern in ('Assets/Scripts/**/*.cs','Packages/com.weavekit.runtime/**/*.cs','Packages/com.weavekit.runtime/**/*.shader',
                    'Assets/Resources/Brand/*.png','Assets/Resources/Brand/*.png.meta','Assets/Resources/**/*Edge*.shader','Assets/Resources/**/*Stroke*.shader',
                    'Assets/Resources/UIArtV2/*.shader','Assets/Scenes/Bootstrap.unity','ProjectSettings/ProjectVersion.txt'):
        files.update(f for f in runroot.glob(pattern) if f.is_file())
    write(other/'build-sources.json',{'buildGUID':data['newBuildGUID'],'files':{str(f.relative_to(runroot)):sha(f) for f in sorted(files)}})
    gears=[];marks=[];edges=[]
    for c in data['cases']:
        page=c['page'];a=c['before']['controls'];b=c['after']['controls']
        if page in ('library','daily','collection','weave','complete','finished-now'):
            btn='GameSettings' if page=='weave' else 'OpenSettings'
            def size(d,k):return [d[k]['rect'][2]/2,d[k]['rect'][3]/2]
            def center(d,k):
                x,y,w,h=d[k]['rect']; return [(x+w/2)/2,(y+h/2)/2]
            oldcenter=center(a,btn);now=center(b,btn)
            gears.append({'case':c['id'],'oldIcon':size(a,'SettingsIcon'),'newIcon':size(b,'SettingsIcon'),
                          'oldTarget':size(a,btn),'newTarget':size(b,btn),'oldCenter':oldcenter,'newCenter':now,
                          'centerDistance':math.dist(oldcenter,now),'raycastReachable':b[btn]['hit']})
        if page in ('startup','library','daily','collection'):
            marks.append({'case':c['id'],'old':a['BrandYarn'],'new':b['BrandYarn']})
        for k in STRAIGHT:
            if k in a and k in b and a[k]['hit'] and b[k]['hit']:
                edges.append({'case':c['id'],'button':k,'before':a[k]['straightEdge'],'after':b[k]['straightEdge']})
    result={'captureBuildGUID':data['newBuildGUID'],'beforeProbeBuildGUID':data['oldBuildGUID'],'states':len(data['cases']),
            'previousOriginalBuildGUID':orig['cases'][0].get('previousPublishedBuildGUID'),
            'previousPhotosReproduced':sum(c['matchesPreviousBuild'] for c in orig['cases']),'previousPhotos':len(orig['cases']),
            'beforeChecks':sum(x['passed'] for x in data['beforeFlows']),'finalChecks':sum(x['passed'] for x in data['afterFlows']),
            'dedicatedReplay':checks['checks'],'runtimeLogs':reports,'repeat':repeats,'gear':gears,'logos':marks,'straightEdges':edges}
    write(archive/'verification.json',result)
    return result


def write_readme(archive,v):
    direct=lambda pg,k:next(r for r in v[k] if r['case']==pg+'-390')
    logo=direct('library','logos');splash=direct('startup','logos');gear=direct('library','gear')
    rect=lambda a:f"{a[2]/2:g} × {a[3]/2:g}"
    box=lambda x:' × '.join(f'{j:g}' for j in x)
    edges=v['straightEdges'];before=sum(r['before']['isolated'] for r in edges);after=sum(r['after']['isolated'] for r in edges)
    good=sum(f['identicalPNG'] for f in v['repeat'])
    lines=['# 游戏控件、品牌标志与重织复测','',
        '[离线查看改动前后](index.html) · [图库页头和按钮边缘](header-buttons-390.png) · [标志和齿轮对照](brand-settings-390.png) · [运行测量](verification.json) · [透明彩色标志](design/YarnMark.png) · [齿轮源图](design/SettingsGear.svg)','',
        f"五种原生窗口覆盖 16 种画面状态，共 {v['states']} 对实屏。改动前图片由上版游戏再次渲染，其全部 {v['previousPhotosReproduced']}/{v['previousPhotos']} 张 PNG 与上轮原工作版本的字节一致。新标志和齿轮采用本轮游戏设计，比较左图展示原游戏的形状和色彩。",'',
        '## 标志和设置入口','',
        f"390×844 上，主页标志从 {rect(logo['old']['rect'])} 增至 {rect(logo['new']['rect'])} 个逻辑像素，启动标志从 {rect(splash['old']['rect'])} 增至 {rect(splash['new']['rect'])}。主页从旧图的 {len(logo['old']['ink']['hueBands'])} 个显著色相区间变为 {len(logo['new']['ink']['hueBands'])} 个。色相以 30° 分箱，饱和度至少 0.22 且占彩色像素至少 1%的区间参与计数。",'',
        f"齿轮可见控件盒从 {box(gear['oldIcon'])} 变为 {box(gear['newIcon'])}，触控盒从 {box(gear['oldTarget'])} 变为 {box(gear['newTarget'])} 个逻辑像素。图库、每日、收藏、编织与两种作品详情状态合计 {len(v['gear'])} 次测量，最大中心移动 {max(r['centerDistance'] for r in v['gear']):.3f} 逻辑像素。五种比例在四个主入口都点击了触控盒距左边界一个逻辑单位的位置。每日与收藏还核实了返回后的分组、件数与续玩记录。",'',
        '## 按钮边缘','',
        f"对续玩、浏览图库、返回图库、下一作品、重织、确认/取消等直边按钮，真实可达样本共 {len(edges)} 个。固定切线探针的孤立突点由 {before} 个变为 {after} 个。探针检查直边附近四条水平或垂直线，仅在两侧邻点 RGB 差不超过2、中心分别偏离两侧至少12/255时计数。它补充了圆角与抗锯齿的视觉检查。各控件的采点量及变化保存在 [运行测量](verification.json)。",'',
        '## 重织与运行日志','',
        f"最终独立 macOS Player 运行主流程通过 {v['finalChecks']}/{v['finalChecks']} 项检查。另一个全新进程执行专门的重织路径，通过 {len(v['dedicatedReplay'])}/{len(v['dedicatedReplay'])} 项检查。测试从完成收藏中的相机进入重织确认，验证取消、确认清空、选轴织入一格、保存、再次进入并检查精确针脚索引。另一个关卡的既有进度也参与核对。正常流程、专门重织和快速复拍三份 Player 日志的异常记录均为零。主流程中人为制造的 {v['runtimeLogs']['game']['injectedSaveWarnings']} 次测试存档写入冲突用于验证重试。",'',
        f"独立快速入口重复捕获四个主页，原始 PNG 字节一致 {good}/{len(v['repeat'])}。本机字体预览配置、macOS Metal 与零安全区内边距是本报告的采集条件。[主流程](after/flow-390.json) · [专项重织步骤](runtime/replay-checks.json) · [重开关卡实屏](runtime/replay-reopened-390.png) · [Editor PlayMode 正反例](replay/verification.json) · [构建摘录](runtime/build.log) · [构建源码指纹](runtime/build-sources.json)",'',
        '## 直接查看','',
        ' | '.join(f'[{w}×{h} 四个主屏](pages-{w}.png)' for w,h in VIEWPORTS),'',
        '|390×844 局部|原倍|放大三倍|','|---|---|---|']
    for pg,id,title in [('startup','BrandYarn','启动标志'),('library','BrandYarn','图库标志'),('library','SettingsIcon','设置齿轮'),('library','ContinueLast','续玩按钮'),('collection','MyCompleted','收藏分组'),('replay-confirm','DialogConfirm','重织确认')]:
        lines.append(f'|{title}|[1×](crops/{pg}-{id}-1x.png)|[3×](crops/{pg}-{id}-3x.png)|')
    lines+=['','## 复跑','',
        '在隔离 Unity 工程中使用 2022.3.62f2 和 Bootstrap 场景构建原生播放器。通过 --warm-control-review 可附加只读边界记录以及四个设置入口的边缘点击测试。各进程使用独立的新存档与输出目录。','',
        '```sh','"$unity" -batchmode -quit -projectPath "$project" -executeMethod YarnScapes.Editor.ApprovedWarmBuild.Build -approvedWarmBuildPath "$run/Review.app" -approvedWarmLocalFontPreview -logFile "$run/build.log"','player="$run/Review.app/Contents/MacOS/YarnScapes Offline Core"',
        '"$player" -screen-fullscreen 0 -screen-width 720 -screen-height 1600 --approved-warm-output "$run/game" --warm-game-review --warm-control-review -logFile "$run/game.log"',
        '"$player" -screen-fullscreen 0 --approved-warm-output "$run/replay" --warm-replay-review -logFile "$run/replay.log"',
        '"$player" -screen-fullscreen 0 --approved-warm-output "$run/repeat" --warm-control-review -logFile "$run/repeat.log"',
        'python3 Tools/ReviewControlPolish.py --stage before --actual "$before/game" --previous "$previous/game"',
        'python3 Tools/ReviewControlPolish.py --stage after --actual "$run/game" --run-root "$run"',
        'node Tools/CheckControlPolishReport.cjs Acceptance/2026-12-12/control-polish-replay','```','']
    edgefile=archive/'edges/metrics.json'
    if edgefile.exists():
        cases=read(edgefile)['cases']
        def weighted(control,key,phase):
            rows=[r[phase] for r in cases if r['control']==control]
            return sum(r['pixels']*r[key] for r in rows)/sum(r['pixels'] for r in rows)
        def movement(control,key):
            a=weighted(control,key,'before');b=weighted(control,key,'after')
            unit='%' if key=='atLeast16Pct' else ''
            return f'{a:.2f}{unit} → {b:.2f}{unit}'
        lines[lines.index('## 按钮边缘')+2:lines.index('## 按钮边缘')+2]=[
            f"七档屏幕检查 {len(cases)} 个控件区域。以边缘带实测像素加权，音乐开关勾选时 RGB 平均绝对误差为 {movement('settings/Setting_Music','mae')}，通道差至少 16 的边缘像素占比为 {movement('settings/Setting_Music','atLeast16Pct')}。开关关闭时平均误差为 {movement('settings-off/Setting_Music','mae')}，弹窗取消按钮为 {movement('dialog/DialogCancel','mae')}。小数缩放的部分弧边和高密度线轴仍有差异。[七档边缘指标、样本与微距](edges/README.md)",'']
    for sub,title in [('brand/verification.json','品牌与热区专项')]:
        if (archive/sub).is_file():lines.append(f'[{title}]({sub})')
    editor=archive/'replay/verification.json'
    if editor.exists():
        proof=read(editor)
        matches=proof.get('logEvidence') or next((v for v in proof.values() if isinstance(v,dict) and 'isolated-editor-before' in v),{})
        if 'isolated-editor-before' in matches:
            before=matches['isolated-editor-before']['matchingExceptionCountAtRead'];after=matches['isolated-editor-after']['matchingExceptionCountAtRead']
            lines.append(f'真实 Unity Editor PlayMode 同一路径的裁切异常从 {before} 次变为 {after} 次。生成线轴数字时，所需的 CanvasRenderer 已随组件建立，旧的已加载数字图层也会在重新启用时补全。[编辑器正反例与日志](replay/verification.json)')
    (archive/'README.md').write_text('\n'.join(lines)+'\n')


def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('--stage',choices=('before','after','render'),required=True);p.add_argument('--actual',type=Path)
    p.add_argument('--run-root',type=Path,help='Final build root containing the replay and repeat captures and native logs')
    p.add_argument('--previous',type=Path,help='Original photos from the preceding final build, only for the before stage')
    p.add_argument('--output',type=Path,default=ARCHIVE);args=p.parse_args()
    if args.stage!='render':
        if not args.actual:p.error('Each capture stage requires --actual')
        if args.stage=='before' and not args.previous:p.error('Supply the original rendered photos with --previous')
        data=ingest(args.stage,args.actual,args.output,args.previous)
        print(args.stage,len(data['cases']),'frames, checks',sum(f['passed'] for f in data['flows']))
    if (args.output/'after/index.json').is_file() and (args.output/'before/index.json').is_file():
        result=compare(args.output);sheets(args.output,result);header_and_button(args.output,result);render(args.output,result)
        if args.run_root:write_readme(args.output,verify_build(args.output,args.run_root,result))

if __name__=='__main__':main()
