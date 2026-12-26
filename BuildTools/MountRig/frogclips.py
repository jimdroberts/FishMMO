# The frog's clips, each a function of its phase 0..1. On the ground: Idle sits and breathes, Walk is a toad's crawl, Trot a string of hops,
# Gallop long bounds; planted feet travel at SPEED, m/s. In the air: Leap is no cycle but the whole arc of a jump, 0 as it leaves the ground, .5 at
# the top, 1 coming down: the game picks the phase from how fast it rises or falls. Land plays once as it comes down.
from frogpose import *
from bisect import bisect_right
SPEED,LEN=A.SPEED,A.LEN
HB=A.ball; FB=Vector((.272,-.235,.028)) # where the hind and the fore toes begin, sitting
s1=lambda p,a=0: math.sin(TAU*(p+a)); c1=lambda p,a=0: math.cos(TAU*(p-a))
def bump(p,at,w):
    d=abs((p-at+.5)%1-.5)/w; return .5+.5*math.cos(math.pi*d) if d<1 else 0
def curve(keys,t,loop=False,m0=None,m1=None):
    """A smooth curve through keys (t, tuple); loop: it comes round again; m0, m1: how fast it leaves the first key and meets the last."""
    ts=[k[0] for k in keys]; vs=[k[1] if hasattr(k[1],'__len__') else (k[1],) for k in keys]; n=len(ts)
    if loop: ts=[ts[-2]-1,ts[-1]-1]+ts+[ts[0]+1,ts[1]+1]; vs=vs[-2:]+vs+vs[:2]; n+=4
    t=max(ts[0],min(ts[-1],t)); i=min(max(bisect_right(ts,t)-1,0),n-2); h=ts[i+1]-ts[i]; x=(t-ts[i])/h; o=[]
    for c in range(len(vs[0])):
        def sl(k):
            if k==0: return m0[c] if m0 else 0
            if k==n-1: return m1[c] if m1 else 0
            h0,h1=ts[k]-ts[k-1],ts[k+1]-ts[k]; a,b=(vs[k][c]-vs[k-1][c])/h0,(vs[k+1][c]-vs[k][c])/h1; return (a*h1+b*h0)/(h0+h1)
        a,b=vs[i][c],vs[i+1][c]; o.append(a*(1+2*x)*(1-x)**2+sl(i)*h*x*(1-x)**2+b*x*x*(3-2*x)+sl(i+1)*h*x*x*(x-1))
    return o
SIT,PUSH=(.45,-1,.1),(1,-.45,-.05) # which way the knee points: folded, and stretched
def knee(k): return Vector(SIT).lerp(Vector(PUSH),max(0,min(1,k)))
def Idle(r,p):
    br=s1(3*p); look=16*bump(p,.30,.13)-12*bump(p,.72,.12); sh=bump(p,.5,.22)
    r.trunk(off=(.006*(sh-.5),0,.0035*br),pitch=-.7*br,roll=.8*(sh-.5),flex=.5*br,head=.8*br-3*bump(p,.30,.15),look=look,throat=3.5*s1(18*p)*(.55+.45*s1(3*p,.2)))
    for sd in('Left','Right'): r.fore(sd,FB); r.hind(sd,HB)
def Walk(r,p):
    T,v,duty=LEN['Walk'],SPEED['Walk']/S,.60; reach=v*T*duty/2; w=v*T*(1-duty)
    r.trunk(off=(.010*s1(p,.05),0,-.045+.007*c1(2*p,.1)),pitch=-1+1.0*s1(2*p,.1),roll=2.2*s1(p,.05),yaw=3*s1(p,.27),side=-6*s1(p,.27),head=1-1.2*s1(2*p,.2),look=-2.5*s1(p,.27),throat=2*s1(4*p))
    for sd,front,o in(('Left',1,.75),('Right',1,.25),('Left',0,0),('Right',0,.5)):
        q=(p+o)%1; y0=-.205 if front else .285; x0,z0=((.268,FB.z) if front else (.292,HB.z))
        if q<duty: t=q/duty; y=lerp(-reach,reach,t); z=0; roll=34*sm((t-.62)/.38); toes=0
        else:
            t=(q-duty)/(1-duty); m=(2*reach)*(1-duty)/duty; y,z,roll,toes=curve([(0,(reach,0,34,0)),(.30,(reach*.72,.040,52,34)),(.66,(-reach*.62,.050,14,10)),(1,(-reach,0,0,0))],t,m0=(m,.10,60,40),m1=(m*.8,-.12,0,0))
        if front: r.fore(sd,(x0+.02*z/.05,y0+y,z0+z),heel=roll*.8,toes=toes,blade=10*(y/reach),pole=(.8,1,.1))
        else: r.hind(sd,(x0+.015*z/.05,y0+y,z0+z),heel=roll,toes=toes,pole=knee(.25+.45*(y/reach+1)/2))
