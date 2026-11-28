"""Author versioned scene documents, never runtime furniture/layout code.
Run from the repository root after producing the referenced catalog packages.
"""
import json, uuid, shutil, struct, math
from pathlib import Path
ROOT=Path('src/Nagaira.Office.Api/wwwroot')
OUT=ROOT/'scene/templates';OUT.mkdir(parents=True,exist_ok=True)
resources={};sources={}
def read(path):return json.loads(Path(path).read_text(encoding='utf-8-sig'))
def save(path,value):Path(path).write_text(json.dumps(value,ensure_ascii=False,indent=2),encoding='utf-8')
def bounds(path):
    raw=path.read_bytes();d=json.loads(raw[20:20+struct.unpack_from('<I',raw,12)[0]])
    def mul(a,b):return [[sum(a[i][k]*b[k][j] for k in range(4)) for j in range(4)] for i in range(4)]
    identity=[[int(i==j) for j in range(4)] for i in range(4)];points=[]
    def visit(index,parent):
        n=d['nodes'][index]
        if 'matrix' in n:m=[[n['matrix'][j*4+i] for j in range(4)] for i in range(4)]
        else:
            x,y,z,w=n.get('rotation',[0,0,0,1]);s=n.get('scale',[1]*3);t=n.get('translation',[0]*3)
            r=[[1-2*(y*y+z*z),2*(x*y-z*w),2*(x*z+y*w)],[2*(x*y+z*w),1-2*(x*x+z*z),2*(y*z-x*w)],[2*(x*z-y*w),2*(y*z+x*w),1-2*(x*x+y*y)]]
            m=[[r[i][j]*s[j] for j in range(3)]+[t[i]] for i in range(3)]+[[0,0,0,1]]
        m=mul(parent,m)
        if 'mesh' in n:
            for p in d['meshes'][n['mesh']]['primitives']:
                a=d['accessors'][p['attributes']['POSITION']]
                for x in [a['min'][0],a['max'][0]]:
                    for y in [a['min'][1],a['max'][1]]:
                        for z in [a['min'][2],a['max'][2]]:points.append([sum(m[i][j]*[x,y,z,1][j] for j in range(4)) for i in range(3)])
        for c in n.get('children',[]):visit(c,m)
    for n in d['scenes'][d.get('scene',0)]['nodes']:visit(n,identity)
    return {'min':[min(p[i] for p in points) for i in range(3)],'max':[max(p[i] for p in points) for i in range(3)]}
for package in ['v1','collection-v1','monitors-v1','template-furniture-v1']:
    folder=Path('assets/drafts/nagaira-warm')/package
    for r in read(folder/'catalog-package.json')['resources']:
        r=dict(r);source=folder/r['uri'];sources[r['id']]=source
        r['uri']='/scene/templates/assets/'+r['id']
        if r['type']=='OBJETO':r['bounds']=bounds(source)
        resources[r['id']]=r
for r in read(ROOT/'scene/resources.json')['resources']:
    resources[r['id']]=r
    sources[r['id']]=ROOT/r['uri'].lstrip('/')
