"""The abandoned mine: the settlement's weigh house and its scales, the timbered mouth, rails, carts, lamps that still burn.

Everything stands on the ground or leans on a wall: no beam crosses a gallery, for it would cover who walks under it.
"""
import math
import sys
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "field")]
import numpy as np  # noqa: E402

from cave_art import ROCK  # noqa: E402
from gen import Canvas, TH, TW, pick, ramp  # noqa: E402
from village_art import METAL, PLANKS, TIMBER, WOOD, Building, Prop3D, beam, cylinder, disc, ellipsoid_pts, hanging_sign, hexc, plank_tex, rod, wheel  # noqa: E402

CLIFF = ramp("#191a19", "#292a27", "#3a3a35", "#4c4b44", "#605e54", "#757265", "#8b8778", "#a19c8b", "#b6b09d")
SCREE = ramp("#2b2822", "#38342c", "#464137", "#555043", "#645e50", "#746d5e", "#857e6d")
IRON = ramp("#17161a", "#26252b", "#38383f", "#4e4f57", "#676971", "#85888e", "#a6a9ac")
RUST = ramp("#24130d", "#3c2015", "#5a311e", "#794428", "#965a36", "#b27649", "#c89462")
COAL = ramp("#050507", "#0b0b0e", "#131318", "#1e1e25", "#2c2d35", "#40424c", "#5e616c")
ORE = ramp("#151213", "#211b1c", "#302627", "#44322e", "#5c3d30", "#774c34", "#8f6a50")
OLD_WOOD = ramp("#17120e", "#261d16", "#382b20", "#4c3b2c", "#614c39", "#776049", "#8e765c")
PIT_DARK = np.array([9, 9, 11], np.float32)
FIRE = np.array([255, 178, 84], np.float32)


# ---------- the ground ----------

def scree_tile(seed):
    """Broken stone trodden into gray earth."""
    import field_art as fa
    rng = np.random.default_rng(seed)
    cv, grain, turn = Canvas(TW, TH), rng.uniform(-.06, .06, (TH, TW)), rng.uniform(0, 6, 3)
    stones = [(rng.uniform(6, 58), rng.uniform(4, 28), rng.uniform(.9, 2.6), rng.uniform(-.06, .14)) for _ in range(int(rng.integers(9, 15)))]
    for y in range(TH):
        for x in range(TW):
            if not fa.DMASK[y, x]:
                continue
            shade = .42 + grain[y, x] + .03 * math.sin(x * .23 + turn[0]) * math.sin(y * .5 + turn[1])
            for cx, cy, r, tone in stones:
                far = math.hypot(x - cx, (y - cy) * 1.55)
                if far < r:
                    shade = .62 + tone + .14 * (y < cy) - .05 * (x > cx)
                elif far < r + 1 and y >= cy:
                    shade -= .17
            cv.put(x, y, pick(SCREE, shade))
    return cv


def rails(way, seed=0):
    """A cell of track along x ("x") or y ("y"): two sleepers and two worn rails."""
    p = Prop3D()
    put = (lambda u, v, z: (u, v, z)) if way == "x" else (lambda u, v, z: (v, u, z))
    for k, u in enumerate((-8.0, 8.0)):
        beam(p, put(u, -12, .8), put(u, 12, .8), 4.2, 1.6, OLD_WOOD, seed=seed + k, light=-.10)
    for v in (-7.0, 7.0):
        beam(p, put(-16, v, 2.4), put(16, v, 2.4), 1.8, 2.0, RUST, seed=seed + 9, light=-.20)
    return p.render(outline=False)


def lamp_glow(wide=128, color=FIRE, seed=3):
    """What a lamp throws on the floor, in three steps."""
    rng, cv = np.random.default_rng(seed), Canvas(wide * 2, wide)
    y, x = np.mgrid[:cv.h, :cv.w]
    far = np.hypot(x - wide, (y - wide / 2) * 2) / wide
    way = np.arctan2((y - wide / 2) * 2, x - wide)
    far = far + .03 * np.sin(way * 5 + 1) + .02 * np.sin(way * 9) + rng.uniform(-.012, .012, far.shape)
    cv.a[:] = np.select([far < .36, far < .66, far < .95], [.24, .14, .07], 0)
    cv.rgb[cv.a > 0] = color
    return cv, (wide, wide / 2)


