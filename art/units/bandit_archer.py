"""The bandit archer (Plan 06 M5): a bandit with a bow, told from the club bandit at a glance by its light clothes.

A sand-colored hood with a short cape, the bandits' red kerchief pulled up over the nose, a pale tunic, a quiver on the
back. The bow is in the far hand, so its attack clip is its own: the near hand draws the string and lets go on the hit
frame, from which no arrow is on the string. Same frame, clips and pivot as the bandit.

Usage: python3 -I bandit_archer.py <art root>   writes <art root>/Units/bandit_archer.png and its manifest
"""
import math
import sys
from dataclasses import replace
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parent))
import bandit
import body
import bows
import gear
import rig
from draw import Canvas, Material, W, H, capsule, ellipse, polygon
from local import Frame
from units_art import APPEARANCE, cutter, frame

SKIN_TONE = "skin_fair"
HOOD = Material((206, 178, 128), (174, 146, 100), (138, 112, 76), (98, 78, 54), grain=0.12)
TUNIC = Material((204, 194, 168), (172, 160, 134), (136, 124, 102), (98, 88, 72), grain=0.10)
TROUSERS = Material((136, 118, 92), (108, 92, 70), (82, 68, 52), (56, 46, 36), grain=0.12)
LEATHER = Material((134, 92, 56), (102, 68, 42), (76, 50, 32), (50, 34, 22), grain=0.08)
FEATHER = Material((232, 222, 200), (204, 192, 166), (164, 150, 124), (120, 106, 86), grain=0.0)
SHAFT, STEEL = (176, 132, 82), (214, 220, 226)
Z_MASK = 41

# Per clip and frame: the bow's angle (degrees, its upper limb from upright toward screen right).
BOW_ANGLE = {
    "idle": [8, 8, 8, 8],
    "walk": [8 - 5 * math.sin(i / 6 * 2 * math.pi) for i in range(6)],
    "attack": [24, 0, 0, 10, 10],
    "die": [16],   # fallen, the bow lies as a character's does (bows.draw_held)
}
# The frames in which the near hand holds the string, and how much deeper the limbs curve in them.
BEND = {("attack", 0): 0.6, ("attack", 1): 1.8}
ARROW = 20.5   # the arrow's length on the string: a little shorter than in flight, so its head stays in the frame


def _carry(p, dx=0.0, dy=0.0):
    """The bow arm held a little away from the body, so the bow shows beside it."""
    return replace(p, elbow_f=(30.6 + dx * 0.5, p.elbow_f[1] - 0.6), hand_f=(33.6 + dx, p.hand_f[1] - 2.0 + dy))


def idle(i):
    return _carry(rig.idle(i))


def walk(i):
    return _carry(rig.walk(i), 0.8 * math.sin(i / 6 * 2 * math.pi))


def attack(i):
    """Raise the bow with an arrow on the string, draw to the cheek, let go on the hit frame, lower it."""
    near_elbow, near_hand, far_elbow, far_hand = [
        ((11.0, 39.0), (19.6, 38.6), (29.0, 38.6), (31.0, 41.4)),   # raised, the string half drawn
        ((7.4, 35.6), (16.6, 34.6), (30.4, 34.6), (35.4, 34.6)),    # full draw
        ((7.0, 36.6), (12.2, 31.6), (30.4, 34.6), (35.4, 34.6)),    # let go: the hand springs back
        ((9.4, 39.0), (13.4, 40.6), (30.6, 36.6), (35.0, 38.0)),    # the bow sinks
        ((11.8, 40.0), (12.0, 45.4), (30.6, 38.6), (34.0, 42.0)),   # back to the carry
    ][i]
    p = replace(rig.stand(), elbow_n=near_elbow, hand_n=near_hand, elbow_f=far_elbow, hand_f=far_hand)
    return p.moved([0, -1, -1, 0, 0][i], 0, "head", "neck", "shoulder_n", "shoulder_f")


def die(i):
    return _carry(rig.die(0), dy=1.0) if i == 0 else rig.die(i)


