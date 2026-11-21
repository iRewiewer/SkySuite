# Cloudreach legacy demo

For the current playable scene and prefab library, see [Cloudreach world building](../Assets/Cloudreach/World-building.md). The workflows below cover the older prototype in its separate demo scene.

A Unity PC VR university prototype: point at clouds from a comfortable resting view, select with one controller's trigger or dwell, and export a local session record. **Lying down is the primary mode**; seated and standing profiles are also provided. Medical staff can give the intended forearm/arm movement instructions. The game accepts valid pointing selections without enforcing controller displacement or measuring anatomical arm motion.

## Open and run

1. Open this folder in **Unity 6000.3.5f2**. Let the pinned packages import and the scripts compile.
2. Use **Cloudreach → Legacy demo → Create scene** to generate `Assets/Cloudreach/Scenes/Cloudreach Legacy Demo.unity` and its assets.
3. For an explicit desktop test, select the `CloudreachInput` component on the XR origin and enable **Force Desktop**, then enter Play Mode. The Windows player's equivalent is `--desktop`.
4. Choose posture, difficulty, selection method, and hand on the session panel. Click **Calibrate & Begin**, or press **Space**. Start captures the current head position and full orientation. **C** updates the ready-state calibration between sessions.
5. Point at clouds and click, hold the pointer on a cloud for dwell selection, or use both. **Esc** ends the session. Results and report status appear on the panel.

Desktop lying-down simulation begins at 0.8 m height looking **70° upward**, so the initial view is mostly sky. It is not a missing environment. Use right mouse drag or the look keys to inspect the scene. Seated and standing simulate heights of 1.2 m and 1.65 m with more forward-facing views. Desktop movement changes a simulated camera only; XR head poses remain tracked.

The current verification status is in [`Documentation/VALIDATION.md`](Documentation/VALIDATION.md). Installation of the project and existence of its code are separate from passing Play Mode, player, and headset checks.

The initial 5 September build passed **12 core tests, Editor and standalone desktop scenarios, all nine posture/difficulty combinations, and report-data agreement**. See `Documentation/Cloud-stream-update.md` for the continuous-flight update and its checks. Retained evidence is in `Documentation/Evidence/`; a synthetic example report with its raw JSON and CSV is in `Documentation/ExampleSession/`. Physical headset checks remain untested.

## Windows player and OpenXR

Use **Cloudreach → Legacy demo → Build Windows player** to build the demo to `Builds/LegacyWindows/Cloudreach.exe`. A Windows 64-bit Unity build module is required. Keep the executable and its companion data/runtime files together.

After building, double-click **Play Desktop.cmd** in `Builds/LegacyWindows/` to try it without a headset.

Launch desktop simulation from PowerShell in the project folder:

```powershell
& '.\Builds\LegacyWindows\Cloudreach.exe' --desktop
```

For PC VR, connect the Quest 2 to the development PC and select the intended PC OpenXR runtime before launching the player without `--desktop`. **SteamVR is the required validation route**; the Meta/Oculus PC OpenXR runtime is the additional route. They are alternative active runtimes for the same Windows executable. Record the connection method and active runtime used for each test.

**Cloudreach → Configure Windows OpenXR** configures the Windows OpenXR loader, automatic startup, single-pass instanced rendering, and Oculus Touch, KHR Simple, Valve Index, and HTC Vive interaction profiles. Review **Project Settings → XR Plug-in Management → OpenXR** and resolve applicable project-validation errors before headset testing. Installing interaction profiles does not itself verify a physical headset/controller combination.

Input uses generic XR actions. The pointer prefers the controller's OpenXR aim pose and uses grip pose only when no aim controls exist. Only the configured controller selects targets. A failed XR loader startup uses explicitly labeled desktop simulation; a later tracking loss does not switch an active XR session into mouse control.

## Controls

