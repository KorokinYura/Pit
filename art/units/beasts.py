"""The beasts (rat, rat king, wolf): side-on quadrupeds facing screen right, drawn on their own frame sizes.

Same pixel grid and style as the humanoid set (64 art pixels per unit, written 2x at 128 PPU, light from the
upper left, a dark silhouette outline). Each beast is a set of joints (BeastPose) built per clip and frame from
its standing pose; the parts are drawn back to front: far legs, tail, body, head, near legs, then the extras.
Frame widths follow the looks' size rules: a rat is about 1.5 times its footprint wide, a wolf 1.3 times a rat,
the rat king twice a rat.
"""
import math
import sys
from dataclasses import dataclass, field, replace

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(__import__("pathlib").Path(__file__).parent))

from draw import Canvas, Material, dilate, erode, shift, _run, SCALE

CLIPS = [("idle", 4), ("walk", 6), ("attack", 5), ("die", 4)]
ATTACK_HIT_FRAME = 2
FRAME_RATES = {"idle": 4, "walk": 10, "attack": 10, "die": 8}


# ---- geometry on a frame of any size -------------------------------------------------------------------------

class Grid:
    def __init__(self, w, h):
        self.w, self.h = w, h
        yy, xx = np.mgrid[0:h, 0:w]
        self.yy, self.xx = yy + 0.5, xx + 0.5

    def blank(self):
        return np.zeros((self.h, self.w), bool)

    def ellipse(self, cx, cy, rx, ry):
        return ((self.xx - cx) / rx) ** 2 + ((self.yy - cy) / ry) ** 2 <= 1.0

    def capsule(self, points, r0, r1=None):
        r1 = r0 if r1 is None else r1
        m = self.blank()
        n = len(points) - 1
        for i in range(n):
            (ax, ay), (bx, by) = points[i], points[i + 1]
            ra, rb = r0 + (r1 - r0) * i / n, r0 + (r1 - r0) * (i + 1) / n
            dx, dy = bx - ax, by - ay
            l2 = dx * dx + dy * dy or 1e-6
            t = np.clip(((self.xx - ax) * dx + (self.yy - ay) * dy) / l2, 0, 1)
            r = ra + (rb - ra) * t
            m |= (self.xx - ax - t * dx) ** 2 + (self.yy - ay - t * dy) ** 2 <= r * r
        return m

    def polygon(self, points):
        im = Image.new("L", (self.w, self.h))
        ImageDraw.Draw(im).polygon([(x, y) for x, y in points], fill=1)
        return np.array(im, bool)

    def px(self, x, y):
        m = self.blank()
        x, y = int(math.floor(x)), int(math.floor(y))
        if 0 <= y < self.h and 0 <= x < self.w:
            m[y, x] = True
        return m


def shade(mask, material, seed):
    """Form shading for a side-on beast: lit from above (and a little from the left), so backs are light and
    bellies dark; the last pixel above the outline at the bottom gets the deep shade."""
    left, right = _run(mask, 0, -1), _run(mask, 0, 1)
    up, down = _run(mask, -1, 0), _run(mask, 1, 0)
    across = (left + 0.5) / (left + right + 1.0)
    along = (up + 0.5) / (up + down + 1.0)
    t = 0.25 * across + 0.75 * along
    level = np.digitize(t, [0.2, 0.56, 0.84])
    level[mask & (down == 0) & (up > 1)] = 3
    rgb = np.zeros(mask.shape + (3,))
    for i, c in enumerate(material.shades):
        rgb[level == i] = c
    if material.grain:
        noise = np.random.default_rng(seed).random(mask.shape)
        for lv in range(4):
            if lv < 3:
                rgb[(noise < material.grain) & (level == lv)] = material.shades[lv + 1]
            if lv > 0:
                rgb[(noise > 1 - material.grain * 0.6) & (level == lv)] = material.shades[lv - 1]
    return rgb


class BeastCanvas(Canvas):
    def __init__(self, w, h):
        self.rgba = np.zeros((h, w, 4), float)
        self.w, self.h = w, h

    def part(self, mask, material, seed, light=None, depth=2, outline=True):
        if not mask.any():
            return
        if outline:
            ring = dilate(mask) & ~mask & self.mask
            self.rgba[ring, :3] = material.inner_line()
        rgb = shade(mask, material, seed)
        self.rgba[mask, :3] = rgb[mask]
        self.rgba[mask, 3] = 255

    def image(self):
        im = Image.fromarray(self.rgba.clip(0, 255).astype(np.uint8), "RGBA")
        return im.resize((self.w * SCALE, self.h * SCALE), Image.NEAREST)

    def fur(self, mask, seed, density, direction=(-1, 1), dark=0.8, light=1.12):
        """Short streaks along the fur: a pixel and its neighbor toward direction a shade darker, a few lighter."""
        rng = np.random.default_rng(seed)
        inner = erode(mask)
        noise = rng.random(mask.shape)
        dx, dy = direction
        for y, x in zip(*np.nonzero(inner & (noise < density))):
            for k in range(2):
                yy, xx = y + dy * k, x + dx * k
                if 0 <= yy < self.h and 0 <= xx < self.w and inner[yy, xx]:
                    self.rgba[yy, xx, :3] *= dark
        lit = inner & (noise > 1 - density * 0.5)
        self.rgba[lit, :3] = np.minimum(self.rgba[lit, :3] * light, 255)


