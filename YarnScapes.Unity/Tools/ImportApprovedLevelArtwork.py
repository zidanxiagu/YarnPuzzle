#!/usr/bin/env python3
"""Refresh gallery metadata. --archive-dir imports the hash-locked 2026-11 artwork into a separate archive."""
import argparse
import hashlib
import json
from pathlib import Path
import shutil

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT.parent / "aigc/level-art-style-2026-11-19"


def import_archive(destination):
    manifest = json.loads((SOURCE / "manifest.json").read_text())
    entries = manifest["levels"]
    assert len(entries) == len({x["level_id"] for x in entries}) == 103
    # Verify the entire input set before touching destination files.
    for entry in entries:
        image = SOURCE / entry["output"]
        assert hashlib.sha256(image.read_bytes()).hexdigest() == entry["output_sha256"], image
    destination.mkdir(parents=True, exist_ok=True)
    for entry in entries:
        shutil.copyfile(SOURCE / entry["output"], destination / (entry["level_id"] + ".png"))
    record = {"source": "aigc/level-art-style-2026-11-19", "count": len(entries), "levels": [
        {"levelId": x["level_id"], "sha256": x["output_sha256"], "width": x["width"], "height": x["height"]}
        for x in entries]}
    (destination.parent / "approved-artwork.json").write_text(json.dumps(record, indent=2) + "\n")
    print("Imported 103 approved PNGs unchanged; source level JSON was not modified.")


if __name__ == "__main__":
    from BuildGalleryCollection import build
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive-dir', type=Path, help='Separate destination for the old Approved directory')
    args = parser.parse_args()
    if args.archive_dir is None:
        build()
    elif args.archive_dir.resolve().is_relative_to(PROJECT / 'Assets'):
        parser.error('Archive artwork must be written outside the Unity Assets tree.')
    else:
        import_archive(args.archive_dir.resolve())
