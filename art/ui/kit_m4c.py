"""The UI kit's Plan 05 M4c pieces (Task 19a): the shop's list arrow, between a tab's left grid and its list. Everything
else the shop window on the lists shows reuses the kit: panel (the body the tabs join), tab / tab_hover / tab_active,
slot / slot_back / slot_hover / slot_disabled / slot_lock, scroll_track / scroll_thumb, text_field (the search field
and the sunken gold and total fields), icon_search, icon_gold and the button* text buttons. Same palette and glyph rules
as kit.py (a hand-made shape in the glyph tones, a dark outline, no wear, Yura 2026-12-10)."""
import numpy as np

from kit import GLYPH
from kit_m2 import _shade_mask
from pix import Canvas


def list_arrow():
    """16x16: a right arrow (from the left grid into the list) in the glyph tones, outlined, as enhance_arrow (13x11,
    the enhancement window's text-line arrow, unchanged) but a size up: a 4 px shaft and a head 12 px tall that ends in
    a 2 px tip, centered in the canvas with a 1 px outline round it."""
    m = np.zeros((16, 16), bool)
    m[6:10, 2:8] = True                      # the shaft: rows 6..9, columns 2..7
    for i in range(6):                       # the head: columns 8..13, narrowing by one row each side
        m[2 + i:14 - i, 8 + i] = True
    c = Canvas(16, 16)
    _shade_mask(c, m, GLYPH)
    return c


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M4c sprite, in the manifest's order."""
    return [("list_arrow", list_arrow(), None, "16x16, the shop window's arrow between a tab's left grid and its list "
             "(shop.arrow), Simple; the same on every tab, never pressed")]
