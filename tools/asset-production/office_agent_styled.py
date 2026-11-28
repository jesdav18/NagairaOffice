"""Review-only navy hoodie character; reuse the existing rig/clip contract.
Run with Blender --background --python this_file -- assets/drafts/office-agent/navy-review-v1.
Does not publish or change saved offices. Output is a real articulated GLB.
"""
from pathlib import Path

base = Path(__file__).with_name('office_agent.py').read_text(encoding='utf-8')
exec(base.split('# Front is Blender')[0])

navy=mat('Sudadera azul',(.022,.075,.17))
rib=mat('Puños de algodón',(.018,.045,.095))
denim=mat('Pantalón oscuro',(.032,.043,.060))
skin=mat('Piel',(.66,.36,.20),.48)
lip=mat('Labios',(.36,.105,.065),.55)
hair=mat('Cabello chocolate',(.045,.021,.012),.36)
hairlight=mat('Reflejos cabello',(.085,.038,.019),.4)
shoe=mat('Zapatillas azul noche',(.018,.025,.04))
stitch=mat('Costuras',(.12,.19,.29))
white=mat('Algodón blanco',(.88,.87,.83))
iris=mat('Iris castaño',(.18,.065,.018),.24)

def shell(name,rings,material,joint,segments=48):
    # Elliptical cross sections, smoothly subdivided instead of intersecting spheres.
    verts=[];faces=[]
    for z,rx,ry,cy in rings:
        verts.extend((rx*math.cos(i*math.tau/segments),cy+ry*math.sin(i*math.tau/segments),z) for i in range(segments))
    for row in range(len(rings)-1):
        for i in range(segments):
            a=row*segments+i;b=row*segments+(i+1)%segments
            faces.append((a,b,b+segments,a+segments))
    faces.extend([tuple(reversed(range(segments))),tuple((len(rings)-1)*segments+i for i in range(segments))])
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active=obj;obj.select_set(True)
    mod=obj.modifiers.new('Superficie suave','SUBSURF');mod.levels=2
    bpy.ops.object.modifier_apply(modifier=mod.name);finish(obj,name,material,joint);obj.select_set(False)
    return obj

def strand(name,points,radius,material=hair,joint='head'):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=16;curve.bevel_depth=radius;curve.bevel_resolution=3
    spline=curve.splines.new('BEZIER');spline.bezier_points.add(len(points)-1)
    for i,(p,co) in enumerate(zip(spline.bezier_points,points)):
        p.co=co;p.handle_left_type='AUTO';p.handle_right_type='AUTO';p.radius=[.6,1,.8,.12][min(3,int(i*4/len(points)))]
    obj=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(obj)
    bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
    bpy.ops.object.convert(target='MESH');finish(obj,name,material,joint);obj.select_set(False)
    return obj

# Same 1.94 m envelope and same joint positions as the existing agent.
shell('Sudadera',[(.88,.17,.10,0),(.91,.205,.135,0),(1.02,.213,.146,0),(1.22,.225,.145,0),(1.35,.24,.125,0),(1.40,.16,.095,0),(1.43,.085,.075,0)],navy,'spine')
shell('Cintura acanalada',[(.87,.174,.106,0),(.89,.196,.13,0),(.94,.202,.132,0)],rib,'hips')
ell('Cuello',(0,0,1.44),(.074,.072,.095),skin,'head')
ell('Capucha posterior',(0,.09,1.355),(.17,.10,.115),navy)
strand('Borde capucha',[(-.16,.015,1.38),(-.12,-.09,1.40),(0,-.115,1.35),(.12,-.09,1.40),(.16,.015,1.38)],.018,rib,'spine')
for x in [-.065,.065]:
    strand('Cordón',[(x,-.124,1.36),(x*.94,-.153,1.27),(x*1.10,-.156,1.18)],.005,white,'spine')
    box('Punta cordón',(x*1.1,-.157,1.177),(.009,.010,.025),white,bevel=.003)
shell('Bolsillo canguro',[(.955,.13,.018,-.131),(1.01,.15,.024,-.142),(1.09,.105,.018,-.145)],navy,'spine')
for s in [-1,1]:
    strand('Entrada bolsillo',[(s*.10,-.164,1.09),(s*.123,-.170,1.05),(s*.143,-.153,1.01)],.0035,stitch,'spine')
    strand('Símbolo código',[(s*.034,-.15,1.29),(s*.066,-.155,1.26),(s*.034,-.155,1.23)],.006,white,'spine')
