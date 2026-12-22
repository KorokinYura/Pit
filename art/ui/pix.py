"""Pixel primitives for the UI generator: masks on a small grid, form shading, outlines, blocky noise.

Ideas follow art/units/draw.py (masks, four-shade materials, light from the top left, dark outline),
generalized to any canvas size: UI art is drawn at 1 art px = 1 texture px (no SCALE).
"""
import zlib

import numpy as np
from PIL import Image, ImageDraw


def rng(name, salt=0):
    """A generator seeded by a sprite's name, so every sprite is reproducible on its own."""
    return np.random.default_rng(zlib.crc32(name.encode()) + salt)


def grid(w, h):
    yy, xx = np.mgrid[0:h, 0:w]
    return yy + 0.5, xx + 0.5


def ellipse(w, h, cx, cy, rx, ry):
    yy, xx = grid(w, h)
    return ((xx - cx) / rx) ** 2 + ((yy - cy) / ry) ** 2 <= 1.0


def rect(w, h, x0, y0, x1, y1):
    """Pixels x0..x1, y0..y1 inclusive."""
    m = np.zeros((h, w), bool)
    m[max(y0, 0):y1 + 1, max(x0, 0):x1 + 1] = True
    return m


def polygon(w, h, points):
    im = Image.new("L", (w, h))
    ImageDraw.Draw(im).polygon([(x, y) for x, y in points], fill=1)
    return np.array(im, bool)


def capsule(w, h, points, r0, r1=None):
    """Thick polyline through points (x, y); radius goes from r0 to r1 along it."""
    r1 = r0 if r1 is None else r1
    yy, xx = grid(w, h)
    m = np.zeros((h, w), bool)
    n = len(points) - 1
    for i in range(n):
        (ax, ay), (bx, by) = points[i], points[i + 1]
        ra = r0 + (r1 - r0) * i / n
        rb = r0 + (r1 - r0) * (i + 1) / n
        dx, dy = bx - ax, by - ay
        l2 = dx * dx + dy * dy or 1e-6
        t = np.clip(((xx - ax) * dx + (yy - ay) * dy) / l2, 0, 1)
        px, py = ax + t * dx, ay + t * dy
        r = ra + (rb - ra) * t
        m |= (xx - px) ** 2 + (yy - py) ** 2 <= r * r
    return m


def sk(w, h):
    yy, xx = np.mgrid[0:h, 0:w]
    return xx - yy, xx + yy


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


def edge(m, dy, dx):
    """Pixels of m whose neighbor in (dy, dx) is outside m."""
    return m & ~shift(m, -dy, -dx)


def _run(mask, dy, dx):
    out = np.zeros(mask.shape, int)
    cur = mask.copy()
    for k in range(1, max(mask.shape)):
        cur = cur & shift(mask, -dy * k, -dx * k)
        if not cur.any():
            break
        out += cur
    return out


class Material:
    """Shades from light to deep (any count, usually four) and a speckle amount."""

    def __init__(self, *shades, grain=0.0, line=None):
        self.shades = [np.array(c, float) for c in shades]
        self.grain = grain
        self.line = line

    def inner_line(self):
        return np.array(self.line, float) if self.line else self.shades[-1] * 0.6


def shade_levels(mask, cuts=(0.22, 0.6, 0.84), across_weight=0.72):
    """Form shading as in units/draw.py: where a pixel sits across its part, seen from the top-left light."""
    left, right = _run(mask, 0, -1), _run(mask, 0, 1)
    up, down = _run(mask, -1, 0), _run(mask, 1, 0)
    across = (left + 0.5) / (left + right + 1.0)
    along = (up + 0.5) / (up + down + 1.0)
    t = across_weight * across + (1 - across_weight) * along
    level = np.digitize(t, cuts)
    return level


class Canvas:
    """One sprite: RGBA uint8, parts painted in order."""

    def __init__(self, w, h):
        self.w, self.h = w, h
        self.rgba = np.zeros((h, w, 4), np.uint8)

    @property
    def mask(self):
        return self.rgba[..., 3] > 0

    def fill(self, mask, color, alpha=255):
        self.rgba[mask, :3] = color
        self.rgba[mask, 3] = alpha

    def fill_px(self, x, y, color):
        self.rgba[y, x, :3] = color
        self.rgba[y, x, 3] = 255

    def part(self, mask, material, seed=0, outline=True, cuts=(0.22, 0.6, 0.84), level=None):
        """A shaded part over what is there; its edge against earlier paint becomes an inner line."""
        if not mask.any():
            return
        if outline:
            ring = dilate(mask) & ~mask & self.mask
            self.fill(ring, material.inner_line())
        lv = shade_levels(mask, cuts) if level is None else level
        lv = np.clip(lv, 0, len(material.shades) - 1)
        if material.grain:
            noise = np.random.default_rng(seed).random(mask.shape)
            dark = (noise < material.grain) & (lv < len(material.shades) - 1)
            light = (noise > 1 - material.grain * 0.6) & (lv > 0)
            lv = lv + dark - light
        for i, c in enumerate(material.shades):
            self.fill(mask & (lv == i), c)

    def outline(self, color, diagonal=False):
        ring = dilate(self.mask, 1, diagonal) & ~self.mask
        self.fill(ring, color)

    def image(self):
        return Image.fromarray(self.rgba, "RGBA")


def blocky_noise(w, h, r, cells=(3, 2), weights=(0.65, 0.35)):
    """Mottled noise: random values on coarse grids, kept blocky (nearest), summed. 0..1."""
    total = np.zeros((h, w))
    for cell, wgt in zip(cells, weights):
        gh, gw = h // cell + 2, w // cell + 2
        g = r.random((gh, gw))
        oy, ox = r.integers(0, cell), r.integers(0, cell)
        yy, xx = np.mgrid[0:h, 0:w]
        total += wgt * g[(yy + oy) // cell, (xx + ox) // cell]
    return total / sum(weights)
