"""The weapons of rank 1, by step: bronze, iron (the shipped ones), black steel with the foreman's embers in it, pale ore.

A sample so far: one weapon of each way to fight.
"""
import numpy as np

from figure import NEAR
from solid import Part, both, capsule, chain, ellipsoid, length, melt, vec
from weapons import _bow, _held, _quiver, _RoundShield
from weapons_rank0 import _axe_head, _crossguard, _haft, _long_blade


def _leaf_blade(low, reach, waist, belly, metal):
    """A bronze blade as a long leaf: narrow above the guard, widest past its middle, a raised rib."""
    along = lambda p: np.clip((p[..., 1] - low) / (reach - low), 0, 1)
    half = lambda p: np.minimum(waist + (belly - waist) * np.sin(np.clip(along(p) / .62, 0, 1.45) * np.pi / 2) ** 2, (reach - p[..., 1]) * .62)
    whole = lambda p: np.maximum.reduce([(np.abs(p[..., 0]) - half(p)) * .85, np.abs(p[..., 2]) - .8, low - p[..., 1]])
    flat = lambda p: np.maximum.reduce([(np.abs(p[..., 0]) - half(p) + .8) * .85, np.abs(p[..., 2]) - 1.1, low - p[..., 1]])
    return [(metal, whole, .30, True), (metal, flat, -.10, False)]


def _ember(low, high, thick=.55):
    """A seam that still glows, down the middle of a black blade."""
    return ("ember", capsule((0, low, .8), (0, high, .8), thick), .1, False)


def _knob(ramp, height, size=1.8):
    return (ramp, ellipsoid((0, height, 0), (size, size * .95, size)), .08, True)


def _grip(ramp, low, high, thick=1.2):
    return (ramp, capsule((0, low, 0), (0, high, 0), thick), 0, True)


def _pale_blade(low, reach, half_width):
    """Of pale ore: a long point, a dark blue line down its flat."""
    return _long_blade(low, reach, half_width, "pale_ore", .8, -.08) + [("night_cloth", capsule((0, low + 1, .9), (0, reach - half_width * 3.4, .9), .5), .1, False)]


def bronze_sword(figure, side):
    return _held(figure, side, _leaf_blade(2.6, 21, 1.5, 2.9, "bronze_gold") + [_crossguard("bronze_gold", 3.4, 2.6, -.8), _grip("moss_cloth", -3.2, 1.6), _knob("bronze_gold", -4.4, 1.9)])


def black_sword(figure, side):
    return _held(figure, side, _long_blade(2.8, 24, 2.5, "black_steel", .8, -.12) + [_ember(4.4, 17), _crossguard("black_steel", 4.6, 2.8, -1.6), _grip("leather_black", -3.6, 1.8), _knob("ember", -4.8, 1.7)])


def pale_sword(figure, side):
    wings = chain([(-5.0, 5.8, 0), (-3.0, 3.0, 0), (3.0, 3.0, 0), (5.0, 5.8, 0)], [.5, 1.3, 1.3, .5])
    return _held(figure, side, _pale_blade(3, 26, 2.3) + [("steel", wings, .08, True), _grip("night_cloth", -3.8, 2.0), _knob("gem_ice", -5.2, 1.8)])


def bronze_great_axe(figure, side):
    """A crescent with a round back."""
    return _held(figure, side, [_haft("wood", -11, 26, 1.25), *_axe_head("bronze_gold", 20, 1.42, .4), ("bronze_gold", ellipsoid((-2.6, 20, 0), (2.4, 2.4, 1.6)), .08, True),
                                _grip("moss_cloth", -9, -1.6, 1.55), _grip("moss_cloth", 4, 9, 1.55), ("bronze_gold", capsule((0, -12.4, 0), (0, -10.4, 0), 1.6), .08, True)])


