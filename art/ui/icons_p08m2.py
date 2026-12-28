"""Plan 08 M2 icons: the rat king's fang and the trophies of the outpost's beasts."""
import numpy as np

from icons import N, OL, brush_tail, paint, put
from pix import Canvas, dilate, ellipse, grid, polygon

IVORY = [(255, 248, 220), (232, 214, 164), (190, 160, 104), (128, 96, 60)]
BONE = [(244, 236, 214), (212, 198, 168), (164, 146, 118), (108, 92, 76)]
GUM = [(226, 92, 88), (168, 36, 46), (104, 16, 34)]
SCALES = [(196, 204, 110), (142, 158, 70), (96, 116, 52), (58, 74, 38)]
BELLY = [(240, 228, 176), (206, 188, 126)]


def kings_fang():
    """The rat king's front tooth, as long as a knife: one curved ivory fang, its edge at the top right, cracked and
    yellow toward the root, where raw gum still sticks."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    outer = [(4.5, 20.5), (6, 14), (10.5, 8.5), (17, 4.5), (24, 2.8), (29.5, 3.2)]
    inner = [(25.5, 7), (20.5, 11), (17, 16), (14.5, 22), (12.5, 27)]
    tooth = polygon(N, N, outer + inner + [(7, 25.5)])
    c.fill(tooth, IVORY[1])
    rim = tooth & ~np.roll(tooth, (1, 1), (0, 1))               # the lit upper left edge
    c.fill(dilate(rim, 1) & tooth, IVORY[0])
    under = tooth & ~np.roll(tooth, (-2, -2), (0, 1))
    c.fill(under, IVORY[2])
    c.fill(tooth & ~np.roll(tooth, (-1, -1), (0, 1)), IVORY[3])
    c.fill(tooth & (yy - xx > 9) & ~under & ~rim, IVORY[2])     # yellowed toward the root
    crack = [(12, 12), (13, 13), (13, 14), (14, 15), (9, 17), (10, 18), (11, 18)]
    put(c, crack, IVORY[3])
    gum = ellipse(N, N, 8.4, 24.6, 5.6, 4.0) | ellipse(N, N, 5.6, 22.4, 2.8, 2.6) | ellipse(N, N, 12.0, 26.6, 2.4, 2.2)
    c.fill(gum, GUM[1])
    c.fill(gum & ~np.roll(gum, (1, 1), (0, 1)), GUM[0])
    c.fill(gum & ~np.roll(gum, (-1, -1), (0, 1)), GUM[2])
    put(c, [(7, 24), (8, 24), (10, 25)], GUM[0])
    c.outline(OL)
    return c


def fox_tail():
    """A fox's tail: a rusty red brush hanging the other way round from the wolf's, with a big white tip."""
    fur = [(250, 170, 92), (222, 118, 50), (180, 80, 34), (122, 50, 28)]
    return brush_tail("fox_tail", ((27.0, 27.0), (23.0, 12.0), (5.0, 5.5)), fur, [(248, 226, 196), (222, 182, 140)], ((226, 214, 200), (255, 250, 240)))


def viper_skin():
    """A viper's shed skin: a flat olive band laid in an S, a dark zigzag down its back, a pale rim of belly scales, wide
    and torn open at the neck (top left), thin at the tail (bottom right)."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    turn = lambda cx, cy, r, a0, a1: [(cx + r * 1.15 * np.cos(np.radians(a)), cy + r * np.sin(np.radians(a))) for a in np.linspace(a0, a1, 40)]
    line = lambda a, b: [(a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t) for t in np.linspace(0, 1, 40)]
    path = line((5, 6), (21, 6)) + turn(21, 11, 5, -90, 90) + line((21, 16), (11, 16)) + turn(11, 21, 5, 270, 90) + line((11, 26), (29, 26.5))
    px, py = np.array(path).T
    run = np.concatenate([[0], np.cumsum(np.hypot(np.diff(px), np.diff(py)))])
    tx, ty = np.gradient(px), np.gradient(py)
    tl = np.hypot(tx, ty) + 1e-6
    d2 = (xx[..., None] - px) ** 2 + (yy[..., None] - py) ** 2
    i = d2.argmin(-1)
    side = ((xx - px[i]) * ty[i] - (yy - py[i]) * tx[i]) / tl[i]
    t = run[i] / run[-1]
    r = np.where(t < 0.72, 3.5, 3.5 - (t - 0.72) / 0.28 * 2.7)
    skin = np.sqrt(d2.min(-1)) <= r
    c.fill(skin, SCALES[1])
    c.fill(skin & ~np.roll(skin, (1, 1), (0, 1)), SCALES[0])
    c.fill(skin & ~np.roll(skin, (-1, -1), (0, 1)), BELLY[1])     # the belly's pale rim, away from the light
    wave = (np.abs(run[i] / 6.5 % 1.0 - 0.5) * 4 - 1) * r * 0.42  # the zigzag down the back
    c.fill(skin & (np.abs(side - wave) <= 0.95), SCALES[3])
    neck = skin & (xx < 5)
    c.fill(neck, BELLY[0])
    c.fill(neck & (yy > 6), BELLY[1])
    c.outline(OL)
    return c


def rat_skull():
    """A big rat's skull from the side, its nose to the right: a long low braincase, a black eye socket, two long yellow
    front teeth."""
    c = Canvas(N, N)
    yy, xx = grid(N, N)
    cheek = polygon(N, N, [(9, 20), (22, 18.5), (25, 21), (18, 25.5), (10, 25)])   # the lower jaw, behind
    paint(c, cheek, [BONE[1], BONE[2], BONE[2], BONE[3]])
    skull = ellipse(N, N, 10.5, 13.5, 8.2, 7.2) | polygon(N, N, [(10, 6.8), (19, 9), (28, 13), (29.5, 17), (27, 19.5), (12, 20.5)])
    c.fill(dilate(skull) & c.mask & ~skull, OL)
    paint(c, skull, BONE)
    socket = ellipse(N, N, 15.6, 13.4, 3.0, 2.6)
    c.fill(socket, (40, 28, 34))
    c.fill(socket & (yy > 14.6), (74, 54, 54))
    c.fill(ellipse(N, N, 27.0, 14.6, 1.3, 1.1), (56, 40, 42))
    put(c, [(6, 11), (7, 12), (7, 13), (8, 14)], BONE[3])        # a crack
    put(c, [(18, 18), (20, 18), (22, 18)], BONE[3])              # cheek teeth
    upper = polygon(N, N, [(25.5, 18.5), (29.5, 17), (29.8, 22), (28, 27), (26.6, 27), (27, 22)])
    c.fill(dilate(upper) & c.mask & ~upper, OL)
    c.fill(upper, (226, 172, 78))
    c.fill(upper & (xx < 27.6), (178, 122, 52))
    lower = polygon(N, N, [(22, 22), (24.6, 21), (25.4, 25.5), (24, 26.5)])
    c.fill(lower, (178, 122, 52))
    c.outline(OL)
    return c


ITEMS = {"kings_fang": kings_fang, "fox_tail": fox_tail, "viper_skin": viper_skin, "rat_skull": rat_skull}