def darker(material, k=0.78):
    """The far legs: the same material in shadow."""
    return Material(*[tuple(c * k) for c in material.shades], grain=material.grain,
                    line=tuple(material.inner_line() * k))


def rotate(p, center, degrees):
    r = math.radians(degrees)
    dx, dy = p[0] - center[0], p[1] - center[1]
    return center[0] + dx * math.cos(r) - dy * math.sin(r), center[1] + dx * math.sin(r) + dy * math.cos(r)


def lerp(a, b, t):
    return a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t


# ---- the shapes ------------------------------------------------------------------------------------------------

LEGS = ("hind_f", "front_f", "hind_n", "front_n")   # drawing order: far legs, then near legs


@dataclass(frozen=True)
class Shape:
    """A beast's silhouette in its standing pose, on the art grid (before the beast's scale and offset)."""
    trunk: tuple           # the trunk and neck outline
    head: tuple            # skull and upper snout
    jaw: tuple             # the lower jaw, closed; jaw[1] is its tip
    hinge: tuple           # the jaw opens around it; the head turns around it
    lip: tuple             # the upper lip's front: the mouth's corner opposite the hinge
    ears: tuple            # (far ear, near ear) polygons
    eye: tuple
    nose: tuple            # (cx, cy, rx, ry)
    legs: dict             # name -> joints from the trunk down to the toe
    leg_r: dict            # "front"/"hind" -> (top radius, bottom radius)
    paw: dict              # "front"/"hind" -> (dx from the last joint, rx, ry)
    thigh: tuple           # (cx, cy, rx, ry) of the near hind thigh
    tail: tuple
    tail_r: tuple          # radii along the tail
    ground: float          # the paws' bottom edge


RAT = Shape(
    trunk=((9.6, 25.4), (7.4, 22.6), (7.6, 19.4), (9.6, 16.4), (13.0, 14.4), (17.4, 13.6), (21.4, 14.4),
           (24.6, 16.2), (26.6, 18.6), (26.8, 22.4), (24.6, 24.6), (20.0, 25.4), (14.0, 25.8)),
    head=((24.8, 17.6), (26.4, 15.4), (29.0, 14.8), (31.4, 15.6), (34.2, 17.6), (36.4, 19.4), (36.6, 20.4),
          (35.4, 20.8), (31.6, 21.2), (27.6, 21.6), (25.4, 20.6)),
    jaw=((28.0, 20.6), (34.2, 20.6), (33.8, 21.8), (29.4, 22.6), (27.6, 21.8)),
    hinge=(28.2, 21.0),
    lip=(35.4, 20.8),
    ears=(((28.4, 15.4), (30.8, 15.2), (30.2, 11.8), (28.8, 11.6)),
          ((25.6, 16.0), (28.6, 15.6), (28.8, 12.4), (27.2, 11.0), (25.6, 12.2))),
    eye=(31.0, 17.0),
    nose=(36.2, 19.8, 0.9, 0.8),
    legs={
        "front_f": ((22.6, 22.6), (23.0, 24.6), (23.8, 26.0)),
        "front_n": ((25.4, 22.4), (25.8, 24.6), (26.8, 26.0)),
        "hind_f": ((10.6, 21.4), (12.0, 24.0), (10.6, 25.8), (13.8, 26.2)),
        "hind_n": ((13.8, 21.6), (15.2, 24.0), (13.6, 25.8), (17.2, 26.2)),
    },
    leg_r={"front": (1.4, 0.9), "hind": (1.5, 0.8)},
    paw={"front": (0.4, 1.4, 0.8), "hind": (0.2, 1.2, 0.7)},
    thigh=(13.4, 21.4, 4.0, 3.6),
    tail=((8.6, 22.4), (5.6, 24.0), (3.6, 23.6), (2.8, 22.0)),
    tail_r=(1.2, 0.9, 0.7, 0.55),
    ground=27.0,
)

def _xf(points, dx, dy, k=1.0, center=(0.0, 0.0)):
    """Points moved by (dx, dy) after scaling by k around center (to place a drawn part)."""
    return tuple((center[0] + (x - center[0]) * k + dx, center[1] + (y - center[1]) * k + dy) for x, y in points)


# The wolf's head: drawn at the origin of its hinge, then placed low and forward, as a wolf carries it.
_WOLF_HEAD_AT = (1.4, 6.0)
_WOLF_HEAD_K = 1.12
_WH = lambda pts: _xf(pts, *_WOLF_HEAD_AT, _WOLF_HEAD_K, (39.8, 14.6))

