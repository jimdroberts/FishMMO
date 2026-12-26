# The static frog to a skinned one. Its folded thigh and shin came as one lump, which cannot unfold: they are taken off and made anew as a thigh
# and a shin, bound half open so that they both fold flat and stretch straight; its own feet, warts and skin stay.
# Metres, facing -Y, left = +X. blender -b -P frogrig.py -- <model.fbx> <out.blend>
import bpy,bmesh,sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
from frogpose import *
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=src)
body=[x for x in bpy.data.objects if x.type=='MESH'][0]; body.name=body.data.name='Frog_Body'; bpy.context.view_layer.objects.active=body; body.select_set(True)
bpy.ops.object.transform_apply(location=True,rotation=True,scale=True); me=body.data
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
me.uv_layers[0].name='UVMap'; bm=bmesh.new(); bm.from_mesh(me); uv=bm.loops.layers.uv.active; part=bm.verts.layers.int.new('part') # 0 skin, 1/2 left/right thigh+shin, 3/4 foot, 5 wart
def islands(vs):
    seen=set(); o=[]
    for v in vs:
        if v in seen: continue
        st=[v]; seen.add(v); c=[]
        while st:
            q=st.pop(); c.append(q)
            for e in q.link_edges:
                w=e.other_vert(q)
                if w not in seen: seen.add(w); st.append(w)
        o.append(c)
    return sorted(o,key=len,reverse=True)
I=islands(bm.verts); skin=set(I[0]); warts=I[1:]
for c in warts:
    for v in c: v[part]=5
print('OUT warts',len(warts))
# -- the lump off: everything outside the flank's own line, behind the elbows
ZF=[(.06,.125),(.10,.135),(.14,.155),(.18,.175),(.22,.190),(.26,.205),(.30,.222),(.345,.245)]
def flank(y,z): 
    x=float(np.interp(z,[a for a,_ in ZF],[b for _,b in ZF])); return x+.055*max(0,min(1,(.17-y)/.09))-.07*max(0,min(1,(y-.40)/.08))
foot=set()
for v in skin:
    x,y,z=v.co
    if abs(x)>.15 and y>.13 and z<.079: foot.add(v)
lump={v for v in skin if v not in foot and v.co.y>.05 and v.co.z<.345 and abs(v.co.x)>flank(v.co.y,v.co.z) }
# only what hangs together with the knee
def grow(seed,ok):
    st=list(seed); s=set(st)
    while st:
        q=st.pop()
        for e in q.link_edges:
            w=e.other_vert(q)
            if w in ok and w not in s: s.add(w); st.append(w)
    return s
left=set(lump); lump=set()
while left:
    c=grow([next(iter(left))],left); left-=c
    if len(c)>=12: lump|=c
print('OUT lump',len(lump),'foot',len(foot))
lumpT=BVHTree.FromPolygons([v.co.copy() for v in bm.verts],[[v.index for v in f.verts] for f in bm.faces if any(v in lump for v in f.verts)])
skinT=BVHTree.FromPolygons([v.co.copy() for v in bm.verts],[[v.index for v in f.verts] for f in bm.faces if f.verts[0] in skin and not any(v in lump for v in f.verts)])
onleg=[]
for c in warts:
    m=sum((v.co for v in c),Vector())/len(c)
    if m.y>.03 and m.z<.37 and lumpT.find_nearest(m)[3]<=skinT.find_nearest(m)[3]+.002: onleg.append((c,m))
print('OUT warts on the legs',len(onleg))
bmesh.ops.split_edges(bm,edges=[e for e in bm.edges if (e.verts[0] in foot)!=(e.verts[1] in foot) and False])
bmesh.ops.delete(bm,geom=list(lump),context='VERTS')
cut=[f for f in bm.faces if any(v in foot for v in f.verts) and not all(v in foot for v in f.verts)]; bmesh.ops.delete(bm,geom=cut,context='FACES')
bmesh.ops.delete(bm,geom=[v for v in bm.verts if not v.link_faces],context='VERTS')
isl=islands([v for v in bm.verts if v[part]==0]); skin=set(isl[0]); keep=[]
for c in isl[1:]:
    m=sum((v.co for v in c),Vector())/len(c)
    if len(c)>40 and m.z<.08:
        keep.append(c)
        for v in c: v[part]=3 if m.x>0 else 4
    else: bmesh.ops.delete(bm,geom=c,context='VERTS')
