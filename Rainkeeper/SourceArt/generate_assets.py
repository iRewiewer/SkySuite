"""Deterministic Cloudreach source art, FBX exports, and Blender-rendered preview.

Run with Blender 4.4.3:
  blender --background --python SourceArt/generate_assets.py
"""
from pathlib import Path
from runpy import run_path
import bpy
import math
import random
from mathutils import Vector

SOURCE = Path(__file__).resolve().parent
ROOT = run_path(str(SOURCE / 'project_paths.py'))['PROJECT']
OUTPUT = ROOT / 'Assets' / 'Cloudreach' / 'Art' / 'Models'
SOURCE.mkdir(parents=True, exist_ok=True)
OUTPUT.mkdir(parents=True, exist_ok=True)
random.seed(503)
bpy.ops.object.select_all(action='SELECT')
bpy.ops.object.delete(use_global=False)
for block in bpy.data.materials:
    bpy.data.materials.remove(block)
scene = bpy.context.scene
scene.unit_settings.system = 'METRIC'
scene.unit_settings.scale_length = 1.0


def mat(name, color, roughness=0.7):
    value = bpy.data.materials.new(name)
    value.diffuse_color = (*color, 1)
    value.use_nodes = True
    bsdf = value.node_tree.nodes.get('Principled BSDF')
    bsdf.inputs['Base Color'].default_value = (*color, 1)
    bsdf.inputs['Roughness'].default_value = roughness
    return value


M = {
    'cloud': mat('CR_CloudWarmIvory', (0.95, 0.92, 0.84)),
    'cloudshadow': mat('CR_CloudPaleBlue', (0.65, 0.82, 0.85)),
    'bed': mat('CR_BedIvory', (0.88, 0.85, 0.73)),
    'linen': mat('CR_LinenMistBlue', (0.57, 0.76, 0.79)),
    'teal': mat('CR_ChairSoftTeal', (0.12, 0.42, 0.42)),
    'wood': mat('CR_PaleWood', (0.69, 0.50, 0.31)),
    'grass': mat('CR_GrassSage', (0.40, 0.57, 0.36)),
    'grasslight': mat('CR_GrassLight', (0.54, 0.67, 0.43)),
    'rock': mat('CR_RockWarmSlate', (0.35, 0.42, 0.43)),
    'rocklight': mat('CR_RockLight', (0.47, 0.51, 0.48)),
    'rockdark': mat('CR_RockShade', (0.26, 0.32, 0.34)),
    'tree': mat('CR_TreeSage', (0.22, 0.43, 0.32)),
    'treelight': mat('CR_TreeMint', (0.40, 0.60, 0.41)),
    'trunk': mat('CR_TreeTrunk', (0.39, 0.29, 0.20)),
}


def set_material(obj, material):
    obj.data.materials.clear()
    obj.data.materials.append(material)


def apply(obj):
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)
    obj.select_set(False)


def sphere(name, loc, scale, material, segments=20, rings=12):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segments, ring_count=rings, radius=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    apply(obj)
    set_material(obj, material)
    for face in obj.data.polygons:
        face.use_smooth = True
    return obj


def box(name, loc, size, material, radius=0.04):
    bpy.ops.mesh.primitive_cube_add(size=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = size
    apply(obj)
    bevel = obj.modifiers.new('Soft rounded edges', 'BEVEL')
    bevel.width = radius
    bevel.segments = 3
    bevel.affect = 'EDGES'
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=bevel.name)
    for face in obj.data.polygons:
        face.use_smooth = True
    normal = obj.modifiers.new('Weighted corner normals', 'WEIGHTED_NORMAL')
    bpy.ops.object.modifier_apply(modifier=normal.name)
    set_material(obj, material)
    return obj


def cylinder_between(name, a, b, radius, material, vertices=12):
    a, b = Vector(a), Vector(b)
    delta = b - a
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=radius, depth=delta.length, location=(a+b)*0.5)
    obj = bpy.context.object
    obj.name = name
    obj.rotation_euler = delta.to_track_quat('Z', 'Y').to_euler()
    apply(obj)
    set_material(obj, material)
    return obj


def join(parts, name):
    bpy.ops.object.select_all(action='DESELECT')
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    obj = bpy.context.object
    obj.name = name
    obj.data.name = name + 'Mesh'
    scene.cursor.location = (0,0,0)
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    return obj


assets = []


