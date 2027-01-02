"""How the wind moves every plant: a sway mask beside each plant's sprite, and short tufts for the flat grass (Living
world, M1).

Usage: python3 -I wind.py <art root>   (writes <sprite>_sway.png beside each plant's sprite, and grass_tuft_a to _c into
<art root>/Placeholders/; art/build.py runs every set). A plant missing in <art root> is read from the shipped art, so
this set comes after the ones that draw the plants.

A mask has its sprite's size and is read by the plants' shader where the moved pixel lands, so it is filled over the whole
canvas. Its channels are data, not color:
  R  how far the pixel moves to the right at bend 1: 255 = REACH art pixels; 0 at the foot, growing with the height
  G  the leaves' flutter: 255 = FLUTTER art pixels; 0 on trunks and bare branches
B is 0 and A is 255, both unread: the shader knows where a plant stands from its tile, so the whole plant bends in one gust.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402

SHIPPED = os.path.join(HERE, "../../Assets/_Pit/Art")
REACH, FLUTTER = 8.0, 2.0
FOOT = 16  # a plant's foot, its pivot, above its sprite's bottom
# The farthest the shader bends a plant at full wind strength (1), to the right and to the left, and the most its flutter
# reaches, in shares of G. The light wind is about 0.4 of it.
BEND_RIGHT, BEND_LEFT, FLUTTER_PEAK = 2.0, 0.6, 1.5
FIELD, VILLAGE, FOREST = "Placeholders", "Village/Objects", "Forest"

# Trees and bushes bend as one: the top's sway at bend 1 and the leaves' flutter in art pixels, and the height above the
# foot where the leaves begin.
TREES = {
    "tree": (5.0, 1.5, 64), "pine": (6.0, 1.0, 28), "birch": (6.0, 1.7, 56), "dead_tree": (2.6, 0.0, 0),
    "young_tree": (3.4, 1.2, 34), "young_birch": (3.8, 1.3, 30), "young_pine": (3.6, 0.9, 14), "bush": (1.6, 1.0, 6),
}
# Low plants are several stalks, each standing on its own spot: the tallest stalk's sway and flutter at its tip.
STALKS = {"fern": (2.5, 0.6), "tall_grass": (3.0, 0.0), "flowers_red": (2.2, 0.0), "flowers_yellow": (2.2, 0.0)}
# The old forest's, which stand in a folder of their own.
FOREST_TREES = {
    **{f"old_oak_{letter}": (4.2, 1.4, 92) for letter in "abcdef"}, **{f"beech_{letter}": (5.4, 1.5, 100) for letter in "abc"},
    **{f"spruce_{letter}": (5.6, 0.9, 20) for letter in "abc"}, "young_spruce": (3.4, 0.9, 10),
    **{f"old_birch_{letter}": (6.0, 1.6, 78) for letter in "ab"}, **{f"rowan_{letter}": (4.0, 1.3, 52) for letter in "ab"},
    **{f"hazel_{letter}": (2.6, 1.2, 18) for letter in "ab"}, **{f"snag_{letter}": (0.8, 0.0, 0) for letter in "ab"},
}
# A plant here is one clump, its leaves joined, so it bends as one from its foot.
FOREST_PLANTS = {
    **{f"big_fern_{letter}": (2.4, 0.7, 5) for letter in "abcd"}, **{f"{name}_{letter}": sway for letter in "ab" for name, sway in (
        ("bracken", (2.4, 0.7, 5)), ("burdock", (1.4, 0.5, 6)), ("nettles", (2.4, 0.7, 6)), ("brambles", (1.0, 0.6, 6)), ("foxglove", (2.8, 0.5, 10)),
        ("lilies", (1.6, 0.5, 4)), ("blueberries", (0.8, 0.5, 4)), ("sedge", (3.0, 0.4, 6)))},
}
# In a bed only what grows moves: its sway and flutter; the stones and the soil around it stand still.
BEDS = {"flower_bed": (1.3, 0.6), "garden_row": (0.8, 0.6)}
# From the root to the tip, the flat grass's own greens.
BLADE = [tuple(int(c[i:i + 2], 16) for i in (0, 2, 4))
         for c in ("26301b", "32401f", "3f5228", "4e6431", "5f783a", "738c45", "8ba354", "a3b862")]
# The short tufts on the flat grass: the sprite's size, the tufts on one, the tallest tip's sway, and a seed for each sprite.
TUFT_W, TUFT_H, TUFTS, TUFT_SWAY = 64, 44, 9, 4.0
TUFT_SEEDS = {"grass_tuft_a": 121, "grass_tuft_b": 134, "grass_tuft_c": 142}


def tree_sway(solid, foot_y, sway, leaf, leaves_from):
    """Sway and flutter by height alone. A crown that would leave its canvas on the right sways less
    toward that edge, so no twig is cut."""
    h, w = solid.shape
    up = foot_y - np.arange(h)[:, None] * np.ones((1, w))
    top = foot_y - np.argmax(solid.any(1))
    bend = sway * np.clip(up / top, 0, 1) ** 1.5
    flutter = np.where(up > leaves_from, leaf, 0.0)
    ys, xs = np.nonzero(solid)
    if np.max(xs + np.round(bend[ys, xs] * BEND_RIGHT + flutter[ys, xs] * FLUTTER_PEAK)) > w - 1:
        bend = np.minimum(bend, (w - 1 - np.arange(w))[None, :] / BEND_RIGHT * 0.5)
    return bend, flutter


def stalks_of(solid):
    """Each solid pixel's stalk (a group of touching pixels, corners included), numbered from 1."""
    h, w = solid.shape
    stalk = np.zeros((h, w), int)
    count = 0
    for y, x in zip(*np.nonzero(solid)):
        if stalk[y, x]:
            continue
        count += 1
        stalk[y, x], todo = count, [(y, x)]
        while todo:
            cy, cx = todo.pop()
            for ny in range(max(cy - 1, 0), min(cy + 2, h)):
                for nx in range(max(cx - 1, 0), min(cx + 2, w)):
                    if solid[ny, nx] and not stalk[ny, nx]:
                        stalk[ny, nx] = count
                        todo.append((ny, nx))
    return stalk, count


