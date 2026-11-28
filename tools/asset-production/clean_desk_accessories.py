"""Export desk props without notebooks, preserving the team dividers."""
import bpy,json,sys,hashlib,uuid
from pathlib import Path
from mathutils import Vector,Matrix
root=Path(__file__).resolve().parents[2]
out=Path(sys.argv[sys.argv.index('--')+1]).resolve();out.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(root/'assets/drafts/nagaira-reference-review/v1/revision-oficina.blend'))
doc=json.loads((root/'assets/drafts/nagaira-reference-review/web-details-v1/estudio-calido.json').read_text(encoding='utf8'))
entries=[]
for role in ['Analista','Director']:
    item=next(i for i in doc['instances'] if i['name']=='Accesorios escritorio '+role)
    x,y,z=item['position'];origin=Vector((x,-z,y))
    source=bpy.data.collections['Accesorios escritorio '+role]
    graph=bpy.context.evaluated_depsgraph_get();copies=[]
    for original in list(source.objects):
        if original.name.startswith('Cuaderno') or (role=='Director' and original.name.startswith('Separador bajo escritorio')) or original.type not in ('MESH','CURVE','FONT'):continue
        mesh=bpy.data.meshes.new_from_object(original.evaluated_get(graph),depsgraph=graph)
        mesh.transform(Matrix.Translation(-origin)@original.matrix_world)
        obj=bpy.data.objects.new(original.name+' sin separador',mesh);bpy.context.scene.collection.objects.link(obj);copies.append(obj)
    bpy.ops.object.select_all(action='DESELECT')
    for obj in copies:obj.select_set(True)
    file='accesorios-limpios-'+role.lower()+'-v1.glb'
    bpy.ops.export_scene.gltf(filepath=str(out/file),export_format='GLB',use_selection=True,export_yup=True,export_materials='EXPORT',export_cameras=False,export_lights=False)
    points=[(v.co.x,v.co.z,-v.co.y) for o in copies for v in o.data.vertices]
    bounds=dict(min=[min(p[a] for p in points) for a in range(3)],max=[max(p[a] for p in points) for a in range(3)])
    entry=dict(id=file,uri=file,name='Accesorios sin cuadernos ? '+role,category='Decoración',type='OBJETO',scope='GLOBAL',pivot=[0,0,0],bounds=bounds,sha256=hashlib.sha256((out/file).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:director-accessories:'+file)),license='Geometría original para Nagaira Office.',author='Nagaira Office',source='tools/asset-production/clean_desk_accessories.py')
    entries.append(entry)
(out/'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),ensure_ascii=False,indent=2),encoding='utf8')
