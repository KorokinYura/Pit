"""People with one fixed look: the clothes and the weapon drawn in one picture with the body, on the people's skeleton and motions."""
from dataclasses import dataclass
from typing import Callable

import numpy as np

import figure
import motions
from solid import Stand, render


@dataclass(frozen=True)
class Look:
    motion_set: str
    skin: str           # of figure.SKIN_TONES
    wear: Callable      # figure.Figure -> the parts of all it wears and holds
    body: str = "male"

    def drawn(self, clip, i):
        """One frame on the whole canvas, as RGBA pixels."""
        shape = figure.Figure(motions.pose(self.motion_set, clip, i), self.body)
        stand = Stand.of(figure.bare(shape))
        picture = render(stand.parts, figure.face(shape, stand.parts)).color
        picture[..., :3] = picture[..., :3] * (np.array(figure.SKIN_TONES[self.skin]) / 255)
        worn = render(self.wear(shape), stand=stand).color
        is_worn = worn[..., 3] > 0
        picture[is_worn] = worn[is_worn]
        return picture
