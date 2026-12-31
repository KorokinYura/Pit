"""The fields' own things: farmhouses left to fall down, Marta's fence with boar tusks, a scarecrow and shocks of cut wheat.

Usage: python3 -I fields_art.py <art root>   (writes <art root>/Fields/ with fields.manifest.json; art/build.py runs every set)
"""
import json
import math
import sys
from functools import partial
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import numpy as np  # noqa: E402

from village_art import (BURLAP, THATCH, TIMBER, WOOD, Building, Prop3D, beam, cut_strips, ellipsoid_pts, fit, num, post3d, ramp, rod)  # noqa: E402

IVORY = ramp("#6a6252", "#8f8670", "#b5ac94", "#d3cbb4", "#e8e2cf", "#f6f2e4")
RAGS = ramp("#1f1d20", "#302c2f", "#443d3d", "#594f4b", "#6f635b", "#86786c")
GAP = np.array((24, 18, 14), np.float32)


class Ruin(Building):
    """A farmhouse nobody mends: holes in the roof with the rafters showing, the rest of the thatch gray and mossy.

    holes: on the near slope, (u, v from the eave, radius) in cells."""

    def __init__(self, *args, holes=(), **kwargs):
        super().__init__(*args, **kwargs)
        self.holes = holes

    def roof_tex(self, u, t, rng, side):
        thatch = super().roof_tex(u, t, rng, side)
        gray = thatch.mean(-1, keepdims=True)
        worn = thatch * .45 + gray * np.array((.50, .49, .43), np.float32)
        moss = np.sin(u * 2.3 + 1.1) + np.sin(t * 3.1 + u * 1.7) + .5 * np.sin(u * 7 + t * 5) > 1.15
        worn = np.where(moss[..., None], worn * np.array((.78, .92, .62), np.float32), worn)
        if side != 'a':
            return worn
        for cu, ct, radius in self.holes:
            way = np.arctan2(t - ct, u - cu)
            ragged = radius * (1 + .16 * np.sin(way * 5 + cu) + .10 * np.sin(way * 11 + ct * 3))
            away = np.hypot((u - cu) * .9, t - ct)
            rafter = np.mod(u + .1, .62) < .13
            lath = np.mod(t, .55) < .08
            inside = np.where(rafter[..., None], np.array(TIMBER[3], np.float32), np.where(lath[..., None], np.array(TIMBER[1], np.float32), GAP))
            worn = np.where((away < ragged + .07)[..., None], worn * .55, worn)
            worn = np.where((away < ragged)[..., None], inside, worn)
        return worn


def empty_farmhouse():
    return Ruin("empty_farmhouse", 5, 4, 44, 'logs', 'thatch', 56, seed=131, openings=[('u', 1.2, 'open', 0), ('u', 3.6, 'open', 0), ('v', 2.0, 'window', 0)],
                holes=((3.5, .95, .74), (1.0, .35, .42)))


def empty_barn():
    return Ruin("empty_barn", 4, 3, 48, 'planks', 'thatch', 50, seed=137, openings=[('u', 2.2, 'gate', 0)], holes=((1.0, .8, .5), (2.9, .2, .4)))


def tusk_fence(direction, seed):
    """The rail fence with a pair of boar tusks tied to every post, points up."""
    sw = (lambda u, v: (u, v)) if direction == "x" else (lambda u, v: (v, u))
    p = Prop3D()
    for t in np.arange(-16, 16, .5):
        for s in np.arange(-.5, 3.0, .5):
            p.shadow.append(sw(t + 1.0, s))
    for k, u in enumerate((-16.0, 0.0, 16.0)):
        post3d(p, *sw(u, 0.0), 22 + (2 if u == 0 else 0), seed=seed + k)
    for z, n in ((16.5, 5), (8.5, 6)):
        beam(p, (*sw(-17.5, -2.4), z), (*sw(17.5, -2.4), z - .3), 2.6, 1.6, WOOD, seed=seed + n, light=.08)
    for u in (-8.0, 8.0):
        rod(p, (*sw(u - 2.2, -3.6), 17.0), (*sw(u + 2.2, -3.6), 17.0), 1.7, BURLAP)
        for side in (-1, 1):
            bend = [(side * 1.0, 16.0), (side * 3.4, 17.0), (side * 4.8, 19.6), (side * 4.9, 23.6)]
            for (a, za), (b, zb), r0, r1 in zip(bend, bend[1:], (1.35, 1.2, .9), (1.2, .9, .3)):
                rod(p, (*sw(u + a, -4.0), za), (*sw(u + b, -4.0), zb), r0, IVORY, rfun=lambda t, r0=r0, r1=r1: r0 + (r1 - r0) * t)
    return fit(p.render(), 64, 72), (32, 16)


