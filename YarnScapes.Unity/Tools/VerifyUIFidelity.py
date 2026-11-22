#!/usr/bin/env python3
"""Strict visual gate + regional diagnosis. A reference overlay/scaffold can never pass.

Requires Pillow and NumPy. Resizing is diagnostic only; native 941x1672 is mandatory
for acceptance. The default pixel tolerance is zero, not a subjective similarity score.
"""
import argparse
import base64
import hashlib
import html
import json
from pathlib import Path

import numpy as np
from PIL import Image

PROJECT = Path(__file__).resolve().parents[1]
MANIFEST = PROJECT / "Assets/Resources/UIBlueprint/t1c1-v1.json"


def sha(path):
    return hashlib.sha256(Path(path).read_bytes()).hexdigest()


def data_url(path):
    return "data:image/png;base64," + base64.b64encode(Path(path).read_bytes()).decode()


def resource_present(project, asset):
    stem = project / "Assets/Resources" / asset["resource"]
    if asset["kind"] == "runtimeRenderer":
        # Runtime artwork must have a separately approved fixture/material evidence record.
        return stem.with_suffix(".renderer.json").is_file()
    if asset["kind"] == "atlas":
        return stem.is_dir() and any(stem.glob("*.png"))
    suffixes = (".ttf", ".otf") if asset["kind"] == "font" else (".png", ".psd", ".asset")
    if not any(stem.with_suffix(s).is_file() for s in suffixes):
        return False
    return all(any(Path(str(stem)+"-"+state).with_suffix(s).is_file() for s in suffixes)
               for state in asset.get("states", []) if state != "normal")


