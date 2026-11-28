"""Prepare the headband character with the office's shared animation contract.

Input must be the visually reviewed, normalized GLB (1.94 m, front -Y in Blender).
Uses a separate output package; never changes the existing published character.
"""
from pathlib import Path

# Reuse the established animation/prop exporter, adjusting this character's
# A-pose landmarks and identity. Final geometry and poses require visual review.
source = Path(__file__).with_name('rig_generated_character.py').read_text(encoding='utf-8')
source = source.replace("mesh.name='Agente sudadera azul'", "mesh.name='Personaje vincha blanca'")
source = source.replace("for p in mesh.data.polygons:p.use_smooth=True", """
# Keep the dense generated source for future edits; the office gets a lighter mesh.
import bmesh
bm = bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm, verts=list(bm.verts), dist=.00001)
bm.to_mesh(mesh.data)
bm.free()
triangles = sum(len(p.vertices)-2 for p in mesh.data.polygons)
if triangles > 50000:
    bpy.context.view_layer.objects.active = mesh
    modifier = mesh.modifiers.new('Office geometry budget', 'DECIMATE')
    modifier.ratio = 50000 / triangles
    modifier.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier=modifier.name)
bm = bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
bm.to_mesh(mesh.data)
bm.free()
print('OPTIMIZED', len(mesh.data.vertices), len(mesh.data.polygons), flush=True)
for p in mesh.data.polygons:p.use_smooth=True
""")
source = source.replace("(s*.295,0,1.23)", "(s*.35,0,1.23)")
source = source.replace("(s*.395,-.005,1.005)", "(s*.49,-.005,1.005)")
source = source.replace("(s*.416,-.025,.88)", "(s*.56,-.025,.88)")
source = source.replace("'Agente \u00b7 Sudadera azul'", "'Personaje \u00b7 Vincha blanca'")
source = source.replace('nagaira-meshy-navy/', 'nagaira-headband-ivory/')
source = source.replace('Nagaira; Meshy 7.1 via Magnific; rig local', 'Nagaira; Hi3D Portrait via Magnific; rig local')
source = source.replace("'source':'tools/asset-production/rig_generated_character.py'", "'source':'tools/asset-production/rig_headband_character.py'")
source = source.replace("for name,phase in [('idle',0),('walk',.25),('work',.5),('drink',.25)]:", "for name,phase in []:")
exec(compile(source, str(Path(__file__).with_name('rig_generated_character.py')), 'exec'))
