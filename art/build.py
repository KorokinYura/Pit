"""Draws Pit's generated art: every set below, into Assets/_Pit/Art.

Usage: python3 -I art/build.py           writes the sprites and manifests that changed
       python3 -I art/build.py --check   writes nothing; lists what differs from Assets/_Pit/Art, exit code 1 if any does
Both list the PNGs and manifests no script draws, and exit with 1 if there are any.
Needs art/requirements.txt. How the art gets into the game: docs/architecture/art-pipeline.md.
"""
import argparse
import shutil
import sys
import tempfile
from fnmatch import fnmatch
from pathlib import Path

ROOT = Path(__file__).resolve().parent
ART = ROOT.parent / "Assets/_Pit/Art"
sys.path[:0] = [str(ROOT / folder) for folder in ("field", "village", "units", "ui")]
sys.dont_write_bytecode = True
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402
import cave_art  # noqa: E402
import enemies_art  # noqa: E402
import field_art  # noqa: E402
import fields_art  # noqa: E402
import forest_art  # noqa: E402
import hit_effects  # noqa: E402
import map_edges  # noqa: E402
import meadow  # noqa: E402
import outpost_art  # noqa: E402
import people_art  # noqa: E402
import projectiles  # noqa: E402
import spells  # noqa: E402
import ui_art  # noqa: E402
import village_art  # noqa: E402
import visual_pass  # noqa: E402
import water  # noqa: E402
import wind  # noqa: E402

SETS = (field_art, visual_pass, hit_effects, spells, map_edges, village_art, outpost_art, fields_art, forest_art, cave_art, people_art, enemies_art, projectiles, ui_art,
        wind, meadow, water)
# The first plain-color placeholders (Plan 03) and the zone painter's tiles: drawn once, no script.
UNSCRIPTED = ("Placeholders/Units/generic.png", "Placeholders/loot.png",
              "Placeholders/wall.png", "Placeholders/zone_*.png")


def pixels(path):
    """The image as RGBA, its fully transparent pixels alike whatever color they hide."""
    rgba = np.array(Image.open(path).convert("RGBA"))
    rgba[rgba[..., 3] == 0] = 0
    return rgba


def is_same(drawn, shipped):
    if not shipped.exists():
        return False
    if drawn.suffix == ".png":
        return np.array_equal(pixels(drawn), pixels(shipped))
    return drawn.read_text(encoding="utf-8") == shipped.read_text(encoding="utf-8")


def files(root):
    return {path.relative_to(root).as_posix() for path in root.rglob("*")
            if path.suffix == ".png" or path.name.endswith(".manifest.json")}


def main(is_check):
    with tempfile.TemporaryDirectory() as folder:
        drawn = Path(folder)
        for art_set in SETS:
            art_set.write(str(drawn))
        names = files(drawn)
        changed = sorted(name for name in names if not is_same(drawn / name, ART / name))
        orphans = sorted(name for name in files(ART) - names if not any(fnmatch(name, p) for p in UNSCRIPTED))
        if not is_check:
            for name in changed:
                (ART / name).parent.mkdir(parents=True, exist_ok=True)
                shutil.copyfile(drawn / name, ART / name)
                print("written:", name)
        else:
            for name in changed:
                print("differs:" if (ART / name).exists() else "missing:", name)
    for name in orphans:
        print("no script draws:", name)
    print(f"{len(names)} files drawn, {len(changed)} changed, {len(orphans)} without a script")
    return 1 if orphans or (is_check and changed) else 0


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description="Draws Pit's generated art into Assets/_Pit/Art.")
    parser.add_argument("--check", action="store_true", help="write nothing, list what differs")
    sys.exit(main(parser.parse_args().check))
