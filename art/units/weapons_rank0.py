"""The other weapons of rank 0, beside the shipped first ones and the fang's in weapons.py: the plain first step (wood, dull iron),
the militia's second one (bronze, blue cloth) and Greywatch's last one (dark steel, gold).
"""
import numpy as np

from figure import NEAR
from solid import Part, both, capsule, chain, ellipsoid, length, melt, vec
from weapons import ONE_HAND, _bow, _held, _quiver, _RoundShield


def _cloth(low, high, thick=1.4):
    return ("blue", capsule((0, low, 0), (0, high, 0), thick), .06, True)


def _long_blade(low, reach, half_width, metal, edge_width=.7, flat_bias=-.10):
    """A straight blade from its guard to its point, its two edges lighter than its flat."""
    across = lambda p, half: np.maximum((np.abs(p[..., 0]) + np.maximum(p[..., 1] - reach + half * 2.2, 0) * .45) - half, np.abs(p[..., 2]) - .8)
    whole = lambda p: np.maximum.reduce([across(p, half_width), low - p[..., 1], p[..., 1] - reach])
    flat = lambda p: np.maximum.reduce([across(p, half_width - edge_width) - .3, low - p[..., 1], p[..., 1] - reach + edge_width, np.abs(p[..., 2]) - 1.1])
    return [(metal, whole, .34, True), (metal, flat, flat_bias, False)]


def _crossguard(ramp, half, height, droop=0.0):
    """A guard whose two ends bend toward the point by droop."""
    arms = chain([(-half, height + droop, 0), (-half * .5, height, 0), (half * .5, height, 0), (half, height + droop, 0)], [1.2, 1.2, 1.2, 1.2])
    return (ramp, arms, .08, True)


def _axe_head(metal, middle, size, beard, back=0.0):
    """A blade on one side of the haft, its edge lighter: `beard` pulls its lower corner down, `back` is a spike behind."""
    flat = lambda p, x, y: length((p - vec(x * size, middle + y * size, 0)) * vec(1, 1, 0))
    whole = lambda p: np.maximum.reduce([flat(p, 0, -beard) - 7.4 * size, 4.4 * size - flat(p, 1.4, -beard - 7.2), 4.4 * size - flat(p, 1.4, 7.4 - beard * .3),
                                         .4 - p[..., 0], np.abs(p[..., 2]) - .9])
    edge = lambda p: np.maximum(whole(p) - .3, 6.1 * size - flat(p, 0, -beard))
    parts = [(metal, whole, -.04, True), (metal, edge, .34, False)]
    if back:
        parts.append((metal, capsule((-.6, middle, 0), (-back, middle - .4, 0), 1.5 * size, .5), .06, True))
    return parts


def _haft(ramp, low, high, thick=1.1):
    return (ramp, capsule((0, low, 0), (0, high, 0), thick), 0, True)


def militia_sword(figure, side):
    return _held(figure, side, _long_blade(2.6, 19, 2.0, "bronze") + [_crossguard("bronze", 3.4, 2.6), _cloth(-3, 1.6, 1.2), ("bronze", ellipsoid((0, -4, 0), (1.7, 1.6, 1.7)), .08, True)])


def greywatch_sword(figure, side):
    return _held(figure, side, _long_blade(2.8, 23, 2.5, "castle_steel", .9, -.14) + [_crossguard("gold", 4.2, 2.8, 1.4), ("leather_dark", capsule((0, -3.4, 0), (0, 1.8, 0), 1.2), 0, True),
                                                                          ("gold", ellipsoid((0, -4.6, 0), (1.9, 1.8, 1.9)), .1, True)])


def greywatch_greatsword(figure, side):
    return _held(figure, side, _long_blade(6.4, 34, 3.1, "castle_steel", 1.0, -.14) + [_crossguard("gold", 5.6, 6.4, 1.8), ("leather_dark", capsule((0, -11.4, 0), (0, 5.4, 0), 1.35), 0, True),
                                                                               ("gold", ellipsoid((0, -12.8, 0), (2.2, 2.1, 2.2)), .1, True)])


def hatchet(figure, side):
    return _held(figure, side, [_haft("wood", -4.6, 17.4), *_axe_head("mail", 14.2, .74, .6)])


def militia_axe(figure, side):
    return _held(figure, side, [_haft("wood", -4.6, 19), *_axe_head("bronze", 15, .9, 1.4), _cloth(-3.8, 2.0)])


