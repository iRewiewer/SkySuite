# Desktop launcher command boundary

Open [Run.bat](Run.bat) to start the Windows launcher at `SkySuiteLauncher/dist/SkySuite Launcher.exe`. Choose a game and VR or desktop mode, edit the settings, then select **Launch game**. Select **Start round** when you are ready to apply your settings and start scoring. **Stop round** returns the game to the menu for another round.

The launcher communicates locally with `SkyOperatorBridge` on Unity's main thread through a unique Windows named pipe. It starts the game with `--skysuite-pipe SkySuite-<random-id>` and `--skysuite-config <absolute-json-path>`, plus `--desktop` for preview. There is no HTTP service or TRAVEE server dependency.

## Session commands

Each pipe connection carries one UTF-8 JSON request line and receives one JSON response line. Supported command names are `state`, `configure`, `start`, `pause`, `resume`, `end`, `calibrate`, and `quit`.

```json
{"command":"configure","durationSeconds":180,"dwellSeconds":1.5,"difficulty":0,"inputMode":2,"leftController":false,"posture":"Seated","audioChoice":0,"audioVolume":0.28}
```

The launch file contains the same setting fields without `command`. Values are validated before any setting is changed. Omitted values retain their current defaults. Initial settings apply before calibration and world creation. Cloudreach requires posture `LyingDown`; Rainkeeper and Skyward support `Seated` or `Standing`. Only Skyward accepts `ascentEnabled`.

| Setting | Allowed values |
|---|---|
| durationSeconds | 10-1800 |
| dwellSeconds | Cloudreach: 0.5-5; Rainkeeper/Skyward: 1-2 |
| difficulty | Rainkeeper and Skyward use 0 Easy, 1 Medium, or 2 Hard. Cloudreach uses 0. |
| inputMode | 0 Controller trigger, 1 Head dwell, 2 Both |
| leftController | Boolean |
| audioChoice | 0 Harp garden, 1 Forest dawn, 2 Gentle stream, 3 Soft wind, 4 Silence |
| audioVolume | 0-1 |
| ascentEnabled | Boolean, Skyward only |
| showConfigurationDebug | Boolean, default false; read-only menu panel before/between rounds |

Configuration and calibration are available only after world initialization and between rounds, in Ready or Results with report saving complete. Playing and Paused both reject configuration, including audio changes. Start and Resume require valid headset tracking in VR. Pause freezes scoring and active duration; ambient scenery continues, and Skyward ascent pauses. Repeated Start does not rebuild the world.

`end` finalizes an active/paused round. `quit` finalizes and waits briefly for report saving before exiting. Invalid commands or invalid state return `{"ok":false,"error":"..."}`. Successful replies include the actual session state, readiness/finalization flags, allowed controls, selected settings, score/timing, notice, and last HTML report path. Poll with `{"command":"state"}`.

## Cloudreach controls

Only Cloudreach accepts these additional fields. They are applied before world creation or between rounds; Playing and Paused reject changes.

| Field | Values |
|---|---|
| cloudSpeed | 0.02-1 metres/second; default 0.12 |
| cloudSize | 0.4-2.5 times normal size; default 1 |
| cloudCount | 4-48 circulating clouds; default 16 |
| cloudTint | #RRGGBB; default #F5F6E8 |
| cloudDirection | Both, FromLeft, FromRight, FromTop, FromBottom |
| showPlayerScore | Boolean; default true |

Cloud density means the number of circulating clouds. Speed is explicit and replaces the former Cloudreach difficulty speed multiplier. Size, tint and direction update existing clouds between rounds; count changes add/remove only the needed clouds. Surviving clouds keep their marks and identifiers. Marked clouds retain their mint tint and acknowledgement marker. Directions refer to the calibrated resting-view sky plane.

The launcher labels dwellSeconds as Mark time (head dwell) for Cloudreach. Controller trigger marks immediately; the separate 1.5-second menu dwell is unchanged. The optional player score is displayed only during an active or paused round.

## Headset presentation

Only a compact Ready/Paused/Session complete panel remains: Start or Resume, End session while paused, and Exit game. Configuration controls, report paths and technical notices live in the launcher. The optional Show configuration debug panel checkbox adds a read-only display of applied settings in Ready/Results only; it is hidden during Playing/Paused. A/X or Space toggles start/pause/resume; P toggles pause/resume; Esc or grip plus B/Y ends the session. C remains a between-round calibration shortcut. Controller and head reticles follow the selected gameplay mode; both can operate the compact menu.

## Records and future integration

Schema 2.0 local JSON and HTML reports remain under `Application.persistentDataPath/Sessions`. Their version is the game's report schema, not TRAVEE v2 compatibility. The launcher opens the last saved report. Settings and executable choices are remembered under `%LOCALAPPDATA%/SkySuiteLauncher`.

The external TRAVEE v2 contract is still awaited. This local launcher connection can be replaced or adapted once the actual host interface is available.
