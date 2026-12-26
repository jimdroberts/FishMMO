# The static boar to a skinned one. Metres, facing -Y, left = +X. blender -b -P rig.py -- <model.fbx> <texture> <out.blend>
import bpy,bmesh,sys,os,heapq; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
from spec import *
src,tex,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
body=[x for x in bpy.data.objects if x.type=='MESH'][0]; body.name=body.data.name=NAME+'_Body'; bpy.context.view_layer.objects.active=body; body.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True); me=body.data; me.uv_layers[0].name='UVMap'
Q=lambda v:Vector((v[0],v[1]+BACK,v[2]))*S
V=np.array([v.co[:] for v in me.vertices]); E=np.array([e.vertices[:] for e in me.edges]); N=len(V); x,y,z=V.T # model units
# --- skeleton
B=[]; b=lambda n,h,t,p=None:B.append((n,h,t,p))
b('Root',Vector((0,0,0)),Vector((0,-.2,0))); t=TRUNK; b('Hips',Q(t[0]),Q(t[1]),'Root'); b('Spine',Q(t[1]),Q(t[2]),'Hips'); b('Chest',Q(t[2]),Q(t[3]),'Spine')
b('Neck1',Q(NECK[0]),Q(NECK[1]),'Chest'); b('Neck2',Q(NECK[1]),Q(NECK[2]),'Neck1'); b('Head',Q(NECK[2]),Q(HEAD),'Neck2'); b('Snout',Q(HEAD),Q(SNOUT),'Head')
for i in range(5): b(f'Tail{i+1}',Q(TAIL[i]),Q(TAIL[i+1]),f'Tail{i}' if i else 'Hips')
FN=('Scapula','UpperArm','Forearm','Hand','Fingers'); HN=('Thigh','Shin','Metatarsal','Toes')
for sd,k in(('Left',1),('Right',-1)):
    m=lambda v:Q((k*v[0],v[1],v[2]))
    for names,J,p in((FN,FORE,'Chest'),(HN,HIND,'Hips'),(('Ear',),EAR,'Head')):
        q=p
        for i,n in enumerate(names): b(sd+n,m(J[i]),m(J[i+1]),q); q=sd+n
arm=bpy.data.armatures.new(NAME); rig=bpy.data.objects.new(NAME,arm); bpy.context.scene.collection.objects.link(rig)
def only(*o):
    bpy.ops.object.select_all(action='DESELECT'); [k.select_set(True) for k in o]; bpy.context.view_layer.objects.active=o[0]
only(rig); bpy.ops.object.mode_set(mode='EDIT')
for n,h,tt,p in B:
    e=arm.edit_bones.new(n); e.head=h; e.tail=tt
    if p: e.parent=arm.edit_bones[p]
    e.align_roll(Vector((0,0,1)) if abs((tt-h).normalized().z)<.95 else Vector((0,-1,0)))
arm.edit_bones['Root'].use_deform=False; bpy.ops.object.mode_set(mode='OBJECT')
names=[q.name for q in arm.bones if q.use_deform]; ix={n:i for i,n in enumerate(names)}
# --- parts: the hide in one piece, and loose spikes, tusks and eyes
adj=[[] for _ in range(N)]
for a,c in E: d=float(np.linalg.norm(V[a]-V[c])); adj[a].append((c,d)); adj[c].append((a,d))
lab=-np.ones(N,int); k=0
for i in range(N):
    if lab[i]<0:
        st=[i]; lab[i]=k
        while st:
            for c,_ in adj[st.pop()]:
                if lab[c]<0: lab[c]=k; st.append(c)
        k+=1
