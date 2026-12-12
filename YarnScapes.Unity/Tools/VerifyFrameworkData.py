"""Verify the active gallery; optionally verify a separate historical catalog against the original APK."""
import argparse
import hashlib
import json
from pathlib import Path
import sys
import zipfile

sys.path.insert(0, str(Path(__file__).resolve().parent))
from AuditLevel import analyze


def verify_archive(resources):
    project = Path(__file__).resolve().parents[1]
    assets = project/'Assets'
    catalog=json.loads((resources/'Framework/catalog.json').read_text(encoding='utf-8-sig'))
    local=json.loads((resources/'Levels/level_catalog.json').read_text(encoding='utf-8-sig'))['levels']
    local={entry['levelId']:entry for entry in local}
    authored={key for key,entry in local.items() if entry['sourceResource'].startswith('LevelArtwork/Approved/')}
    checks=[]
    with zipfile.ZipFile(Path(__file__).resolve().parents[2]/'base.apk') as apk:
        for path in (assets/'Original/FrameworkSnapshot').glob('*.json'):
            assert path.read_bytes()==apk.read('assets/init_data/'+path.stem), path
            checks.append('source bytes '+path.stem)
        for category in catalog['categories']:
            source=json.loads(apk.read('assets/init_data/'+category['uid']))
            assert [key for key in category['levelIds'] if key not in authored]==['level_'+str(x['id']) for x in source]
            checks.append('ordered category '+category['name'])
        for entry in catalog['levels']:
            if not entry['available']:
                continue
            chart_root = (assets / 'Resources') if entry['levelId'] in authored else resources
            level=json.loads((chart_root/'Levels'/(entry['levelId']+'.json')).read_text(encoding='utf-8-sig'))
            image=chart_root/(entry['finishedResource']+'.png')
            has_background=bool(local[entry['levelId']].get('backgroundYarn'))
            assert entry['paletteCount']==len(level['palette'])+int(has_background), entry['levelId']
            assert entry['paintableCells']==(len(level['cells']) if has_background else sum(v>=0 for v in level['cells'])), entry['levelId']
            if entry['levelId'] in authored:
                assert image.is_file() and level['paintId']==entry['paintId'], entry['levelId']
                checks.append('authored chart '+entry['levelId'])
                continue
            source_name=hashlib.md5(entry['pixelMapUrl'].encode()).hexdigest()+'.png'
            assert image.read_bytes()==apk.read('assets/init_data/images/'+source_name), entry['levelId']
            size,palette,cells=analyze(image)
            assert [level['width'],level['height']]==list(size), entry['levelId']
            assert level['cells']==cells, entry['levelId']
            assert len(level['palette'])==len(palette), entry['levelId']
            for got,want in zip(level['palette'],palette):
                assert all(abs(got[k]-v/255)<1e-6 for k,v in zip(('r','g','b','a'),want)),entry['levelId']
            checks.append('pixel map and palette '+entry['levelId'])
    print('SOURCE_CHECKS_PASSED',len(checks))


if __name__=='__main__':
    from BuildGalleryCollection import build
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--archive', nargs='?', type=Path,
                        const=Path(__file__).resolve().parents[1]/'Design/Archive/RetiredGallery',
                        help='Check the archived catalog and pixel maps against the original APK')
    args = parser.parse_args()
    if args.archive:
        verify_archive(args.archive)
    else:
        build(check=True)
