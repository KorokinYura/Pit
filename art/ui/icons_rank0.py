"""The other weapons of rank 0: the plain first step, the militia's second one (iron and blue cloth), Greywatch's last one (dark steel and gold)."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, IRON, LINEN, N, OL, STEEL, WOOD, blade_lanes, paint, put
from icons_p06m5 import SILVER, bow, tilted
from icons_p06m6 import DULL_CRYSTAL, over
from icons_p08m3 import BLUE
from pix import Canvas, capsule, dilate, edge, ellipse, grid, polygon, sk

CASTLE = [(206, 220, 234), (120, 140, 168), (72, 88, 116), (44, 54, 78), (28, 34, 54)]      # the edge, then the flat from light to deep
PLAIN = [(214, 216, 222), (166, 170, 180), (128, 132, 146), (92, 94, 110), (62, 64, 82)]
WORN = [(172, 164, 158), (134, 126, 122), (102, 94, 94), (74, 66, 70), (52, 46, 52)]
ASH = [(238, 220, 182), (206, 180, 136), (164, 134, 96), (112, 86, 60)]
CHALK = [(246, 246, 240), (214, 216, 218), (166, 170, 180), (118, 122, 138)]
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


def _sword(blade, metal, guard, fittings, grip, cloth, knob):
    """blade: (low, high, half); guard: points of a bar; grip: (start, end, width); knob: (x, y, radius)."""
    c = Canvas(N, N)
    _blade(c, *blade, metal)
    _part(c, capsule(N, N, guard, 1.5), fittings)
    _grip(c, *grip, cloth)
    _part(c, ellipse(N, N, *knob, knob[-1]), fittings)
    c.outline(OL)
    return c


def militia_sword():
    """A short iron blade, a straight guard, blue cloth round the grip."""
    return _sword((-6, 23, 3), PLAIN, [(7.8, 17.8), (14.2, 24.2)], PLAIN[1:], ((6.4, 25.6), (9.8, 22.2), 1.6), BLUE, (4.6, 27.4, 2.3))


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
    """A bearded iron axe, blue cloth round the grip."""
    c, middle = _axe((-22, 15), WOOD, 5, 1.3, 1.4, PLAIN)
    _part(c, capsule(N, N, [middle(1), middle(9.4)], 2.1), PLAIN[1:])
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
    """A pale ash stave with a blue grip and dark nocks."""
    c = Canvas(N, N)
    at = bow(c, ASH, 18, 9.2, 1.2, BLUE, LINEN[0], 12, 12, width=1.8)
    for u in (-.98, .98):
        _part(c, ellipse(N, N, *at(u), 1.5, 1.5), DARK_LEATHER)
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
    """Blue planks with a white band, an iron rim."""
    c = Canvas(N, N)
    inside = _round_shield(c, BLUE, PLAIN[1:])
    yy, xx = grid(N, N)
    band = inside & (np.abs((xx - 16) * .5 + (yy - 16) * .87) <= 2.7)
    c.fill(band, CHALK[1])
    c.fill(band & edge(band, -1, 0), CHALK[0])
    c.fill(band & (np.floor(xx) % 6 == 3), CHALK[2])
    _boss(c, PLAIN)
    c.outline(OL)
    return c


def greywatch_shield():
    """Dark steel in a gold rim, a gold cross under the boss."""
    c = Canvas(N, N)
    inside = _round_shield(c, CASTLE[1:], GOLDM, seams=False)
    yy, xx = grid(N, N)
    cross = inside & (np.minimum(np.abs(xx - 16), np.abs(yy - 16)) <= 1.2)
    over(c, cross)
    c.fill(cross, GOLDM[1])
    c.fill(cross & (edge(cross, -1, 0) | edge(cross, 0, -1)), GOLDM[0])
    _boss(c, CASTLE[:4], 4.6)
    for a in range(45, 360, 90):
        x, y = 16 + 8.4 * np.cos(np.radians(a)), 16 + 8.4 * np.sin(np.radians(a))
        put(c, [(int(x), int(y))], CASTLE[0])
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
    """A straight pale stick, an iron ring round a clear stone."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(3, 29), (18.6, 13.4)], 1.5, 1.8), ASH)
    _grip(c, (8.6, 23.4), (13, 19), 2.1, BLUE)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 23, yy - 9)
    ring = (d <= 7) & (d >= 4.4)
    _part(c, ring, PLAIN[:4])
    _part(c, capsule(N, N, [(16.4, 13.0), (19.0, 15.6)], 1.4), PLAIN[1:])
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


ITEMS = {draw.__name__: draw for draw in (hatchet, militia_sword, militia_axe, militia_shield, hunting_bow, ash_staff, greywatch_sword, greywatch_axe,
                                          greywatch_greatsword, greywatch_shield, greywatch_bow, greywatch_staff)}
