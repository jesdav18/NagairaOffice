"""Match the director's body landmarks to the existing office cast before rigging."""
import bpy,sys
from pathlib import Path
root=Path('assets/drafts/office-director/v1').resolve()
out=root/'proportions-v3';out.mkdir(exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(root/'review/character-normalized.glb'))
landmarks=[(0,0),(.12,.12),(.36,.53),(.70,.96),(.82,1.08),(.96,1.23),(1.10,1.48),(1.94,1.94)]
def height(z):
    for (a,b),(c,d) in zip(landmarks,landmarks[1:]):
        if z<=c:return b+(z-a)*(d-b)/(c-a)
    return z
for obj in bpy.context.scene.objects:
    if obj.type!='MESH':continue
    for vertex in obj.data.vertices:
        x,y,z=vertex.co
        neck=max(0,min(1,(z-1.15)/.07));neck=neck*neck*(3-2*neck)
        width=.82*(1-neck)+(.46/.84)*neck
        vertex.co=(x*width,y*width,height(z))
bpy.ops.export_scene.gltf(filepath=str(out/'character.glb'),export_format='GLB')
