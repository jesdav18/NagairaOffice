"""Export the approved Blender review as independent, catalog-ready GLBs.

Run with Blender --background --python this_file -- <output directory>.
The source .blend remains untouched. Layout and light placement live in data.
"""
import bpy, json, math, hashlib, uuid, re, sys
from pathlib import Path
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[2]
OUT = ROOT / (sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'assets/drafts/nagaira-reference-review/web-v1')
OUT.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'assets/drafts/nagaira-reference-review/v1/revision-oficina.blend'))
scene = bpy.context.scene
source_objects = list(scene.objects)
groups = []
logo = [o for o in source_objects if o.name.startswith('Marca ') and o.type == 'FONT']
visual = lambda o: o.type in ('MESH', 'FONT', 'CURVE')
for c in list(bpy.data.collections):
    objects = [o for o in c.objects if visual(o) and o not in logo]
    if not objects: continue
    if c.name == 'Arquitectura':
        boards = [o for o in objects if o.name.startswith('Tablon')]
        groups.append(('Piso de roble en tablones', boards))
        groups.extend((o.name, [o]) for o in objects if o not in boards)
    elif c.name == 'Escenario de revision':
        groups.append(('Cuadro inspiracion', [o for o in objects if 'cuadro' in o.name.lower()]))
    elif c.name == 'Credenza y marca editable':
        printer = [o for o in objects if o.name.startswith(('Impresora', 'Salida papel'))]
        groups.extend([('Impresora', printer), ('Credenza de roble', [o for o in objects if o not in printer])])
    elif c.name == 'Frutero y accesorios cocina':
        fruit = [o for o in objects if o.name.startswith('Frut')]
        groups.append(('Frutero', fruit))
        for side in [-1, 1]:
            groups.append(('Planta salon' if side < 0 else 'Planta director', [o for o in objects if o not in fruit and o.matrix_world.translation.x * side > 0]))
    else: groups.append((c.name, objects))

# Convert Blender transmission glass to portable transparent PBR glass.
# This is deliberately local to these exported assets.
for m in bpy.data.materials:
    if not m.use_nodes: continue
    bs = m.node_tree.nodes.get('Principled BSDF')
    if bs and bs.inputs['Transmission Weight'].default_value > 0:
        bs.inputs['Transmission Weight'].default_value = 0
        bs.inputs['Alpha'].default_value = .15
        bs.inputs['Roughness'].default_value = .12
        m.surface_render_method = 'DITHERED'

doc = json.loads((ROOT/'src/Nagaira.Office.Api/wwwroot/scene/studio.json').read_text(encoding='utf-8-sig'))
doc.update(name='Nagaira · estudio cálido', instances=[], surfaces=[])
doc['environment'].update(background='#1d2330', exposure=1.15, intensity=2.1, sun=[-3,10,5], ambientIntensity=.45)
doc['camera'].update(target=[0,.65,0], distance=27, span=13.4, direction=[15,14.3,19])
doc['grid'].update(size=24, divisions=48, color='#6b645a')
entries=[]
def identifier(value): return str(uuid.uuid5(uuid.NAMESPACE_URL, 'nagaira:approved-reference:web-v1:'+value))
def xyz(v): return [float(v.x),float(v.z),float(-v.y)]
def save(path, value): path.write_text(json.dumps(value,ensure_ascii=False,indent=2),encoding='utf8')
def entry(filename,name,kind,category):
    value=dict(id=filename,uri=filename,name=name+' · Estudio cálido',category=category,type=kind,scope='GLOBAL',pivot=[0,0,0],sha256=hashlib.sha256((OUT/filename).read_bytes()).hexdigest(),catalogVersionId=identifier(filename),license='Recurso original Nagaira; plantas de Poly Haven, CC0.',author='Nagaira Office; plantas: Poly Haven',source='tools/asset-production/export_reference_office.py')
    entries.append(value);return value

