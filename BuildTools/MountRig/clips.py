# The animals' clips, each a function of its phase 0..1 posing the rig. SPEED: what each gait's planted feet travel at, m/s (MountModel holds the same).
# A planted leg is solved from where its toe is on the ground. A swinging one runs through keyed joint angles, the way a horse's does: it folds
# behind, swings through folded, straightens out in front and comes back a little to land. It leaves and meets the ground at the planted leg's own angles.
from beastpose import *
from spec import A
from bisect import bisect_right
SPEED,LEN,DUTY=A.SPEED,A.LEN,getattr(A,'DUTY',None)
ORDER=dict(Walk=(.75,.25,0,.5),Trot=(0,.5,.5,0),Gallop=(.67,.53,0,.88)) # when each foot lands: left fore, right fore, left hind, right hind
s1=lambda p,a=0: math.sin(TAU*(p+a)); c1=lambda p,a=0: math.cos(TAU*(p-a))
def bump(p,at,w):
    d=abs((p-at+.5)%1-.5)/w; return .5+.5*math.cos(math.pi*d) if d<1 else 0
BLADE,CAN=.38,1.3 # how much of a planted fore leg's lean its shoulder blade and its cannon take
def rest(r):
    o=[]
    for i in range(5): d=r.dir0(f'Tail{i+1}'); o.append(math.degrees(math.atan2(d.z,d.y)))
    return o
def tail(r,add,sway,p,lag=.08): r.tail([a+b for a,b in zip(rest(r),add)],lambda i:sway*(.3+.22*i)*s1(p,-lag*i))
FORE=('Scapula','UpperArm','Forearm','Hand','Fingers'); HIND=('Thigh','Shin','Metatarsal','Toes')
# the gallop's swing: how far each bone is turned from rest in the world, degrees, + backward, by how far through the swing it is
SF=[(.16,(7,10,17,80,135)),(.38,(-3,-12,-24,72,118)),(.58,(-13,-28,-52,18,58)),(.78,(-17,-29,-54,-36,-8)),(.92,(-14,-24,-40,-39,-24))]
SH=[(.16,(14,42,32,95)),(.38,(-12,46,8,78)),(.58,(-34,18,-18,34)),(.78,(-44,-12,-37,-2)),(.92,(-38,-22,-37,-16))]
NOM={1:((8,14,24,30,48),(-10,-18,-28,-26,-6)),0:((14,18,30,52),(-28,-20,-28,-4))}
def spline(ts,vs,m0,m1,t):
    i=min(max(bisect_right(ts,t)-1,0),len(ts)-2); n=len(ts)
    def sl(k):
        if k==0: return m0
        if k==n-1: return m1
        a=(vs[k]-vs[k-1])/(ts[k]-ts[k-1]); b=(vs[k+1]-vs[k])/(ts[k+1]-ts[k]); h0=ts[k]-ts[k-1]; h1=ts[k+1]-ts[k]; return (a*h1+b*h0)/(h0+h1)
    h=ts[i+1]-ts[i]; x=(t-ts[i])/h; a,b=vs[i],vs[i+1]; ma,mb=sl(i)*h,sl(i+1)*h
    return a*(1+2*x)*(1-x)**2+ma*x*(1-x)**2+b*x*x*(3-2*x)+mb*x*x*(x-1)
def planted(r,sd,front,t,reach,off,roll,can=1):
    y=lerp(-reach,reach,t); strut=math.degrees(math.atan2(y+off,A.LF if front else A.LH)); hoof=roll*sm((t-.6)/.4)
    r.leg(sd,front,(0,y+off,0),strut*(can if front else 1)+(.35 if front else .15)*hoof,hoof,blade=BLADE*strut)
def angles(r,sd,front):
    """How far each bone of the leg is turned from rest about the horse's cross axis, degrees."""
    o=[]
    for n in (FORE if front else HIND):
        d=r.R[sd+n]@(r.T[sd+n]-r.H[sd+n]); e=r.T[sd+n]-r.H[sd+n]; a=math.degrees(math.atan2(d.y,-d.z)-math.atan2(e.y,-e.z)); o.append((a+180)%360-180)
    return o
memo={}
def legs(r,p,name,duty,order,trunk,k,fy=0,hy=0,roll=34,clear=.035,can=1):
    T,speed=LEN[name],SPEED[name]; reach=speed*T*duty/2
    if name not in memo:
        memo[name]=ends={}
        for i,(sd,front) in enumerate((('Left',1),('Right',1),('Left',0),('Right',0))):
            def at(t):
                r.reset(); trunk((t*duty-order[i])%1); planted(r,sd,front,t,reach,fy if front else hy,roll,can); return angles(r,sd,front)
            e=.04; a1,a0=at(1),at(1-e); b0,b1=at(0),at(e); w=(1-duty)/duty/e
            ends[sd,front]=(a1,[(x-y)*w for x,y in zip(a1,a0)],b0,[(y-x)*w for x,y in zip(b0,b1)])
        r.reset(); trunk(p)
    for i,(sd,front) in enumerate((('Left',1),('Right',1),('Left',0),('Right',0))):
        q=(p+order[i])%1
        if q<duty: planted(r,sd,front,q/duty,reach,fy if front else hy,roll,can); continue
        t=(q-duty)/(1-duty); up,mu,dn,md=memo[name][sd,front]; keys=SF if front else SH; n0,n1=NOM[front]; kf=k[0 if front else 1]*A.SWING
        for j,b in enumerate(FORE if front else HIND):
            ts=[0]+[z[0] for z in keys]+[1]; vs=[up[j]]+[lerp(up[j],dn[j],z[0])+kf*(z[1][j]-lerp(n0[j],n1[j],z[0])) for z in keys]+[dn[j]]
            lim=lambda m:max(-260,min(260,m))
            r.world(sd+b,rx(spline(ts,vs,lim(mu[j]),lim(md[j]),t)))
        # a hoof swings clear of the ground: folded up a little more wherever the keys would bring it too low
        c=FORE[1:] if front else HIND; tip=sd+c[-1]; low=lambda: min((r.P[tip]+r.R[tip]@(q_-r.H[tip])).z for q_ in (r.T[tip],r.T[tip]+Vector((0,.13,0))))-r.T[tip].z
        g_=1-sm((t-.4)/.3); shape=(-1,lerp(-1,.6,g_),1.2*g_,1.2*g_) if front else (-1,lerp(-.8,1,g_),-.2*g_,.6*g_) # folded behind, reaching in front
        for _ in range(3):
            e=math.sin(math.pi*t); need=clear*e-low(); need=.006*math.log1p(math.exp(min(need/.006,60)))*min(1,3*e)
            if need<1e-4: break
            fold=shape; had=[r.R[sd+b].copy() for b in c]; z0=low()
            for b,q_,g in zip(c,had,fold): r.world(sd+b,rx(2*g)@q_)
            d=(low()-z0)/2; turn=min(18,need/max(d,.004))
            for b,q_,g in zip(c,had,fold): r.world(sd+b,rx(turn*g)@q_)
