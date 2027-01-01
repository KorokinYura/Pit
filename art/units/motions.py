"""How people stand, walk and strike with each kind of weapon: docs/design/weapon-motions.md.

A pose gives the hands in the space of the picture (x to where the unit looks, y up, z toward the viewer) and the feet in
the space of the turned body. A weapon's way is (roll, tip) in degrees: roll 0 points up, 90 to where the unit looks, -90
back; tip leans it toward the viewer.
"""
import math
from dataclasses import dataclass, fields, replace
from typing import Optional

BODY_YAW, HEAD_YAW = 30, 27
REACH = 25.0              # the farthest a hand gets from its shoulder: short arms stretch to swing over a big head


@dataclass(frozen=True)
class Pose:
    main_hand: tuple = (15.0, 16.0, 0.0)     # the leading hand, on the side the unit looks to
    off_hand: tuple = (-7.2, 15.0, 9.2)      # the near one; ignored when it grips the main hand's weapon
    main_way: tuple = (36, 6)
    off_way: tuple = (-36, 6)
    grip: Optional[float] = None             # both hands on one weapon: how far behind the leading hand the other holds it
    bob: float = 0.0
    lean: float = 0.0
    yaw: float = BODY_YAW
    near_knee: tuple = (-5.0, 7.2, 1.4)
    near_foot: tuple = (-6.0, 1.9, -.6)
    far_knee: tuple = (5.0, 7.2, 1.8)
    far_foot: tuple = (6.0, 1.9, 1.0)
    main_elbow: tuple = (.7, -1.0, -.25)     # where the elbows point
    off_elbow: tuple = (-.7, -1.0, -.25)
    sway: float = 0.0                        # the cloak's hem
    draw: Optional[float] = None             # a bow's string: 0 let go, 1 at the cheek; None: no arrow in the hand
    glow: float = 0.0                        # a staff's tip
    turn: float = 0.0                        # the whole figure, about its upright axis
    fall: float = 0.0                        # 0 upright .. 1 on its back


ELBOW_OUT = (1, -.3, .1)  # a bent leading arm seen from the front


def _lunge(depth, **pose):
    """A step into a strike; depth 0 is a plain stand."""
    return Pose(far_foot=(6.0 + 3.6 * depth, 1.9, 1.2), far_knee=(5.0 + 3.4 * depth, 7.2, 2.6),
                near_foot=(-6.0 - 2.4 * depth, 1.9, -1.2), near_knee=(-5.0 - .6 * depth, 6.8, 1.0), **pose)


# ---------- standing and walking ----------

_FREE = (-8.0, 13.6, 8.0)     # an empty near hand at rest
REST = {
    "one_handed": Pose(main_hand=(14, 13.6, 1), main_way=(118, 6), off_hand=(-7.2, 14.4, 9)),
    "dual": Pose(main_hand=(14.6, 13.8, 1), main_way=(116, 6), off_hand=(-10, 13.4, 9), off_way=(-116, 8)),
    "two_handed": Pose(main_hand=(10.5, 14.4, 10), main_way=(28, 4), grip=6.6),
    "spear": Pose(main_hand=(15, 21.6, 2), main_way=(3, 0), off_hand=_FREE),
    "spear_shield": Pose(main_hand=(15, 21.6, 2), main_way=(3, 0)),
    "bow": Pose(main_hand=(14, 13.6, 1), off_hand=_FREE),
    "staff": Pose(main_hand=(15, 20, 3), main_way=(3, 0), off_hand=_FREE),
}
READY = {
    "one_handed": Pose(),
    "dual": Pose(main_hand=(15, 15.4, 1), main_way=(42, 6), off_hand=(-8.6, 14.8, 11), off_way=(-46, 8)),
    "two_handed": Pose(main_hand=(7.4, 17, 11), main_way=(52, 4), grip=6.6),
    "spear": Pose(main_hand=(10.6, 17.6, 9), main_way=(66, 2), grip=15),
    "spear_shield": Pose(main_hand=(15, 21, 0), main_way=(12, 2)),
    "bow": Pose(main_hand=(19, 20.4, 2), off_hand=(5.6, 20, 10.4), draw=.2, yaw=26),
    "staff": Pose(main_hand=(12.6, 20.6, 8), main_way=(8, 2), grip=7.6),
}
CARRY = {**READY,
         "bow": Pose(),
         "two_handed": Pose(main_hand=(10.5, 15, 10), main_way=(30, 4), grip=6.6),
         "spear": Pose(main_hand=(11, 17.4, 8), main_way=(38, 2), grip=13),
         "staff": Pose(main_hand=(11.4, 18.6, 8), main_way=(24, 2), grip=7.6)}


