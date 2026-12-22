"""The UI kit's Plan 05 M4d pieces (Task 19d): the shop's category filter row under the shop's tabs. Eight 16x16
glyphs, one per category of ItemCategories.Row (All, Weapons, Armor, Jewelry, Consumables, "Scrolls, books", Materials,
Other; v2 adds Other and redraws every glyph), and the filter tab's own 22x22 toggle frame in three looks (plain, hovered, chosen). The kit's tab and button_square are a
tab and a push button, not a small toggle (decision 20), so the frame is drawn here. Same palette and glyph rules as
kit.py: hand-made bitmaps in the glyph tones (kit.GLYPH: L light, m mid, d dark) with a dark outline (o), light from
the top left, no wear (Yura 2026-12-10). The glyphs stand at one place in every look (3, 3); the window tints them
(Image.color, UiConfig's colors named in the manifest's shop.filter.glyph.tint), so they are drawn in the plain tones.
"""

from kit import GLYPH, OUT, BUTTON, glyph_canvas, sides

TAB = 22                           # the frame's side; fixed, not 9-sliced
GLYPH_SIZE = 16
GLYPH_AT = 3                       # the glyph's x and y inside the frame, the same in every look

# Hand-made 16x16 bitmaps: o outline, L light, m mid, d dark, '.' clear. v2 (Yura, 2026-12-13, 23:38: "some icons look
# crooked, redraw them"): every glyph redrawn; a symmetric object's silhouette is pixel-symmetric about the glyph's
# middle (x 7.5), which kit_m4d.glyph asserts for the names in SYMMETRIC.

# Four squares in a 2x2 grid, a 2 px gap between them; each lit on its top and left edge, dark on its bottom and right.
ALL = """
ooooooo..ooooooo
oLLLLLo..oLLLLLo
oLmmmdo..oLmmmdo
oLmmmdo..oLmmmdo
oLmmmdo..oLmmmdo
oLddddo..oLddddo
ooooooo..ooooooo
................
................
ooooooo..ooooooo
oLLLLLo..oLLLLLo
oLmmmdo..oLmmmdo
oLmmmdo..oLmmmdo
oLmmmdo..oLmmmdo
oLddddo..oLddddo
ooooooo..ooooooo
"""

# A sword pointing up and right at an even 45 degrees: a blade four lanes wide (two lit, a mid and a dark edge) to a
# point, a crossguard across it (lit toward its upper end), the grip and a round pommel at the bottom left.
WEAPONS = """
.............oo.
...........ooLmo
..........oLLmdo
.........oLLmdo.
....o...oLLmdo..
...oLo.oLLmdo...
...omLoLLmdo....
....omLLmdo.....
.....odmdo......
....omddmo......
...omdoodmo.....
..omdo..odo.....
.oLmo....o......
.omdo...........
..oo............
................
"""

# A cuirass from the front: two shoulder plates beside the neck, the arm holes cut under them, a ridge down the middle
# (lit left of it, dark right of it), a belt and the skirt plates flaring below it.
ARMOR = """
................
.ooooo....ooooo.
oLLLLLo..oLmmmdo
oLmmmmLooLmmmmdo
oLmmmmmLdmmmmmdo
.ooLmmmLdmmmdoo.
..oLmmmLdmmmdo..
..oLmmmLdmmmdo..
..oLmmmLdmmmdo..
..oLmmmLdmmmdo..
..oddddddddddo..
..oLLLmLdmmmdo..
.oLLmmmLdmmmddo.
.oLmmmmLdmmmmdo.
.oooooooooooooo.
................
"""

# A ring: a cut stone on top held by two prongs, a round band (lit at its upper left, dark at its lower right) round an
# open middle.
JEWELRY = """
......oooo......
.....oLLLmo.....
....oLLLmmdo....
.....ommddo.....
.....omoomo.....
....oLLLLmmo....
...oLLmmmmddo...
..oLLmoooommdo..
..oLmo....omdo..
..oLmo....omdo..
..oLmo....omdo..
..oLmo....omdo..
..oLmmoooomddo..
...ommmmmdddo...
....oddddddo....
.....oooooo.....
"""

