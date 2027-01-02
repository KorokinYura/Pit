"""The duke's outpost: the camp's palisade, gate, tents and gear, and the ruins over the rat king's cellar, on the village's Prop3D.

Usage: python3 -I outpost_art.py <art root>   (writes <art root>/Outpost/ with outpost.manifest.json; art/build.py runs every set)

The palisade (which stands on a true circle, not along the cells) and the ruins' walls have one piece a cell on a sheet each, and the
manifest names each piece's cell: from the middle of the camp, from the near corner of the house.
The ruins' floor lies on that corner's cell. The gate's two sprites stand in the wall's opening: the near post with the beam, the far post.
"""
import json
import math
import sys
from functools import partial
from pathlib import Path

sys.path.insert(0, str(Path(__file__).parent))
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402

import village_art as va  # noqa: E402
from village_art import (BARK, BURLAP, LOGS, METAL, RINGS, STONE, THATCH, TIMBER, WOOD, Prop3D, beam,  # noqa: E402
                         cylinder, disc, ellipsoid_pts, ramp, rod)

RADIUS = 8.4                # of the palisade, in cells
WALL_HEIGHT = 68.0
GATE_CELLS = 0, 1           # the y of the wall's open cells from the middle of the camp, a post on the cell before and after them; the gate looks toward -x
FIRE_FRAMES, FIRE_RATE = 8, 10      # of the campfire, a loop; frames a second
SHEET_COLUMNS, GUTTER = 12, 2

CANVAS = ramp("#3d382c", "#544d3c", "#6d644e", "#857a60", "#9b8f72", "#aea285", "#bfb396")
BLUE = ramp("#111729", "#18213a", "#212f52", "#2c4069", "#39527e", "#4a6590", "#5f7aa2")
WHITE = ramp("#55575c", "#74767a", "#94969a", "#b0b2b2", "#c6c7c4", "#d8d8d2", "#e6e6de")
CUT = ramp("#5e4a2e", "#7a623d", "#93794c", "#a98f5e", "#bba270", "#c9b283")
EARTH = ramp("#1a140d", "#271e14", "#35291b", "#443523", "#54432d", "#655238", "#776244")
GRASS = ramp("#2a341e", "#334025", "#3f502e", "#4a5e36", "#556b3d", "#617742", "#6e834a")
BONE = ramp("#5a5140", "#857a62", "#aca084", "#c8bd9f", "#dcd3b8")
IRON = ramp("#121314", "#1d1f20", "#2a2d2f", "#3a3e40", "#4e5356")


def flat(p, U, V, Z, normal, pal, tex=0.0):
    """A sheet of points with one normal."""
    pts = np.column_stack([np.ravel(U), np.ravel(V), np.ravel(Z)]).astype(np.float32)
    n = np.asarray(normal, np.float32) / np.linalg.norm(normal)
    p.solid(pts, np.tile(n, (len(pts), 1)), None, pal, np.broadcast_to(tex, np.shape(U)).ravel())


def stake(p, u, v, height, radius, seed, rope=34.0):
    """A log set upright, its top cut to a point, a rope round it."""
    rng = np.random.default_rng(seed)
    a, b, tone = *rng.uniform(0, 6, 2), rng.uniform(-.07, .07)
    bark = lambda th, z: tone + .06 * np.sin(th * 9 + z * .25 + a) - .16 * (np.sin(th * 9 + z * .12 + b) > .85) - .16 * (z < 2) - .06 * (z < 5)
    body = height - 8
    cylinder(p, u, v, 0, body, lambda z: radius, LOGS, bark, step=.42)
    cylinder(p, u, v, body, 8, lambda z: max(.35, radius * (1 - z / 8.2)), CUT, lambda th, z: .05 * np.sin(th * 5 + a) - .1, step=.36)
    cylinder(p, u, v, rope, 2.0, lambda z: radius + .55, BURLAP, lambda th, z: -.12 + .1 * np.sin(th * 6 + z * 3), step=.4)


def palisade():
    """The camp's wall: {cell from the middle of the camp: (canvas, pivot)}."""
    count, by_cell = round(2 * math.pi * RADIUS * 32 / 6.3), {}
    near, far = GATE_CELLS
    for k in range(count):
        turn = 2 * math.pi * k / count
        x, y = RADIUS * math.cos(turn), RADIUS * math.sin(turn)
        is_gate = x < 0 and near - 1.3 < y < far + 1.3
        if not is_gate:
            by_cell.setdefault((round(x), round(y)), []).append((k, x, y))
    pieces = {}
    for (cx, cy), logs in by_cell.items():
        p = Prop3D()
        for k, x, y in logs:
            rng = np.random.default_rng(900 + k)
            u, v = (x - cx) * 32 + rng.uniform(-.5, .5), (y - cy) * 32 + rng.uniform(-.5, .5)
            p.ground_disc(u + 2.5, v + .5, 4.4)
            stake(p, u, v, WALL_HEIGHT + rng.uniform(-3, 3), 3.3, 900 + k)
        pieces[cx, cy] = p.render()
    return pieces


