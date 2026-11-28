"""Create a smaller director revision while preserving the original and clips."""
import bpy,sys,json,hashlib,uuid
from pathlib import Path
from mathutils import Vector
root=Path('assets/drafts/office-director/v1').resolve()
out=root/'animated-v2';out.mkdir(exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(root/'animated-v1/rigged.blend'))
rig=bpy.data.objects['OfficeAgent'];mesh=bpy.data.objects['Personaje equipo']
rig.animation_data.action=None
for track in rig.animation_data.nla_tracks:track.mute=True
for bone in rig.pose.bones:
    bone.rotation_euler=(0,0,0);bone.location=(0,0,0);bone.scale=(1,1,1)
group=mesh.vertex_groups['head'].index
anchor=rig.data.bones['head'].head_local.copy()
for vertex in mesh.data.vertices:
    weight=sum(g.weight for g in vertex.groups if g.group==group)
    vertex.co=vertex.co.lerp(anchor+(vertex.co-anchor)*.76,weight)
container=bpy.data.objects.new('Director scale',None);bpy.context.collection.objects.link(container)
rig.parent=container;container.scale=(.94,)*3
rig.animation_data.action=bpy.data.actions['idle'];bpy.context.scene.frame_set(1)
bpy.context.view_layer.update();rig.animation_data.action=None
bpy.ops.object.select_all(action='DESELECT')
for obj in [container,rig,mesh,bpy.data.objects['Accesorios de actividades']]:obj.select_set(True)
bpy.context.view_layer.objects.active=rig
path=out/'office-agent.glb'
bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_animations=True,export_animation_mode='ACTIONS',export_force_sampling=True,export_frame_range=False,export_def_bones=False,export_extras=True)
package=json.loads((root/'animated-v1/catalog-package.json').read_text(encoding='utf-8'))
entry=package['resources'][0];entry['replacesCatalogVersionId']=entry['catalogVersionId'];entry['catalogVersionId']=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira-office-director/animated-v2'))
entry['sha256']=hashlib.sha256(path.read_bytes()).hexdigest();entry['source']='tools/asset-production/resize_director_character.py'
(out/'catalog-package.json').write_text(json.dumps(package,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(out/'rigged.blend'))
sys.path.insert(0,str(Path(__file__).parent))
from trim_glb_image_padding import trim
trim(path)
