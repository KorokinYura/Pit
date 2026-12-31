"""The UI kit's Plan 05 M5c pieces (Task 23a, decisions 60 to 70): the settings window's checkbox and category pointer,
the save message's layout, the top bar's gear place, and the path line's goal ring (a map sprite); plus the manifest
blocks `settings` and `message` and the grown `topBar` (v18). Drawn from the drafts Yura saw (2026-12-18: 02:08
preview_m5c_v1, 02:13 preview_m5c_v2 with the categories after his reference; 02:15 the line dashed, Off / Selected /
All). Same palette, bevels and glyph rules as kit.py (no wear, Yura 2026-12-10).
"""
import numpy as np

from kit import BUTTON, GLYPH, GLYPH_DIM, GLYPH_GOLD, sides, glyph_canvas
from kit_m5 import from_rgba

CHECK = """
.......o
......oL
.o...oLo
oLo.oLo.
.oLoLo..
..oLo...
...o....
"""
POINTER_GOLD = (226, 178, 84)
CHOSEN = [255, 214, 120]      # colors.text.chosen: a chosen choice's label and the chosen category (UiConfig.ChosenColor)


def checkbox(on, state="normal"):
    """12x12: a sunken box (the pressed button's bevel) on a dark field, a light tick when on; hover lights the low rim
    gold; disabled flattens the rim to the field's tone and dims the tick, so an off box reads as off too."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON["pressed"]
    rim = BUTTON["hover"][1] if state == "hover" else (92, 84, 74)
    if state == "disabled":
        rim = (52, 46, 42)
        top = left = (40, 35, 33)
    w = h = 12
    c = sides(w, h, [o, top], [o, left], [o, rim], [o, rim])
    c.rgba[2:h - 2, 2:w - 2, :3] = (28, 25, 24) if state == "disabled" else (34, 30, 28)
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    if on:
        pal = GLYPH_DIM if state == "disabled" else (GLYPH_GOLD if state == "hover" else GLYPH)
        g = glyph_canvas(CHECK, pal, 8, 7)
        m = g.rgba[..., 3] > 0
        c.rgba[3:10, 2:10][m] = g.rgba[m]
    return c


def category_pointer():
    """4x7: a small gold triangle pointing right, on the chosen category's row toward the panel."""
    a = np.zeros((7, 4, 4), np.uint8)
    for k in range(4):
        for y in range(3 - (3 - k), 3 + (3 - k) + 1):
            a[y, k] = (*POINTER_GOLD, 255)
    a[3, 3] = (255, 232, 160, 255)
    return from_rgba(a)


def path_goal():
    """15x8 (the ring's 7 rows and the shadow row under its bottom): an iso ring, white (tinted by PresentationConfig.PathColor), with a dark row under each lit pixel so it
    reads on light grass and on the road; drawn on the ground at the path's goal."""
    a = np.zeros((8, 15, 4), np.uint8)
    for i in range(-7, 8):
        dy = int(round(3.5 * (1 - abs(i) / 7.5) - 1e-9))
        for sgn in (-1, 1):
            y = 3 + sgn * dy
            x = 7 + i
            if a[y + 1, x, 3] == 0:
                a[y + 1, x] = (16, 11, 7, 150)
    for i in range(-7, 8):
        dy = int(round(3.5 * (1 - abs(i) / 7.5) - 1e-9))
        for sgn in (-1, 1):
            a[3 + sgn * dy, 7 + i] = (255, 255, 255, 255)
    return from_rgba(a)


STATES = (("normal", ""), ("hover", "_hover"), ("disabled", "_disabled"))


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M5c UI sprite, in the manifest's order."""
    out = []
    for on, name in ((False, "checkbox"), (True, "checkbox_on")):
        for state, suffix in STATES:
            out.append((f"{name}{suffix}", checkbox(on, state), None,
                        f"12x12, Simple: a check box, {'on' if on else 'off'} ({state}); the pressed bevel, "
                        "a light tick when on"))
    out.append(("category_pointer", category_pointer(), None,
                "4x7, Simple: the chosen category's pointer toward the panel (settings.categories.pointer)"))
    return out


