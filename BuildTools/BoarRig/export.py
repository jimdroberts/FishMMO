# rigged.blend -> Boar.fbx: one mesh on one texture in three levels of detail, every clip keyed at 60 a second.
# blender -b -P export.py -- <rigged.blend> <Boar.fbx>
import bpy,sys,os; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from clips import *
src,out=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=src); sc=bpy.context.scene; sc.render.fps=60
rig=bpy.data.objects[NAME]; base=bpy.data.objects[NAME+'_Body']; lods=[]
def only(*o):
    bpy.ops.object.select_all(action='DESELECT'); [x.select_set(True) for x in o]; bpy.context.view_layer.objects.active=o[0]
for i,k in enumerate((1,.45,.18)):
    o=base.copy(); o.data=base.data.copy(); o.name=o.data.name=f'{NAME}_LOD{i}'; sc.collection.objects.link(o); only(o)
    if k<1: d=o.modifiers.new('dec','DECIMATE'); d.ratio=k; bpy.ops.object.modifier_move_to_index(modifier='dec',index=0); bpy.ops.object.modifier_apply(modifier='dec')
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL',lock_active=False)
    o.data.calc_loop_triangles(); print('OUT LOD',i,'triangles',len(o.data.loop_triangles),'corners',len(o.data.vertices),'unweighted',sum(sum(g.weight for g in v.groups)<.99 for v in o.data.vertices)); lods.append(o)
bpy.data.objects.remove(base); r=Beast(rig); rig.animation_data_create()
def make(n,frames,fn,once=False):
    a=bpy.data.actions.new(n); rig.animation_data.action=a; prev={}
    for f in range(frames+1):
        r.reset(); fn(r,f/frames if once else (f%frames)/frames); r.apply()
        for pb in rig.pose.bones:
            q=pb.rotation_quaternion.copy()
            if pb.name in prev and q.dot(prev[pb.name])<0: q.negate(); pb.rotation_quaternion=q
            prev[pb.name]=q
            if pb.name!='Root': pb.keyframe_insert('rotation_quaternion',frame=f,group=pb.name)
        rig.pose.bones['Hips'].keyframe_insert('location',frame=f,group='Hips')
    a.use_fake_user=True; print('OUT clip',n,frames,'frames')
make('0Rest',1,lambda r,p:r.trunk())
for n,fn in CLIPS.items(): make(n,round(LEN[n]*60),fn,n in ONCE)
rig.animation_data.action=bpy.data.actions['0Rest']; only(rig,*lods); sc.frame_start=0
bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0.0,mesh_smooth_type='FACE',path_mode='STRIP',embed_textures=False,use_armature_deform_only=False)
bpy.ops.wm.save_as_mainfile(filepath=out.replace('.fbx','_final.blend'),compress=True)
