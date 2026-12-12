#!/usr/bin/env python3
"""Prepare or verify native standalone Player frames containing the actual category and navigation controls."""
import argparse
import json
import math
from pathlib import Path
from PIL import Image

from CalibrateWarmNavButtons import inputs
from CheckApprovedWarmCategories import geometry
from VerifyApprovedWarmUI import LOCK_SHA256, compare_pixels, sha


def configuration():
    _, _, all_nav = inputs()
    nav = {s['width']:s for s in all_nav if s['id'].startswith('library-')}
    result = []
    for category, box, golden in geometry():
        width = category['width']
        sample = {**category, 'buttons':nav[width]['buttons']}
        x,y,w,h = box
        region = [math.floor(x*2),math.floor(y*2),math.ceil((x+w)*2),math.ceil((y+h)*2)]
        areas = [('categories',region),*((b['role'],b['compare']) for b in sample['buttons'])]
        result.append((sample,areas,golden))
    return result


def check(folder, matrix):
    results, builds, versions, errors = [],set(),set(),[]
    for s,regions,golden in matrix:
        key = f'library-{s["width"]}'
        png = folder/(key+'.png')
        meta = json.loads((folder/(key+'.json')).read_text())
        w,h = s['width'],s['height']
        cats = [b['caption'] for b in s['tabs']]
        expected = dict(source='unity-standalone-controls', page='library', scene='ApprovedWarmControlPlayer',
                        captureMethod='ScreenCapture.CaptureScreenshotAsTexture', sha256=sha(png), category='All', nav='library',
                        categoryClicks=cats[1:]+cats[:1], navClicks=['daily','collection','library'],
                        logicalWidth=w, logicalHeight=h, pixelWidth=w*2,pixelHeight=h*2,dpr=2)
        errors.extend(f'{key}.{k}' for k,v in expected.items() if meta.get(k)!=v)
        errors.extend(f'{key}.safeArea.{k}' for k,v in dict(x=0,y=0,width=w*2,height=h*2).items() if meta['safeArea'].get(k)!=v)
        builds.add(meta.get('buildGUID'))
        versions.add(meta.get('unityVersion'))
        if not meta.get('graphicsDevice'): errors.append(key+'.graphicsDevice')
        with Image.open(png) as actual, Image.open(golden) as ref:
            if actual.mode!='RGBA' or actual.size!=(w*2,h*2) or ref.size!=actual.size:
                raise ValueError(f'Unexpected native RGBA frame {key}')
            for name, region in regions:
                r=tuple(region)
                measure=compare_pixels(ref.crop(r),actual.crop(r),folder/(key+'-'+name+'.diff.png'))
                results.append(dict(case=key,control=name,referenceBox=r,**measure))
    if len(builds)!=1 or not all(builds) or len(versions)!=1 or not all(versions):
        errors.append('Player version or build differs between frames')
    exact=sum(m['differentPixels']==0 for m in results)
    report=dict(scope='Actual standalone sample Player screens, containing category strip and three native navigation glyphs.',
                baselineSha256=LOCK_SHA256, buildGUID=sorted(builds), unityVersions=sorted(versions), frames=len(matrix),
                exactRegions=exact,regions=len(results),comparedPixels=sum(m['pixels'] for m in results),
                differentPixels=sum(m['differentPixels'] for m in results),maxChannelDelta=max(m['maxChannelDelta'] for m in results),
                errors=errors,passed=not errors and exact==20 and len(results)==20,cases=results)
    (folder/'result.json').write_text(json.dumps(report,indent=2)+'\n')
    print(f'{exact}/20 RGBA regions match. {len(errors)} metadata errors.')
    return report['passed']


if __name__=='__main__':
    parser=argparse.ArgumentParser(description=__doc__)
    mode=parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--fixture',type=Path,help='new output directory')
    mode.add_argument('--captures',type=Path,help='actual sample Player output')
    args=parser.parse_args()
    matrix=configuration()
    content={'cases':[s for s,_,_ in matrix]}
    if args.fixture:
        args.fixture.mkdir(parents=True,exist_ok=False)
        (args.fixture/'fixture.json').write_text(json.dumps(content,indent=2)+'\n')
    else:
        if json.loads((args.captures/'fixture.json').read_text())!=content:
            raise ValueError('Fixture differs from locked layout')
        raise SystemExit(0 if check(args.captures,matrix) else 1)
