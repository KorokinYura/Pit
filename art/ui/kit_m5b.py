"""The UI kit's Plan 05 M5b pieces (Task 21a, decisions 45 to 53): the tavern window's pick arrows, the die button,
the skin swatches and the tavern backdrop behind the character editor's drawing; plus the manifest block `tavern`
(v17). Drawn from the draft Yura OK'd (2026-12-17, 18:13: preview_m5b.py, art/ui/preview_m5b_v2/). Same palette,
bevels and glyph rules as kit.py and kit_m5.py (no wear, Yura 2026-12-10).
"""
import numpy as np
from PIL import Image, ImageDraw

import kit
from kit import BUTTON, GLYPH, GLYPH_DIM, GLYPH_GOLD, sides
from kit_m5 import STATES, from_rgba, rgba

DARK = (16, 11, 7)


def pick_arrow(left, state="normal"):
    """15x16, as kit_m5.count_arrow turned on its side: a small bevelled button with a pointed triangle, 4 px deep and
    7 px tall, tip 1 px; left steps back, right forward."""
    o, top, lft, low, ftop, fill, fbot, worn = BUTTON[state]
    w, h = 15, 16
    c = sides(w, h, [o, top], [o, lft], [o, low], [o, low])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    pal = GLYPH_DIM if state == "disabled" else (GLYPH_GOLD if state == "hover" else GLYPH)
    oy = 1 if state == "pressed" else 0
    mid = 7 + oy
    cols = [(mid - i, mid + i) for i in range(4)]               # the tip column first
    if not left:
        cols = cols[::-1]
    shape = {(5 + i, y) for i, (y0, y1) in enumerate(cols) for y in range(y0, y1 + 1)}
    for x, y in shape:
        for dx, dy in ((1, 0), (-1, 0), (0, 1), (0, -1)):
            if (x + dx, y + dy) not in shape:
                c.fill_px(x + dx, y + dy, pal["o"])
    for x, y in shape:
        c.fill_px(x, y, pal["L"] if y <= mid else pal["m"])
    return c



DIE = """
................
................
..oooooooooooo..
..oLLLLLLLLLLo..
..oLoommmmoodo..
..oLoommmmoodo..
..oLmmmmmmmmdo..
..oLmmmoommmdo..
..oLmmmoommmdo..
..oLmmmmmmmmdo..
..oLoommmmoodo..
..oLoommmmoodo..
..oddddddddddo..
..oooooooooooo..
................
................
"""


def die_button(state="normal"):
    """16x16, the bevel of count_arrow with a die showing five pips (a random name)."""
    o, top, lft, low, ftop, fill, fbot, worn = BUTTON[state]
    w = h = 16
    c = sides(w, h, [o, top], [o, lft], [o, low], [o, low])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    pal = GLYPH_DIM if state == "disabled" else (GLYPH_GOLD if state == "hover" else GLYPH)
    g = kit.glyph_canvas(DIE, pal, 16, 16)
    m = g.rgba[..., 3] > 0
    if state == "pressed":
        m = np.roll(m, 1, 0)
        g.rgba[...] = np.roll(g.rgba, 1, 0)
    # The face light, the pips dark.
    c.rgba[m] = g.rgba[m]
    return c



SWATCH_FRAME = {"normal": (70, 60, 52), "hover": (150, 132, 108), "selected": (214, 170, 82)}


def swatch(kind="normal"):
    """18x18, Simple: a skin tone's frame (dark outline, a 1 px frame colored by state, a dark inner line); the middle
    12x12 at (3, 3) is clear for swatch_fill."""
    im = Image.new("RGBA", (18, 18))
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, 17, 17], fill=DARK + (255,))
    d.rectangle([1, 1, 16, 16], fill=SWATCH_FRAME[kind] + (255,))
    d.rectangle([2, 2, 15, 15], fill=DARK + (255,))
    d.rectangle([3, 3, 14, 14], fill=(0, 0, 0, 0))
    return from_rgba(np.asarray(im).copy())


