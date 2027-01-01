"""The beasts (the rats, wolf, fox, viper) as 3D models on solid.py, posed by hand.

A beast is built along x with its nose to screen right, y up, its near side to the viewer, and then turned a little to them as
a whole. Like people, it is always drawn facing right; the game mirrors it.
"""
import math
from dataclasses import dataclass, field, replace

import numpy as np

from solid import HEIGHT, WIDTH, Part, band, both, capsule, chain, ellipsoid, grow, melt, placed, project, render, rotation, scaled, shell, vec

CLIPS = {"idle": 4, "walk": 6, "attack": 5, "die": 4}
HIT_FRAMES = {"attack": [2]}
TURN = -20                   # degrees the nose is turned to the viewer
FRONT, HIND = "front", "hind"
NEAR, FAR_SIDE = 1, -1       # along z; figure.py's are along x, with the opposite signs
PAWS = {NEAR: "near paw", FAR_SIDE: "far paw"}      # Part.name
LEGS = ((FRONT, FAR_SIDE), (HIND, FAR_SIDE), (HIND, NEAR), (FRONT, NEAR))
# What is painted over the lit pixels: the letters of Beast.paint.
GLOW = {"o": (236, 120, 84), "O": (255, 96, 48), "Y": (255, 214, 130), "A": (250, 196, 70), "w": (190, 168, 146)}   # eyes
PAINTS = {"K": (16, 8, 10), "s": (196, 112, 104), "R": (206, 74, 48), **GLOW}


# ---------- how they move ----------

@dataclass(frozen=True)
class Stance:
    """Offsets (forward, up) and degrees from how a beast is built."""
    body: tuple = (0, 0)
    pitch: float = 0         # the nose up
    head: tuple = (0, 0)     # on top of the body's
    nod: float = 0           # the nose down
    jaw: float = 0           # 0 shut .. 1 wide open
    feet: dict = field(default_factory=dict)      # (leg, side) -> (forward, up)
    tail: float = 0          # -1 .. 1, swung to the viewer
    lift: float = 0          # the tail raised
    ears: float = 0          # 0 up .. 1 laid back
    hackles: float = 0
    fall: float = 0          # 0 standing .. 1 on its side


@dataclass(frozen=True)
class Gait:
    spread: dict             # the feet of a standing beast, as Stance.feet
    stride: float
    step: float              # how high a walking foot is raised
    reach: float             # the size of its lunge
    collapse: float          # how far the body drops as the legs give way

    def stance(self, clip, i):
        return {"idle": self._idle, "walk": self._walk, "attack": self._attack, "die": self._die}[clip](i)

    def _idle(self, i):
        return Stance(body=(0, (0, -.35, -.7, -.35)[i]), head=(0, (0, 0, .3, .3)[i]), feet=self.spread,
                      tail=(0, .25, .5, .25)[i], ears=(0, 0, 0, .25)[i])

    def _walk(self, i):
        phase = i / CLIPS["walk"] * 2 * math.pi
        feet = {}
        for leg, side in LEGS:      # a trot: the legs move in diagonal pairs
            turn = phase + (0 if (leg == FRONT) == (side == NEAR) else math.pi)
            feet[leg, side] = self.stride * math.sin(turn), self.step * max(0, math.cos(turn))
        sway = math.sin(2 * phase)
        return Stance(body=(0, .3 - .9 * abs(math.sin(phase))), pitch=1.5 * sway, head=(0, .4 * sway), nod=2 * sway, feet=feet, tail=math.sin(phase))

    def _attack(self, i):
        """Crouched, up at the prey, the bite, and back."""
        by = lambda forward, up: (forward * self.reach, up * self.reach)

        def paws(forward, up=0.0):
            return {(FRONT, NEAR): by(forward, up), (FRONT, FAR_SIDE): (forward * self.reach * 1.15 + (.6 if up else 0), up * self.reach * .7)}
        return (Stance(body=by(-1.8, -1.6), pitch=-5, head=by(-1.2, -.6), nod=10, jaw=.25, tail=.3, lift=.4, ears=.8, hackles=.6),
                Stance(body=by(2.6, 1.6), pitch=13, head=by(1.6, 1.2), nod=-14, jaw=1, lift=1, ears=1, hackles=1,
                       feet={**paws(5.4, 4.0), (HIND, NEAR): (-.6, 0), (HIND, FAR_SIDE): (-.6, 0)}),
                Stance(body=by(4.4, -.6), pitch=-3, head=by(2.8, -.6), nod=10, jaw=.42, lift=1, ears=1, hackles=1,
                       feet={**paws(5.6), (HIND, NEAR): (-1.4, 0), (HIND, FAR_SIDE): (-.4, 0)}),
                Stance(body=by(2.6, -.8), pitch=-3, head=by(1.0, -.6), nod=14, jaw=.3, lift=.5, ears=.8, hackles=.7, feet=paws(3.2)),
                Stance(body=by(.8, -.2), nod=4, jaw=.1, lift=.2, ears=.4, hackles=.3, feet=paws(.8)))[i]

    def _die(self, i):
        """Struck, the legs give way, over onto its side."""
        return (Stance(body=(-1.4, -.6), pitch=6, head=(-.6, 1.4), nod=-20, jaw=.8, tail=.4, lift=.8, ears=1),
                Stance(body=(-.6, -self.collapse), pitch=-6, head=(0, -2.0), nod=14, jaw=.5, ears=1, fall=.28,
                       feet={(FRONT, NEAR): (2.4, 0), (HIND, NEAR): (-2, 0)}),
                Stance(head=(0, -1.0), nod=8, jaw=.45, ears=1, fall=.8,
                       feet={(FRONT, NEAR): (1.6, .6), (HIND, NEAR): (-1, .4), (FRONT, FAR_SIDE): (-1, .4)}),
                Stance(head=(0, -1.8), nod=10, jaw=.4, ears=1, fall=1,
                       feet={(FRONT, NEAR): (1.2, 1.0), (HIND, NEAR): (-1.4, .8), (FRONT, FAR_SIDE): (-1.6, .8), (HIND, FAR_SIDE): (1, .6)}))[i]


# ---------- a beast being built ----------

