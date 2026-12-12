"""Pack independently rasterized selection rings."""
from pathlib import Path
import sys
from PIL import Image

source, output = map(Path, sys.argv[1:])
output.mkdir(parents=True, exist_ok=True)
for density in range(1, 7):
    rings = Image.open(source / f"rings-{density}.png").convert("RGBA")
    packed = Image.new("RGBA", (168 * density, 56 * density))
    for slot, diameter in enumerate((46, 52, 54)):
        i = diameter - 44
        x, y = i % 6 * 56 * density, i // 6 * 56 * density
        edge = diameter * density
        packed.paste(rings.crop((x, y, x + edge, y + edge)), (slot * 56 * density, 0))
    packed.save(output / f"Rings{density}.png.bytes", format="PNG", optimize=True)
