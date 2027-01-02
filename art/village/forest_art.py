"""The old forest: its floor and moss, spots of light, mossy trunks and rocks, stumps, webs and the pack leader's den, with the
trees and plants of ../field/forest_plants.py.

Usage: python3 -I forest_art.py <art root>   (writes <art root>/Forest/ with forest.manifest.json; art/build.py runs every set)
"""
import json
import math
import sys
from functools import partial
from pathlib import Path

HERE = Path(__file__).parent
sys.path[:0] = [str(HERE), str(HERE.parent / "field")]
import numpy as np  # noqa: E402

import forest_plants  # noqa: E402
from field_art import FINE_TERMS, FOOT, TH, TW, boulder_prop, dual_set, periodic_field, stone_prop, tile_from  # noqa: E402
from gen import Canvas, hexc, ramp  # noqa: E402
from village_art import LIGHT, RINGS, Prop3D, building_entry, ellipsoid_pts, num, rod  # noqa: E402

LITTER = ramp("#1b1c12", "#232417", "#2c2c1c", "#363422", "#413d29", "#4c4730", "#585139", "#665d43")
FALLEN_LEAF = ramp("#3b2413", "#553318", "#6e441e", "#845626", "#5f4a22", "#4c4a22")
MOSS = ramp("#181f10", "#1f2914", "#283419", "#323f1f", "#3e4d26", "#4b5c2d", "#5a6d36", "#6c8042")
OLD_BARK = ramp("#19130e", "#241b14", "#30251b", "#3d3024", "#4b3c2d", "#5a4937", "#695743", "#786550")
CUT_WOOD = ramp("#34271a", "#584226", "#755a36", "#8d6f47", "#a18255", "#b29566")
ROCK = ramp("#1c1f19", "#282c23", "#363a2f", "#45493c", "#55594a", "#676a58", "#7a7c67", "#8f907a")
BONE = ramp("#5a5140", "#857a62", "#aca084", "#c8bd9f", "#dcd3b8")
EYE_HOLE = ramp("#1c1712", "#241e17")
SHELF = ramp("#4a3018", "#7a5228", "#a87a42", "#cfa868", "#e2c790")
RED_CAP = ramp("#4a120c", "#651f13", "#82301d", "#99402a", "#aa5639")
BROWN_CAP = ramp("#2e1e10", "#4a3219", "#62452a", "#7a5b36", "#917147", "#a8895c")
STEM = ramp("#565040", "#77705c", "#968e77", "#b0a88f", "#c4bca3")
SILK = hexc("#c9cdc4")
SUNLIGHT = (255, 240, 160)
CELL = 32       # in a prop's units
DARK = 9        # the den's hole


def toned(pal, light):
    return np.array(pal, np.float32)[np.clip(np.round(np.clip(light, 0, 1) * (len(pal) - 1)), 0, len(pal) - 1).astype(int)]


# ---------------- the floor ----------------

def floor_tile(seed):
    """Dark soil under old leaves. The soil is the same in each, so they join in any order; only the leaves differ."""
    rgb, rng = periodic_field(81, LITTER, .42, .07, FINE_TERMS, tufts=0, grain=.09).copy(), np.random.default_rng(seed)
    for _ in range(46):
        x, y = rng.uniform(3, TW - 4), rng.uniform(2, TH - 3)
        if abs(x - 31.5) / 32 + abs(y - 15.5) / 16 > .93:
            continue
        color, x, y = FALLEN_LEAF[rng.integers(len(FALLEN_LEAF))] * rng.uniform(.7, 1.02), int(x), int(y)
        rgb[y, x], rgb[y, x + 1] = color, color * .85
        if rng.random() < .5:
            rgb[y + 1, x + (rng.random() < .5)] = color * .6
    return tile_from(rgb)


def moss_texture():
    return periodic_field(83, MOSS, .44, .08, FINE_TERMS, tufts=46, grain=.06, tuft_offsets=(2, 1, -1))


