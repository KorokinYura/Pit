"""Plan 08 M3 icons: the eight weapons made of the rat king's fang and the trophies of the fields' beasts."""
import math

import numpy as np

from icons import DARK_LEATHER, LEATHER, N, OL, STEEL, WOOD, blade_lanes, paint, put
from icons_p06m5 import bow
from icons_p06m6 import CLOTH, over
from icons_p08m2 import IVORY
from pix import Canvas, capsule, edge, ellipse, grid, polygon, sk

WRAP = CLOTH      # the red cloth round every grip of the set
RUBY = [(255, 196, 168), (226, 84, 62), (164, 38, 40), (98, 18, 32)]
MEAT = [(244, 148, 124), (206, 84, 72), (154, 48, 50), (100, 26, 36)]
FAT = [(255, 240, 214), (232, 200, 166)]
BLUE = [(132, 168, 220), (76, 112, 180), (46, 70, 130), (28, 42, 84)]


def fang(c, points, thick, thin=.6):
    """The curved tooth from its root to its point, lit along its upper left edge."""
    tooth = capsule(N, N, points, thick, thin)
    over(c, tooth)
    c.fill(tooth, IVORY[1])
    c.fill(edge(tooth, 1, 1), IVORY[2])
    c.fill(edge(tooth, -1, -1) | edge(tooth, -1, 0), IVORY[0])
    c.fill(tooth & ellipse(N, N, *points[0], thick * 1.15, thick * 1.15) & ~edge(tooth, -1, -1), IVORY[2])
    return tooth


def wrap(c, start, end, width):
    """Red cloth wound round a grip."""
    grip = capsule(N, N, [start, end], width)
    over(c, grip)
    paint(c, grip, WRAP)
    yy, xx = grid(N, N)
    c.fill(grip & ((np.floor(xx) - np.floor(yy)) % 4 == 0), WRAP[-1])


def lash(c, start, end, width):
    """Dark leather wound round a joint."""
    band = capsule(N, N, [start, end], width)
    over(c, band)
    paint(c, band, DARK_LEATHER)


def _fang_blade(c, low, high, half, bend, cracks):
    """The whole fang ground to a blade: bowed toward its edge at the lower right, the back lit, a long point."""
    s, k = sk(N, N)
    along = np.clip((s - low) / (high - low), 0, 1)
    across = k - 31 - bend * (np.sin(along * np.pi) - .9 * along ** 2)
    width = half * np.sqrt(np.clip(1.04 - along ** 2.2, 0, 1))
    blade = (s >= low) & (s <= high) & (np.abs(across) <= width)
    c.fill(blade, IVORY[1])
    c.fill(blade & (across < -width * .1), IVORY[0])
    c.fill(blade & (across > width * .55), IVORY[2])
    c.fill(blade & (s < low + 7) & (across > -width * .5), IVORY[2])
    c.fill(blade & (s < low + 4), IVORY[3])
    for x, y in cracks:
        put(c, [(x, y), (x + 1, y), (x + 2, y + 1)], IVORY[3])


def _sword(blade, guard, grip, knob):
    """blade: (low, high, half, bend, [cracks]); guard: (start, end); grip: (start, end, width); knob: (x, y, radius)."""
    c = Canvas(N, N)
    _fang_blade(c, *blade)
    lash(c, *guard, 1.7)
    wrap(c, *grip)
    end = ellipse(N, N, *knob, knob[-1])
    over(c, end)
    paint(c, end, IVORY)
    c.outline(OL)
    return c


def fang_sword():
    """A short curved blade, all of it the fang, in a leather guard."""
    return _sword((-7, 23, 5, 3.4, [(15, 16), (19, 11)]), ((8.6, 18.6), (13.4, 23.4)), ((6.6, 25.4), (10.6, 21.4), 1.6), (4.8, 27.2, 2.4))


def fang_greatsword():
    """The two-handed one: a long broad fang, a long red grip."""
    return _sword((-10, 26, 6, 4, [(12, 18), (17, 14), (20, 8)]), ((6.2, 18.8), (13.2, 25.8)), ((3.8, 28.2), (9.2, 22.8), 1.5), (2.8, 29.2, 2.1))