print('OUT feet',[len(c) for c in keep])
BROWN=(1.02,1.24); swatch=lambda u,v:(u,1+1/16+v/4) # above the tack's strip: the thigh's skin at u 0-.5, the shin's at .5-1
new=set()
def order(edges):
    """The edges of a rim as one ring of corners."""
    e=edges[0]; ring=[e.verts[0],e.verts[1]]; left=set(edges)-{e}
    while left:
        n=next((q for q in left if ring[-1] in q.verts),None)
        if n is None: break
        left.discard(n); w=n.other_vert(ring[-1])
        if w is ring[0]: break
        ring.append(w)
    return ring,len(left)
def dome(ring,nn,high,at):
    c=sum((v.co for v in ring),Vector())/len(ring); rows=[ring]; fs=[]; n=len(ring)
    for k in (.72,.44,.18): rows.append([bm.verts.new(c.lerp(v.co,k)+nn*(high*(1-k*k))) for v in ring])
    top=bm.verts.new(c+nn*high)
    for r0,r1 in zip(rows,rows[1:]):
        for i in range(n): fs.append(bm.faces.new((r0[i],r0[(i+1)%n],r1[(i+1)%n],r1[i])))
    for i in range(n): fs.append(bm.faces.new((rows[-1][i],rows[-1][(i+1)%n],top)))
    for r in rows[1:]:
        for v in r: v[part]=ring[0][part]
    top[part]=ring[0][part]; bm.normal_update()
    if sum(f.normal.dot(nn)*f.calc_area() for f in fs)<0: [f.normal_flip() for f in fs]
    for f in fs:
        f.smooth=True; new.add(f)
        for l in f.loops: l[uv].uv=at(l.vert.co)
def close(edges,where):
    """A hole closed: small ones flat, in the colour about them; the flank as round as it is about the hole, green over brown."""
    if where!='flank':
        if where=='foot': # its rim is where the lump was cut off: laid down round the heel, under the shin's end
            vs=list({v for e in edges for v in e.verts}); c=sum((v.co for v in vs),Vector())/len(vs)
            for v in vs: q=v.co.lerp(c,.12); v.co=Vector((q.x,q.y,min(q.z,.058)))
            ring,over=order(edges); print('OUT foot rim',len(ring),'left over',over)
            if over==0: dome(ring,Vector((0,0,1)),.026,lambda q:swatch(.985,.5)); return
        own=Vector(swatch(.985,.5)) if where=='foot' else edges[0].link_faces[0].loops[0][uv].uv.copy(); fs=bmesh.ops.holes_fill(bm,edges=edges,sides=0)['faces']
        for f in fs:
            f.smooth=True; new.add(f)
            for l in f.loops: l[uv].uv=own if where=='foot' else next((q[uv].uv.copy() for q in l.vert.link_loops if q.face not in fs),own)
        return
    ring,over=order(edges); print('OUT flank rim',len(ring),'left over',over)
    for _ in range(2): # an even rim
        co=[v.co.copy() for v in ring]
        for i,v in enumerate(ring): v.co=co[i].lerp((co[i-1]+co[(i+1)%len(co)])/2,.35)
    sg=1 if ring[0].co.x>0 else -1; dome(ring,Vector((sg,.15,-.30)).normalized(),A.bulge,lambda q:swatch(.05+.6*q.y,.46-.22*max(0,min(1,(q.z-.17)/.13))))
def rims(vs):
    ed=[e for e in bm.edges if e.is_boundary and e.verts[0] in vs]; seen=set(); o=[]
    for e in ed:
        if e in seen: continue
        st=[e]; seen.add(e); c=[]
        while st:
            q=st.pop(); c.append(q)
            for v in q.verts:
                for g in v.link_edges:
                    if g.is_boundary and g not in seen and g.verts[0] in vs: seen.add(g); st.append(g)
        o.append(c)
    return sorted(o,key=len,reverse=True)
for c in rims(skin): close(c,'flank' if len(c)>8 else 'small'); print('OUT hole',len(c)) if len(c)>8 else 0
for c in keep:
    for i,h in enumerate(rims(set(c))): close(h,'small' if i else 'foot')
for v in bm.verts:
    if v[part]==0: pass
