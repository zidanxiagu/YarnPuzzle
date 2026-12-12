#!/usr/bin/env python3
"""Verify the native typography/spool review and produce an offline before/after viewer."""
import argparse
import re
import json
import shutil
from collections import Counter
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw
from ReviewControlPolish import VIEWPORTS, compare, font, ingest, read, write
from ReviewWarmGame import PAGES
from VerifyApprovedWarmUI import PROJECT,sha

ARCHIVE=PROJECT/'Acceptance/2026-12-12/typography-spool-cleanup'
PREVIOUS=ARCHIVE.parent/'control-polish-replay/after'
DYE_FILE=Path('Assets/Resources/Levels/level_90000006.json')
CORE=('library','daily','collection','weave')
COLORS={'ink':'#232925','label':'#536457','paper':'#f6f6f0'}

def prepare_baseline(output):
    old=read(PREVIOUS/'index.json')
    out=output/'before';out.mkdir(parents=True,exist_ok=True)
    for case in old['cases']:
        if sha(PREVIOUS/Path(case['image']).name)!=case['sha256']:raise ValueError(case['id'])
        fontFile=ARCHIVE/'before'/(case['id']+'.type.json')
        if fontFile.exists() and fontFile.parent.resolve()!=out.resolve():
            if read(fontFile)['screenshotSHA256']!=case['sha256']:raise ValueError('Wrong archived text geometry')
            shutil.copy2(fontFile,out/fontFile.name)
        for key in ('image','meta','bounds'):
            name=Path(case[key]).name
            shutil.copy2(PREVIOUS/name,out/name);case[key]='before/'+name
    for flow in old['flows']:
        name=Path(flow['file']).name;shutil.copy2(PREVIOUS/name,out/name);flow['file']='before/'+name
    write(out/'index.json',old)
    print('Previous native frames verified:',len(old['cases']),old['buildGUID'])

def dense_fixture(project):
    if project.resolve()==PROJECT.resolve():raise ValueError('Use a disposable test-only project copy')
    destination=project/DYE_FILE
    if sha(destination)!=sha(PROJECT/DYE_FILE):raise ValueError('Expected an unmodified disposable Sunflower level')
    level=read(destination)
    title='Sunflower with Butterflies in the Garden'
    level['displayName']=title
    for filename in ('Assets/Resources/Framework/catalog.json','Assets/Resources/Levels/level_catalog.json'):
        target=project/filename
        if sha(target)!=sha(PROJECT/filename):raise ValueError('Expected original test catalog')
        catalog=read(target)
        def update(item):
            if isinstance(item,list):
                for child in item:update(child)
            if isinstance(item,dict):
                if item.get('levelId')==level['levelId'] and 'displayName' in item:item['displayName']=title
                for child in item.values():update(child)
        update(catalog);write(target,catalog)
    palette=level['palette']
    if len(palette)!=6:raise ValueError('Sunflower palette changed')
    palette.extend([dict(p) for p in palette])
    # Divide every existing dye into two populated IDs, keeping the native artwork, grid and yarn colors.
    used=[0]*6
    for i,c in enumerate(level['cells']):
        if c>=0:
            level['cells'][i]=c+(6 if used[c]%2 else 0);used[c]+=1
    if set(c for c in level['cells'] if c>=0)!=set(range(12)):raise ValueError('Unreachable synthetic spool')
    write(destination,level)
    print('Isolated 12-color fixture:',destination)

def frame_box(rect):
    return [round(rect['x']),round(rect['y']),round(rect['x']+rect['width']),round(rect['y']+rect['height'])]

def previous_tray(image,button,left,right):
    # Find the white tray at the left margin beside the first spool and above the actual button row.
    x=max(left+1,int(button['rect'][0])-8); y=int(button['rect'][1])
    while y>0 and image.getpixel((x,y-1))[:3]==(255,255,255):y-=1
    return [left,max(0,y-2),right,image.height]

