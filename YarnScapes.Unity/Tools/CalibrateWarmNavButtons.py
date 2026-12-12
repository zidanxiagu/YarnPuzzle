#!/usr/bin/env python3
"""Bake white-background navigation glyphs from source SVGs, prepare a native fixture, or verify the rendered buttons."""
import argparse
import hashlib
import json
import math
import shutil
import subprocess
import tempfile
from pathlib import Path

from PIL import Image

from CalibrateApprovedWarmNav import MAC_CHROME, PAGES, SOURCE, export_vectors
from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, compare_pixels, sha

ASSETS = PROJECT / 'Assets/Resources/ApprovedWarmNav'
LAYOUT = LOCK.parent / 'layout.json'
TILE = (98, 62)
COLUMNS = 5


def inputs():
    if sha(LOCK) != LOCK_SHA256:
        raise ValueError('Approved lock changed')
    baseline = json.loads(LOCK.read_text())
    # Baking verifies the design inputs without opening any approved screenshot.
    for path in (SOURCE, LAYOUT):
        if sha(path) != baseline['dependencies'][path.relative_to(PROJECT).as_posix()]:
            raise ValueError(f'Unpinned source: {path}')
    layout = json.loads(LAYOUT.read_text())
    cases = []
    for viewport in baseline['viewports']:
        for active, page in enumerate(PAGES):
            name = f'{page}-{viewport["width"]}'
            screen = layout['screens'][name]
            width, height, dpr = screen['viewport']
            if dpr != 2:
                raise ValueError('Expected density 2')
            nodes = screen['nodes']
            buttons = []
            for i, role in enumerate(PAGES):
                button = next(n for n in nodes.values() if n.get('text') == role.title() and n['box'][1] >= nodes['footer']['box'][1])
                x, y, w, h = nodes['nav-art' + (f':{i+1}' if i else '')]['box']
                x, y = round(x*64)/64, round(y*64)/64
                if (w*dpr, h*dpr) != TILE:
                    raise ValueError('Unexpected glyph size')
                buttons.append(dict(role=role, bounds=button['box'], x=math.floor(x+.5), y=math.floor(y+.5),
                                    compare=[math.floor(x*dpr),math.floor(y*dpr),math.ceil((x+w)*dpr),math.ceil((y+h)*dpr)]))
            cases.append(dict(id=name, active=active, width=width, height=height, buttons=buttons))
    return baseline, layout, cases


