"""The UI kit's Plan 05 M5 pieces (Task 20a, decisions 32 to 42): the group panel's Quests button and the quest_ready
mark, and the forge window's big result slot, its backdrop and the count arrows; plus the manifest blocks `quests` and
`forge` (v16). Drawn from the drafts Yura OK'd (2026-12-17: the forge at 11:33; the quests window and the Dismantle tab
drawn as drafts at 11:35, preview_m5_quests.py and preview_m5.py, art/ui/preview_m5_v2/). Same palette, bevels and glyph
rules as kit.py (no wear, Yura 2026-12-10). The ingredient box is the kit's `row` (Sliced), no sprite of its own.
"""
import numpy as np
from PIL import Image

import kit
from kit import BUTTON, GLYPH, GLYPH_DIM, GLYPH_GOLD, glyph_canvas, sides
from pix import Canvas

DARK = (16, 11, 7)

# 20x20: a rolled scroll (rods at the top and bottom, four writing lines), the glyph of button_quests.
GLYPH_QUESTS = """
....................
....................
...oooooooooooooo...
..oddLLLLLLLLLLddo..
..odoLmmmmmmmmmodo..
...oLmmmmmmmmmmo....
...oLmooooooomdo....
...oLmmmmmmmmmdo....
...oLmooooooomdo....
...oLmmmmmmmmmdo....
...oLmoooooommdo....
...oLmmmmmmmmmdo....
...oLmooooooomdo....
...oLmmmmmmmmmdo....
..odoLmmmmmmmmodo...
..oddLLLLLLLLLddo...
...oooooooooooooo...
....................
....................
....................
"""


def from_rgba(a):
    c = Canvas(a.shape[1], a.shape[0])
    c.rgba[...] = a
    return c


def button_quests(state):
    """32x32, as kit_m2.baked: the square button with the scroll at (6, 6), 1 px lower when pressed; the glyph gold on
    hover (as Hub and Groups), dim when disabled."""
    c = kit.button_square(state)[0]
    pal = {"disabled": GLYPH_DIM, "hover": GLYPH_GOLD}.get(state, GLYPH)
    g = glyph_canvas(GLYPH_QUESTS, pal)
    oy = 7 if state == "pressed" else 6
    m = g.rgba[..., 3] > 0
    c.rgba[oy:oy + 20, 6:26][m] = g.rgba[m]
    return c


def quest_ready():
    """11x11: a gold diamond, dark outline, lit top left, a pale spark in the middle."""
    n, ctr = 11, 5
    a = np.zeros((n, n, 4), np.uint8)
    for y in range(n):
        for x in range(n):
            d = abs(x - ctr) + abs(y - ctr)
            if d == ctr:
                a[y, x] = (*DARK, 255)
            elif d < ctr:
                s = (x - ctr) + (y - ctr)
                a[y, x] = (255, 236, 170, 255) if s <= -2 else ((160, 106, 44, 255) if s >= 2 else (226, 178, 84, 255))
    a[ctr - 2:ctr + 1, ctr] = (255, 248, 220, 255)
    return from_rgba(a)


def slot_big():
    """72x72, Simple: the result's frame (the panel's bevel, a gold inner line); its 64x64 middle at (4, 4) is clear:
    slot_big_back and the icon at twice its size go under it."""
    c = Canvas(72, 72)
    p, _ = kit.panel()
    src = p.rgba
    b = 5
    a = np.zeros((72, 72, 4), np.uint8)
    # 9-slice the 16x16 panel to 72x72.
    ys = [range(0, b), range(b, 16 - b), range(16 - b, 16)]
    for y in range(72):
        sy = y if y < b else (16 - (72 - y) if y >= 72 - b else b + (y - b) % (16 - 2 * b))
        for x in range(72):
            sx = x if x < b else (16 - (72 - x) if x >= 72 - b else b + (x - b) % (16 - 2 * b))
            a[y, x] = src[sy, sx]
    a[4:68, 4:68] = 0
    a[3, 3:69, :3] = (150, 120, 70)
    a[68, 3:69, :3] = (150, 120, 70)
    a[3:69, 3, :3] = (150, 120, 70)
    a[3:69, 68, :3] = (150, 120, 70)
    a[3, 3:69, 3] = a[68, 3:69, 3] = a[3:69, 3, 3] = a[3:69, 68, 3] = 255
    a[0, :, :3] = a[71, :, :3] = a[:, 0, :3] = a[:, 71, :3] = DARK
    a[0, :, 3] = a[71, :, 3] = a[:, 0, 3] = a[:, 71, 3] = 255
    c.rgba[...] = a
    del ys
    return c


def slot_big_back():
    """64x64 greys darkening toward the corners, tinted by the result's rarity (Image.color) as slot_back."""
    yy, xx = np.mgrid[0:64, 0:64]
    r = np.clip(np.hypot(xx - 31.5, yy - 31.5) / 46, 0, 1)
    g = (230 - 120 * r).astype(np.uint8)
    a = np.zeros((64, 64, 4), np.uint8)
    a[..., 0] = a[..., 1] = a[..., 2] = g
    a[..., 3] = 255
    return from_rgba(a)


# The smithy wall. Redrawn 2026-12-17 17:06 (Yura: the draft's wall was crooked in places): whole-pixel shapes,
# mirrored about the arch's axis, wedge stones on jambs, flames in tongued layers, a stump, a rack and a bucket.
OUTLINE = DARK