def fur_locks(depth, density=1.0, bias=0.0):
    """Tufts of fur as a texture fixed to the body."""
    def texture(p, x, y):
        along = (p[..., 0] * .95 + p[..., 1] * .62) * density
        across = (p[..., 1] - p[..., 0] * .22) * density
        wave = np.sin(along * 1.25 + 1.7 * np.sin(across * .62)) + .55 * np.sin(across * 1.35 + along * .4)
        return bias + depth * np.where(wave > .55, .55, np.where(wave < -.75, -1, 0))
    return texture


class Beast:
    """The parts of a beast in one stance: the trunk pitches about its middle, the head and the jaw move on it."""

    def __init__(self, stance, middle, head_size=1.0):
        self.stance, self.head_size, self.parts, self.paints = stance, head_size, [], []
        self.is_down = stance.fall > .6       # it lies: the eyes are shut
        self.middle, self.trunk_axes = vec(0, middle, 0), rotation(roll=stance.pitch)

    def add(self, material, shape, **looks):
        self.parts.append(Part(material, shape, **looks))

    def at(self, *point):
        """A point of the trunk where the stance takes it."""
        return self.trunk_axes @ (vec(*point) - self.middle) + self.middle + vec(*self.stance.body, 0)

    def foot(self, leg, side, x, y, z):
        forward, up = self.stance.feet.get((leg, side), (0, 0))
        return vec(x + forward, y + up, z)

    def hold_head(self, center, nod, chin):
        """Where the head is and how far it hangs in every stance. chin: its lowest point, which stops at the ground."""
        self.head = self.at(*center) + vec(*self.stance.head, 0)
        self.head_axes = rotation(roll=-self.stance.nod - nod)
        if not self.is_down:
            height = (self.head + self.head_axes @ vec(*chin))[1]
            self.head = self.head + vec(0, max(0, -height), 0)

    def on_head(self, shape):
        return placed(scaled(shape, self.head_size), self.head, self.head_axes)

    def on_jaw(self, shape, hinge, width):
        """width: the degrees of a wide open jaw."""
        return self.on_head(placed(placed(shape, -vec(*hinge)), hinge, rotation(roll=-width * self.stance.jaw)))

    def paint(self, point, *rows):
        """Pixels drawn over the head, the top left one at the point: a letter of PAINTS each, a dot leaves the fur."""
        self.paints.append((self.head + self.head_axes @ vec(*point) * self.head_size, rows))

    def done(self, lying, size=1.0, roll=74):
        """The parts and their painter (solid.render), scaled and turned to the viewer; a falling beast rolls onto its far side.

        lying: how far it moves (up, to the viewer) to lie on the ground; roll: the degrees it rolls.
        """
        fall = self.stance.fall
        axes = rotation(TURN + 6 * fall) @ rotation(pitch=-roll * fall)
        origin = vec(0, *lying) * math.sin(math.radians(roll * fall)) * size
        parts = [_grown(part, size).moved(origin, axes) for part in self.parts]
        paints = [(project(origin + axes @ (point * size)), rows) for point, rows in self.paints]

        def painter(color, owner):
            for (column, row), rows in paints:
                for y, line in enumerate(rows, row):
                    for x, letter in enumerate(line, column):
                        if letter != "." and 0 <= y < HEIGHT and 0 <= x < WIDTH and owner[y, x] >= 0:
                            color[y, x, :3] = PAINTS[letter]
        return parts, painter


def _grown(part, size):
    texture = part.texture
    return replace(part, shape=scaled(part.shape, size), texture=texture and (lambda p, x, y: texture(p / size, x, y)))


# ---------- the rats ----------

@dataclass(frozen=True)
class RatBuild:
    fur: str
    rump: tuple              # the middles and radii of the two halves of the trunk
    rump_radii: tuple
    chest: tuple
    chest_radii: tuple
    head: tuple
    lying: tuple             # Beast.done
    tufts: tuple = ()        # where along the back the fur stands up
    size: float = 1.0
    locks: float = 1.0       # the density of the fur's texture: the bigger the beast, the finer
    tail_rings: float = 2.2
    fang: tuple = (.2, .8)   # length and thickness
    ear: float = 2.6
    ear_shift: tuple = (0, 0, 0)     # the near one; the far one mirrors it


RAT = RatBuild("rat_fur", (-6.4, 8.0, 0), (7.2, 7.4, 6.4), (4.4, 7.4, 0), (5.6, 5.8, 5.2),
               head=(12.6, 8.8, 0), lying=(4.0, 5.6), tufts=(-8, -4.4, -.8, 2.8))
BIG_RAT = replace(RAT, lying=(4.6, 5.6), fur="big_rat_fur", size=1.42, locks=1.3, fang=(1.0, 1.0), ear=2.3, tail_rings=2.5,
                  tufts=(-10, -7.4, -4.8, -2.2, .4, 3.0))
RAT_KING = RatBuild("rat_king_fur", (-6.2, 8.8, 0), (7.6, 8.0, 7.0), (4.6, 8.4, 0), (6.6, 6.8, 6.2), head=(13.0, 9.0, 0), lying=(5.0, 6.2),
                    size=2.0, locks=1.55, tail_rings=2.8, fang=(.9, 1.0), ear=2.1, ear_shift=(-1.2, -.9, .5))


def rat(stance):
    beast, _ = _rat(RAT, stance)
    if not beast.is_down:
        beast.paint((3.0, 2.2, 4.2), "oK", "KK")
    return beast.done(RAT.lying)


def big_rat(stance):
    beast, _ = _rat(BIG_RAT, stance)
    for i in range(4):      # a bare scar on the haunch
        beast.paint((-17.6 + 1.0 * i, -1.0 + .8 * i, 6.0), "s")
    if not beast.is_down:
        beast.paint((3.0, 2.4, 4.2), "KKK", "KOo", ".KK")
    return beast.done(BIG_RAT.lying, BIG_RAT.size)


def rat_king(stance):
    beast, trunk = _rat(RAT_KING, stance)
    _mantle(beast, trunk)
    _crown(beast)
    for i in range(-3, 4):      # a scar across the eye
        beast.paint((3.2 + .4 * i, 1.6 + 2.6 / 3 * i, 4.1), "s")
    if not beast.is_down:
        for i in range(6):      # a scowling brow
            beast.paint((2.2 + .5 * i, 3.0 - .35 * i, 4.2), "K")
        beast.paint((2.6, 1.9, 4.0), "KKK", "KYO", "KOO")
    return beast.done(RAT_KING.lying, RAT_KING.size)