def bake(layout, cases, chrome):
    tiles, known, profiles = [], {}, {}
    with tempfile.TemporaryDirectory() as tmp:
        work = Path(tmp)
        vectors = export_vectors(layout, work)
        for s in cases:
            markup = []
            for i, button in enumerate(s['buttons']):
                art = button['role'] + ('-active' if i == s['active'] else '-idle')
                markup.append(f'<div style="left:{button["x"]}px;top:{button["y"]}px">{vectors[art]}</div>')
            # Only these three generated SVGs exist in the source viewport.
            (work / (s['id']+'.html')).write_text('<!doctype html><meta name="viewport" content="width=device-width,initial-scale=1">'
                '<style>*{margin:0}html{background:white}div{position:absolute}svg{display:block;width:49px;height:31px}</style>'
                + ''.join(markup))
        (work/'cases.json').write_text(json.dumps([dict(name=s['id'], width=s['width'], height=s['height']) for s in cases]))
        subprocess.run(['node', str(Path(__file__).with_name('RenderApprovedWarmNav.cjs')), chrome, str(work)], check=True, timeout=120)
        for s in cases:
            profile = profiles.setdefault(s['width'], dict(width=s['width'], height=s['height'], active=[-1]*3, idle=[-1]*3))
            with Image.open(work/(s['id']+'.png')) as source:
                if source.size != (s['width']*2, s['height']*2):
                    raise ValueError('Wrong source viewport')
                for i, button in enumerate(s['buttons']):
                    x, y = button['x']*2, button['y']*2
                    tile = source.crop((x,y,x+TILE[0],y+TILE[1])).convert('RGBA')
                    if tile.getchannel('A').getextrema() != (255,255):
                        raise ValueError('The icon contains non-opaque pixels')
                    digest = hashlib.sha256(tile.tobytes()).hexdigest()
                    if digest not in known:
                        known[digest] = len(tiles)
                        tiles.append(tile)
                    state = 'active' if s['active'] == i else 'idle'
                    previous = profile[state][i]
                    if previous != -1 and previous != known[digest]:
                        raise ValueError('An idle glyph changed between pages')
                    profile[state][i] = known[digest]
    atlas = Image.new('RGBA', (COLUMNS*TILE[0], math.ceil(len(tiles)/COLUMNS)*TILE[1]), 'white')
    for index, tile in enumerate(tiles):
        atlas.paste(tile, (index%COLUMNS*TILE[0], index//COLUMNS*TILE[1]))
    ASSETS.mkdir(exist_ok=True)
    atlas.save(ASSETS/'icons.png')
    mapping = dict(columns=COLUMNS, tileWidth=TILE[0], tileHeight=TILE[1], uniqueTiles=len(tiles), profiles=list(profiles.values()))
    (ASSETS/'mapping.json').write_text(json.dumps(mapping, indent=2)+'\n')
    print(f'Baked {len(tiles)} distinct SVG glyph samples for 45 positions into {atlas.width} × {atlas.height}.')


def check(folder, baseline, cases):
    if json.loads((folder/'fixture.json').read_text()) != {'cases':cases}:
        raise ValueError('Native geometry differs from locked fixture')
    rows, event_count = [], 0
    for s in cases:
        expected_state_order = [(s['active']+step)%3 for step in (1,2,3)]
        events = json.loads((folder/(s['id']+'.json')).read_text())
        if events['selectedAfterRaycast'] != expected_state_order or events['selectedAfterRaycast'][-1] != s['active']:
            raise ValueError('Pointer did not activate the expected button')
        event_count += len(expected_state_order)
        target = baseline['screens'][s['id']]
        golden = PROJECT / target['path']
        if sha(golden) != target['sha256']:
            raise ValueError('Approved pixels changed')
        png = folder/(s['id']+'.png')
        with Image.open(png) as frame, Image.open(golden) as expected:
            if frame.mode != 'RGBA' or frame.size != (s['width']*2,s['height']*2) or expected.size != frame.size:
                raise ValueError('Missing full native RGBA buffer')
            for i, button in enumerate(s['buttons']):
                rect = tuple(button['compare'])
                diff = compare_pixels(expected.crop(rect),frame.crop(rect),folder/(s['id']+'-'+button['role']+'.diff.png'))
                rows.append(dict(case=s['id'], role=button['role'], glyph=button['role']+('-active' if s['active']==i else '-idle'), selected=s['active']==i, referenceBox=rect,
                                 actualSha256=sha(png), **diff))
    exact = sum(r['differentPixels'] == 0 for r in rows)
    result = dict(scope='Native UGUI Button glyph RGBA regions, fixed white footer, DPR 2.',
                  unity=json.loads((folder/'device.json').read_text()), baselineSha256=LOCK_SHA256,
                  sourceJsSha256=sha(SOURCE), layoutSha256=sha(LAYOUT), atlasSha256=sha(ASSETS/'icons.png'),
                  mappingSha256=sha(ASSETS/'mapping.json'), pointerActivations=event_count,
                  regions=len(rows), exactRegions=exact, comparedPixels=sum(r['pixels'] for r in rows),
                  differentPixels=sum(r['differentPixels'] for r in rows), maxChannelDelta=max(r['maxChannelDelta'] for r in rows),
                  passed=exact==45 and event_count==45, cases=rows)
    (folder/'result.json').write_text(json.dumps(result,indent=2)+'\n')
    print(f'{exact}/45 RGBA areas match; {event_count}/45 native button activations.')
    return result['passed']


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument('--bake', action='store_true', help='regenerate the atlas and mapping from the approved vector sources')
    mode.add_argument('--fixture', type=Path, help='create a new native calibration output directory')
    mode.add_argument('--captures', type=Path, help='compare native screenshots and observed pointer events')
    parser.add_argument('--chrome', default=shutil.which('google-chrome') or MAC_CHROME)
    args = parser.parse_args()
    baseline, layout, cases = inputs()
    if args.bake:
        bake(layout,cases,args.chrome)
    elif args.fixture:
        args.fixture.mkdir(parents=True,exist_ok=False)
        (args.fixture/'fixture.json').write_text(json.dumps({'cases':cases},indent=2)+'\n')
    else:
        raise SystemExit(0 if check(args.captures,baseline,cases) else 1)
