"""The armor of rank 0, drawn on the suits of garments.py: the open helmet of plain heavy armor, then two steps of all three types.

The materials are those of the step's shield: the militia's blue quilt and bronze beside boar hide, then the castle's dark steel with a
thin gold line. Every face stays open. Gloves, boots and the cloak of a step go with all its armor.
"""
import numpy as np

from figure import SIDES
from garments import Suit, _cape_folds, _cloth, _neck_guard, mail_rings
from solid import (Part, above, band, below, both, box, capsule, chain, cut, ellipsoid, grow, in_front, lathe, melt, placed, rib, rotation,
                   shell)


# ---------- materials ----------

def _around(q, radius):
    """Points of a round thing as (along its girth, up)."""
    return np.arctan2(q[..., 0], q[..., 2]) * radius, q[..., 1]


def _on_body(figure):
    return lambda p: _around(p @ figure.body, 8)


def _on_head(figure):
    return lambda p: _around(figure.in_head(p), 11)


def _quilt(flat, width=3.6, height=6.0):
    """Cloth stuffed and stitched in upright channels, tied across now and then."""
    def shade(p, x, y):
        u, v = flat(p)
        from_seam = (.5 - np.abs(np.mod(u / width, 1) - .5)) * width
        tie = np.abs(np.mod(v / height + np.floor(u / width) % 2 * .5, 1) - .5) * height < .5
        return np.where(from_seam < .6, -.24, np.where(tie, -.12, .05))
    return shade


def _scales(flat, width=4.4, height=3.3):
    """Rows of round scales that overlap downward."""
    def shade(p, x, y):
        u, v = flat(p)
        row = np.floor(v / height)
        across = np.mod(u / width + row * .5, 1) - .5
        up = np.mod(v / height, 1)
        return np.where(up < .9 * across ** 2 * 4 * .55 + .16, -.34, .16 - .26 * up)
    return shade


def _studs(flat, size=4.0):
    """Rivets in rows over dark leather."""
    def shade(p, x, y):
        u, v = flat(p)
        row = np.floor(v / size)
        a, b = np.mod(u / size + row * .5, 1) - .5, np.mod(v / size, 1) - .5
        return np.where(np.hypot(a, b) * size < .85, .42, 0)
    return shade


def _bristles(p, x, y):
    return .22 * np.sin(x * 2.4 + y * .7) - .04


def _neck(figure):
    return ellipsoid(figure.raised((0, 29.0, 4.6)), (4.2, 4.0, 5))


def _brow(figure, dome, low, high, by=.7):
    return figure.on_head(both(grow(dome, by), band(low, high)))


# ---------- step 1: plain ----------

def battered_helmet(figure):
    """An iron cap hammered from four plates, a dent in it, tied with a strap."""
    dome = lathe([(3.4, 11.3, 11.5), (7.0, 10.4, 10.6), (10.4, 7.8, 8.0), (13.0, 3.6, 3.6), (13.8, 1.0, 1.0)])
    dent = ellipsoid((-6.6, 11.6, 7.4), (3.0, 2.6, 3.0))
    strap = both(shell(ellipsoid((0, -1.0, 0), (10.6, 11.2, 10.8)), .7), lambda p: np.abs(p[..., 2] + .6) - 1.3, below(3.4), above(-9))
    return figure.settle([Part("iron", figure.on_head(cut(both(dome, above(3.4)), dent)), "Helmet", bias=.04),
                          Part("iron", figure.on_head(both(grow(dome, .6), rib(0, .8), above(4.6))), "Helmet", bias=.16, is_lined=False),
                          Part("leather_dark", _brow(figure, dome, 2.4, 4.8), "Helmet", bias=.05),
                          Part("leather_dark", figure.on_head(strap), "Helmet")])


# ---------- step 2: the militia's quilt and bronze, boar hide ----------

def militia_robe(figure):
    """A long quilted coat of blue, split in front, with a linen edge and a bronze buckle."""
    hem = 4.2
    suit, bob, lean = Suit(figure, "blue", hem=hem, texture=_quilt(_on_body(figure)), forearm="blue"), figure.pose.bob, figure.pose.lean
    suit.add("linen", both(grow(suit.skirt(hem), .5), below(hem + 1.5)), bias=.05, is_lined=False)
    suit.add("linen", both(grow(suit.skirt(hem), .6), rib(.4, .8), below(suit.belt), in_front), bias=.05, is_lined=False)
    suit.add("linen", suit.over_torso(1.5, rib(lean * .7, .8), band(suit.belt, 25.4 + bob), in_front), bias=.05, is_lined=False)
    collar = lathe([(25.6 + bob, 7.2, 6.4, lean), (28.6 + bob, 5.6, 5.4, lean)])
    suit.add("linen", collar, bias=-.04)
    suit.buckle_belt("bronze")
    return suit.done()


