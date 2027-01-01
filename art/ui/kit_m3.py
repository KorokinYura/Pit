"""The UI kit's Plan 05 M3 pieces (character windows, Task 11): the portrait's backdrop, the selected slot, the unload
button, the gold coin, the slider, the skills window's row, and the enhancement window's arrow, result marks and
place silhouettes. Same palette, bevels and 9-slice rules as kit.py and kit_m2.py (no wear, no ornaments, Yura
2026-12-10)."""
import numpy as np

import kit
from kit import OUT, P_DEEP, P_SHADOW, GOLD, GLYPH, GLYPH_DIM, GLYPH_GOLD, BUTTON, EQ, sides, glyph_canvas, _eq
from kit_m2 import _shade_mask
from pix import Canvas, rect, polygon, dilate


# ---- The inventory -------------------------------------------------------------------------------------------------

def portrait_back():
    """The recessed backdrop the character stands on, 24x24, border left/right/top 4, bottom 12: deeper than panel
    (shadowed top-left, lit bottom-right), near-black inside, and a floor along the bottom, a band of warm stone
    lit at its far edge and darker toward the viewer. Every row of the floor is one color, so it stretches sideways
    cleanly; the center is flat."""
    w = h = 24
    dark, light = (10, 8, 9), (62, 55, 49)
    c = sides(w, h, [dark, P_DEEP], [dark, P_DEEP], [light, P_SHADOW], [light, P_SHADOW])
    inner = (16, 13, 13)
    c.rgba[2:h - 2, 2:w - 2, :3] = inner
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    floor = [(26, 22, 21), (46, 40, 36), (40, 35, 32), (36, 31, 29), (33, 29, 27), (30, 26, 25), (28, 24, 23),
             (25, 22, 21), (22, 19, 19), (19, 16, 16)]                   # rows h-12 .. h-3: horizon line, then floor
    for i, col in enumerate(floor):
        c.rgba[h - 12 + i, 2:w - 2, :3] = col
    return c, dict(left=4, right=4, top=4, bottom=12)


def slot_selected():
    """The chosen scroll's mark, 36x36, over the slot's frame: the outline turned pale gold and gold corner brackets
    (5 px arms) just inside the bevel. Hover still shows under it, so a selected slot can also be hovered."""
    w = h = 36
    c = Canvas(w, h)
    pale = (255, 236, 170)
    for i in range(1, w - 1):
        for x, y in ((i, 0), (0, i), (i, h - 1), (w - 1, i)):
            c.fill_px(x, y, pale)
    for x0, y0, fx, fy in ((3, 3, 1, 1), (w - 4, 3, -1, 1), (3, h - 4, 1, -1), (w - 4, h - 4, -1, -1)):
        for d in range(5):
            c.fill_px(x0 + fx * d, y0, GOLD[0] if d < 3 else GOLD[1])
            c.fill_px(x0, y0 + fy * d, GOLD[0] if d < 3 else GOLD[1])
    return c


# A chest with an arrow going down into it: "put it all away" (the quick unload to the stash).
GLYPH_UNLOAD = """
....................
........oooo........
........oLdo........
........oLdo........
......oooLdooo......
......oLLmmddo......
.......oLmmdo.......
........oddo........
..oooooooooooooooo..
..oLLLLLLLLLLLLLmo..
..oLmmmmmmmmmmmmdo..
..oooooooooooooooo..
..oLmmmmmoommmmmdo..
..oLmmmmoGGommmmdo..
..oLmmmmoggommmmdo..
..oLmmmmmoommmmmdo..
..oLmmmmmmmmmmmmdo..
..oddddddddddddddo..
..oooooooooooooooo..
....................
"""


def baked(art, state):
    """A square button (32x32, kit.button_square) with a 20x20 glyph at (6, 6), 1 px lower when pressed; the hover
    glyph is gold, the disabled one dim (as M1's window buttons)."""
    c = kit.button_square(state)[0]
    base = {"disabled": GLYPH_DIM, "hover": GLYPH_GOLD}.get(state, GLYPH)
    pal = dict(base, G=GOLD[0] if state != "disabled" else GLYPH_DIM["L"],
               g=GOLD[2] if state != "disabled" else GLYPH_DIM["d"])
    g = glyph_canvas(art, pal)
    oy = 7 if state == "pressed" else 6
    m = g.rgba[..., 3] > 0
    c.rgba[oy:oy + 20, 6:26][m] = g.rgba[m]
    return c


COIN = """
..oooo..
.oLLLmo.
oLLmmmdo
oLmmmmdo
oLmmmddo
ommmdddo
.oddddo.
..oooo..
"""


def icon_gold():
    """8x8: a gold coin, lit top-left (the gold line under the bag)."""
    return glyph_canvas(COIN, {"o": OUT, "L": GOLD[0], "m": GOLD[1], "d": GOLD[2]}, 8, 8)


# ---- The stats window's sliders -------------------------------------------------------------------------------------

