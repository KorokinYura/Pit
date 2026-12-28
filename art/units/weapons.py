"""What people hold: weapons, bows and the shield, as parts on a figure.Figure.

A weapon is built upright around the hand that holds it (y along the weapon, x across the blade, z its flat side) and turned
to the pose's way.
"""
import numpy as np

from figure import FAR_SIDE, NEAR
from solid import Part, both, box, capsule, chain, ellipsoid, length, melt, placed, rotation, vec

ONE_HAND = ("one_handed", "dual")


def _axes(way):
    flat = vec(0, 0, 1) - way * way[2]
    flat /= np.linalg.norm(flat)
    return np.stack([np.cross(way, flat), way, flat], -1)


def _held(figure, side, pieces):
    """pieces: (ramp, shape, bias, is_lined)."""
    way = figure.main_way if side == FAR_SIDE else figure.off_way
    layer = "MainHand" if side == FAR_SIDE else "OffHand"
    axes = _axes(way)
    return figure.settle([Part(ramp, placed(shape, figure.hand[side], axes), layer, bias, is_lined=is_lined, keeps_lone_pixels=True) for ramp, shape, bias, is_lined in pieces])


def _blade(reach, half_width, metal):
    edge = lambda p: np.maximum.reduce([(np.abs(p[..., 0]) + (p[..., 1] - reach) * .5) * .85, np.abs(p[..., 0]) - half_width, np.abs(p[..., 2]) - .6, 2 - p[..., 1]])
    return [(metal, both(edge, lambda p: p[..., 0]), .30, False), (metal, both(edge, lambda p: -p[..., 0]), -.12, False)]


def _hilt(ramp, half_guard=4.0, grip=3.0):
    return [(ramp, capsule((-half_guard, 2.6, 0), (half_guard, 2.6, 0), 1.15), .06, True), ("leather", capsule((0, -grip, 0), (0, 2, 0), 1.1), 0, True),
            (ramp, ellipsoid((0, -grip - 1, 0), (1.6, 1.6, 1.6)), .08, True)]


def rusty_sword(figure, side):
    return _held(figure, side, _blade(17, 1.7, "rusty") + _hilt("rusty", 3.4))


def iron_sword(figure, side):
    return _held(figure, side, _blade(20, 1.8, "steel") + _hilt("iron"))


def long_sword(figure, side):
    return _held(figure, side, _blade(24, 2.0, "steel") + _hilt("gold", 4.4))


def great_axe(figure, side):
    size, reach = 1.5, 24
    middle = reach - 2.6 * size
    head = lambda p: np.maximum.reduce([length((p - vec(6.2 * size, middle, 0)) * vec(1, 1, 0)) - 6.4 * size, np.abs(p[..., 2]) - .8, 1.0 - p[..., 0],
                                        p[..., 0] - 5.6 * size])
    return _held(figure, side, [("wood", capsule((0, -11, 0), (0, reach + 1.6, 0), 1.15), 0, True), ("steel", head, .08, True),
                                ("iron", box((0, middle, 0), (1.7, 2.2 * size, 1.5)), 0, True)])


def wooden_staff(figure, side):
    glow = figure.pose.glow
    fork = [chain([(0, 13, 0), (tip * 2.8, 16.4, 0), (tip * 2.0, 20.4, 0)], [1.2, 1.1, .6]) for tip in (-1, 1)]
    return _held(figure, side, [("wood", chain([(0, -12, 0), (.6, -4, 0), (-.5, 6, 0), (.2, 14, 0)], [1.2, 1.25, 1.3, 1.6]), 0, True), ("wood", melt(.4, *fork), 0, True),
                                ("gem_blue", ellipsoid((0, 18, .4), (1.9 + glow * .5, 2.9 + glow * .5, 1.8 + glow * .5)), .18 + glow * .5, True)])


def tall_staff(figure, side):
    """Long and gnarled, bound in leather where the hands go, an iron foot, a big crystal in three wooden claws."""
    glow = figure.pose.glow
    claws = [chain([(0, 17, 0), (x * 3.6, 20.6, z * 3.2), (x * 4.0, 25.4, z * 3.4), (x * 2.2, 29.4, z * 1.8)], [1.5, 1.35, 1.1, .6])
             for x, z in ((-1, 0), (1, 0), (.1, -1))]
    shaft = chain([(0, -19, 0), (.8, -11, 0), (-.7, -2, 0), (.6, 8, 0), (-.2, 17.4, 0)], [1.3, 1.4, 1.5, 1.6, 2.2])
    return _held(figure, side, [("wood", shaft, 0, True), ("iron", capsule((0, -20.4, 0), (.1, -17.4, 0), 1.7), .05, True),
                                ("leather", capsule((.1, -9.6, 0), (-.5, 1.6, 0), 1.9), 0, True), ("gold", ellipsoid((-.1, 16.2, 0), (2.7, 1.2, 2.7)), .06, True),
                                ("wood", melt(.4, *claws), 0, True),
                                ("gem_blue", ellipsoid((0, 24, .5), (2.7 + glow * .5, 4.3 + glow * .5, 2.6 + glow * .5)), .18 + glow * .5, True)])


def wooden_wand(figure, side):
    glow = figure.pose.glow
    return _held(figure, side, [("wood", chain([(0, -4, 0), (.4, 5, 0), (-.3, 12, 0)], [1.3, 1.15, 1.0]), 0, True), ("gold", ellipsoid((0, 12.4, 0), (1.7, 1.3, 1.7)), 0, True),
                                ("gem_gold", ellipsoid((0, 15, .3), (2 + glow * .6, 2.6 + glow * .6, 2 + glow * .6)), .18 + glow * .5, True)])


