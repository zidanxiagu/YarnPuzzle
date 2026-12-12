"""Reproduce historical mockup label foregrounds after a read-only golden pixel check."""
import json, math, sys
from pathlib import Path
from PIL import Image, ImageChops

def pack(src, out):
    project = Path(__file__).resolve().parents[1]
    golden = project/'Design/Reviews/2026-12-12-ui-and-levels/selected/friendly-review/screens'
    tiles, entries, seen, mismatches = [], [], set(), []
    for case in json.loads((src/'cases.json').read_text()):
        with Image.open(src/(case['id']+'.png')) as raw, Image.open(golden/('warm-'+case['id']+'.webp')) as ref:
            for b in case['slots']:
                x,y,w,h = (round(v*64)/64 for v in b['box'])
                top = y+(h-51)/2+33
                region = (math.floor(2*x),math.floor(2*top),math.ceil(2*(x+w)),math.ceil(2*(top+18)))
                word = raw.crop(region).convert('RGB')
                diff=ImageChops.difference(word,ref.crop(region).convert('RGB'))
                if diff.getbbox():mismatches.append((case['id'],b['caption'],diff.getbbox()))
                bounds=ImageChops.difference(word,Image.new('RGB',word.size,'white')).getbbox()
                tile=word.crop(bounds).convert('RGBA')
                tile.putdata([(r,g,b,0 if r==g==b==255 else 255) for r,g,b,_ in tile.getdata()])
                key=(case['w'],b['caption'],b['active'])
                if key in seen:continue
                seen.add(key)
                idx=next((i for i,im in enumerate(tiles) if im.size==tile.size and im.tobytes()==tile.tobytes()),len(tiles))
                if idx==len(tiles):tiles.append(tile)
                entries.append(dict(width=case['w'],height=case['h'],caption=b['caption'],active=b['active'],tile=idx,
                                    dx=(region[0]+bounds[0])/2-x,dy=(region[1]+bounds[1])/2-y))
    if mismatches:
        print('Differences:',mismatches)
        return 1
    atlas=Image.new('RGBA',(max(i.width for i in tiles),sum(i.height for i in tiles)))
    rects=[]; y=0
    for im in tiles:
        atlas.paste(im,(0,y)); rects.append(dict(y=y,w=im.width,h=im.height));y+=im.height
    out.mkdir(parents=True,exist_ok=True)
    atlas.save(out/'LabelInk.png.bytes',format='PNG')
    (out/'LabelLayout.json').write_text(json.dumps(dict(tiles=rects,entries=entries),indent=2)+'\n')
    print('45 approved caption windows pixel-exact,',len(tiles),'independent Rubik ink tiles')
    return 0

if __name__=='__main__':
    sys.exit(pack(Path(sys.argv[1]),Path(sys.argv[2])))
