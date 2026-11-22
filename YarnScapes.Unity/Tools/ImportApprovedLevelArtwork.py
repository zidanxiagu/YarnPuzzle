#!/usr/bin/env python3
"""Copy approved, hash-locked PNGs without resizing or modifying source levels."""
import hashlib
import json
from pathlib import Path
import shutil

PROJECT = Path(__file__).resolve().parents[1]
SOURCE = PROJECT.parent / "aigc/level-art-style-2026-11-19"
DESTINATION = PROJECT / "Assets/Resources/LevelArtwork/Approved"


def main():
    manifest = json.loads((SOURCE / "manifest.json").read_text())
    entries = manifest["levels"]
    assert len(entries) == len({x["level_id"] for x in entries}) == 103
    # Verify the entire input set before touching destination files.
    for entry in entries:
        image = SOURCE / entry["output"]
        assert hashlib.sha256(image.read_bytes()).hexdigest() == entry["output_sha256"], image
        assert (PROJECT / "Assets/Resources/Levels" / (entry["level_id"] + ".json")).is_file()
    DESTINATION.mkdir(parents=True, exist_ok=True)
    for entry in entries:
        shutil.copyfile(SOURCE / entry["output"], DESTINATION / (entry["level_id"] + ".png"))
    record = {"source": "aigc/level-art-style-2026-11-19", "count": len(entries), "levels": [
        {"levelId": x["level_id"], "sha256": x["output_sha256"], "width": x["width"], "height": x["height"]}
        for x in entries]}
    (DESTINATION.parent / "approved-artwork.json").write_text(json.dumps(record, indent=2) + "\n")
    print("Imported 103 approved PNGs unchanged; source level JSON was not modified.")


if __name__ == "__main__":
    main()
