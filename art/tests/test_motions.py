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
BLOCKING = ("one_handed", "dual", "spear_shield")


class MotionsTests(unittest.TestCase):
    def test_every_set_stands_walks_strikes_and_falls(self):
        self.assertEqual(motions.SETS, ("one_handed", "dual", "two_handed", "spear", "spear_shield", "bow", "staff"))
        for name in motions.SETS:
            clips = motions.CLIPS[name]
            self.assertEqual([clips[clip] for clip in ("idle", "ready", "walk", "die")], [4, 4, 6, 4], name)
            self.assertIn("attack", clips)
            self.assertIn("power_shot" if name == "bow" else "cast", clips)

    def test_the_fight_stance_is_told_from_idle(self):
        for name in (*BLADES, "spear", "bow"):
            rest, ready = motions.pose(name, "idle", 0), motions.pose(name, "ready", 0)
            moved = max(math.dist(rest.main_hand, ready.main_hand), math.dist(rest.off_hand, ready.off_hand))
            turned = abs(rest.main_way[0] - ready.main_way[0])
            self.assertTrue(moved > 4 or turned > 20, name)

    def test_skills_with_motions_of_their_own(self):
        for name in motions.SETS:
            for clip in ("spin", "heavy", "double"):
                self.assertEqual(clip in motions.CLIPS[name], name in BLADES, (name, clip))
            self.assertEqual("sweep" in motions.CLIPS[name], name in (*BLADES, "spear", "spear_shield"), name)
            self.assertEqual("thrust" in motions.CLIPS[name], name in ("spear", "spear_shield"), name)
            self.assertEqual("bash" in motions.CLIPS[name], name == "spear_shield", name)

    def test_a_block_moves_the_shield_and_not_the_weapon(self):
        """It is cut off at any moment, so it starts from the fight stance and ends near it."""
        for name in motions.SETS:
            self.assertEqual("block" in motions.CLIPS[name], name in BLOCKING, name)
        for name in ("one_handed", "spear_shield"):
            ready, poses = motions.pose(name, "ready", 0), [motions.pose(name, "block", i) for i in range(motions.CLIPS[name]["block"])]
            self.assertEqual({(pose.main_hand, pose.main_way) for pose in poses}, {(ready.main_hand, ready.main_way)}, name)
            moved = [math.dist(ready.off_hand, pose.off_hand) for pose in poses]
            self.assertGreater(moved[0], 6, name)
            self.assertLess(moved[-1], moved[0] * .6, name)

    def test_a_block_of_two_swords_crosses_them_and_opens(self):
        """A parry: both tips lie on the other blade's side while they catch the blow, and on their own when they fling it away."""
        def tips(pose):
            return [hand[0] + 20 * math.sin(math.radians(way[0])) for hand, way in ((pose.main_hand, pose.main_way), (pose.off_hand, pose.off_way))]
        poses = [motions.pose("dual", "block", i) for i in range(motions.CLIPS["dual"]["block"])]
        for caught in poses[:3]:
            self.assertGreater(caught.main_hand[0], caught.off_hand[0])
            self.assertLess(*tips(caught))
        for flung in poses[3:]:
            self.assertGreater(*tips(flung))
        ready = motions.pose("dual", "ready", 0)
        for hand in ("main_hand", "off_hand"):
            self.assertLess(math.dist(getattr(ready, hand), getattr(poses[-1], hand)), 4, hand)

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
            self.assertEqual(set(motions.CLIPS[name]) - set(motions.HIT_FRAMES[name]), {"idle", "ready", "walk", "die", *(("block",) if name in BLOCKING else ())})

    def test_a_cast_rises_evenly_until_just_before_its_blow(self):
        for name in motions.SETS:
            for hit in motions.HIT_FRAMES[name].get("cast", ()):
                heights = [motions.pose(name, "cast", i).main_hand[1] for i in range(hit - 1)]
                steps = np.diff(heights)
                self.assertGreater(steps.min(), 0, name)
                self.assertLess(steps.max(), 1, name)
                self.assertLess(steps.max() - steps.min(), .01, name)

    def test_no_arm_is_stretched_past_its_reach(self):
        for frame in motions.frames():
            figure = Figure(motions.pose(*frame))
            for side in SIDES:
                self.assertLessEqual(np.linalg.norm(figure.hand[side] - figure.shoulder[side]), motions.REACH, (*frame, side))


if __name__ == "__main__":
    unittest.main()
