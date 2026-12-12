#!/usr/bin/env python3
"""Prepare 1:1 Unity glyph positions, or compare the resulting white-background RawImage captures."""
import argparse
import json
import math
from pathlib import Path

from PIL import Image

from CalibrateApprovedWarmNav import PAGES, metrics
from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, sha


def load_cases():
    if sha(LOCK) != LOCK_SHA256:
        raise ValueError("Approved baseline lock changed")
    baseline = json.loads(LOCK.read_text())
    errors = baseline_errors(baseline, PROJECT)
    if errors:
        raise ValueError("\n".join(errors))
    layout = json.loads((LOCK.parent / "layout.json").read_text())
    for page in PAGES:
        for viewport in baseline["viewports"]:
            key = f'{page}-{viewport["width"]}'
            screen = layout["screens"][key]
            width, height, dpr = screen["viewport"]
            if dpr != 2:
                raise ValueError("Unsupported density")
            glyphs = []
            for index, name in enumerate(PAGES):
                box = screen["nodes"]["nav-art" + (f":{index+1}" if index else "")]["box"]
                x, y, w, h = box
                if (w * dpr, h * dpr) != (98, 62):
                    raise ValueError("Glyph size changed")
                # The layout report stores Chromium's 1/64 CSS-pixel coordinates rounded to four decimals.
                x, y = round(x * 64) / 64, round(y * 64) / 64
                glyphs.append(dict(asset=f'{name}-{"active" if name == page else "idle"}',
                                   x=math.floor(x + .5) * dpr, y=math.floor(y + .5) * dpr,
                                   crop=[math.floor(x*dpr), math.floor(y*dpr), math.ceil((x+w)*dpr), math.ceil((y+h)*dpr)]))
            yield dict(id=key, width=width*dpr, height=height*dpr, glyphs=glyphs), PROJECT / baseline["screens"][key]["path"]


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    mode = parser.add_mutually_exclusive_group(required=True)
    mode.add_argument("--fixture", type=Path, help="new calibration directory; writes fixture.json")
    mode.add_argument("--captures", type=Path, help="directory rendered by ApprovedWarmNavProof")
    args = parser.parse_args()
    cases = list(load_cases())
    fixture = {"cases": [s for s, _ in cases]}
    if args.fixture:
        args.fixture.mkdir(parents=True, exist_ok=False)
        (args.fixture / "fixture.json").write_text(json.dumps(fixture, indent=2) + "\n")
        return 0
    folder = args.captures
    if json.loads((folder / "fixture.json").read_text()) != fixture:
        raise ValueError("Captured geometry differs from the current locked layout")
    rows = []
    for sample, golden in cases:
        image_path = folder / (sample["id"] + ".png")
        with Image.open(image_path) as actual, Image.open(golden) as expected:
            if actual.size != expected.size or actual.size != (sample["width"], sample["height"]):
                raise ValueError("Wrong framebuffer size")
            for glyph in sample["glyphs"]:
                box = tuple(glyph["crop"])
                rows.append(dict(case=sample["id"], glyph=glyph["asset"], referenceBox=box,
                                 pixels=(box[2]-box[0])*(box[3]-box[1]), captureSha256=sha(image_path),
                                 **metrics(expected.crop(box), actual.crop(box))))
    exact = sum(r["differentPixels"] == 0 for r in rows)
    result = dict(scope="Isolated UGUI RawImage icon regions on white at 1:1 native texel scale, not complete navigation.",
                  device=json.loads((folder / "device.json").read_text()), baselineSha256=LOCK_SHA256,
                  assets={a.name: sha(a) for a in sorted((LOCK.parent / "nav-icons").glob("*@2x.png"))},
                  regions=len(rows), exactRegions=exact, comparedPixels=sum(r["pixels"] for r in rows),
                  differentPixels=sum(r["differentPixels"] for r in rows), maxChannelDelta=max(r["maxChannelDelta"] for r in rows),
                  passed=exact == len(rows), cases=rows)
    (folder / "result.json").write_text(json.dumps(result, indent=2) + "\n")
    print(f'{exact}/{len(rows)} exact glyph regions; {result["differentPixels"]}/{result["comparedPixels"]} different pixels.')
    return 0 if result["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
