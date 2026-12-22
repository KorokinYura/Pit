"""Plan 06 M5 icons: the two bows, the archer's three skills and the archer's 16x16 class roundel."""
import math

import numpy as np

from icons import DARK_LEATHER, LINEN, N, OL, STEEL, WOOD, paint, put
from kit import GOLD, M, OUT
from pix import Canvas, capsule, dilate, ellipse, grid, polygon

DUSKWOOD = [(156, 120, 182), (112, 80, 142), (76, 54, 102), (48, 34, 70)]
SILVER = [(244, 246, 252), (190, 196, 212), (130, 136, 156), (78, 82, 102)]
ARCANE = [(255, 255, 255), (206, 204, 255), (140, 128, 255), (92, 70, 220), (54, 36, 148)]
RUNE = (140, 200, 255)
FLETCH = [(226, 88, 72), (178, 48, 44), (118, 26, 32)]
IRIS = [(255, 236, 128), (250, 184, 48), (206, 112, 24), (128, 58, 18)]
R2 = math.sqrt(0.5)


def tilted(cx, cy, along, across):
    """A point in the icon's diagonal axes: along runs to the top right, across to the bottom right."""
    return cx + (along + across) * R2, cy + (across - along) * R2


def bow(c, limb, half, sag, curl, wrap, string, cx, cy, width=1.7):
    """A bow standing across the square, its back toward the top left, the string at the bottom right."""
    def at(u):
        t = abs(u)
        return tilted(cx, cy, u * half, sag * t ** 1.7 - curl * max(0.0, (t - 0.72) / 0.28) ** 1.5)
    ends = at(-0.95), at(0.95)
    line = capsule(N, N, ends, 0.55)
    c.fill(dilate(line) & ~line, OL)
    c.fill(line, string)
    points = [at(u) for u in np.linspace(-1, 1, 33)]
    stave = capsule(N, N, points[16:], width, 1.0) | capsule(N, N, points[16::-1], width, 1.0)
    c.fill(dilate(stave) & ~stave, OL)
    paint(c, stave, limb)
    # A lit edge along the bow's back.
    yy, xx = grid(N, N)
    back = stave & dilate(~stave & (xx + yy < cx + cy + sag)) & ~capsule(N, N, points, 0.9)
    c.fill(back, limb[0])
    grip = capsule(N, N, [at(-0.13), at(0.13)], width + 0.5)
    c.fill(dilate(grip) & ~grip & c.mask, OL)
    paint(c, grip, wrap)
    return at


def short_bow():
    """A plain hunting bow: a yew stave with a leather grip and a hemp string."""
    c = Canvas(N, N)
    at = bow(c, WOOD, 17.2, 8.2, 0.0, DARK_LEATHER, LINEN[0], 12.6, 12.6)
    for u in (-0.95, 0.95):                       # the string's loops
        x, y = at(u)
        put(c, [(int(x), int(y))], LINEN[0])
    c.outline(OL)
    return c


def rune_bow():
    """The magic bow: a violet recurve with silver tips and grip, blue runes on its limbs and a glowing string."""
    c = Canvas(N, N)
    at = bow(c, DUSKWOOD, 19.0, 11.0, 3.6, SILVER, ARCANE[1], 11.5, 11.5, width=1.9)
    for u in (-1.0, 1.0):
        tip = ellipse(N, N, *at(u), 1.7, 1.7)
        c.fill(dilate(tip) & ~tip & c.mask, OL)
        paint(c, tip, SILVER)
    for u in (-0.68, -0.48, -0.3, 0.3, 0.48, 0.68):
        x, y = at(u)
        put(c, [(int(x), int(y))], RUNE)
    c.outline(OL)
    return c


def shaft(c, tail, tip, cols, width=0.9):
    """An arrow's shaft between two points on the rising diagonal, outlined against what is under it."""
    m = capsule(N, N, [tail, tip], width)
    c.fill(dilate(m) & ~m & c.mask, OL)
    paint(c, m, cols)