def greywatch_axe(figure, side):
    return _held(figure, side, [_haft("leather_dark", -4.8, 20, 1.2), *_axe_head("castle_steel", 15.6, 1.05, 2.0, 4.6),
                                ("gold", capsule((0, 19.4, 0), (0, 20.2, 0), 1.7), .08, True),
                                ("gold", ellipsoid((0, -5.2, 0), (1.6, 1.5, 1.6)), .08, True)])


def hunting_bow(figure, side):
    return figure.settle(_bow(figure, "ash_wood", "cord", "bronze", "blue") + _quiver(figure))


def greywatch_bow(figure, side):
    return figure.settle(_bow(figure, "castle_steel", "cord_pale", "gold") + _quiver(figure))


def militia_shield(figure, side):
    """As the militia's jackets: blue cloth quilted over the planks, a bronze rim and boss."""
    shield = _RoundShield(figure, 8.6)
    put = shield.put

    def quilt(p, x, y):
        q = shield.flat(p)
        return -.22 * (np.minimum(np.abs(np.mod(q[..., 0] + q[..., 1] + 2.1, 4.2) - 2.1), np.abs(np.mod(q[..., 0] - q[..., 1] + 2.1, 4.2) - 2.1)) < .5)
    return figure.settle([Part("blue", put(shield.dish()), "OffHand", bias=.02, texture=quilt), Part("bronze", put(shield.rim), "OffHand"),
                          Part("bronze", put(ellipsoid((0, 0, .7), (2.8, 2.8, 2.4))), "OffHand", bias=.12)])


def boarhide_shield(figure, side):
    """A boar's hide stretched over the wood: bristles round the rim, two belts crossed under an iron boss."""
    shield = _RoundShield(figure, 8.8)
    put = shield.put
    belts = both(shield.dish(.4), lambda p: np.minimum(np.abs(p[..., 0] + p[..., 1]), np.abs(p[..., 0] - p[..., 1])) * .71 - .9)
    tufts = lambda p: shield.rim(p) - .3 * np.sin(np.arctan2(p[..., 1], p[..., 0]) * 12)
    return figure.settle([Part("leather", put(shield.dish()), "OffHand", bias=.14), Part("leather_dark", put(belts), "OffHand", bias=-.06, is_lined=False),
                          Part("boar_bristle", put(tufts), "OffHand", bias=.08),
                          Part("steel", put(ellipsoid((0, 0, .8), (3.0, 3.0, 2.6))), "OffHand")])


def greywatch_shield(figure, side):
    """As the castle's plate: dark steel plates nailed side by side in a steel rim, a thin gold line across them."""
    shield = _RoundShield(figure, 9.0)
    put = shield.put

    def seams(p, x, y):
        q = shield.flat(p)
        return -.40 * (np.abs(np.mod(np.arctan2(q[..., 1], q[..., 0]), np.pi / 3) - np.pi / 6) * np.hypot(q[..., 0], q[..., 1]) < .75)
    line = both(shield.dish(.4), lambda p: np.abs(np.hypot(p[..., 0], p[..., 1]) - 7.2) - .6)
    return figure.settle([Part("castle_steel", put(shield.dish()), "OffHand", bias=.06, texture=seams), Part("gold", put(line), "OffHand", bias=-.05, is_lined=False),
                          Part("castle_steel", put(shield.rim), "OffHand", bias=-.04), Part("castle_steel", put(ellipsoid((0, 0, .9), (3.3, 3.3, 3.0))), "OffHand", bias=.24)])


def ash_staff(figure, side):
    """A straight pale stick with a bronze ring round a clear stone."""
    glow = figure.pose.glow
    ring = lambda p: np.maximum(np.abs(length((p - vec(0, 18, 0)) * vec(1, 1, 0)) - 3.4) - .9, np.abs(p[..., 2]) - 1.0)
    return _held(figure, side, [_haft("ash_wood", -12, 14, 1.25), ("bronze", ring, .1, True), ("bronze", capsule((0, 13, 0), (0, 14, 0), 1.8), .05, True), _cloth(-2.8, 2.8, 1.6),
                                ("gem_clear", ellipsoid((0, 18, .3), (1.8 + glow * .5, 1.9 + glow * .5, 1.6 + glow * .5)), .2 + glow * .5, True)])


