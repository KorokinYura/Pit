"""One humanoid skeleton shared by both bodies and every layer drawn on it.

Joints are on the art grid (41x66, y down), the character faces screen right in a 3/4 front view.
"Near" limbs are the character's right side (screen left, toward the viewer); "far" limbs are on screen right.
The feet stand on the bottom rows; the frame's pivot is its bottom center.
"""
import math
from dataclasses import dataclass, replace

CLIPS = [("idle", 4), ("walk", 6), ("attack", 5), ("die", 4)]
# The motions only a character makes (Plan 07 M1): shooting a bow and casting a spell. An enemy's one attack is its own.
SKILL_CLIPS = [("shoot", 5), ("cast", 6)]
ATTACK_HIT_FRAME = 2
HIT_FRAMES = {"attack": ATTACK_HIT_FRAME, "shoot": 2, "cast": 3}


@dataclass(frozen=True)
class Pose:
    head: tuple        # head center
    neck: tuple
    pelvis: tuple
    shoulder_n: tuple  # near (screen left)
    shoulder_f: tuple
    elbow_n: tuple
    elbow_f: tuple
    hand_n: tuple
    hand_f: tuple
    hip_n: tuple
    hip_f: tuple
    knee_n: tuple
    knee_f: tuple
    foot_n: tuple
    foot_f: tuple
    tilt: float = 0.0  # body lean in degrees (die clip), positive = falls backward to screen left
    lying: float = 0.0  # 0 standing .. 1 on the ground (die clip): drawers flatten the head and hide the face

    def moved(self, dx, dy, *names):
        values = {n: (getattr(self, n)[0] + dx, getattr(self, n)[1] + dy) for n in names}
        return replace(self, **values)


UPPER = ("head", "neck", "shoulder_n", "shoulder_f", "elbow_n", "elbow_f", "hand_n", "hand_f")
JOINTS = UPPER + ("pelvis", "hip_n", "hip_f", "knee_n", "knee_f", "foot_n", "foot_f")


def stand():
    return Pose(
        head=(20.5, 22.0), neck=(20.5, 31.0), pelvis=(20.0, 47.0),
        shoulder_n=(14.0, 33.0), shoulder_f=(26.5, 33.0),
        elbow_n=(12.2, 40.0), elbow_f=(28.6, 40.0),
        hand_n=(11.8, 46.0), hand_f=(29.0, 46.0),
        hip_n=(17.2, 48.5), hip_f=(23.2, 48.5),
        knee_n=(16.8, 56.0), knee_f=(23.6, 56.0),
        foot_n=(16.6, 63.0), foot_f=(24.0, 63.0),
    )


def idle(i):
    p = stand()
    if i in (1, 2):
        p = p.moved(0, 1, "head", "neck", "shoulder_n", "shoulder_f", "elbow_n", "elbow_f")
    return p


def walk(i):
    """Six frames; the near leg leads first. Feet swing along x (the walk heads screen right)."""
    t = i / 6 * 2 * math.pi
    s = math.sin(t)
    p = stand()
    bob = -1 if i in (1, 4) else 0
    p = p.moved(0, bob, *UPPER, "pelvis", "hip_n", "hip_f")
    lift_n = -2 if i in (4, 5) else 0
    lift_f = -2 if i in (1, 2) else 0
    p = replace(
        p,
        foot_n=(16.6 + 3.2 * s, 63.0 + lift_n), knee_n=(16.8 + 2.0 * s, 56.0 + bob + lift_n * 0.5),
        foot_f=(24.0 - 3.2 * s, 63.0 + lift_f), knee_f=(23.6 - 2.0 * s, 56.0 + bob + lift_f * 0.5),
        hand_n=(11.8 - 2.2 * s, 46.0 + bob), elbow_n=(12.2 - 1.0 * s, 40.0 + bob),
        hand_f=(29.0 + 2.2 * s, 46.0 + bob), elbow_f=(28.6 + 1.0 * s, 40.0 + bob),
    )
    return p


def attack(i):
    """Five frames, the hit on frame ATTACK_HIT_FRAME: the near (weapon) arm drawn back beside the head, swung
    forward to screen right, followed through and recovered. The hand stays beside the head, never over the face,
    and below the top of the head, so a weapon held up stays inside a frame cut just above the head."""
    p = stand()
    arm = [
        ((10.0, 34.0), (7.0, 28.0)),    # wind-up: hand drawn back at the shoulder
        ((9.5, 34.0), (7.5, 28.5)),     # top of the swing, beside the head
        ((24.0, 35.0), (32.0, 38.0)),   # hit: arm thrown forward to screen right
        ((21.0, 39.0), (27.0, 45.0)),   # follow-through
        ((14.0, 39.0), (13.5, 45.0)),   # recover
    ][i]
    lean = [-1, -1, 1, 1, 0][i]
    p = p.moved(lean, 0, "head", "neck", "shoulder_n", "shoulder_f", "elbow_f", "hand_f")
    return replace(p, elbow_n=arm[0], hand_n=arm[1])