def head(c, x, y, size, cols):
    """An arrowhead with its point at (x, y), toward the top right."""
    m = polygon(N, N, [(x, y), (x - size * 1.25, y + size * 0.35), (x - size * 0.7, y + size * 0.7),
                       (x - size * 0.35, y + size * 1.25)])
    c.fill(dilate(m) & ~m & c.mask, OL)
    yy, xx = grid(N, N)
    upper = xx - x + yy - y < 0
    c.fill(m & upper, cols[0])
    c.fill(m & ~upper, cols[2])


def power_shot():
    """A heavy arrow bursting forward: a broad steel head, red fletching, a hot shock ring round its shaft, streaks
    behind."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    along, across = (xx - yy) * R2, (xx + yy - 32) * R2
    burst = [(255, 246, 200), (252, 196, 84), (232, 118, 40), (156, 50, 28)]
    # A shock ring seen at an angle, hot at its leading side; the shaft passes through it.
    center, r = 0.5, 11.4
    lead = (along - center) / (r * 0.44)
    hole = ((along - center) / (r * 0.44 - 1.9)) ** 2 + (across / (r - 2.8)) ** 2 <= 1
    ring = (lead ** 2 + (across / r) ** 2 <= 1) & ~hole
    c.fill(dilate(ring) & ~ring, OL)
    level = np.digitize(-lead, (-0.55, 0.0, 0.5))
    for i, col in enumerate(burst):
        c.fill(ring & (level == i), col)
    # Streaks of speed beside the shaft.
    for side in (-6.4, 6.4):
        streak = capsule(N, N, [tilted(16, 16, -13.5, side), tilted(16, 16, -7.5, side)], 0.6)
        c.fill(streak, burst[1])
    shaft(c, (6.0, 26.0), (24.0, 8.0), WOOD, 1.3)
    head(c, 30.6, 1.4, 9.0, [STEEL[0], STEEL[1], STEEL[3]])
    for s in (0, 3.2):
        for side in (-1, 1):
            p = tilted(5.2 + s, 26.8 - s, 0, 0)
            q = tilted(p[0], p[1], -3.6, side * 4.4)
            vane = polygon(N, N, [p, tilted(p[0], p[1], 3.0, 0), tilted(q[0], q[1], 2.6, 0), q])
            c.fill(vane, FLETCH[0] if side < 0 else FLETCH[2])
    c.outline(OL)
    return c


def arcane_arrow():
    """An arrow of light: a white-hot head and shaft in a blue-violet flame that streams back, sparks beside it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    along, across = (xx - yy) * R2, np.abs((xx + yy - 32) * R2)
    # The flame: a teardrop round the head whose tail breaks into three tongues.
    for k, col in ((1.0, ARCANE[4]), (0.74, ARCANE[3]), (0.46, ARCANE[2])):
        drop = ellipse(N, N, *tilted(16, 16, 7.5, 0), 8.4 * k, 8.4 * k)
        for dx, reach, w in ((0, -20, 4.6), (-5.4, -11, 3.0), (5.4, -11, 3.0)):
            a, b = tilted(16, 16, 7, dx * k), tilted(16, 16, 7 + (reach - 7) * (0.5 + 0.5 * k), dx * 1.1)
            drop |= capsule(N, N, [a, b], (w + 1.2) * k, 0.4)
        c.fill(drop, col)
    shaft(c, tilted(16, 16, -13, 0), tilted(16, 16, 10, 0), [ARCANE[0], ARCANE[0], ARCANE[1], ARCANE[1]], 0.9)
    head(c, 28.4, 3.6, 8.0, [ARCANE[0], ARCANE[0], ARCANE[1]])
    put(c, [(5, 13), (6, 13), (5, 12), (5, 14), (4, 13)], ARCANE[2])
    put(c, [(5, 13)], ARCANE[0])
    put(c, [(19, 27), (18, 27), (20, 27), (19, 26), (19, 28)], ARCANE[2])
    put(c, [(19, 27)], ARCANE[0])
    c.outline(OL)
    return c