base=read(ROOT/'scene/studio.json');templates=[];used=set()
def create(slug,name,width,depth,posts,executive):
    doc={k:base[k] for k in ['schemaVersion','environment','camera','grid']}
    doc=json.loads(json.dumps(doc));doc.update(name=name,instances=[],surfaces=[])
    doc['camera'].update(span=max(width,depth)*.95,target=[0,.5,0]);doc['grid'].update(size=24,divisions=48)
    def ident():return str(uuid.uuid5(uuid.NAMESPACE_URL,slug+':'+str(len(doc['instances']))+':'+str(len(doc['surfaces']))))
    def obj(key,label,x,z,y=0,rotation=0,scale=1):
        used.add(key);doc['instances'].append(dict(id=ident(),name=label,resource=key,position=[x,y,z],rotation=rotation,scale=scale))
    def surface(label,size,pos,kind='wall',rotation=0,texture=None,repeat=None):
        item=dict(id=ident(),name=label,size=size,position=pos,color='#e5ddcb' if kind=='wall' else '#ffffff',roughness=.8,opacity=1,kind=kind,rotation=rotation)
        if texture:item['texture']=texture;used.add(texture)
        if repeat:item['repeat']=repeat
        doc['surfaces'].append(item)
    def wall(label,x,z,length,rotation=0):surface(label,[length,2.8,.15],[x,1.4,z],rotation=rotation)
    def window_wall(label,x,z,length,rotation=0):
        # Real opening, separate sill/header/piers, window with independent identity.
        angle=math.radians(rotation)
        def point(dx):return x+dx*math.cos(angle),z-dx*math.sin(angle)
        for title,y,h in [('Antepecho',.425,.85),('Dintel',2.5,.6)]:surface(label+' · '+title,[length,h,.15],[x,y,z],rotation=rotation)
        w=1.4;side=(length-w)/2
        for dx in [-(w+side)/2,(w+side)/2]:
            px,pz=point(dx);surface(label+' · lateral',[side,1.35,.15],[px,1.525,pz],rotation=rotation)
        obj('ventana-persiana-v1.glb',label,x,z,y=.85,rotation=rotation)
    surface('Piso de roble',[width,.12,depth],[0,-.06,0],'floor',texture='piso-roble-tablones-v1.png',repeat=[width/2,depth/2])
    wall('Pared marca',-width/4,-depth/2,width/2)
    window_wall('Ventana del despacho',width/4,-depth/2,width/2)
    window_wall('Ventana zona de descanso',-width/2,depth/4,depth/2,90)
    wall('Pared lateral',-width/2,-depth/4,depth/2,90)
    # The logo is a catalog photo on its own editable surface, not part of the wall.
    surface('Logo de empresa · reemplazable',[2.5,.93,.018],[-width/4,1.90,-depth/2+.09],'photo',texture='logo-nagaira-v1.png')
    for x in [-width/2+.45,-1.0]:obj('estanteria-roble-v1.glb','Estanteria de roble',x,-depth/2+.25)
    for x in [-width/2+1,-width/4,-1]:obj('spot-carril-v1.glb','Spot de pared',x,-depth/2+.2,y=2.40)
    def workstation(x,z,n,rotation=0,base_y=0):
        obj('escritorio-roble-v1.glb','Escritorio '+n,x,z,y=base_y,rotation=rotation)
        sign=-1 if rotation==180 else 1
        obj('silla-ergonomica-v1.glb','Silla '+n,x,z+sign*.85,y=base_y,rotation=(rotation+180)%360)
        obj('monitor-dell-horizontal-v1.glb','Monitor Dell '+n,x,z-sign*.12,y=.76+base_y,rotation=rotation)
        obj('retratera-v1.glb','Retratera '+n,x+.55,z,y=.76+base_y,rotation=rotation,scale=.8)
    for i,(x,z) in enumerate(posts):workstation(x,z,str(i+1))
    if executive:
        workstation(width/4,-depth/2+1.7,'Director',base_y=.03)
        obj('alfombra-piedra-v1.glb','Alfombra despacho',width/4,-depth/2+1.9,scale=1.3,y=.002)
        # Two walls of glass, with a walkable entrance left open.
        for x in [width/2-1.0,width/2-2.75]:obj('division-vidrio-v1.glb','Division del despacho',x,-1.4,scale=1.25)
        for z in [-depth/2+1,-depth/2+2.75]:obj('division-vidrio-v1.glb','Division lateral despacho',1.1,z,rotation=90,scale=1.25)
        obj('puerta-vidrio-v1.glb','Puerta despacho · abierta',1.70,-2.05,rotation=90,scale=1.25)
        obj('pizarra-equipo-v1.glb','Pizarra equipo',1.06,-3.8,y=1.1,rotation=90)
    # Lounge in the near left corner, kitchen in the near right corner.
    lx=-width/2+1.45;lz=depth/2-2.0
    obj('alfombra-piedra-v1.glb','Alfombra descanso',lx+.7,lz,scale=1.45,y=.002)
    obj('sofa-piedra-v1.glb','Sofa descanso',lx-.65,lz,y=.03,rotation=90)
    obj('mesa-cafe-v1.glb','Mesa de cafe',lx+.65,lz,y=.03)
    obj('puf-tejido-v1.glb','Puf descanso',lx+1.2,lz+1,y=.03)
    obj('potted_plant_02:1','Planta descanso',lx-.5,lz-1.7,scale=1.4)
    kx=width/2-1.75;kz=depth/2-3.2
    wall('Pared cocina',width/2-2.7,kz-.5,5.2)
    obj('cocina-fregadero-v1.glb','Cocina y fregadero',kx,kz)
    obj('barra-roble-v1.glb','Encimera de cafe',kx-2.2,kz)
    obj('refri-grafito-v1.glb','Refrigerador',kx-3.65,kz)
    obj('cafetera-v1.glb','Cafetera',kx-2.65,kz,y=1.015)
    obj('microondas-v1.glb','Microondas',kx-1.9,kz,y=1.015,scale=.8)
    for x in [kx-.8,kx+.8]:
        obj('barra-roble-v1.glb','Barra cocina',x,kz+1.7,scale=.9)
        obj('lampara-colgante-v1.glb','Lampara colgante',x,kz+1.7,y=2.0)
        obj('banco-terracota-v1.glb','Banco cocina',x,kz+2.35,rotation=180)
    obj('potted_plant_02:1','Planta despacho',width/2-.65,-depth/2+.65,scale=1.4)
    save(OUT/(slug+'.json'),doc)
    templates.append(dict(id=slug,name=name,description=f'{width} × {depth} m · {len(posts)} puestos'+(' y despacho del director' if executive else '')+' · cocina y descanso. Muebles y logo independientes.',scene='/scene/templates/'+slug+'.json',resources='/scene/templates/resources.json',preview='/scene/templates/'+slug+'.png'))
create('nagaira-amplia','Nagaira · oficina de referencia ampliada',14,12,[(-4,-2.7),(-1.5,-2.7),(-4,-.1),(-1.5,-.1),(-4,2.1),(-1.5,2.1)],True)
create('estudio-equipo','Nagaira · estudio de equipo',12,11,[(-3,-2.2),(-.5,-2.2),(-3,.4),(-.5,.4)],True)
create('oficina-pequena','Nagaira · oficina pequeña',10,9,[(-2,-1.8),(.4,-1.8)],False)
(OUT/'assets').mkdir(exist_ok=True)
for key in used:
    r=resources[key]
    if r['uri'].startswith('/scene/templates/assets/'):
        shutil.copyfile(sources[key],ROOT/r['uri'].lstrip('/'))
save(OUT/'resources.json',dict(schemaVersion=1,resources=[resources[key] for key in sorted(used)]))
save(OUT/'index.json',dict(schemaVersion=1,templates=templates))
print('Plantillas generadas:',len(templates),'Recursos versionados:',len(used))
