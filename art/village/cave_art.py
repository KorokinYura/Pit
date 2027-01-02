"""The pack leader's cave: its rock walls as one mass cut into a piece a cell, its floor and what lies on it.

The walls are one surface round the floor's cells, marched along the view's rays, so the rock runs on with no seam or repeat.
Far walls stand tall and go dark upward, near ones are cut low; past them all is black. 32 units to a cell, (0, 0) in the
middle of the cell (0, 0). The cave's plan is here too, since its walls are drawn for it alone.

Usage: python3 -I cave_art.py <art root>   (writes <art root>/Cave/ with cave.manifest.json; art/build.py runs every set)
"""
import json
import math
import sys
from functools import partial
from pathlib import Path

HERE = Path(__file__).resolve().parent
sys.path[:0] = [str(HERE), str(HERE.parent / "field")]
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402
import field_art as fa  # noqa: E402
from forest_art import BONE, OLD_BARK  # noqa: E402
from gen import Canvas, TH, TW, pick, ramp  # noqa: E402
from village_art import LIGHT, Prop3D, ellipsoid_pts, num, rod  # noqa: E402

ROCK = ramp("#0c0c0c", "#171715", "#24231f", "#333029", "#434036", "#555144", "#686353", "#7c7664", "#918a76")
FLOOR = ramp("#1a1814", "#231f1a", "#2d2821", "#383129", "#433b31", "#50473b", "#5e5446")
DAY = np.array([190, 204, 160], np.float32)
CELL, TALL, LOW = 32, 124, 9
DEEP = 46               # how far into the rock anything is drawn
MOUTH_HALF, MOUTH_HIGH = 36, 66
SIZE = 29, 27            # the map in cells
CHAMBERS = (((15.5, 11.5), 8.3, 6.4), ((7, 18.5), 4.6, 4.4), ((22, 15), 4.2, 4.4), ((12, 7.5), 4.8, 4.0))    # (middle, half width along x, along y)
MOUTH, ENTRY, LEADER = (7, 22), (8, 18), (16, 11)
ROOTS = 11.3, 14, 16.5, 19.5, 23       # the columns x where the forest's roots come down
# What stands or lies in the cave: (object, cell).
THINGS = (("stalagmite_a", (11, 13)), ("stalagmite_b", (18, 17)), ("stalagmite_c", (23, 9)), ("stalagmite_d", (12, 6)), ("stalagmite_b", (4, 16)),
          ("leaders_bed", (21, 15)), ("rubble_a", (8, 15)), ("rubble_b", (16, 16)), ("rubble_c", (18, 6)), ("rubble_a", (24, 15)), ("rubble_b", (5, 21)),
          ("cave_daylight", MOUTH), ("damp_a", (13, 16)), ("damp_b", (12, 10)), ("damp_c", (17, 8)), ("damp_d", (23, 12)), ("damp_a", (22, 18)))
BONES = (12, 11), (13, 8), (21, 11)     # the forest's `bones`
SHEET_WIDE, GUTTER = 1024, 2
NOISE = 96              # the rock's pattern repeats after as many units, which nobody sees on a wall


def crags(seed, count=46):
    """A block of space broken into lumps with flat sides: how far each point of it stands before its lump's side, and how near
    the next lump is."""
    rng = np.random.default_rng(seed)
    knots, faces = rng.uniform(0, NOISE, (count, 3)), rng.normal(0, 1, (count, 3))
    faces /= np.linalg.norm(faces, axis=1, keepdims=True)
    axis = np.arange(NOISE, dtype=np.float32)
    spot = np.stack(np.meshgrid(axis, axis, axis, indexing="ij"), -1).reshape(-1, 3)
    best, second, stands = np.full(len(spot), 1e9, np.float32), np.full(len(spot), 1e9, np.float32), np.zeros(len(spot), np.float32)
    for knot, face in zip(knots, faces):
        away = (spot - knot + NOISE / 2) % NOISE - NOISE / 2
        far = np.sqrt((away ** 2 * (1, 1, .55)).sum(1))
        is_best = far < best
        second = np.where(is_best, best, np.minimum(second, far))
        best, stands = np.where(is_best, far, best), np.where(is_best, away @ face, stands)
    shape = (NOISE,) * 3
    return np.clip(stands, -11, 11).reshape(shape).astype(np.float32), (second - best).reshape(shape).astype(np.float32)


