"""Projectiles in flight (Plan 06 M5): the plain arrow and the arcane arrow, each one sprite pointing right.

The game turns a projectile toward where it flies, so every sprite is the same above and below its middle row and
nothing on it is lit from one side; its pivot is the middle of the canvas.

Usage: python3 -I projectiles.py <art root>   writes <art root>/Projectiles/*.png and projectiles.manifest.json
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

PIXELS_PER_UNIT = 64   # the map tiles' grid: a projectile's pixels are as big as a unit's
COLORS = {
    "o": (26, 20, 18, 255),        # the units' outline
    "w": (150, 104, 60, 255), "d": (114, 76, 44, 255),        # shaft, its darker end
    "S": (230, 234, 238, 255), "s": (166, 172, 182, 255),     # steel head
    "F": (214, 200, 172, 255), "f": (168, 150, 122, 255),     # goose feathers
    "O": (44, 30, 110, 255),       # the arcane arrow's outline: deep violet
    "W": (255, 255, 255, 255), "L": (206, 204, 255, 255), "V": (140, 128, 255, 255), "D": (92, 70, 220, 255),
    "g": (122, 104, 255, 110), "h": (122, 104, 255, 52),      # its glow, two strengths
}
# The upper half of each sprite down to its middle row; the lower half mirrors it.
HALVES = {
    "arrow": """
.oooo..............o....
oFfFfo............oso...
.ofFfFoooooooooooooSSso.
..ddddwwwwwwwwwwwwwSSSSo
""",
    "arcane_arrow": """
..................hhhhhh....
........hhhh...hhhggggghh...
....hhhhggggghhggggOOOggghh.
.hh...hggggVVgggggOVVVOOggh.
....gggVVggggVVVVVOVLLLVOOgh
.ggg..ggggVVVLLLLLLLWWWWLVOg
..DDVVVVLLLLLLWWWWWWWWWWWWLO
""",
}


def draw(name):
    rows = HALVES[name].strip("\n").split("\n")
    rows += rows[-2::-1]
    rgba = np.zeros((len(rows), len(rows[0]), 4), np.uint8)
    for y, row in enumerate(rows):
        for x, mark in enumerate(row):
            if mark != ".":
                rgba[y, x] = COLORS[mark]
    return Image.fromarray(rgba, "RGBA")


def write(art_root):
    out = Path(art_root) / "Projectiles"
    out.mkdir(parents=True, exist_ok=True)
    sprites = {}
    for name in HALVES:
        image = draw(name)
        image.save(out / f"{name}.png")
        sprites[name] = {"file": f"Projectiles/{name}.png", "size": list(image.size), "pivot": [0.5, 0.5]}
    manifest = {"pixelsPerUnit": PIXELS_PER_UNIT, "filter": "point", "pointsTo": "right", "sprites": sprites}
    (out / "projectiles.manifest.json").write_text(json.dumps(manifest, indent=1), newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
