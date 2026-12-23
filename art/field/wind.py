"""How the wind moves every plant: a sway mask beside each plant's sprite, and short tufts for the flat grass (Living
world, M1).

Usage: python3 -I wind.py <art root>   (writes <sprite>_sway.png beside each plant's sprite, and grass_tuft_a to _c into
<art root>/Placeholders/; art/build.py runs every set). A plant missing in <art root> is read from the shipped art, so
this set comes after the ones that draw the plants.

A mask has its sprite's size and is read by the plants' shader where the moved pixel lands, so it is filled over the whole
canvas. Its channels are data, not color:
  R  how far the pixel moves to the right at bend 1: 255 = REACH art pixels; 0 at the foot, growing with the height
  G  the leaves' flutter: 255 = FLUTTER art pixels; 0 on trunks and bare branches
  B  the pixel's height above the plant's foot (the sprite's pivot) in art pixels, plus UP
  A  its distance to the right of the foot in art pixels, plus RIGHT
B and A give every pixel of a plant the same foot, so the whole plant bends in one gust.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402

SHIPPED = os.path.join(HERE, "../../Assets/_Pit/Art")
REACH, FLUTTER = 8.0, 2.0
UP, RIGHT = 16, 128
# The farthest the shader bends a plant at full wind strength (1), to the right and to the left, and the most its flutter
# reaches, in shares of G. The light wind is about 0.4 of it.
BEND_RIGHT, BEND_LEFT, FLUTTER_PEAK = 2.0, 0.6, 1.5
FIELD, VILLAGE = "Placeholders", "Village/Objects"

# Trees and bushes bend as one: the top's sway at bend 1 and the leaves' flutter in art pixels, and the height above the
# foot where the leaves begin.
TREES = {
    "tree": (5.0, 1.5, 60), "pine": (6.0, 1.0, 28), "birch": (6.0, 1.7, 56), "dead_tree": (2.6, 0.0, 0),
    "young_tree": (3.4, 1.2, 34), "young_birch": (3.8, 1.3, 30), "young_pine": (3.6, 0.9, 14), "bush": (1.6, 1.0, 6),
}
# Low plants are several stalks, each standing on its own spot: the tallest stalk's sway and flutter at its tip.
STALKS = {"fern": (2.5, 0.6), "tall_grass": (3.0, 0.0), "flowers_red": (2.2, 0.0), "flowers_yellow": (2.2, 0.0)}
# In a bed only what grows moves: its sway and flutter; the stones and the soil around it stand still.
BEDS = {"flower_bed": (1.3, 0.6), "garden_row": (0.8, 0.6)}
# From the root to the tip, the flat grass's own greens.
BLADE = [tuple(int(c[i:i + 2], 16) for i in (0, 2, 4))
         for c in ("26301b", "32401f", "3f5228", "4e6431", "5f783a", "738c45", "8ba354", "a0b563")]
TUFT_W, TUFT_H, TUFT_SWAY = 64, 44, 4.0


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


def mask(name, rgba, pivot, sway, flutter):
    """The mask's image; stops if a full wind would push a pixel of the plant off the canvas."""
    h, w = sway.shape
    ys, xs = np.nonzero(rgba[..., 3] > 0)
    most = flutter[ys, xs] * FLUTTER_PEAK
    right = xs + np.where(sway[ys, xs] + most > 0, np.round(sway[ys, xs] * BEND_RIGHT + most), 0)
    left = xs - np.round(sway[ys, xs] * BEND_LEFT + most)
    if right.max() > w - 1 or left.min() < 0:
        sys.exit(f"{name}: a full wind pushes it off its canvas ({left.min():.0f} to {right.max():.0f} of {w})")
    out = np.zeros((h, w, 4))
    out[..., 0] = np.round(sway / REACH * 255)
    out[..., 1] = np.round(flutter / FLUTTER * 255)
    out[..., 2] = (h - 1 - np.arange(h))[:, None] - pivot[1] + UP
    out[..., 3] = np.arange(w)[None, :] - pivot[0] + RIGHT
    if out.min() < 0 or out.max() > 255:
        sys.exit(f"{name}: too large for its mask's channels")
    return Image.fromarray(out.astype(np.uint8), "RGBA")


def grass_tuft(seed, spots):
    """Short tufts of a few curved blades on the flat grass, dark at the root and light at the tip."""
    rng = np.random.default_rng(seed)
    image = np.zeros((TUFT_H, TUFT_W, 4), np.uint8)
    for x, y in spots:
        height = int(rng.integers(9, 14))
        for _ in range(int(rng.integers(3, 6))):
            root, reach = x + rng.uniform(-2.5, 2.5), rng.uniform(0.55, 1) * height
            lean, tone = rng.uniform(-3, 3), rng.uniform(-0.8, 0.4)
            for k in range(int(reach)):
                up = k / reach
                shade = int(np.clip(round(2.2 + up * 4.5 + tone), 0, len(BLADE) - 1))
                image[y - k, int(round(root + lean * up ** 1.6))] = (*BLADE[shade], 255)
    return image


def tufts():
    """Three groups of five tufts, apart from one another, so each bends on its own."""
    return {
        "grass_tuft_a": grass_tuft(121, [(17, 28), (31, 22), (44, 27), (25, 39), (39, 36)]),
        "grass_tuft_b": grass_tuft(134, [(20, 24), (36, 19), (14, 35), (31, 34), (46, 32)]),
        "grass_tuft_c": grass_tuft(142, [(15, 30), (28, 26), (45, 22), (37, 38), (23, 41)]),
    }


def read(art_root, folder, name):
    path = f"{art_root}/{folder}/{name}.png"
    if not os.path.exists(path):
        path = f"{SHIPPED}/{folder}/{name}.png"
    return np.array(Image.open(path).convert("RGBA"))


def write(art_root):
    for folder in (FIELD, VILLAGE):
        os.makedirs(f"{art_root}/{folder}", exist_ok=True)

    def save(folder, name, rgba, pivot, sway, flutter):
        mask(name, rgba, pivot, sway, flutter).save(f"{art_root}/{folder}/{name}_sway.png")

    for name, (sway, leaf, leaves_from) in TREES.items():
        rgba = read(art_root, FIELD, name)
        h, w = rgba.shape[:2]
        # The shadow on the ground is see-through; it lies at the foot, where nothing moves.
        save(FIELD, name, rgba, (w // 2, 16), *tree_sway(rgba[..., 3] > 250, h - 17, sway, leaf, leaves_from))
    for name, (sway, leaf) in STALKS.items():
        rgba = read(art_root, FIELD, name)
        save(FIELD, name, rgba, (rgba.shape[1] // 2, 16), *stalk_sway(rgba[..., 3] > 250, sway, leaf))
    for name, rgba in tufts().items():
        Image.fromarray(rgba, "RGBA").save(f"{art_root}/{FIELD}/{name}.png")
        save(FIELD, name, rgba, (TUFT_W // 2, 16), *stalk_sway(rgba[..., 3] > 0, TUFT_SWAY, 0.0))
    for name, (sway, leaf) in BEDS.items():
        rgba = read(art_root, VILLAGE, name)
        pivot = {"flower_bed": (25, 15), "garden_row": (32, 16)}[name]
        save(VILLAGE, name, rgba, pivot, *bed_sway(rgba, sway, leaf))


if __name__ == "__main__":
    write(sys.argv[1])