def rgba(a):
    return Image.fromarray(np.clip(a, 0, 255).astype(np.uint8), "RGBA")


def forge_backdrop_image(w=320, h=112, seed=7):
    """A dim smithy wall lit from inside by an arched hearth: brick courses with a lit top row and soot above the arch,
    a stone arch of wedge stones with a keystone on two jambs, a raised hearth with flames and coals, an anvil on a
    stump at the left and a rack with tongs and a hammer over a quench bucket at the right, on a plank floor. Every
    shape is built in whole pixels and mirrored where it is symmetric, so no edge steps unevenly."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w]
    img = np.zeros((h, w, 3), float)
    floor_y = 90                       # first floor row; the wall is above it
    cx = w / 2 - 0.5                   # the arch's axis between two pixel columns, so it mirrors exactly
    dx = xx - cx
    adx = np.abs(dx)

    # Light from the fire: a soft falloff from the hearth's mouth.
    glow = np.clip(1 - np.hypot(dx / 1.25, (yy - 78) * 1.1) / 150, 0, 1) ** 1.7

    # --- Wall: brick courses 9 px, bricks 22 px, staggered; each brick a tone, a lit top row, dark joints.
    course, brick = 9, 22
    row = yy // course
    off = (row % 2) * (brick // 2)
    col = (xx + off) // brick
    tone = rng.random((h // course + 2, w // brick + 3))[row, col]
    wall = np.array([50, 40, 34]) + (tone[..., None] - 0.5) * np.array([16, 12, 10])
    fine = rng.random((h, w))
    wall += ((fine > 0.86) * 4 - (fine < 0.1) * 4)[..., None]
    in_row = yy % course
    in_col = (xx + off) % brick
    wall[in_row == 1] += 9                                           # lit top edge of each brick
    wall[(in_row == course - 1) & (in_col != 0)] -= 6                # its shaded bottom row
    wall[(in_row == 0) | (in_col == 0)] = [27, 21, 18]               # mortar joints
    # Soot rising above the arch, darkest on the axis.
    soot = np.clip(1 - adx / 60, 0, 1) * np.clip((40 - yy) / 40, 0, 1)
    wall *= (1 - 0.45 * soot)[..., None]
    img[:] = wall
    img += glow[..., None] * np.array([118, 56, 18])

    # --- The arch: inner radius 38, 9 px of wedge stones, spring line at y 52; jambs below it down to the hearth.
    r_in, ring = 38, 9
    r_out = r_in + ring
    spring = 52
    bed = 80                                                          # top of the raised hearth slab
    ry = yy - spring
    rad = np.hypot(dx, ry)
    above = ry < 0
    opening = (above & (rad < r_in)) | (~above & (adx < r_in) & (yy < bed))
    arch = above & (rad >= r_in) & (rad < r_out)
    jamb = ~above & (adx >= r_in) & (adx < r_out) & (yy < bed)
    stone = arch | jamb
    # Wedge stones: 11 voussoirs over the half-turn (an odd count puts one, the keystone, on the axis).
    ang = np.degrees(np.arctan2(-ry, dx))                             # 0 at the right spring, 90 at the crown
    n = 11
    seg = np.floor(ang / (180 / n)).astype(int)
    seg_frac = ang / (180 / n) - seg
    vjoint = arch & ((seg_frac < 1.0 / (rad * np.pi / n)) | (rad >= r_out - 1) | (rad < r_in + 1))
    # Jamb blocks: 9 px courses, alternating long and short, so they key into the brick.
    jrow = (spring - 1 - yy) // 9
    jjoint = jamb & ((((spring - 1 - yy) % 9) == 8) | (adx < r_in + 1) | (adx >= r_out - 1 + (jrow % 2) * 0))
    stone_tone = np.where(arch, rng.random(n + 2)[np.clip(seg, 0, n)], rng.random(12)[np.clip(jrow, 0, 11)])
    base = np.array([84, 72, 62]) + (stone_tone[..., None] - 0.5) * 14
    # Lit from the fire on the inner faces: brighter toward the opening, warmer low.
    inner = np.where(arch, 1 - (rad - r_in) / ring, 1 - (adx - r_in) / ring)
    lit = np.clip(inner, 0, 1) ** 1.5 * (0.35 + 0.65 * glow)
    stone_col = base + lit[..., None] * np.array([90, 50, 18])
    img[stone] = stone_col[stone]
    img[stone & (vjoint | jjoint)] = [34, 26, 22]
    # Keystone: one px proud at the crown, with a lit top row.
    key = above & (adx < 5) & (rad >= r_in - 1) & (rad < r_out + 2) & ~opening
    img[key] = (np.array([96, 82, 70]) + glow[..., None] * [60, 30, 10])[key]
    img[key & ((rad >= r_out + 1) | (adx >= 4) | (rad < r_in))] = DARK
    # Outline of the whole arch (outside of stone next to brick).
    edge = (stone | key)
    out = np.zeros_like(edge)
    out[1:, :] |= edge[:-1, :]; out[:-1, :] |= edge[1:, :]; out[:, 1:] |= edge[:, :-1]; out[:, :-1] |= edge[:, 1:]
    img[out & ~edge & ~opening] = [24, 18, 15]

    # --- Inside the hearth: a sooty back wall, warmer toward the fire.
    depth = np.clip((yy - 14) / (bed - 14), 0, 1)
    back = np.stack([14 + 70 * depth ** 2.2, 8 + 24 * depth ** 2.6, 6 + 6 * depth ** 3], -1)
    img[opening] = back[opening]
    # Flames: three tongued layers, mirrored about the axis so the fire stands centred.
    t = np.abs(np.arange(w) - cx)
    env = np.clip(1 - (t / (r_in - 2)) ** 2, 0, 1)
    tongue = 0.62 + 0.22 * np.cos(t * 0.42) + 0.16 * np.cos(t * 0.95 + 0.8)
    height = env * tongue * 34                                        # px above the coal bed
    coal_top = bed - 6
    for k, (frac, col) in enumerate([(1.0, (150, 36, 14)), (0.72, (226, 96, 24)), (0.44, (252, 170, 52)),
                                     (0.2, (255, 232, 150))]):
        top = np.round(coal_top - height * frac).astype(int)
        mask = opening & (yy >= top[None, :]) & (yy < bed)
        img[mask] = col
    # Coals: a row of lumps on the hearth bed, dark with glowing cracks and lit tops.
    for i, x0 in enumerate(range(int(cx - r_in + 2), int(cx + r_in - 2), 6)):
        wd = 7 if i % 2 else 6
        top = coal_top + (1 if i % 3 == 1 else 0)
        lump = (adx < r_in) & (xx >= x0) & (xx < x0 + wd) & (yy >= top) & (yy < bed)
        corner = ((xx == x0) | (xx == x0 + wd - 1)) & (yy == top)
        lump &= ~corner
        img[lump] = [70, 22, 12]
        img[lump & (yy == top)] = [236, 120, 40]
        img[lump & (yy == top + 1) & ((xx - x0) % 3 == 1)] = [255, 190, 90]
        img[lump & (xx == x0)] = [40, 14, 10]
    # A few sparks above the fire, placed (not noise), mirrored in pairs.
    for sx, sy in [(6, 30), (14, 24), (22, 33), (3, 20), (17, 40)]:
        for s in (-1, 1):
            px = int(round(cx + s * sx))
            img[sy, px] = [255, 214, 120]

    # --- The raised hearth: a stone slab front from the bed to the floor, its top edge lit.
    slab = (adx < r_out + 2) & (yy >= bed) & (yy < floor_y)
    sj = ((yy - bed) == 4) | ((((xx + ((yy - bed) > 4) * 8) - int(cx)) % 16) == 0)
    img[slab] = (np.array([72, 60, 52]) + glow[..., None] * [80, 40, 12])[slab]
    img[slab & sj & (yy > bed + 1)] = [34, 26, 22]
    img[slab & (yy == bed)] = [150, 108, 70]
    img[slab & (yy == bed + 1)] = [112, 84, 62]
    img[(adx >= r_out + 2) & (adx < r_out + 3) & (yy >= bed) & (yy < floor_y)] = DARK

    # --- Floor: planks running across, lit near the hearth, a shadow band at the wall's foot.
    fl = yy >= floor_y
    plank = (yy - floor_y) // 5
    ptone = rng.random(8)[np.clip(plank, 0, 7)]
    floor = np.array([46, 34, 24]) + (ptone[..., None] - 0.5) * 10
    floor[((yy - floor_y) % 5) == 4] = [26, 19, 14]
    seam = ((xx + plank * 37) % 64) == 0
    floor[seam] = [30, 22, 16]
    floor += glow[..., None] * np.array([96, 46, 14])
    img[fl] = floor[fl]
    img[yy == floor_y] = img[yy == floor_y] * 0.55
    img[yy == floor_y + 1] = img[yy == floor_y + 1] * 0.75

    a = np.dstack([img, np.full((h, w), 255.0)])
    im = rgba(a)
    stump_anvil(im, 30, 100, glow)
    rack(im, w - 74, 22)
    bucket(im, w - 58, 101, glow)
    # Vignette at the edges, so the result slot in front reads.
    a = np.asarray(im).astype(float)
    vy = np.minimum(yy, h - 1 - yy) / 14
    vx = np.minimum(xx, w - 1 - xx) / 24
    v = np.clip(np.minimum(vx, vy), 0, 1) * 0.35 + 0.65
    a[..., :3] *= v[..., None]
    return rgba(a)


def put(im, x, y, col):
    if 0 <= x < im.width and 0 <= y < im.height:
        im.putpixel((x, y), (*[int(max(0, min(255, c))) for c in col], 255))


def shadow(im, cx, cy, rx, ry, k=0.55):
    a = np.asarray(im).astype(float)
    yy, xx = np.mgrid[0:im.height, 0:im.width]
    m = ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1
    a[m, :3] *= k
    im.paste(rgba(a))


def stump_anvil(im, x, base, glow):
    """A log stump (front view: bark staves, a ringed top) with an anvil on it; the hearth's light is on the right."""
    shadow(im, x + 20, base, 20, 3)
    sw, sh = 24, 13
    sx0, top = x + 8, base - sh
    for yy in range(top, base):
        for xx in range(sx0, sx0 + sw):
            u = (xx - sx0) / (sw - 1)                                  # 0 left .. 1 right
            shade = 0.55 + 0.6 * u ** 1.4
            stave = (xx - sx0) % 4 == 0
            c = np.array([78, 52, 32]) * shade
            if stave:
                c = c * 0.7
            if yy == base - 1:
                c = c * 0.7
            put(im, xx, yy, c)
    for yy in range(top, base):                                        # outline sides
        put(im, sx0 - 1, yy, DARK)
        put(im, sx0 + sw, yy, DARK)
    for xx in range(sx0, sx0 + sw):                                    # ringed top
        u = (xx - sx0) / (sw - 1)
        put(im, xx, top - 1, (150, 112, 74) if 2 < xx - sx0 < sw - 3 else (120, 88, 58))
        put(im, xx, top - 2, DARK)
    put(im, sx0 - 1, top - 1, DARK); put(im, sx0 + sw, top - 1, DARK)
    # Anvil (side view, horn to the right toward the fire). Rows from the face down: (x from, x to) relative to x.
    rows = [(0, 34), (0, 38), (2, 34), (4, 30), (6, 26), (11, 23), (12, 22), (12, 22), (9, 25), (7, 27)]
    ay = top - 2 - len(rows)
    for i, (a0, a1) in enumerate(rows):
        for xx in range(x + a0, x + a1 + 1):
            u = (xx - x) / 38
            if i == 0:
                c = (176, 166, 156)                                    # the face, lit
            elif i == 1:
                c = (112, 108, 108)
            else:
                c = np.array([56, 56, 60]) * (0.8 + 0.5 * u)
            if i <= 1 and xx > x + 28:
                c = (220, 150, 96) if i == 0 else (150, 96, 64)       # fire light on the horn
            put(im, xx, ay + i, c)
        put(im, x + a0 - 1, ay + i, DARK)
        put(im, x + a1 + 1, ay + i, DARK)
    for xx in range(x - 1, x + 36):
        put(im, xx, ay - 1, DARK)
    for xx in range(x + 6, x + 29):
        put(im, xx, ay + len(rows), DARK)
    # The heel's step and the horn's taper, cut back into the outline.
    for (xx, yy) in [(x + 37, ay + 2), (x + 38, ay + 2), (x + 39, ay + 1), (x + 35, ay + 3), (x + 36, ay + 3)]:
        put(im, xx, yy, DARK)
    put(im, x + 39, ay, DARK)
    put(im, x + 37, ay - 1, DARK); put(im, x + 38, ay - 1, DARK)


