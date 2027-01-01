"""Plan 07 M3 icons: the Cleric's seven new skills and the 10x10 effects of Renewal and the two blessings."""
import math

import numpy as np

from icons import DARK_LEATHER, GOLDM, N, OL, STEEL, WOOD, paint, put
from icons_p06m5 import tilted
from icons_p06m6 import over
from icons_p06m7 import LIFE, LIGHT, SKIN
from icons_p07m2 import SAPPHIRE, rays
from kit import OUT
from kit_m2 import glyph_canvas
from pix import Canvas, capsule, ellipse, grid, polygon

GHOST = [(255, 255, 255), (222, 232, 244), (164, 182, 212), (104, 118, 160)]


def cross(c, cx, cy, half, arm):
    """The healer's cross of green light, as on Heal."""
    yy, xx = grid(N, N)
    x, y = np.abs(xx - cx), np.abs(yy - cy)
    shape = lambda h, a: ((x <= a) & (y <= h)) | ((y <= a) & (x <= h))
    over(c, shape(half, arm))
    c.fill(shape(half, arm), LIFE[2])
    c.fill(shape(half, arm) & (xx + yy > cx + cy + half * .55), LIFE[3])
    c.fill(shape(half - 1, arm - 1) & (xx + yy < cx + cy + half * .3), LIFE[1])
    if arm > 2:
        c.fill(shape(half - 3, arm - 2), LIFE[0])


def arc(cx, cy, r, first, last, wide, tip=None):
    """A bent stroke from `first` to `last` degrees (0 right, 90 up)."""
    turn = np.radians(np.linspace(first, last, 14))
    return capsule(N, N, [(cx + r * math.cos(a), cy - r * math.sin(a)) for a in turn], wide, tip or wide)


def halo(c, x, y, r):
    """Green light behind a sign, darker than the sign."""
    c.fill(ellipse(N, N, x, y, r, r), (22, 62, 46))
    c.fill(ellipse(N, N, x, y, r - 2, r - 2), (28, 84, 54))


def renewal():
    """Healing that comes round again and again: two green arrows that chase each other round a cross."""
    c = Canvas(N, N)
    for start in (62, 242):
        body = arc(16, 16, 11.6, start, start - 112, 1.0, 2.2)
        a = math.radians(start - 118)
        x, y = 16 + 11.6 * math.cos(a), 16 - 11.6 * math.sin(a)
        ahead, out = (math.sin(a), math.cos(a)), (math.cos(a), -math.sin(a))
        at = lambda f, o: (x + ahead[0] * f + out[0] * o, y + ahead[1] * f + out[1] * o)
        arrow = body | polygon(N, N, [at(7.4, -1.2), at(-.6, 5.6), at(-.6, -5.6)])
        over(c, arrow)
        paint(c, arrow, LIFE)
    cross(c, 16, 16, 6, 2)
    c.outline(OL)
    return c


def group_heal():
    """Three people under one great cross, its light on their heads and shoulders."""
    c = Canvas(N, N)
    halo(c, 16, 10.5, 12)
    for x, y, size in ((6.4, 23, .84), (25.6, 23, .84), (16, 24.4, 1.0)):
        body = polygon(N, N, [(x - 6.6 * size, 33), (x - 5.4 * size, y + 4.6 * size), (x - 2, y + 2.6 * size), (x + 2, y + 2.6 * size), (x + 5.4 * size, y + 4.6 * size), (x + 6.6 * size, 33)])
        head = ellipse(N, N, x, y - .6, 3.4 * size, 3.7 * size)
        for part in (body, head):
            over(c, part)
            paint(c, part, GHOST[1:] if size < 1 else GHOST)
    cross(c, 16, 9, 8, 2)
    c.outline(OL)
    return c


def drop(cx, cy, r):
    return ellipse(N, N, cx, cy, r, r) | polygon(N, N, [(cx - r * .94, cy - r * .36), (cx, cy - r * 2.3), (cx + r * .94, cy - r * .36)])


