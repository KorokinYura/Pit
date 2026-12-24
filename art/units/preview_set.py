"""Preview of the full humanoid set: characters dressed from the sheets, every clip each one's gear has, at 4x (frames as
cut)."""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import rig
from draw import W, H, SCALE
from units_art import STACK, SHEETS, APPEARANCE, TOP, clips_of, frame

DRESSED = [
    ("body_male", "skin_fair", ["hair_short", "beard_full", "cloth_armor", "cloth_gloves", "cloth_boots", "cloth_cloak", "cloth_cloak_over", "iron_sword", "wooden_shield"]),
    ("body_female", "skin_light", ["hair_long", "cloth_hood", "cloth_armor", "cloth_cloak", "cloth_cloak_over", "long_sword", "rusty_sword_offhand"]),
    ("body_male", "skin_tan", ["hair_cropped", "beard_mustache", "leather_cap", "cloth_armor", "cloth_boots", "great_axe"]),
    ("body_female", "skin_dark", ["hair_tail", "iron_helmet", "cloth_armor", "cloth_gloves", "iron_sword"]),
    ("body_male", "skin_dark", ["hair_cropped", "beard_short", "rusty_sword"]),
    ("body_female", "skin_tan", ["hair_tail"]),
    ("body_male", "skin_light", ["hair_shaggy", "beard_short", "leather_armor", "cloth_gloves", "cloth_boots", "short_bow"]),
    ("body_female", "skin_fair", ["hair_braids", "leather_armor", "cloth_cloak", "cloth_cloak_over", "cloth_boots", "rune_bow"]),
    ("body_male", "skin_tan", ["beard_full", "cloth_hood", "cloth_armor", "cloth_boots", "wooden_staff", "wooden_shield"]),
    ("body_female", "skin_dark", ["hair_bob", "cloth_armor", "cloth_gloves", "wooden_wand", "wooden_staff_offhand"]),
]
HELMETS = {"leather_cap", "iron_helmet", "cloth_hood"}


def compose(body, tone, sheets, clip, i):
    pose = rig.POSES[clip](i)
    out = Image.new("RGBA", (W * SCALE, (H - TOP) * SCALE))
    worn = [body] + [s for s in sheets if not (s.startswith("hair") and HELMETS & set(sheets))]
    for layer in STACK:
        for sheet in worn:
            if SHEETS[sheet][0] != layer:
                continue
            c = frame(sheet, clip, i, pose)
            if sheet == body:
                c.rgba[..., :3] *= np.array(APPEARANCE["skinTones"][tone]) / 255
            out.alpha_composite(c.image().crop((0, TOP * SCALE, W * SCALE, H * SCALE)))
    return out


def main(out_path, clips=tuple(rig.CLIPS + rig.SKILL_CLIPS)):
    fw, fh = W * SCALE, (H - TOP) * SCALE
    n = sum(c for _, c in clips)
    out = Image.new("RGBA", (n * (fw + 4), len(DRESSED) * (fh + 4)), (74, 86, 54, 255))
    for r, (body, tone, sheets) in enumerate(DRESSED):
        k = 0
        for clip, count in clips:
            is_drawn = all((clip, count) in clips_of(sheet) for sheet in [body, *sheets])
            for i in range(count):
                if not is_drawn:
                    k += 1
                    continue
                cell = Image.new("RGBA", (fw, fh), (84, 98, 62, 255))
                cell.alpha_composite(compose(body, tone, sheets, clip, i))
                out.alpha_composite(cell, (k * (fw + 4), r * (fh + 4)))
                k += 1
    out.resize((out.width * 2, out.height * 2), Image.NEAREST).save(out_path)


if __name__ == "__main__":
    main(sys.argv[1])
