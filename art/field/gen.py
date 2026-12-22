"""The drawing primitives of the field and the village art: the canvas, palettes, foliage, rock, outline and the
isometric lattice's noise."""
import math
import numpy as np
from PIL import Image


def hexc(h):
    h = h.lstrip("#")
    return np.array([int(h[i:i + 2], 16) for i in (0, 2, 4)], dtype=np.float32)


def ramp(*hs):
    return [hexc(h) for h in hs]


# Palettes sampled from the references (muted olive greens, warm browns).
LEAF = ramp("#16200f", "#212b13", "#30391d", "#394721", "#4d5a2e", "#5f6f38", "#72844a", "#849757", "#9aab5e", "#b4c06a")
GRASS = ramp("#2a341e", "#334025", "#3f502e", "#4a5e36", "#556b3d", "#617742", "#6e834a", "#7d9252", "#93a65e")
BARK = ramp("#17140f", "#241f19", "#332c24", "#433a30", "#554a3d", "#6a5d4c")
DIRT = ramp("#2e261b", "#3d3223", "#4b3e2c", "#5a4b35", "#6a5940", "#7a684b", "#8b7957")
ROCK = ramp("#1c1f19", "#282c23", "#363a2f", "#45493c", "#55594a", "#676a58", "#7a7c67", "#8f907a")
MOSS = ramp("#3a4a22", "#4d6029", "#617433", "#768a3e")


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.rgb = np.zeros((h, w, 3), np.float32)
        self.a = np.zeros((h, w), np.float32)

    def put(self, x, y, c, a=1.0):
        x, y = int(round(x)), int(round(y))
        if 0 <= x < self.w and 0 <= y < self.h:
            if a >= 1:
                self.rgb[y, x] = c
                self.a[y, x] = 1
            else:
                self.rgb[y, x] = self.rgb[y, x] * (1 - a) + c * a if self.a[y, x] > 0 else c
                self.a[y, x] = max(self.a[y, x], a) if self.a[y, x] > 0 else a

    def image(self):
        arr = np.dstack([np.clip(self.rgb, 0, 255), np.clip(self.a * 255, 0, 255)]).astype(np.uint8)
        return Image.fromarray(arr, "RGBA")


def pick(pal, t):
    i = int(np.clip(round(t * (len(pal) - 1)), 0, len(pal) - 1))
    return pal[i]


