#!/usr/bin/env python3
"""Verify actual production rects AND rendered glyph pixels, separately from art fidelity."""
import argparse,hashlib,json
from pathlib import Path
import numpy as np
from PIL import Image

ROOT=Path(__file__).resolve().parents[1]

def pixel_bounds(image,expected,ivory):
    x,y,w,h=expected;l=max(0,int(x)-8);t=max(0,int(y)-8);r=min(image.shape[1],int(x+w)+8);b=min(image.shape[0],int(y+h)+8)
    v=image[t:b,l:r]
    m=(v[:,:,0]>210)&(v[:,:,1]>180)&(v[:,:,2]>130) if ivory else (v[:,:,0]<80)&(v[:,:,1]<100)&(v[:,:,2]<180)&(v[:,:,2]>v[:,:,0])
    rows=np.flatnonzero(m.sum(axis=1)>1);groups=np.split(rows,np.where(np.diff(rows)>1)[0]+1);groups=[g for g in groups if len(g)>3]
    if not groups:return None
    group=max(groups,key=lambda g:m[g].sum());m[:group[0]]=False;m[group[-1]+1:]=False
    ys,xs=np.where(m)
    return [int(l+xs.min()),int(t+ys.min()),int(xs.max()-xs.min()+1),int(ys.max()-ys.min()+1)]

def delta(a,b):return max(abs(x-y) for x,y in zip(a,b))

def caption_mask(image,rect,ivory):
    x,y,w,h=map(int,rect);v=image[max(0,y-2):y+h+2,max(0,x-2):x+w+2]
    return (v[:,:,0]>210)&(v[:,:,1]>180)&(v[:,:,2]>130) if ivory else (v[:,:,0]<80)&(v[:,:,1]<100)&(v[:,:,2]<180)&(v[:,:,2]>v[:,:,0])

def coral_bounds(image,rect):
    x,y,w,h=map(int,rect);l=max(0,x-4);t=max(0,y-4);r=min(image.shape[1],x+w+4);b=min(image.shape[0],y+h+4)
    v=image[t:b,l:r].astype(float)
    m=(v[:,:,0]>80)&(v[:,:,1]<130)&(v[:,:,2]<135)&(v[:,:,0]>1.8*v[:,:,1])&(v[:,:,0]>1.8*v[:,:,2])
    ys,xs=np.where(m)
    return [int(l+xs.min()),int(t+ys.min()),int(xs.max()-xs.min()+1),int(ys.max()-ys.min()+1)] if len(xs) else None

def digest(path):return hashlib.sha256(path.read_bytes()).hexdigest()

def verify(folder):
    spec=json.loads((ROOT/'Assets/Resources/UIBlueprint/t1c1-v1.json').read_text())
    typefile=ROOT/'Assets/Resources/UIBlueprint/typography-v2.json'
    type_spec=json.loads(typefile.read_text());typography=type_spec['entries']
    report={'scope':'Round-7 control bounds, coral body bounds and shared-caption foreground silhouette overlap; NOT full-page artwork/material approval.','source_directory':spec['sourceDirectory'],'typography_sha256':digest(typefile),'pages':[],'failures':[]}
    for page in spec['pages']:
        name=page['id'];path=folder/(name+'.layout.json')
        data=json.loads(path.read_text());im=Image.open(folder/(name+'.png')).convert('RGB');pixels=np.array(im)
        reference=ROOT/'Assets/Editor/UIFidelity/References'/(name+'.png')
        ref_pixels=np.array(Image.open(reference).convert('RGB'))
        result={'page':name,'actual_sha256':digest(folder/(name+'.png')),'reference_sha256':digest(reference),'rects':[],'text':[],'button_bodies':[]}
        if result['reference_sha256']!=type_spec['referenceHashes'][name]:report['failures'].append(name+': reference changed since typography measurement')
        if im.size!=(941,1672):report['failures'].append(name+': capture is not native 941×1672')
        actual={e['id']:e for e in data['elements']}
        for node in page['nodes']:
            if node['id']=='background':continue
            record={'id':node['id'],'expected':node['rect']}
            if node['id'] not in actual:record['missing']=True;report['failures'].append(name+': missing '+node['id'])
            else:
                record['actual']=actual[node['id']]['rect'];record['max_delta']=delta(record['expected'],record['actual'])
                if record['max_delta']>.5:report['failures'].append(name+': rect '+node['id'])
            result['rects'].append(record)
            if node.get('style')=='coral':
                body={'id':node['id'],'expected':coral_bounds(ref_pixels,node['rect']),'actual':coral_bounds(pixels,node['rect'])}
                body['max_delta']=delta(body['expected'],body['actual']) if body['expected'] and body['actual'] else 999
                if body['max_delta']>4:report['failures'].append(name+': visible button body '+node['id'])
                result['button_bodies'].append(body)
        for style in (e for e in typography if e['page']==name):
            item=actual.get(style['id']);row={'id':style['id'],'reference_text':style['text'],'expected':style['inkRect']}
            if not item:continue
            row['actual_text']=item.get('text');row['display_text']=item.get('displayText');row['glyph_quad']=item.get('glyphRect')
            row['same_caption']=item.get('text')==style['text']
            if row['same_caption']:
                row['pixels']=pixel_bounds(pixels,style['inkRect'],style.get('foreground')=='ivory')
                row['max_pixel_delta']=delta(row['expected'],row['pixels']) if row['pixels'] else 999
                if row['display_text']!=style['text']:report['failures'].append(name+': reference caption truncated '+style['id'])
                if row['max_pixel_delta']>2:report['failures'].append(name+': glyph pixels '+style['id'])
                target=caption_mask(ref_pixels,style['inkRect'],style.get('foreground')=='ivory');rendered=caption_mask(pixels,style['inkRect'],style.get('foreground')=='ivory')
                row['foreground_iou']=float((target&rendered).sum()/max(1,(target|rendered).sum()))
                if row['foreground_iou']<.90:report['failures'].append(name+': glyph silhouette '+style['id'])
            result['text'].append(row)
        report['pages'].append(result)
    report['layout_and_shared_type_pass']=not report['failures']
    return report

def main():
    parser=argparse.ArgumentParser();parser.add_argument('folder',type=Path);parser.add_argument('--output',type=Path);args=parser.parse_args()
    report=verify(args.folder)
    if args.output:args.output.write_text(json.dumps(report,ensure_ascii=False,indent=2))
    print(json.dumps({'failures':report['failures'],'rects':sum(len(p['rects']) for p in report['pages']),'shared_captions':sum(t['same_caption'] for p in report['pages'] for t in p['text'])},ensure_ascii=False,indent=2))
    for p in report['pages']:
        for t in p['text']:
            if t['same_caption']:print(p['page'],t['id'],t['expected'],'→',t['pixels'],'delta',t['max_pixel_delta'])
    return 0 if report['layout_and_shared_type_pass'] else 1
if __name__=='__main__':raise SystemExit(main())
