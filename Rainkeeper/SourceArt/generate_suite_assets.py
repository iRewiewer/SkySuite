"""Original editable art for Cloudreach, Rainkeeper, and Skyward.

Run: G:/Blender/blender.exe --background --python SourceArt/generate_suite_assets.py
Uses the established primitive/export helpers in generate_assets.py. Exports remain
at the origin, with Blender Z-up converted to FBX Y-up; preserve Unity's imported
root rotation rather than resetting it. No texture downloads or generated images.
"""
from pathlib import Path
import json

SOURCE = Path(__file__).resolve().parent
legacy = (SOURCE / 'generate_assets.py').read_text(encoding='utf-8')
exec(legacy.split('# 0.60 m-wide warm cloud.')[0])

# Keep the original island, chair, and target so existing scenes still import.
exec(legacy[legacy.index('# 0.60 m-wide warm cloud.'):legacy.index('# Soft ivory bed')])
exec(legacy[legacy.index('# Seat faces local -Y'):legacy.index('# Place source collections')])

M.update({
    'cloudwarm': mat('CR_CloudWarmCream', (0.97, 0.94, 0.85)),
    'cloudpink': mat('CR_CloudBlanketRose', (0.85, 0.68, 0.69)),
    'cloudlavender': mat('CR_CloudPillowLavender', (0.72, 0.75, 0.87)),
    'cloudbase': mat('CR_CloudBedPearl', (0.79, 0.87, 0.90)),
    'birch': mat('CR_BirchBark', (0.87, 0.85, 0.73)),
    'birchmark': mat('CR_BirchMarks', (0.31, 0.36, 0.34)),
    'leafgold': mat('CR_LeafLightGolden', (0.69, 0.72, 0.37)),
    'pine': mat('CR_ConiferDeepTeal', (0.17, 0.40, 0.35)),
    'pineedge': mat('CR_ConiferMint', (0.32, 0.54, 0.42)),
    'willow': mat('CR_WillowSoftOlive', (0.54, 0.65, 0.36)),
    'blossom': mat('CR_BlossomWarmPink', (0.91, 0.64, 0.68)),
    'blossomlight': mat('CR_BlossomCream', (0.98, 0.81, 0.77)),
    'bird': mat('CR_BirdSunnyGold', (0.99, 0.70, 0.19)),
    'birdwing': mat('CR_BirdWarmCoral', (0.85, 0.35, 0.24)),
    'eye': mat('CR_EyeDeepInk', (0.06, 0.16, 0.19)),
    'beak': mat('CR_BirdBeakHoney', (0.78, 0.41, 0.12)),
    'petal': mat('CR_PlantFlowerLilac', (0.74, 0.59, 0.86)),
})


def ico(name, loc, scale, material, subdivisions=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=subdivisions, radius=1, location=loc)
    obj = bpy.context.object
    obj.name = name
    obj.scale = scale
    apply(obj)
    set_material(obj, material)
    for polygon in obj.data.polygons:
        polygon.use_smooth = True
    return obj


def cone(name, loc, radius, depth, material, radius_top=0.0, vertices=14):
    bpy.ops.mesh.primitive_cone_add(vertices=vertices, radius1=radius, radius2=radius_top,
                                  depth=depth, location=loc)
    obj = bpy.context.object
    obj.name = name
    set_material(obj, material)
    return obj


