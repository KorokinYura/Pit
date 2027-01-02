"""The dead of the mine and of the swamp: people's bodies and skeleton in a dead skin, with a gait and a face of their own.

The foreman is drawn half as big again as a man, in one picture with his hammer and his bell.
"""
from dataclasses import replace

import numpy as np

import bandits
import figure
import garments
import motions
import weapons
from creatures import _grown
from figure import FAR_SIDE, NEAR
from garments import Suit
from look import Look
from solid import HEIGHT, RAMPS, WIDTH, Part, above, band, below, both, box, capsule, chain, cut, ellipsoid, grow, in_front, lathe, melt, placed, project, ramp, render, rib, rotation, vec

CLIPS = ("idle", "ready", "walk", "attack", "die")

RAMPS.update({
    "dead_skin": ramp("1a1d1b", "303630", "4a5247", "67705e", "858c75", "a2a68c"),
    "drowned_skin": ramp("11201f", "213a38", "375853", "52776d", "759788", "9ab5a2"),
    "moss_black": ramp("070a09", "0f1513", "19231e", "26332a", "374638", "4b5c48"),
    "weed": ramp("0c1310", "16211a", "233124", "344430", "4b5b3e", "68744e"),
    "sodden": ramp("121516", "20272a", "313b3d", "465253", "5f6b69", "7a8580"),
    "brass": ramp("2c2012", "503a1c", "7c5c2a", "a8823e", "cca85a", "ecd48c", is_graded=False),
    "flame": ramp("a83c10", "d8641c", "f49a30", "ffc85a", "ffe898", "fffad8", is_graded=False),
})
# S: a hollow eye, G and g: what glimmers in it, M: the slack mouth, T: a tooth.
SLACK = ["..SSS...SSS..",
         ".SSSSS..SSSS.",
         ".SSGgS..SGgS.",
         ".SSggS..SggS.",
         "..SSS...SSS..",
         "......11.....",
         ".............",
         "....MMMMM....",
         "....MTMMT....",
         "....MMMMM....",
         ".....TMM....."]
_MARKS = {"S": (26, 24, 22), "M": (32, 18, 18), "T": (176, 164, 128), "K": (26, 24, 22), "B": (40, 42, 36)}
MINER_FACE = {"marks": {**_MARKS, "G": (255, 236, 150), "g": (214, 158, 62)}, "rows": SLACK}
DROWNED_FACE = {"marks": {**_MARKS, "S": (14, 26, 28), "G": (222, 250, 226), "g": (132, 190, 170)}, "rows": SLACK}


# ---------- how they move ----------

def shamble(motion_set, clip, i):
    """Bent forward, the free arm dangling before the body, one foot dragged."""
    pose = motions.pose(motion_set, clip, i)
    if clip == "die":
        return pose
    if clip == "attack":
        return replace(pose, lean=pose.lean + 1.0, bob=pose.bob - .8)
    x, y, z = pose.main_hand
    sway = (0, .5, 1, .5)[i % 4] if clip != "walk" else 1.4 * np.sin(i / 6 * 2 * np.pi)
    pose = replace(pose, lean=pose.lean + 2.6, bob=pose.bob - 1.6, main_hand=(x - .6, y - 1.4, z + 1), off_hand=(-2.6 + sway, 15.4 - .4 * sway, 13.4), off_elbow=(-1, -.3, 0))
    if clip != "walk":
        return pose
    (a, b, c), (d, e, f) = pose.near_knee, pose.near_foot
    return replace(pose, near_knee=(a - .6, min(b, 7.2), c * .6 - .8), near_foot=(d - .8, 1.9, f * .7 - 1.6), yaw=motions.BODY_YAW + 9 * np.sin(i / 6 * 2 * np.pi))


