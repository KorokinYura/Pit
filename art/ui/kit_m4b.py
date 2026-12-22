"""The UI kit's Plan 05 M4b pieces (Task 17b): the search icon of the stash window's and the shop's Sell tab's search
field. Everything else these windows show reuses the kit: text_field / text_field_focus, the tabs (tab, tab_hover,
tab_active) as the sort buttons and the shop's tabs, slot / slot_back / slot_lock, skill_row / skill_row_hover as the
shop's rows, category_line under a rank header, scroll_track / scroll_thumb, button*, icon_gold, panel and window.
Same palette and glyph rules as kit.py (a hand-made bitmap, a dark outline, no wear, Yura 2026-12-10)."""
from kit import OUT, glyph_canvas

# A magnifier: a round lens (a lit rim, dark glass with a glint) at the top left, its wooden handle down to the bottom
# right; light from the top left, as every glyph.
MAGNIFIER = """
.oooo...
oLLmdo..
oLgsdo..
omssdo..
oddddo..
.ooooHo.
....oHHo
.....oHo
"""


def icon_search():
    """8x8 (icon_gold's size): a magnifier, left in the search field."""
    pal = {"o": OUT, "L": (238, 228, 204), "m": (190, 176, 150), "d": (124, 110, 94),
           "g": (150, 184, 196), "s": (52, 70, 84), "H": (176, 122, 64)}
    return glyph_canvas(MAGNIFIER, pal, 8, 8)


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M4b sprite, in the manifest's order."""
    return [("icon_search", icon_search(), None, "8x8, at the left inside a search field (stash.search, shop.search), "
             "vertically centered; the same in both field states")]
