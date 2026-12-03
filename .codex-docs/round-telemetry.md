# SkySuite round telemetry

Select the game in the launcher and click **Open reports folder**. It works
with the game closed. The Windows players keep their files under
`%USERPROFILE%\AppData\LocalLow\TRAVEE Prototypes\<Game>\Sessions` in the
default profile layout. Windows can redirect the LocalLow folder. Each round
uses a UTC timestamp and a generated session ID as its folder name.

| File | Use |
| --- | --- |
| `round.jsonl` | Ordered journal written throughout play. Each line is one JSON record. |
| `session.json` | Full summary, including the prior report fields and the journal's status. |
| `report.html` | Human-readable summary with links to the detailed files. |

The journal flushes approximately once per second. After an unexpected process
exit, keep the original and export its valid prefix. The last line can be
partial, and the last buffered events can be absent. A missing `round_end` means
the end reason and final score are unknown. Sequence gaps and the footer's
`DroppedRecords` identify overflows. An incomplete journal can still provide
observed events, but success rates and full-round summaries may be biased.
A journal ending normally can still have gaps. Older reports remain readable
and stay in their original directories. The exporter uses version 1 journals.

## What is recorded

The earlier report already saved a round ID, operator settings, calibration,
duration, selections, game events, and optional device poses. The new journal
records these during play and adds independent clocks, device status,
eligibility denominators, and unsuccessful or interrupted input.

**Master control** allows live settings edits without starting a new round.
`MasterControlChanged` records when the operator toggles the mode during
play or a pause. `SettingsChanged` records the settings before and after
each applied edit using the current round clock. The round header and
`session.json` keep the starting settings, with subsequent changes in
their event streams. Use these events to identify changes in exposure,
input method, or timing when comparing rounds.

**Reset scene** saves a playing or paused round with end reason
`SceneReset` before reloading the scene. The report remains accessible
through **Open last report** once the game is Ready again.

| Data | What it measures |
| --- | --- |
| Round configuration | Game, application and Unity versions, scene, posture, control mode and side, difficulty, time limit, dwell time, per-game settings, camera configuration, and desktop simulation or OpenXR runtime. |
| Timing | UTC start/end, elapsed active play, paused time, wall time, and a persistent game-world clock. World time can continue when play is paused. |
| Input and tracking | Periodic device connection and tracking states, pointer source, frame-duration and tracked-time summaries, trigger attempts and outcomes, and dwell acquisition, completion, or interruption. |
| Opportunities and selections | Eligibility opens and closes, input modes, target position and context, selection method, latency from eligibility, outcome, and pause/end censoring. |
| Motion when enabled | Approximately 20 Hz active-play samples of available headset/controller poses, aim ray, rig and calibrated world frame, and target positions. The achieved frequency depends on frame rate and load. Missing tracking yields null pose fields. |

Cloudreach records each passing target's cloud model, width, and route.
Each color mark records its level, earned points, and whether it repeats an
earlier mark on the same pass. `CloudreachMarkReady` records readiness after
five seconds of active play. Count distinct target IDs within a round for
unique clouds marked and use the selection records to count repeat marks.
Its `CloudreachRestViewEntered` event measures when an unmarked cloud
enters a fixed cone around the calibrated resting direction. The gap
between entries uses world time. Use the paced-pass flag to distinguish
staggered arrivals from crossings by wide-sky clouds. Inspect pause
and settings changes before comparing gaps. The cone is a consistent
measurement region across rounds, and actual headset view and occlusion
can differ.
Rainkeeper records the garden state at the start and at the end, before the
gardens reset. It also logs qualifying watering windows, failed timing attempts,
and watering outcomes. The window ends at the garden centre. Per cloud records
express the window width and time to that cutoff, with negative offsets
indicating clouds that are still approaching. A rain cloud is credited at selection, then
moves over the garden for the rainfall at a fixed approach speed. Round settings
record that speed and each selection records its planned approach duration.
Other clouds can pass that garden during
this time. The report identifies trigger attempts made while the garden is busy
and censors any competing opportunity that was already open.
Skyward records chosen bird hiding spots and their tier, collection events, and
platform transitions. The round context captures the settings that affect
those events.

An opportunity is a target that the game would accept under the active input
rules. Headset direction, occlusion, distance, and whether the player noticed a
target affect whether they could act on it. An opportunity may open again after
pause, a timing change, or a new cloud pass. A close marked `Censored` flags
interrupted exposure. Desktop samples are simulated. Device movement and
head pointing describe interactions with the game. Eye movement, anatomical
range of motion, and changes in everyday function require their own measures.

The launcher's per-game **Record headset and controller motion** setting
starts off. Turn it on before starting a round when the protocol calls for
raw samples. It covers continuous pose samples and the calibration snapshot's
raw headset pose. The other events, tracking states, game-world geometry and
calibrated frame still appear with recording disabled. The calibration frame
is derived from the resting head position and orientation.

Use an optional pseudonymous **Participant code** such as `P014` to link
rounds from the same person across games. The launcher retains the value
until closed, including when switching games. The code is shared with the
game over the local control connection when you use **Apply settings** or
**Start round** in the launcher. Round logs retain the code applied at the
start. It stays out of launcher preferences. Clear it or enter a new code
before starting the next person's round from the launcher. Use up to 32 letters,
numbers, hyphens, or underscores. Blank codes cannot identify repeated
rounds from the same player.

Keep the reports and their UTC timestamps and any raw motion in approved
storage. Keep identity linkage, consent, and clinical assessments in the
approved study system. [Thesis study plan](thesis-study.md)

## Export for analysis

Run from the repository root with Python 3:

```powershell
python .\Tools\Export-RoundLogs.py --output-dir 'C:\Study\csv-export' 'C:\Study\round-logs'
```

Supply any combination of round files and parent folders. The tool searches
folders recursively and writes `rounds.csv`, `opportunities.csv`, and
`selections.csv` without replacing existing CSVs. Use `SessionId` and
`OpportunityId` together to link a selection to its opportunity. Some
selections can have no associated opportunity record. Keep the original
journals for event, motion, and tracking analysis. Read the status columns
before filtering or calculating rates, and separate engineering tests and
familiarization rounds from study rounds.
