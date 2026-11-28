"""Render front and profile views for shoulder and neck review."""
import bpy,sys
from pathlib import Path
from mathutils import Vector
out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
bpy.ops.wm.open_mainfile(filepath=str(out/'rigged.blend'))
scene=bpy.context.scene
rig=bpy.data.objects['OfficeAgent'];rig.animation_data.action=bpy.data.actions['idle']
scene.frame_set(1)
scene.cycles.samples=16
for name,position in [('front',(0,-4,1.2)),('side',(4,0,1.2))]:
    camera=scene.camera;camera.location=position
    camera.rotation_euler=(Vector((0,0,1.03))-camera.location).to_track_quat('-Z','Y').to_euler()
    scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