def mana_transfer():
    """A hand that lets its blue light go: the stream bends up out of the palm and gathers in a great drop."""
    c = Canvas(N, N)
    palm = polygon(N, N, [(1, 24), (5, 22.5), (13, 25), (18, 23), (19.5, 25), (12, 31), (3, 31)])
    thumb = capsule(N, N, [(5, 26), (3.4, 20.4)], 1.8, 1.3)
    for part in (palm, thumb):
        over(c, part)
        paint(c, part, SKIN)
    way = [(10, 24), (7.4, 19), (7.6, 13), (11, 8), (16, 5.6)]
    for wide, color in ((3.0, SAPPHIRE[3]), (2.1, SAPPHIRE[2]), (1.1, SAPPHIRE[1])):
        c.fill(capsule(N, N, way, wide, wide * .55), color)
    body = drop(22, 17, 7.2)
    over(c, body)
    c.fill(body, SAPPHIRE[2])
    c.fill(body & ~ellipse(N, N, 20.6, 15, 7.4, 8.4), SAPPHIRE[3])
    c.fill(drop(20.8, 17, 4.6) & body, SAPPHIRE[1])
    c.fill(ellipse(N, N, 19, 16.4, 1.5, 2.6), SAPPHIRE[0])
    c.outline(OL)
    put(c, [(27, 6), (12, 14), (29, 27), (24, 29)], SAPPHIRE[1])
    return c


def glory(c, x, y):
    """The blessings' gold light behind their sign."""
    rays(c, x, y, 12, 8, 18, .17, LIGHT[3], .13)
    c.fill(ellipse(N, N, x, y, 12.4, 12.4), LIGHT[3])
    c.fill(ellipse(N, N, x, y, 10.8, 10.8), LIGHT[2])
    c.fill(ellipse(N, N, x, y, 8, 8), LIGHT[1])


def war_blessing():
    """A sword point up in a sun of gold light."""
    c = Canvas(N, N)
    glory(c, 16, 14)
    blade = polygon(N, N, [(16, .6), (19.2, 5), (19.2, 21), (12.8, 21), (12.8, 5)])
    over(c, blade)
    c.fill(blade, STEEL[1])
    yy, xx = grid(N, N)
    c.fill(blade & (xx > 16), STEEL[3])
    c.fill(blade & (np.abs(xx - 16) < 1), STEEL[0])
    guard = capsule(N, N, [(8.6, 20.4), (16, 22.4), (23.4, 20.4)], 1.7)
    grip = capsule(N, N, [(16, 24), (16, 28)], 1.6)
    knob = ellipse(N, N, 16, 29.4, 2.2, 1.9)
    for part, colors in ((grip, DARK_LEATHER), (guard, GOLDM), (knob, GOLDM)):
        over(c, part)
        paint(c, part, colors)
    c.outline(OL)
    return c


def guard_blessing():
    """A shield with a cross in the same sun of gold light."""
    c = Canvas(N, N)
    glory(c, 16, 15)
    shape = lambda k: polygon(N, N, [(16 + (x - 16) * k, 16.4 + (y - 16.4) * k) for x, y in
                                     ((16, 4.4), (20, 6.4), (26, 7), (26, 16), (23.4, 23), (16, 29.6), (8.6, 23), (6, 16), (6, 7), (12, 6.4))])
    over(c, shape(1))
    paint(c, shape(1), STEEL[:4])
    c.fill(shape(.8), OL)
    paint(c, shape(.72), [(120, 156, 214), (70, 100, 168), (42, 62, 118)], (.35, .75))
    yy, xx = grid(N, N)
    x, y = np.abs(xx - 16), yy - 15
    sign = (x < 1.6) & (np.abs(y - .6) < 7) | (np.abs(y + 1) < 1.6) & (x < 5)
    c.fill(sign, LIGHT[1])
    c.fill(sign & (xx > 16.4) & (x < 1.6), LIGHT[2])
    c.outline(OL)
    return c


