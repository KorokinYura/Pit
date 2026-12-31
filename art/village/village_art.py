"""The village's tile set for Pit's hub, in the field set's Stoneshard-like style (Plan 05 Task 15).

Buildings are rendered from a small 3D description (a box of walls, a gable roof, doors, windows, a chimney)
by a z-buffer on the isometric projection: X = (u - v) * 32, Y = (u + v) * 16 + z (Y up), u along the tile's +x,
v along +y, in cells; z in art pixels. Light from the top left. Each building is also cut into vertical strips,
one per cell of its two front edges, so it sorts against units cell by cell (decision 1 of Plan 05 M4).

Usage: python3 -I village_art.py <art root>   (writes <art root>/Village/ with village.manifest.json, and the fences,
the log and the stump into <art root>/Placeholders/; art/build.py runs every set)
"""
import json
import math
import os
import sys

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "field"))
import numpy as np  # noqa: E402
from PIL import Image  # noqa: E402
from field_art import dual_set, tile_from  # noqa: E402
from gen import Canvas, hexc, ramp, pick, outline_soft, LATTICE, TW, TH  # noqa: E402

FOOT = 16
FOLDERS = {"objects": "Village/Objects", "ground": "Village/Ground", "field": "Placeholders"}
NOTES = ("Buildings: one sheet each (plain strips; for a building with a kind, its lit copy on the right after a 2 px "
         "transparent gutter, hover_rect). Pivots are pixels from the sprite's bottom left. Field props (fence*, log, "
         "stump) replace Assets/_Pit/Art/Placeholders sprites with the same names, sizes and pivots. gate and gate_post "
         "are the village gate's two sprites (near post with the beam and roof; far post).")
GUTTER = 2   # transparent columns between a sheet's plain and lit halves, so no texel bleeds at any zoom

# ---------------- palettes (muted, warm; sampled to sit beside the field set) ----------------
PLASTER = ramp("#4f4a3d", "#5f584a", "#6f6755", "#7f7661", "#8e846c", "#9b9077", "#a89c82")
TIMBER = ramp("#1b130c", "#271b11", "#352517", "#44301e", "#553d26", "#684b30")
LOGS = ramp("#20160d", "#2e2014", "#3e2c1b", "#4f3923", "#61472d", "#755638", "#886645", "#9a7753")
PLANKS = ramp("#22180f", "#312216", "#422e1d", "#533b25", "#65492e", "#785838", "#8a6843")
STONE = ramp("#23251f", "#30332b", "#3e4137", "#4d5044", "#5d5f52", "#6e705f", "#80816e", "#93937e")
THATCH = ramp("#2c2312", "#3d3118", "#50401f", "#655127", "#7a6330", "#8f753a", "#a38745", "#b59a53")
SHINGLE = ramp("#1e1a19", "#2a2421", "#372e29", "#453831", "#55433a", "#665045", "#785e51")
SHINGLE_RED = ramp("#251410", "#351c15", "#47251b", "#593022", "#6b3b2a", "#7d4734", "#8f5540")
GLASS = ramp("#0f1416", "#162024", "#1f2d33", "#2c3f46")
GLOW = ramp("#3a2410", "#5a3a14", "#7f521b", "#a86e24", "#cf9136", "#e8b552")
PLASTER_WARM = ramp("#574631", "#69563b", "#7b6646", "#8d7551", "#9e845c", "#ad9267", "#bba072")
PLANKS_WARM = ramp("#2a170e", "#3b2214", "#4e2e1a", "#613a20", "#744628", "#875331", "#99613b")
COBBLE = ramp("#26261f", "#33332a", "#424035", "#504e41", "#5f5c4d", "#6e6a59", "#7e7a66", "#8f8a75")
MORTAR = ramp("#1f1a12", "#2b2418", "#372e1f")
METAL = ramp("#1a1b1d", "#2a2c2e", "#3c3f41", "#555859", "#73767a")
CABBAGE = ramp("#1d2a14", "#2a3c1b", "#3a5124", "#4c672f", "#61803b", "#7a9a4a", "#93b45c")
SOIL = ramp("#1e170f", "#2a2016", "#382b1d", "#463626", "#544130")
SHADE = np.array([14, 20, 10], np.float32)


def quant(pal, t):
    """Pick colors from a ramp for an array of t in [0, 1]."""
    idx = np.clip(np.rint(t * (len(pal) - 1)), 0, len(pal) - 1).astype(int)
    arr = np.array(pal, np.float32)
    return arr[idx]


# ---------------- the building renderer ----------------

