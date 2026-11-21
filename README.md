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

The launcher discovers game builds at `<Game>\Builds\Windows\<Game>.exe` in this repo. You can also choose a game executable with **Browse**. The launcher uses that choice while the path remains valid. Keep the entire Unity build folder together, including `UnityPlayer.dll` and the corresponding `<Game>_Data` directory. See the [operator controls guide](Operator-controls.md) for session controls and the local command interface.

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

## Edit the scenes

Place prefabs from `Assets/<Game>/Prefabs` into the main scene. Move the **OpenXR origin** to position the player. The top of **Player Preview (top = head)** marks the default head height, and the cylinder disappears in Play Mode.

The games create interactive targets and session UI at runtime. Rainkeeper's garden centres control where rain and plant growth appear. Skyward's **Bird Spawns** let you line up gameplay birds with placed perches.

See the world-building guides for [Cloudreach](Cloudreach/Assets/Cloudreach/World-building.md), [Rainkeeper](Rainkeeper/Documentation/World-building.md), and [Skyward](Skyward/Documentation/World-building.md).

## Repository contents

Each Unity project includes its `Assets`, `Packages`, and `ProjectSettings`, plus project-specific tools and documentation. Cloudreach has its own [art sources](Cloudreach/SourceArt/README.md). Rainkeeper and Skyward share [one set of art sources and generators](Rainkeeper/SourceArt/README.md). Unity caches, launcher outputs, Windows game builds, and local scratch files are ignored by Git.

See [LICENSE](LICENSE) for the GNU Affero General Public License v3.0.