def swatch_fill():
    """12x12, Simple: white with a darker bottom and right edge; Image.color = SkinTone.Color tints it, so the middle
    shows the tone itself and the shade edge gives it depth."""
    a = np.full((12, 12, 4), 255, np.uint8)
    a[11, 1:, :3] = 184
    a[1:, 11, :3] = 184
    return from_rgba(a)


def button_chosen():
    """32x16, Sliced as the text button: the pressed one, its bevel in the chosen swatch's gold; the cut corners stay."""
    c, border = kit.button("pressed")
    h, w = c.rgba.shape[:2]
    for x in range(2, w - 2):
        c.fill_px(x, 1, SWATCH_FRAME["selected"])
        c.fill_px(x, h - 2, SWATCH_FRAME["selected"])
    for y in range(2, h - 2):
        c.fill_px(1, y, SWATCH_FRAME["selected"])
        c.fill_px(w - 2, y, SWATCH_FRAME["selected"])
    return c, border


def tavern_backdrop(w=172, h=263, seed=11):
    """A tavern's inner wall behind the character: vertical planks with dark seams and a lit left edge, a beam with a
    shelf of mugs and a jug, a lantern at the top left (the light comes from there), a barrel at the right foot and a
    plank floor the character stands on; dim at the edges so the figure reads."""
    rng = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w]
    floor_y = h - 30
    lamp = (24, 46)
    glow = np.clip(1 - np.hypot((xx - lamp[0]) / 1.4, yy - lamp[1]) / 170, 0, 1) ** 1.5

    # Planks: 13 px wide, each its own tone and a few knots; a lit left column, a dark seam.
    pw = 13
    col = xx // pw
    tone = rng.random(w // pw + 2)[col]
    wall = np.array([62, 44, 30]) + (tone[..., None] - 0.5) * np.array([18, 12, 8])
    grain = np.sin((yy * 0.35 + col * 7.1) + np.sin(yy * 0.07 + col) * 2.0) * 3.0
    wall += grain[..., None]
    wall[(xx % pw) == 1] += 10
    wall[(xx % pw) == 0] = [28, 19, 14]
    for k in range(9):                                         # knots
        kx, ky = rng.integers(4, w - 4), rng.integers(8, floor_y - 8)
        knot = ((xx - kx) ** 2 / 4 + (yy - ky) ** 2) < 3
        wall[knot] = [40, 27, 19]
    img = wall * (0.55 + 0.75 * glow[..., None])
    img += glow[..., None] * np.array([70, 40, 12])

    # The beam with a shelf: a lit top edge, a shadow under it.
    by = 58
    beam = (yy >= by) & (yy < by + 7)
    img[beam] = (np.array([74, 52, 34]) * (0.6 + 0.7 * glow[..., None]))[beam]
    img[yy == by] = img[yy == by] * 1.35
    img[yy == by + 6] = [30, 21, 15]
    img[(yy >= by + 7) & (yy < by + 10)] *= 0.6

    # Floor planks running away: 6 px rows, darker toward the bottom edge, a shadow band at the wall's foot.
    fl = yy >= floor_y
    prow = (yy - floor_y) // 6
    ptone = rng.random(8)[np.clip(prow, 0, 7)]
    floor = np.array([58, 42, 28]) + (ptone[..., None] - 0.5) * 10
    floor[((yy - floor_y) % 6) == 5] = [30, 22, 16]
    floor[((xx + prow * 41) % 57) == 0] = [34, 25, 18]
    floor *= (0.8 + 0.35 * glow[..., None])
    img[fl] = floor[fl]
    img[yy == floor_y] = img[yy == floor_y] * 0.5
    img[yy == floor_y + 1] = img[yy == floor_y + 1] * 0.7

    a = np.dstack([img, np.full((h, w), 255.0)])
    im = rgba(a)
    d = ImageDraw.Draw(im)

    # Mugs and a jug on the shelf, lit from the left.
    def mug(x, base):
        d.rectangle([x, base - 8, x + 6, base - 1], fill=(128, 96, 62), outline=DARK)
        d.line([x + 1, base - 7, x + 1, base - 2], fill=(170, 132, 88))
        d.line([x + 1, base - 7, x + 5, base - 7], fill=(186, 150, 102))
        d.rectangle([x + 7, base - 6, x + 8, base - 3], outline=DARK)
    for x in (12, 22, 120):
        mug(x, by)
    jx = 138
    d.ellipse([jx, by - 14, jx + 12, by - 1], fill=(112, 70, 44), outline=DARK)
    d.rectangle([jx + 4, by - 18, jx + 8, by - 12], fill=(112, 70, 44), outline=DARK)
    d.line([jx + 2, by - 11, jx + 2, by - 5], fill=(160, 108, 70))

    # The lantern: a hook, a dark iron cage, a warm flame.
    lx, ly = lamp
    d.line([lx, ly - 18, lx, ly - 9], fill=DARK)
    d.rectangle([lx - 5, ly - 9, lx + 5, ly + 6], fill=(36, 28, 22), outline=DARK)
    d.rectangle([lx - 3, ly - 6, lx + 3, ly + 3], fill=(250, 196, 92))
    d.rectangle([lx - 1, ly - 4, lx + 1, ly + 1], fill=(255, 240, 180))
    d.line([lx - 6, ly - 10, lx + 6, ly - 10], fill=(60, 46, 36))

    # A barrel at the right foot, half in the frame: staves, two hoops, a lit left side.
    bx0, bx1, btop = w - 30, w + 8, floor_y - 34
    for x in range(bx0, min(bx1, w)):
        t = (x - bx0) / (bx1 - bx0)
        bulge = int(round(3 * np.sin(t * np.pi)))
        y0, y1 = btop - bulge // 2, floor_y + 3
        shade = 0.55 + 0.55 * (1 - t)
        base = np.array([96, 66, 40]) * shade
        if (x - bx0) % 6 == 0:
            base = base * 0.6
        for y in range(y0, y1):
            im.putpixel((x, y), tuple(int(v) for v in base) + (255,))
        for hy in (btop + 6, floor_y - 6):
            im.putpixel((x, hy), (40, 36, 34, 255))
            im.putpixel((x, hy + 1), tuple(int(v) for v in np.array([120, 112, 100]) * shade) + (255,))
    d.line([bx0, btop - 1, bx0, floor_y + 2], fill=DARK)
    d.line([bx0, btop - 1, w, btop - 1], fill=DARK)

    # Vignette.
    a = np.asarray(im).astype(float)
    vy = np.minimum(yy, h - 1 - yy) / 16
    vx = np.minimum(xx, w - 1 - xx) / 22
    v = np.clip(np.minimum(vx, vy), 0, 1) * 0.35 + 0.65
    a[..., :3] *= v[..., None]
    return rgba(a), floor_y



def tavern_backdrop_canvas(w=172, h=263, seed=11):
    """The backdrop as a canvas, for the sprite."""
    im, _ = tavern_backdrop(w, h, seed)
    return from_rgba(np.asarray(im).copy())


def sprites():
    """(name, canvas, 9-slice border or None, note) for every M5b sprite, in the manifest's order."""
    out = []
    for left, name in ((True, "pick_left"), (False, "pick_right")):
        for state, suffix in STATES:
            out.append((f"{name}{suffix}", pick_arrow(left, state), None,
                        f"15x16, Simple: the editor's {'previous' if left else 'next'} option arrow ({state}); "
                        "count_up's bevel with the triangle on its side"))
    for state, suffix in STATES:
        out.append((f"button_die{suffix}", die_button(state), None,
                    f"16x16, Simple: the name field's die ({state}): another random name"))
    for kind, suffix in (("normal", ""), ("hover", "_hover"), ("selected", "_selected")):
        out.append((f"swatch{suffix}", swatch(kind), None,
                    f"18x18, Simple: a skin tone's frame ({kind}); swatch_fill at (3, 3) inside"))
    out.append(("swatch_fill", swatch_fill(), None, "12x12, Simple: white with a 184 grey bottom row and right column "
                "(the shade edge), tinted with SkinTone.Color (Image.color); at (3, 3) inside swatch"))
    chosen, border = button_chosen()
    out.append(("button_chosen", chosen, border, "the look editor's chosen gender: button_pressed in the golden frame of "
                "swatch_selected"))
    out.append(("tavern_backdrop", tavern_backdrop_canvas(), None, "172x263, Simple: a tavern's inner wall (planks, "
                "a shelf with mugs and a jug, a lantern at the top left, a barrel) behind the editor's drawing; its "
                "floor starts at y 233"))
    return out


# ---- The manifest's block (v17) ---------------------------------------------------------------------------------------

def tavern_block():
    W, H = 520, 344
    cw, ch = W - 14, H - 25 - 7                       # 506 x 312
    left = dict(x=4, y=19, w=150)
    mid = dict(x=158, y=19, w=172, h=ch - 19 - 30)    # 263
    rx, rw = 334, cw - 334 - 4                        # 168
    cx, cwid = rx + 44, rw - 44                       # the controls' column: x 378, w 124
    pitch = 24
    bottom = ch - 4 - 20
    rows_of = lambda first: {k: first + i * pitch for i, k in enumerate(("body", "hair", "beard", "skin", "random"))}
    hire_rows = dict(name=19, **{k: v + pitch for k, v in rows_of(19).items()})
    # decision 55: no body row on Appearance (the body is chosen at the hire), so its rows sit two rows higher
    looks_rows = {k: v - pitch for k, v in rows_of(19).items() if k != "body"}
    hub_rows = (mid["h"] - 20 - 4) // 44
    hub_h = hub_rows * 44 + 4
    return {
        "title": "Tavern", "w": W, "h": H,
        "coords": "x and y in the content rect (window.content); w and h of the whole window",
        "firstPlace": {"anchor": "center", "note": "decision 45: centered, as the shop and the forge"},
        "tabs": {"x": 0, "y": 0, "w": 80, "h": 16, "labels": ["Hire", "Appearance"],
                 "sprites": ["tab", "tab_hover", "tab_active"]},
        "body": {"x": 0, "y": 15, "w": cw, "h": ch - 15, "sprite": "panel"},
        "classes": {
            "header": {"x": left["x"], "y": 19, "w": left["w"], "h": 18, "sprite": "row", "text": "Class",
                       "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey"}},
            "list": {"x": left["x"], "y": 39, "w": left["w"], "h": 3 * 30 + 4, "sprite": "panel", "rows": 3,
                     "row": {"x": 2, "y": 2, "w": left["w"] - 16, "h": 28, "pitch": 30,
                             "sprites": ["row", "row_hover", "row_selected"],
                             "icon": {"x": 3, "y": 2, "w": 24, "h": 24, "note": "ClassAsset.Icon (16x16) at 1x in a 24x24 box, centered"},
                             "name": {"x": 32, "y": 2, "h": 12, "color": "text", "chosen": "title", "dim": "disabled",
                                      "note": "cut with an ellipsis, whole in a FullNameTip"},
                             "starter": {"x": 32, "y": 14, "h": 12, "text": "Starter class", "color": "success"}},
                     "scrollBar": {"x": left["w"] - 13, "y": 2, "w": 12, "h": 3 * 30},
                     "note": "UiConfig.ClassRows rows; a class that can't be the first character dimmed while no one "
                             "is hired (tooltip: the reason)"},
            "statsHeader": {"x": left["x"], "y": 134, "w": left["w"], "h": 18, "sprite": "row",
                            "format": "<class>, level 1", "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey"}},
            "stats": {"x": left["x"] + 6, "y": 152, "w": left["w"] - 12, "pitch": 12, "h": 12,
                      "parts": ["Strength", "Dexterity", "Vitality", "Intelligence", "Wisdom", "Willpower",
                                "MaxHealth", "PhysicalAttack", "MagicAttack", "PhysicalDefense", "MagicDefense"],
                      "baseStats": 6, "groupGap": 8, "label": "text", "value": "digits",
                      "note": "The numbers of the hire: its base stats, then its final stats in its starting gear (HireStats); the value right aligned. The labels name them as UiConfig.StatLines does (the stats window's names), written by TavernView; the prefab's text is a placeholder. parts: the lines' objects' names, <part>Label and <part>Value; the first baseStats of them, then groupGap, then the rest: there is no room for a gap between those"},
            "startsWearing": {"x": rx, "y": 168, "w": rw, "h": 12, "text": "Starts wearing:", "color": "hotkey",
                              "items": {"x": rx + 6, "y": 181, "pitch": 13, "maxLines": 4,
                                        "w": rw - 6, "color": "text",
                                        "note": "decision 46: one starting item per line, each cut with an ellipsis; "
                                                "more than maxLines: the last line says '...' [builder]"}},
        },
        "hub": {
            "header": {"x": left["x"], "y": 19, "w": left["w"], "h": 18, "sprite": "row", "text": "In the village",
                       "label": {"x": 6, "y": 3, "h": 12, "color": "hotkey"}},
            "list": {"x": left["x"], "y": 39, "w": left["w"], "h": hub_h, "sprite": "panel",
                     "rows": hub_rows,
                     "row": {"x": 2, "y": 2, "w": left["w"] - 16, "h": 42, "pitch": 44,
                             "sprites": ["row", "row_hover", "row_selected"],
                             "head": {"x": 1, "y": 1, "w": 40, "h": 40, "crop": [22, 28, 62, 68],
                                      "note": "a CharacterPortrait in a 40x40 RectMask2D showing the frame's head: "
                                              "crop x0, y0, x1, y1 in the 82x116 frame, y counted from the frame's "
                                              "TOP, scale 1, so the frame sits at (-22, -28) inside the mask; idle "
                                              "frame 0, as worn"},
                             "name": {"x": 46, "y": 8, "h": 12, "color": "text", "chosen": "title",
                                      "note": "cut with an ellipsis, whole in a FullNameTip (CharacterRowView's rule)"},
                             "class": {"x": 46, "y": 22, "h": 12, "color": "disabled", "format": "Level N, <class>",
                                       "note": "cut with an ellipsis, whole in a FullNameTip of its own"}},
                     "scrollBar": {"x": left["w"] - 13, "y": 2, "w": 12, "h": hub_h - 4},
                     "empty": {"x": 0, "y": 8, "w": left["w"] - 14, "h": 12, "align": "center", "color": "disabled",
                               "text": "No one is in the village."},
                     "note": "UiConfig.TavernRows rows, scrolled by whole rows (RowList, PixelScroll)"},
            "emptyState": "an empty list: the backdrop alone (no drawing, no plate), the editor's rows hidden, "
                          "Dismiss, Reset and Apply off",
        },
        "portrait": {"x": mid["x"], "y": mid["y"], "w": mid["w"], "h": mid["h"], "sprite": "tavern_backdrop",
                     "outline": True, "scale": 1.5, "frame": {"x": -1.5, "y": 56, "w": 123, "h": 174}, "feetY": 230,
                     "note": "the 82x116 unit frame at scale 1.5, its bottom edge (the point between the feet) at "
                             "feetY, 26 left of the middle, so that a long weapon fits before it; "
                             "an off-hand weapon's tip is cut at the wall's left edge; the nearer sole 6 px "
                             "into the floor (y 233); the helmet slot left empty; never dimmed",
                     "plate": {"x": 8, "y": mid["h"] - 20, "w": mid["w"] - 16, "h": 16, "sprite": "row",
                               "align": "center", "color": "title", "note": "the character's name, cut with an ellipsis"}},
        "editor": {
            "label": {"x": rx, "w": 44, "h": 16, "color": "hotkey", "off": "disabled"},
            "control": {"x": cx, "w": cwid},
            "pitch": pitch,
            "rowsHire": hire_rows, "rowsLooks": looks_rows,
            "name": {"field": {"x": cx, "w": cwid - 20, "h": 16, "sprites": ["text_field", "text_field_focus"],
                               "text": {"x": 4, "color": "text"}},
                     "die": {"x": cx + cwid - 16, "w": 16, "h": 16, "sprite": "button_die"}},
            "body": {"w": (cwid - 4) // 2, "h": 16, "gap": 4, "labels": ["Male", "Female"],
                     "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                     "chosen": {"sprite": "button_chosen", "color": "title"},
                     "note": "ChoiceButton pair; the chosen one framed in gold with title text"},
            "picker": {"left": {"x": 0, "w": 15, "h": 16, "sprite": "pick_left"},
                       "box": {"x": 17, "w": cwid - 34, "h": 16, "sprite": "text_field", "align": "center",
                               "color": "text", "off": "disabled"},
                       "right": {"x": cwid - 15, "w": 15, "h": 16, "sprite": "pick_right"},
                       "note": "x relative to control.x; hair and beard; the beard's off on the female body, its "
                               "tooltip 'Beards are for the male body only.'"},
            "skin": {"y": -1, "pitch": 22, "w": 18, "h": 18, "fill": {"x": 3, "y": 3, "w": 12, "h": 12},
                     "sprites": ["swatch", "swatch_hover", "swatch_selected"], "fillSprite": "swatch_fill",
                     "note": "one per SkinTones entry in content order; y relative to the skin row; tooltip the tone's name"},
            "random": {"w": cwid, "h": 18, "label": "Random look",
                       "sprites": ["button", "button_hover", "button_pressed", "button_disabled"]},
        },
        "price": {"label": {"x": rx, "y": mid["y"] + mid["h"] - 34, "w": 44, "h": 16, "text": "Price", "color": "hotkey"},
                  "value": {"x": cx, "y": mid["y"] + mid["h"] - 34, "h": 16, "free": "Free", "freeColor": "success",
                            "gold": {"icon": "icon_gold", "gap": 4, "color": "digits", "short": "warning",
                                     "widest": "99,999,999"}},
                  "freeLeft": {"x": cx, "y": mid["y"] + mid["h"] - 18, "h": 16, "color": "disabled",
                               "format": "Free hires left: N", "widest": "Free hires left: 99",
                               "note": "only while N > 0 (EconomyRules.FreeHiresLeft)"}},
        "characters": {"x": rx, "y": 232, "w": rw, "h": 16, "color": "text", "format": "Characters: N / 100",
                       "widest": "Characters: 100 / 100",
                       "note": "on Hire, over the price: every character the player has, the dead too, of "
                               "SimConfig.CharacterLimit"},
        "dismiss": {"x": cx, "y": 246, "w": cwid, "h": 18, "label": "Dismiss",
                    "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                    "note": "on Appearance, under the editor's rows and apart from Reset and Apply: it can't be undone; "
                            "off with the reason in its tooltip"},
        "bottom": {"y": bottom, "h": 20, "buttonW": {"hire": 96, "looks": 72}, "gap": 4, "right": 4,
                   "hire": ["Hire"], "looks": ["Reset", "Apply"],
                   "sprites": ["button", "button_hover", "button_pressed", "button_disabled"],
                   "note": "buttons right aligned from the content's right minus 4, in the order listed"},
        "message": {"x": 4, "y": bottom + 2, "h": 16, "wHire": cw - 8 - 100 - 4, "wLooks": cw - 8 - 2 * 76 - 4,
                    "color": "warning", "done": "success",
                    "widest": "No such look: an unknown option, or a beard on a female body.",
                    "note": "the window's line along the bottom strip, left of the buttons: refusals, 'Hired: <name>.', "
                            "'Look changed: <name>.', 'Dismissed: <name>.'; every text the window can say fits both "
                            "widths with the game font (preview_m5b.check_layout); a longer one is cut with an ellipsis, whole in its tooltip"},
    }