class Building:
    """A box of walls with a gable roof whose ridge runs along u (W >= H), rendered by a z-buffer.

    wall: 'frame' (timber frame with plaster), 'logs', 'planks', 'stone'; roof: 'thatch', 'shingle', 'shingle_red'.
    openings: list of (face, s, kind, storey) where face 'u' is the right-front face (v = 0, s along u) and 'v' the
    left-front gable face (u = 0, s along v); kind 'door', 'window', 'gate', 'open'.
    """

    def __init__(self, key, W, H, wall_h, wall, roof, roof_h, openings=(), chimney=None, seed=1, storeys=1,
                 overhang=0.22, base=8, mirror=False, roof_pal=None, wall_pal=None, open_front=False):
        self.key, self.W, self.H = key, W, H
        self.wall_h, self.wall, self.roof, self.roof_h = wall_h, wall, roof, roof_h
        self.openings, self.chimney, self.seed, self.storeys = list(openings), chimney, seed, storeys
        self.o, self.base, self.mirror = overhang, base, mirror
        self.pad = 0        # extra room around the frame (a mill's sails)
        self.glow = False   # warm lit windows: the buildings that open a window
        self.roof_pal = roof_pal
        self.wall_pal = wall_pal
        self.open_front = open_front
        self.extras = []   # callables(cv, proj) drawn after the render (signs, props on the wall)

    # The image: the front corner (u, v, z) = (0, 0, 0) at (ox, oy) in image pixels (y down).
    def frame(self):
        W, H, o = self.W, self.H, self.o
        left = -(H + o) * 32 - 4 - self.pad
        right = (W + o) * 32 + 4 + self.pad
        top = (W + H) * 16 + self.wall_h + self.roof_h + 40 + self.pad
        self.w = int(math.ceil(right - left))
        self.h = int(math.ceil(top + 8 + 16))
        self.ox = math.ceil(-left)
        self.oy = self.h - 16 - 4
        return self.w, self.h

    def proj(self, u, v, z):
        return self.ox + (u - v) * 32, self.oy - ((u + v) * 16 + z)

    def render(self):
        w, h = self.frame()
        ys, xs = np.mgrid[0:h, 0:w].astype(np.float32)
        X = xs + 0.5 - self.ox
        Y = self.oy - (ys + 0.5)
        depth = np.full((h, w), np.inf, np.float32)
        color = np.zeros((h, w, 3), np.float32)
        alpha = np.zeros((h, w), np.float32)
        W, H, o, Hw, R = self.W, self.H, self.o, self.wall_h, self.roof_h
        half = H / 2.0
        rng = np.random.default_rng(self.seed)
        lit, dark = (0.78, 1.0) if self.mirror else (1.0, 0.74)

        def take(mask, d, col):
            m = mask & (d < depth)
            depth[m] = d[m]
            color[m] = col[m]
            alpha[m] = 1.0

        # Face along u (v = 0): u = X / 32, z = Y - 16 u.
        u1 = X / 32.0
        z1 = Y - 16.0 * u1
        m1 = (u1 >= 0) & (u1 <= W) & (z1 >= 0) & (z1 <= Hw)
        if not self.open_front:
            take(m1, u1, self.wall_tex(u1, z1, 'u', rng) * (dark if not self.mirror else lit))
        # Face along v (u = 0): v = -X / 32, z = Y - 16 v; the gable rises over it.
        v2 = -X / 32.0
        z2 = Y - 16.0 * v2
        gable = Hw + R * np.clip(1 - np.abs(v2 - half) / half, 0, 1)
        m2 = (v2 >= 0) & (v2 <= H) & (z2 >= 0) & (z2 <= gable)
        take(m2, v2, self.wall_tex(v2, z2, 'v', rng, gable=gable) * (lit if not self.mirror else dark))
        # Roof A (v from -o to H/2): z = Hw + R * v / half.
        va = (Y - X / 2.0 - Hw) / (32.0 + R / half)
        ua = X / 32.0 + va
        ma = (va >= -o) & (va <= half) & (ua >= -o) & (ua <= W + o)
        take(ma, ua + va - 0.001, self.roof_tex(ua, va, rng, 'a') * (0.86 if not self.mirror else 1.0))
        # Roof B (v from H/2 to H + o), behind the ridge.
        vb = (Y - X / 2.0 - Hw - 2 * R) / (32.0 - R / half) if abs(32.0 - R / half) > 1e-3 else np.full_like(X, -99)
        ub = X / 32.0 + vb
        mb = (vb >= half) & (vb <= H + o) & (ub >= -o) & (ub <= W + o)
        take(mb, ub + vb, self.roof_tex(ub, H - vb, rng, 'b') * (1.0 if not self.mirror else 0.86))
        # The chimney: a small box through roof A.
        if self.chimney is not None:
            cu, cv0, top = self.chimney
            s = 0.42
            for face in ('u', 'v', 'top'):
                if face == 'u':     # v = cv0, u in [cu, cu+s]
                    uu = X / 32.0 + cv0
                    zz = Y - 16.0 * (uu + cv0)
                    m = (uu >= cu) & (uu <= cu + s) & (zz >= Hw - 10) & (zz <= top)
                    d = uu + cv0 - 0.002
                    t = self.stone_tex(uu * 32, zz, rng) * 0.8
                elif face == 'v':   # u = cu, v in [cv0, cv0+s]
                    vv = cu - X / 32.0
                    zz = Y - 16.0 * (cu + vv)
                    m = (vv >= cv0) & (vv <= cv0 + s) & (zz >= Hw - 10) & (zz <= top)
                    d = cu + vv - 0.002
                    t = self.stone_tex(vv * 32 + 7, zz, rng)
                else:
                    sm = (Y - top) / 16.0
                    df = X / 32.0
                    uu, vv = (sm + df) / 2, (sm - df) / 2
                    m = (uu >= cu) & (uu <= cu + s) & (vv >= cv0) & (vv <= cv0 + s)
                    d = uu + vv - 0.003
                    t = np.broadcast_to(np.array(STONE[1], np.float32), color.shape).copy()
                take(m, d, t)
        # Barge board along the gable end (u = -o) and the eave board along the front eave (v = -o): the roof's thickness.
        bt = 7.0
        vg = -o - X / 32.0
        zg = Y - (-o + vg) * 16.0
        rz = np.where(vg <= half, Hw + R * vg / half, Hw + R * (H - vg) / half)
        mg = (vg >= -o) & (vg <= H + o) & (rz >= Hw - R * o / half - 1) & (zg <= rz) & (zg >= rz - bt)
        take(mg, -o + vg - 0.004, self.board_tex(vg * 32, zg - rz, 'g'))
        ue = X / 32.0 - o
        ze = Y - (ue - o) * 16.0
        ez = Hw - R * o / half
        me = (ue >= -o) & (ue <= W + o) & (ze <= ez) & (ze >= ez - 4)
        take(me, ue - o - 0.004, self.board_tex(ue * 32, ze - ez, 'e'))
        self.depth = depth
        cv = Canvas(w, h)
        cv.rgb[:] = color
        cv.a[:] = alpha
        # Eave and gable edges: a dark board line where the roof meets the air below it.
        self.edges(cv, ma | mb)
        # A soft contact shadow along the walls' foot on the right (away from the light).
        for i in range(int(W * 32) + 14):
            x0, y0 = self.proj(i / 32.0, 0, 0)
            reach = 9 if i <= W * 32 else max(0, 9 - (i - W * 32) * 0.7)
            for k in range(1, int(reach) + 1):
                yy_, xx_ = int(y0 + k), int(x0 + 1)
                if 0 <= yy_ < cv.h and 0 <= xx_ < cv.w and (cv.a[yy_, xx_] == 0 or i > W * 32):
                    cv.put(x0 + 1, y0 + k, SHADE, 0.5 * (1 - k / (reach + 1)))
        for fn in self.extras:
            fn(cv, self)
        outline_soft(cv, col=hexc("#100b07"))
        if self.mirror:
            cv.rgb = cv.rgb[:, ::-1].copy()
            cv.a = cv.a[:, ::-1].copy()
        return cv

    def edges(self, cv, roof_mask):
        h, w = roof_mask.shape
        below = np.zeros_like(roof_mask)
        below[:-1] = roof_mask[:-1] & ~roof_mask[1:]
        cv.rgb[below] = cv.rgb[below] * 0.45
        # A fascia: the roof's lowest two rows darker.
        below2 = np.zeros_like(roof_mask)
        below2[:-2] = roof_mask[:-2] & ~roof_mask[2:] & ~below[:-2]
        cv.rgb[below2] = cv.rgb[below2] * 0.75

    def board_tex(self, sx, dz, which):
        h, w = sx.shape
        if self.roof == 'thatch':
            g = np.random.default_rng(self.seed + 7).normal(0, 0.06, (h, w))
            t = 0.42 + 0.3 * (dz / 7.0 + 1) - 0.1 * (np.sin(sx * 1.7) > 0.6) + g
            return quant(self.roof_pal or THATCH, np.clip(t, 0, 1)) * 0.82
        g = np.random.default_rng(self.seed + 7).normal(0, 0.03, (h, w))
        t = 0.45 + 0.25 * (dz / 7.0 + 1) + g
        return quant(TIMBER, np.clip(t, 0, 1)) * (1.0 if which == 'g' else 0.85)

    # ---- textures: s along the face in cells, z up in px ----
    def stone_tex(self, sx, z, rng):
        row = np.floor(z / 7.0)
        off = (row % 2) * 6
        col = np.floor((sx + off) / 12.0)
        gx = ((sx + off) % 12.0) < 1.2
        gy = (z % 7.0) < 1.2
        h = (np.sin(row * 12.9898 + col * 78.233) * 43758.5453) % 1.0
        t = 0.35 + 0.35 * h - 0.06 * (z % 7.0 > 5)
        c = quant(STONE, t)
        c[gx | gy] = np.array(MORTAR[1], np.float32)
        return c

    def wall_tex(self, s, z, face, rng, gable=None):
        Hw, base = self.wall_h, self.base
        px = s * 32.0
        h, w = s.shape
        grain = np.random.default_rng(self.seed + (1 if face == 'u' else 2)).normal(0, 0.035, (h, w))
        kind = self.wall
        if kind == 'frame':
            c = quant(self.wall_pal or PLASTER, 0.62 + grain)
            beam = np.zeros((h, w), bool)
            # Posts at every cell line and at the corners, 4 px wide.
            post = ((px + 2) % 32.0) < 4.0
            beam |= post & (z < Hw)
            storey = Hw / self.storeys
            for k in range(self.storeys + 1):
                zz = base + k * (storey - base / self.storeys) if k < self.storeys else Hw - 3
                beam |= (np.abs(z - zz) < 2.0) & (z <= Hw)
            # Braces: a diagonal in alternate panels of each storey.
            panel = np.floor(px / 32.0)
            local = (px % 32.0)
            for k in range(self.storeys):
                z0 = base + k * storey
                zl = (z - z0) / max(1.0, storey - base)
                diag = np.where(panel % 2 == 0, local / 32.0, 1 - local / 32.0)
                beam |= (np.abs(zl - diag) * (storey - base) < 1.6) & (zl > 0) & (zl < 1) & (z < Hw) & ((panel + k) % 3 == 0)
            tb = quant(TIMBER, 0.55 + grain - 0.15 * ((px % 32.0) > 3.0))
            c[beam] = tb[beam]
            # The beams stand out of the plaster: a lit upper edge, a shadow under them and on their far side.
            under = np.roll(beam, 1, axis=0) & ~beam
            side = np.roll(beam, 1 if face == 'u' else -1, axis=1) & ~beam
            top_edge = beam & ~np.roll(beam, 1, axis=0)
            c[under | side] *= 0.72
            c[top_edge] = c[top_edge] * 1.25 + 6
            if gable is not None:
                over = z > Hw
                # The gable: plaster with a king post and two struts.
                mid = self.H / 2.0 * 32.0
                king = over & (np.abs(px - mid) < 2.0)
                strut = over & (np.abs(np.abs(px - mid) - (z - Hw) * 1.1 - 6) < 1.6) & (np.abs(px - mid) < 40)
                tb2 = quant(TIMBER, 0.5 + grain)
                c[king | strut] = tb2[king | strut]
        elif kind == 'logs':
            ph = (z % 9.0) / 9.0
            t = 0.62 - 0.35 * (ph - 0.35) ** 2 * 4 + grain
            t = np.where(ph > 0.86, 0.15, t)
            t = np.where(ph < 0.12, 0.72 + grain, t)
            c = quant(LOGS, np.clip(t, 0, 1))
            # Log ends at the corners.
            end = (px < 5.0) & (gable is None)
            c[end] = quant(LOGS, 0.82 + grain)[end]
            if gable is not None:
                over = z > Hw
                gp = quant(PLANKS, 0.5 + grain - 0.25 * (((px) % 6.0) < 1.0))
                c[over] = gp[over]
        elif kind == 'planks':
            seam = (px % 7.0) < 1.0
            t = 0.55 + grain + 0.08 * np.sin(np.floor(px / 7.0) * 3.7)
            c = quant(self.wall_pal or PLANKS, t)
            c[seam] = np.array(PLANKS[1], np.float32)
        else:  # stone
            c = self.stone_tex(px, z, rng)
        # The stone base.
        sb = (z < base) & (kind != 'stone')
        c[sb] = self.stone_tex(px, z, rng)[sb]
        # Openings.
        for f, s0, kind_o, st in self.openings:
            if f != face:
                continue
            storey = Hw / self.storeys
            zb = base + st * storey
            if kind_o == 'door':
                ww, hh = 0.58, 34.0
                inside = (np.abs(s - s0) <= ww / 2) & (z >= base - 6) & (z < base - 6 + hh)
                frame_ = inside & ((np.abs(s - s0) > ww / 2 - 0.07) | (z > base - 6 + hh - 3))
                planks = quant(PLANKS, 0.42 + grain - 0.2 * ((((s - s0) * 32) % 6.0) < 1.0))
                c[inside] = planks[inside]
                rec = inside & ((z > base - 6 + hh - 7) | ((s - s0 < -ww / 2 + 0.12) if face == 'u' else (s - s0 > ww / 2 - 0.12)))
                c[rec] *= 0.62
                c[frame_] = quant(TIMBER, 0.4 + grain)[frame_]
                lintel = (np.abs(s - s0) <= ww / 2 + 0.04) & (np.abs(z - (base - 6 + hh + 0.5)) < 1.0)
                c[lintel] = quant(TIMBER, 0.75 + grain)[lintel]
                knob = (np.abs(s - (s0 + ww * 0.28)) < 0.035) & (np.abs(z - (base + 9)) < 1.5)
                c[knob] = np.array(METAL[3], np.float32)
            elif kind_o in ('gate', 'open', 'forge'):
                ww, hh = 1.3, 44.0
                inside = (np.abs(s - s0) <= ww / 2) & (z >= base - 8) & (z < base - 8 + hh)
                if kind_o == 'open':
                    c[inside] = quant(TIMBER, 0.05 + 0.05 * grain)[inside]
                elif kind_o == 'forge':
                    # the smithy's dark inside, lit orange from the hearth low on the far side
                    d = np.sqrt(((s - (s0 + ww * 0.25)) * 32 / 22.0) ** 2 + ((z - (base - 2)) / 18.0) ** 2)
                    glow_t = np.clip(1.0 - d, 0, 1)
                    dark = quant(TIMBER, 0.05 + 0.05 * grain)
                    hot = quant(GLOW, glow_t * 1.1 + grain)
                    c[inside] = np.where((glow_t > 0.08)[..., None], hot, dark)[inside]
                else:
                    planks = quant(PLANKS, 0.48 + grain - 0.25 * ((((s - s0) * 32) % 7.0) < 1.0))
                    c[inside] = planks[inside]
                    xb = inside & (np.abs(np.abs((s - s0) / ww * 2) - np.abs((z - (base - 8)) / hh * 2 - 1)) < 0.08)
                    c[xb] = quant(TIMBER, 0.5 + grain)[xb]
                frame_ = inside & ((np.abs(s - s0) > ww / 2 - 0.08) | (z > base - 8 + hh - 4))
                c[frame_] = quant(TIMBER, 0.45 + grain)[frame_]
            else:  # window
                ww, hh = 0.36, 18.0
                z0 = zb + 18
                inside = (np.abs(s - s0) <= ww / 2) & (z >= z0) & (z < z0 + hh)
                pane = quant(GLOW, 0.85 - 0.45 * ((z - z0) / hh) + grain) if self.glow else quant(GLASS, 0.4 + grain + 0.3 * ((z - z0) / hh))
                c[inside] = pane[inside]
                cross = inside & ((np.abs(s - s0) < 0.03) | (np.abs(z - (z0 + hh / 2)) < 1.0))
                c[cross] = quant(TIMBER, 0.45 + grain)[cross]
                # set into the wall: the lintel's and the near jamb's shadow inside the opening
                rec = inside & ((z > z0 + hh - 4) | ((s - s0 < -ww / 2 + 0.09) if face == 'u' else (s - s0 > ww / 2 - 0.09)))
                c[rec] *= 0.55
                fr = (np.abs(s - s0) <= ww / 2 + 0.07) & (z >= z0 - 2) & (z < z0 + hh + 2) & ~inside
                c[fr] = quant(TIMBER, 0.5 + grain)[fr]
                sill = (np.abs(s - s0) <= ww / 2 + 0.1) & (np.abs(z - (z0 - 2.5)) < 1.5)
                c[sill] = quant(PLANKS, 0.75 + grain)[sill]
                sill_top = (np.abs(s - s0) <= ww / 2 + 0.1) & (np.abs(z - (z0 - 1.2)) < 0.5)
                c[sill_top] = quant(PLANKS, 1.0 + grain)[sill_top]
                drop = (np.abs(s - s0) <= ww / 2 + 0.1) & (z >= z0 - 7.5) & (z < z0 - 4.0) & ~sh_mask(s, s0, ww, z, z0, hh)
                c[drop] *= 0.7
                # Shutters, open, beside the window.
                sh = ((np.abs(s - s0) > ww / 2 + 0.07) & (np.abs(s - s0) <= ww / 2 + 0.24)) & (z >= z0) & (z < z0 + hh)
                c[sh] = quant(PLANKS, 0.36 + grain - 0.15 * (((s * 32) % 4.0) < 1.0))[sh]
        # The roof's overhang shades the wall under it (light from the top left: a deeper band on the front face,
        # a narrow one under the gable's verge), and the wall darkens a little where it meets the stone base.
        if face == 'u':
            band = np.clip((z - (Hw - 15.0)) / 15.0, 0, 1)
        else:
            top = gable if gable is not None else Hw
            band = np.clip((z - (top - 8.0)) / 8.0, 0, 1)
        c *= (1.0 - 0.38 * band ** 0.7)[..., None]
        ao = np.clip(1 - np.abs(z - base) / 3.0, 0, 1)
        c *= (1.0 - 0.18 * ao)[..., None]
        return c

    def roof_tex(self, u, t, rng, side):
        """u along the ridge, t up the slope (cells from the eave line v = 0 toward the ridge)."""
        h, w = u.shape
        grain = np.random.default_rng(self.seed + (3 if side == 'a' else 4)).normal(0, 0.04, (h, w))
        slope_px = (t + self.o) * (32.0 + self.roof_h / (self.H / 2.0)) * 0.6
        upx = u * 32.0
        if self.roof == 'thatch':
            # Courses of straw laid in bundles: strands run down the slope, each course's lower edge ragged and shaded.
            colid = np.floor(upx / 2.0)
            jit = (np.sin(colid * 12.9898) * 43758.5453) % 1.0
            course = 9.0
            sp = slope_px + jit * 2.5
            row = np.floor(sp / course)
            ph = (sp % course) / course
            strand = ((np.sin(colid * 78.233 + row * 3.1) * 12345.678) % 1.0) - 0.5
            tt = 0.30 + 0.42 * ph + 0.16 * strand + grain
            tt = np.where(ph < 0.14, 0.12 + 0.1 * strand, tt)
            c = quant(self.roof_pal or THATCH, np.clip(tt, 0, 1))
        else:
            pal = self.roof_pal or (SHINGLE_RED if self.roof == 'shingle_red' else SHINGLE)
            row = np.floor(slope_px / 5.0)
            ph = (slope_px % 5.0) / 5.0
            off = (row % 2) * 4.0
            colw = 8.0
            gap = ((upx + off) % colw) < 1.0
            hsh = (np.sin(np.floor((upx + off) / colw) * 12.99 + row * 78.23) * 43758.5) % 1.0
            tt = 0.35 + 0.35 * ph + 0.12 * (hsh - 0.5) + grain
            tt = np.where(ph < 0.2, 0.12, tt)
            tt = np.where(gap & (ph >= 0.2), 0.18, tt)
            c = quant(pal, np.clip(tt, 0, 1))
        # The ridge cap.
        ridge = (self.H / 2.0 - t) < 0.06
        c[ridge] = c[ridge] * 0.7
        return c


