# A static animal to a skinned one: skeleton from joints picked on the mesh, bone heat, then the turned head set straight and the feet square, and
# that made the rest pose. Metres, facing -Y, left = +X. blender -b -P rig.py -- <model.fbx> <out.blend>
import bpy,bmesh,sys,os,heapq,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
from beastpose import *
from spec import A,mir
src,out=sys.argv[sys.argv.index('--')+1:]
S=A.S
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
body=[x for x in bpy.data.objects if x.type=='MESH'][0]; body.name=body.data.name=A.name+'_Body'; bpy.context.view_layer.objects.active=body; body.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
me=body.data
for v in me.vertices: v.co=Vector(A.turn(v.co))*S
# the small holes in the hide closed, each new corner with its neighbour's place on the texture
bm=bmesh.new(); bm.from_mesh(me); uv=bm.loops.layers.uv.active; old=set(bm.faces); bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=5); k=0
for f in [f for f in bm.faces if f not in old]:
    k+=1; f.smooth=True; g=[e2 for e in f.edges for e2 in e.link_faces if e2 is not f]
    for l in f.loops:
        n_=[q for q in l.vert.link_loops if q.face in old and q.face in g] or [q for q in l.vert.link_loops if q.face in old]
        l[uv].uv=n_[0][uv].uv
# holes that share a corner with another sheet: closed by hand, seen from outside
left={e for e in bm.edges if e.is_boundary}; mid0=Vector((0,.05*S,.45*S))
while left and not A.tufted:
    e=left.pop(); ch=list(e.verts); go=True
    while go:
        go=False
        for q in list(left):
            for end in(0,-1):
                if ch[end] in q.verts:
                    o_=q.other_vert(ch[end]); left.discard(q); go=True
                    if o_ not in ch: ch.append(o_) if end else ch.insert(0,o_)
                    break
            if go: break
    if 3<=len(ch)<=6 and max((a.co-c.co).length for a in ch for c in ch)<.08*S:
        for tri in range(1,len(ch)-1):
            vs=[ch[0],ch[tri],ch[tri+1]]
            if bm.faces.get(vs): continue
            c=sum((v.co for v in vs),Vector())/3; n_=(vs[1].co-vs[0].co).cross(vs[2].co-vs[0].co); f=bm.faces.new(vs if n_.dot(c-Vector((0,c.y,.45*S)))>0 else vs[::-1]); f.smooth=True; k+=1
            for l in f.loops:
                n_=[q for q in l.vert.link_loops if q.face in old]; l[uv].uv=n_[0][uv].uv
new=[f for f in bm.faces if f not in old]
for f in new: # one place on the texture for a corner's whole patch: the sheet is all scraps
    c=sum((l[uv].uv for l in f.loops),Vector((0,0)))/len(f.loops); a=f.loops[0][uv].uv.copy()
    for l in f.loops: l[uv].uv=a+(l[uv].uv-a)*0
# specks: small faces of the hide painted grey or black take a brown neighbour's colour
if not A.tufted:
    im=bpy.data.images.load(os.path.abspath('work/tex2k.jpg')); w_,h_=im.size; px_=np.array(im.pixels[:],dtype=np.float32).reshape(h_,w_,4)
    def tone(f):
        a=[]; L=[l[uv].uv for l in f.loops]; c=sum(L,Vector((0,0)))/len(L)
        for q in [c]+[c.lerp(u_,.6) for u_ in L]: a.append(px_[int(q.y%1*h_)%h_,int(q.x%1*w_)%w_,:3])
        a=np.array(a); return a
    bad=[]
    for f in bm.faces:
        c=f.calc_center_median()/S
        if c.z>.13 and c.y>-.20 and f.calc_area()<.0012*S*S:
            a=tone(f); sat=(a.max(1)-a.min(1))/np.maximum(a.max(1),1e-3); 
            if (sat<.42).any() or (a.max(1)<.24).any(): bad.append(f)
    B_=set(bad)
    for f in bad:
        near=[g for v in f.verts for g in v.link_faces if g not in B_]; ring2=near or [g for v in f.verts for e in v.link_edges for g in e.other_vert(v).link_faces if g not in B_]
        if not ring2: continue
        g=max(ring2,key=lambda g:float(tone(g)[0][0])); L=[l[uv].uv.copy() for l in g.loops]; c=sum(L,Vector((0,0)))/len(L)
        for i,l in enumerate(f.loops): l[uv].uv=c.lerp(L[i%len(L)],.3)
    print('OUT specks recoloured',len(bad))
