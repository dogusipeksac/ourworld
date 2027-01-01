"""Blender background FBX round trip, with optional -- Wheel / Coach / Bike / Marine sheets."""
import sys
from pathlib import Path
import bpy
import numpy as np
from mathutils import Vector
sys.path.insert(0, str(Path(__file__).parent))
from build_fleet import OUT_DIR, verify_lod_summary
from fk import u2b
from cars import CHASSIS, CarArchitect
from interior import CabinMetrics
from twowheelers import CycleSpec

folder = Path(__file__).resolve().parents[3] / 'FleetReview'
folder.mkdir(exist_ok=True)
mode = sys.argv[-1]
palette = dict(Paint=(.035,.28,.45), Head=(1,1,.91), Tail=(.92,.015,.01),
               Reverse=(.9,.9,.9), Rim=(.52,.58,.65), Red=(1,0,0), Blue=(0,.1,1))
scene = bpy.context.scene
scene.render.engine='CYCLES'
scene.cycles.samples=12
scene.cycles.max_bounces=2
scene.cycles.use_denoising=False
scene.world.color=(.52,.56,.61)
scene.world.node_tree.nodes.get("Background").inputs[0].default_value=(.67,.72,.8,1)
scene.render.resolution_percentage=100
W,H=400,280
scene.render.resolution_x=W
scene.render.resolution_y=H
scene.view_settings.view_transform='Standard'
scene.render.filepath='/tmp/gridroam-review-'+mode+'.png'
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete()
bpy.ops.object.camera_add()
cam=scene.camera=bpy.context.object
cam.data.clip_start=.005
cam.data.clip_end=500
bpy.ops.object.light_add(type='SUN',rotation=(.55,-.6,-1))
bpy.context.object.data.energy=2.5

def read(filename):
    bpy.ops.import_scene.fbx(filepath=str(Path(OUT_DIR)/filename),colors_type='LINEAR',use_custom_normals=True)
    groups={}
    counts={}
    ymax=-float("inf")
    for obj in list(bpy.context.selected_objects):
        prefix,lod,finish=obj.name.split('_')
        obj.name=filename+"."+obj.name
        mesh=obj.data
        assert finish in (*palette,'Glass','Trim') and len(mesh.uv_layers)==2
        if filename.startswith("Marine_"):
            ymax=max(ymax,max((obj.matrix_world@Vector(p)).z for p in obj.bound_box))
        if mode=='audit':
            for layer in mesh.uv_layers:
                uv=np.empty(len(mesh.loops)*2,dtype='f')
                layer.data.foreach_get('uv',uv)
                assert np.isfinite(uv).all(),obj.name
            assert all(n.vector.length>.98 for n in mesh.corner_normals),obj.name
        col=mesh.color_attributes['Col']
        rgba=np.empty(len(col.data)*4,dtype='f')
        col.data.foreach_get('color',rgba)
        rgba=rgba.reshape(-1,4)
        assert np.isfinite(rgba).all() and rgba[:,3].min()>=.239 and rgba[:,3].max()<=1.001
        if finish!='Trim':
            assert np.allclose(rgba[:,:3],1)
        if finish in ('Glass','Head','Tail','Reverse','Red','Blue'):
            assert np.allclose(rgba[:,3],1)
        key=prefix+'_'+lod
        counts[key]=counts.get(key,0)+len(mesh.polygons)
        if lod!='L0' or mode=='audit':
            bpy.data.objects.remove(obj,do_unlink=True)
            continue
        mat=bpy.data.materials.new('preview')
        mat.use_nodes=True
        tree=mat.node_tree
        shader=tree.nodes.get('Principled BSDF')
        if finish=='Trim':
            attr=tree.nodes.new('ShaderNodeVertexColor')
            attr.layer_name='Col'
            tree.links.new(attr.outputs[0],shader.inputs[0])
            uv=tree.nodes.new('ShaderNodeUVMap')
            uv.uv_map='UV1'
            split=tree.nodes.new('ShaderNodeSeparateXYZ')
            tree.links.new(uv.outputs[0],split.inputs[0])
            tree.links.new(attr.outputs[0],shader.inputs['Emission Color'])
            tree.links.new(split.outputs[0],shader.inputs['Emission Strength'])
        else:
            if filename=='Marine_Ferry.fbx' and finish=='Paint':
                shader.inputs[0].default_value=(.014,.038,.091,1)
            else:
                shader.inputs[0].default_value=(*palette.get(finish,(.16,.34,.43)),1)
            if finish=='Glass':
                shader.inputs['Alpha'].default_value=.19
        mesh.materials.clear()
        mesh.materials.append(mat)
        groups.setdefault(prefix,[]).append(obj)
        obj.hide_render=True
    if filename.startswith("Marine_"):
        print("WATERLINE",filename,ymax,flush=True)
        assert ymax <= {"Marine_Trawler.fbx":7.45,"Marine_Ferry.fbx":7.52}.get(filename,100)
    verify_lod_summary(filename, counts)
    print('CHECK',filename, counts,flush=True)
    return groups

