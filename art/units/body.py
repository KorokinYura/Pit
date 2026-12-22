"""The two bare bodies (male, female) on the shared rig, drawn in neutral skin for the skin-tone tint."""
import numpy as np

from draw import Material, capsule, ellipse, polygon, blank
from local import Frame

# Neutral warm grays: the body layer is multiplied by the skin tone in the game.
SKIN = Material((255, 252, 246), (236, 222, 212), (208, 176, 168), (164, 120, 116), grain=0.015, line=(96, 60, 56))
CLOTH = Material((214, 208, 196), (184, 178, 164), (150, 144, 130), (116, 110, 98), grain=0.12)
FEATURE = (52, 38, 34)

Z_FAR_ARM, Z_LEGS, Z_TORSO, Z_UPPER_ARM, Z_NECK, Z_HEAD, Z_NEAR_ARM = 10, 20, 30, 33, 35, 40, 50

TORSO = {
    "male": [(-6.6, 14.6), (7.0, 14.6), (6.9, 10.0), (5.4, 4.6), (5.6, 0.0), (5.4, -2.6), (-5.2, -2.6),
             (-5.4, 0.0), (-5.1, 4.6), (-6.5, 10.0)],
    "female": [(-5.6, 14.2), (6.0, 14.2), (5.6, 10.0), (4.2, 5.0), (5.7, 0.4), (5.9, -2.8), (-5.7, -2.8),
               (-5.6, 0.4), (-4.0, 5.0), (-5.4, 10.0)],
}
ARM_R = {"male": (2.6, 2.0), "female": (2.6, 2.0)}  # shared: gear sleeves fit both


def arm(pose, side):
    return upper_arm(pose, side) | forearm(pose, side)


def upper_arm(pose, side):
    s, e = (getattr(pose, f"{j}_{side}") for j in ("shoulder", "elbow"))
    return capsule([s, e], ARM_R["male"][0], 2.3)


def forearm(pose, side):
    e, h = (getattr(pose, f"{j}_{side}") for j in ("elbow", "hand"))
    return capsule([e, h], 2.3, ARM_R["male"][1]) | ellipse(h[0], h[1] + 0.6, 2.3, 2.5)


def leg(pose, side):
    hip, knee, foot = (getattr(pose, f"{j}_{side}") for j in ("hip", "knee", "foot"))
    m = capsule([hip, knee, foot], 3.2, 2.4)
    t = Frame.of_torso(pose)
    toe = t.at(*_toe(pose, foot))
    m |= capsule([foot, toe], 1.7)
    return m


def _toe(pose, foot):
    t = Frame.of_torso(pose)
    a, b = _local(t, foot)
    return a + 2.0, b - 0.3


def _local(f, p):
    dx, dy = p[0] - f.o[0], p[1] - f.o[1]
    return dx * f.r[0] + dy * f.r[1], dx * f.u[0] + dy * f.u[1]


def torso(pose, kind):
    t = Frame.of_torso(pose)
    m = polygon(t.poly(TORSO[kind]))
    r = 2.7 if kind == "male" else 2.3
    m |= ellipse(*pose.shoulder_n, r, r) | ellipse(*pose.shoulder_f, r, r)
    return m


def head(pose, kind):
    h = Frame.of_head(pose)
    if kind == "male":
        m = ellipse(*pose.head, 8.2, 7.9)
        m |= polygon(h.poly([(-7.7, 0.0), (7.7, 0.0), (7.0, -4.6), (4.4, -7.6), (0.0, -8.6), (-4.4, -7.6), (-7.0, -4.6)]))
    else:
        m = ellipse(*pose.head, 7.8, 7.7)
        m |= polygon(h.poly([(-7.3, 0.0), (7.3, 0.0), (6.5, -4.6), (3.4, -7.6), (0.0, -8.4), (-3.4, -7.6), (-6.5, -4.6)]))
    return m


def neck(pose, kind):
    r = 2.6 if kind == "male" else 2.1
    return capsule([pose.neck, pose.head], r)


def ear(pose):
    h = Frame.of_head(pose)
    return ellipse(*h.at(-7.6, -1.2), 1.3, 1.9) | ellipse(*h.at(7.6, -1.2), 1.3, 1.9)