def _rat(build, stance):
    """What both rats are, and the shape of the trunk."""
    beast = Beast(stance, middle=7.5)
    beast.hold_head(build.head, nod=6, chin=(7.9, -4.9 - build.fang[0], .6))
    rump, chest = beast.at(*build.rump), beast.at(*build.chest)
    trunk = melt(3.0, ellipsoid(rump, build.rump_radii), ellipsoid(chest, build.chest_radii), capsule(rump, chest, 6.0, 5.2))
    for leg, side in LEGS:
        _rat_leg(beast, build, leg, side)
    beast.add(build.fur, trunk, texture=fur_locks(.17, build.locks, -.04))
    underside = lambda p: p[..., 1] - 3.9 - stance.body[1] - .35 * np.sin(p[..., 0] * 1.6)
    beast.add("rat_belly", both(grow(trunk, .25), underside), bias=-.02, is_lined=False)
    if build.tufts:
        beast.add(build.fur, melt(.6, *(_tuft(beast, x) for x in build.tufts)), bias=-.10, is_lined=False)
    neck = melt(2.0, capsule(beast.at(build.chest[0] + 1, build.chest[1] + 1, 0), beast.head, 5.2, 4.2), ellipsoid(beast.head, (3, 3, 3)))
    beast.add(build.fur, neck, texture=fur_locks(.15, build.locks, -.03), is_lined=False)
    _rat_head(beast, build)
    _rat_tail(beast, build)
    return beast, trunk


def _tuft(beast, x):
    slope = abs(x + 4)
    return capsule(beast.at(x, 13.4 - .16 * slope, 0), beast.at(x - 2.6, 14.8 - .2 * slope + beast.stance.hackles, 0), 1.6, .4)


def _rat_leg(beast, build, leg, side):
    """Short, a bare pink foot under the fur."""
    shade = -.16 if side == FAR_SIDE else 0
    if leg == FRONT:
        shoulder, foot = beast.at(6.4, 5.4, side * 3.6), beast.foot(leg, side, 8.4, 1.2, side * 3.78)
        elbow = (shoulder + foot) / 2 + vec(-1.2, -.2, side * .4)
        beast.add(build.fur, capsule(shoulder, elbow, 2.4, 1.7), bias=shade)
        beast.add("bare_skin", melt(.5, capsule(elbow, foot, 1.25, 1.0), capsule(foot, foot + vec(2.0, -.3, .2), 1.1, .8)),
                  bias=shade - .04, name=PAWS[side])
        return
    foot = beast.foot(leg, side, -3.4, 1.1, side * 5.06)
    haunch = beast.at(-5.6, 6.4, side * 3.96) + vec(.6 + beast.stance.feet.get((leg, side), (0, 0))[0] * .3, -1.4, side * .8)
    beast.add(build.fur, ellipsoid(haunch, (4.4, 4.6, 2.4)), bias=shade + .02, texture=fur_locks(.16, build.locks), is_lined=not beast.is_down)
    beast.add("bare_skin", capsule(foot - vec(2.4, 0, 0), foot + vec(2.4, -.2, .2), 1.15, .9), bias=shade - .02, name=PAWS[side])


def _rat_head(beast, build):
    stance, on_head = beast.stance, beast.on_head
    skull = melt(1.6, ellipsoid((0, .4, 0), (5.0, 4.7, 4.7)), capsule((2.6, -.4, 0), (8.2, -2.0, 0), 3.2, 1.55))
    beast.add(build.fur, on_head(skull), bias=.04, keeps_lone_pixels=True)
    cheeks = melt(.8, ellipsoid((6.8, -2.5, .8), (2.6, 1.3, 1.7)), ellipsoid((1.6, -2.6, 2.4), (2.8, 1.6, 2.0)))
    beast.add("rat_belly", on_head(cheeks), is_lined=False)
    beast.add("bare_skin", on_head(ellipsoid((9.7, -1.7, 0), (1.1, 1.0, 1.1))), bias=.06)
    beast.add("rat_belly", beast.on_jaw(capsule((1.6, -3.6, 0), (6.6, -4.0, 0), 1.9, .9), hinge=(.6, -2.8, 0), width=34), bias=-.10)
    if stance.jaw > .2:
        beast.add("mouth", on_head(ellipsoid((3.4, -3.4, .2), (3.2, 1.2 + 1.6 * stance.jaw, 1.7))), is_lined=False)
    length, thickness = build.fang
    beast.add("tooth", on_head(capsule((8.0, -3.0, .5), (7.9, -4.6 - length, .6), .6 * thickness, .35)), bias=.1, is_lined=False)
    for side in (FAR_SIDE, NEAR):       # round ears, pink inside
        root = vec(-1.8 - 1.6 * stance.ears, 5.6 - 1.6 * stance.ears, side * 3.4) + vec(*build.ear_shift) * (1, 1, side)
        axes = rotation(yaw=22 + side * 10, pitch=-8, roll=18 + 40 * stance.ears)
        ear = lambda center, radii: on_head(placed(ellipsoid(center, radii), root, axes))
        shell_shape = ear((0, 0, 0), (build.ear, build.ear + .5, .9))
        if side == FAR_SIDE:
            beast.add("bare_skin", shell_shape, bias=-.12)
        else:
            beast.add(build.fur, shell_shape, bias=.04)
            beast.add("bare_skin", ear((.2, -.1, .7), (build.ear - .9, build.ear - .5, .7)), bias=.04, is_lined=False)


def _rat_tail(beast, build):
    swing, lift, root = beast.stance.tail, beast.stance.lift, build.rump[1] - 3.4
    points = [beast.at(-12.4, root, 0), beast.at(-16.2, root - 2.6 + lift, swing), vec(-19.6, 1.5 + 2.2 * lift, 1 + 2.2 * swing),
              vec(-22.6, 2.4 + 3.6 * lift, 2.2 + 1.4 * swing), vec(-23.8, 5.2 + 4.0 * lift, 2.2)]
    rings = lambda p, x, y: -.16 * (np.sin(p[..., 0] * build.tail_rings) > .45)
    beast.add("bare_skin", chain(points, [1.8, 1.4, 1.15, .9, .5]), texture=rings, bias=-.02)


