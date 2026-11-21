# Cloudreach validation

**Latest update (10 September, 0.2.0):** see [continuous-flight changes and checks](Cloud-stream-update.md). The baseline results below describe the initial 5 September build; update-specific evidence is retained separately under `Evidence/cloud-stream-0.2/`.

Project baseline: **5 September 2026**, Unity **6000.3.5f2**, Windows 64-bit PC VR target. The table distinguishes source implementation, desktop checks, player checks, Blender asset checks, and physical headset checks. Update a status only after recording evidence from the relevant run.

`PENDING` means the project check has not yet been completed. `UNTESTED` marks physical/runtime observations not performed. `PASSED`, `PASSED WITH WARNINGS`, and `FAILED` require a result and evidence note.

| Area | Status | Evidence / remaining check |
|---|---|---|
| Unity packages and script compilation | PASSED | `Logs/command-scene.log`: packages imported, scene builder executed, batch process exited 0; subsequent 12-test suite and desktop smoke ran |
| Main scene/reference assembly | PASSED | `Logs/command-scene.log`: `CLOUDREACH_SCENE_CREATED Assets/Cloudreach/Scenes/Cloudreach.unity`; `Logs/art-diagnostics.json` records imported model/prefab/collider bounds and lying camera pose |
| Play Mode startup and rendered scene | PASSED | Latest `TestResults/Smoke/01-ready.png`, `02-playing.png`, `03-results.png`, and `profile-Seated.png` viewed; lying startup, cloud/panel presentation, results, and seated scenery inspected |
| Core EditMode tests | PASSED | `TestResults/editmode.xml`: 12/12 passed, 0 failed/skipped; 2026-09-05 05:04:42 UTC; duration 0.4856273 s |
| Full calibration and settings snapshots | PASSED | EditMode tests cover full-pose calibration, copied settings/calibration, zone signs, and invalid envelope intersections; smoke verifies anchor stability while moving the simulated head |
| Trigger/dwell and lifecycle boundaries | PASSED | Core tests plus real InputSystem/physics smoke cover trigger/dwell, expiration, hover/lifetime/deadline precedence, cancellation, and unchanged finalized results |
| Core statistics and export generation | PASSED | EditMode tests cover 6 selected / 2 expired / 3 cancelled = 75%, null timings, bounded telemetry, nullable-pose serialization, escaping, and invariant formatting; smoke exports session files |
| Independent generated-report data agreement | PASSED | `TestResults/report-verification.json`: all 10 reports agree across JSON, CSV and parsed HTML source; main run has 2 selected, 2 expired, 1 cancelled, 50% accuracy, 1 trigger, 1 dwell, 9 s, 178 pose samples, 0 drops |
| HTML report browser appearance | PENDING | Available browser tooling blocked local file-URL preview; no visual HTML browser QA is claimed |
| Desktop end-to-end smoke | PASSED | `TestResults/Smoke/smoke-result.json`: `Passed: true`, empty `Failures`, completed 2026-09-05 05:04:01.4417077 UTC; virtual InputSystem mouse/physics, trigger/dwell, expiry, cancellation/freeze, export, stable anchor, all profiles. Editor warning retained below |
| All posture/difficulty combinations | PASSED | Latest smoke exercised all nine combinations and successive fresh sessions; profile screenshots retained under `TestResults/Smoke/` |
| Windows player build | PASSED WITH WARNINGS | `Logs/windows-build-summary.json`: Succeeded, 0 errors, 3 warnings, 99,665,609 bytes, 140.43 s; executable and companion files in `Builds/Windows/` |
| Independent Windows desktop startup | PASSED | Standalone `--desktop --cloudreach-smoke` exited 0; `Builds/Windows/TestResults/Smoke/smoke-result.json` passed with empty failure/warning arrays at 2026-09-05 05:08:58.6723015 UTC; gameplay/results renders inspected; `Logs/player-smoke.log` retained |
| OpenXR project validation | PASSED WITH WARNINGS | `Logs/openxr-validation.json`, 2026-09-05 05:05:38.7805096 UTC: 0 errors, 2 optional migration warnings; Windows OpenXR loader and four controller profiles configured. This checks project settings only |
| Blender source and FBX exports | PASSED | Blender 4.4.3 created four editable/source assets and FBXs; `SourceArt/validation.json` records successful geometry/dimension/name/material-slot reimports |
| Blender preview appearance | PASSED | `SourceArt/Cloudreach-asset-preview.png` rendered and visually inspected; spacing corrected; confirms asset appearance only |
| Unity model imports/materials/scale | PASSED | `Logs/art-diagnostics.json` confirms expected meter dimensions for all four imports, normalized 1 m target prefab/collider, and furniture collider placement; rendered scene captures reviewed |
| Original ambient audio generation | PASSED | `SourceArt/audio_validation.json`: 16 s mono PCM, finite samples, 0 clipping, peak 0.120, negligible DC, boundary step 0.000305 vs ordinary adjacent-step p99 0.006592; generator/source in `SourceArt/AUDIO.md`. Numerical checks only; no listening/mix test claimed |
| Quest 2 + SteamVR | UNTESTED | Required physical route: startup, actual aim ray, bindings, tracking, one-controller selection, calibration, and UI readability |
| Quest 2 + Meta PC OpenXR runtime | UNTESTED | Additional physical route; same executable, separately recorded active runtime and connection method |
| Physical tracking-loss/origin handling | UNTESTED | Verify controller gaps close hover; head loss/focus loss/origin changes interrupt and require a new calibration |
| Lying, seated, and standing wearer observations | UNTESTED | Record actual wearer observations for reach, visibility, scale, resting direction, and unwanted camera/world motion |
| Sustained VR performance | UNTESTED | Establish target below, then measure CPU/GPU frame time and dropped/reprojected frames with maximum supported targets and telemetry |