# -- metres, and the hind feet down onto the ground the forefeet stand on
H,K,An,Bl,To=(A.hip,A.knee,A.ankle,A.ball,A.toe); l1=(K-H).length; l2=(An-K).length; print('OUT thigh %.3f shin %.3f foot %.3f'%(l1*S,l2*S,(Bl-An).length*S))
bK=H+Vector(A.bknee).normalized()*l1; bA=bK+Vector(A.bshin).normalized()*l2; shift=bA-An # the feet move, unturned, to where the open leg holds them
mir=lambda v:Vector((-v[0],v[1],v[2]))
for v in bm.verts:
    if v[part] in(3,4): d=shift if v[part]==3 else mir(shift); v.co=v.co+d-Vector((0,0,A.lift*.62))
# -- the legs: rings along hip, knee, ankle; radii (across the leg's plane, in it)
fr=lambda d,n:frame_(d,n)
def frame_(d,n):
    d=Vector(d).normalized(); n=Vector(n); n=(n-d*n.dot(d)).normalized(); return d,n,d.cross(n)
nB=(bK-H).cross(bA-bK).normalized(); nS=(K-H).cross(An-K).normalized()
TH=[(-.20,.050),(-.10,.082),(.06,.098),(.24,.106),(.42,.103),(.60,.090),(.76,.074),(.88,.064)] # how far along the thigh, how thick
SH=[(.10,.062),(.22,.068),(.36,.070),(.50,.062),(.64,.050),(.78,.039),(.89,.035),(.965,.035),(1.0,.027)]
N_=12; WT={} # vertex -> weights
def leg(side):
    f=(lambda v:Vector(v)) if side=='Left' else mir; rows=[]; info=[]
    d1,n1,c1=frame_(bK-H,nB); d2,n2,c2=frame_(bA-bK,nB); mid=(d1+d2).normalized(); 
    for t,q in TH: rows.append((H+d1*(l1*t),d1,q,(t*l1,0))); info.append(('Thigh',1 if t<.7 else .92 if t<.8 else .78))
    # round the knee
    rows.append((bK-d1*.012+(d1-d2).normalized()*.010,(d1*1.3+d2).normalized(),.060,(l1*.97,0))); info.append(('Thigh',.58))
    rows.append((bK+d2*.012+(d1-d2).normalized()*.010,(d1+d2*1.3).normalized(),.060,(l1*1.03,0))); info.append(('Thigh',.42))
    for t,q in SH: rows.append((bK+d2*(l2*t),d2,q,(l1+t*l2,1))); info.append(('Thigh',.22 if t<.15 else .08 if t<.3 else 0))
    L_=[]; tot=l1+l2; nr=len(rows); out_=1
    for i,((c,d,q,(s_,k)),w) in enumerate(zip(rows,info)):
        d,n,e=frame_(d,nB); ring=[]
        for j in range(N_):
            a=2*math.pi*(j+.5)/N_; ca,sa=math.cos(a),math.sin(a) # n: out of the leg's plane; e: in it
            v=bm.verts.new(f(c+n*(ca*q*.93)+e*(sa*q*1.05))); v[part]=1 if side=='Left' else 2; ring.append(v); m={side+'Thigh':w[1],side+'Shin':1-w[1]}
            if i>=nr-3: z_=(.25,.6,.85)[i-nr+3]; m={side+'Shin':1-z_,side+'Metatarsal':z_}
            WT[v]=m
        L_.append(ring)
    caps=[]
    for ring,(c,d,q,_),sg in((L_[0],rows[0],-1),(L_[-1],rows[-1],1)):
        v=bm.verts.new(f(c+d.normalized()*(sg*q*(.45 if sg<0 else .6)))); v[part]=ring[0][part]; WT[v]=WT[ring[0]]; caps.append(v)
    def put(vs,us):
        fa=bm.faces.new(vs if side=='Left' else vs[::-1]); fa.smooth=True; new.add(fa)
        us=us if side=='Left' else us[::-1]
        for l,(u_,v_) in zip(fa.loops,us): l[uv].uv=swatch(u_,v_)
    U=[.01+.98*max(0,(r[3][0]+.2*l1))/(tot+.2*l1) for r in rows]
    for i in range(nr-1):
        for j in range(N_): j2=(j+1)%N_; put([L_[i][j],L_[i][j2],L_[i+1][j2],L_[i+1][j]],[(U[i],(j+.02)/N_),(U[i],(j+.98)/N_),(U[i+1],(j+.98)/N_),(U[i+1],(j+.02)/N_)])
    for j in range(N_): j2=(j+1)%N_; put([caps[0],L_[0][j2],L_[0][j]],[(.005,(j+.5)/N_),(U[0],(j+1)/N_),(U[0],j/N_)]); put([caps[1],L_[-1][j],L_[-1][j2]],[(.995,(j+.5)/N_),(U[-1],j/N_),(U[-1],(j+1)/N_)])
