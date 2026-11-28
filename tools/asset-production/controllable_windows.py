"""Add a persistent blind morph to the existing sunny window assets."""
import bpy, json, hashlib, uuid
from pathlib import Path
ROOT = Path(__file__).resolve().parents[2]
SOURCE = ROOT/'assets/drafts/nagaira-warm/sunny-windows-v2'
OUT = ROOT/'assets/drafts/nagaira-warm/controllable-windows-v1'
OUT.mkdir(parents=True, exist_ok=True)
entries = []
for entry in json.loads((SOURCE/'catalog-package.json').read_text(encoding='utf8'))['resources']:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=str(SOURCE/entry['uri']))
    objects = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    # Imported glTF Y is Blender Z. Bake all object transforms before morphing.
    bpy.ops.object.select_all(action='DESELECT')
    for obj in objects: obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.shape_key_add(name='Basis')
    closed = obj.shape_key_add(name='Persiana')
    glass = set()
    wood = set()
    for face in obj.data.polygons:
        name = obj.data.materials[face.material_index].name
        if name.startswith('Exterior soleado'): glass.update(face.vertices)
        if name.startswith(('roble-claro', 'Costura tono piedra')): wood.update(face.vertices)
    low = min(obj.data.vertices[i].co.z for i in glass)
    high = max(obj.data.vertices[i].co.z for i in glass)
    height = high-low
    # The rolled-up blind occupies the upper 40% of the pane. Extend its
    # slats and cords to the sill, keeping the headbox and sill unchanged.
    anchor = high - height*.012
    movable = [i for i in wood if low+height*.57 < obj.data.vertices[i].co.z < high-height*.005]
    assert movable
    bottom = min(obj.data.vertices[i].co.z for i in movable)
    factor = (anchor-low)/(anchor-bottom)
    for i in movable:
        closed.data[i].co.z = anchor + (obj.data.vertices[i].co.z-anchor)*factor
    name = entry['id'].replace('soleada', 'controlable').replace('-v2.glb', '-v1.glb')
    bpy.ops.export_scene.gltf(filepath=str(OUT/name), export_format='GLB', use_selection=True, export_yup=True, export_morph=True, export_try_sparse_sk=False, export_animations=False)
    entry.update(id=name,uri=name,name=entry['name'].replace('soleada','con persiana regulable'),sha256=hashlib.sha256((OUT/name).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:controls:'+name)),source='tools/asset-production/controllable_windows.py')
    entries.append(entry)
(OUT/'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),ensure_ascii=False,indent=2),encoding='utf8')
