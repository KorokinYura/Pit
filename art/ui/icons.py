"""Item and skill icons, 32x32 art px, the object only on transparency, a 1 px dark outline.

Bold objects across the square, lit from the top left, a near-white edge on metal, a short palette each.
"""
import numpy as np

from pix import Canvas, Material, rng, ellipse, rect, polygon, sk, grid, dilate, blocky_noise, shade_levels, edge, capsule

N = 32
OL = (20, 13, 18)
STEEL = [(250, 250, 255), (206, 212, 224), (150, 156, 172), (104, 108, 128), (66, 68, 88)]
RUST = [(190, 112, 58), (146, 76, 38), (98, 50, 28)]
IRON = [(150, 132, 112), (108, 94, 82), (72, 62, 56), (46, 40, 38)]
LEATHER = [(134, 88, 54), (100, 64, 40), (68, 42, 28)]


def put(c, pts, color):
    for x, y in pts:
        c.fill_px(x, y, color)


def rusty_sword():
    """A worn arming sword across the square, point to the top right, its blade blotched with rust."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    # Blade along the rising diagonal: lanes k 28..34, guard at s -9..-7, the point narrowing to s 28.
    blade = (s >= -6) & (s <= 28) & (k >= 28) & (k <= 34) & (np.abs(k - 31) <= np.minimum(3, (28 - s) / 1.6))
    lanes = {28: STEEL[0], 29: STEEL[1], 30: STEEL[1], 31: STEEL[3], 32: STEEL[2], 33: STEEL[3], 34: STEEL[4]}
    for kk, col in lanes.items():
        c.fill(blade & (k == kk), col)
    c.fill(blade & (k == 31) & (s > 18), STEEL[2])            # the fuller ends before the point
    c.fill(blade & (k == 30) & (s > 18), STEEL[0])
    # Rust: blotches, thicker toward the guard and on the shadowed back edge.
    r = rng("rusty_sword")
    noise = blocky_noise(N, N, r, cells=(3, 2), weights=(0.55, 0.45))
    bias = np.clip((10 - s) / 45.0, 0, 0.3) + (k - 28) * 0.025
    rusty = blade & (noise + bias > 0.8) & (k >= 29)
    c.fill(rusty & (k <= 30), RUST[0])
    c.fill(rusty & (k >= 31) & (k <= 32), RUST[1])
    c.fill(rusty & (k >= 33), RUST[2])
    pits = rusty & (noise + bias > 0.95)
    c.fill(pits, RUST[2])
    # Nicks in the edge.
    for ss in (2, 12):
        x, y = (ss + 28) // 2, (28 - ss) // 2
        c.rgba[y, x] = 0
        c.fill_px(x + 1, y, RUST[1])
    # Guard: a crossbar across the blade, lit toward its top-left end.
    guard = (s >= -9) & (s <= -7) & (k >= 22) & (k <= 40)
    gl = np.where(k < 27, 0, np.where(k < 34, 1, 2)) + (s == -9)
    for i, col in enumerate(IRON):
        c.fill(guard & (gl == i), col)
    # Grip: leather wrap, banded.
    grip = (s >= -19) & (s <= -10) & (k >= 30) & (k <= 32)
    c.fill(grip & (k == 30), LEATHER[0])
    c.fill(grip & (k == 31), LEATHER[1])
    c.fill(grip & (k == 32), LEATHER[2])
    c.fill(grip & ((s % 3) == 0) & (k <= 31), LEATHER[2])
    # Pommel.
    pom = ellipse(N, N, 4.6, 26.4, 3.0, 3.0)
    lv = shade_levels(pom)
    for i, col in enumerate(IRON):
        c.fill(pom & (lv == i), col)
    c.fill_px(3, 25, (206, 190, 166))
    c.outline(OL)
    return c


def heal_potion():
    c = Canvas(N, N)
    body = ellipse(N, N, 16, 20.5, 9.6, 9.6)
    neck = rect(N, N, 13, 6, 18, 12)
    lip = rect(N, N, 12, 4, 19, 6)
    cork = rect(N, N, 13, 1, 18, 4) & ~rect(N, N, 13, 1, 13, 1) & ~rect(N, N, 18, 1, 18, 1)
    glass = [(150, 172, 196), (98, 116, 142), (62, 74, 98), (40, 46, 66)]
    # Empty glass above the liquid, then the liquid.
    lv = shade_levels(body)
    for i, col in enumerate(glass):
        c.fill(body & (lv == i), col)
    yy, xx = np.mgrid[0:N, 0:N]
    liquid = body & (yy >= 15)
    red = [(240, 104, 96), (204, 42, 52), (150, 22, 42), (96, 12, 32)]
    lvl = shade_levels(liquid, cuts=(0.25, 0.6, 0.86))
    for i, col in enumerate(red):
        c.fill(liquid & (lvl == i), col)
    c.fill(liquid & (yy == 15), red[0])                           # the surface
    c.fill(liquid & (yy == 15) & (xx > 20), red[1])
    # Neck, lip, cork, a cord round the neck.
    for m, cols in ((neck, glass), (lip, [(196, 212, 228), (150, 170, 192), (98, 116, 142), (62, 74, 98)])):
        lv = shade_levels(m, cuts=(0.3, 0.6, 0.85))
        for i, col in enumerate(cols):
            c.fill(m & (lv == i), col)
    cl = [(186, 138, 90), (146, 102, 62), (104, 70, 42)]
    lv = np.clip(shade_levels(cork, cuts=(0.34, 0.75, 2)), 0, 2)
    for i, col in enumerate(cl):
        c.fill(cork & (lv == i), col)
    cord = rect(N, N, 12, 9, 19, 10)
    c.fill(cord & (yy == 9), (214, 186, 132))
    c.fill(cord & (yy == 10), (156, 124, 80))
    c.fill_px(19, 11, (156, 124, 80))
    c.fill_px(20, 12, (156, 124, 80))
    # Glass highlights: a curved streak on the lit side and a glint.
    put(c, [(10, 15), (9, 16), (8, 17), (8, 18), (8, 19), (8, 20)], (255, 236, 236))
    put(c, [(11, 14), (12, 14)], (214, 226, 240))
    put(c, [(9, 22), (9, 23)], (248, 150, 140))
    put(c, [(14, 7), (14, 8)], (226, 236, 246))
    put(c, [(18, 19), (20, 22), (13, 24)], red[0])               # bubbles
    c.outline(OL)
    return c


def cloth_armor():
    c = Canvas(N, N)
    linen = Material((220, 200, 156), (182, 158, 116), (138, 114, 82), (94, 76, 56), line=(70, 54, 40))
    sleeve_l = polygon(N, N, [(7, 5), (11, 6), (11, 13), (7, 21), (2, 19)])
    sleeve_r = polygon(N, N, [(24, 5), (20, 6), (20, 13), (24, 21), (29, 19)])
    torso = polygon(N, N, [(8, 4), (13, 3), (15.5, 7), (18, 3), (23, 4), (23.5, 12), (24, 28), (26, 30), (5, 30),
                           (7, 28), (7.5, 12)])
    c.part(sleeve_l, linen, outline=False)
    c.part(sleeve_r, linen, outline=False)
    c.part(torso, linen)
    yy, xx = np.mgrid[0:N, 0:N]
    # Quilted channels on the body and the sleeves.
    channels = torso & ((xx == 11) | (xx == 15) | (xx == 20)) & (yy >= 9) & (yy <= 27)
    c.fill(channels & (xx < 15), linen.shades[2])
    c.fill(channels & (xx >= 15), linen.shades[3])
    rows = torso & ((yy == 13) | (yy == 24)) & ((xx % 2) == 0)
    c.fill(rows, linen.shades[2])
    c.fill(sleeve_l & (((xx + yy) % 4) == 0) & (yy > 8), linen.shades[2])
    c.fill(sleeve_r & (((xx - yy) % 4) == 0) & (yy > 8), linen.shades[3])
    # Collar: a dark neck opening with lacing.
    neck = polygon(N, N, [(13, 3), (15.5, 8), (18, 3)])
    c.fill(neck, (58, 44, 34))
    put(c, [(15, 9), (16, 10), (15, 11)], (226, 206, 160))
    put(c, [(14, 9), (16, 9), (14, 11), (16, 11)], (94, 76, 56))
    # Belt with a buckle.
    belt = torso & ((yy == 20) | (yy == 21))
    c.fill(belt & (yy == 20), (124, 80, 46))
    c.fill(belt & (yy == 21), (84, 52, 32))
    put(c, [(14, 19), (15, 19), (16, 19), (14, 22), (15, 22), (16, 22), (14, 20), (14, 21), (16, 20), (16, 21)], (214, 180, 96))
    put(c, [(15, 20), (15, 21)], (84, 52, 32))
    # Hem line.
    c.fill(torso & (yy == 29), linen.shades[2])
    c.fill(torso & (yy == 29) & (xx > 16), linen.shades[3])
    c.outline(OL)
    return c


SCROLL_WOOD = [(250, 236, 200), (216, 194, 146), (168, 138, 94), (112, 86, 56)]
SEAL_RED = [(220, 72, 66), (176, 38, 40), (118, 20, 28)]


def scroll(key, ink, glyph, seal=SEAL_RED, rolls=SCROLL_WOOD, gilt=False):
    """An open enhancement scroll between two rolls, a glyph inked on it, a wax seal on a ribbon off the bottom roll.
    glyph(c, s, k, ink) draws the category's mark; gilt adds a gold border and gold roll ends (the stable scroll)."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    paper = [(240, 222, 178), (214, 190, 140), (172, 144, 100), (124, 98, 66)]
    sheet = rect(N, N, 7, 7, 24, 25)
    lv = shade_levels(sheet, cuts=(0.1, 0.8, 0.95))
    for i, col in enumerate(paper):
        c.fill(sheet & (lv == i), col)
    r = rng(key)
    stain = sheet & (blocky_noise(N, N, r, cells=(3, 2)) > 0.74)
    c.fill(stain, paper[2])
    if gilt:
        border = sheet & ((xx == 8) | (xx == 23)) & (yy >= 8) & (yy <= 23)
        c.fill(border, GOLDM[2])
        c.fill(border & (xx == 8), GOLDM[1])
    s, k = sk(N, N)
    glyph(c, s, k, ink)
    put(c, [(9, 10), (10, 10), (9, 11), (21, 22), (22, 22), (22, 21), (9, 21), (9, 22), (10, 22)], ink[0])
    # Rolls at the top and the bottom, wider than the sheet.
    for y0 in (3, 24):
        roll = rect(N, N, 4, y0, 27, y0 + 4)
        rl = np.clip(yy - y0, 0, 4)
        rl = np.array([0, 1, 1, 2, 3])[rl]
        for i, col in enumerate(rolls):
            c.fill(roll & (rl == i), col)
        # Curled ends.
        for x in (4, 27):
            c.fill(roll & (xx == x), rolls[2])
            c.fill_px(x, y0 + 2, rolls[3])
        c.fill_px(5, y0 + 2, rolls[3])
        c.fill_px(26, y0 + 2, rolls[3])
        if gilt:
            for x in (4, 27):
                c.fill(roll & (xx == x), GOLDM[1])
                c.fill(roll & (xx == x) & (yy == y0), GOLDM[0])
                c.fill_px(x, y0 + 3, GOLDM[2])
                c.fill_px(x, y0 + 4, GOLDM[3])
    # A wax seal on a ribbon, hanging off the bottom roll.
    put(c, [(18, 28), (18, 29), (21, 28), (21, 29), (18, 30), (21, 30)], (150, 30, 34) if seal is SEAL_RED else seal[2])
    disc = ellipse(N, N, 19.5, 28.5, 2.6, 2.6)
    sl = shade_levels(disc, cuts=(0.3, 0.7, 2))
    for i, col in enumerate(seal):
        c.fill(disc & (sl == i), col)
    c.fill_px(19, 28, seal[2])
    c.outline(OL)
    return c


