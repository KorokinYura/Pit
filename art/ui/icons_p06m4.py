"""Plan 06 M4 icons: the mana potion, the sapphire ring, the jade necklace and the warrior's two stances."""
import numpy as np
from pix import Canvas, ellipse, rect, polygon, grid, dilate, capsule
from icons import N, OL, STEEL, GOLDM, paint, put, great_axe

SAPPHIRE = [(168, 214, 255), (74, 136, 232), (36, 76, 176), (18, 38, 104)]
JADE = [(190, 244, 196), (92, 192, 124), (42, 132, 84), (18, 78, 56)]
SILVER = [(244, 246, 252), (190, 196, 212), (130, 136, 156), (78, 82, 102)]
FLAME = [(255, 226, 120), (246, 146, 46), (206, 58, 34), (128, 22, 28)]
BLUE_PAINT = [(120, 162, 214), (72, 112, 172), (46, 74, 126), (28, 46, 84)]


def mana_potion():
    """A tall faceted vial of glowing blue draught with a crystal stopper: told from the round red healing potion and
    the conical rage flask by its shape as well as its color."""
    c = Canvas(N, N)
    yy, xx = np.mgrid[0:N, 0:N]
    glass = [(150, 172, 196), (98, 116, 142), (62, 74, 98), (40, 46, 66)]
    body = polygon(N, N, [(13, 10), (19, 10), (24, 14), (24, 27), (21, 31), (11, 31), (8, 27), (8, 14)])
    paint(c, body, glass)
    liquid = body & (yy >= 15)
    # Three facets of the draught: lit left, bright middle, shaded right.
    c.fill(liquid & (xx < 12), (74, 148, 244))
    c.fill(liquid & (xx >= 12) & (xx < 20), (48, 112, 224))
    c.fill(liquid & (xx >= 20), (26, 58, 150))
    c.fill(liquid & (yy >= 27), (26, 58, 150))
    c.fill(liquid & (yy >= 27) & (xx < 20), (34, 82, 188))
    c.fill(liquid & ((xx == 12) | (xx == 19)) & (yy < 27), (132, 198, 255))
    c.fill(liquid & (yy == 15), (168, 220, 255))
    c.fill(liquid & (yy == 15) & (xx > 18), (92, 160, 240))
    star = [(16, 19), (16, 20), (16, 21), (16, 22), (16, 23), (14, 21), (15, 21), (17, 21), (18, 21)]
    put(c, star, (178, 226, 255))
    put(c, [(16, 21), (16, 20), (15, 21)], (255, 255, 255))
    put(c, [(14, 25), (18, 17), (10, 24)], (150, 208, 255))
    neck = rect(N, N, 13, 8, 18, 10)
    paint(c, neck, glass)
    band = rect(N, N, 12, 7, 19, 8)
    c.fill(band, GOLDM[1])
    c.fill(band & (xx < 15), GOLDM[0])
    c.fill(band & (xx > 17), GOLDM[2])
    stop = polygon(N, N, [(16, 0), (20, 3), (18, 7), (14, 7), (12, 3)])
    c.fill(stop, SAPPHIRE[1])
    c.fill(stop & (xx < 15), SAPPHIRE[0])
    c.fill(stop & (xx > 17), SAPPHIRE[2])
    put(c, [(9, 17), (9, 18), (9, 19), (9, 20), (9, 21)], (232, 244, 255))
    c.outline(OL)
    return c


