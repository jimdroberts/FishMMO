# Numbers for every clip on the skinned mesh: run.sh check <rigged.blend>
import bpy,sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
import numpy as np
from clips import *
bpy.ops.wm.open_mainfile(filepath=sys.argv[-1]); rig=bpy.data.objects[NAME]; body=[o for o in bpy.data.objects if o.type=='MESH'][0]; r=Beast(rig); me=body.data
gn=[g.name for g in body.vertex_groups]; W=np.zeros((len(me.vertices),len(gn))); [W.__setitem__((v.index,g.group),g.weight) for v in me.vertices for g in v.groups]; V=np.array([v.co[:] for v in me.vertices])
def skin():
    P=np.zeros_like(V)
    for j,n in enumerate(gn): R=np.array(r.R[n].to_matrix()); P+=W[:,j:j+1]*((V-np.array(r.H[n]))@R.T+np.array(r.P[n]))
    return P
hoof={sd+n:np.where(W[:,gn.index(sd+n)]>.99)[0] for sd in('Left','Right') for n in('Fingers','Toes')}; nose=np.where(W[:,gn.index('Snout')]>.6)[0]
for c,fn in CLIPS.items():
    F=round(LEN[c]*60) if c in ONCE or c in SPEED else 240; once=c in ONCE; P=[]; short=-9
    for i in range(F+1 if once else F): r.reset(); r.worst=-9; fn(r,i/F); r.fill(); P.append(skin()); short=max(short,r.worst)
    P=np.array(P); low=P[:,:,2].min(1); dt=LEN[c]/F; print(f'OUT {c}: frames {F}, lowest {low.min()*100:.1f} cm (at {low.argmin()/F:.2f}), last {low[-1]*100:.1f}, snout lowest {P[:,nose,2].min()*100:.1f}, legs short by {short*100:.1f} cm')
    Q=P if once else np.concatenate([P[-2:],P,P[:2]]); a=np.linalg.norm(Q[2:]-2*Q[1:-1]+Q[:-2],axis=2); i=np.unravel_index(a.argmax(),a.shape); nb=gn[W[i[1]].argmax()]; print(f'OUT    sharpest change {a.max()*100:.1f} cm/frame² at frame {i[0]} on {nb}; trunk {a[:,W[:,[gn.index(q) for q in ("Hips","Spine","Chest")]].sum(1)>.6].max()*100:.1f}')
    if c in SPEED:
        for k,(sd,f) in enumerate(LEGS):
            v=P[:,hoof[sd+('Fingers' if f else 'Toes')]]; m=v[:,:,2].min(1); dn=[i for i in range(F) if (i/F+ORDER[c][k])%1<DUTY[c]-1/F]; j=[abs((v[(i+1)%F,q,1]-v[i,q,1])/dt-SPEED[c]) for i in dn for q in[int(v[i,:,2].argmin())]]
            print(f'OUT    {sd} {"fore" if f else "hind"}: slip mean {np.mean(j):.2f} m/s, planted height {m[dn].min()*100:.1f}..{m[dn].max()*100:.1f} cm, swing up to {m.max()*100:.0f} cm')
