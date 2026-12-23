"""Plan 06 M6 icons: the wooden staff, Double strike, Blade storm, Cleave, the two upgrade passives, Fireball, Spark and
the elemental mage's 16x16 class roundel."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, N, OL, STEEL, WOOD, blade_lanes, paint, put
from icons_p06m5 import FLETCH, R2, head, shaft, tilted
from kit import M, OUT
from pix import Canvas, capsule, dilate, ellipse, grid, polygon, sk

CLOTH = [(206, 92, 70), (158, 56, 46), (104, 34, 34), (66, 22, 28)]
SPARK = [(255, 255, 255), (206, 234, 255), (124, 182, 246), (62, 110, 200)]
FIRE = [(255, 250, 222), (255, 214, 98), (246, 142, 42), (206, 70, 28), (126, 32, 22)]
DULL_CRYSTAL = [(206, 218, 220), (146, 164, 174), (100, 116, 132), (64, 76, 92)]
WIND = [(255, 255, 255), (214, 232, 248), (150, 178, 210), (92, 116, 156)]
EMBER = [(255, 255, 255), (255, 242, 196), (250, 196, 104), (214, 116, 50), (150, 52, 32)]


def over(c, mask):
    """The dark line a part needs against what is already drawn under it."""
    c.fill(dilate(mask) & ~mask & c.mask, OL)


def wooden_staff():
    """A plain one-handed staff across the square: a crooked ash stick, a leather grip at its middle, its top split into
    a cleft that holds a small dull crystal."""
    c = Canvas(N, N)
    stick = capsule(N, N, [(3, 29), (9.5, 21.5), (15, 17), (21.5, 9.5)], 1.6, 2.3)
    for side in (-1, 1):                          # the cleft's prongs, curling round the crystal
        stick |= capsule(N, N, [tilted(21.5, 9.5, -1, side * 0.8), tilted(21.5, 9.5, 3.2, side * 4.0),
                                tilted(21.5, 9.5, 6.8, side * 3.9)], 1.4, 0.8)
    knot = ellipse(N, N, 9.0, 22.6, 2.5, 2.3)     # a cut branch
    paint(c, stick | knot, WOOD)
    put(c, [(9, 22), (9, 23)], WOOD[-1])
    put(c, [(18, 13), (19, 12), (6, 25), (7, 24)], WOOD[-1])   # cracks along the grain
    grip = capsule(N, N, [(12.2, 19.3), (15.6, 16.4)], 2.7)
    over(c, grip)
    paint(c, grip, DARK_LEATHER)
    s, _ = sk(N, N)
    c.fill(grip & (s % 4 == 0), DARK_LEATHER[-1])
    stone = polygon(N, N, [tilted(21.5, 9.5, 0.8, 0), tilted(21.5, 9.5, 4.0, -2.9), tilted(21.5, 9.5, 9.0, -2.2),
                           tilted(21.5, 9.5, 11.4, 0), tilted(21.5, 9.5, 9.0, 2.2), tilted(21.5, 9.5, 4.0, 2.9)])
    over(c, stone)
    yy, xx = grid(N, N)
    across = xx - 21.5 + yy - 9.5
    c.fill(stone, DULL_CRYSTAL[1])
    c.fill(stone & (across > 0.5), DULL_CRYSTAL[2])
    c.fill(stone & (across > 2.6), DULL_CRYSTAL[3])
    c.fill(stone & (across < -2.0), DULL_CRYSTAL[0])
    c.outline(OL)
    return c


def cut(c, start, end, bow, width, cols):
    """One cut of a blade: a thin crescent between two points, bright along its outer edge."""
    (ax, ay), (bx, by) = start, end
    length = np.hypot(bx - ax, by - ay)
    way = (bx - ax) / length, (by - ay) / length
    yy, xx = grid(N, N)
    along = ((xx - ax) * way[0] + (yy - ay) * way[1]) / length
    across = (xx - ax) * way[1] - (yy - ay) * way[0]
    swell = np.clip(4 * along * (1 - along), 0, 1)
    outer = bow * swell
    depth = (outer - across) / np.maximum(width * swell ** 0.8, 0.1)
    blade = (along > 0) & (along < 1) & (depth >= 0) & (depth <= 1)
    over(c, blade)
    level = np.digitize(depth, (0.34, 0.6, 0.82)[:len(cols) - 1])
    for i, col in enumerate(cols):
        c.fill(blade & (level == i), col)


def double_strike():
    """Double strike: two cuts one after the other, the first cold steel, the second, nearer and longer, still glowing."""
    c = Canvas(N, N)
    cut(c, (21, 0.5), (0.5, 21), 5.6, 4.6, WIND)
    cut(c, (29.5, 4), (5, 30), 6.6, 5.6, [EMBER[0], EMBER[1], EMBER[2], EMBER[3]])
    put(c, [(29, 20), (30, 19), (24, 28), (31, 13)], EMBER[2])      # sparks off the second
    put(c, [(30, 20), (25, 28)], EMBER[1])
    c.outline(OL)
    return c


def blade_storm():
    """Blade storm: a fighter in red in the middle of one broad ring of steel that lies flat round him: it runs from a thin
    tail behind his shoulder round in front and ends in the point of a blade."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    cx, cy, rx, ry = 16.0, 18.5, 15.5, 11.0
    t = ((np.degrees(np.arctan2((yy - cy) * rx / ry, xx - cx)) + 125) % 360) / 318      # clockwise from behind him
    d = np.hypot((xx - cx) / rx, (yy - cy) / ry)
    swell = np.clip(0.1 + 0.36 * t, 0, 0.36) * np.clip((1 - t) / 0.2, 0, 1)
    band = (t <= 1) & (d <= 1) & (d > 1 - swell)

    def ring(is_front):
        arm = band & ((yy > cy) == is_front)
        c.fill(dilate(arm) & ~band & c.mask, OL)
        level = np.digitize(t + ((1 - d) > swell * 0.55) * -0.3, (0.12, 0.34, 0.5))
        for i, col in enumerate(reversed(WIND)):
            c.fill(arm & (level == i), col)

    ring(False)
    legs = capsule(N, N, [(14.6, 16), (13.0, 22.5)], 1.7, 1.5) | capsule(N, N, [(17.4, 16), (19.0, 22.5)], 1.7, 1.5)
    arms = capsule(N, N, [(12.6, 9.6), (9.4, 14.5)], 1.7, 1.3) | capsule(N, N, [(19.4, 9.6), (22.6, 14.5)], 1.7, 1.3)
    body = polygon(N, N, [(12, 8), (19, 8), (19, 13), (20, 18), (11, 18), (12, 13)])
    helmet = ellipse(N, N, 16, 4.8, 3.3, 3.6)
    for part, cols in ((legs, DARK_LEATHER), (arms, CLOTH), (body, CLOTH), (helmet, STEEL[1:])):
        over(c, part)
        paint(c, part, cols)
    c.fill(body & (yy > 13) & (yy < 14), GOLDM[1])     # his belt
    put(c, [(14, 5), (15, 5), (16, 5), (17, 5)], OL)    # the slit of his helmet
    ring(True)
    c.outline(OL)
    return c


