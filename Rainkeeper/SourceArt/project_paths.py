"""Choose the Unity project from the directory where the art tool was started."""

from pathlib import Path


SOURCE = Path(__file__).resolve().parent
PROJECT = Path.cwd().resolve()
if PROJECT not in (SOURCE.parent, SOURCE.parents[1] / "Skyward"):
    raise SystemExit("Run this tool from the Rainkeeper or Skyward project folder.")
