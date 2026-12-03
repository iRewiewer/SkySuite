"""Choose the Unity project from the directory where the art tool was started."""

from pathlib import Path


SOURCE = Path(__file__).resolve().parent
PROJECT = Path.cwd().resolve()
if PROJECT not in (SOURCE.parent, SOURCE.parents[1] / "Skyward"):
    raise SystemExit("Run this tool from the Rainkeeper or Skyward project folder.")

ASSET_ROOT = PROJECT / "Assets" / "SkySuite"
MODEL_ASSETS = ASSET_ROOT / "Art" / "Models"
AUDIO_RESOURCES = ASSET_ROOT / "Audio" / "Resources"
