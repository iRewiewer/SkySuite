# Nature model palette

Open **SkySuite > World building > Open nature prefab gallery** to browse these
54 models in a separate preview scene. The assets are in
`Assets/Cloudreach/Prefabs/WorldBuilding`.

| Folder | Models | Examples |
| --- | ---: | --- |
| Plants | 18 | Flowers, ferns, grasses, shrubs, reeds and mushrooms |
| Rocks | 18 | Boulders, arches, stone paths, outcrops and crystals |
| Props | 18 | Logs, stumps, benches, bridges, fences, birdhouse and pergola |

Drag individual prefabs from **Plants**, **Rocks**, and **Props** into your
gameplay scene. The prefabs come with shared materials and meshes in
`Support/Nature`.

Placement roots use metres, unit scale, identity rotation and a bottom pivot at
local Y zero. Rotate and scale the placement root to arrange each piece. Make a
prefab variant or duplicate to keep your own arrangement separate from the library.

Materials and meshes are shared assets. Duplicate a material before changing its
colour if you want that change to affect only one piece or instance.

All models are static and collider-free, including the benches, bridges and fences.
They contain no gameplay targets or motion scripts. The optional
[motion components](../../PrefabMotion/README.md) can be added as needed.

**Create nature prefab library** creates only missing assets and the separate
nature gallery; it preserves existing models, prefabs and gameplay scenes.