def cleave():
    """Cleave: the open fan a sword has just swept in front of the hand: a broad bright edge as wide as the square, streaks
    of torn air behind it that darken toward where the sweep began, and the sword along its last side."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    ax, ay, reach = 12.5, 28.0, 25.4               # where the arm turns, how far the blade gets
    d, way = np.hypot(xx - ax, yy - ay), np.degrees(np.arctan2(ay - yy, xx - ax))
    t = (118 - way) / 73                           # 0 where the sweep began .. 1 at the sword
    fan = (t > 0) & (t <= 1) & (d <= reach)
    rim = fan & (d > reach - 1.6 - 5.4 * np.clip(t, 0, 1) ** 0.8)
    c.fill(rim, WIND[1])
    c.fill(rim & (d > reach - 1.0 - 2.6 * t), WIND[0])
    c.fill(rim & (d < reach - 0.8 - 4.6 * t), WIND[2])
    for near, far, start in ((14.2, 16.4, 0.16), (9.2, 11.0, 0.34)):
        streak = fan & (d > near) & (d < far) & (t > start)
        c.fill(streak, WIND[3])
        c.fill(streak & (t > start + 0.3), WIND[2])
    s, k = sk(N, N)
    blade = (s >= -10) & (s <= 21) & (np.abs(k - 40) <= np.minimum(2, (21 - s) / 1.5))
    over(c, blade)
    blade_lanes(c, blade, k, 38, [STEEL[0], STEEL[1], STEEL[3], STEEL[2], STEEL[4]])
    guard = capsule(N, N, [(12.4, 22.4), (17.6, 27.6)], 1.3)
    grip = capsule(N, N, [(10.4, 29.6), (13.4, 26.6)], 1.2)
    for part, cols in ((grip, DARK_LEATHER), (guard, GOLDM)):
        over(c, part)
        paint(c, part, cols)
    c.outline(OL)
    return c


def second_spin():
    """A second spin (passive: Blade storm goes round once more): a sword on its point in two rings of wind, one over the
    other, both passing behind the blade and in front of it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)

    def spin(cy, rx, ry, is_front):
        """One ring from its thin, dark tail behind the blade round to its wide, white front at the lower left."""
        t = ((np.degrees(np.arctan2((yy - cy) * rx / ry, xx - 16)) + 170) % 360) / 340
        d = np.hypot((xx - 16) / rx, (yy - cy) / ry)
        arm = (t <= 1) & (d <= 1) & (d > 1 - 0.14 - 0.30 * t) & ((yy > cy) == is_front)
        over(c, arm)
        level = np.digitize(t + (d < 0.78) * -0.22, (0.34, 0.52, 0.68))
        for i, col in enumerate(reversed(WIND)):
            c.fill(arm & (level == i), col)

    rings = ((19.5, 15.4, 7.2), (12.0, 11.8, 5.2))
    for ring in rings:
        spin(*ring, False)
    blade = polygon(N, N, [(14, 9), (18, 9), (18, 27), (16, 31.5), (14, 27)])
    over(c, blade)
    c.fill(blade, STEEL[1])
    c.fill(blade & (xx < 15), STEEL[0])
    c.fill(blade & (xx > 17), STEEL[3])
    c.fill(blade & (xx > 16) & (xx < 17), STEEL[2])
    guard = capsule(N, N, [(11, 8), (21, 8)], 1.2)
    grip = capsule(N, N, [(16, 3.5), (16, 6.5)], 1.1)
    pommel = ellipse(N, N, 16, 2.4, 1.9, 1.7)
    for part, cols in ((grip, DARK_LEATHER), (guard, GOLDM), (pommel, GOLDM)):
        over(c, part)
        paint(c, part, cols)
    for ring in rings:
        spin(*ring, True)
    c.outline(OL)
    return c


