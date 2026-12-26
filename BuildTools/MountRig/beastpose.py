# A four-legged mount's pose vocabulary, over the four-legged rig class the dragon uses. Armature space, metres, facing -Y, left = +X, up = +Z.
import math
from mathutils import Quaternion,Vector
from dragonpose import Rig,rx,ry,rz,TAU,sm,lerp
class Beast(Rig):
    def __init__(s,ob): super().__init__(ob); s.worst=0
    def trunk(s,off=(0,0,0),pitch=0,yaw=0,roll=0,flex=0,side=0):
        s.set('Root',Quaternion()); s.off=Vector(off); s.set('Hips',rz(yaw)@ry(roll)@rx(pitch-flex)); s.set('Spine',rz(side*.5)@rx(flex)); s.set('Chest',rz(side*.5)@rx(flex*.6))
    def neck(s,pitch=(0,0,0),head=0,yaw=0,headyaw=0,roll=0):
        for i,p in enumerate(pitch): s.set(f'Neck{i+1}',rz(yaw/3)@rx(p))
        s.set('Head',rz(headyaw)@ry(roll)@rx(head))
    def ears(s,l=(0,0),r=(0,0)):
        s.set('LeftEar',rx(l[0])@rz(l[1])); s.set('RightEar',rx(r[0])@rz(-r[1]))
    def leg(s,side,front,toe,cannon,hoof,blade=0):
        """A leg by where its toe is (offset from rest), the cannon bone's and the hoof's lean in the world, and the shoulder blade's swing."""
        a,b,c,d=(side+n for n in (('UpperArm','Forearm','Hand','Fingers') if front else ('Thigh','Shin','Metatarsal','Toes')))
        if front: s.set(side+'Scapula',rx(blade))
        Rh=rx(hoof); Rc=rx(cannon); t=s.T[d]+Vector(toe); f=t-Rh@(s.T[d]-s.H[d]); w=f-Rc@(s.H[d]-s.H[c])
        s.limb(a,b,c,w); s.world(c,Rc); s.world(d,Rh); s.worst=max(s.worst,s.short)
    def tail(s,pitches,yaw):
        """Each tail bone at its own pitch (+ up), swung aside about its own upright: also for a tail that hangs straight down."""
        for i,p in enumerate(pitches):
            n=f'Tail{i+1}'; d=s.dir0(n); q=rx(p-math.degrees(math.atan2(d.z,d.y))); k=Vector((1,0,0)).cross(q@d).normalized(); s.world(n,Quaternion(k,math.radians(yaw(i)))@q)