# ---------- what stands in the galleries ----------

def heap(p, pal, radius, height, count, rng, size=(1.6, 4.4), at=(0, 0), shine=0.0):
    """Lumps piled into a cone."""
    for _ in range(count):
        way, far = rng.uniform(0, 2 * math.pi), radius * rng.uniform(0, 1) ** .6
        r, u, v = rng.uniform(*size), at[0] + far * math.cos(way), at[1] + far * math.sin(way)
        z = max(r * .4, height * (1 - far / radius) ** .9 * rng.uniform(.4, 1) - r * .3)
        q, normals, ways = ellipsoid_pts(np.array([u, v, z], np.float32), (r, r * rng.uniform(.7, 1), r * .8), n=int(260 * r), rng=rng)
        p.solid(q, normals * .5 + np.round(ways * 1.6) * .32, None, pal, shine * (rng.random(len(q)) > .97))


def coal_heap(seed):
    p = Prop3D()
    p.ground_disc(1, 0, 17)
    heap(p, COAL, 15, 16, 130, np.random.default_rng(seed), shine=.5)
    return p.render()


def ore_heap(seed):
    p = Prop3D()
    p.ground_disc(1, 0, 16)
    heap(p, ORE, 14, 13, 90, np.random.default_rng(seed), size=(2.0, 5.0), shine=.4)
    return p.render()


def cart(seed, load=None, way="x"):
    """An ore tub on four small wheels, standing on the rails; load: a ramp of lumps."""
    rng, p = np.random.default_rng(seed), Prop3D()
    sw = (lambda u, v: (u, v)) if way == "x" else (lambda u, v: (v, u))
    a, b = sw(30.0, 18.0)
    u0, v0 = -a / 2, -b / 2
    p.ground_shadow(u0 + 1, v0 - 1, a, b + 1)
    for s in (-9, 9):
        for side in (1, -1):
            c = sw(s, side * 7.4)
            axis = sw(0, 1)
            rod(p, (c[0] - axis[0] * 1.2, c[1] - axis[1] * 1.2, 5.0), (c[0] + axis[0] * 1.2, c[1] + axis[1] * 1.2, 5.0), 3.6, IRON, cap=lambda th, rr, r0: np.repeat(IRON[3 if rr > 1.4 else 5][None], len(th), 0))
    board = plank_tex(PLANKS, {"l": .56, "r": .38, "t": .30}, gap=4.4, frame=0.0, a=a, b=b, h=15)
    p.box(u0, v0, 7, a, b, 15, board)
    if load is not None:
        for _ in range(46):
            u, v, r = rng.uniform(u0 + 3, -u0 - 3), rng.uniform(v0 + 3, -v0 - 3), rng.uniform(1.8, 4)
            q, normals, ways = ellipsoid_pts(np.array([u, v, 22 + 3.4 * (1 - (u / a * 2) ** 2) * (1 - (v / b * 2) ** 2)], np.float32), (r, r * .85, r * .8), n=int(240 * r), rng=rng)
            p.solid(q, normals * .5 + np.round(ways * 1.6) * .32, None, load, .5 * (rng.random(len(q)) > .97))
    else:
        p.box(u0 + 1.6, v0 + 1.6, 7, a - 3.2, b - 3.2, 14.2, lambda face, s, t: np.repeat(np.array(OLD_WOOD[0], np.float32)[None], s.size, 0).reshape(*s.shape, 3))
    for z in (8.4, 20.4):       # iron bands round it
        for (x0, y0), (x1, y1) in (((u0 - .3, v0 - .3), (-u0, v0 - .3)), ((u0 - .3, v0 - .3), (u0 - .3, -v0))):
            beam(p, (x0, y0, z), (x1, y1, z), 1.0, 2.0, IRON, light=.04)
    for x, y in ((u0 - .4, v0 - .4), (-u0, v0 - .4), (u0 - .4, -v0)):
        beam(p, (x, y, 7), (x, y, 22.4), 1.6, 1.6, IRON, light=.06)
    return p.render()


