"""The mage's spells (Plan 07 M2), and the effect of every area skill cut into strips of ground, so that the game can sort it
among the fighters.

Usage: python3 -I spells.py <art root>   (writes into <art root>/Hits/ with spells.manifest.json; art/build.py runs every set)

A sheet is packed as the people's: its sprites are trimmed, alike ones stored once. An effect's `ground` lies under everybody;
each of its `strips` stands on the ground at `place`, pixels up the screen from the effect's middle, and its sprites have
their pivots there. Every part has all frames of the effect, a clear pixel where it shows nothing.

The nascent spells (`cast_*`) go by the share of the cast that has passed, not by time; `meteor_circle` too. An ice spike's
trail and shot are in projectiles.py.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path[:0] = [str(Path(__file__).parent), str(Path(__file__).parents[1] / "units")]
import hit_effects as hits
import sheets
from hit_effects import AIR, FIRE, GROUND, TILE, Sheet

ICE = ((246, 254, 255), (196, 234, 248), (128, 194, 228), (70, 132, 184), (28, 62, 96))
VOLT = ((255, 255, 255), (150, 214, 255), (62, 126, 255))     # lightning: its core, a branch, its edge
ROCK = ((132, 104, 84), (92, 68, 56), (58, 42, 38), (28, 20, 20))
SCORCH = ((34, 26, 20), (26, 18, 14), (22, 14, 12))
STRIP = 10             # pixels of ground, up the screen, in one strip
NEARER = 1             # a strip stands this much nearer than its middle: fire covers whom it burns
HAND = (27, 33)        # where a spell is born: pixels from the caster's feet, to the side it faces and up
OVERHEAD = ((-15, 72), (1, 79), (17, 72))     # where the spikes wait, pixels from the mage's feet
LEANS = (112, 90, 68)  # where each of them points, degrees: 90 is up


# ---------- drawing ----------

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


def shard(b, x, y, way, size, wide, alpha=1.0):
    """A crystal: its middle at x, y, its point toward `way` (degrees, 0 right, 90 up); one facet lit, one in shade."""
    if size < 2:
        return b.dot(x, y, ICE[0], 1, alpha)
    a = np.radians(way)
    dx, dy = b.x - x, b.y - y
    u, v = (dx * np.cos(a) + dy * np.sin(a)) / size + .5, -dx * np.sin(a) + dy * np.cos(a)
    half = wide * np.where(u < .32, u / .32 * .75 + .25, (1 - u) / .68)
    body = (u >= 0) & (u <= 1) & (np.abs(v) <= np.maximum(half, .5))
    side = v if np.cos(a) >= 0 else -v       # the upper facet is the lit one
    b.rim(body, ICE[4])
    b.paint(body, ICE[2], alpha)
    b.paint(body & (side > half * .15), ICE[1], alpha)
    b.paint(body & (side < -half * .45), ICE[3], alpha)
    b.paint(body & (np.abs(v) < .6) & (u > .3), ICE[0], alpha)


def flames(b, x, y, radius, t, seed=0, core=0.0):
    """A living ball of fire: ragged edge, hotter inside, pulled upward."""
    dx, dy = b.x - x, b.y - y
    dy = np.where(dy > 0, dy * .78, dy * 1.08)
    turn, d = np.arctan2(dy, dx), np.hypot(dx, dy)
    wob = .16 * np.sin(3 * turn + t * .9 + seed) + .13 * np.sin(5 * turn - t * 1.3) + .1 * np.sin(8 * turn + t * 2.1 + seed)
    heat = d / np.maximum(radius * (1 + wob * (.7 + .8 * np.clip(np.sin(turn), 0, 1))), .7)
    b.glow(d, radius * 1.9 + 3, FIRE[2], .34)
    for limit, color in ((1, FIRE[4]), (.88, FIRE[3]), (.7, FIRE[2]), (.5, FIRE[1]), (.3 + core, FIRE[0])):
        b.paint(heat < limit, color)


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


def jagged(rng, a, b, sway):
    """Lightning's line from a to b: straight pieces with sharp turns, now to one side, now to the other."""
    a, b = np.array(a, float), np.array(b, float)
    way = b - a
    far = np.hypot(*way) or 1
    across, count, side = np.array((-way[1], way[0])) / far, max(2, round(far / 6)), rng.choice((-1, 1))
    cuts = np.sort((np.arange(1, count) + rng.uniform(-.25, .25, count - 1)) / count)
    return [a] + [a + way * cut + across * side * (-1) ** k * sway * rng.uniform(.5, 1) for k, cut in enumerate(cuts)] + [b]


