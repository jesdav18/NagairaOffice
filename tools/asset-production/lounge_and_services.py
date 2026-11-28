"""Independent lounge furnishings and symbolic bathroom doors for the catalog."""
import sys,json,hashlib,uuid,random
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from warm_asset_lib import *
entries=[]
ivory=material('Porcelana blanca',(.78,.77,.71),.4)
black=material('Negro consola',(.012,.017,.023),.28)
brass=material('Laton cepillado',(.38,.25,.10),.3,.65)
soil=material('Sustrato',(.035,.022,.012),1)
blue=material('Luz azul consola',(.025,.2,.8),.25)
blue.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(.02,.12,1,1)
blue.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=2

def text(body,location,size,mat):
    curve=bpy.data.curves.new(body,'FONT');curve.body=body;curve.size=size;curve.align_x='CENTER'
    obj=bpy.data.objects.new(body,curve);bpy.context.collection.objects.link(obj)
    obj.location=location;obj.rotation_euler=(math.pi/2,0,0);obj.data.materials.append(mat)
    return obj
def lathe(name,profile,mat,n=48):
    verts=[(r*math.cos(i*math.tau/n),r*math.sin(i*math.tau/n),z) for r,z in profile for i in range(n)]
    faces=[]
    for j in range(len(profile)-1):
        for i in range(n):
            a=j*n+i;b=j*n+(i+1)%n;faces.append((a,b,b+n,a+n))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(verts,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj);finish(obj,name,mat);return obj