def rack(im, x, y):
    """A wall rack: a plank on two pegs, tongs and a hammer hanging from it."""
    for xx in range(x, x + 46):
        put(im, xx, y - 1, DARK)
        put(im, xx, y, (118, 84, 54))
        put(im, xx, y + 1, (88, 62, 40))
        put(im, xx, y + 2, (70, 48, 30))
        put(im, xx, y + 3, DARK)
    for yy in range(y, y + 3):
        put(im, x - 1, yy, DARK); put(im, x + 46, yy, DARK)
    # Tongs: two jaws crossing at a rivet, handles splayed, hung by their loop.
    tx = x + 12
    for yy in range(y + 4, y + 7):
        put(im, tx, yy, (60, 58, 58))
    for i in range(0, 26):                                             # handles diverge downward
        yy = y + 7 + i
        off = i // 5
        put(im, tx - off, yy, (96, 92, 90)); put(im, tx - off - 1, yy, DARK)
        put(im, tx + 1 + off, yy, (130, 124, 118)); put(im, tx + 2 + off, yy, DARK)
    for yy in range(y + 7, y + 33):
        pass
    put(im, tx, y + 12, (200, 190, 170)); put(im, tx + 1, y + 12, (200, 190, 170))   # rivet
    # Hammer: hung head-up over two pegs, the handle hanging down.
    hx = x + 33
    for yy in range(y + 11, y + 32):
        put(im, hx - 1, yy, DARK); put(im, hx, yy, (130, 92, 58)); put(im, hx + 1, yy, (94, 64, 40))
        put(im, hx + 2, yy, DARK)
    put(im, hx - 1, y + 32, DARK); put(im, hx, y + 32, DARK); put(im, hx + 1, y + 32, DARK)
    for yy in range(y + 5, y + 11):                                    # the head: lit top, darker face, a bevel
        for xx in range(hx - 7, hx + 9):
            if yy == y + 5:
                c = (176, 170, 164)
            elif xx >= hx + 6:
                c = (128, 124, 120)
            elif xx <= hx - 5:
                c = (70, 68, 72)
            else:
                c = (98, 96, 98)
            put(im, xx, yy, c)
    for xx in range(hx - 8, hx + 10):
        put(im, xx, y + 4, DARK); put(im, xx, y + 11, DARK) if not (hx - 1 <= xx <= hx + 2) else None
    for yy in range(y + 5, y + 11):
        put(im, hx - 8, yy, DARK); put(im, hx + 9, yy, DARK)
    for px in (hx - 5, hx + 6):                                        # pegs it rests on
        put(im, px, y + 4, (150, 112, 74))