def shadow(cv, cx, cy, rx, ry, alpha=0.45, rng=None):
    """Soft ground shadow: dithered ellipse edge."""
    col = np.array([14, 20, 10], np.float32)
    for y in range(int(cy - ry - 2), int(cy + ry + 3)):
        for x in range(int(cx - rx - 2), int(cx + rx + 3)):
            d = ((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2
            if d < 1 and 0 <= x < cv.w and 0 <= y < cv.h:
                edge = d > 0.75 and ((x + y) % 2 == 0)
                a = alpha * (0.55 if edge else 1.0)
                if cv.a[y, x] == 0:
                    cv.rgb[y, x] = col
                    cv.a[y, x] = a


# Leaf stamp: H highlight, B body, D dark underside.
LEAF_SHAPES = [
    [".HH.", "HBBB", "BBBD", ".DD."],
    [".H.", "HBB", "BBD", ".D."],
    ["..H..", ".HBB.", "HBBBD", ".BDD.", "..D.."],
    ["HH.", "BBB", ".DD"],
]


def crown(cv, rng, cx, cy, rx, ry, lobes=7, light=(-0.55, -0.75, 0.45), pal=LEAF, lift=0.0, density=1.0):
    """A leafy crown: big lobes give the shape, small leaf stamps give the texture."""
    lx, ly, lz = light
    n = math.sqrt(lx * lx + ly * ly + lz * lz)
    lx, ly, lz = lx / n, ly / n, lz / n
    blobs = []
    for i in range(lobes):
        a = rng.uniform(0, 2 * math.pi)
        r = math.sqrt(rng.uniform(0.0, 0.6))
        bx = cx + math.cos(a) * r * rx * 0.75
        by = cy + math.sin(a) * r * ry * 0.75
        br = rng.uniform(0.28, 0.42) * min(rx, ry) * 1.3
        blobs.append((bx, by, br))
    blobs.append((cx, cy, min(rx, ry) * 0.62))

    def inside(x, y):
        best = None
        for bx, by, br in blobs:
            d = math.hypot(x - bx, (y - by) * 1.1) / br
            if d < 1:
                if best is None or by > best[1]:
                    best = (bx, by, br, d)
        return best

    # Dark base under the leaves, so no gaps show through the crown.
    for y in range(int(cy - ry * 1.3), int(cy + ry * 1.3) + 1):
        for x in range(int(cx - rx * 1.3), int(cx + rx * 1.3) + 1):
            if inside(x, y):
                cv.put(x, y, pal[1])
    # Leaf stamps on a jittered grid, drawn top to bottom so lower leaves overlap.
    pts = []
    step = 2.6 / density
    y = cy - ry * 1.3
    while y < cy + ry * 1.3:
        x = cx - rx * 1.3
        while x < cx + rx * 1.3:
            px, py = x + rng.uniform(-1.3, 1.3), y + rng.uniform(-1.3, 1.3)
            if inside(px, py):
                pts.append((px, py))
            x += step
        y += step
    jit = {p: rng.uniform(-2.5, 2.5) for p in pts}
    pts.sort(key=lambda p: p[1] + jit[p])
    for px, py in pts:
        b = inside(px, py)
        bx, by, br, d = b
        # Global (whole crown) and local (lobe) sphere normals.
        gx, gy = (px - cx) / (rx * 1.15), (py - cy) / (ry * 1.15)
        gz = math.sqrt(max(0.0, 1 - gx * gx - gy * gy))
        g = max(0.0, gx * lx + gy * ly + gz * lz)
        nx, ny = (px - bx) / br, (py - by) / br
        nz = math.sqrt(max(0.0, 1 - nx * nx - ny * ny))
        l = max(0.0, nx * lx + ny * ly + nz * lz)
        t = 0.38 * g + 0.62 * l + rng.normal(0, 0.08) + lift - 0.04
        # Lobe rims read as darker gaps between clusters.
        if d > 0.74:
            t -= 0.28 * (d - 0.74) / 0.26 + 0.08
        t = float(np.clip(t, 0.02, 1.0))
        shape = LEAF_SHAPES[rng.integers(len(LEAF_SHAPES))]
        hl = rng.uniform(0.3, 1.2)
        h = len(shape)
        w = len(shape[0])
        base = t * (len(pal) - 1)
        for sy, row in enumerate(shape):
            for sx, ch in enumerate(row):
                if ch == ".":
                    continue
                off = {"H": (1.6 if t > 0.55 else 1.0) * hl, "B": 0.0, "D": -1.5}[ch]
                idx = int(np.clip(round(base + off), 0, len(pal) - 1))
                cv.put(px + sx - w // 2, py + sy - h // 2, pal[idx])
    return blobs


def trunk(cv, rng, bx, by, top, w0, w1, pal=BARK, roots=True, birch=False):
    """Tapered trunk from the ground (bx, by) up to y = top, lit from the left."""
    for y in range(int(top), int(by) + 1):
        t = (by - y) / max(1, by - top)
        w = w0 + (w1 - w0) * t
        sway = math.sin(t * 2.2 + 0.4) * 1.2
        x0 = bx - w / 2 + sway
        for x in range(int(math.floor(x0)), int(math.ceil(x0 + w))):
            u = (x - x0) / max(1, w)
            if birch:
                c = 0.9 - 0.5 * u
                if rng.random() < 0.07 or (abs(math.sin(y * 0.9 + x * 0.2)) > 0.97):
                    cv.put(x, y, hexc("#2a2a26"))
                    continue
                idx = int(np.clip(round(c * 5), 0, 5))
                cv.put(x, y, ramp("#4a4a44", "#7a7a70", "#a8a89c", "#c8c8bc", "#deded2", "#ecece2")[idx])
            else:
                c = 0.85 - 0.75 * u + rng.normal(0, 0.06)
                if (x * 7 + y // 3 * 13) % 9 == 0:
                    c -= 0.25
                cv.put(x, y, pick(pal, float(np.clip(c, 0, 1))))
    if roots:
        for side in (-1, 1):
            for i in range(int(w0 * 0.6)):
                x = bx + side * (w0 / 2 + i * 0.8)
                y = by - max(0, 2 - i * 0.4)
                cv.put(x, y, pal[1 if side > 0 else 3])
                cv.put(x, y + 1, pal[0])


def branch(cv, x0, y0, x1, y1, w, pal=BARK):
    n = int(max(abs(x1 - x0), abs(y1 - y0))) + 1
    for i in range(n):
        t = i / max(1, n - 1)
        x = x0 + (x1 - x0) * t
        y = y0 + (y1 - y0) * t
        ww = max(1, round(w * (1 - 0.6 * t)))
        for k in range(ww):
            cv.put(x + k - ww // 2, y, pal[3 if k == 0 else 1])


def outline_soft(cv, col=hexc("#121a0c")):
    """Dark 1px rim on the lower and right edges of the silhouette (no hard full outline)."""
    a = cv.a > 0.99
    add = []
    for y in range(cv.h):
        for x in range(cv.w):
            if not a[y, x]:
                continue
            for dx, dy in ((1, 0), (0, 1)):
                X, Y = x + dx, y + dy
                if X >= cv.w or Y >= cv.h or cv.a[Y, X] < 0.99:
                    add.append((x, y))
                    break
    for x, y in add:
        cv.rgb[y, x] = cv.rgb[y, x] * 0.45 + col * 0.55


def boulder(seed, w=80, h=60):
    rng = np.random.default_rng(seed)
    cv = Canvas(w, h)
    base_y = h - 16
    cx = w / 2
    shadow(cv, cx + 6, base_y - 1, w * 0.44, 9)
    # Facets: Voronoi cells with their own normals over a dome height field.
    k = w / 80
    seeds = [(cx + rng.uniform(-28, 28) * k, base_y - 16 * k + rng.uniform(-16, 12) * k) for _ in range(9)]
    normals = []
    for sx, sy in seeds:
        nx = (sx - cx) / (34 * k) + rng.normal(0, 0.25)
        ny = (sy - (base_y - 18 * k)) / (22 * k) - 0.5 + rng.normal(0, 0.2)
        nz = 0.8
        n = math.sqrt(nx * nx + ny * ny + nz * nz)
        normals.append((nx / n, ny / n, nz / n))
    L = np.array([-0.5, -0.7, 0.5])
    L = L / np.linalg.norm(L)
    rx, ry = 30 * k, 20 * k
    ccy = base_y - 16 * k
    for y in range(h):
        for x in range(w):
            ang = math.atan2(y - ccy, x - cx)
            rr = 1 + 0.12 * math.sin(ang * 3 + 1.1) + 0.06 * math.sin(ang * 7)
            d = ((x - cx) / (rx * rr)) ** 2 + ((y - ccy) / (ry * rr)) ** 2
            if d >= 1 or y > base_y + 1:
                continue
            k = min(range(len(seeds)), key=lambda i: (x - seeds[i][0]) ** 2 + (y - seeds[i][1]) ** 2)
            nx, ny, nz = normals[k]
            t = 0.25 + 0.75 * max(0.0, nx * L[0] + ny * L[1] + nz * L[2]) + rng.normal(0, 0.04)
            t -= 0.25 * max(0, (y - ccy) / ry)
            col = pick(ROCK, float(np.clip(t, 0, 1)))
            if ny < -0.35 and rng.random() < 0.7 and (math.sin(x * 0.5) + math.cos(y * 0.7)) > -0.3:
                col = pick(MOSS, float(np.clip(t, 0, 1)))
            cv.put(x, y, col)
    # Crack lines between facets.
    for y in range(1, h - 1):
        for x in range(1, w - 1):
            if cv.a[y, x] < 0.99:
                continue
            k = min(range(len(seeds)), key=lambda i: (x - seeds[i][0]) ** 2 + (y - seeds[i][1]) ** 2)
            k2 = min(range(len(seeds)), key=lambda i: (x + 1 - seeds[i][0]) ** 2 + (y + 1 - seeds[i][1]) ** 2)
            if k != k2 and rng.random() < 0.6:
                cv.rgb[y, x] = cv.rgb[y, x] * 0.6
    outline_soft(cv)
    return cv.image(), (cx, base_y)


# ---------- Ground: diamond tiles seamless on the isometric lattice ----------
TW, TH = 64, 32
LATTICE = [(TW // 2, TH // 2), (TW // 2, -TH // 2)]


def lattice_noise(rng, terms):
    """Smooth noise periodic on the iso lattice: cosines with dual-lattice wave vectors."""
    waves = []
    for i, j, amp in terms:
        u = (i + j) / TW
        v = (i - j) / TH
        waves.append((u, v, amp, rng.uniform(0, 2 * math.pi)))

    def f(x, y):
        return sum(a * math.cos(2 * math.pi * (u * x + v * y) + p) for u, v, a, p in waves)

    return f


TUFTS = [
    # Grass leaf marks: H tip, B blade, D dark base.
    ["H.H", "BHB", ".D."],
    ["H..", "BH.", "DB.", ".D."],
    [".H", "HB", "BD"],
    ["H.H.H", "BHBHB", ".DBD."],
]