WOLF_TALL = Shape(
    trunk=((8.4, 21.0), (10.4, 17.6), (15.0, 16.2), (22.0, 16.4), (27.6, 15.0), (32.0, 14.2), (36.4, 14.4),
           (40.6, 17.6), (41.6, 22.6), (39.4, 25.0), (38.0, 27.8), (35.0, 30.2), (30.0, 30.2), (24.0, 28.0),
           (19.0, 27.2), (15.6, 28.8), (10.2, 28.0), (8.0, 24.6)),
    head=_WH(((34.6, 10.6), (36.0, 7.6), (39.4, 6.4), (42.0, 7.4), (44.6, 9.4), (47.6, 10.8), (48.8, 11.8),
              (48.6, 13.0), (45.0, 13.8), (41.4, 15.4), (37.0, 15.6))),
    jaw=_WH(((39.4, 14.2), (47.0, 13.4), (46.4, 14.6), (42.6, 16.0), (38.8, 16.6))),
    hinge=_WH(((39.8, 14.6),))[0],
    lip=_WH(((48.0, 13.2),))[0],
    ears=(_WH(((39.6, 7.4), (42.0, 8.2), (41.2, 3.4))),
          _WH(((36.4, 8.8), (39.6, 7.2), (37.2, 2.8)))),
    eye=_WH(((42.6, 9.6),))[0],
    nose=_WH(((48.2, 11.8),))[0] + (1.1, 0.9),
    legs={
        "front_f": ((31.4, 25.0), (31.2, 31.6), (31.6, 38.8), (32.4, 43.6)),
        "front_n": ((35.0, 25.0), (34.8, 31.6), (35.2, 38.8), (36.0, 43.6)),
        "hind_f": ((11.6, 26.0), (14.0, 31.4), (10.6, 36.8), (11.2, 43.6)),
        "hind_n": ((15.6, 26.0), (18.0, 31.4), (14.6, 36.8), (15.2, 43.6)),
    },
    leg_r={"front": (2.1, 1.2), "hind": (2.4, 1.2)},
    paw={"front": (0.7, 1.7, 1.0), "hind": (0.7, 1.7, 1.0)},
    thigh=(14.6, 23.8, 5.0, 5.4),
    tail=((9.6, 20.0), (7.4, 24.4), (6.6, 29.6), (7.6, 34.2)),
    tail_r=(2.2, 3.0, 2.8, 1.8),
    ground=45.0,
)


def _shorter_legs(shape, dy):
    """The same beast with legs dy art pixels shorter: everything above the paws lowered by dy, the leg joints
    in between lowered in proportion, the paws where they were."""
    down = lambda pts: tuple((x, y + dy) for x, y in pts)
    legs = {}
    for name, joints in shape.legs.items():
        n = len(joints) - 1
        legs[name] = tuple((x, y + dy * (1 - k / n)) for k, (x, y) in enumerate(joints))
    return replace(shape, trunk=down(shape.trunk), head=down(shape.head), jaw=down(shape.jaw),
                   hinge=down((shape.hinge,))[0], lip=down((shape.lip,))[0], ears=tuple(down(e) for e in shape.ears),
                   eye=down((shape.eye,))[0], nose=down((shape.nose[:2],))[0] + shape.nose[2:], legs=legs,
                   thigh=down((shape.thigh[:2],))[0] + shape.thigh[2:], tail=down(shape.tail))


# Yura, 2026-12-09: the wolf's legs were too long.
WOLF = _shorter_legs(WOLF_TALL, 4.5)


@dataclass
class Spec:
    name: str
    w: int
    h: int
    scale: float
    offset: tuple
    shape: Shape
    fur: Material
    skin: Material         # rats: ears, paws, tail; the wolf: its pale chest, muzzle and legs
    eye: tuple
    extras: tuple = ()


RAT_FUR = Material((130, 116, 110), (100, 88, 84), (76, 66, 64), (52, 44, 46), grain=0.10)
RAT_SKIN = Material((214, 162, 152), (184, 130, 124), (148, 98, 98), (110, 72, 76), grain=0.0)
KING_FUR = Material((146, 132, 122), (114, 100, 94), (86, 74, 72), (58, 48, 50), grain=0.06)
WOLF_FUR = Material((154, 140, 122), (122, 108, 94), (92, 80, 72), (62, 54, 50), grain=0.06)
WOLF_SADDLE = Material((104, 96, 90), (80, 74, 70), (60, 55, 53), (40, 37, 37), grain=0.08)
WOLF_PALE = Material((204, 194, 176), (174, 162, 146), (138, 128, 116), (100, 92, 84), grain=0.06)
NOSE = (36, 28, 28)
MOUTH = (98, 36, 40)
TOOTH = (236, 230, 214)
WHISKER = (178, 170, 162)
GOLD = Material((246, 216, 120), (210, 168, 70), (164, 120, 44), (112, 80, 30), grain=0.0)
GEM = (196, 40, 44)
CAPE = Material((150, 60, 50), (118, 42, 38), (88, 30, 30), (62, 22, 24), grain=0.08)
COLLAR = Material((232, 224, 208), (202, 194, 178), (164, 156, 142), (124, 116, 104), grain=0.15)