def ink_sword(c, s, k, ink):
    """The weapon scrolls' mark: a sword drawn on the sheet, diagonal."""
    blade = (s >= -4) & (s <= 12) & (k >= 31) & (k <= 32)
    c.fill(blade & (k == 31), ink[0])
    c.fill(blade & (k == 32), ink[1])
    c.fill((s >= 11) & (s <= 13) & (k == 31), ink[0])
    guard = (s >= -6) & (s <= -5) & (k >= 27) & (k <= 36)
    c.fill(guard, ink[1])
    hilt = (s >= -10) & (s <= -7) & (k >= 31) & (k <= 32)
    c.fill(hilt, ink[1])


def ink_shield(c, s, k, ink):
    """The armor scroll's mark: a heater shield outline with a cross band, drawn upright."""
    yy, xx = np.mgrid[0:N, 0:N]
    sh = polygon(N, N, [(11, 9), (21, 9), (21, 15), (19, 19), (16, 22), (13, 19), (11, 15)])
    rim = sh & dilate(~sh, 1)
    c.fill(rim, ink[1])
    c.fill(rim & (xx < 16) & (yy < 16), ink[0])
    c.fill(sh & ((xx == 15) | (xx == 16)) & (yy >= 9), ink[1])
    c.fill(sh & (yy == 13), ink[0])


def weapon_scroll():
    """An open scroll, a sword drawn on it in dried blood red, a red wax seal (a normal weapon scroll)."""
    return scroll("weapon_scroll", [(150, 36, 32), (100, 22, 24)], ink_sword)


def armor_scroll():
    """An open scroll, a shield drawn on it in iron-gall blue-black, a blue wax seal (a normal armor scroll)."""
    return scroll("armor_scroll", [(48, 74, 140), (30, 44, 96)], ink_shield,
                  seal=[(110, 150, 226), (56, 92, 176), (30, 48, 112)])


def stable_weapon_scroll():
    """The stable weapon scroll: the weapon scroll's sword in red ink, but a gilt border, gold-capped dark rolls and a
    gold seal, so it reads as the precious kind."""
    return scroll("stable_weapon_scroll", [(150, 36, 32), (100, 22, 24)], ink_sword, seal=GOLDM[:3],
                  rolls=[(170, 120, 80), (132, 88, 56), (96, 62, 40), (64, 40, 28)], gilt=True)


def slash():
    """A sword's cut: a bright crescent sweeping from the top right round to the bottom left, a thinner trail inside."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    co, ro = (19.0, 19.0), 16.6
    ci, ri = (23.6, 23.6), 16.4
    d_out = np.sqrt((xx - co[0]) ** 2 + (yy - co[1]) ** 2)
    d_in = np.sqrt((xx - ci[0]) ** 2 + (yy - ci[1]) ** 2)
    crescent = (d_out <= ro) & (d_in > ri)
    depth = ro - d_out                       # 0 at the outer (lit) edge
    width = np.maximum(d_in - ri + depth, 0.1)
    t = depth / width                        # 0 outer edge .. 1 inner edge
    cols = [(255, 255, 255), (255, 242, 196), (250, 196, 104), (214, 116, 50), (150, 52, 32)]
    lv = np.digitize(t, [0.3, 0.55, 0.78, 0.92])
    lv = np.where(width < 2.2, np.maximum(lv, 2), lv)     # the thin ends burn out to orange
    lv = np.where(width < 1.2, 3, lv)
    for i, col in enumerate(cols):
        c.fill(crescent & (lv == i), col)
    d2 = np.sqrt((xx - 21.5) ** 2 + (yy - 21.5) ** 2)
    trail = (d2 <= 10.4) & (d2 > 9.2) & (np.sqrt((xx - 23.6) ** 2 + (yy - 23.6) ** 2) > 9.4)
    trail &= (xx + yy < 36) & (np.abs(xx - yy) < 11)
    c.fill(trail & ~dilate(crescent), cols[2])
    c.fill(trail & ~dilate(crescent) & (xx + yy < 34), cols[1])
    put(c, [(30, 6), (31, 4), (27, 2)], cols[1])                     # sparks off the leading end
    c.outline(OL)
    return c


CRY_HEAD = """
................................
................................
................................
........WWHHhh..................
......WWHHHhhhhm................
.....WHHHhhhhhhmm...............
....WHHhhhhhhhhhmm..............
....HHhhhhhhhhhhmm..............
...HHhhhhhhhhhhmmmd.............
...Hhhhhhhhhhhhmmmd.............
..WHHHHHHHHhhhhhhhmd............
..mmmmmmmmmmmmmmmmmd............
...nnnSSSSkkkkSHm...............
...nnsSSSSSeekSHmk..............
...nnssSSSSSSSsHmss.............
...nnsssSSSSSSsHmSsk............
...nnsskssSSSSsHmsSsk...........
...bnsskssSSSsssssssssk.........
...bnnskksssssssooooooo.........
...bbnskkssssssoTTTTTTT.........
...bbnnkkssssssMMMMMMMM.........
...bbnnkksssssoMMMMMMMMM........
...BbbnnkksssoMMMMtttMM.........
...BbbbnnkkksoMMMtttTTT.........
...BBbbbnnkkkbbMMMTTTT..........
...BBBbbbbnnnbbbbbbbbn..........
....BBBBbbbbbbbbbbbbn...........
.....BBBBBbbbbbbbbnn............
......BBBBBbbbbbnnn.............
........BBBbbbnn................
................................
................................
"""
CRY_COLORS = {
    "W": STEEL[0], "H": STEEL[1], "h": STEEL[2], "m": STEEL[3], "d": STEEL[4],
    "S": (238, 186, 142), "s": (206, 144, 104), "k": (156, 98, 72), "e": (40, 20, 22),
    "M": (52, 10, 16), "t": (180, 64, 66), "T": (236, 226, 210), "o": (70, 34, 30),
    "B": (176, 114, 62), "b": (130, 80, 44), "n": (88, 52, 30),
}


def ascii_art(c, art, colors):
    rows = [r for r in art.strip("\n").split("\n")]
    for y, row in enumerate(rows[:N]):
        for x, ch in enumerate(row[:N]):
            if ch in colors:
                c.fill_px(x, y, colors[ch])


def battle_cry():
    """A bearded warrior in a nasal helm shouting, the shout rolling out in arcs."""
    c = Canvas(N, N)
    ascii_art(c, CRY_HEAD, CRY_COLORS)
    yg, xg = grid(N, N)
    cx, cy = 17.0, 21.5
    d = np.sqrt((xg - cx) ** 2 + (yg - cy) ** 2)
    ang = np.degrees(np.arctan2(yg - cy, xg - cx))
    gold = [(255, 240, 168), (246, 186, 72), (196, 112, 40)]
    for r0, spread in ((7.7, 40), (11.6, 34)):
        arc = (np.abs(ang) < spread) & (d > r0) & (d <= r0 + 1.4) & (xg > cx + 6.4)
        c.fill(arc & (yg < cy - 1.5), gold[0])
        c.fill(arc & (yg >= cy - 1.5) & (yg < cy + 2.5), gold[1])
        c.fill(arc & (yg >= cy + 2.5), gold[2])
    c.outline(OL)
    return c


# ---- Step 2 (the whole set): the other items and skills, in the family of the six approved icons. ----

GOLDM = [(255, 236, 160), (232, 186, 86), (168, 118, 46), (106, 70, 30)]
WOOD = [(200, 150, 94), (164, 114, 66), (124, 84, 48), (86, 56, 34)]
LINEN = [(226, 208, 166), (188, 164, 122), (142, 118, 86), (98, 80, 58)]
WOOL = [(160, 168, 116), (124, 132, 86), (90, 98, 62), (60, 66, 44)]
TAN = [(214, 160, 104), (180, 124, 74), (140, 92, 54), (98, 62, 38)]
DARK_LEATHER = [(150, 92, 56), (112, 64, 38), (80, 44, 28), (52, 28, 20)]
COPPER = [(255, 196, 150), (226, 132, 76), (170, 86, 46), (108, 50, 30)]
FLESH = [(250, 178, 170), (224, 132, 128), (176, 92, 96), (120, 58, 66)]


def paint(c, mask, cols, cuts=None):
    """Fills a mask with form shading (lit top-left), one color per level."""
    cuts = cuts or ((0.22, 0.6, 0.84) if len(cols) == 4 else (0.18, 0.45, 0.7, 0.88)[:len(cols) - 1])
    lv = np.clip(shade_levels(mask, cuts), 0, len(cols) - 1)
    for i, col in enumerate(cols):
        c.fill(mask & (lv == i), col)


def blade_lanes(c, m, k, k0, lanes):
    """Paints a diagonal blade lane by lane from its lit edge (k0) across."""
    for i, col in enumerate(lanes):
        c.fill(m & (k == k0 + i), col)


def iron_sword():
    """A clean steel arming sword, point to the top right: broad bright blade with a fuller, a straight steel guard
    with knobbed ends, a dark leather grip, a round pommel. Shorter than the long sword, no rust."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    blade = (s >= -6) & (s <= 26) & (k >= 28) & (k <= 34) & (np.abs(k - 31) <= np.minimum(3, (26 - s) / 1.4))
    blade_lanes(c, blade, k, 28, [STEEL[0], STEEL[0], STEEL[1], STEEL[3], STEEL[2], STEEL[3], STEEL[4]])
    c.fill(blade & (k == 31) & (s > 17), STEEL[1])
    c.fill(blade & (k == 30) & (s > 17), STEEL[0])
    c.fill(blade & (k == 32) & (s > 17), STEEL[3])
    guard = (s >= -9) & (s <= -7) & (k >= 23) & (k <= 39)
    paint(c, guard, STEEL[1:5])
    for kk in (22, 40):                        # knobs on the guard's ends
        c.fill((s >= -10) & (s <= -6) & (np.abs(k - kk) <= 1) & (np.abs(s + 8) + np.abs(k - kk) <= 2), STEEL[2])
    grip = (s >= -19) & (s <= -10) & (k >= 30) & (k <= 32)
    blade_lanes(c, grip, k, 30, DARK_LEATHER[:3])
    c.fill(grip & ((s % 4) == 0), DARK_LEATHER[3])
    pom = ellipse(N, N, 4.6, 26.4, 3.0, 3.0)
    paint(c, pom, STEEL[1:5])
    c.fill_px(3, 25, STEEL[0])
    c.outline(OL)
    return c


