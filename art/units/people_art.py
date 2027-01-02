"""Writes the people's sheets (bodies, hair, beards, gear, the villagers' clothes) and people.manifest.json into <art root>/People/.

Usage: python3 -I people_art.py <art root>

A sheet is one layer of a figure. Every sheet has the frames of each set (motions.SETS) it can be seen in, trimmed and packed;
frames that look the same are stored once. One pixel is one art pixel, 64 to a unit.
"""
import sys
from concurrent.futures import ProcessPoolExecutor
from dataclasses import dataclass
from pathlib import Path

from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import figure
import garments
import garments_rank0
import motions
import sheets
import solid
import villagers
import weapons
import weapons_rank0
from figure import FAR_SIDE, NEAR, Figure

STACK = ("Cloak", "Body", "Boots", "Armor", "Gloves", "CloakOver", "Beard", "Hair", "Helmet", "OffHand", "MainHand")   # bottom first
FRAME_RATES = {"idle": 4, "ready": 4, "walk": 10, "die": 8, "attack": 10, "cast": 10, "sweep": 12, "spin": 14, "heavy": 10, "double": 12,
               "bash": 10, "thrust": 10, "power_shot": 10, "shout": 8, "block": 12}
OWN_RATES = {("two_handed", "double"): 15, ("dual", "block"): 11}     # where a set's clip has a tempo of its own
HELD = {**weapons.HELD, **weapons_rank0.HELD}
HEADGEAR, ARMOR = garments.HEADGEAR + garments_rank0.HEADGEAR, garments.ARMOR + garments_rank0.ARMOR
GLOVES, BOOTS = (garments.cloth_gloves, *garments_rank0.GLOVES), (garments.cloth_boots, *garments_rank0.BOOTS)
CLOAKS = ((garments.cloth_cloak, garments.cloth_cloak_over), *garments_rank0.CLOAKS)      # (behind the body, over the shoulders)
# A set is drawn once an item can be held in its leading hand.
SETS = tuple(name for name in motions.SETS if any(name in main for _, main, _ in HELD.values()))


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
    layers = {"Hair": sum(garments.HAIRSTYLES.values(), ()), "Beard": garments.BEARDS, "Helmet": HEADGEAR, "Armor": ARMOR,
              "Gloves": GLOVES, "Boots": BOOTS, "Cloak": [behind for behind, _ in CLOAKS], "CloakOver": [over for _, over in CLOAKS]}
    table = {f"body_{kind}": Sheet("Body", body=kind) for kind in figure.WIDTHS}
    for layer, drawers in layers.items():
        for draw in drawers:
            table[draw.__name__] = Sheet(layer, body="female" if draw in garments.HAIRSTYLES["female"] else "male")
    for layer, drawers in villagers.CLOTHES.items():
        for draw in drawers:
            table[draw.__name__] = Sheet(layer, ("one_handed",), only=("idle", "walk"))      # villagers don't fight
    for item, (_, main, off) in HELD.items():
        if main:
            table[item] = Sheet("MainHand", _shipped(main), item=item, side=FAR_SIDE)
        if off:
            table[f"{item}_offhand" if main else item] = Sheet("OffHand", _shipped(off), item=item, side=NEAR)
    return table


def _shipped(sets):
    return tuple(name for name in SETS if name in sets)


SHEETS = _sheets()
WORN = {draw.__name__: draw for drawers in (*garments.HAIRSTYLES.values(), garments.BEARDS, HEADGEAR, ARMOR, GLOVES, BOOTS, *CLOAKS, *villagers.CLOTHES.values()) for draw in drawers}
# The sheets of each item and of the looks a character is made of; a key is never renamed.
ITEMS = {**{item: {"Worn": item, **({"OffHand": f"{item}_offhand"} if main and off else {})} for item, (_, main, off) in HELD.items()},
         **{draw.__name__: {"Worn": draw.__name__} for draw in (*HEADGEAR, *ARMOR, *GLOVES, *BOOTS)},
         **{behind.__name__: {"Worn": behind.__name__, "Over": over.__name__} for behind, over in CLOAKS}}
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
        return HELD[sheet.item][0](shape, sheet.side) if sheet.item else WORN[name](shape)

    def layer(self, name):
        sheet = SHEETS[name]
        shape, stand = self.figure(sheet.body)
        if sheet.layer == "Body":
            return solid.render(stand.parts, figure.face(shape, stand.parts)).color
        return solid.render(self.parts(name), stand=stand).color


def layer(name, motion_set, clip, i):
    """One frame of a sheet on the whole canvas, as RGBA pixels."""
    return Posed(motions.pose(motion_set, clip, i)).layer(name)


def _draw(pose, uses):
    """The frames of every sheet seen in one pose: {(sheet, pose): trimmed frame}. uses: the (set, clip) the pose is in."""
    posed = Posed(pose)
    return {(name, pose): sheets.trimmed(posed.layer(name)) for name, sheet in SHEETS.items()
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


def _sheet(name, drawn):
    """The packed picture of a sheet and its entry in the manifest: `sprites` (sheets.packed), and `frames`, which name each
    clip's sprites by their place in that list; a frame with nothing to show has a clear sprite of one pixel.
    """
    named = {(motion_set, clip, i): f"{name}_{motion_set}_{clip}_{i}" for motion_set in SHEETS[name].sets
             for clip, count in SHEETS[name].clips(motion_set).items() for i in range(count)}
    sheet, sprites, index_of = sheets.packed({sprite: drawn[name, motions.pose(*frame)] for frame, sprite in named.items()})
    clips = {motion_set: {} for motion_set in SHEETS[name].sets}
    for (motion_set, clip, _), sprite in named.items():
        clips[motion_set].setdefault(clip, []).append(index_of[sprite])
    return sheet, {"layer": SHEETS[name].layer, "sprites": sprites, "frames": clips}


def frame_rates(motion_set):
    return {clip: OWN_RATES.get((motion_set, clip), FRAME_RATES[clip]) for clip in motions.CLIPS[motion_set]}


def write(art_root):
    out = Path(art_root) / "People"
    out.mkdir(parents=True, exist_ok=True)
    drawn = _drawn()
    manifest = {"pixelsPerUnit": sheets.PIXELS_PER_UNIT, "filter": "point", "sets": list(SETS), "clips": {name: motions.CLIPS[name] for name in SETS},
                "hitFrames": {name: motions.HIT_FRAMES[name] for name in SETS}, "frameRates": {name: frame_rates(name) for name in SETS},
                "layerOrder": list(STACK),
                "items": ITEMS, "appearance": APPEARANCE, "villagers": villagers.VILLAGERS, "sheets": {}}
    for name in SHEETS:
        sheet, manifest["sheets"][name] = _sheet(name, drawn)
        Image.fromarray(sheet, "RGBA").save(out / f"{name}.png")
    (out / "people.manifest.json").write_text(sheets.manifest_text(manifest), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
