"""Bows (Plan 06 M5): one drawing for the characters' gear sheets and for the bandit archer.

A bow is held at its grip; "up" runs along its upper limb, "forward" is where it shoots, so the string hangs on the
other side. The string is a bare light line with no outline: outlined, it would be as thick as a limb.
"""
import math

import numpy as np

from draw import Material, capsule, dilate

YEW = Material((186, 138, 84), (150, 104, 60), (114, 76, 44), (78, 50, 30), grain=0.10)
WRAP = Material((120, 80, 48), (92, 60, 36), (68, 44, 26), (46, 30, 18), grain=0.0)
DUSKWOOD = Material((112, 84, 128), (82, 60, 100), (60, 44, 76), (40, 30, 54), grain=0.0)
SILVER = Material((214, 218, 230), (164, 170, 190), (116, 122, 146), (78, 82, 106), grain=0.0)
HEMP = (222, 212, 184)
MOONLIGHT = (196, 190, 255)
RUNE = (128, 176, 255)
GLOW = (122, 104, 255)


class Bow:
    """A bow's look: lengths in art pixels, along the limb (half) and across it (sag, the tips' forward curl)."""

    def __init__(self, half, sag, curl, limb, wrap, string, is_runic=False):
        self.half, self.sag, self.curl, self.limb, self.wrap = half, sag, curl, limb, wrap
        self.string, self.is_runic = string, is_runic


BOWS = {
    "short_bow": Bow(11.6, 5.8, 0.0, YEW, WRAP, HEMP),
    "rune_bow": Bow(12.8, 7.4, 1.9, DUSKWOOD, SILVER, MOONLIGHT, is_runic=True),
}

# The bow's upper limb per frame in the main hand (degrees: 0 points up, 90 to screen right). The rig's strike moves
# the hand; the bow stays upright in it, so on the hit frame it is thrust out toward the target.
MAIN_ANGLE = {
    "idle": [-8, -8, -8, -8],
    "walk": [-8 + 6 * math.sin(i / 6 * 2 * math.pi) for i in range(6)],
    "attack": [4, 6, 4, 14, -8],
    "die": [-10, 96, 90, 90],
}
# How far the grip sits from the fist's center in some frames, so the string and the limbs stay inside the frame:
# drawn back beside the head, and lying on the ground.
GRIP_SHIFT = {("attack", 0): (2.6, 0), ("attack", 1): (2.6, 0), ("die", 0): (0.8, 0), ("die", 1): (4.0, -1.0),
              ("die", 2): (1.9, -1.8), ("die", 3): (1.9, -1.8)}


def axes(deg):
    """(up, forward) unit vectors on the screen, y down."""
    r = math.radians(deg)
    return (math.sin(r), -math.cos(r)), (math.cos(r), math.sin(r))


def draw_bow(canvas, grip, deg, seed, key="short_bow", pull=None, bend=0.0):
    """The bow with its grip at a point. pull: where the string is held (None: it is straight); bend: how much
    deeper the drawn limbs curve, in art pixels."""
    look = BOWS[key]
    up, forward = axes(deg)
    half, sag = look.half - bend * 0.4, look.sag + bend

    def at(u):
        t = abs(u)
        f = -sag * t ** 1.6 + look.curl * max(0.0, (t - 0.72) / 0.28) ** 1.5
        return grip[0] + up[0] * u * half + forward[0] * f, grip[1] + up[1] * u * half + forward[1] * f

    for sign in (-1, 1):
        limb = [at(sign * u) for u in np.linspace(0.0, 1.0, 9)]
        canvas.part(capsule(limb, 1.15, 0.7), look.limb, seed + (sign > 0), outline=False)
    canvas.part(capsule([at(-0.15), at(0.15)], 1.2), look.wrap, seed + 2)
    if look.is_runic:
        for u in (-0.96, 0.96):   # silver tips
            canvas.pixels(capsule([at(u), at(u * 1.04)], 0.8), look.wrap.shades[1])
        for u in (-0.7, -0.44, 0.44, 0.7):
            canvas.pixels(_pixel(at(u), canvas), RUNE)
    canvas.finish()
    bow = canvas.mask
    nock = 0.9 if look.curl else 0.97
    ends = [at(-nock), at(nock)]
    string = _line([ends[0], pull, ends[1]] if pull else ends, canvas) & ~bow
    canvas.rgba[string, :3] = look.string
    canvas.rgba[string, 3] = 255
    if look.is_runic:
        _glow(canvas, bow)


def _glow(canvas, mask):
    """A faint light round the limbs: one soft ring; the gap to the string stays open, so the bow reads as a bow."""
    ring = dilate(mask) & ~canvas.mask
    canvas.rgba[ring, :3] = GLOW
    canvas.rgba[ring, 3] = 90


def _pixel(point, canvas):
    m = np.zeros(canvas.mask.shape, bool)
    x, y = int(point[0]), int(point[1])
    if 0 <= y < m.shape[0] and 0 <= x < m.shape[1]:
        m[y, x] = True
    return m


def _line(points, canvas):
    """A one-pixel line through points: one pixel per step along its longer side."""
    m = np.zeros(canvas.mask.shape, bool)
    for (ax, ay), (bx, by) in zip(points, points[1:]):
        steps = max(1, math.ceil(max(abs(bx - ax), abs(by - ay))))
        for i in range(steps + 1):
            m |= _pixel((ax + (bx - ax) * i / steps, ay + (by - ay) * i / steps), canvas)
    return m


def draw_held(canvas, pose, clip, i, seed, key):
    """The bow in a character's main hand, through the rig's shared clips."""
    dx, dy = GRIP_SHIFT.get((clip, i), (0, 0))
    draw_bow(canvas, (pose.hand_n[0] + dx, pose.hand_n[1] + 0.4 + dy), MAIN_ANGLE[clip][i], seed, key)