def long_sword():
    """A long sword: a narrower blade from corner to corner, brass quillons swept toward the point, a long two-hand
    grip with two bands and a brass pommel."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    blade = (s >= -3) & (s <= 30) & (k >= 29) & (k <= 33) & (np.abs(k - 31) <= np.minimum(2, (30 - s) / 2.2))
    blade_lanes(c, blade, k, 29, [STEEL[0], STEEL[1], STEEL[3], STEEL[2], STEEL[4]])
    c.fill(blade & (k == 31) & (s > 22), STEEL[2])
    # Quillons: a bar across, its ends swept forward (toward the point), in brass.
    guard = ((s >= -6) & (s <= -4) & (k >= 24) & (k <= 38)) | ((s >= -4) & (s <= -2) & ((k == 23) | (k == 24) | (k == 38) | (k == 39)))
    paint(c, guard, GOLDM)
    c.fill((s == -4) & (k >= 30) & (k <= 32), GOLDM[1])         # the ricasso block
    grip = (s >= -22) & (s <= -7) & (k >= 30) & (k <= 32)
    blade_lanes(c, grip, k, 30, LEATHER)
    c.fill(grip & ((s == -12) | (s == -17)), GOLDM[2])          # two brass bands
    c.fill(grip & ((s == -12) | (s == -17)) & (k == 30), GOLDM[0])
    pom = ellipse(N, N, 3.0, 28.0, 2.6, 2.6)
    paint(c, pom, GOLDM)
    c.fill_px(2, 26, GOLDM[0])
    c.outline(OL)
    return c


def long_sword_blade():
    """The long sword's blade alone, a crafting part: the narrow blade, a bare dark tang with a rivet hole and no
    hilt; the blade's lower part still dark with forge scale."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    blade = (s >= -6) & (s <= 29) & (k >= 29) & (k <= 33) & (np.abs(k - 31) <= np.minimum(2, (29 - s) / 2.2))
    blade_lanes(c, blade, k, 29, [STEEL[0], STEEL[1], STEEL[3], STEEL[2], STEEL[4]])
    scale = blade & (s <= 2)
    c.fill(scale & (k <= 30), STEEL[2])
    c.fill(scale & (k >= 31), STEEL[4])
    c.fill(blade & (s >= -6) & (s <= -5), (88, 84, 96))          # the shoulders, square
    tang = (s >= -22) & (s <= -7) & (k >= 30) & (k <= 32) & (np.abs(k - 31) <= np.minimum(1, (s + 23) / 3))
    blade_lanes(c, tang, k, 30, [STEEL[2], STEEL[3], STEEL[4]])
    hole = (s >= -16) & (s <= -15) & (k == 31)
    c.fill(hole, OL)
    c.outline(OL)
    return c


def great_axe():
    """A two-handed great axe: a long ash haft across the square, a broad bearded iron blade at the top right facing
    the top left, with a bright bevelled edge, a back spike, a leather grip and an iron butt cap."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    haft = (s >= -28) & (s <= 17) & (k >= 30) & (k <= 32)
    blade_lanes(c, haft, k, 30, WOOD[:3])
    grip = haft & (s >= -22) & (s <= -12)
    blade_lanes(c, grip, k, 30, LEATHER)
    c.fill(grip & ((s % 3) == 0), LEATHER[2])
    cap = haft & (s <= -25)
    blade_lanes(c, cap, k, 30, IRON[:3])
    sc = 8
    d = 31 - k                                    # distance from the haft toward the top left, in lanes
    bit = (d >= 2) & (np.abs(s - sc) <= 2.5 + 0.034 * d * d) & (((s - sc) / 13.5) ** 2 + (d / 21.0) ** 2 <= 1.0)
    paint(c, bit, [STEEL[1], STEEL[2], STEEL[3], STEEL[4]], cuts=(0.3, 0.6, 0.86))
    bevel = bit & ~(((s - sc) / 12.0) ** 2 + (d / 18.2) ** 2 <= 1.0)
    c.fill(bevel, STEEL[0])
    c.fill(bevel & (s < sc - 6), STEEL[1])
    c.fill(bit & (d >= 2) & (d <= 4) & (np.abs(s - sc) <= 2), STEEL[3])
    spike = (d <= -2) & (d >= -9) & (np.abs(s - sc) <= (9 + d) * 0.45)
    paint(c, spike, [STEEL[2], STEEL[3], STEEL[4]], cuts=(0.4, 0.8))
    socket = (np.abs(s - sc) <= 4) & (k >= 28) & (k <= 34)
    paint(c, socket, IRON)
    c.fill(socket & (np.abs(s - sc) == 3) & ((k == 29) | (k == 33)), (206, 190, 166))
    c.outline(OL)
    return c


def wooden_shield():
    """A round wooden shield, front on: vertical planks, an iron rim with rivets and a domed iron boss."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d = np.sqrt((xx - 16) ** 2 + (yy - 16) ** 2)
    disc = d <= 14.6
    wood = disc & (d <= 12.4)
    rim = disc & ~wood
    paint(c, wood, WOOD)
    ix, iy = np.mgrid[0:N, 0:N][1], np.mgrid[0:N, 0:N][0]
    seams = wood & ((ix == 9) | (ix == 15) | (ix == 21))
    c.fill(seams, WOOD[3])
    c.fill(wood & ((ix == 10) | (ix == 16) | (ix == 22)) & (iy < 16), WOOD[0])
    grain = wood & (blocky_noise(N, N, rng("wooden_shield"), cells=(1, 2), weights=(0.5, 0.5)) > 0.8)
    c.fill(grain & ~seams, WOOD[2])
    c.fill(rim, IRON[1])
    c.fill(rim & (xx + yy < 30), IRON[0])
    c.fill(rim & (xx + yy > 34), IRON[2])
    c.fill(rim & (d > 13.8) & (xx + yy > 34), IRON[3])
    for a in range(0, 360, 45):
        rx = int(round(16 + 13.4 * np.cos(np.radians(a)) - 0.5))
        ry = int(round(16 + 13.4 * np.sin(np.radians(a)) - 0.5))
        c.fill_px(rx, ry, (206, 190, 166) if rx + ry < 31 else IRON[3])
    boss = ellipse(N, N, 16, 16, 4.6, 4.6)
    c.fill(dilate(boss) & ~boss, IRON[3])
    paint(c, boss, [STEEL[1], STEEL[2], STEEL[3], STEEL[4]])
    c.fill_px(14, 14, STEEL[0])
    c.fill_px(15, 14, STEEL[0])
    c.outline(OL)
    return c