def bucket(im, x, base, glow):
    """A quench bucket: staves with two iron hoops, water at the rim catching the fire."""
    shadow(im, x + 10, base, 13, 3)
    bw, bh = 20, 14
    top = base - bh
    for yy in range(top, base):
        k = (yy - top) / bh
        inset = 0 if k < 0.5 else 1
        for xx in range(x + inset, x + bw - inset):
            u = (xx - x) / (bw - 1)
            c = np.array([82, 56, 34]) * (1.15 - 0.55 * u)
            if (xx - x) % 4 == 2:
                c = c * 0.75
            if yy in (top + 2, base - 4):
                c = np.array([70, 68, 70]) * (1.2 - 0.5 * u)
            put(im, xx, yy, c)
        put(im, x + inset - 1, yy, DARK); put(im, x + bw - inset, yy, DARK)
    for xx in range(x, x + bw):
        put(im, xx, top - 1, (90, 60, 50) if 1 <= xx - x < bw - 1 else DARK)
        put(im, xx, top, (60, 48, 50) if 2 <= xx - x < bw - 2 else (100, 70, 44))
        put(im, xx, top - 2, DARK)
    put(im, x + 4, top, (200, 120, 70)); put(im, x + 5, top, (200, 120, 70))
    for xx in range(x + 1, x + bw - 1):
        put(im, xx, base, DARK)


