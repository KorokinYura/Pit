"""The duke's soldiers and their sergeant: people with one fixed look each, in bright armor and blue with a white chevron.

Unlike the bandits' their colors aren't muted: they are the player's friends.
"""
from dataclasses import replace

import numpy as np

import garments
import weapons
from figure import FAR_SIDE, NEAR, SIDES
from look import Look
from solid import Part, above, band, below, both, box, capsule, cut, ellipsoid, grow, in_front, lathe, melt, placed, rib, rotation, vec

CLIPS = ("idle", "ready", "walk", "attack", "die")


def _redyed(parts, ramps):
    """The parts with these ramps ({worn: wanted}) in place of their own."""
    return [replace(part, ramp=ramps.get(part.ramp, part.ramp)) for part in parts]


def chevron(x, y, size, half=1.0):
    return lambda p: np.maximum(np.abs(p[..., 1] - y + np.abs(p[..., 0] - x) * .75) - half, np.abs(p[..., 0] - x) - size)


def _plate_limbs(suit, shape):
    """Plates on the shoulders, the forearms, the knees and the shins."""
    for side in SIDES:
        x, y, z = shape.shoulder_in_body(side)
        plate = cut(ellipsoid((0, 0, 0), (4.8, 4.2, 4.8)), box((0, -4.6, 0), (7, 3.4, 7)))
        suit.add("plate", placed(plate, (x, y + .4, z), rotation(roll=-side * 28)))
        elbow, hand = shape.elbow[side], shape.hand[side]
        suit.place("plate", capsule(elbow, hand - (hand - elbow) * .15, 3.1, 2.8))
        kx, ky, kz = shape.knee[side]
        suit.add("plate", ellipsoid((kx, ky - .4, kz + 1.2), (3.8, 3.2, 3.8)), bias=.04)
        suit.add("plate", capsule(shape.knee[side], shape.shin(side, .8), 3.5, 3.2))


def surcoat(shape, is_plated=False):
    """Mail, a sleeveless blue coat over it, open in front below the belt, and a belt with its end hanging."""
    hem = 6.4
    suit = garments.Suit(shape, "mail", hem=8.6, texture=garments.mail_rings, forearm="mail", legs="mail")
    bob, lean = shape.pose.bob, shape.pose.lean
    split = lambda p: np.maximum(np.abs(p[..., 0] - .6) - .35 - (12 - p[..., 1]) * .10, 1 - p[..., 2])
    skirt = grow(suit.skirt(hem + .8), .8)
    suit.add("blue", both(cut(skirt, split), below(suit.belt + 1)), name="skirt")
    suit.add("blue_hem", both(cut(grow(skirt, .25), split), below(hem + 1.3)), is_lined=False)
    front = lambda p: 1.5 - p[..., 2]
    neck = ellipsoid((lean, 28.6 + bob, 5), (4.2, 4.4, 5))
    suit.add("blue", cut(suit.over_torso(1.9, band(14 + bob * .7, 27.4 + bob)), neck))
    suit.add("arms_white", suit.over_torso(2.3, chevron(lean * .7, 21.6 + bob, 7, 1.15), front), is_lined=False)
    suit.add("leather", both(shape.trunk(2.6), band(suit.belt - 1.1, suit.belt + 1.1)))
    suit.add("gold", box((lean * .2, suit.belt, 7.4), (1.3, 1.5, 1.0)), bias=.1)
    suit.add("leather", both(grow(skirt, .8), rib(-2.6, .9), band(7.8 + bob * .6, suit.belt), in_front), bias=-.05)
    if is_plated:
        _plate_limbs(suit, shape)
    return _redyed(suit.done(), {"mail": "bright_mail"})


def coif(shape):
    """Mail over the head and the cheeks, open at the face."""
    opening = ellipsoid((-.4, -1.8, 11), (7.2, 8.0, 9.6))
    hood = melt(2.0, ellipsoid((0, 1.4, -.6), (11.2, 11.4, 11.0)), ellipsoid((0, -8.4, .4), (9.6, 5.2, 8.8)))
    return shape.settle([Part("bright_mail", shape.on_head(cut(hood, opening)), "Helmet", texture=garments.mail_rings)])


def mail_cape(shape):
    """Mail over the shoulders, below a helmet."""
    bob, lean = shape.pose.bob, shape.pose.lean
    cape = lathe([(22.6 + bob, 9.8, 7.4, lean), (25.4 + bob, 8.8, 6.6, lean), (28.6 + bob, 6.2, 5.2, lean)])
    return shape.settle([Part("bright_mail", shape.on_body(cape), "Helmet", texture=garments.mail_rings)])


