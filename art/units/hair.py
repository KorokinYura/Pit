"""Hairstyles and beards: drawn once on the shared rig, on the head's local axes, so they fit both bodies."""
import math

import numpy as np

from draw import Material, ellipse, dilate, polygon
from local import Frame

Z_BEARD, Z_HAIR = 41, 42

BROWN = Material((156, 112, 66), (118, 82, 46), (86, 58, 32), (60, 40, 22), grain=0.18)
DARK = Material((96, 74, 66), (68, 50, 46), (48, 35, 32), (30, 22, 21), grain=0.16)
BEARD_BROWN = Material((160, 116, 70), (124, 86, 50), (92, 62, 36), (64, 42, 24), grain=0.2)


def _cap(pose, fringe, near_side, far_side, extra=0.0):
    h = Frame.of_head(pose)
    a, b = h.coords()
    cap = ellipse(*h.at(0.2, 0.7), 9.0 + extra, 8.9 + extra)
    jag = np.array([fringe(x) for x in a.ravel()]).reshape(a.shape)
    thr = np.where(a < -6.5, near_side, np.where(a > 6.5, far_side, jag))
    return cap & (b >= thr), a, b


def short(pose):
    """Short and tousled, like the first reference: a ragged fringe, the near ear half covered."""
    def fringe(x):
        return 3.6 - [0.0, 1.0, 0.4, 1.4, 0.6, 1.1][int(math.floor(x + 9)) % 6]
    m, a, b = _cap(pose, fringe, -2.2, -2.2)
    return m, a, b


def long(pose):
    """Long, parted, falling past the shoulders and framing the face (the female reference)."""
    def fringe(x):
        return 2.6 + max(0.0, 1.8 - abs(x)) * 0.6
    m, a, b = _cap(pose, fringe, -3.0, -3.0, extra=0.3)
    h = Frame.of_head(pose)
    for side in (-1, 1):
        m |= polygon(h.poly([(side * x, y) for x, y in
                             [(9.8, 1.0), (6.6, 1.0), (5.9, -6.0), (6.2, -14.6), (8.2, -16.2), (10.0, -12.0)]]))
    return m, a, b


def cropped(pose):
    """Cropped close to the head, a high straight hairline."""
    def fringe(x):
        return 4.2 + 0.25 * abs(x)
    return _cap(pose, fringe, 0.8, 0.8, extra=-0.4)


def tail(pose):
    """Pulled back smooth, a braid over the near shoulder."""
    def fringe(x):
        return 3.4 + max(0.0, 2.0 - abs(x)) * 0.5
    m, a, b = _cap(pose, fringe, -1.4, -1.4, extra=0.1)
    h = Frame.of_head(pose)
    from draw import capsule
    m |= capsule([h.at(-6.4, -1.0), h.at(-7.6, -7.0), h.at(-7.2, -13.0)], 1.8, 1.3)
    return m, a, b


BLACK = Material((84, 72, 66), (58, 48, 44), (40, 33, 30), (26, 21, 20), grain=0.12)
GINGER = Material((214, 152, 84), (178, 116, 58), (138, 86, 42), (98, 58, 28), grain=0.16)

ASH = Material((122, 108, 96), (96, 84, 74), (74, 64, 56), (52, 44, 38), grain=0.3)
BLOND = Material((226, 196, 128), (192, 156, 92), (150, 116, 64), (104, 78, 40), grain=0.16)
AUBURN = Material((168, 92, 62), (134, 68, 44), (100, 48, 30), (70, 32, 20), grain=0.16)
SANDY = Material((182, 146, 100), (148, 114, 74), (114, 86, 54), (80, 58, 36), grain=0.18)


def shaved(pose):
    """Shaved to a stubble: a thin cap hugging the skull, a high hairline, the ears bare."""
    def fringe(x):
        return 4.8 + 0.2 * abs(x)
    return _cap(pose, fringe, 1.6, 1.6, extra=-1.0)


def topknot(pose):
    """The sides cropped close, the long hair gathered into a knot on the crown, tied with a band."""
    def fringe(x):
        return 4.0 + 0.2 * abs(x)
    m, a, b = _cap(pose, fringe, 0.6, 0.6, extra=-0.6)
    m |= ((a - 0.3) / 2.2) ** 2 + ((b - 10.0) / 1.5) ** 2 <= 1.0  # in the head's axes, so it turns as the head lies
    band = (np.abs(a - 0.3) <= 1.4) & (np.abs(b - 8.7) <= 0.5)
    return m, a, b, band


def shaggy(pose):
    """Long and unkempt for a man: a ragged fringe over the brows, the sides falling to the jaw in uneven locks."""
    def fringe(x):
        return 2.4 - [0.0, 1.1, 0.3, 1.5, 0.5, 0.9, 0.2][int(math.floor(x + 9)) % 7]
    m, a, b = _cap(pose, fringe, -4.0, -4.0, extra=0.5)
    h = Frame.of_head(pose)
    for side in (-1, 1):
        m |= polygon(h.poly([(side * x, y) for x, y in
                             [(9.6, 1.0), (6.8, 0.5), (6.6, -5.0), (7.4, -8.2), (8.2, -6.6), (9.0, -9.0), (10.2, -5.2)]]))
    return m, a, b


