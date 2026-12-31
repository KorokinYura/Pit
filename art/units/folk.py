"""People the player talks to outside the village, in the villagers' clothes: one fixed look each, drawn in one picture."""
from dataclasses import replace

import villagers
from look import Look
from solid import RAMPS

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


LOOKS = {"marta": Look("one_handed", "skin_light", marta, "female")}


def draw(name, clip, i):
    """One frame on the whole canvas, as RGBA pixels."""
    return LOOKS[name].drawn(clip, i)
