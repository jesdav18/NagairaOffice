"""Install the exported reference's data into the existing template library.
Publish catalog-package.json with CatalogImport before offering it for saving.
"""
import json, shutil, uuid, math
from pathlib import Path
ROOT=Path(__file__).resolve().parents[2]
SOURCE=ROOT/'assets/drafts/nagaira-reference-review/web-v1'
TARGET=ROOT/'src/Nagaira.Office.Api/wwwroot/scene/templates'
def read(path):return json.loads(path.read_text(encoding='utf-8-sig'))
def save(path,value):path.write_text(json.dumps(value,ensure_ascii=False,indent=2),encoding='utf8')
manifest=read(TARGET/'resources.json')
resources={r['id']:r for r in read(TARGET.parent/'resources.json')['resources']}
resources.update({r['id']:r for r in manifest['resources']})
DETAILS=SOURCE.parent/'web-details-v1'
LOUNGE=ROOT/'assets/drafts/nagaira-warm/lounge-services-v1'
PICTOGRAMS=ROOT/'assets/drafts/nagaira-warm/bathroom-pictograms-v1'
UPGRADE=ROOT/'assets/drafts/nagaira-warm/workstation-upgrade-v1'
MONITORS=ROOT/'assets/drafts/nagaira-warm/monitors-v2'
BRAND=ROOT/'assets/drafts/nagaira-warm/brand-sign-v2'
DIRECTOR=ROOT/'assets/drafts/nagaira-warm/director-accessories-v1'
CLEAN_DESKS=ROOT/'assets/drafts/nagaira-warm/clean-desks-v1'
SUNNY=ROOT/'assets/drafts/nagaira-warm/sunny-windows-v2'
CONTROLS=ROOT/'assets/drafts/nagaira-warm/controllable-windows-v1'
for package in [SOURCE,DETAILS,LOUNGE,PICTOGRAMS,UPGRADE,MONITORS,BRAND,DIRECTOR,CLEAN_DESKS,SUNNY,CONTROLS]:
    for original in read(package/'catalog-package.json')['resources']:
        item=dict(original)
        shutil.copyfile(package/item['uri'],TARGET/'assets'/item['id'])
        item['uri']='/scene/templates/assets/'+item['id']
        resources[item['id']]=item
save(TARGET/'resources.json',dict(schemaVersion=1,resources=list(resources.values())))
document=read(DETAILS/'estudio-calido.json')
next(i for i in document['instances'] if i['name']=='Accesorios escritorio Director')['resource']='accesorios-director-sin-separador-v1.glb'
for surface in document['surfaces']:
    if surface['name'].startswith('Logo de empresa'):
        surface.update(texture='marca-estudio-calido-v2.png',size=[3.9,1.58,.01],position=[-5.285,1.65,-1.7])
# Rotate the complete director workstation around its desk, not each prop
# around itself: the seated person faces the entrance with the window behind.
workstation={'Escritorio Director','Silla Director','Monitor Director',
             'Retratera Director','Accesorios escritorio Director'}
desk=next(item for item in document['instances'] if item['name']=='Escritorio Director')
cx,_,cz=desk['position']
for item in document['instances']:
    if item['name'] in workstation:
        x,y,z=item['position']
        item['position']=[2*cx-x,y,2*cz-z]
        item['rotation']=(item['rotation']+180)%360
# Two facing rows form one four-person bench. Transform each complete
# workstation around its own desk so keyboard, chair and props stay together.
for role,tx,tz,turn in [('Analista',-3.30,-.66,180),
                        ('Desarrollador',-1.44,-.66,180),
                        ('QA',-3.30,.36,0),('Equipo',-1.44,.36,0)]:
    desk=next(i for i in document['instances'] if i['name']=='Escritorio '+role)
    ox,_,oz=desk['position']
    names={prefix+role for prefix in ['Escritorio ','Silla ','Monitor ',
           'Retratera ','Accesorios escritorio ','Alfombra puesto ']}
    sign=-1 if turn==180 else 1
    for item in document['instances']:
        if item['name'] not in names:continue
        x,y,z=item['position']
        item['position']=[tx+sign*(x-ox),y,tz+sign*(z-oz)]
        item['rotation']=(item['rotation']+turn)%360
        if item['name']=='Monitor '+role:
            # Align both opposing screens with their pair, behind the keyboard
            # and clear of the two existing low divider panels.
            item['position'][0]=tx
            item['position'][2]=-.34 if turn==180 else .04
        # Shift the entire island toward the rear window, preserving a
        # circulation aisle behind the chairs and freeing the lounge side.
        item['position'][2]-=1.4
