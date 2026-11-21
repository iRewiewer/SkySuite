# Build a Rainkeeper environment in Unity

The [nature model palette](../Assets/Rainkeeper/Prefabs/WorldBuilding/Nature/README.md)
adds 54 plants, rocks and woodland props. Open it with **SkySuite > World building >
Open nature prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

The world-building library provides editable decoration prefabs. You can arrange the player's home island and background scenery in the Unity Editor without changing C# or the source models. The three playable watering gardens, moving target clouds, timing windows, rain and plant growth still belong to `RainkeeperGame`.

## Create and place the library

1. Open `Assets/Rainkeeper/Scenes/Rainkeeper.unity`.
2. Choose **Rainkeeper > World building > Create missing prefab library**.
3. Choose **Rainkeeper > World building > Add environment layout to current scene**. This adds `Rainkeeper Environment` and assigns its `SkyEnvironmentLayout` component to the game's **Environment Layout** field. If a layout is already assigned, the command selects it.
4. Expand its **Home** and **Scenery** children. Move, duplicate or replace their nested prefabs, and save the scene. Changes made during Play mode are temporary.
5. Press Play or build with **Rainkeeper > Build Windows player**. Start, pause and end still use the desktop launcher or the compact headset controls.

**Open prefab gallery** opens `Assets/Rainkeeper/Scenes/Rainkeeper Prefab Gallery.unity`, which displays individual pieces and assemblies for inspection. The gallery is an asset reference scene, not the playable game scene.

The library command creates missing assets only. It preserves existing prefabs, materials and the gallery, including your edits. It does not run Blender, regenerate FBX files or modify their import settings. Duplicate a prefab to make an independent variant, or edit the scene instance to keep the base prefab unchanged.

## Palette

Assets are under `Assets/Rainkeeper/Prefabs/WorldBuilding`:

| Folder | Contents |
|---|---|
| `Pieces` | Bare garden island, floating forest island, five tree silhouettes, five cloud silhouettes and a garden plant |
| `Props` | Soil patch, seed mound and a decorative garden platform |
| `Assemblies` | Three scenic island clusters, the fixed home composition and the animated background composition |
| `Layouts` | Complete `Rainkeeper Environment.prefab` with Home and Scenery already assigned |
| `Materials` | Persistent soil and cloud-layer materials used by the new prefabs |

Piece roots start at unit scale. Tree and plant origins are at their bottoms; the bare island origin is at its top meadow surface. Clouds and the forest island use a centred pivot. Scaling a tree from its bottom keeps its roots grounded. The forest island includes its original forest; use the bare garden island when you want to place trees yourself.

The decorative garden platform has soil and static plants. It is scenery: adding one does not create another watering target or a new growth sequence.

## Coordinates and runtime ownership

The layout uses metres, **+Z forward**, **+X right** and **+Y up**. Its origin represents the player's calibrated resting head position. Rainkeeper uses a yaw-only world orientation so islands stay upright.

Place the actual composition inside **Home** or **Scenery**. The layout root is an Editor preview origin: runtime calibration supplies its position and orientation, so moving or rotating only that outer root does not change the authored local placement. To preview against the scene's rig, you can align that preview root with the resting head/camera position.

The starter home meadow is 1.45 metres below the reference origin. Keep the home platform stationary; background motion belongs on decorative scenery. Leave the rig, camera and game component outside the Home/Scenery hierarchy.

When a layout has an assigned Home, the game adopts it instead of generating a default home. Scenery works independently in the same way. A missing reference uses the procedural fallback for that part. To deliberately have no decoration for one part, keep its assigned transform and empty its children.

You may also assign the complete layout prefab directly to the game's Environment Layout field. A matching active layout in the same playable scene can be found automatically; use an explicit assignment when several alternatives are present. The layout's **Game** value must be `Rainkeeper`.

The runtime adopts the authored parts under the calibrated world once. Starting or ending rounds does not regenerate them. Recalibration between rounds changes the world reference, including authored decoration.

## Decorative motion

The starter background uses `RainkeeperSceneryMotion` on decorative island and cloud roots. Its Inspector exposes local drift velocity, horizontal wrap distance, bob amplitude/frequency, sway and phase. It uses unscaled time, so decoration continues behind the menu and while a round is paused.

Disable or remove that component to make a piece stationary. Its origin is the object's authored local transform when Play begins. Keep it off the player rig, home footing, playable gardens and gameplay clouds. You can add your own Animator or animation components to decorations instead.

## Playable garden placement

The current gameplay layout remains fixed in `RainkeeperGame.CreateWorld`:

| Garden | Local centre `(x, y, z)` | Cloud lane height |
|---|---|---|
| Fern | `(-2.7, -1.65, 6.9)` | `0.65` |
| Blossom | `(0.1, -0.65, 9.2)` | `1.75` |
| Sunrise | `(3.05, -1.12, 7.55)` | `1.15` |

These positions use the same head-relative reference. Their island surfaces, planting slots, growth stages, watering rings and rain are generated by gameplay. Avoid placing another decorative garden directly over them. Editing a palette piece or adding more decorative islands does not move these targets.

The scene's **Garden Island Model**, **Cloud Models** and **Plant Model** fields still choose the visual sources used by gameplay. A normal build preserves assigned custom models and the existing environment, camera and fog settings. Missing required garden art can use the supplied default. Runtime cloud mesh selection may require **Read/Write Enabled** on a custom cloud model; the build reports an unreadable source and leaves that import decision to you.

## Build without replacing your work

Save the scene and any prefab edits, then choose **Build Windows player**. **Create or rebuild scene** explicitly recreates the starter playable scene and its default presentation; use that action only when you intend to replace the scene setup.

The prefab library itself can be generated from batch mode with `Rainkeeper.Editor.RainkeeperWorldPrefabs.BuildLibrary`. Its validation checks for missing scripts/meshes, unsaved material references and accidental gameplay targets in decoration prefabs.
