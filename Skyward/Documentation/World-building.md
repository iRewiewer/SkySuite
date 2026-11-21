# Skyward world-building pieces

The [nature model palette](../Assets/Skyward/Prefabs/WorldBuilding/Nature/README.md)
adds 54 plants, rocks and woodland props. Open it with **SkySuite > World building >
Open nature prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Open the existing `Assets/Skyward/Scenes/Skyward.unity` scene for level design.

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

Use **Skyward > World building > Add environment to current scene** to insert the
complete `Skyward Environment` prefab. Edit its scene instance or open the prefab
to rearrange its islands, trees, plants and clouds. Save the scene after editing.

Its `SkyEnvironmentLayout` component has two parts:

- **Home** contains the player's decorative platform, trees and plants. At runtime
  it joins the calibrated player frame and travels with the home platform during
  the optional ascent.
- **Scenery** contains background islands and clouds. It joins the scenery frame
  and follows the same height presentation as the gameplay tiers. This distinction
  also applies when ascent is disabled and scenery moves to bring the next tier
  into view.

Positions are authored relative to the calibrated head origin, in Unity metres.
The starter home surface is 1.4 metres below that origin. Keep the two part roots
and their component references when editing. Place background decoration beneath
Scenery and home decoration beneath Home. Their local arrangements are retained
when Play begins and when the view is recalibrated.

Assign the layout to the game's `EnvironmentLayout` field explicitly when using
multiple layouts in a scene. A unique matching Skyward layout in the same scene
can also be detected automatically. An unassigned Home or Scenery reference keeps
the procedural fallback for that part.

## Gameplay remains procedural

The authored environment replaces home decoration and background decoration.
Skyward still creates the tier gardens, gameplay perches, interactive birds,
eligibility rings and progression lights. Bird discovery, scoring, refresh flights
and ascent keep their existing behaviour. Adding a bird decoration does not create
another gameplay bird.

Palette pieces and assembled authored decoration are static. Add an animation to
an authored piece when motion is wanted. The procedural fallback retains its
existing cloud drift, tree sway and floating-island motion.

**Create playable scene** replaces scene contents. Normal **Build Windows player**
uses the existing scene and retains custom environment references, an assigned
island model, camera background and fog settings. Default styling is applied when
creating a new playable scene; the default island is assigned only if its model
reference is missing.
