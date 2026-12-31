"""The water around the enemies' feet: python3 -m unittest art/tests/test_water.py"""
import sys
import unittest
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

sys.path[:0] = [str(Path(__file__).parents[1] / folder) for folder in ("units", "field")]
import bandits
import creatures
import enemies_art
import figure
import motions
import solid
import water

SIZES = {"rat": "_small", "rat_king": "_wide", "wolf": "_wide", "big_rat": "_wide", "fox": "_wide", "wild_dog": "_wide",
         "young_boar": "_small", "boar": "_wide", **{name: "" for name in bandits.LOOKS}}      # as the game picks them


def places(mask):
    """The pixels of a canvas as (column, row) from the pivot: column 0 right of it, row 0 above it."""
    rows, columns = np.where(mask)
    return {(int(column) - solid.WIDTH // 2, solid.HEIGHT - solid.FOOT - 1 - int(row)) for row, column in zip(rows, columns)}


def shown(name, clip, i):
    return places(enemies_art.ENEMIES[name].draw(clip, i)[..., 3] > 0)


def feet(name, clip, i):
    """The seen pixels of the paws or boots: {name of a Part or a layer: pixels}."""
    if name in creatures.BEASTS:
        parts, _ = creatures.model(name, clip, i)
        owner, labels = solid.render(parts).owner, [part.name for part in parts]
    else:
        look = bandits.LOOKS[name]
        shape = figure.Figure(motions.pose(look.motion_set, clip, i))
        parts = look.wear(shape)
        owner, labels = solid.render(parts, stand=solid.Stand.of(figure.bare(shape))).owner, [part.layer for part in parts]
    return {foot: places(np.isin(owner, [k for k, label in enumerate(labels) if label == foot])) for foot in (*creatures.PAWS.values(), "Boots")}


def covered(size):
    """The pixels the patch covers in every frame and facing either way, from the soles, and its rows over them."""
    depth = water.FEET[size][2]
    patch, _, (left, foot) = water.feet_sheets(*water.FEET[size])
    rows, columns = np.where((patch[..., 3] > 0).all(0))
    wet = {(int(column) - left, patch.shape[1] - 1 - foot - int(row)) for row, column in zip(rows, columns)}
    return {(x, up) for x, up in wet if (-1 - x, up) in wet}, depth


class WadingTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        """The game lowers the patch to a look's lowest pixel in idle and walk."""
        frames = [(name, clip, i) for name in SIZES for clip in ("idle", "walk") for i in range(enemies_art.ENEMIES[name].clips[clip])]
        with ProcessPoolExecutor() as pool:
            cls.shown = dict(zip(frames, pool.map(shown, *zip(*frames))))
            cls.feet = dict(zip(frames, pool.map(feet, *zip(*frames))))
        cls.soles = {name: min(up for frame in frames if frame[0] == name for _, up in cls.shown[frame]) for name in SIZES}

    def from_soles(self, name, pixels):
        return {(x, up - self.soles[name]) for x, up in pixels}

    def test_every_frame_has_feet_to_check(self):
        """A beast's far paws may be hidden behind it."""
        for (name, clip, i), seen in self.feet.items():
            foot = creatures.PAWS[creatures.NEAR] if name in creatures.BEASTS else "Boots"
            self.assertTrue(seen[foot], (name, clip, i))

    def test_a_standing_humans_soles_are_under_water(self):
        """The soles: the lowest boot pixel of each column."""
        for (name, clip, i), seen in self.feet.items():
            if clip == "idle" and name not in creatures.BEASTS:
                wet, _ = covered(SIZES[name])
                soles = dict(sorted(self.from_soles(name, seen["Boots"]), reverse=True))
                self.assertEqual(set(soles.items()) - wet, set(), (name, i))

    def test_a_standing_beasts_near_paws_are_under_water(self):
        """The far ones stand higher on the screen and may look out behind them."""
        for (name, clip, i), seen in self.feet.items():
            if clip == "idle":
                wet, _ = covered(SIZES[name])
                self.assertEqual(self.from_soles(name, seen[creatures.PAWS[creatures.NEAR]]) - wet, set(), (name, i))

    def test_no_foot_reaches_past_the_side_of_its_patch(self):
        for (name, clip, i), seen in self.feet.items():
            wet, depth = covered(SIZES[name])
            low = {(x, up) for x, up in self.from_soles(name, set().union(*seen.values())) if up < depth}
            self.assertEqual(low - wet, set(), (name, clip, i))

    def test_two_thirds_of_an_enemy_stay_dry(self):
        for name, size in SIZES.items():
            height = max(up for _, up in self.from_soles(name, self.shown[name, "idle", 0])) + 1
            self.assertLessEqual(3 * covered(size)[1], height, name)


if __name__ == "__main__":
    unittest.main()