def lamp_post(seed=1, is_lit=True):
    """A prop of the gallery with an iron lamp on a hook; the dead keep it burning."""
    p = Prop3D()
    p.ground_disc(1, 0, 6)
    beam(p, (0, 0, -.5), (1, .6, 46), 4.4, 4.4, OLD_WOOD, seed=seed, light=.04)
    beam(p, (0, -1, 41), (-13, -1, 43), 2.4, 2.4, OLD_WOOD, seed=seed + 1)
    beam(p, (0, -1, 33), (-8, -1, 41.6), 1.8, 1.8, OLD_WOOD, seed=seed + 2)
    rod(p, (-11.6, -1, 41), (-11.6, -1, 37), .5, IRON)
    cylinder(p, -11.6, -1, 35.4, 2.2, lambda z: 3.2 - z * 1.1, IRON)
    cylinder(p, -11.6, -1, 28, 1.6, lambda z: 3.3, IRON)
    glass = ramp("#c8701e", "#e88c2c", "#f8ac42", "#ffc860", "#ffe49a") if is_lit else IRON[1:5]
    cylinder(p, -11.6, -1, 29.4, 6.2, lambda z: 2.5, glass, lambda th, z: .2 - .05 * z)
    for way in (2.4, 5.4):
        u, v = -11.6 + 2.9 * math.cos(way), -1 + 2.9 * math.sin(way)
        rod(p, (u, v, 29), (u, v, 36), .45, IRON)
    return p.render()


def prop_post(seed):
    """Timbering at a wall: a post, a cap and a wedge, a second one leaning."""
    p = Prop3D()
    p.ground_shadow(-6, -3, 14, 8)
    beam(p, (-5, 0, -.5), (-5, 0, 62), 6, 6, OLD_WOOD, seed=seed, light=.02)
    beam(p, (-15, 0, 64), (17, 0, 66), 7, 6, OLD_WOOD, seed=seed + 1, light=.04)
    beam(p, (12, -5, -.5), (5, 0, 62), 5, 5, OLD_WOOD, seed=seed + 2)
    beam(p, (-5, -1, 46), (6, -1, 62), 3, 3, OLD_WOOD, seed=seed + 3)
    return p.render()


def mouth_frame():
    """Round the mouth in the cliff, 2.2 cells wide: thick posts, a double lintel, the mine's old lamp-black number."""
    p = Prop3D()
    for side in (-1, 1):
        u = side * 41
        beam(p, (u, 0, -.5), (u - side * 4, 2, 76), 10, 9, OLD_WOOD, seed=3 + side, light=.06)
        beam(p, (u + side * 10, -8, -.5), (u - side * 1, 0, 52), 6, 6, OLD_WOOD, seed=7 + side, light=.03)
        rod(p, (u - side * 2.5, -6, 62), (u - side * 2.5, -6, 69), 5.6, IRON, rfun=lambda t: .4)
    beam(p, (-52, 0, 80), (52, 0, 82), 11, 9, OLD_WOOD, seed=12, light=.08)
    beam(p, (-45, -1, 89), (46, -1, 90), 9, 7, OLD_WOOD, seed=13, light=.05)
    return p.render()


