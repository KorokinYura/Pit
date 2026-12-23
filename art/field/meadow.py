"""The living world's tall grass (M2): meadow grass up to the knee, grass up to the waist, wheat, and the wheat's soil.

Usage: python3 -I meadow.py <art root>   (writes Placeholders/meadow_blades.png with its manifest, Village/Ground/wheat_soil.png
and wheat_soil_blend_00 to _15; art/build.py runs every set)

A clump is what the game repeats: ROOTS art pixels of stalks side by side, whose feet stand in the lowest DEPTH rows, with
room for the blades to lean out on both sides. Clumps stand ROOTS apart in a row and the rows DEPTH apart, so together they
are closed grass. All the clumps are in one texture; the manifest has each clump's rectangle from the lower left and its
pivot, the middle of its lowest row. The wind and the feet that press the grass are the shader's: a clump has no sway mask,
since its blades bend by their height alone.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402
from field_art import DIRT, FINE_TERMS, TH, TW, dual_set, periodic_field, tile_from  # noqa: E402

ROOTS, DEPTH, OVERHANG, GAP, CLUMPS = 16, 4, 4, 2, 8
W = ROOTS + 2 * OVERHANG
FURROWS = 4  # per cell; along x


def ramp(*colors):
    return [tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) for c in colors]


# From the root to the tip.
KNEE = ramp("26301b", "32401f", "3f5228", "4e6431", "5f783a", "738c45", "8ba354", "a9b968")
WAIST = ramp("232d1c", "2f3d22", "3d522c", "4d6635", "5f7a40", "768f4e", "92a662")
STRAW = ramp("463b22", "594b2a", "6e5d33", "86723e", "9d874a", "b29a58", "c6ae6c", "d8c486")
STEM, PANICLE, PANICLE_DARK = (104, 104, 62), (170, 160, 112), (140, 132, 86)


class Clump:
    """One clump's pixels; x from the left of its canvas, up from the foot of the row it stands in."""

    def __init__(self, height):
        self.rgba = np.zeros((height, W, 4), np.uint8)

    def dot(self, x, up, color):
        if 0 <= x < W and 0 <= up < len(self.rgba):
            self.rgba[len(self.rgba) - 1 - up, x] = (*color, 255)


def pick(colors, tone):
    return colors[int(np.clip(round(tone), 0, len(colors) - 1))]


def feet(rng, count):
    """Where the plants of a clump stand, evenly along it with some disorder, the farthest first: (x, up)."""
    xs = OVERHANG + (np.arange(count) + rng.uniform(0.1, 0.9, count)) * ROOTS / count
    ups = rng.permutation(np.arange(count) % DEPTH)
    return sorted(zip(xs, ups), key=lambda foot: -foot[1])


def knee_grass(rng):
    clump = Clump(18 + DEPTH)
    for foot, up in feet(rng, 5):
        for _ in range(int(rng.integers(4, 7))):
            x0, top, lean = foot + rng.uniform(-2.5, 2.5), int(rng.uniform(0.62, 1) * 17), rng.uniform(-4, 4)
            tone = rng.uniform(-1.1, 0.9)
            for k in range(top):
                clump.dot(int(round(x0 + lean * (k / top) ** 1.8)), up + k, pick(KNEE, 1 + k / top * 5 + tone))
    return clump.rgba


def waist_grass(rng):
    """Longer, darker and arching, with pale panicles over it, so that a patch of it is seen from afar."""
    clump = Clump(34 + DEPTH)
    for foot, up in feet(rng, 5):
        for _ in range(int(rng.integers(4, 7))):
            x0, top, lean = foot + rng.uniform(-3, 3), int(rng.uniform(0.6, 0.92) * 33), rng.uniform(-6, 6)
            tone = rng.uniform(-1.2, 0.5)
            for k in range(top):
                f = k / top
                x = int(round(x0 + lean * f ** 2))
                clump.dot(x, up + k, pick(WAIST, f * 5.4 + tone))
                if f < 0.55:
                    clump.dot(x + 1, up + k, pick(WAIST, f * 5.4 + tone - 1))
        if rng.random() < 0.3:
            x0, lean = foot + rng.uniform(-2, 2), rng.uniform(-3, 3)
            side = 1 if lean > 0 else -1
            for k in range(33):
                f = k / 33
                x = int(round(x0 + lean * f ** 2))
                clump.dot(x, up + k, STEM if f < 0.72 else PANICLE)
                if 0.72 <= f < 0.95:
                    clump.dot(x + (side if k % 2 else -side), up + k, PANICLE_DARK)
    return clump.rgba