def shield_face(p, cu, cv, z0, way, scale=1.0):
    """The duke's shield flat against something: across `way`, facing the viewer's side of it."""
    s, t = np.meshgrid(np.arange(-7, 7.01, .25), np.arange(0, 17.01, .25))
    half = np.where(t > 8, 7, 7 * np.sqrt(np.clip(1 - ((8 - t) / 8) ** 2, 0, 1)))
    on = np.abs(s) <= half
    s, t = s[on], t[on]
    half = half[on]
    rim = (np.abs(s) > half - 1.1) | (t > 15.9)
    chevron = np.abs(t - 11 + np.abs(s) * .75) < 1.5
    normal = (-1, 0, .1) if way == "v" else (0, -1, .1)
    for mask, pal in ((rim, METAL), (~rim & chevron, WHITE), (~rim & ~chevron, BLUE)):
        S, T = s[mask] * scale, t[mask] * scale
        U, V = (np.full_like(S, cu), cv - S) if way == "v" else (cu + S, np.full_like(S, cv))
        flat(p, U, V, z0 + T, normal, pal, .12)


def banner_cloth(p, cu, cv, top, width, drop):
    """The duke's banner hanging from a yard along v: blue, a white chevron, a swallow tail; it waves a little."""
    s, t = np.meshgrid(np.arange(-width / 2, width / 2 + .01, .25), np.arange(0, drop + .01, .25))
    on = t < drop - (width / 2 - np.abs(s)) * .8
    s, t = s[on], t[on]
    wave = 1.4 * np.sin(s * .5 + t * .16) * (t / drop)
    shade = .16 * np.cos(s * .5 + t * .16) * (.3 + t / drop) + .1
    chevron = np.abs(t - drop * .42 - np.abs(s) * .75 + 3) < 2.0
    for mask, pal in ((chevron, WHITE), (~chevron, BLUE)):
        flat(p, cu + wave[mask], cv - s[mask], top - t[mask], (-1, 0, .1), pal, shade[mask])


def gate(part, seed, top=96.0):
    """Two thick posts across the road along v, a beam over them with the duke's shield; the banners hang outside."""
    p, span = Prop3D(), (GATE_CELLS[1] - GATE_CELLS[0] + 2) * 32
    p.ground_disc(3, .5, 7)
    stake(p, 0, 0, top + 10, 5.2, seed + (part == "far"), rope=top - 6)
    cylinder(p, 0, 0, top - 14, 2.0, lambda z: 5.8, BURLAP, lambda th, z: -.12 + .1 * np.sin(th * 6 + z * 3), step=.4)
    beam(p, (-3.0, -11.0, top - 18), (-3.0, 11.0, top - 18), 1.6, 1.6, WOOD, seed=seed)
    banner_cloth(p, -5.6, 0, top - 19, 17, 33)
    if part == "near":
        for z in (top, top - 7):
            rod(p, (0, -6, z), (0, span + 6, z), 2.4, LOGS, lambda th, t: .05 * np.sin(th * 7 + t * .3) - .04)
        shield_face(p, -3.4, span / 2, top - 11, "v", 1.25)
    return p.render()


def ridge_tent(seed, stripe=True):
    """A soldiers' tent, its ridge along u, open toward the viewer's left."""
    p = Prop3D()
    L, W, H = 62.0, 25.0, 45.0
    p.ground_shadow(-L / 2 - 1, -W - 1, L + 5, 2 * W + 4)
    sag = lambda w: H * (1 - w) - 4.5 * np.sin(np.pi * w)
    u, w = np.meshgrid(np.arange(-L / 2, L / 2 + .01, .3), np.linspace(0, 1, 190))
    for side in (-1, 1):
        dip = 1.6 * np.sin(np.pi * (u + L / 2) / L) * (1 - w)
        slope = np.array([0, side * H, W])
        seams = -.13 * (np.abs((u + L / 2) % 15.5 - 15.1) < .35)
        folds = .05 * np.sin(u * .41 + w * 5) + .04 * np.sin(u * .9 - w * 9)
        hem = -.18 * (w > .97)
        band = stripe & (np.abs(w - .84) < .055)
        for mask, pal in ((band, BLUE), (~band, CANVAS)):
            flat(p, u[mask], side * W * w[mask], (sag(w) - dip)[mask], slope, pal, (seams + folds + hem)[mask] + (.1 if side < 0 else 0))
    v, z = np.meshgrid(np.arange(-W, W + .01, .25), np.arange(0, H, .25))
    edge = np.interp(z, sag(np.linspace(1, 0, 60)), np.linspace(1, 0, 60)) * W
    front, gap = np.abs(v) <= edge, np.abs(v + 1) < (H - 7 - z) * .29
    shade = .06 * np.sin(v * .8 + z * .1) - .2 * (np.abs(np.abs(v + 1) - (H - 7 - z) * .29) < .8) - .14 * (z < 1.5)
    cloth, dark = front & ~gap, front & gap
    flat(p, np.full_like(v, -L / 2)[cloth], v[cloth], z[cloth], (-1, 0, .1), CANVAS, shade[cloth] - .03)
    flat(p, np.full_like(v, -L / 2 + 1)[dark], v[dark], z[dark], (-1, 0, .1), EARTH, -.62)
    for side in (-1, 1):    # the flaps folded back
        for k in range(26):
            zz = np.arange(2, 27 - k * .5, .3)
            flat(p, np.full_like(zz, -L / 2 - 1.0 - math.sin(k / 26 * math.pi) * 1.6),
                 -1 + side * ((H - 7 - zz) * .29 + k * .22), zz, (-1, 0, .3), CANVAS, .08 - .012 * k)
    for end in (-L / 2 - 1.5, L / 2 + .5):
        beam(p, (end, 0, 0), (end, 0, H + 5), 1.8, 1.8, WOOD, seed=seed)
    for uu in np.arange(-L / 2, L / 2 + 1, 15.5):
        for side in (-1, 1):
            beam(p, (uu, side * (W - 4), 7), (uu, side * (W + 6), 0), .7, .7, BURLAP)
            beam(p, (uu, side * (W + 6), -1), (uu, side * (W + 7), 3), 1.3, 1.3, WOOD)
    return p.render()