def grope(motion_set, clip, i):
    """Both hands held out for whoever comes near; the blow is a grab from above."""
    pose = motions.pose(motion_set, clip, i)
    if clip == "die":
        return pose
    if clip == "attack":
        main, off, lean, bob = (((15, 27, 2), (1, 25, 13), -1.6, 0), ((14, 35, -1), (2, 33, 11), -2.6, 1), ((24, 23, 3), (16, 21, 13), 4, -1.6),
                                ((22, 17, 5), (14.6, 15.6, 13.6), 4.2, -2.6), ((17, 18, 4), (6, 17.4, 13), 1.6, -1))[i]
        return replace(pose, main_hand=main, off_hand=off, lean=lean, bob=bob, yaw=34, main_elbow=(.6, -.8, -.4))
    wave = (0, .6, 1, .6)[i % 4] if clip != "walk" else 1.2 * np.sin(i / 6 * 2 * np.pi)
    low = 0 if clip == "idle" else 3.4
    return replace(pose, lean=pose.lean + 2.0, bob=pose.bob - 1.2, main_hand=(17.6, 15.4 + low + wave, 4), off_hand=(5.4, 14.4 + low - wave, 13.6),
                   main_elbow=(.5, -1, -.3), off_elbow=(-.8, -1, .1))


# ---------- what the miners wear ----------

def _dust(p, x, y):
    return -.30 * (np.sin(p[..., 0] * .7 + 1.3 * np.sin(p[..., 1] * .5)) * np.sin(p[..., 1] * .8 + 2) > .52)


def work_clothes(shape, ramp, sleeves=None):
    """A torn shirt black with coal under a short leather apron, a rope for a belt."""
    bob = shape.pose.bob
    rags = lambda p: 8.0 + 1.3 * np.sin(p[..., 0] * 1.5 + 1) + .7 * np.sin(p[..., 0] * 3.3) - p[..., 1]
    suit = Suit(shape, ramp, hem=6.6, legs="trousers", rags=rags, texture=_dust, forearm=sleeves, wrist=.4)
    suit.add("leather_old", both(grow(suit.skirt(5.4), 1.0), lambda p: np.abs(p[..., 0]) - 6.4, below(suit.belt), in_front, lambda p: 6.4 + 1.1 * np.sin(p[..., 0] * 1.1) - p[..., 1]), texture=_dust)
    suit.girdle("cord", 1.0, texture=lambda p, x, y: np.where((x + y) % 3 == 0, -.4, -.16))
    return suit


def tag(shape):
    """The brass tag with his number on a cord."""
    bob, lean = shape.pose.bob, shape.pose.lean
    cord = both(shape.trunk(1.9), lambda p: np.abs(np.abs(p[..., 0] - lean * .8) - (p[..., 1] - 19.4 - bob) * .62) - .55, in_front, band(19.6 + bob, 27 + bob))
    plate = ellipsoid((lean * .7, 19.0 + bob, 7.4), (1.9, 2.2, .9))
    return shape.settle([Part("cord", shape.on_body(cord), "Armor", bias=-.24, is_lined=False), Part("brass", shape.on_body(plate), "Armor", bias=.12)])


def candle(shape, at, is_lit=False):
    """A stub of a candle stuck on a helmet with clay."""
    x, y, z = at
    parts = [Part("wool", shape.on_head(ellipsoid((x, y, z), (2.2, 1.2, 2.2))), "Helmet"), Part("linen", shape.on_head(capsule((x, y, z), (x, y + 3.4, z), 1.15)), "Helmet", bias=.1)]
    if is_lit:
        parts.append(Part("flame", shape.on_head(capsule((x, y + 5.6, z), (x + .2, y + 8.4, z), 1.5, .5)), "Helmet", bias=.5, is_lined=False, keeps_lone_pixels=True))
    return shape.settle(parts)


def felt_helmet(shape, metal="leather_black"):
    """A miner's hard round hat with a narrow brim, a candle stub on its front."""
    dome, tilt = ellipsoid((0, 2.6, 0), (11.2, 10.8, 11.2)), rotation(pitch=-8, roll=5)
    on_head = lambda part: shape.on_head(placed(part, axes=tilt))
    dents = lambda p, x, y: -.14 * (np.sin(p[..., 0] * .8 + 2) * np.sin(p[..., 1] * .9) > .4)
    return shape.settle([Part(metal, on_head(both(dome, above(4.6))), "Helmet", texture=dents, bias=.05),
                         Part(metal, on_head(lathe([(3.6, 13.6, 13.6), (5.2, 13.0, 13.0), (5.8, 11.0, 11.0)])), "Helmet", bias=-.02)]) + candle(shape, (1.0, 11.0, 7.4))


