"""Plan 07 M1 icons: the archer's and the arcane archer's new skills, their 10x10 effects and the arcane archer's 16x16
class roundel."""
import math

import numpy as np

from icons import DARK_LEATHER, LEATHER, LINEN, N, OL, STEEL, WOOD, paint, put
from icons_p06m5 import ARCANE, DUSKWOOD, FLETCH, R2, RUNE, SILVER, bow, tilted
from icons_p06m6 import over
from kit import M, OUT
from kit_m2 import glyph_canvas
from pix import Canvas, capsule, dilate, ellipse, grid, polygon

BLOOD = [(250, 110, 92), (214, 44, 40), (150, 22, 30), (92, 12, 24)]
ICE = [(255, 255, 255), (204, 240, 255), (128, 200, 236), (62, 128, 186), (30, 72, 124)]
ZEAL = [(255, 244, 190), (255, 200, 84), (240, 128, 36), (178, 62, 24)]
GRASS = [(150, 172, 84), (106, 132, 60), (70, 92, 46)]
WING = [(255, 255, 255), (226, 234, 244), (168, 184, 208), (110, 126, 156)]
MIND = [(196, 232, 255), (112, 172, 240), (58, 104, 196), (32, 58, 128)]


def arrow(c, tail, tip, shaft=WOOD, steel=(STEEL[0], STEEL[1], STEEL[3]), feathers=(FLETCH[0], FLETCH[2]), size=6.0, width=0.8,
          vane=3.2):
    """A whole arrow between two points, any way across the square, outlined against what is under it."""
    (ax, ay), (bx, by) = tail, tip
    length = math.hypot(bx - ax, by - ay)
    fx, fy = (bx - ax) / length, (by - ay) / length
    at = lambda t, s: (ax + fx * t - fy * s, ay + fy * t + fx * s)
    line = capsule(N, N, [tail, at(length - size * 0.6, 0)], width)
    over(c, line)
    paint(c, line, shaft)
    for start in (0.0, vane * 0.9):
        for side in (-1, 1):
            fin = polygon(N, N, [at(start + vane * 0.8, 0), at(start - vane * 0.3, side * vane), at(start + vane * 0.4, side * vane), at(start + vane * 1.5, 0)])
            over(c, fin)
            c.fill(fin, feathers[side > 0])
    left = polygon(N, N, [at(length, 0), at(length - size, -size * 0.55), at(length - size * 0.72, 0)])
    right = polygon(N, N, [at(length, 0), at(length - size, size * 0.55), at(length - size * 0.72, 0)])
    over(c, left | right)
    c.fill(right, steel[2])
    c.fill(left, steel[0])
    c.fill(left & right, steel[1])


def boot(c, x, y, cols=LEATHER, sole=DARK_LEATHER):
    """A tall boot seen from the side, its toe to the right; (x, y) is the middle of its sole."""
    leg = polygon(N, N, [(x - 8, y - 20), (x + 1, y - 20), (x + 1.4, y - 9), (x + 6, y - 7), (x + 9.4, y - 4), (x + 9.4, y - 1),
                         (x - 8, y - 1), (x - 7, y - 10)])
    over(c, leg)
    paint(c, leg, cols)
    base = polygon(N, N, [(x - 8, y - 1), (x + 10, y - 1), (x + 10, y + 1), (x - 8, y + 1)])
    c.fill(base, sole[1])
    cuff = polygon(N, N, [(x - 9, y - 22), (x + 2, y - 22), (x + 2, y - 18), (x - 9, y - 18)])
    over(c, cuff)
    paint(c, cuff, sole)
    return leg


def hobbling_shot():
    """An arrow through the ankle of a boot, blood round the shaft."""
    c = Canvas(N, N)
    boot(c, 13, 29)
    arrow(c, (28.5, 8.5), (3.0, 27.0), size=6.5, width=0.9)
    put(c, [(13, 21), (14, 21), (12, 21), (13, 22), (14, 22), (13, 23), (14, 24), (14, 26)], BLOOD[1])
    put(c, [(12, 20), (13, 20)], BLOOD[0])
    c.outline(OL)
    return c


