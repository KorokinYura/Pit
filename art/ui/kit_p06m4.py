"""Plan 06 M4 UI pieces: a toggle's slot overlays and the stances' 10x10 effect icons."""
from kit import OUT, GOLD, loop_path, glyph_canvas
from pix import Canvas, rect

GLOW = [(255, 240, 176), (246, 196, 84), (190, 124, 40)]
SLEEP = [(132, 180, 240), (62, 106, 190)]


def slot_toggle(is_awake, n=36):
    """A toggle's steady light over the slot's frame (Yura, 2026-12-22): gold, so it is not the loop's running green.
    Awake: a bright bevel ring with soft rings beside it, brightest at the corners. Asleep: a thin mana-blue ring with
    lit corners and no soft rings, told from the awake gold and from the hovered frame alike."""
    c = Canvas(n, n)

    def px(x, y, col, a):
        c.fill(rect(n, n, x, y, x, y), col, a)

    def light_corners(col, reach):
        for x, y in loop_path(n, 1):
            if min(x, n - 1 - x) <= reach and min(y, n - 1 - y) <= reach:
                px(x, y, col, 255)
    if not is_awake:
        for x, y in loop_path(n, 1):
            px(x, y, SLEEP[1], 255)
        light_corners(SLEEP[0], 4)
        return c
    for inset, col, a in ((0, GLOW[2], 200), (1, GLOW[1], 255), (2, GLOW[2], 190), (3, GLOW[2], 80)):
        for x, y in loop_path(n, inset):
            px(x, y, col, a)
    light_corners(GLOW[0], 7)
    return c


def sprites():
    """(name, canvas, 9-slice border or None, note) for the toggle's two rings, in the manifest's order."""
    return [("slot_toggle_on", slot_toggle(True), None,
             "36x36, over a toggle's slot frame while it works: a steady gold ring (Yura, 2026-12-22)"),
            ("slot_toggle_asleep", slot_toggle(False), None,
             "36x36, the same while the toggle sleeps: a thin blue ring, told from the hovered frame too")]


TOGGLE = {"on": "slot_toggle_on", "asleep": "slot_toggle_asleep",
          "note": "over a toggle's slot frame, steady, never with the loop's running light (a toggle can't be looped); "
                  "none while it is off"}


EFFECTS = {
    # Berserker stance: a red double axe, upright, its blades flaring to bright edges.
    "berserker_stance_fx": ("""
.oo.oo.oo.
oWWoHhoWWo
oWRRHhRRWo
oWRRHhRRWo
oWRRHhRRWo
oWWoHhoWWo
.oo.Hh.oo.
...oHho...
...oHho...
....oo....
""", {"o": OUT, "W": (255, 206, 180), "R": (214, 56, 40), "H": (220, 170, 110), "h": (134, 90, 52)}),
    # Guard stance: a blue shield with a gold cross.
    "guard_stance_fx": ("""
.oooooooo.
oLLLGmmmmo
oLLLGmmmmo
oGGGGGGGGo
oLLLGmmmdo
oLLmGmmddo
.oLmGmddo.
..omGddo..
...oGdo...
....oo....
""", {"o": OUT, "L": (140, 186, 236), "m": (72, 116, 184), "d": (42, 70, 124), "G": GOLD[0]}),
}


def effect_icon(key):
    art, pal = EFFECTS[key]
    return glyph_canvas(art, pal, 10, 10)
