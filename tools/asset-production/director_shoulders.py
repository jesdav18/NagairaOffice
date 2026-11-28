"""Lower the raised jacket shoulders with a smooth, localized deformation."""
import bpy
from pathlib import Path
root=Path('assets/drafts/office-director/v1').resolve()
out=root/'proportions-v4';out.mkdir(exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(root/'proportions-v3/character.glb'))
def smooth(a,b,value):
    t=max(0,min(1,(value-a)/(b-a)));return t*t*(3-2*t)
for obj in bpy.context.scene.objects:
    if obj.type!='MESH':continue
    for vertex in obj.data.vertices:
        x,y,z=vertex.co
        shoulder=smooth(1.25,1.40,z)*(1-smooth(1.51,1.56,z))*smooth(.065,.16,abs(x))
        vertex.co.z-=.085*shoulder
        vertex.co.x*=1+.07*shoulder
bpy.ops.export_scene.gltf(filepath=str(out/'character.glb'),export_format='GLB')
