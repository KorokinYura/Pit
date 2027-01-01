"""The other weapons of rank 0: the plain first step, the militia's second one (bronze and blue cloth), Greywatch's last one (dark steel and gold)."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, HIDE, LINEN, N, OL, STEEL, TAN, WOOD, blade_lanes, paint, put, scroll
from icons_p06m5 import SILVER, bow, tilted
from icons_p06m6 import DULL_CRYSTAL, over
from icons_p08m3 import BLUE
from pix import Canvas, capsule, edge, ellipse, grid, polygon, sk

BRONZE = [(255, 226, 160), (230, 168, 88), (194, 124, 58), (140, 78, 42), (88, 46, 32)]
CASTLE = [(206, 220, 234), (120, 140, 168), (72, 88, 116), (44, 54, 78), (28, 34, 54)]      # the edge, then the flat from light to deep
WORN = [(172, 164, 158), (134, 126, 122), (102, 94, 94), (74, 66, 70), (52, 46, 52)]
ASH = [(238, 220, 182), (206, 180, 136), (164, 134, 96), (112, 86, 60)]
BOAR = [(146, 108, 78), (110, 78, 56), (80, 56, 42), (54, 38, 32)]
BRISTLE = [(112, 92, 78), (76, 60, 52), (50, 40, 38), (32, 25, 26)]
GREEN = [(224, 255, 232), (120, 222, 160), (48, 160, 106), (20, 92, 68)]


def _grip(c, start, end, width, cols):
    """Cloth or leather wound round a grip."""
    grip = capsule(N, N, [start, end], width)
    over(c, grip)
    paint(c, grip, cols)
    yy, xx = grid(N, N)
    c.fill(grip & ((np.floor(xx) - np.floor(yy)) % 4 == 0), cols[-1])


def _part(c, mask, cols):
    over(c, mask)
    paint(c, mask, cols)


def _blade(c, low, high, half, metal):
    """A straight blade along the rising diagonal, both edges light, a dark fuller up to its last third."""
    s, k = sk(N, N)
    across = np.abs(k - 31)
    blade = (s >= low) & (s <= high) & (across <= np.minimum(half, (high - s) / 1.5))
    c.fill(blade, metal[2])
    c.fill(blade & (k < 31), metal[1])
    c.fill(blade & (across >= np.minimum(half, (high - s) / 1.5) - 1.2), metal[0])
    c.fill(blade & (k > 31) & (across >= np.minimum(half, (high - s) / 1.5) - 1.2), metal[1])
    c.fill(blade & (k == 31) & (s < low + (high - low) * .66), metal[3])


def _sword(blade, metal, guard, fittings, grip, cloth, knob, bites=()):
    """blade: (low, high, half); guard: points of a bar; grip: (start, end, width); knob: (x, y, radius); bites: points eaten out of the blade."""
    c = Canvas(N, N)
    _blade(c, *blade, metal)
    for x, y in bites:
        c.rgba[ellipse(N, N, x, y, 1.5, 1.5)] = 0
    _part(c, capsule(N, N, guard, 1.5), fittings)
    _grip(c, *grip, cloth)
    _part(c, ellipse(N, N, *knob, knob[-1]), fittings)
    c.outline(OL)
    return c


def militia_sword():
    """A short bronze blade, a straight guard, blue cloth round the grip."""
    return _sword((-6, 23, 3), BRONZE, [(7.8, 17.8), (14.2, 24.2)], BRONZE[1:], ((6.4, 25.6), (9.8, 22.2), 1.6), BLUE, (4.6, 27.4, 2.3))


def greywatch_sword():
    """A broad dark blade with bright edges, gold quillons bent toward the point."""
    return _sword((-7, 28, 4), CASTLE, [(8.4, 14.6), (8.4, 18.4), (13.6, 23.6), (17.4, 23.6)], GOLDM, ((5.8, 26.2), (9.6, 22.4), 1.5), DARK_LEATHER, (4.2, 27.8, 2.6))


def greywatch_greatsword():
    """The two-handed one: from corner to corner, a wide gold guard, a long grip."""
    return _sword((-10, 30, 5), CASTLE, [(4.6, 14.4), (6, 18.6), (13.4, 26), (17.6, 27.4)], GOLDM, ((3.8, 28.2), (8.6, 23.4), 1.5), DARK_LEATHER, (2.8, 29.2, 2.3))


def _axe(haft, haft_cols, at, size, beard, metal):
    """An axe whose edge looks to the upper left; `beard` draws its lower corner down the haft. haft: (low, high) along the diagonal."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    stick = (s >= haft[0]) & (s <= haft[1]) & (k >= 30) & (k <= 32)
    blade_lanes(c, stick, k, 30, haft_cols[:3])
    out, up = (31 - k) / 1.414, (s - at) / 1.414
    far = np.hypot(out, up + beard * size)
    bit = (out >= .8) & (far <= 7.8 * size) & (np.hypot(out - 1.6 * size, up + (beard + 7.0) * size) >= 4.4 * size) & (np.hypot(out - 1.6 * size, up - (7.6 - beard * .3) * size) >= 4.4 * size)
    c.fill(bit, metal[1])
    c.fill(bit & (far < 6.4 * size), metal[2])
    c.fill(bit & (far < 4.0 * size), metal[3])
    c.fill(bit & (far > 6.6 * size), metal[0])
    return c, lambda along: (15.5 + along / 2, 15.5 - along / 2)