def wheat(rng):
    """Straight stalks of nearly one height; a fat ear in a herringbone, nodding to one side."""
    clump = Clump(27 + DEPTH)
    for foot, up in feet(rng, 8):
        top, lean, tone, ear = int(rng.integers(20, 26)), rng.uniform(-1.6, 1.6), int(rng.integers(-1, 2)), int(rng.integers(6, 8))
        side = 1 if lean > 0 else -1
        for k in range(top):
            f = k / top
            x = int(round(foot + lean * f ** 1.8))
            grain = k - (top - ear)
            if grain < 0:
                clump.dot(x, up + k, pick(STRAW, 1 + f * 4 + tone * 0.5))
                if k == top // 2:  # a dry leaf
                    clump.dot(x + side, up + k + 1, STRAW[3])
                    clump.dot(x + 2 * side, up + k + 1, STRAW[2])
                continue
            x += side * (grain > ear - 3)
            clump.dot(x, up + k, pick(STRAW, 6 + tone * 0.6) if grain % 2 else STRAW[5])
            clump.dot(x + 1, up + k, STRAW[4] if grain % 2 else STRAW[6])
            if grain == ear - 1:
                clump.dot(x + side, up + k + 1, STRAW[6])
                clump.dot(x + side, up + k + 2, STRAW[5])
    return clump.rgba


KINDS = {"meadow_grass": (knee_grass, 2026), "meadow_grass_high": (waist_grass, 2060), "wheat": (wheat, 2200)}


def sheet():
    """The texture with a row of clumps for every kind, and the manifest's rectangles."""
    rows = {name: [draw(np.random.default_rng(seed + i)) for i in range(CLUMPS)] for name, (draw, seed) in KINDS.items()}
    height = sum(len(row[0]) + GAP for row in rows.values())
    rgba = np.zeros((height, CLUMPS * (W + GAP), 4), np.uint8)
    clumps, top = {}, 0
    for name, row in rows.items():
        tall = len(row[0])
        clumps[name] = []
        for i, clump in enumerate(row):
            left = i * (W + GAP)
            rgba[top:top + tall, left:left + W] = clump
            clumps[name].append({"x": left, "y": height - top - tall, "w": W, "h": tall, "pivot_x": W / 2, "pivot_y": 0})
        top += tall + GAP
    return Image.fromarray(rgba, "RGBA"), {"sheet": "meadow_blades.png", "roots": ROOTS, "depth": DEPTH, "clumps": clumps}


def wheat_soil():
    """Worked earth with furrows along x; both repeat with the cells."""
    earth = periodic_field(57, DIRT, 0.5, 0.06, FINE_TERMS, tufts=0, grain=0.08)
    y, x = np.mgrid[0:TH, 0:TW].astype(np.float32)
    along_y = (-(y - (TH - 1) / 2) / (TH / 2) - (x - (TW - 1) / 2) / (TW / 2)) / 2
    ridge = np.sin(along_y * FURROWS * 2 * np.pi) > -0.2
    return earth * np.where(ridge, 0.78, 0.62)[..., None].astype(np.float32)


def write(art_root):
    field, ground = f"{art_root}/Placeholders", f"{art_root}/Village/Ground"
    os.makedirs(field, exist_ok=True)
    os.makedirs(ground, exist_ok=True)
    blades, manifest = sheet()
    blades.save(f"{field}/meadow_blades.png")
    with open(f"{field}/meadow_blades.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)
    soil = wheat_soil()
    tile_from(soil).image().save(f"{ground}/wheat_soil.png")
    for mask, tile in enumerate(dual_set(soil, 57, rim=0.9)):
        tile.image().save(f"{ground}/wheat_soil_blend_{mask:02d}.png")


if __name__ == "__main__":
    write(sys.argv[1])
