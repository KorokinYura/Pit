"""The person every layer is drawn on: a skeleton posed by motions.Pose, the two bare bodies and their faces.

Each function gives parts (solid.Part) in the space of the picture. Near is the side of the off hand (-1), far that of the
main hand (1), whichever way the body is turned.
"""
import math
from dataclasses import dataclass

import numpy as np

import motions
from solid import RAMPS, Part, both, capsule, above, ellipsoid, grow, lathe, melt, placed, project, rotation, snapped, vec

NEAR, FAR_SIDE = -1, 1
SIDES = (NEAR, FAR_SIDE)
WIDTHS = {"male": 7.7, "female": 6.6}     # the shoulders; gear is drawn on the male skeleton and covers both
SKULLS = {"male": (9.6, 9.8, 9.8), "female": (9.1, 9.5, 9.4)}

EYE = (22, 14, 22)       # the pupils and the lids

# What the body, drawn in the neutral skin, is multiplied by in the game.
SKIN_TONES = {"skin_light": (232, 200, 170), "skin_fair": (214, 180, 142), "skin_tan": (188, 142, 104), "skin_dark": (156, 114, 86)}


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

    def shin(self, side, down=.55):
        """The point of the lower leg this share of the way from the knee to the foot."""
        return tuple(vec(*self.knee[side]) * (1 - down) + vec(*self.foot[side]) * down)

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
    """A smooth head with a small chin; the nose is only painted (face), because a modeled one hangs over the mouth."""
    if kind == "female":      # narrower than the hair needs, else the far temple sticks out beside the eye
        return melt(1.6, ellipsoid((0, .4, 0), (8.0, 10.5, 9.0)), ellipsoid((0, -5.6, 2.6), (5.2, 4.7, 6.0)))
    return melt(2.0, ellipsoid((0, 1.4, 0), SKULLS[kind]), ellipsoid((0, -5.7, 2.5), (6.4, 4.6, 6.2)))


def bare(figure, skin="skin_neutral"):
    """The bare body in its underwear."""
    bob, is_slim = figure.pose.bob, figure.kind == "female"
    parts = []
    for side in SIDES:
        hip, knee, foot = figure.hip[side], figure.knee[side], figure.foot[side]
        parts.append(Part(skin, figure.on_body(melt(.8, capsule(hip, knee, 3.5, 3.0), capsule(knee, foot, 3.0, 2.4))), bias=-.04, name="leg"))
        ankle = melt(.7, capsule(figure.shin(side), foot, 2.4, 2.7), capsule(foot, figure.toe(side), 2.7, 2.5))
        parts.append(Part(skin, figure.on_body(both(ankle, figure.sole(side))), name="leg"))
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
    parts.append(Part(skin, figure.on_head(skull(figure.kind)), bias=.06, keeps_lone_pixels=True, name="head"))
    for side, reach in ((NEAR, 8.7 if is_slim else 9.6), (FAR_SIDE, 7.4 if is_slim else 9.6)):      # a woman's far ear stays behind the temple
        parts.append(Part(skin, figure.on_head(ellipsoid((side * reach, -1.0, -.6), (1.4, 2.7, 1.9))), bias=.05))
    return figure.settle(parts)


# The face around its middle, the seventh column of the fourth row: B brow, K eye, L and l lips, digits the tones of the skin
# ramp: 5 is the white of the near eye, on its near side, and the ridge of the nose.
FACES = {"male": [".............",
                  "..BBBB...BBB.",
                  "...1BB....1B.",
                  "...5KK..55KK3",
                  "...5KK..55KK.",
                  "...222..554..",
                  ".........22..",
                  ".............",
                  "......111....",
                  "......2......"],
         "female": ["...BBB....BB.",
                    ".............",
                    "..KKKK....KKK",
                    "...5KK..5.KK.",
                    "...5KK..55K..",
                    "...222..55...",
                    ".........2...",
                    ".............",
                    "......LLL....",
                    "......l......"]}

# The same with closed eyes, around the seventh column of the seventh row: a head tipped halfway to the left and one that
# lies on its back, the top of the head to the left.
FALLING_FACES = {"male": ["........B....",
                          ".......BB....",
                          "......BB..K..",
                          ".........KK..",
                          "...B....K....",
                          "..BB.K.......",
                          ".BB..K...2...",
                          "...KK...22...",
                          "..K........1.",
                          "..........1..",
                          ".........1...",
                          ".............",
                          "............."],
                 "female": [".......B.....",
                            "......B......",
                            ".....B....K..",
                            ".........KK..",
                            "..B.....K....",
                            ".B...K.......",
                            ".....K...2...",
                            "...KK.....L..",
                            "..K......LLl.",
                            ".........L...",
                            ".............",
                            ".............",
                            "............."]}
