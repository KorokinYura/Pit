"""The motions' tables: python3 -m unittest discover art/tests"""
import math
import sys
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import motions
from figure import SIDES, Figure

BLADES = ("one_handed", "dual", "two_handed")


class MotionsTests(unittest.TestCase):
    def test_every_set_stands_walks_strikes_and_falls(self):
        self.assertEqual(motions.SETS, ("one_handed", "dual", "two_handed", "spear", "spear_shield", "bow", "staff"))
        for name in motions.SETS:
            clips = motions.CLIPS[name]
            self.assertEqual([clips[clip] for clip in ("idle", "ready", "walk", "die")], [4, 4, 6, 4], name)
            self.assertIn("attack", clips)
            self.assertIn("power_shot" if name == "bow" else "cast", clips)

    def test_the_fight_stance_is_told_from_idle(self):
        for name in (*BLADES, "bow"):  # the sets drawn so far
            rest, ready = motions.pose(name, "idle", 0), motions.pose(name, "ready", 0)
            moved = max(math.dist(rest.main_hand, ready.main_hand), math.dist(rest.off_hand, ready.off_hand))
            turned = abs(rest.main_way[0] - ready.main_way[0])
            self.assertTrue(moved > 4 or turned > 20, name)

    def test_skills_with_motions_of_their_own(self):
        for name in motions.SETS:
            for clip in ("sweep", "spin", "heavy", "double"):
                self.assertEqual(clip in motions.CLIPS[name], name in BLADES, (name, clip))
            self.assertEqual("bash" in motions.CLIPS[name], name == "spear_shield")

    def test_a_skill_strikes_unlike_the_basic_attack(self):
        for name in motions.SETS:
            blows = {clip: [motions.pose(name, clip, hit) for hit in hits] for clip, hits in motions.HIT_FRAMES[name].items()}
            basic = blows.pop("attack")
            for clip, poses in blows.items():
                self.assertFalse(all(pose in basic for pose in poses), (name, clip))

    def test_hits_lie_inside_the_clip_and_two_blows_have_two(self):
        for name in motions.SETS:
            for clip, hits in motions.HIT_FRAMES[name].items():
                is_two_blows = clip == "double" or (name, clip) == ("dual", "attack")
                self.assertEqual(len(hits), 2 if is_two_blows else 1, (name, clip))
                self.assertTrue(all(0 < hit < motions.CLIPS[name][clip] for hit in hits), (name, clip))

    def test_every_strike_has_a_hit(self):
        for name in motions.SETS:
            self.assertEqual(set(motions.CLIPS[name]) - set(motions.HIT_FRAMES[name]), {"idle", "ready", "walk", "die"})

    def test_a_cast_is_held_between_its_raising_and_its_blow(self):
        for name in motions.SETS:
            self.assertEqual(set(motions.HOLDS[name]), {"cast"} & set(motions.CLIPS[name]), name)
            for clip, (first, count) in motions.HOLDS[name].items():
                self.assertGreater(first, 0, name)
                self.assertLess(first + count, motions.HIT_FRAMES[name][clip][0], name)

    def test_a_held_cast_goes_round_without_a_jump(self):
        for name in motions.SETS:
            for clip, (first, count) in motions.HOLDS[name].items():
                loop = [motions.pose(name, clip, first + i % count) for i in range(count + 1)]
                steps = [math.dist(a.main_hand, b.main_hand) for a, b in zip(loop, loop[1:])]
                self.assertTrue(all(0 < step < 1.5 for step in steps), (name, steps))

    def test_no_arm_is_stretched_past_its_reach(self):
        for frame in motions.frames():
            figure = Figure(motions.pose(*frame))
            for side in SIDES:
                self.assertLessEqual(np.linalg.norm(figure.hand[side] - figure.shoulder[side]), motions.REACH, (*frame, side))


if __name__ == "__main__":
    unittest.main()
