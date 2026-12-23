# Reads the static model, bakes its import rotation and reports its symmetry and loose parts: model.fbx -> base.blend
import bpy,sys,math
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
import bmesh
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
o=[x for x in bpy.data.objects if x.type=='MESH'][0]; o.name='Dragon_Body'
bpy.context.view_layer.objects.active=o; o.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
V=np.array([v.co[:] for v in o.data.vertices]); print('min',V.min(0),'max',V.max(0))
kd=KDTree(len(V)); [kd.insert(v,i) for i,v in enumerate(V)]; kd.balance()
d=np.array([kd.find((-v[0],v[1],v[2]))[2] for v in V])
m=V[:,1]<0.0
print('mirror error front half: med',np.median(d[m]),'p95',np.percentile(d[m],95),'all med',np.median(d))
bm=bmesh.new(); bm.from_mesh(o.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-5)
seen=set(); comps=[]
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); c=[]
    while st:
        a=st.pop(); c.append(a)
        for e in a.link_edges:
            b=e.other_vert(a)
            if b not in seen: seen.add(b); st.append(b)
    comps.append(c)
comps.sort(key=len,reverse=True)
print('welded verts',len(bm.verts),'components',len(comps),[len(c) for c in comps[:12]],'boundary',sum(e.is_boundary for e in bm.edges),'nonmanifold',sum(not e.is_manifold for e in bm.edges))
bpy.ops.wm.save_as_mainfile(filepath=out)
