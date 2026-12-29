"""The UI kit's Plan 08 M2 pieces: the training's quest plate, its key cap and mouse buttons, and the manifest block
`questPlate` (v30). Drawn from the example Yura saw. Same dark outline and light from the top left as kit.py."""
import numpy as np

from kit_m5 import from_rgba

INK = (24, 20, 18)
CAP_TOP, CAP, CAP_FOOT = (190, 181, 164), (150, 141, 126), (84, 78, 70)
MOUSE_LIT, MOUSE_OFF, MOUSE_BODY = (236, 178, 70), (120, 112, 100), (92, 86, 78)
TITLE, CONTROL, RULE = [236, 196, 104], [176, 214, 150], [74, 66, 58]

MOUSE = """
..#####..
.#LL#RR#.
#LLL#RRR#
#LLL#RRR#
#LLL#RRR#
#########
#BBBBBBB#
#BBBBBBB#
#BBBBBBB#
.#BBBBB#.
..#####..
"""


def key_cap():
    """11x14, Sliced: a key seen from above, a light top edge and a darker foot, its four corners cut."""
    w, h = 11, 14
    a = np.zeros((h, w, 4), np.uint8)
    a[:, 1:w - 1] = a[1:h - 1, :] = (*INK, 255)
    a[1:h - 3, 1:w - 1] = (*CAP, 255)
    a[1, 1:w - 1] = (*CAP_TOP, 255)
    a[h - 3, 1:w - 1] = (*CAP_FOOT, 255)
    a[h - 2, 1:w - 1] = (*INK, 255)
    return from_rgba(a), {"left": 3, "bottom": 4, "right": 3, "top": 3}


def mouse(side):
    """9x11: a mouse from above, the button of `side` (L or R) lit gold, or the wheel between them (M)."""
    colors = {"#": INK, "L": MOUSE_LIT if side == "L" else MOUSE_OFF, "R": MOUSE_LIT if side == "R" else MOUSE_OFF,
              "B": MOUSE_BODY}
    rows = MOUSE.split()
    a = np.zeros((len(rows), len(rows[0]), 4), np.uint8)
    for y, row in enumerate(rows):
        for x, kind in enumerate(row):
            if kind != ".":
                a[y, x] = (*colors[kind], 255)
    if side == "M":
        a[1:4, 3:6] = (*INK, 255)
        a[1:4, 4] = (*MOUSE_LIT, 255)
    return from_rgba(a)


def sprites():
    """(name, canvas, 9-slice border or None, note) for every sprite, in the manifest's order."""
    cap, border = key_cap()
    return [("key_cap", cap, border, "11x14, Sliced: a key of the quest plate's controls; its name dark (questPlate.controls.key)"),
            ("mouse_left", mouse("L"), None, "9x11, Simple: the left mouse button, in the quest plate's controls"),
            ("mouse_middle", mouse("M"), None, "9x11, Simple: the wheel pressed, in the quest plate's controls"),
            ("mouse_right", mouse("R"), None, "9x11, Simple: the right mouse button, in the quest plate's controls")]


def quest_plate_block():
    return {
        "coords": "x and y in the plate's rect, at its top left; the plate hangs in the canvas's top right corner",
        "right": 5, "top": 5, "w": 172, "sprite": "tooltip",
        "title": {"x": 9, "y": 8, "w": 154, "h": 12, "color": TITLE},
        "objectives": {"x": 9, "y": 22, "w": 154, "h": 12, "pitch": 13, "color": "text",
                       "note": "the objective's words left, its counter right"},
        "rule": {"x": 8, "gap": 2, "w": 156, "h": 1, "color": RULE, "note": "gap under the last objective's row"},
        "controls": {
            "x": 9, "gap": 5, "pitch": 15, "color": CONTROL, "bottom": 6,
            "key": {"h": 14, "minW": 11, "pad": 3, "sprite": "key_cap", "color": list(INK), "textY": 1,
                    "note": "as wide as its name and pad on each side"},
            "mouse": {"y": 1, "w": 9, "h": 11, "sprites": ["mouse_left", "mouse_middle", "mouse_right"]},
            "label": {"y": 2, "gap": 5, "h": 12},
            "note": "gap under the rule; a row per control: its key or mouse button, then what it does; the plate ends "
                    "bottom under the last row, or under the last objective when there are no controls"}}
