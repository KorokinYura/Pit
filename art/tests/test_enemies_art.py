"""The enemies and their sheets: python3 -m unittest discover art/tests"""
import json
import math
import sys
import tempfile
import unittest
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import creatures
import enemies_art
import sheets
import solid

BEASTS = {"rat": .3, "rat_king": .6, "wolf": .39}   # their radii in the game (EnemyAsset.BodyRadius), in units
CLIPS = {"idle": 4, "walk": 6, "attack": 5, "die": 4}
SHUT = {("die", 2), ("die", 3)}      # the frames whose eyes are shut
CROWN_OFF = ("rat_king", "die", 3)     # the one frame in two pieces: the king and the crown that fell off him
FRAMES = [(name, clip, i) for name in BEASTS for clip, count in CLIPS.items() for i in range(count)]


def lowest(name, clip, i, ramp=None):
    """The height of the lowest point the viewer sees, of all parts or of those of one ramp."""
    parts, _ = creatures.model(name, clip, i)
    depth, owner = solid.trace(parts)
    is_seen = np.array([ramp in (None, part.ramp) for part in parts] + [False])[owner]
    return (solid.RAYS[is_seen] + depth[is_seen][:, None] * solid.INTO)[:, 1].min()


def pieces(mask):
    """The masks of the pixels that hang together, the topmost first."""
    found = []
    while mask.any():
        found.append(reached(mask))
        mask = mask & ~found[-1]
    return found


def reached(mask):
    """The pixels that hang together with the first one."""
    grown = np.zeros_like(mask)
    grown[tuple(np.argwhere(mask)[0])] = True
    while True:
        wider = (grown | solid._around(grown)) & mask
        if (wider == grown).all():
            return grown
        grown = wider


class SheetsTests(unittest.TestCase):
    def test_a_repeated_frame_is_stored_once_under_its_first_name(self):
        def dot(column):
            color = np.zeros((solid.HEIGHT, solid.WIDTH, 4), np.uint8)
            color[80, column] = 255
            return sheets.trimmed(color)
        _, sprites, index_of = sheets.packed({"a": dot(50), "b": dot(50), "c": dot(51)})
        self.assertEqual([sprite["name"] for sprite in sprites], ["a", "c"])
        self.assertEqual(index_of, {"a": 0, "b": 0, "c": 1})


class BeastsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with ProcessPoolExecutor() as pool:
            cls.drawn = dict(zip(FRAMES, pool.map(creatures.draw, *zip(*FRAMES))))
            cls.lowest = dict(zip(FRAMES, pool.map(lowest, *zip(*FRAMES))))
        with tempfile.TemporaryDirectory() as root:
            enemies_art.write(root)
            folder = Path(root) / "Enemies"
            cls.manifest = json.loads((folder / "enemies.manifest.json").read_text(encoding="utf-8"))
            cls.pixels = {}
            for name in cls.manifest["sheets"]:
                with Image.open(folder / f"{name}.png") as image:
                    cls.pixels[name] = np.array(image)

    def test_each_beast_has_its_clips(self):
        self.assertEqual(self.manifest["pixelsPerUnit"], 64)
        for name in BEASTS:
            entry = self.manifest["sheets"][name]
            self.assertEqual({clip: len(indices) for clip, indices in entry["clips"].items()}, CLIPS, name)
            self.assertEqual(entry["hitFrames"], {"attack": [2]}, name)
            self.assertEqual(entry["frameRates"], {"idle": 4, "walk": 10, "attack": 10, "die": 8}, name)

    def test_a_frame_read_back_is_its_drawing(self):
        for (name, clip, i), drawing in self.drawn.items():
            entry = self.manifest["sheets"][name]
            sprite = entry["sprites"][entry["clips"][clip][i]]
            np.testing.assert_array_equal(sheets.unpacked(self.pixels[name], sprite), drawing, str((name, clip, i)))

    def test_the_canvas_cuts_nothing_off(self):
        for frame, drawing in self.drawn.items():
            is_shown = drawing[..., 3] > 0
            self.assertFalse(is_shown[[0, -1]].any() or is_shown[:, [0, -1]].any(), frame)

    def test_no_dead_beast_has_an_open_eye(self):
        for name in BEASTS:
            self.assertGreater(self.glow((name, "idle", 0)).sum(), 0, name)
            self.assertEqual(self.glow((name, "die", CLIPS["die"] - 1)).sum(), 0, name)

    def test_an_open_eye_keeps_its_shape(self):
        for name in BEASTS:
            shapes = set()
            for frame in FRAMES:
                if frame[0] == name and frame[1:] not in SHUT:
                    y, x = np.where(self.glow(frame))
                    self.assertGreater(len(y), 0, frame)
                    shapes.add(tuple(zip(y - y.min(), x - x.min())))
            self.assertEqual(len(shapes), 1, name)

    def test_nothing_sinks_into_the_ground(self):
        for frame, height in self.lowest.items():
            self.assertGreater(height, -1.5, frame)

    def test_the_dead_kings_crown_lies_on_the_ground_beside_him(self):
        self.assertLess(lowest(*CROWN_OFF, "gold"), 1.5)
        drawing = self.drawn[CROWN_OFF]
        is_gold = (drawing[..., None, :3] == solid.RAMPS["gold"].astype(np.uint8)).all(-1).any(-1)
        self.assertEqual([(is_gold & piece).any() for piece in pieces(drawing[..., 3] > 0)], [False, True])

    def test_nothing_floats_apart_from_the_body(self):
        for frame, drawing in self.drawn.items():
            if frame != CROWN_OFF:
                self.assertEqual(len(pieces(drawing[..., 3] > 0)), 1, frame)

    def test_the_frame_is_wider_than_the_footprint_and_as_tall_as_the_body(self):
        for name, radius in BEASTS.items():
            x, y, width, height = self.manifest["sheets"][name]["frame"]
            self.assertAlmostEqual(width / (radius * math.sqrt(2) * 64), 1.5, delta=.1, msg=name)
            self.assertEqual(x, -width / 2, name)      # the box isn't mirrored with the beast
            rows = np.where(self.drawn[name, "idle", 0][..., 3].any(1))[0]
            ground = solid.HEIGHT - solid.FOOT
            self.assertEqual((y, y + height), (ground - rows[-1] - 1, ground - rows[0]), name)

    def test_the_wolf_and_the_king_are_wider_than_a_rat(self):
        rat, king, wolf = (self.manifest["sheets"][name]["frame"][2] for name in ("rat", "rat_king", "wolf"))
        self.assertAlmostEqual(king / rat, 2, delta=.15)
        self.assertAlmostEqual(wolf / rat, 1.3, delta=.065)

    def glow(self, frame):
        """The pixels of an eye that shine."""
        return (self.drawn[frame][..., None, :3] == list(creatures.GLOW.values())).all(-1).any(-1)


if __name__ == "__main__":
    unittest.main()
