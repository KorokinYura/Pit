"""The people's layers and their sheets: python3 -m unittest discover art/tests"""
import json
import sys
import unittest
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import figure
import garments
import motions
import people_art
import solid
import weapons
from people_art import SHEETS, STACK, Posed
from preview_people import SHIPPED, Wardrobe

CLOTHES = ["cloth_gloves", "cloth_boots", "cloth_cloak", "cloth_cloak_over", "hair_short", "beard_full"]
SAMPLE = [frame for frame in motions.frames() if frame[0] in people_art.SETS][::9]


def shown(picture):
    return picture[..., 3] > 0


def sheet_pixels(name):
    with Image.open(SHIPPED / f"{name}.png") as image:
        return np.array(image)


def held_in(motion_set):
    """The sheets a hand can hold in a set, one of a kind."""
    names = [name for name, sheet in SHEETS.items() if sheet.item and motion_set in sheet.sets]
    return [name for name in names if name.startswith(("iron_sword", "great_axe", "short_bow"))]


def worst_mismatch(frame, armor):
    """The share of a dressed figure where the stacked layers show another layer than the figure drawn in one piece.

    A rim of one pixel around each patch is let pass: thick clothes reach a little over what is in front of the bare body.
    """
    posed = Posed(motions.pose(*frame))
    names = sorted(["body_male", armor, *CLOTHES, *held_in(frame[0])], key=lambda name: STACK.index(SHEETS[name].layer))
    top = np.full((solid.HEIGHT, solid.WIDTH), -1)
    for name in names:
        top[shown(posed.layer(name))] = STACK.index(SHEETS[name].layer)
    parts = [part for name in names for part in posed.parts(name)]
    _, owner = solid.trace(parts)
    whole = np.array([STACK.index(part.layer) for part in parts] + [-1])[owner]
    wrong = np.pad((whole >= 0) & (whole != top), 1)
    core = wrong[1:-1, 1:-1] & wrong[:-2, 1:-1] & wrong[2:, 1:-1] & wrong[1:-1, :-2] & wrong[1:-1, 2:]
    return core.sum() / (whole >= 0).sum()


class LayersTests(unittest.TestCase):
    def test_every_shipped_item_and_look_has_sheets(self):
        named = [sheet for sheets in people_art.ITEMS.values() for sheet in sheets.values()]
        looks = people_art.APPEARANCE
        named += [*looks["bodies"].values(), *looks["maleHairstyles"], *looks["femaleHairstyles"], *looks["beards"]]
        self.assertEqual(sorted(named), sorted(SHEETS))
        old = json.loads((SHIPPED.parent / "Units/units.manifest.json").read_text(encoding="utf-8"))
        self.assertEqual(people_art.ITEMS, old["items"])
        self.assertEqual({k: v for k, v in looks.items() if k != "skinTones"}, {k: v for k, v in old["appearance"].items() if k != "skinTones"})

    def test_parts_go_to_their_sheets_layer(self):
        posed = Posed(motions.pose("one_handed", "idle", 0))
        for name, sheet in SHEETS.items():
            self.assertEqual({part.layer for part in posed.parts(name)}, {sheet.layer}, name)

    def test_hair_and_beards_keep_their_shape(self):
        """Standing and walking only move them by whole pixels (longer hair also hides behind the shoulders)."""
        for name in ("hair_short", "hair_pixie", "beard_short"):
            outlines = set()
            for clip in ("idle", "walk"):
                for i in range(motions.CLIPS["one_handed"][clip]):
                    pixels, _, _ = people_art._trimmed(people_art.layer(name, "one_handed", clip, i))
                    outlines.add((pixels.shape, shown(pixels).tobytes()))
            self.assertEqual(len(outlines), 1, name)

    def test_the_body_is_light_enough_for_a_tint(self):
        for kind in figure.WIDTHS:
            body = people_art.layer(f"body_{kind}", "one_handed", "idle", 0)
            self.assertGreater(body[shown(body)][:, :3].min(1).max(), 204, kind)

    def test_layers_stack_into_the_whole_figure(self):
        for k, frame in enumerate(SAMPLE):
            armor = garments.ARMOR[k % len(garments.ARMOR)].__name__
            self.assertLess(worst_mismatch(frame, armor), .03, (*frame, armor))

    def test_nothing_reaches_the_edge_of_the_canvas(self):
        for frame in SAMPLE:
            posed = Posed(motions.pose(*frame))
            for name in ("long_sword", "long_sword_offhand", "wooden_staff", "great_axe", "rune_bow", "wooden_shield"):
                if frame[0] in SHEETS[name].sets:
                    mask = shown(posed.layer(name))
                    self.assertFalse(mask[0].any() or mask[-1].any() or mask[:, 0].any() or mask[:, -1].any(), (name, *frame))


class SheetsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.wardrobe = Wardrobe()
        cls.manifest = cls.wardrobe.manifest

    def test_a_frame_read_back_is_its_layer(self):
        for frame in (("one_handed", "walk", 1), ("dual", "attack", 4), ("two_handed", "spin", 3), ("bow", "die", 3)):
            posed = Posed(motions.pose(*frame))
            for name, sheet in SHEETS.items():
                if frame[0] in sheet.sets:
                    np.testing.assert_array_equal(self.wardrobe.layer(name, *frame), posed.layer(name), str((name, *frame)))

    def test_every_frame_of_every_clip_is_named(self):
        for name, entry in self.manifest["sheets"].items():
            self.assertEqual(tuple(entry["frames"]), SHEETS[name].sets, name)
            for motion_set, clips in entry["frames"].items():
                self.assertEqual({clip: len(indices) for clip, indices in clips.items()}, motions.CLIPS[motion_set], name)
        body = self.manifest["sheets"]["body_male"]["frames"]
        self.assertTrue(all(i >= 0 for clips in body.values() for indices in clips.values() for i in indices))

    def test_the_sheets_take_less_than_40_megabytes(self):
        self.assertLess(sum(sheet_pixels(name).nbytes for name in SHEETS), 40_000_000)


if __name__ == "__main__":
    unittest.main()
