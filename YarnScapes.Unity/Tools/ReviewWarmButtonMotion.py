#!/usr/bin/env python3
"""Validate and archive actual Bootstrap button press/release evidence from a native player."""
import argparse
import hashlib
import json
import shutil
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw
from ReviewControlPolish import font

def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()

def difference(before,after):
    old=np.asarray(before.convert('RGBA'))
    current=np.asarray(after.convert('RGBA'))
    if old.shape!=current.shape:raise ValueError('Physical size changed')
    yy,xx=np.where(np.any(old!=current,axis=2))
    return {'pixels':len(xx),'physicalBox':None if not len(xx) else [int(xx.min()),int(yy.min()),int(xx.max()+1),int(yy.max()+1)]}

def main():
    p=argparse.ArgumentParser(description=__doc__);p.add_argument('capture',type=Path);p.add_argument('output',type=Path)
    args=p.parse_args();src=args.capture;out=args.output;out.mkdir(parents=True,exist_ok=True)
    checks=json.loads((src/'motion-checks.json').read_text())
    if checks['scene']!='Bootstrap' or not all(x['passed'] for x in checks['checks']):raise ValueError('Runtime checks')
    ids={c['id'] for c in checks['checks']}
    expected={'mesh-'+n for n in ('Category_All','TabLibrary','OpenSettings','LevelCard_level_90000003','Setting_Music','DialogConfirm','BrowseLibrary','MyCompleted')}
    expected.update({'scroll-cancels','primary-visual-only','exit-cancels','unscaled-hold','release-rebound','rapid-taps','keyboard-submit','disabled-during-hold','deactivate-reset','board-untouched'})
    if not expected.issubset(ids):raise ValueError('Missing '+str(expected-ids))
    log=Path(str(src)+'.log')
    lines=log.read_text(errors='replace').splitlines()
    if 'Approved warm capture completed.' not in lines or any('Exception:' in l or l.startswith('Assertion failed') for l in lines):raise ValueError('Player log')
    shutil.copy2(src/'motion-checks.json',out/'interactions.json')
    shutil.copy2(log,out/'player.log')
    png={};source={}
    for n in ('primary-rest','primary-held','spool-rest','spool-held','spool-rebound','spool-released'):
        file=src/(n+'.png');im=Image.open(file)
        if im.size!=(780,1688):raise ValueError(n)
        png[n]=im.convert('RGB');source[n]={'sha256':digest(file),'width':im.width,'height':im.height}
        shutil.copy2(file,out/file.name)
    delta={}
    for base,end in [('primary-rest','primary-held'),('spool-rest','spool-held'),('spool-rest','spool-rebound'),('spool-rest','spool-released')]:
        # Preserve alpha for the formal equality check as well as all three color channels.
        with Image.open(src/(base+'.png')) as a,Image.open(src/(end+'.png')) as b:metric=difference(a,b)
        if (end=='spool-released')!=(metric['pixels']==0):raise ValueError('Unexpected visual result '+end)
        delta[end]=metric
    d1=delta['primary-held']['physicalBox'];d2=delta['spool-held']['physicalBox'];over=delta['spool-rebound']['physicalBox']
    pad=8
    def padded(box):return (max(0,box[0]-pad),max(0,box[1]-pad),min(780,box[2]+pad),min(1688,box[3]+pad))
    primary=padded(d1);spool=padded([min(d2[0],over[0]),min(d2[1],over[1]),max(d2[2],over[2]),max(d2[3],over[3])])
    full=Image.new('RGB',(770,427),'#f5f5ef');draw=ImageDraw.Draw(full)
    ink='#263b2d';draw.text((14,6),'真实按钮的按压与释放',font=font(26),fill=ink)
    for i,(state,caption) in enumerate([('primary-rest','续玩按钮 · 静止'),('primary-held','续玩按钮 · 按住')]):
        x=14+i*373;draw.text((x,53),caption,font=font(16),fill=ink);full.paste(png[state].crop(primary),(x,83))
    for i,(state,caption) in enumerate([('spool-rest','静止'),('spool-held','按住'),('spool-rebound','回弹'),('spool-released','复位')]):
        x=17+i*189;draw.text((x,218),caption,font=font(16),fill=ink);full.paste(png[state].crop(spool),(x,248))
    full.save(out/'button-phases.png')
    scene_ids=[c for c in ids if c.startswith('coverage-')]
    data={'buildGUID':checks['buildGUID'],'unityVersion':checks['unityVersion'],'scene':checks['scene'],'nativeSize':[780,1688],
          'checks':len(ids),'scenesWithCoverage':len(scene_ids),'activeControlsPerState':{x['id'][9:]:len(x['detail'].split(',')) for x in checks['checks'] if x['id'].startswith('coverage-')},
          'screenshots':source,'rgbaDifferences':delta,'cropBoxes':{'primary':primary,'spool':spool},'logSha256':digest(log)}
    (out/'verification.json').write_text(json.dumps(data,ensure_ascii=False,indent=2)+'\n')
    lines=['# 按钮的按压、回弹与取消','',
           '[实际按钮的四个状态](button-phases.png) · [操作与网格读数](interactions.json) · [完整实屏指纹与像素核对](verification.json)','',
           f'使用 Unity {checks["unityVersion"]} 的独立 macOS Metal Player，在 390 × 844 逻辑视口、780 × 1688 原生像素下完成 {len(ids)} 项检查。八个游戏画面中的活动按钮都接入了同一反馈。分类、底栏、设置入口、作品卡、音乐开关、确认弹窗、每日浏览按钮、收藏分组均实测了按住时的图形尺寸、复位尺寸和命中区。','',
           '正式输入模块实际处理了作品卡拖动、按住后移出、三次快速点按、键盘提交、禁用与重新显示。时间缩放设为 0 时，线轴的可见网格仍压缩并短暂越过原尺寸，随后准确复位。整个过程保留向日葵原先的 240/720 针和 4 号选中轴。','',
           f'复位时新版整屏与按压前的 RGBA 差异为 {delta["spool-released"]["pixels"]} 像素。按住时，续玩按钮和线轴分别改变 {delta["primary-held"]["pixels"]}、{delta["spool-held"]["pixels"]} 个像素，变化范围保存在度量文件中。上图来自原生截图同一坐标的原倍裁片。','',
           '## 运行与查看','',
           '使用 Tools/RunApprovedWarmScaffold.sh 所用 Unity 版本和独立工程副本，以 YarnScapes.Editor.ApprovedWarmBuild.Build 构建 Bootstrap macOS Player。然后在独立输出目录中运行下面命令。','',
           '```sh','"$player" -screen-fullscreen 0 -screen-width 780 -screen-height 1688 --approved-warm-output "$fresh_output" --warm-motion-review -logFile "$fresh_output.log"','python3 Tools/ReviewWarmButtonMotion.py "$fresh_output" Acceptance/2026-12-12/navigation-motion/button-motion','```','',
           '[静止的线轴](spool-rest.png) · [按住](spool-held.png) · [回弹](spool-rebound.png) · [复位](spool-released.png) · [Player 日志](player.log)','']
    (out/'README.md').write_text('\n'.join(lines))
    print(len(ids),'native checks; restored RGBA difference',delta['spool-released']['pixels'])

if __name__=='__main__':main()
