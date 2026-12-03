"""Build the six Cloudreach islands that use FloatingIsland's faceted style.

Run with Blender in background mode:
    blender --background --factory-startup --python Cloudreach/SourceArt/generate_floating_island_variants.py
"""

from dataclasses import dataclass
from pathlib import Path
from random import Random

import bpy


OUTPUT = (
    Path(__file__).resolve().parents[1]
    / "Assets" / "Cloudreach" / "Art" / "Models" / "FloatingIslands"
)


@dataclass(frozen=True)
class Island:
    outline: tuple[tuple[float, float], ...]
    depth: float
    tip: tuple[float, float]
    trees: tuple[tuple[float, float, float], ...]
    stones: tuple[tuple[float, float, float], ...]


# Each outline goes counterclockwise around the grass cap's centre. The points
# trace unequal lobes and recesses, so the rock follows each cap's silhouette.
ISLANDS = {
    "Low Shelf": Island(
        ((4.3, .2), (3.7, 1.0), (2.12, 1.25), (1.55, 1.9), (.34, 2.21),
         (-1.18, 2.38), (-2.89, 2.12), (-3.9, 1.4), (-4.22, .5), (-3.92, -.55),
         (-3.22, -1.16), (-1.46, -1.63), (-.59, -2.27), (1.05, -2.14),
         (1.76, -1.42), (3.37, -1.35), (4.01, -.85)),
        1.42, (-.84, -.32),
        ((-2.65, .89, 1.53), (-1.62, 1.45, 1.24), (-.65, 1.11, 1.09)),
        ((2.87, -.47, 1.0), (1.49, -1.09, .78), (-2.88, -.65, .88)),
    ),
    "Open Clearing": Island(
        ((3.96, .38), (3.34, 1.31), (2.02, 1.49), (1.68, 2.42), (.43, 3.1),
         (-.88, 2.86), (-1.52, 2.16), (-2.67, 2.21), (-3.82, 1.42),
         (-4.28, .43), (-4.19, -.69), (-3.46, -1.55), (-2.47, -1.71),
         (-1.56, -2.68), (-.1, -2.87), (1.14, -2.36), (2.48, -1.98),
         (3.68, -1.31)),
        2.23, (-.58, -.71),
        ((-2.77, .63, 1.18), (-1.85, 1.39, 1.65)),
        ((2.51, -.83, 1.12), (2.03, -.97, .66), (-1.03, -1.88, .84)),
    ),
    "Long Spur": Island(
        ((4.34, .31), (3.96, 1.55), (2.63, 2.22), (1.43, 1.96),
         (.57, 1.29), (-.42, 1.13), (-1.68, 1.5), (-2.67, 1.32),
         (-3.78, .65), (-5.08, .17), (-5.38, -.41), (-4.34, -.78),
         (-2.72, -.87), (-1.18, -1.36), (.17, -1.27), (1.58, -1.93),
         (2.86, -1.83), (3.82, -1.33)),
        2.1, (1.28, .06),
        ((1.45, .82, 1.23), (2.42, 1.11, 1.74), (3.12, .33, 1.25)),
        ((-4.31, -.12, 1.17), (-3.53, .18, .84), (1.87, -1.16, .68)),
    ),
    "Offset Grove": Island(
        ((3.0, .28), (3.54, 1.17), (3.16, 2.34), (1.76, 2.89), (.43, 2.71),
         (-.64, 2.24), (-1.39, 1.53), (-2.8, 1.45), (-3.62, .71),
         (-3.43, -.57), (-2.36, -1.18), (-1.23, -1.06), (-.3, -1.83),
         (1.06, -2.37), (2.14, -2.12), (3.22, -1.46), (3.56, -.58)),
        2.65, (1.26, -.43),
        ((.16, 1.09, 1.35), (1.19, 1.86, 1.74), (2.05, 1.39, 1.41),
         (2.48, .54, 1.02)),
        ((-2.45, .13, 1.06), (-1.56, .28, .9), (.7, -1.55, .77)),
    ),
    "Twin Shoulders": Island(
        ((4.29, .41), (3.98, 1.5), (3.0, 2.31), (1.8, 2.51), (.91, 1.62),
         (-.03, 1.28), (-.83, 1.51), (-2.15, 1.91), (-3.42, 1.55),
         (-4.2, .65), (-4.58, -.41), (-4.09, -1.69), (-3.13, -2.29),
         (-1.91, -2.25), (-.9, -1.76), (-.04, -1.19), (1.24, -1.32),
         (2.35, -1.05), (3.67, -.87)),
        2.67, (-1.31, -.68),
        ((-3.07, -.48, 1.51), (-2.16, -.95, 1.27), (2.39, .98, 1.73),
         (3.21, .75, 1.15)),
        ((-3.31, .76, 1.06), (-2.98, -1.57, .74), (.32, -.56, .88)),
    ),
    "Small Outcrop": Island(
        ((2.12, .15), (2.4, .75), (1.93, 1.27), (1.07, 1.53), (.36, 1.23),
         (-.29, 1.5), (-1.38, 1.23), (-1.94, .55), (-2.17, -.15),
         (-1.87, -.64), (-1.06, -.71), (-.86, -1.23), (.04, -1.48),
         (.94, -1.14), (1.71, -.98), (2.25, -.43)),
        1.62, (-.41, -.29),
        ((.88, .56, .96), (-.28, .69, .72)),
        ((-.97, -.21, .74), (.89, -.74, .71), (.55, -.43, .57)),
    ),
}

