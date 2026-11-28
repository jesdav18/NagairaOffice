"""Normalize and optimize a generated source without overwriting it.

Blender --background --python prepare_team_character.py -- source.glb review
The exported asset has floor origin, 1.94 m height and Blender front -Y.
"""
import bpy, bmesh, sys, json
from pathlib import Path
from mathutils import Vector

args = sys.argv[sys.argv.index('--')+1:]
source, out = Path(args[0]).resolve(), Path(args[1]).resolve()
out.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(source))
meshes = [o for o in bpy.context.scene.objects if o.type=='MESH']
for obj in meshes:
    matrix = obj.matrix_world.copy()
    obj.parent = None
    obj.matrix_world = matrix
bpy.ops.object.select_all(action='DESELECT')
for obj in meshes:
    obj.select_set(True)
bpy.context.view_layer.objects.active = meshes[0]
bpy.ops.object.join()
mesh = bpy.context.object
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
low = Vector(tuple(min(v.co[i] for v in mesh.data.vertices) for i in range(3)))
high = Vector(tuple(max(v.co[i] for v in mesh.data.vertices) for i in range(3)))
scale = 1.94/(high.z-low.z)
offset = Vector(((low.x+high.x)/2, (low.y+high.y)/2, low.z))
for vertex in mesh.data.vertices:
    vertex.co = (vertex.co-offset)*scale
before = len(mesh.data.polygons)
bm = bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
bm.to_mesh(mesh.data)
bm.free()
triangles = sum(len(p.vertices)-2 for p in mesh.data.polygons)
if triangles>50000:
    modifier = mesh.modifiers.new('Office geometry budget','DECIMATE')
    modifier.ratio = 50000/triangles
    modifier.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=modifier.name)
bm = bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
bm.to_mesh(mesh.data)
bm.free()
for polygon in mesh.data.polygons:
    polygon.use_smooth = True
for material in mesh.data.materials:
    if material.use_nodes:
        for node in material.node_tree.nodes:
            if node.type=='BSDF_PRINCIPLED':
                for name,value in [('Metallic',0),('Roughness',.65)]:
                    socket=node.inputs[name]
                    for link in list(socket.links): material.node_tree.links.remove(link)
                    socket.default_value=value
bpy.ops.export_scene.gltf(filepath=str(out/'character-normalized.glb'),export_format='GLB',use_selection=True)
(out/'inspection.json').write_text(json.dumps({'sourceFaces':before,'triangles':sum(len(p.vertices)-2 for p in mesh.data.polygons),'vertices':len(mesh.data.vertices),'heightMeters':1.94,'bounds':{'min':list(low),'max':list(high)}},indent=2))
scene=bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=12
scene.cycles.use_denoising=True
scene.render.resolution_x=520
scene.render.resolution_y=600
scene.render.resolution_percentage=100
scene.world.use_nodes=True
scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.7,.7,.7,1)
scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.5
for location,energy,size in [((2,-4,5),420,4),((-3,-2,3),230,3),((1,3,4),320,3)]:
    bpy.ops.object.light_add(type='AREA',location=location)
    obj=bpy.context.object
    obj.data.energy=energy
    obj.data.size=size
    obj.rotation_euler=(Vector((0,0,1))-obj.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add()
camera=bpy.context.object
camera.data.type='ORTHO'
camera.data.ortho_scale=2.3
scene.camera=camera
for name,location in [('front',(0,-5,1.05)),('back',(0,5,1.05))]:
    camera.location=location
    camera.rotation_euler=(Vector((0,0,.97))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
print('PREPARED',out,flush=True)
