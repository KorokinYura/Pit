"""What spells.py and cleric.py paint with: one frame of a sheet under a brush, motes that gather, a spell that grows."""
import numpy as np

from hit_effects import Sheet


class Brush:
    """One frame of a sheet; what is painted lies over what is there. x to the right and y up from the pivot."""

    def __init__(self, sheet, frame, foot=0.0):
        self.sheet, self.frame, self.foot = sheet, frame, foot
        x, y = sheet.ground()
        self.x, self.y = x + .5, y + .5

    def paint(self, mask, color, alpha=1.0, foot=None):
        under = self.sheet.frames[self.frame][mask]
        was = under[:, 3:] / 255
        whole = alpha + was * (1 - alpha)
        under[:, :3] = (np.array(color, np.float32) * alpha + under[:, :3] * was * (1 - alpha)) / np.maximum(whole, 1e-6)
        under[:, 3:] = whole * 255
        self.sheet.frames[self.frame][mask] = under
        self.sheet.feet[self.frame][mask] = self.foot if foot is None else foot

    def dot(self, x, y, color, size=1, alpha=1.0, foot=None):
        left, low = np.floor(x), np.floor(y)
        self.paint((self.x > left) & (self.x < left + size) & (self.y > low) & (self.y < low + size), color, alpha, foot)

    def glow(self, d, reach, color, alpha):
        """Light that thins out toward its edge, broken into pixels there, so it is no flat disc."""
        column, row = np.floor(self.x), np.floor(self.y)
        cells = (column + row) % 2 == 0
        for share, part in ((1, cells & (column % 2 == 0)), (.8, cells), (.55, True)):
            self.paint((d < reach * share) & part, color, alpha * .55)

    def rim(self, mask, color):
        self.paint(spread(mask) & ~mask, color)


def spread(mask):
    out = mask.copy()
    out[1:] |= mask[:-1]
    out[:-1] |= mask[1:]
    out[:, 1:] |= mask[:, :-1]
    out[:, :-1] |= mask[:, 1:]
    return out


def gather(b, x, y, t, g, colors, count, far, seed=1, spin=1.4):
    """Motes drawn in from around: each spirals to the middle, again and again."""
    rng = np.random.default_rng(seed)
    for k in range(count):
        phase, base, span = rng.uniform(), rng.uniform(0, 2 * np.pi), rng.uniform(.7, 1)
        life = (t / 11 + phase) % 1
        for tail in range(3):
            back = max(life - tail * .035, 0)
            r = far * span * (1 - back) ** 1.3 + 2
            a = base + spin * back * 2
            b.dot(x + np.cos(a) * r, y + np.sin(a) * r * .85, colors[min(tail, len(colors) - 1)], 2 if tail == 0 and k % 3 == 0 else 1,
                  (.9, .6, .3)[tail] * min(1, .4 + g))


def born(count, size, draw):
    """The frames of a spell that grows in front of its caster; the pivot is its middle."""
    sheet = Sheet(count, size, size, (size // 2, size // 2))
    for i in range(count):
        draw(Brush(sheet, i), (i + 1) / count, 7 + 2 * i)
    return sheet