# Five genuinely different outlines: classic, long bank, low rounded bank, wisps,
# and a double puff. The largest dimension is deliberately close to one metre.
cloud_shapes = [
    [((-0.31, 0, 0.01), (.22,.19,.18)), ((0.29,0,.02),(.24,.18,.20)),
     ((0,0,-.02),(.41,.20,.15)), ((-.13,.01,.18),(.22,.21,.25)), ((.15,0,.14),(.24,.19,.23))],
    [((-.39,0,-.02),(.22,.14,.12)), ((-.17,.01,.03),(.27,.17,.18)),
     ((.12,0,.03),(.30,.16,.17)), ((.39,0,-.01),(.22,.15,.13)), ((.01,.02,.14),(.18,.15,.16))],
    [((0,0,-.04),(.46,.22,.13)), ((-.34,0,-.015),(.25,.20,.155)),
     ((.34,0,-.005),(.25,.21,.155)), ((-.17,.005,.10),(.25,.215,.20)), ((.18,.012,.115),(.235,.205,.18))],
    [((-.40,0,-.06),(.22,.11,.10)), ((-.18,0,0),(.24,.15,.15)),
     ((.08,0,.07),(.25,.17,.19)), ((.31,.01,.02),(.23,.13,.12)), ((.47,0,-.02),(.16,.10,.08))],
    [((-.25,0,.01),(.28,.23,.26)), ((.23,0,.03),(.31,.22,.28)),
     ((-.02,0,-.09),(.35,.19,.12)), ((-.24,0,.17),(.21,.19,.23)), ((.24,0,.19),(.23,.20,.24))],
]
for i, shape in enumerate(cloud_shapes, 1):
    parts = [sphere('Cloud%02d_Puff%02d' % (i,k), loc, size, M['cloudwarm'], 16, 10)
             for k,(loc,size) in enumerate(shape, 1)]
    cloud = join(parts, 'Cloud%02d_Surface' % i)
    asset('Cloud%02d' % i, [cloud])

# A bed formed entirely by billowing cloud forms. Head is +Y; the raft is
# deliberately generous around a reclining person, with a visible pearl rim.
bed = []
bed.append(sphere('CloudBed_Heart', (0,0,.36), (.98,1.30,.34), M['cloudbase'], 24, 14))
for i in range(14):
    a = math.tau * i / 14
    bed.append(sphere('CloudBed_RaftBillow%02d' % i,
        (.86*math.cos(a),1.11*math.sin(a),.34+.035*math.sin(a*3)),
        (.34,.37,.27+.025*math.cos(a*2)), M['cloudbase'], 16, 10))
bed.append(sphere('CloudBed_SoftTop', (0,-.02,.57), (.90,1.18,.20), M['cloudwarm'], 24, 12))
for x in [-.43,.0,.43]:
    for y in [-.84,-.4,.04,.48]:
        bed.append(sphere('CloudBed_TopTuft',(x,y,.65),(.30,.34,.16),M['cloudwarm'],12,8))
# The blanket itself is a draped group of soft clouds, not a rectangular mattress.
for x in [-.55,-.20,.20,.55]:
    for y in [-.88,-.49,-.10]:
        bed.append(sphere('CloudBed_RoseBlanket',(x,y,.78+.03*math.cos(x*5)),
                          (.30,.32,.13),M['cloudpink'],14,9))
for x in [-.43,.43]:
    bed.append(sphere('CloudBed_Pillow', (x,.76,.78), (.37,.31,.20), M['cloudlavender'],20,12))
    bed.append(sphere('CloudBed_PillowPuff',(x-.10,.77,.88),(.23,.25,.12),M['cloudwarm'],16,10))
asset('CloudBed', [join(bed,'CloudBed_CloudRaftAndBedding')])

# Broad round canopy tree.
parts = [cylinder_between('Tree01_Trunk',(0,0,0),(0,0,1.8),.16,M['trunk'])]
for i,(x,y,z,s) in enumerate([(-.50,0,2.2,.80),(.48,.05,2.25,.82),(0,.35,2.65,.78),(0,-.31,2.47,.86)]):
    parts.append(cylinder_between('Tree01_Branch',(0,0,1.25),(x,y,z-.25),.075,M['trunk'],8))
    parts.append(ico('Tree01_Canopy',(x,y,z),(s,s*.86,s*.85),M['tree'] if i%2 else M['treelight']))
asset('Tree01',[join(parts,'Tree01_Broadleaf')])