def _idle(name, i):
    return replace(REST[name], near_knee=(-3.8, 7.4, 1.2), near_foot=(-4.4, 1.9, -.4), far_knee=(3.8, 7.4, 1.6), far_foot=(4.6, 1.9, .8),
                   bob=(.6, .2, -.3, .2)[i])


def _ready(name, i):
    return replace(READY[name], bob=(0, -.5, -1, -.5)[i])


def _walk(name, i):
    angle = i / 6 * 2 * math.pi
    s, c = math.sin(angle), math.cos(angle)

    def leg(x, s, c):
        lift = max(0, c)
        return (x, 7.4 + lift * 1.4, 1.6 + s * 3.0 + lift * 1.6), (x * 1.08, 1.9 + lift * 2.6, s * 5.8)

    pose = CARRY[name]
    near_knee, near_foot = leg(-4.4, s, c)
    far_knee, far_foot = leg(4.4, -s, -c)
    pose = replace(pose, bob=.5 - 1.1 * abs(s), yaw=BODY_YAW + 6 * s, sway=-1.2 * s,
                   near_knee=near_knee, near_foot=near_foot, far_knee=far_knee, far_foot=far_foot)
    if pose.grip is not None:
        return replace(pose, main_way=(pose.main_way[0] + 3 * s, pose.main_way[1])) if name == "two_handed" else pose
    (x, y, z), (u, v, w) = pose.main_hand, pose.off_hand
    return replace(pose, main_hand=(x + 1.6 * s, y, z), off_hand=(u - 1.2 * s, v, w), main_way=(pose.main_way[0] + 5 * s, 6))


def _die(name, i):
    """The knees give, the body tips back and lies, the head to screen left. The arms fall to the sides."""
    if i == 0:
        return replace(REST[name], grip=None, bob=-2.6, lean=-1.4, near_knee=(-6.4, 6.8, 3), far_knee=(6.4, 6.8, 3.4))
    return Pose(main_hand=(13.4, 14.0, 3), main_way=(150, 0), off_hand=(-11.4, 14.6, 5), off_way=(-150, 0), fall=(0, .5, .94, 1)[i],
                near_knee=(-4.6, 7.6, (0, 4, 2.4, 1.6)[i]), far_knee=(4.6, 7.6, (0, 5, 3, 2)[i]))


# ---------- strikes ----------

_BLOW = [_lunge(.2, main_hand=(16.6, 31, -2), main_way=(10, 0), yaw=24, lean=-1),
         _lunge(.1, main_hand=(15.6, 34, -4), main_way=(-18, -6), yaw=26, lean=-2),
         _lunge(1, main_hand=(23, 21.6, 2), main_way=(86, 4), yaw=8, lean=2.6),
         _lunge(1, main_hand=(20.6, 14, 4), main_way=(124, 6), yaw=6, lean=2.4),
         _lunge(.4, main_hand=(16.4, 15.6, 2), main_way=(62, 6), yaw=22, lean=.8)]
_BACKHAND = [_lunge(.8, main_hand=(12, 15.4, 8), main_way=(150, 30), yaw=4, lean=1.4, main_elbow=ELBOW_OUT),
             _lunge(1.1, main_hand=(23, 23, 1), main_way=(72, 0), yaw=14, lean=2.8),
             _lunge(.8, main_hand=(20, 28, -2), main_way=(30, -8), yaw=20, lean=1.8),
             _lunge(.3, main_hand=(15.6, 17, 1), main_way=(44, 6), yaw=26, lean=.6)]
# The sweep passes the body on the viewer's side: folded at the near shoulder, the elbow leads, the arm opens to the front.
_SWEEP = [_lunge(.1, main_hand=(9.4, 18.4, 10), main_way=(-66, 26), yaw=2, lean=-.8, off_hand=(-10, 14, 5), main_elbow=ELBOW_OUT),
          _lunge(0, main_hand=(4.6, 21.6, 9.4), main_way=(-74, 4), yaw=-14, lean=-1.8, off_hand=(-12, 13, 1), main_elbow=ELBOW_OUT),
          _lunge(0, main_hand=(3.8, 21.8, 9.4), main_way=(-79, 4), yaw=-18, lean=-2.2, off_hand=(-12.2, 13, 1), main_elbow=ELBOW_OUT),
          _lunge(.6, main_hand=(9.4, 19.4, 13), main_way=(-122, 36), yaw=-8, lean=.4, off_hand=(-11.4, 13.6, 3), main_elbow=ELBOW_OUT),
          _lunge(1, main_hand=(16.4, 18.4, 12), main_way=(118, 40), yaw=4, lean=2, off_hand=(-10.4, 14.4, 5), main_elbow=ELBOW_OUT),
          _lunge(1.2, main_hand=(21.6, 18.8, 7), main_way=(98, 12), yaw=12, lean=3),
          _lunge(1.2, main_hand=(24, 21.4, 0), main_way=(78, -8), yaw=16, lean=2.8),
          _lunge(.4, main_hand=(16, 17, 1), main_way=(48, 4), yaw=24, lean=.6)]
