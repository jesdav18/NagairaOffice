"""Independent furnishings for the furnished office templates; export catalog GLBs."""
import sys, json, hashlib, uuid
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from warm_asset_lib import *
entries=[]
cream=material('Ceramica calida',(.77,.72,.63),.35)
paper=material('Papel',(.85,.82,.74),.9)
def asset(slug,name,category,build):
    c=begin_collection(name);build();filename=slug+'-v1.glb';export(c,filename)
    entries.append(dict(id=filename,uri=filename,name=name,category=category,type='OBJETO',scope='GLOBAL',pivot=[0,0,0],sha256=hashlib.sha256(Path(output,filename).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:templates:'+filename)),license='Recurso original producido para Nagaira Office.',author='Nagaira Office',source='tools/asset-production/warm_template_furniture.py'))
def kitchen():
    box('Zocalo',(0,0,.06),(2.25,.50,.12),steel,.01)
    box('Cuerpo',(0,0,.46),(2.4,.60,.80),oak,.012)
    for x in [-.9,-.3,.3,.9]:
        box('Frente gabinete',(x,-.312,.46),(.585,.028,.76),steel,.007)
        cylinder('Tirador',(x-.17,-.35,.76),(x+.17,-.35,.76),.009,chrome)
    # Counter around a real inset sink, with an open bowl (no opaque slab over it).
    box('Encimera izquierda',(-.55,0,.89),(1.30,.66,.05),oak,.012)
    box('Encimera derecha',(1.04,0,.89),(.32,.66,.05),oak,.012)
    for y in [-.27,.27]:box('Encimera borde',(.49,y,.89),(.78,.12,.05),oak,.006)
    box('Fondo fregadero',(.49,0,.72),(.76,.42,.025),chrome,.014)
    for x in [.11,.87]:box('Borde fregadero',(x,0,.805),(.018,.43,.18),chrome,.006)
    for y in [-.21,.21]:box('Lateral fregadero',(.49,y,.805),(.77,.018,.18),chrome,.006)
    tube('Grifo',[(.49,.27,.91),(.49,.27,1.20),(.49,.14,1.25),(.49,.02,1.20)],.016,chrome)
    cylinder('Mando',(.57,.27,.92),(.57,.27,1.0),.016,chrome)
def shelf():
    for x in [-.48,.48]:box('Lateral estanteria',(x,0,1.0),(.045,.35,2),oak,.008)
    box('Trasera',(0,.16,1),(.96,.025,2),oak,.006)
    for z in [.04,.46,.90,1.34,1.78,1.98]:box('Balda',(0,0,z),(1,.35,.035),oak,.006)
    for z in [.49,.93,1.37]:
        for n in range(7):
            x=-.37+n*.115
            box('Archivador',(x,0,z+.16),(.09,.25,.31),steel,.006)
            box('Etiqueta',(x,-.129,z+.19),(.05,.003,.09),paper,.001)
            cylinder('Anilla',(x,-.132,z+.07),(x,-.137,z+.07),.012,chrome)
def table():
    cylinder('Tablero circular',(0,0,.43),(0,0,.48),.48,oak,vertices=96)
    for a in [0,2.094,4.189]:
        cylinder('Pata',(.34*math.cos(a),.34*math.sin(a),.01),(.27*math.cos(a),.27*math.sin(a),.43),.022,steel)
    for i in range(2):box('Libro',(.08,0,.50+i*.027),(.23,.17,.025),paper,.004)
    cylinder('Plato',(-.15,-.06,.48),(-.15,-.06,.49),.08,cream)
    cylinder('Taza',(-.15,-.06,.49),(-.15,-.06,.57),.035,cream)
    tube('Asa',[(-.12,-.06,.55),(-.09,-.06,.55),(-.09,-.06,.51),(-.12,-.06,.51)],.006,cream)
def pouf():
    cushion('Puf tejido',(0,0,.22),(.39,.39,.22),fabric)
    for a in range(12):
        angle=a*math.tau/12
        tube('Costura radial',[(.06*math.cos(angle),.06*math.sin(angle),.435),(.26*math.cos(angle),.26*math.sin(angle),.39),(.38*math.cos(angle),.38*math.sin(angle),.25)],.002,thread)
def board():
    box('Pizarra',(0,0,.5),(1.25,.035,1),paper,.012)
    for x in [-.63,.63]:box('Marco vertical',(x,0,.5),(.025,.055,1.03),chrome,.005)
    for z in [0,1]:box('Marco horizontal',(0,0,z),(1.28,.055,.025),chrome,.005)
    for row in range(3):
        for col in range(4):box('Nota adhesiva',(-.44+col*.28,-.021,.24+row*.25),(.14,.003,.14),cream,.001)
    box('Bandeja rotuladores',(0,-.08,.04),(.55,.13,.02),chrome,.005)
asset('cocina-fregadero','Cocina con fregadero - Nagaira Warm','Cocina',kitchen)
asset('estanteria-roble','Estanteria roble - Nagaira Warm','Mobiliario',shelf)
asset('mesa-cafe','Mesa de cafe redonda - Nagaira Warm','Mesas',table)
asset('puf-tejido','Puf tejido - Nagaira Warm','Descanso',pouf)
asset('pizarra-equipo','Pizarra de equipo - Nagaira Warm','Decoracion',board)
Path(output,'catalog-package.json').write_text(json.dumps({'schemaVersion':1,'resources':entries},indent=2),encoding='utf8')
bpy.ops.wm.save_as_mainfile(filepath=str(Path(output,'mobiliario-plantillas.blend')))
