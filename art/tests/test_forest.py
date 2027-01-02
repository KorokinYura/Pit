"""The old forest's ground, trees, plants and rocks: python3 -m unittest discover art/tests"""
import json
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

sys.path[:0] = [str(Path(__file__).parents[1] / folder) for folder in ("field", "village")]
import forest_art
import wind


class ForestTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with tempfile.TemporaryDirectory() as root:
            forest_art.write(root)
            folder = Path(root) / "Forest"
            cls.manifest = json.loads((folder / "forest.manifest.json").read_text(encoding="utf-8"))
            cls.pixels = {}
            for path in folder.glob("*.png"):
                with Image.open(path) as image:
                    cls.pixels[path.name] = np.array(image)

    def test_the_manifest_names_every_picture(self):
        objects, buildings = self.manifest["objects"], self.manifest["buildings"]
        named = [*self.manifest["ground"].values(), *(prop["file"] for prop in objects.values()), *(block["sheet"] for block in buildings.values())]
        self.assertEqual(sorted(named), sorted(self.pixels))

    def test_a_ground_tile_is_a_whole_diamond_and_a_blend_covers_none_to_all(self):
        whole = self.pixels["moss.png"][..., 3] > 0
        for name, file in self.manifest["ground"].items():
            is_shown = self.pixels[file][..., 3] > 0
            self.assertEqual(is_shown.shape, (32, 64), name)
            if "_blend_" not in name:
                np.testing.assert_array_equal(is_shown, whole, name)
        self.assertFalse((self.pixels["moss_blend_00.png"][..., 3] > 0).any())
        self.assertTrue((self.pixels["moss_blend_15.png"][..., 3] > 0)[whole].all())

    def test_what_stands_has_its_foot_at_its_pivot(self):
        for name, prop in self.manifest["objects"].items():
            is_solid = self.pixels[prop["file"]][..., 3] == 255
            self.assertEqual(is_solid.shape, (prop["h"], prop["w"]), name)
            if prop["layer"] == "Flat" or name.startswith("cobweb"):
                continue
            x, up = (round(value) for value in prop["pivot"])
            self.assertTrue(is_solid[prop["h"] - up - 6:prop["h"] - up + 6, max(0, x - 6):x + 6].any(), name)

    def test_nothing_that_stands_is_cut_off_by_its_canvas(self):
        for name, prop in self.manifest["objects"].items():
            if prop["layer"] != "Flat" and not name.startswith("cobweb"):
                is_solid = self.pixels[prop["file"]][..., 3] == 255
                self.assertFalse(is_solid[0].any() or is_solid[:, [0, -1]].any(), name)

    def test_a_block_is_cut_into_a_strip_for_each_cell_of_its_front_edges(self):
        for name, block in self.manifest["buildings"].items():
            columns, rows = block["footprint"]
            self.assertEqual({tuple(strip["cell"]) for strip in block["strips"]}, {(x, 0) for x in range(columns)} | {(0, y) for y in range(rows)}, name)
            left = 0
            for strip in block["strips"]:
                x, y, width, height = strip["rect"]
                self.assertEqual((x, y, height), (left, 0, block["h"]), strip["name"])
                self.assertTrue(0 <= strip["pivot"][0] <= width and 0 <= strip["pivot"][1] <= height, strip["name"])
                left += width
            self.assertEqual((left, self.pixels[block["sheet"]].shape[:2]), (block["w"], (block["h"], block["w"])), name)

    def test_every_plant_sways(self):
        plants = {name for name in self.manifest["objects"] if not name.startswith(("mossy_", "oak_stump", "toadstools", "cobweb", "bones", "light_spot"))}
        self.assertEqual(plants, set(wind.FOREST_TREES | wind.FOREST_PLANTS))


if __name__ == "__main__":
    unittest.main()
