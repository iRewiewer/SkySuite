# Build a Rainkeeper environment in Unity

The [nature model palette](../Assets/Rainkeeper/Prefabs/WorldBuilding/Nature/README.md)
adds 54 plants, rocks and woodland props. Open it with **SkySuite > World building >
Open nature prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Arrange the home island, garden islands, trees and background clouds directly in the playable Unity scene. Rainkeeper generates the moving target clouds, watering indicators, rain and plant growth around the garden centres you assign.

## Create and place the library

1. Open `Assets/Rainkeeper/Scenes/Rainkeeper.unity`.
2. Choose **Rainkeeper > World building > Create missing prefab library**.
3. Drag individual prefabs into the Hierarchy and position them around the spawn and garden centres in the Scene view. Place an island prefab beneath each garden centre you plan to use.
4. Save your scene. Changes made during Play mode are temporary.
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

The scene uses metres, **+Z forward**, **+X right** and **+Y up**. The top of **Player Preview (top = head)** marks the Main Camera's default head height. Move the **OpenXR origin** to reposition the rig. The cylinder disappears in Play Mode. Scene objects and garden centres keep their authored positions when the player recalibrates.

For a head-relative decorative composition, you can still use **Rainkeeper > World building > Add environment layout to current scene**. It assigns the optional **Environment Layout** with **Home** and **Scenery** children. The runtime moves those children with the calibrated view. Keep playable garden surfaces in the scene beside their garden centres so they stay aligned.

## Decorative motion

The optional background assembly uses `RainkeeperSceneryMotion` on decorative island and cloud roots. Its Inspector exposes local drift velocity, horizontal wrap distance, bob amplitude/frequency, sway and phase. It uses unscaled time, so decoration continues behind the menu and while a round is paused.

Disable or remove that component to make a piece stationary. Its origin is the object's authored local transform when Play begins. Keep it off the player rig, home footing, playable gardens and gameplay clouds. You can add your own Animator or animation components to decorations instead.

## Playable garden placement

Expand **Rainkeeper / persistent experience** in the Hierarchy. Its three garden centres are named **Fern garden**, **Blossom garden** and **Sunrise garden**. Move each centre to the top surface of your chosen island. Select the experience object to see each centre and its cloud height in the Scene view.

In the **Rainkeeper Game** Inspector, **Garden Locations** lists the centre and cloud height for each garden. Add an entry with a new centre to add a watering lane. **Cloud Height** sets the lane height in metres above the garden. The runtime displays the growth stages, watering rings and rain around each centre.

The **Cloud Models** and **Plant Model** fields choose the visuals for interactive clouds and growth. Runtime cloud mesh selection may require **Read/Write Enabled** on a custom cloud model. The build reports unreadable source meshes.

## Build without replacing your work

Save the scene and any prefab edits, then choose **Build Windows player**. **Create starter scene** creates the starter playable scene if it is missing.

The prefab library itself can be generated from batch mode with `Rainkeeper.Editor.RainkeeperWorldPrefabs.BuildLibrary`. Its validation checks for missing scripts/meshes, unsaved material references and accidental gameplay targets in decoration prefabs.