def spool_pixels(image,labels,ink):
    frame=np.asarray(image.convert('RGB'),dtype=np.int16)
    target=np.array(ink,dtype=np.float32);white=np.full(3,255,dtype=np.float32)
    output=[]
    for label in labels:
        x,y,r,b=frame_box(label['bounds'])
        if min(x,y)<0 or r>image.width or b>image.height:continue
        area=frame[y:b,x:r]; near=np.max(abs(area-target),axis=-1)<12
        # Each pixel must be ordinary greyscale antialiasing between the observed text and white paper.
        t=np.clip(np.sum((area-white)*(target-white),axis=-1)/np.sum((target-white)**2),0,1)
        err=np.abs(area-(white+t[:,:,None]*(target-white))).max(axis=2)
        output.append({'id':label['owner'],'text':label['text'],'box':[x,y,r,b],
                       'inkPixels':int(np.count_nonzero(near)),'total':int(err.size),
                       'unexpectedColorPixels':int(np.count_nonzero(err>4)),'maxDeviation':round(float(err.max()),2)})
    return output

def optical_inputs(output,run,dense):
    dest=output/'reading';dest.mkdir(exist_ok=True)
    samples=[]
    for page,name,folder in (
        ('long-title-card','PieceTitle',dense/'spools'),('long-title-weave','WeaveTitle',dense/'spools'),
        ('replay-confirm','DialogMessage',run/'game'),('save-error','DialogMessage',run/'game'),
        ('unavailable','DialogMessage',run/'game'),('exit-confirm','DialogMessage',run/'game')):
        stem=page+'-376';image=folder/(stem+'.png');side=read(folder/(stem+'.json'));types=read(folder/(stem+'.type.json'))
        options=[v for v in types['labels'] if v['id']==name]
        if page.startswith('long-title'):options=[v for v in options if v['text'].endswith('Garden')]
        if len(options)!=1 or types['screenshotSHA256']!=sha(image) or side['sha256']!=sha(image):raise ValueError('OCR provenance '+stem)
        item=options[0];bounds=frame_box(item['bounds']);file=stem+'-text.png'
        with Image.open(image) as im:im.crop(tuple(bounds)).convert('RGB').save(dest/file)
        samples.append({'page':page,'file':file,'sourceSHA256':side['sha256'],'buildGUID':side['buildGUID'],
                        'cropSHA256':sha(dest/file),'bounds':bounds,'expected':item['text'],'layoutLines':item['generatedLines']})
        if page.startswith('long-title'):
            target=output/'dense-spools';target.mkdir(exist_ok=True)
            for ext in ('.png','.json','.type.json'):shutil.copy2(folder/(stem+ext),target/(stem+ext))
    write(dest/'inputs.json',samples)

def optical_result(output):
    dest=output/'reading';detected=read(dest/'observed.json');result=[]
    def clean(txt):return re.sub(r'[^a-z0-9]+',' ',txt.casefold()).strip()
    for sample in read(dest/'inputs.json'):
        lines=detected[sample['file']];actual=' '.join(lines)
        if clean(actual)!=clean(sample['expected']) or sha(dest/sample['file'])!=sample['cropSHA256']:
            raise ValueError(sample['page']+' optical text: '+actual)
        result.append(dict(sample,observed=lines))
    return result

def dialog_geometry(case,typography):
    title=next(l for l in typography['labels'] if l['id']=='DialogTitle')
    message=next(l for l in typography['labels'] if l['id']=='DialogMessage')
    header=frame_box(title['bounds']);body=frame_box(message['bounds']);a=case['after']['controls']
    controls=[v for k,v in a.items() if k in ('DialogConfirm','DialogCancel','StayHere','RetrySave')]
    if not controls:raise ValueError(case['id']+' no dialog actions')
    btnTop=min(int(t['rect'][1]) for t in controls)
    if header[3]>body[1]+1 or body[3]>btnTop+1 or any(not c['hit'] for c in controls):raise ValueError(case['id']+' overlap/hit')
    return {'id':case['id'],'bodyLines':message['generatedLines'],'titleMessageGap':body[1]-header[3],
            'messageButtonsGap':btnTop-body[3],'reachableButtons':len(controls)}

def require_log(path,out):
    text=path.read_text(errors='replace')
    errors=[s for s in text.splitlines() if s.startswith(('NullReferenceException:','InvalidOperationException:','MissingComponentException:','Assertion failed','Shader error','TimeoutException:'))]
    if errors or 'Approved warm capture completed.' not in text:raise ValueError(path.name+str(errors))
    (out/path.name).write_text(text.split('[ALLOC_TEMP_TLS]')[0])
    return {'file':path.name,'sha256':sha(path),'exceptions':errors}

