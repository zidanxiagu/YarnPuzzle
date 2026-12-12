#!/usr/bin/env python3
"""Build the offline five-viewport gallery comparison from Bootstrap and component captures."""
import argparse
import json
import math
import os
from pathlib import Path

from PIL import Image

from VerifyApprovedWarmUI import LOCK, LOCK_SHA256, PROJECT, baseline_errors, compare_pixels, inspect_case, sha


def physical_box(rect, scale):
    x, y, w, h = rect
    return (math.floor(x * scale), math.floor(y * scale),
            math.ceil((x + w) * scale), math.ceil((y + h) * scale))


def samples(image, boxes):
    # Only icon slots are included in the count. All three share the same vertical bounds.
    regions = [image.crop(box).convert("RGBA") for box in boxes]
    height = regions[0].height
    if any(region.height != height for region in regions):
        raise ValueError("Inconsistent slot heights")
    strip = Image.new("RGBA", (sum(region.width for region in regions), height))
    x = 0
    for region in regions:
        strip.paste(region, (x, 0))
        x += region.width
    return strip


def component(case, name, capture, reference, native_size, boxes, out):
    with Image.open(reference) as golden, Image.open(capture) as actual:
        if actual.format != "PNG" or actual.size != native_size or golden.size != native_size:
            raise ValueError(f"Invalid native frame for {case} {name}")
        lhs, rhs = samples(golden, boxes), samples(actual, boxes)
    prefix = case + "-" + name
    lhs.save(out / (prefix + "-design.png"))
    rhs.save(out / (prefix + "-unity.png"))
    measure = compare_pixels(lhs, rhs, out / (prefix + "-diff.png"))
    return dict(design=prefix + "-design.png", actual=prefix + "-unity.png",
                difference=measure.get("difference"), changed=measure["differentPixels"],
                pixels=measure["pixels"], nativeFrame=os.path.relpath(capture, out))


def make(data):
    if sha(LOCK) != LOCK_SHA256:
        raise ValueError("Approved baseline lock changed")
    spec = json.loads(LOCK.read_text())
    if issues := baseline_errors(spec, PROJECT):
        raise ValueError(issues)
    layout = json.loads((LOCK.parent / "layout.json").read_text())
    out = data / "comparison"
    out.mkdir(exist_ok=True)
    cases = []
    for view in spec["viewports"]:
        w, h, scale = view["width"], view["height"], spec["dpr"]
        case = f"library-{w}"
        game = inspect_case(spec, PROJECT, data / "game", out, "library", view)
        if any(error != "pixels differ" for error in game["errors"]):
            raise ValueError(f'{case}: {game["errors"]}')
        ref = PROJECT / spec["screens"][case]["path"]
        nodes = layout["screens"][case]["nodes"]
        size = (w * scale, h * scale)
        full = dict(design=game["reference"], actual=game["actual"], difference=game.get("difference"),
                    changed=game["differentPixels"], pixels=game["pixels"])
        capture = data / "player-controls" / f"{case}.png"
        metadata = json.loads(capture.with_suffix(".json").read_text())
        required = dict(source="unity-standalone-controls", scene="ApprovedWarmControlPlayer", page="library",
                        captureMethod="ScreenCapture.CaptureScreenshotAsTexture", logicalWidth=w,
                        logicalHeight=h, pixelWidth=size[0], pixelHeight=size[1], dpr=scale, sha256=sha(capture))
        if not metadata.get("buildGUID") or any(metadata.get(k) != v for k, v in required.items()):
            raise ValueError(f"{case}: invalid isolated Player capture metadata")
        cats = component(case, "categories", capture, ref, size,
                         [physical_box(nodes["filters"]["box"], scale)], out)
        nav = component(case, "nav", capture, ref, size,
                        [physical_box(nodes[k]["box"], scale) for k in ("nav-art", "nav-art:2", "nav-art:3")], out)
        cases.append(dict(width=w, height=h, build=game["buildGUID"], controlsBuild=metadata["buildGUID"],
                          game=full, categories=cats, nav=nav))
    for key in ("build", "controlsBuild"):
        if len({c[key] for c in cases}) != 1:
            raise ValueError(f"Inconsistent {key} across the five screens")
    result = dict(baseline=LOCK_SHA256, cases=cases)
    (out / "gallery-data.js").write_text("window.galleryReview = " + json.dumps(result, indent=2) + ";\n")
    for name in ("game", "categories", "nav"):
        print(f'{name}: {sum(c[name]["changed"] == 0 for c in cases)} / {len(cases)} pixel-exact')


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path, help="folder containing game and player-controls captures")
    make(parser.parse_args().archive.resolve())
