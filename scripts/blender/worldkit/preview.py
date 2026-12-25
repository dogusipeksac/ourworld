# headless contact sheet of kit models: render.py -- outprefix [elev] names...
import sys,os,math
W=os.path.expanduser("~/Desktop/Dogus Store Apps/Yayınlanacak/GRIDROAM/scripts/blender/worldkit"); sys.path.insert(0,W)
import bpy,glob,importlib
from mathutils import Vector
import wk
for f in sorted(glob.glob(W+'/*.py')):
    n=os.path.basename(f)[:-3]
    if n not in('wk','build','export','preview','world_docs','colliders','mesh_boxes','sea_wrecks'): importlib.import_module(n)
a=sys.argv[sys.argv.index('--')+1:]; out=a[0]; az=float(a[1]); pre=a[2:]
for o in list(bpy.data.objects): bpy.data.objects.remove(o)
s=bpy.context.scene; s.render.engine='BLENDER_EEVEE'
l=bpy.data.lights.new('sun','SUN'); l.energy=3.0; o=bpy.data.objects.new('Sun',l); o.rotation_euler=(math.radians(48),0,math.radians(az+35)); s.collection.objects.link(o)
s.world=bpy.data.worlds.new('W'); s.world.use_nodes=True; bg=next(n for n in s.world.node_tree.nodes if n.type=='BACKGROUND'); bg.inputs[0].default_value=(.55,.66,.8,1); bg.inputs[1].default_value=.7
s.view_settings.view_transform='Standard'; s.render.resolution_x=520; s.render.resolution_y=420; s.render.image_settings.file_format='PNG'
c=bpy.data.objects.new('Cam',bpy.data.cameras.new('Cam')); s.collection.objects.link(c); s.camera=c; c.data.lens=50; c.data.clip_end=3000
i=0
for n in wk.MODELS:
    if not any(n.startswith(p) for p in pre): continue
    try: r=wk.make(n,only=0)
    except Exception as e:
        import traceback; traceback.print_exc(); print('FAIL',n,e); continue
    o,t=r[0]; wk.preview_material().use_backface_culling=True
    bb=[Vector(v) for v in o.bound_box]; lo=Vector([min(v[q] for v in bb) for q in range(3)]); hi=Vector([max(v[q] for v in bb) for q in range(3)]); ce=(lo+hi)/2; R=(hi-lo).length/2
    d=Vector((math.sin(math.radians(az)),-math.cos(math.radians(az)),.38)).normalized(); c.location=ce+d*R*3.0; c.rotation_euler=(-d).to_track_quat('-Z','Y').to_euler()
    s.render.filepath=f'{out}{i:03d}_{n}_{t}.png'; bpy.ops.render.render(write_still=True); i+=1; bpy.data.objects.remove(o); print('R',n,t)
