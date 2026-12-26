"""The person every layer is drawn on: a skeleton posed by motions.Pose, the two bare bodies and their faces.

Each function gives parts (solid.Part) in the space of the picture. Near is the side of the off hand (-1), far that of the
main hand (1), whichever way the body is turned.
"""
import math
from dataclasses import dataclass

import numpy as np

import motions
from solid import RAMPS, Part, both, box, capsule, above, ellipsoid, grow, lathe, melt, placed, project, ramp, rotation, snapped, vec

NEAR, FAR_SIDE = -1, 1
SIDES = (NEAR, FAR_SIDE)
WIDTHS = {"male": 7.7, "female": 6.6}     # the shoulders; gear is drawn on the male skeleton and covers both
SKULLS = {"male": (9.6, 9.8, 9.8), "female": (9.1, 9.5, 9.4)}

# The bare body is drawn in the neutral skin and multiplied by a tone in the game, so the tones are the lightest skin.
SKIN_TONES = {"skin_light": (232, 200, 170), "skin_fair": (214, 180, 142), "skin_tan": (188, 142, 104), "skin_dark": (156, 114, 86)}
_LIGHTEST = RAMPS["skin"][-1]
RAMPS["skin_neutral"] = (RAMPS["skin"] / _LIGHTEST * 255).clip(0, 255)
RAMPS["underwear"] = (ramp("3a3432", "5a524c", "7e7468", "a09684", "bab09a", "d2c8b0") / _LIGHTEST * 255).clip(0, 255)


def _way(roll, tip):
    roll, tip = math.radians(roll), math.radians(tip)
    return vec(math.sin(roll) * math.cos(tip), math.cos(roll) * math.cos(tip), math.sin(tip))


