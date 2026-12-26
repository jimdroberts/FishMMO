# The static horse to a skinned one: skeleton from joints picked on the mesh, bone heat on the main skin, straps, mane and tail carried by it.
# Metres, facing -Y, left = +X. blender -b -P rig.py -- <model.fbx> <out.blend>
import bpy,bmesh,sys,heapq
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
src,out=sys.argv[sys.argv.index('--')+1:]
S=2.6 # a riding horse of 14.3 hands beside the game's 1.6 m people
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
body=[x for x in bpy.data.objects if x.type=='MESH'][0]; body.name=body.data.name='Horse_Body'; bpy.context.view_layer.objects.active=body; body.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True); body.scale=(S,)*3; bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
P=lambda x,y,z: Vector((x,y,z))*S
B=[]
def b(n,h,t,p=None): B.append((n,h,t,p))
b('Root',P(0,0,0),P(0,-.1,0)); b('Hips',P(0,.20,.49),P(0,.09,.485),'Root'); b('Spine',P(0,.09,.485),P(0,-.04,.475),'Hips'); b('Chest',P(0,-.04,.475),P(0,-.19,.48),'Spine')
nk=[P(0,-.19,.48),P(0,-.245,.555),P(0,-.30,.63),P(0,-.355,.70)]
for i in range(3): b(f'Neck{i+1}',nk[i],nk[i+1],'Chest' if i==0 else f'Neck{i}')
b('Head',nk[3],P(0,-.475,.575),'Neck3')
t=[P(0,.325,.51),P(0,.375,.50),P(0,.415,.42),P(0,.435,.32),P(0,.45,.21),P(0,.465,.10)]
for i in range(5): b(f'Tail{i+1}',t[i],t[i+1],'Hips' if i==0 else f'Tail{i}')
def side(n,h,t,p):
    m=lambda v:Vector((-v.x,v.y,v.z)); own=p in('Chest','Hips','Head','Neck1')
    b('Left'+n,h,t,p if own else 'Left'+p); b('Right'+n,m(h),m(t),p if own else 'Right'+p)
f=[P(.045,-.135,.545),P(.07,-.24,.415),P(.068,-.19,.335),P(.058,-.21,.21),P(.055,-.203,.068),P(.056,-.245,.008)]
for i,(n,p) in enumerate((('Scapula','Chest'),('UpperArm','Scapula'),('Forearm','UpperArm'),('Hand','Forearm'),('Fingers','Hand'))): side(n,f[i],f[i+1],p)
h=[P(.07,.245,.47),P(.085,.18,.335),P(.080,.30,.212),P(.092,.283,.068),P(.094,.235,.008)]
for i,(n,p) in enumerate((('Thigh','Hips'),('Shin','Thigh'),('Metatarsal','Shin'),('Toes','Metatarsal'))): side(n,h[i],h[i+1],p)
side('Ear',P(.035,-.36,.745),P(.045,-.365,.79),'Head')
arm=bpy.data.armatures.new('Horse'); rig=bpy.data.objects.new('Horse',arm); bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=rig; rig.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
for n,hh,tt,p in B:
    e=arm.edit_bones.new(n); e.head=hh; e.tail=tt
    if p: e.parent=arm.edit_bones[p]
    e.align_roll(Vector((0,0,1)) if abs((tt-hh).normalized().z)<.95 else Vector((0,-1,0)))
arm.edit_bones['Root'].use_deform=False; bpy.ops.object.mode_set(mode='OBJECT')
# loose parts of the mesh
V=np.array([v.co[:] for v in body.data.vertices])/S; E=np.array([e.vertices[:] for e in body.data.edges]); par=np.arange(len(V))
def root(a):
    while par[a]!=a: par[a]=par[par[a]]; a=par[a]
    return a
for a,c in E:
    a,c=root(a),root(c)
    if a!=c: par[a]=c