def iron_helmet():
    """An iron nasal helmet, front on: a riveted spangenhelm dome with a lit ridge, a brow band with rivets, a nasal
    and cheek pieces, the dark inside seen through the face opening."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    dome = ellipse(N, N, 16, 16, 11.6, 13) & (yy <= 16)
    band = rect(N, N, 4, 15, 27, 18) & ellipse(N, N, 16, 16, 12.2, 14)
    cheeks = polygon(N, N, [(4, 18), (10, 18), (10, 25), (8, 29), (5, 27)]) | polygon(N, N, [(28, 18), (22, 18), (22, 25), (24, 29), (27, 27)])
    inside = rect(N, N, 10, 19, 21, 27)
    c.fill(inside, (40, 38, 48))
    c.fill(inside & (yy <= 20), (24, 22, 30))
    paint(c, dome, [STEEL[0], STEEL[1], STEEL[2], STEEL[3], STEEL[4]])
    ridge = dome & (xx >= 15) & (xx <= 16)
    c.fill(ridge & (xx == 15), STEEL[0])
    c.fill(ridge & (xx == 16), STEEL[3])
    for x0 in (9, 22):                         # the segments' strips
        c.fill(dome & (xx == x0) & (yy > 6), IRON[1] if x0 == 9 else IRON[2])
    paint(c, band, IRON)
    c.fill(band & (yy == 15), IRON[0])
    for x in (6, 11, 20, 25):
        c.fill_px(x, 16, (226, 214, 190))
        c.fill_px(x, 17, IRON[3])
    paint(c, cheeks, [STEEL[1], STEEL[2], STEEL[3], STEEL[4]])
    nasal = rect(N, N, 15, 17, 16, 27)
    c.fill(nasal & (xx == 15), STEEL[1])
    c.fill(nasal & (xx == 16), STEEL[3])
    c.fill_px(15, 27, STEEL[2])
    c.outline(OL)
    return c


def leather_cap():
    """A stitched leather cap with ear flaps and a rolled brim, front on: brown, seams of pale stitches, laces."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    dome = ellipse(N, N, 16, 18, 12, 13) & (yy <= 18)
    flaps = polygon(N, N, [(4, 17), (10, 17), (10, 25), (7, 27), (4, 25)]) | polygon(N, N, [(28, 17), (22, 17), (22, 25), (25, 27), (28, 25)])
    brim = rect(N, N, 4, 17, 27, 20) & ellipse(N, N, 16, 18, 12.6, 14)
    c.fill(rect(N, N, 10, 20, 21, 22), (46, 30, 22))        # the inside under the brim
    paint(c, dome, TAN)
    stitch = (206, 182, 140)
    seam = dome & (((xx == 16) & (yy % 2 == 0)) | ((np.abs(np.sqrt((xx - 26) ** 2 + (yy - 18) ** 2) - 13.5) < 0.6) & (yy % 2 == 1)))
    seam |= dome & (np.abs(np.sqrt((xx - 6) ** 2 + (yy - 18) ** 2) - 13.5) < 0.6) & (yy % 2 == 1)
    c.fill(dome & ((xx == 17) & (yy > 6)), TAN[3])
    c.fill(seam & (yy > 6), stitch)
    paint(c, flaps, DARK_LEATHER[:3] + [DARK_LEATHER[3]])
    paint(c, brim, DARK_LEATHER)
    c.fill(brim & (yy == 17), DARK_LEATHER[0])
    c.fill(brim & (yy == 18) & ((xx % 3) == 0), stitch)
    put(c, [(6, 27), (6, 28), (7, 29), (25, 27), (25, 28), (24, 29)], LEATHER[2])     # laces
    put(c, [(15, 3), (16, 3), (16, 4)], TAN[1])                                         # the top knot
    c.outline(OL)
    return c


def cloth_hood():
    """A wool hood with a short shoulder cape, front on: a pointed peak leaning back, the face opening in shadow,
    folds on the cape, a stitched edge round the face."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    hood = polygon(N, N, [(17, 1), (21, 3), (24, 8), (25, 14), (25, 19), (29, 23), (30, 29), (2, 29), (3, 23), (7, 19),
                          (7, 13), (9, 7), (13, 3)])
    paint(c, hood, WOOL)
    face = ellipse(N, N, 16, 15.5, 5.6, 7.2)
    rim = dilate(face) & ~face
    c.fill(rim, WOOL[0])
    c.fill(rim & (xx > 16), WOOL[1])
    c.fill(face, (34, 28, 26))
    c.fill(face & (yy < 12), (20, 16, 18))
    c.fill(face & (yy > 19) & (xx > 13) & (xx < 19), (52, 42, 38))
    c.fill(hood & ((xx == 9) | (xx == 23)) & (yy > 22), WOOL[3])
    c.fill(hood & ((xx == 13) | (xx == 19)) & (yy > 24), WOOL[2])
    c.fill(hood & (yy == 28), WOOL[3])
    c.fill(hood & ((yy == 20) | (yy == 21)) & (xx > 6) & (xx < 26) & ~dilate(face, 1), WOOL[2])
    put(c, [(15, 4), (14, 5), (14, 6)], WOOL[0])
    c.outline(OL)
    return c


def cloth_cloak():
    """A wool cloak, front on, hanging open from a brass clasp: rounded shoulders, the dark red lining showing in the
    opening, folds, a darker hem; no face opening (the hood is its own item)."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    body = polygon(N, N, [(10, 3), (22, 3), (26, 6), (27, 12), (28, 22), (30, 29), (24, 30), (19, 29), (13, 30), (8, 29),
                          (2, 29), (4, 22), (5, 12), (6, 6)])
    paint(c, body, WOOL)
    lining = polygon(N, N, [(16, 9), (21, 30), (11, 30)])
    c.fill(lining & body, (92, 40, 38))
    c.fill(lining & body & (xx > 16), (66, 28, 30))
    trim = dilate(lining) & ~lining & body
    c.fill(trim & (xx < 16), WOOL[0])
    c.fill(trim & (xx > 16), WOOL[2])
    for x0, col in ((7, WOOL[2]), (11, WOOL[3]), (21, WOOL[3]), (25, WOOL[2])):
        fold = body & ~lining & (np.abs(xx - (x0 + (yy - 10) * (x0 - 16) / 36.0)) < 0.6) & (yy > 12)
        c.fill(fold, col)
    collar = polygon(N, N, [(9, 2), (23, 2), (25, 6), (16, 9), (7, 6)])
    paint(c, collar, WOOL[1:] + [(44, 48, 32)])
    c.fill(collar & (yy == 2), WOOL[0])
    c.fill(body & ~lining & (yy >= 28), WOOL[3])
    clasp = ellipse(N, N, 16, 8.5, 2.3, 2.3)
    paint(c, clasp, GOLDM)
    c.fill_px(15, 7, GOLDM[0])
    c.outline(OL)
    return c


def cloth_gloves():
    """A quilted linen glove, palm out, fingers up, a leather cuff with a buckle strap."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    hand = polygon(N, N, [(8, 15), (8, 6), (11, 5), (12, 11), (13, 3), (16, 3), (17, 11), (18, 4), (21, 5), (21, 12),
                          (22, 8), (25, 8), (25, 13), (23, 21), (22, 23), (9, 23)])
    thumb = polygon(N, N, [(9, 15), (5, 11), (3, 12), (3, 15), (8, 21)])
    paint(c, thumb, LINEN)
    c.part(hand, Material(*LINEN, line=LINEN[3]))
    for x0 in (12, 17, 21):
        c.fill(hand & (xx == x0) & (yy > 4) & (yy < 13), LINEN[3])
    c.fill(hand & (yy == 16) & (xx > 8) & (xx < 23) & (xx % 2 == 0), LINEN[2])
    c.fill(hand & (yy == 19) & (xx > 8) & (xx < 23) & (xx % 2 == 1), LINEN[2])
    cuff = polygon(N, N, [(8, 22), (23, 22), (24, 29), (7, 29)])
    paint(c, cuff, LEATHER + [(46, 28, 20)])
    c.fill(cuff & (yy == 22), LEATHER[0])
    c.fill(cuff & ((yy == 25) | (yy == 26)) & (xx >= 7), DARK_LEATHER[2])
    put(c, [(12, 24), (13, 24), (14, 24), (12, 27), (13, 27), (14, 27), (12, 25), (12, 26), (14, 25), (14, 26)], GOLDM[1])
    c.fill_px(12, 24, GOLDM[0])
    c.outline(OL)
    return c


def cloth_boots():
    """A pair of soft linen boots in profile, toes to the right: wrapped with leather straps, leather soles; the far
    boot behind, darker."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]

    def boot(dx, dy):
        return polygon(N, N, [(5 + dx, 3 + dy), (15 + dx, 3 + dy), (15 + dx, 16 + dy), (22 + dx, 19 + dy),
                              (24 + dx, 22 + dy), (24 + dx, 24 + dy), (4 + dx, 24 + dy), (5 + dx, 16 + dy)])
    far, near = boot(5, 1), boot(0, 4)
    paint(c, far, [LINEN[2], LINEN[3], (76, 62, 46), (58, 46, 34)])
    c.fill(far & (yy >= 24), (46, 30, 22))
    c.fill(dilate(near) & ~near & far, OL)
    c.part(near, Material(*LINEN, line=OL))
    c.fill(near & (yy >= 26), DARK_LEATHER[2])
    c.fill(near & (yy == 26), DARK_LEATHER[1])
    c.fill(near & (yy == 28) & (xx > 5), DARK_LEATHER[3])
    cuff = near & (yy >= 7) & (yy <= 9)
    c.fill(cuff, LINEN[0])
    c.fill(cuff & (yy == 9), LINEN[2])
    straps = near & (yy > 10) & (yy < 24) & (((xx + yy) % 5) == 0) & (xx < 16)
    c.fill(straps, LEATHER[1])
    c.fill(near & (yy > 10) & (yy < 24) & (((xx + yy) % 5) == 1) & (xx < 16), LEATHER[2])
    c.outline(OL)
    return c


