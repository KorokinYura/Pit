"""Plan 07 M2 icons: the elemental mage's new skills, Spark anew as lightning, the tall staff and two 10x10 effects."""
import math

import numpy as np

from icons import DARK_LEATHER, GOLDM, N, OL, STEEL, WOOD, paint, put
from icons_p06m5 import tilted
from icons_p06m6 import FIRE, over
from icons_p07m1 import ICE
from kit import OUT
from kit_m2 import glyph_canvas
from pix import Canvas, capsule, dilate, ellipse, grid, polygon

VOLT = [(255, 255, 255), (150, 214, 255), (62, 126, 255), (32, 48, 150)]
SAPPHIRE = [(226, 246, 255), (122, 194, 246), (54, 118, 206), (28, 62, 136)]
ROBE = [(112, 134, 216), (72, 88, 172), (46, 56, 122), (28, 32, 76)]
STONE = [(156, 126, 104), (112, 84, 70), (74, 54, 48), (42, 30, 32)]
GROUND = [(112, 88, 60), (80, 60, 44), (52, 38, 32)]


def shard(c, foot, tip, wide):
    """A crystal from its foot to its tip: lit on its left, in shade on its right, a bright ridge between."""
    (ax, ay), (bx, by) = foot, tip
    length = math.hypot(bx - ax, by - ay)
    fx, fy = (bx - ax) / length, (by - ay) / length
    if fy > 0 or (fy == 0 and fx < 0):     # keep the lit side to the left or on top
        side = -1
    else:
        side = 1
    at = lambda t, s: (ax + fx * length * t + fy * s * side, ay + fy * length * t - fx * s * side)
    left, right = ([at(0, wide * .45 * k), at(.32, wide * k), at(1, 0), at(0, 0)] for k in (1, -1))
    lit, shade = polygon(N, N, left), polygon(N, N, right)
    over(c, lit | shade)
    c.fill(shade, ICE[3])
    c.fill(shade & polygon(N, N, [at(0, 0), at(.32, -wide * .5), at(1, 0)]), ICE[2])
    c.fill(lit, ICE[1])
    c.fill(capsule(N, N, [at(.12, 0), at(.86, 0)], .5), ICE[0])


def flame(c, x, y, wide, tall, lean=0.0):
    """A tongue of fire standing on y."""
    over(c, _tongue(x, y, wide, tall, lean))
    for k, color in ((1, FIRE[3]), (.76, FIRE[2]), (.52, FIRE[1]), (.28, FIRE[0])):
        c.fill(_tongue(x, y, wide * k, tall * (k * .9 + .1) if k < 1 else tall, lean), color)


def _tongue(x, y, wide, tall, lean):
    points = [(x + lean * t * t * tall + math.sin(t * 4.5) * wide * .22, y - wide * .8 - t * (tall - wide * .8)) for t in np.linspace(0, 1, 9)]
    return capsule(N, N, points, wide, .3)


def bolt(c, points, width):
    """Lightning: a white core in a blue edge."""
    line = capsule(N, N, points, width, width * .55)
    edge = dilate(line)
    c.fill(dilate(edge) & ~edge & c.mask, VOLT[3])
    c.fill(edge, VOLT[2])
    c.fill(line, VOLT[0])


def spark():
    """A forked bolt across the square, thin and blue: far less than Fireball."""
    c = Canvas(N, N)
    for points in ([(16.5, 12), (24, 13), (26, 18.5), (30, 20)], [(14, 19.5), (7.5, 17), (5, 11.5), (2, 10.5)]):
        line = capsule(N, N, points, .7, .4)
        c.fill(dilate(line), VOLT[2])
        c.fill(line, VOLT[1])
    bolt(c, [(27.5, 2.5), (15.5, 11.5), (20, 14.5), (10.5, 19.5), (14.5, 22), (4, 29.5)], 1.3)
    c.outline(OL)
    return c