lab=np.array([root(i) for i in range(len(V))]); u,c=np.unique(lab,return_counts=True); main=u[c.argmax()]
idx=np.where(lab==main)[0]
# bone heat on the main skin alone
px=body.copy(); px.data=body.data.copy(); bpy.context.scene.collection.objects.link(px); bm=bmesh.new(); bm.from_mesh(px.data); bm.verts.ensure_lookup_table()
bmesh.ops.delete(bm,geom=[bm.verts[i] for i in np.where(lab!=main)[0]],context='VERTS'); bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=40); bm.to_mesh(px.data); bm.free()
bpy.ops.object.select_all(action='DESELECT'); px.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active=rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names=[x.name for x in arm.bones if x.use_deform]; ix={n:i for i,n in enumerate(names)}; gn={g.index:g.name for g in px.vertex_groups}
n=len(px.data.vertices); PV=np.array([v.co[:] for v in px.data.vertices])/S; W=np.zeros((n,len(names))); assert n==len(idx)
for v in px.data.vertices:
    for g in v.groups:
        if gn[g.group] in ix: W[v.index,ix[gn[g.group]]]=g.weight
Em=np.array([e.vertices[:] for e in px.data.edges]); print('OUT unheated',int((W.sum(1)<1e-4).sum()),'of',n)
x,y,z=PV.T
def zero(m,f): W[np.ix_(np.where(m)[0],[i for i,q in enumerate(names) if f(q)])]=0
zero(x<-.004,lambda q:q.startswith('Left')); zero(x>.004,lambda q:q.startswith('Right'))
zero(np.ones(n,bool),lambda q:q.startswith('Tail') and q!='Tail1')
FR=('Scapula','UpperArm','Forearm','Hand','Fingers'); HD=('Thigh','Shin','Metatarsal','Toes')
zero(y>.0,lambda q:q.endswith(FR)); zero(y<.09,lambda q:q.endswith(HD)); zero(y<-.34,lambda q:not q.startswith(('Head','Neck','Left','Right'))); zero((y<-.33)&(z>.5),lambda q:q.endswith(FR))
zero(~((z>.735)&(abs(x)>.012)),lambda q:q.endswith('Ear'))
s=W.sum(1); ok=np.where(s>1e-6)[0]; k=KDTree(len(ok)); [k.insert(PV[i],int(i)) for i in ok]; k.balance()
for i in np.where(s<=1e-6)[0]: W[i]=W[k.find(PV[i])[1]]
W/=W.sum(1,keepdims=True)
cz=[V[lab==r_] for r_ in u if (lab==r_).sum()==152][0]; CB=float(cz[cz[:,1]<-.2][:,2].mean()); print('OUT collar height',round(CB,3),'front',cz.min(0).round(3),cz.max(0).round(3))
deg=np.maximum(np.bincount(Em.ravel(),minlength=n),1).astype(float)[:,None]
def smooth(W,m,it,a=.5):
    for _ in range(it):
        A=np.zeros_like(W); np.add.at(A,Em[:,0],W[Em[:,1]]); np.add.at(A,Em[:,1],W[Em[:,0]]); W=np.where(m[:,None],W*(1-a)+a*A/deg,W)
    return W
W=smooth(W,np.ones(n,bool),2); W=smooth(W,z>.27,4)
# the arm bone lies inside the body: the skin over it slides, so most of its pull there goes to the blade and the chest
ub=np.clip((z-.335)/.07,0,1)*(y<.02)*(y>-.36)
for sd in('Left','Right'):
    for b_,k_ in(('UpperArm',.68),('Forearm',.8)): mv=W[:,ix[sd+b_]]*ub*k_; W[:,ix[sd+b_]]-=mv; W[:,ix[sd+'Scapula']]+=mv*.6; W[:,ix['Chest']]+=mv*.4
W=smooth(W,(ub>.01)|((z>.27)&(y<-.05)),4)
# the band of skin the breast collar lies on moves mostly with the chest, as a horse's does over the breastbone, and fades out round it
bd=np.clip((-.13-y)/.05,0,1)*np.exp(-(np.clip(abs(z-CB)-.03,0,None)/.035)**2)*(y>-.34); lg=[ix[q] for q in names if q.endswith(('UpperArm','Forearm','Scapula'))]
mv=W[:,lg]*(bd*.75)[:,None]; W[:,lg]-=mv; W[:,ix['Chest']]+=mv.sum(1); W=smooth(W,(bd>.01),4)
# hooves are hard: one bone each
hoof=z<.032
for i in np.where(hoof)[0]:
    q=('Left' if x[i]>0 else 'Right')+('Fingers' if y[i]<0 else 'Toes'); W[i]=0; W[i,ix[q]]=1
