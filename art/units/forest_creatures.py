"""The old forest's beasts: the spider, the bear and the pack leader, built as creatures.py builds its own."""
import math
from dataclasses import dataclass, replace

import numpy as np

from creatures import FAR_SIDE, FRONT, HIND, LEGS, NEAR, PAWS, WOLF, WOLF_GAIT, Beast, Gait, Stance, _dog, fur_locks
from solid import both, capsule, chain, ellipsoid, grow, melt, placed, render, rotation, vec

SHOUTS = ("pack_leader",)       # who has a howl beside the beasts' clips
SHOUT_FRAMES, SHOUT_HIT = 5, 2

# ---------- the spider ----------

SIDES = (FAR_SIDE, NEAR)
# A pair of legs from the front to the back: the hip's x, and where the foot stands (forward, to the side).
SPIDER_SIZE, SPIDER_ROLL = 1.16, 168
SPIDER_TOP = 23.4       # the highest of its back
LEG_PAIRS = ((7.6, 21.5, 7.6), (6.0, 13.6, 12.6), (2.4, -6.4, 13.6), (.4, -15.0, 11.0))


class SpiderGait:
    """Eight legs: the four that are up while the others carry it alternate along each side."""

    def stance(self, clip, i):
        return {"idle": self._idle, "walk": self._walk, "attack": self._attack, "die": self._die}[clip](i)

    def _idle(self, i):
        feet = {(0, NEAR): (0, (0, 0, 1.6, .6)[i])}      # it feels the air with a foreleg
        return Stance(body=(0, (0, -.5, -.9, -.4)[i]), feet=feet)

    def _walk(self, i):
        phase, feet = i / 6 * 2 * math.pi, {}
        for pair in range(4):
            for side in SIDES:
                turn = phase + math.pi * ((pair + (side == NEAR)) % 2)
                feet[pair, side] = 3.4 * math.sin(turn), 3.0 * max(0, math.cos(turn))
        return Stance(body=(0, .4 * math.sin(2 * phase)), feet=feet)

    def _attack(self, i):
        """Reared up with the forelegs high, the bite, and back."""
        raised = lambda forward, up: {(0, NEAR): (forward, up), (0, FAR_SIDE): (forward + 1, up * .9), (1, NEAR): (forward * .4, up * .25)}
        return (Stance(body=(-3.0, -1.0), pitch=8, jaw=.3, feet=raised(-3, 6)),
                Stance(body=(-1.6, 2.6), pitch=24, jaw=1, feet=raised(-2, 17)),
                Stance(body=(7.0, -1.4), pitch=-8, jaw=.5, feet=raised(7.5, 1)),
                Stance(body=(4.0, -1.0), pitch=-3, jaw=.2, feet=raised(4, 0)),
                Stance(body=(1.4, -.4), jaw=.1, feet=raised(1.4, 0)))[i]

    def _die(self, i):
        """Struck, it folds, tips over and lies on its back with its legs drawn in."""
        return (Stance(body=(-2.0, -1.4), pitch=10, jaw=.9), Stance(body=(-1, -4.2), pitch=-4, jaw=.5),
                Stance(jaw=.3, fall=.75), Stance(jaw=.3, fall=1))[i]