def pavilion(seed):
    """The sergeant's tent: round, pale canvas with a narrow blue panel at every fourth seam, a pennant on top."""
    p = Prop3D()
    R, wall, H, panels = 34.0, 27.0, 66.0, 24
    p.ground_disc(4, 1, R + 2)
    door = math.radians(212)
    turned = lambda th: (th - door + math.pi) % (2 * math.pi) - math.pi

    def ring(z0, h, radius, texture, roof):
        for z in np.arange(0, h + .01, .3):
            r, slope = radius(z), (radius(min(h, z + .3)) - radius(max(0, z - .3))) / .6
            th = np.linspace(0, 2 * math.pi, max(20, int(2 * math.pi * r / .3)), endpoint=False)
            is_blue = np.floor((th - door) / (2 * math.pi) * panels + .5).astype(int) % 4 == 2
            seam = np.abs(((th - door) / (2 * math.pi) * panels + .5) % 1 - .5) > .5 - .5 / max(r, 3)
            n = np.column_stack([np.cos(th), np.sin(th), np.full_like(th, -slope)])
            n /= np.linalg.norm(n, axis=1, keepdims=True)
            pts = np.column_stack([r * np.cos(th), r * np.sin(th), np.full_like(th, z0 + z)])
            shade = texture(th, z) - .1 * seam
            opening = np.zeros_like(seam) if roof else np.abs(turned(th)) * r < 7.5 - max(0, z - 19) * .5
            for mask, pal, more in ((is_blue & ~opening, BLUE, .08), (~is_blue & ~opening, CANVAS, 0), (opening, EARTH, -.62)):
                if mask.any():
                    p.solid(pts[mask].astype(np.float32), n[mask].astype(np.float32), None, pal, shade[mask] + more)
    ring(0, wall, lambda z: R - z * .06, lambda th, z: .06 * np.sin(th * 24) - .16 * (z < 1.8), False)
    cone = lambda z: (R + 2) * (1 - z / (H - wall)) ** 1.12 + .6
    ring(wall, H - wall, cone, lambda th, z: .05 * np.sin(th * 24 + z * .2), True)
    th = np.linspace(0, 2 * math.pi, 900)      # the scalloped edge of the roof
    for d in np.arange(0, 5.5, .3):
        on = d < 3.2 + 2.2 * np.abs(np.sin(th * 18))
        n = np.column_stack([np.cos(th), np.sin(th), 0 * th])
        p.solid(np.column_stack([(R + 2.4) * np.cos(th), (R + 2.4) * np.sin(th), np.full_like(th, wall + .5 - d)])[on].astype(np.float32),
                n[on].astype(np.float32), None, BLUE, .1)
    beam(p, (0, 0, H - 2), (0, 0, H + 20), 1.6, 1.6, WOOD, seed=seed)
    s, t = np.meshgrid(np.arange(0, 17, .25), np.arange(-4, 4.01, .25))
    on = np.abs(t) < 4 * (1 - s / 17)
    flat(p, (s * .6)[on], (-s * .8)[on], (H + 15 + t + 1.2 * np.sin(s * .5))[on], (-1, -.5, .2), BLUE, .1 * np.cos(s * .5)[on] + .1)
    for k in range(10):
        a = 2 * math.pi * (k + .5) / 10
        c, s_ = math.cos(a), math.sin(a)
        beam(p, (c * (R + 2), s_ * (R + 2), wall), (c * (R + 15), s_ * (R + 15), 0), .7, .7, BURLAP)
        beam(p, (c * (R + 15), s_ * (R + 15), -1), (c * (R + 16), s_ * (R + 16), 3.5), 1.4, 1.4, WOOD)
    return p.render()


