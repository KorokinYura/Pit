"""The duke's outpost and his soldiers: python3 -m unittest discover art/tests"""
import json
import math
import sys
import tempfile
import unittest
from pathlib import Path

from PIL import Image

sys.path[:0] = [str(Path(__file__).parents[1] / folder) for folder in ("field", "village", "units")]
import enemies_art
import motions
import outpost_art
import soldiers


class OutpostTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with tempfile.TemporaryDirectory() as root:
            outpost_art.write(root)
            folder = Path(root) / "Outpost"
            cls.manifest = json.loads((folder / "outpost.manifest.json").read_text(encoding="utf-8"))
            cls.sizes = {}
            for path in folder.glob("*.png"):
                with Image.open(path) as image:
                    cls.sizes[path.name] = image.size

    def test_the_palisade_is_open_only_at_the_gate(self):
        wall, gate = self.manifest["palisade"], self.manifest["palisade"]["gate"]
        cells = {tuple(piece["cell"]) for piece in wall["pieces"]}
        near, far = ((-round(wall["radius"]), y) for y in gate)
        for k in range(720):
            x, y = (wall["radius"] * f(math.radians(k / 2)) for f in (math.cos, math.sin))
            is_gate = x < 0 and near[1] - .5 < y < far[1] + .5
            if not is_gate:
                self.assertIn((round(x), round(y)), cells)
        self.assertFalse({(near[0], y) for y in range(near[1] + 1, far[1])} & cells)

    def test_every_piece_lies_inside_its_sheet(self):
        for name in ("palisade", "ruins"):
            width, height = self.sizes[f"{name}.png"]
            for piece in self.manifest[name]["pieces"]:
                x, y, w, h = piece["rect"]
                self.assertTrue(0 <= x and x + w <= width and 0 <= y and y + h <= height, piece["name"])

    def test_the_ruins_walls_are_open_only_at_the_door(self):
        columns, rows = (size - 1 for size in self.manifest["ruins"]["size"])
        cells = {tuple(piece["cell"]) for piece in self.manifest["ruins"]["pieces"]}
        outline = {(x, y) for x in range(columns + 1) for y in range(rows + 1) if x in (0, columns) or y in (0, rows)}
        self.assertEqual(cells, outline - {(0, y) for y in self.manifest["ruins"]["door"]})

    def test_the_fires_frames_have_one_size_and_pivot(self):
        fires = [entry for name, entry in self.manifest["objects"].items() if name.startswith("campfire")]
        self.assertEqual(len(fires), outpost_art.FIRE_FRAMES)
        self.assertEqual(len({(fire["w"], fire["h"], *fire["pivot"]) for fire in fires}), 1)


class SoldiersTests(unittest.TestCase):
    def test_a_soldier_moves_as_a_person_with_its_weapon(self):
        for name, look in soldiers.LOOKS.items():
            clips = motions.CLIPS[look.motion_set]
            self.assertEqual(enemies_art.SOLDIERS[name].clips, {clip: clips[clip] for clip in soldiers.CLIPS}, name)

    def test_the_canvas_cuts_nothing_off(self):
        for name in soldiers.LOOKS:
            for clip, i in (("idle", 0), ("attack", 2), ("die", 3)):
                shown = soldiers.draw(name, clip, i)[..., 3] > 0
                self.assertTrue(shown.any(), name)
                self.assertFalse(shown[[0, -1]].any() or shown[:, [0, -1]].any(), (name, clip, i))


if __name__ == "__main__":
    unittest.main()
