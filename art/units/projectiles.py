"""Projectiles in flight: the plain arrow and the arcane arrow (Plan 06 M5), a staff's spark (M6), the
healer's bolt of light (M7), the frost arrow (Plan 07 M1), the ice spike (M2), each one sprite pointing right; and the
spark as lightning (M2), a clip of sprites that breaks anew in each frame.

The game turns a projectile toward where it flies, so every sprite but the lightning's is the same above and below
its middle row and nothing is lit from one side; its pivot is the middle of the canvas.

Usage: python3 -I projectiles.py <art root>   writes <art root>/Projectiles/*.png and projectiles.manifest.json
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parents[1] / "field"))
from spells import Brush, jagged, lightning
from hit_effects import Sheet

LIGHTNING = ("spark_bolt", 4, 24)      # its name, frames, frames a second
PIXELS_PER_UNIT = 64   # the map tiles' grid: a projectile's pixels are as big as a unit's
COLORS = {
    "o": (26, 20, 18, 255),        # the units' outline
    "w": (150, 104, 60, 255), "d": (114, 76, 44, 255),        # shaft, its darker end
    "S": (230, 234, 238, 255), "s": (166, 172, 182, 255),     # steel head
    "F": (214, 200, 172, 255), "f": (168, 150, 122, 255),     # goose feathers
    "O": (44, 30, 110, 255),       # the arcane arrow's outline: deep violet
    "W": (255, 255, 255, 255), "L": (206, 204, 255, 255), "V": (140, 128, 255, 255), "D": (92, 70, 220, 255),
    "g": (122, 104, 255, 110), "h": (122, 104, 255, 52),      # its glow, two strengths
    "E": (96, 24, 18, 255), "R": (186, 48, 26, 255), "A": (238, 118, 36, 255),        # fire, its dark edge inward
    "Y": (255, 200, 82, 255), "H": (255, 248, 214, 255),
    "e": (240, 104, 34, 110), "a": (240, 104, 34, 52),        # its glow
    "k": (92, 104, 118, 255), "b": (168, 186, 196, 255), "P": (226, 234, 232, 255),   # the spark: pale, almost grey
    "c": (190, 208, 214, 90),
    "1": (168, 118, 46, 255), "2": (238, 194, 92, 255), "3": (255, 238, 166, 255),    # light: gold, white in the middle
    "4": (255, 222, 130, 96), "5": (255, 222, 130, 46),       # its glow
    "q": (28, 62, 96, 255), "i": (74, 140, 190, 255), "I": (142, 208, 236, 255), "J": (222, 246, 255, 255),   # ice, its dark edge first
    "n": (170, 224, 246, 100), "m": (170, 224, 246, 46),      # the cold round it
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
    "frost_arrow": """
........J.......mmmm........
...............mnnnnmm......
.mmmm.....J..mmnqqqnnnmm....
mqqqqm.....mmnnnqJIqqnnnmm..
mqJIIqmmmmmnnnnnqJJIIqqnnnm.
.mqJIIqqqqqqqqqqqWJJIIIqqnnm
.nqiJJIIIJIIIJIIJWWWWJJIIqqm
nqiIJJJJJJJJJJJJJWWWWWWWWJJq
""",
    "fireball": """
...............aaaaaaaaa....
..........a..aaeeEEEEeeeaa..
...aRa..aaeaaeEERRRRREEeea..
........aeRReERRAAAAARREeea.
..aa..eeeeRRRRAAYYYYYAARREe.
.RR.aRRReeRRAAAYYHHHYYYAAREe
...eeRRAARRAAAYYHHHHHHYYARE.
.aa...RRAAAAAYYYHHHHHHHYYARE
aeRRRAAAYYYYYYYHHHHHHHHYYARE
""",
    "spark": """
...........c....
..c.......cbc...
.....ckc.cbPbcc.
.kcc...kbPPPPPbc
c..kkbbbbPPPPPPb
""",
    "ice_spike": """
.......................qqqqq........
......n........m.....qqJIIiqqqq.....
..m.......J......m.qqJJIIIIIiiiqqqq.
......m......nnnnJqJJIIIIIIIIIIiiiiq
.n..m...nnnJJJJJJWWWWWWWWWWWWWWWJJJJ
""",
    "holy_bolt": """
...............5......
.............554......
..........555542455...
......5.5544444234455.
.5..55444444112332145.
..4.1.111222223WWW3214
4.112222333333WWWWWW32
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


def bolt(count):
    """Lightning in flight, its point ahead and two forks behind it."""
    sheet = Sheet(count, 48, 32, (24, 16))
    for i in range(count):
        b, rng = Brush(sheet, i), np.random.default_rng(1200 + i)
        for side in (-1, 1):
            fork = np.array((18 - rng.uniform(8, 13), 0))
            lightning(b, jagged(rng, fork, fork + (-rng.uniform(5, 10), side * rng.uniform(6, 10)), 2.4))
        lightning(b, jagged(rng, (-14, 0), (18, 0), 4.4), True)
    return [Image.fromarray(frame.round().astype(np.uint8), "RGBA") for frame in sheet.frames]


def write(art_root):
    out = Path(art_root) / "Projectiles"
    out.mkdir(parents=True, exist_ok=True)
    lightning_name, count, rate = LIGHTNING
    clip = {f"{lightning_name}_{i}": image for i, image in enumerate(bolt(count))}
    images = {**{name: draw(name) for name in HALVES}, **clip}
    sprites = {}
    for name, image in images.items():
        image.save(out / f"{name}.png")
        sprites[name] = {"file": f"Projectiles/{name}.png", "size": list(image.size), "pivot": [0.5, 0.5]}
    manifest = {"pixelsPerUnit": PIXELS_PER_UNIT, "filter": "point", "pointsTo": "right", "sprites": sprites,
                "clips": {lightning_name: {"framesPerSecond": rate, "frames": list(clip)}}}
    (out / "projectiles.manifest.json").write_text(json.dumps(manifest, indent=1), newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
