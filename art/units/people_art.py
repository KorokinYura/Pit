"""Writes the people's sheets (bodies, hair, beards, gear, the villagers' clothes) and people.manifest.json into <art root>/People/.

Usage: python3 -I people_art.py <art root>

A sheet is one layer of a figure. Every sheet has the frames of each set (motions.SETS) it can be seen in, trimmed and packed;
frames that look the same are stored once. One pixel is one art pixel, 64 to a unit.
"""
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from dataclasses import dataclass
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import figure
import garments
import motions
import solid
import villagers
import weapons
from figure import FAR_SIDE, NEAR, Figure

PIXELS_PER_UNIT = 64
WIDTH, PAD = 1024, 2     # of a sheet, and between its frames
STACK = ("Cloak", "Body", "Boots", "Armor", "Gloves", "CloakOver", "Beard", "Hair", "Helmet", "OffHand", "MainHand")   # bottom first
FRAME_RATES = {"idle": 4, "ready": 4, "walk": 10, "die": 8, "attack": 10, "cast": 10, "sweep": 12, "spin": 14, "heavy": 10, "double": 12,
               "bash": 10, "power_shot": 10, "shout": 8}
OWN_RATES = {("two_handed", "double"): 15}     # where a set's clip has a tempo of its own
# A set is drawn once an item can be held in its leading hand.
SETS = tuple(name for name in motions.SETS if any(name in main for _, main, _ in weapons.HELD.values()))


@dataclass(frozen=True)
class Sheet:
    layer: str
    sets: tuple = SETS
    body: str = "male"        # whose skeleton it is drawn on; gear is drawn once, for both bodies
    item: str = ""            # a held one
    side: int = 0             # the hand that holds it
    only: tuple = ()          # the clips it is seen in, when not in all of its sets' clips

    def clips(self, motion_set):
        """{clip: number of frames}"""
        all_clips = motions.CLIPS[motion_set] if motion_set in self.sets else {}
        return {clip: count for clip, count in all_clips.items() if not self.only or clip in self.only}


def _sheets():
    layers = {"Hair": sum(garments.HAIRSTYLES.values(), ()), "Beard": garments.BEARDS, "Helmet": garments.HEADGEAR, "Armor": garments.ARMOR,
              "Gloves": (garments.cloth_gloves,), "Boots": (garments.cloth_boots,), "Cloak": (garments.cloth_cloak,), "CloakOver": (garments.cloth_cloak_over,)}
    sheets = {f"body_{kind}": Sheet("Body", body=kind) for kind in figure.WIDTHS}
    for layer, drawers in layers.items():
        for draw in drawers:
            sheets[draw.__name__] = Sheet(layer, body="female" if draw in garments.HAIRSTYLES["female"] else "male")
    for layer, drawers in villagers.CLOTHES.items():
        for draw in drawers:
            sheets[draw.__name__] = Sheet(layer, ("one_handed",), only=("idle", "walk"))      # villagers don't fight
    for item, (_, main, off) in weapons.HELD.items():
        if main:
            sheets[item] = Sheet("MainHand", _shipped(main), item=item, side=FAR_SIDE)
        if off:
            sheets[f"{item}_offhand" if main else item] = Sheet("OffHand", _shipped(off), item=item, side=NEAR)
    return sheets


def _shipped(sets):
    return tuple(name for name in SETS if name in sets)


SHEETS = _sheets()
WORN = {**garments.WORN, **{draw.__name__: draw for drawers in villagers.CLOTHES.values() for draw in drawers}}
# The sheets of each item and of the looks a character is made of; a key is never renamed.
ITEMS = {**{item: {"Worn": item, **({"OffHand": f"{item}_offhand"} if main and off else {})} for item, (_, main, off) in weapons.HELD.items()},
         **{draw.__name__: {"Worn": draw.__name__} for draw in (*garments.HEADGEAR, *garments.ARMOR, garments.cloth_gloves, garments.cloth_boots)},
         "cloth_cloak": {"Worn": "cloth_cloak", "Over": "cloth_cloak_over"}}
APPEARANCE = {
    "bodies": {"Male": "body_male", "Female": "body_female"},
    "maleHairstyles": [draw.__name__ for draw in garments.HAIRSTYLES["male"]],      # the first is the body's default
    "femaleHairstyles": [draw.__name__ for draw in garments.HAIRSTYLES["female"]],
    "beards": [draw.__name__ for draw in garments.BEARDS],
    "skinTones": figure.SKIN_TONES,
}


class Posed:
    """The bare bodies in one pose, on which the layers of that pose are drawn."""

    def __init__(self, pose):
        self.pose, self.figures, self.stands = pose, {}, {}

    def figure(self, kind):
        if kind not in self.figures:
            self.figures[kind] = Figure(self.pose, kind)
            self.stands[kind] = solid.Stand.of(figure.bare(self.figures[kind]))
        return self.figures[kind], self.stands[kind]

    def parts(self, name):
        sheet = SHEETS[name]
        shape, stand = self.figure(sheet.body)
        if sheet.layer == "Body":
            return stand.parts
        return weapons.HELD[sheet.item][0](shape, sheet.side) if sheet.item else WORN[name](shape)

    def layer(self, name):
        sheet = SHEETS[name]
        shape, stand = self.figure(sheet.body)
        if sheet.layer == "Body":
            return solid.render(stand.parts, figure.face(shape, stand.parts)).color
        return solid.render(self.parts(name), stand=stand).color