def black_great_axe(figure, side):
    """A hooked blade with a seam of embers behind its edge, a spike behind it."""
    size, middle = 1.5, 20
    arc = lambda p: np.maximum(np.abs(length((p - vec(0, middle - 1.6 * size, 0)) * vec(1, 1, 0)) - 4.3 * size) - .6, np.maximum(np.abs(p[..., 2]) - 1.2, 2.4 - p[..., 0]))
    seam = lambda p: np.maximum(arc(p), np.abs(p[..., 1] - middle + 1.4) - 4.6)
    return _held(figure, side, [_haft("leather_black", -11, 26, 1.3), *_axe_head("black_steel", middle, size, 1.6, 6.0), ("ember", seam, .1, False),
                                ("black_steel", capsule((0, 25, 0), (0, 29, 0), 1.6, .4), .1, True), _knob("black_steel", -12, 2.0)])


def pale_great_axe(figure, side):
    """Two moons back to back on a night blue haft."""
    size, middle = 1.36, 20
    right = _axe_head("pale_ore", middle, size, .6)
    left = [(ramp, lambda p, shape=shape: shape(p * vec(-1, 1, 1)), bias, is_lined) for ramp, shape, bias, is_lined in _axe_head("pale_ore", middle, size * .86, .6)]
    return _held(figure, side, [_haft("night_cloth", -11, 26, 1.3), *right, *left, ("gem_ice", ellipsoid((0, middle, 1.2), (1.7, 2.4, 1.4)), .2, True),
                                ("steel", capsule((0, 25, 0), (0, 29.6, 0), 1.5, .4), .08, True), _knob("steel", -12, 1.9)])


def bronze_tall_staff(figure, side):
    """A sun of bronze round an amber stone."""
    glow = figure.pose.glow
    top = vec(0, 24, 0)
    ring = lambda p: np.maximum(np.abs(length((p - top) * vec(1, 1, 0)) - 4.2) - 1.0, np.abs(p[..., 2]) - 1.1)
    rays = [capsule(top + vec(np.cos(a), np.sin(a), 0) * 4.8, top + vec(np.cos(a), np.sin(a), 0) * 7.6, 1.1, .4) for a in np.radians((18, 54, 90, 126, 162, -18, 198))]
    return _held(figure, side, [_haft("wood", -19, 18.6, 1.4), ("bronze_gold", melt(.3, ring, *rays), .1, True), ("bronze_gold", capsule((0, 16.6, 0), (0, 18.4, 0), 2.1), .05, True),
                                ("bronze_gold", capsule((0, -20.4, 0), (0, -17.6, 0), 1.7), .05, True), _grip("moss_cloth", -9, 1.6, 1.9),
                                ("gem_amber", ellipsoid((0, 24, .4), (2.3 + glow * .5, 2.5 + glow * .5, 2.1 + glow * .5)), .2 + glow * .5, True)])


def iron_tall_staff(figure, side):
    """An iron cage round a blue stone."""
    glow = figure.pose.glow
    bars = [chain([(x * .8, 17, z), (x * 3.8, 20.6, z * 2.6), (x * 3.8, 25.6, z * 2.6), (x * .4, 29.6, z * .4)], [1.2, 1.0, 1.0, .9]) for x, z in ((-1, 0), (1, 0), (.1, -1))]
    return _held(figure, side, [_haft("wood", -19, 17, 1.4), ("steel", melt(.3, *bars), .12, True), ("iron", capsule((0, 15.4, 0), (0, 17.4, 0), 2.2), .05, True),
                                ("iron", capsule((0, -20.4, 0), (0, -17.4, 0), 1.7), .05, True), _grip("leather", -9, 1.6, 1.9), ("steel", ellipsoid((0, 30.2, 0), (1.3, 1.5, 1.3)), .1, True),
                                ("gem_blue", ellipsoid((0, 23, .4), (2.2 + glow * .5, 3.4 + glow * .5, 2.1 + glow * .5)), .18 + glow * .5, True)])


def black_tall_staff(figure, side):
    """A miner's lamp of black steel, a live coal in it."""
    glow = figure.pose.glow
    hooks = [chain([(x * .8, 17, 0), (x * 4.8, 19.8, 0), (x * 5.2, 24.4, 0), (x * 2.6, 29.4, 0)], [1.5, 1.5, 1.2, .5]) for x in (-1, 1)]
    return _held(figure, side, [_haft("leather_black", -19, 17, 1.5), ("black_steel", melt(.4, *hooks), .2, True), ("black_steel", capsule((0, 14.6, 0), (0, 17.4, 0), 2.3), .1, True),
                                ("ember", capsule((0, 13.2, 0), (0, 14, 0), 1.9), .1, True), ("black_steel", capsule((0, -21, 0), (0, -17, 0), 1.8, 1.4), .1, True),
                                ("ember", ellipsoid((0, 23, .4), (2.8 + glow * .5, 3.2 + glow * .5, 2.4 + glow * .5)), .1 + glow * .4, True)])