# A round-bellied flask: a dark cork, the lip, a narrow neck and a round belly lit at its upper left.
CONSUMABLES = """
......oooo......
.....ommddo.....
.....oddddo.....
....oLLLmmdo....
.....ooLdoo.....
......oLdo......
....ooLLmdoo....
...oLLLmmmmdo...
..oLLLmmmmmmdo..
..oLLmmmmmmmdo..
..oLmmmmmmmmdo..
..oLmmmmmmmmdo..
..ommmmmmmmddo..
...ommmmmmddo...
....oddddddo....
.....oooooo.....
"""

# A straight scroll: a rolled edge at the top and at the bottom (each a cylinder lit on top), the sheet between them
# with two lines of writing.
SCROLLS = """
.oooooooooooooo.
oLLLLLLLLLLLLLLo
ommmmmmmmmmmmmmo
oddddddddddddddo
.oooooooooooooo.
..oLLLLLLLLLmo..
..oLmddddddLmo..
..oLLLLLLLLLmo..
..oLmdddddLLmo..
..oLLLLLLLLLmo..
.oooooooooooooo.
oLLLLLLLLLLLLLLo
ommmmmmmmmmmmmmo
oddddddddddddddo
.oooooooooooooo.
................
"""

# An ingot (v2, the coordinator's recommendation of 2026-12-13, where v1's ore chunk read as a rock): a bar in the
# map's iso view, its edges at the 2:1 slope, a lit top face, a mid long front face and a dark end.
MATERIALS = """
................
................
................
....oooo........
...oLLLLoo......
..omLLLLLLoo....
.ommmmLLLLLLoo..
.ommmmmmLLLLddo.
.ommmmmmmmddddo.
..oommmmmmdddddo
....oommmmddddo.
......oommddoo..
........oooo....
................
................
................
"""

# A small drawstring pouch (v2, decision 23's Other tab): a squat sack wider than its neck, gathered folds above a
# tied cord, the cord's end hanging over the sack's right shoulder; no cork, no glint and a flat top, unlike the flask.
OTHER = """
................
................
....oooooooo....
....oLmLmLdo....
.....oLmLdo.....
....oddddddo....
....oLLmLLdo....
...oLLmmmLmdo...
..oLLmmmmLmmdo..
.oLLmmmmmmLmmdo.
.oLmmmmmmmmmmdo.
.oLmmmmmmmmmmdo.
.oLmmmmmmmmmddo.
..ommmmmmmmmdo..
...oddddddddo...
....oooooooo....
"""

GLYPHS = {"filter_all": ALL, "filter_weapons": WEAPONS, "filter_armor": ARMOR, "filter_jewelry": JEWELRY,
          "filter_consumables": CONSUMABLES, "filter_scrolls": SCROLLS, "filter_materials": MATERIALS,
          "filter_other": OTHER}
# The glyphs of a symmetric object: their silhouette (every pixel not clear) is the same mirrored left to right. The
# sword lies on the diagonal and the ingot is seen from a corner, so neither is.
SYMMETRIC = ("filter_all", "filter_armor", "filter_jewelry", "filter_consumables", "filter_scrolls", "filter_other")
GLYPH_NOTES = {
    "filter_all": "a grid of four squares: every category",
    "filter_weapons": "a sword: Weapons (one- and two-handed weapons)",
    "filter_armor": "a cuirass: Armor (shields, helmets, armor, gloves, boots, cloaks)",
    "filter_jewelry": "a ring with a stone: Jewelry (rings, earrings, necklaces)",
    "filter_consumables": "a flask: Consumables (potions, bandages)",
    "filter_scrolls": "a scroll: Scrolls, books (enhancement scrolls, skill books)",
    "filter_materials": "an ingot: Materials (resources, parts)",
    "filter_other": "a drawstring pouch: Other (trophies, sold or brought to quests)",
}


