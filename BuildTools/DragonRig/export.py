# rigged.blend -> Dragon.fbx: three levels of detail, the membranes given their second wall, every clip keyed
import bpy,sys,os,bmesh,math
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from clips import *
from mathutils.bvhtree import BVHTree
src,out=sys.argv[sys.argv.index('--')+1:]
bpy.ops.wm.open_mainfile(filepath=src); sc=bpy.context.scene; sc.render.fps=30
rig=bpy.data.objects['Dragon']; base=bpy.data.objects['Dragon_Body']
def only(*o):
    bpy.ops.object.select_all(action='DESELECT'); [x.select_set(True) for x in o]; bpy.context.view_layer.objects.active=o[0]
only(rig); bpy.ops.object.mode_set(mode='EDIT'); e=rig.data.edit_bones['Saddle']; e.head=(0,-.135*7,1.71); e.tail=(0,-.165*7,1.71); e.align_roll(Vector((0,0,1))); bpy.ops.object.mode_set(mode='OBJECT')
wing={g.index for g in base.vertex_groups if 'Wing' in g.name or 'Digit' in g.name}
def second_wall(o):
    """Skin that is one face thick (no inner side behind it) copied facing the other way."""
    bm=bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table(); t=BVHTree.FromBMesh(bm); dl=bm.verts.layers.deform.active; thin=[]
    for f in bm.faces:
        if not all(sum(w for g,w in v[dl].items() if g in wing)>.35 for v in f.verts): continue
        n=f.normal; hit=t.ray_cast(f.calc_center_median()-n*1e-3,-n,.55)
        if hit[0] is None or hit[1].dot(-n)<=0: thin.append(f)
    d=bmesh.ops.duplicate(bm,geom=thin+list({v for f in thin for v in f.verts})+list({x for f in thin for x in f.edges})); nf=[x for x in d['geom'] if isinstance(x,bmesh.types.BMFace)]
    bmesh.ops.reverse_faces(bm,faces=nf); bm.to_mesh(o.data); bm.free(); return len(nf)
only(base)
if base.data.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
bpy.ops.object.shade_smooth()
lods=[]
for i,r in enumerate((1,.36,.12)):
    o=base.copy(); o.data=base.data.copy(); o.name=o.data.name=f'Dragon_LOD{i}'; sc.collection.objects.link(o)
    if r<1:
        only(o); m=o.modifiers.new('dec','DECIMATE'); m.ratio=r; bpy.ops.object.modifier_move_to_index(modifier='dec',index=0); bpy.ops.object.modifier_apply(modifier='dec')
    k=second_wall(o); only(o); bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL',limit=4); bpy.ops.object.vertex_group_normalize_all(group_select_mode='ALL',lock_active=False)
    o.data.calc_loop_triangles(); print('LOD',i,'tris',len(o.data.loop_triangles),'verts',len(o.data.vertices),'second wall',k); lods.append(o)
bpy.data.objects.remove(base)
for m in {m for o in lods for m in o.data.materials}:
    if m.use_nodes: [m.node_tree.nodes.remove(n) for n in list(m.node_tree.nodes) if n.type=='TEX_IMAGE']
r=Rig(rig); rig.animation_data_create()
def make(n,frames,fn):
    a=bpy.data.actions.new(n); rig.animation_data.action=a; prev={}
    for f in range(frames+1):
        r.reset(); fn(r,(f%frames)/frames if frames>1 else 0); r.apply()
        for pb in rig.pose.bones:
            q=pb.rotation_quaternion.copy()
            if pb.name in prev and q.dot(prev[pb.name])<0: q.negate(); pb.rotation_quaternion=q
            prev[pb.name]=q
            if pb.name!='Root': pb.keyframe_insert('rotation_quaternion',frame=f,group=pb.name)
        rig.pose.bones['Hips'].keyframe_insert('location',frame=f,group='Hips')
    a.use_fake_user=True; print('CLIP',n,frames)
make('0Rest',1,lambda r,p:r.trunk())
for n,fn in CLIPS.items(): make(n,round(LEN[n]*30),fn)
rig.animation_data.action=bpy.data.actions['0Rest']; only(rig,*lods)
sc.frame_start=0
bpy.ops.export_scene.fbx(filepath=out,use_selection=True,object_types={'ARMATURE','MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,add_leaf_bones=False,primary_bone_axis='Y',secondary_bone_axis='X',bake_anim=True,bake_anim_use_all_actions=True,bake_anim_use_nla_strips=False,bake_anim_force_startend_keying=True,bake_anim_simplify_factor=0.0,mesh_smooth_type='FACE',path_mode='STRIP',embed_textures=False,use_armature_deform_only=False)
bpy.ops.wm.save_as_mainfile(filepath=out.replace('.fbx','_final.blend'),compress=True)
