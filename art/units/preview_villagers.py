"""Preview of the villagers (Plan 05 Task 15b): each villager dressed from the sheets with its tints, every clip,
at 4x; and the line-up at idle. Usage: python3 -I preview_villagers.py <outdir>"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import rig
import villager
from draw import W, H, SCALE
from units_art import STACK, SHEETS, APPEARANCE, TOP, frame

BODIES = {"Male": "body_male", "Female": "body_female"}


def compose(v, clip, i):
    """One villager's frame: the body tinted by its skin tone, hair hidden under headwear, gear tinted."""
    pose = rig.POSES[clip](i)
    out = Image.new("RGBA", (W * SCALE, (H - TOP) * SCALE))
    tints = {BODIES[v["body"]]: APPEARANCE["skinTones"][v["skin"]]}
    sheets = [BODIES[v["body"]]]
    hat = any(g["slot"] == "Helmet" for g in v["outfit"])
    if not hat:
        sheets.append(v["hair"])
    if v["beard"]:
        sheets.append(v["beard"])
    for g in v["outfit"]:
        sheets.append(g["sheet"])
        tints[g["sheet"]] = g["tint"]
    for layer in STACK:
        for sheet in sheets:
            if SHEETS[sheet][0] != layer:
                continue
            c = frame(sheet, clip, i, pose)
            if sheet in tints:
                c.rgba[..., :3] *= np.array(tints[sheet]) / 255
            out.alpha_composite(c.image().crop((0, TOP * SCALE, W * SCALE, H * SCALE)))
    return out


def main(outdir):
    out = Path(outdir)
    out.mkdir(parents=True, exist_ok=True)
    fw, fh = W * SCALE, (H - TOP) * SCALE
    n = sum(c for _, c in rig.CLIPS)
    sheet = Image.new("RGBA", (n * (fw + 4), len(villager.VILLAGERS) * (fh + 4)), (74, 86, 54, 255))
    for r, v in enumerate(villager.VILLAGERS):
        k = 0
        for clip, count in rig.CLIPS:
            for i in range(count):
                cell = Image.new("RGBA", (fw, fh), (84, 98, 62, 255))
                cell.alpha_composite(compose(v, clip, i))
                sheet.alpha_composite(cell, (k * (fw + 4), r * (fh + 4)))
                k += 1
    sheet.resize((sheet.width * 2, sheet.height * 2), Image.NEAREST).save(out / "villagers_all_clips_x2.png")
    line = Image.new("RGBA", (len(villager.VILLAGERS) * (fw // 2 + 6) + 6, fh // 2 + 12), (90, 110, 70, 255))
    for k, v in enumerate(villager.VILLAGERS):
        f = compose(v, "idle", 0)
        f = f.resize((fw // 2, fh // 2), Image.NEAREST)  # map scale: 1 art pixel = 1 screen pixel
        line.alpha_composite(f, (6 + k * (fw // 2 + 6), 6))
    line.resize((line.width * 4, line.height * 4), Image.NEAREST).save(out / "villagers_lineup_x4.png")


if __name__ == "__main__":
    main(sys.argv[1])
