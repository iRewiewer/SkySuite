# Skyward world-building pieces

The [nature model palette](../Assets/Skyward/Prefabs/WorldBuilding/Nature-palette.md)
adds 54 plants, rocks and woodland props. Open it with **SkySuite > World building >
Open nature prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Open the main scene at `Assets/Skyward/Scenes/Skyward.unity` for level design.
Move the **OpenXR origin** to reposition the rig and its **Cloud Chair**.
The **Main Camera** under **Tracking Space** marks the default seated head position.
Drag prefabs directly into the scene and build around those references.

## Seated birdwatching

Open [Skyward.unity](../Assets/Skyward/Scenes/Skyward.unity) to try birdwatching from the Cloud Chair. In Edit Mode, expand **Bird Islands** and its **Tier 1**, **Tier 2** and **Tier 3** groups. Each of the nine islands has a distinct bird model and one or more **Bird Spawn Points**. At the start of each round, the game randomly chooses one of the points for each active island.

Collected birds appear under **Lookout Island > Bird Collection Spots** in the
order you find them. They stay through later levels. A repeat discovery earns
points without adding a second bird to the lookout.
The first time you complete the collection, the birds hop and turn from left
to right. The completion cloud holds for seven seconds. When any round ends,
Skyward saves its results and fades to black. The next view starts at the first
level with the collection cleared and the clouds back on their starting routes.

## Set the lookout destinations

Expand the scene-root **Level Destinations** group. Each **Level Destination**
instance marks where the lookout's pivot should reach for its **Tier**. Move any
instance on X, Y, or Z in Edit Mode. The chair and island travel together when
ascent is enabled. With ascent disabled, the scenery moves by the opposite
offset to bring the same view to the stationary chair.
In the launcher, **Platform speed (×)** sets how fast either movement runs.
`1×` uses the scene's normal timing, `0.5×` takes twice as long, and `2×` takes
half as long.

The **Level Destination** prefab lives in `Prefabs/WorldBuilding/Props`. Assign
its parent group to **Level Destinations** on the game component and keep the
group outside the rig and scenery. Assign the lookout pivot under the rig to
**Lookout Anchor**. Levels without a marker use the usual vertical tier gap.

## Asset folders

| Folder | Contents |
|---|---|
| `Assets/Skyward/Scenes` | The main scene and the `Galleries` subfolder of prefab previews |
| `Assets/Skyward/Prefabs/WorldBuilding` | Placeable scenery, assemblies and the complete environment layout |
| `Assets/Skyward/Runtime` | Skyward gameplay and optional `PrefabMotion` components |
| `Assets/Skyward/Editor` | Skyward build and world-building commands |
| `Assets/SkySuite` | Shared models, materials, audio, player code and editor tools |
| `Assets/XR` and `Assets/XRI` | OpenXR and XR Interaction Toolkit settings |

Use **Skyward > World building > Build prefab library** to create missing assets in
`Assets/Skyward/Prefabs/WorldBuilding`. Existing prefabs and the gallery scene are
retained, including edits made in Unity. Placeable prefabs are grouped by type,
with complete layouts under `Layouts` and shared materials and meshes under
`Support`.

The library contains a bare island, five trees, five clouds, a plant, a decorative
bird and a bird perch. Island pivots sit on the grass surface. Tree, plant and bird
pivots sit at their feet, and cloud pivots sit at their centres. These scenery
pieces are visual decoration.

**Open prefab gallery** opens `Assets/Skyward/Scenes/Galleries/Skyward Prefab Gallery.unity` to preview individual pieces and assemblies.

## Place an environment

Use **Skyward > World building > Add environment to current scene** if you want the
editable `Skyward Environment` prefab as a starting point. Edit its scene instance
or open the prefab to rearrange its islands, trees, plants and clouds.

Its `SkyEnvironmentLayout` component has two parts:

- **Home** contains the player's decorative platform, trees and plants. At runtime
  it joins the player frame and travels with the player during the optional ascent.
- **Scenery** contains background islands and clouds. It joins the scenery frame
  and follows the same height presentation as the gameplay tiers. This distinction
  also applies when ascent is disabled and scenery moves to bring the next tier
  into view.

Keep both part roots and their component references when editing. Place background
decoration beneath Scenery and home decoration beneath Home. Place static scenery
at the scene root. The **Cloud Chair** follows the rig during ascent.

Assign the layout to the game's `EnvironmentLayout` field explicitly when using
multiple layouts in a scene. A unique matching Skyward layout in the same scene
can also be detected automatically. You can author the scene without adding a layout.

## Place the gameplay birds

The main scene has **Use Authored Bird Spawn Points** enabled on the `SkywardGame`
component. Active markers sharing the same **Bird Island** and **Tier** are
alternate spots for one bird. A point without an assigned island spawns its own bird.

1. Drag **Bird Spawn Point** from `Assets/Skyward/Prefabs/WorldBuilding/Birds`
   into the Hierarchy as a child of an island under **Scenery**.
2. Place its origin where the feet should go, such as on a branch or behind a bush.
   Rotate it around Y to set the bird's facing. The mint Scene view gizmo marks the
   position and rotation while you edit.
3. Set **Tier** to the level that reveals the bird and assign the containing
   island to **Bird Island**. Duplicating a point keeps its island assignment.
   Use the same **Bird Model** on the island's markers, and adjust **Bird Width**
   for each hiding spot as needed.

Duplicate or remove markers to change the number of hiding spots or birds. The
game skips empty tiers.

**Create starter scene** creates the main scene when it is missing. **Build Windows
player** uses your saved scene and its camera and fog settings.
