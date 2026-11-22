#!/usr/bin/env python3
"""Measure RGB differences, without conflating bounds checks with visual fidelity."""
import argparse
import hashlib
import json
from pathlib import Path

import numpy as np
from PIL import Image

ROOT = Path(__file__).resolve().parents[1]


def pixels(path):
    return np.asarray(Image.open(path).convert('RGB'), dtype=float)


def measure(before, after):
    spec = json.loads((ROOT / 'Assets/Resources/UIBlueprint/t1c1-v1.json').read_text())
    result = {'metric': 'Mean absolute RGB channel difference on a 0–255 scale',
              'interpretation': 'Lower is closer. This is not a similarity percentage or visual approval.',
              'pages': []}
    for page in spec['pages']:
        name = page['id']
        reference = ROOT / 'Assets/Editor/UIFidelity/References' / (name + '.png')
        ref = pixels(reference)
        mask = np.ones(ref.shape[:2], dtype=bool)
        live = {x['id']: x for x in json.loads((after / (name + '.layout.json')).read_text())['elements']}
        exclusions = []
        for node in page['nodes']:
            asset, identity = node.get('asset', ''), node['id']
            dynamic = asset == 'font-t1' and live.get(identity, {}).get('text') != node['text']
            artwork = asset.startswith('card-') or asset in ('ocean-board', 'ocean-preview')
            if dynamic or artwork or asset == 'spool':
                x, y, w, h = map(round, node['rect'])
                if asset == 'spool':
                    y += 52
                    h = 115  # Original levels legitimately have different yarn dyes.
                mask[max(0, y-3):y+h+3, max(0, x-3):x+w+3] = False
                exclusions.append(identity + (' yarn dye' if asset == 'spool' else ''))
        old, new = pixels(before / (name + '.png')), pixels(after / (name + '.png'))
        result['pages'].append({'page': name, 'excluded': exclusions, 'compared_pixels': int(mask.sum()),
                                'before_rgb_mae': float(np.abs(old-ref)[mask].mean()),
                                'after_rgb_mae': float(np.abs(new-ref)[mask].mean()),
                                'after_exact_pixel_fraction': float((np.abs(new-ref).max(axis=2)[mask] == 0).mean()),
                                'reference_sha256': hashlib.sha256(reference.read_bytes()).hexdigest()})
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser()
    parser.add_argument('before', type=Path)
    parser.add_argument('after', type=Path)
    parser.add_argument('--output', required=True, type=Path)
    args = parser.parse_args()
    report = measure(args.before, args.after)
    args.output.write_text(json.dumps(report, ensure_ascii=False, indent=2))
    print(json.dumps(report, ensure_ascii=False, indent=2))