strand('Barra código',[(.012,-.157,1.29),(-.010,-.159,1.23)],.005,white,'spine')

# Contoured face with a jaw, cheeks, inset eye surrounds and eyelids.
shell('Rostro',[(1.455,.055,.055,-.027),(1.48,.10,.085,-.023),(1.53,.15,.12,-.010),(1.61,.185,.147,0),(1.70,.191,.151,.005),(1.78,.179,.137,.012),(1.83,.135,.104,.018),(1.855,.045,.043,.018)],skin,'head')
for s in [-1,1]:
    ell('Oreja',(s*.184,.005,1.64),(.035,.029,.055),skin,'head')
    ell('Interior oreja',(s*.201,-.017,1.64),(.018,.009,.034),lip,'head')
    ell('Ojo',(s*.078,-.139,1.671),(.052,.020,.049),eye,'head')
    ell('Iris',(s*.074,-.1565,1.668),(.028,.008,.033),iris,'head')
    ell('Pupila',(s*.074,-.1635,1.668),(.015,.004,.023),black,'head')
    ell('Brillo',(s*.074-.008,-.168,1.682),(.008,.002,.009),eye,'head')
    strand('Párpado',[(s*.031,-.149,1.674),(s*.050,-.157,1.709),(s*.086,-.155,1.717),(s*.124,-.141,1.689)],.0055,skin)
    strand('Ceja',[(s*.035,-.147,1.739),(s*.075,-.148,1.753),(s*.125,-.126,1.738)],.009,hair)
    # Soft rectangular acetate frames.
    cx=s*.079
    pts=[]
    for i in range(49):
        a=i*math.tau/48;c=math.cos(a);v=math.sin(a)
        pts.append((cx+.066*math.copysign(abs(c)**.65,c),-.178,1.673+.056*math.copysign(abs(v)**.65,v)))
    tube('Montura',pts,.006,black,'head')
    strand('Patilla',[(s*.145,-.175,1.69),(s*.186,-.075,1.69),(s*.187,.008,1.66)],.005,black)
strand('Puente',[(-.014,-.18,1.69),(0,-.186,1.698),(.014,-.18,1.69)],.005,black)
ell('Nariz',(0,-.154,1.613),(.031,.035,.035),skin,'head')
ell('Labio inferior',(0,-.131,1.548),(.037,.012,.011),lip,'head')
strand('Sonrisa',[(-.047,-.126,1.565),(-.024,-.142,1.555),(0,-.146,1.553),(.025,-.14,1.558),(.047,-.122,1.573)],.0035,lip)

# Sculpted swept locks, with tapered flowing strands rather than a row of balls.
ell('Casco cabello',(0,.04,1.79),(.184,.135,.085),hair,'head')
for i in range(6):
    y=.09-i*.033
    strand('Mechón peinado '+str(i),[(.15,y,1.78),(.09,y-.014,1.86),(-.045,y-.025,1.91),(-.14,y-.028,1.84),(-.17,y-.035,1.76)],.032)
    strand('Línea cabello '+str(i),[(.14,y-.012,1.79),(.07,y-.030,1.884),(-.05,y-.042,1.925),(-.144,y-.044,1.84)],.0025,hairlight)
for s in [-1,1]:
    strand('Patilla cabello',[(s*.155,.065,1.80),(s*.18,.008,1.75),(s*.169,-.025,1.66)],.018)

