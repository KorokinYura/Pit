"""The warrior's hit effects (Plan 07): the sparks of a parry, the ground that Crushing blow breaks, the wound Rend tears.

Drawn as hit_effects.py's, for a blow to the right; spells.py writes them.
"""
import numpy as np

from brush import Brush
from hit_effects import AIR, BEFORE, BLOOD, EARTH, FIRE, GROUND, STEEL, TILE, Sheet, near_line

WOUND = ((255, 226, 196), (236, 74, 52), *BLOOD)     # its first light, then blood
GRIT = (34, 24, 18)


def parry_sparks():
    """Two blades that meet: a thin cross of cold light that goes out at once, sparks thrown along both edges. The pivot is where they cross."""
    sheet = Sheet(7, 76, 68, (38, 30))
    rng = np.random.default_rng(701)
    drops = [(rng.choice((38, 142)) + rng.normal(0, 16), rng.uniform(2.4, 5.2), rng.uniform(3.5, 7)) for _ in range(22)]
    for i in range(7):
        b = Brush(sheet, i, BEFORE)
        if i < 3:
            long, wide = (15, 11, 6)[i], (1.9, 1.2, .8)[i]
            for turn in (38, 142):
                way = np.array((np.cos(np.radians(turn)), np.sin(np.radians(turn))))
                along, across = b.x * way[0] + b.y * way[1], np.abs(-b.x * way[1] + b.y * way[0])
                half = wide * (1 - np.abs(along) / long)
                b.paint(across < half + .8, AIR[2], .7)
                b.paint(across < half, AIR[0])
            b.paint(np.hypot(b.x, b.y) < (4, 2.6, 1.4)[i], AIR[0])
        for turn, speed, life in drops:
            if i < life:
                way, t = np.radians(turn), i + 1
                x, y = np.cos(way) * speed * t, np.sin(way) * speed * t - .34 * t * t
                color = FIRE[0] if i < 2 else FIRE[1] if i < 4 else FIRE[2]
                b.dot(x, y, color, 2 if speed > 4.2 and i < 4 else 1)
                b.dot(x - np.cos(way) * 1.6, y - np.sin(way) * 1.6, FIRE[2], 1, .8)
    return sheet


