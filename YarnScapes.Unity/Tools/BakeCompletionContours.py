"""Bake small contour fields for non-readable production textures. Run after editing catalog artwork."""
import base64
import json
from pathlib import Path

import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt

root = Path(__file__).resolve().parents[1] / "Assets/Resources"
catalog = json.loads((root / "Framework/catalog.json").read_text())
size = 64
profiles = []
for source in dict.fromkeys(level["sourceResource"] for level in catalog["levels"]):
    image = Image.open(root / (source + ".png")).convert("RGBA")
    alpha = image.getchannel("A")
    # Ignore imperceptible stray export pixels; leave two source pixels for edge filtering.
    bound = alpha.point(lambda a: 255 if a >= 4 else 0).getbbox()
    if not bound:
        continue
    x0, y0, x1, y1 = bound
    x0, y0 = max(0, x0 - 2), max(0, y0 - 2)
    x1, y1 = min(image.width, x1 + 2), min(image.height, y1 + 2)
    w, h = x1-x0, y1-y0
    mask = np.asarray(alpha.crop((x0, y0, x1, y1)).resize((size, size), Image.Resampling.BOX)) >= 18
    dist = distance_transform_edt(np.pad(mask, 1), sampling=(h/size, w/size))[1:-1, 1:-1]
    field = np.where(mask, 1 + np.rint(254*np.minimum(1, dist/(min(w,h)*.23))), 0).astype("uint8")
    yy, xx = np.nonzero(np.asarray(alpha.crop((x0, y0, x1, y1)))>=18)
    phase = (xx+.5+.92*(yy+.5))/(w+.92*h)
    profiles.append(dict(source=source, crop=[x0/image.width, y0/image.height, w/image.width, h/image.height],
        phase=[float(phase.min()), float(phase.max())], field=base64.b64encode(field.tobytes()).decode()))
(root / "CompletionArt/Contours.json").write_text(json.dumps(dict(size=size,profiles=profiles),separators=(",",":"))+"\n")