POSES = {"idle": idle, "walk": walk, "attack": attack, "die": die}


def layer(out, paint):
    """Paints one outlined layer over the frame."""
    c = Canvas()
    paint(c)
    c.finish()
    out[c.mask] = c.rgba[c.mask]


def draw_fist(out, hand, seed):
    """A bare fist closed over what it holds."""
    def paint(c):
        c.part(ellipse(hand[0], hand[1] + 0.4, 2.1, 2.2), body.SKIN, seed)
        c.rgba[..., :3] *= np.array(APPEARANCE["skinTones"][SKIN_TONE]) / 255
    layer(out, paint)


def draw_quiver(canvas, pose, seed):
    """On the back, its mouth over the near shoulder beside the hood, three feathered arrows in it."""
    t = Frame.of_torso(pose)
    for a, b in ((-13.2, 21.6), (-10.8, 23.4), (-15.0, 19.0)):
        canvas.part(capsule([t.at(a + 2.0, b - 5.0), t.at(a, b)], 1.2), FEATHER, seed + int(b))
        canvas.pixels(capsule([t.at(a + 2.0, b - 5.0), t.at(a + 0.3, b - 0.8)], 0.4), FEATHER.shades[3])
    canvas.part(capsule([t.at(-5.0, 4.0), t.at(-11.6, 17.0)], 2.6, 2.9), LEATHER, seed)
    canvas.part(capsule([t.at(-13.2, 15.6), t.at(-9.6, 17.4)], 0.9), bandit.VEST, seed + 1)


def draw_trousers(canvas, pose, seed, cut):
    for side, z in (("f", bandit.Z_TROUSERS_F), ("n", bandit.Z_TROUSERS_N)):
        canvas.part(bandit.trousers(pose, side) & ~cut(z), TROUSERS, seed + (side == "n"))


def draw_boots(canvas, pose, seed, cut):
    for side, z in (("f", gear.Z_FAR_BOOT), ("n", gear.Z_NEAR_BOOT)):
        canvas.part(gear._boot(pose, side) & ~cut(z), LEATHER, seed + (side == "n"))


def draw_tunic(canvas, pose, seed, cut):
    """A pale tunic with a slanted hem, the quiver's strap across the chest, a belt with a pouch."""
    t = Frame.of_torso(pose)
    a, b = t.coords()
    canvas.part(gear._sleeve(pose, "f") & ~cut(gear.Z_FAR_SLEEVE), TUNIC, seed + 1)
    shown = gear.tunic(pose) & (b > -9.4 + np.floor(a + 20) % 4 * 0.5) & ~cut(bandit.Z_SHIRT)
    canvas.part(shown, TUNIC, seed + 2)
    for side in (-1, 1):   # the skirt's side folds
        canvas.pixels(shown & (np.abs(a - side * 3.4) < 0.5) & (b < -2.0), TUNIC.shades[2])
    strap = polygon(t.poly([(-7.0, 12.4), (-4.6, 14.4), (6.6, 2.4), (4.6, 0.6)])) & shown
    canvas.part(strap, LEATHER, seed + 3)
    belt = polygon(t.poly([(-6.4, 1.4), (6.6, 1.4), (6.6, -0.6), (-6.4, -0.6)])) & shown
    canvas.part(belt, LEATHER, seed + 4)
    pouch = polygon(t.poly([(1.6, 0.4), (5.0, 0.4), (4.8, -3.4), (1.8, -3.4)])) & shown
    canvas.part(pouch, LEATHER, seed + 5)
    canvas.pixels(ellipse(*t.at(3.2, -1.4), 0.6, 0.6) & pouch, gear.BRASS)
    canvas.part(gear._sleeve(pose, "n"), TUNIC, seed + 6)


def draw_bracers(canvas, pose, seed, cut):
    for side, z in (("f", gear.Z_FAR_GLOVE), ("n", gear.Z_NEAR_GLOVE)):
        e, h = getattr(pose, f"elbow_{side}"), getattr(pose, f"hand_{side}")
        along = lambda k: (e[0] + (h[0] - e[0]) * k, e[1] + (h[1] - e[1]) * k)
        canvas.part(capsule([along(0.2), along(0.72)], 2.5, 2.4) & ~cut(z), LEATHER, seed + (side == "n"))


