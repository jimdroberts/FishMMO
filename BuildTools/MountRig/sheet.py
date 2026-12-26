# Pictures of the clips: blender -b -P sheet.py -- <rigged.blend> <texture> <folder> <clip> [frames] [view x y z]
import bpy,sys,os,math; sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from clips import *
a=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); sc=bpy.context.scene; rig=bpy.data.objects[A.name]; r=Beast(rig); N=int(a[4]) if len(a)>4 else 8; D=Vector([float(q) for q in a[5:8]] or (1,0,.08))
p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.render.engine='CYCLES'; sc.cycles.device='GPU'; sc.cycles.samples=24; sc.cycles.use_denoising=False; sc.view_settings.view_transform='Standard'
m=bpy.data.materials.new('t'); m.use_nodes=True; n=m.node_tree; b=[x for x in n.nodes if x.type=='BSDF_PRINCIPLED'][0]; b.inputs['Roughness'].default_value=.8; t=n.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(a[1]); n.links.new(t.outputs[0],b.inputs['Base Color'])
tk=bpy.data.materials.new('k'); tk.use_nodes=True; tk.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.12,.05,.02,1)
for o in bpy.data.objects:
    if o.type=='MESH' and o.name!='Plane': o.data.materials.clear(); o.data.materials.append(m if 'Body' in o.name else tk)
bpy.ops.mesh.primitive_plane_add(size=30); g=bpy.data.materials.new('g'); g.use_nodes=True; g.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.35,.42,.3,1); bpy.context.object.data.materials.append(g)
W=bpy.data.worlds.new('w'); sc.world=W; W.use_nodes=True; W.node_tree.nodes['Background'].inputs[0].default_value=(.75,.8,.9,1)
l=bpy.data.lights.new('s','SUN'); l.energy=2.5; lo=bpy.data.objects.new('s',l); lo.rotation_euler=(.6,.5,0); sc.collection.objects.link(lo)
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; cam.ortho_scale=3.3; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; co.location=Vector((0,0,1.05))+D.normalized()*9; co.rotation_euler=(-D).to_track_quat('-Z','Y').to_euler(); sc.render.resolution_x=460; sc.render.resolution_y=360
fn=CLIPS[a[3]]
for i in range(N):
    r.reset(); r.worst=-9; fn(r,i/N); r.apply(); sc.render.filepath=f'{a[2]}/{a[3]}_{i:02d}.png'; bpy.ops.render.render(write_still=True); print('OUT',a[3],i,'short by',round(r.worst,3))
