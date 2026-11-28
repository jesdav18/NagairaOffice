import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from warm_asset_lib import *

desk=begin_collection('Escritorio roble sin archiveros')
box('Tablero roble macizo 160 x 75', (0,0,.735),(1.6,.75,.04),oak,.015)
for x in [-.68,.68]:
    for y in [-.28,.28]:
        box('Pata acero perfil rectangular',(x,y,.352),(.045,.045,.692),steel,.006)
        box('Nivelador antideslizante',(x,y,.009),(.043,.043,.018),rubber,.005)
    box('Travesano lateral',(x,0,.69),(.04,.60,.045),steel,.006)
box('Travesano trasero',(0,.28,.69),(1.4,.035,.05),steel,.004)
box('Bandeja de cables',(0,.225,.645),(.65,.11,.018),steel,.005)
for x in [-.29,.29]:box('Soporte bandeja',(x,.225,.68),(.018,.10,.075),steel,.004)
for x in [-.6,.6]:
    cylinder('Aro de pasacables',(x,.275,.754),(x,.275,.758),.027,grommet)
    box('Ranura de pasacables',(x,.275,.759),(.033,.009,.002),plastic,.002)
for x in [-.68,.68]:
    for y in [-.28,.28]:cylinder('Tornillo de union',(x,y,.708),(x,y,.712),.006,chrome,vertices=12)

chair=begin_collection('Silla ergonomica tapizada')
for k in range(5):
    angle=math.tau*k/5+.2
    dx,dy=math.cos(angle),math.sin(angle)
    tube('Radio base cinco apoyos',[(0,0,.21),(dx*.15,dy*.15,.16),(dx*.31,dy*.31,.105)],.023,steel)
    cx,cy=dx*.31,dy*.31
    cylinder('Horquilla rueda',(cx,cy,.065),(cx,cy,.116),.019,plastic)
    tx,ty=-dy,dx
    for side in [-1,1]:
        p=(cx+tx*side*.018,cy+ty*side*.018,.038)
        cylinder('Rueda doble', (p[0]-tx*.01,p[1]-ty*.01,p[2]),(p[0]+tx*.01,p[1]+ty*.01,p[2]),.038,rubber)
cylinder('Piston cromado',(0,0,.15),(0,0,.39),.023,chrome)
cylinder('Cubierta telescopica',(0,0,.16),(0,0,.28),.034,plastic)
box('Mecanismo inclinacion',(0,-.025,.39),(.22,.25,.055),steel,.015)
cylinder('Palanca altura',(.1,-.02,.39),(.25,-.02,.39),.008,chrome)
box('Mando altura',(.25,-.02,.39),(.06,.035,.023),plastic,.008)
cushion('Carcasa bajo asiento',(0,-.025,.428),(.265,.255,.029),plastic)
cushion('Asiento espuma borde cascada',(0,-.04,.474),(.263,.257,.057),fabric)
tube('Costura asiento',[(-.228,-.242,.49),(0,-.285,.49),(.228,-.242,.49),(.252,-.04,.49),(.225,.178,.49),(0,.207,.49),(-.225,.178,.49),(-.252,-.04,.49),(-.228,-.242,.49)],.0018,thread)
for side in [-1,1]:
    x=side*.285
    tube('Brazo ajustable',[(side*.18,.055,.405),(x,.055,.46),(x,.055,.65)],.018,plastic)
    cylinder('Guia reposabrazos',(x,.055,.60),(x,.055,.69),.012,chrome)
    cushion('Apoyabrazos blando',(x,-.03,.695),(.045,.14,.025),plastic)
    box('Boton ajuste brazo',(x+side*.018,.065,.60),(.016,.024,.025),steel,.004)
