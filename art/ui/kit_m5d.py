"""The UI kit's Plan 05 M5d pieces (Task 25a, decisions 71 to 81): the Debug button (the wrench, a square button like
button_hub, first in the group panel's header in the editor and development builds), the Debug window's layout (two
columns), and the group panel header's `tool` entry; manifest v19. Drawn from the drafts Yura saw (2026-12-18: 12:33
preview_m5d_v1 with the wrench on the top bar; 12:40 "as big as the hub button, left of the hub" -> preview_m5d_v2,
OK'd 12:43). Same palette, bevels and glyph rules as kit.py (no wear, Yura 2026-12-10).
"""
import math

import kit
from kit import GLYPH, GLYPH_DIM, GLYPH_GOLD, glyph_canvas


def wrench_glyph():
    """The 20x20 wrench (open end top right, a ring at the handle's end), from a mask: o the dark outline, L the lit
    top-left edge, d the shaded bottom-right edge, m the fill, as kit_m2's square buttons' glyphs."""
    n = 20

    def seg(px, py, ax, ay, bx, by):
        vx, vy = bx - ax, by - ay
        t = max(0.0, min(1.0, ((px - ax) * vx + (py - ay) * vy) / (vx * vx + vy * vy)))
        return math.hypot(px - (ax + t * vx), py - (ay + t * vy))

    cx, cy = 13.0, 6.5
    dx, dy = 1 / math.sqrt(2), -1 / math.sqrt(2)
    m = [[False] * n for _ in range(n)]
    for y in range(n):
        for x in range(n):
            px, py = x + 0.5, y + 0.5
            inside = seg(px, py, 4.0, 16.0, 11.0, 9.0) <= 1.75 or math.hypot(px - cx, py - cy) <= 4.7
            rx, ry = px - cx, py - cy
            if rx * dx + ry * dy > -0.8 and abs(-rx * dy + ry * dx) < 1.45:     # the jaw's slot
                inside = False
            if math.hypot(px - 4.0, py - 16.0) <= 2.6:                          # the ring
                inside = True
            if math.hypot(px - 4.0, py - 16.0) <= 0.9:                          # its hole
                inside = False
            m[y][x] = inside

    def ins(a, b):
        return 0 <= a < n and 0 <= b < n and m[b][a]

    rows = []
    for y in range(n):
        r = ""
        for x in range(n):
            if m[y][x]:
                r += "L" if not ins(x, y - 1) or not ins(x - 1, y) else ("d" if not ins(x, y + 1) or not ins(x + 1, y) else "m")
            else:
                r += "o" if any(ins(x + i, y + j) for i in (-1, 0, 1) for j in (-1, 0, 1)) else "."
        rows.append(r)
    return "\n" + "\n".join(rows) + "\n"


def button_debug(state):
    """32x32, as kit_m2.baked and kit_m5.button_quests: the square button with the wrench at (6, 6), 1 px lower when
    pressed, gold on hover."""
    c = kit.button_square(state)[0]
    pal = {"disabled": GLYPH_DIM, "hover": GLYPH_GOLD}.get(state, GLYPH)
    g = glyph_canvas(wrench_glyph(), pal)
    oy = 7 if state == "pressed" else 6
    mask = g.rgba[..., 3] > 0
    c.rgba[oy:oy + 20, 6:26][mask] = g.rgba[mask]
    return c


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M5d UI sprite, in the manifest's order."""
    out = []
    for state, suffix in (("normal", ""), ("hover", "_hover"), ("pressed", "_pressed")):
        out.append((f"button_debug{suffix}", button_debug(state), None,
                    f"32x32, Simple: the Debug button ({state}), a wrench; first in the group panel's header in the "
                    "editor and development builds only (groupPanel.header.tool); never disabled"))
    return out


# ---- The manifest's blocks (v19) --------------------------------------------------------------------------------------

def group_panel_update(group_panel):
    """v19: the Debug button's place in the header (decision 72, Yura 2026-12-18, 12:40)."""
    group_panel["header"]["tool"] = {
        "sprites": ["button_debug", "button_debug_hover", "button_debug_pressed"], "x": 0, "y": 0,
        "note": "hidden unless the dev tools show it (GroupPanelController.ShowTool, editor and development builds); "
                "shown, it stands at x 0 and the hub, groups and quests buttons (and the quests mark with its button) "
                "move one buttonPitch right: wrench, hub, groups, quests; the fourth's right edge passes the panel's "
                "128 by 6 px, over the map (Yura OK'd the draft, 12:43); tooltip 'Debug (<key>)', the key named "
                "through KeyNames"}
    return group_panel


