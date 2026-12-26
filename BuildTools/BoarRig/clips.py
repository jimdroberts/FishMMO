# The boar's clips, each a function of its phase 0..1 posing the rig. Every one but Attack and Death is a cycle.
# A planted leg is solved from where its toe is on the ground; a swinging one runs an arc between two plants, folded as it passes.
import sys,os
from beastpose import *
from spec import *
ORDER=dict(Walk=(.75,.25,0,.5),Trot=(0,.5,.5,0),Gallop=(.62,.50,0,.12)) # when each foot lands: left fore, right fore, left hind, right hind
LEGS=(('Left',1),('Right',1),('Left',0),('Right',0))
s1=lambda p,a=0: math.sin(TAU*(p+a)); c1=lambda p,a=0: math.cos(TAU*(p-a))
def bump(p,at,w,cyc=True):
    d=(abs((p-at+.5)%1-.5) if cyc else abs(p-at))/w; return .5+.5*math.cos(math.pi*d) if d<1 else 0
def hold(p,a,b,c,d): return sm((p-a)/(b-a))*(1-sm((p-c)/(d-c))) # up over a..b, down over c..d
def keys(p,ks):
    for (a,x),(b,y) in zip(ks,ks[1:]):
        if p<=b: return lerp(x,y,sm((p-a)/(b-a)))
    return ks[-1][1]
REST=None
def tail(r,lift,yaw):
    """lift: how far each bone is raised from hanging, degrees above level."""
    r.tail(lift,yaw)
HANG=(-48,-66,-76,-74,-66)
def neck(r,a,b,head=0,yaw=0,headyaw=0,roll=0,snout=0):
    r.set('Neck1',rz(yaw*.5)@rx(a)); r.set('Neck2',rz(yaw*.5)@rx(b)); r.set('Head',rz(headyaw)@ry(roll)@rx(head)); r.set('Snout',rx(snout))
def ears(r,l=(0,0),q=(0,0)): r.ears(l,q)
def stand(r,toes={},cannon={}):
    for sd,f in LEGS: r.leg(sd,f,toes.get((sd,f),(0,0,0)),cannon.get((sd,f),0),0)
def legs(r,p,name,lift,fy=0,hy=0,roll=30,fold=1):
    T,v,duty,order=LEN[name],SPEED[name],DUTY[name],ORDER[name]; reach=v*T*duty/2
    for i,(sd,front) in enumerate(LEGS):
        q=(p+order[i])%1; off=fy if front else hy; ln=LF if front else LH
        if q<duty: # planted: straight back at the ground's pace, the heel leaving first
            t=q/duty; y=lerp(-reach,reach,t); hoof=roll*sm((t-.62)/.38); lean=math.degrees(math.atan2(y+off,ln)); r.leg(sd,front,(0,y+off,0),lean*.9+.35*hoof,hoof,blade=.45*lean if front else 0); continue
        t=(q-duty)/(1-duty) # swinging: leaves and lands at the planted pace, so it neither snatches nor stamps
        m=v*T*(1-duty); y=reach*(1+2*t)*(1-t)**2+m*t*(1-t)**2-reach*t*t*(3-2*t)+m*t*t*(t-1)
        z=lift*(math.sin(math.pi*t**.8)**1.5); lean=math.degrees(math.atan2(y+off,ln)); a=math.sin(math.pi*min(1,t*1.15))**2 if t<.87 else 0
        cannon=lean*.9+lerp(.35*roll,0,sm(t/.5))+fold*(62 if front else 34)*a*(1-.35*t); hoof=lerp(roll,0,sm(t/.75))+fold*(70 if front else 48)*a
        r.leg(sd,front,(0,y+off,z),cannon,hoof,blade=.45*lean if front else 0)
def Idle(r,p):
    br=s1(2*p); look=16*hold(p,.16,.22,.36,.43)-12*hold(p,.66,.72,.80,.87); sh=hold(p,.40,.50,.88,.98); sniff=hold(p,.44,.48,.58,.62)
    r.trunk((.012*(sh-.5),0,-.008+.004*br),roll=.7*(sh-.5),flex=.5*br)
    neck(r,2+.8*br+5*sniff,1+.6*br+4*sniff,head=-1*br-5*sniff,yaw=look*.7,headyaw=look*.6,snout=5*sniff*s1(20*p)+1*br)
    fl=bump(p,.10,.02)+bump(p,.135,.02)+bump(p,.60,.02); fr=bump(p,.31,.02)+bump(p,.90,.02)+bump(p,.93,.02); ears(r,(10*fl,26*fl),(10*fr,26*fr))
    sw=hold(p,.02,.06,.24,.30)+hold(p,.50,.54,.74,.80); tail(r,[a+6*sw for a in HANG],lambda i:sw*(7+7*i)*s1(8*p,-.09*i)); stand(r)