def floor_cells():
    """The cells one walks on, none in a way one cell wide."""
    wave = lambda x, y: .8 * math.sin((x + 2) * .9 + (y + 2) * .5) * math.cos((y + 2) * .7 - (x + 2) * .2)
    part = {(x, y) for x in range(SIZE[0]) for y in range(SIZE[1])
            if min(math.hypot((x - middle[0]) / wide, (y - middle[1]) / deep) for middle, wide, deep in CHAMBERS) + .07 * wave(x, y) < 1}
    squares = [[(x + i, y + j) for i in (0, 1) for j in (0, 1)] for x in range(-1, SIZE[0]) for y in range(-1, SIZE[1])]
    return {cell for square in squares if part.issuperset(square) for cell in square}


class Cave:
    """floor: the cells one walks on; mouth: the floor's cell under the hole in the far left wall that lets the day in.

    rock: its tones; past: what shows through the mouth; gloom: from what height the far walls go dark, and over how much."""

    def __init__(self, floor, mouth, seed=5, rock=ROCK, past=DAY, gloom=(46, 70), ambient=.16):
        self.floor, self.seed, self.roots = set(floor), seed, []
        self.rock, self.beyond, self.gloom, self.ambient = rock, past, gloom, ambient
        xs, ys = zip(*self.floor)
        self.left, self.low = min(xs) - 5, min(ys) - 5          # the plan's first cell
        self.plan(max(xs) + 6 - self.left, max(ys) + 6 - self.low)
        self.stands, self.seam = crags(seed)
        self.mouth = mouth[0] * CELL, mouth[1] * CELL + CELL / 2

    def plan(self, wide, deep, step=4):
        """How far past the floor's rounded outline each place is, and which way the floor lies from it."""
        per = CELL // step
        mask = np.zeros((wide * per, deep * per), np.float32)
        for x, y in self.floor:
            i, j = (x - self.left) * per, (y - self.low) * per
            mask[i:i + per, j:j + per] = 1
        for _ in range(3):
            for axis in (0, 1):
                mask = sum(np.roll(mask, k, axis) for k in range(-2, 3)) / 5
        inside = mask > .5
        rim = inside & ~(np.roll(inside, 1, 0) & np.roll(inside, -1, 0) & np.roll(inside, 1, 1) & np.roll(inside, -1, 1))
        edge, spots = np.argwhere(rim).astype(np.float32), np.argwhere(np.ones_like(mask)).astype(np.float32)
        past = np.concatenate([np.sqrt(((part[:, None] - edge[None]) ** 2).sum(-1).min(1)) for part in np.array_split(spots, 60)]).reshape(mask.shape) * step
        past = np.where(inside, -past, past)
        du, dv = np.gradient(past)
        for _ in range(8):
            for axis in (0, 1):
                du, dv = (sum(np.roll(a, k, axis) for k in range(-2, 3)) / 5 for a in (du, dv))
        long = np.hypot(du, dv) + 1e-6
        facing = (du + dv) / long / math.sqrt(2)          # 1: the wall's face looks at the viewer
        far = np.clip((facing - .05) / .5, 0, 1)
        self.step, self.past, self.height = step, past, LOW + (TALL - LOW) * far * far * (3 - 2 * far)

    def at(self, plan, u, v):
        i, j = (u + CELL / 2 - self.left * CELL) / self.step - .5, (v + CELL / 2 - self.low * CELL) / self.step - .5
        i, j = np.clip(i, 0, plan.shape[0] - 1.01), np.clip(j, 0, plan.shape[1] - 1.01)
        a, b = i.astype(int), j.astype(int)
        s, t = i - a, j - b
        return (plan[a, b] * (1 - s) + plan[a + 1, b] * s) * (1 - t) + (plan[a, b + 1] * (1 - s) + plan[a + 1, b + 1] * s) * t

    def depth(self, u, v, z):
        """How deep in the rock a point is: the surface is at 0."""
        lump = self.stands[u.astype(int) % NOISE, v.astype(int) % NOISE, z.astype(int) % NOISE]
        wave = 5 * np.sin(u * .045 + 1 + self.seed) * np.cos(v * .05) + 3 * np.sin((u - v) * .09 + z * .05)
        rough = .16 + .46 * np.clip((self.at(self.height, u, v) - LOW) / 40, 0, 1)        # a low rim is worn smooth
        return self.at(self.past, u, v) - 5 + lump * rough + wave - z * .10 - 200 * self.in_mouth(u, v, z)

    def in_mouth(self, u, v, z):
        across = np.abs(u - self.mouth[0] + 4 * np.sin(z * .12) + 2 * np.sin(v * .2)) / MOUTH_HALF
        return (v > self.mouth[1] - 30) & (v < self.mouth[1] + 70) & (across < 1) & (z < MOUTH_HIGH * np.sqrt(np.clip(1 - across ** 2.6, 0, 1)) + 3 * np.sin(u * .3))

    def hang_roots(self, x, seed):
        """Two roots that come down the far left wall by the column x, on the rock's face."""
        rng = np.random.default_rng(seed)
        for _ in range(2):
            u, points = x * CELL + rng.uniform(-14, 14), []
            for z in np.arange(112, rng.uniform(8, 50), -9.0):
                v = np.arange(0, 48 * CELL, 1.0) + self.low * CELL
                is_floor = self.at(self.past, np.full(len(v), u), v) < -CELL / 2
                first = np.flatnonzero(is_floor)[-1]
                rock = np.flatnonzero(self.depth(np.full(len(v) - first, u), v[first:], np.full(len(v) - first, z)) > 0)[0]
                points.append((u, v[first + rock] - 1, z))
                u += rng.uniform(-5, 5)
            self.roots.append(points)

    def root_at(self, u, v, z):
        """How deep in a root a point is."""
        deep = np.full(len(u), -99, np.float32)
        for root in self.roots:
            near = np.flatnonzero((np.abs(u - root[0][0]) < 60) & (np.abs(v - root[0][1]) < 60))
            if not len(near):
                continue
            spot = np.stack([u[near], v[near], z[near]], 1)
            for k, (a, b) in enumerate(zip(root, root[1:])):
                a, b = np.array(a, np.float32), np.array(b, np.float32)
                t = np.clip((spot - a) @ (b - a) / ((b - a) @ (b - a)), 0, 1)
                thick = 4.2 * (1 - (k + t) / len(root)) + .7
                deep[near] = np.maximum(deep[near], thick - np.linalg.norm(spot - a - t[:, None] * (b - a), axis=1))
        return deep

    def render(self, floor_tiles):
        """{cell: (Canvas, pivot)}: the walls, and the floor where it runs on past the floor's cells. No two pieces share a pixel,
        and every one lies behind or below whoever stands on the floor."""
        cells_wide, cells_deep = (n * self.step // CELL for n in self.past.shape)
        x0, x1 = (self.left - self.low - cells_deep) * 32, (self.left + cells_wide - self.low) * 32
        y0, y1 = (self.left + self.low) * 16 - 16, (self.left + cells_wide + self.low + cells_deep) * 16 + TALL
        sx, up = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5, indexing="ij")
        flat_sx, flat_up = sx.ravel(), up.ravel()
        hit = np.full(len(flat_sx), np.nan, np.float32)
        near = np.zeros(len(flat_sx), bool)
        for z in range(0, TALL + 1, 8):
            past = self.at(self.past, flat_up - z + flat_sx / 2, flat_up - z - flat_sx / 2)
            near |= (past > -24) & (past < DEEP + 8)
        todo, through = np.flatnonzero(near), np.zeros(len(flat_sx), bool)
        for z in np.arange(TALL, -.1, -1.0):
            u, v = flat_up[todo] - z + flat_sx[todo] / 2, flat_up[todo] - z - flat_sx[todo] / 2
            height = self.at(self.height, u, v)
            past = self.at(self.past, u, v)
            solid = (z < height) & (past > -20) & (past < DEEP + 8)
            solid[solid] = self.depth(u[solid], v[solid], np.full(solid.sum(), z)) > 0
            solid |= self.root_at(u, v, np.full(len(u), z, np.float32)) > 0
            hit[todo[solid]] = z
            through[todo[(v > self.mouth[1] + 2) & (v < self.mouth[1] + 30) & self.in_mouth(u, v, z)]] = True
            todo = todo[~solid]
        own = np.flatnonzero(~np.isnan(hit) | near)
        is_floor = np.isnan(hit[own])
        z = np.nan_to_num(hit[own])
        u, v = flat_up[own] - z + flat_sx[own] / 2, flat_up[own] - z - flat_sx[own] / 2
        k = 1.6
        normal = -np.stack([self.depth(u + k, v, z) - self.depth(u - k, v, z), self.depth(u, v + k, z) - self.depth(u, v - k, z), self.depth(u, v, z + k) - self.depth(u, v, np.maximum(z - k, 0))], 1)
        normal /= np.linalg.norm(normal, axis=1, keepdims=True) + 1e-6
        height, past = self.at(self.height, u, v), self.at(self.past, u, v)
        rng = np.random.default_rng(self.seed)
        seam = self.seam[u.astype(int) % NOISE, v.astype(int) % NOISE, z.astype(int) % NOISE]
        light = np.clip(normal @ LIGHT, 0, 1) * .56 + self.ambient + rng.normal(0, .035, len(own)) - .13 * (seam < 1.6) + .03 * ((seam >= 1.6) & (seam < 3))
        light -= .2 * np.exp(-z / 7)                                                # damp gathers at the foot
        light *= 1 - np.clip((z - self.gloom[0]) / self.gloom[1], 0, 1) ** .8                             # dark upward
        light *= np.clip((42 - past) / 12, 0, 1)
        is_top = (z > height - 2.5) | (self.depth(u, v, z) > 5)        # the roof and what the height cuts off
        light = np.where(is_top, .30 - .30 * np.clip((past - 4) / 16, 0, 1), light)     # what is cut off goes black at once
        light = np.where(height < LOW + 30, np.where(is_top, light, light * .75), light)
        colors = np.array(self.rock, np.float32)
        tone = np.clip(np.round(light * (len(colors) - 1)), 0, len(colors) - 1).astype(int)
        rgb = colors[tone]
        rgb[light <= .03] = 0
        root = ~is_floor & (self.root_at(u, v, z) > -1)
        bark = np.clip(.66 + .07 * np.sin((u - v) * 1.1 + z * .1) - z * .0052 + rng.normal(0, .05, len(own)), 0, 1)
        rgb[root] = np.array(OLD_BARK, np.float32)[np.round(bark * (len(OLD_BARK) - 1)).astype(int)][root]
        cells = np.stack([np.floor(u / CELL + .5), np.floor(v / CELL + .5)], 1).astype(int)
        for c in {tuple(c) for c in cells[is_floor].tolist()} - self.floor:
            here = is_floor & (cells[:, 0] == c[0]) & (cells[:, 1] == c[1])
            tile = floor_tiles[(c[0] * 7 + c[1] * 3) % len(floor_tiles)]
            a, b = np.floor(flat_sx[own][here] - (c[0] - c[1]) * 32 + 32).astype(int), np.floor((c[0] + c[1]) * 16 + 16 - flat_up[own][here]).astype(int)
            rgb[here] = tile.rgb[np.clip(b, 0, TH - 1), np.clip(a, 0, TW - 1)]
        # The day at the mouth: it fills the hole and brushes the rock round it.
        hole = through[own]
        glow = np.where(hole, np.clip((v - self.mouth[1] + 4) / 34, 0, 1) * (1 - .25 * np.clip(z / MOUTH_HIGH, 0, 1)), 0)
        brush = .34 * np.exp(-np.hypot(u - self.mouth[0], (v - self.mouth[1]) * .8) / 46) * ~hole * ~is_floor * ~is_top
        glow = np.round(np.maximum(glow, brush) * 9 + rng.uniform(-.2, .2, len(own))) / 9
        rgb = np.round(rgb * (1 - glow[:, None]) + self.beyond * glow[:, None])
        on_floor = np.fromiter((tuple(c) in self.floor for c in cells.tolist()), bool, len(cells))
        drawn = ~(is_floor & on_floor) & ((past < DEEP) | hole)
        # Black is drawn only where it covers the floor: past it the map's ground is black itself.
        u, v = flat_up[own] + flat_sx[own] / 2, flat_up[own] - flat_sx[own] / 2
        ground = np.stack([np.floor(u / CELL + .5), np.floor(v / CELL + .5)], 1).astype(int)
        drawn &= rgb.any(1) | np.fromiter((tuple(c) in self.floor for c in ground.tolist()), bool, len(ground))
        cells, own, rgb = cells[drawn], own[drawn], rgb[drawn]
        # Rock that bulges over a floor's cell goes with the nearest cell past the floor, so the floor's own stay free for what lies there.
        for c in {tuple(c) for c in cells.tolist()} & self.floor:
            around = [(c[0] + i, c[1] + j) for i in range(-3, 4) for j in range(-3, 4) if (c[0] + i, c[1] + j) not in self.floor]
            cells[(cells == c).all(1)] = min(around, key=lambda other: (math.dist(c, other), other))
        return self.cut(cells, flat_sx[own], flat_up[own], rgb)

    def cut(self, cells, sx, up, rgb):
        pieces = {}
        order = np.lexsort(cells.T)
        cells, sx, up, rgb = cells[order], np.floor(sx[order]).astype(int), np.floor(up[order]).astype(int), rgb[order]
        starts = np.flatnonzero(np.r_[True, (np.diff(cells, axis=0) != 0).any(1)])
        for a, b in zip(starts, np.r_[starts[1:], len(cells)]):
            x, y = cells[a]
            px, py = sx[a:b] - (x - y) * 32, up[a:b] - (x + y) * 16
            left, foot = px.min(), py.min()
            cv = Canvas(int(np.ptp(px)) + 1, int(np.ptp(py)) + 1)
            cv.rgb[py.max() - py, px - left], cv.a[py.max() - py, px - left] = rgb[a:b], 1
            pieces[int(x), int(y)] = cv, (-int(left), -int(foot))
        return pieces