# Tall narrow birch, with visible ivory trunk and bark marks.
parts=[cylinder_between('Tree02_Trunk',(0,0,0),(.09,0,3.15),.09,M['birch'])]
for i in range(8):
    z=.35+i*.34
    parts.append(box('Tree02_BarkMark',(.025,-.085,z),(.105,.018,.035),M['birchmark'],.008))
for i in range(6):
    a=i*2.1
    end=(.30*math.cos(a),.24*math.sin(a),1.75+i*.27)
    parts.append(cylinder_between('Tree02_Branch',(0,0,end[2]-.4),end,.035,M['birch'],8))
    parts.append(ico('Tree02_LeafCluster',end,(.40,.32,.53),M['leafgold'] if i%3==0 else M['treelight']))
asset('Tree02',[join(parts,'Tree02_SlenderBirch')])

# Layered conifer with slightly rounded tapered tips.
parts=[cylinder_between('Tree03_Trunk',(0,0,0),(0,0,2.6),.13,M['trunk'])]
for i,(z,r,h) in enumerate([(1.05,.93,1.30),(1.72,.76,1.35),(2.35,.56,1.30),(2.86,.34,1.1)]):
    parts.append(cone('Tree03_EvergreenTier',(0,0,z),r,h,M['pine'] if i%2==0 else M['pineedge'],.035))
asset('Tree03',[join(parts,'Tree03_Conifer')])

# Willow: a broad crown, fine branches, and long hanging leaf tendrils.
parts=[cylinder_between('Tree04_Trunk',(0,0,0),(.10,0,1.85),.16,M['trunk'])]
parts.append(ico('Tree04_Crown',(0,0,2.28),(1.12,.92,.66),M['willow']))
for i in range(10):
    a=i*math.tau/10
    x,y=.90*math.cos(a),.75*math.sin(a)
    parts.append(cylinder_between('Tree04_ReachingBranch',(.05,0,1.6),(x,y,2.22),.045,M['trunk'],8))
    parts.append(ico('Tree04_DroopingLeaves',(x,y,1.69),(.25,.23,.80),M['willow'] if i%2 else M['treelight']))
asset('Tree04',[join(parts,'Tree04_Willow')])

# Flowering tree with open branches and airy blossom clusters.
parts=[cylinder_between('Tree05_Trunk',(0,0,0),(0,0,1.55),.14,M['trunk'])]
for i,(x,y,z) in enumerate([(-.65,0,1.94),(.62,.08,2.12),(0,.40,2.45),(.10,-.35,2.16),(-.38,-.30,2.42)]):
    parts.append(cylinder_between('Tree05_Branch',(0,0,1.05),(x,y,z),.065,M['trunk'],9))
    for j in range(3):
        a=j*math.tau/3+i
        parts.append(ico('Tree05_Blossom',(x+.22*math.cos(a),y+.20*math.sin(a),z+.10*j),
                         (.43,.36,.35),M['blossomlight'] if (i+j)%3==0 else M['blossom']))
asset('Tree05',[join(parts,'Tree05_Blossom')])

# Friendly bright bird. Wings are separate mesh objects for a simple code-driven
# acknowledgement/flap, and the body origin is at the perch/feet level.
body=[sphere('Bird_Body',(0,0,.20),(.13,.17,.16),M['bird'],16,10),
      sphere('Bird_Head',(0,-.105,.345),(.105,.105,.10),M['bird'],16,10),
      sphere('Bird_Breast',(0,-.115,.21),(.10,.07,.12),M['cloudwarm'],16,10)]
for x in [-.080,.080]:
    body.append(sphere('Bird_Eye',(x,-.178,.365),(.019,.012,.022),M['eye'],12,8))
    body.append(sphere('Bird_EyeGlint',(x*.97,-.188,.372),(.005,.004,.006),M['cloudwarm'],8,6))
    body.append(cylinder_between('Bird_Foot',(x*.60,-.055,.025),(x*.60,-.045,.10),.012,M['beak'],8))
    body.append(cylinder_between('Bird_Toe',(x*.60,-.055,.025),(x*.60,-.108,.020),.010,M['beak'],8))