def glyph(name):
    """A category's 16x16 glyph in the plain glyph tones; every row and column of the bitmap is checked, and a
    symmetric object's silhouette against its mirror image."""
    rows = GLYPHS[name].strip("\n").split("\n")
    assert len(rows) == GLYPH_SIZE and all(len(r) == GLYPH_SIZE for r in rows), name
    assert set("".join(rows)) <= set(".oLmd"), name
    if name in SYMMETRIC:
        assert all((r[x] == ".") == (r[GLYPH_SIZE - 1 - x] == ".") for r in rows for x in range(GLYPH_SIZE)), name
    return glyph_canvas(GLYPHS[name], GLYPH, GLYPH_SIZE, GLYPH_SIZE)


# The frame's looks: outline, top band, left band, bottom band, right band (outside in, two px each) and the fill.
# Plain and hovered are raised as the kit's text button (kit.BUTTON normal and hover: a lit top-left bevel, the hover's
# gold); chosen is recessed into the body's panel: the bevel inverted (dark at the top left, lit at the bottom right,
# as kit.panel), its fill darker than the plain one, so the chosen tab reads by its shape, not by a tint alone.
FRAMES = {
    "plain": (OUT, [BUTTON["normal"][1], BUTTON["normal"][4]], [BUTTON["normal"][2], BUTTON["normal"][5]],
              [BUTTON["normal"][3], BUTTON["normal"][6]], [BUTTON["normal"][3], BUTTON["normal"][5]],
              BUTTON["normal"][5]),
    "hover": (OUT, [BUTTON["hover"][1], BUTTON["hover"][4]], [BUTTON["hover"][2], BUTTON["hover"][5]],
              [BUTTON["hover"][3], BUTTON["hover"][6]], [BUTTON["hover"][3], BUTTON["hover"][5]],
              BUTTON["hover"][5]),
    "chosen": (OUT, [(13, 11, 12), (20, 17, 17)], [(13, 11, 12), (24, 21, 20)],
               [(104, 92, 78), (40, 36, 33)], [(84, 75, 66), (34, 31, 29)], (30, 27, 25)),
}


def frame(look):
    """22x22, Simple: the filter tab's frame; the corners cut as the kit's buttons. On a raised look the bottom's
    inner line runs the whole inner width, as the top's does (v2: sides() gave its first pixel to the left band, a notch
    at the lower left)."""
    o, top, left, bottom, right, fill = FRAMES[look]
    w = h = TAB
    c = sides(w, h, [o] + top, [o] + left, [o] + bottom, [o] + right)
    if look != "chosen":
        c.rgba[h - 3, 2:w - 2, :3] = bottom[1]
    c.rgba[3:h - 3, 3:w - 3, :3] = fill
    c.rgba[3:h - 3, 3:w - 3, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    for x, y in ((1, 1), (w - 2, 1), (1, h - 2), (w - 2, h - 2)):
        c.fill_px(x, y, o)
    return c


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M4d sprite, in the manifest's order."""
    out = []
    for name in GLYPHS:
        out.append((name, glyph(name), None, f"16x16 glyph, {GLYPH_NOTES[name]}; on a filter tab at ({GLYPH_AT}, "
                    f"{GLYPH_AT}) in every look, tinted by shop.filter.glyph.tint (plain or chosen)"))
    notes = {"plain": "the filter tab, not chosen: raised as the text button",
             "hover": "the filter tab under the pointer, not chosen: the hovered button's gold bevel",
             "chosen": "the chosen filter tab: recessed into the panel (the bevel inverted, a darker fill), "
                       "the same whatever the pointer does (ChoiceButton.Chosen)"}
    for look, suffix in (("plain", ""), ("hover", "_hover"), ("chosen", "_active")):
        out.append((f"filter_tab{suffix}", frame(look), None, f"22x22, Simple (fixed, not 9-sliced): {notes[look]}; "
                    "the glyph at (3, 3) in every look"))
    return out
