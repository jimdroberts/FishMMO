# The game's own test of planted feet, here on the exported FBX: blender -b -P feet.py -- <name.fbx>
import bpy,sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from spec import A
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=os.path.abspath(sys.argv[-1])); rig=[o for o in bpy.data.objects if o.type=='ARMATURE'][0]; sc=bpy.context.scene; fps=sc.render.fps
print('OUT',sc.render.fps,'fps; meshes',[(o.name,len(o.data.polygons),[round(v,2) for v in o.dimensions]) for o in bpy.data.objects if o.type=='MESH'],'saddle',[round(v,3) for v in rig.matrix_world@rig.data.bones['Saddle'].head_local])
acts={a.name:a for a in bpy.data.actions}; print('OUT clips',{k:tuple(a.frame_range) for k,a in acts.items()})
for g,pace in A.SPEED.items():
    a=[v for k,v in acts.items() if g in k][0]; rig.animation_data.action=a
    if a.slots: rig.animation_data.action_slot=a.slots[0]
    f0,f1=a.frame_range; S=120; o=[]; T={n:[] for n in('LeftFingers','RightFingers','LeftToes','RightToes')}
    for i in range(S):
        f=f0+(f1-f0)*i/S; sc.frame_set(int(f),subframe=f%1)
        for n in T: T[n].append((rig.matrix_world@rig.pose.bones[n].matrix).translation.copy())
    for n,p in T.items():
        low=min(q.z for q in p); v=sorted((p[i].y-p[i-1].y)*S/((f1-f0)/fps) for i in range(1,S) if p[i].z<low+.025 and p[i-1].z<low+.025); m=v[len(v)//2]; o.append(f'{n} {len(v)} {m/pace-1:+.1%}{"" if abs(m/pace-1)<.08 and len(v)>S//10 else " FAIL"}')
    print('OUT',g,pace,*o,sep=' | ')
