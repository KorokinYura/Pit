"""What ends a map: the low growth of its near sides, a hall's stone walls and its floor (the visual pass, M3).

Usage: python3 -I map_edges.py <art root>   (writes into <art root>/Placeholders/ with map_edges.manifest.json;
art/build.py runs every set)
A thicket stands on its cell as the field's props do: pivot x = width / 2, pivot y = 16 px above the sprite's bottom; a
wall's pivot is 18 px up, since it reaches to its cell's nearest corner. A wall strip is one
cell long and stands on the first cells outside the floor; strips side by side make one wall.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path[:0] = [HERE, os.path.join(HERE, "../village")]
import numpy as np  # noqa: E402
import field_art as fa  # noqa: E402
import village_art as va  # noqa: E402
from gen import Canvas, crown, hexc, outline_soft, pick, ramp, shadow, trunk, LEAF, TW, TH  # noqa: E402

BRAMBLE = ramp("#141d10", "#1c2814", "#27341a", "#344422", "#43552b", "#546734", "#677a40", "#7d904d")
STONE = ramp("#17140f", "#221e18", "#2f2a22", "#3d362c", "#4b4337", "#5a5143", "#6a5f50", "#7b6f5e", "#8c7f6c")
WALL_FOOT = 18  # a wall's pivot above its sprite's bottom
HALF = 16          # half a cell, in the props' pixel units (32 to a cell)
THICK = 11         # how deep a wall is
TALL, LOW = 62, 7  # a far wall, a near wall cut low
COURSE = 8.0       # a course of stones


def thicket(seed, clumps, pal, twigs=0):
    """A low, dense bush that fills its cell; clumps are (dx, up, rx, ry), the farther first."""
    rng = np.random.default_rng(seed)
    cv, cx, by = fa.prop_canvas(92, 64)
    shadow(cv, cx + 3, by, 37, 9)
    for _ in range(twigs):
        x, lean = cx + rng.uniform(-26, 26), rng.uniform(-0.5, 0.5)
        for step in range(int(rng.integers(16, 26))):
            cv.put(x + lean * step, by - 8 - step, pick(fa.DEAD, 0.35 + 0.3 * rng.random()))
    for dx, up, rx, ry in clumps:
        crown(cv, rng, cx + dx, by - up, rx, ry, lobes=6, lift=-0.05, pal=pal)
    outline_soft(cv)
    return cv


def young_tree(seed, birch=False):
    """A tree of a man's height and a half, its crown starting low."""
    rng = np.random.default_rng(seed)
    cv, cx, by = fa.prop_canvas(80, 124)
    shadow(cv, cx + 5, by - 1, 24, 7)
    trunk(cv, rng, cx, by, by - 60, 6, 3, birch=birch)
    if birch:
        crown(cv, rng, cx, by - 54, 22, 36, lobes=16, pal=fa.BIRCH_LEAF, density=0.85)
    else:
        crown(cv, rng, cx, by - 56, 29, 30, lobes=11)
    outline_soft(cv)
    return cv


def tall_bush(seed):
    """A bush as high as a man, many thin stems from one root."""
    rng = np.random.default_rng(seed)
    cv, cx, by = fa.prop_canvas(88, 92)
    shadow(cv, cx + 4, by, 33, 9)
    for dx, up, rx, ry in ((1, 42, 21, 20), (-15, 27, 20, 18), (16, 25, 20, 17), (0, 13, 30, 14)):
        crown(cv, rng, cx + dx, by - up, rx, ry, lobes=8, lift=-0.03)
    outline_soft(cv)
    return cv


def masonry(seed, light):
    """Stones in courses, half a stone shifted row by row. A stone that crosses the strip's end has the same tone in every
    strip, so strips of any seed join without a seam."""
    tones = np.random.default_rng(seed).uniform(-0.11, 0.11, (32, 2))
    joint = np.random.default_rng(5).uniform(-0.07, 0.07, 32)
    grain = np.random.default_rng(seed + 1).uniform(-0.05, 0.05, (128, 128))

    def tex(face, s, t):
        s, t = np.ravel(s), np.ravel(t)
        if face == "t":
            shade = np.full(s.shape, 0.16) + grain[(t * 2).astype(int) % 128, (s * 2).astype(int) % 128] * 0.6
        else:
            row = np.floor(t / COURSE).astype(int) % 32
            along = s / 16.0 + (row % 2) * 0.5
            stone = np.floor(along).astype(int)
            crosses = (row % 2 == 1) & ((stone == 0) | (stone == 2))
            tone = np.where(crosses, joint[row], tones[row, stone % 2])
            into, up = (along - stone) * 16, t - np.floor(t / COURSE) * COURSE
            shade = light + tone + grain[(t * 2).astype(int) % 128, (s * 2).astype(int) % 128]
            shade = np.where(up > COURSE - 1.6, shade + 0.09, shade)
            shade = np.where((into < 1.1) | (up < 1.1), light - 0.24, shade)
            # Damp and dirt gather at the foot.
            shade -= np.clip(1 - t / 14, 0, 1) * 0.13
        pal = np.array(STONE, np.float32)
        return pal[np.clip(np.round(shade * (len(pal) - 1)), 0, len(pal) - 1).astype(int)]

    return tex


LIT, SHADED = 0.62, 0.42   # the faces that look left and right on the screen