def Forage(r,p):
    """Head down, turning the ground over with its snout; now and then it lifts its head to look about."""
    br=s1(2*p); up_=hold(p,.70,.76,.86,.94); d=1-up_*.8; work=d*(1-up_); dig=s1(10*p); side=s1(2*p,.1); push=max(0,s1(5*p))
    r.trunk((.014*side*work,-.03*d-.012*push*work,-.06*d+.004*br),pitch=8*d,flex=1.5*d+.8*dig*work,yaw=1.2*side*work)
    neck(r,27*d+2.2*dig*work,19*d+1.6*dig*work,head=(13-5*push)*d-3*dig*work,yaw=9*side*work+10*up_*s1(p,.4),headyaw=5*side*work,roll=4*s1(4*p)*work,snout=-9*push*work)
    f=bump(p,.22,.02)+bump(p,.55,.02)+bump(p,.58,.02); ears(r,(8+10*f,10+22*f),(8,10+20*bump(p,.40,.02)))
    tail(r,HANG,lambda i:(5+6*i)*s1(6*p,-.09*i)); stand(r)
def Walk(r,p):
    r.trunk((.014*s1(p,.05),0,-.028+.008*c1(2*p,.05)),pitch=.8*s1(2*p),roll=1.6*s1(p,.05),yaw=2.0*s1(p,.25),side=-3*s1(p,.25),flex=.6*s1(2*p,.2))
    legs(r,p,'Walk',.055,fy=.02,hy=-.01,roll=26,fold=.75); n=s1(2*p,.12); neck(r,5+1.8*n,4+1.5*n,head=-3-1.6*n,yaw=1.6*s1(p,.3)); ears(r,(3*n,4),(3*n,4)); tail(r,HANG,lambda i:(4+4*i)*s1(p,-.08*i))
def Trot(r,p):
    r.trunk((0,0,-.035+.022*c1(2*p,.93)),pitch=.9*s1(2*p,.2),roll=1.3*s1(p),yaw=1.4*s1(p,.25),side=-2*s1(p,.25))
    legs(r,p,'Trot',.085,fy=.02,hy=-.02,roll=34); n=s1(2*p,.1); neck(r,1+1.2*n,1+1*n,head=-1-1.4*n); ears(r,(6+3*n,0),(6+3*n,0)); tail(r,[a-4*n for a in (22,34,40,36,26)],lambda i:(3+2*i)*s1(p,-.08*i))
def Gallop(r,p):
    # both hinds, then both fores, and gathered in the air between: a boar's bounding run
    r.trunk((.008*s1(p,.1),0,-.045+.045*c1(p,.86)),pitch=1+4.5*c1(p,.55),flex=2+9*c1(p,.92),yaw=1.2*s1(p,.1),roll=1.2*s1(p,.2))
    legs(r,p,'Gallop',.12,fy=.05,hy=-.05,roll=42,fold=1.0); f=c1(p,.55); neck(r,3+3.5*f,3+3*f,head=-4-6*f); ears(r,(26,-8),(26,-8)); tail(r,[a+(5+2*i)*s1(p,.05-.08*i) for i,a in enumerate((36,56,64,56,42))],lambda i:3*s1(p,-.08*i))
def Attack(r,p):
    """The tusks: head dropped and drawn back, a thrust off the hind legs, and both tusks torn upward to one side."""
    k=lambda *q: keys(p,q)
    back=k((0,0),(.24,1),(.42,0),(1,0)); thr=k((0,0),(.24,0),(.44,1),(.60,.9),(1,0)); rip=k((0,0),(.36,0),(.56,1),(.68,.75),(1,0)); low=k((0,0),(.24,1),(.40,.9),(.56,0),(1,0))
    r.trunk((0,.06*back-.20*thr,-.045*low-.02*thr+.02*rip),pitch=6*low-6*rip,flex=5*back-4*thr,yaw=-3*back+3*rip)
    neck(r,16*low-13*rip,14*low-12*rip,head=12*low-19*rip,yaw=-9*back+12*rip,headyaw=-6*back+10*rip,roll=-7*back+22*rip,snout=-6*rip); a=hold(p,.02,.26,.62,.98); ears(r,(30*a,-8*a),(30*a,-8*a)); tail(r,[lerp(h,l,a) for h,l in zip(HANG,(30,45,50,45,30))],lambda i:0)
    for i,(sd,f) in enumerate(LEGS): # the forefeet hop forward with the thrust and come back under it; the hind stay
        if f:
            g=k((0,0),(.27+.03*i,0),(.42+.03*i,1),(.66+.05*i,1),(.90+.05*i,0),(1,0)); z=.05*(bump(p,.345+.03*i,.075,False)+.7*bump(p,.78+.05*i,.12,False)); r.leg(sd,1,(0,-.17*g,z),0,60*z/.05*.4,blade=-8*g)
        else: r.leg(sd,0,(0,0,0),12*thr-6*back,14*thr)
WIDE=.285 # half its body's width at the ribs, metres: how high its middle lies when it is on its side
def loose_leg(r,sd,f):
    """A leg let go, on the carcass: the under one folded a little more."""
    U=sd=='Left'; q=dict(Scapula=0,UpperArm=-10,Forearm=-14 if U else -24,Hand=20 if U else 32,Fingers=24) if f else dict(Thigh=-8 if U else -14,Shin=16 if U else 20,Metatarsal=-8,Toes=20)
    for n,a in q.items(): r.set(sd+n,(ry(7 if U else -5) if n in('UpperArm','Thigh') else Quaternion())@rx(a))
