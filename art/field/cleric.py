"""The Cleric's spells: the light it gathers in a cast, and what shows on whom it helps. spells.py cuts and writes them."""
import numpy as np

from brush import Brush, born, gather
from hit_effects import BEFORE, BEHIND, GROUND, HOLY, OUTLINE, Sheet

MANA = ((236, 248, 255), (150, 206, 255), (74, 140, 246), (38, 78, 184), (20, 40, 104))
LIFE = ((236, 255, 220), (166, 236, 134), (84, 184, 84), (38, 112, 62))
STEEL = ((250, 250, 255), (206, 212, 224), (120, 126, 150))


def born_light(b, g, t):
    """Heals and blessings: a small sun, its four long rays breathing."""
    gather(b, 0, 0, t, g, (HOLY[0], HOLY[1], HOLY[2]), 12, 23, seed=21, spin=1.1)
    d, turn = np.hypot(b.x, b.y), np.arctan2(b.y, b.x)
    b.glow(d, 7 + 11 * g, HOLY[2], .5)
    beat = .5 + .5 * np.sin(t * .55)
    ray = np.maximum(np.abs(np.cos(2 * turn)) ** 14 * (1 + .3 * beat), np.abs(np.sin(2 * turn)) ** 14 * (.65 + .3 * (1 - beat)))
    core = 1.2 + 4.6 * g ** .8
    for far, color in ((1.0, HOLY[3]), (.8, HOLY[2]), (.55, HOLY[1])):
        b.paint(d < core * (.75 + far * .35) + far * 9.5 * g * ray, color)
    b.paint(d < core * .8, HOLY[0])


