"""The strips of the area effects, as the game puts them together: python3 -m unittest discover art/tests"""
import json
import sys
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

ART = Path(__file__).parents[1]
sys.path[:0] = [str(ART / "field"), str(ART / "units")]
import spells

HITS = ART.parent / "Assets/_Pit/Art/Hits"


def put_together(name, entry, sheet, i):
    """Frame i from the shipped parts alone: the ground, then the strips from the far one to the near one."""
    with Image.open(HITS / f"{name}.png") as image:
        picture = np.array(image)
    out = np.zeros((sheet.height, sheet.width, 4), np.uint8)
    for part in ([{"place": 0, "frames": entry["ground"]}] if "ground" in entry else []) + entry.get("strips", []):
        sprite = entry["sprites"][part["frames"][i]]
        x, y, width, height = sprite["rect"]
        left = sheet.pivot[0] - sprite["pivot"][0]
        top = sheet.height - sheet.pivot[1] - part["place"] + sprite["pivot"][1] - height
        cut = picture[picture.shape[0] - y - height:picture.shape[0] - y, x:x + width]
        is_shown = cut[..., 3] > 0
        if is_shown.any():
            out[top:top + height, left:left + width][is_shown] = cut[is_shown]
    return out


class SpellsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.shipped = json.loads((HITS / "spells.manifest.json").read_text(encoding="utf-8"))["effects"]
        cls.drawn = spells.effects()

    def test_the_parts_give_the_whole_picture(self):
        self.assertEqual(sorted(self.shipped), sorted(self.drawn))
        for name, (sheet, _) in self.drawn.items():
            for i, frame in enumerate(sheet.frames):
                whole = frame.round().astype(np.uint8)
                whole[whole[..., 3] == 0] = 0
                np.testing.assert_array_equal(put_together(name, self.shipped[name], sheet, i), whole, f"{name} {i}")

    def test_every_sprite_lies_in_its_picture(self):
        for name, entry in self.shipped.items():
            with Image.open(HITS / f"{name}.png") as image:
                for sprite in entry["sprites"]:
                    x, y, width, height = sprite["rect"]
                    self.assertTrue(x + width <= image.width and y + height <= image.height, sprite["name"])

    def test_rates_and_casts_name_effects(self):
        self.assertLessEqual({*spells.RATES, *spells.BY_CAST}, set(self.drawn))

    def test_the_strips_go_from_far_to_near(self):
        for name, entry in self.shipped.items():
            places = [strip["place"] for strip in entry.get("strips", [])]
            self.assertEqual(places, sorted(set(places), reverse=True), name)

    def test_nothing_is_cut_at_the_canvas_edge(self):
        """The sweeps' sheets are cropped to their pictures, so those touch the edge."""
        for name, (sheet, _) in self.drawn.items():
            if name.startswith(("cleave_", "wide_sweep_", "bear_swipe_")):
                continue
            alpha = sheet.frames[..., 3]
            edge = max(alpha[:, 0].max(), alpha[:, -1].max(), alpha[:, :, 0].max(), alpha[:, :, -1].max())
            self.assertEqual(edge, 0, name)


if __name__ == "__main__":
    unittest.main()
