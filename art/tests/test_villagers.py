"""The villagers' clothes: python3 -m unittest discover art/tests"""
import json
import sys
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import figure
import motions
import people_art
import solid
from people_art import SHEETS, Posed
from preview_people import SHIPPED, Wardrobe

LAYERS = {"villager_cap": "Helmet", "villager_headscarf": "Helmet", "villager_straw_hat": "Helmet", "villager_shirt_apron": "Armor",
          "villager_smith_apron": "Armor", "villager_tunic_long": "Armor", "villager_tunic_short": "Armor", "villager_trousers_shoes": "Boots"}
CLIPS = {"idle": 4, "walk": 6}
FRAMES = [("one_handed", clip, i) for clip, count in CLIPS.items() for i in range(count)]
WHITE = [255, 255, 255]


def shown(picture):
    return picture[..., 3] > 0


def spread(color):
    return int(max(color)) - int(min(color))


class VillagersTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.wardrobe = Wardrobe()
        cls.manifest = cls.wardrobe.manifest
        cls.posed = [Posed(motions.pose(*frame)) for frame in FRAMES]

    def test_each_piece_stands_and_walks_and_does_nothing_else(self):
        for name, layer in LAYERS.items():
            entry = self.manifest["sheets"][name]
            self.assertEqual(entry["layer"], layer, name)
            self.assertEqual({motion_set: {clip: len(indices) for clip, indices in clips.items()} for motion_set, clips in entry["frames"].items()},
                             {"one_handed": CLIPS}, name)

    def test_the_villagers_are_those_of_the_old_sheets(self):
        old = json.loads((SHIPPED.parent / "Units/units.manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(self.manifest["villagers"], old["villagers"])

    def test_what_a_tint_colors_is_light_and_undyed(self):
        for name in self.tinted():
            pixels = self.wardrobe.pixels(name)
            colors = pixels[shown(pixels)][:, :3].astype(int)
            brightest = colors[colors.sum(1).argmax()]
            self.assertLessEqual(spread(brightest), 16, (name, brightest))
            self.assertGreater(min(brightest), 200, (name, brightest))
            is_undyed = np.ptp(colors, 1) <= 24
            self.assertGreater(is_undyed.mean(), .75, name)

    def test_leather_wool_and_straw_have_their_own_colors(self):
        for name in LAYERS.keys() - self.tinted():
            pixels = self.wardrobe.pixels(name)
            colors = pixels[shown(pixels)][:, :3].astype(int)
            self.assertGreater(spread(colors[colors.sum(1).argmax()]), 32, name)

    def test_no_leg_shows_bare_in_trousers(self):
        for frame, posed in zip(FRAMES, self.posed):
            is_covered = shown(posed.layer("villager_trousers_shoes"))
            for kind in figure.WIDTHS:
                stand = posed.figure(kind)[1]
                is_leg = np.array([part.name == "leg" for part in stand.parts] + [False])[stand.owner]
                self.assertGreater(is_leg.sum(), 60)
                self.assertEqual((is_leg & ~is_covered).sum(), 0, (*frame, kind))

    def test_no_trousers_come_through_a_skirt(self):
        """The legs stay under the cloth down to its hem."""
        for frame, posed in zip(FRAMES, self.posed):
            trousers = shown(posed.layer("villager_trousers_shoes"))
            for name in ("villager_tunic_long", "villager_tunic_short", "villager_shirt_apron", "villager_smith_apron"):
                cloth = shown(posed.layer(name))
                is_above_the_hem = np.cumsum(cloth[::-1], 0)[::-1] > 0
                self.assertLessEqual((trousers & ~cloth & is_above_the_hem).sum(), 2, (*frame, name))

    def test_headwear_leaves_the_eyes_open(self):
        for kind in figure.WIDTHS:
            is_eye = (self.posed[0].layer(f"body_{kind}")[..., :3] == figure.EYE).all(2)
            self.assertGreater(is_eye.sum(), 0, kind)
            for name in ("villager_cap", "villager_headscarf", "villager_straw_hat"):
                is_hidden = is_eye & shown(self.posed[0].layer(name))
                self.assertEqual(is_hidden.sum(), 0, (kind, name))

    def tinted(self):
        return {piece["sheet"] for villager in self.manifest["villagers"] for piece in villager["outfit"] if piece["tint"] != WHITE}


if __name__ == "__main__":
    unittest.main()