def greywatch_staff(figure, side):
    """Dark, shod with gold, a green stone between two steel blades that curve in over it."""
    glow = figure.pose.glow
    horns = [chain([(x * .6, 13.4, 0), (x * 3.4, 16.6, 0), (x * 3.4, 20.6, 0), (x * 1.2, 24.4, 0)], [1.2, 1.3, 1.0, .4]) for x in (-1, 1)]
    return _held(figure, side, [_haft("leather_dark", -12, 13.4, 1.3), ("gold", capsule((0, -12.8, 0), (0, -10.6, 0), 1.6), .08, True), ("gold", capsule((0, 12.4, 0), (0, 13.4, 0), 1.9), .08, True),
                                ("castle_steel", melt(.4, *horns), .22, True),
                                ("gem_green", ellipsoid((0, 18.4, .4), (1.7 + glow * .5, 2.7 + glow * .5, 1.7 + glow * .5)), .2 + glow * .5, True)])


def notched_greatsword(figure, side):
    """Dull iron, its edge bitten in three places."""
    bites = lambda p: np.minimum.reduce([length((p - vec(x, y, 0)) * vec(1, 1, 0)) - 1.3 for x, y in ((2.9, 14), (-2.9, 20), (2.9, 26))])
    blade = [(ramp, both(shape, lambda p: -bites(p)), bias, is_lined) for ramp, shape, bias, is_lined in _long_blade(6.4, 31, 2.5, "mail", .8)]
    return _held(figure, side, blade + [_crossguard("mail", 4.2, 6.4), ("leather", capsule((0, -11, 0), (0, 5.4, 0), 1.3), 0, True), ("mail", ellipsoid((0, -12.2, 0), (1.7, 1.6, 1.7)), .05, True)])


def militia_greatsword(figure, side):
    return _held(figure, side, _long_blade(6.4, 33, 2.8, "bronze", .9) + [_crossguard("bronze", 4.8, 6.4), _cloth(-11.4, 5.4, 1.35), ("bronze", ellipsoid((0, -12.6, 0), (2.0, 1.9, 2.0)), .08, True)])


def felling_axe(figure, side):
    """A woodcutter's: a narrow wedge on a long haft."""
    return _held(figure, side, [_haft("wood", -11, 25, 1.2), *_axe_head("mail", 20.4, 1.0, .3, 3.4)])


def militia_great_axe(figure, side):
    return _held(figure, side, [_haft("wood", -11, 26, 1.2), *_axe_head("bronze", 20, 1.35, 1.2), _cloth(-9, -2, 1.5), _cloth(3, 8, 1.5)])


def greywatch_great_axe(figure, side):
    """A blade on both sides of a leather haft."""
    size, middle = 1.3, 20
    right = _axe_head("castle_steel", middle, size, 1.0)
    left = [(ramp, lambda p, shape=shape: shape(p * vec(-1, 1, 1)), bias, is_lined) for ramp, shape, bias, is_lined in _axe_head("castle_steel", middle, size * .8, 1.0)]
    return _held(figure, side, [_haft("leather_dark", -11, 26.6, 1.3), *right, *left, ("gold", capsule((0, 26.4, 0), (0, 27.4, 0), 1.8), .08, True),
                                ("gold", ellipsoid((0, -11.8, 0), (1.9, 1.8, 1.9)), .08, True)])


def tall_ash_staff(figure, side):
    """The two-handed one: a wider ring, a bronze foot."""
    glow = figure.pose.glow
    ring = lambda p: np.maximum(np.abs(length((p - vec(0, 23, 0)) * vec(1, 1, 0)) - 5.0) - 1.1, np.abs(p[..., 2]) - 1.1)
    return _held(figure, side, [_haft("ash_wood", -19, 17.6, 1.4), ("bronze", ring, .1, True), ("bronze", capsule((0, 16, 0), (0, 17.4, 0), 2.1), .05, True),
                                ("bronze", capsule((0, -20.4, 0), (0, -17.6, 0), 1.7), .05, True), _cloth(-9, 1.6, 1.9),
                                ("gem_clear", ellipsoid((0, 23, .4), (2.6 + glow * .5, 2.9 + glow * .5, 2.2 + glow * .5)), .2 + glow * .5, True)])


