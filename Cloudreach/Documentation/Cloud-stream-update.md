# Continuous cloud flights — 0.2.0

Updated 10 September 2026 following desktop play feedback.

Cloud arrivals now follow a timer, independent of selections. Easy schedules one every 4 seconds with up to 4 approaching/selectable clouds; Medium uses 3.2 seconds / 5 clouds; Hard uses 2.4 seconds / 6 clouds. Capacity skips arrivals rather than building up a burst.

Each cloud travels from a distant side of the calibrated view, through an enabled exercise zone, then away toward the opposite side. Floating island/mountain scenery frames the distant routes; the old static decorative clouds have been removed. Scenery and routes stay fixed after calibration, including when lying down.

- Approach: 3 seconds, noninteractive and outside scoring.
- Selectable flight: 12/10/8 seconds by difficulty; movement stays inside the resolved posture/difficulty zone and distance limits.
- Unselected departure: 3.5 seconds, noninteractive, continuing out of the initial view instead of disappearing in place.
- Selected clouds retain their short selection animation. At the session cutoff, active clouds are cancelled and the report freezes; approaching clouds never enter the accuracy denominator.

Schema 1.1 records `VisualSpawnTimestamp` separately from `SpawnTimestamp` (entry into the selectable exercise area). Selection timing excludes the scenic approach. JSON/CSV retain the planned approach, selectable-flight and departure endpoints/durations. `CloudApproachStarted` events also identify approaches that never entered the exercise area. The existing `DriftDirection` is the route's overall chord direction; timestamped active-target poses provide observed positions.

Validation: **15/15 core tests passed**. The Editor smoke passed overlapping arrivals and moving clouds in all nine profile combinations. The rebuilt **standalone player passed** the expanded checks for noninteractive approaches, overlapping moving clouds, trigger/dwell, fly-out after expiry, cutoff cancellation, frozen results, and report export (10 September, 11:38:27 UTC). Build: zero errors, three existing package/configuration warnings. Evidence is retained in `Evidence/cloud-stream-0.2/`.

The standalone report check confirmed matching JSON/CSV outcomes and flight metadata: 2 selected, 1 expired, 1 cancelled, 66.67% accuracy; one trigger and one dwell selection. Approaches are recorded separately from selectable entry. Desktop captures of the approach, overlapping clouds, and scenery were visually inspected.

Physical Quest/SteamVR/Meta operation and headset comfort remain untested. Run `Builds/Windows/Play Desktop.cmd` to try the updated Windows build. Open the existing main scene in Unity to use the source version; scene regeneration is unnecessary.