def audit(manifest_path, page_id, actual_path, output, capture_path=None, project=PROJECT):
    manifest_path, actual_path, output = map(Path, (manifest_path, actual_path, output))
    spec = json.loads(manifest_path.read_text())
    page = next(p for p in spec["pages"] if p["id"] == page_id)
    reference_path = project / page["referenceAsset"]
    reference = Image.open(reference_path).convert("RGB")
    actual = Image.open(actual_path).convert("RGB")
    expected = (spec["width"], spec["height"])
    reference_size, actual_size = reference.size, actual.size
    reference = reference.resize(expected, Image.Resampling.LANCZOS)
    diagnostic = actual.resize(expected, Image.Resampling.LANCZOS)
    a, b = np.asarray(reference).astype(np.int16), np.asarray(diagnostic).astype(np.int16)
    delta = np.abs(a - b)
    bad = np.any(delta > spec["strictPixelTolerance"], axis=2)
    blockers = []
    if actual_size != expected:
        blockers.append("capture_resolution_not_native: diagnostic resizing is NOT acceptance")
    if reference_size != expected or sha(reference_path) != page["referenceSha256"]:
        blockers.append("reference_hash_or_dimensions_changed")
    if page["referenceStatus"] != "locked":
        blockers.append("reference_version_unresolved: " + page["referenceStatus"])
    if spec["layoutStatus"] != "approved":
        blockers.append("layout_not_approved")
    if spec["fontStatus"] != "approved":
        blockers.append("font_not_approved")
    used = {n["asset"] for n in page["nodes"] if n["asset"]} | {"font-t1", "progress-fill"}
    undefined = used - {x["id"] for x in spec["assets"]}
    if undefined:
        blockers.append("undefined_asset_requirements: " + ", ".join(sorted(undefined)))
    missing = [x["id"] for x in spec["assets"] if x["id"] in used and
               (x["status"] != "approved" or not resource_present(project, x))]
    if missing:
        blockers.append("art_not_approved_or_missing: " + ", ".join(missing))
    metadata = json.loads(Path(capture_path).read_text()) if capture_path and Path(capture_path).exists() else None
    if metadata is None:
        blockers.append("capture_provenance_missing")
    else:
        for key, value in {"renderSource": "production", "referenceOverlayVisible": False,
                           "page": page_id, "fixture": page["fixture"],
                           "actualSha256": sha(actual_path), "referenceSha256": sha(reference_path),
                           "contractSha256": sha(manifest_path), "width": expected[0], "height": expected[1]}.items():
            if metadata.get(key) != value:
                blockers.append("capture_metadata_mismatch: " + key)
        measured = {n["id"]: n["rect"] for n in metadata.get("nodes", [])}
        geometry = [n["id"] for n in page["nodes"] if n["id"] not in measured or
                    len(measured[n["id"]]) != 4 or max(abs(x-y) for x,y in zip(n["rect"],measured[n["id"]])) > .5]
        if geometry:
            blockers.append("geometry_missing_or_drifted: " + ", ".join(geometry))
    mismatch = int(bad.sum())
    if mismatch:
        blockers.append("pixel_mismatch: " + str(mismatch))
    regions = []
    for node in page["nodes"]:
        x,y,w,h = map(int,node["rect"])
        region = delta[max(0,y):min(expected[1],y+h), max(0,x):min(expected[0],x+w)]
        regions.append({"id":node["id"], "rect":node["rect"], "mae_255":round(float(region.mean()),3),
                        "changed_percent":round(float(np.any(region>spec["strictPixelTolerance"],axis=2).mean()*100),3)})
    report = {"page":page_id, "accepted":not blockers, "strict_pixel_tolerance":spec["strictPixelTolerance"],
              "native_size":list(expected), "actual_size":list(actual_size), "resized_for_diagnosis":actual_size!=expected,
              "mae_255":round(float(delta.mean()),3), "changed_percent":round(float(bad.mean()*100),3),
              "blockers":blockers, "missing_art":missing, "regions":regions}
    output.mkdir(parents=True, exist_ok=True)
    Image.fromarray(np.minimum(delta*4,255).astype(np.uint8)).save(output/"difference-x4.png")
    Image.blend(reference,diagnostic,.5).save(output/"overlay-50.png")
    report_path = output/"report.json"
    report_path.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n")
    blockers_html = "".join("<li>"+html.escape(x)+"</li>" for x in blockers)
    rows = "".join(f"<tr><td>{html.escape(r['id'])}</td><td>{r['mae_255']}</td><td>{r['changed_percent']}%</td></tr>" for r in regions)
    document = f'''<!doctype html><meta charset="utf-8"><title>UI fidelity — {page_id}</title>
<style>body{{font:16px system-ui;margin:28px;background:#f2f5f9;color:#17345c}}h1{{font-size:26px}}.bad{{color:#b42618}}.grid{{display:grid;grid-template-columns:repeat(3,1fr);gap:16px}}img{{width:100%;display:block}}figure{{margin:0}}figcaption{{padding:10px;background:white}}.compare{{position:relative;max-width:470px}}.compare img:last-child{{position:absolute;inset:0;opacity:.5}}table{{border-collapse:collapse}}td,th{{padding:7px 16px;border-bottom:1px solid #ccc}}li{{margin:5px}}input{{width:330px}}</style>
<h1>{html.escape(page_id)} — <span class="bad">{'PASS' if report['accepted'] else 'BLOCKED'}</span></h1>
<p>实际尺寸 {actual_size}; 基准 {expected}. MAE={report['mae_255']}/255，变化像素={report['changed_percent']}%。缩放仅用于定位差异，不计为通过。</p>
<div class="grid"><figure><img src="{data_url(reference_path)}"><figcaption>锁定参考图</figcaption></figure><figure><img src="{data_url(actual_path)}"><figcaption>实际运行 / {html.escape(str(actual_path.name))}</figcaption></figure><figure><img src="{data_url(output/'difference-x4.png')}"><figcaption>绝对差异 ×4</figcaption></figure></div>
<h2>叠图检查</h2><input type="range" min="0" max="100" value="50" oninput="document.getElementById('actual').style.opacity=this.value/100"><div class="compare"><img src="{data_url(reference_path)}"><img id="actual" src="{data_url(actual_path)}"></div>
<h2>阻断项</h2><ul>{blockers_html}</ul><h2>逐区域差异</h2><table><tr><th>控件</th><th>MAE /255</th><th>变化像素</th></tr>{rows}</table>'''
    (output/"index.html").write_text(document)
    return report


def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--manifest",type=Path,default=MANIFEST)
    parser.add_argument("--page",choices=["home","gameplay","collection"],required=True)
    parser.add_argument("--actual",type=Path,required=True)
    parser.add_argument("--capture",type=Path)
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--diagnostic-only",action="store_true",help="Generate a BLOCKED report without returning a failing process status; never changes acceptance.")
    args=parser.parse_args()
    report=audit(args.manifest,args.page,args.actual,args.output,args.capture)
    print(json.dumps({k:report[k] for k in ["page","accepted","mae_255","changed_percent","blockers"]},ensure_ascii=False,indent=2))
    return 0 if report["accepted"] or args.diagnostic_only else 1


if __name__ == "__main__":
    raise SystemExit(main())
