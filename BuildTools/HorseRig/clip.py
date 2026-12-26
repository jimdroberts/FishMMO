# How deep the straps and the tack sink into the skin through every clip: blender -b -P clip.py -- <tacked.blend>
import bpy,sys,os,numpy as np; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from horseclips import *
from mathutils.bvhtree import BVHTree
bpy.ops.wm.open_mainfile(filepath=sys.argv[-1]); rig=bpy.data.objects['Horse']; r=Horse(rig); body=bpy.data.objects['Horse_Body']; tack=bpy.data.objects['Tack']
def comps(o):
    n=len(o.data.vertices); par=list(range(n))
    def f(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for e in o.data.edges:
        a,b=f(e.vertices[0]),f(e.vertices[1])
        if a!=b: par[a]=b
    d={}
    for i in range(n): d.setdefault(f(i),[]).append(i)
    return sorted(d.values(),key=len,reverse=True)
C=comps(body); skin=set(C[0]); faces=[p.vertices[:] for p in body.data.polygons if p.vertices[0] in skin]
def nm(L): p=np.array([body.data.vertices[i].co[:] for i in L]).mean(0)/2.6; return 'strap %d at %.2f %.2f'%(len(L),p[1],p[2])
parts={('breast collar' if len(L)==152 else 'rein' if len(L)==66 else nm(L)):L for L in C[1:] if len(L) in(152,66,52,32) }
tp={'tack %d'%i+' n%d'%len(L):L for i,L in enumerate(comps(tack))}
def ev(o): e=o.evaluated_get(bpy.context.evaluated_depsgraph_get()); return [e.matrix_world@v.co for v in e.data.vertices]
worst={}
def depth(T,p):
    q,n,i,d=T.find_nearest(p); return -(p-q).dot(n)
for c,N in (('0',1),('Idle',6),('Walk',10),('Trot',10),('Gallop',16)):
    for k in range(N):
        r.reset(); r.trunk() if c=='0' else CLIPS[c](r,k/N); r.apply(); bpy.context.view_layer.update(); V=ev(body); T=BVHTree.FromPolygons(V,faces); W=ev(tack)
        for nme,L in parts.items(): d=max(depth(T,V[i]) for i in L); worst[nme]=max(worst.get(nme,(-9,)),(d,c,k))
        for nme,L in tp.items(): d=max(depth(T,W[i]) for i in L); worst[nme]=max(worst.get(nme,(-9,)),(d,c,k)); 
        if c=='0': rest={a:b[0] for a,b in worst.items()}
for a,b in sorted(worst.items(),key=lambda q:-q[1][0]): print('OUT %-28s deepest %5.1f cm (%s %d), at rest %5.1f'%(a,b[0]*100,b[1],b[2],rest[a]*100))
