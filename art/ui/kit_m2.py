"""The UI kit's Plan 05 M2 pieces (groups): the group panel's header buttons and entry frame, the groups window's
tiles, rows, drop line, text field, mode toggles, small health bar and the "+" icon. Same palette, bevels and
9-slice rules as kit.py (no wear, no ornaments, Yura 2026-12-10)."""
from pix import Canvas
import kit
from kit import OUT, M, P_FILL, P_SHADOW, P_DEEP, GOLD, GLYPH, GLYPH_DIM, GLYPH_GOLD, BUTTON, sides, glyph_canvas

GLYPH_GROUPS = """
....................
....................
.....oooo...........
....oLLmmo..........
....oLmmdo..oooo....
....oLmmdo.oLLmmo...
.....oddo..oLmmdo...
....oLmmdo.oLmmdo...
...oLLmmmdo.oddo....
..oLmmmmmmdoLmmdo...
..oLmmmmmmdLLmmmdo..
..oLmmmmmmdmmmmmmdo.
..oLmmmmmmdmmmmmmdo.
..oLmmmmmmdmmmmmmdo.
..ooooooooommmmmmdo.
...........ooooooo..
....................
....................
....................
....................
"""

GLYPH_HUB = """
....................
.........oo.........
........oLmo........
.......oLLmmo.......
......oLLmmmmo......
.....oLLmmmmmmo.....
....oLLmmmmmmmmo....
...oLLmmmmmmmmmmo...
..oooooooooooooooo..
...oLmmmmmmmmmmdo...
...oLmooomoooomdo...
...oLmoLdmoLdomdo...
...oLmoddmoddomdo...
...oLmooomoooomdo...
...oLmmmmmmmmmmdo...
...oLmmmooommmmdo...
...oLmmmoLdommmdo...
...oLmmmoLdommmdo...
...oooooooooooooo...
....................
"""

# Target modes (design, combat: autobattle): focus (all on one target), defend (stay by the leader), spread (each
# its own target). Redrawn for Task 10g (Yura, 2026-12-11: small flaws in all three): mirror-symmetric, shaded
# top-left lit: focus a crosshair with four equal ticks and a square dot, defend a plain heater shield with a rim
# and a boss (no cross: it read as healing), spread three arrows fanning out of one hub; each side arrow
# is symmetric about its own 45 deg axis (equal head arms, the shaft on the diagonal through the head's corner).
GLYPH_FOCUS = """
.........oo.........
........oLmo........
........oLdo........
......oooLdooo......
.....oLLLddLLmo.....
....oLmddoomdmmo....
...oLmdoo..oommmo...
...oLdo......oLdo...
.oooLdo..oo..omdooo.
oLLLdo..oLmo..oLLLmo
omdddo..omdo..oLdddo
.oooLmo..oo..oLdooo.
...oLdo......oLdo...
...ommmoo..ooLmdo...
....ommLmooLLmdo....
.....omddLLdddo.....
......oooLdooo......
........oLdo........
........omdo........
.........oo.........
"""

GLYPH_DEFEND = """
..oooooooooooooooo..
.oLLLLLLLLLLLLLLLmo.
.oLmmmmmmmmmmmmmmdo.
.oLmddddddddddddmdo.
.oLmdmmmmoommmmdmdo.
.oLmdmmmoLmommmdmdo.
.oLmdmmoLmmmommdmdo.
.oLmdmoLmmmmmomdmdo.
.oLmdmommmmmdomdmdo.
.ommdmmommmdommdmdo.
..oLmdmmomdommdmdo..
..ommdmmmoommmdmdo..
...ommdmmmmmmdmdo...
....ommdmmmmdmdo....
.....ommddddmdo.....
......ommmmmdo......
.......ommmdo.......
........omdo........
.........oo.........
....................
"""

