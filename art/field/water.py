"""The living world's water (M3): the ford's bed, the tiles a map is painted with, reeds, lily pads, a plank bridge, a jetty,
and what feet do in the shallows. The surface itself (ripples, foam, the bank) is the shader's.

Usage: python3 -I water.py <art root>   (writes <art root>/Water/ with water.manifest.json; art/build.py runs every set)

The deck of the bridge and of the jetty is cut into one sprite a cell, as a building is into strips: the manifest names each
piece's cell, counted from the anchor cell, and its pivot is that cell's center. A piece may hang over into its neighbor (the
edge of the planks, a post in the water), so its size is its own. The bridge goes straight up the screen, along a road three
cells wide (x - y one less, the same and one more than the anchor's); its rails stand on the cells beside it. The jetty goes
from the shore along +y, up and to the left. Both lie level with the ground: the water is below them.
The ring, the patch and the splashes are gray and get the water's colors in the game.
"""
import json
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402
from field_art import TH, TW, tile_from  # noqa: E402
from wind import FOOT, mask, spread  # noqa: E402

FPS = 20
GRAVITY = 190  # art pixels a second a second, for a splash's drops
BED = 128  # the bed's picture repeats after this many art pixels, both ways
SAND, GRAVEL, UMBER = np.array((134, 116, 78)), np.array((128, 130, 120)), np.array((92, 86, 72))


def ramp(*colors):
    return [tuple(int(c[i:i + 2], 16) for i in (0, 2, 4)) for c in colors]


# Each look's eight tones from the darkest to the lightest; the game's WaterLook assets have the same.
LOOKS = {
    "marsh": ramp("1c2a27", "243530", "2c4139", "364e42", "435c4a", "546c52", "687e5c", "83966c"),
    "lake": ramp("1a2a33", "213641", "29434f", "33515d", "40626b", "527479", "678a89", "86a59f"),
}
WOOD = ramp("3a2a1e", "4e3a28", "624a32", "745a3e", "866a4a")
REED = ramp("26301b", "33401f", "46552a", "5a6a34", "728040", "8b9550", "a5aa64")
CATTAIL, CATTAIL_DARK = (104, 70, 42), (74, 48, 32)
PAD_LIGHT, PAD, PAD_DARK = (112, 136, 70), (86, 112, 56), (60, 84, 44)

REEDS_W, REEDS_H, REED_SWAY = 96, 84, 6.0
REED_SEEDS = {"reeds_a": 301, "reeds_b": 322, "reeds_c": 343}
PAD_SEEDS = {"lily_pads_a": 411, "lily_pads_b": 423, "lily_pads_c": 436, "lily_pads_d": 448}

PLANK = 8
BRIDGE_HALF, BRIDGE_NEAR, BRIDGE_FAR = 48, -40, 80  # around the anchor cell's center, in art pixels
RAIL_OFF, RAIL_STEP, RAIL_TOP = 48, 32, 16  # from the bridge's middle; from post to post; the beam above the planks
JETTY_CELLS, JETTY_START = 4, 10  # the anchor is the cell on the shore, where the planks begin a third of the way in
LIP = 4  # the planks' thickness


def noise(rng, cell_x, cell_y, size=BED):
    """Smooth noise from 0 to 1 that repeats after `size` pixels."""
    nx, ny = size // cell_x, size // cell_y
    grid = rng.random((ny, nx))
    y, x = np.mgrid[0:size, 0:size]
    fx, fy = x / cell_x, y / cell_y
    ix, iy = fx.astype(int), fy.astype(int)
    tx, ty = fx - ix, fy - iy
    top = grid[iy % ny, ix % nx] * (1 - tx) + grid[iy % ny, (ix + 1) % nx] * tx
    low = grid[(iy + 1) % ny, ix % nx] * (1 - tx) + grid[(iy + 1) % ny, (ix + 1) % nx] * tx
    return top * (1 - ty) + low * ty


