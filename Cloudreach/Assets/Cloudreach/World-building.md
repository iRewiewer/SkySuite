# Cloudreach world building

The [nature model palette](Prefabs/WorldBuilding/Nature/README.md) adds 54 plants,
rocks and woodland props. Open it with **SkySuite > World building > Open nature
prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Use **Cloudreach > World building > Build prefab library** to create the environment assets in `Assets/Cloudreach/Prefabs/WorldBuilding`. Existing assets are preserved. The library includes the cloud bed, chair, floating island, five trees, five decorative cloud shapes and a plant, plus the assembled home garden, distant scenery and complete environment.

Open the current Cloudreach scene, then choose **Cloudreach > World building > Add environment to current scene**. This adds the complete layout and assigns its `SkyEnvironmentLayout` to the persistent experience. Save the scene. **Open prefab gallery** opens a separate preview scene containing the reusable pieces; it does not replace the game scene.

You can also drag the complete environment prefab into the scene. Edit its `Home` and `Scenery` children, add more pieces, or replace them with your own meshes. Assign the layout component to the experience's **Environment Layout** field. A unique matching Cloudreach layout in the same scene is also found automatically. Keep one complete layout per game scene to avoid ambiguity.

`Home` replaces the generated bed, home island and surrounding trees. `Scenery` replaces the eight distant floating islands. Either part can be omitted to keep that part's generated fallback. An assigned empty part deliberately supplies no objects. Decorative cloud prefabs are scenery only; they do not move, score or become selectable targets. The passing clouds and player score remain runtime gameplay.

Author child positions and rotations relative to the layout's upright origin. At runtime both parts move beneath a calibrated anchor positioned 0.68 metres below the player's head, facing the head's horizontal direction. Their local transforms are preserved. The environment stays upright even when the lying player's calibrated cloud plane faces upward. **Calibrate view** moves the whole environment to the new resting position and direction; it preserves your arrangement and the current world. Leave the complete layout root at position zero, identity rotation and scale one; place and rotate its children to arrange the environment.

The pieces use metres and preserve the imported FBX axis correction on a visual child. Rotate or scale the prefab wrapper, rather than resetting the visual child's imported rotation. The library adds no scoring components or physics colliders to decorative pieces.

Use **Cloudreach > Persistent world > Build Windows** or `Tools/Build-Game.ps1 -Task Build` after saving. These build the existing scene. **Create current scene**, the older **Cloudreach > Create scene**, and `-Task Author` recreate the scene and can discard manual scene composition. The old authoring action also regenerates legacy prefabs; it is separate from this world-building library.

To customize a generated piece, create a prefab variant or duplicate it. Rebuilding this library only creates missing assets; it does not update or overwrite existing prefabs. Delete only a library asset you intentionally want regenerated, keeping its dependent layouts and your changes in mind.
