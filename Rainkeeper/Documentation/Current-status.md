# Rainkeeper implementation status

Updated 21 October 2026. Unity 6000.3.5f2, Windows 64-bit PC VR project, prototype version 0.3.0.

Rainkeeper checkpoint `776c816` was pushed before this revision. The revision adds treeless grass-and-rock garden islands, flush soil patches, grounded trees normalized by height, eight gently moving scenic islands and 27 drifting background clouds in three depth layers. The home platform and garden targets stay fixed. A flat pastel blue sky replaces the dark camera background.

Both head-reticle dwell and controller trigger are enabled by default. Dwell starts on a golden cloud and requires continued head aim through its valid watering window. Cloud hitboxes follow visible mesh surfaces; imported cloud meshes retain readable geometry for those runtime hitboxes. Raycasts synchronize with cloud movement, and watered clouds release their colliders. A mistimed click cannot throttle a subsequent valid selection. Resolved watering-window width and duration are included in session settings.

Build: Succeeded, 0 errors. The 3 warnings are existing optional OpenXR migration/package-sample warnings.

Brief desktop check passed: world initializes and moves before Start; Start hides the menu without replacing the world; a real simulated head-reticle dwell and a separate mouse/controller-trigger selection each water a garden and award 10 points; End restores the menu. The final check completed with 20 points and no runtime errors. Build-result.json and Basic-check.json contain the compact results. Logs and captures remain in the sibling tmp/build-logs folder.

Run Builds/Windows/Play Desktop.cmd or Play VR.cmd. Desktop left-click selects beneath the mouse cursor; right-drag or WASD/arrows turns the simulated head and its centre reticle.

No extended test suite was run. Appearance, audio preference, gameplay feel, sustained performance and physical VR behaviour remain for manual review.

The actual technician API is still awaited. SkyOperatorBridge provides a local command boundary. See the shared [operator controls](../../Operator-controls.md).