def spider(stance):
    """A big forest spider: a long-legged brown body, a pale cross on the back of its swollen belly."""
    beast, curl = Beast(stance, middle=9), stance.fall
    for side in SIDES:
        for pair in (0, 3, 1, 2):
            _spider_leg(beast, pair, side, curl)
    bands = lambda p, x, y: -.16 * (np.sin(p[..., 0] * 1.15) > .4) - .12 + fur_locks(.10, 1.5)(p, x, y)
    belly = ellipsoid(beast.at(-10.4, 15.0, 0), (10.0, 8.6, 8.2))
    beast.add("spider_fur", belly, texture=bands)
    cross = (((-4.4, 19.6, 6.4), (-16.0, 17.6, 6.4), 1.3), ((-9.4, 23.4, 2.4), (-10.4, 14.4, 8.0), 1.3))
    mark = [capsule(beast.at(*a), beast.at(*b), wide) for a, b, wide in cross]
    beast.add("spider_mark", both(grow(belly, .35), melt(.3, *mark)), is_lined=False, keeps_lone_pixels=True)
    beast.add("spider_fur", capsule(beast.at(-2, 9.6, 0), beast.at(1, 9.2, 0), 2.4, 2.8), bias=-.14)
    beast.add("spider_shell", melt(1.0, ellipsoid(beast.at(4.6, 9.4, 0), (5.6, 4.0, 4.8)), ellipsoid(beast.at(8.4, 9.8, 0), (3.6, 3.5, 3.6))), texture=fur_locks(.10, 1.6), bias=.03)
    beast.hold_head((9.0, 9.6, 0), nod=-stance.pitch, chin=(3.0, -6.0, 0))
    for side in SIDES:
        open_by = 1.6 * stance.jaw
        beast.add("spider_shell", beast.on_head(capsule((2.4, -.6, side * 1.5), (4.0 + open_by * .5, -3.8, side * (1.7 + open_by * .5)), 1.7, 1.3)), bias=.10)
        beast.add("fang", beast.on_head(capsule((4.2 + open_by * .5, -4.2, side * (1.7 + open_by * .5)), (3.6 + open_by, -7.0, side * 1.1), .75, .35)), is_lined=False)
        beast.add("spider_leg", beast.on_head(chain([(2.8, -1.4, side * 3.0), (6.0, .6, side * 3.8), (7.6, -2.6, side * 3.4)], [1.0, .9, .6])))
    if not beast.is_down:
        beast.paint((1.4, 3.6, 3.0), "R.R", "KRR")
    return beast.done(_on_its_back(curl), SPIDER_SIZE, roll=SPIDER_ROLL)


def _on_its_back(fall):
    """How far (up, to the viewer) a spider that turns over moves, so that the back it turns to the ground lies on it."""
    if not fall:
        return 0, 0
    turned = math.radians(SPIDER_ROLL * fall)
    return (-SPIDER_TOP * math.cos(turned) + 7.0 * math.sin(turned)) / math.sin(turned), 4.0


def _spider_leg(beast, pair, side, curl):
    hip_x, foot_x, foot_z = LEG_PAIRS[pair]
    hip, shade = beast.at(hip_x, 8.8, side * 3.4), -.14 if side == FAR_SIDE else 0
    foot = beast.foot(pair, side, foot_x, .8, side * foot_z)
    knee = hip * .56 + foot * .44 + vec(0, (13.0, 11.6, 8.6, 6.4)[pair] + .28 * foot[1], 0)
    ankle = knee * .36 + foot * .64 + vec(0, 1.0, 0) + (foot - hip) * (.10, 0, .10)
    if curl:       # the legs are drawn in over the breast, which is up now
        folded = [hip + vec((hip_x - 4) * .9, 2.6, side * 5.0), hip + vec((hip_x - 4) * .8, -5.0, side * 4.4), hip + vec((hip_x - 4) * .2, -8.4, side * .6)]
        knee, ankle, foot = (a * (1 - curl) + b * curl for a, b in zip((knee, ankle, foot), folded))
    rings = lambda p, x, y: -.20 * (np.sin(length_along(p, knee, foot) * 1.1) > .35)
    beast.add("spider_leg", chain([hip, knee], [1.7, 1.25]), bias=shade)
    beast.add("spider_leg", chain([knee, ankle, foot], [1.25, .95, .6]), bias=shade + .05, texture=rings, name=PAWS[side])


def length_along(p, a, b):
    way = (b - a) / (np.linalg.norm(b - a) + 1e-9)
    return (p - a) @ way


# ---------- the bear ----------

class BearGait(Gait):
    def _attack(self, i):
        """Up with a paw raised, the swipe across everything in front, down again."""
        paw = lambda forward, up: {(FRONT, NEAR): (forward, up), (FRONT, FAR_SIDE): (1.5, 0), (HIND, NEAR): (-1.5, 0)}
        return (Stance(body=(-2.2, -1.2), pitch=4, head=(-1.4, 0), nod=6, jaw=.3, ears=.7, hackles=.5, feet=paw(-3.0, 3)),
                Stance(body=(-1.0, 2.4), pitch=17, head=(.4, 2.0), nod=-4, jaw=1, ears=1, hackles=1, feet=paw(11.0, 27)),
                Stance(body=(3.4, .2), pitch=5, head=(2.0, -.4), nod=8, jaw=.8, ears=1, hackles=1, feet=paw(17.5, 9)),
                Stance(body=(2.6, -1.0), pitch=-3, head=(1.0, -1.0), nod=12, jaw=.35, ears=.8, hackles=.6, feet=paw(9.0, 1)),
                Stance(body=(.8, -.4), nod=4, jaw=.1, ears=.4, hackles=.3, feet=paw(2.0, 0)))[i]

    def _die(self, i):
        stances = super()._die(i)
        if i < 2:
            return stances
        return replace(stances, feet={(FRONT, NEAR): (5.0, 1.0), (HIND, NEAR): (-5.4, .8), (FRONT, FAR_SIDE): (1.4, .8), (HIND, FAR_SIDE): (-1.0, .6)})


