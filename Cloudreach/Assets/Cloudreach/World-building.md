# Cloudreach world building

Open `Assets/Cloudreach/Scenes/Cloudreach.unity` to edit the playable scene. The top of **Player Preview (top = head)** lines up with the **Main Camera** at the default desktop resting height. Move the **OpenXR origin** to reposition the rig. In VR the headset supplies the tracked head pose. The preview disappears when you press Play.

Drag pieces from `Assets/Cloudreach/Prefabs/WorldBuilding` into the scene root or your own scenery group and arrange them around the player. Scene objects placed this way keep their positions when Play starts or the player recalibrates.

The scene starts with the XR rig, light, and game controls. Add the bed, islands, trees, and any other scenery yourself. The passing clouds are interactive targets and still spawn at runtime along with the in-game interface.

The [nature model palette](Prefabs/WorldBuilding/Nature/README.md) adds 54 plants,
rocks and woodland props. Open it with **SkySuite > World building > Open nature
prefab gallery**.

The [expanded prefab palette](Expanded-prefabs.md) adds 51 more options, including
new clouds, trees, birds, island shapes and three editable grassy Terrains. Browse
them with **SkySuite > World building > Open expanded prefab gallery**.

Use **Cloudreach > World building > Build prefab library** to create the environment assets in `Assets/Cloudreach/Prefabs/WorldBuilding`. Existing assets are preserved. The library includes the cloud bed, chair, floating island, five trees, five decorative cloud shapes and a plant, plus the assembled home garden, distant scenery and complete environment.

Open the current Cloudreach scene, then choose **Cloudreach > World building > Add environment to current scene**. This adds the complete layout and assigns its `SkyEnvironmentLayout` to the persistent experience. Save the scene. **Open prefab gallery** opens a separate preview scene containing the reusable pieces; it does not replace the game scene.

You can also drag the complete environment prefab into the scene. Edit its `Home` and `Scenery` children, add more pieces, or replace them with your own meshes. Assign the layout component to the experience's **Environment Layout** field. A unique matching Cloudreach layout in the same scene is also found automatically. Keep one complete layout per game scene to avoid ambiguity.

Use `Home` for the bed and nearby scenery and `Scenery` for distant objects. Either group can be empty. Decorative cloud prefabs are visual pieces. The passing clouds and player score remain runtime gameplay.

Author child positions and rotations relative to the layout's upright origin. At runtime both parts move beneath a calibrated anchor positioned 0.68 metres below the player's head, facing the head's horizontal direction. Their local transforms are preserved. The environment stays upright even when the lying player's calibrated cloud plane faces upward. **Calibrate view** moves the whole environment to the new resting position and direction; it preserves your arrangement and the current world. Leave the complete layout root at position zero, identity rotation and scale one; place and rotate its children to arrange the environment.

The pieces use metres and preserve the imported FBX axis correction on a visual child. Rotate or scale the prefab wrapper to preserve the model's imported orientation. Decorative meshes have no gameplay colliders. The editable terrains retain their terrain colliders.

Use **Cloudreach > Persistent world > Build Windows** or `Tools/Build-Game.ps1 -Task Build` to build the saved scene. **Create starter scene** and `-Task Author` can restore the starter if the main scene is missing. The legacy demo tools write a separate scene.

To customize a generated piece, create a prefab variant or duplicate it. Rebuilding this library only creates missing assets; it does not update or overwrite existing prefabs. Delete only a library asset you intentionally want regenerated, keeping its dependent layouts and your changes in mind.