def militia_hood(figure):
    """A padded hood of the same quilt, a bronze ring at its brow."""
    opening = ellipsoid((-.8, -2.2, 11), (8.0, 8.8, 9.6))
    hood = melt(2.2, ellipsoid((0, 1.8, -.8), (11.8, 11.8, 11.4)), ellipsoid((0, -8.4, .4), (10.4, 5.4, 9.4)))
    edge = both(shell(ellipsoid((-.8, -2.2, 11), (9.0, 9.8, 9.6)), 1.0), grow(hood, .9), lambda p: 1 - p[..., 2])
    bob, lean = figure.pose.bob, figure.pose.lean
    cape = lathe([(21.2 + bob, 10.8, 7.9, lean), (24.4 + bob, 9.8, 7.0, lean), (28 + bob, 6.2, 5.2, lean)], _cape_folds)
    return figure.settle([Part("blue", figure.on_body(cape), "Helmet", texture=_quilt(_on_body(figure)), bias=-.04),
                          Part("blue", figure.on_head(cut(hood, opening)), "Helmet", texture=_quilt(_on_head(figure), 5.2, 8.0)),
                          Part("linen", figure.on_head(edge), "Helmet", bias=.05),
                          Part("bronze", figure.on_head(ellipsoid((-.6, 8.4, 9.6), (2.0, 1.9, 1.6))), "Helmet", bias=.08)])


def boarhide_armor(figure):
    """Boar hide over linen: the bristles left on the shoulders, two belts crossed under an iron ring."""
    suit, bob, lean = Suit(figure, "leather", sleeve="linen"), figure.pose.bob, figure.pose.lean
    suit.add("boar_fur", both(grow(suit.skirt(7.8), .8), lambda p: 9.6 + 1.3 * np.sin(p[..., 0] * 1.3) - p[..., 1], below(suit.belt)), texture=_bristles, bias=.1)
    for side in SIDES:
        strap = lambda p, side=side: np.abs((p[..., 1] - 20 - bob) + side * (p[..., 0] - lean * .6) * .8) - .95
        suit.add("leather_dark", suit.over_torso(1.8, strap, above(15.6 + bob)), bias=.02, is_lined=False)
    suit.add("iron", both(ellipsoid((lean * .6, 20 + bob, 6.4), (2.1, 2.1, 2.4))), bias=.2)
    suit.girdle("leather_dark", 1.2)
    tufts = lambda around, y: .5 * np.sin(around * 13)
    mane = lathe([(22.2 + bob, 11.4, 7.6, lean), (24.6 + bob, 11.2, 7.6, lean), (27.4 + bob, 8.0, 6.6, lean), (28.8 + bob, 5.6, 5.2, lean)], tufts)
    suit.add("boar_fur", cut(mane, _neck(figure)), texture=_bristles, bias=.08)
    return suit.done()


def boarhide_cap(figure):
    """The boar's own scalp: bristles along the top, its ears, its tusks at the brow."""
    dome = ellipsoid((0, 2.4, 0), (11.1, 11.0, 11.1))
    crest = chain([(0, 9.6, 8.6), (0, 14.2, 3.0), (0, 14.0, -4.0), (0, 9.0, -9.6)], [1.2, 2.1, 2.3, 1.6])
    parts = [Part("leather", figure.on_head(both(dome, above(3.8))), "Helmet", bias=.02),
             Part("boar_bristle", figure.on_head(crest), "Helmet", texture=_bristles, bias=.14),
             Part("leather_dark", _brow(figure, dome, 2.8, 5.4), "Helmet", bias=.02),
             Part("boar_fur", figure.on_head(_neck_guard(-6.4)), "Helmet", texture=_bristles, bias=.08)]
    for side in SIDES:
        ear = both(capsule((side * 8.0, 9.6, -.6), (side * 12.0, 14.6, -1.6), 2.5, .6), lambda p: np.abs(p[..., 2] + .8) - 1.2)
        tusk = chain([(side * 4.8, 3.4, 10.4), (side * 7.0, 4.4, 10.6), (side * 7.8, 7.4, 10.0)], [1.1, 1.0, .4])
        parts += [Part("boar_fur", figure.on_head(ear), "Helmet", bias=.06), Part("ivory", figure.on_head(tusk), "Helmet", bias=.1)]
    return figure.settle(parts)