leg('Left'); leg('Right')
# which way the ring's j runs: the outside of the leg must be green. The swatch is painted for this (frogskin.sh), its middle outside.
d1,n1,c1=frame_(bK-H,nB); print('OUT leg plane normal, bound',[round(q,2) for q in nB],'sitting',[round(q,2) for q in nS])
# -- the lump's warts, onto the new legs where they sat on the old
from dragonpose import turn as turnq
bm.normal_update(); bm.verts.ensure_lookup_table(); bm.faces.ensure_lookup_table(); bm.verts.index_update()
legT={k:BVHTree.FromPolygons([v.co.copy() for v in bm.verts],[[v.index for v in f.verts] for f in bm.faces if f.verts[0][part]==k]) for k in(1,2)}; lost=0
for c,m in [([v for v in c if v.is_valid],m) for c,m in onleg]:
    k=1 if m.x>0 else 2; f=(lambda v:Vector(v)) if k==1 else mir; p=f(m); o=[]
    for nme,a0,b0,a1,b1 in(('Thigh',H,K,H,bK),('Shin',K,An,bK,bA)):
        u=max(0,min(1,(p-a0).dot(b0-a0)/(b0-a0).length_squared)); o.append(((p-a0-(b0-a0)*u).length-(.095 if nme=='Thigh' else .06),nme,a0,b0,a1,b1,u))
    _,nme,a0,b0,a1,b1,u=min(o); R=turnq(b0-a0,nS,b1-a1,nB); axis=a1+(b1-a1)*u; q=a1+R@(p-a0); dr=q-axis; dr=(dr-(b1-a1).normalized()*dr.dot((b1-a1).normalized())).normalized()
    if not c: continue
    if u<.04 or u>.93: bmesh.ops.delete(bm,geom=[v for v in c if v.is_valid],context='VERTS'); lost+=1; continue
    h=legT[k].ray_cast(f(axis+dr*.3),f(-dr)); 
    if not h[0]: bmesh.ops.delete(bm,geom=[v for v in c if v.is_valid],context='VERTS'); lost+=1; continue
    if legT[k].find_nearest(h[0])[3]>.01 or (h[0]-f(axis)).length>.13 or u>.88: bmesh.ops.delete(bm,geom=c,context='VERTS'); lost+=1; continue # not on the leg proper
    for v in c: v.co=f(R@(f(v.co)-p))+h[0]; WT[v]={('Left' if k==1 else 'Right')+nme:1}
# a wart that sat in the old leg's crease is painted dark: it takes a bright one's colour
im=bpy.data.images.load(os.path.abspath('work/tex2k.jpg')); w_,h_=im.size; pxl=np.array(im.pixels[:],dtype=np.float32).reshape(h_,w_,4)
def tone(c):
    fs={f for v in c for f in v.link_faces}; a=[l[uv].uv for f in fs for l in f.loops]; m=sum(a,Vector((0,0)))/len(a); cs=[sum((l[uv].uv for l in f.loops),Vector((0,0)))/len(f.loops) for f in fs]; return float(np.mean([pxl[int(q.y*h_)%h_,int(q.x*w_)%w_,1] for q in cs])),fs
good=[t for t in (tone(c) for c in warts if len(c)>8 and all(v.is_valid for v in c)) if t[0]>.60]; print('OUT bright warts',len(good)); dark=0
src_=max((f for t in good for f in t[1]),key=lambda f:f.calc_area()); L=[l[uv].uv.copy() for l in src_.loops]; mid_=sum(L,Vector((0,0)))/len(L)
for c,m in onleg:
    c=[v for v in c if v.is_valid]
    if c and tone(c)[0]<.52:
        dark+=1
        for f in {f for v in c for f in v.link_faces}:
            for i,l in enumerate(f.loops): l[uv].uv=mid_.lerp(L[i%len(L)],.5)