def hunters_zeal():
    """Three arrows let go almost at once, a hot glow behind each: the archer shoots faster."""
    c = Canvas(N, N)
    for shift, side in ((-3.5, -9.0), (2.5, 0.0), (-3.5, 9.0)):
        for wide, far, color in ((4.2, 13, ZEAL[3]), (3.0, 11, ZEAL[2]), (1.8, 8.5, ZEAL[1])):
            c.fill(capsule(N, N, [tilted(16, 16, shift + 11, side), tilted(16, 16, shift - far, side)], wide, 0.3), color)
    for shift, side in ((-3.5, -9.0), (-3.5, 9.0), (2.5, 0.0)):
        arrow(c, tilted(16, 16, shift - 10, side), tilted(16, 16, shift + 14, side), size=7.0, vane=2.6)
    c.outline(OL)
    return c


def serrated_arrow():
    """A broad arrowhead close up, its edges cut into barbs, blood dripping from them."""
    c = Canvas(N, N)
    stem = capsule(N, N, [tilted(16, 16, -20, 0), tilted(16, 16, -4, 0)], 1.7)
    paint(c, stem, WOOD)
    bind = capsule(N, N, [tilted(16, 16, -9.5, 0), tilted(16, 16, -6, 0)], 2.4)
    over(c, bind)
    paint(c, bind, LINEN)
    half = [(19.5, 0.0), (11.0, 4.4), (11.4, 2.8), (4.0, 7.4), (4.6, 5.2), (-3.0, 10.4), (-2.2, 7.0), (-9.6, 11.8), (-5.6, 3.6), (-7.0, 0.0)]
    for side in (-1, 1):
        blade = polygon(N, N, [tilted(16, 16, along, across * side) for along, across in half])
        over(c, blade)
        c.fill(blade, STEEL[1] if side < 0 else STEEL[3])
        inner = polygon(N, N, [tilted(16, 16, along - 1.5, across * side * 0.45) for along, across in half])
        c.fill(inner & blade, STEEL[0] if side < 0 else STEEL[2])
    ridge = capsule(N, N, [tilted(16, 16, -6, 0), tilted(16, 16, 16, 0)], 0.6)
    c.fill(ridge, STEEL[0])
    for x, top, low in ((17, 24, 28), (22, 18, 23), (12, 10, 13), (26, 12, 15)):   # the drops under the barbs
        drop = capsule(N, N, [(x + 0.5, top), (x + 0.5, low)], 0.5, 1.5)
        over(c, drop)
        paint(c, drop, BLOOD[:3])
    c.outline(OL)
    return c


def rain_of_arrows():
    """Arrows coming down steeply on a circle of ground."""
    c = Canvas(N, N)
    ground = ellipse(N, N, 16, 25.5, 14.5, 5.6)
    c.fill(ground, GRASS[2])
    c.fill(ellipse(N, N, 16, 25, 12.6, 4.4), GRASS[1])
    c.fill(ellipse(N, N, 14, 24.4, 7.4, 2.4), GRASS[0])
    for x, y in ((4.5, 21.5), (20.5, 21.0), (12.5, 27.0), (28.0, 24.5)):
        arrow(c, (x - 4.6, y - 17.5), (x, y), size=4.8, width=0.7, vane=2.2, feathers=(LINEN[0], FLETCH[1]))
    put(c, [(2, 23), (7, 23), (10, 28), (16, 28), (18, 23), (23, 22), (25, 26)], (196, 176, 128))
    c.outline(OL)
    return c