def map_sprites():
    """(file relative to the Art root, canvas, note) for the path line's map sprites (not UI)."""
    return [("Paths/path_goal.png", path_goal(),
             "15x8 (the ring's 7 rows and its shadow row), the path's goal ring, white, tinted by PathColor / "
             "PathSelectedColor; GroundLayer at PathOrder; point, no compression, 64 pixels per unit as the map's "
             "sprites, pivot (0.5, 0.5625): the ring's center, 3.5 px under its top")]


def path_line():
    """The dashed path line's look (decision 70; Yura picked variant B, dashes, 02:15): drawn by PathLines as mesh quads,
    no sprite. Lengths in art pixels along the line (64 per world unit); PresentationConfig takes them as
    PathDashLength, PathGapLength and the colors as PathColor, PathSelectedColor, PathShadowColor."""
    return {"dash": 5, "gap": 3, "thickness": 2, "shadowOffset": 1,
            "color": [236, 226, 190, 220], "selectedColor": [250, 214, 120, 220], "shadowColor": [16, 11, 7, 110],
            "skipUnderFeet": 10, "goalClear": 4,
            "note": "dashes counted back from the goal so they stay put while the unit walks; the shadow is the same "
                    "dash 1 px lower, under it; skipUnderFeet and goalClear in art px leave the feet and the ring "
                    "clear; the selected character's line is selectedColor under All"}


# ---- The manifest's blocks (v18) --------------------------------------------------------------------------------------

def settings_block():
    W, H = 440, 302
    cw, ch = W - 14, H - 25 - 7                       # 426 x 270
    cat_w, cat_h, pitch = 96, 22, 24
    px = cat_w + 4
    pw = cw - px                                      # 326
    ph = ch - 26                                      # 244
    return {
        "title": "Settings", "w": W, "h": H,
        "coords": "x and y in the content rect (window.content); w and h of the whole window",
        "firstPlace": {"anchor": "center", "note": "decision 60: centered; WindowKind.Free (opens with any window)"},
        "categories": {"x": 0, "y": 0, "w": cat_w, "h": cat_h, "pitch": pitch,
                       "sprites": ["row", "row_hover", "row_selected"],
                       "label": {"x": 8, "h": cat_h, "color": "text", "chosen": "chosen"},
                       "pointer": {"x": cat_w - 10, "y": (cat_h - 7) // 2, "sprite": "category_pointer",
                                   "note": "on the chosen row only"},
                       "labels": ["Display", "Screen", "Game"],
                       "note": "one row per SettingsCatalog category, in order; the chosen one row_selected"},
        "panel": {"x": px, "y": 0, "w": pw, "h": ph, "sprite": "panel",
                  "title": {"x": 8, "y": 6, "h": 12, "color": "title", "note": "the category's name"},
                  "lines": {"x": 0, "y": 24, "w": pw, "h": ph - 24 - 2,
                            "note": "the sections' area, scrolled by PixelScroll when taller (scroll bar at its "
                                    "right edge, window.scroll)"},
                  "scrollBar": {"x": pw - 14, "y": 24, "w": 12, "h": ph - 24 - 4}},
        "section": {"header": {"x": 6, "w": pw - 12 - 14, "h": 18, "sprite": "row",
                               "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey"}},
                    "first": 22, "gap": 4,
                    "note": "a section is its header row, then its lines from 'first' below the header's top; the "
                            "next section starts 'gap' under the last line"},
        "line": {
            "pitch": 18, "h": 16,
            "label": {"x": 14, "h": 16, "color": "text", "off": "disabled"},
            "switch": {"box": {"x": 14, "y": 2, "w": 12, "h": 12,
                               "sprites": ["checkbox", "checkbox_hover", "checkbox_disabled",
                                           "checkbox_on", "checkbox_on_hover", "checkbox_on_disabled"]},
                       "label": {"x": 32},
                       "note": "the box and its label one raycast area: a click on either toggles"},
            "choice": {"right": 22, "w": 62, "wideW": 76, "gap": 3, "max": 3, "h": 16,
                       "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                       "chosen": {"sprite": "button_pressed", "color": "chosen"},
                       "note": "buttons right aligned to pw - right; w per button, wideW when a label needs it "
                               "(Fullscreen, Windowed); ChoiceButtons"},
            "stepper": {"right": 22, "w": 112, "h": 16,
                        "left": {"x": 0, "w": 15, "sprite": "pick_left",
                                 "states": ["pick_left_hover", "pick_left_pressed", "pick_left_disabled"]},
                        "box": {"x": 17, "w": 78, "sprite": "text_field", "align": "center", "color": "text"},
                        "rightArrow": {"x": 97, "w": 15, "sprite": "pick_right",
                                       "states": ["pick_right_hover", "pick_right_pressed", "pick_right_disabled"]},
                        "note": "the tavern's picker arrows, right aligned; values 'Every N min', 'Off'; a line that is "
                                "off shows both arrows disabled and the value in colors.text.disabled"},
            "note": {"x": 14, "h": 16, "color": "disabled",
                     "note": "a dim line of text (UiConfig.DisabledTextColor)"},
        },
        "bottom": {"y": ch - 20, "h": 20,
                   "reset": {"x": 0, "w": 112, "label": "Reset to defaults",
                             "note": "off while the open category equals its defaults"},
                   "leave": {"x": cw - 96 - 4 - 144, "w": 144, "label": "Save and leave to menu", "cantSave": "Leave to menu",
                             "note": "left of quit; neither in the main menu"},
                   "quit": {"right": 0, "w": 96, "label": "Save and quit", "cantSave": "Quit",
                            "note": "right aligned to the content's right"},
                   "sprites": ["button", "button_hover", "button_pressed", "button_disabled"]},
    }