def ring_of_frost():
    """A ring of ice shards that burst out of frozen ground, the middle free."""
    c = Canvas(N, N)
    c.fill(ellipse(N, N, 16, 21, 15, 8.6), ICE[3])
    c.fill(ellipse(N, N, 16, 20.6, 13.4, 7.2), ICE[2])
    c.fill(ellipse(N, N, 16, 20.4, 7.6, 3.6), ICE[1])
    c.fill(ellipse(N, N, 15, 19.8, 4.2, 1.7), ICE[0])
    for x, y, lean, tall, wide in ((10.5, 15.5, -2.5, 9, 2.2), (21.5, 15.5, 2.5, 9, 2.2), (16, 14.5, 0, 12, 2.6), (5.5, 19, -4, 11, 2.6), (26.5, 19, 4, 11, 2.6),
                                   (8.5, 25, -4, 12, 3), (23.5, 25, 4, 12, 3), (16, 28.5, 0, 12, 3.3)):
        shard(c, (x, y), (x + lean, y - tall), wide)
    c.outline(OL)
    return c


def robe_mastery():
    """A deep blue robe with gold hems, a star of light over its chest."""
    c = Canvas(N, N)
    sleeves = polygon(N, N, [(10, 5), (12, 13), (6.5, 24), (0.5, 21)]) | polygon(N, N, [(22, 5), (20, 13), (25.5, 24), (31.5, 21)])
    paint(c, sleeves, ROBE)
    body = polygon(N, N, [(10, 4), (22, 4), (21.5, 14), (26, 31), (6, 31), (10.5, 14)])
    over(c, body)
    paint(c, body, ROBE)
    yy, xx = grid(N, N)
    for x, low in ((12.5, 18), (19.5, 18), (16, 20)):     # its folds
        c.fill(body & (np.abs(xx - x - (yy - 16) * (x - 16) * .05) < .6) & (yy > low), ROBE[3])
    for mask in (body & (yy > 28.6), sleeves & ((yy - 21) > (np.abs(xx - 16) - 15.5) * -.52 - 1.2) & (yy > 19)):
        c.fill(mask, GOLDM[1])
        c.fill(mask & (xx > 17), GOLDM[2])
    collar = polygon(N, N, [(11, 3.5), (21, 3.5), (16, 11)])
    c.fill(dilate(collar) & body, GOLDM[1])
    c.fill(collar, (30, 22, 44))
    star = np.sqrt(np.abs(xx - 16)) + np.sqrt(np.abs(yy - 16.5))
    for size, color in ((3.1, ROBE[3]), (2.7, SAPPHIRE[1]), (2.0, SAPPHIRE[0])):
        c.fill(star < size, color)
    c.outline(OL)
    return c


def ignite():
    """Coals that go on burning: three tongues of fire, a great one in the middle."""
    c = Canvas(N, N)
    flame(c, 8, 28, 4.6, 17, -.14)
    flame(c, 24.5, 28, 4.4, 15, .16)
    flame(c, 16, 29.5, 7.6, 27.5, .04)
    put(c, [(5, 6), (27, 8), (24, 3)], FIRE[2])
    put(c, [(6, 5), (28, 7)], FIRE[1])
    c.outline(OL)
    return c


def crystal(c, x, y, long, wide):
    """A blue crystal set along the staff's way."""
    points = lambda k: [tilted(x, y, -long * .45 * k, 0), tilted(x, y, -long * .1 * k, -wide * k), tilted(x, y, long * .55 * k, 0), tilted(x, y, -long * .1 * k, wide * k)]
    whole = polygon(N, N, points(1))
    over(c, whole)
    yy, xx = grid(N, N)
    across = (xx - x + yy - y)
    c.fill(whole, SAPPHIRE[1])
    c.fill(whole & (across > 0), SAPPHIRE[2])
    c.fill(whole & (across > wide * .8), SAPPHIRE[3])
    c.fill(whole & (across < -wide * .5), SAPPHIRE[0])