def pale_tall_staff(figure, side):
    """A crescent of pale ore that holds a long stone of ice."""
    glow = figure.pose.glow
    moon = chain([(-3.4, 31.4, 0), (-5.6, 27, 0), (-4.8, 21.4, 0), (0, 18.4, 0), (4.8, 21.4, 0), (5.6, 27, 0), (3.4, 31.4, 0)], [.4, 1.3, 1.9, 2.1, 1.9, 1.3, .4])
    return _held(figure, side, [_haft("night_cloth", -19, 17, 1.5), ("pale_ore", moon, .14, True), ("steel", capsule((0, 15.4, 0), (0, 17, 0), 2.3), .05, True),
                                ("steel", capsule((0, -21, 0), (0, -17.4, 0), 1.7), .05, True), ("steel", capsule((0, 2, 0), (0, 2.8, 0), 1.9), .05, True),
                                ("gem_ice", ellipsoid((0, 24.2, .5), (2.5 + glow * .5, 2.9 + glow * .5, 2.2 + glow * .5)), .2 + glow * .5, True)])


def bronze_bow(figure, side):
    return figure.settle(_bow(figure, "bronze_gold", "cord", "wood", "moss_cloth") + _quiver(figure))


def iron_bow(figure, side):
    return figure.settle(_bow(figure, "steel", "cord", "iron", "leather") + _quiver(figure))


def black_bow(figure, side):
    return figure.settle(_bow(figure, "black_steel", "cord_pale", "ember", "leather_black") + _quiver(figure))


def pale_bow(figure, side):
    return figure.settle(_bow(figure, "pale_ore", "cord_pale", "steel", "night_cloth") + _quiver(figure))


def _shield(figure, radius, face, rim, boss, *extra, texture=None, boss_size=3.0):
    shield = _RoundShield(figure, radius)
    put = shield.put
    return figure.settle([Part(face, put(shield.dish()), "OffHand", bias=.04, texture=texture and (lambda p, x, y: texture(shield.flat(p)))),
                          *(Part(ramp, put(both(shield.dish(.4), cut)), "OffHand", bias=bias, is_lined=False) for ramp, cut, bias in extra),
                          Part(rim, put(shield.rim), "OffHand"), Part(boss, put(ellipsoid((0, 0, .8), (boss_size, boss_size, boss_size * .86))), "OffHand", bias=.14)])


_out = lambda p: np.hypot(p[..., 0], p[..., 1])


def bronze_shield(figure, side):
    """Beaten bronze, ring in ring."""
    return _shield(figure, 9.0, "bronze_gold", "bronze_gold", "bronze_gold", ("moss_cloth", lambda p: np.abs(_out(p) - 5.6) - .9, .1), texture=lambda q: -.10 * (np.abs(np.mod(_out(q), 2.6) - 1.3) < .4))


def iron_shield(figure, side):
    """Iron plate over planks: four bands."""
    return _shield(figure, 9.0, "wood", "steel", "steel", ("steel", lambda p: np.minimum(np.abs(p[..., 0]), np.abs(p[..., 1])) - 1.5, .02))


def black_shield(figure, side):
    """Black plates, a ring of embers between them."""
    return _shield(figure, 9.2, "black_steel", "black_steel", "black_steel", ("ember", lambda p: np.abs(_out(p) - 5.9) - .55, .1), boss_size=3.3,
                   texture=lambda q: -.30 * (np.minimum(np.abs(q[..., 0]), np.abs(q[..., 1])) < .5))


def pale_shield(figure, side):
    """Night blue cloth under a star of pale ore."""
    star = lambda p: _out(p) - (3.4 + 4.6 * np.abs(np.cos(2 * np.arctan2(p[..., 1], p[..., 0]))) ** 5)
    return _shield(figure, 9.2, "night_cloth", "pale_ore", "gem_ice", ("pale_ore", star, .08), boss_size=2.2)
