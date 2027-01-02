"""The enemies, the duke's soldiers and their sheets: python3 -m unittest discover art/tests"""
import json
import math
import sys
import tempfile
import unittest
from concurrent.futures import ProcessPoolExecutor
from functools import cache
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import bandits
import creatures
import enemies_art
import figure
import folk
import forest_creatures
import looters
import motions
import people_art
import sheets
import solid

# Their radii in units (EnemyAsset.BodyRadius).
BEASTS = {"rat": .3, "big_rat": .42, "rat_king": .6, "wolf": .39, "fox": .33, "viper": .3, "wild_dog": .36, "young_boar": .28, "boar": .45,
          "spider": .39, "bear": .5, "pack_leader": .6}
CLIPS = {"idle": 4, "walk": 6, "attack": 5, "die": 4}
HOWLER, HOWL = "pack_leader", 5     # the one beast with a clip of its own, and its frames
SHUT = {("die", 2), ("die", 3)}      # the frames whose eyes are shut
CROWN_OFF = ("rat_king", "die", 3)     # the one frame in two pieces: the king and the crown that fell off him
FRAMES = [(name, clip, i) for name in BEASTS for clip, count in CLIPS.items() for i in range(count)] + [(HOWLER, "shout", i) for i in range(HOWL)]
LOOTERS = {"looter": "one_handed", "looter_surcoat": "one_handed", "looter_sack": "one_handed"}
BANDITS = {"bandit": "one_handed", "bandit_shaved": "one_handed", "bandit_bandana": "one_handed", "bandit_archer": "bow"}   # their sets of motions
SOLDIERS = {"soldier": "one_handed", "soldier_shield": "one_handed", "soldier_archer": "bow", "soldier_knight": "one_handed", "sergeant_bruna": "one_handed"}
PEOPLE = {**BANDITS, **LOOTERS, **SOLDIERS}
FOLK = {"marta": "one_handed", "hask": "two_handed"}
PERSON_CLIPS = ("idle", "ready", "walk", "attack", "die")


def troop(name):
    """The module that draws the beast."""
    return creatures if name in creatures.BEASTS else forest_creatures


def draw(name, clip, i):
    return troop(name).draw(name, clip, i)


@cache
def written():
    """The manifests' entries and the pixels of every sheet as enemies_art writes them, drawn once for all the tests."""
    entries, pixels = {}, {}
    with tempfile.TemporaryDirectory() as root:
        enemies_art.write(root)
        for path in Path(root).glob("*/*.manifest.json"):
            manifest = json.loads(path.read_text(encoding="utf-8"))
            assert manifest["pixelsPerUnit"] == 64, path.name
            entries.update(manifest["sheets"])
            for name in manifest["sheets"]:
                with Image.open(path.parent / f"{name}.png") as image:
                    pixels[name] = np.array(image)
    return entries, pixels


def read_back(name, clip, i):
    """A frame on the whole canvas, cut from its sheet."""
    entries, pixels = written()
    entry = entries[name]
    return sheets.unpacked(pixels[name], entry["sprites"][entry["clips"][clip][i]])