def hatchet():
    """A woodcutter's small axe, its iron dull and pitted."""
    c, middle = _axe((-20, 13), WOOD, 5, 1.05, .6, WORN)
    put(c, [(10, 9), (11, 11), (13, 8)], WORN[4])
    _part(c, capsule(N, N, [middle(1.4), middle(8.6)], 1.9), WORN[1:])
    c.outline(OL)
    return c


def militia_axe():
    """A bearded bronze axe, blue cloth round the grip."""
    c, middle = _axe((-22, 15), WOOD, 5, 1.3, 1.4, BRONZE)
    _part(c, capsule(N, N, [middle(1), middle(9.4)], 2.1), BRONZE[1:])
    _grip(c, (5.4, 26.6), (10, 22), 1.7, BLUE)
    c.outline(OL)
    return c


def greywatch_axe():
    """A dark axe with a long beard and a spike behind, gold at both ends of its leather haft."""
    c, middle = _axe((-24, 17), DARK_LEATHER, 5, 1.45, 2.0, CASTLE)
    x, y = middle(5)
    _part(c, capsule(N, N, [(x + .5, y + .5), (x + 6.4, y + 6.0)], 2.1, .6), CASTLE[:4])
    _part(c, capsule(N, N, [middle(0), middle(10)], 2.2), CASTLE[1:])
    for end in (-22, 15.5):
        _part(c, ellipse(N, N, *middle(end), 2.2, 2.2), GOLDM)
    c.outline(OL)
    return c


def hunting_bow():
    """A pale ash stave with a blue grip and bronze nocks."""
    c = Canvas(N, N)
    at = bow(c, ASH, 18, 9.2, 1.2, BLUE, LINEN[0], 12, 12, width=1.8)
    for u in (-.98, .98):
        _part(c, ellipse(N, N, *at(u), 1.5, 1.5), BRONZE)
    c.outline(OL)
    return c


def greywatch_bow():
    """A bow of dark steel bent back at its ends, gold on the tips and beside the grip."""
    c = Canvas(N, N)
    at = bow(c, CASTLE[1:], 19, 10.6, 3.0, DARK_LEATHER, SILVER[0], 11.6, 11.6, width=1.9)
    for u in (-1.0, 1.0):
        _part(c, ellipse(N, N, *at(u), 1.9, 1.9), GOLDM)
    for u in (-.24, .24):
        _part(c, ellipse(N, N, *at(u), 2.0, 2.0), GOLDM)
    c.outline(OL)
    return c