# Clear the logo wall, including the props supported by the removed credenza.
removed={'Credenza de roble','Impresora','Foto credenza','Cuadro inspiracion','Pared de marca','Zocalo izquierdo'}
document['instances']=[item for item in document['instances'] if item['name'] not in removed]
for item in document['instances']:
    if item['name'] in ('Planta salon','Planta director'):
        item['resource']='sansevieria-v1.glb'
        item['name']='Lengua de suegra · '+('salón' if item['name']=='Planta salon' else 'director')
    elif item['name']=='Mesa de centro':
        item['resource']='mesa-ajedrez-v1.glb'
        item['position']=[-3.25,.03,3.12]
def add(slug,name,position,rotation=0,version=1):
    document['instances'].append(dict(id=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:studio-lounge:'+name)),name=name,resource=slug+'-v'+str(version)+'.glb',position=position,rotation=rotation,scale=1))
# Real entrance opening replaces the framed print on the logo wall.
def entrance_wall(name,z0,z1,y0,y1,x=-5.4,depth=.16,color='#ddd4c1'):
    document['surfaces'].append(dict(id=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:entrance:'+name)),name=name,kind='wall',position=[x,(y0+y1)/2,(z0+z1)/2],size=[depth,y1-y0,z1-z0],rotation=0,color=color,roughness=.85,opacity=1,cutawayNormal=[1,0,0]))
entrance_wall('Pared de marca junto a entrada',-4.8,.35,0,2.9)
entrance_wall('Jamba de entrada junto al salón',1.35,1.5,0,2.9)
entrance_wall('Dintel de entrada',.35,1.35,2.25,2.9)
entrance_wall('Zócalo de marca',-4.8,.35,0,.13,-5.3,.035,'#ae7846')
entrance_wall('Zócalo del descanso',1.35,4.8,0,.13,-5.3,.035,'#ae7846')
add('puerta-vidrio','Puerta de vidrio · entrada a la oficina',[-5.32,0,.85],90)
document['instances'][-1]['cutawayNormal']=[0,0,1]
next(i for i in document['instances'] if i['name'].startswith('Lengua de suegra') and 'salón' in i['name'])['position']=[-3.95,0,1.6]
# Wider worktops provide three 61.5 cm monitor bays with 6.5 cm gaps.
# Only two bays are populated; the third stays clear for either orientation.
roles=['Analista','Desarrollador','QA','Equipo','Director']
for role in roles:
    desk=next(i for i in document['instances'] if i['name']=='Escritorio '+role)
    shift=-.35 if role in ('Analista','QA') else .01 if role!='Director' else 0
    for item in document['instances']:
        if item['name'] in {p+role for p in ['Escritorio ','Silla ','Monitor ','Retratera ','Accesorios escritorio ']}:
            item['position'][0]+=shift
    desk['resource']='escritorio-amplio-v1.glb'
    x,y,z=desk['position'];turn=desk['rotation'];sign=-1 if turn==180 else 1
    monitor=next(i for i in document['instances'] if i['name']=='Monitor '+role)
    monitor.update(resource='monitor-dell-horizontal-v2.glb',name='Monitor Dell 1 · '+role,
                   position=[x if role=='Director' else x-sign*.68,y+.874,z-sign*.28],rotation=turn,scale=1.35 if role=='Director' else 1)
    if role!='Director':
        add('monitor-dell-horizontal-documentos','Monitor Dell 2 · '+role,[x,y+.874,z-sign*.28],turn,version=2)
    photo=next(i for i in document['instances'] if i['name']=='Retratera '+role)
    photo['position']=[x+sign*.82,y+.874,z+sign*.26]
    if role!='Director':
        for item in document['instances']:
            if item['name'] in {p+role for p in ['Escritorio ','Silla ','Retratera ','Accesorios escritorio ','Monitor Dell 1 · ','Monitor Dell 2 · ']}:
                item['position'][1]+=.011
document['instances']=[i for i in document['instances'] if not i['name'].startswith('Alfombra puesto ')]
add('alfombra-equipo','Alfombra del área de escritorios',[-2.54,.018,-1.55])
add('sansevieria','Lengua de suegra · esquina del logo',[-4.94,0,-4.34])
add('mueble-smart-tv','Mueble de entretenimiento',[-.95,0,3.15],-90)
add('smart-tv','Smart TV de la sala',[-.95,.62,2.94],-90)
add('playstation-5','PlayStation 5 de la sala',[-.95,.62,4.02],-90)
add('control-ps5','Control PS5',[-1.08,.62,3.65],-90)
add('ajedrez','Ajedrez de la sala',[-3.25,.53,3.12])
add('puerta-bano-hombre','Baño 01 · puerta representativa',[2.35,0,.93],180)
add('puerta-bano-mujer','Baño 02 · puerta representativa',[3.95,0,.93],180)
document['surfaces'].append(dict(id=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:studio:services-end-wall')),name='Cierre exterior del pasillo de baños',kind='wall',position=[5.38,1.35,-.10],size=[.14,2.7,2.44],rotation=0,color='#ddd4c1',roughness=.85,opacity=1,cutawayNormal=[-1,0,0]))
# The lounge/bar edge was open geometry, not merely hidden by the camera.
# Close that fourth exterior side with an inward-facing cutaway wall.
document['surfaces'].append(dict(id=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:studio:lounge-bar-wall')),name='Pared exterior del salón y la barra',kind='wall',position=[0,1.4,4.8],size=[10.8,2.8,.14],rotation=0,color='#ddd4c1',roughness=.85,opacity=1,cutawayNormal=[0,0,-1]))
document['surfaces'].append(dict(id=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:studio:lounge-bar-skirting')),name='Zócalo del salón y la barra',kind='wall',position=[0,.065,4.715],size=[10.66,.13,.035],rotation=0,color='#ae7846',roughness=.65,opacity=1,cutawayNormal=[0,0,-1]))
# Complete the two right-side exterior bays with actual openings. The window
# is an independent catalog object; no opaque wall lies behind its glazing.
def side_wall(name,z0,z1,y0,y1):
    document['surfaces'].append(dict(id=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:side-window:'+name)),name=name,kind='wall',position=[5.38,(y0+y1)/2,(z0+z1)/2],size=[.14,y1-y0,z1-z0],rotation=0,color='#ddd4c1',roughness=.85,opacity=1,cutawayNormal=[-1,0,0]))
for room,start,end,center in [('despacho',-4.8,-1.32,-3.05),('cocina',1.12,4.8,3.05)]:
    half=.876;bottom=.85;top=2.47
    side_wall('Antepecho lateral '+room,start,end,0,bottom)
    side_wall('Dintel lateral '+room,start,end,top,2.8)
    side_wall('Machón lateral inicial '+room,start,center-half,bottom,top)
    side_wall('Machón lateral final '+room,center+half,end,bottom,top)
    add('ventana-persiana','Ventana lateral de '+room,[5.32,bottom,center],-90)
    document['instances'][-1].update(scale=1.2,cutawayNormal=[0,0,1])
# Architectural visibility is scene data, independent from editor/operations.
# Each attached element shares its supporting wall's inward world normal.
for item in document['instances']:
    name=item['name'];normal=None
    if name.startswith(('Pared de marca','Antepecho descanso','Zocalo izquierdo','Marco lateral salon','Dintel lateral salon','Cristal lateral salon','Cuadro inspiracion','Spot pared marca')):normal=[1,0,0]
    elif name.startswith(('Antepecho posterior','Dintel posterior','Machon posterior','Ventana con persiana','Zocalo posterior')):normal=[0,0,1]
    elif name.startswith(('Lateral vidrio despacho','Pizarra de equipo','Frente de vidrio despacho','Puerta abierta despacho')):
        # Interior glazing defines the room without blocking its view.
        item.pop('cutawayNormal',None)
    elif name.startswith(('Baño ','Cocina referencia')):
        # Both bathroom doors and their shared partition remain visible.
        # The kitchen-facing cabinetry can still hide from the corridor side.
        item.pop('cutawayNormal',None)
    elif name.startswith(('Gabinetes superiores','Microondas')):normal=[0,0,1]
    if normal:
        angle=math.radians(item['rotation'])
        item['cutawayNormal']=[round(normal[0]*math.cos(angle)-normal[2]*math.sin(angle),8),0,round(normal[0]*math.sin(angle)+normal[2]*math.cos(angle),8)]
for surface in document['surfaces']:
    if surface['name'].startswith('Logo de empresa'):
        surface['cutawayNormal']=[0,0,1] # local +Z becomes world +X at 90 degrees
document['instances']=[i for i in document['instances'] if not i['name'].startswith('Retratera ')]
for item in document['instances']:
    if item['name'].startswith('Accesorios escritorio '):
        item['resource']='accesorios-limpios-'+('director' if item['name'].endswith('Director') else 'analista')+'-v1.glb'
from sunny_windows import VARIANTS
for item in document['instances']:
    if item['resource'] in VARIANTS:
        item['resource']=VARIANTS[item['resource']]
        for light in item.get('lights', []):
            light['intensity']=24
        if item['name'].startswith('Ventana lateral'):
            item['lights']=[dict(position=[0,1.05,.17],target=[0,-.5,2.2],color='#ffe1ac',intensity=14,distance=6,angle=65)]
# Capability metadata belongs to scene objects, not renderer name matching.
for item in document['instances']:
    name=item['name']
    if item['resource'] in VARIANTS.values():
        item['resource']=item['resource'].replace('soleada','controlable').replace('-v2.glb','-v1.glb')
        zone='Cocina' if 'cocina' in name else 'Escritorios' if name=='Ventana con persiana' else 'Director'
        item['control']=dict(zone=zone,kind='blind',active=True)
    elif name.startswith(('Colgante barra','Gabinetes superiores')):
        item['control']=dict(zone='Cocina',kind='light',active=True)
    elif name.startswith('Spot pared marca'):
        item['control']=dict(zone='Spots del logo',kind='light',active=True)
import copy
lamp=next(i for i in document['instances'] if i['name']=='Colgante barra')
for zone,x,z in [('Director',2.7,-3.05),('Escritorios',-3.65,-1.55),('Escritorios',-1.43,-1.55)]:
    light=copy.deepcopy(lamp)
    light.update(id=str(uuid.uuid5(uuid.NAMESPACE_URL,f'nagaira:room-light:{zone}:{x}')),name='Luz de '+zone,position=[x,2.35,z],control=dict(zone=zone,kind='light',active=True))
    light['lights'][0]['intensity']=18
    document['instances'].append(light)
save(TARGET/'estudio-calido.json',document)
index=read(TARGET/'index.json')
index['templates']=[dict(id='estudio-calido',name='Nagaira · estudio cálido',description='4 puestos y despacho del director · salón y cocina · mobiliario independiente y logo reemplazable.',scene='/scene/templates/estudio-calido.json',resources='/scene/templates/resources.json',preview='/scene/templates/estudio-calido.png')]+[t for t in index['templates'] if t['id'] not in ('estudio-calido','nagaira-amplia','estudio-equipo','oficina-pequena')]
save(TARGET/'index.json',index)
print('Installed reference template with',len(resources),'available resource versions.')