def _mantle(beast, trunk):
    """Torn along the hem and the back, a fur collar around the neck."""
    forward, up = beast.stance.body
    hem = lambda p: 7.4 - .28 * p[..., 0] + up + 1.2 * np.sin(p[..., 0] * 1.35) + .9 * np.sin(p[..., 0] * 3.1 + 1) - p[..., 1]
    back = lambda p: -7.4 + np.sin(p[..., 1] * 1.7) - p[..., 0]
    front = lambda p: p[..., 0] - 7.0 - forward

    def folds(p, x, y):
        fold = .10 * np.sin(p[..., 0] * 1.15 + p[..., 1] * .45 + 1.2 * np.sin(p[..., 1] * .5)) - .10
        return fold - .30 * (np.sin(p[..., 0] * .9 + 2) * np.sin(p[..., 1] * 1.1 + 1) > .86)      # stains
    beast.add("mantle", both(grow(trunk, 1.0), hem, back, front), texture=folds)
    beast.add("leather", both(grow(trunk, 1.15), lambda p: np.abs(hem(p) + .55) - .38, back, front), bias=-.02, is_lined=False)
    neck, tilt = beast.at(8.0, RAT_KING.chest[1] + 1.1, 0), rotation(roll=-14)
    ring = [neck + tilt @ vec(0, 6.0 * math.cos(turn), 5.9 * math.sin(turn)) for turn in np.arange(14) * math.pi / 7]
    specks = lambda p, x, y: -.55 * ((x // 2 * 5 + y // 2 * 3) % 11 == 0)
    beast.add("cord", melt(.5, *[ellipsoid(center, (1.7, 1.7, 1.7)) for center in ring]), bias=-.08, texture=specks)


def _crown(beast):
    """Crooked; it slips off a falling head and drops to the ground beside it."""
    if beast.stance.fall == 1:
        origin, axes = (17.0, -12.1, .9), rotation(yaw=59, pitch=78, roll=2)
    elif beast.is_down:
        origin, axes = (9.4, 3.1, 2.0), rotation(yaw=22, pitch=68, roll=-23)
    else:
        origin, axes = (.6, 6.0, -.3), rotation(roll=14, pitch=10)
    on_crown = lambda shape: beast.on_head(placed(shape, origin, axes))
    from_axis = lambda p: np.hypot(p[..., 0], p[..., 2])

    def points(p):
        between = np.abs(np.mod(np.arctan2(p[..., 2], p[..., 0]) / (2 * math.pi) * 6 + .25, 1) - .5) * 2      # 0 at a point's tip
        return np.maximum(np.maximum(np.abs(from_axis(p) - 3.0) - .4, .6 - p[..., 1]), (p[..., 1] - 4.4 + 3.6 * between) * .5)
    beast.add("gold", on_crown(both(shell(lambda p: from_axis(p) - 2.9, .45), band(-1.4, 1.0))), bias=.04)
    beast.add("gold", on_crown(points), bias=.08, is_lined=False)
    beast.add("red", on_crown(ellipsoid((.9, -.2, 3.0), (.8, .8, .5))), bias=.35)


# ---------- the wolf and the fox ----------

@dataclass(frozen=True)
class DogBuild:
    fur: str
    back: str                # the saddle, the crown of the head, the backs of the ears
    belly: str               # the throat and the cheeks too
    paws: str
    tail_tip: str
    tail_radii: tuple
    tip: tuple               # where the tip's color begins on the tail's last link (0 .. 1) and its thickness there and at the end
    brush: tuple = (0, 0)    # how far (forward, up) the tail's end is carried from the wolf's hanging one
    slim: float = 1.0        # the thickness of the trunk and the legs
    neck: float = 1.0
    mane: float = 1.0        # how far the ragged back stands up
    belly_line: float = 14.2
    muzzle: tuple = (3.1, 1.9)
    head_size: float = 1.12
    ear: tuple = (6.6, 2.5)  # height and thickness
    size: float = 1.0
    is_lop: bool = False     # the ears hang


WOLF = DogBuild("wolf_fur", "wolf_back", "wolf_belly", "wolf_belly", "wolf_back", (2.2, 3.1, 3.0, 1.1), (.65, 2.2, 1.0))
FOX = DogBuild("fox_fur", "fox_back", "fox_belly", "fox_paws", "fox_belly", (2.0, 3.8, 4.7, 1.5), (.05, 4.75, 1.8), brush=(-10.0, 1.5), slim=.8, neck=.84, mane=.25, belly_line=13.6,
               muzzle=(2.7, 1.2), head_size=1.2, ear=(8.2, 2.9), size=.76)


DOG = DogBuild("dog_fur", "dog_back", "dog_belly", "dog_belly", "dog_belly", (1.9, 1.8, 1.6, .9), (.5, 1.6, .9), brush=(-3.0, 9.0), slim=.74, neck=.78, mane=.12, belly_line=13.9,
               muzzle=(2.9, 1.75), head_size=1.12, ear=(6.0, 2.3), size=.86, is_lop=True)


def wild_dog(stance):
    """A farm dog gone wild: lean, short-haired, hanging ears, a torn collar still round its neck."""
    return _dog(DOG, stance, _collar)


def _collar(beast):
    """What is left of a collar: a blue strap round the neck with a chewed-off end."""
    middle = beast.at(10.6, 20.6, 0) * .4 + (beast.head + vec(-1.6, -2.4, 0)) * .6
    way = rotation(roll=-38)
    ring = lambda p: (lambda q: np.maximum(np.hypot(q[..., 1], q[..., 2] * 1.1) - 6.2, np.abs(q[..., 0]) - 1.15))((p - middle) @ way)
    beast.add("blue", ring, bias=.12)
    end = middle + way @ vec(0, -3.6, 5.0)
    beast.add("blue", capsule(end, end + vec(-.4, -4.6, .6), 1.0, .7), bias=.06)


def wolf(stance):
    return _dog(WOLF, stance)


def fox(stance):
    return _dog(FOX, stance)


def _dog(build, stance, collar=None):
    slim = build.slim
    beast = Beast(stance, middle=18, head_size=build.head_size)
    beast.hold_head((18.0, 26.4, 0), nod=4, chin=(8.8, -6.0, 0))
    for leg, side in LEGS:
        _dog_leg(beast, build, leg, side)
    trunk = melt(3.4, ellipsoid(beast.at(-10.4, 18.0, 0), (5.6, 5.8 * slim, 4.8 * slim)), ellipsoid(beast.at(8.2, 18.6, 0), (7.0, 7.6 * slim, 5.6 * slim)),
                 capsule(beast.at(-9, 18.6, 0), beast.at(6, 18.6, 0), 4.5 * slim, 5.4 * slim))
    beast.add(build.fur, trunk, texture=fur_locks(.17, .9, -.05))
    underside = lambda p: p[..., 1] - build.belly_line - stance.body[1] - .7 * np.sin(p[..., 0] * 1.2) - .09 * np.abs(p[..., 0])
    beast.add(build.belly, both(grow(trunk, .3), underside), texture=fur_locks(.12), bias=-.05, is_lined=False)
    _dog_back(beast, build)
    _dog_neck(beast, build)
    if collar:
        collar(beast)
    _dog_head(beast, build)
    swing, lift, (back, up) = stance.tail, stance.lift, build.brush
    tail = [beast.at(-14.6, 20.0, 0), beast.at(-19.0, 17.6 + 2 * lift, swing),
            beast.at(-21.6 + back * .6, 12.0 + 5 * lift + up * .5, 1.4 * swing), beast.at(-22.2 - lift + back, 6.4 + 7 * lift + up, 1.8 * swing)]
    beast.add(build.fur, chain(tail, build.tail_radii), texture=fur_locks(.18, .9, -.04))
    start, thick, thin = build.tip
    tip = capsule(tail[2] * (1 - start) + tail[3] * start, tail[3], thick, thin)
    beast.add(build.tail_tip, tip, is_lined=False)
    return beast.done((4.6, 12.4), build.size, roll=82)


def _dog_leg(beast, build, leg, side):
    shade, (forward, up) = -.17 if side == FAR_SIDE else 0, beast.stance.feet.get((leg, side), (0, 0))
    if leg == FRONT:
        foot = beast.foot(leg, side, 9.4, 1.7, side * 3.36)
        elbow = beast.at(7.6, 11.4, side * 3.2) * .7 + (foot + vec(-1.2, 9.4, 0)) * .3
        joints, radii = [beast.at(8.6, 16.0, side * 3.2), elbow, foot + vec(-.3 - up * .5, 4.4 + up * .2, 0)], (3.6, 2.4, 1.6)
    else:
        foot = beast.foot(leg, side, -10.8, 1.7, side * 3.36)
        knee = beast.at(-7.6, 11.6, side * 3.2) + vec(forward * .35, up * .4, side * .3)
        joints, radii = [beast.at(-10.4, 17.0, side * 3.2), knee, foot + vec(-2.4 - up * .3, 5.6 + up * .2, 0)], (4.6, 3.1, 1.7)
    radii = [radius * build.slim for radius in radii]
    beast.add(build.fur, chain(joints, radii), bias=shade - .02, texture=fur_locks(.12, .9), is_lined=side == NEAR)
    beast.add(build.paws, capsule(joints[2] * .75 + joints[1] * .25, foot, 1.75 * build.slim, 1.55 * build.slim), bias=shade - .06, is_lined=False)
    paw = melt(.5, ellipsoid(foot + vec(.8, -.3, 0), (2.3, 1.4, 1.9)), ellipsoid(foot, (1.6, 1.6, 1.6)))
    beast.add(build.paws, paw, bias=shade - .08, is_lined=False, name=PAWS[side])


def _dog_back(beast, build):
    """The dark saddle and the ragged mane."""
    drop = 7.6 * (1 - build.slim)      # a slimmer back lies lower
    ridge = chain([beast.at(-15, 21.4 - drop, 0), beast.at(-7, 22.6 - drop, 0), beast.at(2, 23.4 - drop, 0), beast.at(8, 25.4 - drop, 0)], [1.6, 2.6, 3.4, 4.2])
    spikes = []
    for x in (-9, -5, -1, 3, 7, 10.6):
        rise = max(0, x + 4)
        spikes.append(capsule(beast.at(x, 24.0 + .16 * rise - drop, 0), beast.at(x - 3.2, 24.0 + build.mane * (1.6 + .22 * rise + 1.6 * beast.stance.hackles) - drop, 0), 1.9, .35))
    beast.add(build.back, melt(1.0, ridge, *spikes), texture=fur_locks(.17, .9, -.02), is_lined=False)


def _dog_neck(beast, build):
    head = beast.head
    beast.add(build.fur, capsule(beast.at(8.6, 20.6, 0), head + vec(-1.6, -.6, 0), 6.8 * build.neck, 5.2 * build.neck), texture=fur_locks(.18, .9, -.03), is_lined=False)
    ruff = [capsule(head + vec(-2.0 + i * .4, -2.0 - 1.9 * i, 2.6), head + vec(-3.2 + i * .7, -5.4 - 2.4 * i, 3.6), 2.8, .8) for i in range(4)]
    throat = capsule(beast.at(12.0, 15.6, 1.4), head + vec(-.4, -3.2, 1.4), 3.8 * build.neck, 3.4 * build.neck)
    beast.add(build.belly, melt(1.0, throat, *ruff), texture=fur_locks(.16, .9, -.03), is_lined=False)


def _dog_head(beast, build):
    stance, on_head = beast.stance, beast.on_head
    on_jaw = lambda shape: beast.on_jaw(shape, hinge=(1, -3.4, 0), width=36)
    skull = melt(1.6, ellipsoid((0, .6, 0), (5.6, 5.2, 5.2)), capsule((3.6, -.4, 0), (10.4, -2.0, 0), *build.muzzle))
    beast.add(build.fur, on_head(skull), bias=.02, keeps_lone_pixels=True)
    beast.add(build.back, on_head(both(grow(skull, .25), lambda p: 2.4 - .32 * p[..., 0] - p[..., 1])), bias=.06, is_lined=False)
    cheeks = melt(1.0, ellipsoid((-.4, -2.8, 2.6), (4.2, 2.6, 3.2)), capsule((4, -2.6, .7), (9.8, -3.2, .5), 2.1, 1.4))
    beast.add(build.belly, on_head(cheeks), bias=.04, is_lined=False)
    beast.add("nose", on_head(ellipsoid((11.9, -1.2, 0), (1.5, 1.25, 1.5))), bias=.02)
    beast.add(build.belly, on_jaw(capsule((2.0, -4.4, 0), (8.8, -4.9, 0), 2.1, 1.1)), bias=-.12)
    if stance.jaw > .2:
        beast.add("mouth", on_head(ellipsoid((5.4, -4.6, .2), (4.0, 1.0 + 1.9 * stance.jaw, 1.8))), is_lined=False)
        for x, length in ((9.6, 2.0), (7.2, 1.1), (5.2, 1.0)):
            beast.add("tooth", on_head(capsule((x, -4.2, 1.2), (x - .2, -4.6 - length, 1.3), .65, .3)), bias=.12, is_lined=False)
        beast.add("tooth", on_jaw(capsule((7.8, -4.6, 1.1), (7.8, -2.9, 1.1), .6, .3)), bias=.12, is_lined=False)
    for side in (FAR_SIDE, NEAR):
        if build.is_lop:
            root, fold = vec(-1.6, 4.6, side * 3.4), vec(-2.8 - 1.8 * stance.ears, 5.4, side * 5.4)
            hang = on_head(chain([root, fold, fold + vec(-.6 - 2.4 * stance.ears, -build.ear[0], side * .8)], [1.6, build.ear[1], 1.2]))
            beast.add(build.back, hang, bias=.02 if side == FAR_SIDE else .04)
            continue
        root, tip = vec(-2.0, 4.0, side * 3.0), vec(-3.2 - 4.4 * stance.ears, 4.0 + build.ear[0] - 4.4 * stance.ears, side * 3.9)
        ear = on_head(capsule(root, tip, build.ear[1], .5))
        if side == FAR_SIDE:
            beast.add(build.back, ear, bias=.02)
        else:
            beast.add(build.fur, ear)
            inside = capsule(root * .75 + tip * .25 + vec(.5, 0, 1.5), root * .25 + tip * .75 + vec(.3, 0, .8), 1.1, .35)
            beast.add("bare_skin", on_head(inside), bias=-.2, is_lined=False)
    if not beast.is_down:
        beast.paint((2.4, 2.8, 4.6), ".KK.", "KAAK")


# ---------- the boars ----------

@dataclass(frozen=True)
class BoarBuild:
    fur: str
    bristles: str
    size: float
    hump: float = 1.0        # how high the shoulders stand
    head_size: float = 1.12
    tusk: float = 1.0        # 0: none
    leg: float = 1.0         # its thickness
    is_striped: bool = False


BOAR = BoarBuild("boar_fur", "boar_bristle", size=1.18)
YOUNG_BOAR = BoarBuild("piglet_fur", "piglet_fur", size=.74, hump=.35, head_size=1.2, tusk=0, leg=1.05, is_striped=True)


def boar(stance):
    return _boar(BOAR, stance)


def young_boar(stance):
    return _boar(YOUNG_BOAR, stance)


def _boar(build, stance):
    """A barrel on short legs, all of its weight in the shoulders, a wedge of a head carried low."""
    beast = Beast(stance, middle=13, head_size=build.head_size)
    beast.hold_head((14.6, 14.4 + .8 * (1 - build.hump), 0), nod=17, chin=(11.4, -5.2, 0))
    for leg, side in LEGS:
        _boar_leg(beast, build, leg, side)
    high = 1.8 * build.hump
    trunk = melt(3.6, ellipsoid(beast.at(-8.6, 13.0, 0), (7.4, 7.2, 6.2)), ellipsoid(beast.at(5.0, 14.2 + high * .5, 0), (8.0, 8.4 + high, 6.8)),
                 capsule(beast.at(-8, 13, 0), beast.at(5, 13.6, 0), 6.6, 7.4))
    locks = fur_locks(.18, 1.25, -.04)
    if build.is_striped:        # pale lengthwise stripes over the back
        at_rest = lambda p: p - vec(*stance.body, 0)
        stripes = lambda p: both(grow(trunk, .22), lambda q: .42 - np.sin((at_rest(q)[..., 1] - .06 * np.abs(at_rest(q)[..., 0] + 2) ** 1.3) * 1.75), lambda q: 10.6 - at_rest(q)[..., 1])(p)
        beast.add(build.fur, trunk, texture=locks)
        beast.add("piglet_stripe", stripes, bias=-.04, is_lined=False)
    else:
        beast.add(build.fur, trunk, texture=locks)
    underside = lambda p: p[..., 1] - 7.6 - stance.body[1] - .6 * np.sin(p[..., 0] * 1.3)
    beast.add(build.bristles, both(grow(trunk, .25), underside), bias=-.05, is_lined=False)
    neck = melt(2.4, capsule(beast.at(8.4, 15.4 + high * .4, 0), beast.head + vec(-1, .4, 0), 7.6, 5.6), ellipsoid(beast.head, (3, 3, 3)))
    beast.add(build.fur, neck, texture=fur_locks(.16, 1.25, -.03), is_lined=False)
    if build.hump > .5:
        _bristles(beast, build)
    _boar_head(beast, build)
    swing, lift = stance.tail, stance.lift
    tail = [beast.at(-15.2, 15.6, 0), beast.at(-17.4, 13.6 + 2.6 * lift, swing), beast.at(-17.8 - lift, 9.6 + 6.4 * lift, 1.8 * swing)]
    beast.add(build.fur, chain(tail, [1.2, .8, .7]))
    beast.add(build.bristles, ellipsoid(tail[2], (1.3, 1.8, 1.2)), is_lined=False)
    return beast.done((5.2, 7.4), build.size, roll=76)


def _boar_leg(beast, build, leg, side):
    shade, (forward, up) = -.17 if side == FAR_SIDE else 0, beast.stance.feet.get((leg, side), (0, 0))
    front = leg == FRONT
    foot = beast.foot(leg, side, 6.8 if front else -9.4, 1.5, side * 3.9)
    top = beast.at(6.0 if front else -8.8, 9.6, side * 3.6)
    joint = top * .45 + foot * .55 + vec(-.8 if front else -1.6, up * .2, 0)
    radii = [radius * build.leg for radius in ((3.6, 2.1, 1.35) if front else (4.4, 2.3, 1.35))]
    beast.add(build.fur, chain([top, joint, foot + vec(-.3, 1.2, 0)], radii), bias=shade, texture=fur_locks(.12, 1.2), is_lined=side == NEAR)
    beast.add(build.bristles, capsule(joint * .4 + foot * .6 + vec(0, .8, 0), foot + vec(-.2, 1.0, 0), 1.6 * build.leg, 1.4 * build.leg), bias=shade, is_lined=False)
    beast.add("hoof", melt(.3, ellipsoid(foot + vec(.7, -.4, .5), (1.8, 1.3, 1.0)), ellipsoid(foot + vec(.5, -.3, -.6), (1.7, 1.3, 1.0))), bias=shade, name=PAWS[side])


def _bristles(beast, build):
    """A crest from the brow to the rump, up when it is angry."""
    spikes = []
    for x in np.arange(-9, 12, 2.4):
        top = 20.2 + 3.6 * build.hump - .055 * (x - 4) ** 2
        spikes.append(capsule(beast.at(x, top - 1.6, 0), beast.at(x - 2.8, top + 1.4 + 2.6 * beast.stance.hackles, 0), 2.0, .4))
    beast.add(build.bristles, melt(.8, *spikes), texture=fur_locks(.16, 1.2, -.02), is_lined=False)


def _boar_head(beast, build):
    stance, on_head = beast.stance, beast.on_head
    on_jaw = lambda shape: beast.on_jaw(shape, hinge=(1, -3.0, 0), width=26)
    skull = melt(1.8, ellipsoid((0, .4, 0), (5.8, 5.6, 5.2)), capsule((3.4, -.6, 0), (12.0, -2.4, 0), 3.7, 2.5))
    beast.add(build.fur, on_head(skull), bias=.03, texture=fur_locks(.10, 1.3), keeps_lone_pixels=True)
    beast.add(build.bristles, on_head(both(grow(skull, .25), lambda p: 3.6 - .42 * p[..., 0] - p[..., 1])), bias=.04, is_lined=False)
    beast.add("boar_snout", on_head(placed(ellipsoid((0, 0, 0), (1.3, 2.9, 2.7)), (13.8, -2.6, 0), rotation(roll=-8))), bias=.06)
    beast.add(build.fur, on_jaw(capsule((1.6, -3.8, 0), (10.0, -4.7, 0), 2.6, 1.4)), bias=-.12)
    if stance.jaw > .2:
        beast.add("mouth", on_head(ellipsoid((6.6, -4.4, .2), (4.0, 1.0 + 1.6 * stance.jaw, 1.8))), is_lined=False)
    if build.tusk:
        for side in (FAR_SIDE, NEAR):
            beast.add("tooth", on_head(chain([(8.8, -4.4, side * 2.0), (10.4, -4.4, side * 3.4), (11.4, -.8 + build.tusk, side * 3.8)], [1.0, .95, .35])), bias=.12, is_lined=side == NEAR)
    for side in (FAR_SIDE, NEAR):
        root, tip = vec(-2.6, 4.0, side * 3.4), vec(-4.0 - 4.0 * stance.ears, 9.6 - 4.6 * stance.ears, side * 5.0)
        beast.add(build.bristles if side == FAR_SIDE else build.fur, on_head(capsule(root, tip, 2.3, .6)), bias=.03)
        if side == NEAR:
            beast.add("bare_skin", on_head(capsule(root * .7 + tip * .3 + vec(.4, 0, 1.3), root * .25 + tip * .75 + vec(.2, 0, .7), .9, .3)), bias=-.25, is_lined=False)
    if not beast.is_down:
        beast.paint((3.2, 2.2, 4.9), "KKK", ".wK") if build.tusk else beast.paint((3.0, 2.0, 4.9), "wK", "KK")


# ---------- the viper ----------

@dataclass(frozen=True)
class Coil:
    """A viper's body from the tail's tip to the neck, on the ground, and its head."""
    spine: tuple
    stance: Stance
    tongue: float = 0        # how far it is out


COIL_TURNS = 1.45


class Slither:
    """The viper has no legs: it lies coiled, crawls in waves and strikes out of the coil."""
    def stance(self, clip, i):
        return {"idle": self._idle, "walk": self._walk, "attack": self._attack, "die": self._die}[clip](i)

    def _coiled(self, neck, stance, tongue=0, loose=0.0):
        """neck: the points from the coil up to the head's back; loose: how far the coil has opened."""
        spine = [vec(-19 - 3 * loose, .8, 6.5), vec(-15 - 3 * loose, 1.2, 8.5)]
        for step in np.linspace(0, 1, 18):
            turn = math.pi * (.75 + 2 * COIL_TURNS * step)
            wide = (1 - .34 * step) * (1 + .3 * loose)
            spine.append(vec(11.5 * wide * math.cos(turn) - 1, 2.9 + 4.4 * step * (1 - .8 * loose), 9.5 * wide * math.sin(turn)))
        return Coil((*spine, *(vec(*point) for point in neck)), stance, tongue)

    def _idle(self, i):
        up = (0, .5, .9, .5)[i]
        return self._coiled([(-3, 9.4, 4), (-1.4, 12.4 + up * .6, 3), (3.4, 14.6 + up, 2)], Stance(nod=4 - 3 * up), tongue=(0, 0, 1, .5)[i])

    def _walk(self, i):
        phase = i / CLIPS["walk"] * 2 * math.pi
        spine = []
        for step in np.linspace(0, 1, 26):
            wave = 3.3 * math.pi * step - phase
            wide = .35 + .65 * min(1, step * 3) * (1 - .55 * step ** 4)
            spine.append(vec(-25 + 42 * step + 2.4 * math.sin(2 * wave) * wide, 2.9 + (0 if step < .9 else (step - .9) * 26), 9.0 * wide * math.sin(wave)))
        return Coil(tuple(spine), Stance(nod=2 + 1.5 * math.sin(phase)), tongue=(0, 0, .5, 1, .5, 0)[i])

    def _attack(self, i):
        """The neck drawn back into an S, out at the prey, the bite, and back."""
        return (self._coiled([(-6, 9.6, 3), (-8.6, 14.0, 2), (-4.0, 17.4, 2)], Stance(nod=10, jaw=.25)),
                self._coiled([(-1, 9.4, 4), (6, 12.6, 3.4), (14.6, 14.2, 3)], Stance(nod=-8, jaw=1), loose=.2),
                self._coiled([(0, 7.4, 4), (9, 8.6, 3.4), (21.4, 9.6, 3)], Stance(nod=6, jaw=.5), loose=.35),
                self._coiled([(-1, 8.4, 4), (5, 10.6, 3.4), (12.4, 11.6, 3)], Stance(nod=8, jaw=.2), loose=.2),
                self._coiled([(-3, 9.2, 4), (-.6, 12.0, 3), (4.6, 13.6, 2)], Stance(nod=6), loose=.05))[i]

    def _die(self, i):
        """Struck, it writhes, the head sinks, limp."""
        return (self._coiled([(-4, 9.4, 4), (-5, 14.4, 3), (-.6, 18.0, 2)], Stance(nod=-26, jaw=.9), loose=.1),
                self._coiled([(-1, 7.4, 5), (3, 10.0, 6), (9.6, 9.4, 6)], Stance(nod=16, jaw=.6), loose=.6),
                self._coiled([(-1, 4.0, 7), (4, 3.8, 9.6), (11.6, 4.0, 9.4)], Stance(nod=8, jaw=.4, fall=1), loose=.85),
                self._coiled([(-1, 3.4, 8), (4, 3.2, 11), (12.4, 3.6, 10.6)], Stance(nod=4, jaw=.35, fall=1), loose=1))[i]


def viper(coil):
    beast, spine = Beast(coil.stance, middle=0, head_size=.86), coil.spine
    beast.head, beast.head_axes = spine[-1] + vec(1.6, .2, 0), rotation(roll=-coil.stance.nod)
    count = len(spine)
    radii = [.5 + 2.7 * min(1, 3.2 * i / count) - .7 * max(0, i / count - .8) * 5 for i in range(count)]
    body = chain(spine, radii)
    beast.add("viper", body, texture=lambda p, x, y: -.07 * (np.sin(p[..., 0] * 2.1) * np.sin(p[..., 2] * 2.3 + p[..., 1]) > .3))
    belly = lambda p: p[..., 1] - _under(spine, p) + 1.1
    beast.add("viper_belly", both(grow(body, .1), belly), is_lined=False)
    beast.add("viper_dark", both(grow(body, .3), _zigzag(spine, radii)), is_lined=False, keeps_lone_pixels=True)
    _viper_head(beast, coil.tongue)
    # The head and the coil already lie where they should: only the turn to the viewer is left.
    beast.stance = replace(beast.stance, fall=0)
    return beast.done((0, 0), 1.12)


def _under(spine, p):
    """The height of the body's axis next to each point."""
    points = np.array(spine)
    return points[np.argmin(((p[..., None, :] - points) ** 2).sum(-1), -1), 1]


def _zigzag(spine, radii):
    """The dark band of an adder along the back, swinging from side to side."""
    top, points, side = vec(0, .8, .6), [], 1       # turned to the viewer, who looks from low down
    for i in range(2, len(spine) - 1):
        for part in (0, .5):
            place = spine[i] * (1 - part) + spine[i + 1] * part
            along = spine[i + 1] - spine[i - 1]
            across = np.cross(along, (0, 1, 0))
            turned = across / (np.linalg.norm(across) + 1e-9)
            points.append(place + radii[i] * (top + turned * side * .42))
            side = -side
    return chain(points, [.95] * len(points))


def _viper_head(beast, tongue):
    stance, on_head = beast.stance, beast.on_head
    skull = melt(1.2, ellipsoid((-.4, .2, 0), (4.0, 2.7, 4.3)), capsule((2.4, 0, 0), (6.2, -.5, 0), 2.6, 1.7))
    beast.add("viper", on_head(skull), bias=.06, keeps_lone_pixels=True)
    mark = melt(.3, capsule((-3.6, 2.6, 1.8), (1.6, 2.9, .2), .8, .6), capsule((-3.6, 2.6, -1.8), (1.6, 2.9, -.2), .8, .6))      # the V of an adder
    beast.add("viper_dark", on_head(both(grow(skull, .25), mark)), is_lined=False, keeps_lone_pixels=True)
    beast.add("viper_belly", beast.on_jaw(capsule((-1.4, -2.0, 0), (5.4, -2.2, 0), 1.6, 1.0), hinge=(-2, -1.6, 0), width=44), bias=-.04)
    if stance.jaw > .2:
        beast.add("mouth", on_head(ellipsoid((2.4, -1.9, .2), (3.6, .8 + 2.0 * stance.jaw, 1.8))), bias=.2, is_lined=False)
        beast.add("tooth", on_head(capsule((5.0, -1.6, 1.2), (4.4, -4.6, 1.3), .7, .35)), bias=.15, is_lined=False)
    if tongue:
        fork = 7.6 + 3.6 * tongue
        beast.add("tongue", on_head(chain([(6.6, -1.2, .4), (fork, -1.6, .6), (fork + 1.6, -.6, .6)], [.6, .55, .45])), is_lined=False, keeps_lone_pixels=True)
        beast.add("tongue", on_head(capsule((fork, -1.6, .6), (fork + 1.6, -2.8, .6), .55, .45)), is_lined=False, keeps_lone_pixels=True)
    if not beast.is_down:
        beast.paint((2.2, 1.7, 3.4), "KK", "YK")


# ---------- the frames ----------

RAT_GAIT = Gait(spread={(FRONT, FAR_SIDE): (1.6, 0), (HIND, FAR_SIDE): (1.4, 0)}, stride=3.0, step=1.8, reach=1.0, collapse=1.8)
WOLF_GAIT = Gait(spread={(FRONT, FAR_SIDE): (2.6, 0), (HIND, FAR_SIDE): (3.0, 0), (FRONT, NEAR): (-.6, 0), (HIND, NEAR): (-.8, 0)},
                 stride=4.4, step=2.6, reach=1.35, collapse=3.4)
BOAR_GAIT = Gait(spread={(FRONT, FAR_SIDE): (2.2, 0), (HIND, FAR_SIDE): (2.4, 0), (HIND, NEAR): (-.4, 0)}, stride=3.4, step=2.2, reach=1.1, collapse=3.0)
YOUNG_BOAR_GAIT = replace(BOAR_GAIT, spread={**BOAR_GAIT.spread, (HIND, NEAR): (1.0, 0)})      # a small patch of water covers its feet
BEASTS = {"rat": (rat, RAT_GAIT), "big_rat": (big_rat, RAT_GAIT), "rat_king": (rat_king, RAT_GAIT), "wolf": (wolf, WOLF_GAIT), "fox": (fox, WOLF_GAIT),
          "viper": (viper, Slither()), "wild_dog": (wild_dog, WOLF_GAIT), "boar": (boar, BOAR_GAIT), "young_boar": (young_boar, YOUNG_BOAR_GAIT)}


def model(name, clip, i):
    """The parts of a beast in one frame and their painter."""
    build, gait = BEASTS[name]
    return build(gait.stance(clip, i))


def draw(name, clip, i):
    """One frame of a beast on the whole canvas, as RGBA pixels."""
    return render(*model(name, clip, i)).color
