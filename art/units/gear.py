"""Gear drawn once on the shared rig (Yura, 2026-12-08: clothes are not fitted to the body)."""
import math

import numpy as np

from draw import Material, W, capsule, ellipse, polygon, dilate, erode
from local import Frame

GREEN = Material((112, 132, 88), (84, 104, 68), (62, 78, 52), (42, 54, 38), grain=0.12)
LEATHER = Material((132, 94, 58), (100, 70, 42), (74, 50, 30), (50, 34, 20), grain=0.08)
WOOL = Material((112, 92, 70), (88, 70, 52), (66, 52, 38), (46, 36, 26), grain=0.14)
BRASS = (196, 168, 96)

Z_CLOAK, Z_FAR_SLEEVE, Z_TUNIC, Z_MANTLE, Z_NEAR_SLEEVE = 5, 11, 31, 36, 51


def _sleeve(pose, side):
    s, e = getattr(pose, f"shoulder_{side}"), getattr(pose, f"elbow_{side}")
    mid = (s[0] + (e[0] - s[0]) * 0.55, s[1] + (e[1] - s[1]) * 0.55)
    return capsule([s, mid], 3.0, 2.8)


def tunic(pose):
    t = Frame.of_torso(pose)
    body = polygon(t.poly([(-7.0, 15.0), (7.4, 15.0), (7.2, 10.0), (5.8, 4.6), (6.0, 0.0), (6.8, -6.0), (7.4, -11.4),
                           (2.0, -11.8), (-2.0, -11.2), (-7.0, -11.8), (-6.6, -6.0), (-5.8, 0.0), (-5.6, 4.6), (-6.9, 10.0)]))
    body |= ellipse(*pose.shoulder_n, 3.0, 2.8) | ellipse(*pose.shoulder_f, 3.0, 2.8)
    neck = polygon(t.poly([(-2.2, 15.4), (2.8, 15.4), (0.4, 11.6)]))
    return body & ~neck


def draw_tunic(canvas, pose, seed, cut):
    t = Frame.of_torso(pose)
    canvas.part(_sleeve(pose, "f") & ~cut(Z_FAR_SLEEVE), GREEN, seed + 1)
    hidden = cut(Z_TUNIC)
    canvas.part(tunic(pose) & ~hidden, GREEN, seed + 2)
    belt = polygon(t.poly([(-6.0, 1.4), (6.2, 1.4), (6.2, -0.6), (-6.0, -0.6)]))
    canvas.part(belt & ~hidden, LEATHER, seed + 3)
    buckle = polygon(t.poly([(0.2, 1.2), (1.8, 1.2), (1.8, -0.4), (0.2, -0.4)]))
    canvas.pixels(buckle & ~hidden, BRASS)
    # A seam down the front and a hem line.
    from body import _px
    for b in (9.0, 7.0, 5.0, 3.0, -2.0, -4.0, -6.0, -8.0):
        canvas.pixels(_px(t.at(0.6, b)) & ~hidden, GREEN.shades[3])
    canvas.part(_sleeve(pose, "n"), GREEN, seed + 4)
    canvas.finish()


HIDE = Material((168, 112, 62), (136, 86, 46), (102, 62, 34), (68, 40, 24), grain=0.06)
HIDE_DARK = Material((112, 64, 40), (86, 48, 30), (64, 35, 23), (44, 25, 17), grain=0.05)
STITCH = (208, 172, 118)
MAIL = Material((124, 130, 146), (96, 102, 118), (70, 75, 90), (48, 52, 64), grain=0.0)
PLATE = Material((214, 220, 228), (170, 177, 189), (124, 131, 145), (84, 90, 104), grain=0.0)


def _pauldron(pose, side, rx, ry):
    x, y = getattr(pose, f"shoulder_{side}")
    return ellipse(x, y - 0.2, rx, ry)