def greywatch_tall_staff(figure, side):
    """The two-handed one: three steel blades round a long green stone."""
    glow = figure.pose.glow
    horns = [chain([(x * .6, 17, z), (x * 4.6, 21, z * 2), (x * 4.8, 26, z * 2), (x * 1.6, 31.6, z)], [1.5, 1.6, 1.3, .5]) for x, z in ((-1, 0), (1, 0), (.1, -1.6))]
    return _held(figure, side, [_haft("leather_dark", -19, 17, 1.5), ("gold", capsule((0, -20.6, 0), (0, -17.4, 0), 1.9), .08, True), ("gold", capsule((0, 15.6, 0), (0, 17, 0), 2.4), .08, True),
                                ("gold", capsule((0, 2.2, 0), (0, 3.0, 0), 1.9), .08, True), ("castle_steel", melt(.4, *horns), .22, True),
                                ("gem_green", ellipsoid((0, 24, .5), (2.5 + glow * .5, 4.4 + glow * .5, 2.4 + glow * .5)), .2 + glow * .5, True)])


def _spear_head(metal, low, reach, half_width, edge_bias=.34, flat_bias=-.10):
    """A leaf on a socket, widest low down, its two edges lighter than its flat."""
    along = lambda p: np.clip((p[..., 1] - low) / (reach - low), 0, 1)
    width = lambda p, half: half * np.minimum(.35 + along(p) * 3.0, np.sqrt(np.clip(1.06 - along(p), 0, 1)) * 1.12)
    leaf = lambda p, half: np.maximum.reduce([(np.abs(p[..., 0]) - width(p, half)) * .8, np.abs(p[..., 2]) - .9, low - p[..., 1], p[..., 1] - reach])
    flat = lambda p: np.maximum(leaf(p, half_width - .9) - .2, np.abs(p[..., 2]) - 1.2)
    return [(metal, lambda p: leaf(p, half_width), edge_bias, True), (metal, flat, flat_bias, False)]


def _spear(figure, side, haft, head, *bindings):
    """Its foot is on the ground when it is held upright beside the body."""
    return _held(figure, side, [_haft(haft, -19.4, 21, 1.15), *bindings, *head])


def old_spear(figure, side):
    """A worn ash pole, a dull iron point tied on with cord."""
    return _spear(figure, side, "wood", _spear_head("mail", 20.4, 30, 2.5), ("cord", capsule((0, 18.4, 0), (0, 20.8, 0), 1.55), -.1, True))


def militia_spear(figure, side):
    return _spear(figure, side, "wood", _spear_head("bronze", 20.4, 31.4, 2.7), ("bronze", capsule((0, 18.6, 0), (0, 21.4, 0), 1.6), .05, True), _cloth(-3, 3, 1.4),
                  ("blue", capsule((0, 17.6, 0), (0, 18.6, 0), 1.7), .06, True))


def greywatch_spear(figure, side):
    """A long winged point."""
    wings = chain([(-4.4, 21.6, 0), (-2, 19.8, 0), (2, 19.8, 0), (4.4, 21.6, 0)], [.6, 1.1, 1.1, .6])
    return _spear(figure, side, "leather_dark", _spear_head("castle_steel", 21, 33.4, 3.0, .34, -.14), ("gold", wings, .08, True), ("gold", capsule((0, 17.4, 0), (0, 18.4, 0), 1.8), .08, True),
                  ("gold", capsule((0, -20, 0), (0, -17.6, 0), 1.6), .08, True))



_SWORD, _ONE = (ONE_HAND, ("one_handed", "dual")), (("one_handed",), ())
_TWO, _STAFF, _BOW, _SHIELD = (("two_handed",), ()), (("staff",), ()), (("bow",), ()), ((), ("one_handed", "spear_shield"))
_SPEAR = (("spear", "spear_shield"), ())

# As weapons.HELD: item: (drawer, the sets in the leading hand, the sets in the other hand)
HELD = {draw.__name__: (draw, *sets) for sets, drawers in (
    (_SWORD, (militia_sword, greywatch_sword)), (_ONE, (hatchet, militia_axe, ash_staff, greywatch_axe, greywatch_staff)),
    (_TWO, (notched_greatsword, felling_axe, militia_greatsword, militia_great_axe, greywatch_greatsword, greywatch_great_axe)),
    (_SPEAR, (old_spear, militia_spear, greywatch_spear)),
    (_STAFF, (tall_ash_staff, greywatch_tall_staff)), (_BOW, (hunting_bow, greywatch_bow)), (_SHIELD, (militia_shield, boarhide_shield, greywatch_shield))) for draw in drawers}