SPECS = {
    "rat": Spec("rat", 41, 28, 1.0, (0.4, 0.0), RAT, RAT_FUR, RAT_SKIN, (232, 168, 64)),
    "wolf": Spec("wolf", 53, 46, 0.95, (-0.6, 2.2), WOLF, WOLF_FUR, WOLF_PALE, (226, 170, 58)),
    "rat_king": Spec("rat_king", 82, 58, 2.0, (0.0, 3.0), RAT, KING_FUR, RAT_SKIN, (236, 70, 48),
                     extras=("cape", "crown", "scars")),
}


# ---- poses -----------------------------------------------------------------------------------------------------

@dataclass(frozen=True)
class Pose:
    body: tuple = (0.0, 0.0)       # trunk shift (art pixels of the shape, scaled per beast)
    head: tuple = (0.0, 0.0)       # head shift on top of the trunk's
    head_deg: float = 0.0          # head turn around the hinge, positive = nose down
    jaw: float = 0.0               # 0 closed .. 1 wide open
    paws: dict = field(default_factory=dict)   # leg -> paw shift
    knees: dict = field(default_factory=dict)  # leg -> middle joints' extra shift
    tail_deg: float = 0.0          # positive = tail tip down
    ears_deg: float = 0.0          # negative = laid back
    fall: float = 0.0              # 0 standing .. 1 lying on its side


def pose_of(spec, clip, i):
    sway = -0.6 if spec.name == "wolf" else 1.0   # the wolf's tail hangs: its tip swings toward the legs
    if clip == "idle":
        return Pose(body=(0, [0, 0, 0.5, 0.5][i]), head=(0, [0, 0.5, 0.5, 0][i]), tail_deg=[0, 4, 8, 4][i] * sway)
    if clip == "walk":
        t = i / 6 * 2 * math.pi
        a = math.sin(t)
        lift_a, lift_b = max(0.0, math.cos(t)), max(0.0, -math.cos(t))
        stride = 2.6 if spec.name == "wolf" else 1.6
        lift = 1.6 if spec.name == "wolf" else 0.8
        paws = {"front_n": (stride * a, -lift * lift_a), "hind_f": (stride * a, -lift * lift_a),
                "front_f": (-stride * a, -lift * lift_b), "hind_n": (-stride * a, -lift * lift_b)}
        bob = -0.5 if i in (1, 4) else 0.0
        return Pose(body=(0, bob), head=(0, -bob), paws=paws, tail_deg=7 * math.sin(t) * sway)
    if clip == "attack":
        # Crouch, spring, bite (the hit frame), recover, stand.
        front = [(-0.4, 0), (1.0, -1.4), (1.6, 0), (0.8, 0), (0, 0)][i]
        hind = [(0.2, 0), (-0.6, 0), (-0.8, 0), (-0.2, 0), (0, 0)][i]
        return Pose(body=[(-0.4, 0.8), (0.4, -0.6), (1.0, 0.2), (0.6, 0.2), (0, 0)][i],
                    head=[(-0.4, 1.0), (0.6, -1.0), (0.8, 0.6), (0.4, 0.4), (0, 0)][i],
                    head_deg=[6, -10, 4, 2, 0][i], jaw=[0.1, 1.0, 0.25, 0.2, 0.0][i],
                    paws={"front_n": front, "front_f": (front[0] * 0.8, front[1]), "hind_n": hind, "hind_f": hind},
                    ears_deg=[-8, -22, -22, -10, 0][i], tail_deg=[0, 8, 12, 6, 0][i] * sway)
    if clip == "die":
        if i == 0:
            return Pose(body=(-0.8, 0), head=(-0.6, -1.2), head_deg=-14, jaw=0.7, ears_deg=-30, tail_deg=-10)
        knees = {n: ((0.8 if n.startswith("front") else -0.8) * (1 if i == 1 else 0), 0) for n in LEGS}
        return Pose(body=(1.4, 2.2), head=(-0.4, 1.6), head_deg=8, jaw=0.25, ears_deg=-35, tail_deg=-14,
                    knees=knees, fall=[0, 0, 0.55, 1.0][i])
    raise KeyError(clip)


# ---- geometry of one frame -------------------------------------------------------------------------------------