| Action | Desktop / keyboard | Selected XR controller |
|---|---|---|
| Point | Move mouse | Aim controller |
| Trigger select / panel button | Left mouse button | Trigger/select |
| Dwell select | Keep pointer on a cloud | Keep aim on a cloud |
| Look around in simulation | Right mouse drag; WASD or arrow keys | Normal tracked head movement |
| Calibrate while idle | C | B on right / Y on left |
| Calibrate and start | Space; primary panel button | A on right / X on left; primary panel button |
| End current session | Esc; End Session panel button | Hold grip and press B/Y; End Session panel button |
| Open saved HTML report | O after the session finishes | Keyboard O |
| Retry export of finalized results | R | Keyboard R |
| Change posture, difficulty, input mode, hand | Idle panel buttons | Point and trigger; dwell when enabled |

Panel-button dwell is 1.6 seconds in Dwell or Both mode. Cloud dwell uses the resolved exercise threshold. Profile and hand changes take effect between sessions. There is **no pause/resume** control: end the current session and start a fresh one.

## Calibration, profiles, and session rules

Calibration copies the full head pose, including pitch and roll, into an independent session frame. Local **+Z is captured forward, +X captured right, +Y captured up**. Horizontal angles are positive rightward and vertical angles positive upward, in degrees. Positions are meters; rotations serialize as quaternion `x,y,z,w`. The effective anchor is `capturedPosition + capturedRotation * profileLocalOffset`.

Targets stay relative to this captured frame throughout the run; later head rotation or translation does not drag the frame. A lying-down upward view therefore places clouds above the player without rotating the bed, surrounding world, or tracked camera. Starting another session captures a new pose.

Reusable posture and difficulty ScriptableObjects live under `Assets/Cloudreach/Profiles/` once the scene has been generated. Posture supplies the permitted angles, distance range, enabled zones, local offset, and target multipliers. Easy/Medium/Hard request values within that envelope. Resolution applies manual overrides, intersects placement ranges and zones with posture limits, records adjustments, and rejects empty intersections. Requested, overridden, and resolved values are preserved in each report.

The nine zones are a 3 × 3 grid: Left/Center/Right crossed with Low/Mid/High in the calibrated view. Clouds approach from distant, noninteractive positions beside floating mountain scenery, then enter an enabled zone and slowly travel through it. After their selection window expires they fly away toward the opposite side, beyond the initial view. These scenic approach/departure paths can lie outside the posture envelope; **the selectable portion stays inside it**. Head movement does not move the calibrated scenery or routes.

Arrivals are scheduled independently of clicks: Easy every **4 s** (up to 4 approaching/selectable clouds), Medium every **3.2 s** (up to 5), Hard every **2.4 s** (up to 6). A full stream skips an arrival rather than accumulating a burst. The approach takes 3 s; a cloud's selectable lifetime remains 12/10/8 s by difficulty. `DriftSpeed` is the selectable flight's maximum speed in meters/second; paths can be slower to remain in their assigned zone for the full lifetime. Zero still permits a stationary exercise override. The noninteractive departure lasts 3.5 s. Old static decorative clouds have been removed so the moving clouds carry the activity.

Default sessions last **180 seconds**. Trigger, Dwell, and Both share the same target lifecycle. Leaving a cloud or losing valid tracking closes hover and resets continuous dwell. When trigger and dwell are eligible in the same interaction update, Trigger wins the single selection. Session deadline and lifetime checks take precedence over selection.

At the deadline, input/spawning/outcome changes stop; active targets become **Cancelled**, their hover intervals close at the cutoff, and statistics freeze. A short noninteractive visual exit may continue. Expired targets count as misses; cancelled targets do not:

```text
AccuracyPercent = 100 × Selected / (Selected + Expired)
MissedCount = Expired
FinalSpawnedCount = Selected + Expired + Cancelled
```

An empty selected-plus-expired denominator is JSON `null` and displayed as `N/A`. Six selected, two expired, and three cancelled therefore mean 75% accuracy. Per-zone accuracy uses the same denominator. Trigger and Dwell selection counts remain separate.

Controller/pointer tracking loss disables selection and closes current hover while the timer continues. Loss of meaningful head tracking, an XR tracking-origin change, or loss of application focus in XR ends the session; remaining targets are cancelled. Recalibrate before the next run. No recentering API, locomotion, or continuous camera/world rotation is used by gameplay.

## Telemetry and reports

The authoritative `CloudreachSession` record supplies outcomes, displayed statistics, and exports. Timing uses monotonic elapsed seconds; session metadata uses UTC. The recorded measures are:

