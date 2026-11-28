"""New immutable door resources with mesh pictograms instead of lettering."""
import sys,json,hashlib,uuid
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from warm_asset_lib import *
ROOT=Path(__file__).resolve().parents[2]
bpy.ops.wm.open_mainfile(filepath=str(ROOT/'assets/drafts/nagaira-warm/lounge-services-v1/sala-y-servicios.blend'))
ivory=bpy.data.materials['Porcelana blanca']
entries=[]
for number,gender in [('01','hombre'),('02','mujer')]:
    c=next(c for c in bpy.data.collections if c.name.startswith('Puerta baño '+number))
    bpy.context.view_layer.active_layer_collection=bpy.context.view_layer.layer_collection.children[c.name]
    for o in list(c.objects):
        if o.name.startswith('WC') or o.name==number or o.name.startswith(number+'.'):
            bpy.data.objects.remove(o,do_unlink=True)
    cylinder('Cabeza pictograma',(0,-.050,1.79),(0,-.056,1.79),.021,ivory,vertices=48)
    if gender=='hombre':
        box('Torso pictograma',(0,-.054,1.71),(.055,.006,.095),ivory,.008)
    else:
        mesh=bpy.data.meshes.new('Vestido pictograma')
        mesh.from_pydata([(-.022,-.055,1.755),(.022,-.055,1.755),(.055,-.055,1.65),(-.055,-.055,1.65)],[],[(0,1,2,3)])
        mesh.update();o=bpy.data.objects.new('Vestido pictograma',mesh);c.objects.link(o);o.data.materials.append(ivory)
        o.modifiers.new('Grosor','SOLIDIFY').thickness=.004
    for sign in [-1,1]:
        cylinder('Brazo pictograma',(sign*.030,-.054,1.743),(sign*.061,-.054,1.675),.008,ivory)
        box('Pierna pictograma',(sign*.016,-.054,1.625),(.017,.006,.070),ivory,.006)
    filename='puerta-bano-'+gender+'-v1.glb';export(c,filename)
    entries.append(dict(id=filename,uri=filename,name='Puerta de baño · '+gender,category='Arquitectura',type='OBJETO',scope='GLOBAL',pivot=[0,0,0],bounds=dict(min=[-.523,0,-.05],max=[.523,2.223,.10]),sha256=hashlib.sha256(Path(output,filename).read_bytes()).hexdigest(),catalogVersionId=str(uuid.uuid5(uuid.NAMESPACE_URL,'nagaira:door-pictogram:'+filename)),license='Modelo original creado para Nagaira Office.',author='Nagaira Office',source='tools/asset-production/bathroom_pictograms.py'))
Path(output,'catalog-package.json').write_text(json.dumps(dict(schemaVersion=1,resources=entries),ensure_ascii=False,indent=2),encoding='utf8')