def cave_floor(seed):
    """Trodden stone: worn hollows, grit and a crack here and there."""
    rng = np.random.default_rng(seed)
    grain, wide = rng.uniform(-.05, .05, (TH, TW)), rng.uniform(0, 2 * math.pi, 4)
    cv = Canvas(TW, TH)
    cracks = []
    for _ in range(int(rng.integers(0, 3))):
        x, y = rng.uniform(14, 50), rng.uniform(9, 22)
        for _ in range(int(rng.integers(7, 15))):
            cracks.append((round(x), round(y)))
            x, y = x + rng.choice((1, 1, 2)), y + rng.choice((-1, 0, 0, 1))
    stones = [(rng.uniform(10, 54), rng.uniform(7, 25), rng.uniform(.8, 2)) for _ in range(int(rng.integers(1, 5)))]
    for y in range(TH):
        for x in range(TW):
            if not fa.DMASK[y, x]:
                continue
            inner = max(0, 1 - abs(x - 31.5) / 32 - abs(y - 15.5) / 16)
            hollow = math.sin(x * .2 + wide[0]) * math.sin(y * .41 + wide[1]) + .6 * math.sin(x * .11 - y * .3 + wide[2])
            shade = .45 + grain[y, x] + .03 * min(1, inner * 3) * hollow
            if (x, y) in cracks:
                shade -= .2
            elif (x, y - 1) in cracks:
                shade += .08
            for cx, cy, r in stones:
                far = math.hypot(x - cx, (y - cy) * 1.5)
                shade += .17 * (far < r) - .13 * (r <= far < r + 1 and y >= cy)
            cv.put(x, y, pick(FLOOR, shade))
    return cv