def light_spot(seed):
    """Sunlight that came through the crowns: three steps of a pale tone that lies on the ground."""
    rng, cv = np.random.default_rng(seed), Canvas(160, 84)
    phase = rng.uniform(0, 6, 4)
    spots = [(rng.uniform(40, 120), rng.uniform(24, 60), rng.uniform(13, 30)) for _ in range(6)]
    y, x = np.mgrid[:cv.h, :cv.w]
    far = np.min([np.hypot(x - cx, (y - cy) * 2) / r for cx, cy, r in spots], axis=0)
    far += .1 * np.sin(x * .35 + phase[0]) + .1 * np.sin(y * .6 + x * .2 + phase[1])
    cv.a[:] = np.select([far < .7, far < .88, far < 1.05], [.15, .10, .05], 0)
    cv.rgb[cv.a > 0] = SUNLIGHT
    return cv, (cv.w / 2, cv.h / 2)


# ---------------- wood ----------------

def bark(seed):
    """The trees' fine grain, for what is modeled."""
    phase = np.random.default_rng(seed).uniform(0, 6)
    return lambda around, along: -.12 * ((np.floor(around * 5) * 7 + np.floor(along / 3) * 13) % 9 < 1.5) + .05 * np.sin(around * 23 + along * 2.1 + phase) - .04


def grow_moss(prop, count, rng, where):
    """Cushions of moss on what is modeled already: where(u, v, z) says at which points."""
    points = np.concatenate(prop.pts)
    points = points[where(*points[:, :3].T)]
    for u, v, z in points[rng.integers(len(points), size=count), :3]:
        q, normals, _ = ellipsoid_pts(np.array([u, v, z], np.float32), rng.uniform((1.2, 1.2, .5), (3.4, 3.4, 1.1)), n=300, rng=rng)
        prop.solid(q, normals, None, MOSS, -.06 + rng.normal(0, .08, len(q)))


def tapered(radius, loss):
    return lambda t: radius - loss * t


def fallen_trunk(seed, way):
    """A tree that fell long ago: moss along its top, shelf fungi on its side. It lies over three cells along `way` (x or y)."""
    rng, prop, half = np.random.default_rng(seed), Prop3D(), 43
    at = (lambda along, across, z: (along, across, z)) if way == "x" else (lambda along, across, z: (across, along, z))
    for along in np.linspace(-half, half, 220):
        for across in np.arange(-10, 11, .6):
            prop.shadow.append(at(along + 3, across, 0)[:2])
    rotten = lambda around, r, whole: np.repeat((np.array(RINGS[0], np.float32) * (1 if r > whole * .72 else .28))[None], len(around), 0)
    rod(prop, at(-half, 0, 9), at(half, 0, 7.5), 9, OLD_BARK, bark(seed), rotten, rfun=tapered(9.6, 2.2))
    for root, tip in (((-10, -5, 12), (-16, -16, 24)), ((18, 4, 13), (24, 10, 30))):
        rod(prop, at(*root), at(*tip), 2, OLD_BARK, bark(seed + 1), rfun=tapered(2.4, 1.3))
    grow_moss(prop, 210, rng, lambda u, v, z: (z > 11.5) & (z < 19) & (np.sin(at(u, v, z)[0] * .11 + seed) > -.55))
    for along in (-26, -21, 4, 9, 13):
        q, normals, _ = ellipsoid_pts(np.array(at(along, -9.5, rng.uniform(7, 11)), np.float32), at(3, 2.4, 1), n=500, rng=rng)
        prop.solid(q, normals, None, SHELF, 0)
    return prop


