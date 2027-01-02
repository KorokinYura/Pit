"""The bat of the mine and the toad of the swamp, built as creatures.py builds its beasts."""
import math
from dataclasses import replace

import numpy as np

from creatures import FAR_SIDE, FRONT, HIND, LEGS, NEAR, PAWS, Beast, Stance, _grown, fur_locks
from solid import RAMPS, both, capsule, chain, ellipsoid, grow, melt, placed, project, ramp, render, rotation, vec

SIDES = (FAR_SIDE, NEAR)
RAMPS.update({
    "bat_fur": ramp("110c0d", "211819", "372a29", "50403b", "6d5a50", "8b7767"),
    "bat_wing": ramp("160d10", "2a181c", "43282b", "5e3b3a", "7a5350", "966e66"),
    "toad_skin": ramp("14150d", "262a17", "3d4324", "575e33", "737847", "90935f"),
    "toad_wart": ramp("1c1a10", "352f1a", "544a28", "756838", "96874c", "b4a568"),
    "toad_belly": ramp("2e2c20", "4e4a34", "746e4e", "98906a", "b8b088", "d2caa4"),
    "toad_eye": ramp("5a3208", "94560e", "d08a1c", "f2b83a", "ffdc7c", "fff2c0", is_graded=False),
    "venom": ramp("1e4a1c", "357a2a", "5aae3c", "8cd458", "c0f08c", "ecffd0", is_graded=False),
})


# ---------- the bat ----------

BAT_HIGH = 31             # how high the middle of its body flies
BAT_TURN = -52            # both wings are seen
BAT_SIZE = 1.3


def _bat_pose(clip, i):
    """(the wings' degrees above the level, how far they are folded, body (forward, up), its nose up, the jaw, how far it has fallen)"""
    if clip in ("idle", "ready"):
        return ((34, .05, (0, .8), 62, 0, 0), (2, 0, (0, 2.4), 60, 0, 0), (-32, .10, (0, 1.2), 58, 0, 0), (-4, .34, (0, -.6), 60, 0, 0))[i]
    if clip == "walk":
        return ((42, .05, (0, -.6), 40, 0, 0), (18, 0, (.6, 1.0), 42, 0, 0), (-10, 0, (1.0, 2.6), 44, 0, 0), (-36, .12, (.6, 2.0), 42, 0, 0), (-18, .40, (0, .4), 40, 0, 0), (16, .38, (-.4, -.8), 38, 0, 0))[i]
    if clip == "attack":
        return ((36, .05, (-4, 6), 66, .4, 0), (44, .05, (-1, 5), 44, 1, 0), (-22, .05, (11, -7), 22, 1, 0), (-8, .2, (7, -3), 40, .5, 0), (22, .3, (2, 0), 56, .1, 0))[i]
    return ((52, .3, (-2, 0), 40, .8, 0), (64, .5, (-1, -12), -30, .6, 0), (6, .25, (0, 0), 0, .4, 1), (-2, .05, (0, 0), 0, .4, 1))[i]


def _membrane(points, thick=.42):
    """A thin sheet inside an outline of points that lies in one plane, its hem scalloped by where the points are."""
    spots = np.array(points, float)
    middle = spots.mean(0)
    across = np.linalg.svd(spots - middle)[2]
    flat = (spots - middle) @ across[:2].T

    def field(p):
        q = p - middle
        xy, off = q @ across[:2].T, np.abs(q @ across[2])
        gap, inside = np.full(p.shape[:-1], 1e9), np.zeros(p.shape[:-1], bool)
        for a, b in zip(flat, np.roll(flat, -1, 0)):
            way, to = b - a, xy - a
            t = np.clip((to @ way) / (way @ way + 1e-9), 0, 1)
            gap = np.minimum(gap, np.linalg.norm(to - t[..., None] * way, axis=-1))
            crosses = (a[1] > xy[..., 1]) != (b[1] > xy[..., 1])
            slope = (b[0] - a[0]) / (b[1] - a[1] + 1e-12) * (xy[..., 1] - a[1]) + a[0]
            inside ^= crosses & (xy[..., 0] < slope)
        side = np.where(inside, -gap, gap)
        return np.where(side > 0, np.hypot(side, np.maximum(off - thick, 0)), np.maximum(side, off - thick))
    return field