def damp(seed):
    """A wet, darker patch of the floor in two steps."""
    rng, cv = np.random.default_rng(seed), Canvas(224, 116)
    y, x = np.mgrid[:cv.h, :cv.w]
    spots, phase = [(rng.uniform(60, 164), rng.uniform(34, 82), rng.uniform(26, 48)) for _ in range(5)], rng.uniform(0, 6, 2)
    far = np.min([np.hypot(x - cx, (y - cy) * 2) / r for cx, cy, r in spots], axis=0) + .07 * np.sin(x * .17 + phase[0]) + .07 * np.sin(y * .4 + x * .1 + phase[1])
    cv.a[:] = np.select([far + rng.uniform(-.03, .03, far.shape) < .72, far + rng.uniform(-.03, .03, far.shape) < 1.02], [.34, .18], 0)
    cv.rgb[cv.a > 0] = (0, 0, 0)
    return cv, (cv.w / 2, cv.h / 2)


def stalagmite(seed, tall, wide):
    """Dripstone grown up from the floor, ringed, with small ones at its foot."""
    rng, prop = np.random.default_rng(seed), Prop3D()
    prop.ground_disc(wide * .3, 0, wide * 1.35)
    for u, v, height, r in ((0, 0, tall, wide), (-wide * .9, wide * .5, tall * .42, wide * .55), (wide * .5, -wide * 1.0, tall * .3, wide * .5)):
        grain = lambda around, along, phase=rng.uniform(0, 6): .05 * np.sin(along * .35 + phase + 1.4 * np.sin(around * 2)) - .09 * (np.sin(around * 7 + along * .07 + phase) > .55) - .12
        rod(prop, (u, v, 0), (u + rng.uniform(-1, 1), v + rng.uniform(-1, 1), height), r, ROCK[:-1], grain, rfun=lambda t, r=r, k=rng.uniform(0, 6): r * (.25 * (1 - t) + .75 * (1 - t) ** 2.2) * (1 + .09 * np.sin(t * 9 + k)) + 1.5)
    return prop.render()