def braids(pose):
    """Parted in the middle, smooth over the head, two braids falling over both shoulders to the chest."""
    def fringe(x):
        return 3.2 + max(0.0, 2.2 - abs(x)) * 0.6
    m, a, b = _cap(pose, fringe, -1.2, -1.2, extra=0.1)
    h = Frame.of_head(pose)
    from draw import capsule
    for side in (-1, 1):
        for k in range(5):
            m |= ellipse(*h.at(side * (7.0 + 0.25 * k), -2.0 - 3.0 * k), 1.9 - 0.12 * k, 1.8)
        m |= capsule([h.at(side * 6.0, 0.0), h.at(side * 7.0, -2.0)], 1.6)
    return m, a, b


def pixie(pose):
    """Cut short for a woman: a fringe swept across the brow to one side, the ears bare, short at the nape."""
    def fringe(x):
        return 0.8 + 0.3 * (x + 9.0) + 0.6 * (int(math.floor(x + 9)) % 3 == 0)
    return _cap(pose, fringe, -1.6, 1.2, extra=0.0)


def bob(pose):
    """Cut straight at the chin, a blunt fringe across the brow."""
    def fringe(x):
        return 2.6
    m, a, b = _cap(pose, fringe, -2.6, -2.6, extra=0.6)
    h = Frame.of_head(pose)
    for side in (-1, 1):
        m |= polygon(h.poly([(side * x, y) for x, y in
                             [(9.7, 1.0), (6.7, 1.0), (6.5, -6.6), (10.0, -6.6)]]))
    return m, a, b


# The body each hairstyle is for (Yura, 2026-12-18: hairstyles split into men's and women's).

HAIRSTYLES = {"hair_short": (short, BROWN), "hair_long": (long, DARK), "hair_cropped": (cropped, BLACK),
              "hair_tail": (tail, GINGER), "hair_shaved": (shaved, ASH), "hair_topknot": (topknot, BLACK),
              "hair_shaggy": (shaggy, SANDY), "hair_braids": (braids, BLOND), "hair_pixie": (pixie, BLACK),
              "hair_bob": (bob, AUBURN)}


def draw_hair(canvas, pose, key, seed, cut):
    shape, material = HAIRSTYLES[key]
    m, a, b, *band = shape(pose)
    m &= ~cut(Z_HAIR)
    canvas.part(m, material, seed)
    if band:
        # A tie: a dark band where a knot or a bun is gathered.
        canvas.pixels(band[0] & m, material.shades[3])
    # Strands: broken dark lines running down the hair.
    strands = m & (np.floor(a + 30) % 3 == 0) & (np.floor(b * 0.7 + a) % 4 != 0)
    canvas.pixels(strands & ~dilate(~m), material.shades[2])
    canvas.finish(soft=_face(pose), soft_color=material.shades[3])


def full_beard(pose):
    h = Frame.of_head(pose)
    a, b = h.coords()
    jaw = ellipse(*h.at(0.0, -3.6), 8.3, 6.0) & (b <= -4.2 + 0.5 * np.cos(a * 1.9) + 0.18 * np.abs(a)) & (np.abs(a) <= 7.8)
    jaw |= ellipse(*h.at(0.0, -8.6), 4.2, 2.4)
    mustache = (b <= -4.5) & (b >= -5.5) & (np.abs(a) <= 2.6)
    return jaw | mustache, a, b


def short_beard(pose):
    """A short trimmed beard along the jaw."""
    h = Frame.of_head(pose)
    a, b = h.coords()
    from body import head
    jaw = head(pose, "male") & (b <= -5.0 + 0.12 * np.abs(a)) & (np.abs(a) <= 7.4)
    return jaw | ellipse(*h.at(0.0, -8.8), 3.0, 1.4), a, b


def mustache(pose):
    """A drooping mustache and a chin tuft."""
    h = Frame.of_head(pose)
    a, b = h.coords()
    m = (b <= -4.6) & (b >= -5.6) & (np.abs(a) <= 2.8)
    m |= (np.abs(a) >= 1.8) & (np.abs(a) <= 2.8) & (b <= -4.6) & (b >= -7.8)
    m |= ellipse(*h.at(0.0, -8.6), 1.4, 1.6)
    return m, a, b


BEARDS = {"beard_full": (full_beard, BEARD_BROWN), "beard_short": (short_beard, BEARD_BROWN),
          "beard_mustache": (mustache, BEARD_BROWN)}


def draw_beard(canvas, pose, key, seed, cut):
    shape, material = BEARDS[key]
    m, a, b = shape(pose)
    m &= ~cut(Z_BEARD)
    canvas.part(m, material, seed)
    if pose.lying <= 0.5:
        h = Frame.of_head(pose)
        from body import _px
        from body import FACE_AXIS
        for da in (-1, 0, 1):
            canvas.pixels(_px(h.at(FACE_AXIS + da, -6)), (40, 26, 20))
    canvas.finish(soft=_face(pose), soft_color=material.shades[3])


def _face(pose):
    from body import head
    return head(pose, "male")