_OVERHEAD = [_lunge(.2, main_hand=(16.6, 26, -1), main_way=(14, 0), yaw=26, lean=-.6, bob=-1.6),
             _lunge(-.2, main_hand=(14.6, 38, -3), main_way=(-24, -10), yaw=24, lean=-2.2, bob=1),
             _lunge(-.2, main_hand=(13.8, 38.6, -4), main_way=(-48, -14), yaw=24, lean=-2.8, bob=1.4),
             _lunge(1.4, main_hand=(22.4, 20, 3), main_way=(94, 4), yaw=8, lean=3.4, bob=-1),
             _lunge(1.6, main_hand=(20, 14, 5), main_way=(112, 4), yaw=6, lean=4, bob=-3.4),
             _lunge(.5, main_hand=(16, 15.6, 2), main_way=(60, 6), yaw=22, lean=1, bob=-.8)]
_DUAL_BLOWS = [_lunge(.1, main_hand=(16, 33, -3), main_way=(-12, -4), off_hand=(-9, 15, 10), off_way=(-50, 8), yaw=24, lean=-1.6),
               _lunge(.8, main_hand=(23, 21.6, 1), main_way=(86, 4), off_hand=(-10.4, 18, 8), off_way=(-40, 8), yaw=6, lean=2),
               _lunge(.8, main_hand=(20, 14.6, 2), main_way=(118, 6), off_hand=(-11.4, 28, 6), off_way=(-22, 4), yaw=22, lean=1.4),
               _lunge(.9, main_hand=(12.6, 15, -5), main_way=(118, 0), off_hand=(-11, 32, 9), off_way=(-6, 0), yaw=44, lean=1.4),
               _lunge(1.2, main_hand=(8, 15, -7), main_way=(60, -8), off_hand=(17.6, 20.4, 13), off_way=(86, 4), yaw=66, lean=3.2),
               _lunge(1.2, main_hand=(9, 15.4, -6), main_way=(50, -4), off_hand=(15.2, 14.2, 13.8), off_way=(116, 6), yaw=66, lean=3),
               _lunge(.4, main_hand=(14, 15.4, -1), main_way=(44, 4), off_hand=(-3, 14, 13), off_way=(20, 10), yaw=40, lean=.8)]
# A sweep of the main weapon, then the second one cuts from below.
_DUAL_DOUBLE = [replace(_SWEEP[1], off_hand=(-11, 19, 6), off_way=(-30, 6)),
                replace(_SWEEP[4], off_hand=(-11.4, 20, 5), off_way=(-40, 8)),
                replace(_SWEEP[5], off_hand=(-11.4, 18, 6), off_way=(-60, 8)),
                _lunge(1.1, main_hand=(21, 24, -3), main_way=(40, -8), off_hand=(-6, 13.6, 13), off_way=(-150, 20), yaw=36, lean=2),
                _lunge(1.2, main_hand=(9, 20, -7), main_way=(20, -8), off_hand=(12.6, 13.6, 14), off_way=(128, 14), yaw=58, lean=2.4),
                _lunge(1.3, main_hand=(7, 18, -7), main_way=(24, -8), off_hand=(18, 22.6, 12.6), off_way=(70, 2), yaw=66, lean=3.2),
                _lunge(1, main_hand=(8, 16.4, -6), main_way=(34, -4), off_hand=(15.4, 29, 11), off_way=(26, -6), yaw=60, lean=2),
                _lunge(.4, main_hand=(14, 15.4, -1), main_way=(44, 4), off_hand=(-3, 16, 13), off_way=(20, 10), yaw=40, lean=.8)]
_DUAL_OVERHEAD = [_lunge(.1, main_hand=(16.6, 28, -3), main_way=(14, 0), off_hand=(-13.4, 27, 7), off_way=(-14, 0), yaw=26, lean=-1, bob=-1),
                  _lunge(-.1, main_hand=(16, 36, -4), main_way=(-14, -8), off_hand=(-12.6, 35, 6), off_way=(10, -8), yaw=26, lean=-2.2, bob=.8),
                  _lunge(-.1, main_hand=(15.6, 37, -4), main_way=(-24, -10), off_hand=(-12.4, 36, 6), off_way=(2, -10), yaw=26, lean=-2.6, bob=1.2),
                  _lunge(1.4, main_hand=(22, 23, 2), main_way=(74, 2), off_hand=(13, 18, 13), off_way=(100, 6), yaw=44, lean=3.6, bob=-1),
                  _lunge(1.5, main_hand=(20, 16, 3), main_way=(112, 4), off_hand=(12, 14.4, 14), off_way=(122, 6), yaw=44, lean=3.8, bob=-2.6),
                  _lunge(.4, main_hand=(15, 15.4, 0), main_way=(50, 6), off_hand=(-5, 14.6, 12), off_way=(-20, 8), yaw=32, lean=.8)]
