"""The hit effects (the visual pass, M2): weapon trails, the impact's star, blood, dust, the heal and a poison tick, in frames;
the area effects (Plan 06 M6), which spells.py cuts into strips and writes: Blade storm's ring, Cleave's sweep nine ways, the
arrow that bursts and the burst of fire;
the taunt's wave and the mark over whom it holds, the light a dead member rises in (Plan 06 M7);
the stars over a stunned unit, the streaks behind a charge nine ways, the dust behind a pushed unit and the force wave's ring
(Plan 06 M8);
the drip of a bleeding; the rain of arrows and the arcane burst (Plan 07 M1), of the area effects too.

Usage: python3 -I hit_effects.py <art root>   (writes into <art root>/Hits/ with hits.manifest.json; art/build.py runs
every set)

Each effect is one sheet, its frames left to right (and in rows from the top where one row would be too wide for a texture),
drawn for a blow to the right (the game mirrors it). The pivot is the
attacker's feet for a trail, the point that is hit for the star and the blood, the feet of the unit for dust, a heal, poison and bleeding, the center of
the ground circle for an area, the feet of the one who sweeps for Cleave, which is drawn for the way it goes and not only
to the right, the place of the body for the light, and the lowest point of the mark and the stars. The streaks too are drawn for the
way of the run; their pivot is the runner's feet, as the pushed one's for its dust.
"""
import json
import os
import sys

import numpy as np
from PIL import Image

FPS = 20
PAD = 2
GROUND = np.inf   # the foot of what lies on the ground, under everybody
# Core and edge of a trail: steel, and a crit's gold.
BEHIND, BEFORE = 9, -9   # the foot of what one unit's body hides, and of what passes before it
STEEL = ((240, 240, 226), (150, 158, 150))
GOLD = ((255, 214, 120), (196, 112, 40))
BLOOD = ((160, 34, 28), (122, 22, 20), (88, 14, 16))
DUST = ((139, 121, 87), (122, 104, 75), (90, 75, 53))
HEAL_LIGHT, HEAL_DARK = (190, 255, 180), (90, 190, 90)
# A sour yellow green, unlike a heal's: lit top, body, underside.
POISON = ((218, 222, 92), (170, 178, 48), (114, 122, 36))
# A ground circle of one tile's radius on the screen, half its width and half its height: a tile is a 64x32 diamond.
TILE = (45.25, 22.6)
KICKED = ((176, 158, 120), (139, 121, 87))   # what a blade low over the ground kicks up, over grass
WOOD = ((226, 188, 128), (168, 120, 72), (92, 60, 36))
FEATHER = (228, 218, 194)
# The ring of an arrow that bursts: its bright rim, its body, its dark inner edge.
AMBER = ((255, 206, 84), (232, 134, 30), (112, 56, 20))
# Fire from its hottest to its coolest, then the smoke it leaves.
FIRE = ((255, 250, 222), (255, 214, 98), (246, 142, 42), (206, 70, 28), (126, 32, 22))
# The taunt's wave: a hot rim, an angry red, dark toward the center.
ANGER = ((255, 188, 140), (214, 58, 40), (104, 22, 24))
# The light of a resurrection, from its brightest to its dullest.
HOLY = ((255, 255, 240), (255, 240, 176), (240, 202, 104), (176, 130, 58))
OUTLINE = (26, 14, 16)
# The light a charge leaves, from its core to its far end.
GLEAM = ((255, 255, 246), (255, 242, 186), (232, 200, 122))
# The dust a pushed unit ploughs up: lit, body, underside, clods.
EARTH = ((206, 180, 136), (168, 138, 98), (120, 94, 66), (74, 54, 40))
# Pressed air: its bright rim, its body, its shade over the grass.
AIR = ((248, 254, 255), (186, 222, 240), (96, 146, 178))
# Arcane light, as on the arcane arrow: white, pale, violet, deep.
ARCANE = ((255, 255, 255), (206, 204, 255), (140, 128, 255), (92, 70, 220), (54, 36, 148))
SMOKE = ((104, 88, 76), (76, 62, 54), (52, 42, 38))
# Where the blade's arc stands at each frame (degrees, clockwise from the right; -90 is up) and how much of its width is left.
SWEEP = ((-85, 45, 1.0), (-30, 62, 0.7), (18, 66, 0.4))
WIDE_SWEEP = ((-130, 20, 1.0), (-70, 66, 0.82), (-5, 72, 0.6), (40, 76, 0.34))


