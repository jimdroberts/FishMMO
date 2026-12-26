# Planted toes against the ground's own travel, swinging toes against the ground's height, and jumps: blender -b -P slip.py -- <rigged.blend>
import bpy,sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from horseclips import *
bpy.ops.wm.open_mainfile(filepath=sys.argv[-1]); r=Horse(bpy.data.objects['Horse']); N=240
D=dict(Walk=(.62,(.75,.25,0,.5)),Trot=(.36,(0,.5,.5,0)),Gallop=(.21,(.67,.53,0,.88)))
for c,(duty,order) in D.items():
    o=[]
    for i,(sd,e) in enumerate((('Left','Fingers'),('Right','Fingers'),('Left','Toes'),('Right','Toes'))):
        A=[]; 
        for k in range(N): r.reset(); CLIPS[c](r,k/N); n=sd+e; A.append((s:=r.P[n]+r.R[n]@(r.T[n]-r.H[n])).copy())
        v=SPEED[c]*LEN[c]/N; pl=[k for k in range(N) if (k/N+order[i])%1<duty-1/N]; slip=max(abs((A[(k+1)%N].y-A[k].y)-v) for k in pl)*N/LEN[c]; low=min(a.z for a in A)-r.T[n].z; hi=max(a.z for a in A)-r.T[n].z; hop=max(abs(A[k].z-r.T[n].z) for k in pl)
        step=max((A[(k+1)%N]-A[k]).length for k in range(N))/v; o.append(f'{sd[0]}{e[0]} slip {slip:.2f} m/s, off ground {hop*100:.1f} cm, lowest {low*100:.1f}, highest {hi*100:.0f}, fastest {step:.1f}x')
    print('OUT',c,*o,sep='\nOUT   ')