tube('Columna de respaldo',[(0,.11,.40),(0,.245,.47),(0,.275,.66),(0,.305,.95)],.029,plastic)
cushion('Carcasa ergonomica',(0,.267,.82),(.235,.045,.30),plastic)
cushion('Apoyo lumbar',(0,.215,.63),(.223,.063,.10),fabric)
cushion('Respaldo tapizado',(0,.24,.87),(.225,.05,.22),fabric)
for side in [-1,1]:
    tube('Costura vertical respaldo',[(side*.18,.19,.70),(side*.20,.194,.82),(side*.18,.20,1.035)],.0016,thread)
    cylinder('Soporte reposacabezas',(side*.065,.275,1.04),(side*.065,.285,1.15),.009,chrome)
cushion('Reposacabezas ajustable',(0,.265,1.155),(.16,.055,.075),fabric)
tube('Costura reposacabezas',[(-.128,.216,1.12),(0,.21,1.105),(.128,.216,1.12)],.0015,thread)
cylinder('Mando lumbar',(0,.30,.63),(0,.334,.63),.025,plastic)

export(desk,'escritorio-roble-v1.glb')
export(chair,'silla-ergonomica-v1.glb')
for obj in chair.objects:obj.location += Vector((1.35,-.22,0))
stage=begin_collection('Estudio de revision')
floor=material('Fondo estudio',(.64,.62,.58),.9)
box('Suelo de estudio',(0,0,-.055),(200,200,.1),floor,.0)
scene.world.color=(.2,.2,.2)
scene.world.use_nodes=True
scene.world.node_tree.nodes['Background'].inputs[0].default_value=(.68,.75,.85,1)
scene.world.node_tree.nodes['Background'].inputs[1].default_value=.35
def area(name,loc,power,size,color):
    bpy.ops.object.light_add(type='AREA',location=loc)
    obj=bpy.context.object;obj.name=name;obj.data.energy=power;obj.data.shape='DISK';obj.data.size=size;obj.data.color=color
    obj.rotation_euler=(Vector((.4,0,.5))-obj.location).to_track_quat('-Z','Y').to_euler()
area('Ventanal principal',(-3,-4,5),550,4,(1,.88,.73))
area('Relleno suave',(4,-1,3),350,3,(.78,.86,1))
area('Recorte trasero',(1,3,4),500,2.5,(1,.94,.83))
bpy.ops.object.camera_add(location=(3.8,-5.5,3.3))
camera=bpy.context.object;camera.name='Camara de revision';camera.data.type='ORTHO';camera.data.ortho_scale=3.65
camera.rotation_euler=(Vector((.5,0,.55))-camera.location).to_track_quat('-Z','Y').to_euler();scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=40;scene.cycles.use_denoising=True
scene.render.threads_mode='FIXED';scene.render.threads=4
scene.render.resolution_x=1500;scene.render.resolution_y=1100;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX'
scene.render.image_settings.file_format='PNG'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(output,'muestra-roble-v1.blend'))
scene.render.filepath=os.path.join(output,'muestra-roble-v1.png');bpy.ops.render.render(write_still=True)
camera.location=(3.3,-2.2,1.9);camera.data.ortho_scale=1.65
camera.rotation_euler=(Vector((1.35,-.22,.66))-camera.location).to_track_quat('-Z','Y').to_euler()
scene.render.filepath=os.path.join(output,'silla-detalle-v1.png');bpy.ops.render.render(write_still=True)
with open(os.path.join(output,'LEEME.txt'),'w',encoding='utf-8') as f:
    f.write('Muestra original Nagaira Warm v1\nDos recursos independientes para revision visual; no publicados en el catalogo.\nUnidades: metros. Exportacion GLB: eje Y vertical. Frente del asiento: +Z.\nOrigen: centro horizontal al nivel del suelo. Materiales y texturas incluidos.\nEscritorio sin archiveros, 1.60 x 0.75 m, altura 0.755 m.\nSilla de cinco apoyos, ruedas dobles, piston, brazos y apoyo lumbar, altura aprox. 1.23 m.\nLa silla no tiene clips de animacion ni interacciones configuradas en esta muestra.\nModelos y texturas producidos mediante tools/asset-production/warm_office_sample.py.\nLas luces y el suelo del render son de presentacion, no forman parte de los GLB.\n')
