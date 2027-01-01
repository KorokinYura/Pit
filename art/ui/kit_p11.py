"""The UI kit's Plan 11 pieces: the group panel's Wiki button and the small slot of the wiki's drops, and the manifest
block `wiki` (v32). The places follow the mock Yura accepted. Same palette, bevels and glyph rules as kit.py."""
import numpy as np

import kit
from kit import GLYPH, GLYPH_DIM, GLYPH_GOLD, M, OUT, glyph_canvas, sides
from kit_m5 import STATES, from_rgba

# 20x20: a closed book standing upright, its spine at the left and its pages under the cover, a "?" on it. Closed, since
# button_skills is the open book.
GLYPH_WIKI = """
....................
...ooooooooooooo....
..oLLoLLLLLLLLLdo...
..oLmommmmmmmmmdo...
..oooommoooommmdo...
..oLmomoommoommdo...
..oLmommmmmoommdo...
..oLmommmmoommmdo...
..oLmommmoommmmdo...
..oLmommmmmmmmmdo...
..oLmommmoommmmdo...
..oooommmoommmmdo...
..oLmommmmmmmmmdo...
..oLmoddddddddddo...
..oLoooooooooooo....
..ooLLLLLLLLLLLo....
..odmmmmmmmmmmmo....
...ooooooooooooo....
....................
....................
"""


def button_wiki(state):
    """32x32, as kit_m5.button_quests: the square button with the book at (6, 6), 1 px lower when pressed."""
    c = kit.button_square(state)[0]
    g = glyph_canvas(GLYPH_WIKI, {"disabled": GLYPH_DIM, "hover": GLYPH_GOLD}.get(state, GLYPH))
    oy = 7 if state == "pressed" else 6
    m = g.rgba[..., 3] > 0
    c.rgba[oy:oy + 20, 6:26][m] = g.rgba[m]
    return c


def slot_small():
    """22x22: the slot's frame for a list: the dark outline and a 1 px bevel, lit at the top and left; its middle is clear."""
    return sides(22, 22, [OUT, M[4]], [OUT, M[3]], [OUT, M[2]], [OUT, M[2]])


def slot_small_back():
    """18x18 greys, tinted as slot_back: its texture cut to the small slot's middle, the dark ring kept."""
    a = np.array(kit.slot_back().rgba)[7:25, 7:25].copy()
    a[0, :] = a[-1, :] = a[:, 0] = a[:, -1] = (8, 8, 10, 255)
    return from_rgba(a)


def sprites():
    """(name, canvas, 9-slice border or None, note) for every sprite, in the manifest's order."""
    out = [(f"button_wiki{suffix}", button_wiki(state), None,
            f"32x32, Simple: the group panel's fourth header button ({state}): a closed book with a ?; opens or closes "
            "the wiki (B)") for state, suffix in STATES]
    return out + [
        ("slot_small", slot_small(), None, "22x22, Simple: a list's slot, over slot_small_back and the icon (wiki.slot)"),
        ("slot_small_back", slot_small_back(), None, "18x18 greys, tinted by rarity as slot_back; at (2, 2) inside slot_small")]


LINE = 12                                             # the scrolled details' step: every part sits on whole lines
LINK, KIND = [171, 194, 219], [149, 160, 184]
DETAILS_X, DETAILS_W, SCROLL_BAR_X = 182, 306, 308    # the scrolled column, and its scroll bar right of it


def text(x, y, color, **more):
    return {"x": x, "y": y, "h": LINE, "color": color, **more}


def rows(y, count, pitch, h, **parts):
    """A list under its search: whole rows, `count` of them on show, and the scroll bar at its right."""
    view = count * pitch
    return {"x": 4, "y": y, "w": 172, "h": view + 4, "sprite": "panel", "rows": count,
            "row": {"x": 2, "y": 2, "w": 156, "h": h, "pitch": pitch, "sprites": ["row", "row_hover", "row_selected"],
                    **parts},
            "scrollBar": {"x": 159, "y": 2, "w": 12, "h": view},
            "empty": {"x": 0, "y": 8, "w": 158, "h": LINE, "align": "center", "color": "disabled", "text": "Nothing found.",
                      "note": "the one text for a search and a category without entries"}}