def debug_block():
    W, H = 512, 352
    cw, ch = W - 14, H - 25 - 7                       # 498 x 320
    lw, gap = 196, 10
    rx = lw + gap                                     # 206
    rw = cw - rx                                      # 292
    cols, rows, pitch = 7, 3, 38
    grid_w = rw                                       # 292: the column's width, as the bag
    grid_h = 4 + rows * pitch + 2                     # 120
    bag_y = 110 + grid_h + 4                          # 234
    button = ["button", "button_hover", "button_pressed", "button_disabled"]
    return {
        "title": "Debug", "w": W, "h": H,
        "note": "352 tall since Plan 06 M4 Task 2 (the character's mana line, 14 px; was 338)",
        "coords": "x and y in the content rect (window.content); a column's parts in that column's rect (left at x 0, "
                  "right at its x); w and h of the whole window",
        "firstPlace": {"anchor": "right", "y": 22,
                       "note": "decision 71: WindowKind.Free, first place as the quests window's (the screen's right "
                               "edge under the top bar, UiConfig.FreeWindowFirstPlace); then where it was put"},
        "left": {
            "x": 0, "y": 0, "w": lw, "h": ch,
            "status": {"x": 0, "y": 0, "w": lw, "h": 12, "color": "digits", "format": "Tick N",
                       "widest": "Tick 999,999,999"},
            "quickStart": {"x": 0, "y": 16, "w": 92, "h": 16, "label": "Quick start", "sprites": button,
                           "offTips": ["Running.", "The watched group is already out."]},
            "training": {"x": 100, "y": 16, "w": 96, "h": 16, "label": "Complete training", "sprites": button},
            "speed": {"label": {"x": 0, "y": 38, "h": 16, "text": "Speed", "color": "text"},
                      "buttons": {"x": 48, "y": 38, "w": 28, "h": 16, "pitch": 30, "format": "xN",
                                  "sprites": button, "chosen": {"sprite": "button_pressed", "color": "chosen"},
                                  "note": "one per DevToolsConfig.Speeds (4 fit), ChoiceButtons"}},
            "gold": {"label": {"x": 0, "y": 58, "h": 16, "text": "Gold", "color": "text"},
                     "field": {"x": 48, "y": 58, "w": 70, "h": 16, "sprites": ["text_field", "text_field_focus"],
                               "text": {"x": 4, "color": "digits"},
                               "note": "a CountField capped at DevToolsConfig.MaxGiveGold"},
                     "button": {"x": 122, "y": 58, "w": 74, "h": 16, "label": "Add gold", "sprites": button}},
            "kill": {"x": 0, "y": 80, "w": 96, "h": 16, "label": "Kill enemies", "sprites": button,
                     "offTips": ["Watch a location.", "No enemies here."]},
            "heal": {"x": 100, "y": 80, "w": 96, "h": 16, "label": "Heal group", "sprites": button,
                     "offTips": ["Select a character.", "The group is in the village.", "Everyone is whole."]},
            "rejections": {
                "header": {"x": 0, "y": 104, "w": lw, "h": 16, "sprite": "row", "text": "Rejected commands",
                           "label": {"x": 6, "y": 2, "h": 12, "color": "hotkey"}},
                "panel": {"x": 0, "y": 122, "w": lw, "h": ch - 122, "sprite": "panel"},
                "row": {"x": 6, "y": 4, "w": lw - 12, "h": 12, "pitch": 14, "color": "hotkey", "newest": "text"},
                "rows": 8, "empty": {"x": 6, "y": 4, "w": lw - 12, "h": 12, "text": "None.", "color": "disabled"},
                "note": "DevToolsConfig.RejectionCount lines (at most rows; Yura 2026-12-18: the last 8), newest "
                        "first (the newest in colors.text.text, the rest hotkey), each cut with an ellipsis and whole "
                        "in its tooltip; the panel reaches the column's bottom"},
        },
        "right": {
            "x": rx, "y": 0, "w": rw, "h": ch,
            "name": {"x": 0, "y": 0, "w": 150, "h": 12, "color": "title",
                     "note": "the selected character's name, cut with an ellipsis, whole in its tooltip"},
            "classLevel": {"right": 0, "y": 0, "w": 138, "h": 12, "align": "right", "color": "hotkey",
                           "format": "<class>, level N",
                           "note": "cut with an ellipsis, whole in its tooltip"},
            "xp": {"x": 0, "y": 14, "w": 156, "h": 12, "color": "digits", "format": "XP a / b",
                   "widest": "XP 99,999,999 / 99,999,999"},
            "hp": {"x": 160, "y": 14, "w": rw - 160, "h": 12, "color": "digits", "format": "HP c / d",
                   "dead": "HP: dead", "widest": "HP 99,999 / 99,999"},
            "mp": {"x": 160, "y": 28, "w": rw - 160, "h": 12, "color": "digits", "format": "MP e / f",
                   "widest": "MP 99,999 / 99,999", "note": "empty for a dead character"},
            "empty": {"x": 0, "y": 0, "w": rw, "h": 12, "color": "disabled", "text": "No character selected.",
                      "note": "with nobody selected: this line in place of the five above; off (button_disabled, the "
                              "field's text dim, the tip 'Select a character.'): the XP field, Add XP, To next level; "
                              "the slots dimmed (slot_disabled), a click gives nothing; the filter tabs, the search "
                              "and the count stay live; the bag panel says the same line"},
            "giveXp": {"label": {"x": 0, "y": 44, "h": 16, "text": "XP", "color": "text"},
                       "field": {"x": 22, "y": 44, "w": 70, "h": 16, "sprites": ["text_field", "text_field_focus"],
                                 "text": {"x": 4, "color": "digits"},
                                 "note": "a CountField capped at DevToolsConfig.MaxGiveXp"},
                       "add": {"x": 96, "y": 44, "w": 64, "h": 16, "label": "Add XP", "sprites": button},
                       "next": {"x": 164, "y": 44, "w": 92, "h": 16, "label": "To next level", "sprites": button}},
            "filter": {"x": 0, "y": 66, "label": {"x": 194, "y": 5, "w": 96, "h": 12},
                       "note": "the shop's filter row (shop.filter: its tabs 22x22 every 24, glyphs, tints, the chosen "
                               "category's label in the game font) with its first tab at (x, y) and the label at "
                               "label's place relative to the row"},
            "search": {"x": 0, "y": 92, "w": 180, "h": 14,
                       "note": "the shop's search field (shop.search: sprites, icon, text, placeholder 'Search')"},
            "count": {"label": {"x": 190, "y": 91, "h": 16, "text": "Count", "color": "text"},
                      "field": {"x": 226, "y": 91, "w": 40, "h": 16, "sprites": ["text_field", "text_field_focus"],
                                "text": {"x": 4, "color": "digits"},
                                "note": "a CountField 1..DevToolsConfig.MaxGiveCount"}},
            "grid": {"x": 0, "y": 110, "w": grid_w, "h": grid_h, "sprite": "panel", "slotInset": 4, "pitch": pitch,
                     "slot": 36, "columns": cols, "rows": rows,
                     "scrollBar": {"x": grid_w - 14, "y": 4, "w": 12, "h": grid_h - 8},
                     "empty": {"x": 6, "y": 6, "w": grid_w - 26, "h": 12, "color": "disabled",
                               "texts": ["Nothing found.", "Nothing in this category."]},
                     "note": "every item of the content, alphabetical, filtered by the tab and the search as the "
                             "shop's Buy; a left click gives Count to the selected character; the tooltip ends "
                             "'Left click: give N'; slots dimmed (slot_disabled) with nobody selected"},
            "bag": {"header": {"x": 0, "y": bag_y, "w": rw, "h": 16, "sprite": "row", "text": "Bag",
                               "label": {"x": 6, "y": 2, "h": 12, "color": "hotkey"}},
                    "panel": {"x": 0, "y": bag_y + 18, "w": rw, "h": ch - bag_y - 18, "sprite": "panel"},
                    "row": {"x": 6, "y": 3, "w": rw - 26, "h": 12, "pitch": 12, "color": "text",
                            "format": "<display name> \u00d7N", "locked": " (locked)",
                            "note": "cut with an ellipsis, whole in its tooltip"},
                    "rows": 5, "scrollBar": {"x": rw - 14, "y": 2, "w": 12, "h": ch - bag_y - 18 - 4},
                    "empty": {"x": 6, "y": 3, "w": rw - 26, "h": 12, "text": "The bag is empty.",
                              "color": "disabled"}},
        },
    }