def crushed_ground():
    """The blow drives its target's ground in: cracks run out at once, slabs tilt up at their ends, clods fly and fall, dust
    rolls off; the cracks stay a moment. The pivot is the target's feet."""
    count = 16
    sheet = Sheet(count, 144, 92, (72, 34))
    x, y = sheet.ground()
    gx, gy = (x + .5) / TILE[0], (y + .5) / TILE[1]
    r, turn = np.hypot(gx, gy), np.arctan2(gy, gx)
    rng = np.random.default_rng(702)
    cracks = []
    for k in range(9):
        a, far, points = k * 2 * np.pi / 9 + rng.uniform(-.2, .2), rng.uniform(.72, 1.12), [(0., 0.)]
        for step in range(1, 6):
            bend = a + rng.uniform(-.34, .34)
            points.append((np.cos(bend) * far * step / 5 * TILE[0], np.sin(bend) * far * step / 5 * TILE[1]))
        cracks.append((a, far, points))
    clods = [(rng.uniform(0, 2 * np.pi), rng.uniform(.45, 1.25), rng.uniform(13, 34), int(rng.integers(2, 5)), rng.uniform(7, 11)) for _ in range(20)]
    puffs = [(k * 2 * np.pi / 13 + rng.uniform(-.2, .2), rng.uniform(.85, 1.2), rng.uniform(4, 6.5)) for k in range(13)]
    for i in range(count):
        b = Brush(sheet, i, GROUND)
        fade, open_ = np.clip((count - i) / 7, 0, 1), min(1, (i + 1) / 2.4)
        ragged = .07 * np.sin(5 * turn + 2) + .05 * np.sin(11 * turn)
        b.paint(r < (.5 + ragged) * open_, EARTH[3], .62 * fade)
        b.paint(r < (.3 + ragged * .6) * open_, GRIT, .6 * fade)
        for a, far, points in cracks:
            for s in range(5):
                if (s + .2) / 5 > open_:
                    break
                half = (1.9, 1.5, 1.1, .8, .5)[s]
                start, end = points[s], points[s + 1]
                b.paint(near_line(sheet, (start[0], start[1] - 1), (end[0], end[1] - 1), half), EARTH[0], .55 * fade)     # the lit lip
                b.paint(near_line(sheet, start, end, half), GRIT, .95 * fade)
        if i < 4:      # the jolt: a torn wave of dust that runs out over the grass
            front = .62 + .22 * i + .1 * np.sin(7 * turn + 1) + .06 * np.sin(13 * turn)
            b.paint((r < front) & (r > front - (.13, .11, .08, .05)[i] * (1 + np.sin(5 * turn + 2 * i))), EARTH[0], (.8, .7, .5, .35)[i])
        for k, (a, far, lift, size, life) in enumerate(clods):
            t = (i + 1) / life
            if t <= 1:
                foot = np.sin(a) * TILE[1] * far * t
                cx, cy = np.cos(a) * TILE[0] * far * t, foot + 4 * lift * t * (1 - t)
                b.dot(cx, cy - 1, GRIT, size, foot=foot)
                b.dot(cx, cy, EARTH[1 + k % 2], size, foot=foot)
                b.dot(cx, cy + size - 1, EARTH[0], max(1, size - 2), foot=foot)
        for a, far, size in puffs:
            t = i / 10
            if 0 < t <= 1:
                px, py = np.cos(a) * TILE[0] * far * (.5 + .6 * t), np.sin(a) * TILE[1] * far * (.5 + .6 * t)
                d = np.hypot(b.x - px, (b.y - py - 3 - 5 * t) * 1.25)
                here = size * (.6 + .6 * t)
                pixel = (np.floor(b.x) + np.floor(b.y)) % 2 == 0
                b.paint((d < here) & (pixel | (t < .5)), EARTH[1], .5 * (1 - t) + .12, py)
                b.paint((d < here * .6) & (b.y > py + 3 + 5 * t), EARTH[0], .55 * (1 - t) + .1, py)
    return sheet


def rend_wound():
    """An axe tears down across the body: one thick ragged gash that flares and darkens, and blood that bursts out of it. The pivot is the
    middle of the gash."""
    sheet = Sheet(9, 84, 88, (38, 44))
    rng = np.random.default_rng(703)
    drops = [(rng.uniform(-.1, 1.1), rng.uniform(1.2, 4.6), rng.uniform(-.6, 2.2), rng.uniform(4, 9)) for _ in range(30)]
    start, end = np.array((-15., 24.)), np.array((13., -22.))
    way = (end - start) / np.hypot(*(end - start))
    for i in range(9):
        b = Brush(sheet, i, BEFORE)
        along = ((b.x - start[0]) * way[0] + (b.y - start[1]) * way[1]) / np.hypot(*(end - start))
        across = (b.x - start[0]) * -way[1] + (b.y - start[1]) * way[0] + 7 * np.sin(np.pi * np.clip(along, 0, 1))
        teeth = 1.1 * (np.abs((along * 7) % 1 - .5) * 2)
        done, left = min(1, (i + 1) / 2), np.clip((i - 2) / 6, 0, 1)
        half = (5.2 * (1 - left)) * np.sin(np.pi * np.clip(along / done, 0, 1)) ** .7 + teeth * (1 - left)
        on = (along > left * .55) & (along < done) & (half > .4)
        if left < 1:
            b.paint(on & (np.abs(across) < half + 1), BLOOD[2])
            b.paint(on & (np.abs(across) < half), WOUND[1] if i < 4 else BLOOD[0])
            b.paint(on & (np.abs(across) < half * (.5 if i < 2 else .28)), WOUND[0] if i < 3 else WOUND[1])
        for at, vx, vy, life in drops:
            t = i - 1 - at
            if 0 <= t < life:
                x0, y0 = start + (end - start) * at
                x, y = x0 + 3 + vx * t, y0 + vy * t - .3 * t * t
                if y > -42 and x < 44:
                    b.dot(x, y, BLOOD[int(vx * 7) % 3], 2 if vx > 3 else 1)
    return sheet
