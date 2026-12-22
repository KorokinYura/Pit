"""The UI kit's Plan 05 M3c pieces (Task 14g): the top bar, the characters icon, the hovered tab, the skills window's
category line (the Dual wield skill icon is icons.dual_wield). Same palette, bevels and 9-slice rules as kit.py (no wear, no
ornaments, Yura 2026-12-10)."""
import numpy as np

import kit
from kit import OUT, M, P_FILL, P_SHADOW, glyph_canvas, sides
from pix import Canvas


def top_bar():
    """The top bar's frame, 24x20, border 6 left/right, 5 top/bottom: the windows' 4 px metal and 1 px shadow on every
    side, a small rivet in each corner (the windows' 13 px brackets don't fit a 20 px bar), P_FILL inside."""
    w, h = 24, 20
    top = [OUT, M[3], M[1], OUT, P_SHADOW]
    left = [OUT, M[3], M[1], OUT, P_SHADOW]
    bottom = [OUT, M[1], M[2], OUT, P_FILL]
    right = [OUT, M[1], M[2], OUT, P_FILL]
    c = sides(w, h, top, left, bottom, right)
    c.rgba[5:h - 5, 5:w - 5, :3] = P_FILL
    c.rgba[5:h - 5, 5:w - 5, 3] = 255
    for x, y in ((1, 1), (w - 3, 1), (1, h - 3), (w - 3, h - 3)):
        kit.rivet(c, x, y)
    return c, dict(left=6, right=6, top=5, bottom=5)


PEOPLE = """
.oo..oo.
oLLooddo
oLmooddo
.oo..oo.
oLLmoddo
oLmmoddo
oLmmoddo
oooooooo
"""


def icon_characters():
    """8x8 (icon_gold's size): two figures side by side, the left one lit, the right one darker: the characters count."""
    pal = {"o": OUT, "L": (238, 228, 204), "m": (190, 176, 150), "d": (124, 110, 94)}
    return glyph_canvas(PEOPLE, pal, 8, 8)


def tab_hover():
    """kit.tab()'s normal look, lit a step (the pointer over a tab that isn't active); same size and border."""
    c, b = kit.tab(False)
    a = c.rgba.astype(int)
    lit = a[..., 3] > 0
    a[..., :3][lit] = np.minimum(255, (a[..., :3][lit] * 1.25 + 6)).astype(int)
    c.rgba[...] = a.astype(np.uint8)
    return c, b


def category_line():
    """8x2, border 1 left/right: a groove under a skills window category's name (a dark line, a lit one under it),
    Sliced along its width."""
    c = Canvas(8, 2)
    c.rgba[0, :, :3] = (16, 13, 14)
    c.rgba[1, :, :3] = (74, 66, 58)
    c.rgba[..., 3] = 255
    c.rgba[:, 0, 3] = c.rgba[:, -1, 3] = 120
    return c, dict(left=1, right=1, top=0, bottom=0)


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M3c sprite, in the manifest's order."""
    out = []
    cv, bd = top_bar()
    out.append(("top_bar", cv, bd, "the top bar's frame (Plan 05 Task 14h), Sliced; 20 px tall (34 in variant a)"))
    out.append(("icon_characters", icon_characters(), None, "8x8, left of the top bar's active/limit characters"))
    cv, bd = tab_hover()
    out.append(("tab_hover", cv, bd, "window tab under the pointer (not the active one)"))
    cv, bd = category_line()
    out.append(("category_line", cv, bd, "the skills window's line under a category's name, Sliced along its width"))
    return out