bm.to_mesh(me); bm.free(); print('OUT holes closed',k)
P=lambda v: Vector(v)*S
B=[]
def b(n,h,t,p=None): B.append((n,h,t,p))
b('Root',P((0,0,0)),P((0,-.1,0))); t_=[P(q) for q in A.trunk]; b('Hips',t_[0],t_[1],'Root'); b('Spine',t_[1],t_[2],'Hips'); b('Chest',t_[2],t_[3],'Spine')
nk=[P(q) for q in A.neck]
for i in range(3): b(f'Neck{i+1}',nk[i],nk[i+1],'Chest' if i==0 else f'Neck{i}')
hq=rz(A.yaw)@ry(-A.roll); hd=hq@Vector((0,-1,0)); hu=hq@Vector((1,0,0)); hz=hq@Vector((0,0,1)) # the head's own forward, left and up
HP=nk[3]/S; HL=lambda u_,s_,z: (HP+hd*s_+hu*u_+hz*(z-HP.z))*S
b('Head',nk[3],HL(0,*A.head),'Neck3'); t=[P(q) for q in A.tail]
for i in range(5): b(f'Tail{i+1}',t[i],t[i+1],'Hips' if i==0 else f'Tail{i}')
own=('Chest','Hips','Head')
def side(names,L,R,p):
    for sd,J in(('Left',L),('Right',R)):
        q=p
        for i,n in enumerate(names): b(sd+n,P(J[i]),P(J[i+1]),q if q in own else sd+q); q=n
side(('Scapula','UpperArm','Forearm','Hand','Fingers'),A.fore+A.foreL,[mir(q) for q in A.fore]+A.foreR,'Chest')
side(('Thigh','Shin','Metatarsal','Toes'),A.hindL,A.hindR,'Hips')
for sd,x in(('Left',1),('Right',-1)): b(sd+'Ear',HL(x*A.ear[0][0],*A.ear[0][1:]),HL(x*A.ear[1][0],*A.ear[1][1:]),'Head')
arm=bpy.data.armatures.new(A.name); rig=bpy.data.objects.new(A.name,arm); bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=rig; rig.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
for n,hh,tt,p in B:
    e=arm.edit_bones.new(n); e.head=hh; e.tail=tt
    if p: e.parent=arm.edit_bones[p]
    e.align_roll(Vector((0,0,1)) if abs((tt-hh).normalized().z)<.95 else Vector((0,-1,0)))
arm.edit_bones['Root'].use_deform=False; bpy.ops.object.mode_set(mode='OBJECT')
V=np.array([v.co[:] for v in me.vertices])/S; E=np.array([e.vertices[:] for e in me.edges]); N=len(V); x,y,z=V.T; adj=[[] for _ in range(N)]
for a,c in E: d=float(np.linalg.norm(V[a]-V[c])); adj[a].append((c,d)); adj[c].append((a,d))
def flood(seed,ok):
    s=set(int(i) for i in seed); st=list(s)
    while st:
        a=st.pop()
        for c,_ in adj[a]:
            if c not in s and ok[c]: s.add(c); st.append(c)
    r=np.zeros(N,bool); r[list(s)]=1; return r
def geo(seed,far=9):
    D=np.full(N,9.); q=[(0.,int(i)) for i in seed]
    for _,i in q: D[i]=0
    heapq.heapify(q)
    while q:
        d,a=heapq.heappop(q)
        if d>D[a] or d>far: continue
        for c,w in adj[a]:
            if d+w<D[c]: D[c]=d+w; heapq.heappush(q,(d+w,c))
    return D
lab=-np.ones(N,int); k=0
for i in range(N):
    if lab[i]<0: lab[flood([i],np.ones(N,bool))]=k; k+=1
