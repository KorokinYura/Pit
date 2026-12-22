"""The hit effects (the visual pass, M2): weapon trails, the impact's star, blood, dust, the heal and a poison tick, in frames.

Usage: python3 -I hit_effects.py <art root>   (writes into <art root>/Hits/ with hits.manifest.json; art/build.py runs
every set)

Each effect is one sheet, its frames left to right, drawn for a blow to the right (the game mirrors it). The pivot is the
attacker's feet for a trail, the point that is hit for the star and the blood, the feet of the unit for dust, a heal and poison.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

FPS = 20
PAD = 2
# Core and edge of a trail: steel, and a crit's gold.
STEEL = ((240, 240, 226), (150, 158, 150))
GOLD = ((255, 214, 120), (196, 112, 40))
BLOOD = ((160, 34, 28), (122, 22, 20), (88, 14, 16))
DUST = ((139, 121, 87), (122, 104, 75), (90, 75, 53))
HEAL_LIGHT, HEAL_DARK = (190, 255, 180), (90, 190, 90)
# A sour yellow green, unlike a heal's: lit top, body, underside.
POISON = ((218, 222, 92), (170, 178, 48), (114, 122, 36))
# Where the blade's arc stands at each frame (degrees, clockwise from the right; -90 is up) and how much of its width is left.
SWEEP = ((-85, 45, 1.0), (-30, 62, 0.7), (18, 66, 0.4))
WIDE_SWEEP = ((-130, 20, 1.0), (-70, 66, 0.82), (-5, 72, 0.6), (40, 76, 0.34))


class Sheet:
    """Frames of one size around one pivot (pixels from the left, from the bottom)."""

    def __init__(self, count, width, height, pivot):
        self.frames = np.zeros((count, height, width, 4), np.float32)
        self.width, self.height, self.pivot = width, height, pivot

    def put(self, frame, x, y, color, alpha=1.0):
        """x to the right and y up from the pivot."""
        px, py = int(np.floor(self.pivot[0] + x)), int(np.floor(self.height - 1 - self.pivot[1] - y))
        if not (0 <= px < self.width and 0 <= py < self.height):
            raise ValueError(f"frame {frame}: a pixel at {x}, {y} falls outside {self.width}x{self.height}")
        self.frames[frame, py, px] = (*color, 255 * alpha)

    def image(self):
        count = len(self.frames)
        out = np.zeros((self.height, count * (self.width + PAD) - PAD, 4), np.uint8)
        for i, frame in enumerate(self.frames):
            x = i * (self.width + PAD)
            out[:, x:x + self.width] = frame.round().astype(np.uint8)
        return Image.fromarray(out)


def trail(radius, width, sweep, colors):
    """A tapering arc of the blade, squashed to the ground's angle, thinning as it comes to rest."""
    sheet = Sheet(len(sweep), 112, 88, (48, 24))
    core, edge = colors
    for i, (start, end, left) in enumerate(sweep):
        blade = width * left
        for y in range(-24, 64):
            for x in range(-48, 64):
                dx, dy = x - 6, (22 - y) / 0.72
                r = np.hypot(dx, dy)
                t = (np.degrees(np.arctan2(dy, dx)) - start) / (end - start)
                if not 0 <= t <= 1 or r > radius:
                    continue
                w = blade * t ** 0.8
                if r < radius - w:
                    continue
                is_core = r > radius - w * 0.45
                sheet.put(i, x, y, core if is_core else edge, 1.0 if is_core else 0.65)
    return sheet