def geometry(spec, pose):
    """Every part's points on the frame for this pose."""
    sh, s, (ox, oy) = spec.shape, spec.scale, spec.offset
    P = lambda p: (ox + p[0] * s, oy + p[1] * s)
    bx, by = pose.body[0] * s, pose.body[1] * s
    hx, hy = bx + pose.head[0] * s, by + pose.head[1] * s
    B = lambda p: _move(P(p), bx, by)
    hinge = _move(P(sh.hinge), hx, hy)
    H = lambda p: rotate(_move(P(p), hx, hy), hinge, pose.head_deg)
    jaw_open = 8 + 30 * pose.jaw
    g = {
        "trunk": [B(p) for p in sh.trunk],
        "head": [H(p) for p in sh.head],
        "jaw": [rotate(H(p), hinge, jaw_open * (1 if pose.jaw > 0 else 0)) for p in sh.jaw],
        "hinge": hinge,
        "lip": H(sh.lip),
        "eye": H(sh.eye),
        "nose": H(sh.nose[:2]),
        "ears": [[rotate(H(p), H(e[0]), pose.ears_deg) for p in e] for e in sh.ears],
        "thigh": B(sh.thigh[:2]),
        "legs": {},
    }
    for name, joints in sh.legs.items():
        pdx, pdy = (v * s for v in pose.paws.get(name, (0, 0)))
        kdx, kdy = (v * s for v in pose.knees.get(name, (0, 0)))
        out = [B(joints[0])]
        mids = joints[1:-1]
        for k, j in enumerate(mids):
            t = (k + 1) / (len(mids) + 1)
            # A middle joint follows the trunk partway and the paw partway.
            out.append(_move(P(j), bx * (1 - t) + pdx * t + kdx, by * (1 - t) + pdy * t + kdy))
        out.append(_move(P(joints[-1]), pdx, pdy))
        g["legs"][name] = out
    tail_base = B(sh.tail[0])
    g["tail"] = [rotate(B(p), tail_base, pose.tail_deg) for p in sh.tail]
    if pose.fall > 0:
        _fall(spec, g, pose.fall)
    return g


def _fall(spec, g, t):
    """Toward lying on its side: the legs stick out stiff toward the viewer (down and to screen right), their
    paws on the ground, the trunk lies just above them, the head rests on the ground, the tail lies flat."""
    s = spec.scale
    ground = spec.offset[1] + spec.shape.ground * s
    lengths = {n: sum(math.dist(j[k], j[k + 1]) for k in range(len(j) - 1)) for n, j in g["legs"].items()}
    reach = 0.55 * sum(lengths.values()) / len(lengths)
    near_angle, far_angle = math.radians(52), math.radians(22)
    bottom = max(p[1] for p in g["trunk"])
    drop = (ground - 1.2 * s - reach * math.sin(near_angle) * 0.75 - bottom) * t
    move = lambda pts: [_move(p, 0, drop) for p in pts]
    g["trunk"] = move(g["trunk"])
    g["thigh"] = _move(g["thigh"], 0, drop)
    head_low = max(p[1] for p in g["head"] + g["jaw"])
    hdrop = (ground - 0.6 * s - head_low) * t
    for key in ("head", "jaw"):
        g[key] = [_move(p, 0, hdrop) for p in g[key]]
    for key in ("hinge", "lip", "eye", "nose"):
        g[key] = _move(g[key], 0, hdrop)
    g["ears"] = [[rotate(_move(p, 0, hdrop), _move(e[0], 0, hdrop), -40 * t) for p in e] for e in g["ears"]]
    for name, joints in g["legs"].items():
        top = _move(joints[0], 0, drop)
        angle = far_angle if name.endswith("_f") else near_angle
        length = 0.55 * lengths[name] / 0.55 * 0.6
        end = (top[0] + length * math.cos(angle), min(ground - 0.9 * s, top[1] + length * math.sin(angle)))
        n = len(joints) - 1
        stiff = [lerp(top, end, k / n) for k in range(n + 1)]
        g["legs"][name] = [top] + [lerp(joints[k], stiff[k], t) for k in range(1, n + 1)]
    base = _move(g["tail"][0], 0, drop)
    flat = [base]
    for k in range(1, len(g["tail"])):
        seg = math.dist(g["tail"][k - 1], g["tail"][k])
        # Flat on the ground and curling in along the body, so it stays within the standing tail's reach.
        flat.append((flat[-1][0] - seg * (0.7 if k == 1 else 0.3), min(ground - 0.8 * s, flat[-1][1] + seg * 0.8)))
    g["tail"] = [lerp(_move(p, 0, drop), f, t) for p, f in zip(g["tail"], flat)]


def _move(p, dx, dy):
    return p[0] + dx, p[1] + dy


# ---- drawing ---------------------------------------------------------------------------------------------------