print('OUT warts lost',lost,'recoloured',dark)
bm.verts.index_update(); W0={v.index:w for v,w in WT.items() if v.is_valid}
for v in bm.verts: v.co*=S
bm.normal_update(); bm.to_mesh(me); P0=[v[part] for v in bm.verts]; bm.free()
for f_ in me.polygons: f_.use_smooth=True; f_.material_index=0
# -- the skeleton
arm=bpy.data.armatures.new('Frog'); rig=bpy.data.objects.new('Frog',arm); bpy.context.scene.collection.objects.link(rig); B=[]
def b(n,h,t,p=None): B.append((n,Vector(h)*S,Vector(t)*S,p))
t=A.trunk; b('Root',(0,0,0),(0,-.1,0)); b('Hips',t[0],t[1],'Root'); b('Spine',t[1],t[2],'Hips'); b('Chest',t[2],t[3],'Spine'); b('Neck1',A.neck[0],A.neck[1],'Chest'); b('Head',A.neck[1],A.neck[2],'Neck1'); b('Throat',*A.throat,'Neck1')
dz=Vector((0,0,-A.lift*.62))
for sd,f in(('Left',Vector),('Right',mir)):
    q='Chest'
    for i,n in enumerate(('Scapula','UpperArm','Forearm','Hand','Fingers')): b(sd+n,f(A.fore[i]),f(A.fore[i+1]),q); q=sd+n
    b(sd+'Thigh',f(H),f(bK),'Hips'); b(sd+'Shin',f(bK),f(bA),sd+'Thigh'); b(sd+'Metatarsal',f(bA),f(Bl+shift),sd+'Shin'); b(sd+'Toes',f(Bl+shift),f(To+shift),sd+'Metatarsal')
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=rig; rig.select_set(True); bpy.ops.object.mode_set(mode='EDIT')
for n,hh,tt,p in B:
    e=arm.edit_bones.new(n); e.head=hh; e.tail=tt
    if p: e.parent=arm.edit_bones[p]
    e.align_roll(Vector((0,0,1)) if abs((tt-hh).normalized().z)<.95 else Vector((0,-1,0)))
arm.edit_bones['Root'].use_deform=False; bpy.ops.object.mode_set(mode='OBJECT')
# -- weights. The body: bone heat on its own skin; the hind feet by hand; warts with the skin they grow from
names=[q.name for q in arm.bones if q.use_deform]; ix={n:i for i,n in enumerate(names)}; N=len(me.vertices); P0=np.array(P0); V=np.array([v.co[:] for v in me.vertices])/S; W=np.zeros((N,len(names)))
px=body.copy(); px.data=me.copy(); bpy.context.scene.collection.objects.link(px); bm=bmesh.new(); bm.from_mesh(px.data); idl=bm.verts.layers.int.new('id')
for v in bm.verts: v[idl]=v.index
bmesh.ops.delete(bm,geom=[v for v in bm.verts if P0[v.index]!=0],context='VERTS'); bmesh.ops.holes_fill(bm,edges=[e for e in bm.edges if e.is_boundary],sides=100); bm.to_mesh(px.data); ids=[v[idl] for v in bm.verts]; bm.free()
no=('Thigh','Shin','Metatarsal','Toes','Throat','Scapula')
for q in arm.bones:
    if q.name.endswith(no): q.use_deform=False
bpy.ops.object.select_all(action='DESELECT'); px.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active=rig; bpy.ops.object.parent_set(type='ARMATURE_AUTO')
for q in arm.bones: q.use_deform=q.name!='Root'
gn={g.index:g.name for g in px.vertex_groups}
for v,i in zip(px.data.vertices,ids):
    for g in v.groups:
        if gn[g.group] in ix: W[i,ix[gn[g.group]]]=g.weight
