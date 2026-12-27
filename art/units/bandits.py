"""The bandits: people with one fixed look each, their clothes and weapon drawn in one picture with the body.

They stand on the people's skeleton and move by the people's motions, and their colors are muted, so that nobody takes them for
the player's characters.
"""
from dataclasses import dataclass, replace
from typing import Callable

import numpy as np

import figure
import garments
import motions
import weapons
from figure import FAR_SIDE, SKIN_TONES, Figure
from solid import Part, Stand, above, band, below, both, capsule, ellipsoid, grow, in_front, lathe, melt, placed, render, rib, rotation

CLIPS = ("idle", "ready", "walk", "attack", "die")
MUTED = (.62, .88)     # the shares of color and of light that stay


def _dyed(parts, ramp):
    return [replace(part, ramp=ramp) for part in parts]


# ---------- clothes ----------

def _ragged_suit(shape, ramp, **sleeves):
    """A shirt or a tunic whose hem is in rags, over dark trousers."""
    rags = lambda p: 8.4 + 1.2 * np.sin(p[..., 0] * 1.5 + 1) + .7 * np.sin(p[..., 0] * 3.3) - p[..., 1]
    return garments.Suit(shape, ramp, hem=7.0, legs="trousers", rags=rags, **sleeves)


def shirt_and_vest(shape, shirt, vest):
    """A sleeveless vest, open and stitched along its edges, and a rope for a belt with its end hanging."""
    suit, bob, lean = _ragged_suit(shape, shirt), shape.pose.bob, shape.pose.lean
    from_middle = lambda p: np.abs(p[..., 0] - lean * .6)
    opening = lambda p: np.where(p[..., 2] > 0, 2.0 + (p[..., 1] - 15 - bob) * .10 - from_middle(p), -9)
    stitches = lambda p, x, y: -.3 * ((np.abs(from_middle(p) - 3.6) < .55) & (y % 3 == 0))
    suit.add(vest, suit.over_torso(1.9, opening, band(13.4 + bob, 26.6 + bob)), texture=stitches)
    suit.girdle("cord", 1.0, texture=lambda p, x, y: np.where((x + y) % 3 == 0, -.3, -.02))
    suit.add("cord", both(grow(suit.skirt(7.4), .9), rib(-2.6, .9), band(8.6 + bob * .6, suit.belt), in_front), bias=-.14)
    return suit.done()


def tunic(shape):
    """With long sleeves, a strap across the chest, a belt and a pouch on it."""
    suit, bob = _ragged_suit(shape, "sand", forearm="sand", wrist=.35), shape.pose.bob
    strap = lambda p: np.abs((p[..., 1] - 20 - bob) - p[..., 0] * .8) - 1.0
    suit.add("leather", suit.over_torso(1.7, strap, above(16 + bob)))
    suit.girdle("leather_dark", 1.2)
    on_skirt = grow(suit.skirt(7.0), 1.7)      # a knee that comes forward carries the pouch along
    middle = 11.6 + bob * .6
    rounded = lambda p, x, y: .08 * np.clip(p[..., 1] - middle, -2, 1) - .3      # darker below: its front is as flat as the skirt
    suit.add("leather", both(ellipsoid((-6.2, middle, 5.0), (2.2, 2.5, 6.0)), on_skirt, in_front), texture=rounded, name="pouch")
    return suit.done()


def kerchief(shape):
    """Rolled around the neck, its corner on the chest."""
    lean, bob = shape.pose.lean, shape.pose.bob
    roll = lathe([(25.0 + bob, 7.4, 6.8, lean), (27.4 + bob, 6.8, 6.4, lean), (29.6 + bob, 5.0, 5.0, lean)])
    corner = both(shape.trunk(2.6), lambda p: np.abs(p[..., 0] - lean) - (p[..., 1] - 18.6 - bob) * .85, in_front, below(27 + bob))
    folds = lambda p, x, y: .10 * np.sin(p[..., 0] * 1.4 + p[..., 1])
    return shape.settle([Part("scarf", shape.on_body(corner), "Armor", bias=.02), Part("scarf", shape.on_body(roll), "Armor", texture=folds)])


def _head_folds(shape, across, down, depth):
    def shade(p, x, y):
        q = shape.in_head(p)
        return depth * np.sin(q[..., 0] * across + q[..., 1] * down)
    return shade