def club(figure, side):
    """A bandit's, no item; studded with nails."""
    def nail(height, angle):
        out, foot = vec(np.cos(angle), 0, np.sin(angle)), vec(0, height, 0)
        return "steel", capsule(foot + out * 1.6, foot + out * 4.0 + vec(0, .5, 0), .75, .4), .2, False
    shaft = chain([(0, -4.6, 0), (.3, 3, 0), (-.2, 9, 0), (.2, 14, 0), (0, 18.6, 0)], [1.3, 1.35, 2.2, 3.0, 2.7])
    nails = [nail(height, angle) for height, angle in ((11, .2), (12.8, 1.5), (14.6, 2.9), (16.4, 1.9), (17.4, .4))]
    return _held(figure, side, [("wood", shaft, -.06, True), ("leather_dark", capsule((0, -3, 0), (.2, 2.4, 0), 1.6), 0, False), *nails])


def _bow(figure, wood, cord, tips=None):
    pose, hand, other = figure.pose, figure.hand[FAR_SIDE], figure.hand[NEAR]
    limb = [(1.4, -17, 0), (-1.8, -14, 0), (2, -7, 0), (3, 0, 0), (2, 7, 0), (-1.8, 14, 0), (1.4, 17, 0)]
    grip = hand + vec(1.0, .6, 1)
    axes = _axes(_bow_way(pose.draw is not None))
    is_drawn = bool(pose.draw)
    parts = [Part(wood, placed(chain(limb, [.8, 1.1, 1.6, 1.7, 1.6, 1.1, .8]), grip, axes), "MainHand", keeps_lone_pixels=True),
             Part("leather_dark", placed(capsule((3, -2.4, 0), (3, 2.4, 0), 2.1), grip, axes), "MainHand")]
    if tips:
        parts += [Part(tips, placed(ellipsoid(end, (1.4, 1.6, 1.3)), grip, axes), "MainHand", bias=.1) for end in (limb[0], limb[-1])]
    if not is_drawn:
        parts.append(Part(cord, placed(capsule(limb[0], limb[-1], .45), grip, axes), "MainHand", bias=.1, is_lined=False))
        return parts
    ends = [grip + axes @ vec(*end) + vec(0, 0, .5) for end in (limb[0], limb[-1])]
    parts += [Part(cord, capsule(end, other + vec(1.5, 0, 1.5), .5), "MainHand", bias=.1, is_lined=False) for end in ends]
    point = grip + vec(7, 0, 1.5)
    return parts + [Part("wood", capsule(other + vec(1, .4, 2), point, .75), "MainHand", bias=.15),
                    Part("steel", capsule(point, point + vec(3, 0, 0), 1.4, .4), "MainHand", bias=.2)]


def _bow_way(is_raised):
    lean = 4 if is_raised else 16
    return vec(np.sin(np.radians(lean)), np.cos(np.radians(lean)), 0)


def _quiver(figure):
    low, high = figure.raised((-6, 21, -7)), figure.raised((-10.6, 32, -8))
    x, y, z = high
    fletches = [capsule((x + dx, y + 1, z + dz), (x + dx - 2, y + 6.5, z + dz), .8, 1.3) for dx, dz in ((-2, .4), (0, 1.4), (2, 0))]
    return [Part("leather", figure.on_body(capsule(low, high, 3.2, 3.6)), "MainHand")] + [Part("cord", figure.on_body(f), "MainHand", bias=.08) for f in fletches]


def short_bow(figure, side):
    return figure.settle(_bow(figure, "wood", "cord") + _quiver(figure))


def rune_bow(figure, side):
    return figure.settle(_bow(figure, "wood_violet", "cord_pale", "steel") + _quiver(figure))


def wooden_shield(figure, side):
    center, axes = figure.hand[NEAR] + vec(-1.0, 1.2, 4.0), rotation(-14, 4)
    out = lambda p: np.sqrt(p[..., 0] ** 2 + p[..., 1] ** 2)
    dish = lambda p: np.maximum(out(p) - 8.4, np.abs(p[..., 2] + out(p) ** 2 * .02) - .9)
    rim = lambda p: np.maximum(np.abs(out(p) - 8.4) - 1.2, np.abs(p[..., 2] + 1.3) - 1.3)
    planks = lambda p, x, y: -.20 * (np.abs(np.mod(((p - center) @ axes)[..., 0] + 1.7, 3.4) - 1.7) > 1.25)
    return figure.settle([Part("wood", placed(dish, center, axes), "OffHand", bias=-.06, texture=planks), Part("iron", placed(rim, center, axes), "OffHand"),
                          Part("steel", placed(ellipsoid((0, 0, .7), (2.8, 2.8, 2.4)), center, axes), "OffHand")])


# item: (drawer, the sets in the leading hand, the sets in the other hand)
HELD = {
    "rusty_sword": (rusty_sword, ONE_HAND, ("one_handed", "dual")),
    "iron_sword": (iron_sword, ONE_HAND, ("one_handed", "dual")),
    "long_sword": (long_sword, ONE_HAND, ("one_handed", "dual")),
    "wooden_staff": (wooden_staff, ONE_HAND, ("one_handed", "dual")),
    "tall_staff": (tall_staff, ("staff",), ()),
    "wooden_wand": (wooden_wand, ONE_HAND, ("one_handed", "dual")),
    "great_axe": (great_axe, ("two_handed",), ()),
    "short_bow": (short_bow, ("bow",), ()),
    "rune_bow": (rune_bow, ("bow",), ()),
    "wooden_shield": (wooden_shield, (), ("one_handed", "spear_shield")),
}
