# rig0.blend + npz -> rigged.blend: cleans the heat weights, smooths them, copies them to the full mesh, parts carried rigidly
import bpy,sys
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
src,out=sys.argv[sys.argv.index('--')+1:]
S=7.0
bpy.ops.wm.open_mainfile(filepath=src); d=np.load(src.replace('.blend','.npz')); W=d['W'].copy(); PV=d['PV']; E=d['E']; names=[str(x) for x in d['names']]; ix={n:i for i,n in enumerate(names)}
body=bpy.data.objects['Dragon_Body']; rig=bpy.data.objects['Dragon']; arm=rig.data
x,y,z=PV.T
def cols(f): return [i for i,n in enumerate(names) if f(n)]
def zero(mask,f):
    c=cols(f); W[np.ix_(np.where(mask)[0],c)]=0
wing=lambda n:'Wing' in n or 'Digit' in n
zero(x<-.004,lambda n:n.startswith('Left')); zero(x>.004,lambda n:n.startswith('Right'))
trunk=np.abs(x)<.10
# head, horns, mane: nothing but head and neck; the tail: nothing but the tail and hips; legs carry no wing
hd=((np.abs(x)<.10)&(y<-.36))|((z>.335)&(y<-.2)&(np.abs(x)<.13)); zero(hd,lambda n:not(n in('Head','Jaw') or n.startswith('Neck')))
top=(np.abs(x)<.13)&(z>.36)&(y>-.42)&(np.abs(x)<.112); zero(top,lambda n:n in('Jaw',))
horn=(np.abs(x)>.045)&(np.abs(x)<.13)&(z>.40)&(y<-.2); zero(horn,lambda n:n!='Head')
tl=(y>.03); zero(tl,lambda n:not n.startswith('Tail'))
zero(~tl&(y<-.06),lambda n:n.startswith('Tail'))
low=(z<.20)&(y<-.0)&(np.abs(x)<.15)&~((np.abs(x)>.1)&(y>-.2)); zero(low,wing)
far=(np.abs(x)>.15)&(y<0)&(z>.1); zero(far,lambda n:not wing(n))
s=W.sum(1); print('emptied',int((s<1e-6).sum()))
em=np.where(s<1e-6)[0]; ok=np.where(s>=1e-6)[0]; k=KDTree(len(ok)); [k.insert(PV[i],i) for i in ok]; k.balance()
for i in em: W[i]=W[k.find(PV[i])[1]]
W/=W.sum(1,keepdims=True)
# smoothing over the skin; wing membranes more
n=len(PV); deg=np.bincount(E.ravel(),minlength=n).astype(float)[:,None]
def smooth(W,mask,it,a=.5):
    for _ in range(it):
        A=np.zeros_like(W); np.add.at(A,E[:,0],W[E[:,1]]); np.add.at(A,E[:,1],W[E[:,0]])
        N=W*(1-a)+a*A/np.maximum(deg,1); W=np.where(mask[:,None],N,W)
    return W
# the wing's trailing skin hangs beside the flank without touching it: told apart by distance along the skin, not through the air
import heapq
nb=[[] for _ in range(n)]
for a,b in E:
    l=float(np.linalg.norm(PV[a]-PV[b])); nb[a].append((b,l)); nb[b].append((a,l))
def along(seed):
    D=np.full(n,9.0); D[seed]=0; q=[(0.0,int(i)) for i in seed]; heapq.heapify(q)
    while q:
        c,i=heapq.heappop(q)
        if c>D[i]: continue
        for j,l in nb[i]:
            if c+l<D[j]: D[j]=c+l; heapq.heappush(q,(c+l,j))
    return D
