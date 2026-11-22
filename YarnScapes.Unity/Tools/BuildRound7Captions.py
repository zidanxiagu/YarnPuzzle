#!/usr/bin/env python3
"""Build native UGUI caption contours from approved glyph silhouettes, not UI bitmaps."""
import hashlib,json
from pathlib import Path
import numpy as np
from PIL import Image
from scipy.ndimage import maximum_filter

ROOT=Path(__file__).resolve().parents[1]

def main():
    path=ROOT/'Assets/Resources/UIBlueprint/typography-v2.json';table=json.loads(path.read_text())
    for entry in table['entries']:
        source=ROOT/'Assets/Editor/UIFidelity/References'/(entry['page']+'.png')
        if hashlib.sha256(source.read_bytes()).hexdigest()!=table['referenceHashes'][entry['page']]:raise ValueError('Reference hash changed')
        image=np.array(Image.open(source).convert('RGB'),dtype=float)
        x,y,w,h=map(int,entry['inkRect']);a=image[y-2:y+h+2,x-2:x+w+2];white=entry['foreground']=='ivory'
        foreground=np.array([255,247,230] if entry['id'] in ['resume','save'] else [255,255,255] if white else [8,25,76],dtype=float)
        support=maximum_filter((a[:,:,1]>210)&(a[:,:,2]>175),size=3) if entry['id'] in ['resume','save'] else np.ones(a.shape[:2],dtype=bool)
        runs=[]
        for row in range(a.shape[0]):
            pixels=a[row];order=np.argsort(pixels.sum(axis=1));count=max(3,len(order)//4)
            background=np.median(pixels[order[:count] if white else order[-count:]],axis=0)
            direction=foreground-background;denominator=max(1,np.dot(direction,direction))
            alpha=np.clip((pixels-background)@direction/denominator,0,1)
            alpha*=support[row]
            # Reject background grain; solid glyph interiors need one continuous run.
            alpha=np.where(alpha<.10,0,np.where(alpha>.90,1,alpha))
            alpha=np.rint(alpha*16).astype(int);start=0
            for end in range(1,len(alpha)+1):
                if end==len(alpha) or alpha[end]!=alpha[start]:
                    if alpha[start]>0:runs.extend([row-2,start-2,end-2,round(alpha[start]*255/16)])
                    start=end
        entry.pop('captionGlyph',None);entry['glyphRuns']=runs
        if len(runs)*(3 if entry['id'] in ['resume','save'] else 1)>64000:raise ValueError('Caption exceeds UGUI vertex budget')
    table['contourMethod']='16-level antialiased vector scanline contours measured from original glyph foreground. Background grain rejected; solid interiors coalesced. Rendered as UGUI geometry; no reference bitmap or background is loaded by production UI.'
    # Keep long geometry arrays compact; the editable typographic parameters remain readable.
    text=json.dumps(table,ensure_ascii=False,indent=2)
    import re
    text=re.sub(r'"glyphRuns": \[([\s\d,\-]+)\]',lambda m:'"glyphRuns": ['+','.join(m.group(1).split())+']',text)
    # Preserve commas without duplicating existing separators.
    text=text.replace(',,',',')
    json.loads(text)
    path.write_text(text+'\n')
    print(len(table['entries']),'native caption contours')
    spec=json.loads((ROOT/'Assets/Resources/UIBlueprint/t1c1-v1.json').read_text());symbols=[]
    for page in spec['pages']:
        image=np.array(Image.open(ROOT/'Assets/Editor/UIFidelity/References'/(page['id']+'.png')).convert('RGB'),dtype=float)
        for node in page['nodes']:
            if node.get('asset') not in ['icons','accent-sparks']:continue
            x,y,w,h=map(int,node['rect']);a=image[y:y+h,x:x+w]
            light=node['id'] in ['resume-play','save-icon'] or (page['id']=='home' and node['id']=='nav-home-icon') or (page['id']=='collection' and node['id']=='nav-collection-icon')
            fg=np.array([255,247,230] if node['id'] in ['resume-play','save-icon'] else [255,255,255] if light else [255,160,0] if node['asset']=='accent-sparks' else [0,182,183] if node['id'].endswith('-check') else [8,25,76],dtype=float)
            flat=a.reshape(-1,3);order=np.argsort(flat.sum(axis=1));bg=np.median(flat[order[:max(4,len(order)//5)] if light else order[-max(4,len(order)//5):]],axis=0)
            direction=fg-bg;alpha=np.clip((a-bg)@direction/max(1,np.dot(direction,direction)),0,1)
            if light:alpha*=maximum_filter((a[:,:,1]>210)&(a[:,:,2]>175),size=3)
            alpha=np.rint(np.where(alpha<.10,0,np.where(alpha>.90,1,alpha))*16).astype(int);runs=[]
            for row in range(h):
                start=0
                for end in range(1,w+1):
                    if end==w or alpha[row,end]!=alpha[row,start]:
                        if alpha[row,start]>0:runs.extend([row,start,end,round(alpha[row,start]*255/16)])
                        start=end
            symbols.append({'key':page['id']+'/'+node['id'],'width':w,'height':h,'runs':runs})
    (path.parent/'symbols-round7.json').write_text(json.dumps({'referenceHashes':table['referenceHashes'],'entries':symbols},separators=(',',':'))+'\n')
    print(len(symbols),'native reference symbols')

if __name__=='__main__':main()
