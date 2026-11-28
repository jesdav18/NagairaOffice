"""Version the existing window meshes with a warm, luminous exterior pane.

Only the glazing material changes; geometry, blinds and embedded buffers remain
byte-for-byte intact. Published source resources are never overwritten.
"""
import hashlib
import json
import struct
import uuid
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
SCENE = ROOT / 'src/Nagaira.Office.Api/wwwroot/scene'
OUT = ROOT / 'assets/drafts/nagaira-warm/sunny-windows-v2'
VARIANTS = {
    'estudio-calido-074-v1.glb': 'ventana-soleada-posterior-1-v2.glb',
    'estudio-calido-075-v1.glb': 'ventana-soleada-posterior-2-v2.glb',
    'ventana-persiana-v1.glb': 'ventana-soleada-lateral-v2.glb',
}

def generate():
    OUT.mkdir(parents=True, exist_ok=True)
    resources = json.loads((SCENE / 'templates/resources.json').read_text(encoding='utf8'))['resources']
    entries = []
    for source, destination in VARIANTS.items():
        entry = dict(next(r for r in resources if r['id'] == source))
        data = (SCENE / 'templates/assets' / source).read_bytes()
        length, kind = struct.unpack_from('<II', data, 12)
        assert kind == 0x4E4F534A
        document = json.loads(data[20:20 + length])
        panes = [m for m in document['materials'] if m.get('name', '').startswith('Cristal ahumado')]
        assert len(panes) == 1, source
        pane = panes[0]
        pane.update(name='Exterior soleado marfil', alphaMode='OPAQUE',
                    emissiveFactor=[.25, .195, .115])
        pane['pbrMetallicRoughness'] = dict(baseColorFactor=[.72, .64, .48, 1],
                                                 metallicFactor=0, roughnessFactor=.65)
        encoded = json.dumps(document, ensure_ascii=False, separators=(',', ':')).encode('utf8')
        encoded += b' ' * (-len(encoded) % 4)
        tail = data[20 + length:]
        output = struct.pack('<III', 0x46546C67, 2, 20 + len(encoded) + len(tail))
        output += struct.pack('<II', len(encoded), kind) + encoded + tail
        (OUT / destination).write_bytes(output)
        entry.update(id=destination, uri=destination, name='Ventana soleada · ' + destination.removeprefix('ventana-soleada-').removesuffix('-v2.glb'),
                     sha256=hashlib.sha256(output).hexdigest(),
                     catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL, 'nagaira:sunny:' + destination)),
                     source='tools/asset-production/sunny_windows.py')
        entries.append(entry)
    (OUT / 'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1, resources=entries), ensure_ascii=False, indent=2), encoding='utf8')

if __name__ == '__main__':
    generate()
