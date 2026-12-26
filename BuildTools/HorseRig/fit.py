# Straps that lie on the skin, weighted so they stay on it in every gait: each point's bone weights are solved over sampled poses to follow the
# skin under it at its own clearance. blender -b -P fit.py -- <tacked.blend> <out.blend>
import bpy,sys,os,numpy as np; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from horseclips import *
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
src,out=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=src); rig=bpy.data.objects['Horse']; r=Horse(rig); body=bpy.data.objects['Horse_Body']; tack=bpy.data.objects['Tack']
def comps(o):
    par=list(range(len(o.data.vertices)))
    def f(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for e in o.data.edges:
        a,b=f(e.vertices[0]),f(e.vertices[1])
        if a!=b: par[a]=b
    d={}
    for i in range(len(par)): d.setdefault(f(i),[]).append(i)
    return sorted(d.values(),key=len,reverse=True)
C=comps(body); skin=set(C[0]); faces=[p.vertices[:] for p in body.data.polygons if p.vertices[0] in skin]; names=[b.name for b in rig.data.bones if b.use_deform and 'Rein' not in b.name and 'Stirrup' not in b.name]; ix={n:i for i,n in enumerate(names)}
V0=np.array([v.co[:] for v in body.data.vertices]); W=np.zeros((len(V0),len(names))); gn={g.index:g.name for g in body.vertex_groups}
for v in body.data.vertices:
    for g in v.groups: W[v.index,ix[gn[g.group]]]=g.weight
inv=np.array([np.array(rig.data.bones[n].matrix_local.inverted()) for n in names]); Ms=[]; H=np.c_[V0,np.ones(len(V0))]
for c,N in (('Idle',4),('Walk',10),('Trot',10),('Gallop',20)):
    for k in range(N): r.reset(); CLIPS[c](r,k/N); r.apply(); bpy.context.view_layer.update(); Ms.append(np.array([np.array(rig.pose.bones[n].matrix) for n in names])@inv)
Ms=np.array(Ms); D=np.einsum('pbij,vb,vj->pvi',Ms[:,:,:3,:],W,H); T0=BVHTree.FromPolygons([Vector(v) for v in V0],faces)
def solve(A,t):
    act=list(range(A.shape[1]))
    while True:
        Q=np.vstack([A[:,act],np.full(len(act),30.)]); x=np.linalg.lstsq(Q,np.r_[t,30.],rcond=None)[0]
        if x.min()>=0: 
            if len(act)<=4: break
            act.pop(int(x.argmin())); continue
        act.pop(int(x.argmin()))
    x=np.maximum(x,0); w=np.zeros(A.shape[1]); w[act]=x/x.sum(); return w
def fit(o,L,clear):
    G={g.name:g for g in o.vertex_groups}; worst=-9
    for i in L:
        p=o.data.vertices[i].co.copy(); q,n,f,d=T0.find_nearest(p); vs=faces[f]; b=np.array(poly_3d_calc([Vector(V0[j]) for j in vs],q)); h=max((p-q).dot(n),clear); p=q+n*h+(p-q-n*(p-q).dot(n)); o.data.vertices[i].co=p
        S=D[:,vs]; at=np.einsum('v,pvi->pi',b,S); e1=S[:,1]-S[:,0]; e2=S[:,2]-S[:,0]; nr=np.cross(e1,e2); nr/=np.linalg.norm(nr,axis=1,keepdims=True); 
        if np.dot(np.cross(V0[vs[1]]-V0[vs[0]],V0[vs[2]]-V0[vs[0]]),np.array(n))<0: nr=-nr
        t=at+nr*h; A=np.einsum('pbij,j->pib',Ms[:,:,:3,:],np.r_[np.array(p),1.]).reshape(-1,len(names)); w=solve(A,t.ravel())
        for _ in range(12): # one-sided: it may stand off the skin a little and slide on it, never sink in
            cur=(A@w).reshape(-1,3); gap=np.einsum('pi,pi->p',cur-at,nr); side=cur-at-nr*gap[:,None]; want=at+side*.8+nr*(np.where(gap<h,h+1.6*(h-gap),np.minimum(gap,h+.02)))[:,None]; w=solve(A,want.ravel())
        cur=(A@w).reshape(-1,3); worst=max(worst,-np.einsum('pi,pi->p',cur-at,nr).min())
        for g in list(o.data.vertices[i].groups): o.vertex_groups[g.group].remove([i])
        for j in np.nonzero(w>1e-3)[0]: (G.get(names[j]) or G.setdefault(names[j],o.vertex_groups.new(name=names[j]))).add([i],float(w[j]),'REPLACE')
    return worst
for L in C[1:]:
    q=V0[L]/2.6
    if len(L)==152 or (q[:,1].max()<-.28 and q[:,2].max()<.48): print('OUT collar part',len(L),'deepest',round(fit(body,L,.012)*100,1),'cm')
for L in comps(tack):
    z=[tack.data.vertices[i].co for i in L]; 
    if len(L) in (68,132) and min(v.z for v in z)<.95: print('OUT girth',len(L),round(fit(tack,L,.012)*100,1),'cm')
    elif len(L)==126: print('OUT pad',len(L),round(fit(tack,L,.004)*100,1),'cm')
bpy.ops.wm.save_as_mainfile(filepath=out)