def campfire(seed, frame):
    """A ring of stones, burning logs and a pot on three poles; the flames of one of FIRE_FRAMES."""
    p, rng = Prop3D(), np.random.default_rng(seed)
    p.ground_disc(1, 0, 15)
    for k in range(11):
        a = 2 * math.pi * k / 11 + rng.uniform(-.1, .1)
        pts, n, _ = ellipsoid_pts(np.array([12.5 * math.cos(a), 12.5 * math.sin(a), 1.6], np.float32), rng.uniform((3.0, 2.8, 2.6), (4.2, 3.6, 3.8)), n=1500, rng=rng)
        p.solid(pts, n, None, STONE, .04 * np.sin(pts[:, 0] * 3 + pts[:, 2] * 2) + rng.uniform(-.08, .06))
    disc(p, 0, 0, .3, 10.5, ramp("#0e0b09", "#1a1512", "#2a211c", "#3c302a"), lambda th, r, pts: .15 * np.sin(th * 13 + r * 2))
    for a in (.3, 1.4, 2.5, 3.6, 4.9):
        c, s = math.cos(a), math.sin(a)
        rod(p, (c * 9, s * 9, 2), (-c * 2, -s * 2, 8), 1.7, BARK, lambda th, t: -.12 * (t > 5) + .05 * np.sin(th * 5 + t))
    flicker = 2 * math.pi * frame / FIRE_FRAMES
    flame = ramp("#b83c16", "#dc6a1e", "#f0982c", "#f8c44c", "#fce690")
    for k, (u, v, h, r) in enumerate(((0, 0, 21, 4.6), (-3.6, 2.2, 14, 3.2), (3.2, -3.4, 15, 3.4), (2.6, 3.6, 11, 2.6), (-2.6, -3.6, 11, 2.8))):
        h *= 1 + .15 * math.sin(flicker + k * 2.4) + .09 * math.sin(2 * flicker + k * 1.3)
        for shell, tone in ((1.0, 0), (.72, 1.6), (.45, 3)):
            for z in np.arange(0, h * (.62 + .38 * shell), .3):
                f = z / h
                rr = max(.2, r * shell * math.sin(math.pi * min(1, .22 + f * .78)) ** .8)
                th = np.linspace(0, 2 * math.pi, 40)
                sway = (1.3 * math.sin(f * 5 + k * 2 - flicker) + .6 * math.sin(f * 9 + k - 2 * flicker)) * f
                front = 3 * shell - 6    # brighter tongues lie over the darker ones
                U, V = u + sway + rr * np.cos(th) + front, v - sway + rr * np.sin(th) + front
                p.add(U, V, np.full_like(th, 3 + z - front), np.array(flame[int(np.clip(tone + 1.4 - f * 2.2, 0, 4))], np.float32))
    for k, (side, lag) in enumerate(((-9, 0), (8, .4), (-5, .7), (11, .8))):        # sparks that rise beside the pot and go out
        age = (frame / FIRE_FRAMES + lag) % 1
        if age < .8:
            across = side + 1.6 * math.sin(age * 7 + k)
            p.add([across / 2 - 8], [-across / 2 - 8], [8 + 36 * age], np.array(flame[3 if age < .45 else 1], np.float32))
    for a in (.75, 2.75, 4.75):
        beam(p, (20 * math.cos(a), 20 * math.sin(a), 0), (-1.6 * math.cos(a), -1.6 * math.sin(a), 48), 1.7, 1.7, WOOD, seed=int(a * 9))
    z = np.arange(35, 45, .3)
    p.add(0 * z, 0 * z, z, np.array(METAL[2], np.float32))
    cylinder(p, 0, 0, 24, 11, lambda z: 8.0 * math.sin(math.pi * (.16 + .55 * z / 11)) ** .7, IRON, lambda th, z: .04 * np.sin(th * 7) + .16 * (z > 9.6))
    disc(p, 0, 0, 33.4, 6.4, ramp("#2a1c10", "#4a3218", "#6b4a22", "#86602e"), lambda th, r, pts: .14 * np.sin(pts[:, 0] * 1.6 + pts[:, 1]))
    return p.render()


