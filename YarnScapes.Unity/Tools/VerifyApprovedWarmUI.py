#!/usr/bin/env python3
"""Verify the approved warm UI baseline or compare it with native Unity Bootstrap captures."""
import argparse
import hashlib
import json
import os
import sys
from html import escape
from pathlib import Path
from tempfile import NamedTemporaryFile
from urllib.parse import quote

from PIL import Image, ImageChops

PROJECT = Path(__file__).resolve().parents[1]
DESIGN = PROJECT / "Design/Reviews/2026-12-12-ui-and-levels/selected"
LOCK = PROJECT / "Design/UIFidelity/ApprovedWarm/baseline.json"
LOCK_SHA256 = "bc689067bdbfc2ef254c06e99751971fe9816f5e109e80edeaa3098863ea2c96"


def sha(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def baseline_errors(spec, project):
    errors = []
    for filename, digest in spec["dependencies"].items():
        path = project / filename
        if not path.is_file() or sha(path) != digest:
            errors.append(f"dependency changed or missing: {filename}")
    for case, pin in spec["screens"].items():
        path = project / pin["path"]
        if not path.is_file() or sha(path) != pin["sha256"]:
            errors.append(f"reference changed or missing: {case}")
    return errors


def atomic_write(path, writer):
    with NamedTemporaryFile(dir=path.parent, delete=False) as stream:
        temp = Path(stream.name)
    try:
        writer(temp)
        temp.replace(path)
    finally:
        temp.unlink(missing_ok=True)


def compare_pixels(reference, actual, diff_path):
    """Compare all four decoded 8-bit channels; alpha-only and single-level differences count."""
    delta = ImageChops.difference(reference.convert("RGBA"), actual.convert("RGBA"))
    r, g, b, alpha = delta.split()
    mask = ImageChops.lighter(ImageChops.lighter(r, g), ImageChops.lighter(b, alpha))
    total = actual.width * actual.height
    changed = total - mask.histogram()[0]
    result = {"pixels": total, "differentPixels": changed,
              "maxChannelDelta": mask.getextrema()[1], "differenceBounds": mask.getbbox()}
    if changed:
        # A one-level error remains measurable even where the amplified image looks very dark.
        visible = Image.merge("RGB", tuple(ImageChops.lighter(channel, alpha) for channel in (r, g, b)))
        amplified = visible.point([min(255, i * 4) for i in range(256)] * 3)
        atomic_write(diff_path, lambda temp: amplified.save(temp, format="PNG"))
        result["difference"] = diff_path.name
    return result


def same_value(value, expected):
    if type(expected) in (int, float):
        return type(value) in (int, float) and value == expected
    return type(value) is type(expected) and value == expected


def inspect_case(spec, project, actual_dir, output, page, viewport):
    w, h = viewport["width"], viewport["height"]
    name = f"{page}-{w}"
    dpr = spec["dpr"]
    expected_size = (w * dpr, h * dpr)
    reference_path = project / spec["screens"][name]["path"]
    image_path, meta_path = actual_dir / (name + ".png"), actual_dir / (name + ".json")
    errors = []
    case = {"id": name, "expectedPixels": expected_size, "errors": errors,
            "reference": os.path.relpath(reference_path, output),
            "actual": os.path.relpath(image_path, output) if image_path.is_file() else None}
    try:
        meta = json.loads(meta_path.read_text())
        if not isinstance(meta, dict):
            raise ValueError("expected a JSON object")
    except (OSError, ValueError) as error:
        errors.append(f"invalid or missing capture metadata: {error}")
        meta = {}

    expected = {"source": "unity-bootstrap", "captureMethod": "ScreenCapture.CaptureScreenshotAsTexture",
                "referenceOverlayVisible": False, "fixtureId": spec["fixtureId"], "page": page,
                "scene": spec["scene"], "logicalWidth": w, "logicalHeight": h, "pixelWidth": expected_size[0],
                "pixelHeight": expected_size[1], "dpr": dpr}
    if image_path.is_file():
        expected["sha256"] = sha(image_path)
    for key, value in expected.items():
        if not same_value(meta.get(key), value):
            errors.append(f"metadata.{key}: expected {value!r}, received {meta.get(key)!r}")

    # Chrome measures CSS insets from four sides; Unity's Rect origin is bottom-left in physical pixels.
    top, right, bottom, left = viewport["safeInsets"]
    safe = {"x": left*dpr, "y": bottom*dpr, "width": (w-left-right)*dpr, "height": (h-top-bottom)*dpr}
    observed = meta.get("safeArea")
    case["expectedSafeArea"], case["capturedSafeArea"] = safe, observed
    if not isinstance(observed, dict) or not all(same_value(observed.get(k), v) for k, v in safe.items()):
        errors.append(f"metadata.safeArea: expected {safe!r}, received {observed!r}")

    for field in ("unityVersion", "buildGUID"):
        val = meta.get(field)
        if not isinstance(val, str) or not val.strip():
            errors.append(f"metadata.{field}: missing")
        case[field] = val if isinstance(val, str) else None
    expected_state = spec["states"][page]
    state = meta.get("state")
    case["expectedState"], case["capturedState"] = expected_state, state
    if not isinstance(state, dict):
        errors.append("metadata.state: missing observations")
    else:
        for key, value in expected_state.items():
            if not same_value(state.get(key), value):
                errors.append(f"state.{key}: expected {value!r}, received {state.get(key)!r}")

    try:
        with Image.open(reference_path) as ref, Image.open(image_path) as actual:
            case["actualPixels"] = actual.size
            if actual.format != "PNG":
                errors.append("actual file is not PNG")
            elif actual.size != expected_size or ref.size != expected_size:
                errors.append(f"native size mismatch: expected {expected_size}, actual {actual.size}, reference {ref.size}")
            else:
                result = compare_pixels(ref, actual, output / (name + ".diff.png"))
                case.update(result)
                if result["differentPixels"]:
                    errors.append("pixels differ")
    except (OSError, ValueError) as error:
        errors.append(f"unreadable image: {error}")
    case["passed"] = not errors
    return case


def verify_matrix(spec, project, actual, output, baseline_problems):
    output.mkdir(parents=True, exist_ok=True)
    cases = []
    if not baseline_problems:
        for view in spec["viewports"]:
            for page in spec["states"]:
                cases.append(inspect_case(spec, project, actual, output, page, view))
    problems = list(baseline_problems)
    for key in ("buildGUID", "unityVersion"):
        values = {case[key] for case in cases if case[key]}
        if len(values) > 1:
            problems.append(f"captures from multiple {key} values: {sorted(values)}")
    passed = sum(c["passed"] for c in cases)
    required = len(spec["screens"])
    return {"status": "PASS" if not problems and passed == required and required else "BLOCKED",
            "baselineId": spec["id"], "requiredCases": required, "checkedCases": len(cases),
            "passedCases": passed, "maxPermittedChannelDelta": 0, "errors": problems, "cases": cases}


def link(path, label):
    return f'<a href="{escape(quote(path, safe="/."))}">{escape(label)}</a>' if path else "—"


def comparison_view(cases):
    pages = {"library": "图库", "daily": "每日", "collection": "收藏", "weave": "编织"}
    options = []
    for case in cases:
        if not case.get("actual") or not case.get("actualPixels"):
            continue
        page = case["id"].rsplit("-", 1)[0]
        w, h = case["expectedPixels"]
        count = case.get("differentPixels")
        status = "通过" if case["passed"] else "未通过"
        metric = f"不同像素 {count:,} / {w*h:,}" if count is not None else "没有同尺寸像素测量"
        attrs = {key: quote(case.get(key) or "", safe="/.") for key in ("reference", "actual", "difference")}
        attrs["summary"] = f"{status} · {w} × {h} 原始像素 · {metric}"
        attrs["empty"] = "所有像素一致" if count == 0 else "没有可用的差异图"
        data = " ".join(f'data-{key}="{escape(value)}"' for key, value in attrs.items())
        selected = " selected" if case["id"] == "library-390" else ""
        options.append(f'<option value="{escape(case["id"])}"{selected} {data}>'
                       f'{escape(pages.get(page,page))} · {w//2} × {h//2}</option>')
    if not options:
        return ""
    figures = []
    for key, label in (("reference", "确认稿"), ("actual", "Unity 实屏"), ("difference", "差异 ×4")):
        figures.append(f'<figure data-slot="{key}"><figcaption>{label}</figcaption>'
                       f'<a hidden><img alt="{label}，点击查看原图"></a><p hidden></p></figure>')
    return ('<section id="comparison" hidden><h2>同屏对照</h2><label>页面与视口 '
            f'<select>{"".join(options)}</select></label><p class="measure" aria-live="polite"></p>'
            f'<div class="frames">{"".join(figures)}</div></section>') + """
<script>
  const comparison = document.querySelector('#comparison');
  const picker = comparison.querySelector('select');
  function showCase() {
    const current = picker.selectedOptions[0].dataset;
    comparison.querySelector('.measure').textContent = current.summary;
    for (const frame of comparison.querySelectorAll('figure')) {
      const url = current[frame.dataset.slot];
      const anchor = frame.querySelector('a');
      const image = frame.querySelector('img');
      const note = frame.querySelector('p');
      anchor.hidden = !url;
      note.hidden = Boolean(url);
      if (url) {
        anchor.href = url;
        image.src = url;
      } else {
        anchor.removeAttribute('href');
        image.removeAttribute('src');
        note.textContent = current.empty;
      }
    }
  }
  picker.addEventListener('change', showCase);
  showCase();
  comparison.hidden = false;
</script>"""


def write_report(report, output):
    atomic_write(output / "report.json", lambda p: p.write_text(
        json.dumps(report, ensure_ascii=False, indent=2) + "\n", encoding="utf-8"))
    rows = []
    for case in report["cases"]:
        changed = f'{case["differentPixels"]:,}' if "differentPixels" in case else "—"
        reasons = "<br>".join(escape(s) for s in case["errors"])
        rows.append(f'<tr><th>{escape(case["id"])}</th><td>{"通过" if case["passed"] else "未通过"}</td>'
                    f'<td>{changed}</td><td>{link(case["reference"], "确认稿")}</td>'
                    f'<td>{link(case["actual"], "Unity 实屏")}</td>'
                    f'<td>{link(case.get("difference"), "差异 ×4")}</td><td>{reasons}</td></tr>')
    issues = "".join(f"<li>{escape(v)}</li>" for v in report["errors"])
    document = f'''<!doctype html><html lang="zh-CN"><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1"><title>Unity 暖灰白界面验收</title>
<style>body{{max-width:1200px;margin:2rem auto;padding:0 1rem;background:#f5f5f0;color:#232925;font:16px/1.5 system-ui}}
#comparison{{margin:1.5rem 0 2rem}}select{{font:inherit;padding:.45rem .8rem;background:white;border:1px solid #89968d;border-radius:.4rem}}
.frames{{display:grid;grid-template-columns:repeat(3,minmax(0,1fr));gap:clamp(.3rem,2vw,1.25rem)}}
.frames figure{{margin:0;min-width:0}}.frames figcaption{{font-weight:650;margin-bottom:.4rem}}
.frames img{{display:block;width:auto;height:auto;max-width:100%;max-height:68vh;border:1px solid #dbddd6;box-sizing:border-box}}
.measure{{color:#47584e}}.frames p{{padding:.5rem;background:white}}
.scroll{{overflow-x:auto}}table{{width:100%;border-collapse:collapse;background:white}}th,td{{padding:.5em;border-bottom:1px solid #dbddd6;text-align:left}}
a{{color:#205c40}}td:last-child{{font-size:.85em}}</style>
<h1>Unity 暖灰白界面验收 · {report['status']}</h1>
<p>{report['passedCases']} / {report['requiredCases']} 组通过。原尺寸逐像素比较，阈值为零。差异图将每个通道的绝对色差放大四倍，黑色表示一致。</p>
<ul>{issues}</ul>{comparison_view(report['cases'])}<h2>逐项测量</h2><div class="scroll"><table><thead><tr><th>页面与逻辑宽度</th><th>结果</th><th>不同像素</th>
<th>基准</th><th>实屏</th><th>差异</th><th>阻断原因</th></tr></thead><tbody>{''.join(rows)}</tbody></table></div>
<p>{link("report.json", "原始测量与存档状态")}</p></html>'''
    atomic_write(output / "index.html", lambda p: p.write_text(document, encoding="utf-8"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check-baseline", action="store_true", help="Validate only the locked reference; never issues a UI pass.")
    parser.add_argument("--actual", type=Path, help="Directory of name-matched native PNGs and Unity JSON sidecars")
    parser.add_argument("--output", type=Path, help="Separate report directory, outside the approved reference")
    args = parser.parse_args()
    if args.check_baseline and (args.actual or args.output):
        parser.error("--check-baseline is a separate verification")
    if not args.check_baseline and not (args.actual and args.output):
        parser.error("provide --actual and --output, or use --check-baseline")
    if not args.check_baseline:
        actual, out = args.actual.resolve(), args.output.resolve()
        protected = (DESIGN, LOCK.parent, PROJECT / "Assets")
        if out == actual or any(out == folder or folder in out.parents for folder in protected):
            parser.error("--output would overwrite the capture or design inputs")
    if not LOCK.is_file() or sha(LOCK) != LOCK_SHA256:
        message = "approved baseline.json missing or changed"
        if not args.check_baseline:
            out.mkdir(parents=True, exist_ok=True)
            write_report({"status": "BLOCKED", "requiredCases": 20, "checkedCases": 0, "passedCases": 0,
                          "errors": [message], "cases": []}, out)
        print("BLOCKED: " + message, file=sys.stderr)
        return 1
    spec = json.loads(LOCK.read_text())
    errors = baseline_errors(spec, PROJECT)
    if args.check_baseline:
        print(json.dumps({"baselineIntact": not errors, "references": len(spec["screens"]),
                          "dependencies": len(spec["dependencies"]), "errors": errors}, ensure_ascii=False))
        return int(bool(errors))
    report = verify_matrix(spec, PROJECT, actual, out, errors)
    report["baselineSha256"] = LOCK_SHA256
    write_report(report, out)
    print(f'{report["status"]} {report["passedCases"]}/{report["requiredCases"]}: {out / "report.json"}')
    return 0 if report["status"] == "PASS" else 1


if __name__ == "__main__":
    sys.exit(main())
