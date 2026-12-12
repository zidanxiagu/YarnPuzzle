"""Build the two player catalogs and new stitch charts from the gallery's finished PNGs.

Run this file from any directory. --check regenerates everything in memory and
compares it to the checked-in data. The original Ginger Kitten chart and its
playable background have an existing save format and are read, never generated.
"""
import argparse
import hashlib
import json
from collections import Counter
from pathlib import Path
from uuid import NAMESPACE_URL, uuid5

from PIL import Image
from AuditLevel import lab

PROJECT = Path(__file__).resolve().parents[1]
RESOURCES = PROJECT / "Assets/Resources"
ARTWORK = RESOURCES / "LevelArtwork"
LEVELS = RESOURCES / "Levels"
COLLECTION = "knit-subjects"
CAT = "level_90000001"
CHART_SIDE = 40

# IDs are permanent save keys. New and For You are views of these same pieces.
PIECES = (
    (CAT, "Ginger Kitten", "Animal"),
    ("level_90000002", "River Otter", "Animal"),
    ("level_90000003", "Pocket Camera", "Objects"),
    ("level_90000004", "Winter Mitten", "Festival"),
    ("level_90000005", "Little Astronaut", "People"),
    ("level_90000006", "Sunflower", "Nature"),
    ("level_90000007", "Cloud Friend", "Cute"),
    ("level_90000008", "Lotus Mandala", "Mandala"),
    ("level_90000009", "Heart Eyes", "Emoji"),
    ("level_90000010", "Berry Tart", "Food"),
    ("level_90000011", "Moon Dragon", "Fantasy"),
    ("level_90000012", "Rose Cottage", "House"),
    ("level_90000013", "Ribbon Bow", "Fashion"),
    ("level_90000014", "Peace Dove", "Faith"),
)


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def chart_for(image):
    """One top-down chart cell per block; transparent pixels contribute no dye."""
    if image.mode != "RGBA" or image.width != image.height:
        raise ValueError(f"Expected square RGBA subject artwork, got {image.mode} {image.size}")
    if image.getchannel("A").getextrema() != (0, 255):
        raise ValueError("Subject must have a transparent background and opaque stitches")

    # Pillow's RGBA resampler averages premultiplied colours, preventing invisible
    # background RGB from leaking into the palette on the edge of the silhouette.
    grid = list(image.resize((CHART_SIDE, CHART_SIDE), Image.Resampling.BOX).getdata())
    dyes = [p[:3] for p in grid if p[3] >= 128]
    if not dyes or len(dyes) == len(grid):
        raise ValueError("The sampled chart needs both subject and blank cells")
    strip = Image.new("RGB", (len(dyes), 1))
    strip.putdata(dyes)
    quantized = strip.quantize(colors=8, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE)
    candidates = quantized.convert("RGB")
    counts = Counter(candidates.getdata())
    palette = []
    tones = []
    index_for = {}
    for color, _ in sorted(counts.items(), key=lambda item: (-item[1], item[0])):
        tone = lab(color)
        distances = [sum((a - b) ** 2 for a, b in zip(tone, t)) for t in tones]
        # A single yarn can carry variation in its fibre lighting. Keep sufficiently
        # different colours as separate spools rather than numbering every highlight.
        if distances and min(distances) < 12 ** 2:
            index_for[color] = distances.index(min(distances))
        else:
            index_for[color] = len(palette)
            palette.append(color)
            tones.append(tone)
    indices = iter(index_for[color] for color in candidates.getdata())
    cells = [next(indices) if p[3] >= 128 else -1 for p in grid]
    return [dict(r=r / 255, g=g / 255, b=b / 255, a=1) for r, g, b in palette], cells


