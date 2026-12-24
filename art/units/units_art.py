"""Writes the humanoid unit sheets (bodies, hair, beards, gear, villagers' outfits) and units.manifest.json.

Usage: python3 -I units_art.py <art root>   (writes <art root>/Units/)
Every sheet: one row per clip it needs (clips_of; front only, the left side is the mirror), frames at 2x the art grid
(82x132 sheet pixels at 128 PPU), pivot at the feet (bottom center). Seeded and reproducible.
"""
import json
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import body
import bows
import gear
import hair
import rig
import villager
from draw import Canvas, W, H, SCALE

PAD = 2

# Layer order, bottom first (PresentationConfig.LayerOrder after Task 8b).
STACK = ["Cloak", "Body", "Boots", "Armor", "Gloves", "CloakOver", "Beard", "Hair", "Helmet", "OffHand", "MainHand"]

def _body(kind):
    return lambda c, p, cut, clip, i: body.draw(c, p, kind, 11)


def _hair(key, seed):
    return lambda c, p, cut, clip, i: hair.draw_hair(c, p, key, seed, cut)


def _beard(key, seed):
    return lambda c, p, cut, clip, i: hair.draw_beard(c, p, key, seed, cut)


def _sword(key, seed, off_hand=False):
    return lambda c, p, cut, clip, i: gear.draw_sword(c, p, clip, i, seed, key, off_hand)


def _staff(seed, off_hand=False):
    return lambda c, p, cut, clip, i: gear.draw_staff(c, p, clip, i, seed, off_hand)


def _wand(seed, off_hand=False):
    return lambda c, p, cut, clip, i: gear.draw_wand(c, p, clip, i, seed, off_hand)


def _bow(key, seed):
    return lambda c, p, cut, clip, i: bows.draw_held(c, p, clip, i, seed, key)


SHEETS = {
    # sheet name: (layer, drawer(canvas, pose, cut, clip, i))
    "body_male": ("Body", _body("male")),
    "body_female": ("Body", _body("female")),
    "hair_short": ("Hair", _hair("hair_short", 21)),
    "hair_long": ("Hair", _hair("hair_long", 22)),
    "hair_cropped": ("Hair", _hair("hair_cropped", 23)),
    "hair_tail": ("Hair", _hair("hair_tail", 24)),
    # Yura, 2026-12-18: hairstyles split into men's and women's, six new ones (hair.HAIR_BODY).
    "hair_shaved": ("Hair", _hair("hair_shaved", 25)),
    "hair_topknot": ("Hair", _hair("hair_topknot", 26)),
    "hair_shaggy": ("Hair", _hair("hair_shaggy", 27)),
    "hair_braids": ("Hair", _hair("hair_braids", 28)),
    "hair_pixie": ("Hair", _hair("hair_pixie", 29)),
    "hair_bob": ("Hair", _hair("hair_bob", 30)),
    "beard_full": ("Beard", _beard("beard_full", 31)),
    "beard_short": ("Beard", _beard("beard_short", 32)),
    "beard_mustache": ("Beard", _beard("beard_mustache", 33)),
    "cloth_armor": ("Armor", lambda c, p, cut, clip, i: gear.draw_tunic(c, p, 41, cut)),
    "leather_armor": ("Armor", lambda c, p, cut, clip, i: gear.draw_leather_armor(c, p, 42, cut)),
    "iron_armor": ("Armor", lambda c, p, cut, clip, i: gear.draw_iron_armor(c, p, 43, cut)),
    "cloth_cloak": ("Cloak", lambda c, p, cut, clip, i: gear.draw_cloak(c, p, 51, cut, sway(clip, i))),
    "cloth_cloak_over": ("CloakOver", lambda c, p, cut, clip, i: gear.draw_mantle(c, p, 52, cut)),
    "cloth_gloves": ("Gloves", lambda c, p, cut, clip, i: gear.draw_gloves(c, p, 53, cut)),
    "cloth_boots": ("Boots", lambda c, p, cut, clip, i: gear.draw_boots(c, p, 54, cut)),
    "leather_cap": ("Helmet", lambda c, p, cut, clip, i: gear.draw_leather_cap(c, p, 55, cut)),
    "iron_helmet": ("Helmet", lambda c, p, cut, clip, i: gear.draw_iron_helmet(c, p, 56, cut)),
    "cloth_hood": ("Helmet", lambda c, p, cut, clip, i: gear.draw_hood(c, p, 57, cut)),
    "rusty_sword": ("MainHand", _sword("rusty_sword", 61)),
    "rusty_sword_offhand": ("OffHand", _sword("rusty_sword", 61, True)),
    "iron_sword": ("MainHand", _sword("iron_sword", 62)),
    "iron_sword_offhand": ("OffHand", _sword("iron_sword", 62, True)),
    "long_sword": ("MainHand", _sword("long_sword", 63)),
    "long_sword_offhand": ("OffHand", _sword("long_sword", 63, True)),
    "great_axe": ("MainHand", lambda c, p, cut, clip, i: gear.draw_axe(c, p, clip, i, 64)),
    # Plan 06 M5: bows, two-handed, drawn over the main hand's layer but held in the far hand (Plan 07 M1).
    "short_bow": ("MainHand", _bow("short_bow", 65)),
    "rune_bow": ("MainHand", _bow("rune_bow", 66)),
    # Plan 06 M6: the elemental mage's one-handed staff.
    "wooden_staff": ("MainHand", _staff(67)),
    "wooden_staff_offhand": ("OffHand", _staff(67, True)),
    # Plan 06 M7: the healer's one-handed wand.
    "wooden_wand": ("MainHand", _wand(68)),
    "wooden_wand_offhand": ("OffHand", _wand(68, True)),
    "wooden_shield": ("OffHand", lambda c, p, cut, clip, i: gear.draw_shield(c, p, clip, i, 71)),
}