def _bat(clip, i):
    flap, fold, (forward, up), nose_up, jaw, fall = _bat_pose(clip, i)
    beast = Beast(Stance(body=(0, 0), pitch=0, jaw=jaw, fall=fall), middle=0)
    body = melt(1.6, ellipsoid((-1.6, 0, 0), (6.6, 4.3, 4.2)), ellipsoid((3.0, .6, 0), (4.6, 4.5, 4.4)))
    beast.add("bat_fur", body, texture=fur_locks(.17, 1.5))
    for side in SIDES:      # the arm, the fingers, the skin between them
        swing = rotation(pitch=-side * flap)
        at = lambda x, z, y=0.0: swing @ vec(x, y, side * z * (1 - .42 * fold)) + vec(0, 1.6, side * 2.4)
        shoulder, elbow, wrist = at(2.6, 1), at(-2.2, 8.4), at(6.2 - 3 * fold, 14.6)
        tips = [at(5.0 - 12 * fold, 27.5), at(-5.6 - 8 * fold, 23.4), at(-10.6 - 3 * fold, 15.6)]
        root = at(-7.4, .6)
        hem = lambda a, b: (a + b) / 2 * .80 + wrist * .20
        outline = [shoulder, wrist, tips[0], hem(tips[0], tips[1]), tips[1], hem(tips[1], tips[2]), tips[2], hem(tips[2], root), root]
        shade = -.06 if side == FAR_SIDE else .04
        beast.add("bat_wing", _membrane(outline), bias=shade, keeps_lone_pixels=True, is_lined=False)
        beast.add("bat_fur", chain([shoulder, elbow, wrist], [1.5, 1.05, .95]), bias=shade + .08, is_lined=False)
        for tip in tips:
            beast.add("bat_fur", capsule(wrist, tip, .75, .35), bias=shade + .05, is_lined=False, keeps_lone_pixels=True)
        beast.add("claw", capsule(wrist, wrist + swing @ vec(2.6, .8, 0), .6, .3), is_lined=False)
        beast.add("bat_fur", capsule((-6.4, -1.8, side * 1.6), (-9.4, -4.4, side * 1.8), .9, .5), bias=shade)
    beast.hold_head((8.0, 3.0, 0), nod=nose_up * .85, chin=(0, 99, 0))
    on = beast.on_head
    beast.add("bat_fur", on(melt(1.0, ellipsoid((0, 0, 0), (4.5, 4.3, 4.5)), ellipsoid((3.6, -.9, 0), (2.4, 2.0, 2.3)))), texture=fur_locks(.10, 1.5), bias=.04, keeps_lone_pixels=True)
    beast.add("bat_wing", on(ellipsoid((5.6, -.1, 0), (1.0, 1.3, 1.5))), bias=.16, is_lined=False)
    beast.add("mouth", on(ellipsoid((4.4, -2.3, 0), (1.9, .6 + 1.5 * jaw, 1.7))), is_lined=False)
    for side in SIDES:
        beast.add("tooth", on(capsule((5.4, -1.9, side * .9), (5.5, -3.6, side * .9), .55, .3)), bias=.1, is_lined=False, keeps_lone_pixels=True)
        ear = lambda radii, out: on(placed(ellipsoid((0, 3.2, out), radii), (-.8, 2.6, side * 2.5), rotation(yaw=30 * side + 30, pitch=side * 20, roll=12)))
        beast.add("bat_fur", ear((1.9, 4.6, 1.1), 0), bias=-.04 if side == FAR_SIDE else .05)
        beast.add("bat_wing", ear((1.1, 3.4, .8), .7), bias=.10, is_lined=False)
    for z in (2.5, -2.5):
        if not fall:
            beast.paint((3.2, 1.5, z), "Ro")
    axes = rotation(BAT_TURN) @ rotation(roll=nose_up)
    origin = vec(forward, BAT_HIGH + up, 0) if not fall else vec(0, 4.6, 2)
    if fall:        # on its back, the wings spread on the ground
        axes = rotation(BAT_TURN) @ rotation(pitch=180)
    parts = [_grown(part, BAT_SIZE).moved(origin, axes) for part in beast.parts]
    paints = [(project(origin + axes @ (point * BAT_SIZE)), rows) for point, rows in beast.paints]
    return parts, _painter(paints)