def _round_shield(c, face, rim, seams=True):
    yy, xx = grid(N, N)
    d = np.hypot(xx - 16, yy - 16)
    inside = d <= 12.2
    paint(c, inside, face)
    if seams:
        c.fill(inside & (np.floor(xx) % 6 == 3), face[3])
    ring = (d <= 14.8) & ~inside
    c.fill(ring, rim[1])
    c.fill(ring & (xx + yy < 28), rim[0])
    c.fill(ring & (xx + yy > 36), rim[2])
    c.fill(inside & (d > 11.4), OL)
    return inside & (d <= 11.4)


def _boss(c, cols, radius=4.2):
    _part(c, ellipse(N, N, 16, 16, radius, radius), cols)


def militia_shield():
    """Blue cloth quilted over the planks, a bronze rim and boss."""
    c = Canvas(N, N)
    inside = _round_shield(c, BLUE, BRONZE[1:], seams=False)
    yy, xx = grid(N, N)
    x, y = np.floor(xx), np.floor(yy)
    c.fill(inside & (((x + y) % 6 == 1) | ((x - y) % 6 == 0)), BLUE[3])
    c.fill(inside & ((x + y) % 6 == 4) & ((x - y) % 6 == 3), BLUE[0])
    _boss(c, BRONZE)
    c.outline(OL)
    return c


def boarhide_shield():
    """Boar's hide over the wood, bristles round the rim, two belts crossed under an iron boss."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d, turn = np.hypot(xx - 16, yy - 16), np.arctan2(yy - 16, xx - 16)
    inside = d <= 11.6
    paint(c, inside, TAN)
    belts = inside & (np.minimum(np.abs(xx - yy), np.abs(xx + yy - 32)) <= 1.9)
    over(c, belts)
    c.fill(belts, DARK_LEATHER[1])
    c.fill(belts & (yy < 16) & (xx < 16), DARK_LEATHER[0])
    fur = (d <= 14.6 + .8 * np.sin(turn * 17)) & ~inside
    c.fill(fur, BRISTLE[1])
    c.fill(fur & (xx + yy < 28), BRISTLE[0])
    c.fill(fur & (xx + yy > 36), BRISTLE[2])
    c.fill(fur & (np.sin(turn * 17 + .9) < -.55), BRISTLE[3])
    c.fill(inside & (d > 10.8), OL)
    _boss(c, STEEL[1:], 4.2)
    c.outline(OL)
    return c


def greywatch_shield():
    """Dark steel plates in a steel rim, a thin gold line across them, a broad boss."""
    c = Canvas(N, N)
    inside = _round_shield(c, CASTLE[1:], CASTLE[1:4], seams=False)
    yy, xx = grid(N, N)
    d, turn = np.hypot(xx - 16, yy - 16), np.arctan2(yy - 16, xx - 16)
    seam = np.abs(np.mod(turn, np.pi / 3) - np.pi / 6) * d
    c.fill(inside & (seam < .8), CASTLE[4])
    c.fill(inside & (seam >= .8) & (seam < 1.5) & (xx + yy < 32), CASTLE[0])
    line = (np.abs(d - 9.2) <= .75)
    c.fill(line, GOLDM[1])
    c.fill(line & (xx + yy < 27), GOLDM[0])
    c.fill(line & (xx + yy > 37), GOLDM[2])
    for a in range(0, 360, 60):
        c.fill_px(int(16 + 13.4 * np.cos(np.radians(a))), int(16 + 13.4 * np.sin(np.radians(a))), CASTLE[0])
    _boss(c, CASTLE[:4], 5.0)
    c.outline(OL)
    return c


def thick_hide():
    """An old boar's hide: as the raw one, dark and furry, black bristles down its back, a pale scar."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    hide = polygon(N, N, HIDE)
    paint(c, hide, BOAR)
    strands = hide & ((xx * 2 + yy) % 5 == 0)
    c.fill(strands & (xx + yy < 34), BOAR[0])
    c.fill(strands & (xx + yy >= 34), BOAR[3])
    back = hide & (np.abs(xx - 16) <= 2 + (yy % 3 == 0))
    c.fill(back, BRISTLE[2])
    c.fill(back & (xx < 16) & (yy % 3 != 1), BRISTLE[0])
    c.fill(capsule(N, N, [(21, 11), (25, 17)], .7) & hide, (206, 160, 130))
    c.outline(OL)
    return c


