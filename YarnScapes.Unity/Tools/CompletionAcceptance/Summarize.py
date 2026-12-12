"""Copy QA evidence into a portable folder. Excludes private device and signage data."""
import argparse,json,shutil,subprocess,statistics
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import numpy as np
def evidence(source,archive,platform):
    pw=archive/platform;pw.mkdir(parents=True,exist_ok=True)
    summary=[]
    for path in sorted(source.glob('*/run.json')):
        r=json.loads(path.read_text());dout=pw/path.parent.name;dout.mkdir(exist_ok=True);shutil.copy2(path,dout/'run.json')
        for pic in path.parent.glob('*.png'):shutil.copy2(pic,dout/pic.name)
        if r['kind']=='visual' and r['videoTimes']:
            out=dout/'complete.mp4';write_movie(path.parent,out,r['videoTimes'])
        a=np.asarray(r['frameMilliseconds'],dtype=float)
        info={k:r[k] for k in ('kind','nominalWidth','width','height','platform','model','renderer','unity','audioStarts','maxTouches','firstTouch','firstAction','lowCostRefraction','frames','targetFPS','vSync') if k in r}
        if len(a)>2:info.update(frameMedianMs=round(float(np.median(a)),2),frameP95Ms=round(float(np.percentile(a,95)),2),framesAbove20ms=int(sum(a>20)),framesAbove33ms=int(sum(a>33.34)))
        summary.append(info)
    for f in ['checks.txt','complete.txt']:
        if (source/f).exists():shutil.copy2(source/f,pw/f)
    (pw/'summary.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n')
    return summary
def write_movie(source,out,times):
    lst=source/'frames-actual-times.txt'; entries=[]
    if len(times)<2:return
    preview=np.asarray(Image.open(source/'whole.png').convert('RGB').resize((390,844)),dtype=float)
    sampleIndex=int(np.argmin(np.abs(np.asarray(times)-2.42)))
    sample=np.asarray(Image.open(source/f'frame-{sampleIndex:03}.jpg').convert('RGB'),dtype=float)
    if preview.shape!=sample.shape:
        preview=np.asarray(Image.open(source/'whole.png').convert('RGB').resize((sample.shape[1],sample.shape[0])),dtype=float)
    flip=float(np.mean(abs(preview-sample[::-1])))<float(np.mean(abs(preview-sample)))
    for i,t in enumerate(times):
        entries.append(f"file 'frame-{i:03}.jpg'")
        entries.append("option framerate 1000")
        entries.append(f"duration {max(.001,times[i+1]-t if i+1<len(times) else 1/30):.5f}")
    entries.append(f"file 'frame-{len(times)-1:03}.jpg'");entries.append("option framerate 1000");lst.write_text('\n'.join(entries)+'\n')
    wav=Path(__file__).resolve().parents[2]/'Assets/Resources/Audio/woven_finish.wav'
    subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-y','-f','concat','-safe','0','-i',str(lst),'-ss',str(max(0,times[0])),'-i',str(wav),'-map','0:v:0','-map','1:a:0','-vf',('vflip,' if flip else '')+'fps=30,format=yuv420p','-t',str(times[-1]-times[0]+1/30),'-c:v','libx264','-crf','18','-c:a','aac','-b:a','160k','-movflags','+faststart',str(out)],check=True)
def contact(dest):
    samples=sorted((dest/'macOS').glob('visual-*'),key=lambda p:int(p.name.split('-')[1]))
    if not samples:return
    columns=[('needle-entry','0.34 s'),('whole','2.42 s'),('fold-left','2.84 s'),('fold-right','3.12 s'),('saved','4.60 s')]
    font=ImageFont.truetype('/System/Library/Fonts/Supplemental/Arial.ttf',17)
    out=Image.new('RGB',(1020,44+len(samples)*188),'#faf8f2');d=ImageDraw.Draw(out)
    for j,(_,label) in enumerate(columns):d.text((130+j*175,12),label,font=font,fill='#253b31')
    for i,folder in enumerate(samples):
        width=folder.name.split('-')[1];r=json.loads((folder/'run.json').read_text());y=42+i*188
        d.text((14,y+72),width+' x',font=font,fill='#263b32');d.text((14,y+94),str(r['nominalHeight']),font=font,fill='#263b32')
        for j,(name,_) in enumerate(columns):
            f=folder/(name+'.png')
            if not f.exists():continue
            im=Image.open(f).convert('RGB');im.thumbnail((160,180),Image.Resampling.LANCZOS)
            out.paste(im,(100+j*175+(160-im.width)//2,y+(180-im.height)//2))
    out.save(dest/'five-sizes.png')
if __name__=='__main__':
    q=argparse.ArgumentParser();q.add_argument('source',type=Path);q.add_argument('archive',type=Path);q.add_argument('platform');a=q.parse_args()
    r=evidence(a.source,a.archive,a.platform)
    if a.platform=='macOS':contact(a.archive)
    print(len(r),'runs')