def tall_staff():
    """The two-handed staff: long and gnarled across the whole square, bound in leather, a big crystal in wooden claws."""
    c = Canvas(N, N)
    stick = capsule(N, N, [(1.6, 30.4), (7, 24), (11.4, 20.6), (15.4, 15.4), (20, 11.6)], 1.3, 2.1)
    paint(c, stick, WOOD)
    foot = capsule(N, N, [(1.6, 30.4), (4, 27.6)], 1.8)
    over(c, foot)
    paint(c, foot, STEEL[1:])
    grip = capsule(N, N, [(8.4, 22.8), (14, 17)], 2.1)
    over(c, grip)
    paint(c, grip, DARK_LEATHER)
    yy, xx = grid(N, N)
    c.fill(grip & ((np.floor(xx) - np.floor(yy)) % 4 == 0), DARK_LEATHER[-1])
    crystal(c, 24.4, 7.4, 13.5, 3.7)
    for side in (-1, 1):
        claw = capsule(N, N, [tilted(20, 11.6, -1, side), tilted(20, 11.6, 2.6, side * 4.9), tilted(20, 11.6, 7.6, side * 5.2), tilted(20, 11.6, 10.4, side * 3.2)], 1.5, .7)
        over(c, claw)
        paint(c, claw, WOOD)
    ring = capsule(N, N, [tilted(20, 11.6, -1.4, -2.2), tilted(20, 11.6, -1.4, 2.2)], 1.2)
    over(c, ring)
    paint(c, ring, GOLDM)
    c.outline(OL)
    return c


def rays(c, x, y, count, near, far, wide, color, turn=0.0):
    for k in range(count):
        a = turn + k * 2 * math.pi / count
        point = lambda r, off: (x + r * math.cos(a + off), y + r * math.sin(a + off))
        c.fill(polygon(N, N, [point(near, -wide), point(far, 0), point(near, wide)]), color)


def two_handed_focus():
    """The tall staff's crystal upright between its claws, blazing: more power."""
    c = Canvas(N, N)
    rays(c, 16, 12.5, 12, 7, 17, .2, SAPPHIRE[2], .26)
    rays(c, 16, 12.5, 12, 6, 13.5, .16, SAPPHIRE[1], .26)
    stick = capsule(N, N, [(16, 32), (16, 25)], 2.6)
    over(c, stick)
    paint(c, stick, WOOD)
    gem = polygon(N, N, [(16, 1.5), (21.5, 10), (20, 19), (16, 23), (12, 19), (10.5, 10)])
    over(c, gem)
    c.fill(gem, SAPPHIRE[1])
    c.fill(gem & polygon(N, N, [(16, 1), (22.5, 10), (20.5, 19), (16, 24)]), SAPPHIRE[2])
    c.fill(gem & polygon(N, N, [(18.8, 9), (22.5, 10), (20.5, 19), (16, 24), (17.4, 18)]), SAPPHIRE[3])
    c.fill(gem & polygon(N, N, [(16, 2), (16, 9), (13.4, 15), (11, 10)]), SAPPHIRE[0])
    for side in (-1, 1):
        claw = capsule(N, N, [(16 + side, 26), (16 + side * 6.8, 21.5), (16 + side * 8, 14.5), (16 + side * 5.6, 10)], 1.9, .7)
        over(c, claw)
        paint(c, claw, WOOD)
    ring = capsule(N, N, [(12.8, 26), (19.2, 26)], 1.4)
    over(c, ring)
    paint(c, ring, GOLDM)
    c.outline(OL)
    return c


def one_handed_focus():
    """A short staff that moves so fast that its blue afterimages stand behind it: quicker casts."""
    c = Canvas(N, N)
    hand = 8.5, 24.5
    at = lambda way, along, across: (hand[0] + along * math.cos(way) + across * math.sin(way), hand[1] - along * math.sin(way) + across * math.cos(way))
    for degrees, dark, light in ((106, SAPPHIRE[3], SAPPHIRE[2]), (76, SAPPHIRE[2], SAPPHIRE[1])):
        way = math.radians(degrees)
        ghost = capsule(N, N, [at(way, 3, 0), at(way, 14, 0)], .9, 1.3) | polygon(N, N, [at(way, 12.5, 0), at(way, 16.5, -3.2), at(way, 23, 0), at(way, 16.5, 3.2)])
        over(c, ghost)
        c.fill(ghost, dark)
        c.fill(polygon(N, N, [at(way, 14, 0), at(way, 16.5, -1.4), at(way, 20.5, 0), at(way, 16.5, 1.4)]), light)
    stick = capsule(N, N, [(3.6, 29.4), (13, 20), (21, 12)], 1.7, 2.1)
    over(c, stick)
    paint(c, stick, WOOD)
    grip = capsule(N, N, [(7, 26), (11.4, 21.6)], 2.4)
    over(c, grip)
    paint(c, grip, DARK_LEATHER)
    crystal(c, 24.4, 8.6, 12, 3.8)
    for side in (-1, 1):
        prong = capsule(N, N, [tilted(21, 12, -1, side), tilted(21, 12, 2.4, side * 4.6), tilted(21, 12, 6, side * 4.6)], 1.3, .6)
        over(c, prong)
        paint(c, prong, WOOD)
    c.outline(OL)
    return c


