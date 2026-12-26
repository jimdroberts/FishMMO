# Rest pose from four sides: blender -b -P pic.py -- <blend> <tex> <out.png folder> [weights bone]
import bpy,sys,math
from mathutils import Vector
a=sys.argv[sys.argv.index('--')+1:]; bpy.ops.wm.open_mainfile(filepath=a[0]); sc=bpy.context.scene
p=bpy.context.preferences.addons['cycles'].preferences; p.compute_device_type='OPTIX'; p.get_devices()
for d in p.devices: d.use=d.type=='OPTIX'
sc.render.engine='CYCLES'; sc.cycles.device='GPU'; sc.cycles.samples=24; sc.cycles.use_denoising=False; sc.view_settings.view_transform='Standard'
m=bpy.data.materials.new('t'); m.use_nodes=True; n=m.node_tree; b=[x for x in n.nodes if x.type=='BSDF_PRINCIPLED'][0]; b.inputs['Roughness'].default_value=.8; t=n.nodes.new('ShaderNodeTexImage'); t.image=bpy.data.images.load(a[1]); n.links.new(t.outputs[0],b.inputs['Base Color'])
tk=bpy.data.materials.new('k'); tk.use_nodes=True; tk.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value=(.12,.05,.02,1)
for o in bpy.data.objects:
    if o.type=='MESH': o.data.materials.clear(); o.data.materials.append(tk if o.name=='Tack' else m)
W=bpy.data.worlds.new('w'); sc.world=W; W.use_nodes=True; W.node_tree.nodes['Background'].inputs[0].default_value=(.8,.8,.85,1)
l=bpy.data.lights.new('s','SUN'); l.energy=2; lo=bpy.data.objects.new('s',l); lo.rotation_euler=(.8,.2,-.6); sc.collection.objects.link(lo)
cam=bpy.data.cameras.new('c'); cam.type='ORTHO'; H=float(a[3]) if len(a)>3 else 2.6; cam.ortho_scale=H; co=bpy.data.objects.new('c',cam); sc.collection.objects.link(co); sc.camera=co; sc.render.resolution_x=sc.render.resolution_y=700
for k,d in dict(x=(1,0,0),ny=(0,-1,0),py=(-.5,1,.2),z=(0,-.001,1)).items():
    d=Vector(d).normalized(); co.location=Vector((0,0,H*.36))+d*8; co.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler(); sc.render.filepath=f'{a[2]}/r_{k}.png'; bpy.ops.render.render(write_still=True)