_TWO_SWING = [_lunge(.1, main_hand=(14, 25, 7), main_way=(12, 0), grip=6.6, lean=-1, yaw=28),
              _lunge(0, main_hand=(14.4, 30, 5), main_way=(-20, -12), grip=6.6, lean=-2.4, yaw=32),
              _lunge(1, main_hand=(17.6, 21.6, 9), main_way=(82, 0), grip=6.6, lean=2.8, yaw=20),
              _lunge(1.1, main_hand=(15.6, 15.6, 10), main_way=(105, 4), grip=6.6, lean=3, yaw=18),
              _lunge(.4, main_hand=(10, 15.6, 11), main_way=(76, 6), grip=6.6, lean=1, yaw=26)]
# A chop straight down, the weapon drawn back to the hip, and a thrust.
_TWO_DOUBLE = [_lunge(.1, main_hand=(13, 27, 7), main_way=(8, 0), grip=6.6, lean=-1, yaw=28),
               _lunge(-.1, main_hand=(9.6, 40, 7), main_way=(-24, -16), grip=6, lean=-2, yaw=24, bob=1),
               _lunge(.6, main_hand=(15.4, 31, 8), main_way=(38, -2), grip=6.6, lean=.8, yaw=22),
               _lunge(1.1, main_hand=(17.4, 20, 9), main_way=(100, 2), grip=6.6, lean=3, yaw=18, bob=-1),
               _lunge(1.2, main_hand=(15.6, 15, 10), main_way=(114, 5), grip=6.6, lean=3.4, yaw=16, bob=-2.4),
               _lunge(1, main_hand=(11, 15.4, 11), main_way=(106, 4), grip=6.6, lean=1.8, yaw=26, bob=-1.8),
               _lunge(.6, main_hand=(5, 17, 11.6), main_way=(96, 2), grip=6.6, lean=-.8, yaw=38, bob=-1.2),
               _lunge(.4, main_hand=(1.6, 18.4, 11), main_way=(90, 0), grip=6.6, lean=-2.6, yaw=46, bob=-1.4),
               _lunge(.4, main_hand=(.8, 18.6, 11), main_way=(89, 0), grip=6.6, lean=-3, yaw=47, bob=-1.6),
               _lunge(1.2, main_hand=(13, 19.6, 9), main_way=(88, 0), grip=6.6, lean=2, yaw=32, bob=-1),
               _lunge(1.6, main_hand=(20.4, 20, 7), main_way=(88, 0), grip=6.6, lean=4.2, yaw=22, bob=-1),
               _lunge(1.6, main_hand=(19.8, 19.8, 7), main_way=(89, 0), grip=6.6, lean=4, yaw=22, bob=-1),
               _lunge(.9, main_hand=(13, 18, 10), main_way=(76, 2), grip=6.6, lean=2, yaw=26, bob=-.4),
               _lunge(.3, main_hand=(8.8, 17, 11), main_way=(58, 4), grip=6.6, lean=.6, yaw=29)]
_TWO_SWEEP = [_lunge(.1, main_hand=(6, 18, 12), main_way=(-40, 24), grip=6.0, lean=-.8, yaw=6, off_elbow=(-1, -.4, .2)),
              _lunge(0, main_hand=(1, 19.4, 13), main_way=(-76, 6), grip=5.0, lean=-2, yaw=-6, main_elbow=ELBOW_OUT, off_elbow=(-1, -.4, .2)),
              _lunge(0, main_hand=(.4, 19.6, 13), main_way=(-82, 4), grip=5.0, lean=-2.4, yaw=-8, main_elbow=ELBOW_OUT, off_elbow=(-1, -.4, .2)),
              _lunge(.7, main_hand=(8, 17.6, 14), main_way=(-126, 42), grip=5.0, lean=.6, yaw=4, main_elbow=ELBOW_OUT),
              _lunge(1.1, main_hand=(13, 17.4, 13), main_way=(112, 40), grip=6.0, lean=2.2, yaw=16),
              _lunge(1.3, main_hand=(17.4, 19, 9), main_way=(92, 8), grip=6.6, lean=3.2, yaw=26),
              _lunge(1.2, main_hand=(17, 22, 7), main_way=(70, -10), grip=6.6, lean=2.6, yaw=36),
              _lunge(.4, main_hand=(9, 17, 11), main_way=(54, 4), grip=6.6, lean=.6, yaw=30)]