def nasal_helm(shape):
    """Pointed, with a dark brow band and a bar over the nose."""
    dome = lathe([(3.6, 11.6, 11.6), (7.0, 10.6, 10.6), (10.4, 8.2, 8.2), (13.6, 4.8, 4.8), (16.4, 1.1, 1.1)])
    return coif(shape) + mail_cape(shape) + shape.settle([
        Part("plate", shape.on_head(both(dome, above(3.6))), "Helmet", bias=-.14),
        Part("iron", shape.on_head(both(grow(dome, .6), band(3.0, 5.0))), "Helmet"),
        Part("plate", shape.on_head(box((-.2, .4, 12.0), (1.0, 4.2, .8))), "Helmet", bias=.1)])


def great_helm(shape):
    """A flat-topped barrel over the whole head, a slit for the eyes, a pale cross and breathing holes."""
    barrel = lathe([(-10.6, 9.4, 10.2, 0, .8), (-6, 10.6, 11.4, 0, .6), (3, 11.4, 11.6), (11.4, 10.4, 10.6), (12.6, 9.6, 9.8)])
    wall = both(barrel, band(-10.6, 12.6))
    front = lambda p: 2 - p[..., 2]
    holes = lambda p, x, y: np.where((shape.in_head(p)[..., 1] < -2.6) & (shape.in_head(p)[..., 1] > -8) & (np.abs(shape.in_head(p)[..., 0]) > 1.8)
                                     & (x % 2 == 0) & (y % 2 == 0), -.45, 0)
    return mail_cape(shape) + shape.settle([
        Part("plate", shape.on_head(wall), "Helmet", texture=holes),
        Part("hair_black", shape.on_head(both(grow(wall, .35), rib(0, 8.8), band(.2, 1.9), front)), "Helmet", bias=-.5, is_lined=False),
        Part("iron", shape.on_head(both(grow(wall, .5), band(2.4, 3.6))), "Helmet", bias=.12, is_lined=False),
        Part("arms_white", shape.on_head(both(grow(wall, .7), rib(0, .9), band(-9.6, 11), front)), "Helmet", is_lined=False)])


def shield(shape):
    """Straight on top and pointed below, blue with the white chevron."""
    center, axes = shape.hand[NEAR] + vec(-1.0, .2, 4.0), rotation(-14, 4)
    half = lambda y, g: np.where(y > 0, 7.6 + g, (7.6 + g) * np.sqrt(np.clip(1 - (np.minimum(y, 0) / (11.4 + g)) ** 2, 0, 1)))
    face = lambda g, z: lambda p: np.maximum.reduce([(np.abs(p[..., 0]) - half(p[..., 1], g)) * .7, p[..., 1] - 7.6 - g, -p[..., 1] - 11.4 - g,
                                                      np.abs(p[..., 2] + p[..., 0] ** 2 * .03 - z) - .8])
    put = lambda part_shape: placed(part_shape, center, axes)
    return shape.settle([Part("iron", put(face(1.0, 0)), "OffHand", bias=.05), Part("blue", put(face(0, .5)), "OffHand", bias=.03),
                     Part("arms_white", put(both(face(0, .9), chevron(0, 1.6, 9, 1.3))), "OffHand", is_lined=False)])


def boots(shape, ramp="boot"):
    return _redyed(garments.cloth_boots(shape), {"boot": ramp})


def cloak(shape):
    return _redyed(garments.cloth_cloak(shape) + garments.cloth_cloak_over(shape), {"green": "blue", "gold": "plate"})


def swordsman(shape):
    return [*surcoat(shape), *boots(shape), *garments.cloth_gloves(shape), *nasal_helm(shape), *weapons.iron_sword(shape, FAR_SIDE)]


def shield_man(shape):
    return [*swordsman(shape), *shield(shape)]


def archer(shape):
    return [*surcoat(shape), *boots(shape), *garments.cloth_gloves(shape), *nasal_helm(shape), *weapons.short_bow(shape, FAR_SIDE)]


def knight(shape):
    return [*surcoat(shape, is_plated=True), *boots(shape, "plate"), *_redyed(garments.cloth_gloves(shape), {"leather_dark": "plate"}),
            *great_helm(shape), *cloak(shape),
            *weapons.long_sword(shape, FAR_SIDE), *shield(shape)]


def sergeant(shape):
    """Bruna: a knight's armor without the helmet, her hair in a tail."""
    hair = _redyed(garments.hair_tail(shape), {"hair_ginger": "hair_auburn"})
    return [*surcoat(shape, is_plated=True), *boots(shape), *garments.cloth_gloves(shape), *cloak(shape), *hair, *weapons.iron_sword(shape, FAR_SIDE)]


LOOKS = {"soldier": Look("one_handed", "skin_fair", swordsman), "soldier_shield": Look("one_handed", "skin_tan", shield_man),
         "soldier_archer": Look("bow", "skin_fair", archer), "soldier_knight": Look("one_handed", "skin_fair", knight),
         "sergeant_bruna": Look("one_handed", "skin_tan", sergeant, "female")}


def draw(name, clip, i):
    """One frame on the whole canvas, as RGBA pixels."""
    return LOOKS[name].drawn(clip, i)
