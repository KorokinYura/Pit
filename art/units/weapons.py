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


def club(figure, side):
    """A bandit's, no item; studded with nails."""
    def nail(height, angle):
        out, foot = vec(np.cos(angle), 0, np.sin(angle)), vec(0, height, 0)
        return "steel", capsule(foot + out * 1.6, foot + out * 4.0 + vec(0, .5, 0), .75, .4), .2, False
    shaft = chain([(0, -4.6, 0), (.3, 3, 0), (-.2, 9, 0), (.2, 14, 0), (0, 18.6, 0)], [1.3, 1.35, 2.2, 3.0, 2.7])
    nails = [nail(height, angle) for height, angle in ((11, .2), (12.8, 1.5), (14.6, 2.9), (16.4, 1.9), (17.4, .4))]
    return _held(figure, side, [("wood", shaft, -.06, True), ("leather_dark", capsule((0, -3, 0), (.2, 2.4, 0), 1.6), 0, False), *nails])


def _bow(figure, wood, cord, tips=None, grip_ramp="leather_dark"):
    pose, hand, other = figure.pose, figure.hand[FAR_SIDE], figure.hand[NEAR]
    limb = [(1.4, -17, 0), (-1.8, -14, 0), (2, -7, 0), (3, 0, 0), (2, 7, 0), (-1.8, 14, 0), (1.4, 17, 0)]
    grip = hand + vec(1.0, .6, 1)
    axes = _axes(_bow_way(pose.draw is not None))
    is_drawn = bool(pose.draw)
    parts = [Part(wood, placed(chain(limb, [.8, 1.1, 1.6, 1.7, 1.6, 1.1, .8]), grip, axes), "MainHand", keeps_lone_pixels=True),
             Part(grip_ramp, placed(capsule((3, -2.4, 0), (3, 2.4, 0), 2.1), grip, axes), "MainHand")]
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


class _RoundShield:
    """The shapes of a round shield of planks on the arm."""
    def __init__(self, figure, radius):
        self.center, self.axes, self.radius = figure.hand[NEAR] + vec(-1.0, 1.2, 4.0), rotation(-14, 4), radius

    def put(self, shape):
        return placed(shape, self.center, self.axes)

    def dish(self, raised=0):
        """The bowed face, `raised` toward the enemy."""
        return lambda p: np.maximum(self._out(p) - self.radius, np.abs(p[..., 2] + self._out(p) ** 2 * .02 - raised) - .9)

    def rim(self, p):
        return np.maximum(np.abs(self._out(p) - self.radius) - 1.2, np.abs(p[..., 2] + 1.3) - 1.3)

    def planks(self, p, x, y):
        """The texture: a dark gap between the planks."""
        return -.20 * (np.abs(np.mod(self.flat(p)[..., 0] + 1.7, 3.4) - 1.7) > 1.25)

    def flat(self, p):
        """A texture's points in the shield's own space."""
        return (p - self.center) @ self.axes

    def _out(self, p):
        return np.sqrt(p[..., 0] ** 2 + p[..., 1] ** 2)


def wooden_shield(figure, side):
    shield = _RoundShield(figure, 8.4)
    return figure.settle([Part("wood", shield.put(shield.dish()), "OffHand", bias=-.06, texture=shield.planks), Part("iron", shield.put(shield.rim), "OffHand"),
                          Part("steel", shield.put(ellipsoid((0, 0, .7), (2.8, 2.8, 2.4))), "OffHand")])


# ---------- made of the rat king's fang ----------
# No iron on any of them but the arrows: blades are the fang itself, lashed on with leather and red cloth.

def _tooth(points, radii):
    """The fang: a curved ivory tooth, lighter toward its point."""
    return ("ivory", chain(points, radii), .12, True)


def _fang_grip(low, high, thick=1.5):
    return ("scarf", capsule((0, low, 0), (0, high, 0), thick), .04, True)


def _lashing(low, high, thick):
    return ("leather_dark", capsule((0, low, 0), (0, high, 0), thick), .1, True)