def oak_stump(seed, radius=15, height=17):
    """What is left of an old oak, freshly cut, chips about it."""
    rng, prop, grain = np.random.default_rng(seed), Prop3D(), bark(seed)
    prop.ground_disc(3, 1, radius * 1.5)
    bumps = lambda around: 1 + .07 * np.sin(around * 3 + seed) + .05 * np.sin(around * 5)
    for z in np.arange(0, height, .45):
        flared = radius * (1 + .4 * max(0, 1 - z / 9) ** 2)
        around = np.linspace(0, 2 * math.pi, int(flared * 16), endpoint=False)
        r, level = flared * bumps(around), np.full(len(around), z)
        prop.solid(np.column_stack([r * np.cos(around), r * np.sin(around), level]).astype(np.float32),
                   np.column_stack([np.cos(around), np.sin(around), np.full(len(around), .1)]).astype(np.float32), None, OLD_BARK, grain(around, level))
    around = np.linspace(0, 2 * math.pi, 150, endpoint=False)
    for share in np.arange(0, 1.001, .02):
        r = radius * share * bumps(around)
        rings = .72 + .1 * math.sin(share * 34) - .5 * (share > .93) + .05 * np.sin(around * 9) - .25 * (np.abs(np.sin(around * 1.5 + 1)) < .03)
        prop.add(r * np.cos(around), r * np.sin(around), np.full(len(around), height + .3), toned(CUT_WOOD, rings))
    for k in range(6):
        u, v = math.cos(k * 1.05 + .3) * radius, math.sin(k * 1.05 + .3) * radius
        rod(prop, (u * .9, v * .9, 6), (u * 1.9, v * 1.9, -1), 3, OLD_BARK, grain, rfun=tapered(3.6, 2))
    for _ in range(40):
        far, way, chip = rng.uniform(radius * 1.2, radius * 2.1), rng.uniform(0, 2 * math.pi), np.arange(0, 3, .3)
        prop.add(far * math.cos(way) + chip, far * math.sin(way) + 0 * chip, .5 + 0 * chip, hexc("#b8965e") * rng.uniform(.75, 1.1))
    return prop.render()


# ---------------- stone ----------------

def rock_dome(prop, center, radii, seed, mouth=None, facets=26):
    """A mass of rock cut in facets, moss on what looks up.

    center: (u, v); radii: (along u, along v, up); mouth: the half width, the height and the nearest u + v of a black hole that
    looks at the viewer.
    """
    rng, radii = np.random.default_rng(seed), np.array(radii, np.float32)
    ru, rv, height = radii

    def surface(around, up):
        wide = np.cos(up * math.pi / 2) ** .55 * (1 + .08 * np.sin(around * 3 + seed) + .05 * np.sin(around * 7 + 2))
        return np.column_stack([ru * wide * np.cos(around), rv * wide * np.sin(around), height * np.sin(up * math.pi / 2)])

    def unit(ways):
        return ways / np.linalg.norm(ways, axis=1, keepdims=True)
    count = int(ru * rv * 150 + ru * height * 190)
    whole = surface(rng.uniform(0, 2 * math.pi, count), rng.uniform(0, 1, count) ** .9)
    knots = surface(rng.uniform(0, 2 * math.pi, facets), rng.uniform(.02, 1, facets))
    gaps = np.stack([np.linalg.norm((whole - knot) * (1, 1, .8), axis=1) for knot in knots], 1)
    own, (nearest, second) = gaps.argmin(1), np.sort(gaps, 1)[:, :2].T
    faces = unit(unit(knots / radii ** 2) + rng.normal(0, .2, knots.shape))
    past = ((whole - knots[own]) * faces[own]).sum(1)       # past the facet's plane: most of it is cut off
    q = whole - np.clip(.62 * past, -5, 7)[:, None] * faces[own]
    normals = unit(.75 * faces[own] + .25 * unit(q / radii ** 2))
    edge = second - nearest
    light = np.clip(normals @ LIGHT, 0, 1) * .8 + .17 + rng.normal(0, .07, count) - .06 * (edge < .9) + .03 * ((edge > .9) & (edge < 1.9)) - .14 * (q[:, 2] < 4)
    rgb = toned(ROCK, light)
    is_moss = (normals[:, 2] > .5) & (np.sin(q[:, 0] * .15 + seed) + np.sin(q[:, 1] * .18) + rng.normal(0, .35, count) > -.5)
    rgb[is_moss] = toned(MOSS, light[is_moss] * .78 + rng.normal(0, .07, is_moss.sum()))
    under = np.full((count, 3), 24, np.float32)     # a little inside, so that no gap shows between two facets
    if mouth:
        half, tall, nearest_sum = mouth
        across, toward = q[:, 0] - q[:, 1], q[:, 0] + q[:, 1]
        rise = np.clip(q[:, 2] + (toward - nearest_sum) / 2, 0, None)
        hole = (np.abs(across + 2) / half) ** 2.3 + (rise / tall) ** 2.3 + .12 * np.sin(across * .5)
        rgb[(hole < 1.4) & (toward < 6)] *= .5
        is_hole = (hole < 1) & (toward < 6)
        rgb[is_hole], under[is_hole] = DARK, DARK
    for points, colors in ((whole * .9, under), (q, rgb)):
        prop.add(points[:, 0] + center[0], points[:, 1] + center[1], points[:, 2], colors)


