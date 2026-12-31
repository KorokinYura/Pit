"""The fields' farms and props: python3 -m unittest discover art/tests"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

sys.path[:0] = [str(Path(__file__).parents[1] / folder) for folder in ("field", "village")]
import fields_art


class FieldsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with tempfile.TemporaryDirectory() as root:
            fields_art.write(root)
            folder = Path(root) / "Fields"
            cls.manifest = json.loads((folder / "fields.manifest.json").read_text(encoding="utf-8"))
            cls.pixels = {}
            for path in folder.glob("*.png"):
                with Image.open(path) as image:
                    cls.pixels[path.name] = np.array(image)

    def test_a_house_is_cut_into_a_strip_for_each_cell_of_its_front_edges(self):
        for name, house in self.manifest["buildings"].items():
            columns, rows = house["footprint"]
            self.assertEqual({tuple(strip["cell"]) for strip in house["strips"]}, {(x, 0) for x in range(columns)} | {(0, y) for y in range(rows)}, name)
            left = 0
            for strip in house["strips"]:
                x, y, width, height = strip["rect"]
                self.assertEqual((x, y, height), (left, 0, house["h"]), strip["name"])
                self.assertTrue(0 <= strip["pivot"][0] <= width and 0 <= strip["pivot"][1] <= height, strip["name"])
                left += width
            self.assertEqual(left, house["w"], name)

    def test_a_prop_stands_at_its_pivot(self):
        for name, prop in self.manifest["objects"].items():
            is_solid = self.pixels[prop["file"]][..., 3] == 255
            x, up = (round(value) for value in prop["pivot"])
            foot = is_solid[prop["h"] - up - 6:prop["h"] - up + 6, x - 6:x + 6]
            self.assertTrue(foot.any(), name)

    def test_the_tusk_fence_joins_the_plain_one(self):
        """The same canvas and pivot, so the two stand in one line."""
        for name in ("tusk_fence", "tusk_fence_y"):
            prop = self.manifest["objects"][name]
            self.assertEqual((prop["w"], prop["h"], prop["pivot"]), (64, 72, [32, 16]), name)


if __name__ == "__main__":
    unittest.main()
