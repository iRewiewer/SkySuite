# Original audio choices

All clips in Assets/Cloudreach/Audio/Resources are original procedural synthesis. They contain no downloaded samples, existing compositions, or field recordings. They can be shared across Cloudreach, Rainkeeper and Skyward.

| Resource name | Sound | Format |
|---|---|---|
| HarpGarden | Slow original pentatonic harp-like plucks with soft circular echoes | 36 s, stereo, 22.05 kHz, 16-bit PCM |
| ForestDawn | Filtered rustling air with sparse synthesized birdsong | 36 s, stereo, 22.05 kHz, 16-bit PCM |
| GentleStream | Continuous flowing-water noise and soft resonant burbles | 36 s, stereo, 22.05 kHz, 16-bit PCM |
| CloudreachWind | Quiet soft wind from the earlier prototype | 16 s, mono, 44.1 kHz, 16-bit PCM |

The three new loops are approximately 3.2 MB each. Noise is generated as a repeating period with filters settled across the boundary; note tails and echoes wrap into the same loop. They are designed for continuous playback without a fade-to-silence gap.

Load by name, for example Resources.Load<AudioClip>("HarpGarden"). Start with AudioSource Loop on, Spatial Blend 0, Pitch 1, Volume around **0.25** for the new choices and **0.08** for the older wind. Keep selection feedback on a separate AudioSource. Final mix and preference decisions belong to listening in the actual game/headset. Codec padding may affect looping, so preserve PCM/uncompressed loading if checking a seam.

Regenerate the new choices from the Rainkeeper folder.

    & 'G:\Blender\4.4\python\bin\python.exe' 'SourceArt\generate_suite_audio.py'

From Skyward, run `python ..\Rainkeeper\SourceArt\generate_suite_audio.py` using Python 3. The working directory selects whether the WAVs go into Rainkeeper or Skyward.

suite_audio_manifest.json records finite samples, peak/RMS levels, format, sample boundary steps, and file hashes. Checks are numerical only; the clips were not presented as real harp performances or natural field recordings.

The older wind is regenerated with generate_audio.py; its original numerical check is audio_validation.json.