def asset(name, meshes):
    collection = bpy.data.collections.new(name)
    scene.collection.children.link(collection)
    root = bpy.data.objects.new(name, None)
    collection.objects.link(root)
    for obj in meshes:
        for former in list(obj.users_collection):
            former.objects.unlink(obj)
        collection.objects.link(obj)
        obj.parent = root
    bpy.ops.object.select_all(action='DESELECT')
    root.select_set(True)
    for obj in meshes:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=str(OUTPUT / (name + '.fbx')),
        use_selection=True, object_types={'EMPTY', 'MESH'},
        axis_forward='-Z', axis_up='Y', global_scale=1.0,
        apply_unit_scale=True, apply_scale_options='FBX_SCALE_UNITS',
        use_space_transform=True, bake_space_transform=False,
        use_mesh_modifiers=True, mesh_smooth_type='FACE',
        add_leaf_bones=False, bake_anim=False, path_mode='AUTO',
    )
    corners = [obj.matrix_world @ Vector(v) for obj in meshes for v in obj.bound_box]
    low = [min(v[k] for v in corners) for k in range(3)]
    high = [max(v[k] for v in corners) for k in range(3)]
    dimensions = [high[k] - low[k] for k in range(3)]
    info = {
        'name': name,
        'meshes': [{'name': o.name, 'materials': [m.name for m in o.data.materials],
                    'vertices':len(o.data.vertices),
                    'triangles':sum(len(p.vertices)-2 for p in o.data.polygons)} for o in meshes],
        'blender_dimensions_xyz_m': dimensions,
        'unity_dimensions_xyz_m': [dimensions[0], dimensions[2], dimensions[1]],
        'blender_bounds_min':low, 'blender_bounds_max':high,
    }
    assets.append((root, meshes, info))
    collection.hide_render = True
    collection.hide_viewport = True
    return root


# 0.60 m-wide warm cloud. Base is deliberately rounded and lobes have asymmetry.
cloud_specs = [
    ((0,0,0), (0.245,0.123,0.089)),
    ((-0.18,0,0.018), (0.12,0.114,0.096)),
    ((0.178,0.005,0.028), (0.122,0.118,0.108)),
    ((-0.075,0.002,0.088), (0.129,0.116,0.127)),
    ((0.075,0.014,0.095), (0.111,0.102,0.112)),
    ((0.006,-0.026,0.154), (0.104,0.095,0.101)),
]
cloud = join([sphere('CloudLobe',loc,scale,M['cloud']) for loc,scale in cloud_specs], 'CloudTargetSurface')
for vertex in cloud.data.vertices:
    vertex.co.z -= 0.083
asset('CloudTarget', [cloud])

# Soft ivory bed with cloud feet and mist-blue mattress; head is local +Y.
bed_base = box('CloudBedBase', (0,0,0.30), (1.00,2.10,0.31), M['bed'],0.11)
mattress = box('CloudBedMattress',(0,0,0.53),(0.92,1.98,0.24),M['linen'],0.11)
pillow = box('CloudBedPillow',(0,0.67,0.69),(0.64,0.36,0.13),M['cloud'],0.06)
pillow.rotation_euler[0] = math.radians(4)
apply(pillow)
feet=[]
for x in [-0.34,0.34]:
    for y in [-0.73,0.73]:
        feet.append(sphere('CloudBedFoot',(x,y,0.145),(0.16,0.18,0.145),M['cloud'],16,10))
foot_mesh = join(feet,'CloudBedFeet')
headboard = box('CloudBedHeadboard',(0,0.968,0.62),(1.00,0.15,0.62),M['bed'],0.07)
asset('CloudBed',[bed_base,mattress,pillow,foot_mesh,headboard])

# Seat faces local -Y, with muted teal cushions and pale wood structure.
seat = box('ChairSeatCushion',(0,-0.005,0.485),(0.54,0.51,0.115),M['teal'],0.055)
back = box('ChairBackCushion',(0,0.222,0.79),(0.54,0.105,0.42),M['teal'],0.05)
back.rotation_euler[0] = math.radians(-7)
apply(back)
frame = [box('SeatSupport',(0,0,0.416),(0.49,0.46,0.06),M['wood'],0.02)]
for x in [-0.215,0.215]:
    frame.append(cylinder_between('ChairFrontLeg',(x*1.14,-0.23,0.021),(x,-0.17,0.45),0.026,M['wood']))
    frame.append(cylinder_between('ChairBackLeg',(x*1.14,0.25,0.021),(x,0.18,0.72),0.026,M['wood']))
    frame.append(box('ChairArmrest',(x*1.34,0.005,0.665),(0.065,0.50,0.055),M['wood'],0.027))
    frame.append(cylinder_between('ChairArmPost',(x*1.25,-0.165,0.44),(x*1.25,-0.165,0.65),0.017,M['wood']))