def patchy_hair(shape):
    """What is left of it, in strands."""
    strands = [chain([(x * .7, 10.0, 1), (x, 5.6, 5.0 - abs(x) * .3), (x * 1.06, low, 5.4 - abs(x) * .3)], [1.9, 1.5, .5]) for x, low in ((-9.0, -4.6), (-6.6, 1.8), (8.6, -2.4), (9.6, -5.0))]
    back = both(ellipsoid((0, 1.4, -1.2), (10.4, 10.2, 10.4)), lambda p: p[..., 2] + 1.0 + .8 * np.sin(p[..., 1] * 1.7), above(-5))
    return shape.settle([Part("hair_ash", shape.on_head(melt(.6, back, *strands)), "Hair", texture=garments._locks(shape, 7, .2))])


def bandage(shape):
    """Dirty linen round the brow and one eye."""
    head, tilt = ellipsoid((0, 1.2, 0), (10.4, 10.4, 10.4)), rotation(roll=-14)
    wrap = both(head, placed(band(1.2, 6.8), axes=tilt))
    blood = lambda p, x, y: -.22 * (np.sin(shape.in_head(p)[..., 1] * 2.2 - shape.in_head(p)[..., 0] * .5) > .5)
    return shape.settle([Part("linen", shape.on_head(wrap), "Helmet", texture=blood, bias=-.14)])


def pickaxe(shape, side, haft=17.0, size=1.0):
    """Its two points curve back to the hand."""
    top = haft - 2.2
    points = [chain([(way * 1.4, top, 0), (way * 5.0 * size, top - .5, 0), (way * 9.2 * size, top - 3.4 * size, 0)], [1.5, 1.3, .45]) for way in (-1, 1)]
    return weapons._held(shape, side, [("wood", capsule((0, -6.4, 0), (0, haft, 0), 1.15), -.06, True), ("iron", melt(.5, *points), .04, True),
                                       ("rusty", box((0, top, 0), (1.9, 1.9, 1.5)), .06, True)])


def shovel(shape, side):
    blade = lambda p: np.maximum.reduce([np.abs(p[..., 0]) - 3.5 + .9 * np.clip((p[..., 1] - 19) / 4, 0, 1) ** 2 * 3, np.abs(p[..., 2] + .05 * p[..., 0] ** 2) - .7, 13.4 - p[..., 1], p[..., 1] - 22.4])
    return weapons._held(shape, side, [("wood", capsule((0, -6.4, 0), (0, 14.6, 0), 1.15), -.06, True), ("rusty", blade, .10, True), ("iron", capsule((0, 12.4, 0), (0, 16, 0), 1.5, .8), 0, False)])


def mallet(shape, side):
    return weapons._held(shape, side, [("wood", capsule((0, -5, 0), (0, 14, 0), 1.15), -.06, True), ("iron", box((0, 14.4, 0), (4.6, 2.5, 2.4)), .02, True)])


def _boots(shape):
    return bandits._dyed(garments.cloth_boots(shape), "leather_black")


def _with_pick(shape):
    return [*work_clothes(shape, "sodden").done(), *_boots(shape), *tag(shape), *bandits._dyed(garments.beard_full(shape), "hair_ash"), *felt_helmet(shape), *pickaxe(shape, FAR_SIDE)]


def _with_shovel(shape):
    return [*work_clothes(shape, "wool", sleeves="wool").done(), *_boots(shape), *tag(shape), *patchy_hair(shape), *shovel(shape, FAR_SIDE)]


def _bandaged(shape):
    return [*bandits.shirt_and_vest(shape, "soot", "leather_old"), *_boots(shape), *tag(shape), *patchy_hair(shape), *bandage(shape), *mallet(shape, FAR_SIDE)]


# ---------- what hangs on the drowned ----------

