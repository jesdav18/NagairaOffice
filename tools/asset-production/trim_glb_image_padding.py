"""Exclude glTF alignment padding from embedded PNG buffer-view lengths.

Keeps the binary payload and image pixels untouched. Some imported generators
include a padding byte after IEND in the view itself, which our validator rejects.
"""
import hashlib, json, struct, sys
from pathlib import Path

def trim(path):
    path=Path(path)
    data=path.read_bytes()
    length=struct.unpack_from('<I',data,12)[0]
    document=json.loads(data[20:20+length])
    binary=data[28+length:]
    changed=False
    for image in document.get('images',[]):
        if image.get('mimeType')!='image/png': continue
        view=document['bufferViews'][image['bufferView']]
        offset=view.get('byteOffset',0)
        png=binary[offset:offset+view['byteLength']]
        assert png[:8]==b'\x89PNG\r\n\x1a\n'
        cursor=8
        while cursor+12<=len(png):
            size=struct.unpack_from('>I',png,cursor)[0]
            end=cursor+12+size
            assert end<=len(png), 'Truncated PNG'
            if png[cursor+4:cursor+8]==b'IEND':
                assert size==0
                trailing=png[end:]
                assert len(trailing)<=3 and all(b in (0,32) for b in trailing), 'Unexpected data after PNG'
                if trailing:
                    view['byteLength']=end
                    changed=True
                break
            cursor=end
        else: raise ValueError('Missing IEND')
    if changed:
        encoded=json.dumps(document,separators=(',',':'),ensure_ascii=False).encode('utf-8')
        encoded+=b' '*((-len(encoded))%4)
        path.write_bytes(struct.pack('<III',0x46546c67,2,28+len(encoded)+len(binary))+struct.pack('<II',len(encoded),0x4e4f534a)+encoded+struct.pack('<II',len(binary),0x004e4942)+binary)
    package_path=path.with_name('catalog-package.json')
    package=json.loads(package_path.read_text(encoding='utf-8'))
    package['resources'][0]['sha256']=hashlib.sha256(path.read_bytes()).hexdigest()
    package_path.write_text(json.dumps(package,ensure_ascii=False,indent=2),encoding='utf-8')
    print('IMAGE_VIEWS_VALID',path,changed,flush=True)

if __name__=='__main__':
    for path in sys.argv[1:]: trim(path)