def lowest(name, clip, i, ramp=None):
    """The height of the lowest point the viewer sees, of all parts or of those of one ramp."""
    parts, _ = troop(name).model(name, clip, i)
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
            cls.drawn = dict(zip(FRAMES, pool.map(draw, *zip(*FRAMES))))
            cls.lowest = dict(zip(FRAMES, pool.map(lowest, *zip(*FRAMES))))
        cls.entries, _ = written()

    def test_each_beast_has_its_clips(self):
        for name in BEASTS:
            entry = self.entries[name]
            clips, hits, rates = CLIPS, {"attack": [2]}, {"idle": 4, "walk": 10, "attack": 10, "die": 8}
            if name == HOWLER:
                clips, hits, rates = clips | {"shout": HOWL}, hits | {"shout": [2]}, rates | {"shout": 8}
            self.assertEqual({clip: len(indices) for clip, indices in entry["clips"].items()}, clips, name)
            self.assertEqual(entry["hitFrames"], hits, name)
            self.assertEqual(entry["frameRates"], rates, name)

    def test_a_frame_read_back_is_its_drawing(self):
        for frame, drawing in self.drawn.items():
            np.testing.assert_array_equal(read_back(*frame), drawing, str(frame))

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
            x, y, width, height = self.entries[name]["frame"]
            self.assertAlmostEqual(width / (radius * math.sqrt(2) * 64), 1.5, delta=.1, msg=name)
            self.assertEqual(x, -width / 2, name)      # the box isn't mirrored with the beast
            rows = np.where(self.drawn[name, "idle", 0][..., 3].any(1))[0]
            ground = solid.HEIGHT - solid.FOOT
            self.assertEqual((y, y + height), (ground - rows[-1] - 1, ground - rows[0]), name)

    def test_the_wolf_and_the_king_are_wider_than_a_rat(self):
        rat, king, wolf = (self.entries[name]["frame"][2] for name in ("rat", "rat_king", "wolf"))
        self.assertAlmostEqual(king / rat, 2, delta=.15)
        self.assertAlmostEqual(wolf / rat, 1.3, delta=.065)

    def glow(self, frame):
        """The pixels of an eye that shine."""
        return (self.drawn[frame][..., None, :3] == list(creatures.GLOW.values())).all(-1).any(-1)


def frames_of(looks):
    return {(name, clip, i): read_back(name, clip, i) for name, motion_set in looks.items()
            for clip in PERSON_CLIPS for i in range(motions.CLIPS[motion_set][clip])}


class PeopleTests(unittest.TestCase):
    """The bandits and the soldiers: whoever stands on the people's skeleton."""

    @classmethod
    def setUpClass(cls):
        cls.entries, _ = written()
        cls.frames = frames_of(PEOPLE)

    def test_each_moves_as_a_person_with_its_weapon(self):
        for name, motion_set in PEOPLE.items():
            entry = self.entries[name]
            self.assertEqual({clip: len(indices) for clip, indices in entry["clips"].items()},
                             {clip: motions.CLIPS[motion_set][clip] for clip in PERSON_CLIPS}, name)
            self.assertEqual(entry["hitFrames"], {"attack": motions.HIT_FRAMES[motion_set]["attack"]}, name)
            self.assertEqual(entry["frameRates"], {clip: people_art.frame_rates(motion_set)[clip] for clip in PERSON_CLIPS}, name)

    def test_the_frame_is_a_persons_and_reaches_over_every_head(self):
        for name in PEOPLE:
            x, y, width, height = self.entries[name]["frame"]
            self.assertEqual((x, y, width, height), (-20.5, -5, 41, 59), name)
            for i in range(motions.CLIPS[PEOPLE[name]]["idle"]):
                top = np.where(self.frames[name, "idle", i][..., 3].any(1))[0][0]
                self.assertLessEqual(solid.HEIGHT - solid.FOOT - top, y + height, (name, i))

    def test_the_canvas_cuts_nothing_off(self):
        for frame, picture in self.frames.items():
            is_shown = picture[..., 3] > 0
            self.assertFalse(is_shown[[0, -1]].any() or is_shown[:, [0, -1]].any(), frame)

    def test_nothing_floats_apart_from_the_body(self):
        for frame, picture in self.frames.items():
            self.assertEqual(len(pieces(picture[..., 3] > 0)), 1, frame)


def is_of(picture, ramp):
    """The pixels of a bandit's picture that have a tone of the ramp."""
    tones = bandits.muted(solid.RAMPS[ramp].astype(np.uint8)[None])[0]
    return (picture[..., None, :3] == tones).all(-1).any(-1) & (picture[..., 3] > 0)


def is_pouch(part):
    return part.name == "pouch"


def is_tunic(part):
    return part.layer == "Armor" and part.ramp == "sand"