def born_mana(b, g, t):
    """Mana to give away: a ball of deep blue that two wisps wind round."""
    gather(b, 0, 0, t, g, (MANA[0], MANA[1], MANA[2]), 12, 23, seed=33, spin=-1.6)
    d = np.hypot(b.x, b.y)
    b.glow(d, 7 + 10 * g, MANA[2], .5)
    r = 1.5 + 6 * g ** .8
    turn = np.arctan2(b.y, b.x)
    edge = r * (1 + .07 * np.sin(3 * turn + t * .7) + .05 * np.sin(5 * turn - t))
    light = np.hypot(b.x + r * .3, b.y - r * .35) / r
    b.paint(d < edge + 1, MANA[4])
    for limit, color in ((9, MANA[3]), (.95, MANA[2]), (.6, MANA[1]), (.26, MANA[0])):
        b.paint((d < edge) & (light < limit), color)
    for k in range(2):
        for tail in range(9):
            a = t * .42 + k * np.pi - tail * .17
            x, y = np.cos(a) * (r + 5), np.sin(a) * (r + 5) * .42
            if g > .2 and (y < 0 or abs(x) > r):
                b.dot(x, y, MANA[min(tail // 3, 2)], 2 if tail < 3 else 1, 1 - tail * .09)


def born_bolt(b, g, t):
    """Holy bolt: the four-pointed star that will fly."""
    gather(b, 0, 0, t, g, (HOLY[0], HOLY[1], HOLY[2]), 8, 19, seed=27)
    b.glow(np.hypot(b.x, b.y), 5 + 8 * g, HOLY[2], .45)
    x, y = np.abs(b.x), np.abs(b.y)
    r = 3 + 12 * g + (t % 4 < 2)
    for k, color in ((1, HOLY[3]), (.78, HOLY[2]), (.54, HOLY[1]), (.3, HOLY[0])):
        b.paint((x / (r * k)) ** .62 + (y / (r * k)) ** .62 <= 1, color)
    b.paint(np.hypot(x, y) < 1 + 1.8 * g, HOLY[0])


def cross(b, x, y, colors, alpha=1.0, arm=1, foot=None):
    for ox in range(-arm, arm + 1):
        b.dot(x + ox, y, colors, 1, alpha, foot)
        b.dot(x, y + ox, colors, 1, alpha, foot)


def renewal_tick():
    """What Renewal gives at once: a few green sparks beside the body, far quieter than Heal's ring."""
    sheet = Sheet(12, 56, 64, (28, 8))
    rng = np.random.default_rng(71)
    motes = [(side * rng.uniform(5, 15), rng.uniform(2, 30), int(rng.integers(0, 5)), rng.uniform(1.4, 2.4)) for side in (-1, 1) * 5]
    for i in range(12):
        b = Brush(sheet, i, BEFORE)
        for k, (x, y, start, speed) in enumerate(motes):
            t = i - start
            if 0 <= t < 7:
                at = x + 1.6 * np.sin(t * .8 + k), y + t * speed
                if k % 5 < 3 and t < 5:
                    cross(b, *at, LIFE[1])
                    b.dot(*at, LIFE[0])
                else:
                    b.dot(*at, LIFE[1 if t < 4 else 2], 2 if t < 3 else 1)
    return sheet


def mana_gained():
    """Mana that comes in: a blue ring closes on the feet, two threads wind up round the body and drops go up with them."""
    count, reach = 20, 30
    sheet = Sheet(count, 80, 98, (40, 22))
    for i in range(count):
        b = Brush(sheet, i)
        r = np.hypot(b.x, b.y * 2)
        fade = np.clip((count - i) / 7, 0, 1)
        if i < 9:
            at = reach - 2.6 * i
            b.paint(np.abs(r - at) < 1.5, MANA[1] if i > 2 else MANA[2], .5 + .05 * i, GROUND)
            b.paint((r > at) & (r < at + 7) & ((np.floor(b.x) + np.floor(b.y)) % 2 == 0), MANA[2], .4, GROUND)
        for k in range(2):
            for step in range(26):
                along = i * 4.4 - step * 1.15 - 6
                if not 0 <= along <= 58:
                    continue
                a = along * .165 + k * np.pi
                wide = 17 - 5 * along / 58
                x, near = np.cos(a) * wide, np.sin(a) < 0
                b.dot(x, along + np.sin(a) * 4.5, MANA[0 if step < 5 else 1 if step < 14 else 2], 2 if step < 16 else 1, (1 - step * .028) * fade, BEFORE if near else BEHIND)
        rng = np.random.default_rng(55)
        for k in range(9):
            x, start, base = rng.uniform(-19, 19), int(rng.integers(3, 12)), rng.uniform(0, 14)
            t = i - start
            if 0 <= t < 8:
                y = base + t * 4
                b.dot(x, y, MANA[1], 2, 1 if t < 6 else .6, BEFORE if k % 3 == 0 else BEHIND)
                b.dot(x + .5, y + 2, MANA[0], 1, 1 if t < 6 else .6, BEFORE if k % 3 == 0 else BEHIND)
    return sheet


SWORD = """
......o......
.....oWo.....
....oWWSo....
....oWSSo....
....oWSSo....
....oWSSo....
....oWSSo....
....oWSSo....
....oWSSo....
....oWSSo....
.ooooWSSoooo.
oGGGGGGGGGGDo
oGooooGDooooo
.o...oGDo....
.....oGDo....
....oGGDDo...
.....oooo....
"""
SHIELD = """
.ooooooooo.
oWWWWGWWWSo
oWLLLGLLLSo
oWLLLGLLLSo
oWGGGGGGGSo
oWLLLGLLLSo
oWLLLGLLLSo
.oWLLGLLSo.
.oWLLGLLSo.
..oWLGLSo..
...oWGSo...
....ooo....
"""


def blessed(colors, sign=None, marks=()):
    """Light that settles on whom an effect was put: a ring climbs from the feet over the head, and its sign shows there."""
    count = 24 if sign else 16
    sheet = Sheet(count, 72, 140, (36, 28))
    for i in range(count):
        b = Brush(sheet, i)
        if i < 9:       # the ground
            r = np.hypot(b.x, b.y * 2)
            b.paint(r < 27, colors[2], .26 * (1 - i / 9), GROUND)
            b.paint(np.abs(r - 27) < 1.3, colors[2], .8 * (1 - i / 9), GROUND)
        if 1 <= i < 15:
            up, fade = (i - 1) * 5.2, np.clip((15 - i) / 5, 0, 1)
            wide = 22 - 5 * up / 68
            r = np.hypot(b.x, (b.y - up) * 2.6)
            front = b.y < up
            for low in range(1, 5):       # the light it leaves below
                under = np.hypot(b.x, (b.y - up + low * 4) * 2.6)
                b.paint((np.abs(under - wide) < 1.3) & (b.y < up - low * 4) & ((np.floor(b.x) + low) % 2 == 0), colors[2], (.6 - low * .12) * fade, BEFORE)
            b.paint((np.abs(r - wide) < 1.5) & ~front, colors[2], .8 * fade, BEHIND)
            b.paint((np.abs(r - wide) < 2.4) & front, colors[2], fade, BEFORE)
            b.paint((np.abs(r - wide) < 1.2) & front, colors[0], fade, BEFORE)
        rng = np.random.default_rng(83)
        for k in range(12):
            x, start, base = rng.uniform(-20, 20), int(rng.integers(1, 9)), rng.uniform(-4, 22)
            t = i - start
            if 0 <= t < 7:
                b.dot(x, base + t * 4.5, colors[0 if t < 3 else 1], 1 + (k % 3 == 0 and t < 4), foot=BEFORE if k % 2 else BEHIND)
        if sign and i >= 11:
            shown = min(1, (i - 10) / 3) * min(1, (count - i) / 5)
            rows, y0 = sign.strip("\n").split("\n"), 70 + min(i - 11, 4)
            b.foot = BEFORE
            b.glow(np.hypot(b.x, b.y - y0 - 6), 13, colors[2], .5 * shown)
            for row, line in enumerate(rows):
                for col, mark in enumerate(line):
                    if mark != ".":
                        b.dot(col - len(line) // 2, y0 + len(rows) - row, marks[mark], 1, shown)
    return sheet


MARKS = {"o": OUTLINE, "W": STEEL[0], "S": STEEL[2], "L": (96, 132, 200), "G": HOLY[2], "D": HOLY[3]}


BY_CAST = ("cast_light", "cast_mana", "cast_bolt")


def areas():
    """What closes round a unit: on the ground, behind its body and before it."""
    return {"renewal_begins": blessed(LIFE), "mana_gained": mana_gained(), "war_blessing": blessed(HOLY, SWORD, MARKS), "guard_blessing": blessed(HOLY, SHIELD, MARKS)}


def clips():
    return {"cast_light": born(40, 64, born_light), "cast_mana": born(40, 64, born_mana), "cast_bolt": born(24, 56, born_bolt), "renewal_tick": renewal_tick()}
