# Cloud Spawn Box

Each game has an editable **Cloud Spawn Box** prefab in
`Assets/<Game>/Prefabs/WorldBuilding/Clouds`. Drag it into the main scene and
duplicate it for all the areas that should have moving clouds. Enable
**Gizmos** in the Scene view to see the outline. Move, rotate, or scale the
box, or set its **Size** in the Inspector. Place boxes outside the player rig
to keep them fixed in the scene as the player looks around.

Each game uses its original moving-cloud layout by default. Check **Use cloud
spawn boxes** in the launcher's game settings and click **Apply settings** to
opt in. The launcher remembers the choice for each game. **Master control**
also allows the switch during an active round. The layout change replaces the
moving clouds and preserves round progress. Scenes with zero active boxes use
their original layout.
With the option enabled and an active box present, the boxes supply the moving clouds. Each
box starts with clouds already drifting. New passes enter at one boundary,
cross the box in a straight line, and recycle at the opposite boundary.
The bounds constrain the cloud's center. Leave room for the mesh around
that path. Scene-authored cloud banks used as scenery stay in place.

## Direction and density

Cloudreach uses **Clouds enter from**. Rainkeeper and Skyward use
**Box clouds enter from**. The directions use the scene's world axes.
You can apply a direction during a round with **Master control**.

| Cloudreach | Rainkeeper and Skyward | Travel |
| --- | --- | --- |
| Left | Left (−X) | Toward +X |
| Right | Right (+X) | Toward −X |
| Top | Back (−Z) | Toward +Z |
| Bottom | Front (+Z) | Toward −Z |
| Both sides | | Alternate left-to-right and right-to-left passes |

- **Cloudreach** uses **Cloud density (count)** as its total. Every valid
  box gets at least one cloud, and a box's **Cloud Count** is its relative
  share. The launcher density range tops out at 512. **Staggered cloud
  arrivals** applies to the original layout.
- **Rainkeeper** uses the launcher's sky density for decorative passes in
  each box and **Garden cloud spacing** for watering passes. Density tops
  out at 128 per box or altitude. A density above 12 is rejected if it would
  produce over 1,024 ambient clouds. Place a box around each garden's elevated
  cloud-height gizmo. Leave room on the incoming side for the gold selection
  window and keep the crossing clear of the fade at either box edge. Short
  approaches shorten the selection window and may leave too little time for dwell.
- **Skyward** uses each box's **Cloud Count** as its decorative population.
  Box clouds reset to their starting phases when the round resets.

Save the scene and test in Unity Play Mode. Rebuild the Windows player to
use your edited scene from the launcher. [Build the games](../README.md#build-the-games)