def winch(seed=5):
    """A windlass over a shaft's boards: the drum with its rope, a crank on either end, a bucket."""
    p = Prop3D()
    p.ground_shadow(-20, -12, 42, 24)
    for u in (-18, 18):
        beam(p, (u, -9, -.5), (u, 0, 31), 4, 4, OLD_WOOD, seed=seed + 40 + u)
        beam(p, (u, 9, -.5), (u, 0, 31), 4, 4, OLD_WOOD, seed=seed + 41 + u)
    rod(p, (-22, 0, 29), (22, 0, 29), 1.5, IRON)
    coils = lambda th, t: .14 * np.sin(t * 3.2)
    rod(p, (-13, 0, 29), (13, 0, 29), 5.6, ramp("#3a2e20", "#55442e", "#70593c", "#8b7150", "#a68a66"), coils)
    for u in (-23, 23):
        beam(p, (u, 0, 29), (u, -6, 21), 2, 2, OLD_WOOD, seed=seed)
        rod(p, (u, -6, 21), (u + (5 if u > 0 else -5), -6, 21), 1.2, OLD_WOOD)
    rod(p, (4, -5, 28), (4, -5, 13), .5, ramp("#4a3c2a", "#6a573e", "#8b7150"))
    cylinder(p, 4, -5, 4, 8, lambda z: 4.2 + z * .14, WOOD, lambda th, z: -.14 * (np.sin(th * 9) > .8) + .2 * (np.abs(z - 5.6) < .7))
    return p.render()


def shift_bell():
    """The bell that called the shifts, in its timber stand as high as two men."""
    p = Prop3D()
    p.ground_shadow(-20, -8, 42, 18)
    for u in (-17, 17):
        beam(p, (u, 0, -.5), (u, 0, 66), 5, 5, OLD_WOOD, seed=44 + u, light=.05)
        beam(p, (u * 1.0, -12, -.5), (u, 0, 36), 4, 4, OLD_WOOD, seed=46 + u)
    beam(p, (-24, 0, 68), (24, 0, 68), 6, 6, OLD_WOOD, seed=8, light=.08)
    beam(p, (-17, 0, 54), (-7, 0, 66), 3, 3, OLD_WOOD, seed=9)
    beam(p, (17, 0, 54), (7, 0, 66), 3, 3, OLD_WOOD, seed=10)
    bronze = ramp("#2b1a10", "#4a2e18", "#6e4722", "#93632f", "#b58244", "#d3a662", "#ecca8c")
    shape = lambda z: 12.5 * (.36 + .64 * max(0, 1 - z / 24) ** .8) + 2.2 * max(0, 1 - z / 3) if z < 23 else 3.4
    cylinder(p, 0, 0, 37, 24, shape, bronze, lambda th, z: -.16 * (np.abs(z - 5) < .7) - .12 * (np.abs(z - 15) < .6) + .05 * np.sin(th * 3))
    rod(p, (0, 0, 60), (0, 0, 66), 2.2, IRON)
    rod(p, (0, 0, 39), (0, 0, 32), 1.2, IRON)
    q, normals, _ = ellipsoid_pts(np.array([0, 0, 31.5], np.float32), (2.8, 2.8, 2.8), n=900)
    p.solid(q, normals, None, IRON, 0)
    rod(p, (0, 0, 30), (1, -2, 14), .6, ramp("#4a3c2a", "#6a573e", "#8b7150"))
    return p.render()


def tools(seed):
    """A barrow with a pick and a shovel left on it."""
    p = Prop3D()
    p.ground_shadow(-12, -7, 26, 14)
    tray = plank_tex(PLANKS, {"l": .5, "r": .36, "t": .34}, gap=4, frame=0.0, a=20, b=13, h=6)
    p.box(-9, -6.5, 7, 20, 13, 6, tray)
    for v in (-5, 5):
        beam(p, (11, v, 8), (-22, v, 12), 1.8, 1.8, OLD_WOOD, seed=seed)
        beam(p, (-6, v, 7), (-8, v, 0), 1.8, 1.8, OLD_WOOD, seed=seed + 1)
    wheel(p, 14, 0, 5, 5, spokes=5, thick=1.6)
    heap(p, ORE, 7, 4, 14, np.random.default_rng(seed), size=(1.4, 3), at=(1, 0))
    for q in p.pts[-14:]:
        q[:, 2] += 12
    beam(p, (-14, -3, 15), (10, 2, 17), 1.5, 1.5, WOOD, seed=seed + 4, light=.1)
    for side in (-1, 1):
        beam(p, (10, 2, 17), (8.6 - 1.0, 2 + side * 8, 15.4), 1.5, 1.7, IRON, light=.15)
    return p.render()


