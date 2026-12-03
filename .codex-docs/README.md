# SkySuite project notes

- [Repository README](../README.md) covers the Unity version, Windows launcher, and game builds.
- [Skyward world-building guide](../Skyward/Documentation/World-building.md) describes the editable scene layout and gameplay prefabs.
- [Round telemetry guide](round-telemetry.md) describes reports, CSV export, missing data, and the measurement limits.
- [Suite audio sources](../Rainkeeper/SourceArt/AUDIO.md) describe the bundled soundscapes and how to regenerate their loops.
- [Cloud Spawn Box guide](cloud-spawn-boxes.md) covers authoring, launcher directions, and Rainkeeper watering paths.
- [Thesis study plan](thesis-study.md) proposes a feasibility study and a follow-on design for testing clinical benefit.

The game folders are separate Unity projects with their own assets, packages, and settings. Windows builds use each game's configured main scene. Open `Skyward/Assets/Skyward/Scenes/Skyward.unity` in Unity to verify Skyward in Play Mode.

Each launcher profile stores its duration and `roundTimerEnabled`. The flag
defaults to true for older profiles and launch requests. For untimed rounds,
all games keep measuring elapsed time and saving it in reports. Verify that
the round remains playable beyond the stored duration before testing Stop,
then re-enable the timer and verify automatic expiry.

The launcher and games share a scalar tuning limit of 16,777,216, the largest
whole-unit range Unity floats can represent exactly. Cloud size appears as a
percentage in the launcher and is stored as a multiplier. Audio volume remains
a 0–100% control. Keep launcher preference, input, and pipe validation in
sync when changing ranges. [Cloud density budgets](cloud-spawn-boxes.md#direction-and-density)

Skyward keeps the target at its discovery site for scoring and shows a separate
visual at the lookout. Test that displays survive a tier change and repeated
discovery does not fill another spot. Confirm that multiple hiding spots on one
island produce a single target and can be selected across round starts.
Once the final display starts, the session timer waits for the message to fade
before ending the round. Skyward captures the finished report before resetting
the lookout, collection, and cloud routes while the screen is black. Check
completion, timer expiry, and Stop, followed by a fresh round on the first level.
Destination markers are fixed scene
coordinates relative to the starting lookout. Check arrival with the rig
moving and the matching scenery shift with the rig stationary.
The launcher supplies `platformSpeedMultiplier` for both movement modes. The
default `1×` keeps the scene's authored duration and the multiplier divides the
duration for each leg. Under Master control, changing speed adjusts the
current leg from its present position. Changing ascent mode applies to the
next leg so the rig does not jump.

Use `.codex/` for local working files. Build and run steps use files in the project folders.