def verify_spools(source,output,dense):
    name='dense-spools' if dense else 'spools'
    rows=[]
    for w,h in VIEWPORTS:
        stem=f'{name}-{w}';side=read(source/(stem+'.json')); checks=read(source/f'spool-checks-{w}.json')
        match={c['id'] for c in checks['checks'] if c['passed']}
        count=12 if dense else 6
        expected={'fixture-palette','ordinary-number-text','tray-title','return-tabs'}|{f'select-{n}' for n in range(1,count+1)}
        if dense:expected.add('palette-paged')
        if dense and w==376:expected.add('wrapped-long-title')
        if match!=expected or len(match)!=len(checks['checks']):raise ValueError(f'{stem}: {match^expected}')
        capture=source/(stem+'.png');types=read(source/(stem+'.type.json'))
        if (sha(capture)!=side['sha256'] or side['sha256']!=types['screenshotSHA256'] or
                side['buildGUID']!=checks['buildGUID'] or side['source']!='unity-bootstrap' or
                side['referenceOverlayVisible'] or side['state']['selectedSpool']!=count or side['state']['filled']!=0 or
                (side['logicalWidth'],side['logicalHeight'],side['pixelWidth'],side['pixelHeight'])!=(w,h,w*2,h*2)):raise ValueError(stem+' metadata')
        labels=[t for t in types['labels'] if t['isSpool']]
        with Image.open(capture) as image:
            labels=[t for t in labels if t['text'] in ([str(n) for n in (10,11,12)] if dense else [str(n) for n in range(1,7)])]
            pix=spool_pixels(image,labels,[35,41,37])
        if {p['text'] for p in pix}!={str(n) for n in ((10,11,12) if dense else range(1,7))} or any(
            not p['inkPixels'] or p['unexpectedColorPixels'] for p in pix):raise ValueError(f'{stem} unexpected numeral coverage: {pix}')
        dest=output/name;dest.mkdir(exist_ok=True)
        for ext in ('png','json','type.json'):shutil.copy2(source/(stem+'.'+ext),dest/(stem+'.'+ext))
        shutil.copy2(source/f'spool-checks-{w}.json',dest/f'checks-{w}.json')
        rows.append({'id':stem,'width':w,'height':h,'buildGUID':side['buildGUID'],'checks':len(match),'spools':count,'capturedInk':pix})
    return rows