def sheet(name,objects,detail):
    for o in objects:
        o.hide_render=False
    bpy.context.view_layer.update()
    points=[o.matrix_world@Vector(p) for o in objects for p in o.bound_box]
    lo,hi=map(Vector,(np.min(points,axis=0),np.max(points,axis=0)))
    center=(lo+hi)*.5
    tiles=[]
    for angle in [(-.8,.37,1),(.8,.33,-1),(-1,.05,0),None]:
        if angle:
            cam.data.type='ORTHO'
            cam.location=center+u2b(angle).normalized()*(hi-lo).length*2
            target=center
        else:
            cam.data.type='PERSP'
            cam.data.lens=17
            cam.location,target=map(u2b,detail)
        cam.rotation_euler=(target-cam.location).to_track_quat('-Z','Y').to_euler()
        bpy.context.view_layer.update()
        if angle:
            local=[cam.matrix_world.inverted()@p for p in points]
            cam.data.ortho_scale=2.12*max(max(abs(p.x),abs(p.y)*W/H) for p in local)
        scene.cycles.samples=8 if angle else 32
        scene.view_settings.exposure=0 if angle else .65
        bpy.ops.render.render(write_still=True)
        im=bpy.data.images.load(scene.render.filepath,check_existing=False)
        tiles.append(np.array(im.pixels[:],dtype='f').reshape(H,W,4))
        bpy.data.images.remove(im)
    im=bpy.data.images.new(name,4*W,H)
    im.pixels.foreach_set(np.hstack(tiles).ravel())
    im.filepath_raw=str(folder/(name+'.png'))
    im.save()
    for o in objects:
        o.hide_render=True

if mode=='audit':
    files=sorted(Path(OUT_DIR).glob('*.fbx'))
    assert len(files)==31
    for path in files:
        read(path.name)
else:
    wheels=read('Wheels_Fleet.fbx')
    if mode=='Wheel':
        for key,group in wheels.items():
            if key.startswith('Wheel'):
                sheet(key,group,((-.34,.14,.08),(-.06,.09,0)))

def wheel(objects,key,p,r,w,ref=(.34,.22)):
    for src in wheels[key]:
        obj=src.copy()
        scene.collection.objects.link(obj)
        obj.location=u2b(p)
        obj.scale=(w/ref[1]*(-1 if p[0]>0 else 1),r/ref[0],r/ref[0])
        objects.append(obj)

