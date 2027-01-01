"""What people wear: hair, beards, headgear, armor, gloves, boots and cloaks, as parts on a figure.Figure."""
import numpy as np

from figure import SIDES, SKULLS
from solid import (Part, above, band, below, both, box, capsule, chain, cut, ellipsoid, grow, in_front, lathe, melt, placed, rib, rotation,
                   shell)


def mail_rings(p, x, y):
    return np.where((y % 2 == 0) & ((x + y // 2) % 2 == 0), -.30, .04)


# ---------- hair ----------

def _locks(figure, count, depth=.19):
    """Broad locks in two shades running down the hair."""
    def shade(p, x, y):
        q = figure.in_head(p)
        around = np.arctan2(q[..., 0], q[..., 2] + 2)
        return depth * np.where(np.sin(around * count + q[..., 1] * .35 + .8 * np.sin(q[..., 1] * .5)) > .1, .5, -1)
    return shade


def _scalp(kind, hairline, thickness=1.6, nape=-5.5):
    """A cap of hair over the skull, open at the face: in front it ends at the hairline, behind the ears it falls to the nape."""
    rx, ry, rz = SKULLS[kind]
    cap = ellipsoid((0, 1.0 + .87 * thickness, -.5 * thickness), (rx + thickness, ry + .94 * thickness, rz + thickness))

    def opening(p):
        behind = p[..., 2] - 1.0 + np.clip(-p[..., 1] * .5, 0, 4)
        return np.maximum(nape - p[..., 1], np.minimum(behind, hairline - p[..., 1]))
    return both(cap, opening)


def _hair(figure, ramp, shapes):
    """shapes: (shape in the head's space, locks). The first one draws its edge on the face, the others melt into it."""
    return figure.settle([Part(ramp, figure.on_head(shape), "Hair", texture=_locks(figure, count), is_lined=i == 0)
                          for i, (shape, count) in enumerate(shapes)])


def _fringe(ends, radius, tip):
    return melt(.7, *[capsule(root, end, radius, tip) for root, end in ends])


def hair_short(figure):
    fringe = _fringe([((2, 10.6, 5), (-7.4, 6.2, 7.2)), ((2, 11, 6), (-2.6, 7.2, 10)), ((3, 10.8, 6), (2.6, 7.4, 10)), ((4, 10, 5), (7.6, 5, 7))], 2.8, 1.2)
    temples = [(capsule((side * 9.2, 3, 2.4), (side * 9.0, -2.6, 3.4), 1.6, .8), 5) for side in SIDES]
    return _hair(figure, "hair_brown", [(_scalp("male", 4.8), 5), (fringe, 4), *temples])


def hair_cropped(figure):
    return _hair(figure, "hair_black", [(_scalp("male", 5.2, .9, -4.0), 9)])


def hair_shaved(figure):
    return _hair(figure, "hair_ash", [(_scalp("male", 5.8, .35, -3.0), 13)])


def hair_topknot(figure):
    knot = melt(.6, ellipsoid((0, 13.6, -2.4), (3.4, 2.8, 3.2)), capsule((0, 13.8, -3), (-1.4, 11, -8), 1.8, .8))
    tie = Part("leather", figure.on_head(ellipsoid((0, 11.5, -1.8), (2.7, 1.0, 2.6))), "Hair", bias=.05)
    return _hair(figure, "hair_black", [(_scalp("male", 4.8, .8, -4.0), 7), (knot, 5)]) + figure.settle([tie])


def hair_shaggy(figure):
    fringe = _fringe([((-1, 11, 4), (-7.4, 3.4, 7.6)), ((-1, 11, 6), (-3.4, 4.0, 10)), ((1, 11, 6), (1.2, 4.6, 10.4)), ((2, 11, 5), (5.4, 3.6, 9))], 3.0, 1.2)
    sides = melt(1.0, *[chain([(side * 9.4, 3, 1), (side * 10.2, -3, 1.6), (side * 8.8, -9.4, 3)], [2.4, 2.4, .9]) for side in SIDES],
                 capsule((0, 0, -5), (0, -8, -6), 8.0, 5.4))
    return _hair(figure, "hair_sandy", [(_scalp("male", 4.0, 1.9), 6), (fringe, 6), (sides, 7)])


def hair_long(figure):
    fringe = _fringe([((-1.5, 11, 4), (-7.8, 3, 7.4)), ((-1.2, 11, 6), (4, 6, 9.4)), ((-1, 11, 4), (8.8, 2.6, 6.4))], 3.0, 1.5)
    fall = melt(1.2, chain([(-9.4, 2, 1), (-10.4, -7, 1), (-9, -15, 3)], [2.4, 2.9, 1.3]), chain([(9.4, 2, 0), (10, -7, 0), (9, -12, 1)], [2.4, 2.6, 1.2]),
                capsule((0, 0, -5), (-1, -13, -7), 8.0, 5.0))
    return _hair(figure, "hair_dark", [(_scalp("female", 4.4), 5), (fringe, 4), (fall, 5)])


def hair_tail(figure):
    fringe = _fringe([((-1.5, 10.6, 4), (-7.6, 4.0, 6.8)), ((0, 10.6, 5), (7.4, 4.2, 7))], 2.6, 1.2)
    tail = chain([(-7.4, -1, -4), (-10.4, -6, 1), (-9.6, -12, 4), (-8.6, -18, 5)], [2.6, 2.9, 2.5, 1.0])
    tie = Part("leather", figure.on_head(ellipsoid((-9.2, -3.4, -1.4), (3.0, 1.0, 3.0))), "Hair", bias=.05)
    return _hair(figure, "hair_ginger", [(_scalp("female", 4.8, 1.2), 6), (fringe, 5), (tail, 6)]) + figure.settle([tie])


def hair_braids(figure):
    fringe = _fringe([((0, 11, 4), (-7.8, 2.6, 7)), ((0, 11, 4), (8, 2.6, 7))], 2.8, 1.4)
    braids = []
    for side in SIDES:
        links = [ellipsoid((side * (8.8 - .1 * k), -3.6 - 2.9 * k, 3.6 + .7 * k), (2.3 - .1 * k, 1.9, 2.2)) for k in range(5)]
        braids += [(melt(.3, *links), 3), (chain([(side * 8.8, 2, 3), (side * 9, -3, 3.4)], [1.8, 2.0]), 4)]
    return _hair(figure, "hair_blond", [(_scalp("female", 5.2, 1.3), 6), (fringe, 5), *braids])


def hair_pixie(figure):
    fringe = _fringe([((3, 11, 4), (-7.6, 3.4, 7.2)), ((3.4, 11, 6), (-3.6, 4.2, 9.8)), ((4, 10.6, 6), (.8, 5.6, 10)), ((4.6, 10, 5), (7.4, 6, 6.8))], 2.7, 1.1)
    return _hair(figure, "hair_black", [(_scalp("female", 4.6, 1.3, -3.6), 6), (fringe, 6)])


def hair_bob(figure):
    fringe = _fringe([((x * .6, 11, 5), (x, 3.6, 9.6 - abs(x) * .22)) for x in (-6.8, -3.4, 0, 3.4, 6.8)], 2.6, 1.6)
    sides = both(melt(1.2, *[capsule((side * 8.8, 2, .6), (side * 9.4, -7.4, 1.4), 2.8, 3.0) for side in SIDES], capsule((0, 0, -4), (0, -7, -4.6), 8.4, 7.0)),
                 above(-8.4))
    return _hair(figure, "hair_auburn", [(_scalp("female", 4.4, 1.7), 6), (fringe, 6), (sides, 6)])


# ---------- beards ----------

def _beard(figure, *shapes):
    """Covers the mouth."""
    return figure.settle([Part("hair_brown", figure.on_head(melt(1.0, *shapes)), "Beard", texture=_locks(figure, 6, .12))])


_MUSTACHE = capsule((-3.4, -4.7, 9.0), (3.4, -4.7, 9.0), 1.25)
_WHISKERS = [capsule((side * 8.6, -1.4, 2.8), (side * 6.2, -6.8, 4.6), 1.7, 2.6) for side in SIDES]


def beard_full(figure):
    return _beard(figure, ellipsoid((0, -8.2, 5.2), (6.6, 4.6, 4.8)), _MUSTACHE, *_WHISKERS, capsule((0, -9, 6), (.6, -14, 7.4), 4.0, 1.6))


def beard_short(figure):
    return _beard(figure, ellipsoid((0, -7.2, 5.2), (6.6, 3.2, 4.8)), _MUSTACHE, *_WHISKERS)


def beard_mustache(figure):
    ends = [capsule((side * 3.2, -4.8, 8.8), (side * 4.4, -8.2, 7.6), 1.2, .8) for side in SIDES]
    return _beard(figure, _MUSTACHE, *ends, ellipsoid((0, -9.6, 8.0), (1.8, 1.8, 1.6)))


# ---------- headgear ----------

def _cape_folds(around, y):
    """Of cloth that lies on the shoulders."""
    return .6 * np.sin(around * 4 + 1) * np.clip((25 - y) / 3, 0, 1)


def _neck_guard(low):
    """Around the head from cheek to cheek, open at the face."""
    face = lambda p: np.minimum(9.0 - np.abs(p[..., 0]), p[..., 2] + 3)
    return both(ellipsoid((0, -1, 0), (11.7, 12.4, 11.0)), face, below(2.6), above(low))


def leather_cap(figure):
    dome = ellipsoid((0, 2.4, 0), (11.0, 11.0, 11.0))
    seams = lambda p, x, y: -.22 * (np.abs(np.sin(np.arctan2(figure.in_head(p)[..., 0], figure.in_head(p)[..., 2]) * 2)) < .10)
    return figure.settle([
        Part("leather", figure.on_head(both(dome, above(4.6))), "Helmet", texture=seams),
        Part("leather_dark", figure.on_head(both(grow(dome, .6), band(3.6, 6.0))), "Helmet", bias=.04),
        Part("gold", figure.on_head(ellipsoid((0, 13.4, 0), (1.4, 1.0, 1.4))), "Helmet"),
        Part("leather", figure.on_head(_neck_guard(-5.4)), "Helmet", bias=-.08)])


def iron_helmet(figure):
    dome = ellipsoid((0, 2.4, 0), (11.3, 11.6, 11.3))
    return figure.settle([
        Part("steel", figure.on_head(both(dome, above(4.2))), "Helmet", bias=-.10),
        Part("iron", figure.on_head(both(grow(dome, .7), band(3.4, 5.6))), "Helmet", texture=lambda p, x, y: .25 * (x % 4 == 0)),
        Part("steel", figure.on_head(both(grow(dome, .9), rib(0, .9), above(5.6))), "Helmet", bias=.08, is_lined=False),
        Part("steel", figure.on_head(box((-1.6, 1.4, 11.6), (.9, 2.6, .8))), "Helmet", bias=.1),
        Part("steel", figure.on_head(_neck_guard(-8.6)), "Helmet", bias=-.14)])


def bare_hood(figure):
    """Without the cape on the shoulders."""
    opening = ellipsoid((-1.2, -2.6, 11), (8.4, 9.4, 9.6))
    outer = melt(2.4, ellipsoid((0, 1.8, -.8), (11.8, 11.6, 11.4)), ellipsoid((0, 8.6, -7), (5, 4.2, 5)), ellipsoid((0, -8.6, .6), (11.0, 5.4, 9.8)))
    hem = both(shell(ellipsoid((-1.2, -2.6, 11), (9.3, 10.3, 9.6)), .9), grow(outer, .9), lambda p: 1 - p[..., 2])

    def creases(p, x, y):
        q = figure.in_head(p)
        return -.12 * (np.sin(q[..., 1] * .75 - np.abs(q[..., 0]) * .5 + q[..., 2] * .35) > .72)
    return figure.settle([Part("hood", figure.on_head(cut(outer, opening)), "Helmet", bias=-.13, texture=creases),
                          Part("hood", figure.on_head(hem), "Helmet", bias=.04)])


def cloth_hood(figure):
    lean, bob = figure.pose.lean, figure.pose.bob
    cape = lathe([(20.6 + bob, 11.0, 7.8, lean), (24 + bob, 9.8, 7.0, lean), (28 + bob, 6.2, 5.2, lean)], _cape_folds)
    return bare_hood(figure) + figure.settle([Part("hood", figure.on_body(cape), "Helmet", bias=-.02)])


# ---------- armor ----------

def _folds(around, y):
    skirt = .7 * np.sin(around * 4 + 1) * np.clip((13 - y) / 5, 0, 1)
    return skirt + .35 * np.sin(y * 1.1 + around * 2.4) * np.clip((y - 15) / 3, 0, 1) * np.clip((24 - y) / 3, 0, 1)


class Suit:
    """A garment's trunk, skirt, trousers, sleeves and belt; the pieces over them are added by each armor."""

    def __init__(self, figure, ramp, hem=7.8, texture=None, sleeve=None, forearm=None, wrist=.12, legs="pants", neck=None, rags=None):
        """forearm: the ramp of a long sleeve, which ends at `wrist`, its bare share before the hand; legs: None when the trousers are
        a layer of their own; neck: a shape cut out at the throat; rags: a shape that the skirt is kept in."""
        self.figure, bob = figure, figure.pose.bob
        self.belt = 14.8 + bob * .7
        self.parts = []
        self.add(ramp, self.skirt(hem) if rags is None else both(self.skirt(hem), rags), texture=texture)
        self.add(ramp, figure.trunk(.9, _folds) if neck is None else cut(figure.trunk(.9, _folds), neck), texture=texture)
        for side in SIDES:
            hip, knee, cuff = figure.hip[side], figure.knee[side], figure.shin(side)
            if legs:
                self.add(legs, melt(.8, capsule(hip, knee, 4.0, 3.6), capsule(knee, cuff, 3.6, 3.2)), texture=mail_rings if legs == "mail" else None, bias=-.12, name="leg")
            shoulder, elbow, hand = figure.shoulder[side], figure.elbow[side], figure.hand[side]
            cloth = sleeve or ramp
            weave = mail_rings if cloth == "mail" else None
            if forearm:
                self.place(forearm, capsule(elbow, hand - (hand - elbow) * wrist, 2.9, 2.5), mail_rings if forearm == "mail" else None)
            self.place(cloth, melt(.8, capsule(shoulder, elbow - (elbow - shoulder) * .06, 3.8, 3.5), ellipsoid(shoulder, (3.9,) * 3)), weave)

    def skirt(self, hem):
        """It lies over the legs, so a knee that comes forward carries it along; one past the knees lies over the shins too."""
        figure, bob = self.figure, self.figure.pose.bob
        legs = [capsule(figure.hip[side], figure.knee[side], 5.0, 4.8) for side in SIDES]
        if hem < 6:
            legs += [capsule(figure.knee[side], figure.foot[side], 4.8, 4.4) for side in SIDES]
        return melt(1.0, lathe([(hem, 9.0, 7.2), (11, 8.0, 6.2), (14 + bob * .6, 7.0, 5.2)], _folds), both(melt(.6, *legs), above(hem)))

    def place(self, ramp, shape, texture=None, **look):
        self.parts.append(Part(ramp, shape, "Armor", texture=texture, **look))

    def add(self, ramp, shape, texture=None, **look):
        """A piece in the turned body's space."""
        self.place(ramp, self.figure.on_body(shape), texture, **look)

    def over_torso(self, by, *cuts):
        return both(self.figure.trunk(by), *cuts)

    def girdle(self, ramp, half_width, **look):
        self.add(ramp, both(self.figure.trunk(1.5, _folds), band(self.belt - half_width, self.belt + half_width)), **look)

    def buckle_belt(self, ramp):
        self.girdle("leather_dark", 1.2)
        self.add(ramp, box((self.figure.pose.lean * .2, self.belt, 6.2), (1.5, 1.4, 1.0)), bias=.1)

    def caps(self, ramp, radii, tilt, low, **look):
        """A plate over each shoulder, open below."""
        for side in SIDES:
            plate = cut(ellipsoid((0, 0, 0), radii), box((0, low, 0), (7, 3.3, 7)))
            self.add(ramp, placed(plate, self.figure.shoulder_in_body(side), rotation(roll=-side * tilt)), **look)

    def done(self):
        return self.figure.settle(self.parts)


def cloth_armor(figure):
    suit, bob, lean = Suit(figure, "linen"), figure.pose.bob, figure.pose.lean
    suit.buckle_belt("gold")
    suit.add("leather", ellipsoid((-6.0, 12.0 + bob * .6, 4.6), (2.3, 2.5, 1.6)))
    suit.add("leather_dark", suit.over_torso(1.1, rib(lean * .7, .5), band(17 + bob, 26 + bob), in_front), is_lined=False)
    return suit.done()


def leather_armor(figure):
    suit, bob = Suit(figure, "leather", sleeve="linen"), figure.pose.bob
    suit.buckle_belt("gold")
    suit.caps("leather_dark", (4.6, 4.1, 4.6), 26, -4.6, bias=.05)
    strap = lambda p: np.abs((p[..., 1] - 20 - bob) + p[..., 0] * .8) - 1.0
    suit.add("leather_dark", suit.over_torso(1.9, strap, above(16 + bob)), bias=.08)
    return suit.done()


def battered_cuirass(figure):
    """The first heavy armor: a dented breastplate over a quilted linen coat, a plate on each shoulder. The head, the arms and the legs are open."""
    quilt = lambda p, x, y: -.16 * (np.abs(np.mod(p[..., 0] + p[..., 1] * .5, 4) - 2) > 1.55)
    suit = Suit(figure, "linen", hem=6.8, texture=quilt)
    bob, lean = figure.pose.bob, figure.pose.lean
    neck = ellipsoid((lean, 29.4 + bob, 4.4), (4.2, 3.8, 5))
    suit.add("iron", cut(suit.over_torso(2.0, band(15.4 + bob * .8, 27.2 + bob)), neck), bias=.10)
    suit.add("iron", suit.over_torso(2.5, rib(lean * .7, .5), band(16.4 + bob, 25 + bob), in_front), bias=.26, is_lined=False)
    suit.add("iron", suit.over_torso(2.9, band(13.4 + bob * .7, 15.6 + bob * .8)), bias=-.04)
    suit.girdle("leather_dark", 1.0)
    for side in SIDES:
        x, y, z = figure.shoulder_in_body(side)
        suit.add("leather_dark", suit.over_torso(2.6, rib(x * .6, .9), band(23 + bob, 27.6 + bob)), bias=.04)
        plate = cut(ellipsoid((0, 0, 0), (4.7, 4.1, 4.7)), box((0, -4.5, 0), (7, 3.3, 7)))
        suit.add("iron", placed(plate, (x, y + .3, z), rotation(roll=-side * 28)), bias=.06)
    return suit.done()


def iron_armor(figure):
    suit = Suit(figure, "mail", hem=8.6, texture=mail_rings, forearm="mail", legs="mail")
    bob, lean = figure.pose.bob, figure.pose.lean
    suit.buckle_belt("steel")
    suit.add("steel", suit.over_torso(2.0, band(17.4 + bob, 27 + bob)), bias=-.03)
    suit.add("steel", suit.over_torso(2.5, rib(lean * .7, .45), band(17.4 + bob, 26 + bob), in_front), bias=.12, is_lined=False)
    for layer, radius in enumerate((4.9, 4.2)):
        for side in SIDES:
            x, y, z = figure.shoulder_in_body(side)
            plate = cut(ellipsoid((0, 0, 0), (radius, radius * .88, radius)), box((0, -4.4, 0), (7, 3.2, 7)))
            suit.add("steel", placed(plate, (x + side * layer * .7, y + .4 - 2.7 * layer, z), rotation(roll=-side * 28)), bias=-.02 * layer)
    for side in SIDES:
        x, y, z = figure.knee[side]
        suit.add("steel", ellipsoid((x, y - .4, z + 1.4), (3.4, 2.9, 3.4)), bias=.04)
    suit.add("mail", ellipsoid(figure.raised((0, 26.6, .2)), (7.6, 3.0, 6.4)), texture=mail_rings)
    return suit.done()


# ---------- gloves, boots, cloak ----------

def cloth_gloves(figure):
    parts = []
    for side in SIDES:
        elbow, hand = figure.elbow[side], figure.hand[side]
        parts += [Part("leather_dark", capsule(elbow * .45 + hand * .55, hand, 3.1, 2.8), "Gloves"), Part("leather_dark", ellipsoid(hand, (2.7, 2.9, 2.7)), "Gloves")]
    return figure.settle(parts)


def cloth_boots(figure):
    parts = []
    for side in SIDES:
        x, y, z = figure.shin(side)
        shape = melt(.7, capsule((x, y, z), figure.foot[side], 3.1, 2.8), capsule(figure.foot[side], figure.toe(side), 2.8, 2.6))
        parts += [Part("boot", figure.on_body(both(shape, figure.sole(side))), "Boots"),
                  Part("boot", figure.on_body(capsule((x, y + .3, z), (x, y + .9, z), 3.6)), "Boots", bias=.12)]
    return figure.settle(parts)


def _cloth(figure, layer):
    """The cloak's cloth behind the back."""
    pose = figure.pose
    folds = lambda around, y: .9 * np.sin(around * 5) * np.clip((26 - y) / 16, 0, 1)
    cloth = lathe([(2.6, 11.4, 5.2, pose.sway, -6), (12, 10.6, 4.6, pose.sway * .5, -5), (22, 9.4, 4, pose.lean * .7, -3.2),
                   (27 + pose.bob, 6, 3.4, pose.lean, -1.6)], folds)
    hem = lambda p: 4.0 + 1.2 * np.sin(p[..., 0]) - p[..., 1]
    return Part("green", figure.on_body(both(cloth, lambda p: p[..., 2] + 1.4, hem)), layer, bias=-.05)


def cloth_cloak(figure):
    """The cloth where the body hides it."""
    return [] if figure.shows_back() else figure.settle([_cloth(figure, "Cloak")])


def cloth_cloak_over(figure):
    """The part over the shoulders, with its clasp, and the cloth where it hides the body."""
    lean, bob = figure.pose.lean, figure.pose.bob
    mantle = lathe([(21.6 + bob, 12.6, 9.0, lean), (24.6 + bob, 11.4, 8.4, lean), (28.4 + bob, 6.4, 5.8, lean)], _cape_folds)
    clasp = ellipsoid(figure.raised((0, 24.6, 8.6)), (1.7, 1.7, 1.1))
    parts = [Part("green", figure.on_body(mantle), "CloakOver", bias=-.02), Part("gold", figure.on_body(clasp), "CloakOver", bias=.1)]
    return figure.settle(parts + [_cloth(figure, "CloakOver")] if figure.shows_back() else parts)


HAIRSTYLES = {"male": (hair_short, hair_cropped, hair_shaved, hair_topknot, hair_shaggy), "female": (hair_long, hair_tail, hair_braids, hair_pixie, hair_bob)}
BEARDS = (beard_full, beard_short, beard_mustache)
HEADGEAR = (leather_cap, iron_helmet, cloth_hood)
ARMOR = (cloth_armor, leather_armor, battered_cuirass, iron_armor)
OTHER = (cloth_gloves, cloth_boots, cloth_cloak, cloth_cloak_over)
WORN = {draw.__name__: draw for group in (*HAIRSTYLES.values(), BEARDS, HEADGEAR, ARMOR, OTHER) for draw in group}
