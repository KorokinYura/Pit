"""What ends a map: the young trees of its forest, a hall's stone walls, its floor and its way out, and the mark over a passage.

Usage: python3 -I map_edges.py <art root>   (writes into <art root>/Placeholders/ with map_edges.manifest.json;
art/build.py runs every set)
A tree stands on its cell as the field's props do: pivot x = width / 2, pivot y = 16 px above the sprite's bottom; a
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
from gen import Canvas, crown, hexc, outline_soft, pick, ramp, shadow, trunk, TW, TH  # noqa: E402

STONE = ramp("#17140f", "#221e18", "#2f2a22", "#3d362c", "#4b4337", "#5a5143", "#6a5f50", "#7b6f5e", "#8c7f6c")
WALL_FOOT = 18  # a wall's pivot above its sprite's bottom
MARK_TIP = 3       # the passage mark's pivot, its lowest pixel's foot
HALF = 16          # half a cell, in the props' pixel units (32 to a cell)
THICK = 11         # how deep a wall is
TALL, LOW = 62, 7  # a far wall, a near wall cut low
COURSE = 8.0       # a course of stones
DAYLIGHT = np.array([176, 178, 150], np.float32)      # at the head of the way out's stairs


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


ARCH_WIDE, ARCH_SPRING = 22.0, 33.0     # the opening of the way out: its width and where its arch begins
FRAME = 5.0                             # the dressed stones round it


def _arch(v, z, by=0.0):
    """Whether a place of the wall's face is in the way out's opening, grown by `by`."""
    half = ARCH_WIDE / 2 + by
    return (np.abs(v) < half) & np.where(z > ARCH_SPRING, np.hypot(v, z - ARCH_SPRING) < half, z > -1)


def stairs_up(seed=1):
    """The way out of a hall: a far right wall's strip with an arch in it, and behind it steps that climb toward daylight."""
    p = wall_strip("top_right", seed)
    face = p.pts[0]
    v, z = face[:, 1], face[:, 2]
    frame = _arch(v, z, FRAME)
    turn = np.where(z > ARCH_SPRING, ARCH_WIDE / 2 * np.arctan2(z - ARCH_SPRING, v), np.where(v > 0, z - ARCH_SPRING, ARCH_SPRING - z + ARCH_WIDE * 1.5))
    joint = (turn % 8.5) < 1.1
    rim = ~_arch(v, z, FRAME - 1.2)
    tone = 0.74 + 0.09 * np.sin(np.floor(turn / 8.5) * 2.4)
    pal = np.array(STONE, np.float32)
    dressed = pal[np.clip(np.round(np.where(joint | rim, 0.3, tone) * (len(pal) - 1)), 0, len(pal) - 1).astype(int)]
    face[:, 3:6] = np.where(frame[:, None], dressed, face[:, 3:6])
    p.pts[0] = face[~_arch(v, z)]

    def inside(deep, v, z, shade, warmth):
        """Points behind the face, those seen through the arch; the daylight tints what stands high and deep."""
        deep, v, z, shade, warmth = (np.ravel(a).astype(np.float32) for a in np.broadcast_arrays(deep, v, z, shade, warmth))
        seen = _arch(v - deep, z + deep) & (z + deep < ARCH_SPRING + ARCH_WIDE / 2)
        rgb = pal[np.clip(np.round(shade * (len(pal) - 1)), 0, len(pal) - 1).astype(int)] * (1 - warmth[:, None]) + DAYLIGHT * warmth[:, None]
        p.add(-HALF + deep[seen], v[seen], z[seen], rgb[seen])

    tread, rise, steps, half = 4.4, 4.2, 6, ARCH_WIDE / 2
    for k in range(steps):
        bright, warmth = 0.32 + 0.08 * k, 0.03 * k * k
        a, b = np.meshgrid(np.arange(0, tread, .25), np.arange(-half, half, .25))
        worn = 0.05 * np.sin(b * 0.8 + k * 2)
        inside(k * tread + a, b, (k + 1) * rise, bright + 0.16 + worn + 0.1 * (a < 0.9), warmth)
        b, c = np.meshgrid(np.arange(-half, half, .25), np.arange(0, rise, .25))
        inside(k * tread, b, k * rise + c, bright - 0.08 + 0.04 * np.sin(b * 0.8 + k * 2), warmth * 0.6)
    a, c = np.meshgrid(np.arange(0, steps * tread + 8, .25), np.arange(0, 60, .25))
    courses = ((c % COURSE) < 1.1) | (((a + 5 * (np.floor(c / COURSE) % 2)) % 10) < 1.0)
    inside(a, half, c, np.where(courses, 0.1, 0.24) + 0.05 * (a > 12), 0.02 * np.clip(a - 10, 0, 15))
    b, c = np.meshgrid(np.arange(-half - 1, half + 1, .25), np.arange(0, 60, .25))
    inside(steps * tread + 8, b, c, 0.8, 0.75)
    return p