GLYPH_SPREAD = """
.........oo.........
........oLmo........
.......oLmmmo.......
......oLmmmmmo......
.....oLddmmdddo.....
......oooLdooo......
........oLdo........
.oooooo.oLdo.oooooo.
oLLLLLmooLdooLLLLLmo
oLmmmddooLdoomdmmmdo
oLmmdoo.oLdo.ooLmmdo
oLmdmmo.oLdo.oLmdmdo
oLdommmooLdooLmdoLdo
omdoommmoLdoLmdoomdo
.oo..ommLmmLmdo..oo.
......oLmmmmdo......
......oLmmmmdo......
......ommmmmdo......
.......omdddo.......
........oooo........
"""

GLYPHS = {"groups": GLYPH_GROUPS, "hub": GLYPH_HUB, "focus": GLYPH_FOCUS, "defend": GLYPH_DEFEND,
          "spread": GLYPH_SPREAD}


def baked(name, state):
    """A square button (32x32, kit.button_square) with a 20x20 glyph at (6, 6), 1 px lower when pressed. States:
    normal, hover, pressed, disabled, and active (a toggle that is on: the pressed bevel with the gold glyph)."""
    frame = "pressed" if state == "active" else state
    c = kit.button_square(frame)[0]
    gold_hover = GLYPH_GOLD if name in ("groups", "hub") else GLYPH   # a mode toggle's hover keeps a pale glyph, so
    pal = {"disabled": GLYPH_DIM, "hover": gold_hover, "active": GLYPH_GOLD}.get(state, GLYPH)  # only active is gold
    g = glyph(name, pal)
    oy = 7 if frame == "pressed" else 6
    m = g.rgba[..., 3] > 0
    c.rgba[oy:oy + 20, 6:26][m] = g.rgba[m]
    return c


TILE = {
    # outline, lit edge, shade edge, fill
    "normal": (OUT, M[3], M[1], (40, 35, 32)),
    "hover": (OUT, GOLD[1], M[2], (48, 42, 38)),
    "selected": (OUT, GOLD[0], GOLD[2], (54, 47, 41)),
}


