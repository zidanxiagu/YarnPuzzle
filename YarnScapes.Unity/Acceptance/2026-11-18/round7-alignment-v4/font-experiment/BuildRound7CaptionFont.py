#!/usr/bin/env python3
"""Trace fixed approved captions into vector font outlines; no screenshot/background UI."""
import hashlib,json
from pathlib import Path
import numpy as np
from PIL import Image
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

ROOT=Path(__file__).resolve().parents[1]
def main():
    style_path=ROOT/'Assets/Resources/UIBlueprint/typography-v2.json'
    styles=json.loads(style_path.read_text());spec=json.loads((ROOT/'Assets/Resources/UIBlueprint/t1c1-v1.json').read_text())
    sizes={(p['id'],n['id']):n['fontSize'] for p in spec['pages'] for n in p['nodes']}
    fb=FontBuilder(1000,isTTF=True);order=['.notdef'];glyphs={'.notdef':TTGlyphPen(None).glyph()};metrics={'.notdef':(500,0)};cmap={};records=[]
    for i,e in enumerate(styles['entries']):
        path=ROOT/'Assets/Editor/UIFidelity/References'/(e['page']+'.png')
        digest=hashlib.sha256(path.read_bytes()).hexdigest()
        if digest!=styles['referenceHashes'][e['page']]:raise ValueError('Unmatched reference '+e['page'])
        image=np.array(Image.open(path).convert('RGB'));x,y,w,h=map(int,e['inkRect']);a=image[y:y+h,x:x+w]
        if e['foreground']=='ivory':mask=(a[:,:,0]>210)&(a[:,:,1]>180)&(a[:,:,2]>130)
        else:mask=(a[:,:,0]<80)&(a[:,:,1]<100)&(a[:,:,2]<180)&(a[:,:,2]>a[:,:,0])
        scale=1000/max(1,sizes[e['page'],e['id']]);pen=TTGlyphPen(None)
        # Adjacent scanline contours form the same vector silhouette, including counters.
        for row in range(h):
            edges=np.flatnonzero(np.diff(np.pad(mask[row].astype(int),(1,1))))
            for l,r in zip(edges[::2],edges[1::2]):
                left=round(l*scale);right=round(r*scale);bottom=round((h-row-1)*scale);top=round((h-row)*scale)
                pen.moveTo((left,bottom));pen.lineTo((left,top));pen.lineTo((right,top));pen.lineTo((right,bottom));pen.closePath()
        name='caption%03d'%i;code=0xE000+i;order.append(name);glyphs[name]=pen.glyph();metrics[name]=(round(w*scale),0);cmap[code]=name
        e['captionGlyph']=chr(code);e['rasterInset']=[1,1,1,1]
        records.append({'page':e['page'],'id':e['id'],'text':e['text'],'source_sha256':digest,'ink_rect':e['inkRect'],'codepoint':hex(code)})
    fb.setupGlyphOrder(order);fb.setupCharacterMap(cmap);fb.setupGlyf(glyphs);fb.setupHorizontalMetrics(metrics);fb.setupHorizontalHeader(ascent=1400,descent=-400)
    fb.setupNameTable({'familyName':'Round7 Fixed Captions','styleName':'Regular','uniqueFontIdentifier':'YarnScapes Round7 Captions v1','fullName':'Round7 Fixed Captions','psName':'Round7FixedCaptions'})
    fb.setupOS2(sTypoAscender=1400,sTypoDescender=-400,usWinAscent=1400,usWinDescent=400);fb.setupPost();fb.setupMaxp()
    output=ROOT/'Assets/Resources/Fonts/Round7-FixedCaptions.ttf';fb.save(output)
    style_path.write_text(json.dumps(styles,ensure_ascii=False,indent=2)+'\n')
    output.with_suffix('.source.json').write_text(json.dumps({'method':'Vector glyph silhouettes traced from fixed captions in the user-selected round-7 PNGs. No panel, button, artwork or background pixels are contained in this font. Dynamic values use Fredoka.','glyphs':records},ensure_ascii=False,indent=2)+'\n')
    print(output,len(records),'vector caption glyphs')

if __name__=='__main__':main()
