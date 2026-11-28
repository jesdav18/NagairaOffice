"""Immutable wider desk and shared rug, derived from the approved furniture."""
import sys,json,hashlib,uuid
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from warm_asset_lib import *
ROOT=Path(__file__).resolve().parents[2]
source=ROOT/'assets/drafts/nagaira-reference-review/web-v1'
doc=json.loads((source.parent/'web-details-v1/estudio-calido.json').read_text(encoding='utf-8-sig'))
entries=[]
for name,filename,label,factors in [
    ('Escritorio Analista','escritorio-amplio-v1.glb','Escritorio de roble 220 cm',(2.2/1.84,1,1)),
    ('Alfombra puesto Analista','alfombra-equipo-v1.glb','Alfombra para isla de trabajo',(4.9/2.28,3.6/1.615,1))]:
    item=next(i for i in doc['instances'] if i['name']==name)
    c=begin_collection(label)
    before=set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(source/item['resource']))
    imported=set(bpy.data.objects)-before
    for obj in imported:
        world=obj.matrix_world.copy()
        if obj.type=='MESH':
            obj.data.transform(world)
            obj.parent=None;obj.matrix_world.identity()
            for vertex in obj.data.vertices:
                for axis in range(3):vertex.co[axis]*=factors[axis]
            for owner in list(obj.users_collection):owner.objects.unlink(obj)
            c.objects.link(obj)
    for obj in imported:
        if obj.type!='MESH':bpy.data.objects.remove(obj,do_unlink=True)
    export(c,filename)
    points=[o.matrix_world@Vector(v) for o in c.objects for v in o.bound_box]
    xyz=[(v.x,v.z,-v.y) for v in points]
    bounds=dict(min=[min(p[a] for p in xyz) for a in range(3)],max=[max(p[a] for p in xyz) for a in range(3)])
    entries.append(dict(id=filename,uri=filename,name=label,category='Mobiliario' if 'Escritorio' in name else 'Alfombras',type='OBJETO',scope='GLOBAL',pivot=[0,0,0],bounds=bounds,sha256=hashlib.sha256(Path(output,filename).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:workstation-upgrade:'+filename)),license='Geometría original para Nagaira Office.',author='Nagaira Office',source='tools/asset-production/workstation_upgrade.py'))
Path(output,'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),ensure_ascii=False,indent=2),encoding='utf8')
bpy.ops.wm.save_as_mainfile(filepath=str(Path(output,'puestos-amplios.blend')))
