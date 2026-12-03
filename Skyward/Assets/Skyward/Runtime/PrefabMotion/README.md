# Optional prefab motion

These components animate scene instances in Play mode. The Skyward demo uses
the **Cloud Wind** component on **Scenery** to carry its cloud deck and sky clouds
in a single horizontal direction.

Drag a script onto a **scene instance or prefab variant's placement
root**, or use **Add Component > SkySuite > Prefab motion**. Keep the imported
visual child and its axis correction intact. Start with the expanded library's
**Swallow - gliding**, **Gull - landing wings** or **Hummingbird - raised wings**
for flying poses; the scripts do not flap wings or change the visual children.

## PrefabBirdFlight

The bird eases into a looping oval around its placed position. Its forward
direction is +Z, matching the expanded bird prefabs. The authored rotation turns
the whole flight path.

- **Radius / Oval Aspect:** sideways radius in metres and forward/sideways ratio.
  Radius zero gives hovering motion.
- **Altitude:** flight height above the placed position, along its authored up.
- **Speed / Clockwise:** degrees per second around the loop and direction.
- **Takeoff Seconds:** time to ease from the placed pose into flight.
- **Bob Amplitude / Frequency:** vertical motion in metres and cycles per second.
- **Turn Response / Bank Degrees:** turning smoothness and roll into a turn.
- **Phase Degrees / Randomize Phase:** starting position around the loop. Randomize
  Phase helps several birds follow different timings.

## PrefabCloudDrift

The cloud drifts smoothly back and forth near its placed position, with optional
vertical bob and yaw sway. It does not wrap or teleport across the scene.

- **Direction:** parent's local X/Z direction; `(1, 0)` drifts along local X.
- **Speed:** peak horizontal metres per second, slowing at either end.
- **Distance:** maximum displacement to either side of the placed position.
  A complete cycle takes `2 * pi * Distance / Speed` seconds.
- **Bob Height / Period:** vertical amplitude in metres and cycle duration in seconds.
- **Sway Angle / Period:** yaw amplitude in degrees and cycle duration in seconds.

Set Direction or Distance to zero to remove horizontal drift; Bob Height and Sway
Angle zero remove those effects. Speed zero freezes the current horizontal phase.

## PrefabTreeSway and PrefabPlantSway

Use **Tree sway** for slow, small tree movements or **Plant sway** for a slightly
quicker sway with soft flutter on flowers, grasses and shrubs. Add one component
to the **ground-level placement root**. Both gently rotate the whole prefab around
that pivot; they preserve its position, scale and visual children.

- **Wind Direction:** the parent's local X/Z direction. `(1, 0)` leans toward
  local X, regardless of the prefab's authored yaw. Zero removes the sway.
- **Max Angle:** maximum tilt from the authored rotation in degrees, including
  crosswind or flutter. Defaults are 1.5 degrees for trees and 4 degrees for plants.
- **Period:** seconds per main sway cycle. Trees default to 7.5 seconds; plants
  default to 3.5 seconds.
- **Crosswind Amount** (tree) or **Flutter Strength** (plant): small secondary
  movement; zero leaves only the main sway.
- **Phase Degrees / Randomize Phase:** choose the starting point or randomize it
  once per instance. Randomization defaults on to vary groups of plants and trees;
  it does not change the game's shared random state.
- **Fade In Seconds:** ease into the wind on first enable. Defaults to two seconds.

Set Max Angle to zero to restore the authored rotation. Keep animated objects off
Unity's Static batching setting. Scale or rotate the placement root before Play;
the wind then stays relative to that authored pose and follows moving parents.

## Timing and placement

**Use Unscaled Time** is on by default, so decoration continues in menus and when
game time is paused. Turn it off to follow `Time.timeScale`.

Disabling a component freezes its current pose; re-enabling resumes the same path.
The original local anchor is retained, so toggling never recentres the route.
Moving or recalibrating an ancestor carries the route with it, including Skyward's
moving Scenery. To reposition a route during Play, move its parent. Set up the
object's own local placement before starting Play.

Use one position/rotation controller per transform. For example, remove or disable
`RainkeeperSceneryMotion` on that same transform before using one of these scripts.
These scripts animate decoration and create no scoring targets or interactions.