depsgraph=bpy.context.evaluated_depsgraph_get()
for number,(name,objects) in enumerate(groups):
    if not objects: continue
    copies=[]
    for original in objects:
        mesh=bpy.data.meshes.new_from_object(original.evaluated_get(depsgraph),depsgraph=depsgraph)
        mesh.transform(original.matrix_world)
        copy=bpy.data.objects.new(original.name,mesh);scene.collection.objects.link(copy);copies.append(copy)
    points=[v.co for o in copies for v in o.data.vertices]
    if not points: continue
    lo=Vector([min(v[i] for v in points) for i in range(3)])
    hi=Vector([max(v[i] for v in points) for i in range(3)])
    origin=Vector(((lo.x+hi.x)/2,(lo.y+hi.y)/2,lo.z))
    for o in copies:o.data.transform(Matrix.Translation(-origin))
    bpy.ops.object.select_all(action='DESELECT')
    for o in copies:o.select_set(True)
    bpy.context.view_layer.objects.active=copies[0]
    bpy.ops.object.join();merged=bpy.context.object
    bounds={'min':[lo.x-origin.x,0,origin.y-hi.y],'max':[hi.x-origin.x,hi.z-lo.z,origin.y-lo.y]}
    if name == 'Piso de roble en tablones':
        merged['nagairaSpace']={'schema':1,'colliders':[bounds],'floors':[bounds]}
    filename='estudio-calido-'+str(number).zfill(3)+'-v1.glb'
    bpy.ops.export_scene.gltf(filepath=str(OUT/filename),export_format='GLB',use_selection=True,export_apply=True,export_yup=True,export_materials='EXPORT',export_extras=True,export_cameras=False,export_lights=False)
    resource=entry(filename,name,'OBJETO','Estudio cálido')
    resource['bounds']=bounds
    if name == 'Piso de roble en tablones':resource['space']={'schema':1,'colliders':[bounds],'floors':[bounds]}
    doc['instances'].append(dict(id=identifier('instance:'+name),name=name,resource=filename,position=xyz(origin),rotation=0,scale=1))
    bpy.data.objects.remove(merged,do_unlink=True)
    print('EXPORTED',name,flush=True)

# Local lights move, rotate, duplicate and disappear with their owning object.
for light in [o for o in source_objects if o.type=='LIGHT' and not o.name.startswith('Relleno')]:
    position=Vector(xyz(light.matrix_world.translation))
    direction=Vector(xyz(light.matrix_world.to_quaternion() @ Vector((0,0,-1))))
    prefix=('Spot pared marca' if 'marca' in light.name else 'Colgante barra' if 'colgante' in light.name else 'Gabinetes superiores' if 'LED' in light.name else 'Ventana con persiana')
    candidates=[i for i in doc['instances'] if i['name'].startswith(prefix)]
    owner=min(candidates,key=lambda i:(Vector(i['position'])-position).length)
    offset=Vector(owner['position'])
    owner.setdefault('lights',[]).append(dict(position=list(position-offset),target=list(position+direction*2-offset),color='#ffd09a',intensity=20 if 'marca' in light.name else 12 if 'LED' in light.name else 25 if 'colgante' in light.name else 60,distance=8,angle=60))

# Render just the existing lettering into a replaceable photo resource.
# This is a logo texture, never a substitute for the 3D office.
for o in source_objects:o.hide_render = o not in logo
for o in logo:
    mat=o.data.materials[0].copy();o.data.materials.clear();o.data.materials.append(mat)
    bs=mat.node_tree.nodes.get('Principled BSDF')
    bs.inputs['Emission Color'].default_value=bs.inputs['Base Color'].default_value
    bs.inputs['Emission Strength'].default_value=1
camera=scene.camera;camera.hide_render=False;camera.location=Vector((0,1.45,1.91))
camera.rotation_euler=(Vector((-5.29,1.45,1.91))-camera.location).to_track_quat('-Z','Y').to_euler()
camera.data.ortho_scale=3.5
scene.render.resolution_x=1400;scene.render.resolution_y=520;scene.render.resolution_percentage=100
scene.render.film_transparent=True;scene.render.image_settings.color_mode='RGBA';scene.cycles.samples=8
scene.render.filepath=str(OUT/'marca-estudio-calido-v1.png')
bpy.ops.render.render(write_still=True)
entry('marca-estudio-calido-v1.png','Logo reemplazable','FOTO','Identidad')
doc['surfaces'].append(dict(id=identifier('logo'),name='Logo de empresa · reemplazable',kind='photo',size=[3.5,1.3,.01],position=[-5.285,1.91,-1.45],rotation=90,color='#ffffff',roughness=1,opacity=1,texture='marca-estudio-calido-v1.png'))
save(OUT/'catalog-package.json',dict(schemaVersion=1,resources=entries))
save(OUT/'estudio-calido.json',doc)
print('READY',len(entries),len(doc['instances']),flush=True)
