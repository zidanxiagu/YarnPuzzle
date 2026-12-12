#!/usr/bin/env python3
"""Synthetic native-size fixtures for gate logic. These results do not certify the real game."""
import json
import tempfile
import unittest
from pathlib import Path

from PIL import Image

from VerifyApprovedWarmUI import baseline_errors, sha, verify_matrix, write_report


class GateTests(unittest.TestCase):
    def setUp(self):
        self.tmp = tempfile.TemporaryDirectory()
        self.addCleanup(self.tmp.cleanup)
        self.root = Path(self.tmp.name)
        self.actual = self.root / "capture"
        self.actual.mkdir()
        self.out = self.root / "report"
        self.ref = self.root / "locked.webp"
        self.png = self.actual / "weave-4.png"
        self.sidecar = self.actual / "weave-4.json"
        img = Image.new("RGB", (8, 12), (201, 200, 191))
        img.save(self.ref, lossless=True)
        img.save(self.png)
        dep = self.root / "font.raw"
        dep.write_bytes(b"test-only")
        self.spec = {"id": "SYNTHETIC-TEST-FIXTURE", "fixtureId": "test-fixture", "dpr": 2, "scene": "Bootstrap",
                     "viewports": [{"width": 4, "height": 6, "safeInsets": [0, 0, 0, 0]}],
                     "states": {"weave": {"selectedSpool": 4}},
                     "screens": {"weave-4": {"path": self.ref.name, "sha256": sha(self.ref)}},
                     "dependencies": {dep.name: sha(dep)}}
        self.meta = {"source": "unity-bootstrap", "captureMethod": "ScreenCapture.CaptureScreenshotAsTexture",
                     "page": "weave", "referenceOverlayVisible": False, "fixtureId": "test-fixture",
                     "logicalWidth": 4, "logicalHeight": 6, "pixelWidth": 8, "pixelHeight": 12, "dpr": 2,
                     "state": {"selectedSpool": 4}, "buildGUID": "unit-test", "unityVersion": "unit-test", "scene": "Bootstrap",
                     "safeArea": {"x": 0, "y": 0, "width": 8, "height": 12},
                     "sha256": sha(self.png)}

    def gate(self, meta=True):
        if meta:
            self.sidecar.write_text(json.dumps(self.meta))
        errors = baseline_errors(self.spec, self.root)
        return verify_matrix(self.spec, self.root, self.actual, self.out, errors)

    def test_exact_synthetic_input(self):
        report = self.gate()
        self.assertEqual(report["status"], "PASS")
        self.assertEqual(report["cases"][0]["differentPixels"], 0)
        write_report(report, self.out)
        self.assertTrue((self.out / "index.html").is_file())

    def test_one_changed_rgb_level_at_one_pixel_fails(self):
        with Image.open(self.png) as src:
            im = src.copy()
        im.putpixel((7, 11), (201, 200, 190))
        im.save(self.png)
        self.meta["sha256"] = sha(self.png)
        report = self.gate()
        self.assertEqual(report["status"], "BLOCKED")
        case = report["cases"][0]
        self.assertEqual((case["differentPixels"], case["maxChannelDelta"], case["differenceBounds"]),
                         (1, 1, (7, 11, 8, 12)))
        self.assertTrue((self.out / case["difference"]).is_file())

    def test_alpha_is_included(self):
        with Image.open(self.png) as src:
            im = src.convert("RGBA")
        im.putpixel((0, 0), (201, 200, 191, 254))
        im.save(self.png)
        self.meta["sha256"] = sha(self.png)
        self.assertEqual(self.gate()["cases"][0]["differentPixels"], 1)

    def test_bad_origin_fixture_size_and_hash_are_blocked(self):
        for key, value in (("source", "browser"), ("referenceOverlayVisible", True),
                           ("page", "daily"), ("state", {"selectedSpool": 3}), ("fixtureId", "other"), ("scene", "Preview"),
                           ("captureMethod", "screen-overlay"), ("dpr", 1), ("logicalWidth", 8),
                           ("sha256", "out-of-date"), ("buildGUID", ""), ("unityVersion", None)):
            with self.subTest(key=key):
                original = self.meta[key]
                self.meta[key] = value
                self.assertEqual(self.gate()["status"], "BLOCKED")
                self.meta[key] = original

    def test_another_stitch_with_same_level_count_and_pixels_fails(self):
        import hashlib
        encoding = lambda s: hashlib.sha256(s.encode("ascii")).hexdigest()
        self.spec["states"]["weave"].update(levelId="synthetic", filled=2, filledIndicesSha256=encoding("0,1"))
        self.meta["state"].update(levelId="synthetic", filled=2, filledIndicesSha256=encoding("0,2"))
        report = self.gate()
        self.assertEqual(report["status"], "BLOCKED")
        self.assertEqual(report["cases"][0]["differentPixels"], 0)
        self.assertTrue(any("filledIndicesSha256" in msg for msg in report["cases"][0]["errors"]))

    def test_safe_area_is_native_and_uses_unity_bottom_left(self):
        self.spec["viewports"][0]["safeInsets"] = [1, 0, 2, 1]
        self.assertEqual(self.gate()["status"], "BLOCKED")
        self.meta["safeArea"] = {"x": 2.0, "y": 4.0, "width": 6.0, "height": 6.0}
        self.assertEqual(self.gate()["status"], "PASS")

    def test_rescaled_png_and_disguised_reference_fail(self):
        Image.new("RGB", (4, 6)).save(self.png)
        self.meta["sha256"] = sha(self.png)
        self.assertEqual(self.gate()["status"], "BLOCKED")
        self.png.write_bytes(self.ref.read_bytes())
        self.meta["sha256"] = sha(self.png)
        self.assertEqual(self.gate()["status"], "BLOCKED")

    def test_partial_matrix_or_no_metadata_fails(self):
        self.assertEqual(self.gate(meta=False)["status"], "BLOCKED")
        self.spec["states"]["daily"] = {"empty": True}
        self.spec["screens"]["daily-4"] = self.spec["screens"]["weave-4"]
        report = self.gate()
        self.assertEqual((report["status"], report["passedCases"], report["requiredCases"]), ("BLOCKED", 1, 2))

    def test_changed_dependency_and_reference_fail(self):
        (self.root / "font.raw").write_bytes(b"replaced")
        self.assertEqual(self.gate()["status"], "BLOCKED")
        self.ref.write_bytes(b"different image")
        self.assertEqual(len(self.gate()["errors"]), 2)

    def test_different_builds_are_not_one_result(self):
        self.spec["states"]["library"] = {"selectedSpool": 4}
        self.spec["screens"]["library-4"] = self.spec["screens"]["weave-4"]
        self.png.with_name("library-4.png").write_bytes(self.png.read_bytes())
        alternate = dict(self.meta, page="library", buildGUID="another-build")
        self.sidecar.with_name("library-4.json").write_text(json.dumps(alternate))
        report = self.gate()
        self.assertEqual(report["status"], "BLOCKED")
        self.assertEqual(report["passedCases"], 2)


if __name__ == "__main__":
    unittest.main()
