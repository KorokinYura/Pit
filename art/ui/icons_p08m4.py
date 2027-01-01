"""Plan 08 M4 icons: the key to the pack leader's den and what the old forest's beasts leave."""
import numpy as np

from icons import N, OL, paint, put
from pix import Canvas, blocky_noise, capsule, dilate, edge, ellipse, grid, polygon, rng

MEAT = [(226, 112, 98), (184, 62, 58), (138, 36, 42), (88, 22, 32)]
FAT = [(250, 222, 196), (226, 184, 156)]
BONE = [(250, 242, 220), (222, 206, 172), (172, 150, 118), (112, 92, 74)]
CORD = [(222, 190, 128), (168, 130, 78), (112, 82, 50)]
CLAW = [(150, 146, 158), (92, 88, 102), (56, 52, 66), (30, 28, 40)]
DARK_FUR = [(132, 126, 142), (94, 88, 106), (64, 60, 76), (42, 38, 52)]
SILK = [(255, 255, 250), (224, 228, 232), (178, 186, 198), (126, 134, 152)]
WOOD = [(176, 128, 82), (132, 90, 56), (92, 60, 38), (60, 38, 26)]
BEAR = [(176, 122, 76), (130, 84, 50), (92, 58, 36), (62, 38, 26)]


def over(c, mask):
    """A dark line round a part where it lies on what is drawn already."""
    c.fill(dilate(mask) & c.mask & ~mask, OL)


def wolf_lure():
    """Bait for a wolf: a dripping cut of raw meat on a bone, hung on a cord."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    bone = capsule(N, N, [(20, 12), (26, 6)], 1.7) | ellipse(N, N, 25.4, 4.4, 2.3, 2.1) | ellipse(N, N, 28, 7.2, 2.1, 2.3)
    paint(c, bone, BONE)
    meat = polygon(N, N, [(5, 16), (9, 11), (15, 9), (21, 10), (24, 14), (23, 20), (19, 25), (13, 28), (7, 26), (4, 21)])
    over(c, meat)
    paint(c, meat, MEAT)
    rim = edge(meat, -1, -1) | edge(meat, -1, 0) | (edge(meat, 0, -1))
    c.fill(rim, FAT[1])
    c.fill(rim & (xx + yy < 27), FAT[0])
    for line in ([(9, 20), (13, 17), (18, 17)], [(11, 24), (15, 21), (19, 20)], [(12, 14), (15, 12.6)]):
        c.fill(capsule(N, N, line, .55) & meat, FAT[1])
    wrap = meat & (np.abs(xx - yy + 5.5) <= 1.1)
    c.fill(wrap, CORD[1])
    c.fill(wrap & ((xx + yy).astype(int) % 4 < 2), CORD[0])
    c.fill(meat & (np.abs(xx - yy + 3.8) < .7), MEAT[3])
    knot = ellipse(N, N, 10.4, 11.6, 2.2, 2.0)
    over(c, knot)
    paint(c, knot, CORD + [CORD[2]])
    c.fill(capsule(N, N, [(9.5, 10), (7, 6), (9, 2.5), (12.5, 3.2), (11.6, 8.4)], .8), CORD[1])
    c.fill(capsule(N, N, [(8.4, 7), (8, 5)], .5), CORD[0])
    put(c, [(18, 27), (18, 28), (18, 30)], MEAT[1])
    c.outline(OL)
    return c


def leaders_claw():
    """The pack leader's claw: black and hooked, its point at the lower left, torn off with a tuft of dark violet fur."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    claw = polygon(N, N, [(25, 13), (21, 17.5), (17, 19.5), (13, 21), (9, 24), (4.5, 30), (3.6, 23), (6, 16.5), (10.5, 11.5), (16, 8.5), (21, 7)])
    paint(c, claw, CLAW)
    upper = edge(claw, -1, -1) | edge(claw, 0, -1)
    c.fill(upper, CLAW[0])
    c.fill(capsule(N, N, [(7.4, 18), (11, 13.6), (16, 11)], .7) & claw, (214, 210, 220))
    fur = ellipse(N, N, 24, 9.4, 5.2, 6.0) | polygon(N, N, [(20, 3), (23, 5), (24, 1), (27, 4), (30.4, 3), (29.4, 7.4), (31, 11), (28.6, 13), (28, 18), (25, 15), (22, 19), (20.6, 14.6), (17.4, 15), (19.4, 10), (17, 6), (20, 7)])
    over(c, fur)
    paint(c, fur, DARK_FUR)
    ix, iy = np.mgrid[0:N, 0:N][1], np.mgrid[0:N, 0:N][0]
    c.fill(fur & ((ix * 2 + iy) % 5 == 0) & (ix + iy < 34), DARK_FUR[0])
    c.fill(fur & ((ix * 2 + iy) % 5 == 2) & (ix + iy >= 32), DARK_FUR[3])
    put(c, [(18, 15), (19, 16), (20, 16)], MEAT[1])
    c.outline(OL)
    return c