def lightning(b, points, is_broad=False):
    """White in the middle, a colored edge, a glow around."""
    core = np.zeros(b.x.shape, bool)
    for p, q in zip(points, points[1:]):
        n = int(max(abs(q - p))) + 1
        for x, y in (np.floor(p + (q - p) * k / n) for k in range(n + 1)):
            core |= (b.x > x) & (b.x < x + 1 + is_broad) & (b.y > y) & (b.y < y + 1)
    edge = spread(core)
    checker = (np.floor(b.x) + np.floor(b.y)) % 2 == 0
    b.paint((spread(spread(edge)) if is_broad else edge) & ~core & checker, VOLT[2], .75)
    if is_broad:
        b.paint(edge & ~core, VOLT[2])
    b.paint(core, VOLT[0] if is_broad else VOLT[1])


def rock(b, x, y, radius, spin):
    dx, dy = b.x - x, b.y - y
    turn, d = np.arctan2(dy, dx) + spin, np.hypot(dx, dy)
    body = d < radius * (1 + .1 * np.sin(3 * turn + 1) + .08 * np.sin(5 * turn + 2.4))
    light = (-dx * .6 + dy * .75) / max(radius, 1)
    b.rim(body, ROCK[3])
    b.paint(body, ROCK[1])
    b.paint(body & (light > .35), ROCK[0])
    b.paint(body & (light < -.3), ROCK[2])
    c, s = np.cos(spin), np.sin(spin)
    u, v = (dx * c + dy * s) / max(radius, 1), (-dx * s + dy * c) / max(radius, 1)
    crack = np.abs(np.sin(u * 3.1 + 1.1 * np.sin(v * 3.3)) * .5 + .32 * np.sin(v * 4.2 + u))
    b.paint(body & (crack < .15), FIRE[2])
    b.paint(body & (crack < .07), FIRE[1])


# ---------- the nascent spells: g grows 0 .. 1 with the cast ----------