def militia_armor(figure):
    """A coat of bronze scales over blue quilt, with short sleeves of scales."""
    suit, bob, lean = Suit(figure, "blue", hem=6.6, texture=_quilt(_on_body(figure)), forearm="blue", wrist=.3), figure.pose.bob, figure.pose.lean
    scales = _scales(_on_body(figure))
    suit.add("bronze", both(grow(suit.skirt(9.4), .9), below(suit.belt + 1)), texture=scales, bias=-.10)
    suit.add("bronze", cut(suit.over_torso(1.9, band(14 + bob * .7, 27.4 + bob)), _neck(figure)), texture=scales, bias=-.06)
    for side in SIDES:
        plate = cut(ellipsoid((0, 0, 0), (5.0, 4.6, 5.0)), box((0, -5.0, 0), (7, 3.2, 7)))
        suit.add("bronze", placed(plate, (figure.shoulder_in_body(side)), rotation(roll=-side * 26)), texture=scales, bias=-.02)
    suit.buckle_belt("bronze")
    return suit.done()


def militia_helmet(figure):
    """A round bronze helmet with a ridge, blue padding under it, cheeks of leather scales; the face is open."""
    dome = lathe([(3.6, 11.5, 11.6), (7.4, 10.7, 10.8), (10.8, 8.2, 8.4), (13.4, 4.4, 4.4), (14.6, 1.2, 1.2)])
    plates = lambda p, x, y: -.16 * (np.abs(np.sin(np.arctan2(figure.in_head(p)[..., 0], figure.in_head(p)[..., 2]) * 2 + .8)) < .10)
    return figure.settle([Part("blue", figure.on_head(_neck_guard(-8.0)), "Helmet", texture=_quilt(_on_head(figure))),
                          Part("bronze", figure.on_head(both(dome, above(3.6))), "Helmet", bias=-.18, texture=plates),
                          Part("bronze", _brow(figure, dome, 2.8, 5.2), "Helmet", bias=.10),
                          Part("bronze", figure.on_head(both(grow(dome, 1.1), rib(0, 1.0), above(5.2))), "Helmet", bias=.14),
                          Part("bronze", figure.on_head(ellipsoid((0, 15.6, 0), (1.5, 1.6, 1.5))), "Helmet", bias=.1)])


def _gloves(figure, hand_ramp, cuff_ramp, line, **look):
    """A glove under a cuff that ends in a thin line above the hand."""
    parts = []
    for side in SIDES:
        elbow, hand = figure.elbow[side], figure.hand[side]
        at = lambda share: elbow * (1 - share) + hand * share
        way = (hand - elbow) / np.linalg.norm(hand - elbow)
        cuff = capsule(at(.56), at(.86), 3.5, 3.1)
        near_hand = lambda p, end=at(.80), way=way: np.abs((p - end) @ way) - .5
        parts += [Part(hand_ramp, ellipsoid(hand, (2.8, 3.0, 2.8)), "Gloves", bias=.04), Part(cuff_ramp, cuff, "Gloves", **look),
                  Part(line, both(grow(cuff, .4), near_hand), "Gloves", is_lined=False)]
    return parts


def militia_gloves(figure):
    """Leather, with a cuff of blue cloth."""
    return figure.settle(_gloves(figure, "leather", "blue", "linen"))


def _boots(figure, ramp, cuff, **look):
    parts = []
    for side in SIDES:
        x, y, z = figure.shin(side, .42)
        shape = melt(.7, capsule((x, y, z), figure.foot[side], 3.3, 2.9), capsule(figure.foot[side], figure.toe(side), 2.9, 2.7))
        parts += [Part(ramp, figure.on_body(both(shape, figure.sole(side))), "Boots", **look),
                  Part(cuff, figure.on_body(capsule((x, y + .2, z), (x, y + 1.0, z), 3.8)), "Boots", bias=.06)]
    return parts