- **TimeToSelection:** selected timestamp minus selectable-entry (`SpawnTimestamp`) timestamp, for selected targets.
- **TimeToFirstTarget:** first valid hover timestamp minus spawn timestamp, where acquisition occurred.
- **FirstTargetToSelection:** selection minus first hover, where both occurred.
- **CumulativeTargetingTime:** sum of valid hover intervals, including reacquisition.

These are task observations. Trigger and Dwell timing populations are distinguishable; dwell times include the configured dwell threshold. Missing events retain null values. Reports state the included timing populations and sample counts. `VisualSpawnTimestamp` records the earlier scenic spawn separately. Spawn-based timing begins when the cloud becomes selectable; approach time is excluded. Per-cloud flight endpoints and durations are exported in JSON and CSV. Approach events also retain clouds that never became selectable; these are excluded from accuracy and outcome counts.

Schema `1.1` stores session ID, optional anonymous participant code, metadata, runtime/build information, calibration, requested/resolved settings, cloud results, raw events, pose samples, and telemetry metadata. Event logging is independent of pose sampling. Pose capture requests **20 Hz** by default and stores actual timestamps; it captures the head and configured controller rather than anatomical joints or both hands. Each sample carries input source, side, tracking/connection validity, available poses, pointer origin/direction, hit information, dwell progress, trigger observation, active-target count, and target positions.

World-space poses use meters and quaternions; the calibration transform permits conversion to calibrated coordinates. Untracked poses are null. Desktop records explicitly identify `DesktopSimulation`; their usable synthetic-pose flags do not mean hardware tracking. Capture is bounded (default 20,000 pose samples); dropped samples/events are counted. Actual cadence can vary with frame scheduling. Inspect timestamps when analyzing data.

Runtime output goes to **`Application.persistentDataPath/Sessions/<UTC start>_<session ID>/`**, unless `CloudreachGame.ReportFolder` supplies another folder. After the scene builder applies the project identity, the usual Windows root is `%USERPROFILE%\AppData\LocalLow\Cloudreach University\Cloudreach\Sessions`. The completion panel says **Report saved locally**; press **O** to open the HTML report. Its full path is recorded in the Unity log following `CLOUDREACH_REPORT`. Each directory contains:

| File | Content |
|---|---|
| `session.json` | Full frozen record, raw events and pose samples, plus derived statistics |
| `clouds.csv` | One escaped, culture-independent row per selected, expired, or cancelled cloud |
| `report.html` | Self-contained report with summaries, Trigger/Dwell timings, zones, clouds, settings/calibration, and raw-file links |

There is no separate pose JSONL file in this implementation; raw poses are included in `session.json`. Writes run after finalization on a background task. If saving fails, the finalized in-memory results remain available for retry with **R**. Keep all three files together. Only an optional anonymous participant identifier such as `P001` is intended; reports stay local.

## Inspector configuration and code map

| Location | Main controls / responsibility |
|---|---|
| `CloudreachGame` | Session duration, posture, difficulty index, selection mode, auto-start, anonymous participant code, report folder, pose capture/rate/cap |
| `CloudreachGame` → Audio | Optional ambient clip override and ambient volume (default 0.08); packaged wind loop used when no clip override is assigned |
| `CloudreachGame` → Override Exercise | Target lifetime/scale, spawn delay, dwell duration, maximum active targets, optional drift |
| `CloudreachInput` | Left/right controller, Force Desktop, mouse/keyboard look sensitivity, simulated posture |
| Posture assets | Permitted angles/distances/zones, local offset, target multipliers |
| Difficulty assets | Requested envelope and exercise values |
| `Scripts/Core/` | Configuration resolution, calibration/session data, lifecycle, derived statistics |
| `Scripts/Gameplay/`, `Interaction/`, `UI/` | Scene loop, target visuals, input adapter, session panel |
| `Scripts/Reporting/`, `Diagnostics/` | JSON/CSV/HTML export and opt-in desktop smoke run |
| `Editor/`, `Tests/Editor/` | Scene/XR/build setup, smoke menu, focused core tests |

Important scene references are serialized: input rig/camera, HUD, independent spawn anchor, target prefab, profile arrays, and posture environments. Reuse the generated scene to avoid assembling those references manually.