def _stone(c, x, y, rx, ry, cols):
    stone = polygon(N, N, [tilted(x, y, ry, 0), tilted(x, y, ry * .4, rx), tilted(x, y, -ry * .4, rx), tilted(x, y, -ry, 0), tilted(x, y, -ry * .4, -rx), tilted(x, y, ry * .4, -rx)])
    over(c, stone)
    yy, xx = grid(N, N)
    across = xx - x + yy - y
    c.fill(stone, cols[1])
    c.fill(stone & (across > .6), cols[2])
    c.fill(stone & (across > 2.6), cols[3])
    c.fill(stone & (across < -1.8), cols[0])


def ash_staff():
    """A straight pale stick, an bronze ring round a clear stone."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(3, 29), (18.6, 13.4)], 1.5, 1.8), ASH)
    _grip(c, (8.6, 23.4), (13, 19), 2.1, BLUE)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 23, yy - 9)
    ring = (d <= 7) & (d >= 4.4)
    _part(c, ring, BRONZE[:4])
    _part(c, capsule(N, N, [(16.4, 13.0), (19.0, 15.6)], 1.4), BRONZE[1:])
    _stone(c, 23, 9, 3.0, 4.0, DULL_CRYSTAL)
    c.outline(OL)
    return c


def greywatch_staff():
    """Dark wood shod with gold, a green stone between two curved steel blades."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(3, 29), (17, 15)], 1.6, 1.9), DARK_LEATHER)
    _part(c, capsule(N, N, [(2.4, 29.6), (4.6, 27.4)], 1.9), GOLDM)
    _stone(c, 22.6, 9.4, 3.2, 5.0, GREEN)
    for side in (-1, 1):
        horn = capsule(N, N, [tilted(17, 15, 0, side * .8), tilted(17, 15, 4, side * 5.4), tilted(17, 15, 10, side * 5.4), tilted(17, 15, 15.4, side * 1.4)], 1.9, .6)
        _part(c, horn, CASTLE[:4])
    _part(c, capsule(N, N, [tilted(17, 15, -.8, -2.4), tilted(17, 15, -.8, 2.4)], 1.4), GOLDM)
    c.outline(OL)
    return c


def militia_greatsword():
    """The two-handed one: a long bronze blade, a long blue grip."""
    return _sword((-10, 29, 4), BRONZE, [(6.0, 18.6), (13.4, 26)], BRONZE[1:], ((3.8, 28.2), (8.6, 23.4), 1.5), BLUE, (2.8, 29.2, 2.2))


def notched_greatsword():
    """Dull iron, its edges bitten in three places."""
    return _sword((-10, 28, 4), WORN, [(6.0, 18.6), (13.4, 26)], WORN[1:], ((3.8, 28.2), (8.6, 23.4), 1.4), DARK_LEATHER, (2.8, 29.2, 2.0),
                  [(13.4, 13.6), (22.4, 13.6), (21, 6)])