def menu_block():
    states = ["button", "button_hover", "button_pressed", "button_disabled"]
    return {
        "coords": "x and y in a frame's rect, or in a row's for a row's parts; the frames in the middle of the screen",
        "title": {"label": "Pit", "scale": 4, "up": 130, "w": 200, "h": 56,
                  "note": "the game's name over the main frame, its middle this far over the screen's; colors.text.title"},
        "main": {"w": 180, "h": 180, "sprite": "window", "title": "Main menu",
                 "buttons": {"x": 14, "y": 34, "w": 152, "h": 22, "pitch": 27,
                             "labels": ["Continue", "New game", "Settings", "Credits", "Exit"], "sprites": states}},
        "slots": {"w": 454, "h": 254, "sprite": "window", "title": "New game",
                  "row": {"x": 7, "y": 25, "w": 440, "h": 34, "pitch": 38, "sprite": "row", "count": 5,
                          "number": {"x": 8, "color": "hotkey"},
                          "name": {"x": 28, "w": 152, "color": "text"},
                          "details": {"x": 28, "w": 152, "color": "hotkey"},
                          "date": {"x": 184, "w": 108, "color": "hotkey"},
                          "continue": {"x": 296, "y": 7, "w": 64, "h": 20, "label": "Continue"},
                          "newGame": {"x": 366, "y": 7, "w": 68, "h": 20, "label": "New game"}},
                  "back": {"x": 179, "y": 224, "w": 96, "h": 20, "label": "Back"}},
        "credits": {"w": 454, "h": 254, "sprite": "window", "title": "Credits",
                    "list": {"x": 7, "y": 25, "w": 424, "h": 190},
                    "scrollBar": {"x": 435, "y": 25, "w": 12, "h": 190},
                    "row": {"w": 424, "h": 34, "gap": 4, "sprite": "row",
                            "title": {"x": 8, "y": 2, "w": 188, "h": 16, "color": "text"},
                            "author": {"x": 8, "y": 16, "w": 188, "h": 16, "color": "hotkey"},
                            "license": {"x": 200, "y": 7, "w": 160, "h": 20},
                            "source": {"x": 364, "y": 7, "w": 54, "h": 20, "label": "Source"},
                            "changes": {"x": 8, "y": 32, "w": 408, "bottom": 4, "color": "hotkey"},
                            "note": "changes wrapped, the row as high as they need; without them h"},
                    "back": {"x": 179, "y": 224, "w": 96, "h": 20, "label": "Back"}},
        "settings": "the settings window without its ways out",
    }