frame_mesh=join(frame,'ChairWoodFrame')
chair_parts=[seat,back,frame_mesh]
floor_height=min((o.matrix_world @ Vector(v)).z for o in chair_parts for v in o.bound_box)
for part in chair_parts:
    part.location.z -= floor_height
asset('CloudChair',[seat,back,frame_mesh])

# Eight-meter stylized floating island: layered rocky underside and grassy cap.
N=15
ring=[]
for i in range(N):
    angle=math.tau*i/N
    radius=4.0*(0.91+0.09*random.random())
    ring.append((radius*math.cos(angle),radius*0.77*math.sin(angle),0.03+0.10*random.random()))
vertices=[(0,0,0.19)]+ring
faces=[(0,1+i,1+(i+1)%N) for i in range(N)]
mesh=bpy.data.meshes.new('FloatingIslandGrassMesh')
mesh.from_pydata(vertices,[],faces); mesh.update()
grass=bpy.data.objects.new('FloatingIslandGrass',mesh); scene.collection.objects.link(grass)
grass.data.materials.append(M['grass']); grass.data.materials.append(M['grasslight'])
for i,p in enumerate(grass.data.polygons): p.material_index=1 if i in [1,6,9,10] else 0
rock_vertices=ring+[(x*0.89,y*0.89,-0.50-0.32*random.random()) for x,y,z in ring]+[(x*0.46+0.2,y*0.46,-1.6-0.35*random.random()) for x,y,z in ring]+[(0.5,0,-2.35)]
rock_faces=[]
for layer in range(2):
    for i in range(N):
        a=layer*N+i;b=layer*N+(i+1)%N;c=(layer+1)*N+(i+1)%N;d=(layer+1)*N+i
        rock_faces.extend([(a,d,c),(a,c,b)])
for i in range(N): rock_faces.append((2*N+i,3*N,2*N+(i+1)%N))
mesh=bpy.data.meshes.new('FloatingIslandRockMesh');mesh.from_pydata(rock_vertices,[],rock_faces);mesh.update()
rock=bpy.data.objects.new('FloatingIslandRock',mesh);scene.collection.objects.link(rock)
for key in ['rock','rocklight','rockdark']: rock.data.materials.append(M[key])
for i,p in enumerate(rock.data.polygons): p.material_index=[0,0,1,0,2][i%5]
tree_parts=[]
for index,(x,y,height) in enumerate([(-1.7,0.75,1.4),(-0.7,1.45,1.75),(1.4,0.78,1.2)]):
    tree_parts.append(cylinder_between('TreeTrunk',(x,y,0.12),(x,y,height*0.75),0.09,M['trunk'],8))
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2,radius=1,location=(x,y,height*0.81))
    canopy=bpy.context.object;canopy.name='TreeCanopy';canopy.scale=(height*0.36,height*0.36,height*0.59);apply(canopy)
    set_material(canopy,M['tree'] if index%2 else M['treelight']);tree_parts.append(canopy)
trees=join(tree_parts,'FloatingIslandTrees')
stone_parts=[]
for i,(x,y) in enumerate([(-2,-0.4),(1.65,-0.8),(2,-0.66)]):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1,radius=1,location=(x,y,0.12))
    stone=bpy.context.object;stone.name='IslandStone';stone.scale=(0.25,0.2,0.17);apply(stone);set_material(stone,M['rocklight']);stone_parts.append(stone)
stones=join(stone_parts,'FloatingIslandStones')
asset('FloatingIsland',[grass,rock,trees,stones])

# Place source collections for convenient editing. Exports above are all at origin.
source_positions=[(-4,-3,0),(1,-3,0),(-3,2,0),(6,5,0)]
for (root,meshes,info),position in zip(assets,source_positions):
    root.location=position
    for collection in root.users_collection:
        collection.hide_viewport=False

# The preview uses linked copies; editing source mesh data updates the showcase.
showcase=bpy.data.collections.new('PreviewShowcase')
scene.collection.children.link(showcase)
def move_to_showcase(obj):
    for former in list(obj.users_collection): former.objects.unlink(obj)
    showcase.objects.link(obj)

