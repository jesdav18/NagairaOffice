"""Original monitor assets for Nagaira; illustrative design, not a manufacturer CAD model."""
import sys
from pathlib import Path
sys.path.insert(0, str(Path(__file__).resolve().parent))
from warm_asset_lib import *
import json
import hashlib
import uuid

silver=material('Aluminio satinado',(.34,.37,.39),.30,.72)
housing=material('Carcasa negra mate',(.009,.011,.014),.53)
stand=material('Soporte negro satinado',(.014,.017,.020),.38,.15)
screen=material('Pantalla antirreflejos',(.012,.021,.032),.30)
white=material('Marca plata',(.66,.70,.73),.42,.25)
blue=material('Editor azul',(.19,.44,.58),.7)
green=material('Editor verde',(.29,.48,.37),.7)
muted=material('Editor gris',(.22,.27,.32),.7)
screen.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(.016,.028,.045,1)
screen.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=.3

def text_mesh(label,location,size,mat,back=False):
    curve=bpy.data.curves.new(label,'FONT');curve.body=label;curve.align_x='CENTER';curve.align_y='CENTER'
    curve.size=size;curve.extrude=.00015;curve.bevel_depth=.00005
    obj=bpy.data.objects.new(label,curve);bpy.context.collection.objects.link(obj)
    obj.location=location;obj.rotation_euler=(math.pi/2,0,math.pi if back else 0);obj.data.materials.append(mat)
    bpy.context.view_layer.objects.active=obj;obj.select_set(True)
    bpy.ops.object.convert(target='MESH');obj.select_set(False)

def monitor(portrait=False,light=False):
    c=begin_collection('Monitor Dell negro '+('vertical' if portrait else 'horizontal')+(' · documentos' if light else ' · código'))
    w,h=(.335,.58) if portrait else (.615,.365)
    center=h/2+.17
    box('Base negra rectangular',(0,.015,.014),(.245,.205,.028),stand,.006)
    box('Base inferior antideslizante',(0,.015,.004),(.222,.18,.008),rubber,.005)
    box('Columna soporte',(0,.058,.18),(.082,.045,.32),stand,.006)
    box('Guia altura posterior',(0,.080,.23),(.025,.01,.21),steel,.004)
    # Cable loop is physically open, rather than a painted hole.
    tube('Guiacables', [(-.03,.08,.13),(-.05,.11,.13),(0,.13,.13),(.05,.11,.13),(.03,.08,.13)],.006,plastic)
    cylinder('Bisagra inclinacion',(-.06,.035,center),(.06,.035,center),.023,steel)
    box('Anclaje posterior',(0,.027,center),(.12,.03,.10),plastic,.009)
    box('Carcasa posterior',(0,0,center),(w,.045,h),housing,.012)
    box('Marco frontal',(0,-.026,center),(w-.006,.012,h-.006),housing,.005)
    box('Pantalla',(0,-.033,center+.005),(w-.025,.003,h-.035),screen,.003)
    # Screen UI is geometry within the asset, with original content and no external images.
    left=-w/2+.021;top=center+h/2-.023;right=w/2-.022
    box('Barra editor',(0,-.035,top-.006),(w-.044,.001,.014),muted,.001)
    box('Explorador',(left+.032,-.035,center),(.064,.001,h-.075),grommet,.001)
    for i in range(10):
        box('Archivo proyecto',(left+.030,-.036,top-.04-i*.016),(.038+(i%3)*.004,.001,.0025),muted,.0005)
    line_left=left+.079
    for i in range(20 if portrait else 12):
        indent=(i%4)*.009;length=(right-line_left-indent)*(.35+(i%5)*.11)
        box('Linea de codigo',(line_left+indent+length/2,-.036,top-.035-i*.017),(length,.001,.0024),[blue,white,muted,green][i%4],.0005)
    text_mesh('DELL',(0,-.034,center-h/2+.009),.009,white)
    # Raised circular rear badge, visible above the stand like the reference.
    badge_z=center+h*.25
    bpy.ops.mesh.primitive_torus_add(major_radius=.029,minor_radius=.0012,major_segments=64,minor_segments=8,location=(0,.024,badge_z),rotation=(math.pi/2,0,0))
    bpy.context.object.name='Emblema circular Dell';bpy.context.object.data.materials.append(white)
    text_mesh('DELL',(0,.0255,badge_z),.017,white,True)
    if light:
        document=material('Pantalla documento',(.68,.73,.77),.7)
        document.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(.30,.34,.38,1)
        document.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=.35
        box('Ventana documentos',(0,-.038,center+.005),(w-.03,.001,h-.04),document,.001)
        for row in range(17):
            length=(w-.13)*(.55+(row%4)*.12)
            box('Texto documento',(-w/2+.055+length/2,-.039,top-.025-row*.015),(length,.001,.002),muted,.0002)
    for i in range(19):
        box('Ranura ventilacion',((i-9)*.011,.023,center+h/2-.035),(.006,.003,.015),grommet,.001)
    for x in [-.043,.043]:
        for z in [-.035,.035]:cylinder('Tornillo VESA',(x,.024,center+z),(x,.027,center+z),.003,silver,vertices=12)
    for x in [-.065,-.025,.025]:
        box('Puerto trasero',(x,.024,center-.09),(.025,.004,.010),grommet,.001)
        box('Interior puerto',(x,.027,center-.09),(.018,.001,.004),silver,.0005)
    cylinder('Boton encendido',(w/2-.022,-.031,center-h/2+.009),(w/2-.022,-.035,center-h/2+.009),.0035,white)
    filename='monitor-dell-'+('vertical' if portrait else 'horizontal')+('-documentos' if light else '')+'-v2.glb'
    export(c,filename)
    return c,filename

