"""3D design review only. Does not publish assets or change saved offices.
Blender source preserves separately named furniture and editable lettering.
"""
import sys,json
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from warm_asset_lib import *
from mathutils import Matrix
ROOT=Path(__file__).resolve().parents[2]
ASSETS=ROOT/'assets/drafts/nagaira-warm'
placements=[]
plaster=material('Marfil mate',(.70,.65,.55),.85)
dark=material('Marco antracita',(.025,.028,.033),.34,.35)
linen=material('Lino claro sofa',(.64,.60,.52),.94)
red=material('Terracota marca',(.66,.06,.025),.45)
olive=material('Cojin verde salvia',(.23,.30,.17),.90)
terra=material('Cojin teja',(.47,.19,.12),.90)
paper=material('Papel blanco calido',(.8,.77,.69),.9)
black=material('Tinta',(.016,.025,.035),.6)
wood=material('Roble encimera',(.44,.24,.095),.48)
glass=material('Vidrio limpio',(.55,.65,.68),.08)
bs=glass.node_tree.nodes['Principled BSDF'];bs.inputs['Transmission Weight'].default_value=1;bs.inputs['IOR'].default_value=1.45

def point(x,y,z):return (x,-z,y)
def block(name,x,y,z,w,h,d,mat,bevel=.012):return box(name,point(x,y,z),(w,d,h),mat,bevel)
def prop(package,file,name,x,z,y=0,angle=0,scale=1):
    collection=begin_collection(name)
    before=set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=str(ASSETS/package/file))
    added=set(bpy.data.objects)-before
    transform=Matrix.Translation(Vector(point(x,y,z))) @ Matrix.Rotation(math.radians(angle),4,'Z') @ Matrix.Scale(scale,4)
    for obj in added:
        if obj.parent not in added:obj.matrix_world=transform @ obj.matrix_world
    placements.append(dict(name=name,package=package,resource=file,position=[x,y,z],rotation=angle,scale=scale))
    return collection
def area(name,x,y,z,power,size,target,color=(1,.78,.53)):
    bpy.ops.object.light_add(type='AREA',location=point(x,y,z));o=bpy.context.object;o.name=name;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.data.color=color
    o.rotation_euler=(Vector(point(*target))-o.location).to_track_quat('-Z','Y').to_euler()
def text(name,body,x,y,z,size,mat,rotation=(math.pi/2,0,0)):
    curve=bpy.data.curves.new(name,'FONT');curve.body=body;curve.size=size;curve.extrude=.002;curve.bevel_depth=.0006;curve.align_x='CENTER'
    font=Path('C:/Windows/Fonts/segoeuib.ttf')
    if font.exists():curve.font=bpy.data.fonts.load(str(font),check_existing=True)
    obj=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(obj);obj.location=point(x,y,z);obj.rotation_euler=rotation;obj.data.materials.append(mat);return obj

begin_collection('Arquitectura')
W=10.8;D=9.6
block('Base del diorama',0,-.15,0,W,.30,D,dark,.025)
# Narrow boards, staggered seams; wood grain is retained in the real geometry.
for row in range(40):
    z=-4.68+row*.24
    cuts=([-5.4,-3.5,-1.1,1.3,3.7,5.4] if row%2 else [-5.4,-4.6,-2.2,.2,2.6,5.0,5.4])
    for a,b in zip(cuts,cuts[1:]):block('Tablon roble',(a+b)/2,.009,z,b-a-.008,.018,.233,oak,.002)
# Logo wall on the LEFT of the reference, and a low front return above the lounge.
block('Pared de marca',-5.4,1.45,-1.65,.16,2.9,6.3,plaster)
block('Antepecho descanso',-5.4,.55,3.1,.16,1.1,3.4,plaster)
block('Zocalo izquierdo',-5.30,.065,0,.035,.13,D,oak,.003)
# Back wall with two real openings, not windows pasted over an opaque plane.
block('Antepecho posterior',0,.43,-4.8,W,.86,.16,plaster)
block('Dintel posterior',0,2.82,-4.8,W,.16,.16,plaster)
windows=[(-2.5,1.95),(2.8,1.95)];cursor=-5.4
for x,w in windows:
    left=x-w/2;right=x+w/2
    block('Machon posterior',(cursor+left)/2,1.8,-4.8,left-cursor,1.88,.16,plaster)
    prop('collection-v1','ventana-persiana-v1.glb','Ventana con persiana',x,-4.78,y=.86,scale=w/1.4)
    cursor=right
