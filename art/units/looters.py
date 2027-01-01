"""Rask's looters: bandits who came back from the duke's castle, in rags with what they took from it. Muted as the bandits are."""
import numpy as np

import bandits
import garments
import soldiers
import weapons
import weapons_rank0
from figure import FAR_SIDE
from look import Look
from solid import Part, above, band, below, both, box, capsule, cut, ellipsoid, grow, in_front, lathe, melt

CLIPS = bandits.CLIPS


# ---------- the loot ----------

def torn_surcoat(shape):
    """A soldier's blue coat with its chevron, over a dirty shirt: slashed across and torn off at the hips."""
    suit, bob, lean = bandits._ragged_suit(shape, "shirt"), shape.pose.bob, shape.pose.lean
    slash = lambda p: np.abs((p[..., 1] - 19.4 - bob) + p[..., 0] * .9 - 3) - .75 + .12 * np.abs(p[..., 0] - 3)
    neck = ellipsoid((lean, 28.6 + bob, 5), (4.6, 5.4, 5))
    coat = cut(suit.over_torso(1.9, band(14 + bob * .7, 27.0 + bob)), lambda p: np.minimum(neck(p), np.maximum(slash(p), -p[..., 2])))
    rags = lambda p: 10.2 + 1.5 * np.sin(p[..., 0] * 1.2) + .8 * np.sin(p[..., 0] * 2.9 + 1) - p[..., 1]
    suit.add("blue", both(grow(suit.skirt(7.4), .9), rags, below(suit.belt + 1)))
    suit.add("blue", coat)
    suit.add("arms_white", cut(suit.over_torso(2.3, soldiers.chevron(lean * .7, 21.6 + bob, 7, 1.1), lambda p: 1.5 - p[..., 2]), slash), is_lined=False, bias=-.12)
    suit.girdle("cord", 1.0, texture=lambda p, x, y: np.where((x + y) % 3 == 0, -.3, -.02))
    return suit.done()


def gold_chain(shape):
    """A lord's chain with its medal, far too fine for him."""
    bob, lean = shape.pose.bob, shape.pose.lean
    chain = both(shape.trunk(2.9), lambda p: np.abs(np.hypot((p[..., 0] - lean) * .9, (p[..., 1] - 27 - bob) * .78) - 5.4) - .75, in_front, below(26.4 + bob))
    links = lambda p, x, y: np.where((x + y) % 2 == 0, -.25, .1)
    return shape.settle([Part("gold", shape.on_body(chain), "Armor", texture=links), Part("gold", shape.on_body(ellipsoid((lean, 19.6 + bob, 7.6), (1.9, 2.1, 1.1))), "Armor", bias=.12)])


def dented_helm(shape):
    """A soldier's helmet without its mail, pushed askew, a dent in its side."""
    dome = lathe([(3.0, 11.4, 11.4), (6.4, 10.6, 10.6), (9.8, 8.2, 8.2), (12.8, 4.8, 4.8), (15.4, 1.1, 1.1)])
    dent = ellipsoid((-7.4, 10.6, 7.4), (3.4, 2.8, 3.4))
    return shape.settle([Part("iron", shape.on_head(cut(both(dome, above(3.0)), dent)), "Helmet", bias=.06),
                         Part("rusty", shape.on_head(both(grow(dome, .6), band(2.4, 4.4))), "Helmet", bias=-.05),
                         Part("iron", shape.on_head(box((-.2, .2, 11.8), (1.0, 3.6, .8))), "Helmet", bias=.16)])


def sack(shape):
    """Over the near shoulder: a full sack, a candlestick and a rolled tapestry sticking out of it."""
    bob, lean = shape.pose.bob, shape.pose.lean
    x, y, z = lean * .6 - 13.0, 17.6 + bob, -4.0
    weave = lambda p, px, py: -.10 * ((px + py) % 2) + .10 * np.sin(p[..., 0] * .9 + p[..., 1] * .5)
    bag = melt(1.6, ellipsoid((x, y - 2.4, z), (6.6, 6.8, 5.6)), ellipsoid((x + 1.4, y + 4.4, z + .4), (4.0, 3.6, 3.8)))
    roll = capsule((x - 1.6, y + 3, z), (x - 5.6, y + 15.0, z), 2.4)
    stripes = lambda p, px, py: np.where(np.mod(p[..., 1] - .3 * p[..., 0], 4.0) < 1.1, .34, 0)
    stick = [capsule((x + .8, y + 5, z + 1), (x + .6, y + 10.0, z + 1), .8), capsule((x - .9, y + 9.6, z + 1), (x + 2.1, y + 9.8, z + 1), .8), capsule((x + .6, y + 10.0, z + 1), (x + .6, y + 12.0, z + 1), 1.2, 1.6)]
    strap = both(shape.trunk(2.5), lambda p: np.abs((p[..., 1] - 20.6 - bob) + (p[..., 0] - lean) * .95) - 1.1, above(15.6 + bob))
    return shape.settle([Part("mantle", shape.on_body(roll), "Armor", texture=stripes), Part("gold", shape.on_body(melt(.4, *stick)), "Armor"),
                         Part("sand", shape.on_body(bag), "Armor", texture=weave, bias=-.08), Part("cord", shape.on_body(strap), "Armor", bias=-.2)])


# ---------- who wears what ----------

def _in_helm(shape):
    return [*bandits.shirt_and_vest(shape, "shirt", "leather_old"), *bandits._worn_boots(shape), *soldiers.cloak(shape),
            *bandits._dyed(garments.beard_full(shape), "beard"), *dented_helm(shape), *weapons.rusty_sword(shape, FAR_SIDE)]


def _in_surcoat(shape):
    return [*torn_surcoat(shape), *bandits._worn_boots(shape), *gold_chain(shape), *bandits._dyed(garments.beard_short(shape), "hair_ginger"),
            *bandits._dyed(garments.hair_shaggy(shape), "hair_auburn"), *weapons_rank0.hatchet(shape, FAR_SIDE)]


def _with_sack(shape):
    return [*bandits.shirt_and_vest(shape, "soot", "rag"), *bandits._worn_boots(shape), *sack(shape), *bandits.mask(shape), *bandits.bandana(shape),
            *weapons.club(shape, FAR_SIDE)]


LOOKS = {"looter": Look("one_handed", "skin_tan", _in_helm), "looter_surcoat": Look("one_handed", "skin_fair", _in_surcoat),
         "looter_sack": Look("one_handed", "skin_tan", _with_sack)}


def draw(name, clip, i):
    """One frame of a looter on the whole canvas, as RGBA pixels."""
    return bandits.muted(LOOKS[name].drawn(clip, i))
