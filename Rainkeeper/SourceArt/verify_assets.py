"""Read-only FBX round-trip verification. Writes an evidence JSON beside source art."""
from pathlib import Path
from runpy import run_path
import bpy
import json
import math
from mathutils import Vector

SOURCE = Path(__file__).resolve().parent
paths = run_path(str(SOURCE / 'project_paths.py'))
ROOT = paths['PROJECT']
models = paths['MODEL_ASSETS']
manifest=json.loads((SOURCE/'asset_manifest.json').read_text(encoding='utf-8'))
checks=[]
for asset in manifest['assets']:
    bpy.ops.object.select_all(action='SELECT')
    bpy.ops.object.delete(use_global=False)
    for material in list(bpy.data.materials):
        bpy.data.materials.remove(material)
    fbx=models/(asset['name']+'.fbx')
    bpy.ops.import_scene.fbx(filepath=str(fbx))
    meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
    corners=[o.matrix_world @ Vector(v) for o in meshes for v in o.bound_box]
    actual=[max(v[k] for v in corners)-min(v[k] for v in corners) for k in range(3)]
    expected=asset['blender_dimensions_xyz_m']
    dimensions_ok=all(abs(a-b)<0.0002 for a,b in zip(actual,expected))
    expected_names={m['name'] for m in asset['meshes']}
    names_ok=expected_names=={o.name for o in meshes}
    materials_ok=all([m.name for m in o.data.materials]==next(m['materials'] for m in asset['meshes'] if m['name']==o.name) for o in meshes)
    finite=all(math.isfinite(v) for o in meshes for vertex in o.data.vertices for v in vertex.co)
    check={'asset':asset['name'],'fbx_bytes':fbx.stat().st_size,'dimensions_match':dimensions_ok,
           'mesh_names_match':names_ok,'material_slots_match':materials_ok,'finite_geometry':finite,
           'roundtrip_dimensions_blender_xyz_m':actual,'expected_dimensions_blender_xyz_m':expected}
    checks.append(check)
    assert dimensions_ok and names_ok and materials_ok and finite,check
report={'project':ROOT.name,'blender_version':bpy.app.version_string,'status':'Passed','checks':checks,
        'scope':'Blender FBX reimport verified geometry, dimensions, names and material slots; Unity scene imports require separate validation.'}
(SOURCE/'validation.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
print('CLOUDREACH_FBX_ROUNDTRIP_PASSED')