def scarecrow(seed):
    """A crossed pole in a ragged coat, a sack for a head under a straw hat."""
    p, rng = Prop3D(), np.random.default_rng(seed)
    p.ground_disc(2.5, .5, 7)
    a = math.sqrt(.5)
    beam(p, (0, 0, 0), (0, 0, 46), 2.6, 2.6, WOOD, seed=seed)
    rod(p, (-19 * a, 19 * a, 37), (19 * a, -19 * a, 34), 1.3, WOOD)
    rags = lambda th, t: .10 * np.sin(th * 5 + t * 6) - .04

    def cloth(center, radii, n, pal, tex):
        pts, nrm, d = ellipsoid_pts(np.array(center, np.float32), radii, n=n, rng=rng, lump=lambda d: 1 + .05 * np.sin(d[:, 0] * 9 - d[:, 1] * 9 + d[:, 2] * 3))
        across = (pts[:, 0] - pts[:, 1]) * a
        hem = center[2] - radii[2] * .55 + 1.8 * np.sin(across * 1.5) + 1.2 * np.sin(across * .7 + 1)
        keep = pts[:, 2] > hem if tex == "coat" else np.ones(len(pts), bool)
        fold = .10 * np.sin(across * 1.7) - .02
        patch = (np.abs(across + 3) < 2.2) & (np.abs(pts[:, 2] - center[2] + 1) < 2.4) & (tex == "coat")
        p.solid(pts[keep & ~patch], nrm[keep & ~patch], None, pal, fold[keep & ~patch])
        if patch.any():
            p.solid(pts[patch], nrm[patch], None, BURLAP, 0)
    cloth((0, 0, 26), (7.6, 7.6, 14.5), 30000, RAGS, "coat")
    for s in (-1, 1):
        rod(p, (s * 3 * a, -s * 3 * a, 35.5 - s), (s * 15 * a, -s * 15 * a, 35.6 - s * 1.4), 2.7, RAGS, rags)
        rod(p, (s * 14 * a, -s * 14 * a, 35.4 - s * 1.4), (s * 20 * a, -s * 20 * a, 33 - s), 1.7, THATCH, lambda th, t: .15 * np.sin(th * 9), rfun=lambda t: 1.4 + 1.3 * t)
    cloth((0, 0, 45), (5.6, 5.6, 6.2), 14000, BURLAP, "sack")
    for x, z in ((-2.4, 46.5), (1.6, 46.2)):        # two charcoal eyes
        for dx in np.arange(-.8, .9, .3):
            for dz in np.arange(-.8, .9, .3):
                u, v = (x + dx) * a - 5.2 * a, -(x + dx) * a - 5.2 * a
                p.add(np.array([u - .8]), np.array([v - .8]), np.array([z + dz]), np.array((26, 18, 16), np.float32))
    ring = np.linspace(0, 2 * math.pi, 420)
    for r in np.arange(0, 9.2, .25):               # the hat: a cone over a brim
        z = 52.6 - .10 * r + .22 * (r * np.cos(ring - math.pi * 1.25)) if r > 4.8 else 52.4 + (4.8 - r) * 1.25
        shade = .62 + .26 * np.cos(ring - math.pi * 1.08) - (.16 if 4.4 < r < 5.4 else 0) + .06 * np.sin(ring * 23 + r)
        tone = np.clip(np.round(shade * (len(THATCH) - 1)), 0, len(THATCH) - 1).astype(int)
        p.add(r * np.cos(ring), r * np.sin(ring), ring * 0 + z, np.array(THATCH, np.float32)[tone])
    for _ in range(26):                             # straw out of the coat's hem and the neck
        b, z0 = rng.uniform(0, 2 * math.pi), rng.choice([18.0, 40.0])
        t = np.linspace(0, rng.uniform(3, 6), 14)
        r0 = 6.0 if z0 == 18 else 4.0
        p.add((r0 + t * .5) * math.cos(b), (r0 + t * .5) * math.sin(b), z0 - t * .9, np.array(THATCH[rng.integers(4, 8)], np.float32))
    return p.render()


