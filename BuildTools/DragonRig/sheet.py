# Pictures of the clips from two sides, and how low the feet go: rigged.blend <folder> [clip ...]
import bpy,sys,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from clips import *
import clips
a=sys.argv[sys.argv.index('--')+1:]; src,out=a[:2]; which=a[2:] or list(CLIPS)
bpy.ops.wm.open_mainfile(filepath=src); r=Rig(bpy.data.objects['Dragon']); body=bpy.data.objects['Dragon_Body']
sc=bpy.context.scene; sc.render.engine='BLENDER_WORKBENCH'; sh=sc.display.shading; sh.light='STUDIO'; sh.color_type='TEXTURE'; sh.show_cavity=True
sc.render.resolution_x=560; sc.render.resolution_y=400; r.ob.hide_render=True
bpy.ops.mesh.primitive_plane_add(size=14,location=(0,0,0)); pl=bpy.context.object; m=bpy.data.materials.new('g'); m.diffuse_color=(.6,.65,.55,1); pl.data.materials.append(m)
cam=bpy.data.objects.new('c',bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam; cam.data.lens=50
def shot(n,d,dist,c):
    d=Vector(d).normalized(); cam.location=Vector(c)+d*dist; cam.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=n; bpy.ops.render.render(write_still=True)
for n in which:
    air=n in('Fly','Hover','Glide'); pl.hide_render=air; worst=0; low=[]
    for i in range(48):
        p=i/48; r.reset(); CLIPS[n](r,p); r.apply(); bpy.context.view_layer.update()
        if not air:
            dg=bpy.context.evaluated_depsgraph_get(); e=body.evaluated_get(dg).to_mesh(); low.append(min(v.co.z for v in e.vertices))
        if i%8==0:
            shot(f'{out}/s_{n}_{i//8}.png',(1,-.25,.12) if not air else (1,-.5,.3),15 if not air else 18,(0,-.2,1.2)); shot(f'{out}/t_{n}_{i//8}.png',(.35,1,.35) if air else (.5,-1,.35),16,(0,-.2,1.2))
    if low: print('LOW',n,'min %.3f max %.3f'%(min(low),max(low)))