def moss(shape, *roots, ramp="moss_black"):
    """Strands down from points of the turned body: ((x, y, z), length)."""
    bob, lean = shape.pose.bob, shape.pose.lean
    strands = [chain([(x + lean, y + bob, z), (x + lean + .5, y + bob - long * .5, z + .9), (x + lean - .4, y + bob - long, z + .5)], [1.8, 1.35, .45]) for (x, y, z), long in roots]
    return shape.settle([Part(ramp, shape.on_body(melt(.9, *strands)), "Armor", texture=lambda p, x, y: .20 * np.sin(p[..., 0] * 2.6 + p[..., 1] * .6))])


def head_weed(shape, *roots, ramp="weed"):
    strands = [chain([(x * .72, 10.0, z * .6), (x, 4.0, z), (x * 1.03, low, z * 1.02)], [2.0, 1.5, .55]) for x, z, low in roots]
    cap = both(ellipsoid((0, 1.6, -.4), (10.6, 10.8, 10.6)), lambda p: 5.8 + 1.5 * np.sin(p[..., 0] * .9) + (p[..., 2] < 0) * -9 - p[..., 1])
    return shape.settle([Part(ramp, shape.on_head(melt(.9, cap, *strands)), "Helmet", texture=garments._locks(shape, 8, .22))])


def _drowned(shape):
    """A fisherman: a torn wet shirt, weed for hair, black moss over his shoulders."""
    suit = bandits._ragged_suit(shape, "sodden")
    suit.girdle("cord", 1.0, texture=lambda p, x, y: np.where((x + y) % 3 == 0, -.4, -.2))
    return [*suit.done(), *bandits._dyed(garments.cloth_boots(shape), "leather_black"),
            *moss(shape, ((-9.0, 27, 3), 12), ((-5.8, 27.4, 6.4), 9), ((-2.4, 26.6, 7.8), 14), ((1.0, 26.6, 7.8), 8), ((4.4, 27, 7.4), 12), ((7.6, 27.0, 5), 8), ((10, 26.6, 1), 10)),
            *moss(shape, ((-5.6, 15, 7.2), 8), ((-2.6, 15, 7.6), 5), ((4.6, 15, 7.0), 7)),
            *head_weed(shape, (-9.6, 4.0, -11), (-7.4, 7.4, -3.5), (-4.0, 9.4, 3.2), (8.6, 5.8, -4), (10.0, 1, -10), (4.6, 9.4, 2.8))]


def _drowned_woman(shape):
    """Long wet hair over half of her face, a dress in rags."""
    rags = lambda p: 4.8 + 1.5 * np.sin(p[..., 0] * 1.3 + .6) + .8 * np.sin(p[..., 0] * 3.1) - p[..., 1]
    suit = Suit(shape, "undyed_dark_madder_wet", hem=3.0, legs=None, rags=rags, forearm="undyed_dark_madder_wet", wrist=.45, texture=_dust)
    suit.girdle("moss_black", 1.1)
    wet = bandits._dyed(garments.hair_long(shape), "moss_black")
    over_eye = chain([(2.0, 11, 5), (5.2, 4.0, 9.4), (5.8, -4, 9.2), (4.6, -11, 8.0)], [2.2, 2.0, 1.7, .6])
    return [*suit.done(), *wet, *shape.settle([Part("moss_black", shape.on_head(over_eye), "Hair", texture=garments._locks(shape, 7, .2))]),
            *moss(shape, ((-7.4, 26, 3), 9), ((6.4, 26, 3.4), 12), ((-1, 14.4, 7.0), 8), ((3.4, 14.4, 6.6), 6))]


RAMPS["undyed_dark_madder_wet"] = ramp("1c1214", "332226", "4e363a", "6b4e4e", "886866", "a58682")

LOOKS = {"zombie_miner": Look("one_handed", "dead_skin", _with_pick, pose=shamble, face=MINER_FACE),
         "zombie_miner_shovel": Look("one_handed", "dead_skin", _with_shovel, pose=shamble, face=MINER_FACE),
         "zombie_miner_bandaged": Look("one_handed", "dead_skin", _bandaged, pose=shamble, face=MINER_FACE),
         "drowned": Look("one_handed", "drowned_skin", _drowned, pose=grope, face=DROWNED_FACE),
         "drowned_woman": Look("one_handed", "drowned_skin", _drowned_woman, "female", grope, DROWNED_FACE)}


