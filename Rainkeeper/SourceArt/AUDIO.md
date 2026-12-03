# Rainkeeper and Skyward music

Both games use the [shared SkySuite soundtrack](../../Cloudreach/SourceArt/AUDIO.md)
from `Assets/SkySuite/Audio/Resources`. Each game includes author credits under
`Assets/StreamingAssets/Audio Credits.txt`.

Run `python SourceArt/generate_suite_audio.py` from Rainkeeper to regenerate
Harp Garden. Run `python ../Rainkeeper/SourceArt/generate_suite_audio.py` from
Skyward to write into Skyward's audio folder. Either command accepts
`--licensed-sources` with the original MP3 directory to rebuild the two licensed
loops. See the shared guide for the source pages and filenames.
