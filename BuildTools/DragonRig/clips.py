# The dragon's clips, each a function of its phase 0..1 posing the rig. SPEED: the ground speed each gait's planted feet travel at, m/s.
from dragonpose import *
G=-.17                      # the hind feet stand this far below their rest height
SPEED=dict(Walk=2.1,Trot=5.6,Gallop=8.4)
LEN=dict(Idle=6.0,Walk=1.2,Trot=.6,Gallop=16/30,Fly=1.3,Hover=.9,Glide=4.0)
s1=lambda p,a=0: math.sin(TAU*(p+a))
STAND=[-24,-20,-14,-10,-6,-3,0,3]
FLY=[-6,-4,-2,0,1,2,2,2]
def tailwave(amp,p,n=1,lag=.09): return lambda i: amp*(.35+.13*i)*s1(n*p,-lag*i)
def foot(p,duty,reach,lift):
    """y offset, z offset, 0..1 airborne-ness and signed curl of a foot at gait phase p; planted for `duty` of the cycle."""
    p%=1
    if p<duty: t=p/duty; return lerp(-reach,reach,t),0,0,t
    t=(p-duty)/(1-duty); e=lerp(t,sm(t),.6); return lerp(reach,-reach,e),lift*math.sin(math.pi*t)**1.0,math.sin(math.pi*t),t
def legs(r,p,T,speed,duty,lift,order,fy=0,hy=0,fduty=None):
    for k,(sd,front) in enumerate((('Left',1),('Right',1),('Left',0),('Right',0))):
        d=duty; reach=speed*T*d/2; y,z,a,t=foot(p+order[k],d,reach,lift)
        planted=a==0
        if front:
            h=(28*sm((t-.72)/.28) if planted else lerp(28,0,sm(t*1.1))+34*a)
            r.front(sd,(0,y+fy,z),hand=h,curl=(0 if planted else 40*a))
        else:
            h=(26*sm((t-.7)/.3) if planted else lerp(26,0,sm(t*1.1))+18*a)
            r.hind(sd,(0,y+hy,z+G),meta=h,curl=(0 if planted else 38*a))
def Idle(r,p):
    b=s1(p,0)*.5+.5; r.trunk((0,0,.018*s1(2*p)),pitch=.4*s1(2*p),flex=.8*s1(2*p,.1))
    look=16*s1(p)*abs(s1(p))**.5
    r.neck((1.5*s1(2*p,.05),1.5*s1(2*p,.1),1.0*s1(2*p,.15)),head=2*s1(2*p,.2),yaw=look*.7,headyaw=look*.5,jaw=-17+2.5*s1(2*p,.3))
    r.tail(STAND,tailwave(15,p)); r.wings(.0+.03*(s1(2*p,-.1)+1),beat=(2*s1(2*p),1.5*s1(2*p,-.05),2*s1(2*p,-.1)))
    for sd in('Left','Right'): r.front(sd,(0,0,0)); r.hind(sd,(0,0,G))
def Walk(r,p):
    T=LEN['Walk']; r.trunk((0.035*s1(p,.05),0,-.03+.022*s1(2*p,.1)),pitch=.8*s1(2*p),roll=1.6*s1(p,.05),yaw=2.2*s1(p,.25),side=-3*s1(p,.25))
    r.neck((2+1.5*s1(2*p,.1),1.5*s1(2*p,.05),-1),head=-1-2*s1(2*p,.1),yaw=2*s1(p,.3),jaw=-17)
    r.tail(STAND,tailwave(12,p)); r.wings(.03,beat=(1.5*s1(2*p),1.5*s1(2*p,-.06),2*s1(2*p,-.12)))
    legs(r,p,T,SPEED['Walk'],.62,.26,(.0,.5,.75,.25),fy=.02,hy=-.05)
def Trot(r,p):
    T=LEN['Trot']; r.trunk((0,0,-.05+.05*s1(2*p,.05)),pitch=1.0*s1(2*p,.2),roll=1.5*s1(p),yaw=1.5*s1(p,.25),side=-2*s1(p,.25))
    r.neck((7+2*s1(2*p,.1),5+1.5*s1(2*p,.05),1),head=-9-2*s1(2*p,.1),jaw=-13)
    r.tail([-14,-12,-9,-6,-3,-1,1,3],tailwave(10,p)); r.wings(.05,beat=(3*s1(2*p),3*s1(2*p,-.08),4*s1(2*p,-.16)))
    legs(r,p,T,SPEED['Trot'],.42,.34,(.0,.5,.5,.0),fy=.02,hy=-.03)