# ---------- the settlement ----------

SCALES = ["......G......",
          "..GGGGGGGGG..",
          "..G...G...G..",
          ".G.G..G..G.G.",
          ".G.G..G..G.G.",
          "GGGGG.G.GGGGG",
          ".GGG..G..GGG.",
          "......G......",
          "....GGGGG...."]


def _bars(face_s, width):
    """Three planks nailed across the door."""
    def draw(cv, b):
        for k, (z0, z1) in enumerate(((9, 15), (20, 16), (26, 32))):
            x0, y0 = b.proj(face_s - width / 2 - .12, -.03, z0)
            x1, y1 = b.proj(face_s + width / 2 + .12, -.03, z1)
            steps = int(x1 - x0)
            for i in range(steps + 1):
                y = y0 + (y1 - y0) * i / steps
                for j in range(5):
                    nail = i in (2, steps - 2) and j == 2
                    cv.put(int(x0) + i, int(y) + j, METAL[4] if nail else OLD_WOOD[(6, 5, 5, 4, 1)[j]] * (1 - .08 * ((i * 7 + k * 5 + j * 3) % 6 == 0)))
    return draw


def weigh_house():
    b = Building("weigh_house", 4, 3, 50, "planks", "shingle", 46, seed=211, wall_pal=OLD_WOOD[1:], openings=[("u", 1.4, "door", 0), ("u", 3.0, "window", 0), ("v", 1.5, "window", 0)], chimney=(3.0, .8, 50 + 48))
    b.extras += [_bars(1.4, .8), hanging_sign(2.2, 42, SCALES, {"G": hexc("#d9b25c")})]
    return b


def miners_house(seed, W=3, H=3):
    from fields_art import Ruin
    return Ruin(f"miners_house_{seed}", W, H, 42, "logs", "shingle", 42, seed=seed, holes=((W * .36, .8, .5), (W * .8, .5, .34)), openings=[("u", 1.2, "open", 0), ("v", 1.6, "window", 0)], chimney=(2.1, .7, 42 + 44))


def cart_scales():
    """A platform for a whole cart beside a beam with its weights: what was weighed was paid."""
    p = Prop3D()
    p.ground_shadow(-20, -12, 44, 26)
    p.box(-18, -12, 0, 30, 24, 4, plank_tex(PLANKS, {"l": .5, "r": .36, "t": .46}, gap=5, frame=1.5, a=30, b=24, h=4))
    beam(p, (17, 0, -.5), (17, 0, 50), 5, 5, OLD_WOOD, seed=2, light=.05)
    beam(p, (17, -20, 47), (17, 18, 51), 3, 3.4, IRON, light=.08)
    for v, low in ((-19, 24), (16, 30)):
        for d in (-4, 4):
            rod(p, (17, v, 48), (17, v + d, low), .45, IRON)
        cylinder(p, 17, v, low - 1.4, 1.6, lambda z: 6.2 + z, RUST)
        disc(p, 17, v, low - 1.0, 6.4, RUST, shade=-.25)
    for k, r in enumerate((3.2, 2.5, 1.9)):
        cylinder(p, 17, -21 + 4 * k, 24.4, 2.2 * r, lambda z, r=r: r * (1 - .1 * z), IRON, lambda th, z: .06)
    return p.render()


PROPS = {"coal_heap_a": lambda: coal_heap(1), "coal_heap_b": lambda: coal_heap(4), "ore_heap_a": lambda: ore_heap(2), "ore_heap_b": lambda: ore_heap(6),
         "cart_coal": lambda: cart(3, COAL), "cart_ore": lambda: cart(5, ORE, "y"), "cart_empty": lambda: cart(7), "lamp_post": lamp_post, "prop_post": lambda: prop_post(1),
         "mouth_frame": mouth_frame, "winch": winch, "shift_bell": shift_bell, "barrow": lambda: tools(3), "cart_scales": cart_scales}