def _painter(paints):
    from creatures import PAINTS

    def painter(color, owner):
        for (column, row), rows in paints:
            for y, line in enumerate(rows, row):
                for x, letter in enumerate(line, column):
                    if letter != "." and 0 <= y < owner.shape[0] and 0 <= x < owner.shape[1] and owner[y, x] >= 0:
                        color[y, x, :3] = PAINTS[letter]
    return painter


# ---------- the toad ----------

TOAD_SIZE = 1.18


def _toad_stance(clip, i):
    """(the stance, how far the throat is blown up)"""
    if clip in ("idle", "ready"):
        return Stance(body=(0, (0, -.4, -.7, -.3)[i])), (.1, .45, .8, .4)[i]
    if clip == "walk":      # a hop
        up, forward, pitch = (-1.4, 3.0, 7.0, 7.4, 3.0, -1.8)[i], (-1.4, .6, 1.2, .8, .4, 0)[i], (4, 18, 12, 0, -10, -2)[i]
        stretch = (0, -5, -7, -4, -1, 0)[i]
        feet = {(FRONT, side): ((0, 1, 3, 5, 3, 0)[i], max(0, up - .5)) for side in SIDES} | {(HIND, side): (stretch, max(0, up - (2.6 if i == 1 else .5))) for side in SIDES}
        return Stance(body=(forward, up), pitch=pitch, feet=feet), 0
    if clip == "attack":
        return ((Stance(body=(-1.6, -1.2), pitch=8, jaw=0), 1.0), (Stance(body=(-2.2, .2), pitch=17, jaw=.25), 1.5), (Stance(body=(2.6, .4), pitch=4, jaw=1), .2),
                (Stance(body=(1.6, 0), pitch=2, jaw=.6), 0), (Stance(body=(.4, -.3), jaw=.1), 0))[i]
    return ((Stance(body=(-1.4, -.6), pitch=10, jaw=.8), 0), (Stance(body=(-.6, -1.6), pitch=-6, jaw=.5, fall=.3), 0), (Stance(jaw=.4, fall=.8), .2), (Stance(jaw=.35, fall=1), .1))[i]


WARTS = ((-10, 15.8, 3.5, 1.5), (-6, 18.4, 5.0, 1.9), (-2.4, 20.0, 2.4, 1.5), (-11.6, 11.8, 7.0, 1.6), (-7.0, 13.6, 9.0, 1.4), (-1.8, 15.6, 8.6, 1.7), (2.6, 19.0, 5.6, 1.3), (-4.0, 10.6, 10.2, 1.3), (-13.4, 14.2, 0, 1.4), (-6.4, 19.6, 0, 1.6))