def _axe(low, high, at, size, grip):
    """The fang cut to a blade on the upper left of the haft, its point hooking down like a beard."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    haft = (s >= low) & (s <= high) & (k >= 30) & (k <= 32)
    blade_lanes(c, haft, k, 30, WOOD[:3])
    out, up = (31 - k) / 1.414, (s - at) / 1.414        # away from the haft, up along it
    far = np.hypot(out - .6 * size, up - .6 * size)
    bit = (out >= .8) & (far <= 8.2 * size) & (np.hypot(out - .4 * size, up + 6.4 * size) >= 4.6 * size) & (np.hypot(out - 1.2 * size, up - 8 * size) >= 5 * size)
    c.fill(bit, IVORY[1])
    c.fill(bit & (far < 4.2 * size), IVORY[2])
    c.fill(bit & (far < 2.8 * size), IVORY[3])
    c.fill(bit & (far > 6.7 * size), IVORY[0])
    middle = lambda along: (15.5 + along / 2, 15.5 - along / 2)
    lash(c, middle(at - 3.4 * size), middle(at + 3.4 * size), 2.3)
    wrap(c, *grip, 1.6)
    c.outline(OL)
    return c


def fang_axe():
    """A small blade on a short haft."""
    return _axe(-22, 14, 4, 1.35, ((5.4, 26.6), (10, 22)))


def fang_great_axe():
    """The two-handed one: a wide blade on a long haft."""
    return _axe(-28, 18, 5, 1.7, ((3.6, 28.4), (8, 24)))


def fang_bow():
    """A dark bow whose two tips are pieces of the fang."""
    c = Canvas(N, N)
    at = bow(c, DARK_LEATHER, 17.6, 9.4, 1.6, WRAP, (226, 210, 176), 12.2, 12.2, width=1.9)
    for side in (-1, 1):
        fang(c, [at(side * .80), at(side * .92), at(side * 1.02), at(side * 1.12)], 1.9, .7)
    c.outline(OL)
    return c


def _ruby(c, x, y, rx, ry):
    stone = ellipse(N, N, x, y, rx, ry)
    over(c, stone)
    paint(c, stone, RUBY)
    put(c, [(int(x - rx * .45), int(y - ry * .5))], RUBY[0])


def fang_staff():
    """A crooked stick; the fang curls over a red stone at its top."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(3.4, 29), (9, 22.6), (14, 18.4), (18.4, 13.4)], 1.5, 2.0), WOOD)
    wrap(c, (8.6, 23.4), (13, 19), 2.0)
    _ruby(c, 23.2, 11.4, 3.2, 3.4)
    fang(c, [(18.6, 12.6), (18.6, 6.8), (23, 3.4), (28.4, 5.2)], 2.9)
    lash(c, (16.8, 12.2), (20.0, 15.4), 1.3)
    c.outline(OL)
    return c


def fang_tall_staff():
    """The two-handed one: ivory-shod, a long fang and a splinter of it clasping a big red stone."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(1.8, 30.2), (7, 24.4), (11.4, 20.8), (17, 14.6)], 1.4, 2.1), WOOD)
    paint(c, capsule(N, N, [(1.6, 30.4), (4.6, 27.2)], .9, 1.8), IVORY)
    wrap(c, (7.6, 24), (13, 18.8), 2.1)
    _ruby(c, 22.8, 9.6, 4.2, 4.4)
    fang(c, [(17, 13.4), (15.6, 6.4), (20.4, 2.4), (27.4, 2.8)], 3.2)
    fang(c, [(19.4, 15.6), (24.8, 16.6), (28.8, 12.8)], 2.3)
    lash(c, (14.8, 13.6), (18.6, 17.4), 1.4)
    c.outline(OL)
    return c


def fang_shield():
    """Red planks in a leather rim, four splinters of the fang round its stump in the middle."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 16, yy - 16)
    wood = d <= 12.2
    paint(c, wood, WRAP)
    c.fill(wood & (np.floor(xx) % 6 == 3), WRAP[3])
    rim = (d <= 14.8) & ~wood
    c.fill(rim, LEATHER[1])
    c.fill(rim & (xx + yy < 28), LEATHER[0])
    c.fill(rim & (xx + yy > 36), LEATHER[2])
    for x, y in ((0, -1), (-1, 0), (1, 0), (0, 1)):
        fang(c, [(16 + 3 * x, 16 + 3 * y), (16 + 11 * x, 16 + 11 * y)], 2.2)
    boss = ellipse(N, N, 16, 16, 4.2, 4.2)
    over(c, boss)
    paint(c, boss, IVORY)
    c.outline(OL)
    return c