main=lab==np.bincount(lab).argmax(); loose=[np.where(lab==j)[0] for j in range(k) if not main[lab==j].any()]
tail=np.zeros(N,bool)
if A.tailseed: tail=flood([int(np.argmax(np.where(main,y,-9)))],~((z>A.tailz)&(y<A.taily)))&main
for J in loose:
    c=V[J].mean(0)
    if c[1]>A.taily and c[2]>A.tailz and abs(c[0])<.045 and len(J)>100: tail[J]=1
loose=[J for J in loose if not tail[J].any()]; print('OUT tail',int(tail.sum()),'loose parts',len(loose))
# bone heat, on the skin with its holes closed
px=body.copy(); px.data=me.copy(); bpy.context.scene.collection.objects.link(px); bm=bmesh.new(); bm.from_mesh(px.data); bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=100); bm.to_mesh(px.data); bm.free(); assert len(px.data.vertices)==N
bpy.ops.object.select_all(action='DESELECT'); px.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active=rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names=[q.name for q in arm.bones if q.use_deform]; ix={n:i for i,n in enumerate(names)}; gn={g.index:g.name for g in px.vertex_groups}; W=np.zeros((N,len(names)))
for v in px.data.vertices:
    for g in v.groups:
        if gn[g.group] in ix: W[v.index,ix[gn[g.group]]]=g.weight
bpy.data.objects.remove(px); print('OUT unheated',int((W.sum(1)<1e-4).sum()),'of',N)
if (W.sum(1)<1e-4).mean()>.5: # heat found no way: nearest bones instead
    for n in names:
        q=arm.bones[n]; a,c=np.array(q.head_local)/S,np.array(q.tail_local)/S; u=np.clip((V-a)@(c-a)/((c-a)@(c-a)),0,1); W[:,ix[n]]=1/(np.linalg.norm(V-a-u[:,None]*(c-a),axis=1)+.02)**4
def zero(mk,f): W[np.ix_(np.where(mk)[0],[i for i,q in enumerate(names) if f(q)])]=0
FR=('Scapula','UpperArm','Forearm','Hand','Fingers'); HD=('Thigh','Shin','Metatarsal','Toes'); every=np.ones(N,bool)
legb=lambda sd:(lambda q:q.startswith(sd) and not q.endswith('Ear'))
zero(x<-.004,legb('Left')); zero(x>.004,legb('Right')); zero(~tail,lambda q:q.startswith('Tail') and q!='Tail1'); zero(~tail&(y<A.taily-.06),lambda q:q=='Tail1'); zero(every,lambda q:q.endswith('Ear'))
zero(y>A.foreback,lambda q:q.endswith(FR)); zero(y<A.hindfront,lambda q:q.endswith(HD)); zero((y<A.necky[0])&(z>A.necky[1]),lambda q:not q.startswith(('Head','Neck','Left','Right'))); zero((y<A.noleg[0])&(z>A.noleg[1]),lambda q:q.endswith(FR)); zero(tail,lambda q:q.endswith(HD)); zero(y>.05,lambda q:q.startswith(('Neck','Head')))
s=W.sum(1); s=np.where(main,s,0); ok=np.where(s>1e-6)[0]; kd=KDTree(len(ok)); [kd.insert(V[i],int(i)) for i in ok]; kd.balance()
for i in np.where(s<=1e-6)[0]: W[i]=W[kd.find(V[i])[1]]
W/=W.sum(1,keepdims=True)
deg=np.maximum(np.bincount(E.ravel(),minlength=N),1).astype(float)[:,None]
def smooth(W,mk,it,a=.5):
    for _ in range(it): A=np.zeros_like(W); np.add.at(A,E[:,0],W[E[:,1]]); np.add.at(A,E[:,1],W[E[:,0]]); W=np.where(mk[:,None],W*(1-a)+a*A/deg,W)
    return W