def dummy(seed):
    """The training dummy: a sack of straw on a post, its arms on a crossbar, a painted mark on its chest."""
    p, rng = Prop3D(), np.random.default_rng(seed)
    p.ground_disc(2.5, .5, 8)
    a = math.sqrt(.5)
    beam(p, (0, 0, 0), (0, 0, 40), 3, 3, WOOD, seed=seed)
    for s in (-1, 1):
        beam(p, (0, 0, 9), (s * 8, -s * 8 * .2, 0), 2, 2, WOOD, seed=seed + 3)
    rod(p, (-15 * a, 15 * a, 31), (15 * a, -15 * a, 33), 1.5, WOOD)
    straw = lambda th, t: .14 * np.sin(th * 11 + t * .3) - .05
    for s in (-1, 1):
        rod(p, (s * 4 * a, -s * 4 * a, 32 + s), (s * 14.5 * a, -s * 14.5 * a, 32 + s), 2.8, BURLAP, lambda th, t: .05 * np.sin(t * 3 + th * 4))
        rod(p, (s * 14.5 * a, -s * 14.5 * a, 32 + s), (s * 19 * a, -s * 19 * a, 31 + s), 2.6, THATCH, straw, rfun=lambda t: 1.9 + 1.5 * t)

    def lumpy(center, radii, n, paint=None):
        pts, nrm, d = ellipsoid_pts(np.array(center, np.float32), radii, n=n, rng=rng, lump=lambda d: 1 + .04 * np.sin(d[:, 0] * 8 + d[:, 2] * 6))
        across, up = (pts[:, 0] - pts[:, 1]) * a, pts[:, 2] - center[2]
        weave = .05 * ((np.floor(across * 1.3) + np.floor(up * 1.3)) % 2) - .02
        seen = nrm[:, 0] + nrm[:, 1] < -.1
        ink = paint(across, up) & seen if paint else np.zeros(len(pts), bool)
        p.solid(pts[~ink], nrm[~ink], None, BURLAP, weave[~ink] + .05)
        if ink.any():
            p.solid(pts[ink], nrm[ink], None, ramp("#3a1210", "#5a1c18", "#7a2a22", "#98382c", "#ae4a3a"), .1)
    ring = lambda x, y: (np.abs(np.hypot(x, y - 1) - 4.6) < .9) | (np.hypot(x, y - 1) < 1.5)
    lumpy((0, 0, 25), (8.2, 8.2, 11.5), 26000, ring)
    lumpy((0, 0, 43), (6.6, 6.6, 7.2), 16000, lambda x, y: (np.abs(np.abs(x) - 2.6) + np.abs(y - 1) < 1.1) | ((np.abs(y + 2.6) < .5) & (np.abs(x) < 2.6)))
    for z, r in ((15.5, 6.4), (35.6, 4.6)):
        cylinder(p, 0, 0, z, 1.8, lambda q, r=r: r, BURLAP, lambda th, q: -.28)
    for k in range(34):     # straw that sticks out
        b, z0 = rng.uniform(0, 2 * math.pi), rng.choice([14.0, 37.0, 49.0])
        r0 = {14.0: 5.0, 37.0: 4.0, 49.0: 1.8}[z0]
        t = np.linspace(0, rng.uniform(3, 6), 14)
        p.add((r0 + t * .8) * math.cos(b), (r0 + t * .8) * math.sin(b), z0 + t * (.9 if z0 == 49 else -.8), np.array(THATCH[rng.integers(4, 8)], np.float32))
    return p.render()


def weapon_rack(seed):
    """Swords and spears against a rail along u, two of the duke's shields before them."""
    p = Prop3D()
    p.ground_shadow(-24, -7, 50, 13)
    for u in (-21, 21):
        beam(p, (u, -5, 0), (u, 1, 27), 2.4, 2.4, WOOD, seed=seed)
        beam(p, (u, 7, 0), (u, 1, 27), 2.4, 2.4, WOOD, seed=seed + 1)
    beam(p, (-24, 0, 25), (24, 0, 25), 2.4, 2.4, WOOD, seed=seed + 2, light=.08)
    beam(p, (-22, -3, 8), (22, -3, 8), 2, 2, WOOD, seed=seed + 3, light=.05)
    for u, h in ((-16, 58), (-9, 61), (15, 59)):
        rod(p, (u, -6, 0), (u + .6, 1.5, h), .95, WOOD)
        for z in np.arange(0, 8, .25):
            w = 1.9 * (1 - z / 8) if z > 2 else 1.9 * (.4 + z * .3)
            s = np.arange(-w, w + .01, .25)
            p.add(u + .6 + s, np.full_like(s, 1.4), np.full_like(s, h + z), np.where(s[:, None] < 0, METAL[4], METAL[3]))
    for u in (0, 7):
        beam(p, (u, -5, 3), (u, -.8, 25), 2.4, .8, METAL, light=.12)
        beam(p, (u - 3.6, -.9, 25), (u + 3.6, -.9, 25), 1.2, 1.2, TIMBER, light=.2)
        beam(p, (u, -.8, 25), (u, 0, 31), 1.4, 1.4, TIMBER)
    shield_face(p, -14, -8.4, 0, "u", 1.05)
    shield_face(p, 13, -8.4, 0, "u", 1.05)
    return p.render()


