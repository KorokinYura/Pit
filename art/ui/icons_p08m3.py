"""Plan 08 M3 icons: the eight weapons made of the rat king's fang and the trophies of the fields' beasts."""
import math

import numpy as np

from icons import DARK_LEATHER, IRON, N, OL, STEEL, WOOD, blade_lanes, paint, put
from icons_p06m5 import bow, tilted
from icons_p06m6 import over
from icons_p08m2 import IVORY
from pix import Canvas, capsule, edge, ellipse, grid, polygon, sk

WRAP = [(206, 92, 70), (158, 56, 46), (104, 34, 34), (66, 22, 28)]     # the red cloth round every grip of the set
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


def socket(c, start, end, width):
    ring = capsule(N, N, [start, end], width)
    over(c, ring)
    paint(c, ring, IRON)


def _fang_blade(c, low, high, half):
    """Iron whose edge toward the top left is the fang, ground down; two rivets hold it."""
    s, k = sk(N, N)
    far = high - s
    iron = (s >= low) & (s <= high) & (k >= 31) & (k <= 31 + half) & (k - 31 <= far / 1.4)
    blade_lanes(c, iron, k, 31, [STEEL[1], STEEL[3], STEEL[2], STEEL[4], STEEL[4]])
    belly = half + 1.9 * np.sin(np.clip((s - low) / (high - low), 0, 1) * np.pi)
    ivory = (s >= low + 3) & (s <= high) & (k < 31) & (31 - k <= belly) & (31 - k <= far / 1.3)
    c.fill(ivory, IVORY[1])
    c.fill(ivory & (k == 30), IVORY[2])
    c.fill(ivory & (31 - k > belly - 1.6), IVORY[0])
    for at in (low + 7, (low + high) // 2 + 2):
        c.fill((s == at + (at % 2 == 0)) & (k == 32), IVORY[2])


def fang_sword():
    """A short broad sword: dark iron, its edge the fang."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    _fang_blade(c, -5, 25, 3)
    guard = (s >= -8) & (s <= -6) & (k >= 25) & (k <= 37)
    paint(c, guard, STEEL[1:5])
    wrap(c, (6.6, 25.4), (11.2, 20.8), 1.6)
    pommel = ellipse(N, N, 4.6, 27.4, 2.6, 2.6)
    over(c, pommel)
    paint(c, pommel, IRON)
    c.outline(OL)
    return c


def fang_greatsword():
    """The two-handed one: a wide long blade, a straight iron guard, a long red grip."""
    c = Canvas(N, N)
    s, k = sk(N, N)
    _fang_blade(c, -8, 30, 4)
    guard = (s >= -11) & (s <= -9) & (k >= 21) & (k <= 41)
    paint(c, guard, STEEL[1:5])
    wrap(c, (3.8, 28.2), (9.4, 22.6), 1.5)
    pommel = ellipse(N, N, 2.8, 29.2, 2.2, 2.2)
    over(c, pommel)
    paint(c, pommel, IRON)
    c.outline(OL)
    return c


def _axe(low, high, reach, half, fang_points, thick, grips):
    c = Canvas(N, N)
    s, k = sk(N, N)
    haft = (s >= low) & (s <= high) & (k >= 30) & (k <= 32)
    blade_lanes(c, haft, k, 30, WOOD[:3])
    at = high - 9
    d = 31 - k
    plate = (d >= 2) & (np.abs(s - at) <= 3 + .035 * d * d) & (((s - at) / (reach * .72)) ** 2 + (d / reach) ** 2 <= 1)
    paint(c, plate, STEEL[1:5], cuts=(.3, .6, .86))
    c.fill(plate & ~(((s - at) / (reach * .62)) ** 2 + (d / (reach - 2.6)) ** 2 <= 1), STEEL[0])
    fang(c, fang_points, thick)
    block = (np.abs(s - at) <= half) & (k >= 28) & (k <= 34)
    over(c, block)
    paint(c, block, IRON)
    for start, end in grips:
        wrap(c, start, end, 1.6)
    c.outline(OL)
    return c


def fang_axe():
    """A one-handed axe: a small iron blade, the fang hooking down on the other side."""
    return _axe(-22, 15, 11.5, 4, [(21, 13.6), (25.2, 16.2), (26.2, 21.4), (23.2, 26.6)], 3.0, [((5.4, 26.6), (10, 22))])


def fang_great_axe():
    """The two-handed one: a wide blade and the whole length of the fang."""
    return _axe(-28, 18, 19, 5, [(22, 12), (27.4, 15), (28.6, 22), (24.4, 29.6)], 3.6, [((3.6, 28.4), (8, 24)), ((11.6, 20.4), (14, 18))])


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
    socket(c, (16.8, 12.2), (20.0, 15.4), 1.3)
    c.outline(OL)
    return c


def fang_tall_staff():
    """The two-handed one: iron-shod, a long fang and a splinter of it clasping a big red stone."""
    c = Canvas(N, N)
    paint(c, capsule(N, N, [(1.8, 30.2), (7, 24.4), (11.4, 20.8), (17, 14.6)], 1.4, 2.1), WOOD)
    socket(c, (2, 30), (4.4, 27.4), 1.5)
    wrap(c, (7.6, 24), (13, 18.8), 2.1)
    _ruby(c, 22.8, 9.6, 4.2, 4.4)
    fang(c, [(17, 13.4), (15.6, 6.4), (20.4, 2.4), (27.4, 2.8)], 3.2)
    fang(c, [(19.4, 15.6), (24.8, 16.6), (28.8, 12.8)], 2.3)
    socket(c, (14.8, 13.6), (18.6, 17.4), 1.4)
    c.outline(OL)
    return c


def fang_shield():
    """Red planks, an iron rim and cross, the fang a spike in the middle."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 16, yy - 16)
    wood = d <= 12.4
    paint(c, wood, WRAP)
    c.fill(wood & (np.floor(xx) % 6 == 3), WRAP[3])
    rim = (d <= 14.6) & ~wood
    c.fill(rim, IRON[1])
    c.fill(rim & (xx + yy < 30), IRON[0])
    c.fill(rim & (xx + yy > 34), IRON[2])
    for bar, light in ((np.abs(xx - 16) < 1.6, xx < 15.6), (np.abs(yy - 16) < 1.6, yy < 15.6)):
        c.fill(bar & wood, IRON[2])
        c.fill(bar & wood & light, IRON[0])
    boss = ellipse(N, N, 16, 16, 5.4, 5.4)
    over(c, boss)
    paint(c, boss, STEEL[1:5])
    fang(c, [(15.4, 14.6), (18.6, 17.6), (20.2, 22), (19.4, 27)], 3.3, .5)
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
