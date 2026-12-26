# Where the boar's joints lie on its own mesh (model units, facing -Y, left = +X, up = +Z), its size, and how it moves.
from mathutils import Vector
NAME='Boar'; S=2.0; BACK=.035 # metres a unit; moved back so its feet stand round the origin
L=lambda *q:[Vector(p) for p in q]
TRUNK=L((0,.15,.32),(0,.05,.325),(0,-.06,.325),(0,-.17,.335)); NECK=L((0,-.17,.335),(0,-.215,.36),(0,-.255,.385)); HEAD=(0,-.42,.335); SNOUT=(0,-.50,.312)
TAIL=L((0,.215,.340),(0,.26,.325),(.001,.31,.317),(-.008,.37,.330),(-.010,.43,.340),(-.010,.50,.335))
FORE=L((.065,-.115,.385),(.092,-.225,.255),(.088,-.135,.165),(.076,-.186,.085),(.076,-.189,.030),(.078,-.236,.004))
HIND=L((.070,.115,.315),(.094,.055,.205),(.074,.150,.100),(.074,.145,.032),(.076,.101,.004))
EAR=L((.072,-.285,.455),(.140,-.283,.540))
# what each gait's planted feet travel at, m/s (WildlifeModel holds the same); seconds a clip; share of a stride a foot is down
SPEED=dict(Walk=1.2,Trot=3.2,Gallop=7.0)
LEN=dict(Idle=8.0,Forage=8.0,Walk=40/60,Trot=24/60,Gallop=19/60,Attack=42/60,Death=66/60)
DUTY=dict(Walk=.62,Trot=.40,Gallop=.23)
LF,LH=.385*S,.315*S # how long the legs are, shoulder blade and hip to the ground
class A: name=NAME