## Verification

Open **Window → General → Test Runner** and run the Cloudreach **EditMode** tests. They cover full-pose calibration, zone transforms, settings resolution/copies, scoring, deadline precedence, late callbacks, continuous dwell, bounded telemetry, and export formatting.

**Cloudreach → Legacy demo → Run desktop smoke test** opens the demo scene, enables desktop simulation, and enters Play Mode for an automated scenario through the pointer, physics, session, and report paths. It exercises trigger, dwell, expiration, deadline cancellation, frozen results, stable calibration, and all posture/difficulty combinations. Evidence is written under `TestResults/Smoke/`. The built demo accepts the same opt-in scenario:

```powershell
& '.\Builds\LegacyWindows\Cloudreach.exe' --desktop --cloudreach-smoke
```

The smoke run uses synthetic inputs and short sessions, and writes screenshots, report samples, and `smoke-result.json`. It exits Play Mode or quits the player when finished. In the player, its `TestResults/Smoke/` directory is next to the executable. Inspect both the result file and rendered captures; a desktop pass does not establish headset comfort, bindings, or VR frame performance. Record those separately in the validation document.

The PowerShell helper [`Tools/Run-Unity.ps1`](Tools/Run-Unity.ps1) provides repeatable batch commands from the project folder. Close this project's interactive Unity Editor before starting a batch run:

```powershell
.\Tools\Run-Unity.ps1 -Task Tests
.\Tools\Run-Unity.ps1 -Task Scene
.\Tools\Run-Unity.ps1 -Task Smoke
.\Tools\Run-Unity.ps1 -Task Build
```

`Tests` runs the Cloudreach EditMode suite and writes `TestResults/editmode.xml`. `Scene` rebuilds and inspects the generated scene; preserve manual scene edits before running it. `Smoke` runs the desktop scenario with graphics enabled. `Build` writes the Windows player. Each command writes `Logs/command-<task>.log` and returns Unity's process exit code; inspect that log and the task's evidence files for the actual outcome.

The helper defaults to the installed editor at `G:\Unity Editors\Editor\6000.3.5f2\Editor\Unity.exe`. Supply `-UnityEditor` on another machine, for example:

```powershell
.\Tools\Run-Unity.ps1 -Task Tests -UnityEditor 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe'
```

## Versions and source art

`ProjectSettings/ProjectVersion.txt` pins Unity **6000.3.5f2** (`3fa8bc678cb0`). `Packages/manifest.json` pins the following package versions; retain `Packages/packages-lock.json` with the project:

| Package | Version |
|---|---|
| Input System | 1.17.0 |
| OpenXR | 1.16.1 |
| XR Plug-in Management | 4.5.3 |
| XR Interaction Toolkit | 3.3.1 |
| XR Core Utilities | 2.5.3 |
| Unity UI / TextMeshPro | 2.0.0 |
| Newtonsoft JSON | 3.2.2 |
| Unity Test Framework | 1.6.0 |

Four original Blender models are exported to `Assets/Cloudreach/Art/Models/`: cloud target, cloud bed, chair, and floating island. Editable source, the rendered preview, material names, dimensions, and FBX round-trip evidence are in [`SourceArt/README.md`](SourceArt/README.md). Regenerate with the installed Blender **4.4.3**:

```powershell
& 'G:\Blender\blender.exe' --background --python '.\SourceArt\generate_assets.py'
& 'G:\Blender\blender.exe' --background --python '.\SourceArt\verify_assets.py'
```

Regeneration overwrites generated source/model files. Preserve manual source changes first. Runtime target tinting and scene materials are Unity-side; the Blender preview is an asset overview, not evidence of the rendered VR scene.

The original seamless ambient wind WAV is `Assets/Cloudreach/Audio/Resources/CloudreachWind.wav`. It is a 16-second mono loop of gently filtered, slowly modulated noise, generated without external recordings. Unity loads it as a quiet separate looping sound; `CloudreachGame.AmbientClip` and `AmbientVolume` allow replacement or adjustment. [`SourceArt/AUDIO.md`](SourceArt/AUDIO.md) documents the generator and numerical loop/clipping checks. Those checks do not substitute for listening to the final headset mix.