def eagle_eye():
    """Eagle eye (passive, more shooting range): a golden raptor's eye under a heavy feathered brow, the dark stripe
    behind it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    feathers = [(196, 150, 96), (150, 104, 62), (108, 72, 44), (70, 44, 30)]
    lid = polygon(N, N, [(1, 15), (7, 9), (16, 7), (25, 11), (31, 19), (24, 25), (14, 27), (6, 23)])
    paint(c, lid, feathers)
    socket = polygon(N, N, [(3, 16), (9, 12), (17, 11), (24, 14), (28, 19), (21, 23), (13, 24), (7, 21)])
    c.fill(socket, OL)
    eye = ellipse(N, N, 15.5, 17.0, 6.4, 6.0) & socket
    d = np.sqrt((xx - 15.5) ** 2 + (yy - 17) ** 2)
    c.fill(eye, IRIS[1])
    c.fill(eye & (d > 5.0), IRIS[2])
    c.fill(eye & (d > 4.0) & (xx + yy > 34), IRIS[2])
    c.fill(eye & (d > 5.0) & (xx + yy > 34), IRIS[3])
    c.fill(eye & (d < 4.2) & (xx + yy < 31), IRIS[0])
    c.fill(d <= 2.7, (24, 14, 20))
    put(c, [(13, 14), (14, 14), (13, 15)], (255, 255, 255))
    brow = polygon(N, N, [(0, 10), (3, 4), (6, 6), (9, 2), (12, 5), (17, 3), (25, 7), (31, 17), (23, 13),
                          (14, 11), (5, 12)])
    c.fill(dilate(brow) & ~brow & c.mask, OL)
    paint(c, brow, [(246, 232, 204), (212, 188, 150), (160, 130, 98), (104, 78, 60)])
    for x0 in (8, 14, 20, 26):                    # the feathers' parting lines, swept back
        for t in range(5):
            x, y = x0 + t // 2, 6 + (x0 > 20) * 2 + t
            if brow[y, x] and brow[min(y + 1, N - 1), x]:
                c.fill_px(x, y, (128, 98, 74))
    c.outline(OL)
    return c


def class_icon_archer():
    """16x16: the archer's roundel, the warrior's steel ring round a dark green disc: a drawn bow with its arrow."""
    c = Canvas(16, 16)
    yy, xx = grid(16, 16)
    d = np.sqrt((xx - 7.5) ** 2 + (yy - 7.5) ** 2)
    c.fill(d <= 7.6, OUT)
    c.fill(d <= 6.6, M[3])
    c.fill((d <= 6.6) & (xx + yy < 14), M[4])
    c.fill(d <= 5.5, (34, 66, 34))
    c.fill((d <= 5.5) & (xx + yy < 13), (52, 92, 46))
    # The bow, its back to the right, the string drawn to the arrow's nock.
    put(c, [(7, 3), (8, 3), (9, 4), (10, 5)], GOLD[0])
    put(c, [(10, 6), (10, 7), (10, 8), (10, 9)], GOLD[1])
    put(c, [(9, 10), (8, 11), (7, 11)], GOLD[2])
    put(c, [(6, 4), (5, 5), (4, 6), (4, 8), (5, 9), (6, 10)], (190, 184, 170))
    put(c, [(x, 7) for x in range(3, 11)], (226, 224, 230))
    put(c, [(11, 7), (12, 7)], (250, 250, 255))
    put(c, [(11, 6), (11, 8)], (150, 148, 160))
    return c


ITEMS = {"short_bow": short_bow, "rune_bow": rune_bow}
SKILLS = {"power_shot": power_shot, "arcane_arrow": arcane_arrow, "eagle_eye": eagle_eye}