def forge_backdrop(w=320, h=112, seed=7):
    """320x112: the smithy wall as a canvas."""
    return from_rgba(np.asarray(forge_backdrop_image(w, h, seed)).copy())


def count_arrow(up, state):
    """15x16, Simple: a small button (the kit's button bevel) with a pointed triangle, 1 px at its tip and 7 px at its
    foot, 4 rows tall, outlined and centered (15 px wide so the tip has a middle column; Yura 2026-12-17, 11:52: sharp
    tips, the field then -1 then +1); up +1, down -1."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w, h = 15, 16
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    pal = GLYPH_DIM if state == "disabled" else (GLYPH_GOLD if state == "hover" else GLYPH)
    oy = 1 if state == "pressed" else 0
    mid = w // 2
    spans = [(mid - i, mid + i) for i in range(4)]   # the tip first
    rows = spans if up else spans[::-1]
    shape = {(x, 6 + i + oy) for i, (x0, x1) in enumerate(rows) for x in range(x0, x1 + 1)}
    for x, y in shape:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + dx, y + dy) not in shape:
                c.fill_px(x + dx, y + dy, pal["o"])
    for x, y in shape:
        c.fill_px(x, y, pal["L"] if x <= mid else pal["m"])
    return c


def reward_gold():
    """32x32: a pile of gold coins (three stacks of flat discs, lit from the top left, a dark outline), the gold's
    reward row icon, drawn in the item icons' size so the row reads like an item's."""
    a = np.zeros((32, 32, 4), np.uint8)
    rim, side, top, hi = (122, 78, 28), (176, 122, 44), (232, 184, 86), (255, 232, 160)

    def coin(cx, cy):
        for y in range(-3, 4):
            for x in range(-7, 8):
                e = (x / 7.4) ** 2 + (y / 3.4) ** 2
                if e <= 1.0:
                    a[cy + y + 2, cx + x] = (*rim, 255)          # the edge, 2 px under the face
        for y in range(-3, 4):
            for x in range(-7, 8):
                e = (x / 7.4) ** 2 + (y / 3.4) ** 2
                if e <= 1.0:
                    a[cy + y, cx + x] = (*(hi if x + y < -5 else (top if e < 0.55 else side)), 255)

    for cx, base, n in ((9, 26, 3), (23, 26, 2), (16, 22, 4)):
        for i in range(n):
            coin(cx, base - i * 3)
    m = a[..., 3] > 0
    out = np.zeros_like(a)
    pad = np.pad(m, 1)
    near = pad[:-2, 1:-1] | pad[2:, 1:-1] | pad[1:-1, :-2] | pad[1:-1, 2:]
    out[near & ~m] = (*DARK, 255)
    out[m] = a[m]
    return from_rgba(out)


def reward_characters():
    """32x32: a figure and a gold "+", the character slots' reward row icon."""
    c = Canvas(32, 32)
    g = glyph_canvas(GLYPH_PERSON, GLYPH)
    m = g.rgba[..., 3] > 0
    c.rgba[6:26, 3:23][m] = g.rgba[m]
    for y in range(18, 29):
        for x in range(20, 31):
            on = (23 <= y <= 24 and 21 <= x <= 29) or (22 <= x <= 23 + 2 and 19 <= y <= 27 and 24 <= x + 0 <= 25)
            if on:
                c.fill_px(x, y, GLYPH_GOLD["m"] if (y <= 23 or x <= 24) else GLYPH_GOLD["d"])
    plus = [(x, y) for y in range(19, 29) for x in range(20, 30) if (23 <= y <= 24) or (24 <= x <= 25)]
    for x, y in plus:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + dx, y + dy) not in plus:
                c.fill_px(x + dx, y + dy, GLYPH_GOLD["o"])
    for x, y in plus:
        c.fill_px(x, y, GLYPH_GOLD["L"] if (y == 23 or x == 24) else GLYPH_GOLD["m"])
    return c