## Run evidence

These results refer to the recorded editor and standalone Windows desktop runs. Physical runtime validation remains separate.

Copies of the final machine-readable results and player hashes are retained in `Documentation/Evidence/`, independently of the ignored build/log directories. `Documentation/ExampleSession/` contains the verified synthetic main-session report and raw files.

| Field | Recorded value |
|---|---|
| Date/time and build identifier | 2026-09-05; Cloudreach 0.1.0; editor smoke 05:04:01 UTC, EditMode tests 05:04:42 UTC, OpenXR settings 05:05:38 UTC, standalone player smoke 05:08:58 UTC |
| Unity/package versions | Unity 6000.3.5f2; exact packages in README and package lock |
| Editor compile/core-test evidence | `Logs/command-scene.log`, `Logs/art-diagnostics.json`, `TestResults/editmode.xml` (12/12) |
| Desktop smoke result/screenshots | `TestResults/Smoke/smoke-result.json`; `01-ready.png`, `02-playing.png`, `03-results.png`, `profile-LyingDown.png`, `profile-Seated.png`, `profile-Standing.png` |
| Player build result and launch evidence | `Logs/windows-build-summary.json`, `Logs/command-build.log`, `Logs/player-smoke.log`, `Builds/Windows/TestResults/Smoke/` |
| Example report directory | `TestResults/Smoke/Reports/20260905_050346_2cde35d49ad14b198071c97b7bc981ed/`; includes `session.json`, `clouds.csv`, `report.html` from desktop simulation |
| Remaining checks | Visual HTML QA, audio listening/mix review, and all physical headset/performance observations |

## Recorded editor/runtime observations

- The successful smoke run retained one `EditorWarnings` entry: an `ArgumentOutOfRangeException` from **`UnityEditor.Search.SearchDatabase`** during editor search indexing. Its stack is in `Logs/command-smoke.log` and does not identify Cloudreach gameplay code as the exception source. The smoke's gameplay `Failures` list is empty; the editor warning is preserved rather than omitted from evidence.
- Startup in this environment logged **`XR_ERROR_RUNTIME_UNAVAILABLE`** at `xrCreateInstance`, followed by failed OpenXR subsystem initialization. The smoke explicitly used `DesktopSimulation`. This is evidence of an unavailable active runtime during that run, and does not demonstrate Quest 2, SteamVR, or Meta PC runtime operation.
- OpenXR's two remaining warnings are optional migrations to **InputSystem.XR.PoseControl** and **StickControl** thumbstick controls. Both are recorded as nonblocking in `Logs/openxr-validation.json`. Required configuration checks returned zero errors.
- The build additionally logged XRI's missing optional `Assets/Samples` package-cache warning. Cloudreach uses its own rig and does not depend on imported XRI sample scenes. The build succeeded, and the independent player smoke passed all gameplay checks.
- Browser tooling blocked the local `file:` report preview. Report generation and serialization have test evidence; the HTML's visual layout still needs a browser inspection.

## Physical runtime record

Complete a separate record for SteamVR and Meta PC OpenXR. Preserve `UNTESTED` where no actual headset run occurred.

| Field | SteamVR | Meta PC OpenXR |
|---|---|---|
| Date; player build/version | Untested | Untested |
| PC CPU/GPU/RAM and OS | Unrecorded | Unrecorded |
| Headset and controllers | Quest 2 intended; untested | Quest 2 intended; untested |
| Connection method | Unrecorded | Unrecorded |
| Active runtime name/version | Unrecorded | Unrecorded |
| Refresh rate; render resolution | Unrecorded | Unrecorded |
| Hand, posture, difficulty, selection mode | Unrecorded | Unrecorded |
| Startup, head/controller/aim tracking | Untested | Untested |
| Trigger, dwell, UI, stable full-pose calibration | Untested | Untested |
| Tracking interruption and tracking-origin change | Untested | Untested |
| Wearer observations | Untested | Untested |
| Evidence files and issues | None yet | None yet |

Before declaring performance passed, record the chosen headset refresh rate, a frame-time budget corresponding to that rate, target count, telemetry rate/cap, run duration, and permitted dropped/reprojected-frame threshold. Then measure CPU and GPU frame times and sustained dropped/reprojected frames on that actual PC/runtime/headset configuration.

## Scope notes

Cloudreach is a university prototype. Exercise instructions may ask for arm/forearm movement; the game does not mechanically enforce displacement. Controller pose telemetry is raw task data. There is no pause/resume flow: end a session, then calibrate and start a new one. Optional target drift and the short noninteractive exit effect require rechecking after any material behavior change.

Blender validation establishes the source/export artifacts. Desktop simulation establishes only the checks that actually ran in simulation. Physical headset behavior, wearer observations, and VR performance remain separate acceptance items.
