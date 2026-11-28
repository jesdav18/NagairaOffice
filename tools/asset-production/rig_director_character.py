"""Rig the approved cartoon director with proportions fitted to his reference.

Blender --background --python rig_director_character.py -- normalized.glb output
"""
from pathlib import Path

source = Path(__file__).with_name('rig_generated_character.py').read_text(encoding='utf-8')
source = source.replace("mesh.name='Agente sudadera azul'", "mesh.name='Personaje equipo'")
source = source.replace('for p in mesh.data.polygons:p.use_smooth=True', '''
import bmesh
bm=bmesh.new();bm.from_mesh(mesh.data)
bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
bm.to_mesh(mesh.data);bm.free()
for p in mesh.data.polygons:p.use_smooth=True
''')
# Remap the anatomical heights of the shared adult rig to the cartoon body.
source = source.replace('def bone(name,h,t,parent=None,deform=True):', '''
landmarks=[(0,0),(.12,.12),(.53,.36),(.96,.70),(1.08,.82),(1.23,.96),(1.46,1.15),(1.48,1.22),(1.85,1.85),(1.94,1.94)]
def remap(value, inverse=False):
    points=[(b,a) for a,b in landmarks] if inverse else landmarks
    for (a,b),(c,d) in zip(points,points[1:]):
        if value<=c: return b+(value-a)*(d-b)/(c-a)
    return value
def bone(name,h,t,parent=None,deform=True):
    h=(h[0],h[1],remap(h[2]));t=(t[0],t[1],remap(t[2]))
''')
for old,new in [('s*.19','s*.23'),('s*.295','s*.33'),('s*.395','s*.41'),('s*.416','s*.44'),('s*.10','s*.15'),('s*.11','s*.15')]:
    source=source.replace(old,new)
source=source.replace("x,y,z=v.co;s='R'", "x,y,z=v.co;z=remap(z,True);s='R'")
source=source.replace('smooth(.16,.22,ax)','smooth(.22,.29,ax)').replace('smooth(.18,.23,ax)','smooth(.24,.30,ax)')
source=source.replace("-.46*amount", "-.29*amount")
source=source.replace("exec(animation)", """
# Keep the shorter forearms and props clear of the oversized face.
animation=animation.replace("else -.65", "else -.35")
animation=animation.replace("-1.9-.12*wave", "-1.40-.08*wave")
animation=animation.replace("rot('upper_arm.'+l,-.35)", "rot('upper_arm.'+l,-.35,0,s*.18)")
exec(animation)
""")
source=source.replace('nagaira-meshy-navy/', 'nagaira-office-director/')
source=source.replace('Nagaira; Meshy 7.1 via Magnific; rig local','Nagaira; Hi3D Portrait via Magnific; rig local')
source=source.replace('center=sum(tips,Vector())/len(tips)', 'center=sum(tips,Vector())/len(tips) if tips else rig.data.bones[name].tail_local.copy()')
source=source.replace("for name,phase in [('idle',0),('walk',.25),('work',.5),('drink',.25)]:",'for name,phase in []:')
exec(compile(source,str(Path(__file__).with_name('rig_generated_character.py')),'exec'))
package=json.loads((out/'catalog-package.json').read_text(encoding='utf-8'))
package['resources'][0]['name']='Director'
package['resources'][0]['source']='tools/asset-production/rig_director_character.py'
(out/'catalog-package.json').write_text(json.dumps(package,ensure_ascii=False,indent=2),encoding='utf-8')