def stores(seed):
    """Sacks in a heap, a barrel and a crate; one sack is gnawed through and spills grain."""
    p, rng = Prop3D(), np.random.default_rng(seed)
    p.ground_shadow(-20, -13, 44, 28)
    va.crate(p, 4, 0, 0, 15, rng)
    va.barrel3d(p, -10, 9, seed)
    for u, v, z, way in ((-8, -7, 0, True), (7, -8, 0, True), (0, -7, 7.5, True), (12, 7.5, 15, False)):
        va.sack(p, u, v, z, 17, np.random.default_rng(seed + int(u) + 20), along_u=way)
    for _ in range(420):
        r, b = abs(rng.normal(0, 4)), rng.uniform(0, 2 * math.pi)
        p.add(np.array([-19 + r * math.cos(b)]), np.array([-10 + r * math.sin(b)]), np.array([max(.2, 2.4 - r * .5)]), np.array(THATCH[rng.integers(5, 8)], np.float32))
    return p.render()


def spikes():
    """A log on crossed stakes that keeps riders off the gate, along v."""
    p = Prop3D()
    p.ground_shadow(-9, -20, 20, 42)
    rod(p, (0, -21, 12), (0, 21, 12), 2.6, LOGS, lambda th, t: .05 * np.sin(th * 7 + t * .3))
    for k, v in enumerate((-16, -8, 0, 8, 16)):
        for s in (-1, 1):
            end = np.array([s * 13.0, v + 1.5 * s, 25.0])
            rod(p, (-s * 12, v, 0), end, 1.6, LOGS, lambda th, t: .06 * np.sin(th * 5 + t))
            rod(p, end, end + np.array([s * 3.2, 0, 3.4]), 1.6, CUT, rfun=lambda t: 1.6 * (1 - t) + .2)
    return p.render()


DOOR_CELLS = 1, 2           # the open cells of the ruins' near wall along y
RUINS = 5, 4                # the cells of the ruined house along x and y; its walls stand on the middles of the outer ones
STONE_SIZE = 32 / 3, 10.0, 7.0      # length, thickness and height of a wall's stone
STAIRS = 56.0, 36.0, 60.0, 34.0     # the hole in the floor: u, v of its near corner, length along u, width


def _stone(p, corner, size, rng, moss=0.0):
    """A dressed stone with worn edges; moss: how much of its top is green."""
    tone, (length, width, height), seed = rng.uniform(-.1, .1), size, rng.integers(1 << 30)

    def face(side, s, t):
        across, up = {"l": (width, height), "r": (length, height), "t": (length, width)}[side]
        grain = np.random.default_rng(seed).normal(0, .045, s.size).reshape(s.shape)
        edge = np.minimum(np.minimum(s, across - s), np.minimum(t, up - t))
        light = {"l": .62, "r": .42, "t": .74}[side] + tone + grain - .22 * (edge < .8) - .1 * ((side != "t") & (t < 1.6))
        rgb = _toned(STONE, light)
        if side == "t" and moss:
            patch = np.sin(s * .9 + seed % 7) * np.sin(t * 1.1 + seed % 5) + grain * 6 > 1 - moss * 1.7
            rgb[patch] = _toned(GRASS, light - .1)[patch]
        return rgb.reshape(-1, 3)
    p.box(*corner, *size, face)


def _toned(palette, light):
    colors = np.array(palette, np.float32)
    return colors[np.clip(np.round(np.clip(light, 0, 1) * (len(colors) - 1)), 0, len(colors) - 1).astype(int)]


def _ruin_height(x, y):
    """How high the broken wall stands at a point of the outline (cells): the far corner is left, the near walls are stubs."""
    columns, rows = RUINS[0] - 1, RUINS[1] - 1
    rough = 6 * math.sin(x * 5.1 + y * 3.7) + 4 * math.sin(x * 11 - y * 7)
    if x > columns - .1 or y > rows - .1:
        from_corner = (columns - x) + (rows - y)
        return max(8, 78 - 13 * from_corner + rough)
    return max(0, 11 + rough * 1.3)


def _is_opening(x, y, z):
    """The doorway in the near wall along y and a window in each of the two high ones."""
    columns, rows = RUINS[0] - 1, RUINS[1] - 1
    is_door = x < .1 and DOOR_CELLS[0] - .5 < y < DOOR_CELLS[1] + .5
    is_window = 22 < z < 47 and (abs(y - rows) < .1 and abs(x - 2.67) < .34 or abs(x - columns) < .1 and abs(y - 1.67) < .34)
    return is_door or is_window


