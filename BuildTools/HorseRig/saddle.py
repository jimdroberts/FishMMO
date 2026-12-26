# Adds the tack a rider needs, shaped on the horse's own back: pad, seat, girth, stirrup leathers and irons, and the bones a rider is
# set on (Saddle, Stirrup*, Rein*). blender -b -P saddle.py -- <rigged.blend> <out.blend>
import bpy,bmesh,sys,math
import numpy as np
from mathutils import Vector,Matrix
from mathutils.bvhtree import BVHTree
src,out=sys.argv[sys.argv.index('--')+1:]; S=2.6
bpy.ops.wm.open_mainfile(filepath=src); body=bpy.data.objects['Horse_Body']; rig=bpy.data.objects['Horse']; me=body.data
T=BVHTree.FromPolygons([v.co for v in me.vertices],[p.vertices[:] for p in me.polygons])
def skin(y,a):
    """The barrel's surface at y, a degrees round from the top toward the horse's left."""
    c=Vector((0,y,1.10)); d=Vector((math.sin(math.radians(a)),0,math.cos(math.radians(a)))); h=T.ray_cast(c+d*1.2,-d); return h[0],d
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
            v=2*j/na-1; y=y0+(y1-y0)*u; p,d=skin(y,v*lim); r.append((p+d*(lift+edge(u,v)),d))
        rows.append(r)
    return rows
Y=lambda y:y*S
F,Bk=Y(-.125),Y(.075) # pommel end, cantle end
slab(cover(F-.05,Bk+.07,6,58,8,.022,am=lambda u:58+6*math.sin(math.pi*u)),.026,1)                      # pad
flap=lambda u:50+34*math.exp(-((u-.42)/.24)**2)
def seat(u,v):
    k=max(0,1-abs(v)*2.6); k=k*k*(3-2*k); horn=.050*math.exp(-((u-.05)/.11)**2)+.070*math.exp(-((u-.97)/.12)**2); return .012+k*(.038+horn)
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
before=set(bm.verts); g=[skin(Y(-.075),a) for a in np.linspace(70,290,33)]; strap([p+d*.012 for p,d in g],[d for p,d in g],.085,.010,0)      # girth
girth=set(bm.verts)-before
for v in bm.verts:
    if not v[sl]: v[sl]=0 if any(f[mat]==0 for f in v.link_faces) and v.co.z>1.05 and v not in girth else 1
sock={}
for k,sx in ((1,1),(2,-1)):
    top,d=skin(Y(-.045),sx*52); y=Y(-.045); bx=max(abs(skin(y,a)[0].x) for a in range(60,121,6)); z1=.90; x1=bx+.062
    a=top+d*.065; mid=Vector((sx*(bx+.064),y,1.17)); e=Vector((sx*x1,y-.01,z1+.13)); strap([a,a.lerp(mid,.5)+Vector((sx*.012,0,0)),mid,e],[Vector((sx,0,.3)).normalized()]*2+[Vector((sx,0,0))]*2,.032,.007,0,k)
    c=Vector((sx*x1,y-.01,z1)); ring=[] # the iron: an arch over a flat tread, open along the foot
    pts=[(-.062,0),(-.066,.05),(-.05,.10),(-.018,.132),(.018,.132),(.05,.10),(.066,.05),(.062,0)]
    rows=[]
    for i in range(len(pts)):
        o=Vector((pts[i][0],0,pts[i][1])); t=Vector((o.x,0,o.z-.05)).normalized(); w=.022 if i in(0,7) else .009; rows.append([c+o+Vector((0,-w,0)),c+o+t*.009,c+o+Vector((0,w,0)),c+o-t*.009])
    V=grid(rows,2,close=True); f=[bm.verts.new(c+Vector(q)) for q in ((-.064,-.026,0),(.064,-.026,0),(.064,.026,0),(-.064,.026,0),(-.064,-.026,-.012),(.064,-.026,-.012),(.064,.026,-.012),(-.064,.026,-.012))]
    for q in ((0,1,2,3),(7,6,5,4),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)): x=bm.faces.new([f[i] for i in q]); x[mat]=2
    for v in [v for r in V for v in r]+f: v[wl]=k
    sock[k]=c