_TWO_OVERHEAD = [_lunge(.2, main_hand=(8, 22, 10), main_way=(6, 0), grip=6.6, lean=-.6, bob=-1.6),
                 _lunge(-.2, main_hand=(8.4, 46, 7), main_way=(-22, -20), grip=5.4, lean=-1.4, yaw=22, bob=1),
                 _lunge(-.2, main_hand=(5.6, 45.8, 7), main_way=(-52, -24), grip=5.4, lean=-2.6, yaw=22, bob=1.6),
                 _lunge(1.3, main_hand=(18, 19, 9), main_way=(96, 2), grip=6.6, lean=3.4, yaw=16, bob=-1),
                 _lunge(1.6, main_hand=(17, 15.4, 10), main_way=(101, 4), grip=6.6, lean=4, yaw=14, bob=-3.4),
                 _lunge(1.6, main_hand=(17, 15, 10), main_way=(102, 4), grip=6.6, lean=3.8, yaw=14, bob=-3.6),
                 _lunge(.5, main_hand=(10, 15, 11), main_way=(80, 6), grip=6.6, lean=1, yaw=26, bob=-.8)]
_THRUST = [_lunge(.2, main_hand=(6, 19, 9), main_way=(80, 0), grip=15, yaw=38, lean=-1.2),
           _lunge(.1, main_hand=(2.6, 20, 9), main_way=(85, 0), grip=14, yaw=46, lean=-2.6),
           _lunge(1.4, main_hand=(18.6, 20.4, 7), main_way=(89, 0), grip=15, lean=3.8),
           _lunge(1.4, main_hand=(18, 20, 7), main_way=(89, 0), grip=15, lean=3.4),
           _lunge(.5, main_hand=(11, 18.4, 9), main_way=(76, 2), grip=15, yaw=32, lean=.8)]
_LONG_THRUST = [_lunge(.3, main_hand=(5, 18.6, 9), main_way=(82, 0), grip=15, yaw=40, lean=-1.6, bob=-1.2),
                _lunge(.2, main_hand=(.6, 19.6, 9), main_way=(86, 0), grip=13, yaw=50, lean=-3, bob=-2),
                _lunge(.2, main_hand=(0, 19.8, 9), main_way=(87, 0), grip=13, yaw=52, lean=-3.4, bob=-2.2),
                _lunge(1.6, main_hand=(17.6, 20, 6), main_way=(90, 0), grip=16, yaw=14, lean=5, bob=-2.6),
                _lunge(1.6, main_hand=(17, 19.8, 6), main_way=(90, 0), grip=16, yaw=14, lean=4.8, bob=-2.6),
                _lunge(.6, main_hand=(11, 18, 9), main_way=(76, 2), grip=15, yaw=32, lean=1)]
_GUARDED_THRUST = [_lunge(.2, main_hand=(9, 22, -4), main_way=(78, 0), yaw=22, lean=-1.2),
                   _lunge(.1, main_hand=(4, 23.4, -6), main_way=(85, 0), yaw=14, lean=-2.2),
                   _lunge(1.4, main_hand=(20, 21.6, 1), main_way=(89, 0), yaw=6, lean=3.4),
                   _lunge(1.4, main_hand=(19.4, 21.2, 1), main_way=(89, 0), yaw=6, lean=3),
                   _lunge(.5, main_hand=(15.6, 18.6, 1), main_way=(52, 2), yaw=22, lean=.8)]
_BASH = [_lunge(.1, main_hand=(14, 16.6, -3), main_way=(6, -4), off_hand=(-9.4, 17, 8), yaw=20, lean=-1.6, bob=-1),
         _lunge(0, main_hand=(13, 16.4, -5), main_way=(2, -6), off_hand=(-11, 18, 6), yaw=12, lean=-2.6, bob=-1.4),
         _lunge(1.4, main_hand=(7, 17, -8), main_way=(-8, -8), off_hand=(15.6, 20.4, 13), yaw=62, lean=4),
         _lunge(1.5, main_hand=(7, 17, -8), main_way=(-8, -8), off_hand=(16.6, 20, 13), yaw=64, lean=4.2),
         _lunge(.5, main_hand=(14, 17, -2), main_way=(8, 0), off_hand=(-1, 16.6, 13), yaw=38, lean=1)]