def tile(state):
    """A tile of the groups window (a group, the Pool, the "+"), 24x24, border 6: a dark outline, a 2 px metal bevel
    (gold when hovered, bright gold when selected: the group whose settings show), a recessed 1 px shadow and a flat
    warm fill."""
    o, lit, shade, fill = TILE[state]
    w = h = 24
    c = sides(w, h, [o, lit, lit, P_DEEP], [o, lit, lit, P_DEEP], [o, shade, shade, P_FILL],
              [o, shade, shade, P_FILL])
    c.rgba[4:h - 4, 4:w - 4, :3] = fill
    c.rgba[4:h - 4, 4:w - 4, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    for x, y in ((1, 1), (w - 2, 1), (1, h - 2), (w - 2, h - 2)):
        c.fill_px(x, y, o)
    return c, dict(left=6, right=6, top=6, bottom=6)


ROW = {
    "normal": ((26, 23, 22), (38, 34, 31), (30, 27, 25)),
    "hover": ((60, 52, 42), (52, 46, 41), (42, 37, 34)),
    "selected": (GOLD[2], (62, 54, 44), (48, 42, 37)),
}


def row(state):
    """A character's row (the pool grid, the member list), 16x16, border 3: a 1 px line round a flat fill with a
    lighter top line; hover lifts it, selected adds a gold line."""
    line, top, fill = ROW[state]
    w = h = 16
    c = sides(w, h, [line, top], [line, fill], [line, fill], [line, fill])
    c.rgba[2:h - 1, 1:w - 1, :3] = fill
    c.rgba[2:h - 1, 1:w - 1, 3] = 255
    return c, dict(left=3, right=3, top=3, bottom=3)


def drop_line():
    """16x3, border 2 left and right: where a dragged member lands in the list; a gold line with a dark edge."""
    c = Canvas(16, 3)
    c.rgba[0, :, :3] = OUT
    c.rgba[1, :, :3] = GOLD[0]
    c.rgba[2, :, :3] = GOLD[2]
    c.rgba[..., 3] = 255
    c.rgba[0, 0, 3] = c.rgba[0, -1, 3] = c.rgba[2, 0, 3] = c.rgba[2, -1, 3] = 0
    return c, dict(left=2, right=2, top=1, bottom=1)


def bar_back_small():
    """A thin health track, 12x7, border 3 left/right, 2 top/bottom: the fill sits inside with a 2 px inset (3 px
    tall). The groups window's member rows."""
    dark, light = (12, 9, 11), (66, 56, 52)
    w, h = 12, 7
    c = sides(w, h, [OUT, dark], [OUT, dark], [OUT, light], [OUT, light])
    c.rgba[2:h - 2, 2:w - 2, :3] = (27, 20, 22)
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    c.rgba[0, 0] = c.rgba[0, w - 1] = c.rgba[h - 1, 0] = c.rgba[h - 1, w - 1] = 0
    return c, dict(left=3, right=3, top=2, bottom=2)


def bar_health_small():
    """The thin health fill, 4x3: bright top, red, dark bottom (Image Filled Horizontal or stretched)."""
    return kit._fill([(198, 46, 58), (150, 14, 38), (96, 6, 32)])


def group_entry(watched=False):
    """The group panel's frame round one group, 16x16, border 5: a slim metal frame (the window's metal, 3 px)
    round a translucent dark interior, so the field shows faintly through it. The watched group's frame is gold."""
    w = h = 16
    lit, shade = (GOLD[1], GOLD[2]) if watched else (M[3], M[1])
    c = sides(w, h, [OUT, lit, OUT], [OUT, lit, OUT], [OUT, shade, OUT], [OUT, shade, OUT])
    c.rgba[3:h - 3, 3:w - 3, :3] = P_SHADOW
    c.rgba[3:h - 3, 3:w - 3, 3] = 214
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    return c, dict(left=5, right=5, top=5, bottom=5)


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M2 sprite, in the manifest's order."""
    out = []
    for name, what in (("groups", "two figures: opens the groups window"), ("hub", "a house: the hub view")):
        for state in ("normal", "hover", "pressed", "disabled"):
            suffix = "" if state == "normal" else f"_{state}"
            out.append((f"button_{name}{suffix}", baked(name, state), None,
                        f"group panel header button, 32x32, the glyph ({what}) baked in; Button sprite swap"))
    for name, what in (("focus", "all on one target"), ("defend", "a shield: by the leader"),
                       ("spread", "three ways: each its own target")):
        for state in ("normal", "hover", "pressed", "active"):
            suffix = "" if state == "normal" else f"_{state}"
            out.append((f"mode_{name}{suffix}", baked(name, state), None,
                        f"target mode toggle ({what}), 32x32; active = the group's mode (pressed bevel, gold glyph)"))
    for state in ("normal", "hover", "selected"):
        suffix = "" if state == "normal" else f"_{state}"
        c, b = tile(state)
        out.append((f"tile{suffix}", c, b, "groups window tile (a group, the Pool, the +); selected: the group whose "
                    "settings show; text inset 6"))
        c, b = row(state)
        out.append((f"row{suffix}", c, b, "a character's row in the pool grid and the member list; text inset 4"))
    out.append(("icon_add", icon_add(), None, "16x16 glyph centered on the + tile"))
    c, b = drop_line()
    out.append(("drop_line", c, b, "where a dragged member lands in the list; Sliced along its width, 3 px tall"))
    for focused in (False, True):
        c, b = text_field(focused)
        out.append(("text_field" + ("_focus" if focused else ""), c, b,
                    "a text field (the group's name), Sliced; text inset 4; _focus while it has the keyboard"))
    c, b = bar_back_small()
    out.append(("bar_back_small", c, b, "thin health track, 7 px tall; the fill inside with a 2 px inset (3 px tall)"))
    out.append(("bar_health_small", bar_health_small(), None, "thin health fill, 3 px tall; Filled Horizontal or stretched"))
    for watched in (False, True):
        c, b = group_entry(watched)
        out.append(("group_entry" + ("_watched" if watched else ""), c, b,
                    "the group panel's frame round one group, Sliced, translucent inside; _watched: the watched group"))
    return out


# ---- Task 10c: Yura's review of M2 (2026-12-10) ------------------------------------------------------------------
import numpy as np  # noqa: E402
from pix import grid  # noqa: E402


def _shade_mask(c, mask, pal):
    """Fills a mask with the glyph tones: mid inside, light on its top and left edges, dark on its bottom and right
    edges, then a dark outline round it."""
    c.fill(mask, pal["m"])
    h, w = mask.shape
    pad = np.pad(mask, 1)
    left_out = ~pad[1:-1, :-2]
    top_out = ~pad[:-2, 1:-1]
    right_out = ~pad[1:-1, 2:]
    bottom_out = ~pad[2:, 1:-1]
    c.fill(mask & (right_out | bottom_out), pal["d"])
    c.fill(mask & (left_out | top_out), pal["L"])
    c.outline(pal["o"])


def house_mask():
    """A symmetric house on a 20x20 grid (center between columns 9 and 10): a roof of eight rows, eaves one column
    past the walls, walls nine rows tall."""
    m = np.zeros((20, 20), bool)
    for r in range(7):                       # roof rows 1..7: half width grows by one per row
        m[1 + r, 9 - r:11 + r] = True
    m[8, 2:18] = True                        # eaves
    m[9:18, 4:16] = True                     # walls
    return m


def glyph_hub(pal):
    c = Canvas(20, 20)
    m = house_mask()
    _shade_mask(c, m, pal)
    for x in range(2, 18):                   # the eave's dark underside, a line under the roof
        c.fill_px(x, 9, pal["o"]) if 4 <= x < 16 else None
    for x0 in (6, 12):                       # two windows, 2x2, mirrored
        for dx in range(2):
            for dy in range(2):
                c.fill_px(x0 + dx, 11 + dy, pal["o"])
    for x in range(9, 11):                   # the door, 2 wide, centered
        for y in range(14, 18):
            c.fill_px(x, y, pal["o"])
    return c


def glyph(name, palette=None):
    if name == "hub":
        return glyph_hub(palette or GLYPH)
    return glyph_canvas(GLYPHS[name], palette or GLYPH)


def icon_add():
    """16x16: a symmetric "+" (2 px bars, arms of 5 px round the 2x2 center), lit top left."""
    c = Canvas(16, 16)
    m = np.zeros((16, 16), bool)
    m[3:13, 7:9] = True
    m[7:9, 3:13] = True
    _shade_mask(c, m, GLYPH)
    return c


def close_button(state):
    """The window's close button, 11x11: the page buttons' plate with a symmetric X (two 1 px strokes from (3, 3) to
    (7, 7) and from (7, 3) to (3, 7), the same tones on both, a dark shadow pixel under each)."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w = h = 11
    pressed = state == "pressed"
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low if not pressed else (78, 70, 62)])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    pal = GLYPH_GOLD if state == "hover" else GLYPH
    oy = 1 if pressed else 0
    stroke = set()
    for i in range(5):
        stroke.add((3 + i, 3 + i + oy))
        stroke.add((7 - i, 3 + i + oy))
    for x, y in stroke:                      # shadow first, so a stroke pixel is never covered
        if (x, y + 1) not in stroke and y + 1 <= h - 3:
            c.fill_px(x, y + 1, pal["o"])
    for x, y in stroke:
        c.fill_px(x, y, pal["L"] if y - oy <= 4 else pal["m"])
    return c


def text_field(focused=False):
    """A text field (the group's name), 16x14, border 4: recessed, its rim whole on all four sides; focused: a gold
    rim (the same on every side), so nothing looks cut."""
    dark, light = (12, 9, 11), (66, 56, 52)
    w, h = 16, 14
    if focused:
        c = sides(w, h, [OUT, GOLD[2]], [OUT, GOLD[2]], [OUT, GOLD[2]], [OUT, GOLD[2]])
        inner = (30, 25, 24)
    else:
        c = sides(w, h, [OUT, dark], [OUT, dark], [OUT, light], [OUT, light])
        inner = (24, 20, 20)
    c.rgba[2:h - 2, 2:w - 2, :3] = inner
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    c.rgba[0, 0] = c.rgba[0, w - 1] = c.rgba[h - 1, 0] = c.rgba[h - 1, w - 1] = 0
    return c, dict(left=4, right=4, top=4, bottom=4)


CROWN = """
...........
o....o....o
oLo.oLo.oLo
oLmoLmmoLmo
oLmmmmmmmdo
oLRmmBmmRdo
oLmmmmmmmdo
odddddddddo
ooooooooooo
"""


def icon_crown():
    """11x9: the leader's gold crown (three points, a blue stone between two red ones)."""
    pal = {"o": OUT, "L": GOLD[0], "m": GOLD[1], "d": GOLD[2], "R": (200, 44, 44), "B": (70, 120, 220)}
    return glyph_canvas(CROWN, pal, 11, 9)


GEAR = """
...oo...
.oooLoo.
.oLmmdo.
ooLo.mdo
oLm..ddo
.oLmmdo.
.oodddo.
...oo...
"""

# Task 10d (Yura, 2026-12-11: the star said nothing): the effects toggle is an eye, open while a group's effects show,
# muted grey with a red slash across it while they are hidden.
EYE = """
........
........
..oooo..
.oLddLo.
oLdoodLo
.oLddmo.
..oooo..
........
"""

EYE_OFF = """
.......r
..ooooro
.oLddro.
oLdorrLo
.oLrrmo.
.orooo..
oro.....
r.......
"""


# The hidden-effects toggle: the eye in a muted grey (brighter than GLYPH_DIM so it reads at 12 px) and a red slash.
GLYPH_MUTED = {"o": (24, 19, 22), "L": (164, 158, 148), "m": (130, 126, 118), "d": (98, 95, 90)}
SLASH_RED = (214, 58, 48)


def small_button(glyph_art, state, off=False):
    """A 12x12 plate (the page buttons' bevel) with a 7 or 8 px glyph centered: the group entry's gear and effects
    toggle. off: the effects toggle while the effects are hidden (a dim glyph)."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w = h = 12
    pressed = state == "pressed"
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low if not pressed else (78, 70, 62)])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    pal = dict(GLYPH_MUTED if off else (GLYPH_GOLD if state == "hover" else GLYPH), r=SLASH_RED)
    g = glyph_canvas(glyph_art, pal, 8, 8)
    oy = 2 + (1 if pressed else 0)
    m = g.rgba[..., 3] > 0
    c.rgba[oy:oy + 8, 2:10][m] = g.rgba[m]
    return c


def bar_mana_small():
    """The thin mana fill, 4x3: bright top, blue, dark bottom."""
    return kit._fill([(78, 138, 210), (30, 82, 160), (8, 44, 104)])


EFFECT_RING = {"buff": (92, 172, 104), "debuff": (206, 72, 60)}


def effect_frame(kind):
    """12x12: a dark outline and a 1 px ring in the buff (green) or debuff (red) color round a transparent 10x10,
    where the effect's icon sits."""
    c = sides(12, 12, [OUT, EFFECT_RING[kind]], [OUT, EFFECT_RING[kind]], [OUT, EFFECT_RING[kind]],
              [OUT, EFFECT_RING[kind]])
    c.rgba[0, 0] = c.rgba[0, 11] = c.rgba[11, 0] = c.rgba[11, 11] = 0
    return c


EFFECTS = {
    # Battle cry: a gold war horn, the bell to the right.
    "battle_cry_fx": ("""
..........
..........
.......ooo
......oLmo
oo...oLmmo
oLoooLmmdo
.oLLmmmddo
..oddddddo
...oooooo.
..........
""", {"o": OUT, "L": GOLD[0], "m": GOLD[1], "d": GOLD[2]}),
    # Rage: a red flame with an orange and yellow core.
    "rage_fx": ("""
....o.....
...oRo....
...oRRo.o.
..oRYRooRo
..oRYYRoRo
.oRYWYYRRo
.oRYWWYYRo
.oRYYWYYRo
..oRRYYRo.
...ooooo..
""", {"o": OUT, "R": (196, 48, 36), "Y": (240, 140, 40), "W": (255, 222, 120)}),
    # Poison: a green drop.
    "poison": ("""
....oo....
...oLGo...
...oLGo...
..oLGGgo..
..oLGGgo..
.oLGGGggo.
.oLGGGggo.
.oGGGgggo.
..oggggo..
...oooo...
""", {"o": OUT, "L": (170, 232, 120), "G": (92, 176, 60), "g": (40, 110, 40)}),
}


def effect_icon(key):
    art, pal = EFFECTS[key]
    return glyph_canvas(art, pal, 10, 10)


def class_icon_warrior():
    """16x16: the warrior's roundel: a steel ring round a dark red disc with a silver sword point up, a gold guard."""
    c = Canvas(16, 16)
    yy, xx = grid(16, 16)
    d = np.sqrt((xx - 7.5) ** 2 + (yy - 7.5) ** 2)
    c.fill(d <= 7.6, OUT)
    c.fill(d <= 6.6, M[3])
    c.fill((d <= 6.6) & (xx + yy < 14), M[4])
    c.fill(d <= 5.5, (96, 30, 30))
    c.fill((d <= 5.5) & (xx + yy < 13), (128, 42, 38))
    for y in range(3, 10):                   # the blade, 2 px, lit on its left
        c.fill_px(7, y, (226, 224, 230))
        c.fill_px(8, y, (150, 148, 160))
    c.fill_px(7, 2, (226, 224, 230))
    for x in range(5, 11):                   # the guard
        c.fill_px(x, 10, GOLD[1] if x < 8 else GOLD[2])
    for y in (11, 12):                       # the grip and the pommel
        c.fill_px(7, y, (90, 60, 40))
        c.fill_px(8, y, (70, 46, 30))
    c.fill_px(7, 13, GOLD[1])
    c.fill_px(8, 13, GOLD[2])
    return c


def sprites_10c():
    """The Task 10c sprites (UI/), replacing button_hub*, icon_add, close*, text_field* and adding the rest."""
    out = []
    for state in ("normal", "hover", "pressed", "disabled"):
        suffix = "" if state == "normal" else f"_{state}"
        out.append((f"button_hub{suffix}", baked("hub", state), None,
                    "group panel header button, 32x32, a symmetric house baked in; Button sprite swap"))
    out.append(("icon_add", icon_add(), None, "16x16 symmetric + centered on the + tile"))
    for state in ("normal", "hover", "pressed"):
        suffix = "" if state == "normal" else f"_{state}"
        out.append((f"close{suffix}", close_button(state), None,
                    "window close button, 11x11, a symmetric X; at (w - 29, 4) from the window's top left"))
    for focused in (False, True):
        c, b = text_field(focused)
        out.append(("text_field" + ("_focus" if focused else ""), c, b,
                    "a text field, Sliced; text inset 4 left and right, vertically centered; the caret as tall as "
                    "the text; _focus: a whole gold rim"))
    out.append(("icon_crown", icon_crown(), None, "11x9: the group's leader, left of its name"))
    for state in ("normal", "hover", "pressed"):
        suffix = "" if state == "normal" else f"_{state}"
        out.append((f"button_small_gear{suffix}", small_button(GEAR, state), None,
                    "12x12: a group entry's gear: opens the groups window at the group's settings"))
        out.append((f"button_small_effects{suffix}", small_button(EYE, state), None,
                    "12x12: a group entry's toggle: effects shown (an open eye)"))
        out.append((f"button_small_effects_off{suffix}", small_button(EYE_OFF, state, off=True), None,
                    "12x12: the same toggle while the effects are hidden (the eye muted grey with a red slash)"))
    out.append(("bar_mana_small", bar_mana_small(), None, "thin mana fill, 3 px tall, in bar_back_small"))
    for kind in ("buff", "debuff"):
        out.append((f"effect_frame_{kind}", effect_frame(kind), None,
                    f"12x12 frame round an active effect's 10x10 icon at (1, 1), drawn over the icon's edge: {kind}"))
    return out
