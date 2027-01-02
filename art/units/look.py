"""People with one fixed look: the clothes and the weapon drawn in one picture with the body, on the people's skeleton and motions."""
from dataclasses import dataclass, field
from typing import Callable

import numpy as np

import figure
import motions
from solid import Stand, render


@dataclass(frozen=True)
class Look:
    motion_set: str
    skin: str           # of figure.SKIN_TONES, or a ramp of solid.RAMPS for a skin no person has
    wear: Callable      # figure.Figure -> the parts of all it wears and holds
    body: str = "male"
    pose: Callable = motions.pose               # (motion set, clip, i) -> how they stand
    face: dict = field(default_factory=dict)    # what figure.face is told beside the figure

    def drawn(self, clip, i):
        """One frame on the whole canvas, as RGBA pixels."""
        shape = figure.Figure(self.pose(self.motion_set, clip, i), self.body)
        tint = figure.SKIN_TONES.get(self.skin)
        skin = "skin_neutral" if tint else self.skin
        stand = Stand.of(figure.bare(shape, skin))
        picture = render(stand.parts, figure.face(shape, stand.parts, skin, **self.face)).color
        if tint:
            picture[..., :3] = picture[..., :3] * (np.array(tint) / 255)
        worn = render(self.wear(shape), stand=stand).color
        is_worn = worn[..., 3] > 0
        picture[is_worn] = worn[is_worn]
        return picture