# ---------- the foreman ----------

FOREMAN_SIZE = 1.34
FOREMAN_CLIPS = {"idle": 4, "ready": 4, "walk": 6, "attack": 5, "cast": 6, "shout": 5, "die": 4}


def _foreman_pose(clip, i):
    """The hammer in one hand over the shoulder as he walks, both hands on it for the blow; the near hand rings the bell."""
    carried = dict(main_hand=(15.6, 14.6, 3), main_way=(24, -4), grip=None)
    if clip == "attack":
        return replace(motions.pose("two_handed", "attack", i), bob=motions.pose("two_handed", "attack", i).bob - .6)
    if clip == "cast":      # the hammer up and down on the ground before him: the rock overhead breaks
        pose = motions._TWO_OVERHEAD[(0, 1, 2, 3, 4, 6)[i]]
        return replace(pose, main_hand=(pose.main_hand[0], min(pose.main_hand[1], 38), pose.main_hand[2]))
    if clip == "shout":
        hand, way = (((-13, 19, 9), (-30, 8)), ((-18, 29, 5), (-52, 0)), ((-15, 32, 6), (4, 0)), ((-18, 31, 5), (-48, 0)), ((-13, 20, 9), (-24, 6)))[i]
        return motions.Pose(off_hand=hand, off_way=way, lean=(-.4, -1, -1, -1, 0)[i], bob=(-1, .4, .4, .4, -.6)[i], off_elbow=(-1, -.2, -.1), **carried)
    if clip == "die":
        return motions.pose("two_handed", "die", i)
    pose = motions.pose("two_handed", clip, i)
    if clip == "idle":      # the hammer's head rests on the ground
        carried = dict(main_hand=(15.4, 16.6, 3), main_way=(141, 8), grip=None)
    return replace(pose, lean=pose.lean + 1.0, off_hand=(-9, 15, 9), **carried)


def _bell(shape, held):
    """A bronze hand bell: on his belt, or in the near hand as he rings it."""
    body = lathe([(-7.4, 4.2, 4.2), (-6.0, 3.5, 3.5), (-3.4, 2.7, 2.7), (-1.4, 2.0, 2.0), (-.6, .8, .8)])
    parts = [("brass", body, .06, True), ("brass", lathe([(-8.0, 4.6, 4.6), (-7.0, 4.4, 4.4)]), .14, True), ("wood", capsule((0, -.4, 0), (0, 4.0, 0), 1.1), 0, True), ("iron", ellipsoid((0, -8.4, 0), (1.3, 1.3, 1.3)), 0, True)]
    if held:
        return weapons._held(shape, NEAR, [(material, placed(part, (0, 3.0, 0), rotation(roll=180)), bias, lined) for material, part, bias, lined in parts])
    bob = shape.pose.bob
    return shape.settle([Part(material, shape.on_body(placed(part, (-7.4, 13.4 + bob * .7, 5.8))), "Armor", bias) for material, part, bias, _ in parts])


def _sledge(shape):
    size, reach = 1.0, 21
    return weapons._held(shape, FAR_SIDE, [("wood", capsule((0, -11, 0), (0, reach + 1.8, 0), 1.3), -.04, True), ("iron", box((0, reach - 1.6, 0), (7.0, 3.5, 3.3)), .0, True),
                                           ("rusty", box((-6.4, reach - 1.6, 0), (1.0, 3.9, 3.7)), .06, False), ("rusty", box((6.4, reach - 1.6, 0), (1.0, 3.9, 3.7)), .06, False),
                                           ("leather_dark", capsule((0, -8.6, 0), (0, -2, 0), 1.6), 0, False)])