def wall_strip(side, seed, extra=None):
    """One cell of a wall: 'top_right' and 'top_left' stand tall behind the floor, 'bottom_left' and 'bottom_right' are cut low."""
    p = va.Prop3D()
    lit, shaded = masonry(seed, LIT), masonry(seed, SHADED)

    def tex(face, s, t):
        return (shaded if face == "r" else lit)(face, s, t)

    length = 2 * HALF
    if side == "top_right":
        p.box(-HALF, -HALF, 0, THICK, length, TALL, tex)
    elif side == "top_left":
        p.box(-HALF, -HALF, 0, length, THICK, TALL, tex)
    elif side == "bottom_left":
        p.box(HALF - THICK, -HALF, 0, THICK, length, LOW, tex)
    else:
        p.box(-HALF, HALF - THICK, 0, length, THICK, LOW, tex)
    if extra:
        extra(p, side)
    return p


def corner(which):
    """The piece where two walls meet, on the cell diagonal to the floor's corner."""
    p = va.Prop3D()
    lit, shaded = masonry(3, LIT), masonry(3, SHADED)

    def tex(face, s, t):
        return (shaded if face == "r" else lit)(face, s, t)

    u = HALF - THICK if which in ("bottom", "left") else -HALF
    v = HALF - THICK if which in ("bottom", "right") else -HALF
    p.box(u, v, 0, THICK, THICK, LOW if which == "bottom" else TALL, tex)
    return p


def torch(p, side):
    """A torch in an iron ring, on the middle of a far wall."""
    flame = ramp("#8a2f12", "#c4551a", "#e88a2c", "#f6c25a", "#fdeaa6")
    along_u = side == "top_left"
    out = -HALF - 2.5

    def at(offset, z):
        return (offset, out, z) if along_u else (out, offset, z)

    va.beam(p, at(0, 27), at(0, 37), 2.4, 2.4, fa.WOOD)
    rng = np.random.default_rng(12)
    for z in np.arange(36, 47, 0.3):
        t = (z - 36) / 11
        width = 2.9 * np.sin(np.pi * min(t * 0.75 + 0.22, 1))
        for offset in np.arange(-width, width + 0.1, 0.3):
            u, v, _ = at(offset, z)
            heat = 1 - t * 0.7 - abs(offset) / 4.5 + rng.uniform(-0.1, 0.1)
            p.add(np.array([u]), np.array([v]), np.array([z]), pick(flame, heat))


def flagstones(seed, base):
    """A floor of big square flags, four to a cell, cut to the ground diamond."""
    rng = np.random.default_rng(seed)
    tones = rng.uniform(-0.07, 0.07, (2, 2))
    grain = rng.uniform(-0.045, 0.045, (TH, TW))
    chips = {(int(rng.integers(8, 56)), int(rng.integers(6, 26))) for _ in range(5)}
    cv = Canvas(TW, TH)
    for y in range(TH):
        for x in range(TW):
            if not fa.DMASK[y, x]:
                continue
            a, b = (x + 0.5 - TW / 2) / 32, (TH / 2 - y - 0.5) / 16
            u, v = (a + b) / 2 + 0.5, (b - a) / 2 + 0.5
            i, j = min(int(u * 2), 1), min(int(v * 2), 1)
            into = min(u * 2 - i, v * 2 - j)
            shade = base + tones[max(i, 0), max(j, 0)] + grain[y, x]
            if into < 0.075:
                shade = base - 0.17
            elif into < 0.17:
                shade += 0.06
            if (x, y) in chips or (x - 1, y) in chips:
                shade -= 0.12
            cv.put(x, y, pick(STONE, shade))
    return cv


def shade():
    """The ground's diamond in plain white; the game tints it with the darkness."""
    cv = Canvas(TW, TH)
    for y, x in zip(*np.nonzero(fa.DMASK)):
        cv.put(x, y, np.array((255, 255, 255), np.float32))
    return cv


def sprites():
    out = {
        "edge_shade": shade(),
        "thicket_a": thicket(41, ((-17, 11, 21, 15), (17, 10, 22, 14), (0, 6, 24, 13)), LEAF),
        "thicket_b": thicket(42, ((-14, 12, 23, 14), (15, 11, 22, 15), (-2, 5, 26, 11)), BRAMBLE, twigs=4),
        "thicket_c": thicket(43, ((-10, 10, 26, 15), (20, 7, 19, 11), (2, 4, 18, 9)), LEAF, twigs=2),
        "tall_bush": tall_bush(44),
        "young_tree": young_tree(45),
        "young_birch": young_tree(46, birch=True),
        "young_pine": fa.pine(47, size=(72, 132), tiers_count=6, reach=(5, 22), foot=14, trunk_width=6),
        "floor": flagstones(61, 0.42),
        "floor_dark": flagstones(62, 0.35),
        "floor_light": flagstones(63, 0.48),
    }
    for side in ("top_right", "top_left"):
        for name, seed, extra in (("a", 1, None), ("b", 2, None), ("torch", 4, torch)):
            out[f"hall_wall_{side}_{name}"] = va.fit(wall_strip(side, seed, extra).render(outline=False), 64, 112, WALL_FOOT)
    for side in ("bottom_left", "bottom_right"):
        out[f"hall_wall_{side}"] = va.fit(wall_strip(side, 1).render(outline=False), 64, 48, WALL_FOOT)
    for which in ("top", "left", "right", "bottom"):
        out[f"hall_wall_corner_{which}"] = va.fit(corner(which).render(outline=False), 64, 48 if which == "bottom" else 112, WALL_FOOT)
    return out


def write(art_root):
    out = f"{art_root}/Placeholders"
    os.makedirs(out, exist_ok=True)
    manifest = {}
    for name, sprite in sprites().items():
        sprite.image().save(f"{out}/{name}.png")
        manifest[name] = {"w": sprite.w, "h": sprite.h, "pivot_x": sprite.w / 2, "pivot_y": WALL_FOOT if name.startswith("hall") else 16}
    with open(f"{out}/map_edges.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    write(sys.argv[1])