def born(count, size, draw):
    """The frames of a spell that grows in front of its caster; the pivot is its middle."""
    sheet = Sheet(count, size, size, (size // 2, size // 2))
    for i in range(count):
        draw(Brush(sheet, i), (i + 1) / count, 7 + 2 * i)
    return sheet


def born_spark(b, g, t):
    rng = np.random.default_rng(900 + t // 2)
    reach = 6 + 13 * g
    count, first = 3 + int(2.4 * g), rng.uniform(0, 2 * np.pi)
    for k in range(count):                 # arcs that leap from the middle, others in each frame
        a = first + (k + rng.uniform(-.2, .2)) * 2 * np.pi / count
        lightning(b, jagged(rng, (0, 0), (np.cos(a) * reach * rng.uniform(.6, 1), np.sin(a) * reach * rng.uniform(.6, 1)), 2 + 1.6 * g))
    a = rng.uniform(0, np.pi)
    half = np.array((np.cos(a), np.sin(a))) * (2 + 5 * g)
    lightning(b, jagged(rng, -half, half, 2 + 2 * g), True)


def born_fireball(b, g, t):
    gather(b, 0, 0, t, g, (FIRE[1], FIRE[2], FIRE[3]), 12, 24)
    flames(b, 0, 0, 1.5 + 7.5 * g ** .8, t)


def born_ice(b, g, t):
    gather(b, 0, 0, t, g, (ICE[0], ICE[1], ICE[2]), 14, 24, seed=5, spin=-1.2)
    b.glow(np.hypot(b.x, b.y), 6 + 9 * g, ICE[1], .42)
    grown = lambda late: np.clip((g - late) / (1 - late), 0, 1)
    shard(b, -4, -1, 128, 13 * grown(.3), 2.6)
    shard(b, 4, -1, 52, 13 * grown(.45), 2.6)
    shard(b, 0, 1, 90, 4 + 16 * g, 1.6 + 2.6 * g)


def born_meteor(b, g, t):
    gather(b, 0, 0, t, g, (FIRE[1], FIRE[3], FIRE[4]), 16, 30, seed=9)
    flames(b, 0, 1, 3 + 8.5 * g, t, seed=2, core=-.2)
    rock(b, 0, 0, 1.5 + 5.5 * g, t * .06)


def born_force(b, g, t):
    """Air pressed into a ball: two arcs that close round it."""
    d, turn = np.hypot(b.x, b.y), np.arctan2(b.y, b.x)
    b.glow(d, 5 + 7 * g, AIR[1], .4)
    for side in (0, np.pi):
        off = np.abs((turn - side - 2.6 * g + np.pi) % (2 * np.pi) - np.pi)
        ring = 18 - 9 * g
        b.paint((np.abs(d - ring - off * 2) < 1.4 * (1 - off / 1.5)) & (off < 1.5), AIR[1])
        b.paint((np.abs(d - ring - off * 2) < .7 * (1 - off / 1.2)) & (off < 1.2), AIR[0])
    b.paint(d < 1 + 3 * g, AIR[0])


# ---------- the great spells ----------

FROST = [(r, k * 2 * np.pi / n + r) for r, n in ((.75, 7), (1.3, 13), (1.82, 19)) for k in range(n)]


def ring_of_frost():
    """Frost runs over the ground to the circle's edge, crystals shoot up behind its front, stand a moment and sink."""
    sheet = Sheet(36, 212, 128, (106, 60))
    x, y = sheet.ground()
    dx, dy = (x + .5) / TILE[0], (y + .5) / TILE[1]
    r, turn = np.hypot(dx, dy), np.arctan2(dy, dx)
    ragged = .05 * np.sin(11 * turn + 1) + .05 * np.sin(23 * turn) + .03 * np.sin(41 * turn + 2)
    rough = np.random.default_rng(8).random((64, 106)).repeat(2, 0).repeat(2, 1)
    for age in range(36):
        b, fade, front = Brush(sheet, age), np.clip((36 - age) / 14, 0, 1), 2.0 * min(1, (age + 1) / 6) ** .8
        inside = r < front + ragged
        b.paint(inside, ICE[2], .3 * fade, GROUND)
        b.paint(inside & (rough > .55), ICE[1], .42 * fade, GROUND)
        b.paint(inside & (rough > .87), ICE[0], .75 * fade, GROUND)
        if age < 9:
            b.paint(np.abs(r - front - ragged) < .05, ICE[0], .95, GROUND)
            b.paint(inside & (r > front - .22), ICE[1], .5, GROUND)
        for k in sorted(range(len(FROST)), key=lambda k: -np.sin(FROST[k][1]) * FROST[k][0]):   # the far ones first
            far, a = FROST[k]
            rng = np.random.default_rng(500 + k)
            up = np.clip((age - 6 * (far / 2) ** 1.25 + 1) / 2.5, 0, 1) * np.clip((27 + rng.uniform(-4, 4) - age) / 6, 0, 1)
            if up <= .08:
                continue
            tall, lean = (12 + 5.5 * far) * rng.uniform(.75, 1.25) * up, 90 - np.cos(a) * 27 + rng.uniform(-7, 7)
            b.foot = np.sin(a) * TILE[1] * far
            shard(b, np.cos(a) * TILE[0] * far + np.cos(np.radians(lean)) * tall * .4, b.foot + np.sin(np.radians(lean)) * tall * .4, lean, tall, 2.4 + far * .7)
    return sheet


def meteor_circle():
    """Where the meteor will fall, by the share of the cast: the circle's edge glows up, a shadow gathers in the middle."""
    sheet = Sheet(16, 188, 96, (94, 48))
    x, y = sheet.ground()
    dx, dy = (x + .5) / TILE[0], (y + .5) / TILE[1]
    r, turn = np.hypot(dx, dy), np.arctan2(dy, dx)
    for i in range(16):
        b, g = Brush(sheet, i, GROUND), (i + 1) / 16
        b.paint(r < .35 + 1.0 * g, ROCK[3], .12 + .24 * g)
        b.paint(r < .2 + .55 * g, ROCK[3], .1 + .18 * g)
        dashes = np.sin(turn * 14 + i * .5) > -.25
        b.paint((np.abs(r - 2) < .035) & dashes, FIRE[2], .35 + .6 * g)
        b.paint((np.abs(r - 1.93) < .05) & dashes, FIRE[3], .2 + .3 * g)
    return sheet


def meteor_fall():
    """The rock's last way down, from the upper left with its tail behind it; the frame after the last one is the impact."""
    count = 11
    sheet = Sheet(count, 300, 420, (216, 30))
    away = np.array((-120, 250)) / np.hypot(120, 250)
    for i in range(count):
        b, left, t = Brush(sheet, i), (count - i) / count, 63 + i
        x, y = -120 * left, 6 + 250 * left
        rng = np.random.default_rng(40 + t)
        for k in range(20, 0, -1):
            jump = rng.uniform(-2, 2, 2) * k / 9
            flames(b, *(np.array((x, y)) + away * k * 4.4 + jump), 13 * (1 - k / 21) ** .7, t + k, seed=k, core=-.5 if k > 9 else 0)
        flames(b, x, y, 17, t)
        rock(b, x, y, 11.5, t * .3)
    return sheet


def meteor_burst():
    """The impact: a great burst of fire, chunks of rock thrown out, a crater whose cracks cool."""
    count, fire = 22, hits.fire(hits.BIG_FIRE)
    width, height, pivot = 224, 170, (112, 60)
    sheet = Sheet(count, width, height, pivot)
    x, y = sheet.ground()
    dx, dy = (x + .5) / TILE[0], (y + .5) / TILE[1]
    r, turn = np.hypot(dx, dy), np.arctan2(dy, dx)
    ragged = .12 * np.sin(5 * turn + 1) + .09 * np.sin(9 * turn) + .06 * np.sin(17 * turn + 2)
    left, top = pivot[0] - fire.pivot[0], (height - pivot[1]) - (fire.height - fire.pivot[1])
    for i in range(count):
        b, age = Brush(sheet, i), 2 * i
        fade, hot = np.clip((44 - age) / 20, 0, 1), np.clip(1 - age / 26, 0, 1)
        b.paint(r < 1.3 + ragged * 1.6, SCORCH[0], .34 * fade, GROUND)
        b.paint(r < .72 + ragged, SCORCH[1], .5 * fade, GROUND)
        for k in range(9):
            a = k * 2 * np.pi / 9 + .3 * np.sin(k * 5.1)
            off = np.abs((turn - a - .16 * np.sin(r * 9 + k) + np.pi) % (2 * np.pi) - np.pi) * r
            reach = 1.15 + .4 * np.sin(k * 3.3)
            b.paint((off < .035) & (r > .25) & (r < reach), SCORCH[2], .8 * fade, GROUND)
            if hot > 0:
                b.paint((off < .022) & (r > .25) & (r < reach * .85), FIRE[2], hot, GROUND)
        if i < len(fire.frames):
            part = np.s_[top:top + fire.height, left:left + fire.width]
            over, foot = np.zeros((height, width, 4), np.float32), np.zeros((height, width), np.float32)
            over[part], foot[part] = fire.frames[i], fire.feet[i]
            for alpha in np.unique(over[..., 3])[1:]:
                mask = over[..., 3] == alpha
                b.paint(mask, over[mask][:, :3], alpha / 255, foot[mask])
        rng = np.random.default_rng(77)
        for k in range(22 if i else 0):
            a, far, lift, size = rng.uniform(0, 2 * np.pi), rng.uniform(.8, 2.2), rng.uniform(26, 62), int(rng.integers(2, 5))
            t = age / rng.uniform(9, 14)
            if t <= 1:
                foot = np.sin(a) * TILE[1] * far * t
                cx, cy = np.cos(a) * TILE[0] * far * t, foot + 4 * lift * t * (1 - t)
                b.dot(cx, cy, ROCK[3], size + 1, foot=foot)
                b.dot(cx, cy + 1, ROCK[k % 2] if k % 3 else FIRE[2], size, foot=foot)
    return sheet


# ---------- on a body ----------

def spike_grows(lean):
    """An ice spike comes up over the mage's head; the last frame stays until it flies."""
    sheet = Sheet(8, 44, 44, (22, 22))
    for i in range(8):
        b, g = Brush(sheet, i), (i + 1) / 8
        if i < 7:
            gather(b, 0, 0, i, g, (ICE[0], ICE[1]), 6, 12, 20)
        shard(b, 0, 0, lean, 3 + 15 * g, 1 + 2.6 * g)
    return sheet


def spike_breaks():
    """It breaks on whom it hits."""
    sheet = Sheet(9, 84, 76, (42, 44))
    for age in range(9):
        b, rng = Brush(sheet, age), np.random.default_rng(60)
        if age < 2:
            b.paint(np.hypot(b.x, b.y) < 8 - age * 3, ICE[0], .9)
        for k in range(11):
            a, v = rng.uniform(0, 2 * np.pi), rng.uniform(1.6, 4)
            if age < 5 + k % 4:
                b.dot(np.cos(a) * v * (age + 1), np.sin(a) * v * (age + 1) - .22 * age * age, ICE[k % 3], 2 if age < 4 else 1)
    return sheet


def spark_strikes():
    """The charge runs over the body it hits."""
    sheet = Sheet(6, 64, 88, (32, 44))
    for age in range(6):
        b, rng = Brush(sheet, age), np.random.default_rng(1500 + age)
        for _ in range(4 if age < 3 else 2):
            a = np.array((rng.uniform(-11, 11), rng.uniform(-20, 20)))
            lightning(b, jagged(rng, a, a + (rng.uniform(-9, 9), rng.uniform(-16, 16)), 4), age < 2)
    return sheet


def burning():
    """A tick of burning: tongues of fire run up the body and go out; the pivot is its feet."""
    count = 14
    sheet = Sheet(count, 52, 66, (26, 8))
    rng = np.random.default_rng(140)
    tongues = [(rng.uniform(-10, 10), rng.uniform(0, 24), rng.uniform(8, 15), int(rng.integers(0, 5)), rng.uniform(0, 6)) for _ in range(11)]
    for i in range(count):
        b = Brush(sheet, i)
        for x, y, tall, start, phase in sorted(tongues, key=lambda tongue: -tongue[1]):
            t = (i - start) / 9
            if not 0 <= t < 1:
                continue
            high = tall * np.sin(np.pi * min(1, t * 1.15 + .12)) + 1
            up = (b.y - y - 9 * t) / high
            wide = (1.3 + high * .26) * np.sin(np.pi * np.clip(up * .75 + .25, 0, 1)) ** .9 * (1 - np.clip(up, 0, 1) * .5)
            side = np.abs(b.x - x - np.sin(phase + up * 3 + i * 1.3) * high * .15 * np.clip(up, 0, 1)) / np.maximum(wide, .1)
            level = np.digitize(side * 1.2 + up * 2.2 + t * 1.2, (.7, 1.5, 2.4)) + 1
            for shade in range(1, 5):
                b.paint((up >= -.05) & (up <= 1) & (side <= 1) & (level == shade), FIRE[shade])
        for k in range(5):       # embers
            t = i - 2 - k * 2
            if 0 <= t < 6:
                b.dot((-9, 6, -3, 10, 1)[k] + np.sin(t + k), 20 + k * 3 + t * 3, FIRE[1 + t // 2])
    return sheet


# ---------- sheets ----------

def areas():
    """What each area skill shows, cut into strips."""
    return {"blade_storm_ring": hits.ring(), **{f"cleave_{way}": hits.sweep(way) for way in range(9)}, "arrow_burst": hits.splinters(),
            "fire_burst": hits.fire(), "arrow_rain": hits.volley(), "arcane_burst": hits.arcane(), "ring_of_frost": ring_of_frost(),
            "meteor_burst": meteor_burst()}


def clips():
    """What stays in one piece."""
    return {"cast_spark": born(12, 60, born_spark), "cast_fireball": born(20, 60, born_fireball), "cast_ice": born(14, 60, born_ice),
            "cast_meteor": born(24, 72, born_meteor), "cast_force": born(4, 48, born_force), "meteor_circle": meteor_circle(),
            "meteor_fall": meteor_fall(), **{f"ice_spike_{k}": spike_grows(lean) for k, lean in enumerate(LEANS)},
            "ice_spike_hit": spike_breaks(), "spark_hit": spark_strikes(), "burning": burning()}


RATES = {"meteor_burst": 10}     # frames a second; the others go at the hits' rate
BY_CAST = ("cast_spark", "cast_fireball", "cast_ice", "cast_meteor", "cast_force", "meteor_circle")


def strips(sheet):
    """{place of a strip, or GROUND: whether each pixel of each frame is in it}, the far ones first."""
    lies = sheet.feet == GROUND
    place = np.where(lies, GROUND, np.round(np.where(lies, 0, sheet.feet) / STRIP) * STRIP)
    is_shown = sheet.frames[..., 3] > 0
    return {at: is_shown & (place == at) for at in np.unique(place[is_shown])[::-1]}


def trimmed(sheet, frame, mask, place):
    """The part of a frame as sheets.packed takes it: its pixels, and its left and lower edges from the pivot (rows down)."""
    if not mask.any():
        return np.zeros((1, 1, 4), np.uint8), 0, 0
    rows, columns = np.nonzero(mask.any(1))[0], np.nonzero(mask.any(0))[0]
    part = np.s_[rows[0]:rows[-1] + 1, columns[0]:columns[-1] + 1]
    pixels = np.where(mask[part][..., None], sheet.frames[frame][part], 0).round().astype(np.uint8)
    return pixels, int(columns[0]) - sheet.pivot[0], int(rows[-1]) + 1 - (sheet.height - sheet.pivot[1]) + int(place)


def packed(name, sheet, masks):
    """The packed picture and its entry in the manifest."""
    frames = {}
    for k, (at, mask) in enumerate(masks.items()):
        for i in range(len(sheet.frames)):
            place = 0 if at == GROUND else at - NEARER if len(masks) > 1 else at
            frames[f"{name}_{'ground' if at == GROUND else k}_{i}"] = trimmed(sheet, i, mask[i], place)
    picture, sprites, index_of = sheets.packed(frames)
    picture = picture[:, :np.nonzero(picture[..., 3].any(0))[0][-1] + 1]
    entry = {} if name in BY_CAST else {"framesPerSecond": RATES.get(name, hits.FPS)}
    entry["sprites"] = sprites
    for k, at in enumerate(masks):
        shown = [index_of[f"{name}_{'ground' if at == GROUND else k}_{i}"] for i in range(len(sheet.frames))]
        if at == GROUND:
            entry["ground"] = shown
        else:
            entry.setdefault("strips", []).append({"place": int(at) - (NEARER if len(masks) > 1 else 0), "frames": shown})
    return picture, entry


def effects():
    """{name: (sheet, its strips)} of everything here; the parts of an area skill of before are named after its whole sheet."""
    whole = lambda sheet: {GROUND if (sheet.feet[sheet.frames[..., 3] > 0] == GROUND).all() else 0: sheet.frames[..., 3] > 0}
    return {**{f"{name}_parts": (sheet, strips(sheet)) for name, sheet in areas().items()}, **{name: (sheet, whole(sheet)) for name, sheet in clips().items()}}


def write(art_root):
    out = Path(art_root) / "Hits"
    out.mkdir(parents=True, exist_ok=True)
    manifest = {"pixelsPerUnit": sheets.PIXELS_PER_UNIT, "filter": "point", "castAt": HAND, "spikesAt": OVERHEAD, "byCast": BY_CAST, "effects": {}}
    for name, (sheet, masks) in effects().items():
        picture, manifest["effects"][name] = packed(name, sheet, masks)
        Image.fromarray(picture, "RGBA").save(out / f"{name}.png")
    (out / "spells.manifest.json").write_text(sheets.manifest_text(manifest), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
