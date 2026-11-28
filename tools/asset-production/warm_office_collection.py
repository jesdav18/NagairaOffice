"""Independent Blender asset production. No runtime or database dependencies."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from warm_asset_lib import *
import json
import hashlib
import uuid

cream = material('Ceramica marfil', (.79,.75,.65), .31)
terracotta = material('Tapizado terracota', (.40,.16,.105), .85)
brass = material('Laton cepillado', (.48,.32,.12), .28,.75)
glass = material('Cristal ahumado', (.23,.32,.33), .13)
glass.diffuse_color=(.23,.32,.33,.23)
glass.node_tree.nodes.get('Principled BSDF').inputs['Alpha'].default_value=.23
glass.surface_render_method='DITHERED'
lamp = material('Difusor calido', (.95,.77,.45), .4)
bs=lamp.node_tree.nodes.get('Principled BSDF')
bs.inputs['Emission Color'].default_value=(1,.69,.32,1)
bs.inputs['Emission Strength'].default_value=2
collections=[]
entries=[]

def asset(slug,name,category,build):
    c=begin_collection(name)
    build()
    filename=slug+'-v1.glb'
    export(c,filename)
    collections.append(c)
    register(filename,name,category,'OBJETO')

def register(filename,name,category,kind):
    entries.append(dict(id=filename,uri=filename,name=name,category=category,type=kind,
        scope='GLOBAL',pivot=[0,0,0],sha256=hashlib.sha256(Path(output,filename).read_bytes()).hexdigest(),
        catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:warm:collection:1:'+filename)),
        license='Recurso original producido para el proyecto Nagaira Office.',
        author='Produccion original Nagaira Office mediante Blender',source='tools/asset-production/warm_office_collection.py'))

def pivot(name,position,objects):
    root=bpy.data.objects.new(name,None);bpy.context.collection.objects.link(root);root.location=position
    bpy.context.view_layer.update()
    for obj in objects:
        matrix=obj.matrix_world.copy();obj.parent=root;obj.matrix_world=matrix
    return root

def handle(name,x,y,z,length):
    for dz in [-length/2,length/2]:cylinder(name+' soporte',(x,y+.025,z+dz),(x,y,z+dz),.012,chrome)
    cylinder(name,(x,y,z-length/2),(x,y,z+length/2),.014,chrome)

def refrigerator():
    box('Carcasa acero',(0,.025,.94),(.73,.67,1.84),chrome,.045)
    box('Junta frontal',(0,-.316,.95),(.69,.018,1.78),rubber,.02)
    for z,h,label in [(.37,.61,'Congelador'),(1.255,1.12,'Refrigerador')]:
        before=set(bpy.context.collection.objects)
        box(label+' puerta',(0,-.35,z),(.685,.07,h),chrome,.025)
        handle(label+' tirador',-.255,-.413,z,.30)
        pivot(label+' bisagra',(.342,-.32,z),set(bpy.context.collection.objects)-before)
    box('Panel de temperatura',(-.13,-.388,1.44),(.12,.007,.16),grommet,.008)
    for z in [1.42,1.45,1.48]:box('Indicador LED',(-.13,-.394,z),(.048,.003,.005),lamp,.001)
    box('Zocalo ventilado',(0,-.32,.065),(.62,.05,.09),steel,.01)
    for x in range(17):box('Rejilla',(x*.032-.256,-.349,.065),(.006,.007,.057),chrome,.001)
    for x in [-.29,.29]:
        for y in [-.23,.23]:cylinder('Pata niveladora',(x,y,0),(x,y,.05),.027,rubber)

def microwave():
    box('Carcasa',(0,0,.18),(.52,.37,.31),chrome,.022)
    box('Frente negro',(0,-.192,.18),(.49,.025,.275),grommet,.012)
    before=set(bpy.context.collection.objects)
    box('Marco puerta',(-.05,-.212,.18),(.36,.02,.25),steel,.012)
    box('Cristal puerta',(-.06,-.225,.18),(.29,.009,.185),glass,.009)
    for x in range(13):
        for z in range(7):cylinder('Malla ventana',(x*.020-.18,-.23,z*.022+.115),(x*.020-.18,-.232,z*.022+.115),.002,chrome,vertices=8)
    handle('Tirador',.10,-.25,.18,.16)
    pivot('Bisagra puerta',(-.23,-.21,.18),set(bpy.context.collection.objects)-before)
    box('Pantalla',(.192,-.211,.25),(.056,.009,.037),plastic,.004)
    for z in [.15,.20]:cylinder('Selector',(.19,-.21,z),(.19,-.228,z),.018,chrome)
    for x in [-.19,.19]:
        for y in [-.12,.12]:box('Pie goma',(x,y,.015),(.04,.04,.03),rubber,.008)
    for y in range(9):box('Ventilacion lateral',(.261,y*.022-.08,.23),(.002,.009,.08),steel,.001)

def coffee():
    box('Base',(0,0,.025),(.25,.27,.05),steel,.012)
    box('Columna trasera',(0,.085,.23),(.235,.10,.38),steel,.025)
    box('Cabezal',(0,-.015,.38),(.25,.25,.09),chrome,.02)
    cylinder('Deposito granos',(0,.06,.42),(0,.06,.51),.085,glass,r2=.07)
    cylinder('Tapa deposito',(0,.06,.51),(0,.06,.523),.074,steel)
    cylinder('Grupo cafe',(0,-.065,.29),(0,-.065,.344),.043,chrome)
    cylinder('Portafiltro',(0,-.075,.30),(0,-.20,.30),.015,plastic)
    for x in [-.023,.023]:cylinder('Salida cafe',(x,-.07,.255),(x,-.07,.29),.006,chrome)
    tube('Vaporizador',[(.09,-.01,.34),(.13,-.04,.28),(.13,-.09,.17)],.007,chrome)
    for x in [-.06,0,.06]:cylinder('Boton',(x,-.145,.38),(x,-.15,.38),.012,plastic)
    for x in range(9):box('Rejilla bandeja',(x*.022-.088,-.055,.055),(.01,.17,.009),chrome,.002)
    cylinder('Taza exterior',(0,-.065,.06),(0,-.065,.145),.036,cream,r2=.04)
    cylinder('Cafe',(0,-.065,.144),(0,-.065,.146),.032,material('Cafe tostado',(.055,.021,.009),.23))
    tube('Asa taza',[(.034,-.065,.13),(.065,-.065,.12),(.064,-.065,.085),(.032,-.065,.077)],.006,cream)

def bar():
    box('Tablero roble',(0,0,.985),(1.8,.78,.055),oak,.018)
    box('Cuerpo barra',(0,.08,.48),(1.48,.48,.91),steel,.014)
    for x in range(21):box('Liston roble',(x*.07-.70,-.17,.49),(.049,.035,.88),oak,.006)
    box('Zocalo retranqueado',(0,.08,.045),(1.32,.40,.09),steel,.01)
    for x in [-.60,.60]:cylinder('Soporte reposapies',(x,-.18,.17),(x,-.33,.17),.014,steel)
    cylinder('Barra reposapies',(-.70,-.33,.17),(.70,-.33,.17),.018,brass)

def stool():
    for x in [-1,1]:
        for y in [-1,1]:cylinder('Pata banco',(x*.23,y*.22,.015),(x*.17,y*.16,.72),.015,steel)
    for y in [-.20,.20]:cylinder('Reposapies',(-.21,y,.28),(.21,y,.28),.011,steel)
    for x in [-.21,.21]:cylinder('Travesano',(x,-.20,.28),(x,.20,.28),.011,steel)
    cushion('Asiento',(0,0,.75),(.245,.23,.045),terracotta)
    for x in [-.19,.19]:tube('Soporte respaldo',[(x,.13,.69),(x,.20,.79),(x,.21,.99)],.012,steel)
    cushion('Respaldo curvo',(0,.20,.94),(.245,.043,.16),terracotta)

def lathe(name,profile,mat):
    verts=[];faces=[];n=64
    for radius,z in profile:
        verts.extend((radius*math.cos(i*math.tau/n),radius*math.sin(i*math.tau/n),z) for i in range(n))
    for j in range(len(profile)-1):
        for i in range(n):a=j*n+i;b=j*n+(i+1)%n;faces.append((a,b,b+n,a+n))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj);finish(obj,name,mat)

def pendant():
    lathe('Campana torneada',[(.16,.02),(.16,.06),(.145,.13),(.10,.20),(.038,.235),(.027,.28),(.02,.28),(.025,.23),(.09,.19),(.135,.12),(.15,.055),(.15,.02),(.16,.02)],steel)
    cylinder('Difusor',(0,0,.022),(0,0,.027),.145,lamp)
    cylinder('Cable',(0,0,.28),(0,0,.83),.0035,rubber)
    cylinder('Roseta techo',(0,0,.83),(0,0,.86),.06,steel)

def spot():
    cylinder('Cuerpo spot',(0,-.045,.09),(0,.09,.18),.055,steel)
    cylinder('Lente',(0,-.048,.088),(0,-.051,.086),.045,lamp)
    for x in [-.065,.065]:box('Horquilla',(x,.045,.21),(.016,.035,.16),steel,.006)
    cylinder('Eje orientable',(-.078,.045,.16),(.078,.045,.16),.014,chrome)
    box('Adaptador carril',(0,.045,.30),(.10,.07,.045),steel,.008)
    box('Carril modular',(0,.045,.34),(.65,.05,.035),steel,.006)

def sofa():
    for x in [-.86,.86]:
        for y in [-.32,.32]:cylinder('Pata roble',(x,y,0),(x,y,.17),.036,oak,r2=.029)
    cushion('Base tapizada',(0,0,.26),(1.04,.44,.13),fabric)
    for x in [-.95,.95]:cushion('Brazo acolchado',(x,0,.52),(.12,.46,.29),fabric)
    cushion('Respaldo estructura',(0,.33,.60),(.91,.13,.32),fabric)
    for x in [-.43,.43]:
        cushion('Cojin asiento',(x,-.08,.43),(.42,.34,.10),fabric)
        cushion('Cojin respaldo',(x,.205,.70),(.42,.10,.24),fabric)
        tube('Ribete asiento',[(x-.36,-.38,.46),(x+.36,-.38,.46),(x+.405,-.08,.46),(x+.36,.20,.46)],.0025,thread)
    cushion('Cojin terracota',(-.68,.07,.65),(.18,.12,.19),terracotta)
    cushion('Cojin oliva',(.68,.07,.65),(.18,.12,.19),material('Tela oliva',(.24,.29,.16),.85))

def frame(width,height,table=False):
    z=height/2+(.035 if table else 0)
    box('Fondo retratera',(0,0,z),(width,.025,height),oak,.008)
    for x in [-width/2+.018,width/2-.018]:box('Marco vertical',(x,-.025,z),(.036,.045,height),oak,.004)
    for dz in [-height/2+.018,height/2-.018]:box('Marco horizontal',(0,-.025,z+dz),(width,.045,.036),oak,.004)
    box('Paspartu',(0,-.016,z),(width-.055,.009,height-.055),cream,.001)
    # The visible print is a separate node, allowing a future per-material image override.
    box('Imagen reemplazable',(0,-.022,z),(width-.10,.003,height-.10),material('Imagen reemplazable',(.63,.48,.34),.8),.001)
    if table:
        stand=box('Soporte posterior',(0,.09,z*.6),(width*.55,.025,height*.60),steel,.004);stand.rotation_euler.x=-.30
        box('Apoyo',(0,.11,.017),(width*.65,.17,.034),oak,.008)

def divider(door=False):
    width=1.0 if door else 1.4;h=2.25
    for x in [-width/2+.018,width/2-.018]:box('Montante',(x,0,h/2),(.036,.045,h),steel,.004)
    box('Dintel',(0,0,h-.018),(width,.045,.036),steel,.004)
    before=set(bpy.context.collection.objects)
    box('Cristal',(0,0,h/2),(width-.09,.012,h-.10),glass,.003)
    if door:
        for x in [-width/2+.05,width/2-.05]:box('Hoja perfil',(x,-.001,h/2),(.025,.035,h-.06),steel,.003)
        for z in [.035,h-.05]:box('Hoja travesano',(0,0,z),(width-.08,.035,.025),steel,.003)
        handle('Manija puerta',width/2-.16,-.055,1.02,.28)
        pivot('Bisagra puerta',(-width/2+.05,0,0),set(bpy.context.collection.objects)-before)
    else:box('Perfil inferior',(0,0,.018),(width,.045,.036),steel,.004)

def window():
    w=1.4;h=1.35
    for x in [-.68,.68]:box('Marco lateral',(x,0,h/2),(.04,.09,h),steel,.004)
    for z in [.025,h-.025]:box('Marco horizontal',(0,0,z),(w,.09,.05),steel,.004)
    box('Vidrio ventana',(0,.015,h/2),(w-.07,.01,h-.09),glass,.001)
    box('Cajon persiana',(0,-.04,h-.035),(w-.08,.10,.065),oak,.008)
    for i in range(11):
        slat=box('Lama persiana',(0,-.055,h-.10-i*.042),(w-.10,.045,.008),oak,.002);slat.rotation_euler.x=.32
    for x in [-.44,.44]:cylinder('Cordon persiana',(x,-.057,.81),(x,-.057,h-.06),.0025,thread)
    box('Alfeizar',(0,-.05,.015),(1.46,.20,.03),oak,.005)

def rug():
    box('Alfombra tejido',(0,0,.008),(2.4,1.7,.016),fabric,.007)
    for x in [-1.16,1.16]:box('Ribete longitudinal',(x,0,.017),(.025,1.66,.003),thread,.001)
    for y in [-.81,.81]:box('Ribete transversal',(0,y,.017),(2.34,.025,.003),thread,.001)

def logo_support():
    box('Placa roble',(0,0,.32),(1.6,.035,.64),oak,.008)
    box('Soporte imagen logo',(0,-.021,.32),(1.52,.007,.56),cream,.003)
    for x in [-.73,.73]:
        for z in [.07,.57]:cylinder('Separador laton',(x,-.026,z),(x,-.032,z),.009,brass)

asset('refri-grafito','Refrigerador acero - Nagaira Warm','Cocina',refrigerator)
asset('microondas','Microondas acero - Nagaira Warm','Cocina',microwave)
asset('cafetera','Cafetera espresso - Nagaira Warm','Cocina',coffee)
asset('barra-roble','Barra de cocina roble - Nagaira Warm','Mesas',bar)
asset('banco-terracota','Banco alto terracota - Nagaira Warm','Sillas',stool)
asset('lampara-colgante','Lampara colgante grafito - Nagaira Warm','Iluminacion',pendant)
asset('spot-carril','Spot sobre carril - Nagaira Warm','Iluminacion',spot)
asset('sofa-piedra','Sofa tapizado piedra - Nagaira Warm','Sofas',sofa)
asset('retratera','Retratera de escritorio - Nagaira Warm','Decoracion',lambda:frame(.23,.30,True))
asset('marco-pared','Marco de pared roble - Nagaira Warm','Decoracion',lambda:frame(.52,.70))
asset('division-vidrio','Division vidrio modular - Nagaira Warm','Divisiones',divider)
asset('puerta-vidrio','Puerta vidrio - Nagaira Warm','Divisiones',lambda:divider(True))
asset('ventana-persiana','Ventana con persiana roble - Nagaira Warm','Ventanas',window)
asset('alfombra-piedra','Alfombra piedra con ribete - Nagaira Warm','Alfombras',rug)
asset('soporte-logo','Soporte de logo roble - Nagaira Warm','Decoracion',logo_support)

# Seamless floor texture: six staggered rows with board gaps and original oak grain.
import numpy as np
n=1024;x,y=np.meshgrid(np.arange(n)/n,np.arange(n)/n)
row=np.floor(y*6).astype(int);xx=(x+(row%2)*.5)%1
grain=.027*np.sin(x*math.tau*3+np.sin(y*math.tau*150))+.018*np.sin(y*math.tau*211)
tone=np.array([.02,-.025,.035,-.01,.0,.025])[row]
gap=((y*6)%1<.012)|(xx<.003)
rgba=np.ones((n,n,4),dtype=np.float32)
for i,base in enumerate([.67,.47,.28]):rgba[:,:,i]=np.where(gap,base*.48,base+grain+tone)
im=bpy.data.images.new('Piso roble tablones',width=n,height=n);im.pixels.foreach_set(rgba.ravel())
im.filepath_raw=os.path.join(output,'piso-roble-tablones-v1.png');im.file_format='PNG';im.save()
register('piso-roble-tablones-v1.png','Piso roble en tablones - Nagaira Warm','Pisos y revestimientos','TEXTURA')
register('tejido-piedra.png','Textura tejido piedra - Nagaira Warm','Pisos y revestimientos','TEXTURA')
if Path(output,'logo-nagaira-v1.png').exists():
    register('logo-nagaira-v1.png','Logo Nagaira Code - imagen reemplazable','Decoracion','FOTO')
Path(output,'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),indent=2),encoding='utf-8')

# Contact sheet uses only actual exported model geometry, with a separate studio.
for i,c in enumerate(collections):
    offset=Vector(((i%5)*3.0,(i//5)*3.1,0))
    for obj in c.objects:
        if obj.parent is None:obj.location+=offset
stage=begin_collection('Estudio de revision')
box('Suelo estudio',(6,3,-.07),(200,200,.12),material('Fondo',(.63,.61,.56),.9),0)
scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.78,.83,.91,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.45
for loc,power,size in [((1,-4,10),2200,8),((12,2,9),1700,7),((4,10,7),2000,6)]:
    bpy.ops.object.light_add(type='AREA',location=loc);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=size
    o.rotation_euler=(Vector((6,3,0))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(16,-18,18));cam=bpy.context.object;cam.data.type='ORTHO';cam.data.ortho_scale=18
cam.rotation_euler=(Vector((6,3,.5))-cam.location).to_track_quat('-Z','Y').to_euler();scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.threads_mode='FIXED';scene.render.threads=4
scene.render.resolution_x=1800;scene.render.resolution_y=1250;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(output,'coleccion-warm-v1.blend'))
scene.render.filepath=os.path.join(output,'coleccion-warm-v1.png');bpy.ops.render.render(write_still=True)
