# Pose vocabulary for the dragon: armature space, metres, facing -Y, left = +X, up = +Z.
import bpy,math
from mathutils import Matrix,Quaternion,Vector
TAU=2*math.pi
def sm(t): t=max(0,min(1,t)); return t*t*(3-2*t)
def lerp(a,b,t): return a+(b-a)*t
def rx(d): return Quaternion((1,0,0),math.radians(d))   # + pitches the nose down
def ry(d): return Quaternion((0,1,0),math.radians(d))
def rz(d): return Quaternion((0,0,1),math.radians(d))   # + turns the nose to its left
def mir(v): return Vector((-v[0],v[1],v[2]))
def frame(d,n):
    d=Vector(d).normalized(); n=Vector(n); n=(n-d*n.dot(d)).normalized(); c=d.cross(n)
    return Matrix((d,n,c)).transposed()
def turn(d0,n0,d1,n1): return (frame(d1,n1)@frame(d0,n0).transposed()).to_quaternion()
class Rig:
    def __init__(s,ob):
        s.ob=ob; s.b=ob.data.bones; s.H={b.name:b.head_local.copy() for b in s.b}; s.T={b.name:b.tail_local.copy() for b in s.b}
        s.par={b.name:b.parent.name if b.parent else None for b in s.b}; s.order=[]
        def go(b):
            s.order.append(b.name); [go(c) for c in b.children]
        [go(b) for b in s.b if not b.parent]
        s.q0={b.name:b.matrix_local.to_quaternion() for b in s.b}
        for pb in ob.pose.bones: pb.rotation_mode='QUATERNION'
        s.reset()
    def reset(s): s.R={}; s.P={}; s.q={}; s.off=Vector()
    def set(s,n,q):
        """n turned by q (axes of the rest pose, carried by its parent)."""
        p=s.par[n]; Rp=s.R[p] if p else Quaternion(); s.q[n]=q; s.R[n]=Rp@q
        s.P[n]=(s.P[p]+Rp@(s.H[n]-s.H[p]) if p else s.H[n].copy())+(s.off if n=='Hips' else Vector())
    def world(s,n,R): p=s.par[n]; s.set(n,s.R[p].inverted()@R)
    def dir0(s,n): return (s.T[n]-s.H[n]).normalized()
    def aim(s,n,d,up=(0,0,1)): s.world(n,turn(s.dir0(n),up,d,up))
    def limb(s,a,b,end,target,pole=None):
        """Two bones a,b placed so the joint at end reaches target, bending in their rest plane (carried by the parent)."""
        A,B,C=s.H[a],s.H[b],s.H[end]; l1=(B-A).length; l2=(C-B).length; p=s.par[a]; Rp=s.R[p]
        s.set(a,Quaternion()); o=s.P[a]; v=target-o; L=min(max(v.length,abs(l1-l2)+.01),(l1+l2)*.995); u=v.normalized()
        n0=(B-A).cross(C-B).normalized(); n1=Rp@n0; n1=(n1-u*n1.dot(u)).normalized()
        ca=(l1*l1+L*L-l2*l2)/(2*l1*L); ang=math.acos(max(-1,min(1,ca)))
        d1=Quaternion(n1,-ang)@u; k=o+d1*l1; d2=(o+u*L-k).normalized()
        s.world(a,turn(B-A,n0,d1,n1)); s.world(b,turn(C-B,n0,d2,n1)); s.short=v.length-(l1+l2)
    def fill(s):
        for n in s.order:
            if n not in s.q: s.set(n,Quaternion())
    def apply(s):
        s.fill()
        for n in s.order:
            pb=s.ob.pose.bones[n]; r=s.q0[n]; pb.rotation_quaternion=r.inverted()@s.q[n]@r
        s.ob.pose.bones['Hips'].location=s.q0['Hips'].inverted()@s.off
    # -- parts --
    def trunk(s,off=(0,0,0),pitch=0,yaw=0,roll=0,flex=0,side=0):
        """flex + arches the back (gallop gather); side + bends it to the left."""
        s.set('Root',Quaternion()); s.off=Vector(off); s.set('Hips',rz(yaw)@ry(roll)@rx(pitch-flex)); s.set('Spine',rz(side*.5)@rx(flex)); s.set('Chest',rz(side*.5)@rx(flex)); s.set('Saddle',Quaternion())
    def neck(s,pitch=(0,0,0),head=0,yaw=0,jaw=-16,headyaw=0,roll=0):
        for i,p in enumerate(pitch): s.set(f'Neck{i+1}',rz(yaw/3)@rx(p))
        s.set('Head',rz(headyaw)@ry(roll)@rx(head)); s.set('Jaw',rx(jaw))
    def tail(s,pitches,yaw):
        for i,p in enumerate(pitches):
            a=math.radians(yaw(i)); e=math.radians(p); s.aim(f'Tail{i+1}',(-math.sin(a)*math.cos(e),math.cos(a)*math.cos(e),math.sin(e)))
    def front(s,side,ball,hand=0,curl=0):
        """Forefoot: its ball at `ball` (offset from rest), heel raised by hand degrees, fingers curled."""
        t=s.H[side+'Fingers']+Vector(ball); Rh=rx(hand); w=t-Rh@(s.H[side+'Fingers']-s.H[side+'Hand'])
        s.limb(side+'UpperArm',side+'Forearm',side+'Hand',w); s.world(side+'Hand',Rh); s.world(side+'Fingers',rx(curl))
    def hind(s,side,ball,meta=0,curl=0):
        t=s.H[side+'Toes']+Vector(ball); Rm=rx(meta); w=t-Rm@(s.H[side+'Toes']-s.H[side+'Metatarsal'])
        s.limb(side+'Thigh',side+'Shin',side+'Metatarsal',w); s.world(side+'Metatarsal',Rm); s.world(side+'Toes',rx(curl))
    WB=['WingArm','WingForearm','Digit1A','Digit2A','Digit3A','Digit4A','Digit5A']
    # directions of the left wing's bones; n = where the membrane's front face looks
    FOLD=dict(WingArm=(.60,.74,.24),WingForearm=(.20,-.94,.28),Digit1A=(.10,.99,.03),Digit2A=(.11,.985,-.08),Digit3A=(.13,.96,-.21),Digit4A=(.15,.92,-.34),Digit5A=(.18,.85,-.48),n=(1,-.12,.25))
    SPREAD=dict(WingArm=(.95,.12,.0),WingForearm=(.90,-.42,.0),Digit1A=(.62,-.78,.0),Digit2A=(.99,-.10,.0),Digit3A=(.88,.48,.0),Digit4A=(.55,.83,.0),Digit5A=(.12,.99,.0),n=(0,0,-1))
    def wings(s,spread,beat=(0,0,0),tuck=0,droop=0):
        """spread 0 folded .. 1 out; beat: degrees the arm, forearm and hand are raised; tuck sweeps the hand back (upstroke)."""
        for sd,f in(('Left',Vector),('Right',mir)):
            Rc=s.R['Chest']; dn=lambda k:(Vector(s.FOLD[k]).normalized().lerp(Vector(s.SPREAD[k]).normalized(),spread))
            n0=Vector((0,-1,0)); tw=[]
            def pose(k,key,raise_,sweep,cur=0):
                d=dn(key); n=dn('n'); Q=ry(-raise_)@rz(sweep); d=Q@d; n=Q@n
                if cur: ax=n.cross(d).normalized(); d=Quaternion(ax,math.radians(cur))@d; n=Quaternion(ax,math.radians(cur))@n
                r=s.T[sd+k]-s.H[sd+k]; s.world(sd+k,Rc@turn(r,f(n0),f(d),f(n))) if sd=='Left' else s.world(sd+k,Rc@s._mt(mir(r),n0,d,n))
            pose('WingArm','WingArm',beat[0],0); pose('WingForearm','WingForearm',beat[1],tuck*.4)
            s.set(sd+'WingHand',Quaternion())
            for i in range(1,6):
                k=f'Digit{i}A'; pose(k,k,beat[2],tuck,0)
                s.set(f'{sd}Digit{i}B',Quaternion())
            a=s.R[sd+'WingForearm']; s.world(sd+'WingThumb',a)
    @staticmethod
    def _mt(d0,n0,d1,n1):
        q=turn(d0,n0,d1,n1); return Quaternion((q.w,q.x,-q.y,-q.z))
