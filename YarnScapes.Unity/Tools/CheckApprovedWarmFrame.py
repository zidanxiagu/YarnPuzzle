#!/usr/bin/env python3
"""Validate the native surface calibration, separately from the full-page game gate."""
import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageChops

from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, sha


def measure(frame_dir):
    if sha(LOCK) != LOCK_SHA256:
        raise ValueError("Approved reference lock changed")
    locked = json.loads(LOCK.read_text())
    problems = baseline_errors(locked, PROJECT)
    if problems:
        raise ValueError("\n".join(problems))
    layout = json.loads((LOCK.parent / "layout.json").read_text())
    cases = []
    for size in locked["viewports"]:
        width = size["width"]
        case = f"daily-{width}"
        confirmed = layout["screens"][case]
        w, h, scale = confirmed["viewport"]
        W, H = w * scale, h * scale
        boxes = confirmed["nodes"]
        shell = boxes["shell"]["box"]
        content_bottom = math.ceil((shell[1] + shell[3]) * scale)
        footer_top = round(boxes["footer"]["box"][1] * scale)
        if content_bottom >= footer_top:
            raise ValueError("No empty space in the approved Daily fixture: " + case)
        bands = {
            "topMargin": (0, 4 * scale),
            "emptySpaceBelowContent": (content_bottom, footer_top),
            "navigationDivider": (footer_top, footer_top + scale),
            "navigationBottomPadding": (H - 3 * scale, H),
        }
        actual_path = frame_dir / f"frame-{w}.png"
        gold_path = PROJECT / locked["screens"][case]["path"]
        regions = []
        with Image.open(actual_path) as actual, Image.open(gold_path) as reference:
            if actual.format != "PNG" or actual.size != (W, H) or reference.size != (W, H):
                raise ValueError(f"Wrong native dimensions for {case}")
            for name, (top, bottom) in bands.items():
                area = (0, top, W, bottom)
                delta = ImageChops.difference(actual.crop(area).convert("RGBA"), reference.crop(area).convert("RGBA"))
                r, g, b, alpha = delta.split()
                mask = ImageChops.lighter(ImageChops.lighter(r, g), ImageChops.lighter(b, alpha))
                count = W * (bottom - top)
                regions.append({"name": name, "pixelRect": area, "pixels": count,
                                "differentPixels": count - mask.histogram()[0]})
        cases.append({"reference": case, "frame": actual_path.name, "nativeSha256": sha(actual_path),
                      "regions": regions, "passed": all(not r["differentPixels"] for r in regions)})
    return {"scope": "UGUI frame surfaces only; does not accept page content or player UI",
            "passed": all(c["passed"] for c in cases), "cases": cases}


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--frames", required=True, type=Path, help="directory emitted by ApprovedWarmFrameProof")
    args = parser.parse_args()
    result = measure(args.frames)
    print(json.dumps(result, indent=2))
    raise SystemExit(0 if result["passed"] else 1)