# One long push from far behind, the body low behind the shield; the point is held out a moment.
_GUARDED_LONG_THRUST = [_lunge(.3, main_hand=(8, 21, -5), main_way=(80, 0), off_hand=(-2, 17.6, 12), yaw=22, lean=-1.6, bob=-1.2),
                        _lunge(.2, main_hand=(2, 23, -7), main_way=(86, 0), off_hand=(1, 18.6, 13), yaw=10, lean=-3, bob=-2),
                        _lunge(.2, main_hand=(1, 23.2, -7), main_way=(87, 0), off_hand=(1.4, 18.8, 13), yaw=8, lean=-3.4, bob=-2.2),
                        _lunge(1.6, main_hand=(18.6, 21, 1), main_way=(90, 0), off_hand=(-10, 16, 7), yaw=2, lean=5, bob=-2.6),
                        _lunge(1.6, main_hand=(18, 20.8, 1), main_way=(90, 0), off_hand=(-10, 16, 7), yaw=2, lean=4.8, bob=-2.6),
                        _lunge(.6, main_hand=(16, 18.8, 1), main_way=(54, 2), yaw=20, lean=1)]
# The pole held out at the hip goes round in front of the body, on the viewer's side.
_GUARDED_SWEEP = [_lunge(.1, main_hand=(8, 19, 11), main_way=(-50, 26), yaw=4, lean=-.8, off_hand=(-10, 15, 3), main_elbow=ELBOW_OUT),
                  _lunge(0, main_hand=(5, 20.6, 11), main_way=(-76, 8), yaw=-12, lean=-2, off_hand=(-12, 14, 0), main_elbow=ELBOW_OUT),
                  _lunge(0, main_hand=(4.4, 20.8, 11), main_way=(-80, 6), yaw=-16, lean=-2.4, off_hand=(-12.2, 14, 0), main_elbow=ELBOW_OUT),
                  _lunge(.7, main_hand=(9, 18.4, 13.4), main_way=(-120, 40), yaw=-6, lean=.6, off_hand=(-12, 14.4, 2), main_elbow=ELBOW_OUT),
                  _lunge(1.1, main_hand=(15, 18, 12), main_way=(122, 42), yaw=6, lean=2.2, off_hand=(-11, 15, 4), main_elbow=ELBOW_OUT),
                  _lunge(1.3, main_hand=(20, 19, 7), main_way=(98, 12), yaw=14, lean=3.2, off_hand=(-9, 15.6, 7)),
                  _lunge(1.2, main_hand=(21.6, 21.4, 1), main_way=(76, -8), yaw=18, lean=2.6),
                  _lunge(.4, main_hand=(16, 20, 1), main_way=(36, 2), yaw=24, lean=.6)]
# What a shield does when it stops a blow: up and forward at once, a jolt back, down again. The weapon stays where it is held.
_BLOCK_HANDS = [((1.6, 21.6, 13.6), 12, 1.0, -.8), ((-.6, 20.6, 12.4), 16, -2.2, -1.2), ((-5, 17, 11), 24, -.6, -.4)]


def _block(name, i):
    off_hand, yaw, lean, bob = _BLOCK_HANDS[i]
    return replace(READY[name], off_hand=off_hand, yaw=yaw, lean=lean, bob=bob)


# The block of two swords, a parry: crossed before the chest they catch the blow, give way a little, then fling it aside.
_PARRY = [_lunge(.5, main_hand=(24, 14.6, 4), main_way=(-18, 0), off_hand=(9, 22.6, 14), off_way=(64, 0), yaw=46, lean=1, bob=-1),
          _lunge(-.1, main_hand=(22, 14.6, 4), main_way=(-26, 0), off_hand=(6, 23, 14), off_way=(58, 0), yaw=50, lean=-2.4, bob=-2),
          _lunge(.3, main_hand=(23.6, 16.8, 4), main_way=(-12, 0), off_hand=(8.4, 24.6, 14), off_way=(58, 0), yaw=46, lean=-.6, bob=-1),
          _lunge(1, main_hand=(22.6, 24, 0), main_way=(58, 4), off_hand=(-10, 22, 9), off_way=(-52, 10), yaw=22, lean=2, bob=-.6),
          _lunge(.4, main_hand=(17.4, 17.4, 1), main_way=(48, 6), off_hand=(-9, 16.4, 10.6), off_way=(-50, 8), yaw=27, lean=.6)]
_SHOT = [_lunge(.4, main_hand=(18.6, 20, 1), off_hand=(4, 19.6, 10), draw=.35, yaw=26),
         _lunge(.7, main_hand=(23, 23, 0), off_hand=(-1.4, 23.4, 10), draw=1, yaw=14, lean=-.6),
         _lunge(.7, main_hand=(23, 23, 0), off_hand=(-7.6, 24.8, 7), draw=0, yaw=14, lean=-1),
         _lunge(.5, main_hand=(20, 19, 1), off_hand=(-9.6, 18.4, 7), yaw=20),
         _lunge(.2, main_hand=(16.6, 16.8, 0), off_hand=(-8, 15.4, 9), yaw=26)]
