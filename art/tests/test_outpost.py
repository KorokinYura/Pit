"""The duke's outpost: python3 -m unittest discover art/tests"""
import json
import math
import sys
import tempfile
import unittest
from pathlib import Path

from PIL import Image

sys.path[:0] = [str(Path(__file__).parents[1] / folder) for folder in ("field", "village")]
import outpost_art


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
        wall = self.manifest["palisade"]
        cells = {tuple(piece["cell"]) for piece in wall["pieces"]}
        gate = {tuple(cell) for cell in wall["gate"]}
        self.assertEqual(gate, {(-8, 0), (-8, 1)})
        self.assertFalse(gate & cells)
        for k in range(720):
            x, y = (wall["radius"] * f(math.radians(k / 2)) for f in (math.cos, math.sin))
            self.assertIn((round(x), round(y)), cells | gate)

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
        self.assertEqual(cells, outline - {tuple(cell) for cell in self.manifest["ruins"]["door"]})

    def test_the_fires_frames_have_one_size_and_pivot(self):
        fires = [entry for name, entry in self.manifest["objects"].items() if name.startswith("campfire")]
        self.assertEqual(len(fires), outpost_art.FIRE_FRAMES)
        self.assertEqual(len({(fire["w"], fire["h"], *fire["pivot"]) for fire in fires}), 1)


if __name__ == "__main__":
    unittest.main()
