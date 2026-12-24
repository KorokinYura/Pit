"""Plan 06 M8 icons: the warrior's charge, the mage's force wave and the 10x10 effect of a stun."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, N, OL, STEEL, paint, put
from icons_p06m6 import CLOTH, over
from kit import OUT
from kit_m2 import glyph_canvas
from pix import Canvas, capsule, ellipse, grid, polygon

GLEAM = [(255, 255, 246), (255, 242, 186), (232, 200, 122), (158, 118, 62)]
AIR = [(255, 255, 255), (206, 234, 248), (128, 184, 214), (62, 110, 150)]


def charge():
    """The charge: a fighter in red who runs down the square with his sword held out before him, streaks of light drawn out
    behind him."""
    c = Canvas(N, N)
    for y, start, end, width in ((4.5, 2, 14, 1.0), (9.5, 0, 9, 1.4), (15.5, 1.5, 8, 1.0), (20.5, 0, 7, 1.2)):
        streak = capsule(N, N, [(start, y), (end, y)], 0.4, width)
        over(c, streak)
        yy, xx = grid(N, N)
        c.fill(streak, GLEAM[2])
        c.fill(streak & (xx > start + (end - start) * 0.35), GLEAM[1])
        c.fill(streak & (xx > start + (end - start) * 0.65), GLEAM[0])
    back_leg = capsule(N, N, [(12.0, 19.5), (8.1, 24.0), (3.3, 27.6)], 2.0, 1.5)
    front_leg = capsule(N, N, [(14.0, 19.5), (19.9, 22.2), (19.1, 28.6)], 2.1, 1.6)
    back_arm = capsule(N, N, [(14.3, 11.8), (9.7, 14.6), (6.9, 12.2)], 1.6, 1.3)
    body = polygon(N, N, [(14.1, 8.6), (20.1, 10.8), (18.5, 15.6), (16.1, 21.0), (10.1, 19.8), (11.1, 14.6)])
    helmet = ellipse(N, N, 19.9, 6.4, 3.6, 3.7)
    for part, cols in ((back_arm, CLOTH[1:]), (back_leg, DARK_LEATHER), (front_leg, DARK_LEATHER), (body, CLOTH), (helmet, STEEL[1:])):
        over(c, part)
        paint(c, part, cols)
    put(c, [(20, 6), (21, 6), (22, 6), (23, 6)], OL)   # the slit of his helmet
    put(c, [(11, 18), (12, 18), (13, 18), (14, 19), (15, 19)], GOLDM[1])   # his belt
    blade = polygon(N, N, [(20.6, 12.6), (28.6, 12.6), (32, 14.5), (28.6, 16.4), (20.6, 16.4)])
    over(c, blade)
    yy, _ = grid(N, N)
    c.fill(blade, STEEL[2])
    c.fill(blade & (yy < 14.5), STEEL[0])
    guard = capsule(N, N, [(20.6, 10.8), (20.6, 18.2)], 0.9)
    over(c, guard)
    c.fill(guard, GOLDM[1])
    arm = capsule(N, N, [(15.4, 12.2), (15.2, 15.4), (19.0, 14.8)], 1.7, 1.4)
    over(c, arm)
    paint(c, arm, CLOTH)
    c.outline(OL)
    return c


def force_wave():
    """The force wave, the taunt's opposite: an orb of pale light in a ring, and an arrowhead of pressed air from it into each
    corner."""
    c = Canvas(N, N)
    for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        def at(along, across):
            """along runs from the corner to the middle"""
            return 16 + sx * (15.6 - (along + across) * 0.7071), 16 + sy * (15.6 - (along - across) * 0.7071)
        arrow = polygon(N, N, [at(0.6, 0), at(8.0, 6.2), at(8.0, 2.4), at(13, 2.4), at(13, -2.4), at(8.0, -2.4), at(8.0, -6.2)])
        paint(c, arrow, AIR[:3], (0.35, 0.72))
    yy, xx = grid(N, N)
    d = np.hypot(xx - 16, yy - 16)
    ring = (d < 8.6) & (d > 6.4)
    over(c, d < 8.6)
    c.fill(d < 6.4, (30, 52, 78))
    c.fill(ring, AIR[2])
    c.fill(ring & (xx + yy < 31), AIR[1])
    c.fill(ring & (xx + yy < 25), AIR[0])
    c.fill(d < 4.7, AIR[2])
    c.fill(np.hypot(xx - 15.6, yy - 15.6) < 3.6, AIR[1])
    c.fill(np.hypot(xx - 15.2, yy - 15.2) < 2.3, AIR[0])
    c.outline(OL)
    return c


# A stun: a star and the sparks of two more.
STUNNED = ("""
....oo..oo
...oWYooYo
...oWYo.oo
oooWWYYooo
oWWWYYYYYo
.oWWYYYyo.
..oWYYyo..
.oWYYYYyo.
.oYyooyyo.
.ooo..ooo.
""", {"o": OUT, "W": (255, 250, 190), "Y": (255, 214, 62), "y": (222, 142, 32)})


def effect_icon(key):
    art, palette = EFFECTS[key]
    return glyph_canvas(art, palette, 10, 10)


SKILLS = {"charge": charge, "force_wave": force_wave}
EFFECTS = {"stunned": STUNNED}
