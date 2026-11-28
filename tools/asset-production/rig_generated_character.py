"""Locally rig the approved Meshy draft using Nagaira's semantic animation contract.
No external generation, credits, catalogue publication or database writes.
"""
import bpy, math, sys, json, hashlib, uuid
from pathlib import Path
from mathutils import Vector
args=sys.argv[sys.argv.index('--')+1:];source=Path(args[0]).resolve();out=Path(args[1]).resolve();out.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(source))
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
for obj in meshes:
    matrix=obj.matrix_world.copy();obj.parent=None;obj.matrix_world=matrix
bpy.ops.object.select_all(action='DESELECT')
for o in meshes:o.select_set(True)
bpy.context.view_layer.objects.active=meshes[0];bpy.ops.object.join();mesh=bpy.context.object
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
mesh.name='Agente sudadera azul'
for p in mesh.data.polygons:p.use_smooth=True
bpy.ops.object.select_all(action='DESELECT')
arm=bpy.data.armatures.new('NagairaCharacterRig');rig=bpy.data.objects.new('OfficeAgent',arm);bpy.context.collection.objects.link(rig)
bpy.context.view_layer.objects.active=rig;rig.select_set(True);bpy.ops.object.mode_set(mode='EDIT')
def bone(name,h,t,parent=None,deform=True):
    b=arm.edit_bones.new(name);b.head=h;b.tail=t;b.use_deform=deform
    if parent:b.parent=arm.edit_bones[parent]
bone('root',(0,0,0),(0,0,.15),deform=False)
bone('hips',(0,0,.96),(0,0,1.08),'root')
bone('spine',(0,0,1.08),(0,0,1.48),'hips')
bone('head',(0,0,1.48),(0,0,1.85),'spine')
for s,l in [(-1,'L'),(1,'R')]:
    bone('upper_arm.'+l,(s*.19,0,1.46),(s*.295,0,1.23),'spine')
    bone('forearm.'+l,(s*.295,0,1.23),(s*.395,-.005,1.005),'upper_arm.'+l)
    bone('hand.'+l,(s*.395,-.005,1.005),(s*.416,-.025,.88),'forearm.'+l)
    bone('thigh.'+l,(s*.10,0,.96),(s*.11,-.015,.53),'hips')
    bone('shin.'+l,(s*.11,-.015,.53),(s*.11,0,.12),'thigh.'+l)
    bone('foot.'+l,(s*.11,0,.12),(s*.11,-.18,.08),'shin.'+l)
bone('prop.cup',(.40,-.03,.94),(.40,-.03,.99),'hand.R',False)
bone('prop.food',(.40,-.04,.94),(.40,-.04,.99),'hand.R',False)
bone('prop.game',(0,-.33,1),(0,-.33,1.05),'spine',False)
bpy.ops.object.mode_set(mode='OBJECT')
mesh.select_set(True);bpy.context.view_layer.objects.active=rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
if not mesh.vertex_groups:raise RuntimeError('Automatic skinning produced no vertex groups')
unweighted=[v.index for v in mesh.data.vertices if sum(g.weight for g in v.groups)<.001]
if unweighted:
    # Generated meshes contain detached eye/glasses islands which defeat Blender's
    # heat solver. Use anatomical regions with smooth joint transitions instead.
    mesh.vertex_groups.clear()
    groups={b.name:mesh.vertex_groups.new(name=b.name) for b in rig.data.bones if b.use_deform}
    def smooth(a,b,x):
        t=max(0,min(1,(x-a)/(b-a)));return t*t*(3-2*t)
    for v in mesh.data.vertices:
        x,y,z=v.co;s='R' if x>=0 else 'L';ax=abs(x);weights={}
        armMask=smooth(.16,.22,ax) if z>1.35 else smooth(.18,.23,ax)
        if z>1.53:armMask=0
        if z<.65:armMask=0
        if armMask>0:
            wrist=1-smooth(.98,1.055,z);upper=smooth(1.18,1.29,z)
            weights['hand.'+s]=armMask*wrist
            weights['forearm.'+s]=armMask*(1-wrist)*(1-upper)
            weights['upper_arm.'+s]=armMask*(1-wrist)*upper
        body=1-armMask
        if z>=1.40:
            h=smooth(1.44,1.55,z);weights['head']=body*h;weights['spine']=body*(1-h)
        elif z>=.90:
            torso=smooth(.94,1.13,z);weights['spine']=body*torso;weights['hips']=body*(1-torso)
        else:
            hip=smooth(.80,.95,z);knee=smooth(.46,.60,z);ankle=smooth(.10,.20,z)
            weights['hips']=body*hip
            weights['thigh.'+s]=body*(1-hip)*knee
            weights['shin.'+s]=body*(1-hip)*(1-knee)*ankle
            weights['foot.'+s]=body*(1-hip)*(1-knee)*(1-ankle)
        for name,weight in weights.items():
            if weight>0:groups[name].add([v.index],weight,'REPLACE')
    unweighted=[v.index for v in mesh.data.vertices if sum(g.weight for g in v.groups)<.999]
    if unweighted:raise RuntimeError('Invalid normalized weights: '+str(len(unweighted)))
