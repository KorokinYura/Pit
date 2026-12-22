"""Pixel primitives for the unit generator: masks on the art grid, shading, outlines, compositing.

The art grid is the tiles' pixel grid (64 art pixels per unit); sheets are written at 2x (128 PPU),
so a unit's pixels are as big on screen as the field art's.
"""
import numpy as np
from PIL import Image, ImageDraw

W, H = 41, 66          # one frame on the art grid
SCALE = 2              # sheet pixels per art pixel
OUTLINE = (26, 20, 18)


def blank():
    return np.zeros((H, W), bool)


def grid():
    yy, xx = np.mgrid[0:H, 0:W]
    return yy + 0.5, xx + 0.5


def ellipse(cx, cy, rx, ry):
    yy, xx = grid()
    return ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1.0


def capsule(points, r0, r1=None):
    """Thick polyline through points (x, y); radius goes from r0 to r1 along it."""
    r1 = r0 if r1 is None else r1
    yy, xx = grid()
    m = blank()
    n = len(points) - 1
    for i in range(n):
        (ax, ay), (bx, by) = points[i], points[i + 1]
        ra = r0 + (r1 - r0) * i / n
        rb = r0 + (r1 - r0) * (i + 1) / n
        dx, dy = bx - ax, by - ay
        L2 = dx * dx + dy * dy or 1e-6
        t = np.clip(((xx - ax) * dx + (yy - ay) * dy) / L2, 0, 1)
        px, py = ax + t * dx, ay + t * dy
        r = ra + (rb - ra) * t
        m |= (xx - px) ** 2 + (yy - py) ** 2 <= r * r
    return m


def polygon(points):
    im = Image.new("L", (W, H))
    ImageDraw.Draw(im).polygon([(x, y) for x, y in points], fill=1)
    return np.array(im, bool)


def shift(m, dy, dx):
    out = np.zeros_like(m)
    h, w = m.shape[:2]
    ys, yd = (slice(0, h - dy), slice(dy, h)) if dy >= 0 else (slice(-dy, h), slice(0, h + dy))
    xs, xd = (slice(0, w - dx), slice(dx, w)) if dx >= 0 else (slice(-dx, w), slice(0, w + dx))
    out[yd, xd] = m[ys, xs]
    return out


def dilate(m, r=1, diagonal=False):
    out = m.copy()
    steps = ((1, 0), (-1, 0), (0, 1), (0, -1)) + (((1, 1), (1, -1), (-1, 1), (-1, -1)) if diagonal else ())
    for _ in range(r):
        o = out.copy()
        for dy, dx in steps:
            o |= shift(out, dy, dx)
        out = o
    return out


def erode(m, r=1):
    return ~dilate(~m, r)


class Material:
    """Four shades (highlight, base, shadow, deep) and a texture amount."""

    def __init__(self, light, base, shadow, deep, grain=0.0, line=None):
        self.shades = [np.array(c, float) for c in (light, base, shadow, deep)]
        self.grain = grain
        self.line = line  # inner line color between overlapping parts; None: deep shade darkened

    def inner_line(self):
        return np.array(self.line, float) if self.line else self.shades[3] * 0.62


def _run(mask, dy, dx):
    """For every pixel of mask: how many steps in (dy, dx) stay inside the mask."""
    out = np.zeros(mask.shape, int)
    cur = mask.copy()
    for k in range(1, max(mask.shape)):
        cur = cur & shift(mask, -dy * k, -dx * k)
        if not cur.any():
            break
        out += cur
    return out


def shade(mask, material, seed, light=(-1, -1), depth=2):
    """Form shading: where a pixel sits across its part, seen from the light (up-left), picks the shade.

    The side toward the light gets the highlight, the far side the shadow, its last pixel the deep shade.
    """
    left, right = _run(mask, 0, -1), _run(mask, 0, 1)
    up, down = _run(mask, -1, 0), _run(mask, 1, 0)
    across = (left + 0.5) / (left + right + 1.0)
    along = (up + 0.5) / (up + down + 1.0)
    t = 0.72 * across + 0.28 * along
    level = np.digitize(t, [0.22, 0.6, 0.84]) if depth else np.ones(mask.shape, int)
    level[mask & (right == 0) & (left > 1)] = 3
    level[mask & (down == 0) & (up > 2)] = np.maximum(level[mask & (down == 0) & (up > 2)], 2)
    rgb = np.zeros(mask.shape + (3,))
    for i, c in enumerate(material.shades):
        rgb[level == i] = c
    if material.grain:
        rng = np.random.default_rng(seed)
        noise = rng.random(mask.shape)
        # Speckles one shade darker or lighter, as the field art's grain.
        for lv in range(4):
            darker = (noise < material.grain) & (level == lv) & (lv < 3)
            lighter = (noise > 1 - material.grain * 0.6) & (level == lv) & (lv > 0)
            if lv < 3:
                rgb[darker] = material.shades[lv + 1]
            if lv > 0:
                rgb[lighter] = material.shades[lv - 1]
    return rgb


class Canvas:
    """One layer of one frame on the art grid: RGBA, parts painted in order with outlines."""

    def __init__(self):
        self.rgba = np.zeros((H, W, 4), float)

    @property
    def mask(self):
        return self.rgba[..., 3] > 0

    def part(self, mask, material, seed, light=(-1, -1), depth=2, outline=True):
        """Paints a part over what is there; its edge against earlier paint becomes an inner line."""
        if not mask.any():
            return
        if outline:
            ring = dilate(mask) & ~mask & self.mask
            self.rgba[ring, :3] = material.inner_line()
        rgb = shade(mask, material, seed, light, depth)
        self.rgba[mask, :3] = rgb[mask]
        self.rgba[mask, 3] = 255

    def pixels(self, mask, color):
        mask = mask & self.mask if color is not None else mask
        self.rgba[mask, :3] = color
        self.rgba[mask, 3] = 255

    def cut(self, mask):
        self.rgba[mask] = 0

    def finish(self, soft=None, soft_color=None):
        """The silhouette outline: dark ring around everything painted (4-neighbors).

        Where the ring lies over soft (a face under hair or a beard), it takes soft_color instead of black.
        """
        ring = dilate(self.mask) & ~self.mask
        self.rgba[ring, :3] = OUTLINE
        self.rgba[ring, 3] = 255
        if soft is not None:
            self.rgba[ring & soft, :3] = soft_color
        return self

    def image(self):
        im = Image.fromarray(self.rgba.clip(0, 255).astype(np.uint8), "RGBA")
        return im.resize((W * SCALE, H * SCALE), Image.NEAREST)