BEAR_GAIT = BearGait(spread={(FRONT, FAR_SIDE): (2.8, 0), (HIND, FAR_SIDE): (3.0, 0), (HIND, NEAR): (-.6, 0)}, stride=4.0, step=2.4, reach=1.0, collapse=5.0)
BEAR_SIZE = 1.34


def bear(stance):
    """A mountain of fur on thick legs: a hump over the shoulders, a broad head with a pale muzzle and round ears."""
    beast = Beast(stance, middle=17, head_size=.96)
    beast.hold_head((21.4, 22.4, 0), nod=12, chin=(8.4, -5.6, 0))
    for leg, side in LEGS:
        _bear_leg(beast, leg, side)
    trunk = melt(4.4, ellipsoid(beast.at(-9.6, 18.0, 0), (10.0, 9.8, 8.6)), ellipsoid(beast.at(7.0, 19.0, 0), (9.6, 10.0, 8.8)),
                 ellipsoid(beast.at(5.4, 27.4, 0), (7.4, 4.8, 5.4)), capsule(beast.at(-9, 17.4, 0), beast.at(6, 18, 0), 8.6, 9.0))
    beast.add("bear_fur", trunk, texture=fur_locks(.17, .95, -.04))
    underside = lambda p: p[..., 1] - 10.6 - stance.body[1] - .8 * np.sin(p[..., 0] * 1.1)
    beast.add("bear_dark", both(grow(trunk, .3), underside), texture=fur_locks(.12), bias=-.02, is_lined=False)
    neck = melt(2.6, capsule(beast.at(9.6, 21.4, 0), beast.head + vec(-1.4, .2, 0), 8.6, 6.6), ellipsoid(beast.head, (4, 4, 4)))
    beast.add("bear_fur", neck, texture=fur_locks(.17, .95, -.02), is_lined=False)
    ruff = [capsule(beast.head + vec(-3.4 - i * 1.2, -2.4 - 2.2 * i, 4.4), beast.head + vec(-5.4 - i * 1.0, -6.6 - 2.4 * i, 5.0), 3.0, .9) for i in range(3)]
    beast.add("bear_fur", melt(1.0, *ruff), texture=fur_locks(.16, .95, -.05), is_lined=False)
    _bear_head(beast)
    beast.add("bear_fur", ellipsoid(beast.at(-19.2, 20.6, .6), (2.3, 2.3, 2.1)), bias=.03)
    return beast.done((6.6, 11.0), BEAR_SIZE, roll=78)


def _bear_leg(beast, leg, side):
    shade, (forward, up) = -.17 if side == FAR_SIDE else 0, beast.stance.feet.get((leg, side), (0, 0))
    front = leg == FRONT
    foot = beast.foot(leg, side, 9.0 if front else -11.4, 2.0, side * 5.0)
    top = beast.at(7.6 if front else -10.4, 16.0, side * 4.8)
    joint = top * .5 + foot * .5 + vec(-.6 if front else 1.6, up * .1, side * .4)
    beast.add("bear_fur", chain([top, joint, foot + vec(-.4, 1.8, 0)], (5.4, 4.0, 3.3) if front else (6.4, 4.4, 3.3)), bias=shade, texture=fur_locks(.14, .95), is_lined=side == NEAR)
    beast.add("bear_dark", melt(.6, ellipsoid(foot + vec(1.0, -.2, 0), (4.0, 2.0, 3.0)), capsule(joint * .35 + foot * .65, foot, 3.3, 3.0)), bias=shade, is_lined=False, name=PAWS[side])
    for k in (-1, 0, 1):        # claws
        root = foot + vec(4.0, -.6, 1.5 * k)
        beast.add("claw", capsule(root, root + vec(2.0, -.8 - .12 * up, 0), .75, .3), bias=shade + .05, is_lined=False, name=PAWS[side])