def _fang_blade(low, reach, half_width, bend):
    """The whole fang ground to a blade: it bows toward its edge, whose half is the lighter one, and ends in a long point."""
    along = lambda p: np.clip((p[..., 1] - low) / (reach - low), 0, 1)
    middle = lambda p: bend * (np.sin(along(p) * np.pi) - .9 * along(p) ** 2)
    width = lambda p: half_width * np.sqrt(np.clip(1.04 - along(p) ** 2.2, 0, 1))
    across = lambda p: p[..., 0] - middle(p)
    whole = lambda p: np.maximum.reduce([(np.abs(across(p)) - width(p)) * .8, np.abs(p[..., 2]) - .9, low - p[..., 1], p[..., 1] - reach])
    back = both(whole, lambda p: across(p) + half_width * .15)
    stained = both(whole, lambda p: p[..., 1] - low - (reach - low) * .2)
    return [("ivory", whole, .16, True), ("ivory", back, -.10, False), ("ivory", stained, -.30, False)]


def _fang_guard(half, height):
    return ("leather_dark", capsule((-half, height, 0), (half, height, 0), 1.35), .1, True)


def fang_sword(figure, side):
    return _held(figure, side, _fang_blade(2.4, 21, 2.3, 1.7) + [_fang_guard(2.6, 2.8), _fang_grip(-3, 1.6, 1.3), ("ivory", ellipsoid((0, -4, 0), (1.6, 1.5, 1.6)), 0, True)])


def fang_greatsword(figure, side):
    return _held(figure, side, _fang_blade(6, 33, 3.2, 2.4) + [_fang_guard(4.2, 6.4), _fang_grip(-11.4, 5.4, 1.35), ("ivory", ellipsoid((0, -12.6, 0), (1.9, 1.8, 1.9)), 0, True)])


def _fang_bit(middle, size):
    """An axe's blade cut of the fang, its edge away from the haft and its point hooking down like a beard."""
    flat = lambda p, center: length((p - vec(*center, 0)) * vec(1, 1, 0))
    outline = lambda p: np.maximum.reduce([flat(p, (.6 * size, middle + .6 * size)) - 8.2 * size, 4.6 * size - flat(p, (.4 * size, middle - 6.4 * size)),
                                           5.0 * size - flat(p, (1.2 * size, middle + 8.0 * size)), .4 - p[..., 0]])
    whole = lambda p: np.maximum(outline(p), np.abs(p[..., 2]) - .9)
    root = lambda p: np.maximum(whole(p), flat(p, (.6 * size, middle + .6 * size)) - 3.9 * size)
    edge = lambda p: np.maximum(whole(p), 6.6 * size - flat(p, (.6 * size, middle + .6 * size)))
    return [("ivory", whole, .08, True), ("ivory", root, -.12, False), ("ivory", edge, .34, False)]


def fang_axe(figure, side):
    return _held(figure, side, [("wood", capsule((0, -4.6, 0), (0, 19, 0), 1.1), 0, True), *_fang_bit(15, 1.0), _lashing(13, 17.4, 1.7), _fang_grip(-3.8, 2.0)])


def fang_great_axe(figure, side):
    return _held(figure, side, [("wood", capsule((0, -11, 0), (0, 26.4, 0), 1.2), 0, True), *_fang_bit(20, 1.5), _lashing(16.6, 23.4, 1.9),
                                _fang_grip(-9, -2), _fang_grip(3, 8)])


def fang_spear(figure, side):
    """The fang straightened to a point, lashed on with leather, red cloth under it."""
    point = [("ivory", chain([(0, 19, 0), (.9, 25, 0), (0, 32, 0)], [2.3, 2.0, .4]), .16, True), ("ivory", chain([(-1.0, 20, .3), (-.3, 25, .3), (-.4, 29, .3)], [1.2, 1.0, .3]), -.16, False)]
    return _held(figure, side, [("wood", capsule((0, -19.4, 0), (0, 20, 0), 1.15), 0, True), *point, _lashing(17.6, 20.8, 1.9), _fang_grip(-3, 3, 1.5), _fang_grip(15, 17.4, 1.5)])


def fang_bow(figure, side):
    return figure.settle(_bow(figure, "leather_dark", "cord", "ivory") + _quiver(figure))