ell('Cadera',(0,0,.875),(.174,.12,.13),denim,'hips')
for s,label in [(-1,'L'),(1,'R')]:
    sleeve=shell('Manga continua '+label,[(.945,.056,.063,0),(1.0,.066,.072,0),(1.11,.073,.079,0),(1.22,.078,.09,0),(1.34,.081,.092,0),(1.39,.045,.062,0)],navy,'upper_arm.'+label)
    for v in sleeve.data.vertices:v.co.x+=s*(.31-(v.co.z-.945)*.12)
    lower=sleeve.vertex_groups.new(name='forearm.'+label)
    for v in sleeve.data.vertices:
        weight=max(0,min(1,(1.20-v.co.z)/.17));lower.add([v.index],weight,'REPLACE');sleeve.vertex_groups['upper_arm.'+label].add([v.index],1-weight,'REPLACE')
    ell('Puño '+label,(s*.31,-.006,.948),(.062,.069,.044),rib,'forearm.'+label)
    ell('Palma '+label,(s*.31,-.01,.885),(.048,.033,.063),skin,'hand.'+label)
    for f in range(4):ell('Dedo '+label,(s*(.282+f*.018),-.012,.838),(.010,.022,.035),skin,'hand.'+label)
    ell('Pulgar '+label,(s*.264,-.029,.891),(.018,.022,.032),skin,'hand.'+label)
    leg=shell('Pantalón continuo '+label,[(.105,.064,.067,0),(.16,.072,.076,0),(.32,.073,.081,0),(.45,.078,.086,-.008),(.52,.083,.092,0),(.70,.095,.108,0),(.88,.09,.11,0)],denim,'thigh.'+label)
    for v in leg.data.vertices:v.co.x+=s*.105
    lower=leg.vertex_groups.new(name='shin.'+label)
    for v in leg.data.vertices:
        weight=max(0,min(1,(.54-v.co.z)/.16));lower.add([v.index],weight,'REPLACE');leg.vertex_groups['thigh.'+label].add([v.index],1-weight,'REPLACE')
    box('Zapatilla '+label,(s*.105,-.065,.078),(.157,.28,.127),shoe,'foot.'+label,.045)
    box('Puntera '+label,(s*.105,-.167,.071),(.153,.09,.08),white,'foot.'+label,.03)
    box('Suela '+label,(s*.105,-.065,.024),(.164,.29,.038),white,'foot.'+label,.012)
    for y in [-.115,-.08,-.045,-.01]:strand('Cordones',[(s*.105-.045,y,.135),(s*.105,y-.008,.145),(s*.105+.045,y,.135)],.004,white,'foot.'+label)

# Art-direction refinement: asymmetric hair, integrated facial volumes and fabric folds.
def remove_parts(prefixes):
    for obj in list(parts):
        if any(obj.name.startswith(p) for p in prefixes):
            parts.remove(obj);bpy.data.objects.remove(obj,do_unlink=True)

def gauss(value,center,width):return math.exp(-((value-center)/width)**2)

face=next(o for o in parts if o.name=='Rostro')
for v in face.data.vertices:
    x,y,z=v.co
    front=max(0,min(1,-y/.08))
    # Cheeks and muzzle belong to the face surface, avoiding pasted-on balls.
    v.co.y-=front*(.017*gauss(abs(x),.103,.052)*gauss(z,1.588,.055)+.015*gauss(x,0,.065)*gauss(z,1.555,.034))
    v.co.x*=1+.035*gauss(z,1.60,.07)

remove_parts(['Labio inferior','Sonrisa','Nariz','Ceja','Casco cabello','Mechón peinado','Línea cabello'])
ell('Puente nasal',(0,-.143,1.643),(.019,.025,.040),skin,'head')
ell('Punta nasal',(0,-.164,1.620),(.027,.027,.022),skin,'head')
for s in [-1,1]:
    ell('Aleta nariz',(s*.020,-.154,1.612),(.012,.016,.011),skin,'head')
    strand('Ceja expresiva',[(s*.032,-.151,1.744),(s*.059,-.158,1.758),(s*.091,-.146,1.759),(s*.129,-.126,1.744)],.010,hair)
strand('Sonrisa cálida',[(-.053,-.127,1.570),(-.030,-.149,1.557),(0,-.159,1.552),(.030,-.149,1.557),(.053,-.127,1.575)],.0028,lip)
strand('Labio suave',[(-.026,-.147,1.549),(0,-.155,1.545),(.027,-.146,1.551)],.004,skin)

def lock(name,points,width,depth):
    # Smooth tapered ribbon volumes, not parallel cylindrical tubes.
    coords=[Vector(p) for p in points];verts=[];faces=[];steps=28;around=12
    for i in range(steps+1):
        t=i/steps
        p=(1-t)**3*coords[0]+3*(1-t)**2*t*coords[1]+3*(1-t)*t*t*coords[2]+t**3*coords[3]
        tangent=(3*(1-t)**2*(coords[1]-coords[0])+6*(1-t)*t*(coords[2]-coords[1])+3*t*t*(coords[3]-coords[2])).normalized()
        axis=tangent.cross(Vector((0,1,0))).normalized();other=tangent.cross(axis).normalized()
        taper=max(.015,math.sin(math.pi*(.12+.88*t))**.65)*(1-.5*t)
        for j in range(around):
            a=j*math.tau/around;v=p+taper*(axis*math.cos(a)*width+other*math.sin(a)*depth);verts.append(tuple(v))
    for i in range(steps):
        for j in range(around):a=i*around+j;b=i*around+(j+1)%around;faces.append((a,b,b+around,a+around))
    faces.extend([tuple(reversed(range(around))),tuple(steps*around+i for i in range(around))])
    data=bpy.data.meshes.new(name);data.from_pydata(verts,[],faces);data.update()
    obj=bpy.data.objects.new(name,data);bpy.context.collection.objects.link(obj);finish(obj,name,hair,'head')

