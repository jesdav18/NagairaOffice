"""Original articulated office character. Blender 4.5, meters, reusable named clips.
Run with --background --python office_agent.py -- assets/drafts/office-agent/v1
Never overwrites a published resource: package identity is tied to output version.
"""
import bpy, math, json, hashlib, uuid, sys
from pathlib import Path
from mathutils import Vector

out = Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(parents=True, exist_ok=True)
bpy.ops.object.select_all(action='SELECT'); bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.render.fps = 24
scene.unit_settings.system = 'METRIC'
def mat(name, rgb, rough=.65):
    m=bpy.data.materials.new(name); m.diffuse_color=(*rgb,1); m.use_nodes=True
    p=m.node_tree.nodes.get('Principled BSDF'); p.inputs['Base Color'].default_value=(*rgb,1); p.inputs['Roughness'].default_value=rough
    return m
skin=mat('Piel cálida',(.57,.30,.15)); teal=mat('Camisa petróleo',(.025,.15,.145))
white=mat('Algodón marfil',(.82,.80,.72)); pants=mat('Pantalón grafito',(.065,.075,.083))
hair=mat('Cabello castaño',(.035,.021,.015)); black=mat('Montura y pupilas',(.012,.019,.021),.35)
eye=mat('Blanco ojos',(.92,.91,.85)); iris=mat('Iris avellana',(.20,.095,.032),.3)
cup=mat('Taza cerámica',(.84,.78,.65),.25); food=mat('Comida',(.55,.21,.05))
parts=[]
def finish(obj,name,material,bone):
    obj.name=name; obj.data.materials.append(material)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    for p in obj.data.polygons:p.use_smooth=True
    group=obj.vertex_groups.new(name=bone);group.add(list(range(len(obj.data.vertices))),1,'REPLACE');parts.append(obj)
    return obj
def ell(name,pos,size,m,bone='spine'):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=24,ring_count=12,location=pos)
    o=bpy.context.object;o.scale=size;return finish(o,name,m,bone)
def box(name,pos,size,m,bone='spine',bevel=.025):
    bpy.ops.mesh.primitive_cube_add(size=1,location=pos);o=bpy.context.object;o.scale=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    mod=o.modifiers.new('Bordes suaves','BEVEL');mod.width=bevel;mod.segments=3
    bpy.ops.object.modifier_apply(modifier=mod.name);return finish(o,name,m,bone)
def tube(name,points,r,m,bone):
    c=bpy.data.curves.new(name,'CURVE');c.dimensions='3D';c.bevel_depth=r;c.bevel_resolution=2
    s=c.splines.new('POLY');s.points.add(len(points)-1)
    for p,co in zip(s.points,points):p.co=(*co,1)
    o=bpy.data.objects.new(name,c);bpy.context.collection.objects.link(o);bpy.context.view_layer.objects.active=o
    o.select_set(True);bpy.ops.object.convert(target='MESH');finish(o,name,m,bone);o.select_set(False);return o
# Front is Blender -Y (glTF +Z); feet are grounded at z=0.
ell('Cadera',(0,0,.88),(.19,.115,.145),pants,'hips')
ell('Torso camisa',(0,0,1.16),(.24,.135,.30),teal)
box('Camiseta visible',(0,-.129,1.20),(.13,.018,.36),white,bevel=.02)
for x in [-.075,.075]:
    o=box('Solapa',(x,-.138,1.36),(.07,.02,.13),teal,bevel=.01);o.rotation_euler[1]=-.28 if x>0 else .28
for z in [1.03,1.12,1.21]:ell('Botón',(.087,-.142,z),(.008,.006,.008),black)
ell('Cuello',(0,0,1.45),(.075,.07,.10),skin,'head')
ell('Cabeza',(0,-.006,1.65),(.195,.155,.23),skin,'head')
ell('Mentón',(0,-.04,1.50),(.12,.10,.065),skin,'head')
for s in [-1,1]:
    ell('Oreja',(s*.19,0,1.63),(.038,.026,.060),skin,'head')
    ell('Ojo',(s*.077,-.147,1.67),(.052,.023,.058),eye,'head')
    ell('Iris',(s*.077,-.168,1.668),(.024,.010,.033),iris,'head')
    ell('Pupila',(s*.077,-.177,1.668),(.012,.006,.021),black,'head')
    ell('Brillo ojo',(s*.077-.006,-.182,1.68),(.005,.003,.007),eye,'head')
    tube('Ceja',[(s*.035,-.155,1.748),(s*.075,-.16,1.762),(s*.12,-.145,1.75)],.009,hair,'head')
    cx=s*.08
    pts=[(cx+math.cos(a)*.068,-.185,1.67+math.sin(a)*.074) for a in [i*math.tau/32 for i in range(33)]]
    tube('Lentes',pts,.006,black,'head')
    tube('Patilla',[(s*.148,-.18,1.68),(s*.192,-.04,1.68),(s*.19,.01,1.65)],.005,black,'head')
