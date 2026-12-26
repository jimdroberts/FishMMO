# tacked.blend -> <name>.fbx: animal and tack as one mesh on one texture, three levels of detail, every clip keyed.
# blender -b -P export.py -- <tacked.blend> <name.fbx>
import bpy,sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from clips import *
src,out=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=src); sc=bpy.context.scene; sc.render.fps=60
rig=bpy.data.objects[A.name]; body=bpy.data.objects[A.name+'_Body']; tack=bpy.data.objects['Tack']
def only(*o):
    bpy.ops.object.select_all(action='DESELECT'); [x.select_set(True) for x in o]; bpy.context.view_layer.objects.active=o[0]
# the animal's texture fills its square, so the leather's swatches take a strip under it: both share a texture 1/16 taller
TALL=17/16; own=hasattr(A,'tall') # (one whose texture was laid out so from the start keeps its places)
for o in (body,tack):
    o.data.uv_layers[0].name='UVMap'
for l in () if own else body.data.uv_layers[0].data: l.uv.y=(l.uv.y+1/16)/TALL
for l in () if own else tack.data.uv_layers[0].data: l.uv.y=(l.uv.y-1)/TALL
m=bpy.data.materials.new(A.name)
for o in (body,tack): o.data.materials.clear(); o.data.materials.append(m)
only(body,tack); bpy.ops.object.join(); base=bpy.context.object; lods=[]
for i,k in enumerate((1,.42,.16)):
    o=base.copy(); o.data=base.data.copy(); o.name=o.data.name=f'{A.name}_LOD{i}'; sc.collection.objects.link(o); only(o)
    if k<1: d=o.modifiers.new('dec','DECIMATE'); d.ratio=k; bpy.ops.object.modifier_move_to_index(modifier='dec',index=0); bpy.ops.object.modifier_apply(modifier='dec')
    bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL',lock_active=False)
    o.data.calc_loop_triangles(); un=sum(sum(g.weight for g in v.groups)<.99 for v in o.data.vertices); print('OUT LOD',i,'tris',len(o.data.loop_triangles),'verts',len(o.data.vertices),'unweighted',un); lods.append(o)
bpy.data.objects.remove(base); r=Beast(rig); rig.animation_data_create()
def make(n,frames,fn):
    a=bpy.data.actions.new(n); rig.animation_data.action=a; prev={}
    for f in range(frames+1):
        r.reset(); fn(r,f/frames if n in('Leap','Land') else (f%frames)/frames if frames>1 else 0); r.apply()
        for pb in rig.pose.bones:
            q=pb.rotation_quaternion.copy()
            if pb.name in prev and q.dot(prev[pb.name])<0: q.negate(); pb.rotation_quaternion=q
            prev[pb.name]=q
            if pb.name!='Root': pb.keyframe_insert('rotation_quaternion',frame=f,group=pb.name)
        rig.pose.bones['Hips'].keyframe_insert('location',frame=f,group='Hips')
    a.use_fake_user=True; print('OUT clip',n,frames)
make('0Rest',1,lambda r,p:r.trunk())
for n,fn in CLIPS.items(): make(n,round(LEN[n]*(30 if n=='Idle' else 60)),fn)
rig.animation_data.action=bpy.data.actions['0Rest']; only(rig,*lods); sc.frame_start=0
bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0.0,mesh_smooth_type='FACE',path_mode='STRIP',embed_textures=False,use_armature_deform_only=False)
bpy.ops.wm.save_as_mainfile(filepath=out.replace('.fbx','_final.blend'),compress=True)