ell('Cabello nuca',(0,.055,1.765),(.183,.127,.105),hair,'head')
paths=[
    ((.145,.08,1.77),(.18,-.01,1.90),(-.04,-.06,1.99),(-.145,-.10,1.82)),
    ((.13,.115,1.78),(.02,.09,1.96),(-.20,.025,1.94),(-.17,-.035,1.78)),
    ((.12,.025,1.79),(.09,-.09,1.94),(-.09,-.17,1.95),(-.175,-.13,1.75)),
    ((.15,-.015,1.77),(.12,-.14,1.88),(-.035,-.20,1.90),(-.10,-.16,1.79)),
    ((.11,.14,1.78),(-.05,.19,1.92),(-.17,.12,1.91),(-.185,.03,1.76)),
    ((-.03,.12,1.82),(-.13,.10,1.98),(-.23,.015,1.86),(-.19,-.04,1.73)),
    ((.16,.09,1.77),(.23,.04,1.87),(.20,-.06,1.82),(.16,-.075,1.74)),
]
for i,p in enumerate(paths):lock('Mechón orgánico '+str(i),p,.045 if i<4 else .033,.024)

# Fold geometry is exported to GLB and remains visible in the office renderer.
for obj in parts:
    if obj.name.startswith('Manga continua'):
        s=-1 if obj.name.endswith('L') else 1
        for v in obj.data.vertices:
            x,y,z=v.co;cx=s*(.31-(z-.945)*.12);a=math.atan2(y,x-cx)
            amount=.006*math.sin((z-1.05)*65+a*1.5)*gauss(z,1.06,.11)+.004*math.sin(z*94+a)*gauss(z,.98,.055)
            v.co.x+=math.cos(a)*amount;v.co.y+=math.sin(a)*amount
    if obj.name.startswith('Pantalón continuo'):
        s=-1 if obj.name.endswith('L') else 1
        for v in obj.data.vertices:
            x,y,z=v.co;a=math.atan2(y,x-s*.105)
            amount=.005*math.sin(z*91+a*1.7)*gauss(z,.18,.07)+.0035*math.sin(z*66+a*1.2)*gauss(z,.47,.085)
            v.co.x+=math.cos(a)*amount;v.co.y+=math.sin(a)*amount
    if obj.name=='Sudadera':
        for v in obj.data.vertices:
            x,y,z=v.co;a=math.atan2(y,x)
            amount=.004*math.sin(a*7+z*16)*gauss(z,.98,.08)+.003*math.sin(a*6)*gauss(z,1.16,.2)
            v.co.x+=math.cos(a)*amount;v.co.y+=math.sin(a)*amount

# Restrained material roughness; avoid shiny plastic skin and hair.
hair.node_tree.nodes.get('Principled BSDF').inputs['Roughness'].default_value=.48
skin.node_tree.nodes.get('Principled BSDF').inputs['Base Color'].default_value=(.62,.29,.145,1)
skin.node_tree.nodes.get('Principled BSDF').inputs['Subsurface Weight'].default_value=.06
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Medium High Contrast'

tail=base[base.index('# Props are part'):]
tail=tail.replace("'Agente de oficina · Teal'","'Agente · Sudadera azul (muestra)'")
tail=tail.replace("'nagaira-office-agent/'+out.name","'nagaira-office-agent-styled/'+out.name")
tail=tail.replace("'tools/asset-production/office_agent.py'","'tools/asset-production/office_agent_styled.py'")
tail=tail.replace("(.78,.81,.82)","(.88,.88,.88)")
tail=tail.replace("(2.6,-4.3,2.3)","(1.8,-5.3,2.05)")
tail=tail.replace('scene.cycles.samples=32','scene.cycles.samples=64;scene.cycles.use_denoising=True')
exec(tail)