def _belt(canvas, t, hidden, seed, metal):
    belt = polygon(t.poly([(-6.0, 1.4), (6.2, 1.4), (6.2, -0.6), (-6.0, -0.6)]))
    canvas.part(belt & ~hidden, HIDE_DARK, seed)
    buckle = polygon(t.poly([(-0.4, 1.4), (1.6, 1.4), (1.6, -0.6), (-0.4, -0.6)]))
    canvas.pixels(buckle & ~hidden, metal)


def draw_leather_armor(canvas, pose, seed, cut):
    """A brown leather coat as on its icon: dark shoulder pads, a laced front, light stitches along the panels."""
    from body import _px
    t = Frame.of_torso(pose)
    hidden = cut(Z_TUNIC)
    canvas.part(_sleeve(pose, "f") & ~cut(Z_FAR_SLEEVE), HIDE, seed + 1)
    canvas.part(tunic(pose) & ~hidden, HIDE, seed + 2)
    a, b = t.coords()
    hem = tunic(pose) & (b < -9.4)
    canvas.pixels(hem & ~hidden, HIDE.shades[2])
    _belt(canvas, t, hidden, seed + 3, BRASS)
    for k in (10.0, 8.0, 6.0, 4.0):
        canvas.pixels(_px(t.at(0.6, k)) & ~hidden, HIDE.shades[3])
        canvas.pixels(_px(t.at(0.6, k - 1.0)) & ~hidden, STITCH)
    for k in (-3.0, -5.0, -7.0):
        canvas.pixels(_px(t.at(0.6, k)) & ~hidden, HIDE.shades[3])
    for side in (-1, 1):
        for k in (8.0, 6.0, 4.0, -3.0, -5.0, -7.0):
            canvas.pixels(_px(t.at(0.6 + side * 3.8, k)) & ~hidden, STITCH)
    canvas.part(_sleeve(pose, "n"), HIDE, seed + 4)
    canvas.part(_pauldron(pose, "f", 3.5, 2.7) & ~hidden, HIDE_DARK, seed + 5)
    canvas.part(_pauldron(pose, "n", 3.5, 2.7), HIDE_DARK, seed + 6)
    canvas.finish()