def felling_axe():
    """A woodcutter's two-handed axe: a narrow dull wedge on a long haft."""
    c, middle = _axe((-28, 20), WOOD, 9, 1.35, .3, WORN)
    put(c, [(11, 5), (13, 8)], WORN[4])
    x, y = middle(9)
    _part(c, capsule(N, N, [(x, y), (x + 3.4, y + 3.4)], 2.1), WORN[1:])
    _part(c, capsule(N, N, [middle(4.6), middle(13.4)], 2.0), WORN[1:])
    c.outline(OL)
    return c


def militia_great_axe():
    """The two-handed one: a wide bronze blade, blue cloth in two places."""
    c, middle = _axe((-28, 19), WOOD, 7, 1.7, 1.2, BRONZE)
    _part(c, capsule(N, N, [middle(1.6), middle(12.4)], 2.2), BRONZE[1:])
    _grip(c, (3.6, 28.4), (7, 25), 1.7, BLUE)
    _grip(c, (10.4, 21.6), (13, 19), 1.7, BLUE)
    c.outline(OL)
    return c


def greywatch_great_axe():
    """A dark double axe on a leather haft, gold at both ends."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    at, size = 6, 1.35
    haft = (s >= -28) & (s <= 21) & (k >= 30) & (k <= 32)
    blade_lanes(c, haft, k, 30, DARK_LEATHER[:3])
    up = (s - at) / 1.414
    for side, cols in ((1, CASTLE), (-1, CASTLE[1:])):
        out = side * (31 - k) / 1.414
        far = np.hypot(out, up)
        bit = (out >= .8) & (far <= 7.8 * size) & (np.hypot(out - 1.2 * size, up + 7.0 * size) >= 4.4 * size) & (np.hypot(out - 1.2 * size, up - 7.0 * size) >= 4.4 * size)
        c.fill(bit, cols[1])
        c.fill(bit & (far < 6.4 * size), cols[2])
        c.fill(bit & (far < 4.2 * size), cols[3])
        c.fill(bit & (far > 6.6 * size), cols[0])
    middle = lambda along: (15.5 + along / 2, 15.5 - along / 2)
    _part(c, capsule(N, N, [middle(1), middle(11)], 2.0), CASTLE[1:])
    for end in (-26, 20):
        _part(c, ellipse(N, N, *middle(end), 2.1, 2.1), GOLDM)
    c.outline(OL)
    return c


def tall_ash_staff():
    """The two-handed one: a wider bronze ring, a bronze foot."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(1.8, 30.2), (17, 15)], 1.5, 1.8), ASH)
    _part(c, capsule(N, N, [(1.6, 30.4), (4.2, 27.8)], 1.8), BRONZE[1:])
    _grip(c, (7.6, 24.4), (12.4, 19.6), 2.1, BLUE)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 22.4, yy - 9.6)
    _part(c, (d <= 8.6) & (d >= 5.8), BRONZE[:4])
    _part(c, capsule(N, N, [(14.4, 14.2), (17.8, 17.6)], 1.6), BRONZE[1:])
    _stone(c, 22.4, 9.6, 4.0, 5.2, DULL_CRYSTAL)
    c.outline(OL)
    return c