block('Machon extremo',(cursor+5.4)/2,1.8,-4.8,5.4-cursor,1.88,.16,plaster)
begin_collection('Arquitectura complementaria')
block('Zocalo posterior',0,.065,-4.70,W,.13,.035,oak,.003)
# A small glass return frames the lounge without closing the camera-facing side.
for z in [1.6,4.65]:
    block('Marco lateral salon',-5.35,1.75,z,.045,1.3,.045,dark,.004)
block('Dintel lateral salon',-5.35,2.40,3.12,.045,.045,3.1,dark,.004)
block('Cristal lateral salon',-5.35,1.75,3.12,.012,1.25,3.0,glass,.001)

# The director's glass room is in the back right corner, with a clear doorway.
for x in [2.65,4.4]:prop('collection-v1','division-vidrio-v1.glb','Frente de vidrio despacho',x,-1.25,scale=1.18)
for z in [-3.95,-2.3]:prop('collection-v1','division-vidrio-v1.glb','Lateral vidrio despacho',.15,z,angle=90,scale=1.18)
prop('collection-v1','puerta-vidrio-v1.glb','Puerta abierta despacho',.72,-1.88,angle=90,scale=1.15)

def desktop(x,z,label,y=0):
    prop('v1','escritorio-roble-v1.glb','Escritorio '+label,x,z,y=y,scale=1.15)
    prop('v1','silla-ergonomica-v1.glb','Silla '+label,x,z+.82,y=y,angle=180,scale=1.2)
    prop('monitors-v1','monitor-dell-horizontal-v1.glb','Monitor '+label,x-.12,z-.15,y=y+.87,scale=1.15)
    prop('collection-v1','retratera-v1.glb','Retratera '+label,x+.65,z-.10,y=y+.87,scale=.8)
    begin_collection('Accesorios escritorio '+label)
    block('Teclado',x-.12,y+.883,z+.20,.45,.022,.16,black,.008)
    for row in range(4):
        for col in range(13):block('Tecla',x-.315+col*.031,y+.898,z+.15+row*.032,.025,.005,.023,dark,.002)
    block('Alfombrilla raton',x+.36,y+.872,z+.21,.22,.004,.22,dark,.006)
    block('Raton',x+.36,y+.898,z+.21,.06,.035,.10,black,.022)
    for n in range(2):block('Cuaderno',x+.69,y+.885+n*.025,z+.24,.21,.025,.27,paper,.004)
    cylinder('Taza',point(x-.73,y+.87,z+.18),point(x-.73,y+.98,z+.18),.041,terra)
    tube('Asa taza',[point(x-.695,y+.95,z+.18),point(x-.665,y+.95,z+.18),point(x-.665,y+.90,z+.18),point(x-.695,y+.90,z+.18)],.006,terra)
    block('Separador bajo escritorio',x,y+1.04,z-.47,1.82,.34,.022,linen,.007)

for x,z,label in [(-3.45,-1.25,'Analista'),(-1.1,-1.25,'Desarrollador'),(-3.45,.95,'QA'),(-1.1,.95,'Equipo')]:
    prop('collection-v1','alfombra-piedra-v1.glb','Alfombra puesto '+label,x,z+.25,scale=.95)
    desktop(x,z,label,y=.025)
prop('collection-v1','alfombra-piedra-v1.glb','Alfombra director',2.75,-2.7,scale=1.35)
desktop(2.7,-3.05,'Director',y=.03)
prop('template-furniture-v1','estanteria-roble-v1.glb','Biblioteca del director',4.7,-4.45,angle=0)
prop('template-furniture-v1','pizarra-equipo-v1.glb','Pizarra de equipo',.10,-3.55,y=1.1,angle=90)