def _links(canvas, mask):
    """Chain mail: dark gaps between the links, on the pixel grid."""
    yy, xx = np.indices(mask.shape)
    canvas.pixels(mask & (yy % 2 == 0) & ((xx + yy // 2) % 2 == 0), MAIL.shades[3])


def draw_iron_armor(canvas, pose, seed, cut):
    """Heavy armor as on its icon: a steel breastplate and round shoulder plates over chain mail."""
    from body import _px
    t = Frame.of_torso(pose)
    hidden = cut(Z_TUNIC)
    far = _sleeve(pose, "f") & ~cut(Z_FAR_SLEEVE)
    canvas.part(far, MAIL, seed + 1)
    _links(canvas, erode(far))
    coat = tunic(pose) & ~hidden
    canvas.part(coat, MAIL, seed + 2)
    _links(canvas, erode(coat))
    chest = tunic(pose) & polygon(t.poly([(-6.4, 15.4), (6.8, 15.4), (6.6, 8.0), (5.0, 1.2), (-4.6, 1.2), (-6.2, 8.0)]))
    canvas.part(chest & ~hidden, PLATE, seed + 3)
    for k in range(2, 11):
        canvas.pixels(_px(t.at(0.6, float(k))) & chest & ~hidden, PLATE.shades[0])
        canvas.pixels(_px(t.at(1.6, float(k))) & chest & ~hidden, PLATE.shades[2])
    _belt(canvas, t, hidden, seed + 4, PLATE.shades[1])
    near = _sleeve(pose, "n")
    canvas.part(near, MAIL, seed + 5)
    _links(canvas, erode(near))
    canvas.part(_pauldron(pose, "f", 3.9, 3.3) & ~hidden, PLATE, seed + 6)
    canvas.part(_pauldron(pose, "n", 3.9, 3.3), PLATE, seed + 7)
    canvas.finish()


def cloak_back(pose, sway=0.0):
    t = Frame.of_torso(pose)
    if pose.lying > 0.3:
        # Fallen: the cloak lies bunched under the body, no longer than the torso.
        return polygon(t.poly([(-8.2, 15.0), (8.6, 15.0), (9.6, 2.0), (8.0, -6.0), (-8.0, -6.0), (-9.4, 2.0)]))
    hem = [(10.6 + sway, -15.2), (6.0 + sway, -16.0), (2.0 + sway, -15.4), (-2.0 + sway, -16.2), (-6.0 + sway, -15.4), (-10.0 + sway, -15.8)]
    return polygon(t.poly([(-8.2, 15.0), (8.6, 15.0), (9.8, 4.0), (10.4 + sway * 0.5, -8.0)] + hem + [(-9.6 + sway * 0.5, -8.0), (-9.2, 4.0)]))


def draw_cloak(canvas, pose, seed, cut, sway=0.0):
    """The cloak hangs behind the body: its layer is the lowest, so nothing is cut from it."""
    canvas.part(cloak_back(pose, sway), WOOL, seed)
    t = Frame.of_torso(pose)
    a, b = t.coords()
    folds = cloak_back(pose, sway) & (np.floor(a + 30) % 4 == 0) & (b < 8)
    canvas.pixels(folds, WOOL.shades[2])
    canvas.finish()


def mantle(pose):
    t = Frame.of_torso(pose)
    m = ellipse(*pose.shoulder_n, 3.6, 3.1) | ellipse(*pose.shoulder_f, 3.6, 3.1)
    m |= polygon(t.poly([(-7.6, 16.2), (8.0, 16.2), (8.4, 12.2), (3.0, 12.6), (0.6, 11.0), (-2.4, 12.6), (-8.0, 12.2)]))
    return m


def draw_mantle(canvas, pose, seed, cut):
    hidden = cut(Z_MANTLE)
    canvas.part(mantle(pose) & ~hidden, WOOL, seed)
    t = Frame.of_torso(pose)
    clasp = ellipse(*t.at(0.6, 12.6), 1.2, 1.2)
    canvas.pixels(clasp & ~hidden, BRASS)
    canvas.finish()


STEEL = Material((226, 230, 232), (178, 184, 190), (128, 134, 142), (86, 90, 98), grain=0.0)
IRON = Material((150, 146, 140), (112, 108, 104), (82, 78, 76), (56, 54, 52), grain=0.05)
WOOD = Material((164, 118, 72), (132, 92, 54), (100, 68, 40), (70, 46, 26), grain=0.14)
GRIP = Material((120, 80, 48), (92, 60, 36), (68, 44, 26), (46, 30, 18), grain=0.0)

# A held weapon's direction per frame (degrees: 0 points up, 90 to screen right). The angles keep the longest
# weapon inside the frame (left edge, right edge, the cut above the helmet).
MAIN_ANGLE = {
    "idle": [-18, -18, -18, -18],
    "walk": [-18 + 6 * math.sin(i / 6 * 2 * math.pi) for i in range(6)],
    "attack": [-8, 14, 160, 170, -22],
    "die": [-15, 90, -90, -90],
    "cast": [-10, -10, -14, -8, -8, -6],
}
OFF_ANGLE = {
    "idle": [18, 18, 18, 18],
    "walk": [18 - 6 * math.sin(i / 6 * 2 * math.pi) for i in range(6)],
    "attack": [18, 18, 12, 12, 18],
    "die": [15, -30, -90, -90],
    "cast": [34, 58, 60, 10, 12, 18],   # gathered across the chest, below the face
}


def _dir(deg):
    r = math.radians(deg)
    return math.sin(r), -math.cos(r)


class Blade:
    """A sword's look: lengths in art pixels and its materials."""

    def __init__(self, length, grip, steel, guard=3.2, rust=0.0):
        self.length, self.grip, self.steel, self.guard, self.rust = length, grip, steel, guard, rust


RUSTY = Material((196, 176, 160), (150, 134, 120), (112, 96, 84), (78, 64, 56), grain=0.0)
SWORDS = {
    "rusty_sword": Blade(13.0, 2.6, RUSTY, guard=2.8, rust=0.22),
    "iron_sword": Blade(15.0, 2.6, None, guard=3.2),
    "long_sword": Blade(18.0, 3.6, None, guard=3.8),
}


OFF_HAND_MAX_X = 34.0   # a far arm thrown out keeps what it holds nearer, so a guard or a tip stays inside the frame


def _fist(pose, off_hand):
    """Where the hand holds its item: the near hand, or the far one for the off hand."""
    return (min(pose.hand_f[0], OFF_HAND_MAX_X), pose.hand_f[1]) if off_hand else pose.hand_n


def draw_sword(canvas, pose, clip, i, seed, key="iron_sword", off_hand=False):
    """A one-handed sword: grip in the fist, a crossguard, the blade. Main hand: the near hand; off hand: the far one."""
    blade_look = SWORDS[key]
    steel = blade_look.steel or STEEL
    length = blade_look.length
    dx, dy = _dir((OFF_ANGLE if off_hand else MAIN_ANGLE)[clip][i])
    hand = _fist(pose, off_hand)
    hx, hy = hand[0], hand[1] + 0.4
    px, py = -dy, dx
    at = lambda t, s=0.0: (hx + dx * t + px * s, hy + dy * t + py * s)
    canvas.part(capsule([at(-blade_look.grip), at(1.6)], 0.8), GRIP, seed)
    canvas.part(ellipse(*at(-blade_look.grip - 0.6), 1.1, 1.1), IRON, seed + 1)
    blade = polygon([at(2.4, -1.25), at(2.4, 1.25), at(length - 2.0, 1.0), at(length, 0.0), at(length - 2.0, -1.0)])
    canvas.part(blade, steel, seed + 2)
    fuller = capsule([at(3.4), at(length - 3.0)], 0.35)
    canvas.pixels(fuller & blade, steel.shades[2])
    if blade_look.rust:
        rng = np.random.default_rng(seed)
        spots = blade & (rng.random(blade.shape) < blade_look.rust)
        canvas.pixels(spots, (128, 74, 40))
    canvas.part(capsule([at(2.0, -blade_look.guard), at(2.0, blade_look.guard)], 0.85), IRON, seed + 3)
    canvas.finish()


AXE_HEAD = Material((206, 210, 212), (160, 164, 170), (114, 118, 126), (76, 80, 88), grain=0.0)


def draw_axe(canvas, pose, clip, i, seed):
    """The great axe: a long haft in the near hand, a broad head at its far end."""
    dx, dy = _dir(MAIN_ANGLE[clip][i])
    hx, hy = pose.hand_n[0], pose.hand_n[1] + 0.4
    px, py = -dy, dx
    at = lambda t, s=0.0: (hx + dx * t + px * s, hy + dy * t + py * s)
    canvas.part(capsule([at(-3.6), at(15.4)], 0.9), WOOD, seed)
    head = polygon([at(10.6, 0.6), at(9.6, 5.8), at(12.4, 6.9), at(15.8, 6.0), at(14.8, 0.6)])
    canvas.part(head, AXE_HEAD, seed + 1)
    canvas.pixels(capsule([at(10.2, 6.2), at(15.2, 5.8)], 0.4) & head, AXE_HEAD.shades[0])
    canvas.part(capsule([at(16.0), at(16.6)], 0.9), IRON, seed + 2)
    canvas.finish()


ASH = Material((178, 138, 92), (142, 104, 64), (106, 76, 46), (72, 50, 32), grain=0.10)
DULL_CRYSTAL = Material((190, 204, 208), (134, 152, 164), (92, 108, 124), (60, 72, 88), grain=0.0)
# A staff stays upright in the hand, as a bow does: on the hit frame it is thrust out toward the target, its crystal ahead.
STAFF_MAIN_ANGLE = {
    "idle": [-12, -12, -12, -12],
    "walk": [-12 + 6 * math.sin(i / 6 * 2 * math.pi) for i in range(6)],
    "attack": [-6, 2, 20, 10, -14],
    "die": [-14, 90, -90, -90],
    "cast": [-14, -6, -2, 4, 2, -10],
}
STAFF_OFF_ANGLE = {
    "idle": [12, 12, 12, 12],
    "walk": [12 - 6 * math.sin(i / 6 * 2 * math.pi) for i in range(6)],
    "attack": [12, 12, 8, 8, 12],
    "die": [14, -30, -90, -90],
    "cast": [30, 58, 60, 6, 8, 12],
}
# Lying, the staff rests a little higher than the fist, so its crystal stays inside the frame.
STAFF_LYING_LIFT = 2.4


# How strongly the tip of a staff or a wand lights up in the frames of a cast: held up, thrown out (the hit), held.
SPELL_GLOW = {2: 1, 3: 2, 4: 1}
COLD_LIGHT = ((236, 246, 255), (150, 196, 255))
WARM_LIGHT = ((255, 250, 220), (255, 214, 110))


def glow(canvas, tip, power, light):
    """A lit core over the tip and short rays round it, longer with more power."""
    x, y = tip
    canvas.rgba[ellipse(x, y, 0.9 + power * 0.5, 0.9 + power * 0.5)] = (*light[0], 255)
    for angle in np.arange(8) * math.pi / 4:
        for far in np.arange(2.8, 2.8 + power * 1.2, 0.8):
            canvas.rgba[int(y + math.sin(angle) * far), int(x + math.cos(angle) * far)] = (*light[1], 255)


def draw_staff(canvas, pose, clip, i, seed, off_hand=False):
    """The one-handed wooden staff: a slightly crooked ash stick held at its middle, a leather wrap in the fist, a small
    dull crystal in a cleft at its top."""
    dx, dy = _dir((STAFF_OFF_ANGLE if off_hand else STAFF_MAIN_ANGLE)[clip][i])
    hand = _fist(pose, off_hand)
    hx, hy = hand[0], hand[1] + 0.4 - (STAFF_LYING_LIFT if pose.lying > 0.9 else 0.0)
    px, py = -dy, dx
    at = lambda t, s=0.0: (hx + dx * t + px * s, hy + dy * t + py * s)
    canvas.part(ellipse(*at(15.6), 1.9, 1.9) | capsule([at(14.6), at(17.4)], 1.7, 0.7), DULL_CRYSTAL, seed)
    canvas.part(capsule([at(-9.4), at(-3.0, 0.5), at(4.0), at(9.0, -0.5), at(12.4)], 0.95, 1.25), ASH, seed + 1)
    for side in (-1, 1):   # the cleft's two prongs
        canvas.part(capsule([at(12.4, side * 0.8), at(15.0, side * 2.1)], 0.6), ASH, seed + 2, outline=False)
    canvas.part(capsule([at(-3.0), at(3.0)], 1.1), GRIP, seed + 3, outline=False)
    canvas.finish()
    if pose.lying == 0:   # the fist (the body's, or its glove) closes over the staff: a gap lets it show
        canvas.cut(ellipse(hand[0], hand[1] + 0.4, 2.3, 1.9))
    if clip == "cast" and i in SPELL_GLOW and not off_hand:
        glow(canvas, at(15.6), SPELL_GLOW[i], COLD_LIGHT)


BIRCH = Material((226, 206, 174), (188, 162, 126), (142, 114, 86), (92, 70, 54), grain=0.08)
GOLDEN_BEAD = Material((255, 246, 196), (244, 206, 112), (206, 150, 60), (150, 100, 44), grain=0.0)


def draw_wand(canvas, pose, clip, i, seed, off_hand=False):
    """The wooden wand: a short pale twig held at its end as a sword is, a golden bead at its tip in a curled shoot."""
    dx, dy = _dir((OFF_ANGLE if off_hand else MAIN_ANGLE)[clip][i])
    hand = _fist(pose, off_hand)
    hx, hy = hand[0], hand[1] + 0.4
    px, py = -dy, dx
    at = lambda t, s=0.0: (hx + dx * t + px * s, hy + dy * t + py * s)
    canvas.part(capsule([at(-3.0), at(1.6)], 0.9), GRIP, seed)
    canvas.part(capsule([at(1.8), at(5.6, 0.5), at(9.4, -0.3)], 0.95, 0.75), BIRCH, seed + 1)
    canvas.part(ellipse(*at(11.6), 1.7, 1.7), GOLDEN_BEAD, seed + 2)
    canvas.part(capsule([at(9.4, -0.3), at(11.0, -2.2), at(13.4, -1.6)], 0.5), BIRCH, seed + 3, outline=False)
    canvas.finish()
    if clip == "cast" and i in SPELL_GLOW and not off_hand:
        glow(canvas, at(11.6), SPELL_GLOW[i], WARM_LIGHT)


SHIELD_MAX_X = W - 8.6   # the same for a shield, whose rim is wide


def draw_shield(canvas, pose, clip, i, seed):
    """A round wooden shield on the far arm, in front of the body: planks, an iron rim and boss."""
    cx, cy = min(pose.hand_f[0] + 0.6, SHIELD_MAX_X), pose.hand_f[1] - 2.0
    if pose.lying > 0.5:
        cx, cy = pose.hand_f[0], pose.hand_f[1] + 1.0  # still on the arm, lying across the body
    disc = ellipse(cx, cy, 6.4, 6.8)
    canvas.part(disc, IRON, seed)
    inner = ellipse(cx, cy, 5.2, 5.6)
    canvas.part(inner, WOOD, seed + 1, outline=False)
    from draw import grid
    yy, xx = grid()
    seams = inner & (np.abs(((xx - cx + 0.5) % 3.4) - 1.7) < 0.35)
    canvas.pixels(seams, WOOD.shades[3])
    canvas.part(ellipse(cx, cy, 1.7, 1.8), IRON, seed + 2)
    canvas.finish()


LEATHER_CAP = Material((150, 108, 68), (118, 82, 50), (88, 60, 36), (60, 40, 24), grain=0.1)
HELM = Material((196, 200, 204), (150, 154, 160), (108, 112, 120), (72, 76, 84), grain=0.04)
HOOD = Material((118, 112, 84), (92, 88, 64), (70, 66, 48), (48, 46, 34), grain=0.14)
LINEN = Material((200, 188, 160), (168, 156, 128), (134, 122, 98), (98, 88, 70), grain=0.1)

Z_HELMET, Z_FAR_GLOVE, Z_NEAR_GLOVE, Z_FAR_BOOT, Z_NEAR_BOOT = 43, 12, 52, 20.5, 21.5


def _head_axes(pose):
    h = Frame.of_head(pose)
    a, b = h.coords()
    return h, a, b


def draw_leather_cap(canvas, pose, seed, cut):
    h, a, b = _head_axes(pose)
    cap = ellipse(*h.at(0.0, 1.0), 9.0, 8.9) & (b >= 2.2)
    canvas.part(cap & ~cut(Z_HELMET), LEATHER_CAP, seed)
    rim = cap & (b < 3.6)
    canvas.pixels(rim & ~cut(Z_HELMET), LEATHER_CAP.shades[2])
    seam = cap & (np.abs(a) < 0.5) & (b > 4.0)
    canvas.pixels(seam & ~cut(Z_HELMET), LEATHER_CAP.shades[3])
    canvas.finish()


def draw_iron_helmet(canvas, pose, seed, cut):
    h, a, b = _head_axes(pose)
    dome = ellipse(*h.at(0.0, 1.4), 9.2, 9.4) & (b >= 1.4)
    nasal = (np.abs(a) < 0.9) & (b < 1.6) & (b > -3.6)
    hidden = cut(Z_HELMET)
    canvas.part(dome & ~hidden, HELM, seed)
    canvas.pixels(dome & (b < 2.8) & ~hidden, HELM.shades[2])
    canvas.part(nasal & ~hidden, HELM, seed + 1)
    rivets = dome & (b >= 1.6) & (b < 2.6) & (np.abs(a) > 1.5) & (np.floor(a + 30) % 3 == 0)
    canvas.pixels(rivets & ~hidden, HELM.shades[0])
    canvas.finish()


def draw_hood(canvas, pose, seed, cut):
    """A cloth hood (helmet slot): covers the head and the hair, drapes over the shoulders, the face shows."""
    h, a, b = _head_axes(pose)
    hood = ellipse(*h.at(0.0, 0.8), 9.8, 9.8)
    hood |= polygon(h.poly([(-9.8, 0.0), (-10.2, -8.0), (-8.6, -12.4), (8.6, -12.4), (10.2, -8.0), (9.8, 0.0)]))
    opening = ellipse(*h.at(0.0, -2.6), 6.4, 6.6) & (b <= 3.0)
    hood &= ~opening
    hidden = cut(Z_HELMET)
    canvas.part(hood & ~hidden, HOOD, seed)
    edge = dilate(opening) & hood
    canvas.pixels(edge & ~hidden, HOOD.shades[3])
    folds = hood & (b < -6) & (np.floor(a + 30) % 4 == 0)
    canvas.pixels(folds & ~hidden, HOOD.shades[2])
    canvas.finish()


def _glove(pose, side):
    e, hnd = getattr(pose, f"elbow_{side}"), getattr(pose, f"hand_{side}")
    wrist = (e[0] + (hnd[0] - e[0]) * 0.45, e[1] + (hnd[1] - e[1]) * 0.45)
    return capsule([wrist, hnd], 2.4, 2.3) | ellipse(hnd[0], hnd[1] + 0.6, 2.5, 2.7)


def draw_gloves(canvas, pose, seed, cut):
    for side, z in (("f", Z_FAR_GLOVE), ("n", Z_NEAR_GLOVE)):
        m = _glove(pose, side) & ~cut(z)
        canvas.part(m, LINEN, seed + (0 if side == "f" else 1))
        _wraps(canvas, m, pose)
    canvas.finish()


def _boot(pose, side):
    k, f = getattr(pose, f"knee_{side}"), getattr(pose, f"foot_{side}")
    shin = (k[0] + (f[0] - k[0]) * 0.35, k[1] + (f[1] - k[1]) * 0.35)
    t = Frame.of_torso(pose)
    dx, dy = f[0] - t.o[0], f[1] - t.o[1]
    a, b = dx * t.r[0] + dy * t.r[1], dx * t.u[0] + dy * t.u[1]
    toe = t.at(a + 2.2, b - 0.3)
    return capsule([shin, f], 2.8, 2.5) | capsule([f, toe], 1.9)


def draw_boots(canvas, pose, seed, cut):
    for side, z in (("f", Z_FAR_BOOT), ("n", Z_NEAR_BOOT)):
        m = _boot(pose, side) & ~cut(z)
        canvas.part(m, LINEN, seed + (0 if side == "f" else 1))
        _wraps(canvas, m, pose)
    canvas.finish()


def _wraps(canvas, mask, pose):
    """Cloth wraps: diagonal darker bands every few pixels."""
    t = Frame.of_torso(pose)
    a, b = t.coords()
    bands = mask & (np.floor(b * 0.9 + a * 0.4 + 40) % 3 == 0)
    canvas.pixels(bands & ~dilate(~mask), LINEN.shades[2])