# The villagers' outfits (Plan 05 Task 15b): drawn like gear, listed with the villagers' looks in "villagers".
for _name, (_layer, _drawer, _seed) in villager.PIECES.items():
    SHEETS[_name] = (_layer, (lambda d, s: lambda c, p, cut, clip, i: d(c, p, s, cut))(_drawer, _seed))

# What the PC import fills from which sheet (content keys never renamed; Task 8a creates the appearance keys).
ITEMS = {
    "rusty_sword": {"Worn": "rusty_sword", "OffHand": "rusty_sword_offhand"},
    "iron_sword": {"Worn": "iron_sword", "OffHand": "iron_sword_offhand"},
    "long_sword": {"Worn": "long_sword", "OffHand": "long_sword_offhand"},
    "great_axe": {"Worn": "great_axe"},
    "short_bow": {"Worn": "short_bow"},
    "rune_bow": {"Worn": "rune_bow"},
    "wooden_staff": {"Worn": "wooden_staff", "OffHand": "wooden_staff_offhand"},
    "wooden_wand": {"Worn": "wooden_wand", "OffHand": "wooden_wand_offhand"},
    "wooden_shield": {"Worn": "wooden_shield"},
    "leather_cap": {"Worn": "leather_cap"},
    "iron_helmet": {"Worn": "iron_helmet"},
    "cloth_hood": {"Worn": "cloth_hood"},
    "cloth_armor": {"Worn": "cloth_armor"},
    "leather_armor": {"Worn": "leather_armor"},
    "iron_armor": {"Worn": "iron_armor"},
    "cloth_gloves": {"Worn": "cloth_gloves"},
    "cloth_boots": {"Worn": "cloth_boots"},
    "cloth_cloak": {"Worn": "cloth_cloak", "Over": "cloth_cloak_over"},
}
APPEARANCE = {
    "bodies": {"Male": "body_male", "Female": "body_female"},
    # Each body has its own hairstyles, in this order (the first is the body's default); a key is never renamed.
    "maleHairstyles": ["hair_short", "hair_cropped", "hair_shaved", "hair_topknot", "hair_shaggy"],
    "femaleHairstyles": ["hair_long", "hair_tail", "hair_braids", "hair_pixie", "hair_bob"],
    "beards": ["beard_full", "beard_short", "beard_mustache"],
    "skinTones": {"skin_light": [240, 196, 164], "skin_fair": [226, 172, 134], "skin_tan": [196, 140, 100],
                  "skin_dark": [140, 96, 70]},
}
FRAME_RATES = {"idle": 4, "walk": 10, "attack": 10, "die": 8, "shoot": 10, "cast": 10}