def rage_potion():
    """A conical flask of fiery orange brew, a black wax stopper, embers rising in it: a different shape and color
    from the round red heal potion."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    glass = [(150, 172, 196), (98, 116, 142), (62, 74, 98), (40, 46, 66)]
    body = polygon(N, N, [(13, 10), (19, 10), (19, 14), (27, 28), (26, 30), (6, 30), (5, 28), (13, 14)])
    paint(c, body, glass)
    liquid = body & (yy >= 17)
    fire = [(255, 226, 132), (252, 160, 44), (214, 92, 22), (140, 44, 18)]
    paint(c, liquid, fire, cuts=(0.25, 0.6, 0.86))
    c.fill(liquid & (yy == 17), fire[0])
    c.fill(liquid & (yy == 17) & (xx > 18), fire[1])
    c.fill(body & (yy == 30), (40, 46, 66))
    neck = rect(N, N, 13, 6, 18, 10)
    paint(c, neck, glass)
    lip = rect(N, N, 12, 5, 19, 6)
    paint(c, lip, [(196, 212, 228), (150, 170, 192), (98, 116, 142), (62, 74, 98)])
    stopper = rect(N, N, 13, 1, 18, 4) & ~rect(N, N, 13, 1, 13, 1) & ~rect(N, N, 18, 1, 18, 1)
    paint(c, stopper, [(84, 72, 80), (48, 40, 48), (28, 22, 28)], cuts=(0.34, 0.75))
    put(c, [(19, 4), (20, 5), (20, 6)], (48, 40, 48))                       # the wax dripping
    put(c, [(12, 18), (11, 20), (10, 22), (9, 24)], (255, 244, 220))         # glass streak
    put(c, [(14, 12), (14, 13)], (226, 236, 246))
    put(c, [(17, 21), (14, 24), (20, 25), (16, 27)], fire[0])                # embers
    put(c, [(18, 20), (13, 23)], (255, 255, 230))
    c.outline(OL)
    return c


def bandage():
    """A roll of linen bandage, its spiral end toward the viewer, the loose strip unrolling down to the right."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    ix, iy = np.mgrid[0:N, 0:N][1], np.mgrid[0:N, 0:N][0]
    cloth = [(250, 246, 232), (222, 214, 194), (176, 166, 146), (124, 114, 100)]
    strip = polygon(N, N, [(13, 19), (22, 19), (26, 23), (30, 27), (30, 30), (21, 30), (18, 26)])
    paint(c, strip, cloth)
    c.fill(strip & (iy == 25) & (ix > 17), cloth[2])
    c.fill(strip & (iy >= 29), cloth[2])
    body = rect(N, N, 10, 4, 23, 21) | ellipse(N, N, 23, 12.5, 4.2, 8.6)
    c.fill(dilate(body) & ~body & strip, cloth[3])
    paint(c, body, cloth)
    c.fill(body & ((ix == 14) | (ix == 18) | (ix == 22)) & (iy > 5) & (iy < 21), cloth[2])
    c.fill(body & (iy <= 5) & (ix < 23), cloth[0])
    end = ellipse(N, N, 10, 12.5, 5.8, 8.6)
    paint(c, end, [cloth[0], cloth[1], cloth[1], cloth[2]])
    d = np.sqrt(((xx - 10.5) / 0.68) ** 2 + (yy - 12.8) ** 2)
    c.fill(end & (np.abs(d - 6.2) < 0.55), cloth[2])
    c.fill(end & (np.abs(d - 3.8) < 0.55), cloth[2])
    c.fill(end & (d < 1.6), cloth[3])
    c.fill(dilate(end) & ~end & body, cloth[2])
    c.outline(OL)
    return c


def rare_spellbook():
    """A thick tome lying at an angle: a wine-red leather cover with gold corner plates and a gold ring round a
    glowing blue gem, the page block showing along the bottom and the right, a brass clasp."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    pts = [(4, 6), (21, 1), (26, 19), (9, 25)]
    red = [(196, 78, 96), (150, 44, 66), (108, 28, 50), (70, 18, 36)]
    back = polygon(N, N, [(x + 3, y + 5) for x, y in pts])
    c.fill(back, red[3])
    pages = polygon(N, N, [(x + 2, y + 3) for x, y in pts])
    c.fill(pages, (214, 198, 160))
    c.fill(pages & ((xx + yy) % 2 == 0), (178, 160, 122))
    cover = polygon(N, N, pts)
    c.fill(dilate(cover) & ~cover & (pages | back), OL)
    paint(c, cover, red)
    spine = cover & polygon(N, N, [(4, 6), (6.5, 5.3), (11.5, 24.3), (9, 25)])
    c.fill(spine, red[3])
    for y in (10, 15, 20):
        x = int(4 + (y - 6) * 5 / 19)
        put(c, [(x, y), (x + 1, y), (x + 2, y - 1)], GOLDM[1])
    for (x, y) in pts[1:]:
        plate = cover & (np.abs(xx - x) + np.abs(yy - y) <= 4)
        c.fill(plate, GOLDM[1])
        c.fill(plate & (xx + yy < x + y), GOLDM[0])
        c.fill(plate & (np.abs(xx - x) + np.abs(yy - y) == 4), GOLDM[2])
    ring = ellipse(N, N, 15.5, 13, 4.4, 4.4) & ~ellipse(N, N, 15.5, 13, 3.0, 3.0)
    c.fill(ring, GOLDM[1])
    c.fill(ring & (xx + yy < 28), GOLDM[0])
    c.fill(ring & (xx + yy > 30), GOLDM[2])
    gem = ellipse(N, N, 15.5, 13, 2.0, 2.0)
    c.fill(gem, (100, 200, 250))
    c.fill_px(14, 12, (230, 250, 255))
    c.fill_px(16, 14, (40, 110, 200))
    clasp = rect(N, N, 25, 13, 28, 15)
    paint(c, clasp, GOLDM)
    c.outline(OL)
    return c


def lumps(c, shapes, cols, key, fleck=None, vein=None):
    """A small pile of faceted lumps (back to front): each lump a polygon shaded by facet from the top-left light,
    an inner outline between lumps; optional flecks (metal glints) and veins (colored seams)."""
    r = rng(key)
    for pts in shapes:
        m = polygon(N, N, pts)
        c.fill(dilate(m) & ~m & c.mask, OL)
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        yy, xx = np.mgrid[0:N, 0:N]
        ang = np.degrees(np.arctan2(yy + 0.5 - cy, xx + 0.5 - cx))
        # Facets: the top-left face lit, the top-right and left mid, the bottom dark.
        lv = np.where((ang < -100) & (ang > -170), 0, np.where((ang <= -10) & (ang >= -100), 1, np.where(ang > 60, 3, 2)))
        lv = np.where((ang >= 150) | (ang <= -170), 1, lv)
        core = m & (np.abs(xx + 0.5 - cx) + np.abs(yy + 0.5 - cy) < 2.2)
        for i, col in enumerate(cols):
            c.fill(m & (lv == i), col)
        c.fill(core, cols[1])
        rim = (edge(m, -1, 0) | edge(m, 0, -1)) & (lv <= 1)
        c.fill(rim, cols[0])
        c.fill(edge(m, 1, 0) & (lv >= 2), cols[3])
        if vein is not None:
            n = blocky_noise(N, N, r, cells=(2, 1), weights=(0.6, 0.4))
            c.fill(m & (n > 0.74), vein[1])
            c.fill(m & (n > 0.84), vein[0])
        if fleck is not None:
            spots = np.argwhere(m & ~dilate(~m, 1))
            for j in r.choice(len(spots), size=min(3, len(spots)), replace=False):
                y, x = spots[j]
                c.fill_px(int(x), int(y), fleck)


def coal():
    """Three lumps of coal: black with cold blue-grey facets and a few glints."""
    c = Canvas(N, N)
    cols = [(110, 114, 132), (62, 64, 80), (38, 38, 50), (22, 22, 30)]
    lumps(c, [[(14, 4), (22, 3), (27, 9), (25, 16), (16, 16), (12, 10)],
              [(4, 14), (11, 11), (17, 15), (16, 24), (8, 26), (3, 21)],
              [(15, 17), (24, 15), (29, 21), (27, 28), (18, 29), (13, 24)]], cols, "coal", fleck=(196, 206, 230))
    c.outline(OL)
    return c


def iron_ore():
    """Lumps of iron ore: brown-grey rock with rust-red seams and bright metal flecks (coal is black, no seams)."""
    c = Canvas(N, N)
    cols = [(170, 150, 134), (126, 108, 98), (90, 76, 72), (60, 50, 50)]
    lumps(c, [[(13, 4), (22, 3), (27, 10), (24, 17), (14, 17), (10, 10)],
              [(3, 15), (11, 11), (18, 15), (17, 24), (9, 27), (3, 22)],
              [(16, 16), (25, 15), (29, 22), (26, 29), (17, 29), (14, 23)]], cols, "iron_ore",
          fleck=(236, 232, 236), vein=[(214, 104, 60), (150, 62, 40)])
    c.outline(OL)
    return c


def crystal():
    """A cluster of pale blue crystals: one tall six-sided prism leaning right, two small ones at its foot; each
    prism lit on its left face, a bright edge line, a white glint."""
    c = Canvas(N, N)
    cols = [(226, 250, 255), (140, 214, 244), (72, 152, 214), (40, 92, 168)]

    def prism(base, tip, w):
        (bx, by), (tx, ty) = base, tip
        dx, dy = tx - bx, ty - by
        L = (dx * dx + dy * dy) ** 0.5
        nx, ny = -dy / L * w, dx / L * w
        body = [(bx + nx, by + ny), (tx + nx * 0.9 - dx * 0.12, ty + ny * 0.9 - dy * 0.12), (tx, ty),
                (tx - nx * 0.9 - dx * 0.12, ty - ny * 0.9 - dy * 0.12), (bx - nx, by - ny)]
        m = polygon(N, N, body)
        left = polygon(N, N, [(bx + nx, by + ny), (tx + nx * 0.9 - dx * 0.12, ty + ny * 0.9 - dy * 0.12), (tx, ty), (bx, by)])
        c.fill(dilate(m) & ~m & c.mask, OL)
        c.fill(m, cols[2])
        c.fill(m & left, cols[1])
        c.fill(m & ~left & ~polygon(N, N, [(bx, by), (tx, ty), (bx - nx * 0.4, by - ny * 0.4)]), cols[3])
        spine = polygon(N, N, [(bx - 0.6, by), (tx - 0.4, ty + 0.6), (tx + 0.4, ty + 0.6), (bx + 0.6, by)])
        c.fill(m & spine, cols[0])
        return m

    prism((15, 29), (19, 2), 5.6)
    prism((7, 29), (4, 17), 3.4)
    prism((24, 29), (28, 19), 3.0)
    put(c, [(15, 9), (15, 10), (14, 10)], (255, 255, 255))
    put(c, [(5, 21)], (255, 255, 255))
    rock = polygon(N, N, [(3, 28), (29, 27), (30, 30), (2, 30)])
    c.fill(rock & ~c.mask, (90, 80, 76))
    c.outline(OL)
    return c


def copper_ring():
    """A broad copper band at an angle, a raised flat bezel engraved with a line, its inside shadowed."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    outer = ((xx - 16) / 12.5) ** 2 + ((yy - 17.5) / 9.5) ** 2 <= 1
    inner = ((xx - 16) / 8.4) ** 2 + ((yy - 18.5) / 5.6) ** 2 <= 1
    band = outer & ~inner
    paint(c, band, COPPER)
    inside = band & (yy > 18.5) & (((xx - 16) / 10.6) ** 2 + ((yy - 18.2) / 7.6) ** 2 <= 1)
    c.fill(inside, COPPER[3])
    c.fill(inside & (yy > 22), COPPER[2])
    c.fill(band & (np.abs(((xx - 16) / 11.6) ** 2 + ((yy - 17.5) / 8.7) ** 2 - 1) < 0.09) & (yy < 16), COPPER[0])
    bezel = polygon(N, N, [(11, 5), (21, 5), (23, 9), (16, 11), (9, 9)])
    paint(c, bezel, COPPER)
    c.fill(bezel & (yy < 6.5), COPPER[0])
    put(c, [(13, 7), (14, 7), (15, 8), (16, 8), (17, 7), (18, 7)], COPPER[3])
    c.fill_px(7, 13, (255, 236, 210))
    c.fill_px(8, 12, (255, 236, 210))
    c.outline(OL)
    return c