def spread(values, known):
    """Fills the rest of the canvas with the nearest known pixel's values: of the same row, or else of the nearest row."""
    h, w = known.shape
    out = values.copy()
    rows = np.nonzero(known.any(1))[0]
    for y in rows:
        xs = np.nonzero(known[y])[0]
        out[y] = values[y, xs[np.argmin(np.abs(np.arange(w)[:, None] - xs[None]), axis=1)]]
    for y in range(h):
        if y not in rows:
            out[y] = out[rows[np.argmin(np.abs(rows - y))]]
    return out


def stalk_sway(solid, sway, leaf):
    """Sway and flutter by the height above each stalk's own root, the tallest stalk moving most."""
    stalk, count = stalks_of(solid)
    ys = np.arange(solid.shape[0])[:, None] * np.ones((1, solid.shape[1]))
    up = np.zeros(solid.shape)
    for i in range(1, count + 1):
        own = stalk == i
        up[own] = ys[own].max() - ys[own]
    share = up / up.max()
    both = np.dstack([sway * share ** 1.5, np.where(share > 0.4, leaf, 0.0)])
    both = spread(both, solid)
    return both[..., 0], both[..., 1]


def bed_sway(rgba, sway, leaf):
    """What grows in a bed: neither the grey stones nor the brown soil and boards."""
    r, g, b = (rgba[..., i].astype(int) for i in range(3))
    is_leaf, is_bloom = (g > r + 6) & (g > b + 6), np.maximum(np.maximum(r, g), b) - np.minimum(np.minimum(r, g), b) > 75
    is_white = np.minimum(np.minimum(r, g), b) > 175
    grows = (rgba[..., 3] > 0) & (is_leaf | is_bloom | is_white)
    # The mask is read where a pixel lands, so a bloom never covers the stone beside it.
    return np.where(grows, sway, 0.0), np.where(grows, leaf, 0.0)