def rubble(seed):
    """Stones fallen from the roof."""
    rng, prop = np.random.default_rng(seed), Prop3D()
    for _ in range(8):
        r, u, v = rng.uniform(1.8, 6.5), rng.uniform(-13, 13), rng.uniform(-11, 11)
        q, normals, ways = ellipsoid_pts(np.array([u, v, r * .45], np.float32), (r, r * rng.uniform(.7, 1), r * .7), rng=rng)
        side = np.round(ways * 1.6)
        prop.solid(q, normals * .5 + side * .3, None, ROCK[:-2], 0)
    return prop.render()


def lair_bed(seed=3):
    """Where the leader sleeps: a round of trampled grass, twigs and tufts of fur, gnawed bones at its rim."""
    rng, prop = np.random.default_rng(seed), Prop3D()
    straw, fur = ramp("#1f1a10", "#2f2717", "#413620", "#54472b", "#685938"), ramp("#2c2a33", "#403d49", "#57535f")
    for _ in range(760):
        way, far = rng.uniform(0, 2 * math.pi), rng.uniform(.0, 1) ** .55
        u, v, turn, long = 44 * far * math.cos(way), 44 * far * math.sin(way), way + math.pi / 2 + rng.normal(0, .5), rng.uniform(5, 12)
        lift = 1.2 + 4.5 * max(0, far - .62)
        rod(prop, (u, v, lift * rng.uniform(.3, 1)), (u + long * math.cos(turn), v + long * math.sin(turn), lift * rng.uniform(.3, 1.3)), .5, fur if rng.random() < .1 else straw, step=.6)
    for way, far, turn in ((.5, 46, 1.2), (2.4, 42, .4), (3.9, 48, 2.2), (5.2, 44, 2.8)):
        u, v = far * math.cos(way), far * math.sin(way)
        end = u + 11 * math.cos(turn), v + 11 * math.sin(turn), 2
        rod(prop, (u, v, 2), end, 1.1, BONE)
        for knob in ((u, v, 2), end):
            q, normals, _ = ellipsoid_pts(np.array(knob, np.float32), (1.9, 1.9, 1.6), n=300, rng=rng)
            prop.solid(q, normals, None, BONE, 0)
    return prop.render()


