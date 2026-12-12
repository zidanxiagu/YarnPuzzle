#!/usr/bin/env python3
"""Verify cached native renders against immutable level data, not a visual approval."""
import argparse, hashlib, json
from pathlib import Path
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
def sha(p):return hashlib.sha256(p.read_bytes()).hexdigest()
def verify():
    archive=ROOT/'Design/Archive/RetiredGallery'
    folder=archive/'NativeGallery'
    manifest=json.loads((folder/'manifest.json').read_text())
    result={'scope':'Cache/source integrity, alpha coverage at original paintable cell centers, native dimensions. Texture beauty remains a visual review.','entries':[],'failures':[]}
    for entry in manifest['entries']:
        identity=entry['level'];source=archive/'Levels'/f'{identity}.json';png=folder/f'{identity}.png'
        level=json.loads(source.read_text());im=np.array(Image.open(png).convert('RGBA'));h,w=im.shape[:2]
        cells=np.array(level['cells']).reshape(level['height'],level['width'])
        xx=((np.arange(level['width'])+.5)*w/level['width']).astype(int)
        yy=((np.arange(level['height'])+.5)*h/level['height']).astype(int)
        alpha=im[np.ix_(yy,xx)][:,:,3]
        coverage=float((alpha[cells>=0]>=180).mean())
        item={'level':identity,'size':[w,h],'source_sha256_matches':sha(source)==entry['sourceSha256'],'render_sha256_matches':sha(png)==entry['pngSha256'],'paintable_center_coverage':coverage}
        result['entries'].append(item)
        if not item['source_sha256_matches'] or not item['render_sha256_matches']:result['failures'].append(identity+': stale cache')
        if abs(w/h-level['width']/level['height'])>.002:result['failures'].append(identity+': wrong aspect')
        if coverage<.995:result['failures'].append(identity+': missing paintable cell centers')
    return result
if __name__=='__main__':
    parser=argparse.ArgumentParser();parser.add_argument('--output',required=True,type=Path);args=parser.parse_args();result=verify();args.output.write_text(json.dumps(result,indent=2));print(json.dumps({'checked':len(result['entries']),'failures':result['failures']},indent=2));raise SystemExit(bool(result['failures']))