if mode=='Coach':
    for style,c in CHASSIS.items():
        groups=read('Coach_'+style+'.fbx')
        objects=groups['Body']+groups.get('Steer',[])
        for side in (-1,1):
            for axle in ('axle','backAxle'):
                design=dict(Executive='Multi12',GT='Sport5',Coupe='Sport5',Utility='Offroad',Pickup='Offroad',Van='Heavy')
                wheel(objects,'Wheel'+design.get(style,'Stock8'),(side*c['track'],c['radius'],c[axle]),c['radius'],c['tyre'])
        m=CabinMetrics(CarArchitect(style,0))
        sheet('Coach_'+style,objects,((-.325,min(m.H-.14,m.dash_y+.34),m.seat_z+.085),(-.19,m.dash_y,m.dash_z)))
    for style in ['Tractor','Combine','Transit']:
        objects=read('Comm_'+style+'.fbx')['Body']
        if style=='Transit':
            for name,offset in [('Body',(0,0,0)),('Steer',(-.72,1.72,4.18)),('Door',(1.26,1.69,-.35)),('Door',(1.26,1.69,3.62))]:
                bpy.ops.import_scene.fbx(filepath=str(Path(OUT_DIR).parent/'WorldKit'/('Bus_'+name+'.fbx')))
                for obj in bpy.context.selected_objects:
                    if obj.type!='MESH':
                        continue
                    obj.hide_render=True
                    if '_LOD0' not in obj.name:
                        continue
                    mat=bpy.data.materials.new('WorldKit')
                    mat.use_nodes=True
                    tree=mat.node_tree
                    attr=tree.nodes.new('ShaderNodeVertexColor')
                    attr.layer_name='Col'
                    tree.links.new(attr.outputs[0],tree.nodes.get('Principled BSDF').inputs[0])
                    obj.data.materials.clear()
                    obj.data.materials.append(mat)
                    obj.rotation_euler.z+=np.pi
                    obj.location+=u2b(offset)
                    objects.append(obj)
            axles=[(1.24,.52,3.15,.31),(1.24,.52,-2.75,.31)]
            detail=((-0.68,2.04,3.69),(-.46,1.64,4.38))
        elif style=='Tractor':
            axles=[(.85,.498,1.177,.32),(.85,.724,-.85,.49)]
            detail=((0,2,-.6),(.12,1.55,-.06))
        else:
            axles=[(1.15,.8,1.2,.55),(1.035,.5,-1.7,.35)]
            detail=((0,2.71,1.72),(.16,2.23,2.4))
        for x,r,z,w in axles:
            for sign in (-1,1):
                wheel(objects,'WheelHeavy' if style=='Transit' else 'WheelTractor',(sign*x,r,z),r,w)
        sheet('Comm_'+style,objects,detail)

if mode=='Bike':
    from twowheelers import ALL_CYCLES
    for style in ALL_CYCLES:
        c=CycleSpec(style)
        name=('Moto_' if c.motor else 'Bike_')+style
        groups=read(name+'.fbx')
        objects=groups['Frame'][:]
        for key,pivot in [('Fork',c.front),('Crank',c.crank)]:
            for obj in groups.get(key,[]):
                obj.location=u2b(pivot)
                objects.append(obj)
        key=('MotoDirt' if c.dirt else 'MotoSpoke' if c.cruiser else 'MotoCast') if c.motor else ('BikeAero' if c.road else 'BikeMTB' if c.mountain else 'BikeSpoke')
        for p in (c.front,c.rear):
            wheel(objects,'Wheel'+key,p,c.radius,c.width,(.324,.147) if c.motor else (.344,.044))
        sheet(name,objects,((0,c.grip.y+.38,c.grip.z-.38),(0,c.grip.y-.06,c.grip.z+.02)))

if mode=='Marine':
    views={
        'Speedboat':((-.30,.94,-.12),(-.22,.56,.57)),
        'Skiff':((.12,1.45,1.18),(0,.28,-1.1)),
        'Sailboat':((.16,1.63,-3.62),(0,.9,-2.6)),
        'Trawler':((-.26,2.86,1.69),(.1,2.37,2.61)),
        'Ferry':((-.29,6.51,2.92),(0,6.03,3.74)),
        'Gulet':((-.15,2.81,-5.15),(0,2.26,-4.21)),
        'Yacht':((-.68,2.76,1.14),(-.37,2.18,2.13)),
        'Cargo':((-.32,10.41,-14.1),(.08,9.7,-12.65))}
    for style,detail in views.items():
        name='Marine_'+style
        body=read(name+'.fbx')['Body']
        sheet(name,body,detail)
        if style in ('Yacht','Gulet','Ferry'):
            sheet(name+'_Salon',body,{'Ferry':((0,2.81,-8.91),(0,2.09,-5)),
                 'Yacht':((.68,2.78,-3.89),(0,1.98,-1.77)),
                 'Gulet':((0,2.35,-3.25),(0,1.95,-.42))}[style])