HIDE = [(3, 10), (7, 6), (6, 2), (11, 4), (16, 3), (21, 4), (26, 2), (25, 6), (29, 10), (27, 16), (29, 22), (25, 26),
        (26, 30), (21, 28), (16, 29), (11, 28), (6, 30), (7, 26), (3, 22), (5, 16)]


def leather():
    """A raw hide: a tanned sheet with four leg lobes, tan and smooth, its rough edge lighter, a few darker
    patches; no fur (the wolf pelt has it), not rolled (treated leather is)."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    hide = polygon(N, N, HIDE)
    paint(c, hide, TAN)
    n = blocky_noise(N, N, rng("leather"), cells=(4, 2), weights=(0.6, 0.4))
    c.fill(hide & (n > 0.72) & ~dilate(~hide, 1), TAN[2])
    c.fill(hide & (n < 0.2) & ~dilate(~hide, 1), TAN[0])
    rim = hide & dilate(~hide, 1)
    c.fill(rim & (xx + yy < 32), (236, 198, 150))
    c.fill(rim & (xx + yy >= 32), TAN[2])
    c.fill(hide & (xx == 16) & (yy > 6) & (yy < 26) & (yy % 3 != 0), TAN[2])      # the spine line
    c.outline(OL)
    return c


def treated_leather():
    """Treated leather: a neat roll of dark polished hide tied with two cords, its spiral end toward the viewer at the
    bottom left, a sheen along the top (smooth and dark, unlike the tan raw hide)."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    body = (s >= -11) & (s <= 13) & (np.abs(k - 31) <= 9)
    far = ((k - 31) / 9.4) ** 2 + ((s - 13) / 3.6) ** 2 <= 1
    end = ((k - 31) / 9.4) ** 2 + ((s + 11) / 3.6) ** 2 <= 1
    roll = body | far | end
    across = k - 31
    cols = [(176, 112, 70), DARK_LEATHER[0], DARK_LEATHER[1], DARK_LEATHER[2], DARK_LEATHER[3]]
    lv = np.digitize(across, [-6, -2, 4, 7])
    for i, col in enumerate(cols):
        c.fill(roll & (lv == i), col)
    c.fill(roll & (k == 25) & (s > -8) & (s < 11), (214, 156, 108))           # the sheen
    for sc in (-4, 6):
        cord = roll & ((s == sc) | (s == sc + 1))
        c.fill(cord, (206, 182, 132))
        c.fill(cord & (s == sc + 1), (150, 124, 84))
        c.fill(cord & (k >= 37), (112, 90, 60))
    c.fill(dilate(end) & ~end & roll, OL)
    e = np.sqrt(((k - 31) / 9.4) ** 2 + ((s + 11) / 3.6) ** 2)
    c.fill(end, DARK_LEATHER[1])
    c.fill(end & (np.abs(e - 0.66) < 0.11), DARK_LEATHER[3])
    c.fill(end & (np.abs(e - 0.33) < 0.11), DARK_LEATHER[3])
    c.fill(end & (e < 0.12), DARK_LEATHER[3])
    c.fill(end & (np.abs(e - 0.85) < 0.08) & (k < 31), (176, 112, 70))
    put(c, [(25, 24), (26, 25), (26, 26), (27, 27)], (150, 124, 84))           # a cord end
    c.outline(OL)
    return c


def wolf_pelt():
    """A grey wolf pelt spread out: a shaggy edge, four leg lobes and a bushy tail with a dark tip, a darker stripe
    down the back and a pale belly fringe; fur texture throughout."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    fur = [(206, 200, 188), (160, 154, 144), (116, 110, 104), (78, 74, 72)]
    body = polygon(N, N, [(4, 9), (8, 6), (7, 2), (12, 4), (16, 3), (21, 4), (25, 2), (24, 6), (28, 9), (26, 15),
                          (28, 21), (24, 24), (24, 27), (19, 25), (16, 26), (13, 25), (8, 27), (8, 24), (4, 21), (6, 15)])
    tail = polygon(N, N, [(14, 23), (19, 23), (22, 26), (24, 30), (20, 31), (16, 29), (13, 27)])
    r = rng("wolf_pelt")
    shag = body & dilate(~body, 1) & (r.random((N, N)) < 0.35)
    body = (body & ~shag) | (dilate(body) & ~body & (r.random((N, N)) < 0.25) & (yy > 1) & (yy < 30))
    pelt = body | tail
    paint(c, pelt, fur)
    n = blocky_noise(N, N, rng("wolf_pelt", 1), cells=(2, 1), weights=(0.5, 0.5))
    strands = pelt & (((xx + 2 * yy) % 4) == 0) & (n > 0.45)
    c.fill(strands, fur[2])
    c.fill(pelt & (((xx + 2 * yy) % 4) == 2) & (n < 0.3), fur[0])
    back = body & (np.abs(xx - 16) <= 3) & (yy > 3) & (yy < 25)
    c.fill(back & (n > 0.35), fur[2])
    c.fill(back & (np.abs(xx - 16) <= 1) & (n > 0.55), fur[3])
    c.fill(tail & (xx + yy >= 44), (46, 42, 44))
    c.fill(tail & (xx + yy >= 42) & (xx + yy < 44), fur[3])
    c.fill(body & dilate(~pelt, 1) & (xx < 10) & (yy > 10), fur[0])
    c.outline(OL)
    return c


def rat_tail():
    """A rat's tail: a long pink ringed tail curling in an S, thick at the cut end (raw red with a tuft of grey fur)
    and thinning to the tip."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    pts = [(7.5, 25.5), (11, 21), (16, 19), (21, 18), (25, 14), (25, 9), (21, 6), (17, 7), (15.5, 10)]
    tail = capsule(N, N, pts, 3.0, 0.9)
    paint(c, tail, FLESH)
    ix, iy = np.mgrid[0:N, 0:N][1], np.mgrid[0:N, 0:N][0]
    rings = tail & (((ix + iy) % 3) == 0) & ~dilate(~tail, 1)
    c.fill(rings, FLESH[2])
    c.fill(tail & (((ix + iy) % 3) == 1) & (ix + iy < 30) & ~dilate(~tail, 1), FLESH[0])
    tuft = ellipse(N, N, 5.6, 27.0, 3.6, 3.4)
    paint(c, tuft, [(176, 168, 160), (128, 120, 116), (86, 80, 80), (56, 52, 54)])
    put(c, [(2, 26), (3, 29), (2, 28)], (128, 120, 116))
    cut = ellipse(N, N, 5.0, 28.0, 1.8, 1.6)
    c.fill(cut, (178, 40, 48))
    c.fill_px(4, 27, (230, 96, 96))
    c.outline(OL)
    return c


def brush_tail(name, points, fur, pale, tip):
    """A bushy tail in one arc (a quadratic curve through `points`) from its cut end, bound with a cord, to its tip: `fur`
    on top with dark guard hairs, `pale` underneath, `tip` the tip's two colors, ragged tufts leaning toward the tip."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    p0, p1, p2 = points
    ts = np.linspace(0, 1, 401)
    px = (1 - ts) ** 2 * p0[0] + 2 * (1 - ts) * ts * p1[0] + ts ** 2 * p2[0]
    py = (1 - ts) ** 2 * p0[1] + 2 * (1 - ts) * ts * p1[1] + ts ** 2 * p2[1]
    tx = 2 * (1 - ts) * (p1[0] - p0[0]) + 2 * ts * (p2[0] - p1[0])
    ty = 2 * (1 - ts) * (p1[1] - p0[1]) + 2 * ts * (p2[1] - p1[1])
    tl = np.hypot(tx, ty)
    tx, ty = tx / tl, ty / tl
    d2 = (xx[..., None] - px) ** 2 + (yy[..., None] - py) ** 2
    i = d2.argmin(-1)
    t = ts[i]                                                  # where along the tail a pixel is, 0 the cut, 1 the tip
    d = np.sqrt(d2.min(-1))
    side = (xx - px[i]) * ty[i] - (yy - py[i]) * tx[i]
    side *= np.sign((p1[0] - p0[0]) * (p2[1] - p0[1]) - (p1[1] - p0[1]) * (p2[0] - p0[0]))   # > 0 on the outer side, whichever way it bends
    peak, r_cut, r_max, r_tip = 0.55, 2.3, 7.0, 2.6              # thin at the cut, bushiest past the middle, a blunt tip
    r = np.where(t < peak, r_cut + (r_max - r_cut) * np.sin(np.pi / 2 * t / peak),
                 r_tip + (r_max - r_tip) * np.cos(np.pi / 2 * (t - peak) / (1 - peak)))
    cord = (0.07, 0.14)
    tooth = (t * 10.0 + (side > 0) * 0.5) % 1.0                  # tufts: the edge rises in teeth leaning to the tip
    r_edge = r + 2.2 * (tooth - 0.4) * (t > cord[1])
    tail = (d <= r_edge) & ((xx - px[0]) * tx[0] + (yy - py[0]) * ty[0] > -0.5)   # the cut end square across
    n = np.clip(side / np.maximum(r_edge, 0.6), -1, 1)          # +1 the outer edge, -1 the underside
    c.fill(tail, fur[2])
    c.fill(tail & (n > 0.45), fur[1])
    c.fill(tail & (n <= -0.55), pale[1])                        # the paler underside
    c.fill(tail & (n <= -0.85), pale[0])
    hairs = rng(name, 1).random(997)                     # guard hairs: short streaks along the tail
    lane = np.floor((n + 1) * 2.5).astype(int)
    key = hairs[(np.floor(t * 36).astype(int) * 7 + lane * 13) % 997]
    c.fill(tail & (key < 0.28) & (n > -0.55), fur[3])
    c.fill(tail & (key > 0.86) & (n > 0.1), fur[0])
    c.fill(tail & (key > 0.86) & (n <= -0.55), pale[0])
    c.fill(tail & (t > 0.8) & (n > -0.55), tip[0])
    c.fill(tail & (t > 0.9), tip[1])
    band = tail & (t > cord[0]) & (t < cord[1])                 # the cord bound round the cut end
    c.fill(band, (150, 124, 84))
    c.fill(band & (n < -0.3), (112, 88, 58))
    c.fill(band & (n > 0.4), (196, 168, 118))
    c.fill(tail & (t <= cord[0]), fur[2])
    c.fill(tail & (t <= cord[0]) & (n <= -0.3), pale[1])
    c.outline(OL)
    return c


def wolf_tail():
    """A wolf's tail (Plan 05 Task 19d v2, a trophy): a grey brush up to a black tip at the top right, which stays above the
    slot's dark back. Unlike the rat tail (thin, pink, ringed, an S) and the wolf pelt (a spread hide)."""
    fur = [(206, 200, 188), (160, 154, 144), (116, 110, 104), (78, 74, 72)]
    return brush_tail("wolf_tail", ((5.0, 27.0), (9.0, 12.0), (27.0, 5.5)), fur, [(232, 224, 206), (196, 188, 170)], (fur[3], (58, 54, 54)))