def run_report(output,run,dense):
    ingest('after',run/'game',output,None)
    data=compare(output);default=output/'after';runtime=output/'runtime';runtime.mkdir(exist_ok=True)
    palette=[];font_counts=Counter();family_by_screen={}; measurements=[]; dialogs=[]
    for case in data['cases']:
        name=case['id']; source=run/'game'/(name+'.type.json');t=read(source)
        if t['screenshotSHA256']!=case['after']['sha256'] or t['buildGUID']!=data['newBuildGUID']:raise ValueError(name+' typography')
        shutil.copy2(source,default/source.name)
        families=Counter(label['asset'] for label in t['labels'])
        font_counts.update(families)
        family_by_screen[name]={'headingRegular':t['headingRegular'],'headingBold':t['headingBold'],'textAssets':dict(families)}
        if case['page'] in ('exit-confirm','replay-confirm','save-error','unavailable'):dialogs.append(dialog_geometry(case,t))
        if case['page']!='weave':continue
        if any(label['text'].startswith('Spool ') for label in t['labels']):raise ValueError('Unwanted spool sentence')
        new=frame_box(t['tray']);w,h=case['width'],case['height']
        with Image.open(output/case['before']['image']) as old:original=previous_tray(old,case['before']['controls']['Color_1'],new[0],new[2])
        crop=[min(original[0],new[0]),min(original[1],new[1]),max(original[2],new[2]),max(original[3],new[3])]
        with Image.open(output/case['after']['image']) as image:nums=spool_pixels(image,[a for a in t['labels'] if a['isSpool']],[35,41,37])
        if len(nums)!=6 or any(not n['inkPixels'] or n['unexpectedColorPixels'] for n in nums):raise ValueError(name+' numeral pixels: '+str(nums))
        case['regions']['tray']={'box':crop}; palette.append({'width':w,'before':original,'after':new,'labels':nums})
        oldstate=read(output/case['before']['meta'])['state'];newstate=read(output/case['after']['meta'])['state']
        for k in ('filled','total','selectedSpool','filledIndicesSha256'):
            if oldstate[k]!=newstate[k]:raise ValueError(name+' fixture '+k)
        measurements.append({'width':w,'previousTrayHeight':(original[3]-original[1])/2,'trayHeight':(new[3]-new[1])/2,
                              'boardHeight':t['board']['height']/2,'filled':newstate['filled'],'total':newstate['total'],'selectedSpool':newstate['selectedSpool']})
    real=verify_spools(run/'spools',output,False);multi=verify_spools(dense/'spools',output,True)
    if any(r['buildGUID']!=data['newBuildGUID'] for r in real):raise ValueError('Native spool checks from another game')
    logs=[require_log(run/'game.log',runtime),require_log(run/'spools.log',runtime)]
    dd=runtime/'dense';dd.mkdir(exist_ok=True);logs.append(require_log(dense/'spools.log',dd))
    replay=read(run/'replay/replay-checks.json');groups={c['id'] for c in replay['checks'] if c['passed']}
    if len(groups)!=6 or replay['buildGUID']!=data['newBuildGUID']:raise ValueError('Replay checks')
    shutil.copy2(run/'replay/replay-checks.json',runtime/'replay-checks.json');logs.append(require_log(run/'replay.log',runtime))
    repeats=[]
    for case in data['cases']:
        if case['page'] in CORE:
            again=run/'repeat'/(case['id']+'.png');checks=read(again.with_suffix('.json'))
            same=sha(again)==checks['sha256']==case['after']['sha256'] and checks['buildGUID']==data['newBuildGUID']
            if not same:raise ValueError('Repeated player frame '+case['id'])
            repeats.append(case['id'])
    logs.append(require_log(run/'repeat.log',runtime))
    for base,target in ((run,runtime),(dense,dd)):
        log=(base/'build.log').read_text(errors='replace')
        if 'Exiting batchmode successfully' not in log:raise ValueError('Build failed')
        (target/'build.log').write_text('Build SHA-256 '+sha(base/'build.log')+'\n'+'\n'.join(l for l in log.splitlines() if 'Exiting batchmode successfully' in l or 'Build completed' in l))
    full={'oldBuild':data['oldBuildGUID'],'newBuild':data['newBuildGUID'],'denseBuild':multi[0]['buildGUID'],'frames':len(data['cases']),
        'mainChecks':sum(f['passed'] for f in data['afterFlows']),'ordinarySpools':real,'denseSpools':multi,'reopened':sorted(groups),
        'repeat':repeats,'dialogs':dialogs,'opticalReadback':optical_result(output),'fontAssets':dict(font_counts),'fontsByFrame':family_by_screen,'trays':palette,'dimensions':measurements,'logs':logs}
    full['detailRoles390']=[]
    roles={'library':['resume-title','PieceTitle','PieceStatus'],'daily':['DailyStatus'],'collection':['PieceTitle'],
           'calendar':['CurrentMonth'],'replay-confirm':['DialogTitle'],'weave':['Number','YarnColors','StitchProgress']}
    for page,ids in roles.items():
        original=read(output/'before'/(page+'-390.type.json'))['labels']
        current=read(output/'after'/(page+'-390.type.json'))['labels']
        for ident in ids:
            old=next((x for x in original if x['id']==ident),None)
            new=next((x for x in current if x['id']==ident and old and x['text']==old['text']),None)
            if old and new:
                factor=1 if ident=='Number' else 2
                full['detailRoles390'].append({'page':page,'role':ident,'text':new['text'],
                    'oldFace':old['asset'],'newFace':new['asset'],'oldSize':old['fontSize']/factor,'newSize':new['fontSize']/factor})
    write(output/'verification.json',full); write(output/'result.json',data)
    create_visuals(output,data,full)