# A hop. The hind feet push from 0 to `hd`, it flies, the forefeet take the ground from `fl` to `fl+fd`, and the hind feet swing in under it to push again.
def hop(r,p,n,hd,fl,fd,body,h0,f0,trail,tuck):
    T,v=LEN[n],SPEED[n]/S; dz,pitch,flex,head=curve(body,p,loop=True); r.trunk(off=(0,0,dz),pitch=pitch,flex=flex,head=head,throat=2*s1(3*p))
    m=v*T; q=p%1
    for sd in('Left','Right'):
        if q<hd: t=q/hd; r.hind(sd,(HB.x,h0+m*q,HB.z),heel=72*sm((t-.12)/.88)*1.0,toes=0,pole=knee(t*1.1))
        else:
            t=(q-hd)/(1-hd); L=1-hd; e=h0+m*hd
            y,z,x,heel,toes,k=curve([(0,(e,HB.z,HB.x,72,0,1))]+trail+[(1,(h0,HB.z,HB.x,0,0,0))],t,m0=(m*L*.9,.2,0,90,60,0),m1=(m*L*.8,-.35,0,0,0,0)); r.hind(sd,(x,y,max(z,HB.z-.0)),heel=heel,toes=toes,pole=knee(k))
        if fl<=q<fl+fd: t=(q-fl)/fd; r.fore(sd,(FB.x,f0+m*(q-fl),FB.z),heel=46*sm((t-.45)/.55),blade=lerp(-10,12,t),pole=(.8,1,.1))
        else:
            t=((q-fl-fd)%1)/(1-fd); L=1-fd; e=f0+m*fd
            y,z,x,heel,toes,bl=curve([(0,(e,FB.z,FB.x,46,0,12))]+tuck+[(1,(f0,FB.z,FB.x,0,0,-10))],t,m0=(m*L*.8,.2,0,60,60,0),m1=(m*L*.8,-.5,0,0,0,0)); r.fore(sd,(x,y,z),heel=heel,toes=toes,blade=bl,pole=(.8,1,.1))
def Trot(r,p): # body: how high, nose down, back rounded, head down
    hop(r,p,'Trot',.24,.66,.17,
        [(0,(-.075,-3,7,1)),(.12,(-.010,-13,1,8)),(.24,(.075,-16,-4,11)),(.42,(.125,-4,-2,3)),(.60,(.060,9,2,-6)),(.72,(-.030,10,5,-8)),(.86,(-.075,4,9,-4))],
        .12,-.36,
        [(.16,(1.00,.16,.27,128,20,.95)),(.40,(.80,.25,.28,116,26,.75)),(.68,(.34,.19,.31,44,26,.30)),(.88,(.10,.075,.30,6,4,.05))],
        [(.22,(-.13,.12,.27,66,40,14)),(.50,(-.12,.20,.27,62,44,10)),(.80,(-.33,.19,.27,18,10,-8)),(.93,(-.40,.085,.27,2,0,-12))])