main=lab==np.bincount(lab).argmax(); loose=[np.where(lab==j)[0] for j in range(k) if not main[lab==j].any()]; print('OUT hide',int(main.sum()),'loose parts',len(loose))
# --- bone heat on a sealed copy of the hide: the hide itself is open under the mane, and heat needs a closed skin
px=bpy.data.objects.new('px',me.copy()); bpy.context.scene.collection.objects.link(px)
for v in px.data.vertices: v.co=Q(v.co)
bm=bmesh.new(); bm.from_mesh(px.data); bmesh.ops.delete(bm,geom=[v for v in bm.verts if not main[v.index]],context='VERTS'); bm.to_mesh(px.data); bm.free()
only(px); so=px.modifiers.new('s','SOLIDIFY'); so.thickness=.03; so.offset=-1; rm=px.modifiers.new('r','REMESH'); rm.mode='VOXEL'; rm.voxel_size=.014
bpy.ops.object.modifier_apply(modifier='s'); bpy.ops.object.modifier_apply(modifier='r')
# only its outer wall is wanted
bm=bmesh.new(); bm.from_mesh(px.data); bm.verts.ensure_lookup_table(); seen=set(); best=[]
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); g=[]
    while st:
        u=st.pop(); g.append(u)
        for e in u.link_edges:
            w=e.other_vert(u)
            if w not in seen: seen.add(w); st.append(w)
    if len(g)>len(best): best=g
keep=set(best); bmesh.ops.delete(bm,geom=[v for v in bm.verts if v not in keep],context='VERTS'); bm.to_mesh(px.data); bm.free(); print('OUT sealed copy',len(px.data.vertices))
only(px,rig); bpy.context.view_layer.objects.active=rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
gn={g.index:g.name for g in px.vertex_groups}; PV=np.array([v.co[:] for v in px.data.vertices]); PW=np.zeros((len(PV),len(names)))
for v in px.data.vertices:
    for g in v.groups:
        if gn[g.group] in ix: PW[v.index,ix[gn[g.group]]]=g.weight
s=PW.sum(1); ok=np.where(s>1e-4)[0]; print('OUT unheated',int((s<=1e-4).sum()),'of',len(s)); PW[ok]/=s[ok,None]
kd=KDTree(len(ok)); [kd.insert(PV[i],int(i)) for i in ok]; kd.balance(); W=np.zeros((N,len(names)))
for i in range(N):
    for _,j,d in kd.find_n(Q(V[i]),6): W[i]+=PW[j]/(d+.004)
W/=W.sum(1,keepdims=True); bpy.data.objects.remove(px)
def zero(mk,f): W[np.ix_(np.where(mk)[0],[i for i,q in enumerate(names) if f(q)])]=0
up=lambda a,lo,hi:np.clip((a-lo)/(hi-lo),0,1); ease=lambda t:t*t*(3-2*t)
leg=lambda sd:(lambda q:q.startswith(sd) and not q.endswith('Ear')); every=np.ones(N,bool); tail=main&(y>.222)&(z>.29)&(abs(x)<.06)
zero(x<-.004,leg('Left')); zero(x>.004,leg('Right')); zero(every,lambda q:q.endswith('Ear') or q=='Snout'); zero(y>-.02,lambda q:q.endswith(FN)); zero(y<-.01,lambda q:q.endswith(HN)); zero(~tail,lambda q:q.startswith('Tail'))
zero(y<-.31,lambda q:q.endswith(FN) or q in('Chest','Spine','Hips')); zero(y>-.08,lambda q:q.startswith(('Neck','Head')))
s=W.sum(1); bad=np.where(s<1e-6)[0]; good=np.where((s>=1e-6)&main)[0]; kd=KDTree(len(good)); [kd.insert(V[i],int(i)) for i in good]; kd.balance()
for i in bad: W[i]=W[kd.find(V[i])[1]]
W/=W.sum(1,keepdims=True); deg=np.maximum(np.bincount(E.ravel(),minlength=N),1).astype(float)[:,None]
def smooth(W,mk,it,a=.5):
    for _ in range(it): M=np.zeros_like(W); np.add.at(M,E[:,0],W[E[:,1]]); np.add.at(M,E[:,1],W[E[:,0]]); W=np.where(mk[:,None],W*(1-a)+a*M/deg,W)
    return W
W=smooth(W,main&(z>.11)&~tail,3)
# the arm and thigh bones lie inside the body: the hide slides over them, so much of their pull there goes to the trunk
for sd in('Left','Right'):
    u=up(z,.17,.27)
    for n,k_,to in(('UpperArm',.6,(('Scapula',.5),('Chest',.5))),('Forearm',.7,(('Scapula',.5),('Chest',.5))),('Thigh',.35,(('Hips',1.),)),('Shin',.7,(('Hips',.5),(sd+'Thigh',.5)))):
        mv=W[:,ix[sd+n]]*u*k_; W[:,ix[sd+n]]-=mv
        for q,f in to: W[:,ix[q if q in ix else sd+q]]+=mv*f