def asset(slug,name,category,build):
    c=begin_collection(name);build()
    for o in list(c.objects):
        if o.type in ('FONT','CURVE'):
            bpy.ops.object.select_all(action='DESELECT');o.select_set(True);bpy.context.view_layer.objects.active=o;bpy.ops.object.convert(target='MESH')
    filename=slug+'-v1.glb';export(c,filename)
    deps=bpy.context.evaluated_depsgraph_get()
    points=[o.matrix_world @ Vector(p) for o in c.objects if o.type=='MESH' for p in o.evaluated_get(deps).bound_box]
    points=[(p.x,p.z,-p.y) for p in points]
    bounds=dict(min=[min(p[j] for p in points) for j in range(3)],max=[max(p[j] for p in points) for j in range(3)])
    entries.append(dict(id=filename,uri=filename,name=name,category=category,type='OBJETO',scope='GLOBAL',pivot=[0,0,0],bounds=bounds,sha256=hashlib.sha256(Path(output,filename).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:lounge-services:'+filename)),license='Modelo original ilustrativo creado para Nagaira Office.',author='Nagaira Office',source='tools/asset-production/lounge_and_services.py'))

def plant():
    lathe('Maceta ceramica',[(0,0),(.14,0),(.175,.04),(.195,.31),(.195,.34),(.178,.34),(.16,.06),(0,.06)],ivory)
    cylinder('Tierra',(0,0,.29),(0,0,.305),.172,soil)
    greens=[material('Hoja verde '+str(i),(.035+i*.012,.10+i*.025,.035+i*.012),.72) for i in range(5)]
    edge=material('Borde dorado sansevieria',(.38,.41,.065),.72)
    rng=random.Random(27)
    for leaf in range(15):
        angle=leaf*2.4;h=rng.uniform(.55,1.0);radius=.10 if leaf<10 else .035
        width=rng.uniform(.035,.055);lean=rng.uniform(.06,.17)
        verts=[]
        for j in range(19):
            t=j/18;w=width*(math.sin(math.pi*t)**.45+.08)*(1-t**12)
            for k,u in enumerate([-1,-.82,0,.82,1]):
                radial=radius+lean*t*t+.012*(1-u*u)*math.sin(t*math.pi)
                verts.append((radial*math.cos(angle)+u*w*math.sin(angle),radial*math.sin(angle)-u*w*math.cos(angle),.30+h*t))
        faces=[(j*5+k,j*5+k+1,(j+1)*5+k+1,(j+1)*5+k) for j in range(18) for k in range(4)]
        mesh=bpy.data.meshes.new('Hoja lanceolada');mesh.from_pydata(verts,[],faces);mesh.update()
        obj=bpy.data.objects.new('Lengua de suegra '+str(leaf),mesh);bpy.context.collection.objects.link(obj)
        for m in [edge]+greens:mesh.materials.append(m)
        for p in mesh.polygons:p.material_index=0 if p.index%4 in (0,3) else 1+(p.index//4+leaf)%5;p.use_smooth=True
        solid=obj.modifiers.new('Grosor hoja','SOLIDIFY');solid.thickness=.002

def door(number):
    box('Hoja de puerta',(0,0,1.075),(.91,.055,2.15),oak,.012)
    for x in [-.49,.49]:box('Jamba',(x,0,1.11),(.065,.10,2.22),steel,.005)
    box('Dintel',(0,0,2.19),(1.045,.10,.065),steel,.005)
    for z in [.31,.36,.41]:box('Ranura ventilacion',(0,-.03,z),(.46,.008,.008),black,.002)
    box('Placa identificacion',(0,-.038,1.7),(.31,.018,.28),steel,.01)
    text('WC',(0,-.051,1.72),.095,ivory);text(number,(0,-.051,1.62),.048,ivory)
    cylinder('Roseta',(.34,-.035,1.02),(.34,-.06,1.02),.035,chrome)
    cylinder('Manija',(.18,-.082,1.02),(.35,-.082,1.02),.014,chrome)
    cylinder('Cerradura',(.34,-.034,.94),(.34,-.048,.94),.014,chrome)

def cabinet():
    for x in [-.88,.88]:box('Pata',(x,0,.08),(.05,.34,.16),steel,.006)
    box('Mueble TV',(0,0,.36),(2.15,.43,.43),oak,.014)
    for x in [-.72,0,.72]:
        box('Frente cajon',(x,-.225,.36),(.69,.025,.36),oak,.009)
        cylinder('Tirador',(x-.12,-.25,.48),(x+.12,-.25,.48),.008,steel)
    box('Cubierta',(0,0,.595),(2.2,.47,.05),oak,.01)
def television():
    box('Panel posterior',(0,0,.56),(1.48,.055,.86),black,.018)
    screen=material('Pantalla Smart TV',(.025,.06,.10),.18)
    screen.node_tree.nodes['Principled BSDF'].inputs['Emission Color'].default_value=(.015,.055,.10,1)
    screen.node_tree.nodes['Principled BSDF'].inputs['Emission Strength'].default_value=.55
    box('Pantalla',(0,-.031,.56),(1.445,.005,.816),screen,.007)
    # Subtle home screen; native 3D detail rather than a flat office image.
    text('NAGAIRA',(0,-.037,.72),.065,ivory)
    text('CINE   /   MUSICA   /   JUEGOS',(0,-.037,.62),.023,ivory)
    for i,color in enumerate([(.11,.22,.28),(.28,.16,.08),(.15,.12,.25)]):
        box('Tarjeta Smart TV',(-.39+i*.39,-.038,.40),(.34,.003,.20),material('Tarjeta '+str(i),color,.5),.012)
    for x in [-.5,.5]:
        cylinder('Soporte', (x,0,.15),(x,-.14,.025),.014,steel)
        box('Pie',(x,0,.015),(.05,.29,.03),steel,.008)
    cylinder('Indicador',(.67,-.032,.145),(.67,-.037,.145),.003,blue)
def console():
    cylinder('Base PS5',(0,0,0),(0,0,.014),.105,black)
    box('Nucleo negro',(0,0,.20),(.075,.19,.37),black,.02)
    for sign in [-1,1]:
        verts=[]
        for j in range(17):
            t=j/16
            for k in range(5):
                u=k/4;verts.append((sign*(.046+.025*(t-.45)**2*4+.008*math.sin(u*math.pi)),(u-.5)*.21,.02+.39*t+.015*u))
        faces=[(j*5+k,j*5+k+1,(j+1)*5+k+1,(j+1)*5+k) for j in range(16) for k in range(4)]
        mesh=bpy.data.meshes.new('Carcasa curva');mesh.from_pydata(verts,[],faces);mesh.update()
        o=bpy.data.objects.new('Aleta blanca PS5',mesh);bpy.context.collection.objects.link(o);finish(o,o.name,ivory)
        s=o.modifiers.new('Espesor','SOLIDIFY');s.thickness=.006
        tube('Linea azul',[(sign*.039,-.097,.04),(sign*.039,-.097,.22),(sign*.055,-.097,.38)],.002,blue)
    box('Ranura disco',(.049,-.111,.13),(.003,.006,.15),black,.001)
    text('PS5',(0,-.101,.32),.018,ivory)
def controller():
    cushion('Control blanco',(0,0,.035),(.085,.045,.027),ivory)
    for x in [-.057,.057]:cushion('Empunadura',(x,-.026,.027),(.026,.040,.026),ivory)
    box('Touchpad',(0,.008,.061),(.055,.032,.006),black,.004)
    for x in [-.026,.026]:cylinder('Joystick',(x,-.018,.056),(x,-.018,.066),.009,black)
    for x,y in [(.058,.024),(.071,.011),(.058,-.002),(.045,.011)]:cylinder('Boton',(x,y,.052),(x,y,.058),.004,black)
    box('Cruceta',(-.058,.011,.058),(.025,.007,.005),black,.002);box('Cruceta vertical',(-.058,.011,.058),(.007,.025,.005),black,.002)
def table():
    cylinder('Tablero redondo',(0,0,.45),(0,0,.50),.53,oak,vertices=96)
    for a in [0,2.094,4.189]:cylinder('Pata',(.38*math.cos(a),.38*math.sin(a),0),(.30*math.cos(a),.30*math.sin(a),.45),.023,steel)
def chess():
    ebony=material('Ebano ajedrez',(.025,.017,.012),.3)
    maple=material('Marfil ajedrez',(.72,.60,.39),.32)
    box('Marco tablero',(0,0,.012),(.43,.43,.024),oak,.004)
    cell=.048
    for y in range(8):
        for x in range(8):box('Casilla',((x-3.5)*cell,(y-3.5)*cell,.025),(cell,cell,.003),maple if (x+y)%2 else ebony,.0003)
    order=['torre','caballo','alfil','reina','rey','alfil','caballo','torre']
    for side,mat in [(0,maple),(1,ebony)]:
        for row in [0,1]:
            for x in range(8):
                kind='peon' if row else order[x];height=.033 if row else .052 if kind in ('rey','reina') else .044
                before=set(bpy.data.objects)
                lathe(kind,[(0,0),(.013,0),(.014,.004),(.011,.008),(.009,.011),(.005,height*.65),(.009,height*.74),(.007,height*.84),(.009,height*.93),(0,height)],mat,24)
                if kind=='rey':
                    box('Cruz',(0,0,height+.006),(.004,.004,.018),mat,.001);box('Cruz brazo',(0,0,height+.009),(.013,.004,.004),mat,.001)
                elif kind=='torre':
                    for a in range(4):box('Almena',(.008*math.cos(a*math.pi/2),.008*math.sin(a*math.pi/2),height),(.006,.006,.008),mat,.001)
                elif kind=='caballo':
                    o=box('Cabeza caballo',(0,-.003,height),(.012,.018,.020),mat,.004);o.rotation_euler.x=-.4
                    box('Hocico',(0,-.012,height+.004),(.012,.012,.008),mat,.003)
                for obj in set(bpy.data.objects)-before:obj.location+=Vector(((x-3.5)*cell,((7-row if side else row)-3.5)*cell,.028))

asset('sansevieria','Lengua de suegra en maceta','Plantas',plant)
asset('puerta-bano-01','Puerta baño 01 · representacion','Arquitectura',lambda:door('01'))
asset('puerta-bano-02','Puerta baño 02 · representacion','Arquitectura',lambda:door('02'))
asset('mueble-smart-tv','Mueble bajo para Smart TV','Descanso',cabinet)
asset('smart-tv','Smart TV 65 pulgadas','Tecnologia',television)
asset('playstation-5','PlayStation 5 · modelo ilustrativo','Tecnologia',console)
asset('control-ps5','Control PS5 · modelo ilustrativo','Tecnologia',controller)
asset('mesa-ajedrez','Mesa de centro de roble','Descanso',table)
asset('ajedrez','Ajedrez completo sobre tablero','Decoracion',chess)
Path(output,'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),ensure_ascii=False,indent=2),encoding='utf8')
bpy.ops.wm.save_as_mainfile(filepath=str(Path(output,'sala-y-servicios.blend')))