def bursting_shot():
    """A bursting shot (passive: Power shot also hurts those near its target): an arrow that has broken in a hot star of a
    burst, its steel head flying on, splinters all round."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    cx, cy = 17.5, 14.5
    way, d = np.arctan2(yy - cy, xx - cx), np.hypot(xx - cx, yy - cy)
    spikes = np.abs((way / (2 * np.pi) * 9 + 0.15) % 1 - 0.5) * 2           # 0 between two spikes .. 1 at a spike's tip
    reach = 5.4 + 7.0 * spikes ** 1.6
    for k, col in ((1.0, FIRE[3]), (0.8, FIRE[2]), (0.58, FIRE[1]), (0.34, FIRE[0])):
        c.fill(d <= reach * k, col)
    shaft(c, (3.5, 28.5), (13.5, 18.5), WOOD, 1.3)
    for side in (-1, 1):
        for s in (0, 3.0):
            p = 4.0 + s, 28.0 - s
            q = tilted(*p, -3.2, side * 3.8)
            c.fill(polygon(N, N, [p, tilted(*p, 2.8, 0), tilted(*q, 2.4, 0), q]), FLETCH[0] if side < 0 else FLETCH[2])
    head(c, 30.6, 1.4, 7.6, [STEEL[0], STEEL[1], STEEL[3]])
    for a, b in (((7, 9), (3.5, 5.5)), ((15, 3.5), (13.5, 0.8)), ((28, 20), (31, 22.5)), ((21, 26), (23, 30)),
                 ((4.5, 16), (1, 16.5))):
        m = capsule(N, N, [a, b], 1.0, 0.5)
        over(c, m)
        paint(c, m, WOOD)
    c.outline(OL)
    return c


def fireball():
    """A ball of fire coming down across the square, its tail torn into three tongues, embers beside it."""
    c = Canvas(N, N)
    bx, by = 11.5, 20.5
    for k, col in ((1.0, FIRE[4]), (0.86, FIRE[3]), (0.66, FIRE[2]), (0.44, FIRE[1])):
        ball = ellipse(N, N, bx, by, 9.8 * k, 9.8 * k)
        for side, reach, thick, bend in ((-6.0, 14.5, 4.4, -1.6), (0.4, 24.5, 5.6, 1.8), (6.0, 15.5, 4.2, -1.2)):
            far = reach * (0.45 + 0.55 * k)
            points = [tilted(bx, by, far * t, side * (0.85 + 0.35 * t) * min(1, k + 0.25) + bend * np.sin(t * 6.0))
                      for t in np.linspace(0, 1, 9)]
            ball |= capsule(N, N, points, (thick + 1.0) * k, 0.3)
        c.fill(ball, col)
    c.fill(ellipse(N, N, bx - 1.6, by + 1.6, 3.4, 3.4), FIRE[0])
    put(c, [(27, 14), (28, 13), (15, 3), (14, 4)], FIRE[2])
    put(c, [(28, 14), (15, 4)], FIRE[1])
    c.outline(OL)
    return c


def spark():
    """Spark: a small blue-white star of light and two motes off it, most of the square left empty: far less than Fireball."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    cx, cy = 17.5, 14.5
    x, y = np.abs(xx - cx), np.abs(yy - cy)
    for k, col in ((1.0, SPARK[3]), (0.78, SPARK[2]), (0.56, SPARK[1]), (0.34, SPARK[0])):
        c.fill((x / (10.5 * k)) ** 0.62 + (y / (10.5 * k)) ** 0.62 <= 1, col)
    put(c, [(10, 21), (24, 8)], SPARK[2])
    c.outline(OL)
    return c


