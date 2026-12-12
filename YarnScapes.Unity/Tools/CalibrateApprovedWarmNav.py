#!/usr/bin/env python3
"""Export the six approved footer glyphs from the source paths and compare their isolated renders."""
import argparse
import base64
import json
import math
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

from PIL import Image, ImageChops

from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, sha

PAGES = ('library', 'daily', 'collection')
SOURCE = PROJECT / 'Design/Reviews/2026-12-12-ui-and-levels/selected/friendly-nav.js'
DEFAULT = LOCK.parent / 'nav-icons'
MAC_CHROME = '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
SVG_FACTORY = """const fs=require('node:fs'),vm=require('node:vm');
const src=fs.readFileSync(process.argv[1],'utf8');
process.stdout.write(JSON.stringify(vm.runInNewContext(src+
  '\\nObject.fromEntries(Object.keys(friendlyNavDrawings).map(id=>[id,friendlyNavIcon(id)]))')));"""


def export_vectors(layout, target):
    draws = json.loads(subprocess.check_output(['node', '-e', SVG_FACTORY, str(SOURCE)]))
    vectors = {}
    for i, name in enumerate(PAGES):
        suffix = '' if i == 0 else f':{i+1}'
        for state in ('active', 'idle'):
            page = name if state == 'active' else PAGES[(i+1) % len(PAGES)]
            nodes = layout['screens'][page+'-390']['nodes']
            node = nodes['nav-art'+suffix]
            halo = nodes['nav-art-halo'+suffix]
            stroke = layout['styleTable'][node['appearance']]['color']
            halo_fill = layout['styleTable'][halo['appearance']]['svgFill']
            width, height = node['box'][2:]
            vector = draws[name].replace('<svg ', f'<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}" color="{stroke}" ', 1)
            vector = vector.replace('class="nav-art-halo"', f'class="nav-art-halo" fill="{halo_fill}"', 1)
            key = f'{name}-{state}'
            (target / (key+'.svg')).write_text(vector+'\n')
            vectors[key] = vector
    return vectors


def chrome_run(chrome, folder, page, flags):
    command = [chrome, '--headless=new', '--disable-gpu', '--no-first-run',
               '--disable-extensions', '--disable-background-networking', '--hide-scrollbars',
               '--user-data-dir='+str(folder/'profile'), *flags, page.as_uri()]
    return subprocess.run(command, check=True, text=True, stdout=subprocess.PIPE,
                          stderr=subprocess.PIPE, timeout=45).stdout


def rasterize(vectors, target, chrome, folder):
    # Decode and rasterize each standalone SVG as its own image, with no golden or page pixels.
    page = folder / 'vectors.html'
    page.write_text('''<!doctype html><meta charset="utf-8"><pre></pre><script>
    const assets=VECTORS;
    Promise.all(Object.entries(assets).map(async ([key,svg]) => {
      const image = new Image();
      image.src = 'data:image/svg+xml;charset=utf-8,'+encodeURIComponent(svg);
      await image.decode();
      const canvas = document.createElement('canvas');
      canvas.width = 98; canvas.height = 62;
      canvas.getContext('2d').drawImage(image,0,0,98,62);
      return [key,canvas.toDataURL().split(',')[1]];
    })).then(items=>document.querySelector('pre').textContent=JSON.stringify(Object.fromEntries(items)));
    </script>'''.replace('VECTORS', json.dumps(vectors)))
    dom = chrome_run(chrome, folder, page, ['--dump-dom', '--virtual-time-budget=5000'])
    art = json.loads(re.search(r'<pre>(.*?)</pre>', dom, flags=re.S)[1])
    if set(art) != set(vectors):
        raise ValueError('Incomplete SVG rasterization')
    for key, data in art.items():
        file = target / (key+'@2x.png')
        file.write_bytes(base64.b64decode(data, validate=True))
        with Image.open(file) as im:
            if im.size != (98,62) or im.mode != 'RGBA' or im.getchannel('A').getextrema() != (0,255):
                raise ValueError('Invalid transparent asset: '+key)


def metrics(left, right):
    if left.size != right.size:
        raise ValueError('Raster sizes differ')
    channels = ImageChops.difference(left.convert('RGB'), right.convert('RGB')).split()
    mask = ImageChops.lighter(channels[0], ImageChops.lighter(channels[1], channels[2]))
    return {'differentPixels':mask.width*mask.height-mask.histogram()[0], 'maxChannelDelta':mask.getextrema()[1]}