def fang_staff(figure, side):
    """The fang curls over a red stone like a crook."""
    glow = figure.pose.glow
    return _held(figure, side, [("wood", chain([(0, -12, 0), (.5, -4, 0), (-.4, 6, 0), (0, 13, 0)], [1.2, 1.25, 1.3, 1.5]), 0, True),
                                _tooth([(-.2, 13.4, 0), (-2.6, 17.4, 0), (-1.2, 21.8, 0), (3.2, 22.8, 0)], [1.8, 1.6, 1.2, .4]),
                                _lashing(11.4, 13.6, 1.9), _fang_grip(-2.6, 2.6),
                                ("red", ellipsoid((1.6, 18.0, .4), (1.7 + glow * .5, 2.1 + glow * .5, 1.6 + glow * .5)), .3 + glow * .5, True)])


def fang_tall_staff(figure, side):
    glow = figure.pose.glow
    shaft = chain([(0, -19, 0), (.7, -11, 0), (-.6, -2, 0), (.5, 8, 0), (0, 17, 0)], [1.3, 1.4, 1.5, 1.6, 1.9])
    return _held(figure, side, [("wood", shaft, 0, True), ("ivory", capsule((0, -20.8, 0), (.1, -17.4, 0), .8, 1.6), 0, True), _fang_grip(-9, 1.6, 1.9),
                                _tooth([(-.2, 17, 0), (-4.4, 21.8, 0), (-3.6, 28.0, 0), (2.8, 30.2, 0)], [2.5, 2.2, 1.6, .5]),
                                _tooth([(.8, 17.4, .4), (3.8, 19.4, .4), (5.0, 22.8, .4)], [1.7, 1.3, .4]), _lashing(14.6, 17.6, 2.6),
                                ("red", ellipsoid((.6, 23.6, .5), (2.4 + glow * .5, 3.2 + glow * .5, 2.3 + glow * .5)), .3 + glow * .5, True)])


def fang_shield(figure, side):
    """Red planks in a leather rim, four splinters of the fang round its point in the middle."""
    shield = _RoundShield(figure, 8.8)
    put = shield.put
    splinters = [put(chain([(x * 2.6, y * 2.6, .6), (x * 7.4, y * 7.4, -.4)], [1.5, .5])) for x, y in ((1, 0), (-1, 0), (0, 1), (0, -1))]
    return figure.settle([Part("scarf", put(shield.dish()), "OffHand", bias=-.02, texture=shield.planks), Part("leather", put(shield.rim), "OffHand", bias=-.05),
                          *[Part("ivory", splinter, "OffHand", bias=.02) for splinter in splinters],
                          Part("ivory", put(chain([(0, -.4, 1.6), (1.0, -1.0, 4.6), (3.0, -3.2, 7.6)], [2.4, 1.8, .5])), "OffHand", bias=.14)])


# item: (drawer, the sets in the leading hand, the sets in the other hand)
HELD = {
    "rusty_sword": (rusty_sword, ONE_HAND, ("one_handed", "dual")),
    "iron_sword": (iron_sword, ONE_HAND, ("one_handed", "dual")),
    "long_sword": (long_sword, ONE_HAND, ("one_handed", "dual")),
    "wooden_staff": (wooden_staff, ONE_HAND, ("one_handed", "dual")),
    "tall_staff": (tall_staff, ("staff",), ()),
    "great_axe": (great_axe, ("two_handed",), ()),
    "short_bow": (short_bow, ("bow",), ()),
    "rune_bow": (rune_bow, ("bow",), ()),
    "wooden_shield": (wooden_shield, (), ("one_handed", "spear_shield")),
    "fang_sword": (fang_sword, ONE_HAND, ("one_handed", "dual")),
    "fang_axe": (fang_axe, ONE_HAND, ("one_handed", "dual")),
    "fang_greatsword": (fang_greatsword, ("two_handed",), ()),
    "fang_great_axe": (fang_great_axe, ("two_handed",), ()),
    "fang_spear": (fang_spear, ("spear", "spear_shield"), ()),
    "fang_bow": (fang_bow, ("bow",), ()),
    "fang_staff": (fang_staff, ONE_HAND, ("one_handed", "dual")),
    "fang_tall_staff": (fang_tall_staff, ("staff",), ()),
    "fang_shield": (fang_shield, (), ("one_handed", "spear_shield")),
}