def den(seed=4):
    """Rocks the forest has grown over, a black hole among the roots that looks at the viewer. Its middle rock is at (0, 0)."""
    prop, rng = Prop3D(), np.random.default_rng(seed)
    prop.ground_disc(6, 4, 66)
    rock_dome(prop, (38, 42), (46, 40, 66), seed)
    rock_dome(prop, (0, 0), (52, 52, 74), seed + 1, mouth=(25, 40, -72))
    rock_dome(prop, (44, -26), (27, 25, 40), seed + 2)
    rock_dome(prop, (-30, 40), (26, 28, 44), seed + 3)
    grow_moss(prop, 260, rng, lambda u, v, z: (z > 46) & (np.sin(u * .1) + np.sin(v * .13 + 1) > -.2))
    for side, low in ((-1, 8), (1, 20), (-.5, 46), (.7, 50)):
        points = [(0, 0, 76), (side * 14 - 22, -side * 14 - 22, 68), (side * 20 - 38, -side * 20 - 38, 30 + low * .2), (side * 24 - 44, -side * 24 - 44, low * .5)]
        for i, radius in enumerate((3.6, 2.8, 2.0)):
            rod(prop, points[i], points[i + 1], radius, OLD_BARK, bark(seed + i), rfun=tapered(radius, .8))
    return prop


def long_bone(prop, rng, start, way, length, radius):
    """A leg's bone, flat on the ground: thin in the middle, two knobs at each end."""
    (u, v), along, aside = start, np.array([math.cos(way), math.sin(way)]), radius * np.array([-math.sin(way), math.cos(way)])
    end = np.array([u, v]) + length * along
    rod(prop, (u, v, radius), (*end, radius), radius, BONE, rfun=lambda t: radius * (.75 + .5 * (2 * t - 1) ** 2))
    for knob in (start + aside, start - aside, end + aside, end - aside):
        q, normals, _ = ellipsoid_pts(np.array([*knob, radius * 1.2], np.float32), (radius * 1.35,) * 3, n=260, rng=rng)
        prop.solid(q, normals, None, BONE, 0)


def rib(prop, start, way, length, bend):
    """Bent, on its side, thinner toward its end."""
    steps = np.linspace(0, 1, 8)
    along, aside = length * steps, bend * 4 * steps * (1 - steps)
    points = [(start[0] + a * math.cos(way) - b * math.sin(way), start[1] + a * math.sin(way) + b * math.cos(way), .8) for a, b in zip(along, aside)]
    for i, (a, b) in enumerate(zip(points, points[1:])):
        rod(prop, a, b, .95 - .07 * i, BONE)


def skull(prop, rng, at, way):
    """A beast's, its muzzle toward `way`."""
    def put(ahead, aside, up, radii, colors, count):
        u, v = at[0] + ahead * math.cos(way) - aside * math.sin(way), at[1] + ahead * math.sin(way) + aside * math.cos(way)
        q, normals, _ = ellipsoid_pts(np.array([u, v, up], np.float32), radii, n=count, rng=rng)
        prop.solid(q, normals, None, colors, 0)
    put(0, 0, 3.6, (4.4, 4.4, 3.8), BONE, 900)
    for ahead, r in ((3.5, 2.9), (5.8, 2.4), (8, 2)):
        put(ahead, 0, 2.4, (r, r, r * .9), BONE, 900)
    for aside in (-2.5, 2.5):
        put(2.9, aside, 4.6, (1.3, 1.3, 1.2), EYE_HOLE, 200)