# Low sideboard under the left-wall brand, like the reference.
begin_collection('Credenza y marca editable')
block('Credenza roble',-4.98,.47,-1.85,.62,.86,3.0,oak,.015)
for z in [-2.95,-2.2,-1.45,-.7]:
    block('Frente credenza',-4.65,.48,z,.025,.72,.72,wood,.006)
    cylinder('Tirador credenza',point(-4.625,.69,z-.14),point(-4.625,.69,z+.14),.009,chrome)
# Front normal +X: lettering follows the logo wall rather than the back wall.
rot=(math.pi/2,0,math.pi/2)
text('Marca nombre editable','Nagaira',-5.29,2.17,-2.1,.65,black,rot)
text('Marca Code editable','Code',-5.29,1.69,-2.1,.62,red,rot)
text('Marca simbolo editable','</>',-5.28,1.8,.05,.65,red,rot)
text('Marca descriptor editable','Ideas   ·   Código   ·   Soluciones',-5.29,1.40,-1.6,.10,black,rot)
block('Marco cuadro inspiracion',-5.29,1.90,.85,.035,.96,.64,wood,.006)
block('Papel cuadro inspiracion',-5.266,1.90,.85,.035,.88,.56,paper,.006)
text('Texto cuadro editable','Desarrollamos\nhoy\nlas ideas\ndel mañana',-5.24,2.05,.85,.077,black,rot)
block('Impresora',-4.99,1.04,-.9,.38,.24,.44,dark,.022)
block('Salida papel',-4.78,1.03,-.9,.02,.05,.27,black,.004)
prop('collection-v1','retratera-v1.glb','Foto credenza',-4.97,-2.8,y=.91,angle=90)

# Lounge: squared upholstered sofa, distinct cushions and seams (no egg-shaped shell).
sofa=begin_collection('Sofa lino referencia')
for x in [-.98,.98]:
    for z in [-.36,.36]:cylinder('Pata sofa',point(x,.03,z),point(x,.18,z),.035,oak)
block('Bastidor tapizado',0,.29,0,2.30,.25,.98,linen,.065)
for x in [-1.08,1.08]:block('Brazo recto',x,.56,0,.22,.63,1.02,linen,.07)
block('Respaldo sofa',0,.65,-.40,1.98,.73,.20,linen,.065)
for x in [-.64,0,.64]:
    block('Cojin asiento',x,.47,.03,.62,.18,.73,linen,.065)
    o=block('Cojin respaldo',x,.75,-.25,.62,.48,.16,linen,.06);o.rotation_euler.x=-.12
for x,mat in [(-.77,terra),(.77,olive)]:
    o=block('Cojin decorativo',x,.69,-.04,.36,.36,.16,mat,.07);o.rotation_euler.y=.17 if x>0 else -.17
export(sofa,'sofa-lino-revision-v1.glb')
transform=Matrix.Translation(Vector(point(-4.45,.03,3.15))) @ Matrix.Rotation(math.pi/2,4,'Z')
for obj in sofa.objects:obj.matrix_world=transform @ obj.matrix_world
prop('collection-v1','alfombra-piedra-v1.glb','Alfombra salon',-3.7,3.15,scale=1.3)
prop('template-furniture-v1','mesa-cafe-v1.glb','Mesa de centro',-3.25,3.12,y=.03,scale=1.10)
prop('template-furniture-v1','puf-tejido-v1.glb','Puf salon',-2.6,4.0,y=.03)

# Kitchen runs along the right front wall: fridge, counter, microwave shelf, bar.
begin_collection('Cocina referencia')
block('Pared cocina',3.1,1.35,1.05,4.6,2.7,.14,plaster)
prop('collection-v1','refri-grafito-v1.glb','Refrigerador',1.30,1.48)
prop('template-furniture-v1','cocina-fregadero-v1.glb','Gabinetes y fregadero',3.53,1.5)
prop('collection-v1','cafetera-v1.glb','Cafetera',2.7,1.48,y=.92)
begin_collection('Gabinetes superiores')
for x in [2.75,3.65,4.55]:
    block('Gabinete superior',x,2.08,1.28,.86,.68,.40,oak,.012)
    block('Puerta gabinete',x,2.08,1.50,.83,.64,.025,dark,.006)
    cylinder('Tirador gabinete',point(x+.25,1.91,1.526),point(x+.25,2.15,1.526),.009,chrome)
