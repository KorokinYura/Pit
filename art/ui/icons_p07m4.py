"""Plan 07 M4 icons: the Guardian's skills and effects, its class icon, the spears and the first heavy body armor."""
import math

import numpy as np

from icons import DARK_LEATHER, GOLDM, IRON, LINEN, N, OL, STEEL, WOOD, paint, put, wooden_shield
from icons_p06m5 import tilted
from icons_p06m6 import over
from icons_p08m3 import BLUE, IVORY
from icons_rank0 import BRONZE, CASTLE, WORN, recipe
from kit import OUT
from kit_m2 import GOLD, M, glyph_canvas
from pix import Canvas, capsule, dilate, edge, ellipse, grid, polygon

GLEAM = [(255, 255, 246), (255, 242, 186), (232, 200, 122), (158, 118, 62)]
STONE = [(206, 204, 200), (160, 158, 160), (116, 114, 124), (74, 72, 88)]
CLOTH_RED = [(226, 96, 78), (176, 52, 50), (118, 30, 40), (72, 18, 30)]


def _part(c, mask, cols):
    over(c, mask)
    paint(c, mask, cols)


def _leaf(c, cx, cy, back, tip, half, metal):
    """A spear's point along the rising diagonal: the facet toward the light, the one in shade, a bright rib between them."""
    at = lambda along, across: tilted(cx, cy, along, across)
    shoulder = back + (tip - back) * .36
    lit = polygon(N, N, [at(back, 0), at(shoulder, -half), at(tip, 0)])
    dark = polygon(N, N, [at(back, 0), at(shoulder, half), at(tip, 0)])
    over(c, lit | dark)
    c.fill(lit | dark, metal[1])
    c.fill(dark, metal[2])
    c.fill(edge(lit | dark, -1, 0) | edge(lit, 0, -1), metal[0])
    c.fill(edge(dark, 1, 0) & ~edge(lit | dark, -1, 0), metal[3])


def _spear(c, metal, haft=WOOD, cx=16.0, cy=16.0, back=5.0, tip=19.0, half=4.0, low=-19.0):
    at = lambda along, across=0.0: tilted(cx, cy, along, across)
    _part(c, capsule(N, N, [at(low), at(back + 1)], 1.35), haft)
    _leaf(c, cx, cy, back, tip, half, metal)
    return at


def _wrap(c, at, low, high, cols, wide=2.0):
    band = capsule(N, N, [at(low), at(high)], wide)
    over(c, band)
    paint(c, band, cols)
    yy, xx = grid(N, N)
    c.fill(band & ((np.floor(xx) - np.floor(yy)) % 4 == 0), cols[-1])


def _round_shield(cx, cy, size):
    """The wooden shield's icon made smaller, as a picture to lay over another one."""
    small = Canvas(N, N)
    yy, xx = grid(N, N)
    d = np.hypot(xx - cx, yy - cy) / size
    disc, wood = d <= 14.6, d <= 11.8
    small.fill(disc, IRON[1])
    small.fill(disc & (xx + yy < cx + cy - 3), (176, 176, 190))
    small.fill(disc & (xx + yy > cx + cy + 4), IRON[2])
    paint(small, wood, WOOD)
    for k in (-1, 0, 1):
        small.fill(wood & (np.floor(xx) == math.floor(cx + k * 6.4 * size)), WOOD[3])
    boss = ellipse(N, N, cx, cy, 4.6 * size, 4.6 * size)
    small.fill(dilate(boss) & ~boss, IRON[3])
    paint(small, boss, STEEL[1:])
    return small


def _lay(c, picture):
    over(c, picture.mask)
    c.rgba[picture.mask] = picture.rgba[picture.mask]


def _heater(cx, cy, size):
    """A shield straight on top and pointed below."""
    return polygon(N, N, [(cx + x * size, cy + y * size) for x, y in ((-9, -10), (0, -12), (9, -10), (9, 0), (6.6, 7), (0, 13), (-6.6, 7), (-9, 0))])


def _flash(c, cx, cy, size, points=8):
    """The star of a hit."""
    star = lambda r: polygon(N, N, [(cx + math.cos(a) * r * k, cy + math.sin(a) * r * k) for i in range(points * 2)
                                    for a, k in [(math.pi * i / points + .2, 1 if i % 2 == 0 else .42)]])
    over(c, star(size))
    c.fill(star(size), GLEAM[2])
    c.fill(star(size * .74), GLEAM[1])
    c.fill(star(size * .42), GLEAM[0])


# ---------- skills ----------

