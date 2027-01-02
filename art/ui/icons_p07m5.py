"""Plan 07 icons of the warrior by weapon: Parry, Cleave with its axe, Rend and Crushing blow (the picture of
the key `whirlwind`)."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, N, OL, STEEL, WOOD, paint, put
from icons_p06m6 import WIND, cut, over
from icons_p07m4 import _flash
from pix import Canvas, capsule, grid, polygon

BLOOD = [(246, 122, 92), (206, 48, 40), (146, 26, 28), (88, 14, 20)]
ROCK = [(190, 168, 132), (142, 118, 88), (96, 76, 58), (58, 44, 36)]


def _along(x, y, way):
    """Points of a thing that lies along `way` from x, y."""
    length = np.hypot(*way)
    ux, uy = way[0] / length, way[1] / length
    return lambda along, across=0.0: (x + ux * along - uy * across, y + uy * along + ux * across)


def _sword(c, x, y, way, reach=24.0, half=2.3):
    """A sword whose pommel is at x, y."""
    at = _along(x, y, way)
    blade = polygon(N, N, [at(7, -half), at(reach - 3.5, -half), at(reach), at(reach - 3.5, half), at(7, half)])
    over(c, blade)
    c.fill(blade, STEEL[2])
    c.fill(blade & polygon(N, N, [at(6, -half - 1), at(reach + 1, -half - 1), at(reach + 1), at(6)]), STEEL[0])
    grip, guard = capsule(N, N, [at(1), at(6)], 1.3), capsule(N, N, [at(7, -4.2), at(7, 4.2)], 1.3)
    for part, cols in ((grip, DARK_LEATHER), (guard, GOLDM)):
        over(c, part)
        paint(c, part, cols)


def parry():
    """Two crossed swords, the spark of the blow they caught where they meet."""
    c = Canvas(N, N)
    _sword(c, 28.4, 30.4, (-22, -25), 33)
    _sword(c, 3.6, 30.4, (22, -25), 33)
    _flash(c, 16, 15.6, 6.8, 8)
    c.outline(OL)
    return c


def axe_head(c, at, size, cols):
    """A bearded head on the side of +across, its edge the lightest."""
    head = polygon(N, N, [at(-2.4 * size, 0), at(-3.0 * size, 3.4 * size), at(-5.4 * size, 7.0 * size), at(-1.4 * size, 8.8 * size), at(2.6 * size, 8.4 * size),
                          at(5.2 * size, 6.2 * size), at(3.0 * size, 3.0 * size), at(2.4 * size, 0)])
    over(c, head)
    c.fill(head, cols[2])
    c.fill(head & polygon(N, N, [at(-7 * size, 6.2 * size), at(-2 * size, 7.0 * size), at(3 * size, 6.6 * size), at(7 * size, 5.0 * size), at(7 * size, 12 * size), at(-7 * size, 12 * size)]), cols[0])
    c.fill(head & polygon(N, N, [at(-4 * size, 0), at(4 * size, 0), at(4 * size, 2.0 * size), at(-4 * size, 2.0 * size)]), cols[3])


def rend():
    """An axe and the long red gash it has torn, drops running from it."""
    c = Canvas(N, N)
    cut(c, (30.5, 5.5), (7.0, 30.5), 7.0, 7.4, BLOOD)
    for x, top, low in ((20, 24, 28), (25, 17, 21), (14, 28, 30)):
        drop = capsule(N, N, [(x + .5, top), (x + .5, low)], .5, 1.5)
        over(c, drop)
        paint(c, drop, BLOOD[1:])
    haft = capsule(N, N, [(2.0, 23.5), (13.6, 3.2)], 1.4)
    over(c, haft)
    paint(c, haft, WOOD)
    axe_head(c, _along(11.6, 6.8, (.5, -.87)), 1.25, STEEL)
    c.outline(OL)
    return c


def cleave():
    """Cleave: the open fan an axe has just swept in front of the hand: a broad bright edge as wide as the square, streaks
    of torn air behind it that darken toward where the sweep began, and the axe along its last side."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    ax, ay, reach = 12.5, 28.0, 25.4               # where the arm turns, how far the blade gets
    d, way = np.hypot(xx - ax, yy - ay), np.degrees(np.arctan2(ay - yy, xx - ax))
    t = (118 - way) / 73                           # 0 where the sweep began .. 1 at the axe
    fan = (t > 0) & (t <= 1) & (d <= reach)
    rim = fan & (d > reach - 1.6 - 5.4 * np.clip(t, 0, 1) ** 0.8)
    c.fill(rim, WIND[1])
    c.fill(rim & (d > reach - 1.0 - 2.6 * t), WIND[0])
    c.fill(rim & (d < reach - 0.8 - 4.6 * t), WIND[2])
    for near, far, start in ((14.2, 16.4, 0.16), (9.2, 11.0, 0.34)):
        streak = fan & (d > near) & (d < far) & (t > start)
        c.fill(streak, WIND[3])
        c.fill(streak & (t > start + 0.3), WIND[2])
    haft = capsule(N, N, [(7.6, 30.2), (26.2, 11.6)], 1.4)
    over(c, haft)
    paint(c, haft, WOOD)
    axe_head(c, _along(22.6, 15.2, (1, -1)), 1.0, STEEL)
    c.outline(OL)
    return c


def crushing_blow():
    """A great blade driven straight down into ground that bursts under it."""
    c = Canvas(N, N)
    _flash(c, 16, 22.5, 12.4, 9)
    for side in (-1, 1):          # slabs thrown up on both sides
        for near, far, low, high in ((4, 9, 31, 20), (8.4, 14, 31, 23.4)):
            slab = polygon(N, N, [(16 + side * near, low), (16 + side * (near + 1.6), high + 3), (16 + side * far, high), (16 + side * (far + 1.4), low)])
            over(c, slab)
            c.fill(slab, ROCK[1] if side < 0 else ROCK[2])
            yy, _ = grid(N, N)
            c.fill(slab & (yy < high + 3.4), ROCK[0] if side < 0 else ROCK[1])
    blade = polygon(N, N, [(11.6, 8), (20.4, 8), (20.4, 21), (16, 28.5), (11.6, 21)])
    over(c, blade)
    _, xx = grid(N, N)
    c.fill(blade, STEEL[2])
    c.fill(blade & (xx < 16), STEEL[0])
    c.fill(blade & (abs(xx - 16) < 1.1), STEEL[3])
    grip, guard = capsule(N, N, [(16, 1.4), (16, 6)], 1.5), capsule(N, N, [(9, 7.6), (23, 7.6)], 1.5)
    for part, cols in ((grip, DARK_LEATHER), (guard, GOLDM)):
        over(c, part)
        paint(c, part, cols)
    put(c, [(4, 17), (27, 16), (7, 14), (25, 20)], ROCK[0])
    c.outline(OL)
    return c


SKILLS = {"cleave": cleave, "parry": parry, "rend": rend, "whirlwind": crushing_blow}