def shoot(i):
    """Five frames, the bow in the far hand: raised with the string half drawn, drawn to the cheek, let go on the hit frame,
    lowered, back to rest."""
    near_elbow, near_hand, far_elbow, far_hand = [
        ((11.0, 39.0), (19.6, 38.6), (29.0, 38.6), (31.0, 41.4)),   # raised, the string half drawn
        ((7.4, 35.6), (16.6, 34.6), (30.4, 34.6), (35.4, 34.6)),    # full draw
        ((7.0, 36.6), (12.2, 31.6), (30.4, 34.6), (35.4, 34.6)),    # let go: the hand springs back
        ((9.4, 39.0), (13.4, 40.6), (30.6, 36.6), (35.0, 38.0)),    # the bow sinks
        ((11.8, 40.0), (12.0, 45.4), (29.6, 39.4), (31.4, 44.0)),   # back to rest
    ][i]
    p = replace(stand(), elbow_n=near_elbow, hand_n=near_hand, elbow_f=far_elbow, hand_f=far_hand)
    return p.moved([0, -1, -1, 0, 0][i], 0, "head", "neck", "shoulder_n", "shoulder_f")


def cast(i):
    """Six frames: the near (weapon) hand gathers and lifts, the free far hand is thrown out toward the target on the hit
    frame, held there, both back to rest."""
    near_elbow, near_hand, far_elbow, far_hand, lean, sink = [
        ((11.4, 39.4), (12.4, 43.4), (28.6, 39.6), (25.0, 43.4), 0, 1),    # gather
        ((8.8, 37.0), (9.4, 34.6), (28.0, 39.0), (23.4, 38.4), -1, 0),     # lift
        ((7.6, 34.0), (8.8, 30.4), (27.4, 38.6), (22.0, 36.0), -1, 0),     # held up beside the head
        ((8.2, 33.2), (9.6, 29.4), (31.6, 34.4), (37.0, 32.8), 1, 0),      # hit: the free hand thrown out
        ((8.6, 34.4), (10.0, 31.4), (31.2, 35.4), (36.2, 34.6), 1, 0),     # held
        ((11.0, 39.0), (11.0, 42.4), (29.4, 39.4), (31.0, 43.4), 0, 0),    # back to rest
    ][i]
    p = replace(stand(), elbow_n=near_elbow, hand_n=near_hand, elbow_f=far_elbow, hand_f=far_hand)
    return p.moved(lean, sink, "head", "neck", "shoulder_n", "shoulder_f")


def die(i):
    """Four frames: knees give, the body tips back, lies on the ground (head to screen left)."""
    if i == 0:
        p = stand().moved(0, 3, *UPPER, "pelvis", "hip_n", "hip_f")
        return replace(p, knee_n=(15.6, 57.0), knee_f=(24.6, 57.0), elbow_n=(11.0, 42.0), hand_n=(10.5, 47.0))
    # Lying poses: drawn directly on the ground line, about 40 art pixels long.
    if i == 1:
        return _narrow(Pose(
            head=(12.0, 44.0), neck=(17.5, 48.0), pelvis=(26.0, 57.0),
            shoulder_n=(15.0, 51.0), shoulder_f=(20.5, 45.5), elbow_n=(11.0, 56.0), elbow_f=(23.0, 41.0),
            hand_n=(8.0, 59.0), hand_f=(26.0, 38.0), hip_n=(25.0, 59.5), hip_f=(28.0, 55.5),
            knee_n=(31.5, 61.0), knee_f=(32.5, 55.5), foot_n=(33.5, 64.0), foot_f=(37.0, 61.0),
            tilt=50, lying=0.6))
    lie = Pose(
        head=(8.5, 56.0), neck=(14.5, 57.5), pelvis=(26.0, 59.0),
        shoulder_n=(15.0, 61.0), shoulder_f=(15.0, 54.0), elbow_n=(16.0, 64.0), elbow_f=(18.0, 52.0),
        hand_n=(21.0, 64.0), hand_f=(23.0, 54.0), hip_n=(26.5, 62.0), hip_f=(26.5, 56.5),
        knee_n=(32.0, 62.5), knee_f=(32.0, 57.0), foot_n=(38.0, 63.5), foot_f=(38.0, 58.5),
        tilt=90, lying=1.0)
    if i == 2:
        return _narrow(lie.moved(0, -1, *JOINTS))
    return _narrow(lie)


def _narrow(p, k=0.74, dx=1.8):
    """Lying poses are squeezed toward the frame's center so the body, hair and headgear stay inside the frame."""
    return replace(p, **{n: (20.5 + dx + (getattr(p, n)[0] - 20.5) * k, getattr(p, n)[1]) for n in JOINTS})


POSES = {"idle": idle, "walk": walk, "attack": attack, "die": die, "shoot": shoot, "cast": cast}


def frames(clips=CLIPS):
    for clip, count in clips:
        for i in range(count):
            yield clip, i, POSES[clip](i)