W=smooth(W,main&(z>.15)&~tail,3)
# neck and mane bend along the neck's own bones; the shoulder blades move only the flank under them
c_=-y; fr=main&(c_>.09)&(z>.12); blade=ease(up(abs(x),.07,.115))*ease(up(.44-z,0,.08))*.75; blade=blade*ease(up(.285-c_,0,.06))
for sd in('Left','Right'): q=ix[sd+'Scapula']; keepw=np.minimum(W[:,q],blade); extra=np.where(fr,W[:,q]-keepw,0); W[:,q]-=extra; W[:,ix['Chest']]+=extra
CH=('Spine','Chest','Neck1','Neck2','Head'); tot=W[:,[ix[n] for n in CH]].sum(1); at=np.array([.05,.135,.19,.235,.285]); T_=np.zeros((N,5))
for j in range(5): T_[:,j]=np.interp(c_,at,np.eye(5)[j])
for j,n in enumerate(CH): W[:,ix[n]]=np.where(fr,tot*T_[:,j],W[:,ix[n]])
W=smooth(W,fr&(z>.17),2)
# the flank and belly between the legs belong to the ribs: a leg's pull ends at the fold in front of or behind it
hi=main&(z>.115)
gf=np.where(hi,ease(up(-y,.055,.125)),1); gh=np.where(hi,ease(up(y,-.005,.115)),1); mid=ease(1-up(abs(x),.02,.055))*(z<.2)*hi # nor does it reach across the belly
gf=gf*(1-mid); gh=gh*(1-mid)
for sd in('Left','Right'):
    for n in FN+HN: j=ix[sd+n]; g=gf if n in FN else gh; mv=W[:,j]*(1-g); W[:,j]-=mv; u=np.clip((.05-y)/.11,0,1); v=np.clip((-.06-y)/.075,0,1); W[:,ix['Hips']]+=mv*(1-u); W[:,ix['Spine']]+=mv*u*(1-v); W[:,ix['Chest']]+=mv*u*v
W=smooth(W,hi&(z<.42)&(y>-.2)&(y<.2),2,.4)
# hooves are hard
for i in np.where(z<.024)[0]: q=('Left' if x[i]>0 else 'Right')+('Fingers' if y[i]<0 else 'Toes'); W[i]=0; W[i,ix[q]]=1
# the skull is hard ahead of the cheeks and between the ears; the snout's disc has a bone of its own
hard=ease(np.maximum(up(-y,.26,.31),up(-y,.25,.28)*up(z,.43,.47))); W*=(1-hard)[:,None]; W[:,ix['Head']]+=hard; W=smooth(W,main&(hard>.02)&(hard<.98),3)
sn=ease(up(-y,.425,.475))*main; W*=(1-sn)[:,None]; W[:,ix['Snout']]+=sn
# ears: out from the skull
for sd,k_ in(('Left',1),('Right',-1)):
    i=int(np.argmax(np.where(main&(z>.45)&(y>-.33)&(y<-.22),k_*x+z,-9))); D=np.full(N,9.); D[i]=0; q=[(0.,i)]
    while q:
        d,a=heapq.heappop(q)
        if d>D[a] or d>.2: continue
        for c,w in adj[a]:
            if d+w<D[c]: D[c]=d+w; heapq.heappush(q,(d+w,c))
    e=up(-D,-.17,-.12)*(k_*x>.055)*(z>.425); r=ease(up(k_*x,.068,.098)); print('OUT ear',sd,V[i].round(3),int((e>.5).sum())); W*=(1-e)[:,None]; W[:,ix['Head']]+=e*(1-r); W[:,ix[sd+'Ear']]+=e*r
# the tail along its bones, blended into the rump at its root
tj=np.array([q[:] for q in TAIL])
for i in np.where(tail)[0]:
    d=[]
    for j in range(5): s_=tj[j+1]-tj[j]; u_=np.clip((V[i]-tj[j])@s_/(s_@s_),0,1); d.append((np.linalg.norm(V[i]-tj[j]-s_*u_),j+u_))
    a=min(d)[1]-.5; i0=int(np.floor(a)); fr=a-i0; w=np.zeros(len(names))
    for j,q in((i0,1-fr),(i0+1,fr)): w[ix[f'Tail{min(max(j,0),4)+1}']]+=q
    r=up(y[i],.222,.25); W[i]=W[i]*(1-r)+w*r
