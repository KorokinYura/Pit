"""The renderer: python3 -m unittest discover art/tests"""
import sys
import unittest
from pathlib import Path

import numpy as np

sys.path.insert(0, str(Path(__file__).parents[1] / "units"))
import solid
from solid import Part, Stand, box, ellipsoid, render, vec

BALL = Part("steel", ellipsoid((0, 20, 0), (10, 10, 10)))
PLATE = Part("wood", box((0, 20, 14), (4, 4, 1)))       # nearer to the viewer than the ball


def is_drawn(picture):
    return picture.color[..., 3] > 0


class SolidTests(unittest.TestCase):
    def test_the_same_parts_give_the_same_pixels(self):
        self.assertEqual(render([BALL, PLATE]).color.tobytes(), render([BALL, PLATE]).color.tobytes())

    def test_the_canvas_is_made_of_whole_blocks(self):
        """The tracer leaves out the rows and columns past the last whole block."""
        self.assertEqual((solid.WIDTH % solid.BLOCK, solid.HEIGHT % solid.BLOCK), (0, 0))

    def test_the_outline_goes_around_the_shape(self):
        picture = render([BALL])
        ring = is_drawn(picture) & (picture.owner < 0)
        self.assertGreater(ring.sum(), 40)
        self.assertTrue((picture.color[ring] == (*solid.OUTLINE, 255)).all())

    def test_a_ball_is_lit_from_the_upper_left(self):
        picture = render([BALL])
        x, y = solid.project(vec(0, 20, 0))
        light = picture.color[..., :3].sum(-1).astype(int)
        self.assertGreater(light[y - 5, x - 5], light[y + 5, x + 5])

    def test_nothing_to_draw_gives_an_empty_picture(self):
        self.assertFalse(is_drawn(render([])).any())
        self.assertFalse(is_drawn(render([], stand=Stand.of([BALL]))).any())

    def test_a_layer_covers_what_the_whole_picture_shows_of_it(self):
        whole, layer = render([BALL, PLATE]), render([PLATE], stand=Stand.of([BALL]))
        np.testing.assert_array_equal(is_drawn(layer) & (layer.owner == 0), whole.owner == 1)
        np.testing.assert_array_equal(layer.color[is_drawn(layer)], whole.color[is_drawn(layer)])

    def test_the_stand_hides_a_layer_behind_it(self):
        behind = Part("wood", box((0, 20, -14), (4, 4, 1)))
        self.assertFalse(is_drawn(render([behind], stand=Stand.of([BALL]))).any())


if __name__ == "__main__":
    unittest.main()