def ruins():
    """The walls of a house that fell long ago: {cell from its near corner: (canvas, pivot)}."""
    columns, rows = RUINS[0] - 1, RUINS[1] - 1
    length, width, height = STONE_SIZE
    outline = [(x, y, True) for y in (0, rows) for x in np.arange(-1, columns * 3 + 2) / 3]
    outline += [(x, y, False) for x in (0, columns) for y in np.arange(1, rows * 3) / 3]
    pieces = {}
    for k, (x, y, is_along_x) in enumerate(outline):
        if _is_opening(x, y, 0):
            continue
        cell = min(max(round(x), 0), columns), min(max(round(y), 0), rows)
        p = pieces.setdefault(cell, Prop3D())
        rng = np.random.default_rng(3000 + k)
        u, v, top = (x - cell[0]) * 32, (y - cell[1]) * 32, _ruin_height(x, y)
        size = (length, width) if is_along_x else (width, length)
        p.ground_shadow(u - size[0] / 2, v - size[1] / 2 - 1, size[0] + 4, size[1] + 2)
        for course in range(math.ceil(top / height)):
            z = course * height
            if not _is_opening(x, y, z + height / 2):
                nudge = rng.uniform(-.7, .7, 2)
                _stone(p, (u - size[0] / 2 + nudge[0], v - size[1] / 2 + nudge[1], z), (*size, height), rng, moss=.55 if (course + 1) * height >= top else 0)
    _ruin_litter(pieces)
    return {cell: p.render() for cell, p in pieces.items()}


def _ruin_litter(pieces):
    """Fallen stones by the walls and two charred roof beams that lean on the far ones."""
    rng = np.random.default_rng(77)
    for cell in ((1, 0), (3, 0), (0, 3), (4, 0), (2, 3)):
        for _ in range(4):
            u, v = rng.uniform(-13, 13), rng.uniform(-19, -9)
            _stone(pieces[cell], (u, v, 0), (rng.uniform(5, 9), rng.uniform(5, 8), rng.uniform(3.5, 6)), rng, moss=.4)
    char = ramp("#0d0a08", "#17110d", "#231a13", "#31251b", "#403124", "#50402f")
    beam(pieces[3, 3], (14, -64, 3), (-20, -5, 56), 4.2, 4.2, char, seed=5)
    beam(pieces[4, 2], (-30, 20, 1), (-2, -10, 25), 3.6, 3.6, char, seed=6)


def ruins_floor(seed):
    """The slabs between the walls, grass in their gaps, and the stairs that go down to the cellar."""
    p, rng = Prop3D(), np.random.default_rng(seed)
    u0, v0, long, wide = STAIRS
    in_hole = lambda u, v, by=0.0: (u > u0 - by) & (u < u0 + long + by) & (v > v0 - by) & (v < v0 + wide + by)
    u, v = np.meshgrid(np.arange(6, (RUINS[0] - 1) * 32 - 6, .4), np.arange(6, (RUINS[1] - 1) * 32 - 6, .4))
    row = np.floor(v / 15)
    along = u / 19 + (row % 2) * .5
    slab = np.floor(along)
    tone = (np.sin(row * 12.9898 + slab * 78.233) * 43758.5453) % 1
    edge = np.minimum(np.minimum(along % 1, 1 - along % 1) * 19, np.minimum(v % 15, 15 - v % 15))
    is_lost = tone > .74      # a slab that is gone
    light = .42 + .2 * tone + rng.normal(0, .04, u.shape) - .1 * (edge < 1.8)
    is_grass = (edge < .9) | is_lost | (np.sin(u * .13 + 2) * np.sin(v * .17) + rng.normal(0, .12, u.shape) > .72)
    rgb = np.where(is_grass[..., None], _toned(GRASS, light - .06), _toned(STONE, light))
    shown = ~in_hole(u, v)
    p.add(u[shown], v[shown], np.zeros(shown.sum()), rgb[shown])

    def below(u, v, z, rgb):
        """Points under the floor, those seen through the hole: moved along the line of sight up to the floor."""
        u, v, z = (np.ravel(a) for a in np.broadcast_arrays(u, v, z))
        seen = in_hole(u + z, v + z)
        p.add((u + z)[seen], (v + z)[seen], np.zeros(seen.sum()), rgb.reshape(-1, 3)[seen])

    steps, tread, drop = 8, long / 8, 5.5
    dim = lambda z: np.clip(1 + z / 46, .1, 1)[..., None]
    for k in range(steps, 0, -1):      # the deepest first, a nearer point covers a farther one
        end, z = u0 + long - (k - 1) * tread, -k * drop
        s, t = np.meshgrid(np.arange(end - tread, end, .3), np.arange(v0, v0 + wide, .3))
        worn = .62 + .05 * np.sin(t * .9 + k) - .16 * (s < end - tread + 1)
        below(s, t, z, _toned(STONE, worn) * dim(np.full(s.shape, z)))
        t, h = np.meshgrid(np.arange(v0, v0 + wide, .3), np.arange(0, drop, .3))
        below(np.full(t.shape, end), t, z + h, _toned(STONE, .48 + .04 * np.sin(t * .9 + k)) * dim(z + h))
    s, h = np.meshgrid(np.arange(u0, u0 + long, .3), np.arange(-steps * drop, 0, .3))
    joints = ((h % 7) < .9) | (((s + 6 * (np.floor(h / 7) % 2)) % 12) < .9)
    is_over_steps = h > -np.ceil((u0 + long - s) / tread) * drop
    wall = _toned(STONE, np.where(joints, .16, .4)) * dim(h)
    below(s[is_over_steps], np.full(is_over_steps.sum(), v0 + wide), h[is_over_steps], wall[is_over_steps])
    for a, b, size in ((u0 - 6, v0 - 5, (6, wide + 10, 2.5)), (u0, v0 - 5, (long, 5, 2.5)), (u0, v0 + wide, (long, 5, 2.5))):      # the rim
        for part in range(4):
            share = [size[0] / 4, size[1], size[2]] if size[0] > size[1] else [size[0], size[1] / 4, size[2]]
            step = (part * share[0], 0) if size[0] > size[1] else (0, part * share[1])
            _stone(p, (a + step[0], b + step[1], 0), share, rng, moss=.25)
    for u, v, b in ((38, 30, .4), (30, 58, 1.9), (44, 74, 2.7)):      # bones on the way
        e = (u + 7 * math.cos(b), v + 7 * math.sin(b), 1)
        rod(p, (u, v, 1), e, .8, BONE)
    q, m, w = ellipsoid_pts(np.array([40, 46, 2.5], np.float32), (4, 4, 3.8), n=2600, rng=rng)      # a skull
    eyes = (np.hypot(np.abs((w[:, 0] - w[:, 1]) * .707) - .36, w[:, 2] - .12) < .24) & (w[:, 0] + w[:, 1] < 0)
    p.solid(q[~eyes], m[~eyes], None, BONE, .06)
    p.add(*q[eyes].T, np.array((26, 18, 14), np.float32))
    return p.render()