def rat_bones(seed=5):
    """Gnawed bones on a handful of dirty straw, flat on a floor."""
    p, rng = va.Prop3D(), np.random.default_rng(seed)
    straw, bone = ramp("#261f12", "#372d19", "#493c22", "#5b4b2c", "#6b5a36"), ramp("#3a3326", "#5b523e", "#7b715a", "#968b70", "#aca083")
    for _ in range(60):
        turn, far = rng.uniform(0, 2 * np.pi), rng.uniform(0, 1) ** 0.6
        u, v, way, long = 15 * far * np.cos(turn), 13 * far * np.sin(turn), rng.uniform(0, np.pi), rng.uniform(3, 7)
        va.rod(p, (u, v, 0.3), (u + long * np.cos(way), v + long * np.sin(way), 0.5), 0.35, straw)
    for u, v, way, long in ((-13, 2, 0.4, 10), (6, -13, 1.9, 9), (8, 5, 0.9, 8), (-6, -9, 2.6, 7), (-2, 10, 0.1, 7)):
        end = (u + long * np.cos(way), v + long * np.sin(way), 1.6)
        va.rod(p, (u, v, 1.6), end, 0.6, bone)
        for knob in ((u, v, 1.6), end):
            points, normals, _ = va.ellipsoid_pts(np.array(knob, np.float32), (1.1, 1.1, 1.0), n=400, rng=rng)
            p.solid(points, normals, None, bone, 0.05)
    points, normals, way = va.ellipsoid_pts(np.array([2, -2, 2.2], np.float32), (3.7, 2.8, 2.5), n=2400, rng=rng)
    eyes = (np.hypot(np.abs((way[:, 0] - way[:, 1]) * .707) - .38, way[:, 2] - .15) < .25) & (way[:, 0] + way[:, 1] < 0)
    p.solid(points[~eyes], normals[~eyes], None, bone, 0.06)
    p.add(*points[eyes].T, np.array((24, 18, 14), np.float32))
    return p


def passage_mark():
    """An arrow that points down at an open passage, light gold, lit from the left, in a dark outline."""
    gold, cv = ramp("#7a5320", "#a87a30", "#cf9f45", "#ecc668", "#f8e29c"), Canvas(20, 22)
    for y in range(2, 20):
        half = 3 if y < 10 else 19 - y + 0.0
        half = min(half, 8)
        for x in range(20):
            off = x + 0.5 - 10
            if abs(off) < half:
                rim = half - abs(off) < 1.1
                cv.put(x, y, pick(gold, 0.62 - 0.045 * off + (0.2 if y == 2 or (y == 11 and abs(off) > 3) else 0) - (0.22 if rim and off > 0 else 0)))
    outline_soft(cv, col=hexc("#100b07"))
    return cv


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


def sprites():
    out = {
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
    out["hall_stairs_up"] = va.fit(stairs_up().render(outline=False), 64, 112, WALL_FOOT)
    out["passage_mark"] = passage_mark()
    out["rat_bones"] = va.fit(rat_bones().render(), 64, 40)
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
        manifest[name] = {"w": sprite.w, "h": sprite.h, "pivot_x": sprite.w / 2, "pivot_y": WALL_FOOT if name.startswith("hall") else MARK_TIP if name == "passage_mark" else 16}
    with open(f"{out}/map_edges.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    write(sys.argv[1])
