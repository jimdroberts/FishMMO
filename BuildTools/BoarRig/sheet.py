# Pictures of the clips: run.sh sheet <rigged.blend> <texture> <folder> <clip> <frames> <x,y,z view> [size m]
import bpy,sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from clips import *
a=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); sc=bpy.context.scene; rig=bpy.data.objects[NAME]; r=Beast(rig); n_=int(a[4]); D=Vector([float(q) for q in a[5].split(',')]); size=float(a[6]) if len(a)>6 else 2.5
p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.render.engine='CYCLES'; sc.cycles.device='GPU'; sc.cycles.samples=32; sc.cycles.use_denoising=False; sc.view_settings.view_transform='Standard'
m=bpy.data.materials.new('t'); m.use_nodes=True; t_=m.node_tree; b=t_.nodes['Principled BSDF']; b.inputs['Roughness'].default_value=.8; t=t_.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(a[1]); t_.links.new(t.outputs[0],b.inputs['Base Color'])
# drawn as the game draws it: a face seen from behind is not there
g=t_.nodes.new('ShaderNodeNewGeometry'); tr=t_.nodes.new('ShaderNodeBsdfTransparent'); mx=t_.nodes.new('ShaderNodeMixShader'); t_.links.new(g.outputs['Backfacing'],mx.inputs[0]); t_.links.new(b.outputs[0],mx.inputs[1]); t_.links.new(tr.outputs[0],mx.inputs[2]); t_.links.new(mx.outputs[0],t_.nodes['Material Output'].inputs[0])
for o in bpy.data.objects:
    if o.type=='MESH': o.data.materials.clear(); o.data.materials.append(m)
bpy.ops.mesh.primitive_plane_add(size=30); g=bpy.data.materials.new('g'); g.use_nodes=True; g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.35,.42,.3,1); bpy.context.object.data.materials.append(g)
W=bpy.data.worlds.new('w'); sc.world=W; W.use_nodes=True; W.node_tree.nodes['Background'].inputs[0].default_value=(.85,.9,1,1)
l=bpy.data.lights.new('s','SUN'); l.energy=3; lo=bpy.data.objects.new('s',l); lo.rotation_euler=(.6,.5,0); sc.collection.objects.link(lo)
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=size; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; co.location=Vector((0,0,.55))+D.normalized()*9; co.rotation_euler=(-D).to_track_quat('-Z','Y').to_euler(); sc.render.resolution_x=560; sc.render.resolution_y=400
fn=CLIPS.get(a[3],lambda r,p:r.trunk())
for i in range(n_):
    f=i/(n_-1 if a[3] in ONCE else n_) if n_>1 else 0; r.reset(); r.worst=-9; fn(r,f); r.apply(); sc.render.filepath=f'{a[2]}/{a[3]}_{i:02d}.png'; bpy.ops.render.render(write_still=True); print('OUT',a[3],i,'short by',round(r.worst,3))
