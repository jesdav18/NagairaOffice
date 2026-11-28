"""Publishable follow-up: split architectural trim and preserve floor metadata.
Original versioned assets remain unchanged; output is a separate package.
"""
import bpy,json,struct,hashlib,uuid
from pathlib import Path
from mathutils import Vector,Matrix
ROOT=Path(__file__).resolve().parents[2]
BASE=ROOT/'assets/drafts/nagaira-reference-review/web-v1'
OUT=ROOT/'assets/drafts/nagaira-reference-review/web-details-v1';OUT.mkdir(parents=True,exist_ok=True)
manifest=json.loads((BASE/'catalog-package.json').read_text(encoding='utf8'))
doc=json.loads((BASE/'estudio-calido.json').read_text(encoding='utf8'))
entries=[]
def uid(value):return str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:reference-details:v1:'+value))
def xyz(v):return [v.x,v.z,-v.y]
def entry(filename,name,bounds,space=None):
    r=dict(id=filename,uri=filename,name=name+' · Estudio cálido',category='Arquitectura',type='OBJETO',scope='GLOBAL',pivot=[0,0,0],bounds=bounds,sha256=hashlib.sha256((OUT/filename).read_bytes()).hexdigest(),catalogVersionId=uid(filename),license='Recurso original Nagaira Office.',author='Nagaira Office',source='tools/asset-production/refine_reference_collisions.py')
    if space:r['space']=space
    entries.append(r);return r
floor=next(r for r in manifest['resources'] if r['name'].startswith('Piso de roble'))
data=(BASE/floor['uri']).read_bytes();length=struct.unpack_from('<I',data,12)[0]
gltf=json.loads(data[20:20+length]);gltf.setdefault('extras',{})['nagairaSpace']=floor['space']
encoded=json.dumps(gltf,separators=(',',':')).encode();encoded+=b' '*((-len(encoded))%4)
tail=data[20+length:];filename='piso-estudio-calido-v2.glb'
(OUT/filename).write_bytes(struct.pack('<III',0x46546c67,2,20+len(encoded)+len(tail))+struct.pack('<II',len(encoded),0x4e4f534a)+encoded+tail)
entry(filename,'Piso de roble en tablones',floor['bounds'],floor['space'])
for i in doc['instances']:
    if i['resource']==floor['id']:i['resource']=filename
doc['instances']=[i for i in doc['instances'] if i['name']!='Arquitectura complementaria']
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'assets/drafts/nagaira-reference-review/v1/revision-oficina.blend'))
for m in bpy.data.materials:
    if not m.use_nodes:continue
    bs=m.node_tree.nodes.get('Principled BSDF')
    if bs and bs.inputs['Transmission Weight'].default_value>0:
        bs.inputs['Transmission Weight'].default_value=0;bs.inputs['Alpha'].default_value=.15;m.surface_render_method='DITHERED'
deps=bpy.context.evaluated_depsgraph_get()
for n,original in enumerate(list(bpy.data.collections['Arquitectura complementaria'].objects)):
    mesh=bpy.data.meshes.new_from_object(original.evaluated_get(deps),depsgraph=deps);mesh.transform(original.matrix_world)
    points=[v.co for v in mesh.vertices];lo=Vector([min(v[j] for v in points) for j in range(3)]);hi=Vector([max(v[j] for v in points) for j in range(3)])
    origin=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z));mesh.transform(Matrix.Translation(-origin))
    o=bpy.data.objects.new(original.name,mesh);bpy.context.scene.collection.objects.link(o)
    bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o
    filename='detalle-arquitectura-'+str(n)+'-v1.glb'
    bpy.ops.export_scene.gltf(filepath=str(OUT/filename),export_format='GLB',use_selection=True,export_yup=True,export_cameras=False,export_lights=False)
    bounds=dict(min=[lo.x-origin.x,0,origin.y-hi.y],max=[hi.x-origin.x,hi.z-lo.z,origin.y-lo.y])
    entry(filename,original.name,bounds)
    doc['instances'].append(dict(id=uid('instance:'+original.name),name=original.name,resource=filename,position=xyz(origin),rotation=0,scale=1))
    bpy.data.objects.remove(o,do_unlink=True)
(OUT/'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),ensure_ascii=False,indent=2),encoding='utf8')
(OUT/'estudio-calido.json').write_text(json.dumps(doc,ensure_ascii=False,indent=2),encoding='utf8')
