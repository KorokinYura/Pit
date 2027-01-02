"""People the player talks to outside the village, in the villagers' clothes: one fixed look each, drawn in one picture."""
from dataclasses import replace

import numpy as np

import garments
import villagers
import weapons
import weapons_rank0
from figure import FAR_SIDE, NEAR
from garments import Suit
from look import Look
from solid import RAMPS, Part, band, below, both, box, capsule, chain, ellipsoid, grow, in_front, lathe, melt, placed, rotation

CLIPS = ("idle",)       # they stand at their places

DYES = {"plain": villagers.UNDYED, "madder": villagers.MADDER}
# Dyed as the game tints a villager's sheet: multiplied.
RAMPS.update({f"{cloth}_{dye}": (RAMPS[cloth] * tint / 255).round() for cloth in ("undyed", "undyed_pale", "undyed_dark") for dye, tint in DYES.items()})


def _dyed(parts, dye):
    return [replace(part, ramp=f"{part.ramp}_{dye}") for part in parts]


def marta(shape):
    """A farmer in a pale apron, a red kerchief over her hair."""
    return [*_dyed(villagers.villager_shirt_apron(shape), "plain"), *villagers.villager_trousers_shoes(shape),
            *_dyed(villagers.villager_headscarf(shape), "madder")]


def hask(shape):
    """The head woodcutter: a leather jerkin over a green shirt, a fur collar, a great gray beard, his felling axe in both hands."""
    suit, bob, lean = Suit(shape, "green", hem=8.6, forearm="green", wrist=.3, legs=None), shape.pose.bob, shape.pose.lean
    lacing = lambda p, x, y: -.34 * ((np.abs(p[..., 0] - lean * .7) < 1.3) & (y % 3 == 0))
    suit.add("leather_old", both(grow(suit.skirt(9.6), .8), below(suit.belt + 1)), bias=-.06)
    suit.add("leather_old", suit.over_torso(1.8, band(13.6 + bob, 26.8 + bob)), texture=lacing)
    suit.buckle_belt("boot")
    tufts = lambda p, x, y: .22 * np.sin(p[..., 0] * 2.6 + p[..., 1] * 1.3) * np.sin(p[..., 1] * 1.9 + p[..., 2])
    collar = lathe([(23.0 + bob, 9.6, 7.2, lean), (25.6 + bob, 9.4, 7.4, lean), (28.4 + bob, 6.4, 6.0, lean)])
    suit.add("wool", collar, texture=tufts)
    beard = [replace(part, ramp="hair_ash") for part in garments.beard_full(shape)]
    return [*suit.done(), *villagers.villager_trousers_shoes(shape), *beard, *garments.cloth_gloves(shape), *_dyed(villagers.villager_cap(shape), "madder"),
            *weapons_rank0.felling_axe(shape, FAR_SIDE)]


def _book(shape):
    """The mine's ledger, held against the chest in the near arm."""
    x, y, z = shape.hand[NEAR]
    axes = rotation(yaw=20, pitch=-14, roll=12)
    at = lambda part: placed(part, (x + 2.4, y + 3.4, z + 1.2), axes)
    return shape.settle([Part("mantle", at(box((0, 0, 0), (4.6, 5.6, 1.7), .4)), "OffHand"), Part("linen", at(box((.5, 0, 0), (4.5, 5.0, 1.0), .2)), "OffHand", bias=.08),
                         Part("gold", at(box((-3.0, 0, 1.6), (.5, 5.4, .4), .1)), "OffHand", bias=.05, is_lined=False)])