def daylight(seed=2):
    """The day that falls in through the mouth, in three steps of a pale tone on the floor; its pivot is the mouth's cell."""
    rng, cv = np.random.default_rng(seed), Canvas(410, 214)
    px, py = 110, 158          # the pivot, from the left and from the bottom
    y, x = np.mgrid[:cv.h, :cv.w]
    sx, up = x + .5 - px, cv.h - y - .5 - py
    u, along = up + sx / 2, sx / 2 - up
    far = np.abs(u) / (30 + .22 * along) + .05 * np.sin(along * .11) + .04 * np.sin(u * .3 + along * .07)
    far = np.maximum(far, along / 205 + .06 * np.sin(u * .16 + 1)) + rng.uniform(-.015, .015, far.shape)
    cv.a[:] = np.where(along > -20, np.select([far < .5, far < .78, far < 1], [.30, .19, .09], 0), 0)
    cv.rgb[cv.a > 0] = DAY
    return cv, (px, py)


def sheet_of(pieces):
    """The pieces packed in rows, the tallest first, and their entries for the manifest (rectangles from the lower left)."""
    places, x, y, row = {}, 0, 0, 0
    for cell in sorted(pieces, key=lambda cell: (-pieces[cell][0].h, cell)):
        canvas = pieces[cell][0]
        if x + canvas.w > SHEET_WIDE:
            x, y, row = 0, y + row + GUTTER, 0
        places[cell] = x, y
        x, row = x + canvas.w + GUTTER, max(row, canvas.h)
    sheet, entries = Image.new("RGBA", (SHEET_WIDE, y + row)), []
    for k, cell in enumerate(sorted(pieces)):
        (canvas, pivot), (x, y) = pieces[cell], places[cell]
        sheet.paste(canvas.image(), (x, y))
        entries.append({"name": f"cave_wall_{k:03d}", "cell": list(cell), "rect": [x, sheet.height - y - canvas.h, canvas.w, canvas.h], "pivot": list(pivot)})
    return sheet, entries