def slider_track():
    """The slider's groove, 16x8, border 3 left and right, 2 top and bottom: recessed like bar_back (dark top-left,
    lit bottom-right); the fill sits inside with a 2 px inset (4 px tall)."""
    dark, light = (12, 9, 11), (66, 56, 52)
    w, h = 16, 8
    c = sides(w, h, [OUT, dark], [OUT, dark], [OUT, light], [OUT, light])
    c.rgba[2:h - 2, 2:w - 2, :3] = (27, 22, 22)
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    c.rgba[0, 0] = c.rgba[0, w - 1] = c.rgba[h - 1, 0] = c.rgba[h - 1, w - 1] = 0
    return c, dict(left=3, right=3, top=2, bottom=2)


def slider_fill():
    """The slider's fill, 4x4, border 1 left and right: parchment gold, lit top, dark bottom (the part of the groove
    up to the thumb)."""
    c = Canvas(4, 4)
    for y, col in enumerate([(240, 214, 150), (206, 168, 96), (168, 128, 66), (120, 88, 44)]):
        c.rgba[y, :, :3] = col
    c.rgba[..., 3] = 255
    return c, dict(left=1, right=1, top=0, bottom=0)


def slider_thumb(state):
    """The slider's thumb, 7x12: a small bevelled plate (the buttons' tones) with a grip line down its middle; hover
    lights the bevel gold, pressed inverts it, disabled greys it."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w, h = 7, 12
    pressed = state == "pressed"
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low if not pressed else (78, 70, 62)])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    grip_light, grip_dark = (top, o) if not pressed else (low, o)
    for y in range(4, h - 4):
        c.fill_px(3, y, grip_dark)
        c.fill_px(2, y, grip_light if state != "disabled" else fill)
    return c


# ---- The skills window --------------------------------------------------------------------------------------------

SKILL_ROW = {
    # outer line, top light, fill, bottom shade
    "normal": ((22, 19, 19), (44, 39, 35), (32, 28, 26), (24, 21, 20)),
    "hover": (GOLD[2], (70, 61, 50), (42, 37, 33), (30, 26, 24)),
}


def skill_row(state):
    """A skill's row, 16x16, border 4: a 1 px line round a flat fill, lit along the top, shaded along the bottom
    (taller rows than the groups window's, so the edges are 2 px). Hover: a gold line and a lighter fill. Known and
    learnable rows look the same (the Learn button tells them apart)."""
    line, top, fill, low = SKILL_ROW[state]
    w = h = 16
    c = sides(w, h, [line, top], [line, fill], [line, low], [line, fill])
    c.rgba[2:h - 2, 1:w - 1, :3] = fill
    c.rgba[2:h - 2, 1:w - 1, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    return c, dict(left=4, right=4, top=4, bottom=4)


# ---- The enhancement window ---------------------------------------------------------------------------------------

def enhance_arrow():
    """13x11: a right arrow (now -> after one more level) in the glyph tones, outlined: a 3 px shaft and a head 9 px
    tall, drawn on 11x9 inside a 1 px outline."""
    m = np.zeros((11, 13), bool)
    m[4:7, 1:7] = True
    for i in range(5):                       # the head: columns 7..11, narrowing by one row each side
        m[1 + i:10 - i, 7 + i] = True
    c = Canvas(13, 11)
    _shade_mask(c, m, GLYPH)
    return c


RESULT = {
    "success": ((150, 226, 110), (82, 172, 70), (40, 112, 44)),
    "broken": ((246, 120, 96), (206, 56, 44), (132, 26, 26)),
    "kept": ((206, 202, 190), (150, 146, 138), (98, 95, 90)),
}


def _result_mask(kind):
    n = 10
    yy, xx = np.mgrid[0:n, 0:n]
    if kind == "success":                    # a check mark, 2 px strokes
        m = np.zeros((n, n), bool)
        for i in range(4):
            m[4 + i, 1 + i] = m[5 + i, 1 + i] = True
        for i in range(6):
            m[7 - i, 4 + i] = m[8 - i, 4 + i] = True
        return m
    if kind == "broken":                     # an X, 2 px strokes
        m = ((xx - yy >= -1) & (xx - yy <= 0)) | ((xx + yy >= 8) & (xx + yy <= 9))
        return m & (xx >= 1) & (xx <= 8) & (yy >= 1) & (yy <= 8)
    m = np.zeros((n, n), bool)               # kept: a bar, the item stays as it was
    m[4:6, 1:9] = True
    return m


def result_icon(kind):
    """12x12: an attempt's result, shaded and outlined: success a green check, broken a red X, kept (the stable
    scroll's failure: the item stays) a grey bar."""
    light, mid, dark = RESULT[kind]
    c = Canvas(12, 12)
    m = np.zeros((12, 12), bool)
    m[1:11, 1:11] = _result_mask(kind)
    _shade_mask(c, m, {"o": OUT, "L": light, "m": mid, "d": dark})
    return c


def slot_known():
    """The known recipe's overlay, 36x36: the success check (result_icon) in the slot's bottom-right corner (x 22..33,
    y 22..33), clear of the padlock (top right), the count (top left) and +N (bottom left)."""
    c = Canvas(36, 36)
    c.rgba[22:34, 22:34] = result_icon("success").rgba
    return c


def slot_item_place():
    """32x32 silhouette for the enhancement window's empty item place (any weapon or armor): the main hand's sword
    (slot_equip_main_hand) across a shield, a dark line between them, in the equipment silhouettes' greys (kit.EQ)."""
    n = 32
    c = Canvas(n, n)
    sh = polygon(n, n, [(9, 6), (28, 6), (28, 16), (24, 23), (18.5, 28), (13, 23), (9, 16)])
    _eq(c, sh)
    yy, xx = np.mgrid[0:n, 0:n]
    c.fill(sh & ((xx == 18) | (xx == 19)) & (yy > 8), EQ[3])
    c.fill(sh & ((yy == 13) | (yy == 14)) & (xx > 10) & (xx < 27), EQ[3])
    sword = kit.equip("main_hand")
    m = sword.rgba[..., 3] > 0
    c.fill(dilate(m, 1) & ~m & c.mask, kit.EQ_OUT)
    c.rgba[m] = sword.rgba[m]
    return c


def slot_scroll_place():
    """32x32 silhouette for the empty scroll place: an open scroll between two rolls, three lines of writing."""
    n = 32
    c = Canvas(n, n)
    sheet = rect(n, n, 9, 7, 22, 24)
    _eq(c, sheet, cuts=(0.15, 0.7, 0.95))
    for y in (11, 14, 17, 20):
        c.fill(rect(n, n, 11, y, 20 if y != 20 else 16, y), EQ[3])
    for y0 in (4, 24):
        roll = rect(n, n, 6, y0, 25, y0 + 3)
        c.fill(roll, EQ[1])
        c.fill(roll & (np.mgrid[0:n, 0:n][0] == y0), EQ[0])
        c.fill(roll & (np.mgrid[0:n, 0:n][0] == y0 + 3), EQ[2])
        c.fill(rect(n, n, 5, y0 + 1, 5, y0 + 2), EQ[2])
        c.fill(rect(n, n, 26, y0 + 1, 26, y0 + 2), EQ[3])
    return c


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M3 sprite, in the manifest's order."""
    out = []
    cv, b = portrait_back()
    out.append(("portrait_back", cv, b, "the inventory's backdrop behind the character, Sliced; a floor band along "
                "its bottom 12 px (the feet stand on it, inventory.portrait)"))
    out.append(("slot_selected", slot_selected(), None, "overlay the slot's size, over its frame: the chosen scroll in "
                "the enhancement window (a pale gold outline, gold corner brackets)"))
    for state in ("normal", "hover", "pressed", "disabled"):
        suffix = "" if state == "normal" else f"_{state}"
        out.append((f"button_unload{suffix}", baked(GLYPH_UNLOAD, state), None,
                    "the inventory's unload button, 32x32, a chest with an arrow into it baked in; Button sprite swap; "
                    "always enabled in M3 (unloading works from anywhere); _disabled kept for a later rule"))
    out.append(("icon_gold", icon_gold(), None, "8x8 gold coin, left of the gold amount under the bag"))
    cv, b = slider_track()
    out.append(("slider_track", cv, b, "the slider's groove, Sliced along its width, 8 px tall; the fill inside with "
                "a 2 px inset (4 px tall)"))
    cv, b = slider_fill()
    out.append(("slider_fill", cv, b, "the slider's fill up to the thumb, Sliced along its width only: always 4 "
                "px tall"))
    for state in ("normal", "hover", "pressed", "disabled"):
        suffix = "" if state == "normal" else f"_{state}"
        out.append((f"slider_thumb{suffix}", slider_thumb(state), None,
                    "the slider's thumb, 7x12, centered on the groove, on whole art pixels; Slider sprite swap"))
    for state in ("normal", "hover"):
        suffix = "" if state == "normal" else f"_{state}"
        cv, b = skill_row(state)
        out.append((f"skill_row{suffix}", cv, b, "a row of the skills window, Sliced; its parts as skills.row"))
    out.append(("enhance_arrow", enhance_arrow(), None, "13x11: between a bonus now and after one more level"))
    for kind, what in (("success", "a green check"), ("broken", "a red X: the item broke"),
                       ("kept", "a grey bar: failed, the item stays (stable scroll)")):
        out.append((f"result_{kind}", result_icon(kind), None, f"12x12, left of the result line: {what}"))
    out.append(("slot_item_place", slot_item_place(), None, "empty item place silhouette (a shield and a sword), on the "
                "icon rect (2, 2) of an empty slot, as slot_equip_<kind>"))
    out.append(("slot_scroll_place", slot_scroll_place(), None, "empty scroll place silhouette (an open scroll), on the "
                "icon rect (2, 2) of an empty slot"))
    return out