def _toad(clip, i):
    stance, throat = _toad_stance(clip, i)
    beast = Beast(stance, middle=10)
    blotches = lambda p, x, y: -.22 * (np.sin(p[..., 0] * .62 + 1.1 * np.sin(p[..., 1] * .5)) * np.cos(p[..., 1] * .55 + p[..., 2] * .4) > .42) + .05 * np.sin(p[..., 0] * 2.3 + p[..., 2] * 1.9)
    for leg, side in LEGS:
        _toad_leg(beast, leg, side, blotches)
    trunk = melt(3.0, ellipsoid(beast.at(-5.6, 10.6, 0), (11.0, 8.6, 10.4)), ellipsoid(beast.at(3.6, 12.4, 0), (8.0, 7.2, 9.0)))
    beast.add("toad_skin", trunk, texture=blotches)
    belly = lambda p: p[..., 1] - 7.0 - stance.body[1] - .22 * p[..., 0]
    beast.add("toad_belly", both(grow(trunk, .3), belly), is_lined=False, bias=-.08, texture=fur_locks(.08, 1.2))
    warts = [ellipsoid(beast.at(x, y, z), (r,) * 3) for x, y, z, r in WARTS]
    beast.add("toad_wart", melt(.3, *warts), bias=.04, is_lined=False, keeps_lone_pixels=True)
    if throat > .05:
        beast.add("toad_belly", ellipsoid(beast.at(9.4, 7.4 - throat, 0), (4.0 + 2.6 * throat, 3.2 + 2.6 * throat, 5.0 + 2.2 * throat)), bias=.06 + .05 * throat)
    beast.hold_head((8.8, 14.6, 0), nod=0, chin=(4, -6, 0))
    on = beast.on_head
    skull = both(melt(1.6, ellipsoid((.4, -.4, 0), (8.6, 5.6, 9.0)), ellipsoid((4.6, -1.4, 0), (5.6, 4.2, 7.0))), lambda p: -2.6 - p[..., 1])
    beast.add("toad_skin", on(skull), texture=blotches, bias=.04)
    beast.add("toad_belly", beast.on_jaw(both(ellipsoid((1.4, -2.8, 0), (8.6, 3.8, 7.6)), lambda p: p[..., 1] + 2.7), hinge=(-4.6, -2.8, 0), width=30), bias=.0)
    if stance.jaw > .2:
        beast.add("mouth", on(ellipsoid((3.0, -3.4, 0), (6.0, .8 + 1.8 * stance.jaw, 6.2))), is_lined=False)
    lips = melt(1.6, ellipsoid((.4, -.4, 0), (8.6, 5.6, 9.0)), ellipsoid((4.6, -1.4, 0), (5.6, 4.2, 7.0)))
    beast.add("mouth", on(both(grow(lips, .35), lambda p: np.abs(p[..., 1] + 2.4 - .05 * p[..., 0]) - .5)), bias=-.1, is_lined=False, keeps_lone_pixels=True)
    for side in SIDES:
        beast.add("toad_skin", on(ellipsoid((.8, 4.4, side * 5.2), (3.7, 3.5, 3.3))), bias=.02)
        if not beast.is_down:
            beast.add("toad_eye", on(ellipsoid((1.8, 4.9, side * 6.3), (2.6, 2.4, 2.5))), bias=.1, keeps_lone_pixels=True)
        beast.add("toad_wart", on(ellipsoid((-4.0, 2.0, side * 7.4), (3.0, 1.7, 1.6))), bias=.03)
    if not beast.is_down:
        beast.paint((2.0, 5.2, 8.9), "KKK")
    if clip == "attack" and i == 2:
        beast.add("venom", on(melt(.8, ellipsoid((13.5, -2.2, 0), (2.8, 2.4, 2.4)), ellipsoid((9.4, -2.9, .6), (1.7, 1.3, 1.3)))), bias=.2, keeps_lone_pixels=True)
    return beast.done((17.0, 6.0), TOAD_SIZE, roll=150)


def _toad_leg(beast, leg, side, texture):
    shade = -.14 if side == FAR_SIDE else 0
    if leg == FRONT:
        shoulder, foot = beast.at(6.0, 8.6, side * 7.6), beast.foot(leg, side, 9.4, 1.0, side * 9.6)
        elbow = shoulder * .5 + foot * .5 + vec(-2.0, .6, side * 2.6)
        beast.add("toad_skin", chain([shoulder, elbow, foot], [3.1, 2.3, 1.6]), bias=shade, texture=texture)
        toes = [(2.8, 1.8), (3.4, -.2), (2.2, -2.2)]
    else:
        hip, foot = beast.at(-9.4, 8.4, side * 7.4), beast.foot(leg, side, -4.0, 1.0, side * 11.6)
        knee = beast.at(-2.4, 9.8, side * 12.0) + vec(.5 * beast.stance.feet.get((leg, side), (0, 0))[0], 0, 0)
        heel = beast.foot(leg, side, -11.4, 1.8, side * 11.4)
        beast.add("toad_skin", chain([hip, knee], [5.0, 3.8]), bias=shade, texture=texture)
        beast.add("toad_skin", chain([knee, heel, foot], [3.0, 2.2, 1.7]), bias=shade - .04, texture=texture)
        toes = [(3.6, 2.2), (4.4, 0), (3.4, -2.0)]
    beast.add("toad_wart", melt(.5, *[capsule(foot, foot + vec(x, -.3, z), 1.2, .8) for x, z in toes]), bias=shade, is_lined=False, name=PAWS[side])


CLIPS = {"idle": 4, "walk": 6, "attack": 5, "die": 4}
BEASTS = {"bat": _bat, "toad": _toad}


def draw(name, clip, i):
    """One frame of a beast on the whole canvas, as RGBA pixels."""
    return render(*BEASTS[name](clip, i)).color
