"""The worn grass blends, the unit shadow and the health bar over a unit (the visual pass, M1).

Usage: python3 -I visual_pass.py <art root>   (writes into <art root>/Placeholders/ with visual_pass_m1.manifest.json;
art/build.py runs every set)
"""
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np  # noqa: E402
import field_art as fa  # noqa: E402
from gen import Canvas, TW, TH  # noqa: E402

SEED = 97
# Dry, trampled grass between the soil and the green.
STRAW = np.array([118, 104, 62], np.float32)
BAYER = np.array([[0, 8, 2, 10], [12, 4, 14, 6], [3, 11, 1, 9], [15, 7, 13, 5]]) / 16


def wrap_noise(seed):
    """Per-pixel noise in 0..1, periodic over the tile lattice."""
    tile = np.random.default_rng(seed).random((TH, TW // 2))
    return lambda x, y: tile[(y - (TH // 2) * (x // (TW // 2))) % TH, x % (TW // 2)]


def worn_set():
    soil = fa.periodic_field(57, fa.DIRT, 0.44, 0.08, fa.FINE_TERMS, tufts=0, grain=0.08)
    mid = fa.lattice_noise(np.random.default_rng(SEED), [(2, 1, 0.5), (1, 2, 0.5), (3, 1, 0.4), (1, 3, 0.4), (3, 2, 0.3)])
    fine = fa.lattice_noise(np.random.default_rng(SEED + 1), [(5, 3, 0.4), (3, 5, 0.4), (6, 1, 0.3), (7, 4, 0.3)])
    grain = wrap_noise(SEED + 2)
    tuft = fa.lattice_noise(np.random.default_rng(SEED + 3), [(6, 5, 0.5), (4, 7, 0.5), (8, 3, 0.4)])
    cx, cy = TW / 2 - 0.5, TH / 2 - 0.5
    out = []
    for mask in range(16):
        f00, f10, f01, f11 = [(mask >> b) & 1 for b in range(4)]
        cv = Canvas(TW, TH)
        for y in range(TH):
            for x in range(TW):
                if not fa.DMASK[y, x]:
                    continue
                px, py = x - cx, y - (cy + TH / 2)
                u = min(max((px / 32 - py / 16) / 2, 0.0), 1.0)
                v = min(max((-px / 32 - py / 16) / 2, 0.0), 1.0)
                su, sv = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
                val = f00 * (1 - su) * (1 - sv) + f10 * su * (1 - sv) + f01 * (1 - su) * sv + f11 * su * sv
                if val <= 0:
                    continue
                gy = y + TH // 2
                s = val - 0.5 + 0.30 * mid(x, gy) + 0.10 * fine(x, gy) + 0.14 * (grain(x, gy) - 0.5)
                # The noise never reaches the outer rim, so a blend always ends inside its own corner.
                s = min(s, (val - 0.06) * 2)
                c = soil[gy % TH, x]
                if s > 0.10:
                    # Trampled, not dug: the grass shows through, and single blades stand in the soil. No clusters, which
                    # would repeat as a grid over a wide patch.
                    if tuft(x, gy) + 2.2 * (grain(y * 3 + 7, x * 5 + 2) - 0.5) > 0.95:
                        continue
                    cv.put(x, y, c, 0.78 if s < 0.3 else 0.7)
                elif s > 0.02:
                    if BAYER[y % 4, x % 4] > 0.45:
                        cv.put(x, y, c * 0.85)
                    else:
                        cv.put(x, y, STRAW * 0.8, 0.35)
                elif s > -0.28:
                    k = (s + 0.28) / 0.30
                    cv.put(x, y, STRAW * 0.85, 0.3 if k > 0.6 else 0.2 if k > 0.25 else 0.1)
        out.append(cv)
    return out


def shadow():
    """48x20, pivot at its center: a dark middle, a dithered ring, a faint rim."""
    w, h = 48, 20
    cv = Canvas(w, h)
    col = np.array([14, 20, 10], np.float32)
    for y in range(h):
        for x in range(w):
            d = ((x - w / 2 + 0.5) / (w / 2)) ** 2 + ((y - h / 2 + 0.5) / (h / 2)) ** 2
            a = 0.55 if d < 0.62 else (0.44 if (x + y) % 2 == 0 else 0.19) if d < 1 else 0
            if a:
                cv.put(x, y, col, a)
    return cv


def bar():
    """The frame (29x5) and the fill (27x3, pivot at its left middle), light top row."""
    frame, fill = Canvas(29, 5), Canvas(27, 3)
    for y in range(5):
        for x in range(29):
            inside = 0 < x < 28 and 0 < y < 4
            frame.put(x, y, np.array((58, 24, 22) if inside else (16, 11, 7), np.float32))
    for y in range(3):
        for x in range(27):
            fill.put(x, y, np.array((212, 86, 70) if y == 0 else (168, 44, 40), np.float32))
    return frame, fill


def write(art_root):
    out = f"{art_root}/Placeholders"
    os.makedirs(out, exist_ok=True)
    frame, fill = bar()
    sprites = {f"worn_grass_blend_{mask:02d}": (tile, (32, 16)) for mask, tile in enumerate(worn_set())}
    sprites |= {"unit_shadow": (shadow(), (24, 10)), "health_bar_frame": (frame, (0, 2.5)), "health_bar_fill": (fill, (0, 1.5))}
    manifest = {}
    for name, (sprite, pivot) in sprites.items():
        sprite.image().save(f"{out}/{name}.png")
        manifest[name] = {"w": sprite.w, "h": sprite.h, "pivot_x": pivot[0], "pivot_y": pivot[1]}
    with open(f"{out}/visual_pass_m1.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    write(sys.argv[1])