def mending_staff():
    """The short staff, its crystal burning green, crosses rising from it: healing is stronger."""
    c = Canvas(N, N)
    halo(c, 20, 11, 10.4)
    stick = capsule(N, N, [(3.6, 29.4), (10, 22), (16.4, 15)], 1.7, 2.1)
    over(c, stick)
    paint(c, stick, WOOD)
    grip = capsule(N, N, [(6, 26.6), (10, 22)], 2.4)
    over(c, grip)
    paint(c, grip, DARK_LEATHER)
    at = lambda f, o: tilted(20, 11, f, o)
    gem = polygon(N, N, [at(8.4, 0), at(1.4, 4.4), at(-5, 2.6), at(-6.4, 0), at(-5, -2.6), at(1.4, -4.4)])
    over(c, gem)
    c.fill(gem, LIFE[1])
    c.fill(gem & polygon(N, N, [at(9, 0), at(1.4, 5), at(-7, 3), at(-7, 0)]), LIFE[2])
    c.fill(gem & polygon(N, N, [at(1, 2.6), at(1.4, 5), at(-7, 3.4), at(-6, 1)]), LIFE[3])
    c.fill(gem & polygon(N, N, [at(7, -.4), at(1, -1), at(-3, -2), at(1.2, -3.4)]), LIFE[0])
    for side in (-1, 1):
        prong = capsule(N, N, [at(-6.4, side), at(-4, side * 4.4), at(0, side * 5.4)], 1.3, .7)
        over(c, prong)
        paint(c, prong, WOOD)
    cross(c, 25.4, 25, 5, 2)
    c.outline(OL)
    return c


def inner_peace():
    """Somebody who sits with crossed legs and closed eyes in a ring of blue light."""
    c = Canvas(N, N)
    for r, color in ((15, SAPPHIRE[3]), (13, SAPPHIRE[2]), (10.4, SAPPHIRE[1]), (8, SAPPHIRE[0])):
        c.fill(ellipse(N, N, 16, 14.6, r, r), color)
    robe = [(236, 232, 222), (196, 188, 178), (146, 134, 134), (98, 86, 96)]
    legs = capsule(N, N, [(4.6, 27), (12, 24.4), (20, 24.4), (27.4, 27)], 2.7) | capsule(N, N, [(9, 28.4), (23, 28.4)], 2.2)
    body = polygon(N, N, [(12, 13), (20, 13), (22.4, 18), (20.6, 26), (11.4, 26), (9.6, 18)])
    arms = capsule(N, N, [(11.4, 15), (7.6, 20), (7.4, 24)], 1.9, 1.5) | capsule(N, N, [(20.6, 15), (24.4, 20), (24.6, 24)], 1.9, 1.5)
    head = ellipse(N, N, 16, 8.6, 3.9, 4.4)
    hair = head & ~ellipse(N, N, 16, 10.4, 3.1, 3.8)
    for part, colors in ((legs, robe), (body, robe), (arms, robe), (head, SKIN)):
        over(c, part)
        paint(c, part, colors)
    c.fill(hair, (112, 72, 44))
    for x in (7, 24):
        put(c, [(x, 25), (x + 1, 25), (x, 26)], SKIN[0])
    put(c, [(14, 9), (13, 9), (18, 9), (17, 9)], SKIN[3])
    c.outline(OL)
    return c


EFFECTS = {
    # Renewal: a green cross.
    "renewal_fx": ("""
...oooo...
..oWLLGo..
..oLLGGo..
oooLLGGooo
oWLLLGGGGo
oLLLGGGGDo
oooLGGDooo
..oLGGDo..
..oGGDDo..
...oooo...
""", {"o": OUT, "W": LIFE[0], "L": LIFE[1], "G": LIFE[2], "D": LIFE[3]}),
    # The blessing of war: a sword of light, point up.
    "war_blessing_fx": ("""
....oo....
...oWSo...
...oWSo...
...oWSo...
...oWSo...
.oooWSooo.
oGGLLLGGDo
.oooDDooo.
...oGDo...
....oo....
""", {"o": OUT, "W": LIGHT[0], "S": LIGHT[1], "L": LIGHT[1], "G": LIGHT[2], "D": LIGHT[3]}),
    # The blessing of protection: a gold shield.
    "guard_blessing_fx": ("""
.oooooooo.
oLLLWGGGDo
oLGGWGGDDo
oLGGWGGDDo
oWWWWWWWDo
oLGGWGGDDo
.oGGWGDDo.
.oGGWGDDo.
..oGGDDo..
...oooo...
""", {"o": OUT, "W": LIGHT[0], "L": LIGHT[1], "G": LIGHT[2], "D": LIGHT[3]}),
}


def effect_icon(key):
    art, palette = EFFECTS[key]
    return glyph_canvas(art, palette, 10, 10)


SKILLS = {"renewal": renewal, "group_heal": group_heal, "mana_transfer": mana_transfer, "war_blessing": war_blessing, "guard_blessing": guard_blessing,
          "mending_staff": mending_staff, "inner_peace": inner_peace}