def compare(layout, baseline, vectors, target, chrome, folder):
    # Preserve the physical viewport and absolute paint origin. Moving vectors to an
    # atlas changes Skia edge coverage even when the CSS-pixel phase matches.
    cases, samples = [], []
    for case, screen in layout['screens'].items():
        page = case.split('-')[0]
        if page not in PAGES:
            continue
        width, height, scale = screen['viewport']
        if scale != 2:
            raise ValueError('Expected DPR 2')
        parts = {'inlineSvg':[], 'png2x':[]}
        for index, glyph in enumerate(PAGES):
            suffix = '' if index == 0 else f':{index+1}'
            x, y, w, h = screen['nodes']['nav-art'+suffix]['box']
            x, y = round(x*64)/64, round(y*64)/64
            asset = glyph+('-active' if page == glyph else '-idle')
            img = base64.b64encode((target/(asset+'@2x.png')).read_bytes()).decode()
            position = f'left:{math.floor(x+0.5)}px;top:{math.floor(y+0.5)}px'
            parts['inlineSvg'].append(f'<div style="{position}">{vectors[asset]}</div>')
            parts['png2x'].append(f'<div style="{position}"><img src="data:image/png;base64,{img}"></div>')
            crop = [math.floor(x*scale),math.floor(y*scale),math.ceil((x+w)*scale),math.ceil((y+h)*scale)]
            samples.append((case,asset,crop))
        for mode, elements in parts.items():
            name = case+'-'+mode
            page = folder/(name+'.html')
            page.write_text('<!doctype html><meta name="viewport" content="width=device-width,initial-scale=1">'
                            '<style>*{margin:0}html{background:white}div{position:absolute}'
                            'svg,img{display:block;width:49px;height:31px}</style>'+''.join(elements))
            cases.append(dict(name=name,width=width,height=height))
    (folder/'cases.json').write_text(json.dumps(cases))
    renderer = Path(__file__).with_name('RenderApprovedWarmNav.cjs')
    subprocess.run(['node',str(renderer),chrome,str(folder)],check=True,timeout=120)
    rows = []
    for case,asset,crop in samples:
        with Image.open(PROJECT/baseline['screens'][case]['path']) as ref:
            reference = ref.crop(crop)
            size = ref.size
        row = dict(case=case,asset=asset,referenceBox=crop,pixels=reference.width*reference.height)
        for mode in ('inlineSvg','png2x'):
            with Image.open(folder/(case+'-'+mode+'.png')) as actual:
                if actual.size != size:
                    raise ValueError('Viewport mismatch: '+case)
                row[mode] = metrics(reference,actual.crop(crop))
        rows.append(row)
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output',type=Path,default=DEFAULT)
    parser.add_argument('--chrome',default=shutil.which('google-chrome') or MAC_CHROME)
    args = parser.parse_args()
    target = args.output.resolve()
    if target == LOCK.parent or LOCK.parent in target.parents and DEFAULT not in (target,*target.parents):
        parser.error('Use nav-icons or a separate output directory')
    if SOURCE.parent in (target,*target.parents):
        parser.error('The approved review is read-only')
    baseline = json.loads(LOCK.read_text())
    if sha(LOCK) != LOCK_SHA256 or baseline_errors(baseline,PROJECT):
        raise ValueError('Approved inputs have changed')
    layout = json.loads((LOCK.parent/'layout.json').read_text())
    target.mkdir(parents=True,exist_ok=True)
    vectors = export_vectors(layout,target)
    with tempfile.TemporaryDirectory() as scratch:
        folder = Path(scratch)
        rasterize(vectors, target, args.chrome, folder)
        results = compare(layout, baseline, vectors, target, args.chrome, folder)
    summary = {}
    for mode in ('inlineSvg','png2x'):
        summary[mode] = dict(exactRegions=sum(r[mode]['differentPixels']==0 for r in results),
                             differentPixels=sum(r[mode]['differentPixels'] for r in results),
                             maxChannelDelta=max(r[mode]['maxChannelDelta'] for r in results))
    report = dict(scope='Isolated footer artwork in Chrome, on white at the locked coordinates',
                  chrome=subprocess.check_output([args.chrome,'--version'],text=True).strip(),
                  source=str(SOURCE.relative_to(PROJECT)),sourceSha256=sha(SOURCE),layoutSha256=sha(LOCK.parent/'layout.json'),
                  baselineSha256=LOCK_SHA256,regions=len(results),comparedPixels=sum(r['pixels'] for r in results),
                  paintPlacement='CSS border-box left/top rounded to nearest whole CSS pixel; reference crop uses floor/ceil at DPR 2',
                  summary=summary,results=results)
    (target/'calibration.json').write_text(json.dumps(report,indent=2)+'\n')
    print(json.dumps(summary))
    if len(results) != 45 or summary['inlineSvg']['differentPixels']:
        raise SystemExit('The isolated SVG calibration differs from the approved footer artwork')


if __name__ == '__main__':
    main()