def bed():
    """Sand, gravel and a few flat stones, as they lie under the shallows; repeats both ways."""
    rng = np.random.default_rng(31)
    out = SAND * (0.8 + 0.42 * noise(rng, 4, 2) + 0.16 * noise(rng, 16, 8))[..., None]
    y, x = np.mgrid[0:BED, 0:BED]
    for i in range(BED * BED // 110):
        cx, cy = rng.uniform(0, BED, 2)
        rx = rng.choice([1.4, 2, 2.6, 3.6, 5], p=[0.34, 0.3, 0.2, 0.11, 0.05])
        ry, tone = rx * 0.55, rng.uniform(0.75, 1.15)
        dx, dy = (x - cx + BED / 2) % BED - BED / 2, (y - cy + BED / 2) % BED - BED / 2
        out[(dx / rx) ** 2 + ((dy - 1) / ry) ** 2 < 1] *= 0.7
        stone, color = (dx / rx) ** 2 + (dy / ry) ** 2 < 1, (GRAVEL if i % 3 else UMBER) * tone
        out[stone] = color
        out[stone & (dy < -ry * 0.3)] = color * 1.16
    return np.clip(out, 0, 255).astype(np.uint8)


def painting_tile(look, depth, bed_rgb):
    """What the Tile Palette and the painted map show in the editor; the game draws the surface instead."""
    rng = np.random.default_rng(57)
    tones, wave = LOOKS[look], noise(rng, 16, 4)[:TH, :TW]
    rgb = np.array(tones)[np.clip(np.round(1 + wave * 4), 0, 7).astype(int)].astype(np.float32)
    if depth == "shallow":
        rgb = rgb * 0.4 + bed_rgb[:TH, :TW] * 0.6
    if depth == "covered":  # planks over it, so that a painter tells it from the deep water
        y, x = np.mgrid[0:TH, 0:TW]
        rgb[(y % PLANK < 3) & (abs(x - TW / 2) < 20)] = WOOD[3]
    return tile_from(np.clip(rgb, 0, 255)).image()


def reeds(seed):
    """A clump over a cell's diamond, longer along the screen, and each pixel's height above its own reed's foot."""
    rng = np.random.default_rng(seed)
    image, up = np.zeros((REEDS_H, REEDS_W, 4), np.uint8), np.zeros((REEDS_H, REEDS_W))

    def dot(x, y, k, color):
        if 0 <= x < REEDS_W and 0 <= y - k < REEDS_H:
            image[y - k, x], up[y - k, x] = (*color, 255), k

    spots = []
    while len(spots) < 9:
        x, y = rng.uniform(-1, 1, 2)
        if abs(x) + abs(y) < 1 and all(abs(x - sx) * 26 > 5 or abs(y - sy) * 10 > 3 for sx, sy in spots):
            spots.append((x, y))
    for x, y in sorted(((REEDS_W / 2 + x * 26, round(REEDS_H - 1 - FOOT + y * 10)) for x, y in spots), key=lambda s: s[1]):
        tall = int(rng.integers(30, 41))
        for _ in range(int(rng.integers(4, 7))):
            foot, top = x + rng.uniform(-3.5, 3.5), int(rng.uniform(0.5, 0.9) * tall)
            lean, tone = rng.uniform(-6, 6), rng.uniform(-1, 0.7)
            for k in range(top):
                f = k / top
                column, shade = int(round(foot + lean * f ** 2)), int(np.clip(round(f * 5 + tone), 0, 6))
                dot(column, y, k, REED[shade])
                if f < 0.6:
                    dot(column + 1, y, k, REED[max(0, shade - 1)])
        for _ in range(int(rng.integers(0, 3))):
            foot, top, lean = x + rng.uniform(-2.5, 2.5), int(rng.uniform(0.82, 1) * tall), rng.uniform(-2, 2)
            for k in range(top):
                column = int(round(foot + lean * (k / top) ** 2))
                is_head = top - 11 < k < top - 3
                dot(column, y, k, CATTAIL if is_head else REED[3])
                if is_head:
                    dot(column + 1, y, k, CATTAIL_DARK)
    return image, up


def lily_pads(seed):
    """Three to five pads in a cell's diamond, each with its notch; every other tile has a flower."""
    rng = np.random.default_rng(seed)
    image, spots = np.zeros((TH, TW, 4), np.uint8), []
    count = int(rng.integers(3, 6))
    while len(spots) < count:
        x, y = rng.uniform(-0.8, 0.8, 2)
        if abs(x) + abs(y) < 0.8 and all(abs(x - sx) * 32 > 13 or abs(y - sy) * 16 > 6 for sx, sy in spots):
            spots.append((x, y))
    rows, columns = np.mgrid[0:TH, 0:TW]
    for i, (x, y) in enumerate(spots):
        w, h = ((13, 7), (11, 6), (9, 5), (12, 6))[int(rng.integers(4))]
        cx, cy, notch = round(TW / 2 + x * 32) + (w % 2) / 2, round(TH / 2 + y * 16) + (h % 2) / 2, rng.uniform(-np.pi, np.pi)
        u, v = (columns + 0.5 - cx) / (w / 2), (rows + 0.5 - cy) / (h / 2)
        away = np.abs((np.arctan2(v, u) - notch + np.pi) % (2 * np.pi) - np.pi)
        pad = (u * u + v * v < 1) & ~((away < 0.32) & (u * u + v * v > 0.05))
        for part, color in ((pad, PAD), (pad & (u + v < -0.45), PAD_LIGHT), (pad & (u + v >= 0.6), PAD_DARK)):
            image[part] = (*color, 255)
        if i == 0 and seed % 2:
            fx, fy = int(cx), int(cy) - 1
            for dx, dy, color in ((0, -1, (226, 214, 206)), (-1, 0, (214, 176, 184)), (1, 0, (214, 176, 184)), (0, 0, (238, 226, 160))):
                image[fy + dy, fx + dx] = (*color, 255)
    return image


def plank_tone(plank, along, is_seam):
    """A worn plank's shade: its own tone, a dark seam, a few knots along it."""
    tone = 2 + ((plank * 7919) % 5 > 1) + ((plank * 31) % 7 == 0)
    return max(0, min(4, tone) - (2 if is_seam else 0) - ((along * 3 + plank * 29) % 23 == 0))


class Pieces:
    """Pixels by the cell they belong to; x to the right and y up from the anchor cell's center."""

    def __init__(self):
        self.pixels = {}

    def dot(self, cell, x, y, color, alpha=255):
        self.pixels.setdefault(cell, {})[x, y] = (*color, alpha)

    def cut(self):
        """Every cell's image and its pivot, the cell's center, in pixels from the left and from the bottom."""
        for (a, b), dots in sorted(self.pixels.items()):
            xs, ys = [x for x, _ in dots], [y for _, y in dots]
            left, low = min(xs), min(ys)
            image = np.zeros((max(ys) - low + 1, max(xs) - left + 1, 4), np.uint8)
            for (x, y), color in dots.items():
                image[len(image) - 1 - (y - low), x - left] = color
            yield (a, b), image, ((a - b) * 32 - left, (a + b) * 16 - low)


def bridge():
    pieces = Pieces()
    for y in range(BRIDGE_NEAR - LIP - 3, BRIDGE_FAR):
        plank = (y - BRIDGE_NEAR) // PLANK
        short = (plank * 37) % 4  # planks don't end in one line
        for x in range(-BRIDGE_HALF + short // 2, BRIDGE_HALF - short % 3):
            top = max(y, BRIDGE_NEAR)
            cell = (int(np.floor((x + 0.5) / 64 + (top + 0.5) / 32 + 0.5)), int(np.floor((top + 0.5) / 32 - (x + 0.5) / 64 + 0.5)))
            if y < BRIDGE_NEAR - LIP:
                pieces.dot(cell, x, y, (12, 12, 10), 90)
            elif y < BRIDGE_NEAR:
                pieces.dot(cell, x, y, WOOD[0 if y < BRIDGE_NEAR - 1 else 1])
            else:
                row = (y - BRIDGE_NEAR) % PLANK
                pieces.dot(cell, x, y, WOOD[min(4, plank_tone(plank, x, row == 0) + (row == PLANK - 1))])
    return pieces


def rail(is_end):
    """A post and the beam from its top to the next post up the screen (none on the last), pivot at the post's foot."""
    image = np.zeros((RAIL_TOP + (4 if is_end else RAIL_STEP), 6, 4), np.uint8)
    h = len(image)

    def row(up, colors):
        image[h - 1 - up, 6 - len(colors) if len(colors) == 6 else 1:][:len(colors)] = [(*WOOD[c], 255) for c in colors]

    for up in range(RAIL_TOP, h):
        if not is_end:
            row(up, (4, 3 if up % 9 else 2, 3 if up % 9 else 2, 1))
    for up in range(0, RAIL_TOP + 4):
        row(up, (4,) * 6 if up > RAIL_TOP + 1 else (0,) * 6 if up == 0 else (2, 3, 2, 2, 1, 0))
    return image


def jetty():
    """Planks across, along +y; 32 units a cell, sx = u - v, up = (u + v) / 2, the anchor cell's near corner at (0, 0)."""
    pieces = Pieces()
    length = JETTY_CELLS * 32 - 3

    def put(cell_v, sx, up, color, alpha=255):
        pieces.dot((0, int(cell_v // 32)), int(sx), int(up) - 16, color, alpha)

    for v in range(JETTY_START, length):  # the long side under the planks and its shadow
        for down in range(1, LIP + 4):
            for half in (0, 1):
                put(v, -v - half, np.floor(v / 2) - down, WOOD[1 if down == 1 else 0] if down <= LIP else (12, 12, 10), 255 if down <= LIP else 90)
    for v in range(length - 3, 40, -24):  # posts down into the water
        for q in range(4):
            for down in range(1, 13):
                put(v, -v - q + 2, np.floor(v / 2) - down, WOOD[2 if q == 2 else 1 if q else 0])
    for up in range(0, (32 + length) // 2 + 1):
        for sx in range(-length - 1, 33):
            u, v = up + 0.5 + (sx + 0.5) / 2, up + 0.5 - (sx + 0.5) / 2
            plank = int(v // PLANK)
            if 0 <= u < 32 - (plank * 37) % 3 and JETTY_START <= v < length:
                put(v, sx, up, WOOD[plank_tone(plank, int(u), v % PLANK < 1.3)])
    return pieces


def streaks(rng, frames, h, w):
    """Ripples for a small patch, 0 to 1: runs of a few pixels along each row that swell and fade, a loop over the frames."""
    x, knots = np.arange(w) / 5, w // 5 + 2
    phase, level = rng.random((h, knots)), rng.random((h, knots))
    at, part = x.astype(int), x % 1
    row = np.arange(h)[:, None]

    def mix(grid):
        return grid[row, at] * (1 - part) + grid[row, at + 1] * part

    return np.stack([mix(level) * 0.6 + 0.2 + 0.2 * np.sin(2 * np.pi * (f / frames + mix(phase))) for f in range(frames)])


def feet_sheets(seed, half, depth, below, clear=0):
    """The patch of water that hides the feet and the broken ring of foam where the body meets it (4 frames, a loop), pivot at the feet.

    The patch covers every pixel up to `half` to each side and `depth` rows up from the soles, which stand at the pivot. No foot
    reaches past that, so there it breaks up into streaks, `below` rows nearer to the viewer too: the real water shows between
    them, and the patch has no outline of its own. A body wades as deep as its sheet is drawn.
    clear: empty rows on top, which keep a sheet's canvas and with it its import.
    """
    frames, fringe = 4, 6
    reach = half + fringe
    w, h, foot = 2 * reach + 1, below + 1 + depth + clear, below + 1
    patch, ring = (np.zeros((frames, h, w, 4), np.uint8) for _ in range(2))
    rng = np.random.default_rng(seed)
    ripple = streaks(rng, frames, h, w)
    for f in range(frames):
        broken = rng.random(w)
        for i in range(w):
            aside = abs(i - reach)
            low = round(np.sqrt(1 - (aside / (reach + 1)) ** 2) * below)
            wobble = int(np.sin(f * np.pi / 2 + i * 0.8) > 0.5)
            for up in range(-low, depth):
                y = h - 1 - foot - up
                out = max((aside - half) / fringe, -up / (below + 1), 0)
                if out == 0 or ripple[f, y, i] > 0.35 + 0.5 * out:
                    gray = (206, 220, 232, 243, 255)[int(np.searchsorted((0.3, 0.45, 0.62, 0.76), ripple[f, y, i]))]
                    patch[f, y, i] = (gray, gray, gray, 255)
            if broken[i] > 0.3 and aside <= half:
                near = round(np.sqrt(1 - (aside / (half + 1)) ** 2) * below)
                ring[f, h - 1 - foot - (depth - 1) + near + wobble, i] = (255, 255, 255, 255)
    return patch, ring, (reach, foot)


# Humans (their legs, boots and the cloak's hem at any step), a rat's paws, and the paws of a wolf and of the rat king: the near ones
# of a standing beast to their tops, while the far ones, higher on the screen, may look out behind them.
# A fifth number is feet_sheets' clear.
FEET = {"": (71, 14, 7, 3, 2), "_small": (73, 13, 4, 3), "_wide": (79, 28, 8, 4)}


def splash(seed, half, drops, power):
    """Drops thrown up around a foot and a ring that runs out over the water; it lasts until the last drop is about to fall in."""
    rng, spread_frames = np.random.default_rng(seed), 8
    # The highest drop's flight; a frame shows the middle of its time.
    frames = round(2 * power / GRAVITY * FPS)
    w, h, foot = 2 * half + 1, half + 14, 8
    out = np.zeros((frames, h, w, 4), np.uint8)
    thrown = [(rng.uniform(-3, 3), rng.uniform(-1, 1) * power * 0.55, rng.uniform(0.55, 1) * power, rng.random() < 0.35) for _ in range(drops)]
    for f in range(frames):
        t = (f + 0.5) / FPS
        reach = 3 + (half - 5) * (f / (spread_frames - 1)) ** 0.7
        for a in np.linspace(0, 2 * np.pi, 90, endpoint=False):
            if f < spread_frames - 1 and np.sin(a * 5 + seed) > -0.5 + f * 0.16:
                x, y = int(round(half + np.cos(a) * reach)), int(round(h - 1 - foot + np.sin(a) * reach * 0.45))
                out[f, y, x] = (205, 205, 205, 255 - f * 20)
        for x0, vx, vz, is_big in thrown:
            x, up = int(round(half + x0 + vx * t)), vz * t - GRAVITY * t * t / 2
            y = int(round(h - 1 - foot - up))
            if up > 0 and 0 <= x < w and 0 <= y < h - 1:
                out[f, y, x] = (255, 255, 255, 255)
                if is_big:
                    out[f, y + 1, x] = (220, 220, 220, 255)
    return out[: np.flatnonzero(out[..., 3].any(axis=(1, 2)))[-1] + 1]


def write(art_root):
    out = f"{art_root}/Water"
    os.makedirs(out, exist_ok=True)
    manifest = {"pixelsPerUnit": 64, "framesPerSecond": FPS, "filter": "point", "sprites": {}, "pieces": {}, "sheets": {}}

    def save(name, rgba, pivot=None):
        Image.fromarray(rgba, "RGBA").save(f"{out}/{name}.png")
        if pivot:
            h, w = rgba.shape[:2]
            manifest["sprites"][name] = {"width": w, "height": h, "pivot": [pivot[0] / w, pivot[1] / h]}

    bed_rgb = bed()
    Image.fromarray(bed_rgb, "RGB").save(f"{out}/water_bed.png")
    for look in LOOKS:
        for depth in ("deep", "shallow", "covered"):
            painting_tile(look, depth, bed_rgb).save(f"{out}/water_{look}_{depth}.png")
    for name, seed in REED_SEEDS.items():
        rgba, up = reeds(seed)
        save(name, rgba, (REEDS_W / 2, FOOT))
        solid = rgba[..., 3] > 0
        sway = spread((REED_SWAY * (up / up.max()) ** 1.5)[..., None], solid)[..., 0]
        mask(name, rgba, sway, np.zeros(solid.shape)).save(f"{out}/{name}_sway.png")
    for name, seed in PAD_SEEDS.items():
        save(name, lily_pads(seed), (TW / 2, TH / 2))
    for name, pieces in (("bridge", bridge()), ("jetty", jetty())):
        manifest["pieces"][name] = []
        for i, (cell, rgba, pivot) in enumerate(pieces.cut()):
            save(f"{name}_{i:02d}", rgba, pivot)
            manifest["pieces"][name].append({"sprite": f"{name}_{i:02d}", "cell": list(cell)})
    # The rails stand on the cells two to the side of the anchor's column, their posts at the planks' edge.
    for side, sign in (("left", -1), ("right", 1)):
        for part, is_end in (("", False), ("_end", True)):
            rgba = rail(is_end)
            save(f"bridge_rail_{side}{part}", rgba, (3 + sign * (2 * 32 - RAIL_OFF), 0))
    # A splash is where the body meets the water, so its pivot, the soles, lies a little below its middle.
    sheets = [("water_splash", splash(83, 17, 13, 62), (17, 4)), ("water_splash_small", splash(97, 12, 6, 44), (12, 6))]
    for size, numbers in FEET.items():
        patch, ring, pivot = feet_sheets(*numbers)
        sheets += [(f"water_feet{size}", patch, pivot), (f"water_ring{size}", ring, pivot)]
    for name, frames, pivot in sheets:
        count, h, w = frames.shape[:3]
        Image.fromarray(np.concatenate(list(frames), axis=1), "RGBA").save(f"{out}/{name}.png")
        manifest["sheets"][name] = {
            "pivot": [pivot[0] / w, pivot[1] / h],
            "frames": [{"name": f"{name}_{i}", "x": i * w, "y": 0, "width": w, "height": h} for i in range(count)]}
    with open(f"{out}/water.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    write(sys.argv[1])