def Gallop(r,p):
    hop(r,p,'Gallop',.165,.70,.115,
        [(0,(-.085,-4,9,2)),(.08,(-.020,-15,1,9)),(.165,(.080,-21,-6,14)),(.40,(.225,-5,-4,4)),(.60,(.120,10,1,-7)),(.74,(-.020,13,5,-10)),(.88,(-.085,5,10,-5))],
        .07,-.40,
        [(.13,(1.14,.22,.25,140,12,1)),(.40,(1.05,.36,.25,142,20,.95)),(.66,(.48,.30,.31,58,34,.40)),(.87,(.10,.10,.31,6,4,.05))],
        [(.20,(-.17,.15,.245,62,44,8)),(.52,(-.18,.27,.235,60,44,5)),(.80,(-.36,.25,.26,18,12,-8)),(.93,(-.45,.11,.27,2,0,-14))])
# the arc of a jump: body (how high over the rider's own rise, nose down, back, head), hind foot (y, z, x, heel, toes, knee), forefoot (y, z, x, heel, toes, blade)
ARC=[(0,(-.045,-8,5,4),(.27,HB.z,HB.x,6,0,.1),(-.235,FB.z,FB.x,10,0,0)),
     (.05,(.0,-20,0,12),(.56,-.02,.275,52,10,.7),(-.20,.09,.265,46,20,6)),
     (.13,(.02,-27,-6,17),(1.13,-.10,.25,128,18,1),(-.21,.13,.235,58,40,4)),
     (.30,(.02,-20,-6,13),(1.23,.10,.24,152,12,1),(-.205,.19,.225,64,46,3)),
     (.50,(.0,-5,-3,4),(1.17,.32,.25,150,18,.95),(-.215,.22,.225,58,42,2)),
     (.72,(.0,9,1,-5),(.86,.33,.30,98,34,.7),(-.33,.23,.255,28,18,-6)),
     (.90,(.0,15,3,-11),(.48,.19,.33,38,24,.35),(-.42,.13,.27,6,0,-12)),
     (1,(.0,15,3,-11),(.40,.15,.33,28,18,.28),(-.44,.075,.27,-4,-8,-14))]
def airborne(r,p,k=1):
    b=curve([(q[0],q[1]) for q in ARC],p); h=curve([(q[0],q[2]) for q in ARC],p); f=curve([(q[0],q[3]) for q in ARC],p); r.trunk(off=(0,0,b[0]),pitch=b[1],flex=b[2],head=b[3])
    for sd in('Left','Right'): r.hind(sd,(h[2],h[0],h[1]),heel=h[3],toes=h[4],pole=knee(h[5])); r.fore(sd,(f[2],f[0],f[1]),heel=f[3],toes=f[4],blade=f[5],pole=(.45,1,-.35))
def Leap(r,p): airborne(r,p)
def Land(r,p):
    # forefeet first, then the hind feet under it, the body sinks and comes up to sit
    dz,pitch,flex,head=curve([(0,(0,15,3,-11)),(.16,(-.055,9,7,-9)),(.36,(-.105,-1,10,1)),(.66,(-.030,-1.5,2,1.5)),(1,(0,0,0,0))],p); r.trunk(off=(0,0,dz),pitch=pitch,flex=flex,head=head,throat=6*math.sin(math.pi*min(1,p/.5)))
    y,z,x,heel,toes,k=curve([(0,(.40,.15,.33,28,18,.28)),(.18,(HB.y+.01,HB.z+.012,HB.x+.015,4,2,.05)),(.28,(HB.y,HB.z,HB.x,0,0,0)),(1,(HB.y,HB.z,HB.x,0,0,0))],p)
    fy,fz,fx,fh,ft,bl=curve([(0,(-.44,.075,.27,-4,-8,-14)),(.09,(-.36,FB.z,.272,0,0,-10)),(.30,(-.25,FB.z,FB.x,0,0,0)),(1,(FB.y,FB.z,FB.x,0,0,0))],p)
    for sd in('Left','Right'): r.hind(sd,(x,y,z),heel=heel,toes=toes,pole=knee(k)); r.fore(sd,(fx,fy,fz),heel=fh,toes=ft,blade=bl,pole=(.8,1,.1))
CLIPS=dict(Idle=Idle,Walk=Walk,Trot=Trot,Gallop=Gallop,Leap=Leap,Land=Land)
