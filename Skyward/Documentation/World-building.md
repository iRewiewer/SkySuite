# Skyward world-building pieces

The [nature model palette](../Assets/Skyward/Prefabs/WorldBuilding/Nature/README.md)
adds 54 plants, rocks and woodland props. Open it with **SkySuite > World building >
Open nature prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Open the main scene at `Assets/Skyward/Scenes/Skyward.unity` for level design.
Move the **OpenXR origin** to reposition the rig. The top of **Player Preview
(top = head)** marks the Main Camera's default head height. The cylinder
disappears in Play Mode.
Drag prefabs directly into the scene and build around those references.

Use **Skyward > World building > Build prefab library** to create missing assets in
`Assets/Skyward/Prefabs/WorldBuilding`. Existing prefabs and the gallery scene are
retained, including edits made in Unity.

The library contains a bare island, five trees, five clouds, a plant, a decorative
bird and a bird perch. Island pivots are on the grass surface; tree, plant and bird
pivots are at their feet; cloud pivots are centred. The pieces have no gameplay
colliders or target scripts. The decorative bird and perch do not count towards
discovery or scoring.

**Open prefab gallery** opens an inspection scene containing the separate pieces.
It is a palette preview; use the playable Skyward scene to test the game.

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
decoration beneath Scenery and home decoration beneath Home. Ordinary objects
outside the layout stay where you place them during ascent.

Assign the layout to the game's `EnvironmentLayout` field explicitly when using
multiple layouts in a scene. A unique matching Skyward layout in the same scene
can also be detected automatically. You can author the scene without adding a layout.

## Place the gameplay birds

Play creates the interactive birds, eligibility rings and progression lights. It
uses your scene for the landscape, vegetation, clouds and perches. Select **Skyward /
persistent experience** to see the gameplay bird positions as mint wire spheres in
the Scene view. These positions are set relative to the head and repeat at each
level's height until you assign your own.

To position a specific bird, put an empty GameObject at the spot where its feet
should go and drag its Transform into **Bird Spawns** on the `SkywardGame`
component. Enter the first tier's birds in order, then the second tier's, and so on.
Empty entries use the default positions. For perches that should follow the birds
when ascent is disabled, place their prefabs and spawn points beneath **Scenery**.
Use the decorative bird prefab for birds that are part of the landscape.

**Create starter scene** creates the main scene when it is missing. **Build Windows
player** uses your saved scene and its camera and fog settings.