fl=along(np.where((y>-.27)&(y<0)&(((z<.175)&(np.abs(x)<.11))|(np.abs(x)<.045)))[0]); wg=along(np.where((np.abs(x)>.13)&(y<0)&(z>.2)&(y>-.24))[0])
wing_side=np.clip((fl-wg)/.03+.5,0,1); m=(y>-.21)&(y<0)&(np.abs(x)>.04)&(np.abs(x)<.21)&(z>.16)
for i in np.where(m)[0]:
    t=[j for j,q in enumerate(names) if not wing(q)]; w_=[j for j,q in enumerate(names) if wing(q)]; k_=wing_side[i]; sd='Left' if x[i]>0 else 'Right'
    move=W[i,t].sum()*k_; W[i,t]*=1-k_; W[i,ix[sd+'WingArm']]+=move
    move=W[i,w_].sum()*(1-k_) if fl[i]<.02 else 0
    if move: W[i,ix['Chest' if y[i]<-.17 else 'Spine']]+=move; W[i,w_]*=k_
hold=.5*np.clip((.245-z)/.045,0,1)*np.clip((.15-np.abs(x))/.04,0,1)*np.where(m,wing_side,0)
for i in np.where(hold>0)[0]:
    w_=[j for j,q in enumerate(names) if wing(q)]; mv=W[i,w_].sum()*hold[i]; W[i,w_]*=1-hold[i]; W[i,ix['Spine']]+=mv
W=smooth(W,np.ones(n,bool),4)
# jaw cut: above the mouth line the head, below it the jaw (heat bleeds across the open mouth)
hx=np.array([-.402,.352]); tx=np.array([-.49,.343]); t=(y-hx[0])/(tx[0]-hx[0]); line=hx[1]+(tx[1]-hx[1])*t
m=(y<-.40)&(np.abs(x)<.06)&(z<.40)
jw=np.clip((line-z)/.006+.5,0,1)*np.clip((-.395-y)/.03,0,1)
j=ix['Jaw']; h=ix['Head']; mi=np.where(m)[0]
W[mi]=0; W[mi,j]=jw[mi]; W[mi,h]=1-jw[mi]
W=smooth(W,(y<-.37)&(np.abs(x)<.06),2)
zero(x<-.004,lambda n:n.startswith('Left')); zero(x>.004,lambda n:n.startswith('Right'))
def lim(W):
    o=np.argsort(-W,1)[:,4:]; np.put_along_axis(W,o,0,1); return W/W.sum(1,keepdims=True)
W=lim(W)
# to the full mesh
me=body.data; V=np.array([v.co[:] for v in me.vertices])/S; F=np.zeros((len(V),len(names)))
import bmesh
bm=bmesh.new(); bm.from_mesh(me); bm.verts.ensure_lookup_table(); lay=bm.verts.layers.int.new('o')
for v in bm.verts: v[lay]=v.index
par=np.arange(len(V))
def root(a):
    while par[a]!=a: par[a]=par[par[a]]; a=par[a]
    return a
for e in bm.edges:
    a,b=root(e.verts[0].index),root(e.verts[1].index)
    if a!=b: par[a]=b
seen={}
for i,v in enumerate(V):
    q=tuple(np.round(v/1e-4).astype(int))
    if q in seen:
        a,b=root(i),root(seen[q])
        if a!=b: par[a]=b
    else: seen[q]=i
lab=np.array([root(i) for i in range(len(V))]); u,c=np.unique(lab,return_counts=True); main=u[c.argmax()]
K=KDTree(n); [K.insert(p,i) for i,p in enumerate(PV)]; K.balance(); loose=0
for r in u:
    idx=np.where(lab==r)[0]
    if r==main:
        for i in idx: F[i]=W[K.find(V[i])[1]]
    else:
        loose+=1; best=min(((K.find(V[i])[2],K.find(V[i])[1]) for i in idx)); F[idx]=W[best[1]]
print('loose parts',loose)
body.vertex_groups.clear(); G=[body.vertex_groups.new(name=q) for q in names]
for i in range(len(V)):
    for c_ in np.nonzero(F[i]>1e-3)[0]: G[c_].add([i],float(F[i,c_]),'REPLACE')
for mm in list(body.modifiers): body.modifiers.remove(mm)
body.parent=rig; mod=body.modifiers.new('Armature','ARMATURE'); mod.object=rig
print({q:int((F[:,i]>.4).sum()) for q,i in ix.items()})
bpy.ops.wm.save_as_mainfile(filepath=out)