def neck(r,pitch,head=0,yaw=0,headyaw=0): r.neck([a*A.NECK for a in pitch],head=head*A.HEAD,yaw=yaw,headyaw=headyaw)
def ears(r,l,q): r.ears([a*A.EARS for a in l],[a*A.EARS for a in q])
def Idle(r,p):
    br=s1(2*p); low=bump(p,.62,.2); look=14*bump(p,.25,.16)-9*bump(p,.9,.1); shift=bump(p,.42,.3)
    r.trunk((.012*(shift-.5),0,-.006+.004*br),roll=.7*(shift-.5),flex=.4*br)
    neck(r,(1+.6*br+7*low,1+.5*br+6*low,3*low),head=-1.2*br+3*low,yaw=look*.8,headyaw=look*.45)
    tk=bump(p,.18,.03)+bump(p,.23,.03)+bump(p,.7,.03); tl=bump(p,.5,.04)+bump(p,.93,.03); ears(r,(14*tl,30*tl+10*bump(p,.25,.16)),(14*tk,30*tk))
    sw=bump(p,.36,.09)+.7*bump(p,.8,.08); tail(r,[3*sw*(i>0) for i in range(5)],(6+30*sw)*A.EARS,4*p)
    for sd in('Left','Right'): r.leg(sd,1,(0,0,0),0,0); r.leg(sd,0,(0,0,0),0,0)
def Walk(r,p):
    def trunk(p): r.trunk((.018*s1(p,.05),0,-.038+.012*c1(2*p,.05)),pitch=.6*s1(2*p),roll=1.4*s1(p,.05),yaw=1.6*s1(p,.25),side=-2.5*s1(p,.25),flex=.6*s1(2*p,.2))
    trunk(p); legs(r,p,'Walk',DUTY['Walk'],ORDER['Walk'],trunk,(.46,.34),fy=.045,roll=30,clear=.022)
    n=s1(2*p,.12); neck(r,(6+2.2*n,4+1.8*n,1),head=-3-1.8*n,yaw=1.5*s1(p,.3)); ears(r,(3*n,6),(3*n,6)); tail(r,(2,3,2,1,0),13*A.EARS,p)
def Trot(r,p):
    def trunk(p): r.trunk((0,0,-.06+.04*c1(2*p,.94)),pitch=.7*s1(2*p,.2),roll=1.2*s1(p),yaw=1.0*s1(p,.25),side=-1.5*s1(p,.25))
    trunk(p); legs(r,p,'Trot',DUTY['Trot'],ORDER['Trot'],trunk,(.78,.62),fy=.04)
    n=s1(2*p,.1); neck(r,(4+1.2*n,3+1*n,0),head=-1-1.2*n); ears(r,(-4,2),(-4,2)); tail(r,[a-3*n for a in A.TAIL['Trot']],10*A.EARS,p)
def Gallop(r,p):
    # left hind at 0, right hind, left fore, right fore; then gathered in the air until the left hind lands again
    def trunk(p): r.trunk((.012*s1(p,.1),0,-.07+.055*c1(p,.84)),pitch=.5+2.8*c1(p,.55),flex=2+7*c1(p,.90),yaw=1.2*s1(p,.1),roll=1.5*s1(p,.2))
    trunk(p); legs(r,p,'Gallop',DUTY['Gallop'],ORDER['Gallop'],trunk,(1,1),can=CAN,fy=.12,hy=-.03,roll=42)
    f=c1(p,.52); neck(r,(17+6*f,10+4*f,2+1*f),head=-22-6*f); ears(r,(38,-6),(38,-6))
    tail(r,[a+(5+i)*s1(p,.05-.08*i) for i,a in enumerate(A.TAIL['Gallop'])],4,p)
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
STEP=dict(Walk=.008,Trot=.006,Gallop=.0045) # seconds between the poses averaged
CLIPS=dict(Idle=Idle,**{n:soft(f,STEP[n]/LEN[n]) for n,f in (('Walk',Walk),('Trot',Trot),('Gallop',Gallop))})
if A.name=='Frog': # it hops: clips of its own
    from frogpose import *
    from frogclips import CLIPS,LEN,SPEED
