"""The pack leader's cave: python3 -m unittest discover art/tests"""
import json
import math
import sys
import tempfile
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

sys.path[:0] = [str(Path(__file__).parents[1] / folder) for folder in ("field", "village")]
import cave_art


class CaveTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        with tempfile.TemporaryDirectory() as root:
            cave_art.write(root)
            folder = Path(root) / "Cave"
            cls.manifest = json.loads((folder / "cave.manifest.json").read_text(encoding="utf-8"))
            cls.pixels = {}
            for path in folder.glob("*.png"):
                with Image.open(path) as image:
                    cls.pixels[path.name] = np.array(image)
        cls.floor = cave_art.floor_cells()

    def test_the_manifest_names_every_picture(self):
        named = [*self.manifest["ground"].values(), self.manifest["walls"]["file"], *(thing["file"] for thing in self.manifest["objects"].values())]
        self.assertEqual(sorted(named), sorted(self.pixels))

    def test_every_piece_of_the_walls_has_a_cell_of_its_own_on_the_map_and_past_the_floor(self):
        columns, rows = self.manifest["walls"]["size"]
        cells = [tuple(piece["cell"]) for piece in self.manifest["walls"]["pieces"]]
        self.assertEqual(len(cells), len(set(cells)))
        for x, y in cells:
            self.assertTrue(0 <= x < columns and 0 <= y < rows and (x, y) not in self.floor, (x, y))

    def test_no_two_pieces_of_the_walls_share_a_pixel(self):
        sheet, drawn = self.pixels[self.manifest["walls"]["file"]], set()
        for piece in self.manifest["walls"]["pieces"]:
            (x, up, width, height), (left, below), (column, row) = piece["rect"], piece["pivot"], piece["cell"]
            part = sheet[sheet.shape[0] - up - height:sheet.shape[0] - up, x:x + width, 3] > 0
            self.assertEqual(part.shape, (height, width), piece["name"])
            rows, columns = np.nonzero(part)
            spots = set(zip((columns - left + (column - row) * 32).tolist(), (height - 1 - rows - below + (column + row) * 16).tolist()))
            self.assertEqual(len(spots), len(rows))
            self.assertFalse(spots & drawn, piece["name"])
            drawn |= spots

    def test_what_stands_leaves_every_way_two_cells_wide(self):
        standing = {cell for name, cell in cave_art.THINGS if cave_art.OBJECTS[name][1] == "Walls"}
        free = self.floor - standing
        fits = {(x, y) for x, y in free if free.issuperset({(x + 1, y), (x, y + 1), (x + 1, y + 1)})}
        seen, todo = {cave_art.ENTRY}, [cave_art.ENTRY]
        self.assertIn(cave_art.ENTRY, fits)
        while todo:
            x, y = todo.pop()
            found = {(x + 1, y), (x - 1, y), (x, y + 1), (x, y - 1)} & fits - seen
            seen |= found
            todo += found
        self.assertEqual({(x + i, y + j) for x, y in seen for i in (0, 1) for j in (0, 1)}, free)

    def test_everything_in_the_cave_has_a_cell_of_its_own_on_the_floor(self):
        cells = [*(cell for _, cell in cave_art.THINGS), *cave_art.BONES]
        self.assertEqual(len(cells), len(set(cells)))
        self.assertLessEqual(set(cells) | {cave_art.LEADER}, self.floor)

    def test_the_leader_stands_9_to_11_cells_from_the_entry(self):
        self.assertTrue(9 <= math.dist(cave_art.ENTRY, cave_art.LEADER) <= 11)


if __name__ == "__main__":
    unittest.main()