def boar_meat():
    """A haunch of boar: red meat with a rim of fat on a pale bone."""
    c = Canvas(N, N)
    bone = capsule(N, N, [(21, 21), (27, 27)], 1.9) | ellipse(N, N, 28.6, 25.8, 2.2, 2.0) | ellipse(N, N, 25.8, 28.6, 2.0, 2.2)
    paint(c, bone, [(250, 244, 226), (222, 208, 178), (176, 156, 124), (124, 104, 80)])
    meat = polygon(N, N, [(2, 12), (5, 5), (12, 2.4), (19, 5), (23.6, 11.6), (24.4, 19), (22, 23), (17, 24.2), (9, 22), (3.4, 17.6)])
    over(c, meat)
    c.fill(meat, FAT[1])
    c.fill(edge(meat, -1, -1), FAT[0])
    flesh = ellipse(N, N, 13.4, 13.6, 9.0, 8.4) & meat
    paint(c, flesh, MEAT)
    yy, xx = grid(N, N)
    for vein in ([(9, 19.4), (12.6, 16.4), (13.4, 12.6)], [(20.4, 15), (16.6, 14.4), (14.6, 9.4)], [(13, 5.8), (15.6, 8)]):     # marbling
        c.fill(capsule(N, N, vein, .55) & flesh, FAT[1])
    core = ellipse(N, N, 8.8, 11.6, 2.3, 2.0)
    c.fill(core, FAT[0])
    c.fill(core & (xx + yy > 21.2), FAT[1])
    c.outline(OL)
    return c


def boar_tusk():
    """One curved boar tusk, short and thick, dark at the broken root."""
    c = Canvas(N, N)
    points = [(16 + 11.2 * math.cos(a), 13.4 + 11.6 * math.sin(a)) for a in np.linspace(2.5, -.35, 14)]
    tusk = capsule(N, N, points, 4.4, .7)
    paint(c, tusk, [(255, 252, 240), (228, 218, 196), (178, 164, 140), (116, 102, 86)])
    yy, xx = grid(N, N)
    root = tusk & ellipse(N, N, *points[0], 4.8, 4.8) & (yy < points[0][1] - .4)
    c.fill(root, (112, 84, 58))
    c.fill(edge(root, 1, 0), (74, 52, 38))
    for a in (1.9, 1.45):
        x, y = 16 + 11.2 * math.cos(a), 13.4 + 11.6 * math.sin(a)
        put(c, [(int(x), int(y) - 1), (int(x), int(y)), (int(x) + 1, int(y) + 1)], (178, 164, 140))
    c.outline(OL)
    return c


def torn_collar():
    """A blue dog's collar, bitten through, its iron buckle still on."""
    c = Canvas(N, N)
    turn = lambda a: (16 + 11.6 * math.cos(a), 15.4 + 8.4 * math.sin(a))
    back = capsule(N, N, [turn(a) for a in np.linspace(math.pi * 1.04, math.pi * 1.72, 16)], 2.0)
    c.fill(back, BLUE[3])
    c.fill(edge(back, -1, 0), BLUE[2])
    front = capsule(N, N, [turn(a) for a in np.linspace(math.pi * 1.04, .1, 24)], 3.0)
    over(c, front)
    paint(c, front, BLUE)
    yy, xx = grid(N, N)
    for a in np.arange(.5, 2.9, .42):                # the stitches
        x, y = turn(a)
        put(c, [(int(x), int(y) + 1)], BLUE[0])
    ragged = [(26, 12), (28, 12), (30, 13), (29, 10), (27, 9)]
    put(c, ragged, BLUE[1])
    put(c, [(22, 6), (23, 8), (24, 6)], BLUE[2])
    x, y = turn(2.0)
    buckle = (np.abs(xx - x) < 4.0) & (np.abs(yy - y) < 4.6)
    hole = (np.abs(xx - x) < 1.9) & (np.abs(yy - y) < 2.5)
    over(c, buckle & ~hole)
    paint(c, buckle & ~hole, STEEL[1:5])
    c.fill((np.abs(yy - y) < .7) & (np.abs(xx - x) < 3.4), STEEL[0])
    tag = ellipse(N, N, 18.6, 27.4, 2.6, 2.6)
    over(c, tag)
    paint(c, tag, [(255, 226, 140), (214, 164, 70), (150, 104, 40), (96, 62, 28)])
    c.outline(OL)
    return c


ITEMS = {"fang_sword": fang_sword, "fang_axe": fang_axe, "fang_greatsword": fang_greatsword, "fang_great_axe": fang_great_axe, "fang_bow": fang_bow,
         "fang_staff": fang_staff, "fang_tall_staff": fang_tall_staff, "fang_shield": fang_shield, "boar_meat": boar_meat, "boar_tusk": boar_tusk, "torn_collar": torn_collar}
