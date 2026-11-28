"""Render an editable, tightly composed brand sign from vector text."""
import bpy,sys,json,hashlib,uuid
from pathlib import Path
from mathutils import Vector
out=Path(sys.argv[sys.argv.index('--')+1]).resolve();out.mkdir(parents=True,exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
font=bpy.data.fonts.load('C:/Windows/Fonts/arialbd.ttf')
def lettering(name,value,x,y,size,color):
    curve=bpy.data.curves.new(name,'FONT');curve.body=value;curve.size=size;curve.font=font
    obj=bpy.data.objects.new(name,curve);bpy.context.collection.objects.link(obj);obj.location=(x,y,0)
    mat=bpy.data.materials.new(name);mat.use_nodes=True
    nodes=mat.node_tree.nodes;nodes.clear();em=nodes.new('ShaderNodeEmission');em.inputs[0].default_value=(*color,1)
    output=nodes.new('ShaderNodeOutputMaterial');mat.node_tree.links.new(em.outputs[0],output.inputs[0]);obj.data.materials.append(mat)
lettering('Símbolo editable','</>',-1.75,-.18,.72,(.83,.065,.025))
lettering('Nombre editable','Nagaira',-.40,.13,.63,(.018,.027,.034))
lettering('Code editable','Code',-.40,-.39,.62,(.83,.065,.025))
lettering('Descriptor editable','Ideas · Código · Soluciones',-1.23,-.66,.17,(.035,.045,.05))
scene=bpy.context.scene
bpy.ops.object.camera_add(location=(0,0,5));camera=bpy.context.object;camera.data.type='ORTHO';camera.data.ortho_scale=3.9;scene.camera=camera
scene.render.engine='BLENDER_EEVEE_NEXT';scene.render.resolution_x=1560;scene.render.resolution_y=632;scene.render.resolution_percentage=100
scene.render.film_transparent=True;scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA';scene.view_settings.view_transform='Standard'
file='marca-estudio-calido-v2.png';scene.render.filepath=str(out/file)
bpy.ops.wm.save_as_mainfile(filepath=str(out/'marca-editable.blend'));bpy.ops.render.render(write_still=True)
entry=dict(id=file,uri=file,name='Logo Nagaira Code · composición compacta',category='Identidad',type='FOTO',scope='GLOBAL',pivot=[0,0,0],sha256=hashlib.sha256((out/file).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:brand-sign:'+file)),license='Identidad de Nagaira Office.',author='Nagaira Office',source='tools/asset-production/office_brand_sign.py')
(out/'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=[entry]),ensure_ascii=False,indent=2),encoding='utf8')
