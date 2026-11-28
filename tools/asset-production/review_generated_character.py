"""Normalize and render a downloaded character without publishing it.
Blender --background --python ... -- <input.glb> <review-directory>
"""
import bpy, sys, json
from pathlib import Path
from mathutils import Vector

args=sys.argv[sys.argv.index('--')+1:]
source=Path(args[0]).resolve();out=Path(args[1]).resolve();out.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(source))
objects=list(bpy.context.scene.objects);meshes=[o for o in objects if o.type=='MESH']
points=[o.matrix_world@Vector(c) for o in meshes for c in o.bound_box]
low=Vector(tuple(min(p[i] for p in points) for i in range(3)))
high=Vector(tuple(max(p[i] for p in points) for i in range(3)))
scale=1.94/(high.z-low.z)
root=bpy.data.objects.new('CharacterScale',None);bpy.context.collection.objects.link(root)
for o in objects:
    if not o.parent:o.parent=root
root.scale=(scale,)*3
root.location=Vector((-(low.x+high.x)*.5,-(low.y+high.y)*.5,-low.z))*scale
bpy.context.view_layer.update()
report={'source':source.name,'heightMeters':1.94,'sourceBounds':{'min':list(low),'max':list(high)},'meshes':len(meshes),'vertices':sum(len(o.data.vertices) for o in meshes),'triangles':sum(sum(len(p.vertices)-2 for p in o.data.polygons) for o in meshes),'armatures':sum(o.type=='ARMATURE' for o in objects),'materials':[m.name for m in bpy.data.materials],'animations':[a.name for a in bpy.data.actions]}
(out/'inspection.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
bpy.ops.object.select_all(action='DESELECT')
for o in objects+[root]:o.select_set(True)
bpy.ops.export_scene.gltf(filepath=str(out/'character-normalized.glb'),export_format='GLB',use_selection=True)
scene=bpy.context.scene;scene.render.engine='CYCLES';scene.cycles.samples=40;scene.cycles.use_denoising=True
scene.render.resolution_x=850;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.7,.7,.7,1);scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.5
scene.view_settings.view_transform='AgX'
for location,energy,size in [((2,-4,5),420,4),((-3,-2,3),230,3),((1,3,4),320,3)]:
    bpy.ops.object.light_add(type='AREA',location=location);o=bpy.context.object;o.data.energy=energy;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.mesh.primitive_plane_add(size=200)
floor=bpy.context.object;material=bpy.data.materials.new('Studio white');material.diffuse_color=(.85,.85,.85,1);floor.data.materials.append(material)
bpy.ops.object.camera_add();camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=2.35;scene.camera=camera
for name,location in [('front',(0,-5,1.15)),('three-quarter',(2.5,-5,2.1)),('back',(1.5,5,1.8))]:
    camera.location=location;camera.rotation_euler=(Vector((0,0,.98))-camera.location).to_track_quat('-Z','Y').to_euler();scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'review.blend'))
print(json.dumps(report))