def attach_previous_fonts(output,source):
    old=read(output/'before/index.json')
    for case in old['cases']:
        name=case['id'];file=source/(name+'.type.json');meta=read(file)
        if meta['screenshotSHA256']!=case['sha256'] or sha(source/(name+'.png'))!=case['sha256']:
            raise ValueError('Previous typography geometry does not match published pixels: '+name)
        shutil.copy2(file,output/'before'/file.name)

def draw_pair(dest,title,subtitle,pairs,*,width=780):
    """Each original crop retains its aspect ratio, with an identical integer-pixel window per pair."""
    gap=16;top=86
    heights=[max(x.height for x in (a,b)) for _,a,b in pairs]
    sheet=Image.new('RGB',(2*width+gap*3,top+sum(h+40+gap for h in heights)),COLORS['paper'])
    d=ImageDraw.Draw(sheet);d.text((gap,4),title,font=font(27),fill=COLORS['ink']);d.text((gap,45),subtitle,font=font(16),fill=COLORS['label'])
    y=top
    for (label,a,b),h in zip(pairs,heights):
        for x,caption,img in ((gap,'改动前',a),(2*gap+width,'本轮',b)):
            d.text((x,y),label+'  ·  '+caption,font=font(17),fill=COLORS['ink']);sheet.paste(img,(x,y+31))
        y+=h+40+gap
    sheet.save(dest)

def typebox(sample):return frame_box(sample['bounds'])

def find_line(ty,ids):
    for ident in ids:
        values=[a for a in ty['labels'] if a['id']==ident or a['text']==ident]
        if values:return values[0]
    return None