def new_game_block():
    return {
        "coords": "x and y in the frame's rect, or in a card's or the drawing's for their parts; the frame in the middle of the screen, over the menu's background",
        "w": 706,
        "h": 470,
        "sprite": "window",
        "title": "New game",
        "classes": {
            "header": {"x": 7, "y": 25, "w": 414, "h": 18, "sprite": "row", "text": "Class"},
            "card": {
                "x": 7,
                "y": 45,
                "w": 414,
                "h": 94,
                "pitch": 97,
                "count": 3,
                "sprites": ["row", "row_hover", "row_selected"],
                "icon": {"x": 8, "y": 6, "w": 16, "h": 16},
                "name": {"x": 32, "y": 4, "w": 374, "h": 16},
                "lines": {"x": 32, "y": 20, "w": 374, "h": 16, "pitch": 13, "count": 2},
                "skills": {"x": 32, "y": 54, "w": 36, "h": 36, "pitch": 40},
                "note": "one per starter class; the lines are ClassAsset.Lines; a slot per skill the class starts with, without the basic attack"},
            "statsHeader": {"x": 7, "y": 336, "w": 414, "h": 18, "sprite": "row", "format": "<class>, level 1"},
            "stats": {
                "x": 13,
                "secondX": 220,
                "y": 356,
                "w": 195,
                "h": 16,
                "pitch": 12,
                "parts": ["Strength", "Dexterity", "Vitality", "Intelligence", "Wisdom", "Willpower", "MaxHealth", "PhysicalAttack", "MagicAttack", "PhysicalDefense", "MagicDefense"],
                "baseStats": 6,
                "note": "the tavern's numbers (tavern.classes.stats) in two columns: the first baseStats of the parts at x, the rest at secondX"}},
        "portrait": {
            "x": 427,
            "y": 25,
            "w": 272,
            "h": 262,
            "sprite": "panel",
            "scale": 2,
            "frame": {"x": 46, "y": -10, "w": 164, "h": 232},
            "note": "the 82x116 unit frame at scale 2, 8 left of the middle, so that every starter class's weapon fits whole",
            "plate": {"x": 32, "y": 243, "w": 208, "h": 16, "sprite": "row"}},
        "editor": {
            "x": 145,
            "y": 274,
            "note": "the tavern's name row and its rows of the look (tavern.editor, rowsHire), moved by this"},
        "bottom": {
            "back": {"x": 7, "y": 443, "w": 110, "h": 20, "label": "Back to the menu"},
            "message": {
                "x": 125,
                "y": 445,
                "w": 470,
                "h": 16,
                "note": "why the game was not begun, in the warning color, cut with an ellipsis and whole in its tooltip"},
            "begin": {"x": 603, "y": 443, "w": 96, "h": 20, "label": "Begin"}}}