def Gallop(r,p):
    # gathered (back arched, all four under it) at .0, stretched out at .5
    T=LEN['Gallop']; g=math.cos(TAU*p)
    r.trunk((0,0,-.05+.07*s1(p,.35)),pitch=4*s1(p,.12),flex=3+7*g)
    r.neck((12-4*g,8-3*g,2),head=-14+3*g,jaw=-8+3*s1(p))
    r.tail([-8+7*s1(p,.1-.07*i) for i in range(8)],tailwave(3,p)); r.wings(.07,beat=(5*s1(p,.1),5*s1(p,.02),7*s1(p,-.06)))
    legs(r,p,T,SPEED['Gallop'],.32,.36,(.36,.24,.86,.76),fy=.0,hy=-.02)
def tuck(r,sway=0,a=0):
    """Legs in flight: the fore folded under the chest, the hind trailing."""
    for i,sd in enumerate(('Left','Right')):
        w=sway*(1 if i else -1)
        r.set(sd+'UpperArm',rx(62+a+w)); r.set(sd+'Forearm',rx(-88+w)); r.set(sd+'Hand',rx(92)); r.set(sd+'Fingers',rx(38))
        r.set(sd+'Thigh',rx(58+a+w)); r.set(sd+'Shin',rx(-14)); r.set(sd+'Metatarsal',rx(46+w)); r.set(sd+'Toes',rx(36))
def beat(p,up,down,lag=.07):
    """Wing angles through one beat: a fast downstroke from the top (p=0), a slower folded recovery."""
    def w(q):
        q%=1; d=.45
        return math.cos(math.pi*q/d) if q<d else -math.cos(math.pi*(q-d)/(1-d))
    m=(up-down)/2; c=(up+down)/2; a=c+m*w(p); f=c+m*1.12*w(p-lag); h=c*1.1+m*1.3*w(p-2*lag)
    rec=max(0,math.sin(math.pi*((p%1)-.45)/.55)) if p%1>.45 else 0
    return (a,f+10*rec,h-16*rec),rec
def Fly(r,p):
    ang,rec=beat(p,40,-26); lift=-.13*math.cos(TAU*(p-.0))*-1
    r.trunk((0,0,.11*-math.cos(TAU*(p-.02))),pitch=1.5+1.5*s1(p,.1),flex=1.5*s1(p))
    k=1.8*s1(p,.1); r.neck((26+k,20+k,6),head=-42-2*k,jaw=-17)
    r.tail([FLY[i]+5*s1(p,-.1-.08*i) for i in range(8)],lambda i:0); r.wings(1-.22*rec,beat=ang,tuck=16*rec); tuck(r,2*s1(p))
def Hover(r,p):
    ang,rec=beat(p,52,-34); r.trunk((0,0,.16*-math.cos(TAU*(p-.02))),pitch=-11+2*s1(p,.1),flex=2*s1(p))
    k=2.2*s1(p,.1); r.neck((20+k,15+k,6),head=-22-2*k,jaw=-10)
    r.tail([-26+3*i+6*s1(p,-.1-.08*i) for i in range(8)],lambda i:0); r.wings(1-.3*rec,beat=ang,tuck=20*rec); tuck(r,3*s1(p),-14)
def Glide(r,p):
    r.trunk((0,0,.03*s1(p)),pitch=2.5,roll=1.2*s1(p,.2)); r.neck((27,20,6),head=-44+1.5*s1(p),yaw=4*s1(p),jaw=-18)
    r.tail([FLY[i]+1.5*s1(p,-.08*i) for i in range(8)],tailwave(5,p)); r.wings(1,beat=(11+1.5*s1(p),8+2*s1(p,-.05),5+3*s1(2*p,-.1))); tuck(r,1.5*s1(p))
CLIPS=dict(Idle=Idle,Walk=Walk,Trot=Trot,Gallop=Gallop,Fly=Fly,Hover=Hover,Glide=Glide)