def spear_thrust():
    """A spear driven to the upper right, three streaks of air behind its point."""
    c = Canvas(N, N)
    for across, low, high in ((-7.4, -9, 6), (7.4, -9, 6), (-11, -3, 5), (11, -3, 5)):
        c.fill(capsule(N, N, [tilted(16, 16, low, across), tilted(16, 16, high, across)], .5, 1.3), (206, 222, 236))
    _flash(c, *tilted(16, 16, 13.4, 0), 9.6, 9)
    _spear(c, STEEL[:4], cx=14.6, cy=17.4, tip=16.4, half=4.4)
    c.outline(OL)
    return c


def shield_bash():
    """The round shield thrown forward, the star of its blow before it."""
    c = Canvas(N, N)
    for y, long in ((8, 5), (16, 7), (24, 5)):
        c.fill(capsule(N, N, [(1.4, y), (1.4 + long, y)], .6, 1.2), (206, 222, 236))
    _flash(c, 24, 16, 8.8, 9)
    _lay(c, _round_shield(14.4, 16, .70))
    c.outline(OL)
    return c


def wide_sweep():
    """A bright arc from the left to the right, the spear at its end."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d, angle = np.hypot(xx - 15, yy - 27), np.degrees(np.arctan2(27 - yy, xx - 15))
    share = (168 - angle) / 140
    band = (angle > 28) & (angle < 168) & (d < 23.6) & (d > 23.6 - 10 * np.clip(share, 0, 1))
    c.fill(band, (104, 138, 176))
    c.fill(band & (d > 23.6 - 7 * share), (160, 196, 222))
    c.fill(band & (d > 23.6 - 3.4 * share), (240, 250, 255))
    at = lambda along, across=0.0: (13 + along * .90 + across * .43, 26 - along * .43 + across * .90)
    _part(c, capsule(N, N, [at(-12), at(9)], 1.3), WOOD)
    head = polygon(N, N, [at(8), at(11.4, -3.6), at(20), at(11.4, 3.6)])
    over(c, head)
    c.fill(head, STEEL[1])
    c.fill(polygon(N, N, [at(8), at(11.4, 3.6), at(20)]), STEEL[2])
    c.fill(edge(head, -1, 0), STEEL[0])
    c.outline(OL)
    return c


def shield_wall():
    """Three tall shields side by side, the middle one in front."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    for cx, cy, size, cols in ((7.6, 15, .84, BLUE), (24.4, 15, .84, BLUE), (16, 16, 1.06, BLUE)):
        whole, face = _heater(cx, cy, size), _heater(cx, cy, size * .74)
        over(c, whole)
        paint(c, whole, STEEL[:4] if size > 1 else STEEL[1:])
        c.fill(face, cols[3])
        paint(c, _heater(cx, cy, size * .66), cols if size > 1 else cols[1:])
    boss = ellipse(N, N, 16, 15, 3.0, 3.0)
    over(c, boss)
    paint(c, boss, STEEL[:4])
    c.outline(OL)
    return c


def shield_mastery():
    """The round shield under a gold star: it stops blows more often."""
    c = Canvas(N, N)
    _lay(c, _round_shield(14, 18, .88))
    star = polygon(N, N, [(23.6 + math.sin(a) * r, 8.6 - math.cos(a) * r) for i in range(10) for a, r in [(math.pi * i / 5, 8.2 if i % 2 == 0 else 3.6)]])
    _part(c, star, GOLDM)
    c.outline(OL)
    return c