# name: (what draws it, its tilemap layer); `Flat` is what lies on the ground.
OBJECTS = {"stalagmite_a": (partial(stalagmite, 1, 64, 11), "Walls"), "stalagmite_b": (partial(stalagmite, 2, 46, 9), "Walls"),
           "stalagmite_c": (partial(stalagmite, 3, 54, 10), "Walls"), "stalagmite_d": (partial(stalagmite, 4, 34, 8), "Walls"),
           **{f"rubble_{letter}": (partial(rubble, seed), "Flat") for seed, letter in enumerate("abc", 1)}, "leaders_bed": (lair_bed, "Flat"),
           **{f"damp_{letter}": (partial(damp, seed), "Flat") for seed, letter in enumerate("abcd")}, "cave_daylight": (daylight, "Flat")}


def write(art_root):
    out = Path(art_root) / "Cave"
    out.mkdir(parents=True, exist_ok=True)
    tiles = {f"cave_floor_{letter}": cave_floor(seed) for seed, letter in enumerate("abcdef")}
    dark = Canvas(TW, TH)
    dark.a[fa.DMASK] = 1
    for name, tile in {**tiles, "cave_dark": dark}.items():
        tile.image().save(out / f"{name}.png")
    floor = floor_cells()
    cave = Cave(floor, MOUTH)
    for seed, x in enumerate(ROOTS):
        cave.hang_roots(x, seed)
    sheet, pieces = sheet_of(cave.render(list(tiles.values())))
    sheet.save(out / "cave_walls.png")
    objects = {}
    for name, (draw, layer) in OBJECTS.items():
        canvas, pivot = draw()
        canvas.image().save(out / f"{name}.png")
        objects[name] = {"file": f"{name}.png", "w": canvas.w, "h": canvas.h, "pivot": [num(value) for value in pivot], "layer": layer}
    manifest = {"pixelsPerUnit": 64, "filter": "point", "ground": {name: f"{name}.png" for name in (*tiles, "cave_dark")},
                "walls": {"file": "cave_walls.png", "size": list(SIZE), "pieces": pieces}, "objects": objects}
    (out / "cave.manifest.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
