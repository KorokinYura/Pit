"""Plan 06 M7 icons: the taunt, the healer's three skills, its wooden wand, the resurrection scroll, the taunt's 10x10 effect
and the healer's 16x16 class roundel."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, N, OL, STEEL, WOOD, paint, put, scroll
from icons_p06m5 import tilted
from icons_p06m6 import over
from kit import M, OUT
from kit_m2 import glyph_canvas
from pix import Canvas, capsule, ellipse, grid, polygon, sk

RED = [(255, 176, 140), (230, 60, 42), (164, 30, 30), (98, 18, 24)]
LIGHT = [(255, 255, 244), (255, 240, 176), (240, 202, 104), (176, 130, 58)]
LIFE = [(236, 255, 220), (166, 236, 134), (84, 184, 84), (38, 112, 62)]
BIRCH = [(232, 214, 184), (198, 172, 136), (150, 122, 92), (100, 76, 58)]
LEAF = [(170, 206, 96), (108, 158, 62), (62, 104, 46), (40, 70, 36)]
VIOLET = [(120, 70, 176), (78, 42, 126)]
SKIN = [(246, 200, 164), (222, 164, 124), (178, 118, 86), (124, 76, 60)]


def taunt():
    """The taunt: every enemy's blow drawn to one shield: a round steel-rimmed red shield in the middle, a red arrowhead
    from each corner pointing at it."""
    c = Canvas(N, N)
    for sx, sy in ((-1, -1), (1, -1), (-1, 1), (1, 1)):
        def at(along, across):
            """along runs from the corner to the middle"""
            return 16 + sx * (15.4 - (along + across) * 0.7071), 16 + sy * (15.4 - (along - across) * 0.7071)
        arrow = polygon(N, N, [at(12.6, 0), at(5.4, 5.6), at(5.4, 2.0), at(0.4, 2.0), at(0.4, -2.0), at(5.4, -2.0), at(5.4, -5.6)])
        paint(c, arrow, RED[:3], (0.3, 0.7))
    rim = ellipse(N, N, 16, 16, 7.4, 7.4)
    over(c, rim)
    paint(c, rim, STEEL[:4])
    face = ellipse(N, N, 16, 16, 5.6, 5.6)
    c.fill(face, OL)
    face = ellipse(N, N, 16, 16, 5.0, 5.0)
    paint(c, face, [(206, 92, 70), (158, 56, 46), (104, 34, 34)], (0.35, 0.75))
    boss = ellipse(N, N, 16, 16, 2.1, 2.1)
    over(c, boss)
    paint(c, boss, STEEL[:4])
    c.outline(OL)
    return c


def heal():
    """The healer's heal: a cross of green light over an open palm, its own light on the fingers."""
    c = Canvas(N, N)
    palm = polygon(N, N, [(5, 23), (10, 25), (21, 25), (27, 21), (29, 22.5), (22, 30), (10, 30)])
    thumb = capsule(N, N, [(8, 27), (3.5, 22.5)], 1.9, 1.5)
    fingers = capsule(N, N, [(20, 27.4), (29, 21.6)], 2.0, 1.4)
    for part in (palm, thumb, fingers):
        over(c, part)
        paint(c, part, SKIN)
    yy, xx = grid(N, N)
    x, y = np.abs(xx - 16), np.abs(yy - 11)

    def cross(half, arm):
        return ((x <= arm) & (y <= half)) | ((y <= arm) & (x <= half))

    body = cross(9, 3)
    over(c, body)
    c.fill(body, LIFE[2])
    c.fill(body & (xx + yy > 32), LIFE[3])
    c.fill(cross(8, 2) & (xx + yy < 30), LIFE[1])
    c.fill(cross(6, 1), LIFE[0])
    c.outline(OL)
    put(c, [(4, 4), (27, 3), (28, 15), (4, 16)], LIFE[1])
    put(c, [(5, 4), (27, 4)], LIFE[2])
    return c