# The original FloatingIsland material names, colours, and roughness.
PALETTE = {
    "grass": ("CR_GrassSage", (.40, .57, .36)),
    "grass_light": ("CR_GrassLight", (.54, .67, .43)),
    "rock": ("CR_RockWarmSlate", (.35, .42, .43)),
    "rock_light": ("CR_RockLight", (.47, .51, .48)),
    "rock_dark": ("CR_RockShade", (.26, .32, .34)),
    "trunk": ("CR_TreeTrunk", (.39, .29, .20)),
    "tree_light": ("CR_TreeMint", (.40, .60, .41)),
    "tree": ("CR_TreeSage", (.22, .43, .32)),
}


def create_materials():
    materials = {}
    for key, (name, color) in PALETTE.items():
        material = bpy.data.materials.new(name)
        material.diffuse_color = (*color, 1)
        material.use_nodes = True
        shader = material.node_tree.nodes.get("Principled BSDF")
        shader.inputs["Base Color"].default_value = (*color, 1)
        shader.inputs["Roughness"].default_value = .7
        materials[key] = material
    return materials


def create_mesh(name, vertices, faces, materials, material_indices):
    mesh = bpy.data.meshes.new(name + "Mesh")
    mesh.from_pydata(vertices, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    for material in materials:
        mesh.materials.append(material)
    for face, material_index in zip(mesh.polygons, material_indices):
        face.material_index = material_index
    return obj


def cap_height(ring, x, y):
    for a, b in zip(ring, ring[1:] + ring[:1]):
        area = a[0] * b[1] - b[0] * a[1]
        weight_a = (x * b[1] - b[0] * y) / area
        weight_b = (a[0] * y - x * a[1]) / area
        weight_center = 1 - weight_a - weight_b
        if min(weight_a, weight_b, weight_center) >= -1e-6:
            return weight_a * a[2] + weight_b * b[2] + weight_center * .19
    raise ValueError(f"Scenery position ({x}, {y}) is outside the grass cap")


def join_parts(parts, name):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in parts:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    bpy.ops.object.join()
    joined = bpy.context.object
    joined.name = name
    joined.data.name = name + "Mesh"
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    return joined


def make_ground(ring, island, materials, rng):
    count = len(ring)
    cap_faces = [(0, i + 1, (i + 1) % count + 1) for i in range(count)]
    light_facets = rng.sample(range(count), 4)
    grass = create_mesh("Grass", [(0, 0, .19)] + ring, cap_faces,
                        [materials["grass"], materials["grass_light"]],
                        [int(i in light_facets) for i in range(count)])

    tip_x, tip_y = island.tip
    # Both shoulders taper toward the same off-centre tip, like the original.
    upper = [(x * .89 + tip_x * .11, y * .89 + tip_y * .11,
              -island.depth * rng.uniform(.22, .36)) for x, y, _ in ring]
    lower = [(x * .46 + tip_x * .54, y * .46 + tip_y * .54,
              -island.depth * rng.uniform(.68, .83)) for x, y, _ in ring]
    faces = []
    for layer in range(2):
        for i in range(count):
            next_i = (i + 1) % count
            a, b = layer * count + i, layer * count + next_i
            c, d = a + count, b + count
            faces.extend(((a, c, d), (a, d, b)))
    faces.extend((2 * count + i, 3 * count, 2 * count + (i + 1) % count)
                 for i in range(count))
    shades = [0, 0, 1, 0, 2]
    rock = create_mesh("Rock", ring + upper + lower + [(tip_x, tip_y, -island.depth)],
                       faces, [materials["rock"], materials["rock_light"], materials["rock_dark"]],
                       [shades[i % len(shades)] for i in range(len(faces))])
    return grass, rock


def make_scenery(ring, island, materials):
    parts = []
    for i, (x, y, height) in enumerate(island.trees):
        ground = cap_height(ring, x, y) - .025
        trunk_height = height * .68
        bpy.ops.mesh.primitive_cylinder_add(vertices=8, radius=.09, depth=trunk_height,
                                            location=(x, y, ground + trunk_height / 2))
        trunk = bpy.context.object
        trunk.data.materials.append(materials["trunk"])
        parts.append(trunk)

        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1,
                                              location=(x, y, ground + height * .73))
        canopy = bpy.context.object
        canopy.scale = (height * .36, height * .36, height * .59)
        canopy.data.materials.append(materials["tree_light" if i % 2 == 0 else "tree"])
        parts.append(canopy)
    trees = join_parts(parts, "Trees")

    parts = []
    for x, y, size in island.stones:
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1,
                                              location=(x, y, cap_height(ring, x, y) + .01))
        stone = bpy.context.object
        stone.scale = (.25 * size, .2 * size, .17 * size)
        stone.data.materials.append(materials["rock_light"])
        parts.append(stone)
    return trees, join_parts(parts, "Stones")