block('Nicho microondas',1.92,1.69,1.31,.76,.04,.48,oak,.01)
prop('collection-v1','microondas-v1.glb','Microondas',1.92,1.32,y=1.71,scale=1)
for x in [2.3,4.1]:prop('collection-v1','barra-roble-v1.glb','Barra cocina',x,3.45)
for x in [1.65,2.75,3.85,4.9]:prop('collection-v1','banco-terracota-v1.glb','Banco barra',x,4.2,angle=180,scale=1.05)
for x in [2.25,4.15]:prop('collection-v1','lampara-colgante-v1.glb','Colgante barra',x,3.25,y=2.0,scale=1.10)
begin_collection('Frutero y accesorios cocina')
cylinder('Frutero',point(4.3,1.02,3.45),point(4.3,1.055,3.45),.22,black)
for n in range(7):
    a=n*2.4;r=.11 if n<6 else 0
    bpy.ops.mesh.primitive_uv_sphere_add(segments=20,ring_count=12,radius=.065,location=point(4.3+math.cos(a)*r,1.11+(n%2)*.035,3.45+math.sin(a)*r))
    finish(bpy.context.object,'Fruta',material('Fruta '+str(n),(.65,.08,.025) if n%2 else (.85,.48,.025),.43))
for x,z in [(-4.8,1.65),(4.8,-3.6)]:
    before=set(bpy.data.objects);bpy.ops.import_scene.gltf(filepath=str(ROOT/'src/Nagaira.Office.Api/wwwroot/scene/assets/potted_plant_02.v1.glb'))
    added=set(bpy.data.objects)-before
    for o in added:
        if o.parent not in added:o.matrix_world=Matrix.Translation(Vector(point(x,0,z))) @ Matrix.Scale(1.35,4) @ o.matrix_world

# Lighting is physically rendered for this review; it is NOT a runtime substitute.
begin_collection('Iluminacion de revision')
for z in [-3.5,-2.1,-.7]:
    prop('collection-v1','spot-carril-v1.glb','Spot pared marca',-5.12,z,y=2.47,angle=90)
    area('Luz puntual sobre marca',-4.99,2.70,z,65,.15,(-5.34,1.7,z),(1,.67,.34))
for x in [2.25,4.15]:area('Luz colgante',x,2.02,3.25,45,.24,(x,.9,3.25),(1,.64,.30))
for x in [2.8,3.7,4.5]:area('LED bajo gabinete',x,1.70,1.40,22,.25,(x,.9,1.48),(1,.63,.28))
area('Luz ventana director',2.8,2,-4.65,300,2.1,(1.9,0,-1.7),(1,.84,.64))
area('Luz ventana equipo',-2.5,2,-4.65,260,2.1,(-2,0,.5),(1,.84,.64))
area('Relleno estudio',1,10,4,1500,8,(0,0,0),(1,.90,.78))
area('Relleno frontal',-3,6,7,450,6,(0,1,0),(1,.92,.85))
scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.35,.40,.49,1);scene.world.node_tree.nodes['Background'].inputs[1].default_value=.22
begin_collection('Escenario de revision')
block('Fondo estudio',0,-.40,0,200,.10,200,material('Fondo azul grafito',(.027,.034,.052),.9),0)
bpy.ops.object.camera_add(location=point(15,15,19));cam=bpy.context.object;cam.name='Camara isometrica';cam.data.type='ORTHO';cam.data.ortho_scale=16.3
cam.rotation_euler=(Vector(point(0,.7,0))-cam.location).to_track_quat('-Z','Y').to_euler();scene.camera=cam
scene.render.engine='CYCLES';scene.cycles.samples=48;scene.cycles.use_denoising=True;scene.render.threads_mode='FIXED';scene.render.threads=6
scene.render.resolution_x=1600;scene.render.resolution_y=1300;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.view_settings.look='AgX - Medium High Contrast';scene.view_settings.exposure=.4
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(Path(output,'revision-oficina.png'))
Path(output,'colocaciones-revision.json').write_text(json.dumps(placements,ensure_ascii=False,indent=2),encoding='utf-8')
bpy.ops.wm.save_as_mainfile(filepath=str(Path(output,'revision-oficina.blend')))
bpy.ops.render.render(write_still=True)