class Sheet:
    """Frames of one size around one pivot (pixels from the left, from the bottom), `columns` of them in a row (None: all)."""

    def __init__(self, count, width, height, pivot, columns=None):
        self.frames = np.zeros((count, height, width, 4), np.float32)
        self.feet = np.zeros((count, height, width), np.float32)   # where on the ground, up from the pivot, each pixel stands
        self.width, self.height, self.pivot, self.columns = width, height, pivot, columns or count

    def put(self, frame, x, y, color, alpha=1.0, foot=None):
        """x to the right and y up from the pivot; foot: where on the ground it stands, its own place when None."""
        px, py = int(np.floor(self.pivot[0] + x)), int(np.floor(self.height - 1 - self.pivot[1] - y))
        if not (0 <= px < self.width and 0 <= py < self.height):
            raise ValueError(f"frame {frame}: a pixel at {x}, {y} falls outside {self.width}x{self.height}")
        self.frames[frame, py, px] = (*color, 255 * alpha)
        self.feet[frame, py, px] = y if foot is None else foot

    def paint(self, frame, mask, color, alpha=1.0, foot=None):
        """Fills a mask of the frame's size, its rows from the top."""
        self.frames[frame, mask] = (*color, 255 * alpha)
        self.feet[frame, mask] = self.ground()[1][mask] if foot is None else foot

    def ground(self):
        """Each pixel's place, x to the right and y up from the pivot, as two arrays of the frame's size."""
        rows, cols = np.mgrid[0:self.height, 0:self.width]
        return cols - self.pivot[0], self.height - 1 - self.pivot[1] - rows

    def cropped(self):
        """The same frames without the empty border they all share; the pivot stays inside, on its pixel."""
        rows, cols = np.nonzero(self.frames[..., 3].any(axis=0))
        foot = self.height - 1 - self.pivot[1]
        top, bottom = min(rows.min(), foot), max(rows.max(), foot) + 1
        first, last = min(cols.min(), self.pivot[0]), max(cols.max(), self.pivot[0]) + 1
        sheet = Sheet(len(self.frames), int(last - first), int(bottom - top), (int(self.pivot[0] - first), int(bottom - 1 - foot)))
        sheet.frames, sheet.feet = self.frames[:, top:bottom, first:last], self.feet[:, top:bottom, first:last]
        return sheet

    def image(self):
        rows = -(-len(self.frames) // self.columns)
        out = np.zeros((rows * (self.height + PAD) - PAD, self.columns * (self.width + PAD) - PAD, 4), np.uint8)
        for i, frame in enumerate(self.frames):
            x, y = self.place(i)
            top = out.shape[0] - y - self.height
            out[top:top + self.height, x:x + self.width] = frame.round().astype(np.uint8)
        return Image.fromarray(out)

    def place(self, frame):
        """The frame's left and bottom edges on the sheet, from its bottom left corner."""
        rows = -(-len(self.frames) // self.columns)
        return frame % self.columns * (self.width + PAD), (rows - 1 - frame // self.columns) * (self.height + PAD)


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


def sparks():
    """What a shield's rim throws up when it stops a blow: a short white flash, hot drops of metal that fly up and to both sides."""
    sheet = burst(12, 20, ((255, 250, 222), (255, 214, 98), (246, 142, 42)), 3.4, 8, (64, 56), (32, 24), back=.5, fall=.28, big=.25)
    flash = star(8, AIR[0])
    for i, frame in enumerate(flash.frames):
        seen = frame[..., 3] > 0
        sheet.frames[i][16:48, 16:48][seen] = frame[seen]
    return sheet


def heal():
    """A ring of light that opens on the ground and small crosses that rise around the body, half of them behind it."""
    frames = 18
    sheet = Sheet(frames, 72, 74, (36, 16))
    for age in range(12):
        radius, alpha = 6 + age * 2.0, 0.85 - age * 0.065
        for y in range(-14, 15):
            for x in range(-35, 36):
                if abs(np.hypot(x, y * 2) - radius) < 1.3:
                    sheet.put(age, x, y, HEAL_LIGHT if age < 5 else HEAL_DARK, alpha, GROUND)
    rng = np.random.default_rng(12)
    for k in range(12):
        x, start, base = int(rng.integers(-15, 16)), k * 9 // 12, int(rng.integers(0, 9))
        for age in range(9):
            y, color = 4 + base + age * 3, HEAL_LIGHT if age < 5 else HEAL_DARK
            for ox, oy in ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)):
                sheet.put(start + age, x + ox, y + oy, color, 1.0 if age < 7 else 0.55, BEFORE if k % 2 else BEHIND)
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


def ring():
    """A blade swung once round the feet, low over the ground: a bright front that runs clockwise with its tail behind it,
    dust kicked up where it has passed. Where the swinger's own body stands before the far side of the circle, nothing is
    drawn, so the ring passes behind it."""
    radius, behind_body = 1.3, 9
    # Per frame: where the front stands (degrees, clockwise from the left), how long its tail is, how much of its width is left.
    sweep = ((215, 170, 1.0), (320, 240, 1.0), (425, 270, 0.9), (485, 230, 0.65), (515, 160, 0.42), (530, 90, 0.28))
    sheet = Sheet(len(sweep), 124, 72, (62, 32))
    rng = np.random.default_rng(60)
    for k in range(26):
        angle, share = rng.uniform(60, 420), rng.uniform(1.0, 1.27)
        start = next((i for i, (front, _, _) in enumerate(sweep) if front >= angle), len(sweep) - 1)
        way = np.radians(180 - angle)
        color, side, rise = KICKED[k % 2], 2 if k % 3 else 1, rng.uniform(1.5, 3.0)
        for age in range(start, min(start + 3, len(sweep))):
            foot = np.sin(way) * TILE[1] * share
            x, y = np.cos(way) * TILE[0] * share, foot + rise * (age - start + 1)
            if y > 0 and abs(x) < behind_body + 2:
                continue
            for ox in range(side):
                for oy in range(side if age < start + 2 else 1):
                    sheet.put(age, x + ox, y + oy, color, foot=foot)
    for i, (front, length, left) in enumerate(sweep):
        for y in range(-32, 38):
            for x in range(-62, 62):
                gx, gy = x / TILE[0], y / TILE[1]
                r = np.hypot(gx, gy)
                t = 1 - (front - 180 + np.degrees(np.arctan2(gy, gx))) % 360 / length
                if r > radius or t < 0.1 or (y > 0 and abs(x) < behind_body):
                    continue
                depth = (radius - r) / (0.36 * left * t ** 0.8)
                if depth < 1:
                    is_core = depth < 0.45
                    sheet.put(i, x, y, STEEL[0] if is_core else STEEL[1], (1.0 if is_core else 0.62) * (1 if i < 4 else 0.75))
    return sheet


BLADE = (2.3, ((2.3, 0.56),), ((1.62, 0.75), (1.22, 0.55), (0.84, 0.4)))     # how far it reaches; its edges: how far, how wide; the lines behind them: how far, how much of the tail they keep
CLAWS = (1.5, ((1.5, 0.26), (1.14, 0.28), (0.8, 0.22)), ())


def sweep(way, opening=90, made_by=BLADE):
    """Cleave: a blade swept clockwise through the quarter circle in front (Wide sweep: a third of a circle), low over the ground: the ring's bright front and
    tail, with the lines the blade draws through the air nearer to the feet, and dust. The way is the middle of the quarter on
    the screen: 0 straight up, then every 22.5 degrees clockwise, 4 to the right, 8 straight down. The quarter is one on the
    ground, so on the screen it is wide and low upward and downward, narrow and tall to the side. A bear's swipe: three claws side by side, for its shorter reach."""
    (reach, edges, lines), behind_body = made_by, 9
    screen = np.radians(90 - 22.5 * way)
    middle = np.degrees(np.arctan2(np.sin(screen) / TILE[1], np.cos(screen) / TILE[0]))   # the same way on the ground
    # Per frame: where the front stands (degrees from the quarter's first side), how long its tail is, how much of its width is
    # left, and how much of its length tapers toward the front: nothing while the blade moves.
    sweep_frames = ((48, 60, 1.0, 0.0), (90, 98, 1.0, 0.0), (90, 88, 0.8, 0.12), (90, 70, 0.55, 0.3), (90, 52, 0.36, 0.45),
                    (90, 34, 0.22, 0.5))
    sweep_frames = [(front * opening / 90, length * opening / 90, wide, taper) for front, length, wide, taper in sweep_frames]
    left, right, down, up = 112, 112, 58, 62
    sheet = Sheet(len(sweep_frames), left + right, down + up, (left, down))
    rng = np.random.default_rng(80 + way)
    for k in range(16):
        angle, far = (k + rng.uniform(0.1, 0.9)) * opening / 16, reach * rng.uniform(0.84, 1.0)
        start = 0 if angle < sweep_frames[0][0] else 1
        turn = np.radians(middle + opening / 2 - angle)
        color, side, rise = KICKED[k % 2], 2 if k % 3 else 1, rng.uniform(1.2, 2.4)
        for age in range(start, start + 4):
            foot = np.sin(turn) * TILE[1] * far
            x, y = np.cos(turn) * TILE[0] * far, foot + rise * (age - start + 1)
            if y > 0 and abs(x) < behind_body + 2:
                continue
            for ox in range(side):
                for oy in range(side if age < start + 2 else 1):
                    sheet.put(age, x + ox, y + oy, color, foot=foot)
    for i, (front, length, wide, taper) in enumerate(sweep_frames):
        fade = 1 if i < 4 else 0.75
        for y in range(-down, up):
            for x in range(-left, right):
                gx, gy = (x + 0.5) / TILE[0], (y + 0.5) / TILE[1]
                r = np.hypot(gx, gy)
                angle = opening / 2 - (np.degrees(np.arctan2(gy, gx)) - middle + 180) % 360 + 180
                t = 1 - (front - angle) / length
                if r > reach or not 0 <= angle <= front or t < 0.06 or (y > 0 and abs(x) < behind_body):
                    continue
                swell = t ** 0.8 * (min(1.0, (1 - t) / taper) if taper else 1.0)
                depth = min(((far - r) / max(width * wide * swell, 1e-6) for far, width in edges if r <= far), default=1)
                if depth < 1:
                    is_core = depth < 0.45
                    sheet.put(i, x, y, STEEL[0] if is_core else STEEL[1], (1.0 if is_core else 0.62) * fade)
                elif i < 4:
                    for far, kept in lines:
                        if t > 1 - kept and 0 <= far - r < 0.07 * wide:
                            sheet.put(i, x, y, STEEL[0], 0.5 * wide)
    return sheet.cropped()


def shock(sheet, frame, radius, thick, seed, fade=1.0, colors=AMBER):
    """A ring that tears open over the ground: arcs with gaps between them, pointed at their ends, bright outside and dark
    toward the center, so it reads over grass and over a body that flashes white (sizes in tiles)."""
    rng = np.random.default_rng(seed)
    edges = np.cumsum(rng.uniform(0.6, 1.4, 9))
    edges = np.append(0, edges / edges[-1])
    x, y = sheet.ground()
    gx, gy = x / TILE[0], y / TILE[1]
    turn = np.arctan2(gy, gx) / (2 * np.pi) % 1
    k = np.clip(np.searchsorted(edges, turn, side="right") - 1, 0, 8)
    along = (turn - edges[k]) / (edges[k + 1] - edges[k])   # 0 .. 1 along its arc
    depth = (radius - np.hypot(gx, gy)) / (thick * np.clip(2.4 * np.sin(np.pi * along) - 0.35, 1e-6, 1))
    for low, high, color, alpha in ((0, 0.45, colors[0], 1), (0.45, 0.75, colors[1], 1), (0.75, 1, colors[2], 0.8)):
        sheet.paint(frame, (depth >= low) & (depth < high), color, fade * alpha, GROUND)


def stroke(sheet, frame, start, way, length, colors, foot):
    """A piece in flight, two pixels thick but for its ends, light above and dark below, its point at start, over
    `foot` on the ground."""
    way = np.array(way) / (np.hypot(*way) or 1)
    steps = int(np.ceil(length * max(abs(way))))
    cells = [(int(np.floor(start[0] - way[0] * length * k / steps)), int(np.floor(start[1] - way[1] * length * k / steps)))
             for k in range(steps)]
    is_steep = abs(way[1]) > abs(way[0])
    for x, y in cells[1:-1] or cells:
        sheet.put(frame, x + is_steep, y - (not is_steep), colors[1], foot=foot)
        sheet.put(frame, x + 2 * is_steep, y - 2 * (not is_steep), colors[2], foot=foot)
    for x, y in cells:
        sheet.put(frame, x, y, colors[0], foot=foot)


def splinters():
    """An arrow that bursts on whom it hits: a flash at the body's height, a torn ring that runs over the ground, long splinters
    of its shaft, bits of steel and feathers thrown up and out to the edge of the circle, where they drop."""
    frames, height = 6, 20
    sheet = Sheet(frames, 116, 88, (58, 30))
    # The ring outlasts the white flash of the bodies it hits, three frames, by two.
    for i, (reach, thick, fade) in enumerate(((0.55, 0.32, 1.0), (0.86, 0.3, 1.0), (1.0, 0.25, 1.0), (1.0, 0.18, 1.0), (1.0, 0.1, 0.85))):
        shock(sheet, i, reach, thick, 62, fade)
    rng = np.random.default_rng(61)
    count = 13
    for k in range(count):
        angle = (k + rng.uniform(-0.25, 0.25)) * 2 * np.pi / count
        reach, lift, length = rng.uniform(0.8, 1.04), rng.uniform(9, 17), int(rng.integers(6, 11))
        colors, size = ((STEEL[0], STEEL[1], (70, 76, 84)), 4) if k % 4 == 1 else (WOOD, length)
        if k % 5 == 3:
            colors, size = (FEATHER, FEATHER, (138, 122, 98)), 3

        def place(t):
            share = 1 - (1 - t) ** 2.1
            return np.array((np.cos(angle) * TILE[0] * reach * share,
                             np.sin(angle) * TILE[1] * reach * share + height * (1 - t) + 4 * lift * t * (1 - t)))
        for age in range(frames - (k % 3 == 0)):
            t = (age + 1) / frames
            foot = np.sin(angle) * TILE[1] * reach * (1 - (1 - t) ** 2.1)
            stroke(sheet, age, place(t), place(t) - place(t - 0.08), size if age < 5 else max(3, size - 2), colors, foot)
    for r, frame in ((11, 0), (6, 1)):   # the flash
        for a in range(-r, r + 1):
            for b in range(-r, r + 1):
                if abs(a * b) <= r // 2 and abs(a) + abs(b) <= r:
                    sheet.put(frame, a, height + b, STEEL[0] if abs(a) + abs(b) < r * 0.6 else GOLD[0], foot=0)
    return sheet


# A burst of fire: its radius in tiles, its frame and pivot, the billow in the middle (size, how high it rolls), the rings of
# billows around it (how many, how far, size, how high) and of the tongues it leaves (how many, how far, how tall).
SMALL_FIRE = (1.5, 152, 104, (76, 42), (19.0, 14.0), ((7, 0.40, 15.0, 12.0), (17, 0.80, 12.5, 7.0)), ((30, 0.88, 14.0), (9, 0.45, 11.0)))
BIG_FIRE = (2.0, 204, 150, (102, 56), (26.0, 22.0), ((9, 0.36, 18.0, 17.0), (15, 0.62, 16.0, 13.0), (25, 0.84, 13.0, 7.0)),
            ((42, 0.88, 16.0), (18, 0.5, 14.0)))


def tongue(dx, up, tall, sway, cooled):
    """A tongue of fire on its foot: where it burns, and the number of each pixel's color in FIRE. up: 0 at the foot, 1 at the tip."""
    wide = (1.2 + tall * 0.3) * np.sin(np.pi * np.clip(up * 0.75 + 0.25, 0, 1)) ** 0.9 * (1 - np.clip(up, 0, 1) * 0.5)
    side = np.abs(dx - np.sin(sway + up * 3.2) * tall * 0.16 * np.clip(up, 0, 1)) / np.maximum(wide, 0.1)
    return (up >= -0.05) & (up <= 1) & (side <= 1), np.digitize(side * 1.2 + up * 2.2 + cooled, (0.7, 1.5, 2.4)) + 1


def fire(measures=SMALL_FIRE):
    """A ball of fire bursting: a white-hot flash that rolls out to the edge of the circle in billows of flame, then breaks up
    at once into low tongues of fire on the ground, so the fighters show again, and a few puffs of smoke."""
    radius, width, height, pivot, middle, rolls, standing = measures
    frames = 6
    sheet = Sheet(frames, width, height, pivot)
    rows, cols = np.mgrid[0:height, 0:width]
    xs, ys = cols - pivot[0] + 0.5, rows - pivot[1] + 0.5
    ground = np.hypot(xs / TILE[0], ys / TILE[1]) / radius
    rough = np.random.default_rng(72).random((height, width)).repeat(3, 0).repeat(3, 1)[:height, :width] - 0.5

    def fill(frame, mask, levels, colors, foot, alpha=1.0):
        foot = np.broadcast_to(foot, mask.shape)
        for y, x in zip(*np.nonzero(mask)):
            sheet.put(frame, x - pivot[0], y - pivot[1], colors[levels[y, x]], alpha, foot[y, x])

    # The light the burst throws on the ground, out to the circle's edge, then the scorched grass.
    for i, (reach, alpha) in enumerate(((0.5, 0.45), (0.93, 0.5), (1.0, 0.42))):
        fill(i, ground + rough * 0.09 < reach, np.where(ground + rough * 0.12 < reach * 0.78, 0, 1), (FIRE[2], FIRE[3]), GROUND, alpha)
    for i, alpha in ((3, 0.4), (4, 0.28), (5, 0.14)):
        fill(i, ground + rough * 0.45 < 0.9, np.zeros((height, width), int), (SMOKE[2],), GROUND, alpha)

    rng = np.random.default_rng(71)
    billows = [(0.0, 0.0, *middle)]   # each: its way over the ground, how far it goes, its size, how high it rolls
    for count, far, size, high in rolls:
        for k in range(count):
            billows.append(((k + rng.uniform(-0.25, 0.25)) * 2 * np.pi / count, far * rng.uniform(0.92, 1.02),
                            size * rng.uniform(0.7, 1.25), high * rng.uniform(0.6, 1.5)))
    billows.sort(key=lambda b: -np.sin(b[0]) * b[1])   # the far ones first
    for i, (roll, grown, cooled) in enumerate(((0.26, 0.66, -0.5), (0.74, 0.95, 0.0), (0.98, 0.95, 0.75))):
        near, heat, foot = np.full((height, width), -np.inf), np.zeros((height, width)), np.zeros((height, width))
        for angle, far, size, high in billows:
            r = size * grown
            dx = (xs - np.cos(angle) * TILE[0] * radius * far * roll) / r
            dy = (ys - np.sin(angle) * TILE[1] * radius * far * roll - high * (0.7 + 0.3 * i)) / r
            away = np.clip(np.hypot(dx, dy) + rough * 0.34, 0, None)
            # Billows melt into each other: the one that bulges the most toward the viewer shows, and only the folds are dark.
            bulge = np.where(away < 1, np.sqrt(np.clip(1 - away * away, 0, 1)) * r - np.sin(angle) * far * 9, -np.inf)
            front = bulge > near
            near = np.where(front, bulge, near)
            foot = np.where(front, np.sin(angle) * TILE[1] * radius * far * roll, foot)
            heat = np.where(front, 2.3 * away ** 1.6 + 0.7 * dy + 1.1 * far * roll + cooled + rough * 0.7, heat)
        fill(i, near > -np.inf, np.digitize(heat, (0.45, 1.25, 2.25, 3.4)), FIRE, foot)

    # The tongues of fire left on the ground: each stands on its foot and leans outward, hot at the foot, red at the tip.
    tongues = []
    for count, far, tall in standing:
        for k in range(count):
            angle = (k + rng.uniform(-0.45, 0.45)) * 2 * np.pi / count
            tongues.append((np.cos(angle) * TILE[0] * radius * far * rng.uniform(0.9, 1.03),
                            np.sin(angle) * TILE[1] * radius * far * rng.uniform(0.9, 1.03),
                            tall * rng.choice((0.45, 0.8, 1.0, 1.45)), rng.uniform(0, 2 * np.pi)))
    tongues.sort(key=lambda t: -t[1])
    for i, left in ((3, 1.0), (4, 0.68), (5, 0.36)):
        for x, y, tall, phase in tongues:
            tall = tall * left
            up = (ys - y) / tall
            fill(i, *tongue(xs - x, up, tall, phase + i * 1.7, (1 - left) * 1.4), FIRE, y)

    for k in range(6):   # smoke, behind and above where the billows were
        angle, far = (k + rng.uniform(0, 0.6)) * np.pi / 3, rng.uniform(0.3, 0.7)
        for i, (size, rise, alpha) in ((3, (7.0, 22, 0.5)), (4, (6.0, 28, 0.42)), (5, (4.5, 33, 0.3))):
            dx = (xs - np.cos(angle) * TILE[0] * radius * far) / size
            dy = (ys - np.sin(angle) * TILE[1] * radius * far - rise + (k % 3) * 3) / (size * 0.8)
            free = sheet.frames[i, ::-1, :, 3] < 128
            puff = (np.hypot(dx, dy) + rough * 0.6 < 1) & free
            fill(i, puff, np.where(dy - dx > 0.4, 0, np.where(dy - dx < -0.6, 2, 1)), SMOKE, np.sin(angle) * TILE[1] * radius * far, alpha)

    for _ in range(18):   # embers
        angle, far, rise = rng.uniform(0, 2 * np.pi), rng.uniform(0.6, 1.0), rng.uniform(4, 7)
        for age in range(1, int(rng.integers(5, frames + 1))):
            x = np.cos(angle) * TILE[0] * radius * far * min(1, 0.6 + age * 0.12)
            y = np.sin(angle) * TILE[1] * radius * far * min(1, 0.6 + age * 0.12) + rise * age
            sheet.put(age, x, y, FIRE[min(3, age // 2 + 1)], foot=y - rise * age)
    return sheet


def turns(rng, waves, angle):
    """A smooth uneven value around a circle, -1 .. 1: a few sines of whole turns."""
    return sum(np.sin(angle * n + rng.uniform(0, 2 * np.pi)) for n in waves) / len(waves)


def wave():
    """The taunt's shout running outward over the ground: one ragged red front, thick here and thin there, that tears apart
    toward the edge of the circle, a red shade on the grass behind it, and dust and grit thrown up where it has just passed."""
    fronts = (0.8, 1.7, 2.5, 3.2, 3.7, 4.05, 4.25, 4.3)
    sheet = Sheet(len(fronts), 2 * 197, 2 * 101, (197, 101), columns=2)
    x, y = sheet.ground()
    gx, gy = (x + 0.5) / TILE[0], (y + 0.5) / TILE[1]
    r, angle = np.hypot(gx, gy), np.arctan2(gy, gx)
    rng = np.random.default_rng(91)
    ragged, swell = turns(rng, (11, 17, 29), angle), turns(rng, (3, 5, 8), angle)
    dither = (x + y) % 2 == 0
    for i, front in enumerate(fronts):
        torn = i / (len(fronts) - 1)
        fade = (1, 1, 1, 1, 1, 0.9, 0.7, 0.45)[i]
        edge = front - 0.05 * min(front, 2) * (1 + ragged)
        shade = (r < edge) & (r > edge - 0.9 * (1 - 0.6 * torn))
        sheet.paint(i, shade & (dither | (r > edge - 0.5 * (1 - 0.6 * torn))), ANGER[1], 0.22 * fade)
        thick = (0.42 - 0.2 * torn) * np.clip(1 + 0.8 * swell - 0.6 * torn ** 2, 0, 1.4)
        depth = (edge - r) / np.maximum(thick, 1e-6)
        for low, high, color, alpha in ((0, 0.28, ANGER[0], 1), (0.28, 0.72, ANGER[1], 1), (0.72, 1, ANGER[2], 0.85)):
            sheet.paint(i, (depth >= low) & (depth < high) & (thick > 0.03), color, fade * alpha)
    for k in range(190):
        way, far = rng.uniform(0, 2 * np.pi), np.sqrt(rng.uniform(0.04, 0.94)) * fronts[-1]
        start = next(i for i, front in enumerate(fronts) if front >= far)
        color, side, lift = KICKED[k % 2], 2 if k % 3 else 1, rng.uniform(1.6, 3.2)
        for age in range(start, min(start + 3, len(fronts))):
            px, py = np.cos(way) * TILE[0] * far, np.sin(way) * TILE[1] * far + lift * (age - start)
            for ox in range(side):
                for oy in range(side if age < start + 2 else 1):
                    sheet.put(age, px + ox, py + oy, color)
    return sheet


def mark():
    """The taunt's mark over an enemy's head: a red exclamation, thick at its top and lit from the top left."""
    rows = """
.ooooo.
oWRRRro
oWRRRro
oWRRRro
oRRRRro
.oRRro.
.oRRro.
.oRRro.
..ooo..
.oWRro.
.oRRro.
..ooo..
""".strip().split("\n")
    colors = {"o": OUTLINE, "W": (255, 176, 140), "R": (230, 52, 38), "r": (158, 26, 28)}
    sheet = Sheet(1, len(rows[0]), len(rows), (len(rows[0]) // 2, 0))
    for y, row in enumerate(rows):
        for x, key in enumerate(row):
            if key in colors:
                sheet.put(0, x - sheet.pivot[0], len(rows) - 1 - y, colors[key])
    return sheet


def rise():
    """The light a dead member gets up in: a ring closes over the ground onto the body, a pillar of streaked light grows out
    of it and thins to its middle until it is gone, and motes go up. The light
    is thin enough to see the member get up through it; one second, as long as the rise takes."""
    frames, reach = 20, 36
    sheet = Sheet(frames, 2 * 42, 112, (42, 21))
    x, y = sheet.ground()
    r = np.hypot(x + 0.5, (y + 0.5) * 2)
    rng = np.random.default_rng(95)
    streaks = turns(rng, (3, 5, 9), (x + 0.5) / reach * np.pi)
    # Four steps of a 2x2 pattern, so the light thins out in pixels and not in a smooth blur.
    grain = (np.array(((0, 2), (3, 1)))[y % 2, x % 2] + 0.5) / 4
    for i in range(frames):
        glow = min(1, (i + 1) / 5) * min(1, (frames - i) / 8)
        for far, color, alpha in ((reach * 0.92, HOLY[2], 0.2), (reach * 0.66, HOLY[1], 0.2)):
            sheet.paint(i, r < far, color, alpha * glow)
        if i < 10:   # behind the pillar
            sheet.paint(i, np.abs(r - (reach + 3 - 2.1 * i)) < 1.4, HOLY[1] if i > 3 else HOLY[2], min(1, 0.45 + 0.08 * i))
        grown, gone = np.clip((i - 2) / 6, 0, 1), np.clip((i - 10) / 9, 0, 1)
        if 0 < grown and gone < 1:
            wide = reach * (0.78 - 0.62 * gone ** 1.5)
            side = np.abs(x + 0.5) / wide
            foot = -11 * np.sqrt(np.clip(1 - side * side, 0, 1)) * (0.78 - 0.4 * gone)
            up = (y - foot) / (84 * grown)
            power = np.where((up >= 0) & (up <= 1) & (side <= 1), np.clip(1 - up, 0, 1) ** 0.75 * (1 - side ** 3) * (0.8 + 0.5 * streaks), 0)
            for need, color, alpha in ((0.12, HOLY[1], 0.13), (0.42, HOLY[1], 0.24), (0.78, HOLY[0], 0.36)):
                sheet.paint(i, power * (1 - gone ** 1.5) > need + (grain - 0.5) * 0.24, color, alpha)
    for k in range(24):
        px, start, base, speed = int(rng.integers(-26, 27)), int(rng.integers(3, 13)), int(rng.integers(-9, 9)), rng.uniform(2.4, 4.6)
        for age in range(min(9, frames - start)):
            cx, cy = px + round(np.sin(age * 0.9 + k)), base + round(age * speed)
            color = HOLY[0] if age < 5 else HOLY[2]
            for ox, oy in (((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)) if k % 3 == 0 and age < 6 else ((0, 0), (0, 1))):
                sheet.put(start + age, cx + ox, cy + oy, color)
    return sheet


STAR_NEAR = """
....o....
...oWo...
ooooWYooo
oWWWYYYyo
.oWYYYyo.
..oYYYo..
.oWYyYyo.
.oYyoyyo.
..oo.oo..
"""
STAR_SIDE = """
...o...
..oWo..
ooWYYoo
oWYYYyo
.oYYyo.
.oYoyo.
..o.o..
"""
STAR_FAR = """
..o..
.oWo.
oYYyo
.yoy.
..o..
"""


def stars():
    """The sign over a stunned unit: three yellow stars that circle over its head, lying flat like the ground's circles: the
    near ones larger and in front, the far ones small and dull. The frames make a loop: a third of a turn, where the next
    star stands in the first one's place."""
    frames, around = 12, 3
    shapes = [[row for row in art.strip().split("\n")] for art in (STAR_FAR, STAR_SIDE, STAR_NEAR)]
    colors = {"o": OUTLINE, "W": (255, 250, 190), "Y": (255, 214, 62), "y": (222, 142, 32)}
    dull = {"o": OUTLINE, "W": (240, 214, 120), "Y": (212, 164, 50), "y": (160, 104, 34)}
    sheet = Sheet(frames, 39, 19, (19, 0))
    for i in range(frames):
        ways = [2 * np.pi * (k + i / frames) / around for k in range(around)]
        for way in sorted(ways, key=lambda way: -np.sin(way)):   # the far ones first; clockwise seen from above
            depth = -np.sin(way)
            size = 2 if depth > 0.3 else 1 if depth > -0.45 else 0
            x, y = 14 * np.cos(way), 9 - 4.6 * depth
            art, palette = shapes[size], colors if size else dull
            for row, line in enumerate(art):
                for col, key in enumerate(line):
                    if key in palette:
                        sheet.put(i, round(x) + col - len(line) // 2, round(y) + len(art) // 2 - row, palette[key])
    return sheet


def streak(way):
    """What a charging warrior leaves behind at every step: thin streaks of light as high as the body that ran through, drawn out
    along the way it runs (numbered as Cleave's: 0 straight up, then every 22.5 degrees clockwise). They end at the
    runner's place and burn away from their far ends."""
    frames = 6
    screen = np.radians(90 - 22.5 * way)
    along = np.array((np.cos(screen), np.sin(screen)))
    across = np.array((-along[1], along[0]))
    # One step of the run, a tile over the ground, as long as it looks this way.
    step = 1 / np.hypot(along[0] / TILE[0], along[1] / TILE[1])
    middle, half = np.array((0, 21)), np.array((8, 19))   # the body: its middle over the feet, half its width and height
    reach = np.abs(across) @ half
    count = round(3 + reach / 3)
    sheet = Sheet(frames, 180, 160, (90, 70))
    x, y = sheet.ground()
    place = np.stack((x + 0.5 - middle[0], y + 0.5 - middle[1]), axis=-1)
    forward, side = place @ along, place @ across
    rng = np.random.default_rng(100 + way)
    for k in range(count):
        lane = ((k + rng.uniform(0.25, 0.75)) / count * 2 - 1) * reach
        head = rng.uniform(-0.25, 0.2) * step
        length = step * rng.uniform(1.0, 1.7)
        thick = 1.5 if k % 3 == 1 else 0.85
        for i in range(frames):
            left = (1, 1, 0.82, 0.6, 0.38, 0.2)[i]
            t = (forward - (head - length * left)) / (length * left)   # 0 at the far end, 1 at the runner
            wide = np.maximum(thick * np.clip(t * 1.5, 0, 1) * (1 if i < 3 else 0.7), 0.5)
            line = (t > 0) & (t <= 1) & (np.abs(side - lane) < wide)
            fade = (0.95, 0.95, 0.85, 0.7, 0.5, 0.3)[i]
            sheet.paint(i, line, GLEAM[2], 0.55 * fade)
            sheet.paint(i, line & (t > 0.3), GLEAM[1], 0.8 * fade)
            sheet.paint(i, line & (t > 0.55) & (np.abs(side - lane) < max(thick * 0.6, 0.5)), GLEAM[0], fade)
    return sheet.cropped()


def puff():
    """What a pushed unit leaves behind at every step: brown dust that its heels plough out of the ground: a low bank of small
    billows, thin enough to see the grass through, that spreads to both sides and falls apart in grains, and clods thrown up."""
    frames, width, height, ground = 10, 76, 36, 9
    sheet = Sheet(frames, width, height, (width // 2, ground))
    rng = np.random.default_rng(103)
    # Each billow: where it starts from the feet, its size, its first frame, how it drifts to the side and up.
    spots = np.linspace(-13, 13, 15)
    billows = [(px + rng.uniform(-1.5, 1.5), rng.uniform(-3, 4), rng.uniform(3.4, 5.4), k % 3, px * 0.09, rng.uniform(0.2, 0.8))
               for k, px in enumerate(spots)]
    x, y = sheet.ground()
    grain = rng.permutation(np.arange(width * height)).reshape(height, width) / (width * height)
    for age in range(frames):
        thick, light = np.zeros((height, width)), np.full((height, width), -9.0)
        for bx, by, size, start, drift, lift in billows:
            t = age - start
            if t < 0:
                continue
            radius = size * min(0.6 + 0.2 * t, 1.25)
            dx = (x + 0.5 - bx - drift * t) / radius
            dy = (y + 0.5 - by - lift * t) / (radius * 0.75)
            bulge = np.clip(1 - dx * dx - dy * dy, 0, 1)
            thick += bulge * (1 - t / (frames + 1))
            light = np.where(bulge > 0, np.maximum(light, -0.45 * dx + 0.7 * dy), light)
        gone = np.clip((age - 2) / 7, 0, 1)
        body = thick > 0.06 + gone * 0.3 + grain * (0.25 + 0.75 * gone)
        for low, high, color in ((-10, 0.1, EARTH[2]), (0.1, 0.55, EARTH[1]), (0.55, 9, EARTH[0])):
            tone = body & (light >= low) & (light < high)
            sheet.paint(age, tone, color, 0.5 - 0.12 * gone)
            sheet.paint(age, tone & (thick > 0.5), color, 0.82 - 0.2 * gone)
    for k in range(12):
        px, speed, lift, start = rng.uniform(-9, 9), rng.uniform(-2.0, 2.0), rng.uniform(3.0, 4.8), int(k % 3)
        for t in range(frames - start):
            up = 2 + lift * t - 0.62 * t * t
            if up < -3:
                break
            for ox in range(2 if k % 2 and t < 5 else 1):
                sheet.put(start + t, px + speed * t + ox, up, EARTH[3])
                sheet.put(start + t, px + speed * t + ox, up + 1, EARTH[1])
    return sheet


def force():
    """The force wave: pressed air that leaps outward over the ground: one clean, thin ring that dies at the edge of the circle,
    and the straight strokes it drags behind it, long at first and short at the edge. Pale and even, where the taunt's wave
    is red, ragged and full of dust."""
    fronts = (0.75, 1.35, 1.78, 2.06, 2.22, 2.3, 2.3)
    sheet = Sheet(len(fronts), 2 * 108, 2 * 56, (108, 56), columns=2)
    x, y = sheet.ground()
    gx, gy = (x + 0.5) / TILE[0], (y + 0.5) / TILE[1]
    r, angle = np.hypot(gx, gy), np.arctan2(gy, gx)
    rng = np.random.default_rng(107)
    swell = turns(rng, (2, 3, 5), angle)
    count = 44
    strokes = [((k + rng.uniform(-0.3, 0.3)) * 2 * np.pi / count, rng.uniform(0.35, 1.0), k % 3 == 0) for k in range(count)]
    for i, front in enumerate(fronts):
        late = i / (len(fronts) - 1)
        fade = (1, 1, 1, 0.95, 0.8, 0.55, 0.28)[i]
        trail = 1.15 * (1 - 0.72 * late) * min(front, 1)
        for reach, alpha in ((1, 0.12), (0.55, 0.14)):   # the air behind the front, denser toward it
            sheet.paint(i, (r < front) & (r > front - reach * trail), AIR[1], alpha * fade)
        for way, share, is_broad in strokes:
            off = np.abs((angle - way + np.pi) % (2 * np.pi) - np.pi) * r   # tiles to the side of the stroke
            back = (front - r) / (trail * share)   # 0 at the front, 1 at the stroke's far end
            line = (back > 0) & (back < 1) & (off < (0.034 if is_broad else 0.016) * (1.3 - back))
            sheet.paint(i, line, AIR[0] if is_broad else AIR[1], 0.85 * fade)
        thick = (0.24 - 0.12 * late) * (1 + 0.35 * swell)
        depth = (front - r) / thick
        for low, high, color, alpha in ((0, 0.42, AIR[0], 1), (0.42, 0.75, AIR[1], 0.95), (0.75, 1, AIR[2], 0.8)):
            sheet.paint(i, (depth >= low) & (depth < high), color, fade * alpha)
    return sheet


def drip():
    """A tick of bleeding: drops swell on the body one after another, fall with a thin tail and spread in small spots at the
    feet, which dry up."""
    frames, bright = 16, (206, 58, 46)
    sheet = Sheet(frames, 44, 50, (22, 8))
    # Each drop: where it leaves the body (from the feet), its first frame, whether it is a big one.
    drops = ((-7, 28, 0, True), (5, 31, 1, False), (9, 22, 2, True), (-2, 24, 3, True), (-10, 19, 5, False), (3, 17, 6, True), (7, 29, 6, False))
    spots = []
    for k, (x, top, start, is_big) in enumerate(drops):
        ground = (-3, 1, -1, -4, 0, -3, 2)[k]
        for age in range(start, frames):
            t = age - start
            y = top - max(0, t - 1) * 1.6 - max(0, t - 1) ** 2 * 0.9
            if y <= ground:
                spots.append((x, ground, age, is_big))
                break
            for up in range(1, min(5, max(0, 2 * (t - 1))) + 1):   # its tail, longer as it falls faster
                sheet.put(age, x, y + 2 + up, BLOOD[1], 0.75 if up < 3 else 0.45)
            sheet.put(age, x, y + 2, BLOOD[0])
            for ox in range(3 if is_big else 2):
                sheet.put(age, x + ox, y + 1, bright if ox == 0 else BLOOD[0])
                sheet.put(age, x + ox, y, BLOOD[0] if ox == 0 else BLOOD[2])
            if is_big:
                sheet.put(age, x + 1, y - 1, BLOOD[2])
    for x, y, start, is_big in spots:
        for age in range(start, min(start + 7, frames)):
            t = age - start
            wide = (1, 2, 3, 3, 3, 2, 1)[t] + is_big
            for ox in range(-wide, wide + 1):
                sheet.put(age, x + ox, y, BLOOD[1], 0.9 if t < 5 else 0.55)
                if abs(ox) < wide - 1:
                    sheet.put(age, x + ox, y + 1, BLOOD[0], 0.9 if t < 5 else 0.55)
                    sheet.put(age, x + ox, y - 1, BLOOD[2], 0.9 if t < 5 else 0.55)
            if t < 3:   # what the drop throws up
                for side in (-1, 1):
                    sheet.put(age, x + side * (2 + t), y + 2 + (1 if t == 1 else 0), bright)
    return sheet


# An arrow of the rain: its outline, its feathers lit and shaded, its shaft.
SHOWER = {"o": OUTLINE, "F": FEATHER, "f": (176, 160, 132), "w": WOOD[1]}


def volley():
    """The rain of arrows: a flight of arrows that comes down steeply on the whole circle, wave after wave, each kicking up
    dust where it goes in; they stand in the ground a moment and vanish. The damage comes with the first frame, so nearly half of them
    are in the ground by then."""
    frames, radius, count = 15, 1.5, 30
    way = np.array((0.34, -1.0)) / np.hypot(0.34, 1.0)   # where they fly: down and a little to the right, off the bow
    sheet = Sheet(frames, 2 * 84, 164, (84, 42), columns=5)
    rng = np.random.default_rng(111)
    arrows = []
    for k in range(count):   # spread evenly over the circle by the golden angle
        far, turn = radius * 0.95 * np.sqrt((k + 0.5) / count), k * 2.39996 + rng.uniform(-0.2, 0.2)
        arrows.append((np.cos(turn) * far * TILE[0], np.sin(turn) * far * TILE[1], int(rng.choice(4, p=(0.45, 0.3, 0.15, 0.1)))))
    arrows.sort(key=lambda arrow: -arrow[1])   # the far ones first
    for i in range(frames):
        for x, y, landing in arrows:
            t = i - landing
            if not -2 <= t < frames - 5 - landing // 3:
                continue
            fade = 1.0 if t < frames - 7 - landing // 3 else 0.55
            foot = np.array((x, y)) - way * max(0, -t) * 30
            if t < 0:
                sheet.paint(i, near_line(sheet, foot - way * 40, foot - way * 16, 0.6), STEEL[0], 0.35, y)   # the air it cuts
            else:
                for dx in range(-3, 4):   # its shadow, the ground it broke
                    sheet.put(i, x + dx, y, DUST[2], 0.6 * fade, GROUND)
            for n in range(18 if t < 0 else 15):   # from its tail down, a pixel to the right every third row: `way`
                row = 20 - n if t < 0 else 14 - n   # in flight the last three rows are the head
                cx, cy = foot[0] - row // 3, foot[1] + row
                feathers = ("oF.fo", "oFwfo", "oFwfo", "oFwfo", "oFwfo", ".owo.")
                for ox, key in enumerate(feathers[n] if n < len(feathers) else ".owo."):
                    if key != ".":
                        sheet.put(i, cx + ox - 2, cy, SHOWER[key], fade, y)
            if t < 0:
                for row, wide in ((2, 1), (1, 1), (0, 0)):
                    for ox in range(-wide, wide + 1):
                        sheet.put(i, foot[0] + ox, foot[1] + row, STEEL[ox > 0], foot=y)
            elif t < 4:   # dust thrown to both sides
                for k, side in enumerate((-1, 1, -1, 1)):
                    px, py = x + side * (2 + k // 2 * 2 + t * 1.6), y + (3 + k) * (t + 1) * 0.5 - t * t * 0.4
                    sheet.put(i, px, py, KICKED[k % 2], foot=y)
                    if t < 2:
                        sheet.put(i, px + 1, py, KICKED[k % 2], foot=y)
    return sheet


def near_line(sheet, start, end, half):
    """The pixels no farther than `half` from the piece between two points, given from the pivot."""
    x, y = sheet.ground()
    start, way = np.array(start), np.array(end) - np.array(start)
    px, py = x + 0.5 - start[0], y + 0.5 - start[1]
    t = np.clip((px * way[0] + py * way[1]) / (way @ way), 0, 1)
    return np.hypot(px - t * way[0], py - t * way[1]) <= half


def arcane():
    """A bursting arrow of the arcane archer: a violet flash at the body's height, thin blades of light that shoot out over the
    ground to the edge of the circle behind a clean ring, and sparks that float up. Neither wood nor flame, as in the other
    two bursts."""
    frames, height = 8, 20
    sheet = Sheet(frames, 2 * 72, 96, (72, 38), columns=4)
    x, y = sheet.ground()
    gx, gy = (x + 0.5) / TILE[0], (y + 0.5) / TILE[1]
    r, angle = np.hypot(gx, gy), np.arctan2(gy, gx)
    fronts = (0.55, 1.0, 1.3, 1.44, 1.5, 1.5, 1.5, 1.5)
    rng = np.random.default_rng(113)
    count = 14
    blades = [((k + rng.uniform(-0.2, 0.2)) * 2 * np.pi / count, rng.uniform(0.78, 1.0) if k % 2 else 1.0) for k in range(count)]
    for i, front in enumerate(fronts):
        fade = (1, 1, 1, 1, 0.9, 0.7, 0.45, 0.2)[i]
        sheet.paint(i, r < front, ARCANE[3], 0.3 * fade, GROUND)
        sheet.paint(i, r < front * 0.6, ARCANE[2], 0.26 * fade, GROUND)
        for way, share in blades:
            off = np.abs((angle - way + np.pi) % (2 * np.pi) - np.pi) * r
            start, end = front * (0.1 + 0.11 * i), front * share
            t = (r - start) / max(end - start, 1e-6)   # 0 near the middle, 1 at the blade's point
            wide = 0.085 * np.clip(np.minimum(t * 5, (1 - t) * 1.5), 0, 1) * (1 - 0.09 * i)
            inside = (t > 0) & (t < 1)
            sheet.paint(i, inside & (off < wide * 1.9), ARCANE[3], 0.85 * fade, GROUND)
            sheet.paint(i, inside & (off < wide * 1.2), ARCANE[2], fade, GROUND)
            sheet.paint(i, inside & (off < wide * 0.6), ARCANE[0], fade, GROUND)
        if i < 7:
            shock(sheet, i, front, (0.3, 0.27, 0.22, 0.17, 0.13, 0.1, 0.07)[i], 115, fade, ARCANE[1:4])
    for i, size in ((0, 13), (1, 10), (2, 6)):   # the flash: a four-pointed star
        a, b = np.abs(x + 0.5), np.abs(y + 0.5 - height)
        for far, color, alpha in ((1.0, ARCANE[3], 0.9), (0.78, ARCANE[2], 1), (0.52, ARCANE[1], 1), (0.32, ARCANE[0], 1)):
            sheet.paint(i, np.sqrt(a) + np.sqrt(b) < np.sqrt(size * 1.7 * far), color, alpha, 0)
    for k in range(18):
        way, far, start = rng.uniform(0, 2 * np.pi), rng.uniform(0.35, 1.35), int(rng.integers(1, 4))
        lift = rng.uniform(2.5, 5.0)
        for age in range(start, frames):
            t = age - start
            px, py = np.cos(way) * far * TILE[0], np.sin(way) * far * TILE[1] + 2 + lift * t
            is_small = k % 3 or t > 3
            for ox, oy in (((0, 0), (0, 1)) if is_small else ((0, 0), (1, 0), (-1, 0), (0, 1), (0, -1))):
                sheet.put(age, px + ox, py + oy, ARCANE[0 if t < 2 else 1 if t < 4 else 2], 1.0 if t < 5 else 0.6, np.sin(way) * far * TILE[1])
    return sheet


def sheets():
    """What stays in one piece; the other area effects are strips (spells.areas)."""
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
        "block_sparks": sparks(),
        "poison": cloud(),
        "taunt_wave": wave(),
        "taunt_mark": mark(),
        "rise": rise(),
        "stun_stars": stars(),
        **{f"charge_streak_{way}": streak(way) for way in range(9)},
        "push_dust": puff(),
        "force_wave_ring": force(),
        "bleeding": drip(),
    }


def write(art_root):
    out = f"{art_root}/Hits"
    os.makedirs(out, exist_ok=True)
    manifest = {"pixelsPerUnit": 64, "framesPerSecond": FPS, "filter": "point", "sheets": {}}
    for name, sheet in sheets().items():
        sheet.image().save(f"{out}/{name}.png")
        manifest["sheets"][name] = {
            "pivot": [sheet.pivot[0] / sheet.width, sheet.pivot[1] / sheet.height],
            "frames": [{"name": f"{name}_{i}", "x": sheet.place(i)[0], "y": sheet.place(i)[1], "width": sheet.width,
                        "height": sheet.height} for i in range(len(sheet.frames))]}
    with open(f"{out}/hits.manifest.json", "w", newline="\n") as f:
        json.dump(manifest, f, indent=1)


if __name__ == "__main__":
    write(sys.argv[1])
