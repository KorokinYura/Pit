"""Writes the sheets of whoever has one fixed look, a folder a side, each with its manifest: the enemies' into <art root>/Enemies/
(enemies.manifest.json), the duke's soldiers' into Soldiers/ (soldiers.manifest.json), the people's to talk to into Folk/ (folk.manifest.json).

Usage: python3 -I enemies_art.py <art root>

All of a look is on one sheet, trimmed and packed like the people's. One pixel is one art pixel, 64 to a unit.
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from dataclasses import dataclass
from functools import partial
from pathlib import Path
from typing import Callable

from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import bandits
import creatures
import folk
import forest_creatures
import looters
import motions
import people_art
import sheets
import soldiers

PERSON = (-20.5, -5, 41, 59)     # Sheet.frame of whoever stands on the people's skeleton: from the soles to over a helmet


@dataclass(frozen=True)
class Sheet:
    draw: Callable           # (clip, i) -> the frame on the whole canvas, as RGBA pixels
    clips: dict              # {clip: number of frames}
    hit_frames: dict         # {clip: the frames a blow lands in}
    frame_rates: dict        # {clip: frames per second}
    frame: tuple             # the box a click hits and the health bar stands on: (x, y, width, height) from the feet, in pixels


def _beast(name, width, bottom, top, troop=creatures):
    """troop: the module that draws it (creatures, forest_creatures).

    The box isn't mirrored with the beast, so it is centered on the feet; the tail and a lunge may reach past it.

    bottom, top: of the standing beast, whose near paws reach below its feet.
    """
    clips, hit_frames = creatures.CLIPS, creatures.HIT_FRAMES
    if name in forest_creatures.SHOUTS:
        clips, hit_frames = {**clips, "shout": forest_creatures.SHOUT_FRAMES}, {**hit_frames, "shout": [forest_creatures.SHOUT_HIT]}
    return Sheet(partial(troop.draw, name), clips, hit_frames, _of_clips(clips, people_art.FRAME_RATES),
                 (-width // 2, bottom, width, top - bottom))


def _person(troop, name):
    """troop: the module that draws them (bandits, looters, soldiers, folk)."""
    motion_set = troop.LOOKS[name].motion_set
    clips, hit_frames, rates = (_of_clips(troop.CLIPS, by_clip) for by_clip in
                                (motions.CLIPS[motion_set], motions.HIT_FRAMES[motion_set], people_art.frame_rates(motion_set)))
    return Sheet(partial(troop.draw, name), clips, hit_frames, rates, PERSON)


def _of_clips(clips, by_clip):
    """Only these clips' entries, in the clips' order."""
    return {clip: by_clip[clip] for clip in clips if clip in by_clip}


ENEMIES = {"rat": _beast("rat", 42, -3, 18), "big_rat": _beast("big_rat", 58, -4, 24), "rat_king": _beast("rat_king", 82, -5, 37),
           "wolf": _beast("wolf", 54, -3, 38), "fox": _beast("fox", 46, -3, 31), "viper": _beast("viper", 42, -2, 19),
           "wild_dog": _beast("wild_dog", 48, -3, 30), "young_boar": _beast("young_boar", 38, -3, 21), "boar": _beast("boar", 62, -4, 31),
           "spider": _beast("spider", 54, -7, 29, forest_creatures), "bear": _beast("bear", 68, -6, 42, forest_creatures),
           "pack_leader": _beast("pack_leader", 82, -4, 54, forest_creatures),
           **{name: _person(troop, name) for troop in (bandits, looters) for name in troop.LOOKS}}
SOLDIERS = {name: _person(soldiers, name) for name in soldiers.LOOKS}
FOLK = {name: _person(folk, name) for name in folk.LOOKS}


def _draw(sheet, clip, i):
    return sheets.trimmed(sheet.draw(clip, i))


def _drawn(table):
    """{(sheet's name, clip, i): trimmed frame}"""
    frames = [(name, clip, i) for name, sheet in table.items() for clip, count in sheet.clips.items() for i in range(count)]
    with ProcessPoolExecutor() as pool:
        return dict(zip(frames, pool.map(_draw, *zip(*((table[name], clip, i) for name, clip, i in frames)))))


def _write_folder(art_root, folder, table):
    out = Path(art_root) / folder
    out.mkdir(parents=True, exist_ok=True)
    drawn = _drawn(table)
    manifest = {"pixelsPerUnit": sheets.PIXELS_PER_UNIT, "filter": "point", "sheets": {}}
    for name, sheet in table.items():
        picture, sprites, index_of = sheets.packed({f"{name}_{clip}_{i}": frame for (owner, clip, i), frame in drawn.items() if owner == name})
        clips = {clip: [index_of[f"{name}_{clip}_{i}"] for i in range(count)] for clip, count in sheet.clips.items()}
        manifest["sheets"][name] = {"sprites": sprites, "clips": clips, "hitFrames": sheet.hit_frames, "frameRates": sheet.frame_rates,
                                    "frame": sheet.frame}
        Image.fromarray(picture, "RGBA").save(out / f"{name}.png")
    (out / f"{folder.lower()}.manifest.json").write_text(sheets.manifest_text(manifest), encoding="utf-8", newline="\n")


def write(art_root):
    _write_folder(art_root, "Enemies", ENEMIES)
    _write_folder(art_root, "Soldiers", SOLDIERS)
    _write_folder(art_root, "Folk", FOLK)


if __name__ == "__main__":
    write(sys.argv[1])