lain={}
def Death(r,p):
    """The hind end goes, then it rolls onto its right side and lies still. Its last pose is the carcass."""
    k=lambda *q: keys(p,q)
    sag=k((0,0),(.32,1),(1,1)); fall=k((0,0),(.18,0),(.68,1),(1,1)); jolt=k((0,0),(.58,0),(.70,1),(.86,0),(1,0)); lie=k((0,0),(.35,0),(.88,1),(1,1))
    hz=r.H['Hips'].z; r.trunk((-.20*fall,.03*sag,lerp(-.15*sag,WIDE-hz,fall)+.012*jolt),pitch=lerp(-5*sag,0,fall),roll=lerp(5*sag,88,fall)-2.5*jolt,flex=5*sag*(1-fall)+5*lie,side=4*lie)
    neck(r,8*sag,8*sag-2*lie,head=8*sag-12*lie,yaw=5*lie+5*jolt,headyaw=5*lie); ears(r,(12*lie,10*lie),(4*lie,-6*lie))
    a,b=[Quaternion() for _ in range(5)],(-52,-14,-8,2,8)
    for i in range(5): # hanging as it stands; along the ground behind it as it lies
        n=f'Tail{i+1}'; d=r.dir0(n); up_=rx(HANG[i]-math.degrees(math.atan2(d.z,d.y))); lo=Quaternion((0,1,0),0)
        e=Vector((-.10,.93,-.32 if i==0 else -.22 if i<3 else -.02)).normalized(); r.world(n,up_.slerp(d.rotation_difference(e),sm(fall*1.1)))
    if not lain and p<1: # where each foot comes to rest
        was=(dict(r.q),dict(r.R),dict(r.P),r.off.copy()); lain['x']=0; r.reset(); Death(r,1)
        for sd,f in LEGS: e=sd+('Fingers' if f else 'Toes'); c=sd+('Hand' if f else 'Metatarsal'); lain[sd,f]=((r.P[e]+r.R[e]@(r.T[e]-r.H[e])).copy(),r.R[c].copy(),r.R[e].copy(),r.R[sd+('UpperArm' if f else 'Thigh')].copy(),r.R[sd+('Forearm' if f else 'Shin')].copy())
        r.q,r.R,r.P,r.off=was
    for sd,f in LEGS:
        if p>=1 or (sd,f) not in lain: 
            if f: r.set(sd+'Scapula',Quaternion())
            loose_leg(r,sd,f); continue
        a_,b_,c,d=(sd+n for n in(('UpperArm','Forearm','Hand','Fingers') if f else('Thigh','Shin','Metatarsal','Toes')))
        # the feet slide out from under it along the ground, and the upper pair comes down onto the lower
        to,Rc1,Rh1,Ra1,Rb1=lain[sd,f]; g=sm((fall-.05)/.95); t0=r.T[d]; t=t0.lerp(to,g); t.z=lerp(t0.z,to.z,g*g)+(.05*math.sin(math.pi*g) if sd=='Left' else 0)
        Rc=Quaternion().slerp(Rc1,g); Rh=Quaternion().slerp(Rh1,g)
        if f: r.set(sd+'Scapula',Quaternion())
        w=(t-Rh@(r.T[d]-r.H[d]))-Rc@(r.H[d]-r.H[c]); r.limb(a_,b_,c,w); m=sm((fall-.7)/.3) # the solved joints settle into the carcass's own
        r.world(a_,r.R[a_].slerp(Ra1,m)); r.world(b_,r.R[b_].slerp(Rb1,m)); r.world(c,Rc); r.world(d,Rh); r.worst=max(r.worst,r.short)
def soft(fn,dp):
    """A clip with each joint averaged over a few hundredths of a second, as a body's weight does: no joint starts or stops at once."""
    ks=[(k,math.exp(-(k/1.7)**2/2)) for k in range(-4,5)]
    def f(r,p):
        got=[]
        for k,w in ks: r.reset(); fn(r,(p+k*dp)%1); got.append((w,dict(r.q),r.off.copy()))
        base=got[len(ks)//2][1]; r.reset(); W=sum(w for w,_,_ in got); r.off=sum((o*w for w,_,o in got),Vector())/W
        for n,q0 in base.items():
            s=Quaternion((0,0,0,0))
            for w,q,_ in got: q=q[n]; s=s+(q if q.dot(q0)>=0 else -q)*w
            r.set(n,s.normalized())
    return f
STEP=dict(Walk=.006,Trot=.0045,Gallop=.0035)
CLIPS=dict(Idle=Idle,Forage=Forage,**{n:soft(f,STEP[n]/LEN[n]) for n,f in(('Walk',Walk),('Trot',Trot),('Gallop',Gallop))},Attack=Attack,Death=Death)
ONCE=('Attack','Death')
