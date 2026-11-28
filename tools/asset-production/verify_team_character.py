"""Round-trip the final GLB, check all clips, render four real exported poses.

Blender --background --python verify_team_character.py -- animated-directory
"""
import bpy, hashlib, json, math, sys
from pathlib import Path
from mathutils import Vector

out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
bpy.ops.wm.open_mainfile(filepath=str(out/'rigged.blend'))
for obj in list(bpy.data.objects):
    if obj.type=='ARMATURE' or obj.name in ['Personaje equipo','Accesorios de actividades']:
        bpy.data.objects.remove(obj,do_unlink=True)
for action in list(bpy.data.actions): bpy.data.actions.remove(action)
bpy.ops.import_scene.gltf(filepath=str(out/'office-agent.glb'))
rig=next(obj for obj in bpy.context.scene.objects if obj.type=='ARMATURE')
for track in rig.animation_data.nla_tracks: track.mute=True
expected=['idle','walk','sit','stand','work','prepare_coffee','carry_cup','drink','collect','microwave','eat','eat_seated','rest','watch_tv','play','door','reach','greet','think','celebrate','error']
actions={name:next((a for a in bpy.data.actions if a.name==name or a.name.startswith(name+'_')),None) for name in expected}
assert all(actions.values()), 'Missing animation'
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH' and any(m.type=='ARMATURE' and m.object==rig for m in o.modifiers)]
assert meshes, 'No skinned meshes'
for obj in meshes:
    assert all(v.groups for v in obj.data.vertices), 'Unweighted vertices'
scene=bpy.context.scene
report={}
for name,action in actions.items():
    rig.animation_data.action=action
    poses=[]
    for frame in [1, int(action.frame_range[1]/2), int(action.frame_range[1])]:
        scene.frame_set(frame)
        bpy.context.view_layer.update()
        points=[v.co for obj in meshes for v in obj.evaluated_get(bpy.context.evaluated_depsgraph_get()).data.vertices]
        assert all(math.isfinite(c) for p in points for c in p), 'Nonfinite pose'
        low=[min(p[i] for p in points) for i in range(3)]
        high=[max(p[i] for p in points) for i in range(3)]
        assert max(high[i]-low[i] for i in range(3))<4, 'Exploded deformation'
        poses.append({'frame':frame,'min':low,'max':high})
    report[name]=poses
scene.cycles.samples=12
scene.render.resolution_x=520
scene.render.resolution_y=600
for name,frame in [('idle',1),('walk',7),('work',25),('drink',13)]:
    rig.animation_data.action=actions[name]
    scene.frame_set(frame)
    bpy.context.view_layer.update()
    scene.render.filepath=str(out/('export-'+name+'.png'))
    bpy.ops.render.render(write_still=True)
(out/'export-validation.json').write_text(json.dumps({'clips':report,'skinnedMeshes':len(meshes),'status':'passed','sha256':hashlib.sha256((out/'office-agent.glb').read_bytes()).hexdigest()},indent=2))
print('GLB_ROUNDTRIP_OK',out,flush=True)