def outputs():
    levels, local_entries, entries, fingerprints = {}, [], [], []
    themes = {}
    for key, name, theme in PIECES:
        filename = ARTWORK / "Approved" / (key + ".png")
        source = "LevelArtwork/Approved/" + key
        chart_path = LEVELS / (key + ".json")
        with Image.open(filename) as image:
            size = image.size
            if key == CAT:
                chart = json.loads(chart_path.read_text(encoding="utf-8-sig"))
            else:
                palette, cells = chart_for(image)
                chart = dict(levelId=key, displayName=name, width=CHART_SIDE, height=CHART_SIDE,
                             palette=palette, cells=cells, emptyCellValue=-1,
                             artImageResource=source, finishedImageResource=source,
                             fillAnimationSeconds=.16, completionDelaySeconds=.35, routeStepSeconds=.045,
                             paintId=name.lower().replace(" ", "-"), categories="For You,New," + theme,
                             sourceNote="Stitch chart sampled from the visible knitted subject; transparent cells are empty.")
                levels[chart_path] = chart

        tags = "For You," + ("" if key == CAT else "New,") + theme
        entry = dict(levelId=key, displayName=name, groupCategory=theme, categories=tags,
                     sourceResource=source, finishedResource=source,
                     unfilledResource=chart.get("unfilledImageResource", ""))
        has_background = key == CAT
        if has_background:
            entry.update(sourceResource="LevelArtwork/Subjects/" + key, backgroundYarn="#E9C294")
        local_entries.append(entry)
        details = {k: v for k, v in entry.items() if k != "backgroundYarn"}
        details.update(available=True, paintId=chart["paintId"], width=chart["width"], height=chart["height"],
                       paletteCount=len(chart["palette"]) + int(has_background),
                       paintableCells=len(chart["cells"]) if has_background else sum(v >= 0 for v in chart["cells"]))
        entries.append(details)
        item = dict(levelId=key, sha256=sha256(filename), width=size[0], height=size[1])
        if has_background:
            subject_path = RESOURCES / (entry["sourceResource"] + ".png")
            with Image.open(subject_path) as thumb:
                if thumb.mode != "RGBA" or thumb.getchannel("A").getextrema() != (0, 255):
                    raise ValueError("Ginger Kitten album artwork must have a transparent background")
            item["gallerySha256"] = sha256(subject_path)
        fingerprints.append(item)
        themes.setdefault(theme, []).append(key)

    # Preserve the same stable category IDs and translated labels as the UI.
    source_data = PROJECT / "Assets/Original/FrameworkSnapshot/init_data.json"
    catalog_source = json.loads(source_data.read_text(encoding="utf-8-sig"))["category"]
    translated = {"New": "最新", "For You": "为你推荐", "Animal": "动物", "Objects": "物品", "Festival": "节日",
                  "People": "人物", "Nature": "自然", "Cute": "可爱", "Mandala": "曼陀罗", "Emoji": "表情",
                  "Food": "美食", "Fantasy": "幻想", "House": "房屋", "Fashion": "时尚", "Faith": "信仰"}
    all_ids = [e["levelId"] for e in entries]
    categories = []
    for category in catalog_source:
        name = category["category_name"]
        ids = all_ids[1:] if name == "New" else all_ids if name == "For You" else themes[name]
        categories.append(dict(id=str(category["id"]), uid=category["category_uid"], name=name,
                               label=translated[name], newTag=name == "New", forYouTag=name == "For You",
                               levelIds=ids))
    levels[LEVELS / "level_catalog.json"] = dict(schemaVersion=1, collection=COLLECTION, levels=local_entries)
    levels[RESOURCES / "Framework/catalog.json"] = dict(schemaVersion=2, collection=COLLECTION, levels=entries,
                                                       categories=categories, daily=[])
    levels[ARTWORK / "approved-artwork.json"] = dict(collection=COLLECTION, count=len(fingerprints), levels=fingerprints)
    return levels


def verify_published_resources():
    ids = {piece[0] for piece in PIECES}
    # Resources are included in the player even when the catalog never opens them.
    for folder, pattern, expected in (
        (ARTWORK / "Approved", "*.png", ids),
        (ARTWORK / "Subjects", "*.png", {CAT}),
        (LEVELS, "level_*.json", ids | {"level_catalog"}),
    ):
        actual = {p.stem for p in folder.glob(pattern)}
        if actual != expected:
            raise ValueError(f"{folder.name} differs from the active collection: {sorted(actual ^ expected)}")
    for folder in ("NativeGallery", "LevelImages", "YarnMaterialsV1"):
        legacy = next((RESOURCES / folder).rglob("level_*.png"), None)
        if legacy:
            raise ValueError(f"Retired artwork is still bundled: {legacy}")


def build(check=False):
    data = outputs()
    expected = {}
    for path, value in data.items():
        expected[path] = (json.dumps(value, ensure_ascii=False, indent=2) + "\n").encode()
        if path.parent == LEVELS and path.name != "level_catalog.json":
            guid = uuid5(NAMESPACE_URL, "yarnscapes/Levels/" + path.name).hex
            expected[path.with_suffix(".json.meta")] = (
                "fileFormatVersion: 2\nguid: " + guid + "\nTextScriptImporter:\n  externalObjects: {}\n"
                "  userData: \n  assetBundleName: \n  assetBundleVariant: \n").encode()
    outdated = [path for path, value in expected.items() if not path.is_file() or path.read_bytes() != value]
    if check and outdated:
        raise SystemExit("Gallery needs regeneration: " + ", ".join(str(p.relative_to(PROJECT)) for p in outdated))
    for path in outdated:
        path.write_bytes(expected[path])
    if check:
        verify_published_resources()
    print(f"Gallery: {len(PIECES)} playable artworks across {len(set(p[2] for p in PIECES))} subjects; "
          f"{len(outdated)} files updated.")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true")
    build(parser.parse_args().check)