def npc_block():
    """What an NPC says about a quest: the quests window's details, alone in a window."""
    return {
        "w": 274,
        "h": 256,
        "coords": "x and y in the content rect (window.content), the parts of the panel in the panel's; w and h of the whole window; opens where quests.firstPlace says",
        "title": "the NPC's name",
        "panel": {
            "x": 0,
            "y": 0,
            "w": 260,
            "h": 224,
            "sprite": "panel",
            "scroll": {
                "x": 6,
                "y": 6,
                "w": 234,
                "h": 168,
                "step": 12,
                "scrollBar": {"x": 242, "y": 6, "w": 12, "h": 168},
                "note": "whole 12 px lines from its top: the quest's name (title), the words from line 1 (text, wrapped, no markup), a line between, what the quest asks (quests.details.column's objectives, no indent) under an offer's last line and for a taken quest, a line between, 'Reward' (hotkey) and the reward rows (quests.details.rewardRow), these only under the last line of an offer or a claim"},
            "message": {"x": 6, "y": 184, "w": 248, "h": 12, "color": "warning", "claimed": "success"},
            "next": {"x": 104, "y": 200, "w": 72, "h": 18, "label": "Next"},
            "order": {"x": 182, "y": 200, "w": 72, "h": 18, "labels": ["Take", "Claim"], "note": "one of them, on the last line; beside Next, so a double click on Next orders nothing"}}}


def message_block():
    return {
        "title": "Saved game", "w": 340,
        "coords": "x and y in the content rect (window.content); the height follows the texts",
        "sprite": "window", "panel": {"inset": 0, "sprite": "panel"},
        "text": {"x": 8, "y": 6, "w": 340 - 14 - 16, "lineH": 12, "color": "text",
                 "note": "the main text, wrapped; no rich text"},
        "note": {"gap": 12, "color": "warning", "lineH": 12, "reasonRows": 3,
                 "note": "a second text under the main one (a warning sentence, or a failed save's 'Reason: ...' "
                         "cut at reasonRows lines with an ellipsis, whole in its tooltip)"},
        "warnings": {"gap": 8, "header": {"x": 6, "w": 340 - 14 - 12, "h": 18, "sprite": "row",
                                          "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey",
                                                    "format": "Warnings (N)"}},
                     "rows": 4, "row": {"x": 12, "h": 12, "pitch": 14, "color": "text"},
                     "scrollBar": {"right": 6, "w": 12},
                     "note": "UiConfig.MessageWarningRows rows (RowList), each cut with an ellipsis, whole in its "
                             "tooltip; the scroll bar only past the rows"},
        "buttons": {"bottom": 0, "h": 20, "gap": 6, "minW": 60, "pad": 16, "gapAbove": 10,
                    "labels": {"normal": ["Open folder", "OK"], "quitFailed": ["Quit without saving", "Stay"]},
                    "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                    "off": "Open folder with no folder: button_disabled, label colors.text.disabled",
                    "note": "right aligned, in the order listed; a button's width is its label + pad, at least minW"},
        "shade": "colors.modalShade over the whole screen, under the dialog: the raycast blocker",
        "notes": "decision 68: centered on whole units, not movable, no close button; OK, Enter and Esc close it, a "
                 "click outside does nothing",
    }


def top_bar_update(top_bar):
    """v18: the strip grows by a groove and the settings gear (decision 60)."""
    top_bar["w"] = 160
    top_bar["groove"] = {"x": 133, "y": 4, "h": 12, "colors": [[24, 19, 22], [92, 84, 74]],
                         "note": "two 1 px columns: dark, then light"}
    top_bar["gear"] = {"x": 140, "y": 4, "w": 12, "h": 12,
                       "sprites": ["button_small_gear", "button_small_gear_hover", "button_small_gear_pressed"],
                       "note": "opens the settings window (toggles it as a window key); tooltip 'Settings (<key>)', the key "
                               "named through KeyNames; 8 px to the strip's right end, as the gold icon on the left"}
    top_bar["note"] = ("centered at the screen's top, under every window, a raycast target; x is the offset from the "
                       "center (0); the gold, the characters, then the settings gear (v18)")
    return top_bar
