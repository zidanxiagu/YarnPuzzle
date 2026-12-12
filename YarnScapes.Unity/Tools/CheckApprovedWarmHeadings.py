#!/usr/bin/env python3
"""Measure every approved heading on five viewports; optionally compare two supplied trial font files."""
import argparse
import base64
import hashlib
import html
import json
import re
import shutil
import subprocess
import tempfile
from pathlib import Path

from fontTools.pens.recordingPen import DecomposingRecordingPen
from fontTools.ttLib import TTCollection, TTFont

from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, sha

SYSTEM = Path('/System/Library/Fonts/Supplemental/Baskerville.ttc')
SYSTEM_SHA = '11f63e492099fbcfb50ad4f2ac373485af16c049fd6c975ef4ea79ae53222ef9'
FACES = {'Baskerville':400,'Baskerville-SemiBold':600}
CHROME = shutil.which('google-chrome') or '/Applications/Google Chrome.app/Contents/MacOS/Google Chrome'
MEASURE = Path(__file__).with_name('MeasureApprovedWarmLayout.cjs')


def digest(value):
    return hashlib.sha256(json.dumps(value,separators=(',',':')).encode()).hexdigest()


def headings(layout):
    rows = []
    for screen, view in layout['screens'].items():
        for node, item in view['nodes'].items():
            style = layout['styleTable'][item['appearance']]
            faces = style.get('faces',[])
            if not any(face[1] in FACES for face in faces):
                continue
            if len(faces) != 1 or faces[0][2] or len(item['textRects']) != 1:
                raise ValueError('Unexpected title fallback or line break: '+screen+'/'+node)
            _, size, weight, line, tracking, align = style['typography']
            rows.append(dict(screen=screen, node=node, viewport=view['viewport'], text=item['text'],
                             font=faces[0][1], size=size, weight=weight, lineHeight=line,
                             tracking=tracking, align=align, box=item['box'], textRect=item['textRects'][0]))
    return rows


def description(font):
    names = font['name']
    return dict(family=names.getDebugName(1),style=names.getDebugName(2),postScript=names.getDebugName(6),
                version=names.getDebugName(5),copyright=names.getDebugName(0),fsType=font['OS/2'].fsType,
                weight=font['OS/2'].usWeightClass,unitsPerEm=font['head'].unitsPerEm)


def glyph_signature(font, chars):
    glyphs = font.getGlyphSet()
    cmap = font.getBestCmap()
    result = {}
    for char in chars:
        if ord(char) not in cmap:
            result[char] = None
            continue
        name = cmap[ord(char)]
        pen = DecomposingRecordingPen(glyphs)
        glyphs[name].draw(pen)
        # Only hashes and equality leave memory. No outlines or reusable glyph images are saved.
        result[char] = digest((font['head'].unitsPerEm, font['hmtx'][name], pen.value))
    return result


def compare_faces(reference, candidates, rows):
    results = {}
    for ps, file in candidates.items():
        with TTFont(file, lazy=True) as candidate:
            chars = sorted(set(''.join(r['text'] for r in rows if r['font'] == ps)))
            expected = glyph_signature(reference[ps],chars)
            observed = glyph_signature(candidate,chars)
            results[ps] = dict(fileName=file.name,sha256=sha(file),metadata=description(candidate),
                               characterCount=len(chars),missing=[c for c in chars if observed[c] is None],
                               differentOutlineOrAdvance=[c for c in chars if expected[c] != observed[c]])
    return results


