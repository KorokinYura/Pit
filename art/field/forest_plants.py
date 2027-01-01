"""The old forest's trees and plants, in the field set's manner: thin dark wood with a fine grain, one crown lit as a whole, an oval
shadow. ../village/forest_art.py writes them, each on a canvas with the field's foot (field_art.FOOT).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import numpy as np  # noqa: E402
import field_art  # noqa: E402
from field_art import limb, prop_canvas  # noqa: E402
from gen import BARK, LEAF, crown, hexc, outline_soft, pick, ramp, shadow, trunk  # noqa: E402


def dulled(pal, red, green, blue):
    """The field's tones in the forest's dimmer light."""
    return np.clip(np.array(pal, np.float32) * (red, green, blue), 0, 255)


OAK = dulled(LEAF, .80, .86, .84)
BEECH = dulled(field_art.BIRCH_LEAF, .74, .82, .84)
BIRCH = dulled(field_art.BIRCH_LEAF, .88, .86, .80)
ROWAN = dulled(LEAF, .74, .92, .84)
SPRUCE = dulled(field_art.PINE, .92, .95, .90)
GRAY_BARK = ramp("#211f1b", "#302d27", "#413e36", "#534f45", "#656055", "#777164")
DEAD_BARK = ramp("#1f1b16", "#2f2922", "#423a30", "#554c40", "#695f50", "#7d7261")
TRUNK_MOSS = ramp("#26321a", "#34431f", "#445628", "#566a32")
ROWAN_BERRY = ramp("#4f150f", "#7d2416", "#a33a22", "#c05a38")
DOCK = ramp("#14210f", "#1e3016", "#2b421d", "#3b5626", "#4e6c31", "#64843f", "#7f9d53", "#9db56d")
NETTLE = ramp("#10200f", "#193018", "#254221", "#33562b", "#456c38", "#5b8448", "#76a05d")
BRAMBLE = ramp("#171d10", "#232d17", "#323f1f", "#435328", "#576933", "#6f8242", "#8a9c55")
SEDGE = ramp("#1a2312", "#293519", "#3b4a22", "#50602c", "#687838", "#839248", "#a0ab5e")
FERN = ramp("#16240f", "#203315", "#2c441c", "#3a5724", "#4b6d2e", "#60863b", "#7a9f4c")
RUST = ramp("#231a0e", "#382815", "#4e381c", "#654925", "#7c5d31", "#927341", "#a98b55")
BLUEBERRY = ramp("#131f12", "#1d2e19", "#294022", "#37542d", "#486939", "#5d8148", "#78995c")
FOXGLOVE = ramp("#4a2050", "#6c3272", "#8f4a92", "#b26bb0", "#d09acb")


def tone(pal, share):
    return pick(pal, float(np.clip(share, 0, 1)))


# ---------------- trees ----------------

def bole(cv, rng, cx, by, top, width, top_width, pal=BARK, bend=0.0, flare=.55, roots=5, moss=0.0, grain=.06):
    """A trunk thicker than the field's and bent, which widens at the foot into short roots; gives its middle at a row."""
    tall, phase = by - top, rng.uniform(0, 6)

    def middle(y):
        up = (by - y) / tall
        return cx + bend * up ** 2 + 1.4 * math.sin(up * 3 + phase)
    for k in range(roots):
        side = -1 + 2 * k / max(1, roots - 1)
        reach, x0 = int(width * rng.uniform(.45, .7)), middle(by) + side * width * .42
        for i in range(reach):
            t = i / reach
            half = max(.6, width * .13 * (1 - t))
            for d in np.arange(-half, half + .1, 1):
                cv.put(x0 + side * i * .95, by - 4 + i * (.55 - .4 * abs(side)) + 2 * t + d,
                       tone(pal, .52 - .3 * (side > 0) - .3 * (d > 0) + rng.normal(0, .05)))
    for y in range(int(top), int(by) + 2):
        t = (by - y) / tall
        w = width + (top_width - width) * t + width * flare * max(0, 1 - (by - y) / (width * 1.1)) ** 2
        x0 = middle(y) - w / 2
        for x in range(math.floor(x0), math.ceil(x0 + w)):
            u = (x - x0) / max(1, w)
            light = .85 - .75 * u + rng.normal(0, grain)
            if (x * 7 + y // 3 * 13) % 9 == 0:
                light -= .22 if grain > .05 else .08
            cv.put(x, y, tone(pal, light))
            if moss and u < .62 and rng.random() < moss * (1 - (by - y) / (tall * .5)):
                cv.put(x, y, tone(TRUNK_MOSS, .8 - .9 * u + rng.normal(0, .12)))
    return middle


def arm(cv, rng, x, y, way, reach, width, pal=BARK):
    limb(cv, rng, x, y, way, reach, width, pal, 0, [])


def ivy(cv, rng, middle, by, up, half):
    """Leaves that climb the trunk, fewer toward `up`."""
    for y in np.arange(0, up, 1.5):
        for _ in range(3):
            at = middle(by - y)
            x = at + half * .5 * math.sin(y * .06) + rng.normal(0, half * .5 * (1 - .5 * y / up))
            row, column = int(by - y), int(round(x))
            if not (0 < column < cv.w - 1 and cv.a[row, column] >= 1):
                continue
            light = .75 * (.62 - .035 * (x - at) + rng.normal(0, .12))
            for dx, dy, darker in ((0, 0, .15), (1, 0, 0), (0, 1, -.2), (1, 1, -.4)):
                cv.put(column + dx, row + dy, tone(OAK, light + darker))


def old_oak(seed, size=1.0, has_ivy=False, is_hollow=False):
    """Thicker than the field's oak, its crown wide and low, two or three limbs in sight."""
    rng, s = np.random.default_rng(seed), size
    cv, cx, by = prop_canvas(int(212 * s), int(256 * s))
    shadow(cv, cx + 10, by - 1, 62 * s, 14 * s)
    middle = bole(cv, rng, cx, by, by - 104 * s, 25 * s, 15 * s, bend=rng.uniform(-7, 7), moss=.5)
    x, y = middle(by - 74 * s), by - 74 * s
    for way, reach in ((math.pi - .95, 46), (.98, 46), (math.pi / 2 + .3, 40)):
        arm(cv, rng, x, y, way, reach * s, 8 * s)
    if is_hollow:
        for dy in range(-7, 8):
            for dx in range(-4, 5):
                if (dx / 3.6) ** 2 + (dy / 6.5) ** 2 < 1:
                    cv.put(middle(by - 46 * s) - 1 + dx, by - 46 * s + dy, hexc("#14100c"))
    if has_ivy:
        ivy(cv, rng, middle, by, 84 * s, 11 * s)
    crown(cv, rng, cx, by - 152 * s, 88 * s, 66 * s, lobes=30, pal=OAK)
    outline_soft(cv)
    return cv


def beech(seed, size=1.0):
    """A tall smooth gray trunk, a high light crown."""
    rng, s = np.random.default_rng(seed), size
    cv, cx, by = prop_canvas(int(160 * s), int(276 * s))
    shadow(cv, cx + 8, by - 1, 46 * s, 11 * s)
    middle = bole(cv, rng, cx, by, by - 126 * s, 15 * s, 9 * s, pal=GRAY_BARK, bend=rng.uniform(-5, 5), flare=.45, roots=4, moss=.25, grain=.035)
    for lean in (.5, -.5):
        arm(cv, rng, middle(by - 98 * s), by - 98 * s, math.pi / 2 + lean, 36 * s, 5 * s, GRAY_BARK)
    crown(cv, rng, cx, by - 176 * s, 64 * s, 78 * s, lobes=26, pal=BEECH)
    outline_soft(cv)
    return cv


def spruce(seed, height=262, reach=42, tiers=10, foot=20):
    """Darker than the field's pine, its branches almost down to the ground."""
    return field_art.pine(seed, (reach * 2 + 28, height), tiers, (8, reach), foot, 9 if height > 180 else 6, pal=SPRUCE)


def old_birch(seed, size=1.0):
    """Taller than the field's, its bark duller."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(128, int(236 * size))
    shadow(cv, cx + 6, by - 1, 34, 9)
    lean = rng.uniform(-8, 8)
    trunk(cv, rng, cx, by, by - 106 * size, 9, 5, birch=True)
    is_bark = cv.a >= 1
    cv.rgb[is_bark] = cv.rgb[is_bark] * (.72, .71, .66)
    crown(cv, rng, cx + 1 + lean * .5, by - 146 * size, 42, 68 * size, lobes=15, pal=BIRCH, density=.8)
    outline_soft(cv)
    return cv


def rowan(seed):
    """Two thin stems under a small crown with bunches of red berries."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(108, 156)
    shadow(cv, cx + 5, by - 1, 27, 7)
    for dx, lean in ((-2, .2), (2, -.18)):
        arm(cv, rng, cx + dx, by, math.pi / 2 + lean, 66, 6, GRAY_BARK)
    crown(cv, rng, cx, by - 88, 40, 36, lobes=14, pal=ROWAN)
    for _ in range(13):
        way, far = rng.uniform(0, 6.3), rng.uniform(.1, .8)
        x, y = cx + math.cos(way) * far * 38, by - 86 + math.sin(way) * far * 32
        if min(cv.a[int(y + 4), int(x)], cv.a[int(y - 4), int(x - 5)], cv.a[int(y), int(x + 5)]) < 1:
            continue
        for _ in range(7):
            dx, dy = rng.normal(0, 1.9), rng.normal(0, 1.3)
            cv.put(x + dx, y + dy, ROWAN_BERRY[int(rng.integers(1, 4))])
            cv.put(x + dx + 1, y + dy + 1, ROWAN_BERRY[0])
    outline_soft(cv)
    return cv


def hazel(seed, pal=BEECH):
    """A tall shrub, leaves almost down to the ground."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(112, 104)
    shadow(cv, cx + 5, by, 38, 9)
    for k in range(5):
        arm(cv, rng, cx - 8 + 4 * k, by, math.pi / 2 + .5 - .25 * k, 30, 3.4)
    crown(cv, rng, cx, by - 42, 48, 32, lobes=15, pal=pal, lift=-.03)
    outline_soft(cv)
    return cv


def snag(seed):
    """What is left of a dead oak: a broken trunk with two stubs of limbs and shelf fungi."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(112, 156)
    shadow(cv, cx + 7, by - 1, 27, 7, alpha=.4)
    top = by - 92
    middle = bole(cv, rng, cx, by, top, 20, 14, pal=DEAD_BARK, bend=rng.uniform(-6, 6), moss=.45)
    for way, reach, width, up, dx in ((math.pi - .75, 26, 6, 58, -4), (.8, 20, 5, 72, 4)):
        arm(cv, rng, middle(by - up) + dx, by - up, way, reach, width, DEAD_BARK)
    for x in range(-7, 8):      # the break: splinters, higher on the left
        for i in range(int(max(0, 9 - .7 * x + 6 * math.sin(x * 2.1 + seed)))):
            cv.put(middle(top) + x, top - i, tone(DEAD_BARK, .78 - .05 * (x + 7) + rng.normal(0, .06)))
    for k in range(3):
        up = 26 + 9 * k
        x = middle(by - up) + (-5 if k % 2 else 1)
        for dx in range(-4, 4):
            cv.put(x + dx, by - up, hexc("#a98a5c"))
            cv.put(x + dx + 1, by - up + 1, hexc("#6d5233"))
    outline_soft(cv)
    return cv


# ---------------- plants ----------------

def leaf(cv, x, y, way, reach, wide, pal, light=.5, droop=0.0, has_rib=True, notch=0):
    """One leaf, lit on its upper side. way: 0 right, pi / 2 up; droop bends its end down; notch: a tooth every so many pixels."""
    along_x, along_y = math.cos(way), -math.sin(way) * .72
    n = math.hypot(along_x, along_y)
    lit_side = .6 if (along_x >= 0) == (abs(along_x) > .2) else -.6
    for i in np.arange(0, reach, .5):
        t = i / reach
        mid_x, mid_y = x + along_x * i, y + along_y * i + droop * reach * t * t
        half = wide * math.sin(min(1, t * 1.15 + .12) * math.pi) ** .75 * (1 - .22 * (notch and int(i) % notch == 0))
        for d in np.arange(-half, half + .1, .5):
            cv.put(mid_x - along_y / n * d, mid_y + along_x / n * d * .7, tone(pal, light + .16 * t + .17 * np.sign(d) * lit_side - .1 * abs(d) / (half + .1)))
        if has_rib and t < .85:
            cv.put(mid_x, mid_y, pick(pal, min(1, light + .33)))


def fern(seed, size=1.0, pal=FERN):
    """A wide fern of bowed fronds; in RUST, bracken."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(88, 64)
    shadow(cv, cx + 3, by, 24 * size, 7 * size, alpha=.35)
    fronds = [(rng.uniform(-.25, .25) + math.pi * (.02 + .96 * k / 10), rng.uniform(24, 34) * size) for k in range(11)]
    for way, reach in sorted(fronds, key=lambda frond: -math.sin(frond[0])):
        own = rng.uniform(-.1, .12)
        for i in np.arange(0, reach, .8):
            t = i / reach
            x = cx + math.cos(way) * i * 1.05
            y = by - 3 - math.sin(way) * i * .78 - 13 * size * math.sin(t * math.pi * .78) + 7 * size * t * t
            wide = 5.2 * size * (1 - t) ** .8 * min(1, t * 6)
            for d in np.arange(-wide, wide + .1, .7):
                if int(i / .8) % 3 == 0 and abs(d) > .8:
                    continue
                cv.put(x + d * abs(math.sin(way)) + abs(d) * .3, y + abs(d) * .55 + d * .35 * math.cos(way),
                       tone(pal, .32 + .45 * t + own - .05 * d * (1 if math.cos(way) > 0 else -1)))
            cv.put(x, y, pick(pal, .25 + .3 * t))
    outline_soft(cv)
    return cv


def burdock(seed, has_stalk=False):
    """A rosette of broad leaves; on a stalk, purple heads."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(96, 84)
    shadow(cv, cx + 3, by, 27, 8, alpha=.35)
    for k in range(9):
        is_near = k == 8
        way = -math.pi / 2 if is_near else math.pi * (.5 + (1 if k % 2 else -1) * (.1 + .52 * ((k + 1) // 2) / 4.5))
        leaf(cv, cx + math.cos(way) * 3, by - 4, way + rng.uniform(-.1, .1), 15 if is_near else rng.uniform(25, 32), rng.uniform(9, 11.5), DOCK,
             light=rng.uniform(.28, .5) + .05 * (k > 4), droop=.42 if abs(math.cos(way)) > .5 else .18)
    if has_stalk:
        for i in range(42):
            x = cx + 1 + 2 * math.sin(i * .05)
            cv.put(x, by - 5 - i, DOCK[3])
            cv.put(x + 1, by - 5 - i, DOCK[1])
        for dx, up in ((2, 48), (-3, 43), (7, 42), (3, 39)):
            for y in range(-2, 3):
                for x in range(-2, 3):
                    if x * x + y * y < 7:
                        cv.put(cx + dx + x, by - up + y, hexc("#8a4a86" if y < 0 else "#4f6a34" if x < 1 else "#33481f"))
    outline_soft(cv)
    return cv


def nettles(seed):
    """Upright stems with pairs of toothed leaves, smaller to the top."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(80, 80)
    shadow(cv, cx + 3, by, 23, 7, alpha=.35)
    stems = [(rng.uniform(-20, 20), rng.uniform(-5, 6), int(rng.integers(26, 45))) for _ in range(11)]
    for dx, dy, tall in sorted(stems, key=lambda stem: stem[1]):
        bend, light, x, y = rng.uniform(-.12, .12), rng.uniform(.3, .5), cx + dx, by + dy
        for i in range(tall):
            cv.put(x + bend * i, y - i, NETTLE[2])
        for i in range(6, tall + 1, 5):
            reach = 9.5 * (1 - .55 * i / tall)
            for way in (.25, math.pi - .25):
                leaf(cv, x + bend * i, y - i, way, reach, reach * .28, NETTLE, light + .25 * i / tall, droop=.35, has_rib=False, notch=3)
        leaf(cv, x + bend * tall, y - tall + 1, math.pi / 2, 4, 1.5, NETTLE, .85, has_rib=False)
    outline_soft(cv)
    return cv


def brambles(seed):
    """Thorny canes that arch over each other, small dark leaves, black and red berries."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(128, 72)
    shadow(cv, cx + 3, by, 44, 9, alpha=.4)
    for k in range(15):
        x0, side = rng.uniform(-24, 24), 1 if k % 2 else -1
        span, tall, y0 = rng.uniform(22, 40), rng.uniform(18, 38), rng.uniform(-6, 5)
        for i in np.arange(0, 1, .012):
            x, y = cx + x0 + side * span * i, by + y0 - tall * 4 * i * (1 - i) * (1 - .15 * i)
            if abs(x - cx) > 54:
                break
            cv.put(x, y, hexc("#6a3d33") if i < .9 else BRAMBLE[4])
            cv.put(x, y + 1, hexc("#3a211d"))
            if rng.random() < .34:
                way = rng.uniform(0, 2 * math.pi)
                for turn in (-.7, 0, .7):
                    leaf(cv, x, y, way + turn, rng.uniform(4, 6.5), 1.9, BRAMBLE, rng.uniform(.3, .7), droop=.2, has_rib=False)
            if rng.random() < .05:
                skin, glint = ("#2a1a33", "#5a4468") if rng.random() < .6 else ("#8e2a24", "#cc5a46")
                for dx, dy in ((0, 0), (1, 0), (0, 1), (1, 1), (2, 1), (1, 2)):
                    cv.put(x + dx, y + 2 + dy, hexc(skin))
                cv.put(x, y + 2, hexc(glint))
    outline_soft(cv)
    return cv


def foxglove(seed):
    """Three tall spikes of purple bells over a rosette of leaves."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(72, 92)
    shadow(cv, cx + 2, by, 18, 6, alpha=.35)
    for way in np.linspace(.1, math.pi - .1, 8):
        leaf(cv, cx, by - 1, way, rng.uniform(13, 18), 3.4, DOCK, rng.uniform(.35, .55), droop=.35)
    for dx, dy, tall in ((-9, -2, 50), (8, -1, 58), (0, 3, 41)):
        bend, x, y = rng.uniform(-.07, .07), cx + dx, by + dy
        for i in range(tall):
            cv.put(x + bend * i, y - i, DOCK[4])
            cv.put(x + bend * i + 1, y - i, DOCK[2])
        bells_from = tall * .38
        for i in range(int(bells_from), tall, 4):
            big = 1 - .75 * (i - bells_from) / (tall - bells_from)
            deep = max(2, round(6 * big))
            for side in (-1, 1):
                for j in range(deep):
                    half = .5 + 1.3 * big * j / deep
                    for d in np.arange(-half, half + .1, 1):
                        cv.put(x + bend * i + side * (1 + j * .75), y - i + j * .8 + d + (side > 0), tone(FOXGLOVE, .72 - .16 * side - .25 * d + .1 * j / deep))
    outline_soft(cv)
    return cv


def lilies(seed):
    """Lilies of the valley: pairs of upright leaves and strings of white bells."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(72, 48)
    for dx, dy in sorted([(rng.uniform(-21, 21), rng.uniform(-7, 7)) for _ in range(11)], key=lambda spot: spot[1]):
        for way in (rng.uniform(.5, 1.2), rng.uniform(1.9, 2.6)):
            leaf(cv, cx + dx, by + dy, way, rng.uniform(11, 16), 2.6, DOCK, rng.uniform(.35, .6), droop=.1)
        if rng.random() >= .65:
            continue
        side = 1 if rng.random() < .5 else -1
        for i in range(14):
            x, y = cx + dx + side * i * i * .035, by + dy - i * 1.1
            cv.put(x, y, DOCK[5])
            if i > 4 and i % 3 == 0:
                for bx, down, color in ((0, 1, "#f0efe2"), (1, 1, "#cfd2c0"), (0, 2, "#dfe0d0"), (1, 2, "#aeb4a0")):
                    cv.put(x + side + bx, y + down, hexc(color))
    outline_soft(cv)
    return cv


def blueberries(seed):
    """A low cushion of bushes with blue berries."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(84, 48)
    shadow(cv, cx + 3, by, 31, 8, alpha=.4)
    for dx, up, r in ((-16, 6, 14), (15, 7, 15), (0, 10, 17)):
        crown(cv, rng, cx + dx, by - up, r, r * .62, lobes=5, pal=BLUEBERRY, lift=.03)
    leaves = np.argwhere(cv.a >= 1)
    for y, x in leaves[rng.integers(len(leaves), size=30)]:
        for dx, dy, color in ((0, 0, "#7f95c4"), (1, 0, "#4a5f96"), (0, 1, "#3a4c80"), (1, 1, "#263358")):
            cv.put(x + dx, y + dy, hexc(color))
    outline_soft(cv)
    return cv


def sedge(seed):
    """A big tuft, its blades bowed over."""
    rng = np.random.default_rng(seed)
    cv, cx, by = prop_canvas(124, 64)
    shadow(cv, cx + 2, by, 17, 6, alpha=.35)
    for k in range(64):
        way, tall, own, x0 = rng.normal(math.pi / 2, .55), int(rng.integers(20, 38)), rng.uniform(-.12, .12), rng.uniform(-6, 6)
        across = math.cos(way)
        for i in range(tall):
            t = i / tall
            x = cx + x0 + across * i * (1 + .5 * t)
            y = by + (k % 5 - 2) * .8 - math.sin(way) * i * .95 + 15 * t ** 2.6 * (abs(across) + .25)
            cv.put(x, y, tone(SEDGE, .12 + .7 * t + own - .1 * (across > .2)))
            if t < .45:
                cv.put(x + 1, y, tone(SEDGE, .05 + .5 * t + own))
    outline_soft(cv)
    return cv


# ---------------- the set ----------------

def trees():
    """What blocks its cell, by name."""
    return {"old_oak_a": old_oak(1), "old_oak_b": old_oak(2, .88, is_hollow=True), "old_oak_c": old_oak(5, 1.06), "old_oak_d": old_oak(7, .8),
            "old_oak_e": old_oak(3, has_ivy=True), "old_oak_f": old_oak(6, 1.05, has_ivy=True),
            "beech_a": beech(3), "beech_b": beech(8, .88), "beech_c": beech(12, 1.05),
            "spruce_a": spruce(2), "spruce_b": spruce(3, 280, 44, 10), "spruce_c": spruce(5, 210, 34, 8, 16), "young_spruce": spruce(6, 120, 22, 6, 10),
            "old_birch_a": old_birch(4), "old_birch_b": old_birch(9, .92), "rowan_a": rowan(6), "rowan_b": rowan(5),
            "hazel_a": hazel(9), "hazel_b": hazel(4, ROWAN), "snag_a": snag(7), "snag_b": snag(3)}


def plants():
    """What one walks through, by name."""
    return {"big_fern_a": fern(1), "big_fern_b": fern(2, .8), "big_fern_c": fern(3, 1.05), "big_fern_d": fern(4, .7),
            "bracken_a": fern(9, .95, RUST), "bracken_b": fern(3, .95, RUST), "burdock_a": burdock(1, has_stalk=True), "burdock_b": burdock(2),
            "nettles_a": nettles(3), "nettles_b": nettles(5), "brambles_a": brambles(4), "brambles_b": brambles(6),
            "foxglove_a": foxglove(5), "foxglove_b": foxglove(8), "lilies_a": lilies(6), "lilies_b": lilies(2),
            "blueberries_a": blueberries(7), "blueberries_b": blueberries(1), "sedge_a": sedge(8), "sedge_b": sedge(3)}