def mask(shape):
    """The kerchief pulled up over the nose."""
    face = melt(1.4, ellipsoid((0, 1.0, .2), (10.2, 10.4, 10.2)), ellipsoid((0, -6.6, 3.0), (7.4, 5.6, 6.8)))
    cloth = both(face, below(-1.6), lambda p: -2 - p[..., 2])
    return shape.settle([Part("scarf", shape.on_head(cloth), "Helmet", texture=_head_folds(shape, .5, 1.6, .12))])


def bandana(shape):
    """Tied behind the near ear, the ends hanging."""
    dome, tilt = ellipsoid((0, 2.0, -.2), (10.8, 10.9, 10.9)), rotation(pitch=-12)
    cap, brim = both(dome, placed(above(3.6), axes=tilt)), both(grow(dome, .5), placed(band(3.2, 5.6), axes=tilt))
    cloth = lambda p: np.minimum(cap(p), brim(p))      # one part, or a line would cut the brim off
    knot = (-9.6, 2.0, -4)
    ends = melt(.4, capsule(knot, (-14.0, -2.6, -4.6), 1.3, 1.6), capsule(knot, (-12.0, -5.4, -4), 1.2, 1.5), ellipsoid(knot, (1.9, 1.9, 1.9)))
    return shape.settle([Part("scarf", shape.on_head(cloth), "Helmet", texture=_head_folds(shape, .9, .8, .14)),
                         Part("scarf", shape.on_head(ends), "Helmet")])


def _worn_boots(shape):
    return _dyed(garments.cloth_boots(shape), "leather_old")


# ---------- who wears what ----------

def _hooded(shape):
    hood = garments.bare_hood(shape)      # a cape would hide the kerchief
    return [*shirt_and_vest(shape, "shirt", "leather_old"), *_worn_boots(shape), *kerchief(shape), *_dyed(garments.beard_full(shape), "beard"),
            *_dyed(hood, "rag"), *weapons.club(shape, FAR_SIDE)]


def _shaved(shape):
    return [*shirt_and_vest(shape, "linen", "leather"), *_worn_boots(shape), *kerchief(shape),
            *_dyed(garments.beard_mustache(shape) + garments.hair_shaved(shape), "hair_auburn"), *weapons.club(shape, FAR_SIDE)]


def _in_bandana(shape):
    return [*shirt_and_vest(shape, "soot", "rag"), *_worn_boots(shape), *_dyed(garments.beard_short(shape), "hair_black"), *bandana(shape),
            *weapons.club(shape, FAR_SIDE)]


def _archer(shape):
    return [*tunic(shape), *garments.cloth_boots(shape), *mask(shape), *_dyed(garments.cloth_hood(shape), "sand"), *weapons.short_bow(shape, FAR_SIDE)]


@dataclass(frozen=True)
class Look:
    motion_set: str
    skin: str           # of figure.SKIN_TONES
    wear: Callable      # figure.Figure -> the parts of all it wears and holds


LOOKS = {"bandit": Look("one_handed", "skin_tan", _hooded), "bandit_shaved": Look("one_handed", "skin_tan", _shaved),
         "bandit_bandana": Look("one_handed", "skin_tan", _in_bandana), "bandit_archer": Look("bow", "skin_fair", _archer)}


# ---------- the frames ----------

def dressed(name, clip, i):
    """One frame in its own colors, before they are muted."""
    look = LOOKS[name]
    shape = Figure(motions.pose(look.motion_set, clip, i))
    stand = Stand.of(figure.bare(shape))
    picture = render(stand.parts, figure.face(shape, stand.parts)).color
    picture[..., :3] = picture[..., :3] * (np.array(SKIN_TONES[look.skin]) / 255)
    worn = render(look.wear(shape), stand=stand).color
    is_worn = worn[..., 3] > 0
    picture[is_worn] = worn[is_worn]
    return picture


def muted(picture):
    color_kept, light_kept = MUTED
    color = picture[..., :3].astype(float)
    gray = (color @ (.299, .587, .114))[..., None]
    out = picture.copy()
    out[..., :3] = (gray + (color - gray) * color_kept) * light_kept * (1.0, .99, .97)      # and a touch warmer
    return out


def draw(name, clip, i):
    """One frame of a bandit on the whole canvas, as RGBA pixels."""
    return muted(dressed(name, clip, i))