def steadfast():
    """An iron shackle burst open."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d, angle = np.hypot(xx - 16, yy - 17), np.degrees(np.arctan2(17 - yy, xx - 16))
    ring = (d < 12.4) & (d > 7.4) & ~((angle > 58) & (angle < 122))
    _part(c, ring, STEEL[1:])
    for side in (-1, 1):
        lug = capsule(N, N, [(16 + side * 7.4, 7.2), (16 + side * 11.4, 2.6)], 2.4, 1.9)
        _part(c, lug, STEEL[1:])
    for x0, y0, x1, y1 in ((16, 1, 16, 5), (11.6, 2.4, 13.4, 6), (20.4, 2.4, 18.6, 6)):
        c.fill(capsule(N, N, [(x0, y0), (x1, y1)], 1.0, .5), GLEAM[1])
    for x in (4, 28):
        link = ellipse(N, N, x, 17, 4.2, 2.9) & ~ellipse(N, N, x, 17, 2.0, 1.1)
        _part(c, link, IRON)
    c.outline(OL)
    return c


def _cuirass(c, plate, coat, cy=0.0):
    """A breastplate front on, over a quilted coat with bare arms of linen."""
    at = lambda points: [(x, y + cy) for x, y in points]
    yy, xx = np.mgrid[0:N, 0:N]
    for side in (-1, 1):
        mirror = lambda points: at([(15.5 + side * (x - 15.5), y) for x, y in points])
        _part(c, polygon(N, N, mirror([(22, 5), (26.6, 9), (29.4, 19), (24.6, 21), (21, 13)])), coat if side < 0 else coat[1:])
    skirt = polygon(N, N, at([(8, 18), (23, 18), (26, 30), (5, 30)]))
    _part(c, skirt, coat)
    c.fill(skirt & (((xx + yy) % 6 == 0) | ((xx - yy) % 6 == 0)), coat[-1])
    body = polygon(N, N, at([(8, 5), (12, 4), (15.5, 8.4), (19, 4), (23, 5), (23.6, 13), (21.4, 20), (9.6, 20), (7.4, 13)]))
    _part(c, body, plate)
    c.fill(body & (xx == 15) & (yy > 9 + cy), plate[0])
    c.fill(body & (xx == 16) & (yy > 9 + cy), plate[-1])
    c.fill(edge(body, 1, 0), plate[-1])
    lame = polygon(N, N, at([(8.4, 20), (22.6, 20), (24, 24), (7, 24)]))
    _part(c, lame, plate[1:])
    for side in (-1, 1):
        cap = ellipse(N, N, 15.5 + side * 9, 7.4 + cy, 4.6, 3.9) & (yy < 11 + cy)
        _part(c, cap, plate if side < 0 else plate[1:])
    return body


def heavy_armor_mastery():
    """A bright breastplate, a gold arrow up before it: it protects better."""
    c = Canvas(N, N)
    _cuirass(c, STEEL[:4], [(150, 156, 172), (104, 108, 128), (66, 68, 88), (44, 46, 60)])
    arrow = polygon(N, N, [(24.4, 13.4), (31, 21), (27, 21), (27, 31), (21.8, 31), (21.8, 21), (17.8, 21)])
    _part(c, arrow, GOLDM)
    c.outline(OL)
    return c


def spear_and_shield():
    """A spear behind the round shield."""
    c = Canvas(N, N)
    _spear(c, STEEL[:4], cx=17, cy=15, back=7, tip=19.4, half=4.2, low=-22)
    _lay(c, _round_shield(13, 19, .74))
    c.outline(OL)
    return c


def bulwark():
    """A tower of stone that stands in a ring of light."""
    c = Canvas(N, N)
    for r, color in ((15.4, (30, 52, 96)), (13.6, (50, 88, 152)), (11, (92, 142, 204)), (8, (170, 212, 240))):
        c.fill(ellipse(N, N, 16, 15, r, r), color)
    yy, xx = np.mgrid[0:N, 0:N]
    wall = polygon(N, N, [(9, 12), (22, 12), (24, 30), (7, 30)])
    crown = polygon(N, N, [(6, 4), (25, 4), (25, 11), (22, 13), (9, 13), (6, 11)]) & ~((yy < 8) & np.isin(xx, (10, 11, 12, 18, 19, 20)))
    for part in (wall, crown):
        _part(c, part, STONE)
    for y in (16, 20, 24, 28):
        c.fill(wall & (yy == y), STONE[3])
        c.fill(wall & (yy < y) & (yy > y - 4) & ((xx + (3 if y % 8 == 0 else 0)) % 6 == 1), STONE[3])
    gate = capsule(N, N, [(15.5, 20), (15.5, 24)], 2.2)
    over(c, gate)
    c.fill(gate, (36, 32, 46))
    c.outline(OL)
    return c


# ---------- items ----------

def old_spear():
    """An ash pole with a dull point, tied on with cord."""
    c = Canvas(N, N)
    at = _spear(c, WORN[:4], half=3.8, tip=18)
    _wrap(c, at, 2.6, 5.8, LINEN)
    c.outline(OL)
    return c


def militia_spear():
    c = Canvas(N, N)
    at = _spear(c, BRONZE[:4], half=4.4, tip=19)
    _part(c, capsule(N, N, [at(3), at(5.8)], 2.1), BRONZE[1:])
    _wrap(c, at, -8.4, -3, BLUE)
    c.outline(OL)
    return c


def fang_spear():
    """The fang straightened to a point, lashed on with red cloth under it."""
    c = Canvas(N, N)
    at = _spear(c, IVORY, half=3.6, tip=20.4, back=4)
    _part(c, capsule(N, N, [at(2), at(5.6)], 2.3), DARK_LEATHER)
    _wrap(c, at, -8.4, -3, CLOTH_RED)
    c.outline(OL)
    return c


def greywatch_spear():
    """A long dark point with bright edges over two gold wings, a leather pole."""
    c = Canvas(N, N)
    at = _spear(c, CASTLE[:4], DARK_LEATHER, half=5.0, tip=20.4, back=3.4)
    _part(c, capsule(N, N, [at(5.4, -6.4), at(2.4, -2.6), at(2.4, 2.6), at(5.4, 6.4)], 1.3), GOLDM)
    _part(c, capsule(N, N, [at(-19), at(-16.6)], 2.0), GOLDM)
    c.outline(OL)
    return c


def battered_cuirass():
    """An old breastplate, dented and rusty at its edges, over a quilted linen coat."""
    c = Canvas(N, N)
    body = _cuirass(c, WORN[:4], LINEN)
    put(c, [(10, 9), (11, 9), (11, 10), (19, 14), (20, 14), (20, 15), (12, 17), (13, 17)], WORN[4])
    put(c, [(10, 8), (19, 13), (12, 16)], WORN[0])
    c.fill(edge(body, 0, 1) | edge(body, 0, -1), (140, 88, 58))
    for side in (-1, 1):
        _part(c, capsule(N, N, [(15.5 + side * 5.6, 4.6), (15.5 + side * 5, 9)], 1.1), DARK_LEATHER)
    c.outline(OL)
    return c


# ---------- effects and the class ----------

EFFECTS = {
    # Bulwark: a tower.
    "bulwark_fx": ("""