def draw_head(out, pose, seed, cut):
    """The kerchief over the nose and mouth, the hood round the face, its cape on the shoulders."""
    h, _, b = gear._head_axes(pose)
    cape = gear.mantle(pose) & ~cut(gear.Z_MANTLE)
    layer(out, lambda c: c.part(cape, HOOD, seed))
    mask = ellipse(*h.at(0.0, -2.0), 6.8, 7.6) & (b < -3.2)

    def kerchief(c):
        c.part(mask & ~cut(Z_MASK), bandit.KERCHIEF, seed + 1)
        for da, db in ((-3, -5), (-2, -6), (3, -5), (2, -6), (0, -4)):   # its folds
            c.pixels(ellipse(*h.at(da + 0.5, db), 0.6, 0.6), bandit.KERCHIEF.shades[2])
    layer(out, kerchief)
    bandit.draw_hood(out, pose, seed + 2, cut, HOOD)


def draw_bow(out, pose, clip, i, seed):
    """The bow in the far hand; while the near hand holds the string, the arrow lies on it."""
    if pose.lying > 0.0:
        c = Canvas()
        bows.draw_held(c, pose, clip, i, seed, "short_bow")
        out[c.mask] = c.rgba[c.mask]
        return
    held = (clip, i) in BEND
    deg = BOW_ANGLE[clip][i]
    c = Canvas()
    bows.draw_bow(c, (pose.hand_f[0], pose.hand_f[1] + 0.4), deg, seed, pull=pose.hand_n if held else None,
                  bend=BEND.get((clip, i), 0.0))
    out[c.mask] = c.rgba[c.mask]
    draw_fist(out, (pose.hand_f[0] - 0.6, pose.hand_f[1]), seed + 4)
    if held:
        layer(out, lambda c: draw_arrow(c, pose.hand_n, deg))
    if clip == "attack":
        draw_fist(out, pose.hand_n, seed + 5)


def draw_arrow(canvas, nock, deg):
    """The arrow on the string, its end at the drawing hand."""
    _, (fx, fy) = bows.axes(deg)
    at = lambda t, s=0.0: (nock[0] + fx * t - fy * s, nock[1] + fy * t + fx * s)
    canvas.rgba[bows.line([at(0.0), at(ARROW - 2)], canvas)] = (*SHAFT, 255)
    canvas.rgba[polygon([at(ARROW), at(ARROW - 3.2, -1.5), at(ARROW - 3.2, 1.5)])] = (*STEEL, 255)


def draw(pose, clip, i, seed=131):
    """The flattened frame on the art grid, back to front: quiver, body, clothes, head, bow and fists."""
    cut = cutter(pose)
    out = np.zeros((H, W, 4), float)
    if pose.lying < 1.0:   # lying flat, it is under the body
        layer(out, lambda c: draw_quiver(c, pose, seed + 60))
    skin = frame("body_male", clip, i, pose)
    m = skin.mask
    out[m] = skin.rgba[m]
    out[m, :3] *= np.array(APPEARANCE["skinTones"][SKIN_TONE]) / 255
    layer(out, lambda c: draw_trousers(c, pose, seed, cut))
    layer(out, lambda c: draw_boots(c, pose, seed + 10, cut))
    layer(out, lambda c: draw_tunic(c, pose, seed + 20, cut))
    layer(out, lambda c: draw_bracers(c, pose, seed + 30, cut))
    if pose.lying > 0.0:   # fallen, the bow lies across the body but not over the face
        draw_bow(out, pose, clip, i, seed + 70)
    draw_head(out, pose, seed + 40, cut)
    if pose.lying == 0.0:
        draw_bow(out, pose, clip, i, seed + 70)
    return out


def write(art_root):
    bandit.write_unit(art_root, "bandit_archer", draw, POSES, SKIN_TONE)


if __name__ == "__main__":
    write(sys.argv[1])