items=[monitor(),monitor(True),monitor(light=True)]
entries=[]
for c,file in items:
    entries.append(dict(id=file,uri=file,name=c.name+' - Nagaira Warm',category='Monitores',type='OBJETO',scope='GLOBAL',pivot=[0,0,0],
        sha256=hashlib.sha256(Path(output,file).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:warm:'+file)),
        license='Geometria original para Nagaira Office. Dell es marca de su titular; modelo ilustrativo no oficial.',
        author='Produccion original para Nagaira Office mediante Blender',source='tools/asset-production/warm_office_monitors.py'))
Path(output,'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),indent=2),encoding='utf8')
for index,(collection,_) in enumerate(items):
    for obj in collection.objects:obj.location.x+=index*.83
stage=begin_collection('Estudio de revision')
box('Suelo',(0,0,-.035),(200,200,.06),material('Fondo',(.61,.59,.55),.9),0)
scene.world.use_nodes=True;scene.world.node_tree.nodes['Background'].inputs[1].default_value=.4
for loc,power in [((-2,-3,4),400),((3,-1,3),300),((1,2,3),450)]:
    bpy.ops.object.light_add(type='AREA',location=loc);obj=bpy.context.object;obj.data.energy=power;obj.data.size=3
    obj.rotation_euler=(Vector((.4,0,.3))-obj.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(1.8,-3,1.4));camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=1.9
camera.rotation_euler=(Vector((.4,0,.34))-camera.location).to_track_quat('-Z','Y').to_euler();scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=True
scene.render.threads_mode='FIXED';scene.render.threads=4
scene.render.resolution_x=1400;scene.render.resolution_y=1000;scene.render.resolution_percentage=100
scene.view_settings.view_transform='AgX';scene.render.image_settings.file_format='PNG'
bpy.ops.wm.save_as_mainfile(filepath=os.path.join(output,'monitores-v2.blend'))
if '--render' in args:
    scene.render.filepath=os.path.join(output,'monitores-v2.png');bpy.ops.render.render(write_still=True)