.oo.oo.oo.
oLLoLLoSDo
oLLLLSSSDo
.oLLLSSDo.
..oLSSDo..
..oLSSDo..
..oLooDo..
.oLLooSDo.
.oLLooSDo.
..oooooo..
""", {"o": OUT, "L": STONE[0], "S": STONE[1], "D": STONE[2]}),
    # Shield wall: two shields edge to edge.
    "shield_wall_fx": ("""
..oooooo..
oooWWLLooo
oSoWBBLoDo
oBoWBBLoDo
oBoWBBLoDo
oBoWBBLoDo
oSoLBBSoDo
.ooLLSSoo.
..ooLSoo..
....oo....
""", {"o": OUT, "W": STEEL[0], "L": STEEL[1], "S": STEEL[2], "D": STEEL[3], "B": BLUE[1]}),
}


def effect_icon(key):
    art, palette = EFFECTS[key]
    return glyph_canvas(art, palette, 10, 10)


def class_icon_guardian():
    """16x16: the class icons' steel ring round a blue disc: a shield with a spear behind it."""
    c = Canvas(16, 16)
    yy, xx = grid(16, 16)
    d = np.sqrt((xx - 7.5) ** 2 + (yy - 7.5) ** 2)
    c.fill(d <= 7.6, OUT)
    c.fill(d <= 6.6, M[3])
    c.fill((d <= 6.6) & (xx + yy < 14), M[4])
    c.fill(d <= 5.5, (34, 56, 104))
    c.fill((d <= 5.5) & (xx + yy < 13), (50, 80, 138))
    for y in range(5, 13):                   # the spear, upright behind the shield
        c.fill_px(10, y, (200, 150, 94))
    for x, y, color in ((10, 2, STEEL[0]), (9, 3, STEEL[0]), (10, 3, STEEL[1]), (11, 3, STEEL[2]), (9, 4, STEEL[1]), (10, 4, STEEL[1]), (11, 4, STEEL[2]), (10, 5, STEEL[2])):
        c.fill_px(x, y, color)
    rows = {5: (3, 8), 6: (3, 8), 7: (3, 8), 8: (3, 8), 9: (3, 8), 10: (4, 7), 11: (5, 6)}
    for y, (x0, x1) in rows.items():
        for x in range(x0, x1 + 1):
            is_rim = x in (x0, x1) or y in (5, 11) or y == 10
            c.fill_px(x, y, (STEEL[1] if x + y < 14 else STEEL[2]) if is_rim else (GOLD[1] if y == 7 or x in (5, 6) else (166, 52, 48)))
    return c


SKILLS = {draw.__name__: draw for draw in (spear_thrust, shield_bash, wide_sweep, shield_wall, bulwark, shield_mastery, steadfast, heavy_armor_mastery,
                                           spear_and_shield)}
ITEMS = {**{draw.__name__: draw for draw in (old_spear, militia_spear, fang_spear, greywatch_spear, battered_cuirass)},
         "recipe_greywatch_spear": lambda: recipe(greywatch_spear)}