def greywatch_tall_staff():
    """The two-handed one: a long green stone in three steel blades, gold below them and at the foot."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(1.8, 30.2), (15, 17)], 1.5, 1.9), DARK_LEATHER)
    _part(c, capsule(N, N, [(1.6, 30.4), (4.6, 27.4)], 1.9), GOLDM)
    _part(c, ellipse(N, N, 10.6, 21.4, 2.2, 2.2), GOLDM)
    _stone(c, 21.8, 10.2, 3.8, 7.0, GREEN)
    for side in (-1, 1):
        horn = capsule(N, N, [tilted(15, 17, 0, side * .8), tilted(15, 17, 4.6, side * 6.4), tilted(15, 17, 12, side * 6.4), tilted(15, 17, 20, side * 1.6)], 2.1, .6)
        _part(c, horn, CASTLE[:4])
    _part(c, capsule(N, N, [tilted(15, 17, -.8, -3), tilted(15, 17, -.8, 3)], 1.6), GOLDM)
    c.outline(OL)
    return c


def _bar(c, x, y, cols):
    """A cast bar lying on its broad side: the top lit, the near face and the end darker."""
    top = polygon(N, N, [(x, y + 5), (x + 15, y), (x + 20, y + 3), (x + 5, y + 8)])
    face = polygon(N, N, [(x + 5, y + 8), (x + 20, y + 3), (x + 22, y + 8), (x + 6, y + 14)])
    end = polygon(N, N, [(x, y + 5), (x + 5, y + 8), (x + 6, y + 14), (x - 1, y + 10)])
    for mask, col in ((end, cols[3]), (face, cols[2]), (top, cols[1])):
        over(c, mask)
        c.fill(mask, col)
    c.fill(top & edge(top, -1, 0), cols[0])


def iron_ingot():
    """Three bars of plain iron, one on two."""
    c = Canvas(N, N)
    for x, y in ((8, 7), (2, 15), (9, 16)):
        _bar(c, x, y, WORN)
    c.outline(OL)
    return c


def greywatch_steel():
    """A dark bar of the castle's steel, a gold band round it."""
    c = Canvas(N, N)
    bar = polygon(N, N, [(3, 18), (20, 5), (28, 10), (11, 24)])
    near = polygon(N, N, [(11, 24), (28, 10), (28.6, 16), (11.6, 29.6)])
    end = polygon(N, N, [(3, 18), (11, 24), (11.6, 29.6), (3.4, 23.4)])
    c.fill(bar, CASTLE[1])
    c.fill(near, CASTLE[2])
    c.fill(end, CASTLE[3])
    c.fill(edge(bar, -1, 0), CASTLE[0])
    for mask, col in ((polygon(N, N, [(11, 12), (14.4, 9.4), (22.2, 14.8), (18.8, 17.6)]), GOLDM[1]), (polygon(N, N, [(18.8, 17.6), (22.2, 14.8), (22.8, 20.6), (19.4, 23.4)]), GOLDM[2])):
        over(c, mask)
        c.fill(mask, col)
    c.outline(OL)
    return c


SEPIA = [(150, 108, 66), (104, 68, 42), (64, 38, 28)]


def recipe(draw, tones=(130, 62)):
    """The recipe of a thing: a smith's sheet with its own icon drawn on it in brown ink, at half its size.

    tones: how light the icon is where the ink is pale, and where it is no longer the darkest; lower for dark things."""
    def glyph(c, s, k, ink):
        icon = draw().rgba
        for y in range(16):
            for x in range(16):
                block = icon[2 * y:2 * y + 2, 2 * x:2 * x + 2].reshape(4, 4)
                solid = block[block[:, 3] > 0]
                if len(solid) >= 2:
                    light = solid[:, :3].mean()
                    c.fill_px(x + 8, y + 8, ink[0] if light > tones[0] else ink[1] if light > tones[1] else ink[2])
    return scroll(f"recipe_{draw.__name__}", SEPIA, glyph, seal=[CASTLE[1], CASTLE[2], CASTLE[3]])


WEAPONS = {draw.__name__: draw for draw in (
    hatchet, notched_greatsword, felling_axe,
    militia_sword, militia_axe, militia_greatsword, militia_great_axe, militia_shield, boarhide_shield, hunting_bow, ash_staff, tall_ash_staff,
    greywatch_sword, greywatch_axe, greywatch_greatsword, greywatch_great_axe, greywatch_shield, greywatch_bow, greywatch_staff, greywatch_tall_staff)}
RECIPES = {f"recipe_{key}": (lambda draw=draw: recipe(draw)) for key, draw in WEAPONS.items() if key.startswith("greywatch_")}
ITEMS = {**WEAPONS, "iron_ingot": iron_ingot, "greywatch_steel": greywatch_steel, "thick_hide": thick_hide, **RECIPES}