_POWER_SHOT = [_lunge(.4, main_hand=(17, 16, 3), off_hand=(3, 16, 11), draw=.3, yaw=28, bob=-1.6),
               _lunge(1.3, main_hand=(23, 25, 0), off_hand=(0, 24.6, 10), draw=.8, yaw=14, lean=-1.4, bob=-3),
               _lunge(1.4, main_hand=(23.4, 26, 0), off_hand=(-4.4, 25.6, 9), draw=1, yaw=12, lean=-2.2, bob=-3.4),
               _lunge(1.4, main_hand=(23.4, 26, 0), off_hand=(-5, 25.6, 9), draw=1, yaw=12, lean=-2.4, bob=-3.4),
               _lunge(1.2, main_hand=(24, 25.6, 0), off_hand=(-12.6, 27, 4), draw=0, yaw=10, lean=-2.8, bob=-2.8),
               _lunge(.4, main_hand=(19, 18.6, 1), off_hand=(-9, 17.6, 8), yaw=22, bob=-1)]

def _between(start, end, share):
    """The pose a share of the way from one to the other; what isn't a number stays the start's."""
    def mix(a, b):
        if isinstance(a, tuple):
            return tuple(mix(x, y) for x, y in zip(a, b))
        return a if a is None or b is None else round(a + (b - a) * share, 3)
    return Pose(**{field.name: mix(getattr(start, field.name), getattr(end, field.name)) for field in fields(Pose)})


WIND_UP = 24    # frames of a cast before its hit: a cast lasts up to five seconds, and they share it evenly


def _raised(low, high, sent):
    """The weapon goes up at an even pace through the whole wind-up and leans back at its end; the last frame is on its way to the blow."""
    count = WIND_UP - 1
    return [_between(low, high, i / (count - 1)) for i in range(count)] + [_between(high, sent, .4)]


_STAFF_LOW = _lunge(0, main_hand=(12.6, 19, 9), main_way=(6, 2), grip=8, bob=-1.6, glow=.3)
_STAFF_HIGH = _lunge(0, main_hand=(11.8, 34.6, 6), main_way=(-6, 0), grip=9, bob=1.2, lean=-1.8, glow=2.2)
_STAFF_SENT = _lunge(1.2, main_hand=(16.4, 23.4, 8), main_way=(58, 0), grip=9, lean=3, yaw=22, glow=2.6)
_STAFF_LAST = _lunge(.3, main_hand=(12, 20.4, 8), main_way=(20, 2), grip=8, lean=.6)
_STAFF_CAST = [*_raised(_STAFF_LOW, _STAFF_HIGH, _STAFF_SENT), _STAFF_SENT,
               _lunge(1.1, main_hand=(16, 22.6, 8), main_way=(60, 0), grip=9, lean=2.6, yaw=22, glow=1.2),
               _between(_STAFF_SENT, _STAFF_LAST, .55), _STAFF_LAST]
_HAND_LOW = _lunge(0, main_hand=(13, 18, 6), main_way=(10, 6), off_hand=(5, 17, 12), bob=-1.4, glow=.2)
_HAND_HIGH = _lunge(0, main_hand=(16, 36.6, 0), main_way=(-8, 0), off_hand=(7, 22.4, 13), lean=-1.8, bob=1.2, glow=2)
_HAND_SENT = _lunge(1, main_hand=(22, 25, 2), main_way=(66, 0), off_hand=(-9, 20, 9), yaw=12, lean=2.6, glow=2.4)
_HAND_LAST = _lunge(.4, main_hand=(17, 19, 1), main_way=(46, 2), off_hand=(-8, 16, 9), yaw=24, lean=.8, glow=.5)
_HAND_CAST = [*_raised(_HAND_LOW, _HAND_HIGH, _HAND_SENT), _HAND_SENT, _between(_HAND_SENT, _HAND_LAST, .5), _HAND_LAST]
_STAFF_SWING = [_lunge(.1, main_hand=(14, 24, 7), main_way=(6, 0), grip=9, yaw=28, lean=-1.2),
                _lunge(0, main_hand=(14.6, 29, 5), main_way=(-14, -6), grip=9, yaw=30, lean=-2),
                _lunge(1, main_hand=(16.6, 22, 8), main_way=(70, 0), grip=9, yaw=22, lean=2.6),
                _lunge(1, main_hand=(15, 16.6, 9), main_way=(98, 4), grip=9, yaw=20, lean=2.6),
                _lunge(.4, main_hand=(12, 19, 8), main_way=(40, 2), grip=8, lean=.8)]