bpy.data.objects.remove(px); x,y,z=V.T; sk=P0==0; print('OUT unheated',int(((W.sum(1)<1e-4)&sk).sum()),'of',int(sk.sum()))
def zero(mk,f): W[np.ix_(np.where(mk)[0],[i for i,q in enumerate(names) if f(q)])]=0
ar=('UpperArm','Forearm','Hand','Fingers')
for sd,sg in(('Left',1),('Right',-1)): zero(sg*x<.13,lambda q:q.startswith(sd)); zero(y>.06,lambda q:q.startswith(sd)); zero((sg*x<.20)&(z<.33)&(y>-.30),lambda q:q.startswith(sd) and q.endswith(ar)); zero(z>.56,lambda q:q.startswith(sd))
ok=np.where(sk&(W.sum(1)>1e-5))[0]; kd=KDTree(len(ok)); [kd.insert(V[i],int(i)) for i in ok]; kd.balance()
for i in np.where(sk&(W.sum(1)<=1e-5))[0]: W[i]=W[kd.find(V[i])[1]]
W[sk]/=W[sk].sum(1,keepdims=True); E=np.array([e.vertices[:] for e in me.edges]); E=E[sk[E[:,0]]&sk[E[:,1]]]; deg=np.maximum(np.bincount(E.ravel(),minlength=N),1).astype(float)[:,None]
def smooth(W,mk,it,a=.5):
    for _ in range(it): Q=np.zeros_like(W); np.add.at(Q,E[:,0],W[E[:,1]]); np.add.at(Q,E[:,1],W[E[:,0]]); W=np.where(mk[:,None],W*(1-a)+a*Q/deg,W)
    return W
W=smooth(W,sk,2); W=smooth(W,sk&(abs(x)<.20)&(y>-.2),6); W=smooth(W,sk&(z>.28)&(z<.52)&(y>-.24)&(y<.06),3)
up=lambda a,lo,hi:np.clip((a-lo)/(hi-lo),0,1); ss=lambda a:a*a*(3-2*a)
hard=ss(up(-y+.35*(z-.55),.235,.30))*sk*up(z,.33,.42); W*=(1-hard)[:,None]; W[:,ix['Head']]+=hard # the skull and the jaw are hard
th=np.exp(-(((y+.235)/.075)**2+((z-.385)/.055)**2+(x/.12)**2))*sk*.85; W*=(1-th)[:,None]; W[:,ix['Throat']]+=th
for i in range(N):
    if P0[i] in(3,4):
        s_='Left' if P0[i]==3 else 'Right'; yb=(Bl+shift).y; k=float(up(yb+.02-y[i],0,.04)); W[i]=0; W[i,ix[s_+'Metatarsal']]=1-k; W[i,ix[s_+'Toes']]=k
    if P0[i] in(1,2):
        W[i]=0
        for q,w in W0[i].items(): W[i,ix[q]]=w
sf=[p.vertices[:] for p in me.polygons if P0[p.vertices[0]]==0]; skT=BVHTree.FromPolygons([v.co.copy() for v in me.vertices],sf)
adj=[[] for _ in range(N)]
for e in me.edges: a_,c_=e.vertices; adj[a_].append(c_); adj[c_].append(a_)
seen=np.zeros(N,bool)
for i in np.where(P0==5)[0]:
    if seen[i]: continue
    st=[i]; seen[i]=1; J=[]
    while st:
        q=st.pop(); J.append(q)
        for c_ in adj[q]:
            if not seen[c_]: seen[c_]=1; st.append(c_)
    if J[0] in W0:
        w=np.zeros(len(names)); [w.__setitem__(ix[q],k) for q,k in W0[J[0]].items()]
    else:
        q,_,f_,_=skT.find_nearest(Vector(V[J].mean(0)*S)); w=W[list(sf[f_])].mean(0)
    W[J]=w
W[np.arange(N)[:,None],np.argsort(-W,1)[:,4:]]=0; W/=W.sum(1,keepdims=True)
body.vertex_groups.clear(); G=[body.vertex_groups.new(name=q) for q in names]
for i in range(N):
    for c_ in np.nonzero(W[i]>1e-3)[0]: G[c_].add([i],float(W[i,c_]),'REPLACE')
at=me.attributes.new('partid','INT','POINT'); at.data.foreach_set('value',P0.astype(np.int32))
body.modifiers.clear(); body.parent=rig; md=body.modifiers.new('Armature','ARMATURE'); md.object=rig
for l in me.uv_layers[0].data: l.uv.y/=A.tall # its texture, the tack's strip over it, the new legs' skin over that (frogskin.sh)
me.calc_loop_triangles(); print('OUT triangles',len(me.loop_triangles),'bones',len(arm.bones),{q:int((W[:,i]>.4).sum()) for q,i in ix.items()})
bpy.ops.wm.save_as_mainfile(filepath=out)
