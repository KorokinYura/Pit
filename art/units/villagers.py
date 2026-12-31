"""What the village's people wear, as parts on a figure.Figure, and who wears what.

Dyed cloth is drawn undyed (solid.RAMPS, "undyed"): a villager's tint multiplies the sheet, so one tunic is green on one and
blue on another. Leather, wool, straw and the smith's shirt have their own colors and are worn untinted. The trousers come
with the shoes, as a layer of their own, so a tunic's dye never reaches the legs.
"""
import numpy as np

from figure import SIDES
from garments import Suit
from solid import Part, above, band, below, both, capsule, cut, ellipsoid, grow, in_front, lathe, melt, placed, rib, rotation, shell


# ---------- headwear ----------

def villager_cap(figure):
    """A soft cap on a rolled band, pulled down at the back, its top slouched to the far side."""
    tilt = rotation(pitch=-26)
    on_head = lambda shape: figure.on_head(placed(shape, (0, .2, 0), tilt))
    top = melt(1.6, both(ellipsoid((0, 1.6, 0), (10.4, 9.8, 10.4)), above(3.2)), ellipsoid((2.0, 8.2, -.6), (10.4, 4.0, 9.8)))
    rolled = both(ellipsoid((0, 1.6, 0), (12.6, 12.4, 12.4)), band(.8, 4.4))
    return figure.settle([Part("undyed", on_head(top), "Helmet"), Part("undyed_dark", on_head(rolled), "Helmet")])


def villager_headscarf(figure):
    """A kerchief over the hair, folded back over the forehead and tied under the chin."""
    opening = ellipsoid((-.8, -2.0, 11), (7.9, 8.6, 9.6))
    cloth = melt(2.0, ellipsoid((0, 1.6, -.6), (10.9, 11.0, 10.8)), ellipsoid((0, -6.4, .4), (9.4, 5.8, 8.8)))
    fold = both(shell(ellipsoid((-.8, -2.0, 11), (9.0, 9.7, 9.6)), 1.1), grow(cloth, 1.7), lambda p: 1 - p[..., 2])
    ends = [capsule((-.4, -12.4, 7.0), (side * 2.4 - .4, -15.4, 7.6), .8, 1.3) for side in SIDES]
    knot = melt(.4, ellipsoid((-.4, -12.2, 7.2), (1.5, 1.2, 1.2)), *ends)
    return figure.settle([Part("undyed", figure.on_head(cut(cloth, opening)), "Helmet"),
                          Part("undyed", figure.on_head(fold), "Helmet", bias=.08, is_lined=False), Part("undyed", figure.on_head(knot), "Helmet")])


def villager_straw_hat(figure):
    """A wide woven hat with a dark ribbon, pushed back so that the face shows."""
    tilt = rotation(pitch=-12)

    def weave(p, x, y):
        q = figure.in_head(p) @ tilt
        rings = np.sin(np.hypot(q[..., 0], q[..., 2]) * 2.1 - q[..., 1] * 2.1)
        strands = np.sin(np.arctan2(q[..., 0], q[..., 2]) * 26)
        return np.where(rings > .4, -.14, .05) + np.where(strands > .75, -.08, 0)
    brim = lathe([(3.6, 17.6, 16.6), (4.6, 17.2, 16.2), (6.2, 10.6, 10.6)])
    crown = lathe([(4.6, 10.4, 10.4), (9.0, 9.8, 9.8), (12.6, 7.6, 7.6), (14.0, 5.4, 5.4)])
    ribbon = lathe([(5.2, 11.0, 11.0), (8.0, 10.7, 10.7)])
    on_head = lambda shape: figure.on_head(placed(shape, axes=tilt))
    return figure.settle([Part("straw", on_head(brim), "Helmet", texture=weave), Part("straw", on_head(crown), "Helmet", texture=weave),
                          Part("leather_dark", on_head(ribbon), "Helmet")])


# ---------- shirts, tunics and aprons ----------

def _throat(figure, low, spread):
    """A pointed neck opening that ends at `low`."""
    lean, bob = figure.pose.lean, figure.pose.bob
    return lambda p: np.maximum(np.abs(p[..., 0] - lean) - (p[..., 1] - low - bob) * spread, -p[..., 2])


def _apron(suit, shirt_hem, hem, near_edge):
    """A panel that hangs from the waist over the front of the shirt, which flares wider at its hem than a longer skirt does there.

    It has no edge on the far side, where the shirt would show as a ragged rim.
    """
    return both(grow(melt(.6, suit.skirt(hem), suit.skirt(shirt_hem)), 1.1), lambda p: near_edge - p[..., 0], below(suit.belt), in_front)


def villager_tunic_long(figure):
    """A wool tunic down to the shins (a dress on a woman), long sleeves, a rope for a belt."""
    suit, bob = Suit(figure, "undyed", hem=3.8, forearm="undyed", legs=None, neck=_throat(figure, 23, .5)), figure.pose.bob
    suit.girdle("cord", 1.0, texture=lambda p, x, y: np.where((x + y) % 3 == 0, -.2, .16))
    suit.add("cord", both(grow(suit.skirt(3.8), .8), rib(-3.4, 1.0), band(8.4 + bob * .6, suit.belt), in_front), bias=-.06)
    return suit.done()


def villager_tunic_short(figure):
    """A tunic to the hips with a laced neck, sleeves to the elbow, a leather belt with a pouch."""
    suit, bob, lean = Suit(figure, "undyed", hem=9.4, legs=None, neck=_throat(figure, 20, .42)), figure.pose.bob, figure.pose.lean
    suit.buckle_belt("boot")
    suit.add("boot", ellipsoid((-5.6, 11.8 + bob * .6, 5.4), (2.5, 2.6, 1.7)), bias=.14)
    for y in (22, 24):
        suit.add("leather_dark", suit.over_torso(1.1, rib(lean * .8, 1.8), band(y + bob - .4, y + bob + .4), in_front), is_lined=False)
    return suit.done()


