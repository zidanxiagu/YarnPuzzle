#!/usr/bin/env python3
"""Pack independent single-label font specimens. Only visible foreground ink is stored."""
import json
import sys
from pathlib import Path
from PIL import Image, ImageChops, ImageColor


def pack(source, dest):
    spec = json.loads((source / "samples.json").read_text())
    paper = ImageColor.getrgb(spec["paper"])
    tiles, frames = {}, []
    for entry in spec["entries"]:
        with Image.open(source / entry.pop("file")) as image:
            glyph = image.convert("RGB")
            difference = ImageChops.difference(glyph, Image.new("RGB", glyph.size, paper))
            bounds = difference.getbbox()
            if not bounds:
                raise ValueError(f"Missing ink: {entry}")
            glyph = glyph.crop(bounds).convert("RGBA")
        # Coverage was composed over the approved paper using the browser's exact
        # transfer function. Keep these edge RGBs and punch fully clear background.
        glyph.putdata([(r,g,b,0 if (r,g,b) == paper else 255) for r,g,b,_ in glyph.getdata()])
        key = (glyph.size, glyph.tobytes())
        if key not in tiles:
            tiles[key] = (len(tiles), glyph)
        index, _ = tiles[key]
        frames.append(dict(**entry, tile=index, offsetX=bounds[0]-8, offsetY=bounds[1]-4))
    atlas = Image.new("RGBA", (512, 1024))
    positions = []
    x = y = row = 0
    for _, image in tiles.values():
        if x + image.width + 1 > atlas.width:
            x, y, row = 0, y+row+1, 0
        if y + image.height > atlas.height:
            raise ValueError("Category atlas overflow")
        atlas.paste(image, (x,y))
        positions.append(dict(x=x,y=y,w=image.width,h=image.height))
        x += image.width+1
        row = max(row,image.height)
    atlas = atlas.crop((0,0,atlas.width,y+row))
    dest.mkdir(parents=True,exist_ok=True)
    atlas.save(dest / "CategoryInk.png.bytes",format="PNG")
    manifest = dict(schema=1,density=2,browser=spec["browser"],paper=spec["paper"],fonts=spec["sources"],
                    tiles=positions,entries=frames)
    (dest / "CategoryInkLayout.json").write_text(json.dumps(manifest,ensure_ascii=False,indent=2)+"\n")


if __name__ == "__main__":
    pack(Path(sys.argv[1]), Path(sys.argv[2]))