def sapphire_ring():
    """A slim silver band at an angle, a big cut sapphire in four claws standing on it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    outer = ((xx - 16) / 11.5) ** 2 + ((yy - 20) / 9.5) ** 2 <= 1
    inner = ((xx - 16) / 8.4) ** 2 + ((yy - 20.6) / 6.4) ** 2 <= 1
    band = outer & ~inner
    paint(c, band, SILVER)
    c.fill(band & (yy > 20) & (((xx - 16) / 9.8) ** 2 + ((yy - 20.4) / 7.8) ** 2 <= 1), SILVER[3])
    put(c, [(6, 16), (7, 15)], (255, 255, 255))
    seat = polygon(N, N, [(10, 12), (22, 12), (19, 16), (13, 16)])
    c.fill(dilate(seat) & ~seat & c.mask, OL)
    paint(c, seat, SILVER[1:] + [(52, 54, 72)])
    # The stone: a cut octagon with a flat table, its facets by side.
    stone = polygon(N, N, [(12, 2), (20, 2), (24, 6), (24, 9), (19, 14), (13, 14), (8, 9), (8, 6)])
    table = polygon(N, N, [(13, 4), (19, 4), (21, 6), (21, 8), (18, 10), (14, 10), (11, 8), (11, 6)])
    c.fill(dilate(stone) & ~stone, OL)
    c.fill(stone, SAPPHIRE[2])
    c.fill(stone & (yy < 5), SAPPHIRE[1])
    c.fill(stone & (xx < 12) & (yy < 10), SAPPHIRE[1])
    c.fill(stone & (xx + yy > 29), SAPPHIRE[3])
    c.fill(table, SAPPHIRE[1])
    c.fill(table & (xx + yy < 20), SAPPHIRE[0])
    c.fill(table & (xx + yy > 26), SAPPHIRE[2])
    put(c, [(12, 5), (13, 5), (12, 6)], (255, 255, 255))
    put(c, [(9, 10), (22, 10), (10, 11), (21, 11)], SILVER[0])
    c.outline(OL)
    return c


def jade_necklace():
    """A cord with a round carved jade disc, a hole in its middle, two jade beads beside it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    s = np.linspace(-1.0, 1.0, 81)
    path = [(16 + 11.5 * v, 15.5 - 13 * (1 - (1 - v * v) ** 0.55)) for v in s]
    cord = capsule(N, N, path, 0.9)
    paint(c, cord, [(176, 96, 62), (140, 66, 44), (100, 42, 32), (66, 26, 24)])
    for bx, by in ((7.5, 11.5), (24.5, 11.5)):
        b = ellipse(N, N, bx, by, 2.4, 2.4)
        c.fill(dilate(b) & ~b, OL)
        paint(c, b, JADE)
    cap = rect(N, N, 14, 13, 17, 16)
    disc = ellipse(N, N, 16, 22.5, 7.4, 7.4)
    hole = ellipse(N, N, 16, 22.5, 2.3, 2.3)
    c.fill(dilate(disc | cap) & ~(disc | cap), OL)
    paint(c, cap, GOLDM)
    paint(c, disc, JADE)
    d = np.sqrt((xx - 16) ** 2 + (yy - 22.5) ** 2)
    groove = disc & (d > 4.4) & (d <= 5.2)
    c.fill(groove, JADE[2])
    c.fill(groove & (xx + yy > 40), JADE[3])
    c.fill(dilate(hole) & disc, JADE[3])
    c.rgba[hole] = 0
    put(c, [(11, 18), (12, 17), (11, 19)], (240, 255, 240))
    c.outline(OL)
    return c


def berserker_stance():
    """A great axe raised in a blaze: ragged red and orange tongues of rage behind it."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)

    def tongues(k, base):
        pts = [(20, base), (12, base)]
        for i, (x, top) in enumerate(((3, 14), (6, 20), (7, 6), (11, 13), (14, 1), (18, 10), (22, 3), (24, 13), (29, 8),
                                      (27, 20))):
            pts.append((16 + (x - 16) * k, 24 + (top - 24) * k))
        return polygon(N, N, pts) | (ellipse(N, N, 16, 21, 11.5 * k, 9.5 * k))
    for k, col in ((1.0, FLAME[3]), (0.86, FLAME[2]), (0.64, FLAME[1]), (0.4, FLAME[0])):
        c.fill(tongues(k, 24 + 5 * k), col)
    a = great_axe()
    m = a.rgba[..., 3] > 0
    c.rgba[m] = a.rgba[m]
    c.outline(OL)
    return c


def guard_stance():
    """A tall steel-rimmed blue shield held front on, a gold cross and a steel boss on its face."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    shape = [(4, 4), (16, 1), (28, 4), (28, 16), (25, 23), (16, 31), (7, 23), (4, 16)]
    rim = polygon(N, N, shape)
    face = polygon(N, N, [(16 + (x - 16) * 0.76, 15.5 + (y - 15.5) * 0.79) for x, y in shape])
    c.fill(dilate(rim) & ~rim, OL)
    paint(c, rim, STEEL[:4])
    c.fill(rim & (xx > 16) & (yy > 16), STEEL[3])
    c.fill(dilate(face) & ~face & rim, STEEL[4])
    c.fill(face, BLUE_PAINT[1])
    c.fill(face & (xx < 16) & (yy < 15), BLUE_PAINT[0])
    c.fill(face & (xx >= 16) & (yy >= 15), BLUE_PAINT[3])
    c.fill(face & (xx >= 16) & (yy < 15), BLUE_PAINT[2])
    c.fill(face & (xx < 16) & (yy >= 15), BLUE_PAINT[1])
    cross = face & (((xx > 14.5) & (xx < 17.5)) | ((yy > 12.5) & (yy < 15.5)))
    c.fill(cross, GOLDM[1])
    c.fill(cross & ((xx > 16.5) & (yy > 15.5) | (yy > 14.5) & (xx > 17.5)), GOLDM[2])
    c.fill(cross & ((xx < 15.6) & (yy < 13) | (yy < 13.6) & (xx < 14.6)), GOLDM[0])
    boss = ellipse(N, N, 16, 14, 3.0, 3.0)
    c.fill(dilate(boss) & ~boss & face, OL)
    paint(c, boss, STEEL[:4])
    c.outline(OL)
    return c


ITEMS = {"mana_potion": mana_potion, "sapphire_ring": sapphire_ring, "jade_necklace": jade_necklace}
SKILLS = {"berserker_stance": berserker_stance, "guard_stance": guard_stance}