# ---------------- strips ----------------

def cut_strips(img, W, H, ox, oy):
    """Cuts a rendered building into W + H - 1 strips, one per front-edge cell (from the left end), each pivoted at its
    cell's center (pivot from the strip's bottom left, Unity's convention). The front corner (0, 0, 0) is at (ox, oy)
    in image pixels (y down). Returns [(name, rect, pivot, cell)]."""
    w, h = img.size
    strips = []
    ks = list(range(-(H - 1), W))
    for n, k in enumerate(ks):
        cx = ox + k * 32
        x0 = 0 if n == 0 else int(round(cx - 16))
        x1 = w if n == len(ks) - 1 else int(round(cx + 16))
        cell = (k, 0) if k >= 0 else (0, -k)
        cyimg = oy - (abs(k) + 1) * 16  # the cell's center, image y (down)
        strips.append((f"s{n:02d}", (x0, 0, x1 - x0, h), (cx - x0, h - cyimg), cell))
    return strips


def lit(img, amount=1.22, add=10):
    a = np.asarray(img).astype(np.float32)
    rgb = np.clip(a[..., :3] * amount + add, 0, 255)
    return Image.fromarray(np.dstack([rgb, a[..., 3]]).astype(np.uint8), "RGBA")


def sh_mask(s, s0, ww, z, z0, hh):
    return ((np.abs(s - s0) > ww / 2 + 0.07) & (np.abs(s - s0) <= ww / 2 + 0.24)) & (z >= z0) & (z < z0 + hh)


# ---------------- signs and small things drawn on buildings ----------------

MUG = [
    "..FF.FFF.....",
    ".FFFFFFFF....",
    "FFFFFFFFFF...",
    ".BBBBBBBB....",
    ".BLLBBBBBHHH.",
    ".BLBBBBBB..HH",
    ".BLBBBBBB...H",
    ".BLBBBBBB...H",
    ".BLBBBBBB..HH",
    ".BLBBBBBBHHH.",
    ".BLBBBBBB....",
    ".BBBBBBBB....",
    "..BBBBBB.....",
]
SIGN_COLORS = {"F": hexc("#e6dcc2"), "B": hexc("#c58a35"), "L": hexc("#e0ac55"), "H": hexc("#a8702a")}


