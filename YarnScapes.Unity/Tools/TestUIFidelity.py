#!/usr/bin/env python3
"""Regression tests for false visual-acceptance results. Synthetic fixtures only."""
import json
import tempfile
import unittest
from pathlib import Path
from PIL import Image
from VerifyUIFidelity import audit, sha


class VisualGateTests(unittest.TestCase):
    def setUp(self):
        self.temp = tempfile.TemporaryDirectory()
        self.root = Path(self.temp.name)
        self.reference = self.root/"reference.png"
        self.actual = self.root/"actual.png"
        Image.new("RGB", (8,8), (30,80,120)).save(self.reference)
        self.actual.write_bytes(self.reference.read_bytes())
        resources = self.root/"Assets/Resources/Art"
        resources.mkdir(parents=True)
        (resources/"font.ttf").write_bytes(b"SYNTHETIC TEST FIXTURE, NOT A REAL FONT")
        (resources/"fill.png").write_bytes(self.reference.read_bytes())
        self.spec = {"width":8,"height":8,"strictPixelTolerance":0,"layoutStatus":"approved","fontStatus":"approved",
                     "assets":[{"id":"font-t1","kind":"font","status":"approved","resource":"Art/font"},
                               {"id":"progress-fill","kind":"sprite","status":"approved","resource":"Art/fill"}],
                     "pages":[{"id":"home","referenceAsset":"reference.png","referenceSha256":sha(self.reference),
                               "referenceStatus":"locked","fixture":"SYNTHETIC","nodes":[{"id":"title","rect":[0,0,8,8],"asset":"font-t1"}]}]}
        self.manifest=self.root/"contract.json"
        self.manifest.write_text(json.dumps(self.spec))
        self.meta={"renderSource":"production","referenceOverlayVisible":False,"page":"home","fixture":"SYNTHETIC",
                   "width":8,"height":8,"referenceSha256":sha(self.reference),"actualSha256":sha(self.actual),
                   "contractSha256":sha(self.manifest),"nodes":[{"id":"title","rect":[0,0,8,8]}]}

    def tearDown(self):
        self.temp.cleanup()

    def run_gate(self):
        path=self.root/"capture.json";path.write_text(json.dumps(self.meta))
        return audit(self.manifest,"home",self.actual,self.root/"report",path,self.root)

    def test_exact_synthetic_fixture_can_pass(self):
        self.assertTrue(self.run_gate()["accepted"])

    def test_scaffold_and_reference_overlay_cannot_pass(self):
        for key,value in [("renderSource","scaffold"),("referenceOverlayVisible",True)]:
            before=self.meta[key];self.meta[key]=value
            self.assertFalse(self.run_gate()["accepted"]);self.meta[key]=before

    def test_one_changed_pixel_fails_even_with_updated_capture_hash(self):
        image=Image.open(self.actual);image.putpixel((0,0),(31,80,120));image.save(self.actual)
        self.meta["actualSha256"]=sha(self.actual)
        self.assertTrue(any(x.startswith("pixel_mismatch") for x in self.run_gate()["blockers"]))

    def test_wrong_fixture_and_stale_capture_fail(self):
        self.meta["fixture"]="other";self.meta["actualSha256"]="stale"
        report=self.run_gate()
        self.assertIn("capture_metadata_mismatch: fixture",report["blockers"])
        self.assertIn("capture_metadata_mismatch: actualSha256",report["blockers"])

    def test_resizing_never_converts_failure_to_acceptance(self):
        Image.new("RGB",(4,4),(30,80,120)).save(self.actual);self.meta["actualSha256"]=sha(self.actual)
        report=self.run_gate();self.assertTrue(report["resized_for_diagnosis"]);self.assertFalse(report["accepted"])

    def test_missing_asset_fails_even_with_identical_pixels(self):
        (self.root/"Assets/Resources/Art/fill.png").unlink()
        self.assertIn("progress-fill",self.run_gate()["missing_art"])

    def test_geometry_drift_fails_even_with_identical_pixels(self):
        self.meta["nodes"][0]["rect"][0]=2
        self.assertTrue(any(x.startswith("geometry_missing_or_drifted") for x in self.run_gate()["blockers"]))


if __name__ == "__main__":
    unittest.main()
