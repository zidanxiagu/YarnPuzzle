#!/usr/bin/env python3
"""Expose Rubik's existing OpenType tabular figures to UGUI Text, which cannot request tnum."""
from pathlib import Path

from fontTools import subset
from fontTools.ttLib import TTFont

FONT_DIR = Path(__file__).resolve().parents[1] / "Assets/Resources/Fonts"


def build(weight, family, codepoints):
    source = FONT_DIR / f"Rubik-{weight}.ttf"
    font = TTFont(source, recalcTimestamp=False)
    gsub = font["GSUB"].table
    feature = next(f.Feature for f in gsub.FeatureList.FeatureRecord if f.FeatureTag == "tnum")
    alternates = {}
    for lookup_id in feature.LookupListIndex:
        for table in gsub.LookupList.Lookup[lookup_id].SubTable:
            alternates.update(table.mapping)
    digits = {i: alternates[font.getBestCmap()[i]] for i in range(ord("0"), ord("9") + 1)}
    for table in font["cmap"].tables:
        if table.isUnicode():
            table.cmap.update(digits)

    # Retain the original outlines, metrics, hinting and copyright. The derived faces
    # carry their own family and PostScript names and share the package's Rubik-OFL.txt.
    full = f"{family} {weight}"
    postscript = full.replace(" ", "")
    names = font["name"]
    for record in names.names:
        replacement = {1: family, 2: weight, 3: postscript + "-2.300", 4: full,
                       6: postscript, 16: family, 17: weight}.get(record.nameID)
        if replacement is not None:
            record.string = replacement.encode(record.getEncoding())
    options = subset.Options()
    options.name_IDs = ["*"]
    options.layout_features = ["kern"]
    sub = subset.Subsetter(options=options)
    sub.populate(unicodes=codepoints)
    sub.subset(font)
    font.save(FONT_DIR / (postscript + ".ttf"))


if __name__ == "__main__":
    build("Regular", "Warm Progress Figures", range(32, 127))