HAND={3:Vector((.080,-.345,1.70)),4:Vector((-.080,-.345,1.70))} # where the rider's fists hold the reins: a hand's breadth over the withers, before the belly
def pieces(m):
    par=list(range(len(m.vertices)))
    def f(a):
        while par[a]!=a: par[a]=par[par[a]]; a=par[a]
        return a
    for e in m.edges:
        a,b=f(e.vertices[0]),f(e.vertices[1])
        if a!=b: par[a]=b
    d={}
    for i in range(len(par)): d.setdefault(f(i),[]).append(i)
    return list(d.values())
P_=pieces(me); hide=set(max(P_,key=len)); TS=BVHTree.FromPolygons([v.co for v in me.vertices],[p.vertices[:] for p in me.polygons if p.vertices[0] in hide]) # the skin alone
for L in P_: # the horse's own reins, drawn from the bit straight to the hand instead of down onto the neck
    if len(L)!=66: continue
    sx=1 if sum(me.vertices[i].co.x for i in L)>0 else -1; y=[me.vertices[i].co.y for i in L]; y0,y1=min(y),max(y); back=[i for i in L if me.vertices[i].co.y>y1-.03]
    old=sum((me.vertices[i].co for i in back),Vector())/len(back); d=HAND[3 if sx>0 else 4]+Vector((0,-.03,-.012))-old; print('OUT rein',sx,'end was',[round(q,3) for q in old],'moves',[round(q,3) for q in d])
    for i in L:
        v=me.vertices[i]; t=(v.co.y-y0)/(y1-y0); v.co+=d*t
        q,n,_,dist=TS.find_nearest(v.co)
        if (v.co-q).dot(n)<.012: v.co=q+n*.012
for k,sx in ((3,1),(4,-1)): # and on through the fist, its end hanging before the saddle
    e=HAND[k]; strap([e+Vector((0,-.05,-.018)),e+Vector((0,-.02,-.005)),e+Vector((0,.02,-.004)),e+Vector((-sx*.008,.045,-.05)),e+Vector((-sx*.02,.05,-.16))],[Vector((sx,0,.4)).normalized()]*5,.016,.005,3,k)
bm.normal_update(); uv=bm.loops.layers.uv.new('UVMap')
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
    sk(n+'Stirrup',sock[k],'Spine',True); sk(n+'Rein',HAND[k+2],'Neck1',True)
bpy.ops.object.mode_set(mode='OBJECT'); print('OUT seat',round(seatz,3),'saddle bone',round(seatz+.045,3))
# weights: pad, seat and girth as one with the back; the irons on their own bones, their leathers between the two
G={n:ob.vertex_groups.new(name=n) for n in('Spine','LeftStirrup','RightStirrup')}
from mathutils.kdtree import KDTree
from mathutils.interpolate import poly_3d_calc
bn={g.index:g.name for g in body.vertex_groups}; fc=[p.vertices[:] for p in me.polygons]
def near(c):
    """The weights of the skin right under a point, so that it moves as the skin does."""
    q,n,f,d=T.find_nearest(c); r={}
    for a,j in zip(poly_3d_calc([me.vertices[k].co for k in fc[f]],q),fc[f]):
        for g in me.vertices[j].groups: r[bn[g.group]]=r.get(bn[g.group],0)+a*g.weight
    r=sorted(r.items(),key=lambda z:-z[1])[:4]; k=sum(x for _,x in r); return {q:x/k for q,x in r}
for i,v in enumerate(ob.data.vertices):
    if w[i]==0:
        # seat: stiff on the back; pad and girth: with the skin they lie on
        if parts[i]: 
            for q,x in near(v.co).items(): (G[q] if q in G else G.setdefault(q,ob.vertex_groups.new(name=q))).add([i],x,'REPLACE')
        else: G['Spine'].add([i],1,'REPLACE')
    elif w[i]>2:
        n='LeftRein' if w[i]==3 else 'RightRein'; (G[n] if n in G else G.setdefault(n,ob.vertex_groups.new(name=n))).add([i],1,'REPLACE')
    else:
        n='LeftStirrup' if w[i]==1 else 'RightStirrup'; a=min(1,max(0,(1.34-v.co.z)/.30)); G[n].add([i],a,'REPLACE'); G['Spine'].add([i],1-a,'REPLACE')
for q in ob.data.polygons: q.material_index=0
ob.parent=rig; md=ob.modifiers.new('Armature','ARMATURE'); md.object=rig
bpy.ops.wm.save_as_mainfile(filepath=out)