for b in rig.pose.bones:b.rotation_mode='XYZ'
for side in ['L','R']:
    name='hand.'+side;index=mesh.vertex_groups[name].index
    points=[v.co.copy() for v in mesh.data.vertices if any(g.group==index and g.weight>.9 for g in v.groups)]
    tips=sorted(points,key=lambda p:p.z)[:20]
    center=sum(tips,Vector())/len(tips)
    contact=rig.data.bones[name].matrix_local.inverted()@center
    rig.data.bones[name]['nagairaContactDirection']=list(contact.normalized())
    rig.data.bones[name]['nagairaContactDistance']=contact.length
base=Path(__file__).with_name('office_agent.py').read_text(encoding='utf-8')
animation=base[base.index('def pose(name,phase):'):base.index('# Export named actions')]
animation=animation.replace("-.38*amount","-.46*amount")
scene=bpy.context.scene;scene.render.fps=24
exec(animation)
# Preserve the food/controller props already used by the shared routines.
import bmesh
owned_actions=set(bpy.data.actions)
with bpy.data.libraries.load(str(Path('assets/drafts/office-agent/v1/office-agent.blend').resolve()),link=False) as (available,loaded):
    loaded.objects=['Agente oficina']
for action in list(bpy.data.actions):
    if action not in owned_actions:bpy.data.actions.remove(action)
props=loaded.objects[0]
bpy.context.collection.objects.link(props);props.name='Accesorios de actividades'
indices={g.index for g in props.vertex_groups if g.name.startswith('prop.')}
bm=bmesh.new();bm.from_mesh(props.data);deform=bm.verts.layers.deform.active
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not any(v[deform].get(i,0)>.5 for i in indices)],context='VERTS')
bm.to_mesh(props.data);bm.free();props.modifiers.clear();props.parent=rig
modifier=props.modifiers.new('Esqueleto','ARMATURE');modifier.object=rig
bpy.ops.object.select_all(action='DESELECT');mesh.select_set(True);rig.select_set(True);bpy.context.view_layer.objects.active=rig
props.select_set(True)
path=out/'office-agent.glb'
bpy.ops.export_scene.gltf(filepath=str(path),export_format='GLB',use_selection=True,export_animations=True,export_animation_mode='ACTIONS',export_force_sampling=True,export_frame_range=False,export_def_bones=False,export_extras=True)
entry={'name':'Agente · Sudadera azul','category':'Personajes','type':'PERSONAJE','uri':path.name,'pivot':[0,0,0],'sha256':hashlib.sha256(path.read_bytes()).hexdigest(),'catalogVersionId':str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira-meshy-navy/'+out.name)),'author':'Nagaira; Meshy 7.1 via Magnific; rig local','source':'tools/asset-production/rig_generated_character.py','license':'Generado para el proyecto con la cuenta Magnific del usuario'}
(out/'catalog-package.json').write_text(json.dumps({'resources':[entry]},ensure_ascii=False,indent=2),encoding='utf-8')
(out/'rig-report.json').write_text(json.dumps({'vertices':len(mesh.data.vertices),'unweightedVertices':len(unweighted),'bones':len(rig.data.bones),'clips':clips},indent=2),encoding='utf-8')
scene.render.engine='CYCLES';scene.cycles.samples=24;scene.cycles.use_denoising=True
scene.render.resolution_x=750;scene.render.resolution_y=850;scene.render.resolution_percentage=100
scene.world.use_nodes=True;scene.world.node_tree.nodes.get('Background').inputs[0].default_value=(.7,.7,.7,1);scene.world.node_tree.nodes.get('Background').inputs[1].default_value=.5
for pos,power,size in [((2,-4,5),420,4),((-3,-2,3),230,3),((1,3,4),320,3)]:
    bpy.ops.object.light_add(type='AREA',location=pos);o=bpy.context.object;o.data.energy=power;o.data.size=size;o.rotation_euler=(Vector((0,0,1))-o.location).to_track_quat('-Z','Y').to_euler()
bpy.ops.mesh.primitive_plane_add(size=200)
floor=bpy.context.object;m=bpy.data.materials.new('Studio');m.diffuse_color=(.8,.8,.8,1);floor.data.materials.append(m)
bpy.ops.object.camera_add(location=(2,-4,1.8));camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=2.4;camera.rotation_euler=(Vector((0,0,.95))-camera.location).to_track_quat('-Z','Y').to_euler();scene.camera=camera
for name,phase in [('idle',0),('walk',.25),('work',.5),('drink',.25)]:
    pose(name,phase);bpy.context.view_layer.update();scene.render.filepath=str(out/(name+'.png'));bpy.ops.render.render(write_still=True)
pose('idle',0);bpy.ops.wm.save_as_mainfile(filepath=str(out/'rigged.blend'))
print('RIGGED',out)