beak=cone('Bird_Beak',(0,-.225,.329),.038,.085,M['beak'],0,10)
beak.rotation_euler[0]=math.pi/2;apply(beak);body.append(beak)
tail=sphere('Bird_Tail',(0,.177,.20),(.058,.115,.035),M['birdwing'],12,8)
tail.rotation_euler[0]=math.radians(20);apply(tail);body.append(tail)
body=join(body,'Bird_BodyAndFace')
wings=[]
for side in [-1,1]:
    wing=sphere('Bird_WingLeft' if side<0 else 'Bird_WingRight',(side*.12,.018,.22),(.032,.112,.09),M['birdwing'],14,9)
    scene.cursor.location=(side*.113,-.04,.29)
    bpy.context.view_layer.objects.active=wing
    bpy.ops.object.origin_set(type='ORIGIN_CURSOR')
    wings.append(wing)
asset('Bird',[body]+wings)

# One flower plant with separate stem/leaves/bloom to permit game growth stages.
stem=cylinder_between('Plant01_Stem',(0,0,0),(0,0,.47),.025,M['tree'],10)
leaves=[]
for i,(x,z,a) in enumerate([(-.10,.17,-32),(.10,.27,32)]):
    leaf=sphere('Plant01_Leaf',(x,0,z),(.15,.055,.055),M['treelight'],12,8)
    leaf.rotation_euler[1]=math.radians(a);apply(leaf);leaves.append(leaf)
bloom=[]
for i in range(7):
    a=i*math.tau/7
    bloom.append(sphere('Plant01_Petal',(.10*math.cos(a),.10*math.sin(a),.48),(.10,.085,.035),M['petal'],12,8))
bloom.append(sphere('Plant01_GoldenCentre',(0,0,.51),(.065,.065,.035),M['bird'],12,8))
asset('Plant01',[stem,join(leaves,'Plant01_Leaves'),join(bloom,'Plant01_Blossom')])

# Rainkeeper garden variant: flat grass cap and rocky underside only. The
# original FloatingIsland forest meshes are deliberately left unchanged.
# The grass plane is Blender Z=.10 / imported Unity Y=.10 before scene scaling.
garden_parts=[]
for source_name,new_name in [('FloatingIslandGrass','GardenIslandGrass'),('FloatingIslandRock','GardenIslandRock')]:
    source_obj=bpy.data.objects[source_name]
    duplicate=bpy.data.objects.new(new_name,source_obj.data.copy())
    scene.collection.objects.link(duplicate)
    duplicate.location=source_obj.location.copy()
    duplicate.rotation_euler=source_obj.rotation_euler.copy()
    duplicate.scale=source_obj.scale.copy()
    duplicate.data.name=new_name+'Mesh'
    if 'Grass' in new_name:
        for vertex in duplicate.data.vertices:vertex.co.z=.10
    else:
        for vertex in duplicate.data.vertices:
            if vertex.co.z>0:vertex.co.z=.10
    duplicate.data.update()
    garden_parts.append(duplicate)
asset('GardenIsland',garden_parts)

