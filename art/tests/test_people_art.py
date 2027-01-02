"""The people's layers and their sheets: python3 -m unittest discover art/tests"""
import sys
import unittest
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import figure
import garments
import garments_rank0
import motions
import people_art
import sheets
import solid
import villagers
from people_art import SHEETS, STACK, Posed
from preview_people import Wardrobe

CLOTHES = [[*(draw.__name__ for draw in (gloves, boots, *cloak)), helmet, "beard_full"]
           for gloves, boots, cloak, helmet in zip(people_art.GLOVES, people_art.BOOTS, people_art.CLOAKS, ("iron_helmet", "militia_helmet", "greywatch_helmet"))]
HELD = {"one_handed": ["iron_sword", "wooden_shield"], "dual": ["iron_sword", "iron_sword_offhand"], "two_handed": ["great_axe"], "spear": ["old_spear"], "spear_shield": ["greywatch_spear", "wooden_shield"],
        "bow": ["short_bow"], "staff": ["tall_staff"]}
FRAMES = [frame for frame in motions.frames() if frame[0] in people_art.SETS]


def shown(picture):
    return picture[..., 3] > 0


def shut_in(is_shown):
    """The clear pixels from which no way over clear pixels leads to the canvas's edge."""
    outside = np.pad(np.zeros_like(is_shown), 1, constant_values=True)
    is_clear = np.pad(~is_shown, 1, constant_values=True)
    while True:
        wider = outside.copy()
        wider[1:] |= outside[:-1]
        wider[:-1] |= outside[1:]
        wider[:, 1:] |= outside[:, :-1]
        wider[:, :-1] |= outside[:, 1:]
        wider &= is_clear
        if np.array_equal(wider, outside):
            return (is_clear & ~outside)[1:-1, 1:-1]
        outside = wider


def mismatch(frame, armor, clothes):
    """The share of a dressed figure where the stacked layers show another layer than the figure drawn in one piece.

    A rim of one pixel around each patch is let pass: thick clothes reach a little over what is in front of the bare body.
    """
    posed = Posed(motions.pose(*frame))
    names = sorted(["body_male", armor, *clothes, *HELD[frame[0]]], key=lambda name: STACK.index(SHEETS[name].layer))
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
        named += {piece["sheet"] for villager in villagers.VILLAGERS for piece in villager["outfit"]}
        self.assertEqual(sorted(named), sorted(SHEETS))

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
                    pixels, _, _ = sheets.trimmed(people_art.layer(name, "one_handed", clip, i))
                    outlines.add((pixels.shape, shown(pixels).tobytes()))
            self.assertEqual(len(outlines), 1, name)

    def test_a_face_that_is_seen_has_eyes(self):
        for kind in figure.WIDTHS:
            for motion_set, clip in (("one_handed", "idle"), ("one_handed", "spin"), ("one_handed", "die")):
                for i in range(motions.CLIPS[motion_set][clip]):
                    shape, stand = Posed(motions.pose(motion_set, clip, i)).figure(kind)
                    axes = shape.whole()[1]
                    facing = (shape.head if axes is None else axes @ shape.head)[2, 2]
                    painted = solid.render(stand.parts, figure.face(shape, stand.parts))
                    head = next(n for n, part in enumerate(stand.parts) if part.name == "head")
                    eyes = (painted.color[painted.owner == head][:, :3] == figure.EYE).all(1).sum()
                    self.assertEqual(eyes > 2, facing > -.2, (kind, clip, i, eyes))

    def test_hair_and_headgear_leave_the_eyes_open(self):
        for clip, i in (("idle", 0), ("die", 1), ("die", 2), ("die", 3)):
            posed = Posed(motions.pose("one_handed", clip, i))
            for kind, hairstyles in garments.HAIRSTYLES.items():
                is_eye = (posed.layer(f"body_{kind}")[..., :3] == figure.EYE).all(2)
                self.assertGreater(is_eye.sum(), 0, (clip, i, kind))
                for draw in (*hairstyles, *people_art.HEADGEAR):
                    is_open = is_eye & ~shown(posed.layer(draw.__name__))
                    self.assertGreaterEqual(is_open.sum(), is_eye.sum() / 2, (clip, i, kind, draw.__name__))

    def test_headgear_leaves_no_gap_round_the_face(self):
        """A clear pixel shut in between a cap's flap and the face shows the ground."""
        for clip in ("idle", "ready", "walk"):
            for i in range(motions.CLIPS["one_handed"][clip]):
                posed = Posed(motions.pose("one_handed", clip, i))
                armor = shown(posed.layer("cloth_armor"))
                for kind in figure.WIDTHS:
                    dressed = shown(posed.layer(f"body_{kind}")) | armor
                    for draw in people_art.HEADGEAR:
                        gaps = shut_in(dressed | shown(posed.layer(draw.__name__))) & ~shut_in(dressed)
                        self.assertEqual(gaps.sum(), 0, (clip, i, kind, draw.__name__))

    def test_a_lying_head_is_lit_on_the_forehead(self):
        for kind in figure.WIDTHS:
            shape, stand = Posed(motions.pose("one_handed", "die", 3)).figure(kind)
            painted = solid.render(stand.parts, figure.face(shape, stand.parts))
            head = next(i for i, part in enumerate(stand.parts) if part.name == "head")
            origin, axes = shape.whole()
            middle, crown = (solid.project(origin + axes @ (shape.head_center + shape.head @ np.array((0, y, 0)))) for y in (0, 9))
            is_lightest = (painted.owner == head) & (painted.color[..., 0] == painted.color[painted.owner == head][:, 0].max())
            self.assertGreater((np.where(is_lightest)[1].mean() - middle[0]) * (crown[0] - middle[0]), 0, kind)

    def test_the_cheeks_of_a_face_are_even(self):
        """The skin between the near ear and the eye has one tone: shading by volume blows the cheek up."""
        for kind in figure.WIDTHS:
            shape, stand = Posed(motions.pose("one_handed", "idle", 0)).figure(kind)
            painted = solid.render(stand.parts, figure.face(shape, stand.parts)).color
            column, row = solid.project(shape.head_center)
            self.assertEqual(len({tuple(tone) for tone in painted[row + 4:row + 7, column - 6:column - 2, :3].reshape(-1, 3)}), 1, kind)

    def test_nothing_sticks_out_at_a_womans_temple(self):
        """From the hairline down the far edge of the bare head only goes in, one pixel at a time."""
        shape, stand = Posed(motions.pose("one_handed", "idle", 0)).figure("female")
        picture = solid.render(stand.parts)
        _, row = solid.project(shape.head_center)
        far_edge = [int(np.where(line >= 0)[0].max()) for line in picture.owner[row - 4:row + 9]]
        self.assertTrue(set(np.diff(far_edge)) <= {0, -1}, far_edge)

    def test_the_skin_is_light_enough_for_a_tint(self):
        for kind in figure.WIDTHS:
            shape, stand = Posed(motions.pose("one_handed", "idle", 0)).figure(kind)
            picture = solid.render(stand.parts, figure.face(shape, stand.parts))
            head = next(i for i, part in enumerate(stand.parts) if part.name == "head")
            self.assertGreater(np.median(picture.color[picture.owner == head][:, :3].max(1)), 204, kind)

    def test_no_leg_comes_through_the_skirt(self):
        """Above the hem a leg may only show at the slit between two folds."""
        for frame in [frame for frame in FRAMES if frame[1] in ("ready", "walk", "attack")]:
            shape = figure.Figure(motions.pose(*frame))
            for draw, hem in ((garments.cloth_armor, 7.8), (garments.iron_armor, 8.6), (garments_rank0.militia_robe, 4.2), (garments_rank0.greywatch_robe, 3.8)):
                parts = draw(shape)
                depth, owner = solid.trace(parts)
                is_leg = np.array([part.name == "leg" for part in parts] + [False])[owner]
                height = (solid.RAYS[is_leg] + depth[is_leg][:, None] * solid.INTO)[:, 1]
                self.assertLessEqual((height > hem + .5).sum(), 2, (*frame, draw.__name__))

    def test_layers_stack_into_the_whole_figure(self):
        frames = FRAMES[::3]
        armors = [people_art.ARMOR[k % len(people_art.ARMOR)].__name__ for k in range(len(frames))]
        clothes = [CLOTHES[k % len(CLOTHES)] for k in range(len(frames))]
        with ProcessPoolExecutor() as pool:
            for frame, armor, share in zip(frames, armors, pool.map(mismatch, frames, armors, clothes, chunksize=4)):
                limit = .05 if frame[:2] == ("spear_shield", "bash") else .035     # plates under a cloak stick out most there
                self.assertLess(share, limit, (*frame, armor))


class SheetsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.wardrobe = Wardrobe()
        cls.manifest = cls.wardrobe.manifest

    def test_a_frame_read_back_is_its_layer(self):
        for frame in (("one_handed", "walk", 1), ("dual", "attack", 4), ("two_handed", "spin", 3), ("bow", "die", 3)):
            posed = Posed(motions.pose(*frame))
            for name, sheet in SHEETS.items():
                if frame[1] in sheet.clips(frame[0]):
                    np.testing.assert_array_equal(self.wardrobe.layer(name, *frame), posed.layer(name), str((name, *frame)))

    def test_every_frame_of_every_clip_is_named(self):
        for name, entry in self.manifest["sheets"].items():
            self.assertEqual(tuple(entry["frames"]), SHEETS[name].sets, name)
            for motion_set, clips in entry["frames"].items():
                self.assertEqual({clip: len(indices) for clip, indices in clips.items()}, SHEETS[name].clips(motion_set), name)

    def test_only_a_cloak_or_a_weapon_behind_the_body_leaves_a_frame_empty(self):
        for name, entry in self.manifest["sheets"].items():
            x, y = np.array([sprite["rect"][:2] for sprite in entry["sprites"] if sprite["rect"][2:] == [1, 1]] or np.zeros((0, 2)), int).T
            has_empty = (self.wardrobe.pixels(name)[-1 - y, x, 3] == 0).any()
            if not name.endswith("_cloak") and not name.endswith("_offhand"):
                self.assertFalse(has_empty, name)

    def test_sprites_are_named_after_their_first_frame(self):
        for name, entry in self.manifest["sheets"].items():
            first = {}
            for motion_set, clips in entry["frames"].items():
                for clip, indices in clips.items():
                    for i, index in enumerate(indices):
                        first.setdefault(index, f"{name}_{motion_set}_{clip}_{i}")
            self.assertEqual([sprite["name"] for sprite in entry["sprites"]], [first[i] for i in range(len(first))])

    def test_the_canvas_cuts_nothing_off(self):
        low, side, high = -solid.FOOT, solid.WIDTH // 2, solid.HEIGHT - solid.FOOT
        for entry in self.manifest["sheets"].values():
            for sprite in entry["sprites"]:
                (_, _, width, height), (left, below) = sprite["rect"], sprite["pivot"]
                self.assertTrue(-side < -left and width - left < side and low < -below and height - below < high, sprite["name"])

    def test_the_sheets_take_less_than_60_megabytes(self):
        self.assertLess(sum(self.wardrobe.pixels(name).nbytes for name in SHEETS), 60_000_000)


if __name__ == "__main__":
    unittest.main()
