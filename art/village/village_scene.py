"""Mock of a village corner: field grass/road tiles + the cobble set + the village buildings (placed STRIP BY STRIP,
the way the tilemap will draw them) + props and two people for scale, depth-sorted like the game.

Usage: python3 -I village_scene.py <out png> [<sample root>]   (writes <out>.png and <out>_x2.png; a file the sample root
holds is taken from there, every other one from the repo's Assets/_Pit/Art)
Cell (x, y) -> screen (x - y) * 32, -(x + y) * 16: +x is right-up, +y is left-up; larger x + y is further back.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

OUT = sys.argv[1]
SHIPPED = Path(__file__).resolve().parents[2] / "Assets/_Pit/Art"
SAMPLE = Path(sys.argv[2]) if len(sys.argv) > 2 else SHIPPED


def art(rel):
    return SAMPLE / rel if (SAMPLE / rel).exists() else SHIPPED / rel


vman = json.load(open(art("Village/village.manifest.json")))
N = 18
rng = np.random.default_rng(5)
W, H = N * 64 + 64, N * 32 + 360
img = Image.new("RGBA", (W, H), (16, 20, 12, 255))
ox, oy = W // 2, H - 40


def center(x, y):
    return ox + (x - y) * 32, oy - (x + y) * 16


def tile(n):
    return Image.open(art(f"Placeholders/{n}.png")).convert("RGBA")


def vimg(rel):
    return Image.open(art(f"Village/{rel}")).convert("RGBA")


# ---- layout ----
plaza = {(x, y) for x in range(4, 11) for y in range(3, 9)} - {(4, 3), (10, 3), (4, 8)}
road = {(x, y) for x in range(0, 4) for y in (5, 6)} | {(x, y) for x in (7, 8) for y in range(0, 3)}
dirt = {(x, y) for x in range(11, 16) for y in range(0, 3)}
buildings = [("tavern", 5, 9), ("house_a", 12, 4)]
fields = [("fence", 12, 2), ("fence", 13, 2), ("fence_broken", 14, 2), ("fence_y", 15, 1), ("fence_y", 15, 0),
          ("stump", 2, 8), ("log", 1, 3), ("fence_post", 16, 2)]
props = [("well", 7, 6), ("cart", 10, 3), ("barrels", 4, 10), ("crates", 11, 5), ("barrels", 11, 7)]
decor = [("garden_row", 12, 1), ("garden_row", 13, 1), ("garden_row", 14, 1), ("garden_row", 12, 0), ("garden_row", 13, 0),
         ("garden_row", 14, 0)]
trees = [("tree", 1, 12), ("pine", 2, 15), ("birch", 15, 9), ("tree", 16, 12), ("pine", 13, 15), ("bush", 3, 10),
         ("tree", 0, 2), ("bush", 16, 5)]
people = [(8.4, 4.6, "skin_fair", "hair_short", "cloth_armor"), (5.6, 7.4, "skin_tan", "hair_long", "cloth_armor")]

# ---- ground ----
grass = [tile(f"grass_{c}") for c in "abc"]
details = [tile(n) for n in ("grass_leaves", "grass_twigs", "grass_clover")]
for s_ in range(2 * N - 2, -1, -1):
    for x in range(N):
        y = s_ - x
        if not 0 <= y < N:
            continue
        cx, cy = center(x, y)
        t = details[rng.integers(3)] if rng.random() < 0.15 else grass[rng.integers(3)]
        img.alpha_composite(t, (int(cx - 32), int(cy - 16)))


def blends(cells, load):
    tiles = [load(m) for m in range(16)]
    for i in range(-1, N):
        for j in range(-1, N):
            m = ((i, j) in cells) | ((i + 1, j) in cells) << 1 | ((i, j + 1) in cells) << 2 | ((i + 1, j + 1) in cells) << 3
            if m == 0:
                continue
            cx, cy = center(i, j)
            img.alpha_composite(tiles[m], (int(cx - 32), int(cy - 32)))


blends(dirt, lambda m: tile(f"dirt_blend_{m:02d}"))
blends(road, lambda m: tile(f"road_blend_{m:02d}"))
blends(plaza, lambda m: vimg(f"Ground/cobble_blend_{m:02d}.png"))

# ---- objects, depth-sorted ----
items = []   # (depth, tiebreak, image, x, y)


def add(depth, im, px, py, cx, cy):
    items.append((depth, len(items), im, int(round(cx - px)), int(round(cy - (im.height - py)))))


for key, bx, by in buildings:
    e = vman["buildings"][key]
    sheet = vimg(e["sheet"])
    for st in e["strips"]:
        x0, y0, w, h = st["rect"]
        strip = sheet.crop((x0, y0, x0 + w, y0 + h))
        u, v = st["cell"]
        cx, cy = center(bx + u, by + v)
        add(bx + u + by + v, strip, st["pivot"][0], st["pivot"][1], cx, cy)
for key, x, y in props + decor:
    e = vman["objects"][key]
    im = vimg(e["file"])
    cx, cy = center(x, y)
    add(x + y + (0.5 if e.get("layer") == "Decor" else 0), im, e["pivot"][0], e["pivot"][1], cx, cy)
for key, x, y in fields:
    e = vman["field"][key]
    im = vimg(e["file"])
    cx, cy = center(x, y)
    add(x + y, im, e["pivot"][0], e["pivot"][1], cx, cy)
for key, x, y in trees:
    im = tile(key)
    cx, cy = center(x, y)
    add(x + y, im, im.width / 2, 16, cx, cy)

uman = json.load(open(art("Units/units.manifest.json")))


def frame(sheet, tint=None):
    im = Image.open(art(f"Units/{sheet}.png")).convert("RGBA").crop((0, 0, 82, 116))
    if tint:
        a = np.asarray(im).astype(np.float32)
        a[..., :3] *= np.array(tint, np.float32) / 255.0
        im = Image.fromarray(a.clip(0, 255).astype(np.uint8))
    return im


for x, y, skin, hair, armor in people:
    p = frame("body_female" if hair == "hair_long" else "body_male", uman["appearance"]["skinTones"][skin])
    for layer in ("cloth_boots", armor, hair):
        if layer:
            p.alpha_composite(frame(layer, (120, 86, 52) if layer.startswith("hair") else None))
    p = p.resize((41, 58), Image.NEAREST)
    cx, cy = center(x, y)
    add(x + y - 0.01, p, 20.5, 0, cx, cy + 0)

for _, _, im, px, py in sorted(items, key=lambda t: (-t[0], t[1])):
    img.alpha_composite(im, (px, py))

bbox = img.getbbox()
img = img.crop((0, max(0, bbox[1] - 4), W, H))
img.save(OUT)
z = img.resize((img.width * 2, img.height * 2), Image.NEAREST)
z.save(OUT.replace(".png", "_x2.png"))