def villager_shirt_apron(figure):
    """A linen shirt with sleeves to the forearm under a long pale apron tied at the waist: the shop, the tavern."""
    suit = Suit(figure, "undyed_dark", hem=8.0, forearm="undyed_dark", wrist=.5, legs=None, neck=_throat(figure, 23, .5))
    suit.add("undyed_pale", _apron(suit, 8.0, 4.0, -6.6), is_lined=False)
    suit.girdle("undyed_dark", .7)
    return suit.done()


def villager_smith_apron(figure):
    """A heavy leather apron from the chest to the shins over a dark shirt with rolled sleeves, scorched by sparks."""
    suit, bob, lean = Suit(figure, "soot", hem=8.0, legs=None, neck=_throat(figure, 23, .5)), figure.pose.bob, figure.pose.lean
    apron = _apron(suit, 8.0, 4.4, -6.4)
    suit.add("leather", apron, is_lined=False)
    for x, y in ((-2.6, 7.4), (2.4, 9.4), (4.0, 6.4)):
        suit.add("leather_dark", both(grow(apron, .2), ellipsoid((x, y + bob * .6, 8), (1.0, .9, 6))), bias=-.2, is_lined=False)
    suit.add("leather", suit.over_torso(1.7, rib(lean * .6, 5.2), band(suit.belt - 1, 23.4 + bob), in_front), bias=.06)
    suit.add("leather_dark", suit.over_torso(1.9, rib(lean * .6, 3.0), band(18.6 + bob, 19.6 + bob), in_front), is_lined=False)
    for side in SIDES:
        suit.add("leather_dark", suit.over_torso(1.6, rib(lean * .8 + side * 3.8, .8), above(23 + bob)))
    suit.girdle("leather_dark", .8)
    return suit.done()


# ---------- trousers and shoes ----------

def villager_trousers_shoes(figure):
    """Wool trousers to the ankle and low leather shoes."""
    bob = figure.pose.bob
    parts = [Part("wool", figure.on_body(lathe([(9.0, 6.8, 5.8), (16.4 + bob * .6, 7.0, 5.4)])), "Boots")]
    for side in SIDES:
        hip, knee, foot = figure.hip[side], figure.knee[side], figure.foot[side]
        cuff = figure.shin(side, .7)
        parts.append(Part("wool", figure.on_body(melt(.8, capsule(hip, knee, 4.0, 3.6), capsule(knee, cuff, 3.6, 3.1))), "Boots"))
        shoe = melt(.7, capsule(cuff, foot, 2.7, 3.0), capsule(foot, figure.toe(side), 3.0, 2.8))
        parts.append(Part("boot", figure.on_body(both(shoe, figure.sole(side))), "Boots", bias=.06))
    return figure.settle(parts)


CLOTHES = {"Helmet": (villager_cap, villager_headscarf, villager_straw_hat),
           "Armor": (villager_shirt_apron, villager_smith_apron, villager_tunic_long, villager_tunic_short), "Boots": (villager_trousers_shoes,)}


# ---------- who wears what ----------

# Tints: muted dyes in the field's palette.
UNDYED, MADDER, WOAD, OLIVE, OCHRE, UMBER, ASH, WHITE = (
    [255, 246, 226], [206, 128, 104], [138, 162, 190], [164, 176, 120], [222, 182, 112], [170, 134, 102], [186, 186, 180], [255, 255, 255])


def _villager(key, body, hair, beard, skin, armor, dye=WHITE, headwear=None, headwear_dye=WHITE):
    """Headwear hides the hair, but every villager has one."""
    worn = [("Armor", armor, dye), ("Helmet", headwear, headwear_dye), ("Boots", villager_trousers_shoes, WHITE)]
    return {"key": key, "body": body, "hair": hair, "beard": beard, "skin": skin,
            "outfit": [{"slot": slot, "sheet": draw.__name__, "tint": tint} for slot, draw, tint in worn if draw]}


VILLAGERS = [
    _villager("smith", "Male", "hair_cropped", "beard_full", "skin_tan", villager_smith_apron),
    _villager("shopkeeper", "Male", "hair_short", "beard_mustache", "skin_fair", villager_shirt_apron, UNDYED, villager_cap, UMBER),
    _villager("innkeeper", "Female", "hair_tail", None, "skin_light", villager_shirt_apron, OCHRE),
    _villager("farmer_a", "Male", "hair_short", "beard_short", "skin_tan", villager_tunic_short, OLIVE, villager_straw_hat),
    _villager("farmer_b", "Male", "hair_cropped", None, "skin_dark", villager_tunic_long, UMBER, villager_straw_hat),
    _villager("farmer_c", "Female", "hair_long", None, "skin_fair", villager_tunic_long, OLIVE),
    _villager("woman_headscarf", "Female", "hair_long", None, "skin_light", villager_tunic_long, WOAD, villager_headscarf, MADDER),
    _villager("old_man", "Male", "hair_shaved", "beard_full", "skin_light", villager_tunic_long, ASH, villager_cap, ASH),
    _villager("milkmaid", "Female", "hair_tail", None, "skin_tan", villager_shirt_apron, WOAD, villager_headscarf, UNDYED),
    _villager("marta", "Female", "hair_tail", None, "skin_light", villager_shirt_apron, UNDYED, villager_headscarf, MADDER),
    _villager("woodcutter", "Male", "hair_short", None, "skin_dark", villager_tunic_short, MADDER, villager_cap, WOAD),
]