def layer(name, motion_set, clip, i):
    """One frame of a sheet on the whole canvas, as RGBA pixels."""
    return Posed(motions.pose(motion_set, clip, i)).layer(name)


def _trimmed(color):
    """(pixels, columns from the pivot to the left edge, rows from the pivot down to the lower edge); a clear pixel for an empty frame."""
    rows, columns = np.where(color[..., 3].any(1))[0], np.where(color[..., 3].any(0))[0]
    if not len(rows):
        return np.zeros((1, 1, 4), np.uint8), 0, 0
    top, bottom, left, right = rows[0], rows[-1] + 1, columns[0], columns[-1] + 1
    return color[top:bottom, left:right], int(left) - solid.WIDTH // 2, int(bottom) - (solid.HEIGHT - solid.FOOT)


def _draw(pose, uses):
    """The frames of every sheet seen in one pose: {(sheet, pose): trimmed frame}. uses: the (set, clip) the pose is in."""
    posed = Posed(pose)
    return {(name, pose): _trimmed(posed.layer(name)) for name, sheet in SHEETS.items()
            if any(clip in sheet.clips(motion_set) for motion_set, clip in uses)}


def _drawn():
    """{(sheet, pose): trimmed frame} of every pose of the shipped sets."""
    uses_of = {}
    for name, clip, i in _frames():
        uses_of.setdefault(motions.pose(name, clip, i), set()).add((name, clip))
    drawn = {}
    with ProcessPoolExecutor() as pool:
        for part in pool.map(_draw, uses_of, uses_of.values()):
            drawn.update(part)
    return drawn


def _frames():
    return [frame for frame in motions.frames() if frame[0] in SETS]


def _packed(frames):
    """Rows of frames, the tallest first: the sheet and the place (x, y from the top) of each frame."""
    places, x, y, row = [None] * len(frames), 0, 0, 0
    for i in sorted(range(len(frames)), key=lambda i: (-frames[i].shape[0], -frames[i].shape[1], i)):
        height, width = frames[i].shape[:2]
        if x + width > WIDTH:
            x, y, row = 0, y + row + PAD, 0
        places[i] = x, y
        x, row = x + width + PAD, max(row, height)
    sheet = np.zeros((y + row, WIDTH, 4), np.uint8)
    for frame, (x, y) in zip(frames, places):
        sheet[y:y + frame.shape[0], x:x + frame.shape[1]] = frame
    return sheet, places


def _sheet(name, drawn):
    """The packed picture of a sheet and its entry in the manifest.

    `sprites` are the pictures stored in it: a rectangle counted from the lower left corner, and the pivot (the ground between
    the feet) in pixels from the rectangle's lower left corner, often outside it. A sprite is named after the first frame that shows it. `frames` name each
    clip's sprites by their place in that list; a frame with nothing to show has a clear sprite of one pixel.
    """
    pictures, names, index_of, clips = [], [], {}, {}
    for motion_set in SHEETS[name].sets:
        clips[motion_set] = {}
        for clip, count in SHEETS[name].clips(motion_set).items():
            indices = []
            for i in range(count):
                frame = drawn[name, motions.pose(motion_set, clip, i)]
                key = frame[0].shape, frame[0].tobytes(), *frame[1:]
                if key not in index_of:
                    index_of[key] = len(pictures)
                    pictures.append(frame)
                    names.append(f"{name}_{motion_set}_{clip}_{i}")
                indices.append(index_of[key])
            clips[motion_set][clip] = indices
    sheet, places = _packed([pixels for pixels, _, _ in pictures])
    sprites = []
    for sprite, (pixels, left, below), (x, y) in zip(names, pictures, places):
        height, width = pixels.shape[:2]
        sprites.append({"name": sprite, "rect": [x, sheet.shape[0] - y - height, width, height], "pivot": [-left, below]})
    return sheet, {"layer": SHEETS[name].layer, "sprites": sprites, "frames": clips}


def manifest_text(manifest):
    """One line for each sprite and clip, so that the file can be read and compared."""
    def written(value, depth):
        flat = json.dumps(value)
        if len(flat) < 140 or not isinstance(value, (dict, list)):
            return flat
        inner, outer = "\n" + " " * (depth + 1), "\n" + " " * depth
        if isinstance(value, dict):
            return "{" + inner + ("," + inner).join(f"{json.dumps(key)}: {written(v, depth + 1)}" for key, v in value.items()) + outer + "}"
        return "[" + inner + ("," + inner).join(written(v, depth + 1) for v in value) + outer + "]"
    return written(manifest, 0) + "\n"


def _frame_rates(motion_set):
    return {clip: OWN_RATES.get((motion_set, clip), FRAME_RATES[clip]) for clip in motions.CLIPS[motion_set]}


def write(art_root):
    out = Path(art_root) / "People"
    out.mkdir(parents=True, exist_ok=True)
    drawn = _drawn()
    manifest = {"pixelsPerUnit": PIXELS_PER_UNIT, "filter": "point", "sets": list(SETS), "clips": {name: motions.CLIPS[name] for name in SETS},
                "hitFrames": {name: motions.HIT_FRAMES[name] for name in SETS}, "frameRates": {name: _frame_rates(name) for name in SETS},
                "layerOrder": list(STACK),
                "items": ITEMS, "appearance": APPEARANCE, "villagers": villagers.VILLAGERS, "sheets": {}}
    for name in SHEETS:
        sheet, manifest["sheets"][name] = _sheet(name, drawn)
        Image.fromarray(sheet, "RGBA").save(out / f"{name}.png")
    (out / "people.manifest.json").write_text(manifest_text(manifest), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
