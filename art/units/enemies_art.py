"""Writes the enemies' sheets and enemies.manifest.json into <art root>/Enemies/.

Usage: python3 -I enemies_art.py <art root>

An enemy has one look, so all of it is on one sheet, trimmed and packed like the people's. One pixel is one art pixel, 64 to a unit.
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from dataclasses import dataclass
from functools import partial
from pathlib import Path
from typing import Callable

from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import creatures
import sheets


@dataclass(frozen=True)
class Sheet:
    draw: Callable           # (clip, i) -> the frame on the whole canvas, as RGBA pixels
    clips: dict              # {clip: number of frames}
    hit_frames: dict         # {clip: the frames a blow lands in}
    frame_rates: dict        # {clip: frames per second}
    frame: tuple             # the box a click hits and the health bar stands on: (x, y, width, height) from the feet, in pixels


def _beast(name, width, bottom, top):
    """The box isn't mirrored with the beast, so it is centered on the feet; the tail and a lunge may reach past it.

    bottom, top: of the standing beast, whose near paws reach below its feet.
    """
    return Sheet(partial(creatures.draw, name), creatures.CLIPS, creatures.HIT_FRAMES, {"idle": 4, "walk": 10, "attack": 10, "die": 8},
                 (-width // 2, bottom, width, top - bottom))


SHEETS = {"rat": _beast("rat", 42, -3, 18), "rat_king": _beast("rat_king", 82, -5, 37), "wolf": _beast("wolf", 54, -3, 38)}


def _draw(name, clip, i):
    return sheets.trimmed(SHEETS[name].draw(clip, i))


def _drawn():
    """{(sheet, clip, i): trimmed frame}"""
    frames = [(name, clip, i) for name, sheet in SHEETS.items() for clip, count in sheet.clips.items() for i in range(count)]
    with ProcessPoolExecutor() as pool:
        return dict(zip(frames, pool.map(_draw, *zip(*frames))))


def write(art_root):
    out = Path(art_root) / "Enemies"
    out.mkdir(parents=True, exist_ok=True)
    drawn = _drawn()
    manifest = {"pixelsPerUnit": sheets.PIXELS_PER_UNIT, "filter": "point", "sheets": {}}
    for name, sheet in SHEETS.items():
        picture, sprites, index_of = sheets.packed({f"{name}_{clip}_{i}": frame for (owner, clip, i), frame in drawn.items() if owner == name})
        clips = {clip: [index_of[f"{name}_{clip}_{i}"] for i in range(count)] for clip, count in sheet.clips.items()}
        manifest["sheets"][name] = {"sprites": sprites, "clips": clips, "hitFrames": sheet.hit_frames, "frameRates": sheet.frame_rates,
                                    "frame": sheet.frame}
        Image.fromarray(picture, "RGBA").save(out / f"{name}.png")
    (out / "enemies.manifest.json").write_text(sheets.manifest_text(manifest), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