def bones(seed=4):
    """Gnawed clean and left about, a skull and some ribs among them: lies on the ground."""
    prop, rng = Prop3D(), np.random.default_rng(seed)
    skull(prop, rng, (-9, 8), -1.7)
    for k in range(3):
        rib(prop, (6 + 4 * k, 11 - 3.4 * k), .5 + .14 * k, 14 - 2 * k, -4)
    long_bone(prop, rng, np.array([3, -4]), -.35, 17, 1.1)
    long_bone(prop, rng, np.array([3, -17]), .55, 14, 1)
    return prop.render()


# ---------------- small things ----------------

def toadstools(seed, cap):
    """A family of big mushrooms, knee high at most; the red ones are spotted."""
    rng, prop = np.random.default_rng(seed), Prop3D()
    prop.ground_disc(1, 0, 7)
    for u, v, z, r in ((0, 0, 9, 4.8), (-6, 3, 6, 3.5), (4, -5, 6, 3.7), (-3, -7, 3.5, 2.5), (8, 4, 4, 2.6)):
        rod(prop, (u, v, 0), (u + .6, v, z), 1, STEM, None, rfun=tapered(r * .3, r * .08), step=.35)
        q, normals, ways = ellipsoid_pts(np.array([u + .6, v, z], np.float32), (r, r, r * .72), rng=rng)
        is_cap = ways[:, 2] > -.08
        prop.solid(q[is_cap], normals[is_cap], None, cap, rng.normal(0, .03, len(q))[is_cap])
        if cap is not RED_CAP:
            continue
        for _ in range(7):
            around, down = rng.uniform(0, 6.3), rng.uniform(.1, 1.25)
            spot = np.array([u + .6 + r * math.sin(down) * math.cos(around), v + r * math.sin(down) * math.sin(around), z + r * .72 * math.cos(down)], np.float32)
            q, normals, _ = ellipsoid_pts(spot, (.8, .8, .5), n=90, rng=rng)
            prop.solid(q, normals, None, STEM, .1)
    return prop.render()


def cobweb(seed, radius=58):
    """A spider's web spread on the ground, torn in places, its ends made fast to stones and roots all round."""
    rng, cv = np.random.default_rng(seed), Canvas(2 * radius + 4, radius + 4)
    cx, cy = cv.w / 2, cv.h / 2
    spokes = 13
    ways = np.linspace(0, 2 * math.pi, spokes, endpoint=False) + rng.uniform(-.16, .16, spokes)
    fars = radius * rng.uniform(.68, 1, spokes)
    spot = lambda way, far: (cx + far * math.cos(way), cy + far * math.sin(way) / 2)      # a round on the ground is half as high on the screen

    def thread(a, b, alpha):
        count = int(max(abs(b[0] - a[0]), abs(b[1] - a[1]))) + 1
        for t in np.linspace(0, 1, count + 1):
            x, y = int(a[0] + (b[0] - a[0]) * t), int(a[1] + (b[1] - a[1]) * t)
            if cv.a[y, x] < alpha:
                cv.rgb[y, x], cv.a[y, x] = SILK, alpha
    for way, far in zip(ways, fars):
        thread((cx, cy), spot(way, far), .5)
    torn = set(rng.choice(spokes, 3, replace=False).tolist())
    for ring in np.arange(.16, .9, .13):
        for k in range(spokes):
            if ring > .5 and k in torn:
                continue
            a, b = (spot(ways[i % spokes], fars[i % spokes] * ring * rng.uniform(.97, 1.03)) for i in (k, k + 1))
            middle = [cx + ((a[0] + b[0]) / 2 - cx) * .93, cy + ((a[1] + b[1]) / 2 - cy) * .93]       # each thread hangs in toward the middle
            thread(a, middle, .34)
            thread(middle, b, .34)
    return cv, (cx, cy)