def _spin(strike):
    """The strike held out while the whole body goes round once, against the clock as seen from above."""
    held = replace(strike, lean=0, bob=-1.4, yaw=BODY_YAW)
    return [replace(held, turn=-30, bob=-2)] + [replace(held, turn=a) for a in (45, 125, 205, 285, 345)] + [replace(held, turn=0, bob=-.6)]


def _shout(name):
    """The weapon thrown up, a call to the group or to the enemies."""
    ready = CARRY[name] if name == "bow" else READY[name]  # a bow without the arrow on its string
    if ready.grip is not None:
        up = [replace(ready, main_hand=(13, 27, 8), main_way=(10, 0)), replace(ready, main_hand=(13.4, 33, 6), main_way=(2, -4))]
    else:
        up = [replace(ready, main_hand=(17, 30, -1), main_way=(12, 0)), replace(ready, main_hand=(16.6, 36, -2), main_way=(2, -4))]
    return [replace(ready, bob=-1.6), replace(up[0], lean=-.6), replace(up[1], lean=-1.6, bob=1), replace(up[1], lean=-1.8, bob=1.4), replace(up[0], bob=0)]


_BLADES = {  # the warrior's skills, for each set that can hold a sword or an axe: clip -> (poses, hit frames)
    "one_handed": {"sweep": (_SWEEP, [5]), "spin": (_spin(_BLOW[2]), [3]), "heavy": (_OVERHEAD, [3]), "double": (_BLOW[:4] + _BACKHAND, [2, 5])},
    "dual": {"sweep": (_SWEEP, [5]), "spin": (_spin(_DUAL_OVERHEAD[3]), [3]), "heavy": (_DUAL_OVERHEAD, [3]), "double": (_DUAL_DOUBLE, [2, 5])},
    "two_handed": {"sweep": (_TWO_SWEEP, [5]), "spin": (_spin(_TWO_SWING[2]), [3]), "heavy": (_TWO_OVERHEAD, [3]),
                   "double": (_TWO_DOUBLE, [3, 10])},
}
_STRIKES = {
    "one_handed": {"attack": (_BLOW, [2]), "cast": (_HAND_CAST, [WIND_UP]), **_BLADES["one_handed"]},
    "dual": {"attack": (_DUAL_BLOWS, [1, 4]), "cast": (_HAND_CAST, [WIND_UP]), **_BLADES["dual"]},
    "two_handed": {"attack": (_TWO_SWING, [2]), "cast": (_STAFF_CAST, [WIND_UP]), **_BLADES["two_handed"]},
    "spear": {"attack": (_THRUST, [2]), "cast": (_STAFF_CAST, [WIND_UP]), "thrust": (_LONG_THRUST, [3]), "sweep": (_TWO_SWEEP, [5])},
    "spear_shield": {"attack": (_GUARDED_THRUST, [2]), "cast": (_HAND_CAST, [WIND_UP]), "bash": (_BASH, [2]),
                     "thrust": (_GUARDED_LONG_THRUST, [3]), "sweep": (_GUARDED_SWEEP, [5])},
    "bow": {"attack": (_SHOT, [2]), "power_shot": (_POWER_SHOT, [4])},
    "staff": {"attack": (_STAFF_SWING, [2]), "cast": (_STAFF_CAST, [WIND_UP])},
}
# The clip of a block, which hits nobody: of the sets a shield is held in, and of two swords.
_BLOCKS = {**{name: [_block(name, i) for i in range(len(_BLOCK_HANDS))] for name in ("one_handed", "spear_shield")}, "dual": _PARRY}
_LOOPS = {"idle": (_idle, 4), "ready": (_ready, 4), "walk": (_walk, 6), "die": (_die, 4)}

SETS = tuple(_STRIKES)
CLIPS = {name: {**{clip: count for clip, (_, count) in _LOOPS.items()}, **{clip: len(poses) for clip, (poses, _) in _STRIKES[name].items()}, "shout": 5,
                **({"block": len(_BLOCKS[name])} if name in _BLOCKS else {})} for name in SETS}
HIT_FRAMES = {name: {**{clip: hits for clip, (_, hits) in _STRIKES[name].items()}, "shout": [2]} for name in SETS}


def pose(name, clip, i):
    if clip in _LOOPS:
        return _LOOPS[clip][0](name, i)
    if clip == "block":
        return _BLOCKS[name][i]
    return _shout(name)[i] if clip == "shout" else _STRIKES[name][clip][0][i]


def frames():
    """Every (set, clip, frame) there is."""
    return [(name, clip, i) for name in SETS for clip, count in CLIPS[name].items() for i in range(count)]