tube('Puente lentes',[(-.015,-.185,1.68),(0,-.191,1.69),(.015,-.185,1.68)],.005,black,'head')
ell('Nariz',(0,-.16,1.61),(.035,.041,.049),skin,'head')
tube('Sonrisa',[(-.047,-.144,1.55),(0,-.159,1.542),(.047,-.144,1.55)],.0035,hair,'head')
ell('Cabello base',(0,.015,1.80),(.196,.15,.12),hair,'head')
for i,(x,y,z) in enumerate([(-.15,-.06,1.81),(-.09,-.10,1.86),(-.02,-.10,1.88),(.06,-.08,1.88),(.13,-.04,1.84)]):
    o=ell('Mechón '+str(i),(x,y,z),(.075,.085,.060),hair,'head');o.rotation_euler[1]=-.3
for s,label in [(-1,'L'),(1,'R')]:
    ell('Manga '+label,(s*.26,0,1.27),(.088,.10,.18),teal,'upper_arm.'+label)
    ell('Antebrazo '+label,(s*.30,-.008,1.04),(.059,.061,.15),skin,'forearm.'+label)
    ell('Mano '+label,(s*.31,-.01,.89),(.057,.038,.075),skin,'hand.'+label)
    for f in range(4):ell('Dedo '+label,(s*(.278+f*.019),-.013,.839),(.011,.023,.044),skin,'hand.'+label)
    ell('Pulgar '+label,(s*.255,-.022,.90),(.018,.024,.038),skin,'hand.'+label)
    ell('Muslo '+label,(s*.105,0,.67),(.095,.10,.235),pants,'thigh.'+label)
    ell('Pierna '+label,(s*.105,0,.29),(.072,.075,.22),pants,'shin.'+label)
    box('Zapatilla '+label,(s*.105,-.065,.075),(.16,.29,.13),white,'foot.'+label,.05)
    box('Suela '+label,(s*.105,-.065,.025),(.165,.295,.035),white,'foot.'+label,.014)
    for y in [-.09,-.055,-.02]:tube('Cordón',[(s*.105-.05,y,.139),(s*.105+.05,y,.139)],.004,white,'foot.'+label)
# Props are part of the rig, revealed only by the corresponding animation.
ell('Taza',(.34,-.03,.92),(.047,.047,.062),cup,'prop.cup')
tube('Asa taza',[(.39+math.sin(i*math.tau/24)*.024,-.03,.93+math.cos(i*math.tau/24)*.033) for i in range(25)],.008,cup,'prop.cup')
ell('Bocado',(.32,-.04,.93),(.045,.035,.025),food,'prop.food')
box('Control consola',(0,-.33,1.0),(.20,.10,.048),black,'prop.game',.025)
for x in [-.05,.05]:ell('Stick control',(x,-.34,1.027),(.015,.015,.01),pants,'prop.game')
# Rigid-weighted articulated skeleton; reusable animations use stable semantic names.
bpy.ops.object.select_all(action='DESELECT')
arm=bpy.data.armatures.new('OfficeAgentRig');rig=bpy.data.objects.new('OfficeAgent',arm);bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
def bone(name,h,t,parent=None):
    b=arm.edit_bones.new(name);b.head=h;b.tail=t
    if parent:b.parent=arm.edit_bones[parent]
bone('root',(0,0,0),(0,0,.15));bone('hips',(0,0,.88),(0,0,1),'root');bone('spine',(0,0,1),(0,0,1.4),'hips');bone('head',(0,0,1.4),(0,0,1.85),'spine')
for s,l in [(-1,'L'),(1,'R')]:
    bone('upper_arm.'+l,(s*.23,0,1.37),(s*.30,0,1.12),'spine');bone('forearm.'+l,(s*.30,0,1.12),(s*.31,0,.94),'upper_arm.'+l);bone('hand.'+l,(s*.31,0,.94),(s*.31,0,.84),'forearm.'+l)
    bone('thigh.'+l,(s*.105,0,.88),(s*.105,0,.46),'hips');bone('shin.'+l,(s*.105,0,.46),(s*.105,0,.10),'thigh.'+l);bone('foot.'+l,(s*.105,0,.10),(s*.105,-.18,.10),'shin.'+l)