def light_step():
    """A soft boot with a white wing at its heel, off the ground."""
    c = Canvas(N, N)
    leg = boot(c, 19, 26, cols=[(176, 132, 84), (140, 98, 60), (104, 70, 42)])
    c.fill(leg & capsule(N, N, [(12, 16), (21, 18)], 0.6), LEATHER[2])
    for k, (tip, root, wide) in enumerate((((1, 5), (14, 17), 2.7), ((0.5, 11), (14, 19), 2.5), ((2.5, 17), (14, 21), 2.2), ((6, 22), (14, 22), 1.8))):
        feather = capsule(N, N, [root, tip], wide, 0.9)
        over(c, feather)
        paint(c, feather, WING[k // 2:k // 2 + 3])
    put(c, [(12, 30), (13, 30), (14, 30), (18, 31), (19, 31), (20, 31), (21, 31), (25, 30), (26, 30)], WING[2])
    c.outline(OL)
    return c


def frost_arrow():
    """An arrow of ice that trails frost, a snow crystal beside it."""
    c = Canvas(N, N)
    for along, side, length, wide in ((-2, -4.6, 13, 2.0), (-1, 4.6, 12, 2.0), (3, 0, 17, 3.2)):   # the frost it trails, in splinters
        shard = polygon(N, N, [tilted(15, 17, along + 5, side), tilted(15, 17, along, side - wide), tilted(15, 17, along - length, side * 1.5),
                               tilted(15, 17, along, side + wide)])
        c.fill(shard, ICE[4])
        c.fill(shard & polygon(N, N, [tilted(15, 17, along + 5, side), tilted(15, 17, along, side - wide), tilted(15, 17, along - length, side * 1.5)]), ICE[3])
    line = capsule(N, N, [tilted(16, 16, -17, 0), tilted(16, 16, 12, 0)], 0.9)
    over(c, line)
    paint(c, line, ICE[:3])
    left = polygon(N, N, [tilted(16, 16, 21, 0), tilted(16, 16, 6, -7), tilted(16, 16, 9.5, 0)])
    right = polygon(N, N, [tilted(16, 16, 21, 0), tilted(16, 16, 6, 7), tilted(16, 16, 9.5, 0)])
    over(c, left | right)
    c.fill(right, ICE[2])
    c.fill(left, ICE[1])
    c.fill(polygon(N, N, [tilted(16, 16, 19, -0.4), tilted(16, 16, 9, -4.6), tilted(16, 16, 10.5, -0.6)]), ICE[0])
    for x, y in ((6, 7), (25, 24)):   # snow crystals
        put(c, [(x - 3, y), (x - 2, y), (x - 1, y), (x + 1, y), (x + 2, y), (x + 3, y), (x, y - 3), (x, y - 2), (x, y - 1), (x, y + 1), (x, y + 2),
                (x, y + 3)], ICE[1])
        put(c, [(x - 2, y - 2), (x + 2, y - 2), (x - 2, y + 2), (x + 2, y + 2), (x - 1, y - 1), (x + 1, y + 1), (x - 1, y + 1), (x + 1, y - 1)], ICE[2])
        put(c, [(x, y)], ICE[0])
    c.outline(OL)
    return c


def bursting_arrow():
    """An arrow of light in the middle of its burst: a violet ring torn open by blades of light."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 16, yy - 16)
    c.fill(d < 14.2, ARCANE[4])
    c.fill(d < 12.6, ARCANE[3])
    c.fill(d < 10.4, ARCANE[4])
    for k in range(12):
        angle = k * math.pi / 6 + 0.13
        long = 16.4 if k % 2 == 0 else 12.2
        point = lambda r, turn: (16 + r * math.cos(angle + turn), 16 + r * math.sin(angle + turn))
        c.fill(polygon(N, N, [point(long, 0), point(5.6, 0.36), point(5.6, -0.36)]), ARCANE[2])
        c.fill(polygon(N, N, [point(long - 3.4, 0), point(5.0, 0.2), point(5.0, -0.2)]), ARCANE[1])
    c.fill(d < 6.4, ARCANE[1])
    c.fill(d < 4.6, ARCANE[0])
    arrow(c, (2.0, 30.0), (24.5, 7.5), shaft=ARCANE[:3], steel=(ARCANE[0], ARCANE[0], ARCANE[1]), feathers=(ARCANE[1], ARCANE[2]), size=8.5, width=1.0)
    c.outline(OL)
    return c


def enchanted_arrows():
    """A quiver whose arrows glow: the heads up, violet light round them."""
    c = Canvas(N, N)
    tips = ((9.5, 4.5), (17.5, 2.5), (25.0, 7.0))
    for x, y in tips:
        c.fill(ellipse(N, N, x, y + 3, 5.4, 6.4), ARCANE[4])
        c.fill(ellipse(N, N, x, y + 3, 4.2, 5.2), ARCANE[3])
    for (x, y), root in zip(tips, ((12, 18), (15.5, 18), (19, 19))):
        line = capsule(N, N, [root, (x, y + 4)], 0.8)
        over(c, line)
        paint(c, line, WOOD)
        tip = polygon(N, N, [(x, y - 3), (x + 3.4, y + 4.4), (x, y + 2.8), (x - 3.4, y + 4.4)])
        over(c, tip)
        c.fill(tip, ARCANE[1])
        c.fill(tip & (grid(N, N)[1] < x), ARCANE[0])
    case = polygon(N, N, [(8.0, 15.5), (22.0, 18.0), (17.5, 31.0), (6.0, 29.0)])
    over(c, case)
    paint(c, case, LEATHER)
    rim = capsule(N, N, [(8.4, 16.4), (21.4, 18.8)], 1.5)
    over(c, rim)
    paint(c, rim, SILVER[:3])
    band = capsule(N, N, [(7.4, 25.0), (18.8, 27.0)], 0.9)
    c.fill(band & case, DARK_LEATHER[1])
    put(c, [(12, 21), (13, 22), (12, 23), (11, 22)], RUNE)
    put(c, [(28, 14), (4, 12), (29, 2)], ARCANE[1])
    c.outline(OL)
    return c


def arcane_string():
    """The magic bow's string, plucked: it shines and rings to both sides, light gathers at its middle."""
    c = Canvas(N, N)
    at = bow(c, DUSKWOOD, 19.5, 14.0, 3.6, SILVER, ARCANE[2], 9.5, 9.5, width=2.0)
    (ax, ay), (bx, by) = at(-0.95), at(0.95)

    def string(bend, width):
        """The string bent aside by some pixels at its middle, toward the bottom right."""
        mx, my = (ax + bx) / 2 + 2 * bend * R2, (ay + by) / 2 + 2 * bend * R2
        return capsule(N, N, [((1 - t) ** 2 * ax + 2 * t * (1 - t) * mx + t * t * bx, (1 - t) ** 2 * ay + 2 * t * (1 - t) * my + t * t * by)
                              for t in np.linspace(0, 1, 15)], width)
    for bend, color in ((-3.4, ARCANE[3]), (6.4, ARCANE[3]), (3.4, ARCANE[2])):
        c.fill(string(bend, 0.5) & (~c.mask), color)
    line = string(0, 0.8)
    over(c, line)
    c.fill(line, ARCANE[0])
    x, y = (ax + bx) / 2, (ay + by) / 2
    yy, xx = grid(N, N)
    star = np.sqrt(np.abs(xx - x)) + np.sqrt(np.abs(yy - y))
    for size, color in ((2.9, ARCANE[3]), (2.6, ARCANE[1]), (2.0, ARCANE[0])):
        c.fill(star < size, color)
    c.outline(OL)
    return c


def clear_mind():
    """A calm face in profile with its eye closed, a star of light where its thoughts are and still rings round the head."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    d = np.hypot(xx - 13.5, yy - 12.5)
    for r, color in ((15.2, MIND[2]), (12.6, MIND[1])):
        c.fill((d < r) & (d > r - 1.2) & (yy < 19 - (15.2 - r)), color)
    head = ellipse(N, N, 13, 13, 8.8, 8.8)
    face = polygon(N, N, [(12, 5), (20.4, 8.4), (21.4, 11.6), (20.8, 13.4), (24.6, 18.0), (22.0, 18.9), (22.8, 20.4), (21.8, 21.4), (22.6, 22.6),
                          (21.2, 25.6), (16.4, 25.4), (16.4, 27.6), (23, 31), (2, 31), (7.4, 26.4), (7.6, 20)])
    shape = head | face
    c.fill(dilate(shape) & ~shape & c.mask, OL)
    paint(c, shape, MIND, (0.3, 0.68, 0.9))
    put(c, [(17, 15), (18, 16), (19, 16), (20, 15)], OL)   # the closed eye
    put(c, [(17, 12), (18, 11), (19, 11), (20, 12)], MIND[3])
    put(c, [(20, 21), (21, 21)], MIND[3])
    put(c, [(12, 17), (13, 17), (12, 18), (13, 19)], MIND[3])   # the ear
    star = np.sqrt(np.abs(xx - 11.5)) + np.sqrt(np.abs(yy - 10.5))
    for size, color in ((3.0, MIND[3]), (2.6, MIND[0]), (2.0, (255, 255, 255))):
        c.fill(star < size, color)
    c.outline(OL)
    return c


def class_icon_arcane_archer():
    """16x16: the arcane archer's roundel: the archer's drawn bow on a violet disc, its arrow a streak of light."""
    c = Canvas(16, 16)
    yy, xx = grid(16, 16)
    d = np.sqrt((xx - 7.5) ** 2 + (yy - 7.5) ** 2)
    c.fill(d <= 7.6, OUT)
    c.fill(d <= 6.6, M[3])
    c.fill((d <= 6.6) & (xx + yy < 14), M[4])
    c.fill(d <= 5.5, (58, 36, 112))
    c.fill((d <= 5.5) & (xx + yy < 13), (84, 54, 152))
    put(c, [(7, 3), (8, 3), (9, 4), (10, 5)], SILVER[0])
    put(c, [(10, 6), (10, 7), (10, 8), (10, 9)], SILVER[1])
    put(c, [(9, 10), (8, 11), (7, 11)], SILVER[2])
    put(c, [(6, 4), (5, 5), (4, 6), (4, 8), (5, 9), (6, 10)], ARCANE[2])
    put(c, [(x, y) for x in range(5, 10) for y in (6, 8)], ARCANE[3])
    put(c, [(x, 7) for x in range(3, 13)], ARCANE[0])
    put(c, [(11, 6), (11, 8)], ARCANE[1])
    return c


EFFECTS = {
    # Bleeding: a big red drop and a small one.
    "bleeding": ("""
..oo......
..oLo.....
.oLRo.....
.oLRRo.oo.
oLRRRo.oRo
oLRRRooLRo
oLRRRooRRo
oRRRro.oo.
.orro.....
..oo......
""", {"o": OUT, "L": BLOOD[0], "R": BLOOD[1], "r": BLOOD[2]}),
    # Hobbled: a boot, a red arrow down beside it.
    "hobbled": ("""
.oooo.....
oLLBBo.oo.
.oLBo.oRRo
.oLBo.oRRo
.oLBooRRRR
.oLBBooRRo
oLLBBBBoo.
oLBBBBBBo.
oddddddddo
.oooooooo.
""", {"o": OUT, "L": LEATHER[0], "B": LEATHER[1], "d": (44, 26, 20), "R": (236, 70, 52)}),
    # Chilled: a snow crystal.
    "chilled": ("""
...oWWo...
oo.oWWo.oo
oWooWWooWo
.oWoWWoWo.
oooWWWWooo
WWWWWWWWWW
oooWWWWooo
.oIoIIoIo.
oIooIIooIo
oo.oIIo.oo
""", {"o": OUT, "W": ICE[1], "I": ICE[2]}),
    # Hunter's zeal: two arrowheads one after another, hot.
    "hunters_zeal_fx": ("""
....oo....
...oWYo...
..oWYYYo..
.oWYYYYYo.
oYYoooYYYo
ooooRRoooo
..oRRRRo..
.oRRRRRRo.
oRRoooorRo
.oo....oo.
""", {"o": OUT, "W": ZEAL[0], "Y": ZEAL[1], "R": ZEAL[2], "r": ZEAL[3]}),
    # Enchanted arrows: a glowing violet arrow.
    "enchanted_arrows_fx": ("""
...ooooooo
..oLWWWWWo
...ooWWWWo
....oVWWWo
...oVWoWWo
oooVWooWLo
oLVWo.oLLo
oVLo...oLo
oLVVo...o.
.oooo.....
""", {"o": OUT, "W": ARCANE[0], "L": ARCANE[1], "V": ARCANE[2]}),
}


def effect_icon(key):
    art, palette = EFFECTS[key]
    return glyph_canvas(art, palette, 10, 10)


SKILLS = {"hobbling_shot": hobbling_shot, "hunters_zeal": hunters_zeal, "serrated_arrow": serrated_arrow, "rain_of_arrows": rain_of_arrows,
          "light_step": light_step, "frost_arrow": frost_arrow, "bursting_arrow": bursting_arrow, "enchanted_arrows": enchanted_arrows,
          "arcane_string": arcane_string, "clear_mind": clear_mind}