def _foreman_parts(shape, clip):
    bob, lean = shape.pose.bob, shape.pose.lean
    suit = Suit(shape, "soot", hem=5.4, legs="trousers", texture=_dust, forearm="soot", wrist=.45, rags=lambda p: 6.4 + 1.2 * np.sin(p[..., 0] * 1.2) - p[..., 1])
    apron = both(grow(suit.skirt(4.6), 1.2), lambda p: np.abs(p[..., 0]) - 7.0, below(suit.belt + .6), in_front, lambda p: 4.6 + .9 * np.sin(p[..., 0] * 1.1) - p[..., 1])
    suit.add("leather_old", apron, texture=_dust)
    suit.add("leather_old", suit.over_torso(1.9, rib(lean * .6, 6.0), band(suit.belt - 1, 25.0 + bob), in_front), texture=_dust, bias=.03)
    suit.caps("iron", (5.4, 4.8, 5.4), 26, -4.8, bias=-.02)
    suit.girdle("leather_dark", 1.5)
    suit.add("brass", box((lean * .2, suit.belt, 6.9), (2.0, 1.9, 1.0)), bias=.06)
    links = lambda p, x, y: np.where((x + y) % 3 == 0, -.4, .06)
    chain_over = lambda p: np.abs((p[..., 1] - 20.6 - bob) - (p[..., 0] - lean) * .85) - 1.15
    suit.add("iron", suit.over_torso(2.9, chain_over, above(15.6 + bob)), texture=links)
    beard = melt(1.0, ellipsoid((0, -8.2, 5.6), (7.4, 5.0, 5.0)), garments._MUSTACHE, *garments._WHISKERS, capsule((-2.4, -9, 6), (-3.0, -18.6, 8.4), 4.0, 1.4), capsule((2.6, -9, 6), (3.6, -17.0, 8.4), 4.0, 1.2))
    dome = ellipsoid((0, 2.4, 0), (11.6, 11.6, 11.6))
    rivets = lambda p, x, y: .3 * (x % 4 == 0)
    helm = [Part("iron", shape.on_head(both(dome, above(3.4))), "Helmet", bias=-.06, texture=_dust), Part("rusty", shape.on_head(both(grow(dome, .9), band(2.0, 5.0))), "Helmet", texture=rivets, bias=.02),
            Part("iron", shape.on_head(both(grow(dome, .9), rib(0, 1.2), above(5.0))), "Helmet", bias=.10, is_lined=False),
            Part("iron", shape.on_head(box((-1.4, .8, 12.0), (1.1, 3.6, .9))), "Helmet", bias=.08)]
    lights = [part for x, y, z in ((-7.4, 8.4, 6.0), (.6, 12.8, 5.0), (7.6, 8.6, 5.0)) for part in candle(shape, (x, y, z), is_lit=clip != "die")]
    return [*figure.bare(shape, "dead_skin"), *suit.done(), *bandits._dyed(garments.cloth_gloves(shape), "leather_black"), *_boots(shape),
            *shape.settle([Part("hair_ash", shape.on_head(beard), "Beard", texture=garments._locks(shape, 7, .16), bias=.02)]), *shape.settle(helm), *lights,
            *_bell(shape, clip == "shout"), *_sledge(shape)]


def _foreman(clip, i):
    shape = figure.Figure(_foreman_pose(clip, i))
    parts = [_grown(part, FOREMAN_SIZE) for part in _foreman_parts(shape, clip)]

    def eyes(color, owner):
        """Two embers in the shadow under his helmet."""
        if shape.pose.fall:
            return
        for x, wide in ((-3.9, 3), (3.9, 2)):
            column, row = project((shape.head_center + shape.head @ vec(x - .6, -.9, 9.4)) * FOREMAN_SIZE)
            for dy, line in enumerate(("K" * (wide + 2), "K" + "Oo" + "K" * (wide - 1), "K" * (wide + 1))):
                for dx, letter in enumerate(line):
                    if 0 <= row + dy < HEIGHT and 0 <= column + dx < WIDTH and owner[row + dy, column + dx] >= 0:
                        color[row + dy, column + dx, :3] = {"K": (18, 14, 14), "O": (255, 222, 120), "o": (240, 120, 40)}[letter]
    return render(parts, eyes).color


def draw(name, clip, i):
    """One frame on the whole canvas, as RGBA pixels."""
    return _foreman(clip, i) if name == "foreman" else LOOKS[name].drawn(clip, i)