GLYPH_PERSON = """
.......oooo.........
......oLLmmo........
.....oLLmmmdo.......
.....oLmmmmdo.......
.....oLmmmmdo.......
......oLmmdo........
.......oddo.........
.....ooLmmdoo.......
....oLLmmmmmdo......
...oLLmmmmmmmdo.....
...oLmmmmmmmmdo.....
...oLmmmmmmmmdo.....
...oLmmmmmmmmdo.....
...oLmmmmmmmmdo.....
...ooooooooooooo....
....................
....................
....................
....................
....................
"""


STATES = (("normal", ""), ("hover", "_hover"), ("pressed", "_pressed"), ("disabled", "_disabled"))


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M5 sprite, in the manifest's order."""
    out = []
    for state, suffix in STATES:
        out.append((f"button_quests{suffix}", button_quests(state), None,
                    f"32x32, the group panel's third header button ({state}): a rolled scroll; opens or closes the "
                    "quests window (J)"))
    out.append(("quest_ready", quest_ready(), None, "11x11: a taken quest ready to claim, at a quest row's right and "
                "at button_quests' top right (groupPanel.header.mark)"))
    out.append(("reward_gold", reward_gold(), None, "32x32: the gold's reward row icon in the quests window (a pile "
                "of coins), on slot_back in colors.emptySlot as an item's"))
    out.append(("reward_characters", reward_characters(), None, "32x32: the reward row icon of the character slots "
                "and of the free hires (a figure and a gold +)"))
    out.append(("slot_big", slot_big(), None, "72x72, Simple: the forge's result frame; its 64x64 middle at (4, 4) "
                "is clear for slot_big_back and the icon drawn at twice its size"))
    out.append(("slot_big_back", slot_big_back(), None, "64x64 greys, tinted by the result's rarity (Image.color) "
                "as slot_back; at (4, 4) inside slot_big"))
    out.append(("forge_backdrop", forge_backdrop(), None, "320x112, Simple: a smithy wall with a glowing hearth, an "
                "anvil and tongs, behind the forge's result (forge.craft.backdrop)"))
    for up, name in ((True, "count_up"), (False, "count_down")):
        for state, suffix in STATES:
            out.append((f"{name}{suffix}", count_arrow(up, state), None,
                        f"15x16, Simple: the count's {'+1' if up else '-1'} button, right of the field ({state}); a pointed triangle"))
    return out


# ---- The manifest's blocks (v16) --------------------------------------------------------------------------------------

def quests_block():
    W, H = 436, 286
    cw, ch = W - 14, H - 25 - 7
    rows, pitch = 11, 20
    lst = dict(x=4, y=19, w=150, h=rows * pitch + 4)
    det = dict(x=158, y=19, w=cw - 158 - 4, h=lst["h"])
    step, lines = 12, 14
    return {
        "title": "Quests", "w": W, "h": H,
        "coords": "x and y in the content rect (window.content); w and h of the whole window",
        "firstPlace": {"anchor": "right", "y": 22,
                       "note": "decision 32 (Yura 2026-12-17, 11:11: overlaps are fine, the player moves windows): "
                               "the screen's right edge, its top at y 22 under the top bar, above the bottom bar; "
                               "then where it was put"},
        "tabs": {"x": 0, "y": 0, "w": 80, "h": 16, "labels": ["Taken", "Available", "Completed"],
                 "sprites": ["tab", "tab_hover", "tab_active"]},
        "taken": {"right": 6, "y": 2, "h": 12, "align": "right", "color": "hotkey", "full": "warning",
                  "widest": "Taken 99/99", "note": "'Taken N/M', M = SimConfig.MaxActiveQuests; in "
                  "colors.text.warning at M; on every tab"},
        "body": {"x": 0, "y": 15, "w": cw, "h": ch - 15, "sprite": "panel"},
        "list": dict(lst, sprite="panel", rows=rows,
                     row={"x": 2, "y": 2, "w": lst["w"] - 16, "h": pitch - 2, "pitch": pitch,
                          "sprites": ["row", "row_hover", "row_selected"],
                          "name": {"x": 6, "h": pitch - 2, "color": "text", "chosen": "title", "ready": "success",
                                   "dim": "disabled", "right": 18, "note": "cut with an ellipsis 18 px short of the row's right (the "
                                   "mark's room), whole in a FullNameTip"},
                          "mark": {"x": lst["w"] - 16 - 14, "y": 3, "sprite": "quest_ready"}},
                     scrollBar={"x": lst["w"] - 13, "y": 2, "w": 12, "h": rows * pitch},
                     empty={"x": 0, "y": 8, "w": lst["w"] - 14, "h": 12, "align": "center", "color": "disabled",
                            "texts": ["No quests taken.", "No quests to take.", "No quests completed yet."]}),
        "details": dict(det, sprite="panel",
                        scroll={"x": 6, "y": 6, "w": det["w"] - 12 - 14, "h": lines * step, "step": step,
                                "scrollBar": {"x": det["w"] - 6 - 12, "y": 6, "w": 12, "h": lines * step},
                                "note": "the scrolled column (PixelScroll, Step = step): every part sits on whole "
                                        "12 px lines from its top, so each stop shows whole lines and whole reward "
                                        "rows; the scroll bar only while the column is longer than h"},
                        column=[
                            {"part": "name", "lines": 1, "color": "title",
                             "note": "line 0; cut with an ellipsis before 'Repeatable' (w - width(Repeatable) - 8)"},
                            {"part": "repeatable", "text": "Repeatable", "color": "hotkey", "align": "right",
                             "note": "on line 0, right aligned; only a repeatable quest"},
                            {"part": "description", "lines": "as wrapped", "color": "text",
                             "note": "from line 1, wrapped to w, no markup (noparse)"},
                            {"part": "gap", "lines": 1},
                            {"part": "objectivesHeader", "lines": 1, "text": "Objectives", "color": "hotkey"},
                            {"part": "objectives", "lines": "one each", "indent": 4, "color": "text",
                             "met": "success", "note": "cut with an ellipsis, the whole line in its tooltip"},
                            {"part": "gap", "lines": 1},
                            {"part": "rewardHeader", "lines": 1, "text": "Reward", "color": "hotkey"},
                            {"part": "rewards", "lines": "3 per row",
                             "note": "Yura 2026-12-17, 11:39 (his reference): one row per reward, each 36 px (3 "
                                     "lines) as rewardRow; the gold first, then the items in the quest's order, then "
                                     "the character slots. Builder: the free hires come last"}],
                        rewardRow={"h": 36, "w": det["w"] - 12 - 14, "sprite": "row",
                                   "slot": {"x": 0, "y": 0, "note": "the bag's slot; the item's icon, tooltip and "
                                            "card (no padlock); gold, character slots and free hires: "
                                            "slot_back in colors.emptySlot with reward_gold / reward_characters (both of "
                                            "the last two)"},
                                   "name": {"x": 42, "y": 4, "h": 12, "color": "text",
                                            "note": "the item's name in its rarity's text color; 'Gold'; "
                                                    "'Character slots'; 'Free hire'; cut with an ellipsis"},
                                   "amount": {"x": 42, "y": 18, "h": 12, "color": "digits",
                                              "widest": "99,999,999",
                                              "note": "the gold grouped (NumberText.AppendAmount); an item's count; "
                                                      "'+N' character slots or free hires"}}),
        "buttons": {"w": 72, "h": 18, "y": det["h"] - 24, "right": 6, "gap": 6,
                    "taken": ["Abandon", "Claim"], "available": ["Take"],
                    "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                    "note": "inside details, right aligned from its right minus 6, in the order listed; none on "
                            "Completed; an NPC's quest has only Abandon, in Claim's place"},
        "message": {"x": 6, "y": det["h"] - 40, "w": det["w"] - 12, "h": 12, "color": "warning",
                    "claimed": "success", "widest": "The quest needs another quest completed first.",
                    "note": "inside details, over the buttons: the window's line (refusals, 'Claimed: <quest>.', "
                            "else 'Needs level N' of the chosen quest)"},
    }


