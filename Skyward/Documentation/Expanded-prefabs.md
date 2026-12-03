# Skyward expanded prefabs

Open **SkySuite > World building > Open expanded prefab gallery** to preview the
new pieces. **Create expanded prefab library** creates missing assets without
overwriting existing prefabs or the original world-building library.

Optional [prefab motion scripts](../Assets/Skyward/Runtime/PrefabMotion/README.md)
are in `Assets/Skyward/Runtime/PrefabMotion`. Add them manually to the placement root of
a scene instance or prefab variant when motion is wanted; the supplied assets
remain static.

Find the 51 expanded prefabs in the category folders under
`Assets/Skyward/Prefabs/WorldBuilding`.

| Category | Count |
| --- | ---: |
| Cloud shapes | 12 |
| Tree designs | 12 |
| Decorative birds | 12 |
| Floating island shapes and sizes | 12 |
| Editable grassy Terrains | 3 |

Islands include round sizes, an oval, a ridge, a crescent, an L shape, linked twins,
stepping stones, a triangle, a bean and a cliff shelf. Clouds, trees, birds and
islands are decoration: they add no scoring targets or colliders. Decorative birds
do not count towards Skyward discovery.

## Place decoration

Open the main Skyward scene and drag decorative prefabs from the Project window
into the scene. For objects that should move during a tier transition, add a layout
and use its **Home** or **Scenery** children. Home travels with the player; Scenery
follows the gameplay tiers. See [World-building.md](World-building.md) for placing
interactive birds and their perches.

## Grassy fields

The Terrains are real Unity Terrain objects with saved TerrainData, a grass
TerrainLayer and matching TerrainColliders:

| Prefab | Ground size |
| --- | --- |
| Meadow | 40 x 40 metres |
| Rolling hills | 64 x 48 metres |
| Broad field | 96 x 64 metres |

Place them under a **separate scene ground root**, with zero rotation and scale
`(1, 1, 1)` on the Terrain and every parent. Move them with Position; resize through
Terrain settings. Unity does not support rotated or scaled Terrain hierarchies;
see its [Terrain Inspector validation](https://github.com/Unity-Technologies/UnityCsReference/blob/master/Modules/TerrainEditor/TerrainInspector.cs).
Keep these fields outside Home/Scenery: they do not take part in Skyward's moving
scenery or platform ascent. Their Terrain colliders are intentional; the floating
island pieces remain collider-free.

Each provided field has its own TerrainData asset under `Support/Expanded/TerrainData`.
Instances of the same prefab share that asset. Before sculpting an independent
copy, duplicate its TerrainData in the Project window and assign the copy to both
the instance's **Terrain** and **TerrainCollider** components. Duplicating only the
prefab or scene object still shares the original TerrainData.