preview_positions=[(-2.85,2.5,1.14),(2.4,2.5,0.29),(-2.85,-2.5,0.29),(2.4,-2.5,1.55)]
preview_scales=[5.1,1.38,2.6,0.38]
preview_rotations=[(0,0,0),(0,0,math.radians(7)),(0,0,math.radians(-14)),(0,0,math.radians(-8))]
for (root,meshes,info),position,scale,rotation in zip(assets,preview_positions,preview_scales,preview_rotations):
    preview_root=bpy.data.objects.new('Preview_'+root.name,None);showcase.objects.link(preview_root)
    preview_root.location=position;preview_root.scale=(scale,scale,scale);preview_root.rotation_euler=rotation
    for obj in meshes:
        duplicate=bpy.data.objects.new('Preview_'+obj.name,obj.data);showcase.objects.link(duplicate)
        duplicate.location=obj.location;duplicate.rotation_euler=obj.rotation_euler;duplicate.scale=obj.scale;duplicate.parent=preview_root

floor_mat=mat('Preview_Background',(0.76,0.82,0.81))
plinth_mat=mat('Preview_Plinth',(0.88,0.91,0.86))
label_mat=mat('Preview_Ink',(0.065,0.19,0.21))
floor=box('PreviewFloor',(0,0,-0.15),(200,200,0.2),floor_mat,0.01);move_to_showcase(floor)
for x,y,z in preview_positions:
    plinth=box('PreviewPlinth',(x,y,0.06),(4.75,3.23,0.24),plinth_mat,0.17);move_to_showcase(plinth)

def text_obj(name,body,loc,size):
    curve=bpy.data.curves.new(name,'FONT');curve.body=body;curve.size=size;curve.extrude=0
    curve.align_x='LEFT';obj=bpy.data.objects.new(name,curve);showcase.objects.link(obj);obj.location=loc
    curve.materials.append(label_mat)
    return obj

# Text lies on the floor-facing boards and remains legible in the orthographic view.
labels=[('01  CLOUD TARGET','0.60 m / rounded warm ivory'),('02  CLOUD BED','2.10 m / mist-blue linen'),('03  CLOUD CHAIR','0.98 m / teal & pale wood'),('04  FLOATING ISLAND','7.56 m / sage & warm slate')]
for (x,y,z),(title,subtitle) in zip(preview_positions,labels):
    text_obj('PreviewLabel',title,(x-2.18,y-1.34,0.188),0.18)
    text_obj('PreviewSubtitle',subtitle,(x-2.18,y-1.57,0.188),0.105)
text_obj('PreviewTitle','C L O U D R E A C H',(-5.12,5.55,0.002),0.39)
text_obj('PreviewTagline','SOURCE ART  /  SOFT FORMS. CALM COLOURS.',(-5.12,5.08,0.003),0.13)

world=bpy.data.worlds.new('CloudreachPreviewWorld') if not bpy.data.worlds else bpy.data.worlds[0]
scene.world=world;world.use_nodes=True;world.node_tree.nodes['Background'].inputs[0].default_value=(0.76,0.83,0.88,1);world.node_tree.nodes['Background'].inputs[1].default_value=0.7

def area(name,loc,energy,size):
    data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.shape='DISK';data.size=size
    obj=bpy.data.objects.new(name,data);showcase.objects.link(obj);obj.location=loc;obj.rotation_euler=(Vector((0,0,0))-obj.location).to_track_quat('-Z','Y').to_euler()

area('PreviewKey',(-4,-5,10),1800,8)
area('PreviewFill',(6,1,8),1000,7)
camera_data=bpy.data.cameras.new('PreviewCamera');camera=bpy.data.objects.new('PreviewCamera',camera_data);showcase.objects.link(camera)
camera.location=(3.5,-13.5,18.3);look_at=Vector((0,0.65,0.55));camera.rotation_euler=(look_at-camera.location).to_track_quat('-Z','Y').to_euler()
camera_data.type='ORTHO';camera_data.ortho_scale=14.5;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=48;scene.cycles.use_denoising=True
scene.render.resolution_x=1800;scene.render.resolution_y=1450;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(SOURCE/'Cloudreach-asset-preview.png')
scene.view_settings.view_transform='AgX'

import json
(SOURCE/'asset_manifest.json').write_text(json.dumps({
    'generator':'generate_assets.py', 'blender_version':bpy.app.version_string,
    'units':'meters', 'fbx_forward':'-Z','fbx_up':'Y',
    'source_note':'Source collection roots are staged for editing. FBX exports were made at zero root position.',
    'assets':[a[2] for a in assets]},indent=2),encoding='utf-8')
showcase.hide_viewport=True
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Cloudreach-assets.blend'))
bpy.ops.render.render(write_still=True)
print('CLOUDREACH_ART_COMPLETE: ' + str(OUTPUT))