W=smooth(W,every,2); W=smooth(W,(z>A.soft)&~tail,4)
# the arm bone lies inside the body: the skin over it slides, so most of its pull there goes to the blade and the chest
ub=np.clip((z-A.arm[0])/(A.arm[1]-A.arm[0]),0,1)*(y<.05)*(y>A.arm[2])
for sd in('Left','Right'):
    for b_,k_ in(('UpperArm',.68),('Forearm',.8)): mv=W[:,ix[sd+b_]]*ub*k_; W[:,ix[sd+b_]]-=mv; W[:,ix[sd+'Scapula']]+=mv*.55; W[:,ix['Chest']]+=mv*.45
W=smooth(W,(ub>.01)|((z>A.soft)&(y<.0)),4)
# hooves are hard, up to the hair that falls over them
for i in np.where((z<A.hoof)&~tail)[0]: q=('Left' if x[i]>0 else 'Right')+('Fingers' if y[i]<0 else 'Toes'); W[i]=0; W[i,ix[q]]=1
# the skull is hard: everything ahead of the throat in the head's own frame, its horns and forelock
R=V-np.array(HP); hs=R@np.array(hd); hl=R@np.array(hu); up=lambda a,lo,hi:np.clip((a-lo)/(hi-lo),0,1)
hz_=R@np.array(hz)+HP.z; hard=np.asarray(A.hard(hs,z,y,up),float); hard=hard*hard*(3-2*hard)
W*=(1-hard)[:,None]; W[:,ix['Head']]+=hard; W=smooth(W,(hard>.02)&(hard<.98),3)
for sd,sx in(('Left',1),('Right',-1)):
    a0,a1,b0,b1=A.earlen; i=int(np.argmax(np.where(A.eartip(sx*hl,hs,hz_)&main,sx*hl+(hz_ if not A.tailseed else 0),-9))); d=geo([i],.25); e=up(-d,-a0,-a1)*A.earok(sx*hl,hz_); print('OUT ear',sd,V[i].round(3),int((e>.5).sum())); q=up(abs(hl),b0,b1)
    W*=(1-e)[:,None]; W[:,ix['Head']]+=e*(1-q); W[:,ix[sd+'Ear']]+=e*q
# the tail along its own bones, blended into the rump at its root
tj=np.array([q[:] for q in t])/S; TN=[f'Tail{j+1}' for j in range(5)]
for i in np.where(tail)[0]:
    p=V[i]; d=[]
    for j in range(5): s_=tj[j+1]-tj[j]; u_=np.clip((p-tj[j])@s_/(s_@s_),0,1); d.append((np.linalg.norm(p-tj[j]-s_*u_),j+u_))
    a=min(d)[1]-.5; i0=int(np.floor(a)); fr=a-i0; w=np.zeros(len(names))
    for j,q in((i0,1-fr),(i0+1,fr)): w[ix[TN[min(max(j,0),4)]]]+=q
    r=up(y[i],*A.tailblend) if main[i] else 1; W[i]=W[i]*(1-r)+w*r
if A.tailseed: W=smooth(W,(y>.36)&(y<.46)&(z>.54),3)
# a loose tuft moves as one with the skin it grows from
ok=np.where(main)[0]; kd=KDTree(len(ok)); [kd.insert(V[i],int(i)) for i in ok]; kd.balance()
for J in loose:
    c=V[J].mean(0); w=np.zeros(len(names)); far=[]
    for i in J:
        for _,j,d in kd.find_n(V[i],3): w+=W[j]/(d+.002)
    if HP.z-.02<c[2] and c[1]<HP.y+.03: w=np.zeros(len(names)); w[ix['Head']]=1; q=min((('Left',1),('Right',-1)),key=lambda q:-q[1]*((c-np.array(HP))@np.array(hu))); 
    if HP.z-.02<c[2] and c[1]<HP.y+.03 and A.earok(abs((c-np.array(HP))@np.array(hu)),c[2]) and (c[2]>.93): w[:]=0; w[ix[q[0]+'Ear']]=1
    W[J]=w/w.sum()
def lim(W): W=W.copy(); np.put_along_axis(W,np.argsort(-W,1)[:,4:],0,1); return W/W.sum(1,keepdims=True)
W=lim(W); body.vertex_groups.clear(); G=[body.vertex_groups.new(name=q) for q in names]
for i in range(N):
    for c_ in np.nonzero(W[i]>1e-3)[0]: G[c_].add([i],float(W[i,c_]),'REPLACE')
