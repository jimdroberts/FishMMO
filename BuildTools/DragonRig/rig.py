# Rigs the static dragon: skeleton from landmarks picked on the mesh, bone-heat skinning on a welded copy,
# loose parts (spikes, teeth, claws) carried rigidly by the skin they grow from. Metres, facing -Y, left = +X.
# blender -b -P rig.py -- base.blend rigged.blend
import bpy,sys,math
import numpy as np
from mathutils import Vector
from mathutils.kdtree import KDTree
from mathutils.bvhtree import BVHTree
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.open_mainfile(filepath=src)
S=7.0
body=bpy.data.objects['Dragon_Body']; bpy.context.view_layer.objects.active=body; body.select_set(True)
body.scale=(S,S,S); bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
body.data.name='Dragon_Body'
for m in body.data.materials: m.name='Dragon'
V=np.array([v.co[:] for v in body.data.vertices])/S
P=lambda x,y,z: Vector((x,y,z))*S
def tail_at(y):
    m=(np.abs(V[:,1]-y)<.012); p=V[m]; return P((p[:,0].min()+p[:,0].max())/2,y,p[:,2].min()+.5*(p[:,2].max()-p[:,2].min()))
bones=[] # name,head,tail,parent
def b(n,h,t,p=None): bones.append((n,h,t,p))
b('Root',P(0,0,0),P(0,-.1,0))
b('Hips',P(0,-.055,.185),P(0,-.135,.185),'Root')
b('Spine',P(0,-.135,.185),P(0,-.20,.20),'Hips')
b('Chest',P(0,-.20,.20),P(0,-.285,.225),'Spine')
nk=[P(0,-.285,.225),P(0,-.318,.262),P(0,-.336,.305),P(0,-.352,.355)]
b('Neck1',nk[0],nk[1],'Chest'); b('Neck2',nk[1],nk[2],'Neck1'); b('Neck3',nk[2],nk[3],'Neck2')
b('Head',nk[3],P(0,-.495,.372),'Neck3')
b('Jaw',P(0,-.402,.352),P(0,-.482,.318),'Head')
ys=[-.03,.04,.11,.18,.25,.32,.385,.44]
pts=[Vector((0,-.03*S,.17*S))]+[tail_at(y) for y in ys[1:]]+[P(.474,.4995,.03)]
pts[1].z=.158*S
for i in range(8): b(f'Tail{i+1}',pts[i],pts[i+1],f'Tail{i}' if i else 'Hips')
def side(n,h,t,p):
    m=lambda v:Vector((-v.x,v.y,v.z))
    own=p in('Chest','Hips','Spine')
    b('Left'+n,h,t,p if own else 'Left'+p); b('Right'+n,m(h),m(t),p if own else 'Right'+p)
c=[P(.082,-.255,.20),P(.104,-.257,.122),P(.117,-.318,.052),P(.124,-.37,.024),P(.127,-.43,.01)]
side('UpperArm',c[0],c[1],'Chest'); side('Forearm',c[1],c[2],'UpperArm'); side('Hand',c[2],c[3],'Forearm'); side('Fingers',c[3],c[4],'Hand')
h=[P(.05,-.105,.185),P(.058,-.132,.118),P(.050,-.047,.10),P(.057,-.052,.046),P(.066,-.12,.03)]
side('Thigh',h[0],h[1],'Hips'); side('Shin',h[1],h[2],'Thigh'); side('Metatarsal',h[2],h[3],'Shin'); side('Toes',h[3],h[4],'Metatarsal')
w=[P(.06,-.225,.262),P(.182,-.135,.283),P(.211,-.200,.412)]
side('WingArm',w[0],w[1],'Chest'); side('WingForearm',w[1],w[2],'WingArm'); side('WingHand',w[2],P(.222,-.205,.424),'WingForearm')
side('WingThumb',P(.205,-.215,.425),P(.2,-.285,.45),'WingHand')
D={1:[(.222,-.215,.428),(.300,-.277,.455),(.373,-.311,.429)],
   2:[(.228,-.195,.420),(.34,-.197,.415),(.472,-.232,.336)],
   3:[(.232,-.178,.410),(.358,-.151,.348),(.466,-.198,.172)],
   4:[(.226,-.168,.398),(.303,-.108,.297),(.348,-.117,.104)],
   5:[(.213,-.166,.378),(.202,-.105,.285),(.183,-.097,.123)]}
for k,(p0,p1,p2) in D.items():
    side(f'Digit{k}A',P(*p0),P(*p1),'WingHand'); side(f'Digit{k}B',P(*p1),P(*p2),f'Digit{k}A')
arm=bpy.data.armatures.new('Dragon'); rig=bpy.data.objects.new('Dragon',arm); bpy.context.scene.collection.objects.link(rig)
bpy.ops.object.select_all(action='DESELECT'); bpy.context.view_layer.objects.active=rig; rig.select_set(True)
bpy.ops.object.mode_set(mode='EDIT')
for n,hh,t,p in bones:
    e=arm.edit_bones.new(n); e.head=hh; e.tail=t
    if p: e.parent=arm.edit_bones[p]
    e.align_roll(Vector((0,0,1)) if abs((t-hh).normalized().z)<.95 else Vector((0,-1,0)))
e=arm.edit_bones.new('Saddle'); e.head=P(0,-.15,.247); e.tail=P(0,-.17,.247); e.parent=arm.edit_bones['Spine']; e.use_deform=False
arm.edit_bones['Root'].use_deform=False
bpy.ops.object.mode_set(mode='OBJECT')
# welded main skin only
proxy=body.copy(); proxy.data=body.data.copy(); proxy.name='proxy'; bpy.context.scene.collection.objects.link(proxy)
import bmesh
bm=bmesh.new(); bm.from_mesh(proxy.data); bmesh.ops.remove_doubles(bm,verts=bm.verts,dist=1e-4*S)
seen=set(); comps=[]
for v in bm.verts:
    if v in seen: continue
    st=[v]; seen.add(v); cc=[]
    while st:
        a=st.pop(); cc.append(a)
        for ed in a.link_edges:
            q=ed.other_vert(a)
            if q not in seen: seen.add(q); st.append(q)
    comps.append(cc)
comps.sort(key=len,reverse=True); print('components',len(comps),[len(x) for x in comps[:5]])
bmesh.ops.delete(bm,geom=[v for x in comps[1:] for v in x],context='VERTS'); bm.to_mesh(proxy.data); bm.free()
bpy.ops.object.select_all(action='DESELECT'); proxy.select_set(True); rig.select_set(True); bpy.context.view_layer.objects.active=rig
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
names=[x.name for x in arm.bones if x.use_deform]; ix={n:i for i,n in enumerate(names)}
pm=proxy.data; N=len(pm.vertices); W=np.zeros((N,len(names)))
gn={g.index:g.name for g in proxy.vertex_groups}
for v in pm.vertices:
    for g in v.groups:
        if gn[g.group] in ix: W[v.index,ix[gn[g.group]]]=g.weight
PV=np.array([v.co[:] for v in pm.vertices])/S
print('heat unweighted',int((W.sum(1)<1e-4).sum()),'of',N)
E_=np.array([e.vertices[:] for e in pm.edges])
np.savez(out.replace('.blend','.npz'),W=W,PV=PV,E=E_,names=names)
bpy.data.objects.remove(proxy)
bpy.ops.wm.save_as_mainfile(filepath=out)
for i,n in enumerate(names): print(n,int((W[:,i]>.3).sum()),end='; ')