def shown(name, clip, i, is_wanted):
    """The pixels of the worn parts that is_wanted(part) picks, where nothing hides them."""
    look = bandits.LOOKS[name]
    shape = figure.Figure(motions.pose(look.motion_set, clip, i))
    parts = look.wear(shape)
    owner = solid.render(parts, stand=solid.Stand.of(figure.bare(shape))).owner
    return np.isin(owner, [k for k, part in enumerate(parts) if is_wanted(part)])


class FolkTests(unittest.TestCase):
    def test_each_only_stands_and_wears_the_dyed_clothes(self):
        entries, _ = written()
        for name, motion_set in FOLK.items():
            self.assertEqual({clip: len(indices) for clip, indices in entries[name]["clips"].items()}, {"idle": motions.CLIPS[motion_set]["idle"]}, name)
            for i in entries[name]["clips"]["idle"]:
                picture = read_back(name, "idle", i)
                self.assertEqual(len(pieces(picture[..., 3] > 0)), 1, (name, i))
            colors = {tuple(color) for color in read_back(name, "idle", 0)[..., :3].reshape(-1, 3)}
            self.assertTrue({tuple(tone) for tone in solid.RAMPS["undyed_madder"].astype(int)} & colors, name)

    def test_the_sheets_are_the_looks(self):
        self.assertEqual(set(folk.LOOKS), set(FOLK))


class BanditsTests(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.frames = frames_of(BANDITS | LOOTERS)

    def test_a_bandit_is_duller_and_darker_than_its_own_colors(self):
        """Everywhere: skin, clothes and weapon."""
        light = lambda color: color @ (.299, .587, .114)
        strength = lambda color: color.max(-1) - color.min(-1)
        for name in BANDITS | LOOTERS:
            bright = (bandits.LOOKS | looters.LOOKS)[name].drawn("idle", 0)
            is_shown = bright[..., 3] > 0
            bright, dull = (picture[is_shown][:, :3].astype(float) for picture in (bright, self.frames[name, "idle", 0]))
            self.assertTrue((light(dull) <= light(bright) * .9).all(), name)
            self.assertTrue((strength(dull) <= strength(bright) * .7 + 4).all(), name)

    def test_every_standing_looter_shows_what_it_stole(self):
        for name, loot in (("looter", "blue"), ("looter_surcoat", "gold"), ("looter_sack", "mantle")):
            for i in range(motions.CLIPS["one_handed"]["idle"]):
                self.assertGreater(is_of(self.frames[name, "idle", i], loot).sum(), 5, (name, i))

    def test_no_arrow_is_on_the_string_from_the_hit_frame_on(self):
        for i in range(motions.CLIPS["bow"]["attack"]):
            has_head = is_of(self.frames["bandit_archer", "attack", i], "steel").any()
            self.assertEqual(has_head, i < motions.HIT_FRAMES["bow"]["attack"][0], i)

    def test_every_standing_bandit_shows_its_red_kerchief(self):
        for name, motion_set in BANDITS.items():
            for i in range(motions.CLIPS[motion_set]["idle"]):
                self.assertGreater(is_of(self.frames[name, "idle", i], "scarf").sum(), 5, (name, i))

    def test_a_raised_knee_does_not_swallow_the_pouch(self):
        for clip, i in (("walk", 1), ("walk", 2), ("die", 0), ("die", 1), ("die", 2)):
            self.assertGreaterEqual(shown("bandit_archer", clip, i, is_pouch).sum(), 18, (clip, i))

    def test_the_pouch_is_shaded_and_darker_than_the_tunic(self):
        for name, clip, i in self.frames:
            if name == "bandit_archer":
                light = self.frames[name, clip, i][..., :3] @ (.299, .587, .114)
                pouch, tunic = (light[shown(name, clip, i, is_wanted)] for is_wanted in (is_pouch, is_tunic))
                self.assertLess(pouch.mean(), tunic.mean(), (clip, i))
                self.assertLess(pouch.max(), tunic.max(), (clip, i))
                self.assertGreater(len(np.unique(pouch.round())), 2, (clip, i))


if __name__ == "__main__":
    unittest.main()