HEART = [(255, 150, 140), (226, 52, 60), (168, 24, 44), (104, 12, 32)]


def heart_mask(cx, cy, r):
    """A pixel heart: two lobes and a point, about 2r+1 wide."""
    yy, xx = grid(N, N)
    lobes = (((xx - (cx - r * 0.5)) ** 2 + (yy - cy) ** 2) <= (r * 0.56) ** 2) | \
            (((xx - (cx + r * 0.5)) ** 2 + (yy - cy) ** 2) <= (r * 0.56) ** 2)
    point = polygon(N, N, [(cx - r * 1.04, cy + 0.6), (cx + r * 1.04, cy + 0.6), (cx, cy + r * 1.25)])
    return lobes | point


def second_wind():
    """Second wind (heals the caster): a red heart with white gusts of wind curling up round it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    h = heart_mask(15.5, 15.0, 9.4)
    paint(c, h, HEART)
    c.fill(h & (((xx - 11) ** 2 + (yy - 12.5) ** 2) <= 2.4), (255, 214, 204))
    c.outline(OL)
    wind = [(255, 255, 255), (196, 236, 244), (120, 186, 206)]
    for (cx, cy, r0, a0, a1) in ((16, 17, 12.6, 100, 250), (16, 15, 12.6, -80, 60)):
        d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
        ang = np.degrees(np.arctan2(yy - cy, xx - cx))
        ang = np.where(ang < a0, ang + 360, ang)
        t = (ang - a0) / (a1 - a0)
        arc = (np.abs(d - r0) <= 0.45 + 1.0 * t) & (ang >= a0) & (ang <= a1)
        c.fill(dilate(arc) & ~arc & ~c.mask, OL)
        c.fill(arc, wind[1])
        c.fill(arc & (t > 0.7), wind[0])
        c.fill(arc & (t < 0.3), wind[2])
    put(c, [(27, 4), (28, 3), (29, 3)], wind[0])
    put(c, [(3, 26), (2, 27)], wind[1])
    return c


def whirlwind():
    """Whirlwind (a spinning blow round the caster): three steel-white blade arcs whirling clockwise round a dark
    eye, each bright at its leading edge and fading to blue-grey along its tail (slash's crescent is ember gold)."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    cx = cy = 16.0
    d = np.sqrt((xx - cx) ** 2 + (yy - cy) ** 2)
    ang = (np.degrees(np.arctan2(yy - cy, xx - cx)) + 360) % 360
    cols = [(255, 255, 255), (214, 232, 248), (150, 178, 210), (92, 116, 156)]
    for k in range(3):
        a0 = k * 120
        t = ((ang - a0) % 360) / 100.0                       # 0 at the tail, 1 at the leading edge
        r = 4.6 + 8.6 * t                                    # the arc spirals outward to its leading edge
        width = 0.9 + 2.9 * t
        arm = (t <= 1.0) & (np.abs(d - r) <= width) & (d <= 15.4)
        lv = np.digitize(t, [0.35, 0.65, 0.88])
        for i, col in enumerate(reversed(cols)):
            c.fill(arm & (lv == i), col)
        c.fill(arm & (d < r - width + 1.0) & (t > 0.6), cols[0])
    c.outline(OL)
    eye = d <= 2.2
    c.fill(eye, (40, 30, 40))
    put(c, [(15, 15)], (150, 178, 210))
    return c


def toughness():
    """Toughness (passive, more max health): a red heart bound with riveted iron bands, hardened."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    h = heart_mask(16, 13.5, 11.4)
    paint(c, h, HEART)
    gx, gy = grid(N, N)
    c.fill(h & (((gx - 10.5) ** 2 + (gy - 10) ** 2) <= 3.0), (255, 200, 190))
    band_h = h & (yy >= 14) & (yy <= 17)
    band_v = h & (xx >= 15) & (xx <= 17) & (yy >= 6)
    for band in (band_v, band_h):
        c.fill(dilate(band) & ~band & h, (60, 10, 24))
    paint(c, band_v, IRON[:3] + [IRON[3]])
    paint(c, band_h, [STEEL[1], STEEL[2], STEEL[3], STEEL[4]])
    c.fill(band_h & (yy == 14), STEEL[0])
    for x, y in ((6, 15), (11, 15), (21, 15), (26, 15), (16, 9), (16, 22)):
        if h[y, x]:
            c.fill_px(x, y, (240, 232, 214))
            c.fill_px(x, y + 1, IRON[3])
    c.outline(OL)
    return c


def pack_mule():
    """Pack mule (passive, more inventory slots): a stuffed rucksack with a bedroll strapped on top, a pot hanging off
    its side, straps and a buckle."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    roll = rect(N, N, 5, 3, 26, 9) & ~rect(N, N, 5, 3, 5, 3) & ~rect(N, N, 26, 3, 26, 3) & ~rect(N, N, 5, 9, 5, 9) & ~rect(N, N, 26, 9, 26, 9)
    blanket = [(150, 170, 196), (108, 128, 160), (76, 92, 124), (50, 60, 86)]
    sack = polygon(N, N, [(7, 9), (24, 9), (27, 16), (27, 27), (24, 30), (7, 30), (4, 27), (4, 16)])
    paint(c, sack, TAN)
    c.part(roll, Material(*blanket, line=OL))
    c.fill(roll & ((xx == 9) | (xx == 22)), blanket[3])
    c.fill(roll & (yy == 4) & (xx > 6) & (xx < 25), blanket[0])
    c.fill(roll & (xx == 25), blanket[2])
    flap = polygon(N, N, [(6, 10), (25, 10), (24, 18), (16, 20), (7, 18)])
    c.part(flap, Material(*DARK_LEATHER[:3], DARK_LEATHER[3], line=OL))
    c.fill(flap & (yy == 10), DARK_LEATHER[0])
    for x0 in (10, 21):
        strap = rect(N, N, x0, 2, x0 + 1, 22)
        c.fill(strap & (roll | flap | sack), LEATHER[2])
        c.fill(strap & (roll | flap | sack) & (xx == x0), LEATHER[1])
        put(c, [(x0 - 1, 20), (x0 + 2, 20), (x0 - 1, 21), (x0 + 2, 21), (x0 - 1, 22), (x0, 22), (x0 + 1, 22), (x0 + 2, 22)], GOLDM[1])
        c.fill_px(x0 - 1, 20, GOLDM[0])
    pocket = rect(N, N, 9, 23, 22, 28)
    c.part(pocket, Material(*TAN[1:], (70, 44, 26), line=TAN[3]))
    c.fill(pocket & (yy == 23), TAN[0])
    pot = ellipse(N, N, 28.0, 22.5, 3.6, 3.4)
    c.fill(dilate(pot) & ~pot & c.mask, OL)
    paint(c, pot, IRON)
    c.fill_px(27, 21, (206, 190, 166))
    c.outline(OL)
    return c


def leather_armor():
    """A light leather jerkin, front on, in the cloth armor's silhouette: tan hide, short sleeves under darker
    shoulder plates, a laced front opening, stitched panel seams, a belt with a brass buckle, a darker hem."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    sleeve_l = polygon(N, N, [(7, 5), (11, 6), (11, 12), (8, 17), (3, 15)])
    sleeve_r = polygon(N, N, [(24, 5), (20, 6), (20, 12), (23, 17), (28, 15)])
    torso = polygon(N, N, [(8, 4), (13, 3), (15.5, 7), (18, 3), (23, 4), (23.5, 12), (24, 28), (26, 30), (5, 30),
                           (7, 28), (7.5, 12)])
    paint(c, sleeve_l, TAN)
    paint(c, sleeve_r, TAN[1:] + [(76, 48, 30)])
    c.fill(dilate(torso) & ~torso & c.mask, OL)
    paint(c, torso, TAN)
    stitch = (236, 206, 158)
    # Panel seams: two vertical seams and a chest seam, each a dark groove with pale stitches beside it.
    for x0, col in ((10, TAN[2]), (21, TAN[3])):
        c.fill(torso & (xx == x0) & (yy >= 9) & (yy <= 27), col)
        c.fill(torso & (xx == x0 + 1) & (yy >= 9) & (yy <= 27) & (yy % 2 == 0) & (yy != 20) & (yy != 21), stitch)
    c.fill(torso & (yy == 12) & (xx >= 8) & (xx <= 23), TAN[2])
    c.fill(torso & (yy == 13) & (xx >= 8) & (xx <= 23) & (xx % 2 == 1), stitch)
    # Front opening: a dark slit from the neck down to the belt, laced across with a pale cord.
    neck = polygon(N, N, [(13, 3), (15.5, 8), (18, 3)])
    c.fill(neck, (52, 34, 24))
    slit = torso & (xx >= 15) & (xx <= 16) & (yy >= 8) & (yy <= 19)
    c.fill(slit, (58, 38, 26))
    for y in (9, 12, 15, 18):
        put(c, [(14, y), (17, y + 1)], DARK_LEATHER[1])            # eyelets
        put(c, [(15, y), (16, y + 1)], stitch)                      # the cord crossing
    # Shoulder plates: thick darker leather over the sleeve tops, a stitched rim.
    for pts, cols in (([(7, 4), (12, 4), (11.5, 8), (8, 10), (5, 8)], DARK_LEATHER),
                      ([(24, 4), (19, 4), (19.5, 8), (23, 10), (26, 8)], DARK_LEATHER[1:] + [(40, 22, 16)])):
        m = polygon(N, N, pts)
        c.fill(dilate(m) & ~m & c.mask, OL)
        paint(c, m, cols)
        c.fill(m & (yy == 4), cols[0])
        c.fill(edge(m, 1, 0) & ((xx % 2) == 0), (214, 170, 120))
    # Belt with a brass buckle.
    belt = torso & ((yy == 20) | (yy == 21))
    c.fill(belt & (yy == 20), DARK_LEATHER[1])
    c.fill(belt & (yy == 21), DARK_LEATHER[3])
    put(c, [(14, 19), (15, 19), (16, 19), (14, 22), (15, 22), (16, 22), (14, 20), (14, 21), (16, 20), (16, 21)], GOLDM[1])
    put(c, [(14, 19), (15, 19)], GOLDM[0])
    put(c, [(15, 20), (15, 21)], DARK_LEATHER[3])
    # Skirt flaps below the belt: three tabs parted by dark cuts.
    c.fill(torso & ((xx == 11) | (xx == 20)) & (yy >= 23), TAN[3])
    c.fill(torso & (yy >= 28), TAN[2])
    c.fill(torso & (yy >= 28) & (xx > 16), TAN[3])
    c.outline(OL)
    return c


def iron_armor():
    """Heavy iron body armor, front on, in the cloth armor's silhouette: a mail shirt (sleeves and skirt of rings)
    under a steel breastplate with a lit center ridge, round riveted pauldrons, a leather belt with an iron buckle."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    mail = [(150, 156, 172), (104, 108, 128), (66, 68, 88), (44, 46, 60)]
    sleeve_l = polygon(N, N, [(7, 5), (11, 6), (11, 13), (7, 21), (2, 19)])
    sleeve_r = polygon(N, N, [(24, 5), (20, 6), (20, 13), (24, 21), (29, 19)])
    torso = polygon(N, N, [(8, 4), (13, 3), (15.5, 7), (18, 3), (23, 4), (23.5, 12), (24, 28), (26, 30), (5, 30),
                           (7, 28), (7.5, 12)])
    for m, cols in ((sleeve_l, mail), (sleeve_r, mail[1:] + [(30, 32, 44)])):
        paint(c, m, cols)
    c.fill(dilate(torso) & ~torso & c.mask, OL)
    paint(c, torso, mail)
    # Mail texture: staggered ring holes, a dark pixel every other column, offset each row.
    rings = ((xx + (yy % 2)) % 2 == 0) & (yy % 2 == 0)
    c.fill((sleeve_l | sleeve_r | torso) & rings & (yy > 6), (36, 38, 50))
    # Breastplate: a rounded plate over the chest down to the belt, ridge lit on its left side.
    plate = polygon(N, N, [(9, 6), (13, 5), (15.5, 8), (18, 5), (22, 6), (22.5, 14), (21, 19), (10, 19), (8.5, 14)])
    c.fill(dilate(plate) & ~plate & c.mask, OL)
    paint(c, plate, STEEL)
    c.fill(plate & (xx == 15) & (yy >= 9), STEEL[0])
    c.fill(plate & (xx == 16) & (yy >= 9), STEEL[3])
    c.fill(edge(plate, -1, 0) & (xx < 15), STEEL[0])
    c.fill(edge(plate, 1, 0), STEEL[4])
    neck = polygon(N, N, [(13, 4), (15.5, 8), (18, 4)])
    c.fill(neck, (30, 28, 36))
    for x, y in ((10, 8), (21, 8), (11, 17), (20, 17)):
        c.fill_px(x, y, (226, 214, 190))
    # Pauldrons: domed shoulder plates with two lames, riveted.
    for cx, cols in ((7.5, STEEL), (24.5, STEEL[1:] + [(46, 48, 64)])):
        m = ellipse(N, N, cx, 7.5, 4.6, 4.2) & (yy <= 11)
        c.fill(dilate(m) & ~m & c.mask, OL)
        paint(c, m, cols)
        c.fill(m & (yy == 9), cols[3])
        c.fill(m & (yy == 4), cols[0])
        c.fill_px(int(cx), 6, (240, 232, 214))
    # Belt with an iron buckle, then the mail skirt's hem.
    belt = torso & ((yy == 20) | (yy == 21))
    c.fill(belt & (yy == 20), DARK_LEATHER[1])
    c.fill(belt & (yy == 21), DARK_LEATHER[3])
    put(c, [(14, 19), (15, 19), (16, 19), (14, 22), (15, 22), (16, 22), (14, 20), (14, 21), (16, 20), (16, 21)], STEEL[2])
    put(c, [(14, 19), (15, 19)], STEEL[0])
    put(c, [(15, 20), (15, 21)], DARK_LEATHER[3])
    c.fill(torso & (yy == 29), mail[2])
    c.fill(torso & (yy == 29) & (xx > 16), mail[3])
    c.outline(OL)
    return c


AMBER = [(255, 236, 150), (250, 180, 52), (206, 116, 22), (138, 64, 14)]


def amber_necklace():
    """A necklace hanging in a U: a cord of small bronze beads from the top corners down to a teardrop amber stone
    in a bronze claw setting; the stone glows from inside, lit top left, a white glint."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    # The bead cord: a 2-3 px thick U from the top corners down to the setting, beads parted by dark nicks along it,
    # each bead lit on its upper left.
    s = np.linspace(-1.0, 1.0, 81)
    path = [(16 + 11.5 * v, 17 - 14 * (1 - (1 - v * v) ** 0.55)) for v in s]
    cord = capsule(N, N, path, 1.4)
    along = np.zeros((N, N))
    best = np.full((N, N), 1e9)
    arc = 0.0
    for i, (px, py) in enumerate(path):
        if i:
            arc += ((px - path[i - 1][0]) ** 2 + (py - path[i - 1][1]) ** 2) ** 0.5
        d = (xx - px) ** 2 + (yy - py) ** 2
        closer = d < best
        best[closer] = d[closer]
        along[closer] = arc
    c.fill(dilate(cord) & ~cord, OL)
    paint(c, cord, GOLDM)
    c.fill(cord & ((along % 3.2) < 1.0), GOLDM[3])
    # The setting: a small bronze cap and two claws holding the stone.
    stone = ellipse(N, N, 16, 23.6, 5.0, 6.2) | polygon(N, N, [(12, 21), (16, 15.5), (20, 21)])
    cap = rect(N, N, 14, 16, 17, 17)
    c.fill(dilate(stone | cap) & ~(stone | cap), OL)
    paint(c, cap, GOLDM)
    c.fill(cap & (yy < 17), GOLDM[0])
    # Stone: form shading, then an inner glow lower right (amber is lit through), a bright rim top left.
    lv = np.clip(shade_levels(stone, (0.25, 0.58, 0.86)), 0, 3)
    for i, col in enumerate(AMBER):
        c.fill(stone & (lv == i), col)
    glow = ellipse(N, N, 17.4, 25.2, 2.4, 2.6) & stone
    c.fill(glow, AMBER[1])
    c.fill(ellipse(N, N, 17.6, 25.6, 1.1, 1.2) & stone, (255, 214, 96))
    c.fill(edge(stone, 1, 0) & (xx > 13), AMBER[3])
    c.fill(edge(stone, 0, 1) & (yy > 20), AMBER[3])
    # A trapped speck inside the amber, and the glint.
    c.fill_px(14, 26, (110, 56, 18))
    put(c, [(13, 21), (13, 22), (14, 20)], (255, 252, 230))
    # Claws over the stone's shoulders.
    put(c, [(12, 20), (12, 21), (20, 20), (20, 21)], GOLDM[2])
    put(c, [(12, 19), (19, 19)], GOLDM[1])
    c.outline(OL)
    return c


ITEMS = {"rusty_sword": rusty_sword, "heal_potion": heal_potion, "cloth_armor": cloth_armor,
         "leather_armor": leather_armor, "iron_armor": iron_armor, "amber_necklace": amber_necklace,
         "weapon_scroll": weapon_scroll, "armor_scroll": armor_scroll, "stable_weapon_scroll": stable_weapon_scroll, "rage_potion": rage_potion,
         "bandage": bandage, "rare_spellbook": rare_spellbook, "coal": coal, "iron_ore": iron_ore, "crystal": crystal,
         "copper_ring": copper_ring, "leather": leather, "treated_leather": treated_leather, "wolf_pelt": wolf_pelt,
         "rat_tail": rat_tail, "wolf_tail": wolf_tail,
         "iron_sword": iron_sword, "long_sword": long_sword, "long_sword_blade": long_sword_blade, "great_axe": great_axe,
         "wooden_shield": wooden_shield, "iron_helmet": iron_helmet, "leather_cap": leather_cap, "cloth_hood": cloth_hood,
         "cloth_cloak": cloth_cloak, "cloth_gloves": cloth_gloves, "cloth_boots": cloth_boots}


def dual_wield():
    """The Dual wield skill (Plan 05 Task 14g): two of the iron sword crossed, points up, the second mirrored."""
    a = iron_sword()
    b = iron_sword()
    b.rgba[...] = b.rgba[:, ::-1].copy()
    m = b.rgba[..., 3] > 0
    a.rgba[m] = b.rgba[m]
    return a


SKILLS = {"slash": slash, "battle_cry": battle_cry, "second_wind": second_wind, "whirlwind": whirlwind,
          "toughness": toughness, "pack_mule": pack_mule, "dual_wield": dual_wield}
