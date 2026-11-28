"""Balance the director's upper-body silhouette without changing the feet or scale."""
import bpy
import numpy as np
from pathlib import Path
root=Path('assets/drafts/office-director/v1').resolve()
out=root/'proportions-v5';out.mkdir(exist_ok=True)
bpy.ops.object.select_all(action='SELECT');bpy.ops.object.delete(use_global=False)
bpy.ops.import_scene.gltf(filepath=str(root/'proportions-v4/character.glb'))
def smooth(a,b,v):
    t=max(0,min(1,(v-a)/(b-a)));return t*t*(3-2*t)
for obj in bpy.context.scene.objects:
    if obj.type!='MESH':continue
    import bmesh
    bm=bmesh.new();bm.from_mesh(obj.data)
    bmesh.ops.remove_doubles(bm,verts=list(bm.verts),dist=.00001)
    bm.to_mesh(obj.data);bm.free()
    colors={}
    for mat in obj.data.materials:
        if not mat.use_nodes:continue
        for node in mat.node_tree.nodes:
            if node.type!='BSDF_PRINCIPLED':continue
            links=node.inputs['Base Color'].links
            if not links or links[0].from_node.type!='TEX_IMAGE':continue
            image=links[0].from_node.image;w,h=image.size
            pixels=np.asarray(image.pixels[:],dtype=np.float32).reshape(h,w,4)
            for loop in obj.data.loops:
                u,v=obj.data.uv_layers.active.data[loop.index].uv
                colors[loop.vertex_index]=pixels[min(h-1,max(0,int(v*h))),min(w-1,max(0,int(u*w)))][:3]
    weights=[];neighbors=[[] for v in obj.data.vertices]
    for v in obj.data.vertices:
        r,g,b=colors.get(v.index,(0,0,1));z=v.co.z
        weights.append(float(z>1.62 or (z>1.38 and r>b*1.15 and r>g*1.05)))
    for e in obj.data.edges:
        a,b=e.vertices;neighbors[a].append(b);neighbors[b].append(a)
    for _ in range(60):
        weights=[.5*weights[i]+.5*sum(weights[j] for j in ns)/len(ns) if ns else weights[i] for i,ns in enumerate(neighbors)]
    for vertex in obj.data.vertices:
        x,y,z=vertex.co;head=weights[vertex.index]
        upper=smooth(1.1,1.35,z)*(1-smooth(1.5,1.62,z))*(1-head)
        vertex.co=(x*(1+.05*upper-.10*head),y*(1-.10*head),z-.035*upper+.10*(1.94-z)*head)
    # Relax the lower jaw/neck transition; preserve the mouth and upper face.
    from mathutils import Vector
    influence=[smooth(1.47,1.53,v.co.z)*(1-smooth(1.59,1.65,v.co.z)) for v in obj.data.vertices]
    for _ in range(35):
        positions=[v.co.copy() for v in obj.data.vertices]
        for v,ns,weight in zip(obj.data.vertices,neighbors,influence):
            if ns and weight:
                average=sum((positions[j] for j in ns),Vector())/len(ns)
                v.co=positions[v.index].lerp(average,.65*weight)
bpy.ops.export_scene.gltf(filepath=str(out/'character.glb'),export_format='GLB')