def ice_spikes():
    """Three spikes of ice flying one after another, wind of cold behind them."""
    c = Canvas(N, N)
    for along, side, long, wide in ((2, -8.6, 17, 2.5), (-3, 8.6, 17, 2.5), (6, 0, 23, 3.3)):
        for off, back in ((-1.2, 7), (1.2, 5)):
            tail = capsule(N, N, [tilted(16, 16, along - long * .45, side + off), tilted(16, 16, along - long * .5 - back, side + off)], .6)
            c.fill(tail, ICE[3])
        shard(c, tilted(16, 16, along - long * .5, side), tilted(16, 16, along + long * .5, side), wide)
    c.outline(OL)
    return c


def meteor():
    """A cracked rock in flames that comes down on the ground."""
    c = Canvas(N, N)
    c.fill(ellipse(N, N, 13, 28.6, 12.6, 3.2), GROUND[2])
    c.fill(ellipse(N, N, 13, 28.2, 10.4, 2.2), GROUND[1])
    bx, by = 13.0, 18.5
    for k, color in ((1.0, FIRE[4]), (.88, FIRE[3]), (.7, FIRE[2]), (.5, FIRE[1])):
        body = ellipse(N, N, bx, by, 9.8 * k + 1, 9.8 * k + 1)
        for side, reach, thick in ((-6.5, 16, 4.0), (0, 26, 5.4), (6.5, 17, 4.0)):
            far = reach * (.4 + .6 * k)
            body |= capsule(N, N, [tilted(bx, by, far * t, side * (.9 + .25 * t) * min(1, k + .2) + 1.4 * math.sin(t * 6 + side)) for t in np.linspace(0, 1, 9)], (thick + 1) * k, .3)
        c.fill(body, color)
    rock = polygon(N, N, [(6, 14), (11, 10.6), (17, 12), (20.4, 17), (19, 23.4), (13.4, 26.4), (7, 25), (4.2, 19.6)])
    over(c, rock)
    paint(c, rock, STONE)
    for line in ([(7, 17), (11, 18.4), (13, 15), (16.6, 14.6)], [(11, 18.4), (13, 22), (12, 25)], [(13, 22), (17.4, 20.6)]):
        crack = capsule(N, N, line, .7, .5) & rock
        c.fill(crack, FIRE[1])
    c.outline(OL)
    return c


EFFECTS = {
    # Burning: a flame.
    "burning": ("""
....oo....
...oRo....
...oRRo.o.
.o.oRARoRo
oRooRAARRo
oRRRAYAARo
oRAAYYYARo
oRAYHHYARo
.oRYHHYRo.
..oooooo..
""", {"o": OUT, "R": FIRE[3], "A": FIRE[2], "Y": FIRE[1], "H": FIRE[0]}),
    # Ice spikes ready to fly: three shards, points up.
    "ice_spikes_fx": ("""
....oo....
....WI....
.o.oWIo.o.
.WooWIooWo
oWIoWIoWIo
oWIoWIoWIo
oWIoWIoWIo
oIDoIDoIDo
.IooIDooI.
..o.oo.o..
""", {"o": OUT, "W": ICE[1], "I": ICE[2], "D": ICE[3]}),
}


def effect_icon(key):
    art, palette = EFFECTS[key]
    return glyph_canvas(art, palette, 10, 10)


ITEMS = {"tall_staff": tall_staff}
SKILLS = {"spark": spark, "ring_of_frost": ring_of_frost, "robe_mastery": robe_mastery, "ignite": ignite, "two_handed_focus": two_handed_focus,
          "one_handed_focus": one_handed_focus, "ice_spikes": ice_spikes, "meteor": meteor}
