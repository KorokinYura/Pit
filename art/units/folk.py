"""People the player talks to outside the village, in the villagers' clothes: one fixed look each, drawn in one picture."""
from dataclasses import replace

import numpy as np

import garments
import villagers
import weapons_rank0
from figure import FAR_SIDE
from garments import Suit
from look import Look
from solid import RAMPS, band, below, both, grow, lathe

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


LOOKS = {"marta": Look("one_handed", "skin_light", marta, "female"), "hask": Look("two_handed", "skin_fair", hask)}


def draw(name, clip, i):
    """One frame on the whole canvas, as RGBA pixels."""
    return LOOKS[name].drawn(clip, i)