# Rows above the helmet cut from every frame, so the health bar placed above the frame's top sits over the head.
TOP = 8


def sway(clip, i):
    """The cloak's hem trails the walk."""
    return -1.4 * math.sin(i / 6 * 2 * math.pi) if clip == "walk" else 0.0


def cutter(pose):
    """What hides a layer's part at depth z: body parts in front of it (the body layer is drawn below gear).

    Both bodies share the rig and the limbs, so the male body's parts cut the gear for both.
    """
    parts = body.items(pose, "male")

    def cut(z):
        m = np.zeros((H, W), bool)
        for pz, _, pm in parts:
            if pz > z:
                m |= pm
        return m
    return cut


def frame(sheet, clip, i, pose):
    layer, drawer = SHEETS[sheet]
    canvas = Canvas()
    drawer(canvas, pose, cutter(pose), clip, i)
    return canvas


def clips_of(sheet):
    """The clips drawn for a sheet: a villager neither shoots nor casts, and only a bow is held while shooting."""
    if sheet in villager.PIECES:
        return rig.CLIPS
    is_held = SHEETS[sheet][0] in ("MainHand", "OffHand") and sheet not in bows.BOWS
    return rig.CLIPS + [(clip, count) for clip, count in rig.SKILL_CLIPS if not (is_held and clip == "shoot")]


def write(art_root):
    out = Path(art_root) / "Units"
    out.mkdir(parents=True, exist_ok=True)
    fw, fh = W * SCALE, (H - TOP) * SCALE
    cell_w, cell_h = fw + PAD, fh + PAD
    manifest = {"pixelsPerUnit": 128, "frameSize": [fw, fh], "pivot": [0.5, 0.0], "filter": "point",
                "attackHitFrame": rig.ATTACK_HIT_FRAME, "hitFrames": rig.HIT_FRAMES,
                "clips": dict(rig.CLIPS + rig.SKILL_CLIPS),
                "frameRates": FRAME_RATES, "layerOrder": STACK, "items": ITEMS, "appearance": APPEARANCE,
                "villagers": villager.VILLAGERS, "sheets": {}}
    clipped = []
    for sheet, (layer, _) in SHEETS.items():
        clips = clips_of(sheet)
        height = len(clips) * cell_h
        im = Image.new("RGBA", (max(n for _, n in clips) * cell_w, height))
        rects = []
        for row, (clip, count) in enumerate(clips):
            # The first clips' rows stay at the bottom and the later ones stack on top of them: rectangles are counted from
            # the bottom, so a new clip leaves every slice of the sheet where it was.
            y = (row + len(clips) - len(rig.CLIPS) if row < len(rig.CLIPS) else len(clips) - 1 - row) * cell_h
            for i in range(count):
                x = i * cell_w
                canvas = frame(sheet, clip, i, rig.POSES[clip](i))
                if _touches_edge(canvas.mask):
                    clipped.append(f"{sheet} {clip} {i}")
                im.alpha_composite(canvas.image().crop((0, TOP * SCALE, fw, H * SCALE)), (x, y))
                rects.append({"name": f"{sheet}_{clip}_{i}", "clip": clip, "index": i, "x": x,
                              "y": height - y - fh, "width": fw, "height": fh})
        im.save(out / f"{sheet}.png")
        manifest["sheets"][sheet] = {"layer": layer, "clips": [clip for clip, _ in clips], "frames": rects}
    (out / "units.manifest.json").write_text(json.dumps(manifest, indent=1), newline="\n")
    for c in clipped:
        print("touches the frame edge:", c)


def _touches_edge(mask):
    return mask[TOP].any() or mask[:, 0].any() or mask[:, -1].any()


if __name__ == "__main__":
    write(sys.argv[1])