def resurrection():
    """Resurrection: a pale figure rising with open arms through a beam of light, a halo over it, dark earth below."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    half = 5.5 + yy * 0.2
    beam = (np.abs(xx - 16) < half) & (yy < 27)
    c.fill(beam, LIGHT[3])
    c.fill(beam & (np.abs(xx - 16) < half - 2.0), LIGHT[2])
    c.fill(beam & (np.abs(xx - 16) < half - 4.4), LIGHT[1])
    ground = ellipse(N, N, 16, 28, 13.5, 3.4)
    over(c, ground)
    paint(c, ground, [(122, 92, 62), (88, 64, 46), (58, 42, 34)], (0.25, 0.7))
    pit = ellipse(N, N, 16, 27.2, 7.6, 1.7)
    c.fill(pit, (34, 24, 26))
    robe = polygon(N, N, [(13, 12), (19, 12), (20, 19), (18.4, 26.5), (13.6, 26.5), (12, 19)])
    arms = capsule(N, N, [(13.6, 13.4), (8.4, 11.0), (5.4, 5.6)], 1.9, 1.3) | capsule(N, N, [(18.4, 13.4), (23.6, 11.0), (26.6, 5.6)], 1.9, 1.3)
    head = ellipse(N, N, 16, 8.2, 2.9, 3.2)
    ghost = [(255, 255, 255), (222, 232, 244), (164, 182, 212), (104, 118, 160)]
    for part in (arms, robe, head):
        over(c, part)
        paint(c, part, ghost)
    halo = ellipse(N, N, 16, 2.9, 5.4, 2.4) & ~ellipse(N, N, 16, 2.9, 3.4, 0.9)
    over(c, halo)
    c.fill(halo, LIGHT[2])
    c.fill(halo & (yy > 2.9), LIGHT[0])
    c.outline(OL)
    return c


def holy_bolt():
    """The bolt of light: a four-pointed star of gold light flying down the square, one straight tail behind it."""
    c = Canvas(N, N)
    cx, cy = 11.5, 20.5
    yy, xx = grid(N, N)
    x, y = np.abs(xx - cx), np.abs(yy - cy)
    for k, col in ((1.0, LIGHT[3]), (0.72, LIGHT[2]), (0.44, LIGHT[1]), (0.2, LIGHT[0])):
        tail = capsule(N, N, [(cx, cy), tilted(cx, cy, 25.5 * (0.5 + 0.5 * k), 0)], 4.3 * k, 0.4)
        star = (x / (11.2 * k)) ** 0.7 + (y / (11.2 * k)) ** 0.7 <= 1
        c.fill(tail | star | ellipse(N, N, cx, cy, 6.6 * k, 6.6 * k), col)
    c.fill(ellipse(N, N, cx, cy, 2.6, 2.6), LIGHT[0])
    for side in (-6.4, 6.4):   # two short streaks beside the tail
        streak = capsule(N, N, [tilted(cx, cy, 9.5, side), tilted(cx, cy, 15.5, side)], 0.9, 0.5)
        c.fill(streak, LIGHT[2])
    c.outline(OL)
    return c


def wooden_wand():
    """A short pale birch wand, thinner than the staff: a leather grip with a knob, two fresh leaves, a golden bead held at
    its tip by a twig curled round it."""
    c = Canvas(N, N)
    stick = capsule(N, N, [(7.0, 25.0), (12.6, 18.8), (17.0, 15.2), (21.6, 10.6)], 1.9, 1.3)
    paint(c, stick, BIRCH)
    put(c, [(15, 16), (18, 14), (19, 12)], BIRCH[-1])
    curl = capsule(N, N, [(21.6, 10.6), (20.4, 6.8), (22.6, 3.4), (26.6, 2.8), (29.2, 5.6)], 1.3, 0.8)
    bead = ellipse(N, N, 24.8, 7.4, 3.5, 3.5)
    over(c, bead)
    paint(c, bead, [LIGHT[1], LIGHT[2], (206, 150, 60), LIGHT[3]])
    put(c, [(23, 5), (24, 5), (23, 6)], LIGHT[0])
    over(c, curl)
    paint(c, curl, BIRCH)
    for leaf in ([(17.5, 15), (19.4, 19.4), (24.4, 20.4), (22.4, 16.0)], [(14.6, 16.6), (10.6, 15.2), (9.4, 10.6), (13.8, 12.0)]):
        shape = polygon(N, N, leaf)
        over(c, shape)
        paint(c, shape, LEAF)
    grip = capsule(N, N, [(6.4, 25.6), (11.4, 20.2)], 2.5)
    over(c, grip)
    paint(c, grip, DARK_LEATHER)
    s, _ = sk(N, N)
    c.fill(grip & (s % 4 == 0), DARK_LEATHER[-1])
    knob = ellipse(N, N, 4.6, 27.4, 2.5, 2.5)
    over(c, knob)
    paint(c, knob, GOLDM)
    c.outline(OL)
    return c


def ink_ankh(c, s, k, ink):
    """The resurrection scroll's mark: a cross with a loop for its head."""
    loop = ellipse(N, N, 16, 12.2, 3.6, 3.9) & ~ellipse(N, N, 16, 12.2, 1.7, 2.1)
    yy, xx = grid(N, N)
    stem = (np.abs(xx - 16) < 1.1) & (yy > 15.5) & (yy < 23)
    bar = (np.abs(yy - 17.5) < 1.1) & (np.abs(xx - 16) < 5)
    c.fill(loop | stem | bar, ink[1])
    c.fill((loop | stem | bar) & (xx < 16), ink[0])