def compare_in_browser(chrome, folder, candidates, rows):
    # Self-contained local probe. No installed font file is copied from the host.
    # The browser compares both shaped strings at the same subpixel position. No pixels are exported.
    sources = {face:base64.b64encode(candidates[face].read_bytes()).decode() if candidates else None for face in FACES}
    page = folder/'probe.html'
    script = Path(__file__).with_name('ProbeApprovedWarmHeadingText.js').read_text()
    page.write_text('<!doctype html><meta charset="utf-8"><pre id="result"></pre><script>const fonts='+
                    json.dumps(sources)+';const rows='+json.dumps(rows)+';\n'+script+'</script>')
    command = [chrome,'--headless=new','--disable-gpu','--no-first-run','--disable-extensions',
               '--disable-background-networking','--user-data-dir='+str(folder/'profile'),'--dump-dom',
               '--virtual-time-budget=10000',page.as_uri()]
    proc = subprocess.run(command,check=True,stdout=subprocess.PIPE,stderr=subprocess.PIPE,text=True,timeout=60)
    match = re.search(r'<pre id="result">([^<]+)</pre>',proc.stdout)
    if not match:
        raise ValueError('Font probe returned no data')
    measured = json.loads(html.unescape(match[1]))
    if isinstance(measured,dict) or len(measured)!=len(rows):
        raise ValueError('Font probe failed: '+str(measured)[:200])
    return measured


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--output',type=Path,required=True)
    parser.add_argument('--regular',type=Path)
    parser.add_argument('--semibold',type=Path)
    parser.add_argument('--chrome',default=CHROME)
    args = parser.parse_args()
    if bool(args.regular) != bool(args.semibold):
        parser.error('Supply both font files')
    if not SYSTEM.is_file() or sha(SYSTEM) != SYSTEM_SHA:
        parser.error('This reference measurement requires the approved macOS Baskerville TTC version')
    if sha(LOCK)!=LOCK_SHA256 or baseline_errors(json.loads(LOCK.read_text()),PROJECT):
        parser.error('Approved inputs changed')
    layout = LOCK.parent/'layout.json'
    expected = headings(json.loads(layout.read_text()))
    target = args.output.resolve()
    protected = [LOCK.parent, PROJECT/'Assets', PROJECT/'Design/Reviews']
    if any(target == p or p in target.parents for p in protected):
        parser.error('Choose an acceptance or temporary output directory')
    candidates = {'Baskerville':args.regular,'Baskerville-SemiBold':args.semibold} if args.regular else {}
    for path in candidates.values():
        if path.suffix.lower() not in ('.ttf','.otf') or not path.is_file():
            parser.error('A candidate must be an existing, individually supplied TTF or OTF')
        if Path('/System/Library/Fonts') in path.resolve().parents:
            parser.error('System files are reserved for the local-only reference')
    candidate = {'status':'NOT_SUPPLIED'}
    with tempfile.TemporaryDirectory() as scratch:
        folder = Path(scratch)
        fresh = folder/'measured.json'
        subprocess.run(['node',str(MEASURE),'--chrome',args.chrome,'--output',str(fresh)],check=True,timeout=180)
        actual_layout=json.loads(fresh.read_text())
        actual=headings(actual_layout)
        if expected!=actual or len(actual)!=80 or len(actual_layout['screens'])!=20:
            raise ValueError('Fresh title text, geometry, face or matrix differs from the locked fixture')
        ttc=TTCollection(SYSTEM,lazy=True)
        try:
            fonts={f['name'].getDebugName(6):f for f in ttc.fonts if f['name'].getDebugName(6) in FACES}
            summary={ps:description(font) for ps,font in fonts.items()}
            local_probes=compare_in_browser(args.chrome,folder,{},actual)
            if any(not v['domRangeEqual'] or v['differentPixels'] for v in local_probes):
                raise ValueError('Local font probe failed its same-face control')
            if candidates:
                cs=compare_faces(fonts,candidates,actual)
                probes=compare_in_browser(args.chrome,folder,candidates,actual)
                different=[v for v in probes if not v['domRangeEqual'] or v['differentPixels']!=0]
                candidate=dict(status='TECHNICAL_MATCH' if not different and not any(x['differentOutlineOrAdvance'] for x in cs.values()) else 'DIFFERS',
                               fonts=cs,probes=probes,exactShapedTextRuns=len(probes)-len(different))
        finally:
            for font in ttc.fonts:font.close()
    report=dict(scope='Local macOS approved reference and optional technical font comparison; no game packaging',
                reference=dict(screens=20,headingInstances=len(actual),pixelExactScreens=20,
                               isolatedSameFaceExactRuns=len(local_probes),
                               distinctTitles=sorted({r['text'] for r in actual}),browser=actual_layout['browser'],
                               sourceFile=SYSTEM.name,sourceSha256=SYSTEM_SHA,faces=summary,rows=actual),
                candidate=candidate,distribution='RIGHTS_NOT_VERIFIED_BY_TOOL')
    target.mkdir(parents=True,exist_ok=True)
    (target/'headings.json').write_text(json.dumps(report,indent=2,ensure_ascii=False)+'\n')
    print('80 heading instances, 20 original screen pixel checks, candidate '+candidate['status'])
    if candidate['status']=='DIFFERS':
        raise SystemExit(1)


if __name__=='__main__':
    main()