def items(pose, kind):
    """(z, name, mask) of every body part, back to front."""
    return [
        (Z_FAR_ARM, "far_arm", arm(pose, "f")),
        (Z_LEGS, "leg_f", leg(pose, "f")),
        (Z_LEGS + 1, "leg_n", leg(pose, "n")),
        (Z_TORSO, "torso", torso(pose, kind)),
        (Z_UPPER_ARM, "near_upper_arm", upper_arm(pose, "n")),
        (Z_NECK, "neck", neck(pose, kind)),
        (Z_HEAD, "head", head(pose, kind)),
        (Z_NEAR_ARM, "near_forearm", forearm(pose, "n")),
    ]


def draw(canvas, pose, kind, seed, cut=None):
    for z, name, m in items(pose, kind):
        canvas.part(m, SKIN, seed + z)
        if name == "torso":
            _torso_details(canvas, pose, kind, seed)
        if name == "head":
            canvas.part(ear(pose), SKIN, seed + 3)
            _face(canvas, pose, kind)
    canvas.finish()


def _torso_details(canvas, pose, kind, seed):
    t = Frame.of_torso(pose)
    shadow, light = SKIN.shades[2], SKIN.shades[0]
    if kind == "male":
        # Pectorals and belly drawn with shade pixels, as the reference's muscles.
        for a, b in ((-4.4, 9.4), (-3.4, 8.6), (-2.4, 8.4), (-1.4, 8.8), (1.4, 8.8), (2.4, 8.4), (3.4, 8.6), (4.6, 9.4)):
            canvas.pixels(_px(t.at(a, b)), shadow)
        for a, b in ((-3.4, 9.6), (-2.4, 9.6), (2.4, 9.6), (3.4, 9.6)):
            canvas.pixels(_px(t.at(a, b)), light)
        for b in (6.6, 4.6, 2.6):
            canvas.pixels(_px(t.at(0.5, b)), shadow)
        for a, b in ((-1.6, 5.6), (2.6, 5.6), (-1.6, 3.4), (2.6, 3.4)):
            canvas.pixels(_px(t.at(a, b)), shadow)
    else:
        chest = ellipse(*t.at(-2.0, 9.6), 2.6, 2.0) | ellipse(*t.at(2.6, 9.6), 2.6, 2.0)
        chest |= polygon(t.poly([(-4.8, 11.6), (5.4, 11.6), (5.0, 8.6), (-4.4, 8.6)]))
        canvas.part(chest, CLOTH, seed + 7)
        canvas.pixels(_px(t.at(0.4, 3.0)), shadow)
    cloth = polygon(t.poly([(-5.6, 1.0), (5.8, 1.0), (6.0, -3.4), (2.4, -4.4), (0.6, -6.6), (-1.4, -4.4), (-5.6, -3.4)]))
    canvas.part(cloth, CLOTH, seed + 8)


def _px(p):
    m = blank()
    x, y = int(p[0]), int(p[1])
    if 0 <= y < m.shape[0] and 0 <= x < m.shape[1]:
        m[y, x] = True
    return m


# The face looks straight at the viewer (Yura, 2026-12-09: no skewed faces): symmetric about the head's center
# column, offsets in whole pixels on the head's axes, so both eyes sit on the same rows.
FACE_AXIS = 0


def _face(canvas, pose, kind):
    h = Frame.of_head(pose)
    dark, shadow, deep = np.array(FEATURE, float), SKIN.shades[2], SKIN.shades[3]
    brow = np.array((70, 50, 44), float) if kind == "male" else deep
    at = lambda da, b: _px(h.at(FACE_AXIS + da, b))
    if pose.lying > 0.5:
        for side in (-1, 1):
            for da in (2, 3):
                canvas.pixels(at(side * da, -1.5), dark)
        return
    for side in (-1, 1):
        # Eye: a dark column two pixels tall; brow: two pixels above it, reaching outward.
        canvas.pixels(at(side * 2, -1), dark)
        canvas.pixels(at(side * 2, -2), dark)
        canvas.pixels(at(side * 2, 1), brow)
        canvas.pixels(at(side * 3, 1), brow)
        if kind == "female":
            canvas.pixels(at(side * 3, -1), dark)
    # Nose shaded on the side away from the light, the mouth centered on the axis, a chin shade.
    canvas.pixels(at(1, -3), shadow)
    canvas.pixels(at(1, -4), shadow)
    mouth = deep if kind == "male" else np.array((190, 124, 116), float)
    for da in (-1, 0, 1):
        canvas.pixels(at(da, -6), mouth)
    canvas.pixels(at(0, -7), shadow)