def create_visuals(output,data,verify):
    cases={c['id']:c for c in data['cases']};background=COLORS['paper'];ink=COLORS['ink']
    for w,h in VIEWPORTS:
        items=[cases[f'{page}-{w}'] for page in CORE]
        canvas=Image.new('RGB',(1152,913),background);d=ImageDraw.Draw(canvas)
        d.text((12,5),f'四个主屏   ·   {w} × {h}',font=font(26),fill=ink)
        for n,c in enumerate(items):
            x=n*288+8
            for y,side,label in ((47,'before','改动前'),(475,'after','本轮')):
                d.text((x,y),c['title']+'  ·  '+label,font=font(17),fill=ink)
                with Image.open(output/c[side]['image']) as im:
                    pix=im.convert('RGB');pix.thumbnail((272,386),Image.Resampling.LANCZOS)
                    canvas.paste(pix,(x+(272-pix.width)//2,y+29))
        canvas.save(output/f'pages-{w}.png')
    weave=cases['weave-390'];box=weave['regions']['tray']['box']; height=box[3]-box[1]
    # Stack at original width; the 780px-wide panel remains readable on a phone or in the chat.
    out=Image.new('RGB',(box[2]-box[0]+32,112+2*(height+47)),background);d=ImageDraw.Draw(out)
    d.text((16,3),'编织线轴',font=font(28),fill=ink)
    d.text((16,45),'390 × 844  ·  同一存档，均选中 4 号线轴',font=font(17),fill=COLORS['label'])
    for i,(side,cap) in enumerate((('before','改动前'),('after','本轮'))):
        y=76+i*(height+47)
        d.text((16,y),cap,font=font(18),fill=ink)
        with Image.open(output/weave[side]['image']) as im:out.paste(im.convert('RGB').crop(box),(16,y+32))
    out.save(output/'spool-tray-390.png')
    specs=[('library','续玩卡',['resume-title','Sunflower']),('daily','每日空态',['DailyTitle','DailyStatus','No daily artwork']),
           ('collection','收藏卡片',['PieceTitle']),('calendar','日历月份',['CurrentMonth']),
           ('replay-confirm','重织确认',['DialogTitle'])]
    font_changes=[]
    for page,label,ids in specs:
        c=cases[page+'-390'];old=read(output/'before'/(c['id']+'.type.json'));new=read(output/'after'/(c['id']+'.type.json'))
        a=find_line(old,ids);b=find_line(new,ids)
        if not a or not b or (a['asset']==b['asset'] and a['fontSize']==b['fontSize']):raise ValueError('Expected a measured text change at '+page)
        pair=[]
        for side,meta in (('before',a),('after',b)):
            x,y,r,bt=typebox(meta)
            with Image.open(output/c[side]['image']) as im:
                cut=im.crop((max(0,x-5),max(0,y-7),min(r+5,x+605,im.width),min(bt+7,im.height))).convert('RGB')
                if cut.height>140:raise ValueError('Review large typography sample '+page)
                pair.append(cut)
        font_changes.append((label,*pair))
    if font_changes:
        draw_pair(output/'typography-390.png','界面字体','390 × 844  ·  两版真实画面中的对应文字',font_changes,width=610)
    view=Path(__file__).with_name('Templates')/'TypographySpoolComparison.html'
    (output/'index.html').write_text(view.read_text().replace('__DATA__',json.dumps(data,ensure_ascii=False,separators=(',',':'))).replace('__PAGES__',json.dumps(PAGES,ensure_ascii=False)))
    write_summary(output,verify)

def write_summary(out,r):
    items=r['dimensions']; normal=sum(t['checks'] for t in r['ordinarySpools']);dense=sum(t['checks'] for t in r['denseSpools'])
    points=sum(len(t['labels']) for t in r['trays'])
    contrast=(1.0+.05)/((.2126*((35/255+.055)/1.055)**2.4+.7152*((41/255+.055)/1.055)**2.4+.0722*((37/255+.055)/1.055)**2.4)+.05)
    lines=['# 界面字体与编织线轴','',
        '[五屏交互对照](index.html) · [线轴实屏近景](spool-tray-390.png) · [文字局部](typography-390.png) · [完整测量](verification.json)','',
        f'五种比例都从正式 Bootstrap 场景运行，每种拍摄 16 个状态，共 {r["frames"]} 对实屏。左图取自上一轮最终版本，附加的旧字体测量经对应原生 PNG 的 SHA-256 核对。两版使用相同的初始存档。','',
        '## 线轴与画板','',
        f'六个线轴编号在五种比例的 {points} 个可见文本框里均实测到深墨色字形像素。像素颜色落在 #232925 与纯白纸面之间，容许抗锯齿各通道 4/255 的舍入偏差。实色文字与白底的对比度为 {contrast:.2f}:1。换线轴后，选中环和画板当前色同步更新。托盘保留 Yarn colors，选中编号由环直接指出。','',
        '|逻辑尺寸|原托盘高度|本轮高度|本轮画板视口高度|','|---|---:|---:|---:|']
    for row,(w,h) in zip(items,VIEWPORTS):lines.append(f'|{w} × {h}|{row["previousTrayHeight"]:.1f}|{row["trayHeight"]:.1f}|{row["boardHeight"]:.1f}|')
    lines+=['','## 真实交互','',
        f'主流程 {r["mainChecks"]} 项通过，涵盖图库、每日、收藏、设置、编织、完成和确认弹窗。实际织入后保存，再次进入及使用设置、恢复标签页均通过。专门重织的 {len(r["reopened"])} 项检查覆盖取消、重开、上次针脚和其他关卡存档。四个主屏由另一个进程复拍，原始 PNG 的 SHA-256 在 {len(r["repeat"])} 帧均一致。','',
        f'独立向日葵逐轴测试 {normal} 项通过。另用单独构建的 12 色向日葵验证 {dense} 项，包括分页、点击全部 12 个线轴和双位数的显示。额外测试将原关卡的每个染色编号拆成两个同色编号，正式目录及正式截图均使用原关卡。[12 色实屏](dense-spools/dense-spools-390.png) · [该尺寸逐轴步骤](dense-spools/checks-390.json)','',
        '在 376 × 668 的独立长名样例中，图库卡和编织标题分别跨行展示。我们直接对成图识别文字，核对最后一个词 Garden 及整段内容。相同方法核验了重织、退出、保存失败和作品不可用四个弹窗的正文。五种比例的 20 组弹窗都测量了标题至正文、正文至按钮的间距及按钮命中。[原倍文字、识别结果与截图来源](reading/inputs.json) · [光学读取](reading/observed.json) · [长标题图库](dense-spools/long-title-card-376.png) · [长标题编织页](dense-spools/long-title-weave-376.png) · [本机预览与发行包的长标题](long-display-title/verification.json)','',
        '## 字体与覆盖','','[3× 和小数缩放线轴](spool-densities/README.md) · [针脚单至三位编号测试](stitch-labels/verification.json)','',
        '品牌和页主标题保留衬线预览。分区标题 20、重点卡片和弹窗标题 22、正文和主按钮及线轴编号 16、状态文字 14 个逻辑像素。[普通发行包的字体与读数验证](packaged-fonts/verification.json)','',
        '本轮对照保留 macOS 本机标题预览，可以看到标题、品牌与正文在同一场景的实际字形。普通发行构建的标题来自包内 Rubik。每张 .type.json 记录处于画面范围内的活动 Text 组件、字体资源、字号和物理边界，覆层后可能同时存在被遮住的底层标签。PageRubik 与 Rubik 使用同一套字形并独立缓存。WarmProgressFiguresRegular 使用 Rubik 的等宽数字。','',
        ' | '.join(f'[{w} × {h} 主屏](pages-{w}.png)' for w,h in VIEWPORTS),'',
        '[主流程示例](after/flow-390.json) · [设置和标题字体原始数据](after/settings-390.type.json) · [实屏和控件位置](result.json) · [重织检查](runtime/replay-checks.json)','',
        '### 复跑','',
        '用独立工程副本构建 macOS Bootstrap Player，执行方法为 YarnScapes.Editor.ApprovedWarmBuild.Build。新旧主屏使用相同的本机字体预览，向日葵存档和五组窗口。先运行 --warm-game-review --warm-control-review --warm-type-review，再分别从全新输出目录运行 --warm-spool-review、--warm-replay-review 和普通截图模式。12 色测试仅在另一份独立源码副本中执行 --dense-copy，然后构建并运行 --warm-spool-review --warm-dense-fixture。每次均指定 --approved-warm-output 和全新的隔离目录。旧版字体坐标已按 PNG 哈希归档。如要复测它们，可在旧工作副本上仅启用 SaveTypeObservations 旁路记录，保留原有页面及旧版交互检查，运行后通过可选参数 --old-fonts 指向旧图目录。','',
        '```sh','python3 Tools/ReviewTypographySpool.py --baseline','python3 Tools/ReviewTypographySpool.py --dense-copy "$isolated_project"','python3 Tools/ReviewTypographySpool.py --ocr-inputs --run "$final_build_dir" --dense "$dense_build_dir"','swiftc Tools/ReadWarmReviewText.swift -o "$final_build_dir/read-text"','"$final_build_dir/read-text" Acceptance/2026-12-12/typography-spool-cleanup/reading/*.png > Acceptance/2026-12-12/typography-spool-cleanup/reading/observed.json','python3 Tools/ReviewTypographySpool.py --run "$final_build_dir" --dense "$dense_build_dir"','```','']
    where=lines.index('## 线轴与画板')
    rows=['## 字体调整','','390 × 844 的真实组件记录显示，作品名、分区标题、月份和弹窗标题改用 Rubik Medium。字标和页面主标题保留展示字体。正文字体与编号共用 Rubik 的字形。下表为选定控件的字体和逻辑字号。','',
          '|位置|同一段文字|改动前|本轮|','|---|---|---|---|']
    for it in r['detailRoles390']:
        rows.append(f"|{PAGES[it['page']]}|{it['text']}|{it['oldFace']} · {it['oldSize']:g}|{it['newFace']} · {it['newSize']:g}|")
    lines[where:where]=rows+['']
    (out/'README.md').write_text('\n'.join(lines))

def main():
    ap=argparse.ArgumentParser(description=__doc__);ap.add_argument('--baseline',action='store_true');ap.add_argument('--ocr-inputs',action='store_true');ap.add_argument('--dense-copy',type=Path)
    ap.add_argument('--run',type=Path);ap.add_argument('--old-fonts',type=Path);ap.add_argument('--dense',type=Path);ap.add_argument('--output',type=Path,default=ARCHIVE)
    args=ap.parse_args();args.output.mkdir(parents=True,exist_ok=True)
    if args.dense_copy:dense_fixture(args.dense_copy)
    if args.baseline:prepare_baseline(args.output)
    if args.old_fonts:attach_previous_fonts(args.output,args.old_fonts)
    if args.ocr_inputs:optical_inputs(args.output,args.run,args.dense)
    elif args.run:run_report(args.output,args.run,args.dense)

if __name__=='__main__':main()