def militia_boots(figure):
    """High leather boots with a blue cuff and a bronze clasp over the foot."""
    parts = _boots(figure, "leather", "blue", bias=-.02)
    for side in SIDES:
        x, y, z = figure.foot[side]
        parts.append(Part("bronze", figure.on_body(ellipsoid((x + side * .3, y + 2.0, z + 2.6), (1.5, 1.2, 1.2))), "Boots", bias=.1))
    return figure.settle(parts)


def _cloak_over(figure, ramp, clasp, trim, fur=None):
    lean, bob = figure.pose.lean, figure.pose.bob
    mantle = lathe([(21.6 + bob, 12.6, 9.0, lean), (24.6 + bob, 11.4, 8.4, lean), (28.4 + bob, 6.4, 5.8, lean)], _cape_folds)
    parts = [Part(ramp, figure.on_body(mantle), "CloakOver", bias=-.02),
             Part(trim, figure.on_body(both(grow(mantle, .35), below(22.6 + bob))), "CloakOver", is_lined=False)]
    if fur:
        ruff = lathe([(25.2 + bob, 10.6, 8.6, lean), (27.0 + bob, 9.4, 8.0, lean), (28.8 + bob, 6.4, 6.2, lean)], lambda around, y: .5 * np.sin(around * 11))
        parts.append(Part(fur, figure.on_body(ruff), "CloakOver", texture=_bristles, bias=.06))
    parts.append(Part(clasp, figure.on_body(ellipsoid(figure.raised((0, 24.6, 9.0)), (1.9, 1.9, 1.2))), "CloakOver", bias=.1))
    return parts


def _cloak(figure, layer, ramp, trim):
    """The cloth behind the back with an edge along its hem."""
    cloth = _cloth(figure, layer)
    hem = lambda p: p[..., 1] - 6.4 - 1.2 * np.sin(p[..., 0])
    shape = cloth.shape
    return [Part(ramp, shape, layer, bias=-.05), Part(trim, both(grow(shape, .3), figure.on_body(hem)), layer, bias=-.08, is_lined=False)]


def _cloak_pair(name, doc, ramp, clasp, trim, fur=None):
    def behind(figure):
        return [] if figure.shows_back() else figure.settle(_cloak(figure, "Cloak", ramp, trim))

    def over(figure):
        parts = _cloak_over(figure, ramp, clasp, trim, fur)
        return figure.settle(parts + _cloak(figure, "CloakOver", ramp, trim) if figure.shows_back() else parts)
    behind.__name__, behind.__doc__, over.__name__ = name, doc, f"{name}_over"
    return behind, over


militia_cloak, militia_cloak_over = _cloak_pair("militia_cloak", "Blue wool with a linen edge and a bronze clasp.", "blue", "bronze", "linen")


# ---------- step 3: the castle's dark steel with a thin gold line ----------

def _shoulder_plates(suit, radii, tilt=28, lift=.3):
    """A dark plate over each shoulder with a gold line along its lower edge."""
    for side in SIDES:
        x, y, z = suit.figure.shoulder_in_body(side)
        put = lambda shape: placed(shape, (x + side * .5, y + lift, z), rotation(roll=-side * tilt))
        plate = cut(ellipsoid((0, 0, 0), radii), box((0, -4.8, 0), (8, 3.6, 8)))
        suit.add("castle_steel", put(plate), bias=.10)
        suit.add("gold", put(both(grow(plate, .35), band(-1.3, -.3))), bias=-.05, is_lined=False)


def greywatch_robe(figure):
    """A long dark robe with gold edges, a steel collar and a green stone on the chest."""
    hem = 3.8
    suit, bob, lean = Suit(figure, "castle_cloth", hem=hem, forearm="castle_cloth"), figure.pose.bob, figure.pose.lean
    suit.add("gold", both(grow(suit.skirt(hem), .5), band(hem + 1.2, hem + 2.2)), bias=-.05, is_lined=False)
    panel = both(grow(suit.skirt(hem), .7), rib(.4, 2.6), below(suit.belt), in_front)
    suit.add("castle_steel", panel, bias=.02)
    for side in SIDES:
        suit.add("gold", both(grow(suit.skirt(hem), .9), rib(.4 + side * 2.6, .5), below(suit.belt), in_front), bias=-.05, is_lined=False)
    suit.girdle("leather_dark", 1.3)
    suit.add("gold", box((lean * .2, suit.belt, 6.4), (1.6, 1.5, 1.0)), bias=.05)
    _shoulder_plates(suit, (4.8, 4.0, 4.8))
    collar = lathe([(23.0 + bob, 9.4, 7.2, lean), (26.0 + bob, 7.8, 6.6, lean), (29.0 + bob, 5.8, 5.6, lean)])
    suit.add("castle_steel", cut(collar, _neck(figure)), bias=.10)
    suit.add("gold", both(grow(cut(collar, _neck(figure)), .35), below(24.0 + bob)), bias=-.02, is_lined=False)
    suit.add("gem_green", ellipsoid(figure.raised((0, 21.6, 6.8)), (1.5, 1.9, 1.3)), bias=.15)
    return suit.done()


