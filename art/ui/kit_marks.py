"""The group panel's marks of a member without autobattle, picked by Yura from samples on 2027-01-01: an open hand, and
a "!" beside it that blinks while the member is attacked. Same dark outline and light from the top left as kit.py."""
from kit import glyph_canvas

INK = (24, 19, 22)
BONE = {"o": INK, "L": (238, 228, 204), "m": (196, 182, 156), "d": (136, 120, 102)}
ALARM = {"o": INK, "L": (255, 138, 110), "m": (222, 62, 46), "d": (146, 30, 26)}
ALARM_DIM = {"o": INK, "L": (176, 72, 58), "m": (140, 36, 30), "d": (92, 22, 20)}

HAND = """
......o.....
....ooLoo...
...oLoLoLo..
...oLoLoLoo.
...oLoLoLomo
.o.oLoLoLomo
omooLLLLLmmo
oLmoLLLLmmmo
.oLmLLLmmmdo
..oLLLmmmmdo
...ommmmddo.
....oooooo..
"""

BANG = """
.ooo.
oLmmo
oLmmo
oLmmo
oLmmo
oLmdo
.omo.
.ooo.
oLmmo
oLmdo
.ooo.
"""


def sprites():
    """(name, canvas, 9-slice border or None, note) for every sprite, in the manifest's order."""
    return [("icon_by_hand", glyph_canvas(HAND, BONE, 12, 12), None, "12x12, Simple: a member whose autobattle is off (groupPanel.entry.member.byHand)"),
            ("icon_attacked", glyph_canvas(BANG, ALARM, 5, 11), None, "5x11, Simple: a member without autobattle is attacked, the blink's bright half (groupPanel.entry.member.attacked)"),
            ("icon_attacked_dim", glyph_canvas(BANG, ALARM_DIM, 5, 11), None, "5x11, Simple: the blink's dark half")]


def add_to(member):
    """The marks' places in the manifest's groupPanel.entry.member block."""
    member["byHand"] = {"sprite": "icon_by_hand", "right": 0, "y": -2,
                        "note": "its right edge on the health bar's right end; left of icon_dead, 2 between them, for a dead member; the name ends 2 before the leftmost mark"}
    member["attacked"] = {"sprites": ["icon_attacked", "icon_attacked_dim"], "y": -1, "seconds": 0.4,
                          "note": "2 left of byHand, each sprite for `seconds` in turn, while the member is attacked"}