# a loose spike, tusk or eye moves as one with the skin it grows from
good=np.where(main)[0]; kd=KDTree(len(good)); [kd.insert(V[i],int(i)) for i in good]; kd.balance()
for J in loose:
    near=sorted((kd.find(V[i])[2],kd.find(V[i])[1]) for i in J)[:max(2,len(J)//3)]; w=np.zeros(len(names))
    for d,j in near: w+=W[j]/(d+.002)
    c=V[J].mean(0)
    if c[1]<-.40 or (c[1]<-.31 and c[2]>.40): w[:]=0; w[ix['Head']]=1
    W[J]=w/w.sum()
W=np.where(W<.01,0,W); np.put_along_axis(W,np.argsort(-W,1)[:,4:],0,1); W/=W.sum(1,keepdims=True)
for v in me.vertices: v.co=Q(v.co)
# --- a closed core inside the neck and one inside the ribs, so the open skin under the mane and the folds of the flank show no daylight in any pose
im=bpy.data.images.load(tex); w_,h_=im.size; P=np.array(im.pixels[:],dtype=np.float32).reshape(h_,w_,4)[:,:,:3]; uv=me.uv_layers[0].data; cand=[]
for f in me.polygons:
    c=sum((uv[l].uv for l in f.loop_indices),Vector((0,0)))/len(f.loop_indices); px_=P[int(c.y%1*h_)%h_,int(c.x%1*w_)%w_]; cand.append((float(px_.mean()),c)) if -.1<f.center.y/S-BACK<.2 or px_.mean()<.12 else 0
bm=bmesh.new(); u=bm.loops.layers.uv.new('UVMap'); CORES=[]
def core_at(at,size,tone,own): # a closed egg of one tone, bending by own(-y) weights
    c=min(cand,key=lambda q:abs(q[0]-tone))[1].copy(); vs=bmesh.ops.create_icosphere(bm,subdivisions=2,radius=1)['verts']
    bm.verts.index_update()
    for v in vs: q=[at[i]+size[i]*v.co[i] for i in range(3)]; v.co=Q(q); CORES.append((v.index,own(-q[1])))
    for f in {f for v in vs for f in v.link_faces}:
        f.smooth=True
        for l in f.loops: l[u].uv=c
def neck_(c): f=float(up(c,.15,.31)); return dict(Chest=max(0,1-2*f),Neck1=1-abs(2*f-1),Neck2=max(0,2*f-1))
def rib_(c): f=float(up(c,-.12,.10)); return dict(Hips=1-f,Spine=f)
core_at((0,-.225,.335),(.115,.10,.105),.10,neck_); core_at((0,-.258,.262),(.078,.058,.058),.10,neck_); core_at((0,.035,.275),(.098,.17,.112),.24,rib_)
CI=dict(CORES); cm=bpy.data.meshes.new('core'); bm.to_mesh(cm); bm.free(); core=bpy.data.objects.new('core',cm); bpy.context.scene.collection.objects.link(core); CW=np.zeros((len(cm.vertices),len(names)))
for i,w in CI.items():
    for n,q in w.items(): CW[i,ix[n]]=q
def groups(o,W):
    o.vertex_groups.clear(); G=[o.vertex_groups.new(name=q) for q in names]
    for i in range(len(W)):
        for c in np.nonzero(W[i])[0]: G[c].add([i],float(W[i,c]),'REPLACE')
groups(body,W); groups(core,CW); m=bpy.data.materials.new(NAME)
for o in(body,core): o.data.materials.clear(); o.data.materials.append(m)
for p in me.polygons: p.material_index=0
only(body,core); bpy.ops.object.join(); body.parent=rig; md=body.modifiers.new('Armature','ARMATURE'); md.object=rig
co=np.array([v.co[:] for v in me.vertices]); print('OUT box',co.min(0).round(3),co.max(0).round(3)); print('OUT bones',len(arm.bones),{q:int((W[:,i]>.4).sum()) for q,i in ix.items()})
bpy.ops.wm.save_as_mainfile(filepath=out)