# the skull is hard forward of the throat
hd=np.clip((-.375-y)/.03,0,1)*(z>.5); hd=np.where((z>.735)&(abs(x)>.012),0,hd)
W=W*(1-hd[:,None]); W[:,ix['Head']]+=hd
# everything else follows the skin it lies on; the tail its own bones; the reins run from the bit to the neck
F=np.zeros((len(V),len(names))); F[idx]=W; K=KDTree(n); [K.insert(p,i) for i,p in enumerate(PV)]; K.balance()
tj=np.array([q[:] for q in t])/S
def chain(p,J,ns):
    d=[]; 
    for i in range(len(J)-1):
        s_=J[i+1]-J[i]; u_=np.clip((p-J[i])@s_/(s_@s_),0,1); d.append((np.linalg.norm(p-J[i]-s_*u_),i+u_))
    m=min(d)[1]; w={}
    a=m-.5; i0=int(np.floor(a)); fr=a-i0
    for i,q in((i0,1-fr),(i0+1,fr)): i=min(max(i,0),len(ns)-1); w[ns[i]]=w.get(ns[i],0)+q
    return w
grip=[]
for r in u:
    if r==main: continue
    J=np.where(lab==r)[0]; q=V[J]; c_=q.mean(0)
    if q[:,1].min()>.29:   # tail
        for i in J:
            for nm,w in chain(V[i],tj,[f'Tail{j+1}' for j in range(5)]).items(): F[i,ix[nm]]+=w
    elif q[:,1].max()<-.36 and c_[2]<.7: F[J,ix['Head']]=1   # bridle, nose
    elif len(J)==66: # a rein: the bit end the head's, the hand end the neck's
        e=np.clip((V[J][:,1]+.415)/.14,0,1)
        for i,a in zip(J,e):
            w=W[K.find(V[i])[1]]*0; w[ix['Neck1']]=1; F[i]=w*a; F[i,ix['Head']]+=1-a
    else:
        for i in J:
            w=np.zeros(len(names)); 
            for _,j,d in K.find_n(V[i],6): w+=W[j]/(d+.004)
            F[i]=w/w.sum()
        if len(J)<60 and q[:,1].max()-q[:,1].min()<.02: F[J]=F[J].mean(0)   # rings and buckles
        if len(J)==152: collar=J
# the breast collar lies on the skin: each point moves exactly as the skin under it does, a little clear of it
from mathutils.bvhtree import BVHTree
from mathutils.interpolate import poly_3d_calc
def lim(W): o=np.argsort(-W,1)[:,4:]; W=W.copy(); np.put_along_axis(W,o,0,1); return W/W.sum(1,keepdims=True)
W=lim(W); F[idx]=W; fc=[f.vertices[:] for f in px.data.polygons]; T=BVHTree.FromPolygons([Vector(p) for p in PV],fc)
hang=[c_ for c_ in u if c_!=main and (V[lab==c_][:,1].max()<-.28) and V[lab==c_][:,2].max()<.48]
for J in [collar]+[np.where(lab==c_)[0] for c_ in hang]:
    for i in J:
        q,n_,f,d=T.find_nearest(Vector(V[i])); vs=fc[f]; w=poly_3d_calc([Vector(PV[j]) for j in vs],q); F[i]=sum(a*W[j] for a,j in zip(w,vs)); out_=(Vector(V[i])-q).dot(n_); push=max(0,.0045-out_*.5) if J is collar else .0045; body.data.vertices[int(i)].co+=n_*push*S
print('OUT hanging parts on the collar',[int((lab==c_).sum()) for c_ in hang])
F/=F.sum(1,keepdims=True); o=np.argsort(-F,1)[:,4:]; np.put_along_axis(F,o,0,1); F/=F.sum(1,keepdims=True)
bpy.data.objects.remove(px); body.vertex_groups.clear(); G=[body.vertex_groups.new(name=q) for q in names]
for i in range(len(V)):
    for c_ in np.nonzero(F[i]>1e-3)[0]: G[c_].add([i],float(F[i,c_]),'REPLACE')
body.modifiers.clear(); body.parent=rig; md=body.modifiers.new('Armature','ARMATURE'); md.object=rig
if body.data.has_custom_normals: bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=body; body.select_set(True); bpy.ops.mesh.customdata_custom_splitnormals_clear()
for f_ in body.data.polygons: f_.use_smooth=True; f_.material_index=0
print('OUT bones',len(arm.bones),{q:int((F[:,i]>.4).sum()) for q,i in ix.items()})
bpy.ops.wm.save_as_mainfile(filepath=out)