def hanging_sign(face_s, z, icon=MUG, colors=None):
    """A bracket from the right-front face (v = 0) at u = face_s, height z, sticking out toward the viewer (screen
    down-right), and a painted board hanging from it on two chains. The board lies in the bracket's plane, so it and
    its icon are sheared half a pixel down per pixel right, like the bracket."""
    def draw(cv, b):
        x, y = b.proj(face_s, -0.02, z)
        x, y = int(x), int(y)
        for i in range(30):
            cv.put(x + i, y + i // 2, TIMBER[4])
            cv.put(x + i, y + i // 2 + 1, TIMBER[2])
        for i in range(12):
            cv.put(x + 1 + i, y + 12 - i * 0.55, TIMBER[3])
        ax, ay = x + 5, y + 3
        bw, bh = 25, 21
        bx, by = ax + bw - 4, ay + (bw - 4) // 2
        for k in range(3):
            cv.put(ax, ay + k, METAL[3]); cv.put(bx, by + k, METAL[3])
        paint, rim = hexc("#2c3f2e"), hexc("#6b5333")
        top = ay + 3
        for i in range(bw):
            for j in range(bh):
                px, py = ax - 2 + i, top + j + i // 2
                edge = i in (0, bw - 1) or j in (0, bh - 1)
                cv.put(px, py, rim if edge else paint * (0.92 if (i * 3 + j) % 11 == 0 else 1.0))
        cv.put(ax - 2, top + bh, TIMBER[1])
        gw, gh = len(icon[0]), len(icon)
        ox, oy = ax - 2 + (bw - gw) // 2, top + (bh - gh) // 2
        for j, row in enumerate(icon):
            for i, ch in enumerate(row):
                if ch != ".":
                    cv.put(ox + i, oy + j + (ox + i - ax + 2) // 2, (colors or SIGN_COLORS)[ch])
    return draw


# ---------------- 3D props: points sampled on surfaces, z-buffered (depth u + v - z), cropped to fit ----------------

BURLAP = ramp("#2e2519", "#3f3322", "#54442c", "#6a5737", "#7f6942", "#947c4f", "#a88f5e")
LIGHT = np.array([-0.62, -0.28, 0.73], np.float32)
LIGHT /= np.linalg.norm(LIGHT)


class Prop3D:
    """Pixel units: one cell is 32 along u and v. Screen: x = u - v, y = -(u + v) / 2 - z (y up)."""

    def __init__(self):
        self.pts = []      # (u, v, z, r, g, b)
        self.shadow = []   # (u, v) ground points under the prop

    def add(self, u, v, z, rgb):
        u, v, z = (np.broadcast_to(np.asarray(a, np.float32), np.shape(u)).ravel() for a in (u, v, z))
        rgb = np.asarray(rgb, np.float32).reshape(-1, 3)
        if len(rgb) == 1:
            rgb = np.repeat(rgb, len(u), 0)
        self.pts.append(np.column_stack([u, v, z, rgb]))

    def box(self, u0, v0, z0, a, b, h, tex, step=0.34):
        """Visible faces of a box: u = u0 (normal -u, screen left, lit), v = v0 (normal -v, screen right, darker),
        top z = z0 + h. tex(face, s, t) -> rgb arrays, s along the face, t up (top: s along u, t along v)."""
        s, t = np.meshgrid(np.arange(0, b + 1e-3, step), np.arange(0, h + 1e-3, step))
        self.add(u0 + 0 * s, v0 + s, z0 + t, tex('l', s, t))
        s, t = np.meshgrid(np.arange(0, a + 1e-3, step), np.arange(0, h + 1e-3, step))
        self.add(u0 + s, v0 + 0 * s, z0 + t, tex('r', s, t))
        s, t = np.meshgrid(np.arange(0, a + 1e-3, step), np.arange(0, b + 1e-3, step))
        self.add(u0 + s, v0 + t, z0 + h + 0 * s, tex('t', s, t))

    def solid(self, pts_uvz, normals, base_rgb, ramp_=None, tex=None):
        """Points with normals: shade by the light (0.3 ambient), color from a ramp or a base color."""
        d = np.clip(normals @ LIGHT, 0, 1)
        t = 0.28 + 0.72 * d
        if tex is not None:
            t = t + tex
        if ramp_ is not None:
            pal = np.array(ramp_, np.float32)
            idx = np.clip(np.round(np.clip(t, 0, 1) * (len(pal) - 1)), 0, len(pal) - 1).astype(int)
            rgb = pal[idx]
        else:
            rgb = np.asarray(base_rgb, np.float32)[None] * t[:, None]
        self.add(pts_uvz[:, 0], pts_uvz[:, 1], pts_uvz[:, 2], rgb)

    def render(self, outline=True):
        P = np.concatenate(self.pts)
        P = P[P[:, 2] >= -0.3]   # nothing below the ground (roots, post feet)
        sx = P[:, 0] - P[:, 1]
        sy = -(P[:, 0] + P[:, 1]) / 2 - P[:, 2]
        shadow = np.array(self.shadow, np.float32).reshape(-1, 2)
        gx = shadow[:, 0] - shadow[:, 1]
        gy = -(shadow[:, 0] + shadow[:, 1]) / 2
        allx = np.concatenate([sx, gx]); ally = np.concatenate([sy, gy])
        x0, x1 = int(math.floor(allx.min())) - 2, int(math.ceil(allx.max())) + 2
        y0, y1 = int(math.floor(ally.min())) - 2, int(math.ceil(ally.max())) + 2
        w, h = x1 - x0 + 1, y1 - y0 + 1
        cv = Canvas(w, h)
        for x, y in zip(gx, gy):
            px, py = int(math.floor(x)) - x0, int(math.floor(y)) - y0
            if cv.a[py, px] < 0.4:
                cv.rgb[py, px] = SHADE
                cv.a[py, px] = 0.4
        depth = P[:, 0] + P[:, 1] - P[:, 2]
        order = np.argsort(-depth, kind="stable")
        ix = (np.floor(sx[order]).astype(int) - x0)
        iy = (np.floor(sy[order]).astype(int) - y0)
        cv.rgb[iy, ix] = P[order, 3:6]
        cv.a[iy, ix] = 1.0
        if outline:
            outline_soft(cv, col=hexc("#100b07"))
        # the ground point (0, 0, 0), measured from the bottom-left like the manifest's pivots
        return cv, (float(-x0), float(h + y0))

    def ground_disc(self, cu, cv, r, step=0.5):
        for u in np.arange(cu - r, cu + r, step):
            for v in np.arange(cv - r, cv + r, step):
                if (u - cu) ** 2 + (v - cv) ** 2 <= r * r:
                    self.shadow.append((u, v))

    def ground_shadow(self, u0, v0, a, b, step=0.5):
        for u in np.arange(u0, u0 + a, step):
            for v in np.arange(v0, v0 + b, step):
                self.shadow.append((u, v))


def plank_tex(pal, face_light, gap=5, frame=2.0, a=None, b=None, h=None, rng=None):
    """Crate boards: a darker frame along the face edges, horizontal boards with dark gaps, a little grain."""
    def tex(face, s, t):
        L = face_light[face]
        span_s = {'l': b, 'r': a, 't': a}[face]
        span_t = {'l': h, 'r': h, 't': b}[face]
        val = np.full(s.shape, L, np.float32)
        grain = 0.05 * np.sin(s * 1.7 + np.floor(t / gap) * 2.3) + 0.04 * np.sin(s * 5.1 + t * 0.7)
        val += grain
        seam = (np.mod(t, gap) < 0.9) if face != 't' else (np.mod(s, gap) < 0.9)
        val = np.where(seam, val - 0.22, val)
        fr = (s < frame) | (s > span_s - frame) | (t < frame) | (t > span_t - frame)
        val = np.where(fr, val - 0.08, val)
        if face != 't':
            val = np.where(t < 1.6, val - 0.12, val)  # the foot in its own shade (ambient occlusion)
        pal_ = np.array(pal, np.float32)
        idx = np.clip(np.round(np.clip(val, 0, 1) * (len(pal_) - 1)), 0, len(pal_) - 1).astype(int)
        return pal_[idx].reshape(-1, 3)
    return tex


def crate(p, u0, v0, z0, n, rng):
    p.box(u0, v0, z0, n, n, n, plank_tex(PLANKS, {'l': 0.66, 'r': 0.44, 't': 0.78}, gap=n / 3.0, a=n, b=n, h=n))


def crates_prop(seed):
    rng = np.random.default_rng(seed)
    p = Prop3D()
    off_u, off_v = -13, -8
    p.ground_shadow(off_u - 1, off_v - 1, 32, 18)
    crate(p, off_u + 0, off_v + 0, 0, 14, rng)
    crate(p, off_u + 15, off_v + 2, 0, 12, rng)
    crate(p, off_u + 1, off_v + 1, 14, 12, rng)
    return p.render()


def ellipsoid_pts(c, r, n=5200, rng=None, lump=None):
    """Points on an ellipsoid surface centered at c with semi-axes r, and the surface normals."""
    rng = rng or np.random.default_rng(0)
    phi = rng.uniform(0, 2 * math.pi, n)
    cz = rng.uniform(-1, 1, n)
    sq = np.sqrt(1 - cz * cz)
    d = np.column_stack([sq * np.cos(phi), sq * np.sin(phi), cz]).astype(np.float32)
    k = 1.0 if lump is None else lump(d)
    pts = c + d * np.asarray(r, np.float32) * (k[:, None] if lump is not None else 1.0)
    nrm = d / np.asarray(r, np.float32)
    nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
    return pts, nrm, d


def sack(p, u, v, z, length=15, rng=None, along_u=True):
    """A burlap sack lying down: a slumped body (flat bottom, fuller toward the closed end), a tied neck with a cord
    and a flared tuft at the open end."""
    rng = rng or np.random.default_rng(0)
    ra = (length / 2, 5.6, 4.6) if along_u else (5.6, length / 2, 4.6)

    def lump(d):
        ax = d[:, 0] if along_u else d[:, 1]
        return 1.0 - 0.18 * np.clip(ax, 0, 1) ** 2 + 0.05 * np.sin(d[:, 0] * 9 + d[:, 1] * 7)
    pts, nrm, d = ellipsoid_pts(np.array([u, v, z + 4.2], np.float32), ra, n=9000, rng=rng, lump=lump)
    keep = pts[:, 2] >= z + 0.5
    pts, nrm, d = pts[keep], nrm[keep], d[keep]
    weave = 0.05 * ((np.floor(pts[:, 0] * 1.4) + np.floor(pts[:, 2] * 1.4)) % 2) - 0.025
    seam = np.abs(d[:, 1] if along_u else d[:, 0]) < 0.06
    tex = weave - 0.12 * seam
    p.solid(pts, nrm, None, BURLAP, tex)
    # the neck: a short narrow throat, a cord, a tuft
    e = np.array([1, 0, 0] if along_u else [0, 1, 0], np.float32)
    base = np.array([u, v, z + 3.6], np.float32) + e * (ra[0] if along_u else ra[1]) * 0.86
    for i, (ln, rad, col) in enumerate(((2.2, 2.0, None), (0.9, 2.3, 'cord'), (2.4, 2.9, 'tuft'))):
        off = sum((2.2, 0.9, 2.4)[:i])
        m = 900
        ang = rng.uniform(0, 2 * math.pi, m)
        tt = rng.uniform(0, ln, m)
        flare = rad * (0.75 + 0.5 * tt / ln) if col == 'tuft' else rad
        side = np.array([0, 1, 0] if along_u else [1, 0, 0], np.float32)
        up = np.array([0, 0, 1], np.float32)
        pts2 = base + e * (off + tt)[:, None] + (np.cos(ang)[:, None] * side + np.sin(ang)[:, None] * up) * np.asarray(flare)[..., None] if col == 'tuft' else \
            base + e * (off + tt)[:, None] + (np.cos(ang)[:, None] * side + np.sin(ang)[:, None] * up) * rad
        n2 = np.cos(ang)[:, None] * side + np.sin(ang)[:, None] * up
        if col == 'cord':
            p.solid(pts2, n2, hexc("#3a2a18"), None, None)
        else:
            p.solid(pts2, n2, None, BURLAP, -0.05 if col is None else 0.03 * np.sin(ang * 9))


def wheel(p, uc, v, zc, r=11.0, spokes=8, thick=1.8):
    """A spoked wheel in the u-z plane at side v (the outer face toward -v)."""
    out = []
    for vv in np.arange(v, v + thick + 1e-3, 0.45):
        for rr in np.arange(r - 2.2, r + 1e-3, 0.35):
            ang = np.arange(0, 2 * math.pi, 0.35 / max(rr, 1))
            out.append(np.column_stack([uc + rr * np.cos(ang), np.full_like(ang, vv), zc + rr * np.sin(ang), np.cos(ang), np.sin(ang)]))
    rim = np.concatenate(out)
    shade = 0.5 + 0.25 * (-rim[:, 3] * 0.6 + rim[:, 4] * 0.8)
    face = rim[:, 1] <= v + 0.5
    shade = np.where(face, shade + 0.1, shade - 0.15)
    pal = np.array(TIMBER, np.float32)
    p.add(rim[:, 0], rim[:, 1], rim[:, 2], pal[np.clip(np.round(shade * (len(pal) - 1)), 0, len(pal) - 1).astype(int)])
    # iron tyre: the outermost ring darker grey
    ang = np.arange(0, 2 * math.pi, 0.03)
    for vv in np.arange(v, v + thick + 1e-3, 0.45):
        p.add(uc + r * np.cos(ang), np.full_like(ang, vv), zc + r * np.sin(ang), np.array(METAL[2], np.float32))
    for k in range(spokes):
        a = 2 * math.pi * k / spokes + 0.2
        rr = np.arange(1.5, r - 2.0, 0.3)
        for dv in (0.3, 0.9):
            p.add(uc + rr * math.cos(a), np.full_like(rr, v + dv), zc + rr * math.sin(a), np.array(TIMBER[3], np.float32))
    ang = np.arange(0, 2 * math.pi, 0.1)
    for rr in np.arange(0, 2.2, 0.3):
        p.add(uc + rr * np.cos(ang), np.full_like(ang, v - 0.6), zc + rr * np.sin(ang), np.array(METAL[3] if rr < 1.2 else TIMBER[2], np.float32))


def bar(p, a, b, w, col_light, col_dark, step=0.3):
    """A square beam from point a to point b (u, v, z), width w: its top lit, its sides darker."""
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
    n = int(np.linalg.norm(b - a) / step) + 1
    t = np.linspace(0, 1, n)[:, None]
    line = a + (b - a) * t
    for du in np.arange(0, w + 1e-3, step):
        for dz in np.arange(0, w + 1e-3, step):
            pts = line + np.array([0, du, dz], np.float32) if abs(b[0] - a[0]) > abs(b[1] - a[1]) else line + np.array([du, 0, dz], np.float32)
            col = col_light if dz >= w - step else col_dark
            p.add(pts[:, 0], pts[:, 1], pts[:, 2], np.array(col, np.float32))


def cart_prop(seed):
    """An open two-wheeled cart lying along u: a plank floor on the axle, low side boards, shafts resting on the
    ground toward -u, three burlap sacks in the bed."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    L, B, zf = 40.0, 22.0, 10.0
    off_u, off_v = -14.0, -11.0
    p.ground_shadow(off_u + 2, off_v - 1, L - 2, B + 2)
    p.ground_shadow(off_u - 22, off_v + 4, 22, 2)
    p.ground_shadow(off_u - 22, off_v + B - 6, 22, 2)
    wl = 10.0
    uc = off_u + L * 0.52
    wheel(p, uc, off_v + B + 0.6, wl, wl)          # far wheel
    board = plank_tex(PLANKS, {'l': 0.62, 'r': 0.42, 't': 0.58}, gap=4.0, frame=0.0, a=L, b=B, h=2)
    p.box(off_u, off_v, zf, L, B, 2, board)
    side_h = 5.0
    rail = lambda a_, b_: plank_tex(PLANKS, {'l': 0.66, 'r': 0.46, 't': 0.8}, gap=2.6, frame=0.0, a=a_, b=b_, h=side_h)
    p.box(off_u, off_v + B - 1.6, zf + 2, L, 1.6, side_h, rail(L, 1.6))          # far side
    p.box(off_u + L - 1.6, off_v, zf + 2, 1.6, B, side_h, rail(1.6, B))          # back board
    # cargo before the near boards so the z-buffer sorts it
    sack(p, off_u + 12, off_v + 13, zf + 2, 15, rng, along_u=True)
    sack(p, off_u + 27, off_v + 12, zf + 2, 14, np.random.default_rng(seed + 1), along_u=False)
    sack(p, off_u + 14, off_v + 6.5, zf + 2.5, 14, np.random.default_rng(seed + 2), along_u=True)
    p.box(off_u, off_v, zf + 2, 1.6, B, side_h, rail(1.6, B))                    # front board
    p.box(off_u, off_v, zf + 2, L, 1.6, side_h, rail(L, 1.6))                    # near side
    # the axle under the floor and the shafts down to the ground
    bar(p, (uc, off_v - 1, wl - 1), (uc, off_v + B + 1, wl - 1), 1.5, TIMBER[3], TIMBER[1])
    for sv in (off_v + 3, off_v + B - 5):
        bar(p, (off_u + 6, sv, zf - 0.5), (off_u - 24, sv, 1.0), 1.6, TIMBER[5], TIMBER[2])
    wheel(p, uc, off_v - 2.4, wl, wl)              # near wheel
    return p.render()


def cylinder(p, cu, cv, z0, h, radius, ramp_, tex=None, inward=False, step=0.3, rng=None):
    """A vertical surface of revolution: radius(z) gives the profile; tex(theta, z) adds to the shade."""
    zs = np.arange(0, h + 1e-3, step)
    pts, nrm, extra = [], [], []
    for z in zs:
        r = radius(z)
        dr = (radius(min(h, z + 0.2)) - radius(max(0, z - 0.2))) / 0.4
        n = max(12, int(2 * math.pi * r / step))
        th = np.linspace(0, 2 * math.pi, n, endpoint=False)
        c, s = np.cos(th), np.sin(th)
        pts.append(np.column_stack([cu + r * c, cv + r * s, np.full(n, z0 + z)]))
        nn = np.column_stack([c, s, np.full(n, -dr)])
        if inward:
            nn = -nn
        nrm.append(nn)
        extra.append(np.column_stack([th, np.full(n, z)]))
    pts, nrm, extra = np.concatenate(pts), np.concatenate(nrm), np.concatenate(extra)
    nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
    t = tex(extra[:, 0], extra[:, 1]) if tex else None
    p.solid(pts.astype(np.float32), nrm.astype(np.float32), None, ramp_, t)


def disc(p, cu, cv, z, r_out, ramp_, tex=None, r_in=0.0, step=0.3, shade=0.0):
    rs = np.arange(r_in, r_out + 1e-3, step)
    pts, extra = [], []
    for r in rs:
        n = max(8, int(2 * math.pi * r / step))
        th = np.linspace(0, 2 * math.pi, n, endpoint=False)
        pts.append(np.column_stack([cu + r * np.cos(th), cv + r * np.sin(th), np.full(n, z)]))
        extra.append(np.column_stack([th, np.full(n, r)]))
    pts, extra = np.concatenate(pts), np.concatenate(extra)
    nrm = np.tile(np.array([[0, 0, 1]], np.float32), (len(pts), 1))
    t = (tex(extra[:, 0], extra[:, 1], pts) if tex else 0) + shade
    p.solid(pts.astype(np.float32), nrm, None, ramp_, t)


def barrel3d(p, cu, cv, seed, R=6.2, h=17.0):
    rng = np.random.default_rng(seed)
    staves = 14
    jitter = rng.uniform(-0.06, 0.06, staves)
    turn = rng.uniform(0, 2 * math.pi)
    prof = lambda z: R * (1.0 + 0.13 * math.sin(math.pi * z / h))

    def wood(th, z):
        k = np.floor(((th + turn) % (2 * math.pi)) / (2 * math.pi) * staves).astype(int)
        f = ((th + turn) % (2 * math.pi)) / (2 * math.pi) * staves - k
        t = jitter[k] + 0.03 * np.sin(z * 2.3 + k * 1.7)
        t = np.where(f < 0.09, t - 0.2, t)                 # the gap between staves
        t = np.where((z < 1.0) | (z > h - 1.0), t - 0.1, t)
        return t
    cylinder(p, cu, cv, 0, h, prof, PLANKS, wood)
    for hz in (2.6, 5.4, h - 5.4, h - 2.6):
        prof2 = lambda z, hz=hz: prof(hz + z) + 0.35
        cylinder(p, cu, cv, hz, 1.1, prof2, METAL, lambda th, z: 0.08)
    # the lid, set a little below the rim, its boards along u
    lid = lambda th, r, pts: np.where(np.mod(pts[:, 0] - cu + 20, 3.2) < 0.55, -0.22, 0.0) + np.where(r > prof(h) - 1.3, -0.12, 0)
    disc(p, cu, cv, h - 0.6, prof(h) - 0.4, PLANKS, lid, shade=-0.08)
    cylinder(p, cu, cv, h - 0.6, 0.7, lambda z: prof(h) - 0.2, PLANKS, lambda th, z: 0.05)


def barrels_prop(seed, n=3):
    p = Prop3D()
    spots = [(-7.0, 5.0), (6.0, -5.0), (-4.0, -8.0)][:n]
    for (u, v) in spots:
        p.ground_disc(u + 2.0, v + 0.5, 8.6)
    for i, (u, v) in enumerate(spots):
        barrel3d(p, u, v, seed + i)
    return p.render()


def well_prop(seed):
    """A round stone well: courses of dressed stones with mortar, a capped rim, dark water inside, two posts with a
    beam and a windlass rope to a bucket, and a small two-sided shingle roof (ridge along v)."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    Ro, Ri, H = 18.0, 13.0, 15.0
    p.ground_disc(3.0, 0.5, 21.0)
    rows = 3
    row_h = H / rows
    per_row = 19
    rng.uniform(0, 1, 64)   # unused, drawn so the values after it stay the approved well's
    tone = rng.uniform(-0.12, 0.12, (rows + 1, per_row))

    def stones(th, z):
        r_ = np.clip((z / row_h).astype(int), 0, rows - 1)
        a = (th / (2 * math.pi) * per_row + 0.5 * (r_ % 2)) % per_row
        k = a.astype(int) % per_row
        fa, fz = a - np.floor(a), z / row_h - r_
        t = tone[r_, k] + 0.06 * np.sin(th * 31 + z * 3.1)
        edge = np.minimum(np.minimum(fa, 1 - fa) * (2 * math.pi * Ro / per_row), np.minimum(fz, 1 - fz) * row_h)
        t = np.where(edge < 0.7, -0.38, np.where(edge < 1.5, t - 0.1, t + 0.04))
        return t
    cylinder(p, 0, 0, 0, H, lambda z: Ro, STONE, stones)
    # inner wall (seen only on the far side) and the water
    cylinder(p, 0, 0, 3.0, H - 3.0, lambda z: Ri, STONE, lambda th, z: -0.35 + 0.05 * np.sin(th * 20), inward=True)
    disc(p, 0, 0, 3.6, Ri, GLASS, lambda th, r, pts: np.where((pts[:, 0] + 3) ** 2 + (pts[:, 1] + 2) ** 2 < 5, 0.5, 0.0) - 0.15)
    # cap stones on the rim
    cap = lambda th, r, pts: np.where((th / (2 * math.pi) * 18) % 1 < 0.08, -0.35, 0.05 * np.sin(th * 18 * 3)) + 0.08
    disc(p, 0, 0, H, Ro + 0.6, STONE, cap, r_in=Ri - 0.3)
    cylinder(p, 0, 0, H - 1.6, 1.6, lambda z: Ro + 0.6, STONE, lambda th, z: np.where((th / (2 * math.pi) * 18) % 1 < 0.08, -0.35, -0.02))
    # posts on the u axis ends, a beam along u with a windlass drum, a rope and a bucket
    post = plank_tex(TIMBER, {'l': 0.8, 'r': 0.5, 't': 0.9}, gap=99, frame=0.0, a=2.6, b=2.6, h=40)
    top = 56.0
    for pu in (-Ro + 0.5, Ro - 3.1):
        p.box(pu, -1.3, H - 1.0, 2.6, 2.6, top - H + 1.0, post)
    beam = plank_tex(TIMBER, {'l': 0.8, 'r': 0.55, 't': 0.9}, gap=99, frame=0.0, a=2 * Ro, b=2.0, h=2.0)
    p.box(-Ro + 0.5, -1.0, top - 9.0, 2 * Ro - 1.0, 2.0, 2.0, beam)
    drum = np.linspace(-6, 6, 60)
    for dz in np.arange(-2.2, 2.3, 0.3):
        for dv in np.arange(-2.2, 2.3, 0.3):
            if dz * dz + dv * dv <= 5.0:
                nn = np.array([0, dv, dz], np.float32) / max(1e-3, math.hypot(dv, dz))
                shade_ = 0.35 + 0.6 * max(0.0, float(nn @ LIGHT)) + 0.1 * (abs(dz - 1.2) < 0.4)
                p.add(drum, np.full_like(drum, dv), np.full_like(drum, top - 11.5 + dz), np.array(PLANKS[int(np.clip(round(shade_ * 6), 0, 6))], np.float32))
    rope = np.arange(H + 9.0, top - 13.5, 0.3)
    p.add(np.full_like(rope, 0.5), np.full_like(rope, -1.8), rope, np.array(hexc("#7a6a4a"), np.float32))
    cylinder(p, 0.5, -1.8, H + 4.0, 5.0, lambda z: 2.6 + 0.3 * z / 5.0, PLANKS, lambda th, z: np.where(np.abs(z - 3.5) < 0.5, -0.3, 0.05))
    # the roof: ridge along u over the posts, slopes down toward -v and +v
    ridge, slope, half_w = top + 6.0, 0.62, 14.0
    for side in (-1, 1):
        us = np.arange(-Ro - 3.5, Ro + 3.5, 0.3)
        ws = np.arange(0, half_w, 0.3)
        U, Wd = np.meshgrid(us, ws)
        V = side * Wd
        Z = ridge - Wd * slope
        nrm = np.array([0, side * slope, 1], np.float32)
        nrm /= np.linalg.norm(nrm)
        course = np.floor(Wd / 2.4)
        sh = np.where((Wd % 2.4) < 0.5, -0.3, 0.0) + np.where(((U + course * 1.7) % 3.4) < 0.45, -0.18, 0.0) \
            + 0.06 * np.sin(U * 2.1 + course * 5.3)
        P = np.column_stack([U.ravel(), V.ravel(), Z.ravel()]).astype(np.float32)
        p.solid(P, np.tile(nrm, (len(P), 1)), None, SHINGLE, sh.ravel())
        # the roof's thickness at the eave
        ue = np.arange(-Ro - 3.5, Ro + 3.5, 0.3)
        for dz in np.arange(0, 1.6, 0.3):
            p.add(ue, np.full_like(ue, side * half_w), np.full_like(ue, ridge - half_w * slope - dz), np.array(SHINGLE[1], np.float32))
    # the gable boards at the near end (u = -Ro - 3.5... the posts' end), a plank triangle under the roof
    for g in (-Ro + 0.5,):
        for zz in np.arange(top - 7.0, ridge, 0.3):
            w_ = (ridge - zz) / slope
            vv = np.arange(-w_, w_, 0.3)
            col = np.array(TIMBER[4] if int((vv.size and 0) + zz * 1.0) % 3 else TIMBER[3], np.float32)
            p.add(np.full_like(vv, g), vv, np.full_like(vv, zz), col)
    return p.render()


# ---------------- ground: cobbles ----------------

# ---------------- 3D field props (redrawn field set: same names, canvas sizes and pivots) ----------------

WOOD = ramp("#1f150d", "#2f2114", "#40301d", "#523e27", "#665033", "#7c6340", "#93794f")
BARK = ramp("#17140f", "#241f19", "#332c24", "#433a30", "#554a3d", "#6a5d4c")
RINGS = ramp("#4e3f2a", "#6e5a3b", "#86704b", "#9a8158", "#a48b60")
LEAF = ramp("#1c2a14", "#26381a", "#314820", "#3d5a27", "#4b6d2f", "#5c8038", "#6f9443")


def frame_axes(a, b):
    d = b - a
    ln = float(np.linalg.norm(d))
    d = d / ln
    up = np.array([0, 0, 1], np.float32)
    side = np.cross(d, up)
    if np.linalg.norm(side) < 1e-3:
        side = np.array([0, 1, 0], np.float32)
    side /= np.linalg.norm(side)
    up2 = np.cross(side, d)
    return d, side, up2, ln


def beam(p, a, b, w, h, pal, grain=0.05, step=0.3, seed=0, light=0.0):
    """A squared timber from a to b, w wide (horizontal) and h tall, shaded by its faces' normals; grain along it."""
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
    d, side, up2, ln = frame_axes(a, b)
    rng = np.random.default_rng(seed)
    ph = rng.uniform(0, 6)
    ts = np.arange(0, ln + 1e-3, step)
    for nrm, ax, half, other, ohalf in ((side, side, w / 2, up2, h / 2), (-side, side, -w / 2, up2, h / 2),
                                        (up2, up2, h / 2, side, w / 2), (-up2, up2, -h / 2, side, w / 2)):
        ss = np.arange(-ohalf, ohalf + 1e-3, step)
        T, S = np.meshgrid(ts, ss)
        P = a + T.ravel()[:, None] * d + half * ax + S.ravel()[:, None] * other
        tex = grain * np.sin(T.ravel() * 0.9 + S.ravel() * 4.0 + ph) + light
        tex = tex - 0.12 * (np.abs(S.ravel()) > ohalf - 0.45)
        p.solid(P.astype(np.float32), np.tile(nrm, (len(P), 1)).astype(np.float32), None, pal, tex)
    for end, nrm in ((a, -d), (b, d)):
        ss = np.arange(-w / 2, w / 2 + 1e-3, step)
        qq = np.arange(-h / 2, h / 2 + 1e-3, step)
        S, Q = np.meshgrid(ss, qq)
        P = end + S.ravel()[:, None] * side + Q.ravel()[:, None] * up2
        p.solid(P.astype(np.float32), np.tile(nrm, (len(P), 1)).astype(np.float32), None, pal, 0.1 + light)


def rod(p, a, b, r, pal, tex=None, cap=None, step=0.3, rfun=None):
    """A round log from a to b with radius r (or rfun(t) for t in 0..1); tex(theta, t_len) adds to the shade;
    cap(theta, rr) colors the end at a (rings)."""
    a, b = np.asarray(a, np.float32), np.asarray(b, np.float32)
    d, side, up2, ln = frame_axes(a, b)
    ts = np.arange(0, ln + 1e-3, step)
    pts, nrm, ex = [], [], []
    for t in ts:
        rr = rfun(t / ln) if rfun else r
        n = max(10, int(2 * math.pi * rr / step))
        th = np.linspace(0, 2 * math.pi, n, endpoint=False)
        off = np.cos(th)[:, None] * side + np.sin(th)[:, None] * up2
        pts.append(a + t * d + rr * off)
        nrm.append(off)
        ex.append(np.column_stack([th, np.full(n, t)]))
    pts, nrm, ex = np.concatenate(pts), np.concatenate(nrm), np.concatenate(ex)
    tt = tex(ex[:, 0], ex[:, 1]) if tex else None
    p.solid(pts.astype(np.float32), nrm.astype(np.float32), None, pal, tt)
    if cap is not None:
        r0 = rfun(0) if rfun else r
        for end, sgn in ((a, -1),):
            for rr in np.arange(0, r0 + 1e-3, step):
                n = max(6, int(2 * math.pi * max(rr, 0.3) / step))
                th = np.linspace(0, 2 * math.pi, n, endpoint=False)
                P = end + rr * (np.cos(th)[:, None] * side + np.sin(th)[:, None] * up2)
                p.add(P[:, 0], P[:, 1], P[:, 2], cap(th, rr, r0))


def fit(cv_pivot, w, h, foot=16):
    """Place a Prop3D render into a w x h canvas with its ground point at (w / 2, foot) from the bottom, as the
    field set's props are imported."""
    cv, (px, py) = cv_pivot
    out = Canvas(w, h)
    dx = int(round(w / 2 - px))
    dy = int(round((h - foot) - (cv.h - py)))
    for y in range(cv.h):
        ty = y + dy
        if not 0 <= ty < h:
            if cv.a[y].any():
                print(f"warning: prop cut at row {y}")
            continue
        for x in range(cv.w):
            tx = x + dx
            if 0 <= tx < w and cv.a[y, x] > 0:
                out.rgb[ty, tx] = cv.rgb[y, x]
                out.a[ty, tx] = cv.a[y, x]
            elif cv.a[y, x] > 0:
                print("warning: prop cut at column", x)
    return out


def post3d(p, u, v, height, lean=(0.0, 0.0), seed=0, snapped=False):
    top = np.array([u + lean[0], v + lean[1], height], np.float32)
    beam(p, (u, v, -0.5), top, 3.0, 3.0, WOOD, grain=0.07, seed=seed, light=0.05)
    if snapped:  # jagged splinters on the top
        for k, (du, dv, dz) in enumerate(((-0.8, -0.6, 2.2), (0.6, 0.4, 1.3), (0.1, -0.9, 3.0))):
            beam(p, top + np.array([du, dv, 0], np.float32), top + np.array([du * 0.6, dv * 0.6, dz], np.float32), 0.9, 0.9, WOOD, seed=seed + k)


def fence_prop(direction, variant="whole", seed=0):
    """A rail fence through the cell along u (x, '/') or v (y, '\\'): posts at the ends and the middle, two rails."""
    sw = (lambda u, v: (u, v)) if direction == "x" else (lambda u, v: (v, u))
    P = lambda u, v, z: (*sw(u, v), z)
    p = Prop3D()
    if variant != "post":
        for t in np.arange(-16, 16, 0.5):
            for s in np.arange(-0.5, 3.0, 0.5):
                p.shadow.append(sw(t + 1.0, s))
    rail = lambda u0, u1, z, sd, droop=0.0: beam(p, P(u0, -2.4, z), P(u1, -2.4, z - droop), 2.6, 1.6, WOOD, seed=sd, light=0.08)
    if variant == "whole":
        for k, u in enumerate((-16.0, 0.0, 16.0)):
            post3d(p, *sw(u, 0.0), 22 + (2 if u == 0 else 0), seed=seed + k)
        rail(-17.5, 17.5, 16.5, seed + 5, 0.4)
        rail(-17.5, 17.5, 8.5, seed + 6, 0.2)
    elif variant == "broken":
        post3d(p, *sw(16.0, 0.0), 22, seed=seed)
        post3d(p, *sw(0.0, 0.0), 18, lean=sw(-2.5, 0.0), seed=seed + 1)
        post3d(p, *sw(-16.0, 0.0), 10, seed=seed + 2, snapped=True)
        rail(-1.0, 17.5, 16.0, seed + 5)
        rail(-1.0, 17.5, 8.5, seed + 6)
        beam(p, P(-1.0, -2.4, 8.0), P(-17.0, -3.4, 0.8), 2.6, 1.6, WOOD, seed=seed + 7, light=0.05)   # dropped half
    else:  # one leaning post with a rail stub, a rail fallen in the grass
        for t in np.arange(-2, 8, 0.5):
            for s in np.arange(-1.5, 2.5, 0.5):
                p.shadow.append(sw(t, s))
        post3d(p, *sw(0.0, 0.0), 22, lean=sw(1.8, 0.0), seed=seed)
        rail(0.5, 4.5, 16.0, seed + 5)
        beam(p, P(-20.0, -6.0, 0.8), P(-4.0, -9.0, 0.8), 2.6, 1.6, WOOD, seed=seed + 7, light=0.05)
    return p


def fence3d(direction, variant="whole", seed=0):
    return fit(fence_prop(direction, variant, seed).render(), 64, 72)


def log3d(seed):
    """A felled trunk lying along u (lower-left to upper-right), its sawn end toward the viewer, a twig on top."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    a, b = np.array([-28.0, 2.0, 7.0], np.float32), np.array([22.0, -2.0, 6.4], np.float32)
    for t in np.linspace(0, 1, 120):
        c = a + (b - a) * t
        for s in np.arange(-7, 9, 0.5):
            p.shadow.append((c[0] + 3.0, c[1] + s))
    ph = rng.uniform(0, 6, 3)
    bark = lambda th, t: 0.06 * np.sin(th * 11 + np.sin(t * 0.4 + ph[0]) * 2) - 0.2 * (np.sin(th * 11 + np.sin(t * 0.4 + ph[0]) * 2) > 0.8) \
        + 0.05 * np.sin(t * 2.3 + th * 3 + ph[1]) - 0.06
    rings = lambda th, rr, r0: np.array(RINGS[0] if rr > r0 - 0.9 else RINGS[[4, 3, 4, 2, 3, 1][min(5, int(rr / r0 * 6))]], np.float32)[None].repeat(len(th), 0)
    rod(p, a, b, 7.0, BARK, bark, rings, rfun=lambda t: 7.0 - 0.8 * t)
    # a stub of a cut branch and a twig with two leaves
    rod(p, (2.0, -3.0, 11.0), (5.0, -7.5, 16.0), 1.5, BARK, lambda th, t: 0.0, rings)
    rod(p, (-8.0, 1.0, 12.5), (-2.0, 4.0, 21.0), 0.6, BARK)
    for (cu, cv_, cz) in ((-2.4, 4.2, 21.5), (-0.6, 2.8, 20.2)):
        pts, nrm, _ = ellipsoid_pts(np.array([cu, cv_, cz], np.float32), (2.2, 1.6, 1.1), n=500, rng=rng)
        p.solid(pts, nrm, None, LEAF, 0.05)
    return fit(p.render(), 88, 60)


def stump3d(seed):
    rng = np.random.default_rng(seed)
    p = Prop3D()
    p.ground_disc(3.0, 0.5, 13.0)
    R, H = 9.0, 13.0
    ph = rng.uniform(0, 6, 2)
    prof = lambda z: R * (1.0 + 0.25 * max(0.0, 1 - z / 4.0) ** 2)
    bark = lambda th, z: 0.07 * np.sin(th * 13 + np.sin(z * 0.5 + ph[0]) * 1.5) - 0.22 * (np.sin(th * 13 + np.sin(z * 0.5 + ph[0])) > 0.75) - 0.05
    cylinder(p, 0, 0, 0, H, prof, BARK, bark)
    # sawn top with rings, its edge a little ragged
    for rr in np.arange(0, R + 0.3, 0.3):
        n = max(6, int(2 * math.pi * max(rr, 0.3) / 0.3))
        th = np.linspace(0, 2 * math.pi, n, endpoint=False)
        ring = RINGS[0] if rr > R - 1.0 else RINGS[[4, 3, 4, 2, 3, 2, 1][min(6, int(rr / R * 7))]]
        p.add(rr * np.cos(th), rr * np.sin(th), np.full(n, H) + 0.4 * np.sin(th * 7 + ph[1]) * (rr > R - 1.5), np.array(ring, np.float32))
    # roots running into the ground
    for ang, ln in ((2.4, 9.0), (3.6, 8.0), (5.4, 7.0), (0.6, 6.0)):
        c, s = math.cos(ang), math.sin(ang)
        rod(p, (c * (R - 1), s * (R - 1), 3.5), (c * (R + ln), s * (R + ln), -1.2), 2.0, BARK, bark, rfun=lambda t: 2.2 - 1.2 * t)
    return fit(p.render(), 64, 64)


def garden3d(seed):
    """A vegetable bed filling the cell: a raised tilled bed with two furrows and six cabbage heads (decor)."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    us = np.arange(-14.5, 14.5, 0.3)
    vs = np.arange(-14.5, 14.5, 0.3)
    U, V = np.meshgrid(us, vs)
    ridge = np.cos((V + 14.5) / 29.0 * 3 * 2 * math.pi) * 0.5 + 0.5          # three ridges along u
    Z = 1.2 + 1.6 * ridge + 0.25 * np.sin(U * 1.7 + V * 2.9)
    slope = np.gradient(Z, axis=0) / 0.3
    nrm = np.stack([np.zeros_like(Z), -slope, np.ones_like(Z)], -1).reshape(-1, 3)
    nrm /= np.linalg.norm(nrm, axis=1, keepdims=True)
    P = np.column_stack([U.ravel(), V.ravel(), Z.ravel()])
    clods = 0.08 * (rng.random(len(P)) > 0.85) - 0.04 * (rng.random(len(P)) > 0.9)
    p.solid(P.astype(np.float32), nrm.astype(np.float32), None, SOIL, clods + 0.05)
    # the bed's low sides
    for t in np.arange(-14.5, 14.5, 0.3):
        for z in np.arange(0, 1.3, 0.3):
            p.add(np.array([-14.5]), np.array([t]), np.array([z]), np.array(SOIL[1], np.float32))
            p.add(np.array([t]), np.array([-14.5]), np.array([z]), np.array(SOIL[0], np.float32))
    for v in (-9.7, 0.0, 9.7):
        for u in (-8.5, 0.5, 9.5):
            if rng.random() < 0.1:
                continue
            cu, cv_ = u + rng.normal(0, 0.6), v + rng.normal(0, 0.6)
            r = 3.3 + rng.random() * 0.7
            # outer leaves: a flat rosette; the head: a ball with veins
            pts, nrm2, d = ellipsoid_pts(np.array([cu, cv_, 3.6], np.float32), (r + 1.9, r + 1.9, 1.3), n=1400, rng=rng)
            keep = pts[:, 2] > 3.0
            ang = np.arctan2(d[keep, 1], d[keep, 0])
            p.solid(pts[keep], nrm2[keep], None, CABBAGE, -0.12 + 0.12 * np.cos(ang * 5) - 0.1 * (np.cos(ang * 5) < -0.8))
            pts, nrm2, d = ellipsoid_pts(np.array([cu, cv_, 3.6 + r * 0.55], np.float32), (r, r, r * 0.85), n=1600, rng=rng)
            vein = np.sin(np.arctan2(d[:, 1], d[:, 0]) * 4 + d[:, 2] * 3)
            p.solid(pts, nrm2, None, CABBAGE, 0.1 - 0.16 * (vein > 0.85))
    return fit(p.render(outline=False), 64, 48)


def cobble_field(seed):
    """Lattice-periodic cobbles: a Voronoi of stones whose seeds repeat on the iso lattice."""
    rng = np.random.default_rng(seed)
    n = 18
    seeds = []
    for i in range(n):
        seeds.append((rng.uniform(0, TW), rng.uniform(0, TH), rng.uniform(0.32, 0.68)))
    pts = []
    for (sx, sy, t) in seeds:
        for a in range(-2, 3):
            for b in range(-2, 3):
                pts.append((sx + a * LATTICE[0][0] + b * LATTICE[1][0], sy + a * LATTICE[0][1] + b * LATTICE[1][1], t))
    P = np.array([(p[0], p[1]) for p in pts], np.float32)
    T = np.array([p[2] for p in pts], np.float32)
    out = np.zeros((TH, TW, 3), np.float32)
    grain = np.random.default_rng(seed + 1).normal(0, 0.04, (TH, TW // 2))
    for y in range(TH):
        for x in range(TW):
            # Stones look flattened by the iso view: measure with y doubled.
            d = (P[:, 0] - x) ** 2 + ((P[:, 1] - y) * 1.9) ** 2
            o = np.argsort(d)[:2]
            d1, d2 = math.sqrt(d[o[0]]), math.sqrt(d[o[1]])
            gap = d2 - d1
            k = x // (TW // 2)
            g = grain[(y - (TH // 2) * k) % TH, x % (TW // 2)]
            if gap < 1.6:
                out[y, x] = pick(MORTAR, 0.5 + g)
            else:
                px, py = P[o[0]]
                # light from the top left: brighter on the stone's upper-left side
                lx = (x - px) / 5.0
                ly = (y - py) * 1.9 / 5.0
                t = T[o[0]] + 0.22 * (-lx - ly) * 0.5 + g - (0.15 if gap < 3.0 else 0)
                out[y, x] = pick(COBBLE, float(np.clip(t, 0, 1)))
    return out


def num(v):
    """A whole number as an int, else a float rounded to 2 places (the manifest stays clean for the importer)."""
    return int(round(v)) if abs(v - round(v)) < 1e-6 else round(float(v), 2)


def cropped(building):
    """(picture, footprint, front corner) of a house: cropped to its drawing, with whole cells' room below the front corner,
    so every strip's pivot stays inside its image."""
    full = building.render().image()
    size = (building.H, building.W) if building.mirror else (building.W, building.H)
    front_x = (full.width - building.ox) if building.mirror else building.ox
    x0, y0, x1, y1 = full.getbbox()
    return full.crop((x0, y0, x1, max(y1, int(building.oy) + 2))), size, (front_x - x0, building.oy - y0)


def building_entry(kind, sheet, img, size, front):
    """A building in a manifest, cut into strips, one per front-edge cell."""
    strips = [{"name": name, "rect": list(rect), "pivot": [num(pivot[0]), num(pivot[1])], "cell": list(cell)}
              for name, rect, pivot, cell in cut_strips(img, *size, *front)]
    return {"footprint": list(size), "kind": kind, "sheet": sheet, "w": img.width, "h": img.height,
            "front_corner": [num(front[0]), num(img.height - front[1])], "strips": strips}


# ---------------- the written set ----------------

class Village:
    """Writes the set's sprites under the art root and collects their manifest (pivots from the bottom left)."""

    def __init__(self, art_root):
        self.root = art_root
        self.manifest = {"field": {}, "version": 1, "cell": [64, 32], "foot": FOOT, "buildings": {}, "objects": {},
                         "ground": {}, "notes": NOTES}

    def add_building(self, building, kind):
        self.add_strips(building.key, kind, *cropped(building))

    def add_strips(self, key, kind, img, size, front):
        """A building's sheet: its strips, one per front-edge cell, and for a kind the player clicks its lit copy."""
        has_hover = kind != "None"
        shift = img.width + GUTTER
        sheet = Image.new("RGBA", (shift + img.width if has_hover else img.width, img.height))
        sheet.paste(img, (0, 0))
        if has_hover:
            sheet.paste(lit(img), (shift, 0))
        self.save(sheet, f"Village/Buildings/{key}.png")
        entry = building_entry(kind, f"Buildings/{key}.png", img, size, front)
        if has_hover:
            for strip in entry["strips"]:
                x, _, width, height = strip["rect"]
                strip["hover_rect"] = [x + shift, 0, width, height]
        self.manifest["buildings"][key] = entry

    def add_sprite(self, group, name, sprite, pivot, layer=None):
        img = sprite.image() if isinstance(sprite, Canvas) else sprite
        path = f"{FOLDERS[group]}/{name}.png"
        self.save(img, path)
        entry = {"file": os.path.relpath(path, "Village").replace(os.sep, "/"), "w": img.width, "h": img.height,
                 "pivot": [num(pivot[0]), num(pivot[1])]}
        if layer:
            entry["layer"] = layer
        self.manifest[group][name] = entry

    def save(self, img, path):
        path = f"{self.root}/{path}"
        os.makedirs(os.path.dirname(path), exist_ok=True)
        img.save(path)

    def save_manifest(self):
        with open(f"{self.root}/Village/village.manifest.json", "w", newline="\n") as f:
            json.dump(self.manifest, f, indent=1)


# ---------------- the buildings ----------------

def tavern():
    b = Building("tavern", 5, 4, 84, 'frame', 'shingle_red', 62, storeys=2, seed=11,
                 openings=[('u', 0.8, 'window', 0), ('u', 1.9, 'door', 0), ('u', 4.2, 'window', 0),
                           ('u', 0.8, 'window', 1), ('u', 2.1, 'window', 1), ('u', 3.4, 'window', 1), ('u', 4.4, 'window', 1),
                           ('v', 1.1, 'window', 0), ('v', 2.9, 'window', 0), ('v', 2.0, 'window', 1)],
                 chimney=(3.6, 0.9, 84 + 70))
    b.glow = True
    b.extras.append(hanging_sign(2.5, 52))
    return b


def house_small():
    return Building("house_a", 3, 3, 46, 'logs', 'thatch', 46, seed=21,
                    openings=[('u', 1.5, 'door', 0), ('v', 1.5, 'window', 0), ('u', 2.45, 'window', 0)],
                    chimney=(2.1, 0.7, 46 + 50))


# ---------------- sign icons ----------------

SACK = [
    "....TT.T.....",
    ".....TT......",
    "....SCCS.....",
    "....SSSS.....",
    "...SsSSSS....",
    "..SsSSSSSS...",
    ".SsSSSSSSSS..",
    ".SsSSSSSSSS..",
    ".SsSSSSSSSS..",
    ".SSSSSSSSSS..",
    "..SSSSSSSS...",
]
SACK_COLORS = {"S": hexc("#c9a66b"), "s": hexc("#e6cf9a"), "T": hexc("#e6cf9a"), "C": hexc("#5a3a1a")}
CRATE = [
    ".....TT.....",
    "...TTttTT...",
    ".TTttTTttTT.",
    "LTTTttttTTTR",
    "LLLTTttTTRRR",
    "LlLLLTTRRrRR",
    "LlLlLLRRrRrR",
    "LlLlLLRRrRrR",
    "LlLlLLRRrRrR",
    "LLLlLLRRrRRR",
    "..LLLLRRRR..",
    "....LLRR....",
]
CRATE_COLORS = {"T": hexc("#e0a85a"), "t": hexc("#b07a3a"), "L": hexc("#c58a45"), "l": hexc("#8a5a2a"),
                "R": hexc("#9a6430"), "r": hexc("#6a401c")}
ANVIL = [
    "HHHHHHHHHHHH.",
    ".HHHHHHHHHHHH",
    "..MMMMMMMM...",
    "....MMMM.....",
    "....MMMM.....",
    "...MMMMMM....",
    "..MMMMMMMM...",
]
ANVIL_COLORS = {"H": hexc("#d7dde0"), "M": hexc("#9aa3a8")}


def sign_with(face_s, z, icon, colors):
    cols = {k: v for k, v in colors.items() if v is not None}
    icon = ["".join(ch if ch in cols else "." for ch in row) for row in icon]
    return hanging_sign(face_s, z, icon, cols)


# ---------------- the buildings ----------------

def shop():
    b = Building("shop", 4, 3, 56, 'frame', 'shingle_red', 50, seed=31, wall_pal=PLASTER_WARM,
                 openings=[('u', 0.8, 'window', 0), ('u', 1.9, 'door', 0), ('u', 3.2, 'window', 0),
                           ('v', 1.5, 'window', 0)], chimney=(2.9, 0.6, 56 + 52))
    b.glow = True
    b.extras.append(sign_with(2.4, 40, SACK, SACK_COLORS))
    return b


def storehouse():
    b = Building("storehouse", 5, 4, 64, 'planks', 'shingle_red', 58, seed=41, wall_pal=PLANKS_WARM,
                 openings=[('u', 1.0, 'window', 0), ('u', 2.4, 'gate', 0), ('u', 4.1, 'window', 0),
                           ('v', 2.0, 'window', 0)])
    b.glow = True
    b.extras.append(sign_with(3.25, 46, CRATE, CRATE_COLORS))
    return b


def forge():
    b = Building("forge", 4, 3, 52, 'stone', 'shingle_red', 46, seed=51,
                 openings=[('u', 1.6, 'forge', 0), ('u', 3.3, 'window', 0), ('v', 1.5, 'window', 0)],
                 chimney=(3.1, 0.9, 52 + 66))
    b.glow = True
    b.extras.append(sign_with(2.55, 40, ANVIL, ANVIL_COLORS))
    return b


def house_b():
    return Building("house_b", 4, 3, 50, 'frame', 'shingle', 48, seed=61,
                    openings=[('u', 1.0, 'window', 0), ('u', 2.2, 'door', 0), ('u', 3.3, 'window', 0), ('v', 1.5, 'window', 0)],
                    chimney=(1.2, 0.8, 50 + 48))


def house_c():
    return Building("house_c", 3, 4, 46, 'logs', 'shingle', 54, seed=71,
                    openings=[('u', 1.1, 'door', 0), ('u', 2.3, 'window', 0), ('v', 1.2, 'window', 0), ('v', 2.8, 'window', 0)],
                    chimney=(2.2, 1.0, 46 + 58))


def house_d():
    return Building("house_d", 4, 4, 74, 'frame', 'thatch', 58, storeys=2, seed=81,
                    openings=[('u', 1.0, 'window', 0), ('u', 2.1, 'door', 0), ('u', 3.3, 'window', 0),
                              ('u', 1.0, 'window', 1), ('u', 3.0, 'window', 1), ('v', 1.3, 'window', 0), ('v', 2.7, 'window', 0),
                              ('v', 2.0, 'window', 1)], chimney=(3.0, 1.2, 74 + 62))


def barn():
    return Building("barn", 6, 4, 60, 'planks', 'thatch', 64, seed=91,
                    openings=[('u', 2.0, 'gate', 0), ('u', 4.6, 'window', 0), ('v', 2.0, 'gate', 0)])


def shed_a():
    return Building("shed_a", 2, 2, 34, 'planks', 'thatch', 30, seed=101, openings=[('u', 1.0, 'door', 0)])


def shed_b():
    return Building("shed_b", 2, 2, 34, 'logs', 'shingle', 30, seed=111, openings=[('u', 1.0, 'open', 0)])


def windmill_sails(hub_u, hub_v, hub_z, radius=74.0, turn=0.35):
    """Four lattice sails in the gable's plane (u = hub_u), drawn still, a step in front of the gable."""
    p = Prop3D()
    for k in range(4):
        a = turn + k * math.pi / 2
        dv, dz = math.cos(a), math.sin(a)
        end = (hub_u, hub_v + dv * radius, hub_z + dz * radius)
        beam(p, (hub_u, hub_v, hub_z), end, 2.2, 2.2, WOOD, light=0.05, seed=k)
        # the lattice frame on one side of the spar and its cloth, from a fifth of the way out to the tip
        pv, pz = -dz, dv
        for t in np.arange(0.22, 1.0, 0.012):
            for w in np.arange(1.2, 13.0, 0.35):
                q = (hub_u - 0.6, hub_v + dv * radius * t + pv * w, hub_z + dz * radius * t + pz * w)
                lattice = (abs(w - 12.6) < 0.5) or (int(t * 40) % 4 == 0 and (t * 40) % 1 < 0.35)
                col = WOOD[4] if lattice else PLASTER[5] if (int(t * 40) % 2) else PLASTER[4]
                p.add(np.array([q[0]]), np.array([q[1]]), np.array([q[2]]), np.array(col, np.float32))
    p.add(np.array([hub_u - 1.5]), np.array([hub_v]), np.array([hub_z]), np.array(METAL[3], np.float32))
    for rr in np.arange(0, 3.2, 0.3):
        th = np.linspace(0, 2 * math.pi, 24, endpoint=False)
        p.add(np.full(24, hub_u - 1.2), hub_v + rr * np.cos(th), hub_z + rr * np.sin(th), np.array(WOOD[2], np.float32))
    return p


def windmill():
    b = Building("windmill", 3, 3, 150, 'planks', 'shingle', 58, seed=121,
                 openings=[('u', 1.5, 'door', 0), ('u', 1.5, 'window', 1), ('v', 1.5, 'window', 1)], storeys=2)
    b.pad = 90
    sails = windmill_sails(-9.0, 1.5 * 32, 150 + 24, radius=86.0)

    def draw(cv, bb):
        img, (px, py) = sails.render(outline=False)
        x0, y0 = bb.proj(0, 0, 0)
        ox_, oy_ = int(round(x0 - px)), int(round(y0 - (img.h - py)))
        m = img.a > 0
        ys, xs = np.nonzero(m)
        ty, tx = ys + oy_, xs + ox_
        ok = (ty >= 0) & (ty < cv.h) & (tx >= 0) & (tx < cv.w)
        cv.rgb[ty[ok], tx[ok]] = img.rgb[ys[ok], xs[ok]]
        cv.a[ty[ok], tx[ok]] = 1.0
    b.extras.append(draw)
    return b


def quest_board():
    """A roofed notice board, 2 x 1 cells, facing the viewer (its board on the -v side): two posts, a plank board
    with pinned notes, a small shingle roof with its ridge along u."""
    rng = np.random.default_rng(131)
    p = Prop3D()
    L = 64.0
    p.ground_shadow(4, 8, 58, 18)
    for pu in (8.0, L - 11.0):
        beam(p, (pu, 14.0, -0.5), (pu, 14.0, 50.0), 3.2, 3.2, WOOD, grain=0.07, seed=int(pu), light=0.05)
    board = plank_tex(PLANKS, {'l': 0.62, 'r': 0.5, 't': 0.7}, gap=4.5, frame=1.2, a=L - 14, b=2.0, h=26)
    p.box(7.0, 11.0, 16.0, L - 14.0, 2.0, 26.0, board)
    # the notes: pale sheets just in front of the board, a few askew, with a red seal or ink lines
    for k in range(9):
        nu = 10.0 + (k % 5) * 9.6 + rng.uniform(-1, 1)
        nz = 18.5 + (k // 5) * 11.5 + rng.uniform(-1, 1.5)
        w_, h_ = rng.uniform(5.5, 7.5), rng.uniform(7, 9.5)
        us = np.arange(nu, nu + w_, 0.3)
        zs = np.arange(nz, nz + h_, 0.3)
        U, Z = np.meshgrid(us, zs)
        paper = np.array(PLASTER[6], np.float32) * (0.92 + 0.08 * rng.random())
        cols = np.repeat(paper[None], U.size, 0)
        ink = ((Z.ravel() - nz) % 1.8 < 0.45) & (U.ravel() > nu + 0.8) & (U.ravel() < nu + w_ - 0.8) & (Z.ravel() < nz + h_ - 1.5)
        cols[ink] = np.array(PLANKS[2], np.float32)
        p.add(U.ravel(), np.full(U.size, 10.6), Z.ravel(), cols)
        p.add(np.array([nu + w_ / 2]), np.array([10.4]), np.array([nz + h_ - 0.8]), np.array(hexc("#9a2a1e"), np.float32))
    # the roof: ridge along u at v = 13, slopes toward -v and +v
    ridge, slope, half_w = 60.0, 0.7, 12.0
    for side in (-1, 1):
        us = np.arange(0.0, L, 0.3)
        ws = np.arange(0, half_w, 0.3)
        U, Wd = np.meshgrid(us, ws)
        V, Z = 13.0 + side * Wd, ridge - Wd * slope
        nrm = np.array([0, side * slope, 1], np.float32); nrm /= np.linalg.norm(nrm)
        course = np.floor(Wd / 2.4)
        sh = np.where((Wd % 2.4) < 0.5, -0.3, 0.0) + np.where(((U + course * 1.7) % 3.4) < 0.45, -0.18, 0.0)
        P = np.column_stack([U.ravel(), V.ravel(), Z.ravel()]).astype(np.float32)
        p.solid(P, np.tile(nrm, (len(P), 1)), None, SHINGLE_RED, sh.ravel())
        for dz in np.arange(0, 1.6, 0.3):
            p.add(us, np.full_like(us, 13.0 + side * half_w), np.full_like(us, ridge - half_w * slope - dz), np.array(SHINGLE_RED[1], np.float32))
    for zz in np.arange(50.0, ridge, 0.3):   # the near gable's boards
        w_ = (ridge - zz) / slope
        vv = np.arange(13.0 - w_, 13.0 + w_, 0.3)
        p.add(np.zeros_like(vv), vv, np.full_like(vv, zz), np.array(TIMBER[4], np.float32))
    return p.render()


# ---------------- more objects ----------------

def haystack(seed):
    """A rick of hay, about a cell and a half across: a slumped dome with straw strands and a few loose wisps."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    p.ground_disc(4.0, 1.0, 25.0)
    def lump(d):
        return 1.0 + 0.04 * np.sin(d[:, 0] * 13 + d[:, 1] * 7) + 0.03 * np.sin(d[:, 2] * 17)
    pts, nrm, d = ellipsoid_pts(np.array([0, 0, 0], np.float32), (22.0, 20.0, 30.0), n=60000, rng=rng, lump=lump)
    keep = pts[:, 2] >= 0
    pts, nrm, d = pts[keep], nrm[keep], d[keep]
    pts[:, 2] *= 0.95 - 0.12 * (pts[:, 2] / 30.0)
    ang = np.arctan2(d[:, 1], d[:, 0])
    strands = 0.10 * np.sin(ang * 60 + pts[:, 2] * 0.9) + 0.06 * np.sin(ang * 23 - pts[:, 2] * 1.7)
    strands -= 0.22 * (np.sin(ang * 60 + pts[:, 2] * 0.9) > 0.92)
    p.solid(pts, nrm, None, THATCH, strands - 0.02)
    for _ in range(14):   # loose wisps on the ground
        a = rng.uniform(0, 2 * math.pi); r0 = rng.uniform(20, 25)
        u0, v0 = r0 * math.cos(a), r0 * math.sin(a)
        t = np.linspace(0, 1, 18)
        ln = rng.uniform(4, 8); b_ = rng.uniform(0, 2 * math.pi)
        p.add(u0 + t * ln * math.cos(b_), v0 + t * ln * math.sin(b_), np.full_like(t, 0.3), np.array(THATCH[5], np.float32))
    return p.render()


def woodpile(seed):
    """Split logs stacked along u on two sleepers: round ends with rings toward -u (lit side), bark on the rest."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    p.ground_shadow(-20, -9, 42, 20)
    L = 30.0
    for sv in (-6.0, 6.0):
        beam(p, (-16.0, sv, 1.0), (16.0, sv, 1.0), 2.4, 2.0, WOOD, seed=int(sv) + 10)
    rings = lambda th, rr, r0: np.array(RINGS[0] if rr > r0 - 0.8 else RINGS[[4, 3, 4, 2][min(3, int(rr / r0 * 4))]], np.float32)[None].repeat(len(th), 0)
    for z0, n in ((2.0 + 3.4, 4), (2.0 + 3.4 + 6.2, 3), (2.0 + 3.4 + 12.0, 2)):
        for k in range(n):
            v = (k - (n - 1) / 2) * 6.6 + rng.uniform(-0.4, 0.4)
            r = 3.2 + rng.uniform(-0.3, 0.4)
            du = rng.uniform(-1.5, 1.5)
            bark = lambda th, t: 0.05 * np.sin(th * 9 + t * 0.5) - 0.18 * (np.sin(th * 9 + t * 0.5) > 0.85)
            rod(p, (-L / 2 + du, v, z0), (L / 2 + du, v, z0), r, BARK, bark, rings)
    return p.render()


def lantern_post(seed):
    p = Prop3D()
    p.ground_disc(1.5, 0.5, 4.0)
    beam(p, (0.0, 0.0, -0.5), (0.0, 0.0, 74.0), 3.0, 3.0, WOOD, grain=0.07, seed=seed, light=0.05)
    beam(p, (0.0, 0.0, 72.0), (0.0, -10.0, 72.0), 2.0, 2.0, WOOD, seed=seed + 1)
    # the lantern hangs from the arm's end: a metal cage with warm glass, a little roof
    cu, cv_, z0 = 0.0, -9.0, 57.0
    p.box(cu - 2.6, cv_ - 2.6, z0, 5.2, 5.2, 8.0, lambda face, s, t: np.where(
        ((np.abs(s - 2.6) < 0.5) | (t < 0.6) | (t > 7.4))[..., None].reshape(-1, 1),
        np.array(METAL[1], np.float32), np.array(GLOW[5] if face == 'l' else GLOW[4], np.float32)).reshape(-1, 3))
    beam(p, (cu, cv_, z0 + 8.0), (cu, cv_, z0 + 10.5), 6.0, 6.0, METAL, light=0.1)
    beam(p, (cu, cv_, z0 + 10.5), (0.0, -9.0, 72.0), 0.6, 0.6, METAL)
    return p.render()


def bench(seed):
    p = Prop3D()
    p.ground_shadow(-14, -3, 30, 9)
    seat = plank_tex(PLANKS, {'l': 0.66, 'r': 0.46, 't': 0.8}, gap=3.0, frame=0.0, a=28, b=6, h=1.6)
    for lu in (-11.0, 9.0):
        p.box(lu, -2.0, 0.0, 2.0, 5.0, 7.0, plank_tex(PLANKS, {'l': 0.56, 'r': 0.4, 't': 0.7}, gap=99, frame=0.0, a=2, b=5, h=7))
    p.box(-13.0, -3.0, 7.0, 26.0, 7.0, 1.8, seat)
    return p.render()


def anvil_prop(seed):
    """An anvil on a stump, with a quench bucket: stands before the forge."""
    p = Prop3D()
    p.ground_disc(1.5, 0.5, 9.0)
    bark = lambda th, z: 0.06 * np.sin(th * 13) - 0.2 * (np.sin(th * 13) > 0.8) - 0.04
    cylinder(p, 0, 0, 0, 9.0, lambda z: 6.0 + 0.8 * max(0.0, 1 - z / 3.0), BARK, bark)
    disc(p, 0, 0, 9.0, 6.0, RINGS, lambda th, r, pts: np.where(r > 5.2, -0.6, 0.15 * np.sin(r * 4)))
    iron = lambda f, s, t: np.repeat(np.array(METAL[{'l': 3, 'r': 2, 't': 4}[f]], np.float32)[None], s.size, 0)
    p.box(-2.0, -1.5, 9.0, 4.0, 3.0, 3.5, iron)          # the waist
    p.box(-6.5, -2.5, 12.5, 12.0, 5.0, 3.2, iron)        # the face
    p.box(5.5, -1.2, 13.2, 3.5, 2.4, 2.0, iron)          # the horn's root
    beam(p, (8.8, 0.0, 14.2), (13.0, 0.0, 14.6), 1.4, 1.4, METAL, light=0.1)
    return p.render()


def flower_bed(seed):
    """A low bed of soil edged with stones, with clumps of red, yellow and white flowers (decor)."""
    rng = np.random.default_rng(seed)
    p = Prop3D()
    us = np.arange(-13.0, 13.0, 0.3)
    U, V = np.meshgrid(us, np.arange(-8.0, 8.0, 0.3))
    Z = 1.0 + 0.2 * np.sin(U * 1.9 + V * 2.3)
    P = np.column_stack([U.ravel(), V.ravel(), Z.ravel()]).astype(np.float32)
    p.solid(P, np.tile(np.array([[0, 0, 1]], np.float32), (len(P), 1)), None, SOIL, 0.05 * (rng.random(len(P)) > 0.8))
    for t in np.arange(-13.0, 13.0, 2.6):   # edging stones
        for (cu, cv_) in ((t + 1.3, -8.6), (-13.6, (t + 1.3) * 16 / 26)):
            pts, nrm, _ = ellipsoid_pts(np.array([cu, cv_, 0.6], np.float32), (1.4, 1.2, 1.1), n=160, rng=rng)
            p.solid(pts, nrm, None, STONE, rng.uniform(-0.1, 0.1))
    petals = [hexc("#b8322a"), hexc("#d9b23c"), hexc("#dcd6c4"), hexc("#8a4a9a")]
    for _ in range(26):
        cu, cv_ = rng.uniform(-11, 11), rng.uniform(-6.5, 6.5)
        h = rng.uniform(2.5, 4.5)
        stem = np.arange(1.0, h, 0.3)
        p.add(np.full_like(stem, cu), np.full_like(stem, cv_), stem, np.array(LEAF[3], np.float32))
        pts, nrm, _ = ellipsoid_pts(np.array([cu, cv_, h], np.float32), (1.6, 1.6, 0.9), n=90, rng=rng)
        col = petals[rng.integers(len(petals))]
        p.solid(pts, nrm, col, None, 0.25)
        pts, nrm, _ = ellipsoid_pts(np.array([cu + 0.8, cv_ - 1.0, 1.6], np.float32), (1.6, 1.0, 0.7), n=60, rng=rng)
        p.solid(pts, nrm, None, LEAF, 0.0)
    return p.render(outline=False)


def village_gate(seed, part):
    """The village gate across the road: two tall posts three cells apart along v, a crossbeam with knee braces and a
    small shingle roof. Two sprites so each post sorts by its own cell: "near" (the near post, the beam and the roof,
    pivoted on the near post's cell) and "far" (the far post alone)."""
    p = Prop3D()
    span, top = 96.0, 70.0
    if part == "far":
        p.ground_disc(1.5, 0.5, 4.0)
        beam(p, (0.0, 0.0, -0.5), (0.0, 0.0, top - 2.0), 4.2, 4.2, WOOD, grain=0.08, seed=seed + 1, light=0.05)
        return p.render()
    p.ground_disc(1.5, 0.5, 4.0)
    beam(p, (0.0, 0.0, -0.5), (0.0, 0.0, top - 2.0), 4.2, 4.2, WOOD, grain=0.08, seed=seed, light=0.05)
    beam(p, (0.0, -5.0, top), (0.0, span + 5.0, top), 3.4, 3.4, WOOD, grain=0.06, seed=seed + 2, light=0.08)
    for v0, v1 in ((0.0, 12.0), (span, span - 12.0)):
        beam(p, (0.0, v0, top - 14.0), (0.0, v1, top - 1.0), 2.2, 2.2, WOOD, seed=seed + 3)
    ridge, slope, half_w = top + 12.0, 0.75, 7.0
    for side in (-1, 1):
        vs = np.arange(-8.0, span + 8.0, 0.3)
        ws = np.arange(0, half_w, 0.3)
        V, Wd = np.meshgrid(vs, ws)
        U, Z = side * Wd, ridge - Wd * slope
        nrm = np.array([side * slope, 0, 1], np.float32); nrm /= np.linalg.norm(nrm)
        course = np.floor(Wd / 2.2)
        sh = np.where((Wd % 2.2) < 0.5, -0.3, 0.0) + np.where(((V + course * 1.7) % 3.4) < 0.45, -0.18, 0.0)
        P = np.column_stack([U.ravel(), V.ravel(), Z.ravel()]).astype(np.float32)
        p.solid(P, np.tile(nrm, (len(P), 1)), None, SHINGLE, sh.ravel())
    for zz in np.arange(top + 2.0, ridge, 0.3):   # the near gable end's board
        w_ = (ridge - zz) / slope
        uu = np.arange(-w_, w_, 0.3)
        p.add(uu, np.full_like(uu, -8.0), np.full_like(uu, zz), np.array(TIMBER[4], np.float32))
    return p.render()


# ---------------- everything ----------------

VILLAGE_BUILDINGS = [  # (factory, manifest kind)
    (tavern, "Tavern"), (shop, "Shop"), (storehouse, "Storehouse"), (forge, "Forge"),
    (house_small, "None"), (house_b, "None"), (house_c, "None"), (house_d, "None"),
    (barn, "None"), (shed_a, "None"), (shed_b, "None"), (windmill, "None"),
]


def write(art_root):
    village = Village(art_root)
    for factory, kind in VILLAGE_BUILDINGS:
        village.add_building(factory(), kind)
    board, (x, y) = quest_board()
    img = board.image()
    village.add_strips("quest_board", "QuestBoard", img, (2, 1), (x, img.height - y))
    objects = {
        "well": well_prop(1), "cart": cart_prop(2), "barrels": barrels_prop(3), "crates": crates_prop(4),
        "haystack": haystack(5), "woodpile": woodpile(6), "lantern_post": lantern_post(7), "bench": bench(8),
        "anvil": anvil_prop(9), "gate": village_gate(12, "near"), "gate_post": village_gate(12, "far"),
    }
    for name, (sprite, pivot) in objects.items():
        village.add_sprite("objects", name, sprite, pivot, "Walls")
    village.add_sprite("objects", "garden_row", garden3d(5), (32, FOOT), "Decor")
    village.add_sprite("objects", "flower_bed", *flower_bed(10), "Decor")
    fences = {
        "fence": fence3d("x"), "fence_y": fence3d("y"), "fence_broken": fence3d("x", "broken"),
        "fence_y_broken": fence3d("y", "broken"), "fence_post": fence3d("x", "post"), "log": log3d(6), "stump": stump3d(7),
    }
    for name, sprite in fences.items():
        village.add_sprite("field", name, sprite, (sprite.w / 2, FOOT))
    cobble = cobble_field(41)
    village.add_sprite("ground", "cobble", tile_from(cobble), (32, 16), "Ground")
    for mask, tile in enumerate(dual_set(cobble, 41, rim=0.8)):
        village.add_sprite("ground", f"cobble_blend_{mask:02d}", tile, (32, 16), "Ground")
    village.save_manifest()


if __name__ == "__main__":
    write(sys.argv[1])