def spider_silk():
    """A skein of pale spider silk wound on a stick, a loose thread hanging from it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    stick = capsule(N, N, [(4.5, 27.5), (27.5, 4.5)], 1.6)
    paint(c, stick, WOOD)
    along, side = xx - yy, xx + yy - N          # the stick runs along x - y
    wound = (np.abs(along) < 14.5) & (np.abs(side) < 11.5 - (along / 14.5) ** 2 * 5.5)
    over(c, wound)
    c.fill(wound, SILK[1])
    c.fill(wound & (side > 2.5), SILK[2])
    c.fill(wound & (side > 7), SILK[3])
    c.fill(wound & (side < -4.5), SILK[0])
    ix, iy = np.mgrid[0:N, 0:N][1], np.mgrid[0:N, 0:N][0]
    turn = (ix - iy + (ix + iy) // 5) % 4 == 0
    c.fill(wound & turn & (side < 2.5), SILK[2])
    c.fill(wound & turn & (side >= 2.5), SILK[3])
    c.fill(capsule(N, N, [(6, 13), (13, 12), (21, 17), (23, 21)], .55) & wound, SILK[0])
    c.fill(capsule(N, N, [(22.5, 20.5), (26.5, 22), (26, 26), (29, 29)], .55), SILK[1])
    c.outline(OL)
    return c


def bear_hide():
    """A bear's hide spread out: broad and brown, round ears on its head, four wide paws with pale claws."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    half = [(16, 2), (19, 3), (20, 6), (21, 9), (26, 7), (30, 9), (30, 13), (26, 14), (25, 18), (27, 22), (30, 24), (29, 28), (24, 28), (21, 26), (16, 28)]
    hide = polygon(N, N, half + [(32 - x, y) for x, y in reversed(half)]) | ellipse(N, N, 12, 4, 2.3, 2.3) | ellipse(N, N, 20, 4, 2.3, 2.3)
    hide |= hide[:, ::-1]
    r = rng("bear_hide")
    hide |= dilate(hide) & (r.random((N, N)) < .22) & (yy > 12) & (yy < 29)
    paint(c, hide, BEAR)
    n = blocky_noise(N, N, rng("bear_hide", 1), cells=(2, 1), weights=(.5, .5))
    c.fill(hide & ((xx + 2 * yy) % 5 == 0) & (n > .45), BEAR[2])
    c.fill(hide & ((xx + 2 * yy) % 5 == 2) & (n < .35), BEAR[0])
    back = hide & (np.abs(xx - 15.5) <= 3) & (yy > 9) & (yy < 27)
    c.fill(back & (n > .35), BEAR[2])
    c.fill(back & (np.abs(xx - 15.5) <= 1) & (n > .5), BEAR[3])
    c.fill(ellipse(N, N, 16, 8.2, 2.6, 1.8) & hide, (206, 160, 112))
    put(c, [(13, 5), (18, 5), (15, 8), (16, 8)], OL)
    put(c, [(12, 3), (19, 3)], BEAR[3])
    for x, y in ((1, 9), (1, 11), (2, 13), (2, 27), (4, 28), (6, 28)):
        put(c, [(x, y), (31 - x, y)], BONE[0])
    c.outline(OL)
    return c


ITEMS = {"wolf_lure": wolf_lure, "leaders_claw": leaders_claw, "spider_silk": spider_silk, "bear_hide": bear_hide}
