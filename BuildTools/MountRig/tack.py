# Adds the tack a rider needs, shaped on the animal's own back: pad, seat, girth, stirrup leathers and irons, and the bones a rider is
# set on (Saddle, Stirrup*, Rein*). a halter and reins too. blender -b -P tack.py -- <rigged.blend> <out.blend>
import bpy,bmesh,sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from spec import A
import numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.open_mainfile(filepath=src); body=bpy.data.objects[A.name+'_Body']; rig=bpy.data.objects[A.name]; S=A.S; me=body.data
def comps(o):
    par=list(range(len(o.vertices)))
    def f(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for e in o.edges:
        a,b=f(e.vertices[0]),f(e.vertices[1])
        if a!=b: par[a]=b
    d={}
    for i in range(len(par)): d.setdefault(f(i),[]).append(i)
    return sorted(d.values(),key=len,reverse=True)
C=comps(me); hide=[] # loose tufts under the saddle would stand through it
for J in C[1:]:
    c=sum((me.vertices[i].co for i in J),Vector())/len(J)
    if len(J)<100 and A.saddle*S-.42<c.y<A.saddle*S+.30 and c.z>A.barrel*S+(.18 if A.name=='Frog' else .02) and abs(c.x)<(.50 if A.name=='Frog' else .30): hide+=J
if hide:
    b_=bmesh.new(); b_.from_mesh(me); b_.verts.ensure_lookup_table(); bmesh.ops.delete(b_,geom=[b_.verts[i] for i in hide],context='VERTS'); b_.to_mesh(me); b_.free()
print('OUT tufts under the saddle taken off',len(hide),'vertices'); skin0=set(comps(me)[0]); ARC,DROP=getattr(A,'arc',1),getattr(A,'drop',.508)
if A.name=='Frog': # the trunk alone: the girth goes under the arms
    gi={g.index:g.name for g in body.vertex_groups}; skin0={i for i in skin0 if sum(g.weight for g in me.vertices[i].groups if gi[g.group].endswith(('UpperArm','Forearm','Hand','Fingers')))<.6}
T=BVHTree.FromPolygons([v.co for v in me.vertices],[p.vertices[:] for p in me.polygons if all(q in skin0 for q in p.vertices)]); FC=[p.vertices[:] for p in me.polygons if all(q in skin0 for q in p.vertices)]
def skin(y,a):
    """The barrel's surface at y, a degrees round from the top toward the horse's left."""
    c=Vector((0,y,A.barrel*S)); d=Vector((math.sin(math.radians(a)),0,math.cos(math.radians(a)))); h=T.ray_cast(c+d*1.2,-d)
    if h[0] and (h[0]-c).dot(d)>0: return h[0],d
    r=[] # an arm grows here: as far out as the skin to either side of it
    for sg in(-1,1):
        for k in range(1,30):
            e=Vector((math.sin(math.radians(a+sg*3*k)),0,math.cos(math.radians(a+sg*3*k)))); q=T.ray_cast(c+e*1.2,-e)[0]
            if q and (q-c).dot(e)>0: r.append(((q-c).length,k)); break
    return c+d*(r[0][0]*r[1][1]+r[1][0]*r[0][1])/(r[0][1]+r[1][1]),d
bm=bmesh.new(); mat=bm.faces.layers.int.new('m'); wl=bm.verts.layers.int.new('w'); sl=bm.verts.layers.int.new('s') # w: 0 spine, 1 left stirrup, 2 right stirrup
def grid(P,m,close=False):
    V=[[bm.verts.new(p) for p in r] for r in P]
    for i in range(len(V)-1):
        n=len(V[i])
        for j in range(n if close else n-1):
            f=bm.faces.new((V[i][j],V[i][(j+1)%n],V[i+1][(j+1)%n],V[i+1][j])); f[mat]=m
    return V
def slab(top,th,m):
    """A sheet with thickness th (inner side against the horse) and closed edges."""
    R=len(top); C=len(top[0]); inn=[[p-n*th for p,n in r] for r in top]; A=grid([[p for p,n in r] for r in top],m); B=grid(inn,m)
    for f in {f for r in B for v in r for f in v.link_faces}: f.normal_flip()
    ring=[(0,j) for j in range(C)]+[(i,C-1) for i in range(1,R)]+[(R-1,j) for j in range(C-2,-1,-1)]+[(i,0) for i in range(R-2,0,-1)]
    for k in range(len(ring)):
        a,b=ring[k],ring[(k+1)%len(ring)]; f=bm.faces.new((A[a[0]][a[1]],B[a[0]][a[1]],B[b[0]][b[1]],A[b[0]][b[1]])); f[mat]=m
def cover(y0,y1,ny,amax,na,lift,edge=lambda u,v:0,am=None):
    rows=[]
    for i in range(ny+1):
        u=i/ny; r=[]; lim=am(u) if am else amax
        for j in range(na+1):
            v=2*j/na-1; y=y0+(y1-y0)*u; p,d=skin(y,v*lim); r.append((p+d*(lift+(0 if A.name=='Frog' else edge(u,v))),d))
        rows.append(r)
    if A.name=='Frog':
        for _ in range(4): rows=[[((sum((rows[k][j][0] for k in (max(i-1,0),i,min(i+1,ny))),Vector())/3+(r[max(j-1,0)][0]+r[j][0]+r[min(j+1,na)][0])/3)/2 if 0<j<na else sum((rows[k][j][0] for k in (max(i-1,0),i,min(i+1,ny))),Vector())/3,r[j][1]) for j in range(na+1)] for i,r in enumerate(rows)]
        rows=[[(p+d*max(0,lift*.9-(p-skin(p.y,math.degrees(math.atan2(p.x,p.z-A.barrel*S)))[0]).dot(d)),d) for p,d in r] for r in rows]
        rows=[[(p+d*edge(i/ny,2*j/na-1),d) for j,(p,d) in enumerate(r)] for i,r in enumerate(rows)]
    return rows
LONG=getattr(A,'long',1); Y=lambda y:y*2.6*LONG+A.saddle*S+.013; TOP=skin(Y(-.02),0)[0].z # the horse's measures, about this animal's saddle
F,Bk=Y(-.125),Y(.075) # pommel end, cantle end
slab(cover(F-.05,Bk+.07,6,58,8,.022,am=lambda u:(58+6*math.sin(math.pi*u))*ARC),.026,1)                      # pad
flap=lambda u:(50+34*math.exp(-((u-.42)/.24)**2))*ARC
def seat(u,v):
    k=max(0,1-abs(v)*2.6); k=k*k*(3-2*k); horn=.085*math.exp(-((u-.05)/.11)**2)+.105*math.exp(-((u-.97)/.12)**2); return .012+k*(.038+horn)
slab(cover(F,Bk,10,60,12,.022,edge=seat,am=flap),.012,0)                                               # seat and flaps
def strap(pts,nor,w,th,m,tag=None):
    """A flat strap along pts, w wide along the horse."""
    rows=[]
    for p,n in zip(pts,nor): rows.append([p+Vector((0,-w/2,0)),p+Vector((0,w/2,0)),p+Vector((0,w/2,0))+n*th,p+Vector((0,-w/2,0))+n*th])
    V=grid(rows,m,close=True)
    for r in (V[0],V[-1]): f=bm.faces.new(r); f[mat]=m
    if tag:
        for r in V:
            for v in r: v[wl]=tag
before=set(bm.verts); g=[skin(Y(-.075),a) for a in np.linspace(70*ARC,360-70*ARC,33)]; strap([p+d*.012 for p,d in g],[d for p,d in g],.085,.010,0)      # girth
girth=set(bm.verts)-before
for v in bm.verts:
    if not v[sl]: v[sl]=0 if any(f[mat]==0 for f in v.link_faces) and v.co.z>TOP-.36 and v not in girth else 1
sock={}
for k,sx in ((1,1),(2,-1)):
    top,d=skin(Y(-.045),sx*52*ARC); y=Y(-.045); bx=max(abs(skin(y,a)[0].x) for a in range(60,121,6)); z1=TOP-DROP; x1=bx+.062
    a=top+d*.065; mid=Vector((sx*(bx+.064),y,TOP-.238*DROP/.508)); e=Vector((sx*x1,y-.01,z1+.13)); strap([a,a.lerp(mid,.5)+Vector((sx*.012,0,0)),mid,e],[Vector((sx,0,.3)).normalized()]*2+[Vector((sx,0,0))]*2,.032,.007,0,k)
    c=Vector((sx*x1,y-.01,z1)); ring=[] # the iron: an arch over a flat tread, open along the foot
    pts=[(-.062,0),(-.066,.05),(-.05,.10),(-.018,.132),(.018,.132),(.05,.10),(.066,.05),(.062,0)]
    rows=[]
    for i in range(len(pts)):
        o=Vector((pts[i][0],0,pts[i][1])); t=Vector((o.x,0,o.z-.05)).normalized(); w=.022 if i in(0,7) else .009; rows.append([c+o+Vector((0,-w,0)),c+o+t*.009,c+o+Vector((0,w,0)),c+o-t*.009])
    V=grid(rows,2,close=True); f=[bm.verts.new(c+Vector(q)) for q in ((-.064,-.026,0),(.064,-.026,0),(.064,.026,0),(-.064,.026,0),(-.064,-.026,-.012),(.064,-.026,-.012),(.064,.026,-.012),(-.064,.026,-.012))]
    for q in ((0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)): x=bm.faces.new([f[i] for i in q]); x[mat]=2
    for v in [v for r in V for v in r]+f: v[wl]=k
    sock[k]=c
# the halter: a band round the nose, a strap up each cheek under the ears, and a rein from each side to the rider's hand
HAND=Vector((.065,Y(-.113),TOP+.222)); (y0,z0),(y1,z1_),FAR=A.nose; a0,a1=Vector((0,y0,z0))*S,Vector((0,y1,z1_))*S # the nose's band lies in the plane through these two and X
def band(k,q0):
    for v in set(bm.verts)-q0: v[wl]=k
q0=set(bm.verts); c=(a0*1.02+a1*.98)/2; dn=(a1-a0).normalized(); ax=Vector((1,0,0)); P_=[]; Nn=[]
for i in range(25):
    t=2*math.pi*i/24; d=ax*math.cos(t)-dn*math.sin(t); h=T.ray_cast(c+d*.6,-d); hit=h[0] if h[0] and (h[0]-c).length<FAR else c+d*.07; P_.append(hit); Nn.append(d)
for _ in range(2): P_=[(P_[i-1 if i else 23]+P_[i]*2+P_[(i+1) if i<24 else 1])/4 for i in range(25)]; P_[24]=P_[0]
P_=[c+(p-c).normalized()*max((p-c).length,(T.ray_cast(c+(p-c).normalized()*.6,-(p-c).normalized())[0]-c).length if T.ray_cast(c+(p-c).normalized()*.6,-(p-c).normalized())[0] and (T.ray_cast(c+(p-c).normalized()*.6,-(p-c).normalized())[0]-c).length<FAR else 0) for p in P_]
wn=dn.cross(ax).normalized()
def flat(pts,nor,wid,w,th,m):
    rows=[[p+n*.004-u*w/2,p+n*.004+u*w/2,p+u*w/2+n*(th+.004),p-u*w/2+n*(th+.004)] for p,n,u in zip(pts,nor,wid)]; V=grid(rows,m,close=True)
    for r in (V[0],V[-1]): f=bm.faces.new(r); f[mat]=m
flat(P_,Nn,[wn]*25,.034,.009,3); band(5,q0)
def cheekp(sx,y,z): h=T.ray_cast(Vector((sx*.8,y*S,z*S)),Vector((-sx,0,0))); return h[0],h[1]
for k,sx in((3,1),(4,-1)):
    ring=P_[0] if sx>0 else P_[12]; q0=set(bm.verts); pts=[ring]; nor=[Vector((sx,0,0))]
    for y_,z_ in A.cheek:
        p,n=cheekp(sx,y_,z_); pts.append(p); nor.append(n if n.x*sx>0 else -n)
    # on the skin between its points as well
    fine=[]; fn=[]
    for i in range(len(pts)-1):
        for j in range(3):
            q=pts[i].lerp(pts[i+1],j/3); h=T.ray_cast(Vector((sx*.8,q.y,q.z)),Vector((-sx,0,0)))[0]; fine.append(Vector((sx*max(sx*q.x,sx*h.x),q.y,q.z)) if h else q); fn.append(nor[i].lerp(nor[i+1],j/3).normalized())
    fine.append(pts[-1]); fn.append(nor[-1]); wd=[]
    for i in range(len(fine)): t=(fine[min(i+1,len(fine)-1)]-fine[max(i-1,0)]).normalized(); wd.append(t.cross(fn[i]).normalized())
    flat(fine,fn,wd,.026,.008,3); band(5,q0)
    # the rein: straight from the ring to the hand, pushed out where the neck is in its way
    q0=set(bm.verts); e=Vector((sx*(HAND.x-.030),HAND.y+.022,HAND.z-.018)); s0=ring+Vector((sx*.012,0,0)); n_=14; R_=[]
    for i in range(n_+1):
        q=s0.lerp(e,i/n_)-Vector((0,0,.05*math.sin(math.pi*i/n_))); R_.append(q)
    X=[]
    for i,q in enumerate(R_):
        h=T.ray_cast(Vector((sx*.9,q.y,q.z)),Vector((-sx,0,0)))[0]; X.append(max(sx*q.x,(sx*h.x+getattr(A,'gap',.05)) if h and i not in(0,n_) and sx*h.x>0 else -9))
    for _ in range(6): X=[X[0]]+[max(X[i],(X[i-1]+X[i+1])/2) for i in range(1,n_)]+[X[-1]]
    R_=[Vector((sx*x,q.y,q.z)) for x,q in zip(X,R_)]
    wd=[]
    for i in range(n_+1): t=(R_[min(i+1,n_)]-R_[max(i-1,0)]).normalized(); wd.append(t.cross(Vector((sx,0,0))).normalized())
    flat(R_,[Vector((sx,0,0))]*(n_+1),wd,.017,.005,3); band(k,q0)
    print('OUT rein',k,'widest',round(max(X),3))
if hasattr(A,'collar'): # a band round the neck, that the cheek straps end on
    (y0,z0),(y1,z1_),FAR=A.collar; a0,a1=Vector((0,y0,z0))*S,Vector((0,y1,z1_))*S; q0=set(bm.verts); c=(a0+a1)/2; dn=(a1-a0).normalized(); wn=dn.cross(ax).normalized(); Q_=[]; Nq=[]
    for i in range(33):
        t=2*math.pi*i/32; d=ax*math.cos(t)-dn*math.sin(t); h=T.ray_cast(c+d*.9,-d); Q_.append(h[0] if h[0] and (h[0]-c).length<FAR else c+d*.3); Nq.append(d)
    for _ in range(2): Q_=[(Q_[i-1 if i else 31]+Q_[i]*2+Q_[(i+1) if i<32 else 1])/4 for i in range(33)]; Q_[32]=Q_[0]
    Q_=[c+(p-c).normalized()*max((p-c).length,min(FAR,((T.ray_cast(c+(p-c).normalized()*.9,-(p-c).normalized())[0] or c)-c).length))+n*.004 for p,n in zip(Q_,Nq)]
    flat(Q_,Nq,[wn]*33,.040,.010,3); band(6,q0)
ring_y={3:P_[0].y,4:P_[12].y}; bm.normal_update(); uv=bm.loops.layers.uv.new('UVMap')
# colours: a strip of swatches painted beside the horse's own texture by paint.py; each part maps on its own swatch, with a little grain
for f in bm.faces:
    k=f[mat]; n=f.normal; ax=max(range(3),key=lambda i:abs(n[i])); i,j=[q for q in range(3) if q!=ax]
    for l in f.loops: p=l.vert.co; l[uv].uv=((k+.08+.84*((p[i]*1.3)%1 if False else min(max((p[i]+1)/2,0),1)))/4,1+.004+.055*min(max((p[j]+.2)/2,0),1))
for f in bm.faces: f.smooth=True
w=[v[wl] for v in bm.verts]; parts=[v[sl] for v in bm.verts]; t=bpy.data.meshes.new('Tack'); bm.to_mesh(t); bm.free(); ob=bpy.data.objects.new('Tack',t); bpy.context.scene.collection.objects.link(ob); print('OUT tack tris',sum(len(p.vertices)-2 for p in t.polygons),'stirrups',{k:tuple(round(q,3) for q in v) for k,v in sock.items()})
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=ob; ob.select_set(True)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.object.mode_set(mode='OBJECT')
# sockets
bpy.context.view_layer.objects.active=rig; bpy.ops.object.mode_set(mode='EDIT'); eb=rig.data.edit_bones
top,_=skin(Y(-.02),0); seatz=top.z+.022+.012+.038
def sk(n,p,par,deform=False): e=eb.new(n); e.head=p; e.tail=Vector(p)+Vector((0,-.1,0)); e.align_roll(Vector((0,0,1))); e.parent=eb[par]; e.use_deform=deform
sk('Saddle',(0,Y(-.005),seatz+.045),'Spine')
for k,n,sx in ((1,'Left',1),(2,'Right',-1)):
    sk(n+'Stirrup',sock[k],'Spine',True); sk(n+'Rein',(sx*HAND.x,HAND.y,HAND.z),'Neck1',True)
bpy.ops.object.mode_set(mode='OBJECT'); print('OUT seat',round(seatz,3),'saddle bone',round(seatz+.045,3))
# weights: pad, seat and girth as one with the back; the irons on their own bones, their leathers between the two
G={n:ob.vertex_groups.new(name=n) for n in('Spine','LeftStirrup','RightStirrup')}
from mathutils.kdtree import KDTree
from mathutils.interpolate import poly_3d_calc
bn={g.index:g.name for g in body.vertex_groups}; fc=FC
def near(c):
    """The weights of the skin right under a point, so that it moves as the skin does."""
    q,n,f,d=T.find_nearest(c); r={}
    for a,j in zip(poly_3d_calc([me.vertices[k].co for k in fc[f]],q),fc[f]):
        for g in me.vertices[j].groups: r[bn[g.group]]=r.get(bn[g.group],0)+a*g.weight
    r=sorted(r.items(),key=lambda z:-z[1])[:4]; k=sum(x for _,x in r); return {q:x/k for q,x in r}
for i,v in enumerate(ob.data.vertices):
    if w[i]==6:
        for q,x in near(v.co).items(): (G[q] if q in G else G.setdefault(q,ob.vertex_groups.new(name=q))).add([i],x,'REPLACE')
    elif w[i]==0:
        # seat: stiff on the back; pad and girth: with the skin they lie on
        if parts[i]: 
            k=near(v.co)
            if A.name=='Frog': # its loose back would push the pad up through the seat as it springs: held mostly to the seat
                h=.8*min(1,max(0,(v.co.z-TOP+.42)/.2)); k={q:x*(1-h) for q,x in k.items()}; k['Spine']=k.get('Spine',0)+h
            for q,x in k.items(): (G[q] if q in G else G.setdefault(q,ob.vertex_groups.new(name=q))).add([i],x,'REPLACE')
        else: G['Spine'].add([i],1,'REPLACE')
    elif w[i]==5: (G['Head'] if 'Head' in G else G.setdefault('Head',ob.vertex_groups.new(name='Head'))).add([i],1,'REPLACE')
    elif w[i]>2:
        n='LeftRein' if w[i]==3 else 'RightRein'; f0=ring_y[w[i]]; a=min(1,max(0,(v.co.y-f0)/(HAND.y-f0)))
        for q_,x in((n,a),('Head',1-a)): (G[q_] if q_ in G else G.setdefault(q_,ob.vertex_groups.new(name=q_))).add([i],x,'REPLACE')
    else:
        n='LeftStirrup' if w[i]==1 else 'RightStirrup'; a=min(1,max(0,(TOP-.07-v.co.z)/.30)); G[n].add([i],a,'REPLACE'); G['Spine'].add([i],1-a,'REPLACE')
for q in ob.data.polygons: q.material_index=0
if A.name=='Frog': # warts the tack lies on would stand through it
    TT=BVHTree.FromPolygons([v.co for v in ob.data.vertices],[q.vertices[:] for q in ob.data.polygons]); hide=[]
    for J in comps(me)[1:]:
        c=sum((me.vertices[i].co for i in J),Vector())/len(J); d=Vector((c.x,0,c.z-A.barrel*S)).normalized()
        if len(J)<100 and min(F,Bk)-.12<c.y<max(F,Bk)+.12 and TT.ray_cast(c-d*.08,d,.16)[0]: hide+=J
    if hide: b_=bmesh.new(); b_.from_mesh(me); b_.verts.ensure_lookup_table(); bmesh.ops.delete(b_,geom=[b_.verts[i] for i in hide],context='VERTS'); b_.to_mesh(me); b_.free()
    low=0 # and the warts that are one with the skin are pressed flat
    for v in me.vertices:
        d=Vector((v.co.x,0,v.co.z-A.barrel*S)).normalized()
        if v.co.z>TOP-.45 and min(F,Bk)-.12<v.co.y<max(F,Bk)+.12:
            h=TT.ray_cast(v.co-d*.08,d,.092)[0]
            if h: v.co=h-d*.012; low+=1
    print('OUT skin pressed under the tack',low)
    print('OUT warts under the tack taken off',len(hide),'vertices')
if hasattr(A,'tall'):
    for l in t.uv_layers[0].data: l.uv.y/=A.tall
ob.parent=rig; md=ob.modifiers.new('Armature','ARMATURE'); md.object=rig
bpy.ops.wm.save_as_mainfile(filepath=out)