def forge_block():
    W, H = 520, 409
    cw, ch = W - 14, H - 25 - 7
    lst = dict(x=4, y=63, w=172, h=11 * 26 + 4)
    rx, rw = 182, cw - 182 - 4
    bw, bh = (rw - 4) // 2, 40
    iy = 19 + 136
    cy = iy + 22 + 3 * (bh + 4) + 6
    grid = dict(x=0, y=37, columns=7, rows=7, pitch=38, slot=36, slotInset=4)
    grid.update(w=4 + 7 * 38 + 14, h=8 + 7 * 38 - 2)
    dl = dict(x=328, y=37, columns=4, rows=6, pitch=38, slot=36, slotInset=4)
    dl.update(w=4 + 4 * 38 + 14, h=8 + 6 * 38 - 2)
    return {
        "title": "Forge", "w": W, "h": H,
        "coords": "x and y in the content rect (window.content); w and h of the whole window",
        "firstPlace": {"anchor": "center", "note": "centered as the shop (decision 40)"},
        "tabs": {"x": 0, "y": 0, "w": 80, "h": 16, "labels": ["Craft", "Dismantle"],
                 "sprites": ["tab", "tab_hover", "tab_active"]},
        "body": {"x": 0, "y": 15, "w": cw, "h": ch - 15, "sprite": "panel"},
        "craft": {
            "filter": {"x": 4, "y": 19, "pitch": 24, "categories": ["All", "Weapons", "Armor", "Jewelry",
                                                                    "Consumables", "Scrolls, books", "Materials"],
                       "note": "shop.filter's tabs and glyphs without Other (no recipe makes a trophy); no label: "
                               "each tab's tooltip names its category"},
            "search": {"x": 4, "y": 45, "w": 172, "h": 14, "note": "shop.search's look and rules; the result's name"},
            "list": dict(lst, sprite="panel", rows=(lst["h"] - 4) // 26,
                         row={"x": 2, "y": 2, "w": lst["w"] - 16, "h": 24, "pitch": 26,
                              "sprites": ["row", "row_hover", "row_selected"],
                              "icon": {"x": 2, "y": 1, "w": 22, "h": 22, "note": "the result's icon, scaled from 32"},
                              "name": {"x": 28, "h": 24, "color": "text", "chosen": "title", "dim": "disabled"}},
                         scrollBar={"x": lst["w"] - 13, "y": 2, "w": 12, "h": 11 * 26},
                         empty={"x": 0, "y": 8, "w": lst["w"] - 14, "h": 12, "align": "center",
                                "color": "disabled", "texts": ["Nothing found.", "Nothing in this category."]}),
            "resultHeader": {"x": rx, "y": 19, "w": rw, "h": 18, "sprite": "row", "text": "Result",
                             "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey"}},
            "backdrop": {"x": rx, "y": 39, "w": rw, "h": 112, "sprite": "forge_backdrop", "outline": True,
                         "slot": {"x": (rw - 72) // 2, "y": 14, "sprite": "slot_big", "back": "slot_big_back",
                                  "icon": {"x": 4, "y": 4, "w": 64, "h": 64}},
                         "name": {"x": 0, "y": 90, "w": rw, "h": 12, "align": "center", "color": "title",
                                  "format": "<name>  x<ResultCount>"}},
            "ingredientsHeader": {"x": rx, "y": iy, "w": rw, "h": 18, "sprite": "row", "text": "Ingredients",
                                  "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey"},
                                  "canMake": {"right": 6, "y": 3, "h": 12, "format": "Can make: N",
                                              "color": "success", "none": "warning",
                                              "widest": "Can make: 99,999,999"}},
            "boxes": {"x": rx, "y": iy + 22, "w": bw, "h": bh, "columns": 2, "count": 6, "pitchX": bw + 4,
                      "pitchY": bh + 4, "sprite": "row",
                      "slot": {"x": 2, "y": 2}, "name": {"x": 42, "y": 4, "h": 12, "color": "text"},
                      "amounts": {"x": 42, "y": 18, "h": 12, "need": "digits", "enough": "success",
                                  "short": "warning", "format": "x<need> (<have>)",
                                  "widest": "x99,900 (99,999,999)",
                                  "note": "need up to an ingredient's count x UiConfig.CraftCountMax; have through NumberText.AppendAmount; the sign is the letter x (the font's), as everywhere in the UI"},
                      "note": "RecipeBlob.MaxIngredients boxes (6), two columns; an unused box drawn plain; the "
                              "name cut with an ellipsis first, the amounts never"},
            "count": {"label": {"x": rx + 2, "y": cy + 2, "h": 12, "text": "Count", "color": "text"},
                      "field": {"x": rx + 46, "y": cy, "w": 44, "h": 16, "sprites": ["text_field", "text_field_focus"],
                                "align": "center", "color": "digits", "widest": "999"},
                      "down": {"x": rx + 92, "y": cy, "w": 15, "h": 16, "sprite": "count_down",
                               "note": "-1; right of the field, then +1 (Yura 2026-12-17, 11:52: [1] down up)"},
                      "up": {"x": rx + 109, "y": cy, "w": 15, "h": 16, "sprite": "count_up", "note": "+1"},
                      "max": {"x": rx + 130, "y": cy, "w": 44, "h": 16, "label": "Max"},
                      "reset": {"x": rx + 178, "y": cy, "w": 52, "h": 16, "label": "Reset"}},
            "message": {"x": rx, "y": ch - 40, "w": rw, "h": 12, "align": "center", "color": "warning",
                        "made": "success", "widest": "Made: 999 x Stable weapon enhancement scroll."},
            "make": {"x": rx + (rw - 96) // 2, "y": ch - 24, "w": 96, "h": 20, "label": "Make",
                     "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                     "note": "off with its reason in the tooltip only"},
        },
        "dismantle": {
            "search": {"x": 4, "y": 19, "w": grid["w"], "h": 14},
            "count": {"x": dl["x"], "y": 20, "w": dl["w"], "h": 12, "align": "right", "color": "text",
                      "full": "warning", "widest": "999/999"},
            "grid": dict(grid, scrollBar={"x": grid["w"] - 14, "y": 4, "w": 12, "h": grid["h"] - 8},
                         empty={"x": 4, "y": 4, "w": grid["w"] - 22, "h": 12, "color": "disabled",
                                "texts": ["Nothing to dismantle.", "Nothing found.", "Everything is in the list."]}),
            "arrow": {"x": grid["w"] + (dl["x"] - grid["w"] - 16) // 2, "y": grid["y"] + grid["h"] // 2 - 8,
                      "sprite": "list_arrow"},
            "list": dict(dl, scrollBar={"x": dl["w"] - 14, "y": 4, "w": 12, "h": dl["h"] - 8}),
            "crystals": {"x": dl["x"], "y": dl["y"] + dl["h"] + 4, "w": dl["w"], "h": 14, "sprite": "text_field",
                         "label": {"x": 5, "y": 1, "h": 12, "text": "Crystals"},
                         "amount": {"right": 18, "y": 1, "h": 12, "color": "digits", "widest": "99,999,999"},
                         "icon": {"x": dl["w"] - 14, "y": 1, "w": 12, "h": 12, "note": "the crystal item's icon, scaled"}},
            "message": {"x": 0, "y": ch - 40, "w": cw, "h": 12, "color": "warning",
                        "widest": "Only the expected item in an unlocked stash slot can be dismantled."},
            "dismantle": {"x": dl["x"] + dl["w"] - 96 - 70, "y": ch - 24, "w": 96, "h": 20, "label": "Dismantle",
                          "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                          "note": "asks first (confirm), then sends the list as one deal; off while the list is "
                                  "empty or waiting, its reason in the tooltip"},
            "reset": {"x": dl["x"] + dl["w"] - 64, "y": ch - 24, "w": 64, "h": 20, "label": "Reset",
                      "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                      "note": "decision 42 [builder]: clears the list; off while it is empty or waiting, as shop.reset"},
        },
    }