def export_island(name, island, materials, seed):
    rng = Random(seed)
    ring = [(x, y, rng.uniform(.03, .13)) for x, y in island.outline]
    grass, rock = make_ground(ring, island, materials, rng)
    trees, stones = make_scenery(ring, island, materials)
    root = bpy.data.objects.new(name, None)
    bpy.context.collection.objects.link(root)
    bpy.ops.object.select_all(action="DESELECT")
    root.select_set(True)
    for part in (grass, rock, trees, stones):
        part.parent = root
        part.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=str(OUTPUT / (name + ".fbx")), use_selection=True,
        object_types={"EMPTY", "MESH"}, axis_forward="-Z", axis_up="Y",
        global_scale=1.0, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        use_space_transform=True, bake_space_transform=False, use_mesh_modifiers=True,
        mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
    )
    # Clear the exported objects so the next file uses the same exact mesh names.
    bpy.ops.object.delete(use_global=False)


def main():
    if not bpy.app.background:
        raise RuntimeError("Run this script in background mode to export the island variants.")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.unit_settings.system = "METRIC"
    scene.unit_settings.scale_length = 1.0
    OUTPUT.mkdir(parents=True, exist_ok=True)
    materials = create_materials()
    for index, (shape, island) in enumerate(ISLANDS.items()):
        export_island("Floating Island - " + shape, island, materials, 151 + index)


if __name__ == "__main__":
    main()