def log_seat():
    p = Prop3D()
    p.ground_shadow(-17, -4, 36, 11)
    rings = lambda th, rr, r0: np.array(RINGS[0] if rr > r0 - .9 else RINGS[[4, 3, 4, 2, 3][min(4, int(rr / r0 * 5))]], np.float32)[None].repeat(len(th), 0)
    rod(p, (-17, 0, 5), (17, 0, 5), 5, BARK, lambda th, t: .06 * np.sin(th * 9 + t * .2) - .15 * (np.sin(th * 9 + t * .2) > .85) + .12 * (np.sin(th) > .85), rings)
    return p.render()


OBJECTS = {"gate": lambda: gate("near", 11), "gate_post": lambda: gate("far", 12), "tent": lambda: ridge_tent(3), "tent_plain": lambda: ridge_tent(4, False),
           "pavilion": lambda: pavilion(5), **{f"campfire_{i:02d}": partial(campfire, 6, i) for i in range(FIRE_FRAMES)},
           "dummy": lambda: dummy(7), "weapon_rack": lambda: weapon_rack(8),
           "stores": lambda: stores(9), "spikes": spikes, "ruins_floor": lambda: ruins_floor(13), "log_seat": log_seat}


def _sheet_of(name, pieces):
    """The pieces in rows of one size, and their entries for the manifest (rectangles and pivots from the bottom left)."""
    images = {cell: (canvas.image(), pivot) for cell, (canvas, pivot) in pieces.items()}
    width, height = (max(size) + GUTTER for size in zip(*(image.size for image, _ in images.values())))
    rows = math.ceil(len(images) / SHEET_COLUMNS)
    sheet, entries = Image.new("RGBA", (width * SHEET_COLUMNS, height * rows)), []
    for k, (cell, (image, pivot)) in enumerate(sorted(images.items())):
        x, y = k % SHEET_COLUMNS * width, k // SHEET_COLUMNS * height
        sheet.paste(image, (x, y))
        entries.append({"name": f"{name}_{k:02d}", "cell": list(cell), "rect": [x, sheet.height - y - image.height, *image.size],
                        "pivot": [va.num(value) for value in pivot]})
    return sheet, entries


def write(art_root):
    out = Path(art_root) / "Outpost"
    out.mkdir(parents=True, exist_ok=True)
    manifest = {"pixelsPerUnit": 64, "filter": "point", "palisade": {"radius": RADIUS, "gate": [[-round(RADIUS), y] for y in GATE_CELLS]},
                "ruins": {"size": list(RUINS), "door": [[0, y] for y in DOOR_CELLS]}, "objects": {}}
    for name, pieces in (("palisade", palisade()), ("ruins", ruins())):
        sheet, entries = _sheet_of(name, pieces)
        sheet.save(out / f"{name}.png")
        manifest[name].update(file=f"{name}.png", pieces=entries)
    for name, draw in OBJECTS.items():
        canvas, pivot = draw()
        image = canvas.image()
        image.save(out / f"{name}.png")
        manifest["objects"][name] = {"file": f"{name}.png", "w": image.width, "h": image.height, "pivot": [va.num(value) for value in pivot],
                                     "layer": "Decor" if name == "ruins_floor" else "Walls"}
    (out / "outpost.manifest.json").write_text(json.dumps(manifest, indent=1), encoding="utf-8", newline="\n")


if __name__ == "__main__":
    write(sys.argv[1])