@dataclass
class Figure:
    """Where the joints are. Points of the turned body are given in its own space and placed with `body`."""
    pose: motions.Pose
    kind: str = "male"

    def __post_init__(self):
        pose = self.pose
        self.body, self.head = rotation(pose.yaw), rotation(motions.HEAD_YAW, 4)
        self.head_center = snapped(vec(*self.raised((.6, 37.6, 1.4), 1.3)))
        self.main_way, self.off_way = _way(*pose.main_way), _way(*pose.off_way)
        lift = vec(pose.lean, pose.bob, 0)
        main = vec(*pose.main_hand) + lift
        off = vec(*pose.off_hand) + lift if pose.grip is None else main - self.main_way * pose.grip
        self.hand = {FAR_SIDE: main, NEAR: off}
        self.hip = {side: (side * 3.4, 12.6 + pose.bob * .6, 0) for side in SIDES}
        self.knee = {NEAR: pose.near_knee, FAR_SIDE: pose.far_knee}
        self.foot = {NEAR: pose.near_foot, FAR_SIDE: pose.far_foot}
        self.shoulder = {side: self.body @ vec(*self.shoulder_in_body(side)) for side in SIDES}
        self.elbow = {side: self._elbow(side, aim) for side, aim in ((NEAR, pose.off_elbow), (FAR_SIDE, pose.main_elbow))}

    def raised(self, point, share=1.0):
        """A point of the upright body moved by the pose's lean and bob."""
        return point[0] + self.pose.lean * share, point[1] + self.pose.bob, point[2]

    def shoulder_in_body(self, side):
        return self.raised((side * WIDTHS[self.kind], 25.2, 0))

    def _elbow(self, side, aim):
        shoulder, hand = self.shoulder[side], self.hand[side]
        reach = np.linalg.norm(hand - shoulder)
        along = (hand - shoulder) / reach
        half = max(7.4, reach / 2 + .05)
        aim = vec(*aim)
        aim = aim - along * (aim @ along)
        return (shoulder + hand) / 2 + aim / np.linalg.norm(aim) * math.sqrt(max(half * half - reach * reach / 4, 0))

    def on_body(self, shape):
        return placed(shape, axes=self.body)

    def on_head(self, shape):
        return placed(shape, self.head_center, self.head)

    def in_head(self, points):
        return (points - self.head_center) @ self.head

    def shin(self, side):
        return tuple(vec(*self.knee[side]) * .45 + vec(*self.foot[side]) * .55)

    def toe(self, side):
        x, y, z = self.foot[side]
        return x + side * .6, y - .2, z + 3.6

    def sole(self, side):
        return lambda p, low=self.foot[side][1] - 1.7: low - p[..., 1]

    def torso(self, by=0.0):
        """The trunk's outline, grown by a garment's thickness."""
        pose, is_slim = self.pose, self.kind == "female"
        waist = 4.8 if is_slim else 6.0
        rows = [(11, 6.4, 4.6, 0, 0), (15, waist + .2, 4.4, pose.lean * .2, 0), (19, waist + .5, 4.6, pose.lean * .5, .2),
                (23, 6.3 if is_slim else 7.4, 5.0, pose.lean * .8, .3), (26, 5.8 if is_slim else 6.8, 4.2, pose.lean, 0), (28, 3.6, 3.0, pose.lean, 0)]
        return [(y + pose.bob * (.6 if y < 16 else 1), rx + by, rz + by, cx, cz) for y, rx, rz, cx, cz in rows]

    def trunk(self, by=0.0, folds=None):
        """The torso with its chest and belly, grown like torso()."""
        bob, is_slim = self.pose.bob, self.kind == "female"
        chest = [ellipsoid(self.raised((side * 3.2, 22.4, 3.2), .8), (3.0, 2.6, 2.4) if is_slim else (3.4, 2.5, 2.2)) for side in SIDES]
        front = melt(1.6, *chest, ellipsoid((0, 16.6 + bob, 2.0), (4.4, 3.6, 3.4)))
        return melt(1.6, lathe(self.torso(by), folds), grow(front, by))

    def settle(self, parts):
        """The parts of a figure that is turned around or falls, carried along as one piece."""
        origin, axes = self.whole()
        return parts if axes is None else [part.moved(origin, axes) for part in parts]

    def shows_back(self):
        """Whether the turned body has its back to the viewer."""
        origin, axes = self.whole()
        facing = self.body if axes is None else axes @ self.body
        return facing[2, 2] < 0

    def whole(self):
        pose = self.pose
        if not pose.turn and not pose.fall:
            return vec(0, 0, 0), None
        tipped = math.radians(86 * pose.fall)
        return vec(25 * math.sin(tipped), 9.4 * math.sin(tipped), 0), rotation(roll=86 * pose.fall) @ rotation(pose.turn)


def skull(kind):
    is_slim = kind == "female"
    jaw = ellipsoid((0, -5.6, 2.6), (5.4, 4.5, 5.6)) if is_slim else ellipsoid((0, -5.8, 2.4), (6.9, 4.6, 6.4))
    shape = melt(1.8, ellipsoid((0, 1.4, 0), SKULLS[kind]), jaw)
    if is_slim:
        return melt(.5, shape, capsule((0, -.2, 9.4), (0, -3.2, 10.2), .8, 1.1))
    shape = melt(.5, shape, capsule((0, -.2, 9.4), (0, -3.2, 10.8), .8, 1.7))
    return melt(1.0, shape, capsule((-4.6, 2.4, 8.4), (4.6, 2.4, 8.4), 1.3))


