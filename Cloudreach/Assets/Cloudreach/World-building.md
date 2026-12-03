# Cloudreach world building

Open `Assets/Cloudreach/Scenes/Cloudreach.unity` to edit the playable scene. The **Main Camera** under **Tracking Space** marks the default desktop head position. Move the **OpenXR origin** to reposition the rig. In VR the headset supplies the tracked head pose.

Drag pieces from `Assets/Cloudreach/Prefabs/WorldBuilding` into the scene root or your own scenery group and arrange them around the player. Scene objects placed this way keep their positions when Play starts or the player recalibrates.

The main scene has a **Cloud Bed** prefab instance under **OpenXR origin**, positioned beneath the resting head. Edit its transform in the Hierarchy. Add islands, trees, and other scenery around it. Passing gameplay clouds and the in-game interface still appear at runtime.

Marking a cloud gives it a pastel color for the rest of its pass. After five seconds of active play, a brief rim pulse previews the next color. Click again or look away and start a fresh dwell to earn that color and its points. The ten marks award one through ten points, for 55 total if the player completes all ten on one pass. The tenth color stays on the cloud without a completion cue. Ending a round clears the marks while the same clouds continue moving.

### Procedural clearing demo

Open `Assets/Cloudreach/Scenes/cd_demo.unity` and press Play to see the clearing from the cloud bed. The demo keeps an open view above the bed, with taller trees at the sides and distant peaks lower in the view.

Use **Cloudreach → World building → Generate clearing demo** to try another seed. Seed **1977** corresponds to `cd_demo`. Other seeds produce separate scenes. Opening a seed again loads the saved scene, including your edits.

The generator perturbs each island's outline, builds a triangulated grass cap and layered rock, and samples foliage positions on the mesh. It checks the bed clearing, forward sightline, and minimum plant spacing before accepting each position. The finished terrain meshes and prefab instances are saved in the editor, so you can inspect them or move them by hand. At runtime, the cloud targets use the usual Cloudreach gameplay.

### Islands in the original style

Open **Cloudreach → World building → Open original island gallery** to compare the original **FloatingIsland** with six related shapes. The seven prefabs are in `Prefabs/WorldBuilding/Islands/Original Style`. They share the original faceted grass, slate, and tree palette. Try **Open Clearing** for a bed or garden, **Low Shelf** and **Long Spur** for wider scenery, or **Small Outcrop** for a distant accent.

The [nature model palette](Prefabs/WorldBuilding/Nature-palette.md) adds 54 plants,
rocks and woodland props. Open it with **SkySuite > World building > Open nature
prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Use **Cloudreach > World building > Build prefab library** to create missing world-building assets. Browse the individual pieces by category in `Assets/Cloudreach/Prefabs/WorldBuilding`. **Seating** contains the bed and chair. **Assemblies** contains the home garden and distant islands, and **Layouts** contains the complete environment. The separate legacy demo uses `Prefabs/Legacy`.

Open the current Cloudreach scene, then choose **Cloudreach > World building > Add environment to current scene**. This adds the complete layout and assigns its `SkyEnvironmentLayout` to the persistent experience. Save the scene. **Open prefab gallery** opens a separate preview scene containing the reusable pieces; it does not replace the game scene.

You can also drag the complete environment prefab into the scene. Edit its `Home` and `Scenery` children, add more pieces, or replace them with your own meshes. Assign the layout component to the experience's **Environment Layout** field. A unique matching Cloudreach layout in the same scene is also found automatically. Keep one complete layout per game scene to avoid ambiguity.

Use `Home` for the bed and nearby scenery and `Scenery` for distant objects. Either group can be empty. Decorative cloud prefabs are visual pieces. The passing clouds and player score remain runtime gameplay.

Author child positions and rotations relative to the layout's upright origin. At runtime both parts move beneath a calibrated anchor positioned 0.68 metres below the player's head, facing the head's horizontal direction. Their local transforms are preserved. The environment stays upright even when the lying player's calibrated cloud plane faces upward. **Calibrate view** moves the whole environment to the new resting position and direction; it preserves your arrangement and the current world. Leave the complete layout root at position zero, identity rotation and scale one; place and rotate its children to arrange the environment.

The pieces use metres and preserve the imported FBX axis correction on a visual child. Rotate or scale the prefab wrapper to preserve the model's imported orientation. Decorative meshes have no gameplay colliders. The editable terrains retain their terrain colliders.

Use **Cloudreach > Persistent world > Build Windows** or `Tools/Build-Game.ps1 -Task Build` to build the saved scene. **Create starter scene** and `-Task Author` can restore the starter if the main scene is missing. The legacy demo tools write a separate scene.

To customize a generated piece, create a prefab variant or duplicate it. Rebuilding this library only creates missing assets; it does not update or overwrite existing prefabs. Delete only a library asset you intentionally want regenerated, keeping its dependent layouts and your changes in mind.
