"""Regenerate the shared audio loops from Rainkeeper or Skyward."""

from pathlib import Path
from runpy import run_path


SOURCE = Path(__file__).resolve().parent
OUTPUT = run_path(str(SOURCE / 'project_paths.py'))['AUDIO_RESOURCES']
SHARED_GENERATOR = SOURCE.parents[1] / 'Cloudreach' / 'SourceArt' / 'generate_suite_audio.py'


if __name__ == '__main__':
    generator = run_path(str(SHARED_GENERATOR))
    generator['generate_suite'](OUTPUT, SOURCE / 'suite_audio_manifest.json', generator['source_directory']())