def greywatch_hood(figure):
    """A dark hood with a steel band at the brow and a green stone in it."""
    opening = ellipsoid((-1.0, -2.6, 11), (8.2, 9.2, 9.6))
    hood = melt(2.4, ellipsoid((0, 1.8, -.8), (11.8, 11.8, 11.4)), ellipsoid((0, 9.4, -6), (4.6, 4.6, 4.8)), ellipsoid((0, -8.6, .6), (11.0, 5.4, 9.8)))
    edge = both(shell(ellipsoid((-1.0, -2.6, 11), (8.7, 9.7, 9.6)), .55), grow(hood, .6), lambda p: 1 - p[..., 2])
    lean, bob = figure.pose.lean, figure.pose.bob
    cape = lathe([(21.4 + bob, 10.8, 7.8, lean), (24.4 + bob, 9.8, 7.0, lean), (28 + bob, 6.2, 5.2, lean)], _cape_folds)
    at_brow = lambda by, low, high: figure.on_head(both(grow(hood, by), band(low, high), lambda p: -2 - p[..., 2]))
    return figure.settle([Part("castle_cloth", figure.on_body(cape), "Helmet", bias=-.02),
                          Part("castle_cloth", figure.on_head(cut(hood, opening)), "Helmet"),
                          Part("castle_cloth", figure.on_head(edge), "Helmet", bias=.12),
                          Part("castle_steel", at_brow(.9, 5.4, 8.6), "Helmet", bias=.10),
                          Part("gold", at_brow(1.1, 7.9, 8.8), "Helmet", bias=-.04, is_lined=False),
                          Part("gem_green", figure.on_head(ellipsoid((-.8, 7.2, 11.2), (1.5, 1.9, 1.3))), "Helmet", bias=.15)])


def greywatch_leathers(figure):
    """Dark leather lined with small plates, whose rivets show, over dark cloth; a steel plate on each shoulder."""
    suit = Suit(figure, "leather_black", hem=7.6, texture=_studs(_on_body(figure)), sleeve="castle_cloth", forearm="castle_cloth", wrist=.3)
    bob, lean = figure.pose.bob, figure.pose.lean
    suit.add("gold", both(grow(suit.skirt(7.6), .5), band(8.6, 9.5)), bias=-.05, is_lined=False)
    suit.add("gold", suit.over_torso(1.3, rib(lean * .7, .5), band(16 + bob, 25.6 + bob), in_front), bias=-.05, is_lined=False)
    _shoulder_plates(suit, (4.8, 4.2, 4.8))
    suit.add("castle_steel", cut(lathe([(25.0 + bob, 8.0, 6.6, lean), (28.6 + bob, 5.8, 5.6, lean)]), _neck(figure)), bias=.06)
    suit.girdle("leather_dark", 1.2)
    suit.add("gold", box((lean * .2, suit.belt, 6.2), (1.5, 1.4, 1.0)), bias=.05)
    return suit.done()


def greywatch_cap(figure):
    """Dark leather with a steel brow and ribs of steel over the top."""
    dome = ellipsoid((0, 2.4, 0), (11.1, 11.2, 11.1))
    return figure.settle([Part("leather_black", figure.on_head(both(dome, above(4.2))), "Helmet", texture=_studs(_on_head(figure))),
                          Part("castle_steel", figure.on_head(both(grow(dome, .6), rib(0, 1.5), above(5))), "Helmet", bias=.14),
                          Part("castle_steel", _brow(figure, dome, 3.0, 5.8), "Helmet", bias=.10),
                          Part("gold", _brow(figure, dome, 5.4, 6.3, .8), "Helmet", bias=-.05, is_lined=False),
                          Part("leather_black", figure.on_head(_neck_guard(-6.4)), "Helmet", bias=-.02)])


