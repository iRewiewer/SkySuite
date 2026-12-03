# SkySuite music

The three games use the same offline soundscape choices. Saved soundscape slots
1 and 2 now play the two licensed tracks below.

| Soundscape | Resource | Loop length |
|---|---|---|
| Harp Garden | `HarpGarden` · original harp-like synthesis | 36 s |
| Kalimba Relaxation Music | `KalimbaRelaxation` · Kevin MacLeod | 68.8 s |
| Meditation Impromptu 01 | `MeditationImpromptu01` · Kevin MacLeod | 71.2 s |
| Soft Wind | `CloudreachWind` · original wind synthesis | 16 s |

[Kalimba Relaxation Music](https://incompetech.com/music/royalty-free/index.html?Search=Search&isrc=USUAN1900039)
and [Meditation Impromptu 01](https://www.incompetech.com/music/royalty-free/index.html?isrc=USUAN1100163)
are by Kevin MacLeod (incompetech.com), licensed under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/).
SkySuite uses excerpts, crossfades the loop seams, levels the audio, and
converts it to 16-bit stereo PCM at 22.05 kHz. Each game includes the credit
file under `<Game>_Data/StreamingAssets/Audio Credits.txt` in a Windows build.

### Reproduce the audio

The WAVs are in the Unity projects. A normal game build needs no audio download.
To regenerate Harp Garden, run `python SourceArt/generate_suite_audio.py` from
the Cloudreach project. The original wind uses `SourceArt/generate_audio.py`.

To rebuild the licensed loops, install FFmpeg and download the original MP3s
from the source pages above. Save them as `KalimbaRelaxation.mp3` and
`MeditationImpromptu01.mp3` in the same directory, then run:

```powershell
python SourceArt/generate_suite_audio.py --licensed-sources <directory>
```

The licensed-input option preserves the current Harp Garden WAV.
`suite_audio_manifest.json` records source hashes, excerpt ranges, output hashes,
peak and RMS levels, and sample steps at each loop boundary.