def _bear_head(beast):
    stance, on_head = beast.stance, beast.on_head
    on_jaw = lambda shape: beast.on_jaw(shape, hinge=(1.4, -3.4, 0), width=34)
    skull = melt(1.8, ellipsoid((0, .8, 0), (6.8, 6.4, 6.6)), capsule((3.6, -1.2, 0), (10.6, -2.4, 0), 3.9, 2.7))
    beast.add("bear_fur", on_head(skull), bias=.03, texture=fur_locks(.08, 1.1), keeps_lone_pixels=True)
    beast.add("bear_muzzle", on_head(both(grow(skull, .25), lambda p: 4.9 - p[..., 0] + .5 * np.abs(p[..., 1] + 1.6))), is_lined=False)
    beast.add("nose", on_head(ellipsoid((13.2, -1.2, 0), (1.5, 1.5, 1.9))), bias=-.04)
    beast.add("bear_muzzle", on_jaw(capsule((2.0, -4.6, 0), (9.6, -5.4, 0), 2.7, 1.6)), bias=-.14)
    if stance.jaw > .2:
        beast.add("mouth", on_head(ellipsoid((6.0, -4.8, .2), (4.2, 1.0 + 2.0 * stance.jaw, 2.2))), is_lined=False)
        for x, fang in ((9.6, 2.2), (7.0, 1.0)):
            beast.add("tooth", on_head(capsule((x, -4.2, 1.6), (x - .2, -4.8 - fang, 1.7), .75, .35)), bias=.12, is_lined=False)
        beast.add("tooth", on_jaw(capsule((7.8, -4.8, 1.3), (7.8, -3.0, 1.3), .65, .3)), bias=.12, is_lined=False)
    for side in SIDES:
        root = vec(-2.6 - 1.2 * stance.ears, 6.6 - .8 * stance.ears, side * 4.6)
        axes = rotation(yaw=24 + side * 8, roll=8 + 26 * stance.ears)
        beast.add("bear_fur", on_head(placed(ellipsoid((0, 0, 0), (2.5, 2.7, 1.5)), root, axes)), bias=-.12 if side == FAR_SIDE else .05)
        if side == NEAR:
            beast.add("bear_dark", on_head(placed(ellipsoid((.2, -.2, 1.0), (1.4, 1.6, .9)), root, axes)), is_lined=False)
    if not beast.is_down:
        beast.paint((3.4, 2.6, 5.0), "KK", "wK")


# ---------- the pack leader ----------

PACK_LEADER = replace(WOLF, fur="leader_fur", back="leader_back", belly="leader_belly", paws="leader_fur", tail_tip="leader_back", tail_radii=(2.6, 3.9, 3.8, 1.4),
                      slim=1.08, neck=1.2, mane=1.3, muzzle=(3.4, 2.1), head_size=1.16, ear=(6.4, 2.6), size=1.42)


@dataclass(frozen=True)
class LeaderGait(Gait):
    def stance(self, clip, i):
        return self._howl(i) if clip == "shout" else super().stance(clip, i)

    def _howl(self, i):
        """The head thrown back; the call goes out in the third frame."""
        return (Stance(body=(-.6, -1.0), nod=12, ears=.5, hackles=.4, feet=self.spread),
                Stance(body=(-.8, .2), pitch=4, head=(-1.0, 2.0), nod=-34, jaw=.3, ears=.9, hackles=.8, feet=self.spread),
                Stance(body=(-1.2, .8), pitch=7, head=(-2.4, 3.2), nod=-62, jaw=.75, ears=1, hackles=1, lift=.3, feet=self.spread),
                Stance(body=(-1.2, .6), pitch=7, head=(-2.4, 3.0), nod=-58, jaw=.6, ears=1, hackles=1, lift=.3, feet=self.spread),
                Stance(body=(-.4, 0), pitch=2, head=(-.6, 1.0), nod=-18, jaw=.15, ears=.5, hackles=.6, feet=self.spread))[i]


def pack_leader(stance):
    """Half again as big as its wolves, nearly black, a bristling gray mane, a scar across its eye."""
    parts, painter = _dog(PACK_LEADER, stance, _old_scar)
    return parts, painter


def _old_scar(beast):
    for i in range(-3, 5):
        beast.paint((2.6 + .55 * i, 2.6 + .95 * i, 4.9), "s")


BEASTS = {"spider": (spider, SpiderGait()), "bear": (bear, BEAR_GAIT),
          "pack_leader": (pack_leader, LeaderGait(spread=WOLF_GAIT.spread, stride=4.0, step=2.6, reach=.85, collapse=3.4))}


def model(name, clip, i):
    """The parts of a beast in one frame and their painter."""
    build, gait = BEASTS[name]
    return build(gait.stance(clip, i))


def draw(name, clip, i):
    """One frame of a beast on the whole canvas, as RGBA pixels."""
    return render(*model(name, clip, i)).color