def draw(spec, pose, seed):
    sh, s = spec.shape, spec.scale
    gr = Grid(spec.w, spec.h)
    c = BeastCanvas(spec.w, spec.h)
    geo = geometry(spec, pose)
    is_rat = sh is RAT
    lying = pose.fall >= 0.5

    def leg(name):
        far = name.endswith("_f")
        kind = "front" if name.startswith("front") else "hind"
        joints = geo["legs"][name]
        r0, r1 = (r * s for r in sh.leg_r[kind])
        dx, rx, ry = sh.paw[kind]
        paw_c = (joints[-1][0] + dx * s, joints[-1][1])
        paw = gr.ellipse(*paw_c, rx * s, ry * s)
        limb = gr.capsule(joints, r0, r1) | paw
        thigh = gr.blank()
        if kind == "hind":
            tx, ty = geo["thigh"]
            if far:
                tx -= (sh.legs["hind_n"][0][0] - sh.legs["hind_f"][0][0]) * s
            thigh = gr.ellipse(tx, ty, sh.thigh[2] * s * (0.8 if far else 1.0), sh.thigh[3] * s * (0.8 if far else 1.0))
        fur = darker(spec.fur) if far else spec.fur
        if is_rat:
            # Fur down to the knee, bare pink skin below.
            c.part(limb & ~thigh, darker(spec.skin) if far else spec.skin, seed + 3)
            _thigh(c, gr, thigh, fur, seed + 4)
        else:
            c.part(limb & ~thigh, fur, seed + 3)
            _thigh(c, gr, thigh, fur, seed + 4)
            # Paler lower legs and dark toes, as a wolf's.
            low = limb & (gr.yy > joints[-2][1] + 1.0) & ~paw
            c.part(low, darker(spec.skin, 0.78 if far else 0.92), seed + 6, outline=False)
            toes = paw & (gr.yy > paw_c[1] + 0.2 * s)
            c.pixels(toes & (np.floor(gr.xx) % 2 == 0), spec.fur.shades[3])
            c.fur(thigh, seed + 5, 0.12)

    for name in ("hind_f", "front_f"):
        leg(name)

    # The tail.
    tail = _tail_mask(gr, geo["tail"], [r * s for r in sh.tail_r])
    c.part(tail, spec.skin if is_rat else spec.fur, seed + 7)
    if is_rat:
        for k in range(2, 14, 2):
            p = _along(geo["tail"], k / 14)
            c.pixels(gr.px(*p) & erode(tail, 0), spec.skin.shades[2])
    else:
        c.fur(tail, seed + 8, 0.2, direction=(0, 1))
        tip = tail & ~dilate(_tail_mask(gr, geo["tail"][:-1], [r * s for r in sh.tail_r[:-1]]), 1)
        c.pixels(tip, WOLF_SADDLE.shades[2])

    # The far ear behind the head and the trunk.
    far_ear = gr.polygon(geo["ears"][0])
    c.part(far_ear, darker(spec.skin if is_rat else spec.fur, 0.8), seed + 9)

    trunk = gr.polygon(geo["trunk"])
    c.part(trunk, spec.fur, seed + 10)
    if is_rat:
        belly = trunk & ~shift(trunk, -2 if s == 1 else -4, 0) & (gr.xx > geo["thigh"][0] + 2 * s)
        c.pixels(belly & erode(trunk), spec.fur.shades[0])
        c.fur(trunk, seed + 11, 0.1 if s == 1 else 0.05)
    else:
        saddle = trunk & ~shift(trunk, 4, 0)
        c.part(saddle & erode(trunk), WOLF_SADDLE, seed + 12, outline=False)
        chest = trunk & ~shift(trunk, 0, -3) & (gr.yy > geo["trunk"][7][1] + 3)
        chest |= trunk & ~shift(trunk, -2, 0) & (gr.xx > geo["thigh"][0] + 9)
        c.part(chest & erode(trunk), WOLF_PALE, seed + 13, outline=False)
        c.fur(trunk, seed + 14, 0.08)
    if "cape" in spec.extras:
        _cape(c, gr, geo, spec, seed, lying)

    for name in ("hind_n", "front_n"):
        leg(name)

    # The head: the mouth when open, the jaw, the skull and snout, the near ear on top.
    if pose.jaw > 0.15:
        c.part(gr.polygon([geo["hinge"], geo["lip"], geo["jaw"][1]]), Material(MOUTH, MOUTH, MOUTH, MOUTH), seed,
               outline=False)
    c.part(gr.polygon(geo["jaw"]), spec.fur if is_rat else WOLF_PALE, seed + 20)
    head = gr.polygon(geo["head"])
    c.part(head, spec.fur, seed + 21)
    if not is_rat:
        muzzle = head & ~shift(head, -2, 0) & (gr.xx > geo["hinge"][0] + 1)
        c.part(muzzle & erode(head), WOLF_PALE, seed + 22, outline=False)
        cheek = gr.ellipse(geo["hinge"][0] - 0.6, geo["hinge"][1] - 0.6, 2.2, 1.4) & head
        c.part(cheek, WOLF_PALE, seed + 23, outline=False)
        brow = head & ~shift(head, 2, 0) & (gr.xx < geo["eye"][0] + 2)
        c.part(brow & erode(head), WOLF_SADDLE, seed + 24, outline=False)
    c.fur(head, seed + 25, 0.08, direction=(-1, 0))
    nx, ny = geo["nose"]
    c.pixels(gr.ellipse(nx, ny, sh.nose[2] * s, sh.nose[3] * s), NOSE if not is_rat else spec.skin.shades[1])
    if pose.jaw > 0.15:
        for k in (0.12, 0.32):
            t = lerp(geo["lip"], geo["hinge"], k)
            c.pixels(gr.px(t[0], t[1] + 0.6 * s) | gr.px(t[0], t[1] + 1.4 * s), TOOTH)
    ex, ey = geo["eye"]
    if lying:
        c.pixels(gr.px(ex, ey) | gr.px(ex - 1, ey) | (gr.px(ex + 1, ey) if s > 1 else gr.blank()), spec.fur.shades[3] * 0.6)
    else:
        c.pixels(gr.px(ex, ey) | (gr.px(ex + 1, ey) | gr.px(ex, ey + 1) | gr.px(ex + 1, ey + 1) if s > 1 else gr.blank()),
                 spec.eye)
        c.pixels(gr.px(ex - 1, ey) | (gr.px(ex - 1, ey + 1) if s > 1 else gr.blank()), NOSE)
        if s > 1:
            c.pixels(gr.px(ex + 1, ey), (255, 214, 150))
    near_ear = gr.polygon(geo["ears"][1])
    c.part(near_ear, spec.skin if is_rat else spec.fur, seed + 30)
    inner = erode(near_ear, 1 if s == 1 else 2)
    c.pixels(inner & shift(inner, 1, 1), (spec.skin.shades[2] if is_rat else WOLF_SADDLE.shades[2]))
    if "scars" in spec.extras:
        _scars(c, gr, geo, spec)
    if "crown" in spec.extras:
        _crown(c, gr, geo, spec, seed, lying)
    c.finish()
    if is_rat and not lying:
        # Whiskers: pale pixels past the snout, over the outline.
        lx, ly = lerp(geo["lip"], geo["hinge"], 0.25)
        for dx, dy in ((1.0, -0.6), (2.0, -0.9), (1.0, 0.6), (2.0, 1.0)):
            c.rgba[gr.px(lx + dx * s, ly + dy * s) & ~c.mask] = (*WHISKER, 255)
    return c