# ---------------- the written set ----------------

def standing(picture):
    """A prop on the field's canvas (or already an image), with the field's pivot."""
    return picture, ((picture.w if isinstance(picture, Canvas) else picture.width) / 2, FOOT)


# name: (what draws it, its tilemap layer). What blocks its cell is on Walls.
PROPS = {"mossy_boulder_a": (lambda: standing(boulder_prop(4)), "Walls"), "mossy_boulder_b": (lambda: standing(boulder_prop(7)), "Walls"),
         "mossy_stone_a": (lambda: standing(stone_prop(14)), "Walls"), "mossy_stone_b": (lambda: standing(stone_prop(9)), "Walls"),
         "oak_stump_a": (partial(oak_stump, 6), "Walls"), "oak_stump_b": (partial(oak_stump, 7, 13, 14), "Walls"), "oak_stump_c": (partial(oak_stump, 8, 16, 12), "Walls"),
         "toadstools_a": (partial(toadstools, 1, RED_CAP), "Decor"), "toadstools_b": (partial(toadstools, 2, BROWN_CAP), "Decor"),
         "toadstools_c": (partial(toadstools, 5, RED_CAP), "Decor"),
         "cobweb_a": (partial(cobweb, 4), "Flat"), "cobweb_b": (partial(cobweb, 9, 46), "Flat"), "bones": (bones, "Flat"),
         **{f"light_spot_{letter}": (partial(light_spot, seed), "Flat") for seed, letter in enumerate("abcd")}}
# key: (what models it, its footprint in cells, where the footprint's near corner lies from the model's middle).
BLOCKS = {"fallen_trunk": (partial(fallen_trunk, 3, "x"), (3, 1), (-1.5 * CELL, -.5 * CELL)),
          "fallen_trunk_y": (partial(fallen_trunk, 5, "y"), (1, 3), (-.5 * CELL, -1.5 * CELL)),
          "den": (den, (4, 4), (-54, -54))}


def block_entry(out, key, model, size, corner):
    """A thing of several cells, cut as a building is: a strip for each cell of its front edges."""
    canvas, (px, up) = model().render()
    u, v = corner
    front = (px + u - v, canvas.h - up - (u + v) / 2)
    image = canvas.image()
    image = image.crop((0, 0, image.width, max(image.height, int(front[1]) + 2)))       # every strip's pivot stays inside
    image.save(out / f"{key}.png")
    return building_entry("None", f"{key}.png", image, size, front)


def write(art_root):
    out = Path(art_root) / "Forest"
    out.mkdir(parents=True, exist_ok=True)
    moss = moss_texture()
    ground = {f"forest_floor_{letter}": floor_tile(seed) for seed, letter in enumerate("abcde")}
    ground |= {"moss": tile_from(moss), **{f"moss_blend_{mask:02d}": tile for mask, tile in enumerate(dual_set(moss, 83, rim=.9, fade=.2, soft=.09))}}
    for name, tile in ground.items():
        (tile.image() if isinstance(tile, Canvas) else tile).save(out / f"{name}.png")
    props = {name: (standing(canvas), "Walls") for name, canvas in forest_plants.trees().items()}
    props |= {name: (standing(canvas), "Decor") for name, canvas in forest_plants.plants().items()}
    props |= {name: (draw(), layer) for name, (draw, layer) in PROPS.items()}
    objects = {}
    for name, ((canvas, pivot), layer) in props.items():
        image = canvas if not isinstance(canvas, Canvas) else canvas.image()
        image.save(out / f"{name}.png")
        objects[name] = {"file": f"{name}.png", "w": image.width, "h": image.height, "pivot": [num(value) for value in pivot], "layer": layer}
    manifest = {"pixelsPerUnit": 64, "filter": "point", "ground": {name: f"{name}.png" for name in ground},
                "buildings": {key: block_entry(out, key, *block) for key, block in BLOCKS.items()}, "objects": objects}
    (out / "forest.manifest.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
