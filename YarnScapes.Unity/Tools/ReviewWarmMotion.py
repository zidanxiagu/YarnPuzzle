#!/usr/bin/env python3
"""Package native Bootstrap motion recordings and settled collection/nav comparisons."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil
import subprocess
from PIL import Image, ImageDraw, ImageFont
import numpy as np

PROJECT = Path(__file__).resolve().parents[1]
ARCHIVE = PROJECT / 'Acceptance/2026-12-12/navigation-motion'
PREVIOUS = ARCHIVE.parent / 'typography-spool-cleanup/after'
SIZES = [(360,800),(376,668),(390,844),(576,768),(700,740)]
PAGES = {'collection-ongoing':'收藏 · 进行中','collection':'收藏 · 已完成','library':'图库','daily':'每日'}
CLIPS = {'tab':'底部导航','filter':'收藏筛选','open':'弹窗出现','dismiss':'弹窗关闭','play':'主按钮进入编织','spool':'切换线轴'}


def read(path):
    return json.loads(path.read_text())


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def ffmpeg(args):
    subprocess.run(['ffmpeg','-nostdin','-hide_banner','-loglevel','error','-y',*args],check=True)


def package_movies(root,out,build):
    items=[]
    for kind,title in CLIPS.items():
        source=root/kind
        meta=read(source/'clip.json')
        stamps=meta['frameTimes']
        assert meta['buildGUID']==build and len(stamps)==len(list(source.glob('*.png'))) and len(stamps)>6
        assert meta['width']==780 and meta['height']==1688 and 0<meta['pressedAt']<meta['releasedAt']<stamps[-1]
        assert all(b>a for a,b in zip(stamps,stamps[1:]))
        x,y,w,h=[meta['buttonPixels'][k] for k in ('x','y','width','height')]
        bounds=(round(x),round(y),round(x+w),round(y+h))
        hold=max(i for i,t in enumerate(stamps) if t<=meta['releasedAt'])
        a=np.asarray(Image.open(source/'000.png').convert('RGB').crop(bounds))
        b=np.asarray(Image.open(source/f'{hold:03}.png').convert('RGB').crop(bounds))
        changed=int(np.count_nonzero(np.max(np.abs(a.astype('int16')-b),axis=2)>5))
        assert changed>20,(kind,changed)
        if kind != 'spool':
            assert any(meta['transitioning']), kind
        paths=[]
        for i, timestamp in enumerate(stamps):
            delay = stamps[i + 1] - timestamp if i + 1 < len(stamps) else 1 / 60
            paths.extend([f"file '{i:03}.png'", 'option framerate 1000', f'duration {delay:.6f}'])
        paths.append(f"file '{len(stamps)-1:03}.png'")
        (source/'frames.ffconcat').write_text('\n'.join(paths)+'\n')
        ffmpeg(['-f','concat','-safe','0','-i',str(source/'frames.ffconcat'),'-vf','fps=60,scale=640:-2:flags=lanczos,format=yuv420p','-c:v','libx264','-preset','veryfast','-crf','18','-movflags','+faststart',str(out/f'{kind}.mp4')])
        items.append(dict(clip=kind,title=title,button=meta['button'],measuredFrames=len(stamps),captureTimes=stamps,pressedAt=meta['pressedAt'],releasedAt=meta['releasedAt'],nativeChangedPressPixels=changed,sha256=sha(out/f'{kind}.mp4')))
    concat = root / 'clips.ffconcat'
    concat.write_text(''.join(f"file '{(out/(k+'.mp4')).resolve()}'\n" for k in CLIPS))
    ffmpeg(['-f','concat','-safe','0','-i',str(concat),'-c','copy','-movflags','+faststart',str(out/'interactions.mp4')])
    return items


def collection_sheet(out):
    font_path='/System/Library/Fonts/STHeiti Medium.ttc'
    font=lambda n:ImageFont.truetype(font_path,n)
    def get_crop(folder,page,names):
        items={i['id']:i['pixels'] for i in read(folder/(page+'-390.controls.json'))['controls']}
        boxes = [items[name] for name in names]
        left = int(min(r['x'] for r in boxes)) - 10
        top = int(min(r['y'] for r in boxes)) - 8
        right = round(max(r['x'] + r['width'] for r in boxes)) + 10
        bottom = round(max(r['y'] + r['height'] for r in boxes)) + 8
        with Image.open(folder / (page + '-390.png')) as im:
            return im.convert('RGB').crop((max(0,left), max(0,top), min(im.width,right), min(im.height,bottom)))
    canvas=Image.new('RGB',(1016,395),'#f5f5f0')
    d=ImageDraw.Draw(canvas)
    d.text((18,12),'390 × 844 · 收藏筛选与底部导航',font=font(25),fill='#232925')
    for j,(folder,title) in enumerate(((PREVIOUS,'改动前'),(out/'screens','本轮'))):
        x = 18 + j * 500
        d.text((x,59),title,font=font(19),fill='#3f5045')
        for page,y,names in [('collection-ongoing',99,['MyInProgress','MyCompleted']),('collection',185,['MyInProgress','MyCompleted']),('collection',272,['TabMy','TabLibrary','TabDaily'])]:
            crop = get_crop(folder, page, names)
            size = (479, round(crop.height * 479 / crop.width))
            canvas.paste(crop.resize(size,Image.Resampling.LANCZOS),(x,y))
    canvas.save(out/'controls-390.png')


def package(game,motion,out,returns,replay):
    screens = out / 'screens'
    screens.mkdir(exist_ok=True,parents=True)
    films = out / 'films'
    films.mkdir(exist_ok=True)
    flows = []
    shots = []
    build = read(game/'flow-390.json')['buildGUID']
    for w,h in SIZES:
        flow = read(game / f'flow-{w}.json')
        assert flow['buildGUID']==build and all(c['passed'] for c in flow['checks'])
        shutil.copy2(game/f'flow-{w}.json',screens)
        flows.append({'size':[w,h],'checks':len(flow['checks'])})
        if returns:
            visit=read(returns/f'{2*w}x{2*h}.json')
            assert visit['buildGUID']==build and visit['windowAvailable'] and not visit['approvedDprOverride']
            assert len(visit['visits'])==5 and len({v['sha256'] for v in visit['visits']})==1 and visit['lastCardHitAfterDrag']
            flows[-1]['identicalLibraryVisits']=len(visit['visits'])
            flows[-1]['lastCardReachable']=True
        for page in PAGES:
            stem = f'{page}-{w}'
            src = game / (stem + '.png')
            meta = read(game / (stem + '.json'))
            assert meta['source']=='unity-bootstrap' and meta['buildGUID']==build and not meta['referenceOverlayVisible'] and meta['sha256']==sha(src)
            assert [meta['pixelWidth'],meta['pixelHeight']]==[2*w,2*h] and sha(PREVIOUS/(stem+'.png'))==read(PREVIOUS/(stem+'.json'))['sha256']
            for ext in ('.png', '.controls.json'):
                shutil.copy2(game / (stem + ext), screens)
            shots.append(dict(id=stem,sha256=meta['sha256']))
    notes={'buildGUID':build,'unity':meta['unityVersion'],'device':meta['graphicsDevice'],'flows':flows,'screens':shots,'films':package_movies(motion,films,build)}
    if replay:
        result=read(replay/'replay-checks.json')
        assert result['buildGUID']==build and all(c['passed'] for c in result['checks'])
        notes['replayChecks']=result['checks']
    (out/'verification.json').write_text(json.dumps(notes,indent=2,ensure_ascii=False)+'\n')
    collection_sheet(out)
    (out/'index.html').write_text((PROJECT/'Tools/Templates/WarmMotionReview.html').read_text())
    print('Native flow checks',sum(f['checks'] for f in flows),'paired screens',len(shots),'real clips',len(notes['films']))


if __name__=='__main__':
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument('game',type=Path)
    p.add_argument('motion',type=Path)
    p.add_argument('--returns',type=Path)
    p.add_argument('--replay',type=Path)
    p.add_argument('--output',type=Path,default=ARCHIVE)
    args = p.parse_args()
    package(args.game,args.motion,args.output,args.returns,args.replay)
