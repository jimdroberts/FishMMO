# What each animal is: where its joints lie on its own mesh (model units, facing -Y, left = +X, off-centre taken out), how its skin is shared out,
# where its tack goes and how it moves. Chosen by BEAST=cow|llama|frog (the frog has its own rig and clips: frogrig.py, frogclips.py).
import os,math
from mathutils import Vector
from types import SimpleNamespace as N
BEAST=os.environ.get('BEAST','cow')
L=lambda *q:[Vector(p) for p in q]
mir=lambda v:Vector((-v[0],v[1],v[2]))
COW=N(name='Cow',tufted=False,S=2.3,turn=lambda v:(v.x+.049,v.y,v.z),
 trunk=L((0,.27,.49),(0,.12,.485),(0,-.03,.475),(0,-.17,.52)), neck=L((0,-.17,.52),(0,-.215,.565),(.001,-.26,.61),(.004,-.30,.65)), yaw=28.5,roll=0,head=(.22,.55),mid=(.16,.58),
 tail=L((0,.405,.600),(0,.470,.600),(0,.488,.500),(.004,.480,.390),(.022,.468,.280),(.040,.465,.170)),
 fore=L((.075,-.115,.565),(.105,-.235,.42),(.092,-.150,.325)), foreL=L((.085,-.163,.170),(.082,-.157,.062),(.087,-.215,.008)), foreR=L((-.070,-.161,.170),(-.066,-.156,.062),(-.071,-.215,.008)),
 hindL=L((.075,.315,.465),(.100,.262,.335),(.068,.408,.205),(.070,.383,.065),(.075,.328,.008)), hindR=L((-.075,.310,.465),(-.100,.240,.335),(-.072,.372,.205),(-.080,.343,.065),(-.095,.285,.008)),
 ear=((.062,.035,.640),(.155,.025,.612)), feet=dict(Fingers=(.079,-.215,.008),Toes=(.080,.307,.008)),
 foreback=.02,hindfront=.10,necky=(-.33,0),noleg=(-.31,.45),arm=(.325,.395,-.33),hoof=.040,soft=.27,
 hard=lambda s,z,y,up:__import__('numpy').maximum(__import__('numpy').maximum(up(s,.0,.055),up(z,.665,.69)*(s>-.06))*up(z,.425,.47)*(y<-.2),(z>.70)*(y<-.22)),
 eartip=lambda l,s,z:(l>.09)&(z<.66)&(z>.565)&(s<.10)&(s>-.05), earlen=(.105,.055,.06,.085), earok=lambda l,z:(l>.05)&(z<.668),
 tailseed=True,taily=.42,tailz=.55,tailblend=(.41,.45),
 barrel=.45,saddle=.13, nose=((-.435,.555),(-.30,.45),.34), cheek=((-.425,.575),(-.375,.600),(-.335,.625)), 
 SPEED=dict(Walk=1.3,Trot=3.4,Gallop=7.6),LEN=dict(Idle=8.0,Walk=1.0,Trot=.6,Gallop=29/60),DUTY=dict(Walk=.64,Trot=.38,Gallop=.22),LF=1.0,LH=.96,NECK=.7,HEAD=.8,EARS=.45,TAIL=dict(Trot=(5,6,8,6,5),Gallop=(10,16,26,26,24)),SWING=.82)
LLAMA=N(name='Llama',tufted=True,S=2.1,turn=lambda v:(v.y,-v.x,v.z),
 trunk=L((0,.24,.525),(0,.10,.535),(0,-.03,.525),(0,-.17,.53)), neck=L((0,-.17,.53),(0,-.245,.62),(.001,-.285,.71),(-.006,-.31,.80)), yaw=-21.1,roll=4.9,head=(.15,.80),mid=(.13,.814),
 tail=L((0,.285,.580),(0,.325,.590),(0,.365,.565),(0,.385,.520),(.003,.395,.470),(.005,.400,.415)),
 fore=L((.06,-.10,.585),(.10,-.215,.44),(.085,-.115,.36)), foreL=L((.080,-.128,.185),(.083,-.130,.045),(.083,-.183,.006)), foreR=L((-.072,-.155,.185),(-.074,-.158,.045),(-.074,-.207,.006)),
 hindL=L((.070,.270,.530),(.090,.235,.375),(.062,.405,.210),(.068,.398,.045),(.073,.350,.006)), hindR=L((-.070,.265,.530),(-.090,.180,.365),(-.080,.255,.205),(-.086,.194,.045),(-.090,.135,.006)),
 ear=((.045,.065,.905),(.088,.070,.985)), feet=dict(Fingers=(.079,-.195,.006),Toes=(.082,.255,.006)),
 foreback=.03,hindfront=.05,necky=(-.27,.56),noleg=(-.20,.58),arm=(.36,.43,-.30),hoof=.026,soft=.33,
 hard=lambda s,z,y,up:__import__('numpy').maximum(up(s,.02,.07)*up(z,.755,.79),up(z,.83,.87))*(y<-.2),
 eartip=lambda l,s,z:(l>.03)&(z>.95), earlen=(.095,.06,.035,.055), earok=lambda l,z:(l>.03)&(z>.90),
 tailseed=False,taily=.27,tailz=.38,tailblend=(.29,.32),
 barrel=.49,saddle=.06, nose=((-.440,.828),(-.425,.775),.14), cheek=((-.405,.825),(-.375,.850),(-.345,.875)),
 SPEED=dict(Walk=1.35,Trot=3.6,Gallop=8.2),LEN=dict(Idle=8.0,Walk=58/60,Trot=34/60,Gallop=28/60),DUTY=dict(Walk=.62,Trot=.37,Gallop=.21),LF=.96,LH=1.03,NECK=.6,HEAD=.55,EARS=.8,TAIL=dict(Trot=(8,8,8,6,5),Gallop=(14,20,26,26,24)),SWING=.88)
# The frog: H hip, K knee, A ankle, B where the toes begin, T their tips; sitting (S*) and as its hind legs are made and bound, half open (B*).
FROG=N(name='Frog',tufted=False,S=1.8,tall=21/16,
 trunk=L((0,.36,.30),(0,.18,.33),(0,.01,.36),(0,-.16,.43)),neck=L((0,-.16,.45),(0,-.25,.52),(0,-.48,.57)),throat=L((0,-.10,.40),(0,-.27,.36)),
 fore=L((.10,-.06,.45),(.195,-.085,.415),(.262,-.060,.265),(.265,-.150,.070),(.272,-.235,.028),(.285,-.340,.012)),
 hip=Vector((.130,.385,.265)),knee=Vector((.272,.105,.205)),ankle=Vector((.222,.440,.040)),ball=Vector((.283,.270,.018)),toe=Vector((.300,.170,.010)),
 bknee=(.62,-.62,-.32),bshin=(-.05,.62,-.78),lift=.035,bulge=.010,
 barrel=.30,saddle=.105,arc=.72,drop=.42,long=.86,gap=.022,nose=((-.425,.660),(-.375,.480),.42),cheek=((-.350,.585),(-.290,.590),(-.225,.590)),collar=((-.195,.690),(-.250,.335),.62),
 SPEED=dict(Walk=1.7,Trot=4.6,Gallop=7.2),LEN=dict(Idle=6.0,Walk=42/60,Trot=45/60,Gallop=48/60,Leap=1.0,Land=.5))
A=dict(cow=COW,llama=LLAMA,frog=FROG)[BEAST]
