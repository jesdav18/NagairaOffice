"""Catalogued architectural modules; furniture remains independently editable."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from warm_asset_lib import *
import json, struct, hashlib, uuid

plaster=material('Pared marfil calido',(.72,.68,.59),.88)
glass=material('Vidrio arquitectonico',(.27,.38,.39),.13)
glass.node_tree.nodes['Principled BSDF'].inputs['Alpha'].default_value=.20
glass.surface_render_method='DITHERED'
entries=[];modules=[];colliders=[];floors=[]

def collider(loc,size):
    # Blender Z-up coordinates to the GLB Y-up convention.
    x,y,z=loc;w,d,h=size
    result={'min':[round(x-w/2,5),round(z-h/2,5),round(-y-d/2,5)],'max':[round(x+w/2,5),round(z+h/2,5),round(-y+d/2,5)]}
    colliders.append(result)
    return result

def solid(name,loc,size,mat,bevel=.005):
    obj=box(name,loc,size,mat,bevel);collider(loc,size);return obj

def rear_window(cx,width=1.4):
    bottom=.85;top=2.20;y=1.97
    for x in [cx-width/2,cx+width/2]:solid('Marco ventana',(x,y,(bottom+top)/2),(.04,.09,top-bottom),steel)
    for z in [bottom,top]:solid('Marco horizontal',(cx,y,z),(width,.09,.04),steel)
    solid('Vidrio de ventana',(cx,y,(bottom+top)/2),(width-.04,.012,top-bottom-.04),glass,.001)
    box('Alfeizar roble',(cx,y-.08,bottom-.03),(width+.12,.25,.05),oak,.006)
    box('Cajon persiana',(cx,y-.075,top-.025),(width-.04,.09,.055),oak,.006)
    for i in range(10):
        obj=box('Lama persiana',(cx,y-.09,top-.075-i*.035),(width-.08,.045,.008),oak,.002);obj.rotation_euler.x=.32
    for x in [cx-width*.31,cx+width*.31]:cylinder('Cordon persiana',(x,y-.1,top-.4),(x,y-.1,top-.05),.002,thread)

def rear_wall(count):
    windows={0:[],1:[(0,1.5)],2:[(-.95,1.25),(.95,1.25)]}[count]
    if not windows:solid('Pared posterior',(0,2,1.3),(4.16,.16,2.6),plaster);return
    solid('Antepecho',(0,2,.415),(4.16,.16,.83),plaster)
    solid('Dintel ventanas',(0,2,2.41),(4.16,.16,.38),plaster)
    cursor=-2.08
    for x,width in windows:
        left=x-width/2-.02;right=x+width/2+.02
        solid('Machon pared',((cursor+left)/2,2,1.525),(left-cursor,.16,1.39),plaster)
        rear_window(x,width);cursor=right
    solid('Machon pared',((cursor+2.08)/2,2,1.525),(2.08-cursor,.16,1.39),plaster)

def glass_front():
    # Clear 1.20 m central opening; glass door parked open inside the room.
    for x in [-2,2,-.62,.62]:solid('Montante vidrio',(x,-2,1.3),(.04,.055,2.6),steel)
    for x in [-1.31,1.31]:
        solid('Cristal division',(x,-2,1.3),(1.34,.012,2.52),glass,.001)
        for z in [.025,2.575]:solid('Travesano division',(x,-2,z),(1.40,.055,.05),steel)
    solid('Vidrio sobre puerta',(0,-2,2.37),(1.20,.012,.40),glass,.001)
    for z in [2.145,2.575]:solid('Dintel puerta',(0,-2,z),(1.24,.055,.05),steel)
    # Door is deliberately open: the navigation aperture matches the visible state.
    for y in [-1.96,-.86]:solid('Hoja abierta montante',(-.60,y,1.07),(.04,.035,2.14),steel)
    for z in [.025,2.115]:solid('Hoja abierta travesano',(-.60,-1.41,z),(.04,1.10,.05),steel)
    solid('Cristal puerta abierta',(-.60,-1.41,1.07),(.012,1.06,2.04),glass,.001)
    for z in [.20,1.9]:cylinder('Bisagra puerta',(-.62,-1.96,z-.04),(-.62,-1.96,z+.04),.025,chrome)
    for z in [.92,1.18]:cylinder('Apoyo tirador',(-.60,-.97,z),(-.66,-.97,z),.009,chrome)
    cylinder('Tirador puerta',(-.66,-.97,.92),(-.66,-.97,1.18),.012,chrome)

def lateral_wall(side):
    from mathutils import Matrix
    before=set(bpy.context.collection.objects);first=len(colliders)
    rear_wall(1)
    angle=math.pi/2 if side<0 else -math.pi/2
    rotation=Matrix.Rotation(angle,4,'Z')
    bpy.context.view_layer.update()
    for obj in set(bpy.context.collection.objects)-before:obj.matrix_world=rotation @ obj.matrix_world
    for box in colliders[first:]:
        lo,hi=box['min'],box['max']
        points=[(x*math.cos(angle)+z*math.sin(angle),-x*math.sin(angle)+z*math.cos(angle)) for x in [lo[0],hi[0]] for z in [lo[2],hi[2]]]
        box['min']=[round(min(p[0] for p in points),5),lo[1],round(min(p[1] for p in points),5)]
        box['max']=[round(max(p[0] for p in points),5),hi[1],round(max(p[1] for p in points),5)]

def build(count,meeting=False,sides=()):
    global colliders,floors
    colliders=[];floors=[]
    name='Sala de reunion acristalada' if meeting else ['Oficina sin ventanas','Oficina con una ventana','Oficina con dos ventanas'][count]
    if sides: name={(-2,):'Oficina ventana lateral izquierda',(2,):'Oficina ventana lateral derecha',(-2,2):'Oficina ventanas en ambos lados'}[sides]
    c=begin_collection(name)
    # Floor top is exactly zero, so objects can be placed at the ordinary ground elevation.
    floors.append(collider((0,0,-.055),(4.16,4.16,.11)))
    box('Base piso',(0,0,-.062),(4.16,4.16,.096),oak,.004)
    for row in range(16):
        y=-1.95+row*.26
        cuts=[-2.075,-1.0,1.075,2.075] if row%2 else [-2.075,0,2.075]
        for a,b in zip(cuts,cuts[1:]):box('Tablon roble',((a+b)/2,y,-.006),(b-a-.004,.256,.012),oak,.001)
    rear_wall(count)
    for x in [-2,2]:
        if x in sides:
            lateral_wall(x)
        elif meeting:
            for y in [-1.95,0,1.95]:solid('Montante lateral',(x,y,1.3),(.055,.04,2.6),steel)
            for y in [-.98,.98]:solid('Vidrio lateral',(x,y,1.3),(.012,1.91,2.52),glass,.001)
            for z in [.025,2.575]:solid('Perfil lateral',(x,0,z),(.055,4,.05),steel)
        else:
            solid('Pared lateral',(x,0,1.3),(.16,4,2.6),plaster)
            box('Zocalo roble',(x+(.085 if x<0 else -.085),0,.05),(.02,3.98,.10),oak,.003)
    glass_front()
    box('Zocalo posterior',(0,1.91,.05),(3.84,.025,.10),oak,.003)
    slug='sala-reunion-vidrio' if meeting else 'oficina-'+str(count)+'-ventanas'
    if sides: slug={(-2,):'oficina-lateral-izquierda',(2,):'oficina-lateral-derecha',(-2,2):'oficina-ambos-lados'}[sides]
    file=slug+'-v1.glb';export(c,file)
    # Standard glTF extras carries explicit, validated physical volumes.
    path=Path(output,file);raw=path.read_bytes();length=struct.unpack_from('<I',raw,12)[0]
    document=json.loads(raw[20:20+length]);document['extras']={'nagairaSpace':{'schema':1,'colliders':colliders,'floors':floors}}
    data=json.dumps(document,separators=(',',':')).encode();data+=b' '*((-len(data))%4)
    binary=raw[20+length:]
    path.write_bytes(struct.pack('<III',0x46546c67,2,20+len(data)+len(binary))+struct.pack('<II',len(data),0x4e4f534a)+data+binary)
    entries.append(dict(id=file,uri=file,name=name+' - Nagaira Warm',category='Oficinas modulares',type='OBJETO',scope='GLOBAL',pivot=[0,0,0],
        sha256=hashlib.sha256(path.read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:warm:modules:'+file)),
        license='Recurso original producido para Nagaira Office.',author='Nagaira Office',source='tools/asset-production/warm_office_modules.py'))
    modules.append(c)

if '--laterales' in args:
    build(0,sides=(-2,));build(0,sides=(2,));build(0,sides=(-2,2))
else:
    build(0);build(1);build(2);build(0,True)
Path(output,'catalog-package.json').write_text(json.dumps({'schemaVersion':1,'resources':entries},indent=2),encoding='utf8')
for i,c in enumerate(modules):
    for obj in c.objects:obj.location+=Vector(((i%2)*5.5,(i//2)*5.5,0))
stage=begin_collection('Estudio de revision')
box('Suelo estudio',(0,0,-.2),(200,200,.15),material('Fondo estudio',(.63,.60,.55),.9),0)
scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[1].default_value=.6
for loc,power in [((-3,-5,12),2300),((9,-2,10),2200),((3,10,12),2500)]:
    bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.data.energy=power;o.data.size=8
    o.rotation_euler=(Vector((3,3,0))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(14,-19,20));cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=16
cam.rotation_euler=(Vector((2.7,2.6,.4))-cam.location).to_track_quat('-Z','Y').to_euler();scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.threads_mode='FIXED';scene.render.threads=4
scene.render.resolution_x=1700;scene.render.resolution_y=1400;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(output,'oficinas-modulares-v1.blend'))
scene.render.filepath=os.path.join(output,'oficinas-modulares-v1.png');bpy.ops.render.render(write_still=True)