def mask(name, rgba, sway, flutter):
    """The mask's image; stops if a full wind would push a pixel of the plant off the canvas."""
    h, w = sway.shape
    ys, xs = np.nonzero(rgba[..., 3] > 0)
    most = flutter[ys, xs] * FLUTTER_PEAK
    right = xs + np.where(sway[ys, xs] + most > 0, np.round(sway[ys, xs] * BEND_RIGHT + most), 0)
    left = xs - np.round(sway[ys, xs] * BEND_LEFT + most)
    if right.max() > w - 1 or left.min() < 0:
        sys.exit(f"{name}: a full wind pushes it off its canvas ({left.min():.0f} to {right.max():.0f} of {w})")
    out = np.zeros((h, w, 4))
    out[..., 3] = 255
    out[..., 0] = np.round(sway / REACH * 255)
    out[..., 1] = np.round(flutter / FLUTTER * 255)
    if out.max() > 255:
        sys.exit(f"{name}: sways farther than its mask can hold")
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def grass_tuft(seed):
    """Short tufts of a few curved blades on the flat grass, dark at the root and light at the tip, spread over the cell's
    diamond; and each pixel's height above its own tuft's root, for the mask."""
    rng = np.random.default_rng(seed)
    image, up = np.zeros((TUFT_H, TUFT_W, 4), np.uint8), np.zeros((TUFT_H, TUFT_W))
    spots = []
    while len(spots) < TUFTS:
        x, y = rng.uniform(-1, 1, 2)
        if abs(x) + abs(y) < 1 and all(abs(x - sx) * 20 > 6 or abs(y - sy) * 13 > 4 for sx, sy in spots):
            spots.append((x, y))
    # From the back to the front, so a nearer tuft covers the one behind it.
    for x, y in sorted(((TUFT_W / 2 + x * 20, round(TUFT_H - 1 - FOOT + y * 13)) for x, y in spots), key=lambda spot: spot[1]):
        height = int(rng.integers(10, 15))
        for _ in range(int(rng.integers(4, 7))):
            root, reach = x + rng.uniform(-2.5, 2.5), rng.uniform(0.55, 1) * height
            lean, tone = rng.uniform(-3.5, 3.5), rng.uniform(-0.6, 0.6)
            for k in range(int(reach)):
                share = k / reach
                shade = int(np.clip(round(0.6 + share * 6.6 + tone), 0, len(BLADE) - 1))
                column = int(round(root + lean * share ** 1.6))
                image[y - k, column], up[y - k, column] = (*BLADE[shade], 255), k
    return image, up


def tuft_sway(solid, up):
    """Sway by the height above each tuft's own root, no flutter."""
    sway = spread((TUFT_SWAY * (up / up.max()) ** 1.5)[..., None], solid)[..., 0]
    return sway, np.zeros(solid.shape)


def read(art_root, folder, name):
    path = f"{art_root}/{folder}/{name}.png"
    if not os.path.exists(path):
        path = f"{SHIPPED}/{folder}/{name}.png"
    return np.array(Image.open(path).convert("RGBA"))


def write(art_root):
    for folder in (FIELD, VILLAGE, FOREST):
        os.makedirs(f"{art_root}/{folder}", exist_ok=True)

    def save(folder, name, rgba, sway, flutter):
        mask(name, rgba, sway, flutter).save(f"{art_root}/{folder}/{name}_sway.png")

    for folder, name, (sway, leaf, leaves_from) in [*((FIELD, *tree) for tree in TREES.items()),
                                                    *((FOREST, *plant) for plant in (FOREST_TREES | FOREST_PLANTS).items())]:
        rgba = read(art_root, folder, name)
        # The shadow on the ground is see-through; it lies at the foot, where nothing moves.
        save(folder, name, rgba, *tree_sway(rgba[..., 3] > 250, rgba.shape[0] - FOOT - 1, sway, leaf, leaves_from))
    for name, (sway, leaf) in STALKS.items():
        rgba = read(art_root, FIELD, name)
        save(FIELD, name, rgba, *stalk_sway(rgba[..., 3] > 250, sway, leaf))
    for name, seed in TUFT_SEEDS.items():
        rgba, up = grass_tuft(seed)
        Image.fromarray(rgba, "RGBA").save(f"{art_root}/{FIELD}/{name}.png")
        save(FIELD, name, rgba, *tuft_sway(rgba[..., 3] > 0, up))
    for name, (sway, leaf) in BEDS.items():
        rgba = read(art_root, VILLAGE, name)
        save(VILLAGE, name, rgba, *bed_sway(rgba, sway, leaf))


if __name__ == "__main__":
    write(sys.argv[1])