# Source collections are arranged as an editable catalogue. Exports already
# happened at origin, and manifest bounds below describe unplaced source meshes.
for i,(root,meshes,info) in enumerate(assets):
    root.location=((i%5)*4.1, (i//5)*4.7,0)
    for collection in root.users_collection:
        collection.hide_viewport=False

manifest={
    'generator':'generate_suite_assets.py', 'blender_version':bpy.app.version_string,
    'units':'meters','fbx_forward':'-Z','fbx_up':'Y',
    'source_note':'Source catalogue roots staged for editing; FBX exported at zero root position.',
    'unity_import_note':'Preserve FBX imported root rotation (typically 270 degrees X). Do not reset root rotation. Blender XYZ dimensions map to Unity XZY.',
    'assets':[a[2] for a in assets]
}
(SOURCE/'asset_manifest.json').write_text(json.dumps(manifest,indent=2),encoding='utf-8')

# Single inexpensive overview; no exhaustive visual testing. Source objects stay
# editable independently of the linked copies used for the preview.
showcase=bpy.data.collections.new('SuiteOverview')
scene.collection.children.link(showcase)
floor_mat=mat('Preview_WarmFog',(.73,.81,.80))
label_mat=mat('Preview_DeepTeal',(.05,.18,.19))
for root,meshes,info in assets:
    if root.name in ['CloudTarget','CloudChair','FloatingIsland','GardenIsland']:
        continue
    idx=['Cloud01','Cloud02','Cloud03','Cloud04','Cloud05','Tree01','Tree02','Tree03','Tree04','Tree05','CloudBed','Bird','Plant01'].index(root.name)
    row=0 if idx<5 else 1 if idx<10 else 2
    col=idx if idx<5 else idx-5 if idx<10 else idx-10
    pos=Vector(((col-2)*3.7,(1-row)*4.4,0))
    scale=1.9 if row==0 else .8 if row==1 else .82 if root.name=='CloudBed' else 3.0 if root.name=='Bird' else 2.5
    for obj in meshes:
        dup=bpy.data.objects.new('Overview_'+obj.name,obj.data)
        showcase.objects.link(dup)
        dup.location=pos+obj.location*scale
        dup.rotation_euler=obj.rotation_euler
        dup.scale=obj.scale*scale
    curve=bpy.data.curves.new('Label_'+root.name,'FONT');curve.body=root.name;curve.size=.23;curve.align_x='CENTER'
    label=bpy.data.objects.new('Label_'+root.name,curve);showcase.objects.link(label)
    label.location=pos+Vector((0,-1.55,.02));curve.materials.append(label_mat)

def overview_link(obj):
    for former in list(obj.users_collection): former.objects.unlink(obj)
    showcase.objects.link(obj)

floor=box('OverviewFloor',(0,0,-.18),(30,30,.25),floor_mat,.01);overview_link(floor)
world=bpy.data.worlds.new('SuitePreviewWorld');scene.world=world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.74,.83,.89,1)
world.node_tree.nodes['Background'].inputs[1].default_value=.7
for name,loc,energy,size in [('Key',(-4,-6,13),2300,10),('Fill',(7,4,9),1300,9)]:
    data=bpy.data.lights.new(name,'AREA');data.energy=energy;data.shape='DISK';data.size=size
    obj=bpy.data.objects.new(name,data);showcase.objects.link(obj);obj.location=loc
    obj.rotation_euler=(Vector((0,0,1))-obj.location).to_track_quat('-Z','Y').to_euler()
data=bpy.data.cameras.new('OverviewCamera');camera=bpy.data.objects.new('OverviewCamera',data);showcase.objects.link(camera)
camera.location=(2,-17,22);camera.rotation_euler=(Vector((0,.4,1))-camera.location).to_track_quat('-Z','Y').to_euler()
data.type='ORTHO';data.ortho_scale=21.5;scene.camera=camera
scene.render.engine='CYCLES';scene.cycles.samples=20;scene.cycles.use_denoising=True
scene.render.resolution_x=1800;scene.render.resolution_y=1350;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.filepath=str(SOURCE/'Cloudreach-suite-preview.png')
scene.view_settings.view_transform='AgX'
showcase.hide_viewport=True
bpy.ops.wm.save_as_mainfile(filepath=str(SOURCE/'Cloudreach-assets.blend'))
bpy.ops.render.render(write_still=True)
print('CLOUDREACH_SUITE_ART_COMPLETE: '+str(OUTPUT))