def wheat_shock(seed):
    """Sheaves of cut wheat leaning on one another, tied below the ears."""
    p, rng = Prop3D(), np.random.default_rng(seed)
    p.ground_disc(2.5, .5, 11)
    straw = np.array(THATCH, np.float32)
    for sheaf in range(5):
        way = sheaf * 2 * math.pi / 5 + .4
        foot, neck = np.array([8.5 * math.cos(way), 8.5 * math.sin(way), 0]), np.array([2.4 * math.cos(way), 2.4 * math.sin(way), 19])
        for _ in range(210):
            b, r = rng.uniform(0, 2 * math.pi), math.sqrt(rng.uniform(0, 1))
            off = np.array([math.cos(b), math.sin(b), 0]) * r
            t = np.linspace(0, 1, 60)[:, None]
            low, high = foot + off * 4.4, neck + off * 1.9
            top = neck + off * 5.2 + np.array([0, 0, rng.uniform(8, 12)])
            line = np.concatenate([low + (high - low) * t, high + (top - high) * t])
            facing = -(off[0] * .62 + off[1] * .28)
            tone = np.clip(2.8 + 2.6 * facing + rng.uniform(-.9, .9) + np.concatenate([np.linspace(-1.2, .6, 60), np.linspace(.2, 2.2, 60)]), 0, len(straw) - 1).round().astype(int)
            p.add(line[:, 0], line[:, 1], line[:, 2], straw[tone])
        for b in np.linspace(0, 2 * math.pi, 60):
            at = neck + np.array([math.cos(b), math.sin(b), 0]) * 2.5
            p.add(np.full(3, at[0]), np.full(3, at[1]), at[2] + np.array([-.6, 0, .6]), np.array(THATCH[1], np.float32))
    return p.render()


OBJECTS = {"tusk_fence": partial(tusk_fence, "x", 3), "tusk_fence_y": partial(tusk_fence, "y", 4), "scarecrow": partial(scarecrow, 5),
           "wheat_shock_a": partial(wheat_shock, 6), "wheat_shock_b": partial(wheat_shock, 7)}


def _add_house(out, manifest, house):
    """A sheet with the house as the village's plain houses are cut: a strip for each cell of its two front edges."""
    full = house.render().image()
    x0, y0, x1, y1 = full.getbbox()
    image = full.crop((x0, y0, x1, max(y1, int(house.oy) + 2)))
    front = house.ox - x0, house.oy - y0
    image.save(out / f"{house.key}.png")
    strips = [{"name": name, "rect": list(rect), "pivot": [num(value) for value in pivot], "cell": list(cell)}
              for name, rect, pivot, cell in cut_strips(image, house.W, house.H, *front)]
    manifest["buildings"][house.key] = {"footprint": [house.W, house.H], "kind": "None", "sheet": f"{house.key}.png", "w": image.width, "h": image.height,
                                        "front_corner": [num(front[0]), num(image.height - front[1])], "strips": strips}


def write(art_root):
    out = Path(art_root) / "Fields"
    out.mkdir(parents=True, exist_ok=True)
    manifest = {"pixelsPerUnit": 64, "filter": "point", "buildings": {}, "objects": {}}
    for house in (empty_farmhouse(), empty_barn()):
        _add_house(out, manifest, house)
    for name, draw in OBJECTS.items():
        canvas, pivot = draw()
        image = canvas.image()
        image.save(out / f"{name}.png")
        manifest["objects"][name] = {"file": f"{name}.png", "w": image.width, "h": image.height, "pivot": [num(value) for value in pivot], "layer": "Walls"}
    (out / "fields.manifest.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
