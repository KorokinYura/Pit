"""The swamp: wet black ground, drowned trees hung with moss, black moss on its stones, Sedge's hut on stilts and the planks to it.

The water is the living world's (art/field/water.py, the look `marsh`), and so are its reeds and lily pads.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "field")]
import numpy as np  # noqa: E402

from gen import Canvas, TH, TW, pick, ramp  # noqa: E402
from village_art import THATCH, WOOD, Building, Prop3D, beam, cylinder, ellipsoid_pts, rod  # noqa: E402

PEAT = ramp("#14150f", "#1d1e15", "#28281c", "#343324", "#413f2d", "#504d38", "#615d45")
WET_BARK = ramp("#100e0c", "#1a1714", "#27221d", "#373029", "#484037", "#5b5247", "#70665a")
BLACK_MOSS = ramp("#050705", "#090d09", "#0f140f", "#171d16", "#212a1f", "#303a2b", "#455139")
GRAY_MOSS = ramp("#20241b", "#2e3426", "#3f4732", "#525c40", "#687350", "#808b63", "#9aa37b")
GRAY_WOOD = ramp("#1a1713", "#2a251e", "#3c352b", "#50473a", "#655a4a", "#7c705d", "#948873")
CAP = ramp("#2c1c26", "#48303c", "#674855", "#87646c", "#a78687", "#c6aaa4")


def peat_tile(seed):
    """Black earth that holds water: soft lumps, here a shine, there a root."""
    import field_art as fa
    rng = np.random.default_rng(seed)
    cv, grain, turn = Canvas(TW, TH), rng.uniform(-.05, .05, (TH, TW)), rng.uniform(0, 6, 4)
    pools = [(rng.uniform(14, 50), rng.uniform(8, 24), rng.uniform(2.5, 6)) for _ in range(int(rng.integers(0, 3)))]
    moss = [(rng.uniform(8, 56), rng.uniform(5, 27), rng.uniform(1.4, 3.4)) for _ in range(int(rng.integers(2, 6)))]
    for y in range(TH):
        for x in range(TW):
            if not fa.DMASK[y, x]:
                continue
            shade = .44 + grain[y, x] + .05 * math.sin(x * .31 + turn[0]) * math.sin(y * .7 + turn[1]) + .03 * math.sin(x * .12 - y * .4 + turn[2])
            color = pick(PEAT, shade)
            for cx, cy, r in moss:
                if math.hypot(x - cx, (y - cy) * 1.7) < r + .8 * math.sin(x * 1.9 + y):
                    color = pick(GRAY_MOSS, .28 + grain[y, x] * 2 + .08 * (y < cy))
            for cx, cy, r in pools:
                far = math.hypot(x - cx, (y - cy) * 2.1)
                if far < r:
                    color = pick(PEAT, .16 + .34 * (far < r * .5 and y < cy))
                elif far < r + 1.2 and y >= cy:
                    color = pick(PEAT, .66)
            cv.put(x, y, color)
    return cv


def _strand(p, top, long, rng, pal):
    """Moss that hangs from a bough, a few threads of unequal length, thinner to their ends."""
    u, v, z = top
    for k in range(int(rng.integers(2, 5))):
        du, dv, reach, thick = rng.uniform(-2.2, 2.2), rng.uniform(-2.2, 2.2), long * rng.uniform(.25, 1), rng.uniform(.6, 1.25)
        low = (u + du * 1.6 + rng.uniform(-1, 1), v + dv * 1.6, max(3, z - reach))
        rod(p, (u + du, v + dv, z + .6), low, 1, pal, lambda th, t, k=k: .10 * np.sin(t * .9 + th * 2 + k) + .06, rfun=lambda t, a=thick: a * (1 - .8 * t) + .15, step=.45)


def drowned_tree(seed, height=150, moss=BLACK_MOSS, size=1.0):
    """A dead trunk swollen at the foot, standing on its roots, a few crooked boughs with moss hanging from them."""
    rng, p = np.random.default_rng(seed), Prop3D()
    p.ground_disc(2, 0, 20 * size, step=.7)
    bark = lambda around, along, k=rng.uniform(0, 6): .10 * np.sin(around * 9 + along * .05 + k) + .06 * np.sin(along * .22 + around * 2 + k) - .03
    points, lean = [(0.0, 0.0, 0.0)], rng.uniform(-.10, .10, 2)
    for k in range(1, 7):
        u, v, _ = points[-1]
        points.append((u + lean[0] * height / 6 + rng.uniform(-2.5, 2.5), v + lean[1] * height / 6 + rng.uniform(-2.5, 2.5), height * k / 6))
    thick = lambda share: size * (7.4 * (1 - share) ** .8 + 1.5 + 9.0 * max(0, 1 - share * 5.5) ** 1.6)
    for k, (a, b) in enumerate(zip(points, points[1:])):
        rod(p, a, b, 1, WET_BARK, bark, rfun=lambda t, k=k: thick((k + t) / 6), step=.45)
    for way in np.linspace(0, 2 * math.pi, 7)[:-1] + rng.uniform(-.3, .3, 6):      # roots that stand over the water
        reach = rng.uniform(20, 30) * size
        knee = (reach * .55 * math.cos(way), reach * .55 * math.sin(way), 11 * size)
        rod(p, (0, 0, 20 * size), knee, 1, WET_BARK, bark, rfun=lambda t: size * (4.4 - 1.4 * t), step=.45)
        rod(p, knee, (reach * math.cos(way), reach * math.sin(way), -1), 1, WET_BARK, bark, rfun=lambda t: size * (3.0 - 1.4 * t), step=.45)
    limb = lambda a, b, thick, end: rod(p, a, b, 1, WET_BARK, bark, rfun=lambda t: size * (thick + (end - thick) * t), step=.45)
    count = int(rng.integers(7, 10))
    for k in range(count):
        share = .36 + .62 * (k + rng.uniform(0, .8)) / count
        u, v, z = np.array(points[int(share * 6)]) * (1 - share * 6 % 1) + np.array(points[min(6, int(share * 6) + 1)]) * (share * 6 % 1)
        way, long = k * 2.4 + rng.uniform(-.5, .5), rng.uniform(34, 58) * size * (1.3 - .75 * share)
        at, heading, rise = (u, v, z), way, rng.uniform(.1, .7)
        for part, (thick, end) in enumerate(((3.1, 2.2), (2.2, 1.4), (1.4, .5))):
            step = long * (.42, .33, .25)[part]
            tip = (at[0] + step * math.cos(heading), at[1] + step * math.sin(heading), at[2] + step * rise)
            limb(at, tip, thick, end)
            if part:        # a twig off the bend
                side = heading + rng.choice((-1, 1)) * rng.uniform(.6, 1.1)
                twig = (at[0] + step * .8 * math.cos(side), at[1] + step * .8 * math.sin(side), at[2] + step * rng.uniform(.1, .8))
                limb(at, twig, end, .4)
                if rng.random() < .6:
                    _strand(p, twig, rng.uniform(8, 26) * size, rng, moss)
            for share_on in (.3, .75):
                if part and rng.random() < .75:
                    _strand(p, tuple(np.array(at) * (1 - share_on) + np.array(tip) * share_on), rng.uniform(10, 44) * size, rng, moss)
            at, heading, rise = tip, heading + rng.uniform(-.6, .6), rise + rng.uniform(-.7, .25)
    return p.render()


def stump_roots(seed):
    """What is left of a fallen one: a broken stump on its roots under black moss."""
    rng, p = np.random.default_rng(seed), Prop3D()
    p.ground_disc(1, 0, 15)
    bark = lambda around, along, k=rng.uniform(0, 6): .10 * np.sin(around * 8 + k) + .05 * np.sin(along * .4)
    rod(p, (0, 0, 0), (1, 1, 20), 1, WET_BARK, bark, rfun=lambda t: 12 - 4.5 * t)
    for k in range(6):
        way = k * 1.05 + rng.uniform(-.2, .2)
        rod(p, (7 * math.cos(way), 7 * math.sin(way), 18), (8 * math.cos(way), 8 * math.sin(way), 20 + rng.uniform(3, 13)), 1, WET_BARK, rfun=lambda t: 2.8 * (1 - t) + .3)
        rod(p, (6 * math.cos(way), 6 * math.sin(way), 9), (24 * math.cos(way), 24 * math.sin(way), -1), 1, WET_BARK, bark, rfun=lambda t: 4 - 2.4 * t)
    for _ in range(26):
        way, z = rng.uniform(0, 6.28), rng.uniform(10, 21)
        r = rng.uniform(1.8, 3.8)
        q, normals, ways = ellipsoid_pts(np.array([9 * math.cos(way), 9 * math.sin(way), z], np.float32), (r, r, r * .8), n=int(200 * r), rng=rng)
        p.solid(q, normals, None, BLACK_MOSS, .12 * np.sin(ways[:, 0] * 9) * np.sin(ways[:, 2] * 8))
    return p.render()


def black_moss(seed, stones=3):
    """Stones overgrown with the moss that is gathered here: black, a little green where the light falls, pale threads on its crests."""
    rng, p = np.random.default_rng(seed), Prop3D()
    p.ground_disc(1, 0, 13)
    for k in range(stones):
        way = k * 2.3 + rng.uniform(0, .8)
        r, u, v = rng.uniform(6, 10) * (1 - .16 * k), 7.5 * (k > 0) * math.cos(way), 7.5 * (k > 0) * math.sin(way)
        lump = lambda d, s=rng.uniform(0, 6): 1 + .10 * np.sin(d[:, 0] * 5 + s) * np.sin(d[:, 1] * 6) + .06 * np.sin(d[:, 2] * 9 + s)
        q, normals, ways = ellipsoid_pts(np.array([u, v, r * .5], np.float32), (r, r, r * .85), n=int(900 * r), rng=rng, lump=lump)
        p.solid(q, normals, None, BLACK_MOSS, .16 * np.sin(ways[:, 0] * 16 + ways[:, 2] * 9) * np.sin(ways[:, 1] * 15) + .05)
        for _ in range(int(r * 1.1)):
            way, high = rng.uniform(0, 6.28), rng.uniform(.3, 1)
            at = np.array([u + r * .9 * math.cos(way) * math.sqrt(1 - high ** 2), v + r * .9 * math.sin(way) * math.sqrt(1 - high ** 2), r * .5 + r * .85 * high])
            rod(p, at, at + (rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(2, 4)), .42, GRAY_MOSS[:5])
    return p.render()


def swamp_caps(seed):
    """Pale violet mushrooms in a ring of wet moss."""
    rng, p = np.random.default_rng(seed), Prop3D()
    p.ground_disc(0, 0, 9)
    for _ in range(7):
        u, v, high, r = rng.uniform(-9, 9), rng.uniform(-8, 8), rng.uniform(5, 14), rng.uniform(2.4, 5)
        rod(p, (u, v, 0), (u + 1, v, high), .9, ramp("#4a4438", "#6e6654", "#928972", "#b4aa90"))
        cylinder(p, u + 1, v, high - 1, r * .7, lambda z, r=r: r * math.sqrt(max(0.02, 1 - (z / (r * .72)) ** 2)), CAP, lambda th, z: .05 * np.sin(th * 5))
    return p.render()


def sunken_boat(seed=3):
    """A flat boat that took water, its bow in the mud."""
    p = Prop3D()
    p.ground_shadow(-26, -9, 54, 20)
    half = lambda t: 9.6 * math.sin(math.pi * min(1, (t + .12) / 1.05)) ** .6
    for k in range(40):
        t0, t1 = k / 40, (k + 1) / 40
        u0, u1, rise = -28 + 56 * t0, -28 + 56 * t1, lambda t: 2.5 + 7 * max(0, .25 - t) * 3
        for side in (-1, 1):
            for z in (0, 3.4, 6.8):
                beam(p, (u0, side * half(t0) * (.72 + .04 * z), z + rise(t0)), (u1, side * half(t1) * (.72 + .04 * z), z + rise(t1)), 1.4, 3.2, GRAY_WOOD, light=.05 - .05 * (z == 3.4))
        beam(p, (u0, -half(t0) * .7, .6 + rise(t0)), (u0, half(t0) * .7, .6 + rise(t0)), 1.6, 1, GRAY_WOOD, light=-.24)
    for u in (-8, 10):
        beam(p, (u, -8, 8.5), (u, 8, 8.5), 4.5, 1.6, GRAY_WOOD, seed=int(u) + 20, light=.06)
    beam(p, (4, -12, 11), (-22, 9, 10), 1.5, 1.5, WOOD, seed=4)
    return p.render()


def walkway(way, seed=0):
    """A cell of planks on short posts, along x ("x") or y ("y"), level with the bank."""
    rng, p = np.random.default_rng(seed), Prop3D()
    put = (lambda u, v, z: (u, v, z)) if way == "x" else (lambda u, v, z: (v, u, z))
    for v in (-11, 11):
        for u in (-12, 10):
            beam(p, put(u, v, 0), put(u, v, 3), 3, 3, WET_BARK, seed=seed)
        beam(p, put(-16, v, 3.6), put(16, v, 3.6), 2.4, 2, GRAY_WOOD, seed=seed + 2, light=-.2)
    for k in range(5):
        u = -12.8 + 6.4 * k
        beam(p, put(u, -14.5 + rng.uniform(-1.5, 1.5), 5.4), put(u + rng.uniform(-.6, .6), 14.5 + rng.uniform(-1.5, 1.5), 5.4), 5.7, 1.6, GRAY_WOOD, seed=seed + k + 5, light=rng.uniform(-.06, .05))
    return p.render(outline=False)




LIFT = 22


def hut(W=3, H=3):
    """(the picture, its near corner from the left and from the top) of Sedge's hut, a picture of its own lifted onto its posts."""
    from PIL import Image
    from village_art import cropped
    b = Building("sedge_hut", W, H, 40, "logs", "thatch", 54, seed=307, openings=[("u", 1.1, "door", 0), ("u", 2.3, "window", 0), ("v", 1.5, "window", 0)], chimney=(2.1, .8, 40 + 54),
                 wall_pal=GRAY_WOOD, roof_pal=[np.array(tone) * (.66, .70, .62) for tone in THATCH], base=0)
    b.glow = True
    picture, _, (fx, fy) = cropped(b)
    p = Prop3D()
    edge = 32
    for u in np.arange(-22, W * edge + 4, 2.0):
        p.shadow.extend((u, v) for v in np.arange(-22, H * edge + 4, 2.0))
    for u in (4, W * edge / 2, W * edge - 4):
        for v in (4, H * edge / 2, H * edge - 4):
            rod(p, (u, v, -.5), (u, v, LIFT), 3.4, WET_BARK, lambda th, t: .08 * np.sin(th * 7) - .2 * (t < 6))
    for a, c in (((2, 2), (W * edge - 2, 2)), ((2, 2), (2, H * edge - 2))):
        beam(p, (*a, 5), (*c, LIFT - 3), 2.2, 2.2, WET_BARK, seed=3)
    for k in range(int((W * edge + 20) // 6)):       # the porch's planks go round the two near sides
        u = -19 + 6 * k
        beam(p, (u, -19, LIFT), (u, 2, LIFT), 5.4, 2, GRAY_WOOD, seed=k, light=.03 * (k % 3 - 1))
    for k in range(int((H * edge) // 6)):
        v = 5 + 6 * k
        beam(p, (-19, v, LIFT), (2, v, LIFT), 5.4, 2, GRAY_WOOD, seed=k + 30, light=.03 * (k % 3 - 1))
    for u, v in ((-17, -17), (-17, H * edge - 4), (W * edge - 4, -17), (18, -17), (52, -17)):
        rod(p, (u, v, -.5), (u, v, LIFT + 20 if u != 18 and u != 52 else LIFT + 18), 2.0, WET_BARK)
    for a, c in (((-17, -17), (-17, H * edge - 4)), ((-17, -17), (18, -17)), ((52, -17), (W * edge - 4, -17))):
        beam(p, (*a, LIFT + 16), (*c, LIFT + 16), 1.8, 1.8, GRAY_WOOD, seed=8, light=.06)
    for k in range(5):       # the steps down to the ground
        z = LIFT - 4 - 4.2 * k
        beam(p, (20, -23 - 4.6 * k, z), (50, -23 - 4.6 * k, z), 4.8, 1.8, GRAY_WOOD, seed=k + 50, light=.05)
    for u in (20, 50):
        beam(p, (u, -20, LIFT - 2), (u, -44, 0), 2, 2.4, WET_BARK, seed=6)
    for u, pal in ((60, ramp("#26361f", "#3a4f2b", "#55703a", "#77914e")), (70, ramp("#4a3c1e", "#6e5a2c", "#96803e", "#b8a256")), (80, ramp("#26361f", "#3a4f2b", "#55703a", "#77914e"))):
        rod(p, (u, -17, LIFT + 15), (u, -18, LIFT + 5), 1, pal, lambda th, t: .16 * np.sin(th * 5 + t), rfun=lambda t: .7 + 2.3 * t)       # herbs hung to dry
    under, (px, py) = p.render()
    under = under.image()
    py = under.height - py          # from the top, as the house's
    left, top = max(px, fx), max(py, fy + LIFT)
    wide, high = int(left + max(under.width - px, picture.width - fx)), int(top + max(under.height - py, picture.height - fy - LIFT))
    out = Image.new("RGBA", (wide + 2, high + 2))
    corner = int(left), int(top)
    out.alpha_composite(under, (round(corner[0] - px), round(corner[1] - py)))
    out.alpha_composite(picture, (round(corner[0] - fx), round(corner[1] - LIFT - fy)))
    near = _near_rails(p, px, py, under.size)       # the porch's rails and herbs stand before the walls
    out.alpha_composite(near, (round(corner[0] - px), round(corner[1] - py)))
    return out, corner


def _near_rails(p, px, py, size):
    """What stands on the porch before the walls, alone."""
    from PIL import Image
    points = np.concatenate(p.pts)
    keep = points[(points[:, 2] > LIFT + 1.2) & ((points[:, 0] < -1) | (points[:, 1] < -1))]
    q = Prop3D()
    q.pts = [keep]
    cv, (qx, qy) = q.render()
    out = Image.new("RGBA", size)
    out.alpha_composite(cv.image(), (max(0, round(px - qx)), max(0, round(py - (cv.h - qy)))))
    return out


PROPS = {"drowned_tree_a": lambda: drowned_tree(1), "drowned_tree_b": lambda: drowned_tree(5, 118, GRAY_MOSS, .85), "drowned_tree_c": lambda: drowned_tree(9, 172, BLACK_MOSS, 1.08),
         "stump_roots_a": lambda: stump_roots(2), "stump_roots_b": lambda: stump_roots(7), "black_moss_a": lambda: black_moss(1), "black_moss_b": lambda: black_moss(4, 2), "black_moss_c": lambda: black_moss(6, 4),
         "swamp_caps": lambda: swamp_caps(3), "sunken_boat": sunken_boat}
