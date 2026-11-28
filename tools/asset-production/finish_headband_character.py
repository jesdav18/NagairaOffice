"""Finish materials and validate/export the locally rigged headband character."""
import bpy, sys, json, hashlib
from pathlib import Path
from mathutils import Quaternion, Vector

out = Path(sys.argv[sys.argv.index('--') + 1]).resolve()
bpy.ops.wm.open_mainfile(filepath=str(out/'rigged.blend'))
rig = bpy.data.objects['OfficeAgent']
mesh = bpy.data.objects['Personaje vincha blanca']
props = bpy.data.objects['Accesorios de actividades']
if not rig.get('headband_props_fitted', False):
    shift = Vector((.13, -.05, 0))
    ids = {g.index for g in props.vertex_groups if g.name in ['prop.cup', 'prop.food']}
    for vertex in props.data.vertices:
        if any(g.group in ids and g.weight > .5 for g in vertex.groups):
            vertex.co += shift
    bpy.context.view_layer.objects.active = rig
    rig.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT')
    for name in ['prop.cup', 'prop.food']:
        bone = rig.data.edit_bones[name]
        bone.head += shift
        bone.tail += shift
    bpy.ops.object.mode_set(mode='OBJECT')
    rig['headband_props_fitted'] = True
for bone in rig.data.bones:
    if bone.name.startswith('prop.'):
        bone.use_deform = True
if not rig.get('headband_cup_contact_fitted', False):
    rig.animation_data.action = bpy.data.actions['drink']
    bpy.context.scene.frame_set(13)
    bpy.context.view_layer.update()
    evaluated = props.evaluated_get(bpy.context.evaluated_depsgraph_get())
    group = props.vertex_groups['prop.cup'].index
    vertices = [v for v in props.data.vertices if any(g.group == group and g.weight > .5 for g in v.groups)]
    center = sum((props.matrix_world @ evaluated.data.vertices[v.index].co for v in vertices), Vector())/len(vertices)
    bone = rig.pose.bones['prop.cup']
    deformation = (bone.matrix @ bone.bone.matrix_local.inverted()).to_3x3()
    shift = deformation.inverted() @ (Vector((.12, -.36, 1.46))-center)
    for vertex in vertices:
        vertex.co += shift
    rig['headband_cup_contact_fitted'] = True
if not rig.get('headband_rest_adjusted', False):
    for action in bpy.data.actions:
        if action.name not in ['idle', 'walk', 'rest', 'watch_tv']:
            continue
        rig.animation_data.action = action
        for frame in range(1, int(action.frame_range[1])+1, 3):
            bpy.context.scene.frame_set(frame)
            for side, sign in [('L', -1), ('R', 1)]:
                bone = rig.pose.bones['upper_arm.'+side]
                basis = bone.bone.matrix_local.to_quaternion()
                correction = basis.inverted() @ Quaternion(Vector((0,1,0)), sign*.35) @ basis
                bone.rotation_euler = (bone.rotation_euler.to_quaternion() @ correction).to_euler('XYZ')
                bone.keyframe_insert(data_path='rotation_euler', frame=frame)
    rig['headband_rest_adjusted'] = True
rig.animation_data.action = bpy.data.actions['idle']
bpy.context.scene.frame_set(1)
bpy.context.view_layer.update()
rig.animation_data.action = None
for material in mesh.data.materials:
    if not material.use_nodes:
        continue
    for node in material.node_tree.nodes:
        if node.type != 'BSDF_PRINCIPLED':
            continue
        for name, value in [('Metallic', 0.0), ('Roughness', 0.65)]:
            socket = node.inputs[name]
            for link in list(socket.links):
                material.node_tree.links.remove(link)
            socket.default_value = value

bpy.ops.object.select_all(action='DESELECT')
for obj in [rig, mesh, bpy.data.objects['Accesorios de actividades']]:
    obj.select_set(True)
bpy.context.view_layer.objects.active = rig
path = out/'office-agent.glb'
bpy.ops.export_scene.gltf(filepath=str(path), export_format='GLB', use_selection=True,
    export_animations=True, export_animation_mode='ACTIONS', export_force_sampling=True,
    export_frame_range=False, export_def_bones=False, export_extras=True)
package = json.loads((out/'catalog-package.json').read_text(encoding='utf-8'))
package['resources'][0]['sha256'] = hashlib.sha256(path.read_bytes()).hexdigest()
(out/'catalog-package.json').write_text(json.dumps(package, ensure_ascii=False, indent=2), encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(out/'rigged.blend'))
scene = bpy.context.scene
scene.cycles.samples = 16
scene.render.resolution_x = 650
scene.render.resolution_y = 750
poses = [('drink', 13)] if '--drink-only' in sys.argv else [('idle', 1), ('walk', 7), ('work', 25), ('drink', 13)]
for name, frame in poses:
    rig.animation_data.action = bpy.data.actions[name]
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    scene.render.filepath = str(out/(name+'.png'))
    bpy.ops.render.render(write_still=True)
rig.animation_data.action = None
print('FINISHED', str(path), flush=True)