def details(y, lines):
    return {"x": DETAILS_X, "y": y, "w": DETAILS_W, "h": lines * LINE, "step": LINE,
            "scrollBar": {"x": SCROLL_BAR_X, "y": 0, "w": 12, "h": lines * LINE},
            "note": "the scrolled column (PixelScroll, Step = step): its parts one under the other, each as many whole lines "
                    "high as it says, a text's lines 12 apart; the scroll bar stands beside the column, x and y from the "
                    "column's top left, only while the column is longer than h, its place always kept; a part with nothing "
                    "to say is left out, its header too"}


def search(y):
    return {"x": 4, "y": y, "w": 172, "h": 14, "note": "shop.search's look and rules; only open entries are found"}


def wiki_block():
    name = {"h": 20, "color": "text", "chosen": "chosen", "closed": "disabled", "right": 4,
            "note": "cut with an ellipsis, whole in a FullNameTip; a closed entry is '???' and can't be chosen"}
    row_slot = {"x": 2, "y": 1, "note": "wiki.slot"}
    return {
        "title": "Wiki", "w": 520, "h": 409,
        "coords": "x and y in the content rect (window.content), a list's parts in the list's, a detail's in the scrolled "
                  "column's part; w and h of the whole window",
        "firstPlace": {"anchor": "center", "note": "centered as the settings window, clear of the quest plate; WindowKind.Free"},
        "tabs": {"x": 0, "y": 0, "w": 80, "h": 16, "labels": ["Enemies", "Items"],
                 "sprites": ["tab", "tab_hover", "tab_active"]},
        "showAll": {"box": {"x": 434, "y": 1, "w": 12, "h": 12,
                            "sprites": ["checkbox", "checkbox_hover", "checkbox_disabled",
                                        "checkbox_on", "checkbox_on_hover", "checkbox_on_disabled"]},
                    "label": text(450, 1, "hotkey", text="Show all"),
                    "note": "over the body's right end, level with the tabs; only while WikiKnowledge.CanShowAll; the box and "
                            "its label one raycast area"},
        "body": {"x": 0, "y": 15, "w": 506, "h": 362, "sprite": "panel"},
        "slot": {"w": 22, "h": 22, "back": {"sprite": "slot_small_back", "x": 2, "y": 2}, "sprite": "slot_small",
                 "icon": {"x": 1, "y": 1, "w": 20, "h": 20, "note": "the item's icon, scaled from 32; under the frame"},
                 "unknown": {"text": "?", "color": "hotkey", "align": "center",
                             "note": "in place of the icon of a closed item; the back untinted (colors.emptySlot)"},
                 "note": "the small slot of the lists, the drops and the rare lists, its back tinted by the item's rarity; "
                         "a closed one has no tooltip"},
        "link": {"color": LINK, "hover": "chosen", "note": "a name that leads to an open entry; '???' is colors.text.disabled"},
        "enemies": {"search": search(19), "list": rows(37, 15, 22, 20, name={"x": 6, **name}), "details": details(21, 29)},
        "items": {"filter": {"x": 4, "y": 19, "pitch": 24, "note": "shop.filter's tabs, glyphs and tooltips, all eight; no label, as forge.craft.filter"},
                  "search": search(43),
                  "list": rows(59, 11, 28, 24, slot=row_slot, name={"x": 28, **name, "h": 24}),
                  "details": details(45, 27)},
        "nothingChosen": {"x": 0, "y": 0, "w": DETAILS_W, "h": LINE, "align": "center", "color": "disabled",
                          "texts": ["No enemies met yet.", "No items found yet."],
                          "note": "in the details' place while nothing is chosen: these while the tab has no open entry, "
                                  "else nothing"},
        "enemyHead": {"lines": 8, "picture": {"x": 0, "y": 0, "w": 112, "h": 92, "sprite": "portrait_back", "floor": 84,
                                              "note": "Look.Idle's first frame, still and at 1x, centered, its lowest row "
                                                      "at y = floor; cut by the frame when it is bigger"},
                      "name": text(120, 0, "title", w=186),
                      "kind": text(120, LINE, KIND), "killed": {"right": 0, "y": LINE, "h": LINE, "color": "success",
                                                                "format": "Killed: N", "widest": "Killed: 99,999,999"},
                      "stats": {"x": 120, "y": 2 * LINE, "w": 186, "pitch": LINE, "color": "text", "value": "digits",
                                "labels": ["Health", "Physical attack", "Magic attack", "Physical defense", "Magic defense",
                                           "Experience", "Gold"],
                                "note": "the value right aligned; an attack or gold the enemy hasn't got is left out"},
                      "note": "as many lines as the picture takes, or the stats when they are longer"},
        "itemHead": {"lines": 6, "slot": {"x": 0, "y": 0, "sprite": "slot_big", "back": "slot_big_back",
                                          "icon": {"x": 4, "y": 4, "w": 64, "h": 64}},
                     "name": {"x": 80, "y": 0, "w": 226, "h": LINE, "note": "the item card's name and color; cut with an "
                                                                            "ellipsis, whole in a FullNameTip"},
                     "card": {"x": 80, "y": LINE, "w": 226, "lineH": LINE,
                              "note": "the card's text under the name, wrapped to w, in its own colors"},
                     "note": "as many lines as the slot takes, or the card when it is longer"},
        "header": {"lines": 2, "x": 0, "y": 3, "w": DETAILS_W, "h": 18, "sprite": "row",
                   "label": text(6, 3, "hotkey"), "right": {"right": 6, "y": 3, "h": LINE, "color": "hotkey"},
                   "enemy": ["Behavior", "Helped by", "Found in", "Drops", "One of these, rarely"],
                   "item": ["Made at the forge", "Sold at", "Dropped by", "Quests", "Dismantling", "Used in"],
                   "note": "a part's header, two lines high with the room around it; right: 'Chance per kill' over Drops and "
                           "Dropped by, a rare list's chance over it ('?' while all of it is closed)"},
        "lines": {"x": 6, "w": 294, "pitch": LINE, "color": "text", "value": {"right": 0, "color": "digits"},
                  "dismantling": ["Dismantling equipment of rank 1 or higher gives it.",
                                  "Equipment that breaks while being enhanced gives it too."],
                  "noSource": {"text": "No known source.", "color": "disabled", "note": "right under the item's head"},
                  "note": "plain lines: behavior (one wrapped text, 'Fights alone.' in it when nobody helps), then a line "
                          "each: the helpers, places, the seller (no price, the card has it), who drops an item with the "
                          "chance, quests, the recipes it is used in; an enemy's or an item's name is a link, a place's "
                          "plain, a '???' too; the value of a closed enemy's drop is '?'"},
        "drops": {"lines": 2, "columns": 2, "pitchX": 154, "w": 152, "slot": {"x": 2, "y": 1}, "name": text(28, 6, LINK),
                  "value": {"right": 2, "y": 6, "h": LINE, "color": "text", "closed": {"text": "?", "color": "disabled"},
                            "widest": "x10-20  0.004%"},
                  "note": "a drop with its chance ('30%'), before it its count when that can be more than one ('x1-2  30%'); "
                          "or a recipe's ingredient with its count ('x2'); the name cut with an ellipsis first, whole in "
                          "a FullNameTip, the value never"},
        "rare": {"lines": 2, "columns": 13, "pitchX": 23, "slot": {"x": 2, "y": 1},
                 "note": "the slots of a rare list, closed ones with '?'; a click on an open one opens its item"}}
