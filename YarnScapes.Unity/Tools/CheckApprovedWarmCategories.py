#!/usr/bin/env python3
"""Prepare native category geometries or inspect whole confirmed category strip pixels."""
import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont
from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, compare_pixels, sha


def geometry():
    if sha(LOCK) != LOCK_SHA256:
        raise ValueError("Approved lock changed")
    lock = json.loads(LOCK.read_text())
    errors = baseline_errors(lock, PROJECT)
    if errors:
        raise ValueError("\n".join(errors))
    layout = json.loads((LOCK.parent / "layout.json").read_text())
    for viewport in lock["viewports"]:
        key = f'library-{viewport["width"]}'
        page = layout["screens"][key]
        nodes = page["nodes"]
        width, height, density = page["viewport"]
        x, y, w, h = nodes["filters"]["box"]
        tabs = []
        for i in range(5):
            tab = nodes["button" if i == 0 else f"button:{i+1}"]
            left, top, bw, bh = tab["box"]
            tx, ty, tw, th = tab["textRects"][0]
            tabs.append(dict(caption=tab["text"], left=left-x, width=bw, height=bh,
                             textLeft=tx-left, textTop=ty-top, textHeight=th,
                             underlineWidth=18 if i == 0 else tw))
        yield dict(width=width, height=height, density=density, left=x-nodes["shell"]["box"][0],
                   top=y, stripWidth=w, stripHeight=h, tabs=tabs), (x,y,w,h), PROJECT / lock["screens"][key]["path"]


def changed_pixels(expected, actual, region):
    delta = ImageChops.difference(expected.crop(region).convert("RGB"), actual.crop(region).convert("RGB"))
    r, g, b = delta.split()
    mask = ImageChops.lighter(r, ImageChops.lighter(g, b))
    return mask.width * mask.height - mask.histogram()[0]


def preview(path, images):
    # Preserve all physical pixels with no resampling, so labels can be inspected at 1:1.
    w, h = images[0][1].size
    gap = 28
    sheet = Image.new("RGB", (w, (h + gap) * len(images)), "white")
    draw = ImageDraw.Draw(sheet)
    font = ImageFont.truetype(str(PROJECT / "Assets/Resources/Fonts/Rubik-Medium.ttf"), 13)
    for i, (title, image) in enumerate(images):
        y = i * (h + gap)
        draw.text((5, y+5), title, fill="#34443c", font=font)
        sheet.paste(image, (0, y+gap))
    sheet.save(path)


def check(folder):
    results = []
    for sample, box, reference in geometry():
        width, height, d = sample["width"], sample["height"], sample["density"]
        sequence = (folder / f"clicks-{width}.txt").read_text().splitlines()
        labels = [b["caption"] for b in sample["tabs"]]
        if sequence != labels[1:] + labels[:1]:
            raise ValueError(f"Incorrect pointer results at {width}: {sequence}")
        x, y, w, h = box
        region = (math.floor(x*d), math.floor(y*d), math.ceil((x+w)*d), math.ceil((y+h)*d))
        source = folder / f"library-{width}.png"
        with Image.open(source) as actual, Image.open(reference) as approved:
            if actual.size != approved.size or approved.size != (width*d, height*d):
                raise ValueError("Unexpected physical dimensions")
            expected = approved.crop(region)
            native = actual.crop(region)
            diff = folder / f"diff-{width}.png"
            result = compare_pixels(expected, native, diff)
            native.save(folder / f"strip-{width}.png")
            expected.save(folder / f"approved-strip-{width}.png")
            mark_top = round(y + h - 4) * d - region[1]
            divider_top = round(y + h - 1) * d - region[1]
            result["differencesByBand"] = {
                name: changed_pixels(expected, native, (0, start, native.width, end))
                for name, start, end in [("labelsAndBackground", 0, mark_top),
                    ("selectedUnderline", mark_top, divider_top),
                    ("dividerAndBottomEdge", divider_top, native.height)]
            }
            if width == 390:
                if not result["differentPixels"]:
                    # Compare the complete region even on success; black represents zero at every pixel.
                    Image.new("RGB", native.size).save(diff)
                with Image.open(diff) as delta:
                    preview(folder / "comparison-390.png", [
                        ("APPROVED  |  Library 390 x 844 @2x", expected),
                        ("UNITY  |  Interactive UGUI + bundled Rubik", native),
                        ("DIFFERENCE  |  Channel amplitudes x4", delta)])

        results.append(dict(width=width, height=height, region=region, nativeCapture=source.name,
                            nativeSha256=sha(source), selectedAfterPointer=sequence,
                            **result))
    report = dict(scope="Entire library category strip; live UGUI pointer hits and default All selection. Other selected layouts have no approved pixel references.",
                  passed=all(c["differentPixels"] == 0 for c in results), cases=results)
    (folder/"result.json").write_text(json.dumps(report, indent=2) + "\n")
    return report


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--fixture", type=Path, help="write native geometry input JSON to this path")
    mode.add_argument("--captures", type=Path, help="verify Unity outputs here and write diff images/results")
    args = parser.parse_args()
    if args.fixture:
        args.fixture.write_text(json.dumps(dict(cases=[s for s,_,_ in geometry()]), indent=2) + "\n")
    else:
        report = check(args.captures)
        print(json.dumps(report, indent=2))
        raise SystemExit(0 if report["passed"] else 1)