bone('prop.cup',(.34,-.03,.92),(.34,-.03,.97),'hand.R');bone('prop.food',(.32,-.04,.93),(.32,-.04,.98),'hand.R');bone('prop.game',(0,-.33,1),(0,-.33,1.05),'spine')
bpy.ops.object.mode_set(mode='OBJECT');rig.select_set(False)
for obj in parts:obj.select_set(True)
bpy.context.view_layer.objects.active=parts[0];bpy.ops.object.join();mesh=bpy.context.object;mesh.name='Agente oficina'
mod=mesh.modifiers.new('Esqueleto','ARMATURE');mod.object=rig;mesh.parent=rig
for b in rig.pose.bones:b.rotation_mode='XYZ'
def pose(name,phase):
    for b in rig.pose.bones:b.rotation_euler=(0,0,0);b.location=(0,0,0);b.scale=(1,1,1)
    for n in ['prop.cup','prop.food','prop.game']:rig.pose.bones[n].scale=(.001,)*3
    def rot(n,x=0,y=0,z=0):rig.pose.bones[n].rotation_euler=(x,y,z)
    wave=math.sin(phase*math.tau)
    seated=name in ['work','rest','watch_tv','play','sit','stand','eat_seated']
    amount=phase if name=='sit' else 1-phase if name=='stand' else 1
    if seated:
        rig.pose.bones['hips'].location.y=-.38*amount
        for l in ['L','R']:rot('thigh.'+l,-math.pi/2*amount);rot('shin.'+l,math.pi/2*amount)
    rot('head',0,0,.025*wave)
    if name=='walk':
        for s,l in [(-1,'L'),(1,'R')]:
            rot('thigh.'+l,s*.42*wave);rot('shin.'+l,max(0,-s*wave)*.5);rot('upper_arm.'+l,-s*.26*wave)
    if name in ['work','play']:
        for s,l in [(-1,'L'),(1,'R')]:rot('upper_arm.'+l,-.35);rot('forearm.'+l,-1.15+s*.045*wave)
    if name=='play':rig.pose.bones['prop.game'].scale=(1,)*3
    if name in ['drink','carry_cup','prepare_coffee']:
        rot('upper_arm.R',-.3 if name!='drink' else -.65);rot('forearm.R',-1.1 if name!='drink' else -1.9-.12*wave);rig.pose.bones['prop.cup'].scale=(1,)*3
    if name in ['eat','eat_seated']:
        rot('upper_arm.R',-.6);rot('forearm.R',-1.7-.25*wave);rig.pose.bones['prop.food'].scale=(1,)*3
    if name in ['reach','door','microwave','collect']:
        rot('upper_arm.R',-1.1*(.75+.25*wave));rot('forearm.R',-.35)
    if name in ['greet','celebrate']:
        rot('upper_arm.R',-2.3,0,-.25);rot('forearm.R',-.3,0,.15*wave)
    if name in ['think','error']:rot('head',.12,0,.10*wave);rot('forearm.R',-1.8);rot('upper_arm.R',-.7)
    if name=='rest':rot('head',.15);rot('spine',.12)
    if name=='idle':rot('spine',.012*wave)
clips=['idle','walk','sit','stand','work','prepare_coffee','carry_cup','drink','collect','microwave','eat','eat_seated','rest','watch_tv','play','door','reach','greet','think','celebrate','error']
rig.animation_data_create()
for name in clips:
    action=bpy.data.actions.new(name);rig.animation_data.action=action
    frames=24 if name in ['walk','sit','stand'] else 48
    for f in range(0,frames+1,3):
        pose(name,f/frames)
        for b in rig.pose.bones:
            for prop in ['rotation_euler','location','scale']:b.keyframe_insert(data_path=prop,frame=f+1)
    track=rig.animation_data.nla_tracks.new();track.name=name;track.strips.new(name,1,action)
    track.mute=True
rig.animation_data.action=None;pose('idle',0)
# Export named actions rather than scene/studio objects.
bpy.ops.object.select_all(action='DESELECT');rig.select_set(True);mesh.select_set(True);bpy.context.view_layer.objects.active=rig
file=out/'office-agent.glb'
bpy.ops.export_scene.gltf(filepath=str(file),export_format='GLB',use_selection=True,export_animations=True,export_animation_mode='ACTIONS',export_force_sampling=True,export_frame_range=False,export_def_bones=False)
entry={'name':'Agente de oficina · Teal','category':'Personajes','type':'PERSONAJE','uri':file.name,'pivot':[0,0,0],'sha256':hashlib.sha256(file.read_bytes()).hexdigest(),'catalogVersionId':str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira-office-agent/'+out.name)),'author':'Nagaira · modelo original procedural','source':'tools/asset-production/office_agent.py','license':'Original del proyecto Nagaira Office'}
(out/'catalog-package.json').write_text(json.dumps({'resources':[entry]},ensure_ascii=False,indent=2),encoding='utf-8')
# Inspection render of the actual exported source, not a generated illustration.
rig.animation_data.action=None
for track in rig.animation_data.nla_tracks:track.mute=True
pose('idle',0)
bpy.ops.mesh.primitive_plane_add(size=200);plane=bpy.context.object;plane.data.materials.append(mat('Fondo',(.78,.81,.82)))
scene.world.color=(.4,.4,.4)
for pos,power,size in [((3,-4,5),450,4),((-3,-1,3),220,3),((1,3,4),350,3)]:
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.shape='DISK';o.data.size=size;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.object.camera_add(location=(2.6,-4.3,2.3));camera=bpy.context.object;camera.rotation_euler=(Vector((0,0,.98))-camera.location).to_track_quat('-Z','Y').to_euler();camera.data.type='ORTHO';camera.data.ortho_scale=2.45;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=32;scene.render.resolution_x=720;scene.render.resolution_y=850;scene.render.resolution_percentage=100
scene.render.filepath=str(out/'preview.png');bpy.ops.wm.save_as_mainfile(filepath=str(out/'office-agent.blend'));bpy.ops.render.render(write_still=True)
print('OFFICE_AGENT_PACKAGE',str(out))