def star(radius, color):
    """The flash where the blow lands: a cross of light that shrinks."""
    sheet = Sheet(3, 32, 32, (16, 16))
    for i, r in enumerate((radius, radius - 2, radius - 5)):
        for k in range(-r, r + 1):
            thick = max(0, (2 if i == 0 else 1) - abs(k) // 2)
            for w in range(-thick, thick + 1):
                sheet.put(i, k, w, color, 1.0 if i < 2 else 0.6)
                sheet.put(i, w, k, color, 1.0 if i < 2 else 0.6)
    return sheet


def burst(seed, count, palette, spread, frames, size, pivot, back, fall=0.2, big=0.4):
    """Drops thrown up and to the right (a share of them, `back`, to the left), already apart in the first frame; they fall
    and vanish one by one."""
    sheet = Sheet(frames, *size, pivot)
    rng = np.random.default_rng(seed)
    for _ in range(count):
        vx, vy = rng.uniform(0.15, 1) * spread, rng.uniform(-0.3, 1.5) * spread * 0.62
        if rng.random() < back:
            vx = -vx
        life = rng.uniform(0.5, 1) * frames
        color = palette[rng.integers(len(palette))]
        side = 2 if rng.random() < big else 1
        for age in range(frames):
            if age > life:
                break
            t = age + 1
            x, y = vx * t, max(vy * t - fall * t * t, -pivot[1])
            for ox in range(side):
                for oy in range(side):
                    sheet.put(age, x + ox, y + oy, color)
    return sheet


def heal():
    """A ring of light that opens at the feet and small crosses that rise around the body."""
    frames = 18
    sheet = Sheet(frames, 72, 72, (36, 14))
    for age in range(12):
        radius, alpha = 6 + age * 2.0, 0.85 - age * 0.065
        for y in range(-14, 15):
            for x in range(-35, 36):
                if abs(np.hypot(x, y * 2) - radius) < 1.3:
                    sheet.put(age, x, y, HEAL_LIGHT if age < 5 else HEAL_DARK, alpha)
    rng = np.random.default_rng(12)
    for k in range(12):
        x, start, base = int(rng.integers(-15, 16)), k * 9 // 12, int(rng.integers(0, 9))
        for age in range(9):
            y, color = 4 + base + age * 3, HEAL_LIGHT if age < 5 else HEAL_DARK
            for ox, oy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
                sheet.put(start + age, x + ox, y + oy, color, 1.0 if age < 7 else 0.55)
    return sheet


def cloud():
    """A poison tick: billows of sour gas that swell one after another around the body, rise and shrink away, with a few bubbles."""
    frames, width, height, ground = 16, 56, 64, 6
    sheet = Sheet(frames, width, height, (width // 2, ground))
    # Where each billow starts (from the feet), its size, its first frame and its drift; far apart, so they never melt into one.
    billows = ((-11, 12, 7.5, 0, -0.35), (9, 9, 8.0, 1, 0.3), (0, 18, 6.5, 2, 0.1), (13, 20, 5.0, 4, 0.25), (-7, 25, 5.0, 5, -0.2))
    # A billow's round lobes: place and size, as shares of the billow's own. They keep it from being one hard ball.
    lobes = ((0.0, 0.0, 0.68), (-0.6, -0.12, 0.44), (0.6, -0.16, 0.46), (-0.28, 0.46, 0.46), (0.36, 0.38, 0.42))
    rows, cols = np.mgrid[0:height, 0:width]
    for x, y, size, start, drift in billows:
        for age in range(start, min(start + 11, frames)):
            t = age - start
            radius = size * min(0.5 + t * 0.17, 1.0) * min(1.0, (11 - t) / 6)
            nearest, light = np.zeros((height, width)), np.zeros((height, width))
            for lobe_x, lobe_y, lobe_size in lobes:
                turn = 0.12 * t
                r = max(lobe_size * radius, 1.0)
                dx = (cols - width // 2 - (x + drift * t + (lobe_x * np.cos(turn) - lobe_y * np.sin(turn)) * radius)) / r
                dy = (rows - ground - (y + 1.2 * t + (lobe_y * np.cos(turn) + lobe_x * np.sin(turn)) * radius)) / r
                bulge = np.sqrt(np.clip(1 - dx * dx - dy * dy, 0, 1))
                # The lobe in front at this pixel is lit as a ball, from the top left.
                front = bulge * r > nearest
                nearest = np.where(front, bulge * r, nearest)
                light = np.where(front, -0.5 * dx + 0.68 * dy + 0.3 * bulge, light)
            for row, col in zip(*np.nonzero(nearest > 0)):
                shade = 0 if light[row, col] > 0.5 else 2 if light[row, col] < -0.12 else 1
                sheet.put(age, col - width // 2, row - ground, POISON[shade], 0.68 if nearest[row, col] > 0.3 * radius else 0.46)
    rng = np.random.default_rng(41)
    for _ in range(5):
        x, start, base = int(rng.integers(-14, 15)), int(rng.integers(2, 8)), int(rng.integers(8, 18))
        for age in range(start, min(start + 7, frames)):
            y = base + (age - start) * 3
            for ox, oy in ((0, 0), (1, 0), (0, 1), (1, 1)):
                sheet.put(age, x + ox, y + oy, POISON[0 if oy else 1])
    return sheet


def sheets():
    return {
        "trail": trail(38, 8, SWEEP, STEEL),
        "trail_crit": trail(42, 12, SWEEP, GOLD),
        "trail_wide": trail(47, 15, WIDE_SWEEP, STEEL),
        "trail_wide_crit": trail(51, 19, WIDE_SWEEP, GOLD),
        "impact": star(6, STEEL[0]),
        "impact_crit": star(10, GOLD[0]),
        "blood_0": burst(8, 18, BLOOD, 2.9, 9, (64, 56), (26, 24), back=0.15),
        "blood_1": burst(21, 18, BLOOD, 2.9, 9, (64, 56), (26, 24), back=0.15),
        "blood_crit": burst(33, 38, BLOOD, 3.7, 10, (88, 64), (36, 26), back=0.15),
        "dust": burst(7, 14, DUST, 2.0, 8, (48, 24), (24, 6), back=0.5, fall=0.12),
        "heal": heal(),
        "poison": cloud(),
    }


def write(art_root):
    out = f"{art_root}/Hits"
    os.makedirs(out, exist_ok=True)
    manifest = {"pixelsPerUnit": 64, "framesPerSecond": FPS, "filter": "point", "sheets": {}}
    for name, sheet in sheets().items():
        sheet.image().save(f"{out}/{name}.png")
        manifest["sheets"][name] = {
            "pivot": [sheet.pivot[0] / sheet.width, sheet.pivot[1] / sheet.height],
            "frames": [{"name": f"{name}_{i}", "x": i * (sheet.width + PAD), "y": 0, "width": sheet.width,
                        "height": sheet.height} for i in range(len(sheet.frames))]}
    with open(f"{out}/hits.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    write(sys.argv[1])