def _thigh(c, gr, thigh, fur, seed):
    """A thigh blends into the trunk: no outline of its own, only a crease along its front."""
    if not thigh.any():
        return
    ys, xs = np.nonzero(thigh)
    cx, cy = xs.mean(), ys.mean()
    crease = dilate(thigh) & ~thigh & c.mask & (gr.xx > cx + 0.5) & (gr.yy < cy + (ys.max() - cy) * 0.6)
    c.part(thigh, fur, seed, outline=False)
    c.pixels(crease, fur.inner_line())
    c.fur(thigh, seed + 1, 0.12)


def _tail_mask(gr, pts, radii):
    m = gr.blank()
    for k in range(len(pts) - 1):
        m |= gr.capsule([pts[k], pts[k + 1]], radii[k], radii[k + 1])
    return m


def _along(pts, t):
    lengths = [math.dist(pts[k], pts[k + 1]) for k in range(len(pts) - 1)]
    d = t * sum(lengths)
    for k, l in enumerate(lengths):
        if d <= l:
            return lerp(pts[k], pts[k + 1], d / l if l else 0)
        d -= l
    return pts[-1]


def _cape(c, gr, geo, spec, seed, lying):
    """The rat king's torn mantle over its back and flank, with a ragged hem and a pale fur collar."""
    s = spec.scale
    tr = geo["trunk"]
    # Trunk outline indices (RAT): 3..7 run along the back from the rump to the neck.
    back = [tr[k] for k in (4, 5, 6, 7)]
    neck = tr[7]
    hem_y = max(p[1] for p in tr) - 4.2 * s
    left = back[0][0] - 0.6 * s
    right = neck[0] - 0.4 * s
    hem = []
    n = 8
    for k in range(n + 1):
        x = right + (left - right) * k / n
        hem.append((x, hem_y - [0.0, 1.2, 0.2, 1.6, 0.4, 1.0, 0.0, 1.4, 0.6][k] * s))
    poly = [(p[0], p[1] - 0.8 * s) for p in back] + [(neck[0] + 0.6 * s, neck[1] + 1.0 * s)] + hem
    cape = gr.polygon(poly)
    c.part(cape, CAPE, seed + 40)
    folds = cape & (np.floor(gr.xx / (2.0 * s)) % 2 == 0) & (gr.yy > back[1][1] + 2 * s)
    c.pixels(folds & erode(cape), CAPE.shades[2])
    ruff = gr.capsule([(neck[0] - 0.2 * s, neck[1] - 1.0 * s), (neck[0] + 0.4 * s, neck[1] + 1.6 * s),
                       (neck[0] - 0.4 * s, hem_y - 0.6 * s)], 1.0 * s, 0.7 * s) & dilate(cape, 2)
    c.part(ruff, COLLAR, seed + 41)
    spots = ruff & (np.floor(gr.yy / 3) % 2 == 0) & (np.floor(gr.xx) % 3 == 0) & erode(ruff)
    c.pixels(spots, (40, 36, 36))


