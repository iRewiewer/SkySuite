# SkySuite

SkySuite is a collection of three Unity games for OpenXR, with a Windows launcher for desktop previews, headset sessions, and session controls.

| Project | Gameplay | Main scene within the Unity project |
| --- | --- | --- |
| `Cloudreach/` | Mark passing clouds using head dwell or the controller trigger. | `Assets/Cloudreach/Scenes/Cloudreach.unity` |
| `Rainkeeper/` | Select clouds above gardens to water the plants and watch them grow. | `Assets/Rainkeeper/Scenes/Rainkeeper.unity` |
| `Skyward/` | Find the birds on each tier to advance to the next height. | `Assets/Skyward/Scenes/Skyward.unity` |
| `SkySuiteLauncher/` | Select a game, configure a session, and launch it in desktop or VR mode. | Windows Forms app |

## Run on Windows

If the launcher has already been built, double-click [Run.bat](Run.bat). It opens `SkySuiteLauncher\dist\SkySuite Launcher.exe`.

For a fresh checkout, install the .NET 10 SDK version pinned in [global.json](SkySuiteLauncher/global.json), then run this from the repo root in PowerShell.

```powershell
.\SkySuiteLauncher\Build-Launcher.ps1
```

The script publishes the self-contained Windows x64 launcher and runs its core and UI self-tests. Close the launcher before republishing to `dist`. If the executable is locked, the build script prints the separate output path it used.

The launcher discovers game builds at `<Game>\Builds\Windows\<Game>.exe` in this repo. You can also choose a game executable with **Browse**. The launcher uses that choice while the path remains valid. Keep the entire Unity build folder together, including `UnityPlayer.dll` and the corresponding `<Game>_Data` directory.

## Build the games

Open each game folder as a separate project in Unity Hub using **Unity 6000.3.5f2** with Windows Build Support. Open and save its main scene, then use the game's build command in Unity.

- **Cloudreach → Persistent world → Build Windows**
- **Rainkeeper → Build Windows player**
- **Skyward → Build Windows player**

Each game also has a `Tools\Build-Game.ps1` script for batch builds. Pass `-UnityEditor` with the path to your installed Unity editor. This command builds Cloudreach from the repo root.

```powershell
.\Cloudreach\Tools\Build-Game.ps1 -Task Build -UnityEditor 'C:\Program Files\Unity\Hub\Editor\6000.3.5f2\Editor\Unity.exe'
```

Select **Desktop preview** in the launcher to test without a headset. For VR, connect your headset and make sure its OpenXR runtime is active before launching.

Use **Round duration (seconds)** to set the time limit for any game. Turn off
**Round time limit** for an untimed round. The launcher and session report still
show elapsed time. Use **Stop round** to finish an untimed round, or complete
the collection in Skyward.

The player's time cloud is hidden by default. Turn on **Show player timer**
to see a countdown in timed rounds or elapsed time in untimed rounds.
Cloudreach's **Show player score** is a separate setting.

Use **Reset scene** beside **Stop round** to reload the current game's
scene in the same window and return to Ready. If a round is playing or
paused, the game saves it first. The reset keeps the applied settings
and keeps the last report available in the launcher.

Turn on **Master control** to edit game settings while a round is playing or
paused. Choose **Apply settings** to send the changes. Participant code,
motion recording, posture, and calibration stay fixed until the round
ends. The game records applied changes in the round log.

Cloudreach defaults to 64 clouds, random speeds from **0.50 to 1.00 m/s**,
spawn boxes enabled, and facing the player disabled.
In Cloudreach, **Staggered cloud arrivals** sends extra moving clouds
through the resting view at intervals when no spawn boxes are present.
Turn it off to use the original wide-sky routes.

The launcher accepts higher values for round duration, dwell time, cloud
speed and size, garden spacing, and platform speed. Cloudreach's cloud
density setting goes up to 512. Rainkeeper allows up to 128 sky clouds per
altitude or spawn box, with a scene-wide ambient budget for densities above 12.

The **Soundscape** setting includes Harp Garden and two music loops by Kevin
MacLeod. See the [soundtrack and credits](Cloudreach/SourceArt/AUDIO.md).

## Round reports

Select a game and click **Open reports folder** in the launcher. Every round
writes its own `round.jsonl` as you play. A normally ended round also saves
`report.html` and `session.json` in the same folder. **Open last report**
opens the latest completed report from the connected game.

Use **Record headset and controller motion** to include raw device samples
in later rounds for the selected game. The setting starts off. Older players
may require an updated build before they can start with motion recording off.

Enter a **Participant code** to link rounds across games. Use a study code
such as `P014` and leave it blank for an unlinked round. The launcher clears
the field when closed. Finished and interrupted round logs retain the code
in use when the round started.

Use [the round log exporter](Tools/Export-RoundLogs.py) to export completed or
interrupted round journals to CSV. Run `python .\Tools\Export-RoundLogs.py --help`
for the available options.

## Edit the scenes

Find placeable prefabs by category under `Assets/<Game>/Prefabs/WorldBuilding`. **Assemblies** contains groups of pieces, **Layouts** contains full environments, and **Support** contains the materials, meshes, textures, and terrain data they use.

Place one or more **Cloud Spawn Box** prefabs from **WorldBuilding → Clouds**
to author where moving clouds pass. Set the entry direction in the launcher.
Turn on **Use cloud spawn boxes** to use the boxes placed in the scene.

The main scenes already have a bed in Cloudreach and a chair in Rainkeeper and Skyward. Select the furniture under **OpenXR origin** to adjust its pose. Move the **OpenXR origin** to move the player and the furniture together. The **Main Camera** under **Tracking Space** marks the default head position.

The games create interactive targets and session UI at runtime. Rainkeeper's garden centres control where rain and plant growth appear. Skyward uses **Bird Spawn Points** to place birds and **Level Destinations** to set where the lookout island travels. Set **Platform speed (×)** in the launcher to change the travel speed.

See the world-building guides for [Cloudreach](Cloudreach/Assets/Cloudreach/World-building.md), [Rainkeeper](Rainkeeper/Documentation/World-building.md), and [Skyward](Skyward/Documentation/World-building.md).

Windows builds combine selected static scenery and use shorter shadows.

## Repository contents

Each Unity project includes its `Assets`, `Packages`, and `ProjectSettings`, plus project-specific tools and documentation. Cloudreach has its own [art sources](Cloudreach/SourceArt/README.md). Rainkeeper and Skyward share [one set of art sources and generators](Rainkeeper/SourceArt/README.md). Unity caches, launcher outputs, Windows game builds, and local scratch files are ignored by Git.

See [LICENSE](LICENSE) for the GNU Affero General Public License v3.0.
