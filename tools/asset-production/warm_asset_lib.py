import bpy
import math
import os
import sys
from mathutils import Vector

args = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else []
output = os.path.abspath(args[0] if args else 'assets/drafts/nagaira-warm/v1')
os.makedirs(output, exist_ok=True)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1

def material(name, color, roughness=.5, metal=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = m.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = roughness
    bsdf.inputs['Metallic'].default_value = metal
    return m

def texture_material(name, fabric=False):
    import numpy as np
    n = 1024
    x, y = np.meshgrid(np.arange(n)/n, np.arange(n)/n)
    rng = np.random.default_rng(74 if fabric else 19)
    noise = rng.random((n,n))-.5
    if fabric:
        weave = .045*np.sin(x*math.tau*256)*np.sin(y*math.tau*256)+noise*.05
        colors = np.stack([.52+weave,.50+weave,.46+weave],axis=-1)
    else:
        drift = .8*np.sin(x*math.tau*2)+.35*np.sin(x*math.tau*5)
        grain = .027*np.sin(y*math.tau*96+drift*3)+.016*np.sin(y*math.tau*233+drift*7)
        bands = .04*np.sin(y*math.tau*5+.4*np.sin(x*math.tau))+noise*.017
        colors = np.stack([.64+grain+bands,.42+grain+bands*.8,.22+grain*.65+bands*.5],axis=-1)
    rgba = np.ones((n,n,4),dtype=np.float32)
    rgba[:,:,:3]=np.clip(colors,0,1)
    image = bpy.data.images.new(name+' base color',width=n,height=n)
    image.pixels.foreach_set(rgba.ravel())
    image.filepath_raw=os.path.join(output, name+'.png')
    image.file_format='PNG'
    image.save()
    image.pack()
    m=material(name,(.5,.5,.5),.83 if fabric else .38)
    nodes=m.node_tree.nodes
    tex=nodes.new('ShaderNodeTexImage');tex.image=image
    m.node_tree.links.new(tex.outputs['Color'],nodes.get('Principled BSDF').inputs['Base Color'])
    return m

oak=texture_material('roble-claro')
fabric=texture_material('tejido-piedra',True)
steel=material('Acero grafito satinado',(.035,.042,.043),.32,.55)
plastic=material('Polimero grafito',(.045,.05,.052),.58)
rubber=material('Goma de ruedas',(.018,.021,.023),.8)
chrome=material('Acero de mecanismos',(.29,.32,.34),.23,.8)
thread=material('Costura tono piedra',(.37,.35,.31),.85)
grommet=material('Pasacables',(.022,.025,.027),.46)

def finish(obj,name,mat):
    obj.name=name
    obj.data.materials.append(mat)
    if obj.type=='MESH':
        for p in obj.data.polygons:p.use_smooth=True
    return obj

def box(name,loc,size,mat,bevel=.01):
    bpy.ops.mesh.primitive_cube_add(size=1,location=loc)
    obj=finish(bpy.context.object,name,mat)
    obj.dimensions=size
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        mod=obj.modifiers.new('Bordes mecanizados','BEVEL');mod.width=bevel;mod.segments=4
        bpy.context.view_layer.objects.active=obj
        bpy.ops.object.modifier_apply(modifier=mod.name)
    mod=obj.modifiers.new('Normales de superficie','WEIGHTED_NORMAL');mod.keep_sharp=True
    return obj

def cylinder(name,a,b,r,mat,r2=None,vertices=32):
    a,b=Vector(a),Vector(b);d=b-a
    bpy.ops.mesh.primitive_cone_add(vertices=vertices,radius1=r,radius2=r if r2 is None else r2,depth=d.length,location=(a+b)/2)
    obj=finish(bpy.context.object,name,mat)
    obj.rotation_euler=d.to_track_quat('Z','Y').to_euler()
    mod=obj.modifiers.new('Cantos suaves','BEVEL');mod.width=min(.004,r*.15);mod.segments=3
    obj.modifiers.new('Normales','WEIGHTED_NORMAL')
    return obj

def tube(name,points,r,mat):
    curve=bpy.data.curves.new(name,'CURVE');curve.dimensions='3D';curve.resolution_u=16
    curve.bevel_depth=r;curve.bevel_resolution=3
    spline=curve.splines.new('BEZIER');spline.bezier_points.add(len(points)-1)
    for p,co in zip(spline.bezier_points,points):
        p.co=co;p.handle_left_type='AUTO';p.handle_right_type='AUTO'
    obj=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(obj);obj.data.materials.append(mat)
    return obj

def cushion(name,loc,scale,mat,exponent=3.3):
    vertices=[];faces=[];u_count=64;v_count=32
    def power(x,p):return math.copysign(abs(x)**p,x)
    for j in range(v_count+1):
        v=-math.pi/2+math.pi*j/v_count
        for i in range(u_count):
            u=math.tau*i/u_count
            vertices.append((loc[0]+scale[0]*power(math.cos(v),2/exponent)*power(math.cos(u),2/exponent),loc[1]+scale[1]*power(math.cos(v),2/exponent)*power(math.sin(u),2/exponent),loc[2]+scale[2]*power(math.sin(v),2/exponent)))
    for j in range(v_count):
        for i in range(u_count):
            a=j*u_count+i;b=j*u_count+(i+1)%u_count
            faces.append((a,b,b+u_count,a+u_count))
    mesh=bpy.data.meshes.new(name);mesh.from_pydata(vertices,[],faces);mesh.update()
    obj=bpy.data.objects.new(name,mesh);bpy.context.collection.objects.link(obj);finish(obj,name,mat)
    uv=mesh.uv_layers.new(name='UVMap')
    for p in mesh.polygons:
        for k in p.loop_indices:
            co=mesh.vertices[mesh.loops[k].vertex_index].co
            uv.data[k].uv=((co.x-loc[0])/(scale[0]*2)+.5,(co.z-loc[2])/(scale[2]*2)+.5 if scale[2]>scale[1] else (co.y-loc[1])/(scale[1]*2)+.5)
    return obj

def begin_collection(name):
    c=bpy.data.collections.new(name);scene.collection.children.link(c)
    layer=bpy.context.view_layer.layer_collection.children[c.name]
    bpy.context.view_layer.active_layer_collection=layer
    return c

def export(collection,filename):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in collection.objects:obj.select_set(True)
    bpy.ops.export_scene.gltf(filepath=os.path.join(output,filename),export_format='GLB',use_selection=True,export_apply=True,export_yup=True,export_materials='EXPORT',export_extras=False,export_cameras=False,export_lights=False)