def bare(figure):
    """The bare body in its underwear."""
    skin, bob, is_slim = "skin_neutral", figure.pose.bob, figure.kind == "female"
    parts = []
    for side in SIDES:
        hip, knee, foot = figure.hip[side], figure.knee[side], figure.foot[side]
        parts.append(Part(skin, figure.on_body(melt(.8, capsule(hip, knee, 3.5, 3.0), capsule(knee, foot, 3.0, 2.4))), bias=-.04))
        ankle = melt(.7, capsule(figure.shin(side), foot, 2.4, 2.7), capsule(foot, figure.toe(side), 2.7, 2.5))
        parts.append(Part(skin, figure.on_body(both(ankle, figure.sole(side)))))
    parts.append(Part(skin, figure.on_body(figure.trunk())))
    parts.append(Part("underwear", figure.on_body(lathe([(9.4, 6.2, 5.4), (13.6 + bob * .6, 6.6, 5.2)]))))
    if is_slim:
        parts.append(Part("underwear", figure.on_body(both(figure.trunk(.5), above(20.2 + bob), lambda p: p[..., 1] - 24.4 - bob))))
    radius = 2.7 if is_slim else 3.0
    for side in SIDES:
        shoulder, elbow, hand = figure.shoulder[side], figure.elbow[side], figure.hand[side]
        parts.append(Part(skin, capsule(elbow, hand, radius * .9, radius * .72)))
        parts.append(Part(skin, melt(.8, capsule(shoulder, elbow, radius, radius * .9), ellipsoid(shoulder, (radius + .5,) * 3))))
        parts.append(Part(skin, ellipsoid(hand, (2.5, 2.7, 2.6)), bias=.05))
    parts.append(Part(skin, capsule(figure.raised((0, 25, .6)), figure.raised((0, 31, .8)), 2.6 if is_slim else 3.2)))
    parts.append(Part(skin, figure.on_head(skull(figure.kind)), bias=.06, texture=lambda p, x, y: 0 * p[..., 0], name="head"))
    for side in SIDES:
        parts.append(Part(skin, figure.on_head(ellipsoid((side * 9.6, -1.0, -.6), (1.4, 2.7, 1.9))), bias=.05))
    return figure.settle(parts)


def face(figure, parts):
    """The painter (solid.render) of the eyes, brows and mouth on the head among the parts, where it is seen."""
    head_part = next(i for i, part in enumerate(parts) if part.name == "head")
    skin, is_slim = RAMPS["skin_neutral"], figure.kind == "female"
    ink, white, brow = vec(22, 14, 22), vec(255, 255, 255), vec(44, 30, 28)
    origin, axes = figure.whole()

    def seen(x, y, z):
        point = figure.head_center + figure.head @ vec(x, y, z)
        point = point if axes is None else origin + axes @ point
        column, row = project(point)
        return column, row

    def paint(color, owner):
        facing = (figure.head if axes is None else axes @ figure.head) @ vec(0, 0, 1)
        if facing[2] < .55:
            return
        head = owner == head_part

        def dot(at, x, y, tone):
            column, row = at[0] + x, at[1] + y
            if 0 <= row < head.shape[0] and 0 <= column < head.shape[1] and head[row, column]:
                color[row, column, :3] = np.clip(tone, 0, 255)

        near, far = seen(-3.9, .2, 9.2), seen(3.9, .2, 9.2)
        far = far[0], near[1] if figure.pose.fall == 0 else far[1]
        mouth = seen(0, -6.3, 8.8)
        if figure.pose.fall > .3:      # closed eyes and a mouth on a head that lies: lines along its own upright axis
            for at in (near, far):
                for y in (-1, 0, 1):
                    dot(at, 0, y, ink)
            for y in (-1, 0):
                dot(mouth, 0, y, skin[1])
            return
        # The near eye is three wide, the far one two; the white lies on the near side, so the look goes where the unit faces.
        for at, columns in ((near, (-1, 0, 1)), (far, (-1, 0))):
            for y in (0, 1):
                if at is near:
                    dot(at, -1, y, white)
                    dot(at, 0, y, ink)
                    dot(at, 1, y, ink)
                else:
                    dot(at, -1, y, ink)
                    dot(at, 0, y, ink)
                    dot(at, 1, y, skin[3])
            for x in columns:
                dot(at, x, -1, ink if is_slim or x != columns[0] else skin[1])
                dot(at, x, 2, skin[2])
            for x in columns if is_slim else (columns[0] - 1, *columns):
                dot(at, x, -3 if is_slim else -2, brow)
            if is_slim:
                dot(at, columns[0] - 1 if at is near else columns[-1] + 1, -1, ink)
            else:
                for x in columns[1:]:
                    dot(at, x, -1, brow)
        for x in (-1, 0, 1):
            dot(mouth, x, 0, vec(168, 56, 74) if is_slim else skin[1])
        dot(mouth, 0, 1, vec(236, 128, 130) if is_slim else skin[2])
    return paint