body.modifiers.clear(); body.parent=rig; md=body.modifiers.new('Armature','ARMATURE'); md.object=rig; md.use_deform_preserve_volume=True
if me.has_custom_normals: bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=body; body.select_set(True); bpy.ops.mesh.customdata_custom_splitnormals_clear()
for f_ in me.polygons: f_.use_smooth=True; f_.material_index=0
# straight and square: the head's middle plane onto the body's, each pair of feet side by side, the tail hanging in the middle
r=Beast(rig)
def straight(n1):
    r.reset(); r.trunk(); part=(-A.yaw-n1)/3
    r.set('Neck1',rz(n1)); r.set('Neck2',rz(part*.7)); r.set('Neck3',rz(part)); r.world('Head',hq.inverted()); q=HL(0,*A.mid); return (r.P['Head']+r.R['Head']@(q-r.H['Head'])).x
lo,hi=-25,25
if (straight(lo)>0)==(straight(hi)>0): print('OUT neck cannot reach the middle',straight(lo),straight(hi))
for _ in range(40):
    mid_=(lo+hi)/2
    if (straight(mid_)>0)==(straight(-25)>0): lo=mid_
    else: hi=mid_
print('OUT neck1 turn',round(lo,1),'muzzle off centre',round(straight(lo),4))
lean=lambda n:math.degrees(math.atan2((r.T[n]-r.H[n]).y,-(r.T[n]-r.H[n]).z))
for fr,e,c in((1,'Fingers','Hand'),(0,'Toes','Metatarsal')):
    m_=(lean('Left'+c)+lean('Right'+c))/2; h_=(lean('Left'+e)+lean('Right'+e))/2
    for sd,sx in(('Left',1),('Right',-1)): g=P(A.feet[e]); g.x*=sx; r.leg(sd,fr,g-r.T[sd+e],m_-lean(sd+c),h_-lean(sd+e)); print('OUT squared',sd,e,'cannon',round(m_-lean(sd+c),1),'foot',round(h_-lean(sd+e),1),'short',round(r.short*100,1),'cm')
r.set('Tail1',Quaternion()); r.set('Tail2',Quaternion()); d=r.T['Tail5']-r.H['Tail3']; r.set('Tail3',ry(math.degrees(math.atan2(d.x,-d.z)))); r.apply(); bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=body; body.select_set(True); bpy.ops.object.modifier_apply(modifier='Armature')
bpy.context.view_layer.objects.active=rig; bpy.ops.object.mode_set(mode='POSE'); bpy.ops.pose.armature_apply(selected=False); bpy.ops.object.mode_set(mode='EDIT')
eb=arm.edit_bones # left and right made one
for e in eb:
    if e.name.startswith('Left'):
        o=eb['Right'+e.name[4:]]; h=(e.head+Vector((-o.head.x,o.head.y,o.head.z)))/2; q=(e.tail+Vector((-o.tail.x,o.tail.y,o.tail.z)))/2
        print('OUT pair',e.name,'apart',round((e.head-Vector((-o.head.x,o.head.y,o.head.z))).length*100,1),'cm') if (e.head-Vector((-o.head.x,o.head.y,o.head.z))).length>.03 else 0
        e.head=h; e.tail=q; o.head=Vector((-h.x,h.y,h.z)); o.tail=Vector((-q.x,q.y,q.z))
    elif not e.name.startswith('Right'): e.head.x=0; e.tail.x=0
for e in eb: e.align_roll(Vector((0,0,1)) if abs((e.tail-e.head).normalized().z)<.95 else Vector((0,-1,0)))
bpy.ops.object.mode_set(mode='OBJECT'); md=body.modifiers.new('Armature','ARMATURE'); md.object=rig
co=np.array([v.co[:] for v in me.vertices]); print('OUT box',co.min(0).round(3),co.max(0).round(3)); print('OUT bones',len(arm.bones),{q:int((W[:,i]>.4).sum()) for q,i in ix.items()})
bpy.ops.wm.save_as_mainfile(filepath=out)
