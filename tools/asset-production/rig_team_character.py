"""Adapt the shared office rig to each reviewed team character.

Blender --background --python rig_team_character.py -- normalized.glb output slug
Publication is deliberately separate from generation and visual review.
"""
import json, sys
from pathlib import Path

slug = sys.argv[sys.argv.index('--')+3]
profile = json.loads(Path(__file__).with_name('team_character_profiles.json').read_text(encoding='utf-8'))[slug]
source = Path(__file__).with_name('rig_generated_character.py').read_text(encoding='utf-8')
source = source.replace("mesh.name='Agente sudadera azul'", "mesh.name='Personaje equipo'")
source = source.replace('for p in mesh.data.polygons:p.use_smooth=True', '''
# glTF imports split vertices at UV seams. Weld again before computing weights
# so both sides of a seam deform together; UVs remain on the face loops.
import bmesh
bm=bmesh.new()
bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
bm.to_mesh(mesh.data)
bm.free()
for p in mesh.data.polygons:p.use_smooth=True
''')
if slug=='amarilla-vincha':
    source=source.replace('dist=.00001','dist=.0015')
    source=source.replace("for b in rig.pose.bones:b.rotation_mode='XYZ'", '''
# Identify denim from the source texture: wrists overlap the waist in height,
# so a height-only region would incorrectly bind sleeve cuffs to the pelvis.
import numpy as np
denim=set()
for material in mesh.data.materials:
    if not material.use_nodes: continue
    for node in material.node_tree.nodes:
        if node.type!='BSDF_PRINCIPLED': continue
        links=node.inputs['Base Color'].links
        if not links or links[0].from_node.type!='TEX_IMAGE': continue
        image=links[0].from_node.image
        width,height=image.size
        pixels=np.asarray(image.pixels[:],dtype=np.float32).reshape(height,width,4)
        for loop in mesh.data.loops:
            u,v=mesh.data.uv_layers.active.data[loop.index].uv
            red,green,blue,_=pixels[min(height-1,max(0,int(v*height))),min(width-1,max(0,int(u*width)))]
            if blue>red*1.12 and blue>green*1.02:
                denim.add(loop.vertex_index)
def leg_smooth(a,b,x):
    t=max(0,min(1,(x-a)/(b-a)))
    return t*t*(3-2*t)
for vertex in mesh.data.vertices:
    x,y,z=vertex.co
    if z>=1.25 or abs(x)>.28 or (z>.65 and vertex.index not in denim): continue
    side='R' if x>=0 else 'L'
    blend=1
    knee=leg_smooth(.44,.62,z)
    ankle=leg_smooth(.10,.20,z)
    hip=leg_smooth(.98,1.10,z)
    torso=leg_smooth(1.06,1.18,z)
    weights={g.group:g.weight*(1-blend) for g in vertex.groups}
    for name,value in [('hips',hip*(1-torso)),('spine',hip*torso),('thigh.'+side,(1-hip)*knee),('shin.'+side,(1-hip)*(1-knee)*ankle),('foot.'+side,(1-hip)*(1-knee)*(1-ankle))]:
        index=mesh.vertex_groups[name].index
        weights[index]=weights.get(index,0)+blend*value
    for group in list(vertex.groups): mesh.vertex_groups[group.group].remove([vertex.index])
    total=sum(weights.values())
    for index,value in weights.items():
        if value>0: mesh.vertex_groups[index].add([vertex.index],value/total,'REPLACE')
for b in rig.pose.bones:b.rotation_mode='XYZ'
''')
for old, new in [
    ('s*.19', 's*'+str(profile['shoulder'])),
    ('s*.295', 's*'+str(profile['elbow'])),
    ('s*.395', 's*'+str(profile['wrist'])),
    ('s*.416', 's*'+str(profile['hand'])),
    ('s*.10', 's*'+str(profile['leg'])),
    ('s*.11', 's*'+str(profile['leg']))
]:
    source = source.replace(old, new)
# Anatomical fallback must leave the wider torso attached to the spine.
width = profile['body']
source = source.replace('smooth(.16,.22,ax)', f'smooth({width-.02},{width+.06},ax)')
source = source.replace('smooth(.18,.23,ax)', f'smooth({width+.02},{width+.08},ax)')
source = source.replace('center=sum(tips,Vector())/len(tips)', "center=sum(tips,Vector())/len(tips) if tips else rig.data.bones[name].tail_local.copy()")
source = source.replace('nagaira-meshy-navy/', 'nagaira-team-blue/'+slug+'/')
source = source.replace('Nagaira; Meshy 7.1 via Magnific; rig local', 'Nagaira; Hi3D Portrait via Magnific; rig local')
source = source.replace("for name,phase in [('idle',0),('walk',.25),('work',.5),('drink',.25)]:", 'for name,phase in []:')
exec(compile(source, str(Path(__file__).with_name('rig_generated_character.py')), 'exec'))
package = json.loads((out/'catalog-package.json').read_text(encoding='utf-8'))
package['resources'][0]['name'] = 'Personaje · '+profile['name']
package['resources'][0]['source'] = 'tools/asset-production/rig_team_character.py'
(out/'catalog-package.json').write_text(json.dumps(package,ensure_ascii=False,indent=2),encoding='utf-8')