def wen(shape):
    """The mine's clerk: a long dark coat worn thin, a scarf, bald on top, his ledger never out of his arm."""
    suit, bob, lean = Suit(shape, "soot", hem=3.8, forearm="soot", wrist=.2, legs=None), shape.pose.bob, shape.pose.lean
    opening = lambda p: 1.5 + (suit.belt - p[..., 1]) * .16 - np.abs(p[..., 0] - lean * .6)
    suit.add("undyed_dark_plain", both(grow(melt(.6, suit.skirt(3.8), shape.trunk(.9)), .5), opening, band(4.4, 25 + bob), in_front), is_lined=False, bias=-.05)
    suit.girdle("leather_dark", 1.0)
    for y in (17.6, 20.4, 23.2):
        suit.add("gold", ellipsoid((3.6 + lean * .6, y + bob, 6.4), (.9, .9, .9)), bias=-.06, is_lined=False, keeps_lone_pixels=True)
    roll = lathe([(24.6 + bob, 7.6, 6.8, lean), (27.2 + bob, 7.0, 6.6, lean), (29.4 + bob, 5.2, 5.2, lean)])
    suit.add("mantle", roll, texture=lambda p, x, y: .12 * np.sin(p[..., 0] * 1.4 + p[..., 1] * 2))
    sides = both(ellipsoid((0, 0, -.8), (10.5, 9.6, 10.3)), lambda p: np.minimum(8.0 - np.abs(p[..., 0]), p[..., 2] + 2.6), band(-6.4, 4.6))
    gray = [Part("hair_ash", shape.on_head(sides), "Hair", texture=garments._locks(shape, 8, .14))]
    return [*suit.done(), *villagers.villager_trousers_shoes(shape), *shape.settle(gray), *(replace(part, ramp="hair_ash") for part in garments.beard_short(shape)), *_book(shape)]


def sedge(shape):
    """A herbalist who lives with the swamp: a moss green hood and cape over a brown dress, bundles of herbs at her belt, a crooked staff."""
    suit, bob = Suit(shape, "wool", hem=3.6, forearm="wool", wrist=.3, legs=None), shape.pose.bob
    suit.girdle("cord", 1.0, texture=lambda p, x, y: np.where((x + y) % 3 == 0, -.3, -.08))
    for x, ramp, long in ((-5.2, "green", 5.4), (-2.4, "straw", 4.6), (.6, "green", 5.0)):
        suit.add(ramp, both(melt(.5, capsule((x, 14.2 + bob * .6, 6.4), (x - .4, 14 - long + bob * .6, 7.6), .9, 2.0)), in_front), texture=lambda p, x, y: .22 * np.sin(p[..., 0] * 3.4 + p[..., 1] * .7))
    hood = [replace(part, ramp="green" if part.ramp == "hood" else part.ramp) for part in garments.cloth_hood(shape)]
    braid = melt(.4, *[ellipsoid((-7.6 + .1 * k, -5.0 - 2.7 * k, 6.4 + .5 * k), (2.0 - .12 * k, 1.8, 2.0)) for k in range(5)])
    staff = weapons._held(shape, FAR_SIDE, [("wood", chain([(0, -18, 0), (.9, -8, 0), (-.8, 3, 0), (.6, 12, 0), (-.4, 18, 0), (-3.4, 21, 0), (-5.0, 18.4, 0)], [1.2, 1.3, 1.4, 1.5, 1.6, 1.4, .8]), -.08, True),
                                            ("green", melt(.5, capsule((-4.6, 17.6, .4), (-5.0, 12.4, .8), .7, 1.8), capsule((-4.2, 17.4, .4), (-3.0, 13.4, 1.0), .6, 1.3)), 0, True)])
    return [*suit.done(), *villagers.villager_trousers_shoes(shape), *shape.settle([Part("hair_ash", shape.on_head(braid), "Hair")]), *hood, *staff]


LOOKS = {"wen": Look("one_handed", "skin_light", wen), "sedge": Look("staff", "skin_fair", sedge, "female"), "marta": Look("one_handed", "skin_light", marta, "female"), "hask": Look("two_handed", "skin_fair", hask)}


def draw(name, clip, i):
    """One frame on the whole canvas, as RGBA pixels."""
    return LOOKS[name].drawn(clip, i)
