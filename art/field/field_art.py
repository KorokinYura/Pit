"""The field's art: ground tiles, dual-grid blends, trees, rocks, bushes and small decor.

Usage: python3 -I field_art.py <art root>   (writes <art root>/Placeholders/*.png; art/build.py runs every set)
Props stand on their cell: pivot x = width / 2, pivot y = 16 px above the sprite's bottom
(the wall's foot). Ground tiles are 64x32 diamonds, seamless on the isometric lattice.
The fences, the log and the stump are drawn by ../village/village_art.py.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np  # noqa: E402
import gen  # noqa: E402
from gen import (Canvas, hexc, ramp, pick, shadow, crown, trunk, branch, outline_soft,  # noqa: E402
                 lattice_noise, LATTICE, TW, TH, GRASS, DIRT, ROCK, TUFTS)

FOOT = 16

PINE = ramp("#0d1712", "#132219", "#1a2e20", "#233b27", "#2e4a2f", "#3b5a37", "#4b6c40", "#5f804b", "#779655")
BIRCH_LEAF = ramp("#1e2a12", "#2c3a17", "#3d4d1e", "#526427", "#687c31", "#80943c", "#9aac4a", "#b6c35c", "#cdd472")
DEAD = ramp("#1a1611", "#29231c", "#3a3229", "#4b4236", "#5e5445", "#736856")
WOOD = ramp("#1f150d", "#2f2114", "#40301d", "#523e27", "#665033", "#7c6340", "#93794f")
ROAD = ramp("#2c241a", "#3a3022", "#483c2b", "#574934", "#65563d", "#746447", "#857453")
GRASS_DARK = ramp("#1d2616", "#242f1a", "#2c3920", "#344426", "#3d4f2c", "#475a32", "#526638", "#5f7340", "#6d8048")
GRASS_DRY = ramp("#3e3d26", "#4c4a2d", "#5a5734", "#66633c", "#737043", "#807d4a", "#8f8a53", "#9e985c", "#b0a96a")
LEAVES = ramp("#5a3a1a", "#7a4e1e", "#9a6426", "#b87e30", "#8a5a2a", "#6e7a2e")


def prop_canvas(w, h):
    cv = Canvas(w, h)
    return cv, w / 2, h - FOOT  # foot point in image coordinates (y down)


# ---------------- ground ----------------

def diamond_mask():
    cx, cy = TW / 2 - 0.5, TH / 2 - 0.5
    m = np.zeros((TH, TW), bool)
    for y in range(TH):
        for x in range(TW):
            m[y, x] = abs(x - cx) / (TW / 2) + abs(y - cy) / (TH / 2) <= 1.0
    return m


DMASK = diamond_mask()


def periodic_field(seed, pal, base_t, amp, terms, tufts, grain=0.05, tuft_offsets=(3, 1, -2)):
    """A lattice-periodic texture as a TWxTH array of colors (the tile's own window)."""
    rng = np.random.default_rng(seed)
    big = Canvas(TW * 3, TH * 3)
    f = lattice_noise(rng, terms)
    # Per-pixel grain must be periodic too: build it on one tile and wrap through the lattice.
    grain_tile = rng.normal(0, grain, (TH, TW // 2))
    for y in range(big.h):
        for x in range(big.w):
            k = x // (TW // 2)
            g = grain_tile[(y - (TH // 2) * k) % TH, x % (TW // 2)]
            t = base_t + amp * f(x, y) + g
            big.put(x, y, pick(pal, float(np.clip(t, 0, 1))))

    def translates(px, py):
        for a in range(-4, 5):
            for b in range(-4, 5):
                yield px + a * LATTICE[0][0] + b * LATTICE[1][0], py + a * LATTICE[0][1] + b * LATTICE[1][1]

    for _ in range(tufts):
        px, py = rng.uniform(0, TW), rng.uniform(0, TH)
        shape = TUFTS[rng.integers(len(TUFTS))]
        t = base_t + rng.normal(0, 0.08)
        for qx, qy in translates(px, py):
            for sy, row in enumerate(shape):
                for sx, ch in enumerate(row):
                    if ch == ".":
                        continue
                    off = {"H": tuft_offsets[0], "B": tuft_offsets[1], "D": tuft_offsets[2]}[ch]
                    idx = int(np.clip(round(t * (len(pal) - 1)) + off, 0, len(pal) - 1))
                    big.put(qx + sx, qy + sy, pal[idx])
    return big.rgb[TH:2 * TH, TW:2 * TW].copy()


GRASS_TERMS = [(1, 0, 0.5), (0, 1, 0.5), (1, 1, 0.35), (2, 1, 0.25), (1, 2, 0.25), (3, 2, 0.15)]
DIRT_TERMS = [(1, 0, 0.5), (0, 1, 0.5), (2, 1, 0.3), (1, 2, 0.3), (3, 1, 0.2)]
FINE_TERMS = [(3, 1, 0.4), (1, 3, 0.4), (3, 2, 0.35), (2, 3, 0.35), (4, 1, 0.25), (5, 3, 0.2)]


def tile_from(rgb, alpha=None):
    cv = Canvas(TW, TH)
    cv.rgb[:] = rgb
    cv.a[:] = DMASK.astype(np.float32) if alpha is None else alpha * DMASK
    return cv


def grass_variant(base, seed, extras=None):
    rgb = base.copy()
    rv = np.random.default_rng(seed)
    cx, cy = TW / 2 - 0.5, TH / 2 - 0.5
    for _ in range(34):
        px, py = rv.uniform(8, TW - 12), rv.uniform(3, TH - 7)
        if abs(px + 1 - cx) / (TW / 2) + abs(py + 1 - cy) / (TH / 2) > 0.6:
            continue
        shape = TUFTS[rv.integers(len(TUFTS))]
        t = 0.42 + rv.normal(0, 0.1)
        for sy, row in enumerate(shape):
            for sx, ch in enumerate(row):
                if ch == ".":
                    continue
                off = {"H": 3, "B": 1, "D": -2}[ch]
                idx = int(np.clip(round(t * (len(GRASS) - 1)) + off, 0, len(GRASS) - 1))
                x, y = int(px + sx), int(py + sy)
                if 0 <= x < TW and 0 <= y < TH:
                    rgb[y, x] = GRASS[idx]
    if extras:
        extras(rgb, rv)
    return rgb


def speckled(terrain, pal, seed):
    """The terrain with pebbles and dark specks, repeated on the lattice so they continue across tiles."""
    rng = np.random.default_rng(seed + 1)
    rgb = terrain.copy()
    for px, py, kind in [(rng.uniform(0, TW), rng.uniform(0, TH), rng.integers(3)) for _ in range(14)]:
        for a in range(-2, 3):
            for b in range(-2, 3):
                x = int(px + a * LATTICE[0][0] + b * LATTICE[1][0])
                y = int(py + a * LATTICE[0][1] + b * LATTICE[1][1])
                if not (0 <= x < TW - 1 and 0 <= y < TH - 1):
                    continue
                if kind == 0:
                    rgb[y, x] = pal[6]
                    rgb[y + 1, x] = pal[1]
                elif kind == 1:
                    rgb[y, x] = pal[1]
                else:
                    rgb[y, x] = rgb[y, x + 1] = pal[5]
                    rgb[y + 1, x] = rgb[y + 1, x + 1] = pal[2]
    return rgb


def worn_grass(base, seed):
    def extras(rgb, rv):
        nf = lattice_noise(rv, [(2, 1, 0.5), (1, 2, 0.5), (3, 2, 0.3)])
        cx, cy = TW / 2 - 0.5, TH / 2 - 0.5
        for y in range(TH):
            for x in range(TW):
                u = abs(x - cx) / (TW / 2) + abs(y - cy) / (TH / 2)
                if u > 0.7:
                    continue
                s = 0.6 * (1 - u / 0.7) + 0.35 * nf(x, y) + rv.normal(0, 0.05)
                if s > 0.42:
                    rgb[y, x] = pick(DIRT, float(np.clip(0.45 + 0.2 * nf(x * 2, y * 2), 0, 1))) * (0.85 if s < 0.5 else 1)
    return grass_variant(base, seed, extras)


# ---------------- props ----------------

def oak(seed):
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(144, 216)
    shadow(cv, cx + 10, by - 1, 52, 11)
    top = by - 60
    trunk(cv, rng, cx, by, top, 14, 9)
    # Its top goes on into the crown, with a generator of its own: the crown's shape hangs on what rng has drawn.
    trunk(cv, np.random.default_rng(seed + 1), cx, top - 1, top - 14, 9, 8, roots=False)
    branch(cv, cx - 2, top + 14, cx - 24, top - 10, 5)
    branch(cv, cx + 3, top + 10, cx + 26, top - 14, 5)
    crown(cv, rng, cx, by - 112, 62, 62, lobes=22)
    outline_soft(cv)
    return cv


def pine(seed, size=(112, 232), tiers_count=8, reach=(8, 40), foot=30, trunk_width=10, pal=PINE):
    """A pine: its tiers' reach from the top one to the added at the lowest, whose edge hangs foot above the ground."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(*size)
    shadow(cv, cx + 8, by - 1, 34 * sum(reach) / 48, 9 * sum(reach) / 48)
    trunk(cv, rng, cx, by, by - foot - 30, trunk_width, trunk_width * 0.6)
    tiers = []
    n = tiers_count
    top_y, bottom_y = by - (size[1] - 26), by - foot
    for k in range(n):
        t = k / (n - 1)  # 0 top .. 1 bottom
        yb = top_y + 22 + t * (bottom_y - top_y - 22)
        yt = yb - (20 + 14 * t)
        r = reach[0] + reach[1] * t ** 0.85
        tiers.append((yt, yb, r))
    wob = lattice_noise(np.random.default_rng(seed + 3), [(3, 1, 0.6), (5, 2, 0.4)])

    def member(x, y):
        best = None
        for k, (yt, yb, r) in enumerate(tiers):
            if yt <= y <= yb:
                f = (y - yt) / (yb - yt)
                half = r * (0.25 + 0.75 * f ** 0.7) + 2.5 * wob(x * 1.7, y * 1.3)
                # Drooping tips: the tier's lower edge curves down toward the outside.
                if abs(x - cx) <= half and y <= yb - 4 * (1 - abs(x - cx) / max(1, r)) + 4:
                    best = (k, f, (x - cx) / max(1.0, half))
        return best

    for y in range(int(top_y - 4), int(bottom_y + 6)):
        for x in range(int(cx - 52), int(cx + 53)):
            if member(x, y):
                cv.put(x, y, pal[1])
    pts = []
    yy = top_y - 4
    while yy < bottom_y + 6:
        xx = cx - 52
        while xx < cx + 52:
            px, py = xx + rng.uniform(-1, 1), yy + rng.uniform(-1, 1)
            if member(px, py):
                pts.append((px, py))
            xx += 2.2
        yy += 2.2
    jit = {q: rng.uniform(-2, 2) for q in pts}
    pts.sort(key=lambda q: q[1] + jit[q])
    for px, py in pts:
        k, f, u = member(px, py)
        t = 0.75 - 0.55 * f - 0.3 * max(0.0, u) + 0.12 * max(0.0, -u) + 0.12 * (1 - k / 7) + rng.normal(0, 0.07)
        shape = [".H.", "HBB", "BBD", ".D."] if rng.random() < 0.5 else ["H..", "BHB", "DBB", ".DD"]
        base = float(np.clip(t, 0, 1)) * (len(pal) - 1)
        for sy, row in enumerate(shape):
            for sx, ch in enumerate(row):
                if ch == ".":
                    continue
                off = {"H": 1.3, "B": 0.0, "D": -1.6}[ch]
                cv.put(px + sx - 1, py + sy - 1, pal[int(np.clip(round(base + off), 0, len(pal) - 1))])
    outline_soft(cv)
    return cv


def birch(seed):
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(128, 216)
    shadow(cv, cx + 6, by - 1, 34, 9)
    # One slim white trunk per cell; the crown reaches low, so the trunk shows only a short way.
    trunk(cv, rng, cx, by, by - 84, 9, 5, birch=True)
    crown(cv, rng, cx + 1, by - 108, 44, 74, lobes=16, pal=BIRCH_LEAF, density=0.8)
    outline_soft(cv)
    return cv


def limb(cv, rng, x, y, ang, length, width, pal, depth, tips):
    """A tapered, slightly bending limb drawn as overlapping discs lit from the left; branches at its end."""
    steps = max(2, int(length))
    w0 = width
    for i in range(steps):
        t = i / steps
        ang += rng.normal(0, 0.05)
        x += math.cos(ang)
        y -= math.sin(ang)
        r = max(0.5, (w0 * (1 - 0.45 * t)) / 2)
        for yy in range(int(-r - 1), int(r + 2)):
            for xx in range(int(-r - 1), int(r + 2)):
                if xx * xx + yy * yy <= r * r + 0.3:
                    u = (xx + r) / (2 * r + 0.01)
                    c = 0.78 - 0.7 * u + rng.normal(0, 0.05)
                    cv.put(x + xx, y + yy, pick(pal, float(np.clip(c, 0, 1))))
    end_w = w0 * 0.55
    if depth == 0 or end_w < 1.2:
        tips.append((x, y, ang))
        return
    kids = 2 if rng.random() < 0.75 else 3
    spread = rng.uniform(0.35, 0.6)
    for k in range(kids):
        a = ang + (k - (kids - 1) / 2) * spread * 2 / max(1, kids - 1) + rng.normal(0, 0.1)
        limb(cv, rng, x, y, a, length * rng.uniform(0.62, 0.8), end_w * rng.uniform(0.85, 1.0), pal, depth - 1, tips)


def dead_tree(seed):
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(128, 200)
    shadow(cv, cx + 8, by - 1, 30, 8, alpha=0.35)
    tips = []
    trunk(cv, rng, cx, by, by - 70, 14, 10, pal=DEAD)
    # Main fork at the trunk's top: two or three thick limbs that bend outward and up.
    limb(cv, rng, cx - 1, by - 68, math.pi / 2 + 0.38, 36, 8, DEAD, 3, tips)
    limb(cv, rng, cx + 1, by - 70, math.pi / 2 - 0.32, 40, 8, DEAD, 3, tips)
    limb(cv, rng, cx, by - 72, math.pi / 2 + 0.05, 30, 6, DEAD, 3, tips)
    # A broken stub low on the trunk.
    limb(cv, rng, cx + 5, by - 44, 0.35, 12, 4, DEAD, 0, [])
    # One-pixel twigs at the tips.
    for x, y, ang in tips:
        for d in (-0.5, 0.0, 0.45):
            a = ang + d + rng.normal(0, 0.15)
            n = int(rng.integers(3, 7))
            for i in range(n):
                cv.put(x + math.cos(a) * i, y - math.sin(a) * i, DEAD[1 if i > n // 2 else 2])
    outline_soft(cv, col=hexc("#0e0b08"))
    return cv


def boulder_prop(seed):
    img, _ = gen.boulder(seed, 88, 72)
    return img


def bush_prop(seed):
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(76, 64)
    shadow(cv, cx + 6, by, 30, 7)
    crown(cv, rng, cx, by - 15, 30, 16, lobes=6, lift=-0.04)
    outline_soft(cv)
    return cv


def stone_prop(seed):
    img, _ = gen.boulder(seed, 52, 44)
    return img


def scatter(seed, w, h, count, draw):
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(w, h)
    pts = []
    for _ in range(count * 4):
        if len(pts) >= count:
            break
        x, y = rng.uniform(-22, 22), rng.uniform(-9, 9)
        if abs(x) / 24 + abs(y) / 11 > 1:
            continue
        pts.append((cx + x, by + y))
    pts.sort(key=lambda p: p[1])
    for x, y in pts:
        draw(cv, rng, x, y)
    outline_soft(cv)
    return cv


def pebble(cv, rng, x, y):
    r = rng.integers(1, 3)
    for yy in range(-r, r + 1):
        for xx in range(-r - 1, r + 2):
            if (xx / (r + 1.2)) ** 2 + (yy / (r + 0.2)) ** 2 <= 1:
                t = 0.7 - 0.25 * (yy + r) / (2 * r + 1) - 0.15 * (xx > 0)
                cv.put(x + xx, y + yy, pick(ROCK, t))
    cv.put(x + 1, y + r + 1, hexc("#1a2014"), 0.6)


def flower(color_pal):
    def draw(cv, rng, x, y):
        # Stem and leaves.
        for k in range(4):
            cv.put(x, y - k, GRASS[3 + (k % 2)])
        cv.put(x - 1, y - 1, GRASS[5])
        cv.put(x + 1, y - 2, GRASS[4])
        # Petals.
        cx, cy = x, y - 5
        for dx, dy in ((0, -1), (-1, 0), (1, 0), (0, 1)):
            cv.put(cx + dx, cy + dy, color_pal[1])
        cv.put(cx, cy, color_pal[0])
        cv.put(cx - 1, cy - 1, color_pal[2])
    return draw


def tall_grass_blade(cv, rng, x, y):
    hgt = rng.integers(7, 13)
    lean = rng.uniform(-0.35, 0.35)
    for k in range(hgt):
        t = k / hgt
        c = GRASS[min(len(GRASS) - 1, 2 + int(t * 6))]
        cv.put(x + lean * k, y - k, c)
        if k < hgt * 0.5:
            cv.put(x + lean * k + 1, y - k, GRASS[2])


def mushroom(cv, rng, x, y):
    red = rng.random() < 0.4
    cap = ramp("#5a1e14", "#8c2c1c", "#b4442a", "#d8c8b0") if red else ramp("#3e2a18", "#5e4226", "#7c5a34", "#c8b48c")
    for k in range(3):
        cv.put(x, y - k, hexc("#d8ceb4"))
    for xx in range(-3, 4):
        cv.put(x + xx, y - 3, cap[1])
    for xx in range(-2, 3):
        cv.put(x + xx, y - 4, cap[2])
    cv.put(x - 1, y - 5, cap[2])
    cv.put(x, y - 5, cap[2])
    cv.put(x - 1, y - 4, cap[3])
    cv.put(x + 2, y - 3, cap[0])


def detail_variant(base, seed, kind):
    rv = np.random.default_rng(seed)
    rgb = base.copy()
    cx, cy = TW / 2 - 0.5, TH / 2 - 0.5

    def inside(x, y, lim=0.7):
        return abs(x - cx) / (TW / 2) + abs(y - cy) / (TH / 2) <= lim

    def put(x, y, c):
        x, y = int(round(x)), int(round(y))
        if 0 <= x < TW and 0 <= y < TH and inside(x, y, 0.85):
            rgb[y, x] = c

    if kind == "leaves":
        for _ in range(22):
            x, y = rv.uniform(8, TW - 8), rv.uniform(4, TH - 4)
            if not inside(x, y):
                continue
            c = LEAVES[rv.integers(len(LEAVES))]
            put(x, y, c)
            put(x + 1, y, c * 0.8)
            if rv.random() < 0.5:
                put(x, y + 1, c * 0.7)
    elif kind == "twigs":
        for _ in range(4):
            x, y = rv.uniform(14, TW - 14), rv.uniform(8, TH - 8)
            ang = rv.uniform(0, math.pi)
            n = int(rv.integers(6, 12))
            for i in range(n):
                px, py = x + math.cos(ang) * i, y + math.sin(ang) * i * 0.5
                put(px, py, WOOD[4] if i % 3 else WOOD[5])
                put(px, py + 1, WOOD[1])
            # a fork
            a2 = ang + 0.7
            for i in range(3):
                put(x + math.cos(ang) * n * 0.5 + math.cos(a2) * i, y + math.sin(ang) * n * 0.25 + math.sin(a2) * i * 0.5, WOOD[4])
    elif kind == "clover":
        for _ in range(10):
            x, y = rv.uniform(10, TW - 10), rv.uniform(5, TH - 5)
            if not inside(x, y):
                continue
            put(x, y, hexc("#d8d6c4"))
            put(x + 1, y, hexc("#b8b6a4"))
            put(x, y + 1, GRASS[2])
    return rgb


def fern(seed):
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(64, 52)
    shadow(cv, cx + 4, by, 20, 5, alpha=0.35)
    for k in range(7):
        ang = math.pi * (0.12 + 0.76 * k / 6) + rng.normal(0, 0.06)
        n = int(rng.integers(13, 20))
        for i in range(n):
            t = i / n
            # Fronds arch out and droop at the tip.
            x = cx + math.cos(ang) * i * 1.2
            y = by - 4 - math.sin(ang) * i * (1.0 - 0.9 * t) - 0.6 * i * t * t * 2
            c = PINE[4 + int(2 * (1 - t))] if k % 2 else GRASS[4 + int(3 * (1 - t))]
            cv.put(x, y, c)
            if i % 2 == 0 and 0.15 < t < 0.9:
                side = (1 - t) * 3
                for d in (-1, 1):
                    cv.put(x + d * side * math.sin(ang) * 0.5, y + d * side * 0.6, GRASS[3 + int(3 * (1 - t))])
    outline_soft(cv)
    return cv


def branch_decor():
    cv, cx, by = prop_canvas(64, 40)
    x0, y0 = cx - 18, by + 3
    ang = 0.42
    for i in range(36):
        x = x0 + math.cos(ang) * i
        y = y0 - math.sin(ang) * i * 0.55
        for k, c in enumerate((WOOD[5], WOOD[3], WOOD[1])):
            if i < 30 or k == 0:
                cv.put(x, y + k - 1, c)
        cv.put(x + 1, y + 2, np.array([14, 20, 10], np.float32), 0.4)
    for i0, a in ((12, 1.3), (22, -0.5), (26, 1.0)):
        bx = x0 + math.cos(ang) * i0
        byy = y0 - math.sin(ang) * i0 * 0.55
        for i in range(7):
            cv.put(bx + math.cos(a) * i, byy - math.sin(a) * i * 0.6, WOOD[4])
    outline_soft(cv)
    return cv


# ---------------- dual grid (terrain drawn between cell centers) ----------------
# A dual tile sits on the vertex shared by cells c00=(i,j), c10=(i+1,j), c01=(i,j+1), c11=(i+1,j+1): a 64x32 diamond
# whose bottom tip is c00's center, right tip c10's, left tip c01's, top tip c11's. Mask bits: 0 c00, 1 c10, 2 c01, 3 c11.

def corner_lerp(f00, f10, f01, f11, u, v):
    """Linear interpolation over two triangles of the cell; the split diagonal is the one whose ends match
    (through the filled pair for a saddle), so a staircase of cells gets one straight edge, not scallops."""
    if f00 == f11 and (f10 != f01 or f00 == 1):
        if u >= v:
            return f00 + (f10 - f00) * u + (f11 - f10) * v
        return f00 + (f01 - f00) * v + (f11 - f01) * u
    if u + v <= 1:
        return f00 + (f10 - f00) * u + (f01 - f00) * v
    return f11 + (f01 - f11) * (1 - u) + (f10 - f11) * (1 - v)


def dual_set(terr, seed, rim=0.85, soft=0.05, curve=0.1, fade=0.14):
    nf = lattice_noise(np.random.default_rng(seed + 2), [(2, 1, 0.5), (1, 2, 0.5), (3, 1, 0.3), (1, 3, 0.3), (3, 2, 0.15)])
    # The dual tile's pixel (x, y) is at the same lattice phase as a cell tile shifted by half a diamond vertically:
    # sample the periodic texture and noise with that offset so they continue across tiles.
    out = []
    cx, cy = TW / 2 - 0.5, TH / 2 - 0.5
    for mask in range(16):
        f00, f10, f01, f11 = [(mask >> b) & 1 for b in range(4)]
        cv = Canvas(TW, TH)
        for y in range(TH):
            for x in range(TW):
                if not DMASK[y, x]:
                    continue
                # Diamond-local (u along +x cell axis, v along +y): P = bottom + u*(32,-16) + v*(-32,-16).
                px, py = x - cx, y - (cy + TH / 2)  # relative to the bottom tip
                u = (px / 32 - py / 16) / 2
                v = (-px / 32 - py / 16) / 2
                u, v = min(max(u, 0.0), 1.0), min(max(v, 0.0), 1.0)
                su, sv = u * u * (3 - 2 * u), v * v * (3 - 2 * v)
                bil = f00 * (1 - su) * (1 - sv) + f10 * su * (1 - sv) + f01 * (1 - su) * sv + f11 * su * sv
                # Mostly straight cuts (no scallops along diagonal roads), a little bilinear roundness for patches.
                val = (1 - curve) * corner_lerp(f00, f10, f01, f11, u, v) + curve * bil
                s = val + soft * nf(x, y + TH / 2)
                # A soft edge: the terrain fades out over a band of s in three alpha steps, darkest at the inner rim.
                if s > 0.5 - fade:
                    c = terr[(y + TH // 2) % TH, x]
                    if s < 0.5 + fade / 2:
                        c = c * rim
                    a = float(np.clip((s - (0.5 - fade)) / fade, 0, 1))
                    a = 1.0 if a >= 1 else (0.75 if a > 0.66 else 0.5 if a > 0.33 else 0.25)
                    cv.put(x, y, c, a)
        out.append(cv)
    return out


def ground_tiles():
    """The whole-cell tiles, by name."""
    base = periodic_field(11, GRASS, 0.40, 0.15, GRASS_TERMS, tufts=70)

    def pale_specks(rgb, rv):
        for _ in range(5):
            rgb[int(rv.uniform(8, 24)), int(rv.uniform(18, 46))] = hexc("#c9c9b5")

    grass_a = grass_variant(base, 101)
    grass_b = grass_variant(base, 202)
    grass_c = grass_variant(base, 303, extras=pale_specks)
    return {
        "grass_a": grass_a,
        "grass_b": grass_b,
        "grass_c": grass_c,
        "worn_grass": worn_grass(base, 404),
        "road": speckled(periodic_field(31, ROAD, 0.5, 0.13, DIRT_TERMS, tufts=0, grain=0.07), ROAD, 31),
        "dirt": speckled(periodic_field(57, DIRT, 0.5, 0.13, DIRT_TERMS, tufts=0, grain=0.07), DIRT, 57),
        "grass_dark": periodic_field(61, GRASS_DARK, 0.42, 0.15, GRASS_TERMS, tufts=80),
        "grass_dry": periodic_field(73, GRASS_DRY, 0.45, 0.12, GRASS_TERMS, tufts=34, tuft_offsets=(2, 1, -1)),
        "grass_leaves": detail_variant(grass_b, 501, "leaves"),
        "grass_twigs": detail_variant(grass_c, 502, "twigs"),
        "grass_clover": detail_variant(grass_a, 503, "clover"),
    }


def blends():
    """The 16 dual-grid tiles of each terrain, by name."""
    # No tile-sized waves: a big light/dark blob per tile repeats across a patch and reads as ripples.
    terrains = {
        "road": (periodic_field(31, ROAD, 0.5, 0.06, FINE_TERMS, tufts=0, grain=0.08), 31, 0.8),
        "dirt": (periodic_field(57, DIRT, 0.5, 0.06, FINE_TERMS, tufts=0, grain=0.08), 57, 0.8),
        "grass_dark": (periodic_field(61, GRASS_DARK, 0.42, 0.08, FINE_TERMS, tufts=80), 61, 1.0),
        "grass_dry": (periodic_field(73, GRASS_DRY, 0.45, 0.07, FINE_TERMS, tufts=34, tuft_offsets=(2, 1, -1)), 73, 1.0),
    }
    return {f"{name}_blend_{mask:02d}": tile for name, (texture, seed, rim) in terrains.items()
            for mask, tile in enumerate(dual_set(texture, seed, rim=rim))}


def props():
    """The trees, rocks and decor, by name."""
    return {
        "tree": oak(23),
        "pine": pine(5),
        "birch": birch(9),
        "dead_tree": dead_tree(12),
        "boulder": boulder_prop(4),
        "stone": stone_prop(14),
        "bush": bush_prop(21),
        "fern": fern(31),
        "branch": branch_decor(),
        "pebbles": scatter(15, 64, 40, 9, pebble),
        "flowers_red": scatter(16, 64, 44, 16, flower(ramp("#e8d66a", "#b8322a", "#e06a50"))),
        "flowers_yellow": scatter(17, 64, 44, 16, flower(ramp("#8a5a1a", "#e0c040", "#f4e27a"))),
        "tall_grass": scatter(18, 64, 48, 40, tall_grass_blade),
        "mushrooms": scatter(19, 56, 44, 6, mushroom),
    }


def write(art_root):
    out = f"{art_root}/Placeholders"
    os.makedirs(out, exist_ok=True)
    sprites = {name: tile_from(rgb) for name, rgb in ground_tiles().items()} | blends() | props()
    for name, sprite in sprites.items():
        (sprite.image() if isinstance(sprite, Canvas) else sprite).save(f"{out}/{name}.png")


if __name__ == "__main__":
    write(sys.argv[1])