def greywatch_armor(figure):
    """A dark breastplate with a gold line, plates on the shoulders and the thighs, over dark cloth; the arms stay free."""
    suit, bob, lean = Suit(figure, "castle_cloth", hem=7.0, forearm="castle_cloth", wrist=.3), figure.pose.bob, figure.pose.lean
    chest = cut(suit.over_torso(2.1, band(15.4 + bob * .8, 27.2 + bob)), _neck(figure))
    suit.add("castle_steel", chest, bias=.08)
    suit.add("castle_steel", both(grow(chest, .5), rib(lean * .7, .5), band(16.4 + bob, 24.6 + bob), in_front), bias=.28, is_lined=False)
    suit.add("gold", both(grow(chest, .35), lambda p: np.abs(p[..., 1] - 23.4 - bob + np.abs(p[..., 0] - lean * .7) * .45) - .5, in_front), bias=-.04, is_lined=False)
    skirt = grow(suit.skirt(8.6), 1.0)
    tassets = lambda p, x, y: np.where(np.abs(np.mod(p[..., 1] - bob * .6, 2.9) - .4) < .5, -.32, .05)
    suit.add("castle_steel", both(cut(skirt, rib(.4, 1.2)), below(suit.belt)), texture=tassets, bias=.06)
    suit.girdle("leather_dark", 1.1)
    suit.add("gold", box((lean * .2, suit.belt, 6.4), (1.5, 1.4, 1.0)), bias=.05)
    _shoulder_plates(suit, (5.6, 4.9, 5.6))
    return suit.done()


def greywatch_helmet(figure):
    """A dark helmet swept down over the nape, a gold line round its brow and a low crest; the face is open."""
    dome = lathe([(3.4, 11.7, 11.8), (7.4, 11.0, 11.1), (11.0, 8.6, 8.8), (13.6, 5.0, 5.2), (15.0, 1.4, 1.4)])
    crest = both(grow(dome, 1.7), rib(0, .9), above(6))
    return figure.settle([Part("castle_steel", figure.on_head(_neck_guard(-8.8)), "Helmet", bias=.02),
                          Part("gold", figure.on_head(both(grow(_neck_guard(-8.8), .35), below(-7.6))), "Helmet", bias=-.1, is_lined=False),
                          Part("castle_steel", figure.on_head(both(dome, above(3.4))), "Helmet", bias=.10),
                          Part("castle_steel", _brow(figure, dome, 2.6, 5.0), "Helmet", bias=.20),
                          Part("gold", _brow(figure, dome, 4.8, 5.8, .9), "Helmet", bias=-.02, is_lined=False),
                          Part("castle_steel", figure.on_head(crest), "Helmet", bias=.28, is_lined=False)])


def greywatch_gloves(figure):
    """Dark leather under a steel cuff with a gold line."""
    return figure.settle(_gloves(figure, "leather_black", "castle_steel", "gold", bias=.10))


def greywatch_boots(figure):
    """High dark boots, steel on the shin and the toe, a gold edge."""
    parts = _boots(figure, "leather_black", "gold", bias=.08)
    for side in SIDES:
        (x, y, z), (fx, fy, fz) = figure.shin(side, .5), figure.foot[side]
        tx, ty, tz = figure.toe(side)
        parts += [Part("castle_steel", figure.on_body(capsule((x, y, z + 1.6), (fx, fy + 1.4, fz + 1.8), 2.5, 2.1)), "Boots", bias=.14),
                  Part("castle_steel", figure.on_body(both(ellipsoid((tx, ty + .3, tz), (3.1, 2.7, 3.0)), figure.sole(side))), "Boots", bias=.06)]
    return figure.settle(parts)


greywatch_cloak, greywatch_cloak_over = _cloak_pair("greywatch_cloak", "Dark wool with a gold edge and a collar of wolf fur.", "castle_cloth", "gold", "gold", "wolf_fur")

HEADGEAR = (battered_helmet, militia_hood, boarhide_cap, militia_helmet, greywatch_hood, greywatch_cap, greywatch_helmet)
ARMOR = (militia_robe, boarhide_armor, militia_armor, greywatch_robe, greywatch_leathers, greywatch_armor)
GLOVES, BOOTS = (militia_gloves, greywatch_gloves), (militia_boots, greywatch_boots)
CLOAKS = ((militia_cloak, militia_cloak_over), (greywatch_cloak, greywatch_cloak_over))      # (behind the body, over the shoulders)