def resurrection_scroll():
    """An open scroll with an ankh in violet ink and a gold wax seal."""
    return scroll("resurrection_scroll", VIOLET, ink_ankh, seal=[LIGHT[1], LIGHT[2], LIGHT[3]])


# The taunt's effect: an angry red face, its brows drawn down.
TAUNTED = ("""
..oooooo..
.oWWRRRro.
oWoRRRRoro
oWooRRooro
oRRYooYRro
oRRYRRYRro
oRRRRRRRro
oRrooooRro
.orRRRRro.
..oooooo..
""", {"o": OUT, "W": RED[0], "R": RED[1], "r": RED[2], "Y": LIGHT[1]})


def effect_icon(key):
    art, palette = EFFECTS[key]
    return glyph_canvas(art, palette, 10, 10)


def class_icon_healer():
    """16x16: the healer's roundel, the warrior's steel ring round an amber disc: a white cross."""
    c = Canvas(16, 16)
    yy, xx = grid(16, 16)
    d = np.sqrt((xx - 7.5) ** 2 + (yy - 7.5) ** 2)
    c.fill(d <= 7.6, OUT)
    c.fill(d <= 6.6, M[3])
    c.fill((d <= 6.6) & (xx + yy < 14), M[4])
    c.fill(d <= 5.5, (142, 92, 30))
    c.fill((d <= 5.5) & (xx + yy < 13), (184, 126, 44))
    x, y = np.floor(xx), np.floor(yy)
    cross = ((x >= 6) & (x <= 8) & (y >= 3) & (y <= 11)) | ((y >= 6) & (y <= 8) & (x >= 3) & (x <= 11))
    c.fill(cross, (206, 196, 184))
    c.fill(cross & ((x < 8) | (y < 6)) & ((y < 8) | (x < 8) & (y > 8)), (255, 252, 240))
    return c


ITEMS = {"wooden_wand": wooden_wand, "resurrection_scroll": resurrection_scroll}
SKILLS = {"taunt": taunt, "heal": heal, "resurrection": resurrection, "holy_bolt": holy_bolt}
EFFECTS = {"taunted": TAUNTED}