LYING_FACES = {"male": [".............",
                        "....B..K.....",
                        "....B..K.....",
                        "....BB.K.....",
                        ".......K.2...",
                        ".........2...",
                        "...........1.",
                        "....BB.K...1.",
                        "....B..K...1.",
                        "....B..K...1.",
                        "....B..K.....",
                        ".............",
                        "............."],
               "female": ["......K......",
                          "...B...K.....",
                          "...B...K.....",
                          "......K..2...",
                          "...........L.",
                          "...........L.",
                          "......K....Ll",
                          "...B...K.....",
                          "...B...K.....",
                          "...B...K.....",
                          "......K......",
                          ".............",
                          "............."]}


def _skin_tones(kind, head, middle, tipped):
    """The tone of the skin ramp for every pixel of a head: large even planes, because the light of its volume blows up the
    cheek of so small a head. The man's face is darker, with a touch of shadow low on the cheek; the woman's is light, shaded
    along the jaw. middle: the column and row of the head's center; tipped: its roll."""
    row, column = np.indices(head.shape)
    right, down = column - middle[0], row - middle[1]
    across, below = right * math.cos(tipped) - down * math.sin(tipped), down * math.cos(tipped) + right * math.sin(tipped)
    next_column, next_row, second_row = (np.pad(head, ((0, y), (0, x)))[y:, x:] for y, x in ((0, 1), (1, 0), (2, 0)))
    if kind == "male":
        tone = np.full(head.shape, 3)
        tone[((across + 4) / 9) ** 2 + ((below + 5) / 8.6) ** 2 < 1] = 4
        tone[((across + 4) / 5.6) ** 2 + ((below + 5.5) / 6) ** 2 < 1] = 5
        tone[(below > 6.5) & (across > 4.5 - np.maximum(0, below - 9) * 2.5)] = 2
        tone[(abs(across + 3.5) < 2.2) & (abs(below - 9 - (across + 3.5) * .5) < .6)] = 2
        return tone
    across, below = across - 2, below - 5
    tone = np.full(head.shape, 4)
    tone[(below > 1) & (across < -5.6 + (below - 1) * 1.1)] = 3
    tone[(below < -6) & (abs(across + 3) + abs(below + 9.5) * 1.2 < 5)] = 5
    tone[across > 8.4 - np.maximum(0, below - 2) * .5] = 3
    tone[~next_column & (below <= -2)] = 3
    tone[~next_column & (below > -2)] = 2
    tone[(below > 5) & ~(next_row & second_row)] = 3
    tone[(below > 3) & ~next_row] = 2
    return tone


def face(figure, parts, skin="skin_neutral", marks=None, rows=None):
    """The painter (solid.render) of the head among the parts: its even skin, eyes, brows, nose and mouth, where the face is seen.

    marks: {letter of a face: color} in place of the people's or beside them; rows: a standing face in place of FACES'.
    """
    head_part = next(i for i, part in enumerate(parts) if part.name == "head")
    skin = RAMPS[skin]
    colors = {"K": vec(*EYE), "B": vec(44, 30, 28), "L": vec(168, 56, 74), "l": vec(236, 128, 130),
              **{str(i): tone for i, tone in enumerate(skin)}, **{mark: vec(*color) for mark, color in (marks or {}).items()}}
    origin, axes = figure.whole()

    def seen(x, y, z):
        point = figure.head_center + figure.head @ vec(x, y, z)
        return project(point if axes is None else origin + axes @ point)

    def paint(color, owner):
        facing = (figure.head if axes is None else axes @ figure.head) @ vec(0, 0, 1)
        if facing[2] < -.2:
            return
        head = owner == head_part
        way = -1 if facing[0] < -.3 else 1      # a head turned the other way shows the mirrored face
        front = seen(-1.9 * way, .2, 9.2)
        tones = _skin_tones(figure.kind, head, seen(0, 0, 0), math.radians(86 * figure.pose.fall))
        color[head, :3] = np.clip(skin, 0, 255)[tones[head]]

        def dot(column, row, mark):
            if 0 <= row < head.shape[0] and 0 <= column < head.shape[1] and head[row, column]:
                color[row, column, :3] = np.clip(colors[mark], 0, 255)

        if facing[2] < .55:            # a side view shows one eye
            column, row = seen(4.2 * (NEAR if facing[0] > 0 else FAR_SIDE), .2, 8.4)
            for x in (0, 1):
                for y, mark in ((-2, "B"), (0, "K"), (1, "K")):
                    dot(column + x, row + y, mark)
            return
        fall = figure.pose.fall
        faces, middle = (FACES, 3) if fall < .3 else (FALLING_FACES, 6) if fall < .8 else (LYING_FACES, 6)
        for y, line in enumerate(rows if rows and faces is FACES else faces[figure.kind]):
            for x, mark in enumerate(line):
                if mark != ".":
                    dot(front[0] + (x - 6) * way, front[1] + y - middle, mark)
    return paint