def _crown(c, gr, geo, spec, seed, lying):
    """A small dented gold crown, sitting crooked between the ears; it slips off when the king falls."""
    s = spec.scale
    hp = geo["head"]
    top = hp[2]   # the skull's top
    cx, base_y = top[0] - 0.2 * s, top[1] + 0.6 * s
    pts = [(cx - 2.4 * s, base_y + 0.6 * s), (cx + 2.4 * s, base_y - 0.2 * s), (cx + 2.6 * s, base_y - 3.0 * s),
           (cx + 1.4 * s, base_y - 1.6 * s), (cx + 0.2 * s, base_y - 3.6 * s), (cx - 0.9 * s, base_y - 1.4 * s),
           (cx - 2.4 * s, base_y - 2.6 * s)]
    if lying:
        pivot = (cx + 3 * s, base_y + 2.0 * s)
        pts = [_move(rotate(p, pivot, 70), 0.6 * s, 0) for p in pts]
    crown = gr.polygon(pts)
    c.part(crown, GOLD, seed + 50)
    if not lying:
        band = crown & (gr.yy > base_y - 1.1 * s)
        c.pixels(band & erode(crown), GOLD.shades[2])
        c.pixels(gr.px(cx, base_y - 0.4 * s) | gr.px(cx + 1, base_y - 0.4 * s), GEM)


def _scars(c, gr, geo, spec):
    """Old scars across the flank and the brow: a fighter, not a pet."""
    s = spec.scale
    tr = geo["trunk"]
    mid = lerp(tr[5], tr[11], 0.35)
    scar = gr.capsule([(mid[0] - 1.8 * s, mid[1] - 0.8 * s), (mid[0] + 1.2 * s, mid[1] + 1.4 * s)], 0.35 * s)
    c.pixels(scar & c.mask, spec.skin.shades[2])
    ex, ey = geo["eye"]
    c.pixels(gr.capsule([(ex - 1.0 * s, ey - 2.0 * s), (ex + 0.8 * s, ey + 1.6 * s)], 0.3 * s) & c.mask & ~gr.px(ex, ey),
             spec.skin.shades[2])


# ---- sheets ----------------------------------------------------------------------------------------------------

SEEDS = {"rat": 81, "rat_king": 82, "wolf": 83}
PAD = 2


def render(spec, clip, i, seed):
    """One frame, set on the ground: drawn on a taller canvas, then cut so its lowest pixel (the paws' outline,
    or a falling body's) is the frame's bottom row: the pivot stays at the feet and nothing sinks or floats."""
    import dataclasses
    extra = 12 * int(spec.scale)
    tall = draw(dataclasses.replace(spec, h=spec.h + extra), pose_of(spec, clip, i), seed)
    low = int(np.nonzero(tall.mask.any(axis=1))[0].max())
    rgba = np.pad(tall.rgba, ((spec.h, 0), (0, 0), (0, 0)))[low + 1:low + 1 + spec.h]
    out = BeastCanvas(spec.w, spec.h)
    out.rgba = rgba
    return out


def frames(name):
    spec = SPECS[name]
    for clip, count in CLIPS:
        for i in range(count):
            yield clip, i, render(spec, clip, i, SEEDS[name] + i)


def write(art_root, names=tuple(SPECS)):
    """One sheet per beast, one row per clip; each frame is cut at its body's top (the health bar sits right
    above the first idle frame), its full width, its bottom at the feet (pivot bottom center)."""
    import json
    from pathlib import Path
    out = Path(art_root) / "Units"
    out.mkdir(parents=True, exist_ok=True)
    manifest = {"pixelsPerUnit": 128, "pivot": [0.5, 0.0], "filter": "point", "attackHitFrame": ATTACK_HIT_FRAME,
                "clips": dict(CLIPS), "frameRates": FRAME_RATES, "sheets": {}}
    for name in names:
        spec = SPECS[name]
        fw, fh = spec.w * SCALE, spec.h * SCALE
        cell_w, cell_h = fw + PAD, fh + PAD
        width = max(n for _, n in CLIPS) * cell_w
        height = len(CLIPS) * cell_h
        im = Image.new("RGBA", (width, height))
        rects = []
        rows = {c: r for r, (c, _) in enumerate(CLIPS)}
        for clip, i, canvas in frames(name):
            mask = canvas.mask
            problems = []
            if mask[:, 0].any() or mask[:, -1].any():
                problems.append("touches a side")
            if mask[0].any():
                problems.append("touches the top")
            if not mask[-1].any():
                problems.append("floats above the bottom row")
            if problems:
                print(f"{name} {clip} {i}: {', '.join(problems)}")
            top = int(np.argmax(mask.any(axis=1)))
            x, y = i * cell_w, rows[clip] * cell_h
            im.alpha_composite(canvas.image(), (x, y))
            rects.append({"name": f"{name}_{clip}_{i}", "clip": clip, "index": i, "x": x,
                          "y": height - y - fh, "width": fw, "height": (spec.h - top) * SCALE})
        im.save(out / f"{name}.png")
        manifest["sheets"][name] = {"frameWidth": fw, "frames": rects}
    (out / "beasts.manifest.json").write_text(json.dumps(manifest, indent=1), newline="\n")


if __name__ == "__main__":
    import sys
    write(sys.argv[1], sys.argv[2].split(",") if len(sys.argv) > 2 else tuple(SPECS))