def class_icon_elemental_mage():
    """16x16: the elemental mage's roundel, the warrior's steel ring round a deep blue disc: a flame on a staff's top."""
    c = Canvas(16, 16)
    yy, xx = grid(16, 16)
    d = np.sqrt((xx - 7.5) ** 2 + (yy - 7.5) ** 2)
    c.fill(d <= 7.6, OUT)
    c.fill(d <= 6.6, M[3])
    c.fill((d <= 6.6) & (xx + yy < 14), M[4])
    c.fill(d <= 5.5, (34, 42, 92))
    c.fill((d <= 5.5) & (xx + yy < 13), (50, 64, 128))
    put(c, [(7, 10), (7, 11), (7, 12)], WOOD[0])
    put(c, [(8, 10), (8, 11), (8, 12)], WOOD[2])
    put(c, [(6, 9), (9, 9), (5, 8), (10, 8)], WOOD[1])
    put(c, [(7, 2), (7, 3), (6, 4), (8, 4), (5, 5), (9, 4), (9, 5), (5, 6), (10, 5), (10, 6), (5, 7), (10, 7), (6, 8), (9, 8)], FIRE[3])
    put(c, [(7, 4), (6, 5), (8, 5), (6, 6), (9, 6), (6, 7), (9, 7), (7, 8), (8, 8)], FIRE[2])
    put(c, [(7, 5), (7, 6), (8, 6), (7, 7), (8, 7)], FIRE[1])
    put(c, [(7, 7)], FIRE[0])
    return c


ITEMS = {"wooden_staff": wooden_staff}
SKILLS = {"double_strike": double_strike, "second_spin": second_spin, "bursting_shot": bursting_shot, "fireball": fireball,
          "blade_storm": blade_storm, "cleave": cleave, "spark": spark}
