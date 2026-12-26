# The frog's pose vocabulary, over the four-legged rig class: every limb is placed by where its foot is and which way its knee or elbow points.
# Armature space, metres, facing -Y, left = +X, up = +Z. Lengths passed in are the model's own units (S metres each).
import math
from mathutils import Quaternion,Vector
from dragonpose import Rig,rx,ry,rz,TAU,sm,lerp,turn
from spec import A
S=A.S
class Frog(Rig):
    def __init__(s,ob): super().__init__(ob); s.worst=0
    def trunk(s,off=(0,0,0),pitch=0,roll=0,yaw=0,flex=0,side=0,head=0,look=0,throat=0,about=(0,.20,.30)):
        """pitch + noses down, about a point in the middle of the body; flex + rounds the back."""
        s.set('Root',Quaternion()); q=rz(yaw)@ry(roll)@rx(pitch); c=Vector(about)*S; h=s.H['Hips']; s.off=Vector(off)*S+c+q@(h-c)-h
        s.set('Hips',q@rx(-flex)); s.set('Spine',rz(side*.5)@rx(flex)); s.set('Chest',rz(side*.5)@rx(flex*.7))
        s.set('Neck1',rx(head*.4)@rz(look*.4)); s.set('Head',rx(head*.6)@rz(look*.6)); s.set('Throat',rx(throat))
    def two(s,a,b,end,target,pole):
        """Bones a and b so that the joint at end reaches target, the joint between them toward pole."""
        A0,B0,C0=s.H[a],s.H[b],s.H[end]; l1=(B0-A0).length; l2=(C0-B0).length; p=s.par[a]; s.set(a,Quaternion()); o=s.P[a]
        v=target-o; L=min(max(v.length,abs(l1-l2)+.004),(l1+l2)*.997); u=v.normalized(); h=Vector(pole); h=(h-u*h.dot(u)).normalized()
        ca=max(-1,min(1,(l1*l1+L*L-l2*l2)/(2*l1*L))); k=o+u*(l1*ca)+h*(l1*math.sqrt(1-ca*ca)); n1=u.cross(h); u0=(C0-A0).normalized(); h0=B0-A0; h0=(h0-u0*h0.dot(u0)).normalized(); n0=u0.cross(h0)
        s.world(a,turn(B0-A0,n0,k-o,n1)); s.world(b,turn(C0-B0,n0,o+u*L-k,n1)); s.short=v.length-L; s.worst=max(s.worst,s.short)
    def hind(s,sd,ball,heel=0,toes=0,pole=(.45,-1,.1),turn_=0,splay=0):
        """ball: where the toes begin; heel: degrees the heel is raised; toes: degrees they curl under."""
        m=1 if sd=='Left' else -1; f=lambda v:Vector((v[0]*m,v[1],v[2])); R=rz(turn_*m)@ry(splay*m)@rx(heel); t=f(ball)*S
        s.two(sd+'Thigh',sd+'Shin',sd+'Metatarsal',t-R@(s.H[sd+'Toes']-s.H[sd+'Metatarsal']),f(pole)); s.world(sd+'Metatarsal',R); s.world(sd+'Toes',rz(turn_*m)@ry(splay*m)@rx(toes))
    def fore(s,sd,ball,heel=0,toes=0,pole=(.6,1,0),blade=0,turn_=0):
        m=1 if sd=='Left' else -1; f=lambda v:Vector((v[0]*m,v[1],v[2])); R=rz(turn_*m)@rx(heel); t=f(ball)*S; s.set(sd+'Scapula',rx(blade))
        s.two(sd+'UpperArm',sd+'Forearm',sd+'Hand',t-R@(s.H[sd+'Fingers']-s.H[sd+'Hand']),f(pole)); s.world(sd+'Hand',R); s.world(sd+'Fingers',rz(turn_*m)@rx(toes))
Beast=Frog
