"""The UI kit (sample v3): frames, slot, buttons, bars, the bar's page switcher, the bar's tuck shadow,
square buttons with glyphs and equipment silhouettes.

9-slice safety: every stretchable sprite keeps its edges constant along the stretch direction and its center
flat, so a Sliced stretch never smears a pixel. Wear (scratches, chips, scuffs, grime) is a switch, WEAR: off
since v3 (Yura, 2026-12-10). When on, it sits inside the corner regions (the corner brackets and the short frame
runs next to them), never in a stretched run.
"""
import numpy as np

from pix import Canvas, rng, blocky_noise, grid, ellipse, rect, polygon, shade_levels, sk

# Frame metal: near-black blue-grey, as the references' frame (9,7,20) and bevel greys (65,64,76), (103,100,111).
OUT = (9, 7, 20)
M = [(20, 19, 28), (31, 30, 41), (45, 44, 56), (65, 64, 76), (103, 100, 111), (146, 142, 152)]
GRIME = [(28, 22, 22), (40, 32, 30)]        # dark brown grime round rivets and in corners
# Interiors: dark brown-grey, warm.
P_DEEP, P_SHADOW, P_FILL = (18, 15, 15), (25, 22, 21), (34, 30, 28)
BAND = [(74, 65, 56), (58, 51, 44), (40, 35, 31)]   # title band: top line, fill, bottom line
GOLD = [(232, 200, 128), (198, 158, 86), (134, 100, 52), (84, 60, 32)]
# Glyph tones (window buttons, page arrows, auto/manual): parchment light to dark, as the text color.
GLYPH = {"o": (24, 19, 22), "L": (238, 228, 204), "m": (190, 176, 150), "d": (124, 110, 94)}
GLYPH_DIM = {"o": (30, 28, 30), "L": (118, 114, 108), "m": (96, 93, 89), "d": (74, 72, 70)}
GLYPH_GOLD = {"o": (24, 19, 22), "L": (255, 232, 160), "m": (226, 178, 84), "d": (160, 106, 44)}

BRACKET_T, BRACKET_A = 7, 13    # the corner bracket's thickness and arm length
# Wear on frames, buttons, slots and tracks (v2 look). Off since v3; `ui_art.py --wear` turns it on.
WEAR = False

FRAME_BORDER = 18               # 9-slice border: the bracket plus a 5 px frame run that carries wear


def sides(w, h, top, left, bottom, right, canvas=None):
    """Paints bands from the outside in; each side is a list of colors (None: leave transparent).

    A pixel takes the side it is shallowest in; ties go top, left, bottom, right (the lit sides first).
    """
    c = canvas or Canvas(w, h)
    for y in range(h):
        for x in range(w):
            depths = ((y, top), (x, left), (h - 1 - y, bottom), (w - 1 - x, right))
            best = None
            for d, band in depths:
                if d < len(band) and (best is None or d < best[0]):
                    best = (d, band)
            if best is not None and best[1][best[0]] is not None:
                c.fill_px(x, y, best[1][best[0]])
    return c


def rivet(c, x, y, grime=0):
    """A 2x2 rivet, lit from the top left; grime 1 or 2 darkens its lower side (old dirt round the head)."""
    cols = [M[5], M[4], M[4], M[2]]
    grime = grime if WEAR else 0
    if grime >= 1:
        cols[3] = GRIME[0]
    if grime >= 2:
        cols[1], cols[2] = M[3], M[3]
    for (dx, dy), col in zip(((0, 0), (1, 0), (0, 1), (1, 1)), cols):
        c.fill_px(x + dx, y + dy, col)


def _flip(x, y, w, h, fx, fy):
    return (w - 1 - x if fx else x), (h - 1 - y if fy else y)


def _shifted(m, dy, dx):
    out = np.zeros_like(m)
    h, w = m.shape
    out[max(dy, 0):h + min(dy, 0), max(dx, 0):w + min(dx, 0)] = m[max(-dy, 0):h + min(-dy, 0), max(-dx, 0):w + min(-dx, 0)]
    return out


def bracket(c, corner, seed):
    """An iron L bracket over a frame corner: outlined, lit top-left whatever the corner, three rivets with
    grime, a chamfered outer corner, and seeded wear: scratches, scuffs, a chip in its outer edge.

    corner: (fx, fy), flips of the top-left layout. Everything stays inside BRACKET_A of the corner.
    """
    fx, fy = corner
    T, A = BRACKET_T, BRACKET_A
    r = rng("bracket" + seed)
    local = np.zeros((A, A), bool)
    local[:T, :] = True
    local[:, :T] = True
    for y in range(A):
        for x in range(A):
            if x + y < 2:
                local[y, x] = False                      # the chamfered outer corner
    local[T - 1, A - 1] = local[A - 1, T - 1] = False    # angled arm ends

    def to(x, y):
        return _flip(x, y, c.w, c.h, fx, fy)

    m = np.zeros((c.h, c.w), bool)
    for y in range(A):
        for x in range(A):
            if local[y, x]:
                X, Y = to(x, y)
                m[Y, X] = True
    inner = m & _shifted(m, 1, 0) & _shifted(m, -1, 0) & _shifted(m, 0, 1) & _shifted(m, 0, -1)
    edge = m & ~inner
    lit = inner & ~(_shifted(inner, 1, 0) & _shifted(inner, 0, 1))
    shade = inner & ~(_shifted(inner, -1, 0) & _shifted(inner, 0, -1)) & ~lit
    noise = blocky_noise(c.w, c.h, r, cells=(2, 1), weights=(0.6, 0.4))
    c.fill(edge, OUT)
    c.fill(inner, M[2])
    c.fill(inner & (noise > 0.82), M[1])
    c.fill(inner & (noise < 0.1), M[3])
    c.fill(lit, M[4])
    c.fill(shade, M[1])
    # Rivets: the corner and both arm ends, each with its own grime.
    for lx, ly, g in ((3, 3, 1), (A - 4, 2, int(r.integers(1, 3))), (2, A - 4, int(r.integers(0, 3)))):
        xs = sorted((to(lx, ly)[0], to(lx + 1, ly)[0]))
        ys = sorted((to(lx, ly)[1], to(lx, ly + 1)[1]))
        rivet(c, xs[0], ys[0], g)
        if not WEAR:
            continue
        for gx, gy in ((xs[0] + 2, ys[0] + 1), (xs[0] + 1, ys[0] + 2)):
            if 0 <= gx < c.w and 0 <= gy < c.h and inner[gy, gx]:
                c.fill_px(gx, gy, GRIME[1])
    if not WEAR:
        return
    # Scratches: short bright diagonals with a dark lip under them, on the plate's body.
    spots = [(lx, ly) for ly in range(2, A - 2) for lx in range(2, A - 2)
             if local[ly, lx] and (lx >= 6 or ly >= 6) and min(lx, ly) <= T - 3]
    r.shuffle(spots)
    made = 0
    for lx, ly in spots:
        if made == 2:
            break
        dx = 1 if r.random() < 0.6 else -1
        run = [(lx, ly), (lx + dx, ly + 1)] + ([(lx + 2 * dx, ly + 2)] if r.random() < 0.5 else [])
        if not all(1 <= a < A - 1 and 1 <= b < A - 1 and local[b, a] and min(a, b) <= T - 2 for a, b in run):
            continue
        for a, b in run:
            X, Y = to(a, b)
            c.fill_px(X, Y, M[5] if made == 0 else M[4])
        a, b = run[-1]
        X, Y = to(a, b + 1)
        if inner[Y, X]:
            c.fill_px(X, Y, M[0])
        made += 1
    # Scuffs: dull worn patches on the bevel.
    for _ in range(2):
        lx = int(r.integers(5, A - 2))
        for X, Y, col in ((*to(lx, 1), M[3]), (*to(1, lx), M[2])):
            if inner[Y, X]:
                c.fill_px(X, Y, col)
    # A chip out of the outer edge of one arm: the silhouette gets a notch.
    along = int(r.integers(5, A - 3))
    if r.random() < 0.5:
        out_px, in_px = (along, 0), (along, 1)
    else:
        out_px, in_px = (0, along), (1, along)
    X, Y = to(*out_px)
    c.rgba[Y, X] = 0
    X, Y = to(*in_px)
    c.fill_px(X, Y, M[5])                       # the chip shows bare, bright metal
    X, Y = to(in_px[0] + (in_px[1] == 1), in_px[1] + (in_px[0] == 1))
    c.fill_px(X, Y, M[4])


def run_wear(c, corner, seed):
    """Wear on the short frame runs between a bracket and the end of the 9-slice corner
    (BRACKET_A..FRAME_BORDER-1 from the corner): a scratched or scuffed bevel pixel and a chip in the outline."""
    fx, fy = corner
    r = rng("run" + seed)

    def to(x, y):
        return _flip(x, y, c.w, c.h, fx, fy)

    for horizontal in (True, False):
        a = int(r.integers(BRACKET_A + 1, FRAME_BORDER - 1))
        if horizontal:
            pts = [(a, 1, M[5] if r.random() < 0.5 else M[2]), (a + 1, 2, M[0])]
        else:
            pts = [(1, a, M[2]), (2, a + 1, M[3])]
        for x, y, col in pts:
            c.fill_px(*to(x, y), col)
        if r.random() < 0.7:
            b = int(r.integers(BRACKET_A + 1, FRAME_BORDER - 1))
            out_px, in_px = ((b, 0), (b, 1)) if horizontal else ((0, b), (1, b))
            X, Y = to(*out_px)
            c.rgba[Y, X] = 0
            c.fill_px(*to(*in_px), M[4])


def corner_grime(c, x0, y0, fx, fy, seed):
    """A few darker specks in an interior corner (inside the 9-slice corner region)."""
    r = rng("grime" + seed)
    for _ in range(5):
        lx, ly = int(r.integers(0, 4)), int(r.integers(0, 4))
        if lx + ly <= 3:
            X = x0 - lx if fx else x0 + lx
            Y = y0 - ly if fy else y0 + ly
            c.fill_px(X, Y, P_DEEP if (lx + ly) % 2 else P_SHADOW)


CORNERS = ((False, False), (True, False), (False, True), (True, True))


def framed(w, h, top, name):
    """A metal frame with brackets on all four corners; interior flat P_FILL below the top band list."""
    left = [OUT, M[3], M[1], OUT, P_SHADOW]
    bottom = [OUT, M[1], M[2], OUT, P_FILL]
    right = [OUT, M[1], M[2], OUT, P_FILL]
    c = sides(w, h, top, left, bottom, right)
    t = len(top)
    c.rgba[t:h - 5, 5:w - 5, :3] = P_FILL
    c.rgba[t:h - 5, 5:w - 5, 3] = 255
    if WEAR:
        for i, corner in enumerate(CORNERS):
            run_wear(c, corner, f"{name}{i}")
        corner_grime(c, w - 1 - BRACKET_T, h - 1 - BRACKET_T, True, True, name + "g3")
    for i, corner in enumerate(CORNERS):
        bracket(c, corner, f"{name}{i}")
    return c


def window():
    """Frame with a title band. 64x64; border left/right/bottom 18, top 21 (the band and its separator)."""
    w = h = 64
    top = [OUT, M[3], M[1], OUT, BAND[0]] + [BAND[1]] * 10 + [BAND[2], OUT, M[3], M[1], OUT, P_SHADOW]
    c = framed(w, h, top, "window")
    for y in range(4, 16):
        c.fill_px(4, y, BAND[2] if y > 4 else BAND[0])
        c.fill_px(w - 5, y, BAND[2])
    # Soot on the band where it runs under the brackets (wear).
    for x, y in () if not WEAR else ((7, 8), (8, 9), (7, 10), (w - 8, 9), (w - 9, 10), (w - 8, 11)):
        c.fill_px(x, y, BAND[2])
    rivet(c, 1, 17, 1)
    rivet(c, w - 3, 17, 2)
    b = FRAME_BORDER
    return c, dict(left=b, right=b, top=21, bottom=b)


def bottom_bar():
    """The bottom bar's frame (its center and its wings): the same 4 px metal and 1 px shadow as the window
    on every side, brackets on the corners. 64x64; border 18 on every side."""
    top = [OUT, M[3], M[1], OUT, P_SHADOW]
    c = framed(64, 64, top, "bottom_bar")
    b = FRAME_BORDER
    return c, dict(left=b, right=b, top=b, bottom=b)


def panel():
    """Recessed inner panel: shadowed top-left, lit bottom-right, grime in the corners. 16x16, border 5."""
    dark, light = (13, 11, 12), (62, 55, 49)
    n = 16
    c = sides(n, n, [dark, P_DEEP], [dark, P_DEEP], [light, P_SHADOW], [light, P_SHADOW])
    c.rgba[2:n - 2, 2:n - 2, :3] = P_SHADOW
    c.rgba[2:n - 2, 2:n - 2, 3] = 255
    for x, y, col in () if not WEAR else ((2, 2, (13, 11, 12)), (3, 2, P_DEEP), (2, 3, P_DEEP), (n - 3, n - 3, (30, 26, 25)),
                      (n - 1, n - 3, (44, 39, 35)), (n - 3, n - 1, (44, 39, 35)), (n - 1, 2, P_DEEP),
                      (1, n - 1, (30, 26, 25)), (n - 4, 1, (20, 17, 17))):
        c.fill_px(x, y, col)
    return c, dict(left=5, right=5, top=5, bottom=5)


def slot(hover=False):
    """The slot's frame, 36x36: a dark outline and a 2 px bevel ring with corner rivets; the center is
    transparent (slot_back and the icon show through). Drawn over the icon. Worn: chips, scratches, grime."""
    w = h = 36
    if hover:
        lit, mid, low = GOLD[0], GOLD[1], GOLD[2]
    else:
        lit, mid, low = M[4], M[3], M[2]
    c = sides(w, h, [OUT, mid], [OUT, mid], [OUT, low], [OUT, low])
    for x in range(11, 25):
        c.fill_px(x, 1, lit)
        c.fill_px(x, h - 2, mid)
    for y in range(11, 25):
        c.fill_px(1, y, lit if hover else mid)
        c.fill_px(w - 2, y, mid if hover else low)
    for (x, y), g in zip(((1, 1), (w - 3, 1), (1, h - 3), (w - 3, h - 3)), (0, 1, 1, 2)):
        if hover:
            for (dx, dy), col in zip(((0, 0), (1, 0), (0, 1), (1, 1)), (GOLD[0], GOLD[0], GOLD[1], GOLD[2])):
                c.fill_px(x + dx, y + dy, col)
        else:
            rivet(c, x, y, g)
    if not hover and WEAR:
        # Wear: scuffed and scratched bevel stretches, three chips in the outline.
        for x, y, col in ((6, 1, M[2]), (7, 1, M[2]), (16, 1, M[5]), (27, 1, M[4]), (1, 7, M[4]), (1, 26, M[2]),
                          (w - 2, 9, M[3]), (w - 2, 20, M[1]), (13, h - 2, M[1]), (21, h - 2, M[4]), (29, h - 2, M[1])):
            c.fill_px(x, y, col)
        for x, y, inx, iny in ((22, 0, 22, 1), (0, 15, 1, 15), (w - 1, 28, w - 2, 28)):
            c.rgba[y, x] = 0
            c.fill_px(inx, iny, OUT)
    if hover:
        for i in range(3, w - 3):
            for x, y in ((i, 2), (2, i), (i, h - 3), (w - 3, i)):
                c.fill_px(x, y, GOLD[3])
    return c


def slot_back():
    """The slot's background, 32x32, drawn in greys so the rarity or role color tints it (multiply):
    a dark inner ring, then a mottled texture with a soft vignette, as the references' backgrounds."""
    n = 32
    c = Canvas(n, n)
    r = rng("slot_back")
    noise = blocky_noise(n, n, r, cells=(4, 2), weights=(0.6, 0.4))
    yy, xx = grid(n, n)
    d = np.sqrt(((xx - 14.5) / 15.5) ** 2 + ((yy - 14.5) / 15.5) ** 2)
    v = np.clip(1.15 - d, 0, 1)
    t = 0.5 * noise + 0.75 * v
    greys = [52, 84, 120, 158, 196]
    lv = np.digitize(t, [0.42, 0.62, 0.8, 0.98])
    for i, g in enumerate(greys):
        c.fill(lv == i, (g, g, g))
    ring = np.zeros((n, n), bool)
    ring[0, :] = ring[-1, :] = ring[:, 0] = ring[:, -1] = True
    for x, y in ((1, 1), (n - 2, 1), (1, n - 2), (n - 2, n - 2)):
        ring[y, x] = True
    c.fill(ring, (8, 8, 10))
    return c


BUTTON = {
    # outline, top lit line, left lit line, bottom/right shade, fill top, fill, fill bottom, worn (rubbed) tone
    "normal": (OUT, (140, 126, 106), (108, 98, 86), (30, 27, 26), (82, 73, 64), (66, 59, 53), (52, 47, 43), (180, 164, 138)),
    "hover": (OUT, (222, 186, 118), (164, 134, 86), (36, 31, 28), (100, 89, 76), (82, 73, 63), (64, 57, 50), (250, 226, 168)),
    "pressed": (OUT, (24, 21, 21), (24, 21, 21), (92, 84, 74), (44, 40, 37), (54, 48, 44), (60, 54, 49), (70, 63, 57)),
    "disabled": (OUT, (66, 64, 64), (58, 56, 57), (28, 27, 29), (48, 47, 48), (43, 42, 43), (38, 37, 38), (76, 74, 74)),
}


def _button(w, h, state, studs=False):
    """A bevelled button with cut corners; its wear stays within 6 px of the corners (the 9-slice corners)."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    pressed = state == "pressed"
    right_col = (low if not pressed else (78, 70, 62))
    c = sides(w, h, [o, top, ftop], [o, left, fill], [o, low, fbot], [o, right_col, fill])
    c.rgba[3:h - 3, 3:w - 3, :3] = fill
    c.rgba[3:h - 3, 3:w - 3, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    for x, y in ((1, 1), (w - 2, 1), (1, h - 2), (w - 2, h - 2)):
        c.fill_px(x, y, o)
    # Worn edges: the lit bevel rubbed bright near the corners, a dull scuff, grime in the low corner.
    if not WEAR:
        pass
    elif not pressed:
        for x, y in ((2, 1), (3, 1), (w - 6, 1), (1, 2), (1, 3)):
            c.fill_px(x, y, worn)
        c.fill_px(5, 1, fill)
        c.fill_px(w - 3, h - 2, (20, 17, 18))
        c.fill_px(w - 4, h - 2, (24, 21, 21))
        c.fill_px(w - 3, h - 3, fbot)
        c.fill_px(2, h - 3, fbot)
    else:
        c.fill_px(3, 1, (34, 30, 29))
        c.fill_px(w - 4, h - 2, (108, 98, 86))
    if WEAR:
        c.rgba[0, w - 4] = 0                       # a chip out of the top outline, near the right corner
        c.fill_px(w - 4, 1, o)
        c.rgba[h - 4, 0] = 0                       # and out of the left outline, near the bottom
        c.fill_px(1, h - 4, o)
    if studs:
        for x, y in ((4, 4), (w - 6, 4), (4, h - 6), (w - 6, h - 6)):
            c.fill_px(x, y, worn if state in ("normal", "hover") else top)
            c.fill_px(x + 1, y + 1, (30, 27, 26))
    return c


def button(state):
    """Text button, 32x16; border left/right 7, top/bottom 4 (the wear lives in the corners)."""
    return _button(32, 16, state), dict(left=7, right=7, top=4, bottom=4)


def button_square(state):
    """Square icon button, 32x32, border 7: the frame of the window buttons and the auto switch."""
    return _button(32, 32, state, studs=True), dict(left=7, right=7, top=7, bottom=7)


def glyph_canvas(art, palette, w=20, h=20):
    c = Canvas(w, h)
    rows = art.strip("\n").split("\n")
    for y, row in enumerate(rows[:h]):
        for x, ch in enumerate(row[:w]):
            if ch in palette:
                c.fill_px(x, y, palette[ch])
    return c


GLYPH_BAG = """
....................
......oooooooo......
....ooLLmmmmmmoo....
...oLoo......oodo...
..oLoooooooooooodo..
.oLLLLLLLLLLLLLLLmo.
.oLmmLdmmmmmmLdmmdo.
.oLmmLdmmmmmmLdmmdo.
.oLmmLdmmmmmmLdmmdo.
.oLmmLdmmmmmmLdmmdo.
.oLmLLLLmmmmLLLLmdo.
.oLmLodLmmmmLodLmdo.
.oooLLLLooooLLLLooo.
.oLddLdddddddLddddo.
.oLmmoommmmmmoommdo.
.oLmmmmmmmmmmmmmmdo.
.oLmmmmmmmmmmmmmddo.
..oddddddddddddddo..
...oooooooooooooo...
....................
"""

GLYPH_BUST = """
....................
.......oooooo.......
......oLLLLmmo......
.....oLLLmmmmdo.....
.....oLLmmmmmdo.....
.....oLmmmmmmdo.....
.....oLmmmmmmdo.....
.....oLmmmmmmdo.....
......oLmmmmdo......
.......oddddo.......
.......oLmmdo.......
....oooommmdoooo....
...oLLLLmmmmmmmdo...
..oLLmmmmmmmmmmmdo..
..oLmmmmmmmmmmmmdo..
.oLLmmmmmmmmmmmmmdo.
.oLmmmmmmmmmmmmmmdo.
.oLmmmmmmmmmmmmmddo.
.oooooooooooooooooo.
....................
"""

GLYPH_BOOK = """
....................
.........oo.........
........oLmo........
......ooLLmmoo......
.....oLLLLmmmdo.....
......oLLmmmdo......
......oLmoomdo......
......ooo..ooo......
....................
.ooooo........ooooo.
oLLLLLooo..oooLLLLmo
oLmmmmLLLooLmmmmmmdo
oLmmmmmmmdommmmmmmdo
oLmddddmmdommddddmdo
oLmmmmmmmdommmmmmmdo
oLmdddmmmdommmdddmdo
oooooooooooooooooooo
oLLLLLLLLooLLLLLLLmo
oddddddddooddddddddo
.oooooooo..oooooooo.
"""

GLYPH_HAND = """
....................
........oo..........
.......oLmo.........
.....oooLmooo.......
....oLmoLmoLmo......
....oLmoLmoLmo......
....oLmoLmoLmo.oo...
....oLmoLmoLmooLmo..
....oLmoLmoLmoLmmo..
....oLmmLmmLmoLmo...
.oo.oLmmmmmmmmLmo...
oLmooLmmmmmmmmmdo...
oLmmoLmmmmmmmmmdo...
.oLmmLmmmmmmmmmdo...
..oLmmmmmmmmmmddo...
...oLmmmmmmmmmddo...
....oLmmmmmmmddo....
.....oLmmmmmmdo.....
.....oooooooooo.....
....................
"""


def glyph(name, palette=None):
    """20x20 glyphs for the square buttons: inventory (a satchel with a flap, two buckled straps and a shoulder
    strap), stats (a bust), skills (an open book with a star above it), manual (an open hand), auto (arrows round
    a ring)."""
    if name == "auto":
        return glyph_auto(palette or GLYPH_GOLD)
    arts = {"inventory": GLYPH_BAG, "stats": GLYPH_BUST, "skills": GLYPH_BOOK, "manual": GLYPH_HAND}
    return glyph_canvas(arts[name], palette or GLYPH)


def glyph_auto(pal):
    """Autobattle on: two arrows chasing each other round a ring, clockwise, a small stud in the middle."""
    n = 20
    c = Canvas(n, n)
    yy, xx = grid(n, n)
    d = np.sqrt((xx - 10) ** 2 + (yy - 10) ** 2)
    ang = (np.degrees(np.arctan2(yy - 10, xx - 10)) + 360) % 360
    ring = (d > 5.4) & (d <= 7.8)
    gaps = ((ang > 280) & (ang < 350)) | ((ang > 100) & (ang < 170))
    ring &= ~gaps
    c.fill(ring, pal["m"])
    c.fill(ring & (d <= 6.4) & ((xx + yy) < 20), pal["L"])
    c.fill(ring & (d > 6.4) & ((xx + yy) >= 20), pal["d"])
    # Arrowheads at the clockwise end of each arc, pointing along the ring into the gap.
    for a0, a1 in ((280, 322), (100, 142)):
        r0, r1 = np.radians(a0), np.radians(a1)
        pts = [(10 + 3.4 * np.cos(r0), 10 + 3.4 * np.sin(r0)), (10 + 10.0 * np.cos(r0), 10 + 10.0 * np.sin(r0)),
               (10 + 6.6 * np.cos(r1), 10 + 6.6 * np.sin(r1))]
        head = polygon(n, n, pts)
        c.fill(head, pal["m"])
        c.fill(head & (yy < 10), pal["L"])
    for x, y in ((9, 9), (10, 9), (9, 10)):
        c.fill_px(x, y, pal["L"])
    c.fill_px(10, 10, pal["m"])
    c.outline(pal["o"])
    return c


def baked_button(glyph_name, state):
    """A window button: the square frame with its glyph baked in (1 px lower when pressed, dim when disabled)."""
    c = button_square(state)[0]
    g = glyph(glyph_name, GLYPH_DIM if state == "disabled" else (GLYPH_GOLD if state == "hover" else None))
    oy = 7 if state == "pressed" else 6
    a = g.rgba
    m = a[..., 3] > 0
    c.rgba[oy:oy + 20, 6:26][m] = a[m]
    return c


def page_button(direction, state):
    """The skill bar's page switcher buttons, 11x11, Simple: a small bevelled plate with an arrow."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w = h = 11
    pressed = state == "pressed"
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low if not pressed else (78, 70, 62)])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    if WEAR:
        c.fill_px(2, 1, worn if not pressed else top)
        c.fill_px(w - 3, h - 2, (20, 17, 18))
    pal = GLYPH_GOLD if state == "hover" else (GLYPH_DIM if state == "disabled" else GLYPH)
    oy = 4 + (1 if pressed else 0)
    # A 5-wide, 3-tall triangle, lit on its left half.
    tri = [(5, 0), (4, 1), (5, 1), (6, 1), (3, 2), (4, 2), (5, 2), (6, 2), (7, 2)]
    for x, ty in tri:
        y = oy + (ty if direction == "up" else 2 - ty)
        col = pal["L"] if x <= 5 else pal["m"]
        if direction == "down":
            col = pal["m"] if x <= 5 else pal["d"]
        c.fill_px(x, y, col)
    for x in range(3, 8):                    # a dark line under (or over) the triangle's base
        c.fill_px(x, oy + (3 if direction == "up" else -1), pal["o"])
    return c


def bar_back():
    """The bars' recessed track, 16x12; border left/right 6, top/bottom 2. The fill sits inside with a 2 px inset
    (8 px tall). Its end caps carry the wear: a chipped corner and grime."""
    dark, light = (12, 9, 11), (66, 56, 52)
    w, h = 16, 12
    c = sides(w, h, [OUT, dark], [OUT, dark], [OUT, light], [OUT, light])
    c.rgba[2:h - 2, 2:w - 2, :3] = (27, 20, 22)
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    c.rgba[0, 0] = c.rgba[0, w - 1] = c.rgba[h - 1, 0] = c.rgba[h - 1, w - 1] = 0
    if WEAR:
        c.fill_px(3, h - 2, (92, 80, 74))       # a rubbed bright spot on the lower lip
        c.fill_px(w - 4, h - 2, (44, 37, 35))   # grime
        c.rgba[0, 4] = 0                        # a chip in the top outline
        c.fill_px(4, 1, OUT)
    return c, dict(left=6, right=6, top=2, bottom=2)


def bar_tuck_shadow(right=False):
    """The shadow the bar's center casts on a wing where the wing tucks under it: 3x4, Simple, stretched to the
    wing's height. The left one sits on the left wing with its dark column against the center's left edge;
    the right one is its mirror. Black-blue at alpha 150, 90, 40 (hard steps, no blur)."""
    c = Canvas(3, 4)
    for i, a in enumerate((40, 90, 150)):
        x = 2 - i if right else i
        c.rgba[:, x, :3] = OUT
        c.rgba[:, x, 3] = a
    return c


def _fill(rows):
    c = Canvas(4, len(rows))
    for y, col in enumerate(rows):
        c.rgba[y, :, :3] = col
        c.rgba[y, :, 3] = 255
    return c


def bar_health():
    """Health fill, 4x8: deep red, a bright band under the top edge, darker toward the bottom, a faint lower glow.
    Columns all alike, so it stretches or fills (Image Filled, Horizontal) cleanly."""
    return _fill([(118, 14, 30), (198, 46, 58), (168, 18, 42), (136, 10, 34), (112, 6, 32), (86, 4, 30),
                  (66, 2, 30), (98, 10, 34)])


def bar_mana():
    """Mana fill, 4x8: deep blue, the same structure as bar_health."""
    return _fill([(26, 56, 118), (78, 138, 210), (44, 102, 182), (20, 76, 152), (12, 60, 128), (8, 44, 104),
                  (4, 30, 78), (16, 54, 112)])


# The looped slot's running light (Yura, 2026-12-10: the light alone, no badge): light, main and shade green, and the
# dark coin's color the manifest names.
LOOP = [(206, 255, 160), (96, 228, 84), (42, 152, 58)]
LOOP_COIN = (12, 30, 20)
LOOP_FRAMES = 12                        # slot_loop_anim frames for one lap
LOOP_LAP = 1.2                          # suggested lap time, seconds (UiConfig)
LOOP_TRAIL = [(LOOP[0], 255)] * 5 + [(LOOP[1], 255)] * 5 + [(LOOP[2], 255)] * 5 + [(LOOP[2], 160)] * 4
LOOP_GLOW = 90                          # the steady ring glow under the running light (alpha)
LOOP_ECHO = [(LOOP[0], 230)] * 4 + [(LOOP[1], 200)] * 4 + [(LOOP[2], 140)] * 3     # insets 0 and 2, under the head


def loop_path(n=36, inset=1):
    """The slot's frame ring at the given inset, clockwise from its top-left corner: (x, y) per step."""
    a, b = inset, n - 1 - inset
    top = [(x, a) for x in range(a, b)]
    right = [(b, y) for y in range(a, b)]
    bottom = [(x, b) for x in range(b, a, -1)]
    left = [(a, y) for y in range(b, a, -1)]
    return top + right + bottom + left


def button_auto_anim(frame):
    """The autobattle switch's light while autobattle is on (Yura, 2026-12-10): the looped slot's running light on
    the 32x32 square button's frame ring, same colors, frames and lap time."""
    return slot_loop_anim(frame, 32)


def slot_loop_anim(frame, n=36):
    """One frame of the looped slot's light (v3d, Yura 2026-12-10: more noticeable, no badge): a faint steady glow
    on the whole bevel ring (so a still frame still reads as looped) and two bright segments on opposite sides
    running clockwise round it, each with a long stepped fading tail and a 3 px wide head (rings at insets 0, 1, 2).
    Transparent elsewhere; drawn over the slot's frame."""
    c = Canvas(n, n)
    path = loop_path(n)
    hi = n - 1
    for x, y in path:
        c.fill(rect(n, n, x, y, x, y), LOOP[2], LOOP_GLOW)
    for half in (0, len(path) // 2):
        head = (frame * len(path) // LOOP_FRAMES + half) % len(path)
        for i, (col, alpha) in enumerate(LOOP_TRAIL):
            x, y = path[(head - i) % len(path)]
            c.fill(rect(n, n, x, y, x, y), col, alpha)
        for i, (col, alpha) in enumerate(LOOP_ECHO):
            x, y = path[(head - i) % len(path)]
            for inset in (0, 2):
                ex, ey = min(max(x, inset), hi - inset), min(max(y, inset), hi - inset)
                if inset == 0:
                    ex, ey = (0 if x <= 1 else hi if x >= hi - 1 else ex), (0 if y <= 1 else hi if y >= hi - 1 else ey)
                c.fill(rect(n, n, ex, ey, ex, ey), col, alpha)
    return c


# Equipment slot silhouettes: dim grey glyphs on the 32x32 icon grid, shown inside an empty slot.
EQ = [(124, 118, 112), (96, 91, 87), (74, 70, 68), (52, 49, 49)]
EQ_OUT = (26, 23, 26)


def _eq(c, mask, cuts=(0.25, 0.65, 0.9)):
    lv = shade_levels(mask, cuts=cuts)
    for i, col in enumerate(EQ):
        c.fill(mask & (lv == i), col)


def equip(kind):
    n = 32
    c = Canvas(n, n)
    yy, xx = np.mgrid[0:n, 0:n]
    s, k = sk(n, n)
    if kind == "main_hand":
        blade = (s >= -4) & (s <= 26) & (k >= 29) & (k <= 33) & (np.abs(k - 31) <= np.minimum(2, (26 - s) / 1.5))
        c.fill(blade, EQ[1])
        c.fill(blade & (k <= 30), EQ[0])
        c.fill(blade & (k >= 33), EQ[2])
        c.fill((s >= -8) & (s <= -6) & (k >= 23) & (k <= 39), EQ[1])
        c.fill((s == -6) & (k >= 23) & (k <= 39), EQ[2])
        c.fill((s >= -17) & (s <= -9) & (k >= 30) & (k <= 32), EQ[2])
        c.fill(ellipse(n, n, 5.6, 25.4, 2.6, 2.6), EQ[1])
    elif kind == "off_hand":
        sh = polygon(n, n, [(5, 4), (26, 4), (26, 15), (22, 23), (15.5, 29), (9, 23), (5, 15)])
        _eq(c, sh)
        c.fill(sh & ((xx == 15) | (xx == 16)) & (yy > 6), EQ[3])
        c.fill(sh & ((yy == 12) | (yy == 13)) & (xx > 6) & (xx < 25), EQ[3])
        c.fill(ellipse(n, n, 16, 13, 2.2, 2.2), EQ[0])
    elif kind == "helmet":
        dome = ellipse(n, n, 16, 16, 11, 11) & (yy < 20)
        rim = rect(n, n, 4, 18, 27, 20)
        _eq(c, dome)
        c.fill(rim, EQ[1])
        c.fill(rim & (yy == 20), EQ[2])
        c.fill(rect(n, n, 15, 6, 16, 17), EQ[2])
        c.fill(rect(n, n, 15, 18, 16, 27), EQ[1])
        c.fill(rect(n, n, 16, 18, 16, 27), EQ[2])
        c.fill(rect(n, n, 6, 21, 9, 27), EQ[2])
        c.fill(rect(n, n, 22, 21, 25, 27), EQ[3])
    elif kind == "armor":
        body = polygon(n, n, [(5, 7), (11, 4), (15.5, 9), (20, 4), (26, 7), (27, 14), (23, 15), (23, 28), (8, 28), (8, 15), (4, 14)])
        _eq(c, body)
        c.fill(polygon(n, n, [(12, 5), (15.5, 10), (19, 5)]), EQ[3])
        c.fill(body & (yy == 21), EQ[3])
        c.fill(body & ((xx == 11) | (xx == 20)) & (yy > 11) & (yy < 27), EQ[2])
        c.fill(rect(n, n, 15, 20, 16, 22), EQ[0])
    elif kind == "gloves":
        hand = polygon(n, n, [(8, 14), (9, 5), (12, 4), (13, 12), (14, 3), (17, 3), (18, 12), (19, 4), (22, 5), (22, 13),
                              (25, 9), (27, 11), (23, 21), (21, 23), (10, 23)])
        cuff = rect(n, n, 9, 22, 22, 29)
        _eq(c, hand)
        c.fill(cuff, EQ[1])
        c.fill(cuff & (yy == 22), EQ[0])
        c.fill(cuff & (xx >= 20), EQ[2])
        c.fill(hand & ((xx == 13) | (xx == 18)) & (yy > 4) & (yy < 13), EQ[3])
        c.fill(hand & (yy == 15) & (xx > 9) & (xx < 22), EQ[2])
    elif kind == "boots":
        boot = polygon(n, n, [(9, 3), (19, 3), (19, 19), (27, 22), (28, 28), (6, 28), (7, 19)])
        _eq(c, boot)
        c.fill(rect(n, n, 9, 3, 19, 6), EQ[0])
        c.fill(rect(n, n, 9, 6, 19, 6), EQ[2])
        c.fill(boot & (yy == 28), EQ[3])
        c.fill(boot & (yy == 26) & (xx > 6), EQ[2])
        c.fill(boot & ((xx + yy) % 3 == 0) & (xx > 10) & (xx < 17) & (yy > 9) & (yy < 18), EQ[2])
    elif kind == "ring":
        d = np.sqrt((xx + 0.5 - 16) ** 2 + (yy + 0.5 - 18) ** 2)
        band = (d > 5.5) & (d <= 9)
        _eq(c, band)
        gem = polygon(n, n, [(11, 9), (16, 4), (21, 9), (16, 13)])
        c.fill(rect(n, n, 13, 9, 19, 10), EQ[2])
        c.fill(gem, EQ[1])
        c.fill(gem & (xx < 16) & (yy < 9), EQ[0])
        c.fill(gem & (xx >= 16) & (yy >= 9), EQ[2])
    elif kind == "earring":
        d = np.sqrt((xx + 0.5 - 16) ** 2 + (yy + 0.5 - 10) ** 2)
        hoop = (d > 4) & (d <= 6) & ~((yy < 7) & (xx > 16))
        c.fill(hoop, EQ[1])
        c.fill(hoop & (xx < 15), EQ[0])
        c.fill(rect(n, n, 15, 16, 16, 19), EQ[2])
        drop = polygon(n, n, [(16, 19), (21, 24), (16, 30), (11, 24)])
        _eq(c, drop)
    elif kind == "necklace":
        d = np.sqrt(((xx + 0.5 - 16) / 11.5) ** 2 + ((yy + 0.5 - 6) / 13) ** 2)
        chain = (d > 0.86) & (d <= 1.0) & (yy > 4)
        links = chain & (((xx + yy) % 3) != 0)
        c.fill(links, EQ[1])
        c.fill(links & (xx < 16), EQ[0])
        pend = polygon(n, n, [(16, 17), (21, 22), (16, 29), (11, 22)])
        _eq(c, pend)
        c.fill(rect(n, n, 15, 15, 16, 17), EQ[2])
    elif kind == "cloak":
        cl = polygon(n, n, [(12, 3), (20, 3), (23, 10), (27, 28), (16, 30), (5, 28), (9, 10)])
        _eq(c, cl)
        c.fill(polygon(n, n, [(12, 4), (20, 4), (19, 10), (13, 10)]), EQ[3])
        c.fill(cl & ((xx == 12) | (xx == 20)) & (yy > 13) & (yy < 28), EQ[2])
        c.fill(cl & (xx == 16) & (yy > 14), EQ[3])
        c.fill(ellipse(n, n, 16, 12, 1.8, 1.8), EQ[0])
    c.outline(EQ_OUT)
    return c


EQUIP_KINDS = ["main_hand", "off_hand", "helmet", "armor", "gloves", "boots", "ring", "earring", "necklace", "cloak"]


# ---- Step 2 (the whole set): the remaining kit sprites, in the approved v3d look (no wear, no ornaments). ----

def slot_pressed():
    """The slot's frame while pressed, 36x36: the bevel inverted and darker (dark top-left, lit bottom-right), as the
    buttons' pressed state, and an inner shadow on the icon's top and left edges, so the slot reads pushed in."""
    w = h = 36
    c = sides(w, h, [OUT, M[0]], [OUT, M[0]], [OUT, M[3]], [OUT, M[3]])
    for x in range(11, 25):
        c.fill_px(x, h - 2, M[4])
    for y in range(11, 25):
        c.fill_px(w - 2, y, M[4])
    for x, y in ((1, 1), (w - 3, 1), (1, h - 3), (w - 3, h - 3)):
        for (dx, dy), col in zip(((0, 0), (1, 0), (0, 1), (1, 1)), (M[1], M[2], M[2], M[4])):
            c.fill_px(x + dx, y + dy, col)
    for d, alpha in ((3, 170), (4, 90)):        # under slot_back's own dark ring (inset 2)
        c.fill(rect(w, h, d, d, w - 3, d), OUT, alpha)
        c.fill(rect(w, h, d, d + 1, d, h - 3), OUT, alpha)
    return c


LOCK = """
...ooooo...
..oLLLLLo..
..oLo.oLo..
..oLo.oLo..
..oLo.oLo..
ooooooooooo
oWWWWWWWWso
oWWWoooWsso
oWWWoooWsso
oWWssosssso
oWssssssSSo
ooooooooooo
"""


def slot_lock():
    """The lock overlay, 36x36: a small steel padlock (11x12, dark outline) in the slot's top-right corner
    (x 22..32, y 3..14), clear of the count (top left) and of an enhanced item's +N (bottom left, Yura 2026-12-12);
    the item stays fully visible. Shown on a locked item. All one red inside its dark outline (Yura, 2026-12-12:
    the active lock is red, one color), so it reads at a glance as "locked"."""
    c = Canvas(36, 36)
    red = (214, 52, 44)
    pal = {"o": OUT, "L": red, "m": red, "d": red, "W": red, "s": red, "S": red}
    for y, row in enumerate(LOCK.strip("\n").split("\n")):
        for x, ch in enumerate(row):
            if ch in pal:
                c.fill_px(22 + x, 3 + y, pal[ch])
    return c


def slot_disabled():
    """The dim overlay, 36x36: the icon rect (2, 2, 32x32) under black at alpha 130 (colors.dim), the frame left
    alone. Shown over the icon of a slot that can't be used (a consumable at none, a window button's slot)."""
    c = Canvas(36, 36)
    c.fill(rect(36, 36, 2, 2, 33, 33), (0, 0, 0), 130)
    return c


def close_button(state):
    """The window's close button, 11x11 (it fits the title band, rows 4..15): the page buttons' plate with an X."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w = h = 11
    pressed = state == "pressed"
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low if not pressed else (78, 70, 62)])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    pal = GLYPH_GOLD if state == "hover" else GLYPH
    oy = 1 if pressed else 0
    for i in range(5):
        x0, x1, y = 3 + i, 7 - i, 3 + i + oy
        c.fill_px(x0, y, pal["L"] if i < 2 else pal["m"])
        c.fill_px(x1, y, pal["m"] if i < 3 else pal["d"])
    for i in range(5):                          # a dark shadow under each stroke
        y = 4 + i + oy
        if y <= h - 3:
            for x in (3 + i, 7 - i):
                if c.rgba[y, x, 3] and tuple(c.rgba[y, x, :3]) == tuple(fill):
                    c.fill_px(x, y, pal["o"])
    return c


def tooltip():
    """The tooltip's frame, 16x16, border 5: a slimmer frame than the window (outline, lit bevel, metal, outline),
    a near-black warm interior so text reads; edges constant, center flat."""
    n = 16
    top = [OUT, M[3], M[1], OUT, P_DEEP]
    left = [OUT, M[3], M[1], OUT, P_DEEP]
    bottom = [OUT, M[1], M[2], OUT, P_DEEP]
    right = [OUT, M[1], M[2], OUT, P_DEEP]
    c = sides(n, n, top, left, bottom, right)
    c.rgba[4:n - 4, 4:n - 4, :3] = P_DEEP
    c.rgba[4:n - 4, 4:n - 4, 3] = 255
    for x, y in ((0, 0), (n - 1, 0), (0, n - 1), (n - 1, n - 1)):
        c.rgba[y, x] = 0
    for x, y in ((1, 1), (n - 2, 1), (1, n - 2), (n - 2, n - 2)):
        rivet_px = M[4] if (x, y) == (1, 1) else M[2]
        c.fill_px(x, y, rivet_px)
    return c, dict(left=5, right=5, top=5, bottom=5)


def bar_xp():
    """Experience fill, 4x8: amber gold, the same structure as bar_health (fits bar_back's 2 px inset)."""
    return _fill([(132, 86, 22), (250, 214, 112), (226, 170, 58), (196, 134, 36), (164, 104, 26), (130, 78, 20),
                  (98, 56, 18), (140, 92, 28)])


def scroll_track():
    """The scrollbar's track, 12x16, vertical; border left/right 5, top/bottom 4 (meant for its own width, stretched
    along its height). A recessed groove like bar_back, constant along its length."""
    w, h = 12, 16
    dark, light = (12, 9, 11), (66, 56, 52)
    c = sides(w, h, [OUT, dark], [OUT, dark], [OUT, light], [OUT, light])
    c.rgba[2:h - 2, 2:w - 2, :3] = (27, 20, 22)
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    c.rgba[0, 0] = c.rgba[0, w - 1] = c.rgba[h - 1, 0] = c.rgba[h - 1, w - 1] = 0
    return c, dict(left=5, right=5, top=4, bottom=4)


def scroll_thumb():
    """The scrollbar's thumb, 8x14, Sliced (border left/right 3, top/bottom 4): a small metal plate, lit top-left,
    that sits in the track with a 2 px inset; its center is flat so it stretches cleanly."""
    w, h = 8, 14
    c = sides(w, h, [OUT, M[4], M[3]], [OUT, M[4], M[3]], [OUT, M[1], M[2]], [OUT, M[1], M[2]])
    c.rgba[3:h - 3, 3:w - 3, :3] = M[2]
    c.rgba[3:h - 3, 3:w - 3, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    return c, dict(left=3, right=3, top=4, bottom=4)


def tab(active=False):
    """A window tab, 32x16, border left/right 7, top 4, bottom 3 (Sliced). Normal: the button's bevel, darker, with a
    dark line at its foot (it sits behind the panel). Active: one px taller look, lit, and open at the foot in the
    window's interior color, so it joins the panel under it."""
    w, h = 32, 16
    if active:
        o, top, left, low, ftop, fill = OUT, (140, 126, 106), (108, 98, 86), (30, 27, 26), (60, 53, 47), P_FILL
        c = sides(w, h, [o, top, ftop], [o, left, fill], [], [o, low, fill])
        c.rgba[3:h, 3:w - 3, :3] = fill
        c.rgba[3:h, 3:w - 3, 3] = 255
        c.rgba[h - 1, 2:w - 2, :3] = fill
    else:
        o, top, left, low, ftop, fill = OUT, (96, 86, 76), (78, 70, 62), (26, 23, 22), (52, 46, 42), (42, 37, 34)
        c = sides(w, h, [None, o, top, ftop], [o, left, fill], [o, OUT], [o, low, fill])
        c.rgba[4:h - 2, 3:w - 3, :3] = fill
        c.rgba[4:h - 2, 3:w - 3, 3] = 255
        c.rgba[0, :] = 0
    for x, y in ((0, 0), (w - 1, 0), (0, 1), (w - 1, 1)) if not active else ((0, 0), (w - 1, 0)):
        c.rgba[y, x] = 0
    if active:
        c.fill_px(1, 1, OUT)
        c.fill_px(w - 2, 1, OUT)
    else:
        c.fill_px(1, 2, OUT)
        c.fill_px(w - 2, 2, OUT)
    return c, dict(left=7, right=7, top=4, bottom=3)


ICON_COMBAT = """
oo............oo
oLmo........omLo
omLmo......omLdo
.omLmo....omLdo.
..omLmo..omLdo..
...omLmoomLdo...
....omLmmLdo....
.....omLmLo.....
.....oLmmLdo....
....oLdoomLdo...
.oooLdo..omddooo
.oGGdo....omdGGo
.ogGo......odGgo
oGgoGo....oGoGgo
oggo.o....o.oggo
.oo..........oo.
"""

ICON_DEAD = """
....oooooo....
..ooLLLLmmoo..
.oLLLLmmmmmdo.
.oLLmmmmmmmdo.
oLLmmmmmmmmmdo
oLmooommooomdo
oLmoooommooodo
oLmooommmooodo
.oLmmmoomddmo.
..odmmoomdddo.
...oLmmmmmdo..
...omomommdo..
...odododddo..
....oooooooo..
"""


def icon_small(name, palette=None):
    """16x16 group panel icons: combat (two crossed swords, gold hilts), dead (a small skull)."""
    pal = dict(palette or GLYPH)
    pal["G"], pal["g"] = GOLD[1], GOLD[2]
    art = ICON_COMBAT if name == "combat" else ICON_DEAD
    rows = art.strip("\n").split("\n")
    w = max(len(r) for r in rows)
    c = glyph_canvas(art, pal, 16, 16)
    if w < 16:                                  # center the 14 px skull
        c2 = Canvas(16, 16)
        c2.rgba[1:15, 1:15] = c.rgba[:14, :14]
        c = c2
    return c


# The skill bar's layout lock (Yura, 2026-12-10): closed = the slots can't be dragged, swapped or removed; open =
# editable. Rows are the plate's inside (x 2..8, y 2..8); "." is the plate's fill. L m d: glyph light, mid, dark;
# A B C: the closed body's warm brass (light, mid, dark), so "locked" reads at a glance; o: the glyph's dark.
LOCK_CLOSED = """
.......
..LLm..
.LoooD.
.L...d.
.AAAAB.
.ABoBC.
.BCCCC.
"""
LOCK_OPEN = """
.LLm...
LoooD..
L...d..
....d..
.LLLLm.
.Lmomd.
.mdddd.
"""
LOCK_BRASS = {"A": (222, 192, 136), "B": (182, 146, 92), "C": (124, 94, 58)}


def lock_button(locked, state):
    """The skill bar's layout lock toggle, 11x12, Simple: the page buttons' plate (one row taller, so it spans the
    vitals row) with a padlock: closed (shackle down in a brass body) or open (the shackle lifted and swung left, its
    free leg out of the body). Hover turns the glyph gold, pressed moves it 1 px down and inverts the bevel."""
    o, top, left, low, ftop, fill, fbot, worn = BUTTON[state]
    w, h = 11, 12
    pressed = state == "pressed"
    c = sides(w, h, [o, top], [o, left], [o, low], [o, low if not pressed else (78, 70, 62)])
    c.rgba[2:h - 2, 2:w - 2, :3] = fill
    c.rgba[2:h - 2, 2:w - 2, 3] = 255
    for x, y in ((0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)):
        c.rgba[y, x] = 0
    if WEAR:
        c.fill_px(2, 1, worn if not pressed else top)
        c.fill_px(w - 3, h - 2, (20, 17, 18))
    gold = state == "hover"
    pal = dict(GLYPH_GOLD if gold else GLYPH)
    pal["D"] = pal["d"]
    pal.update({"A": pal["L"], "B": pal["m"], "C": pal["d"]} if gold else LOCK_BRASS)
    oy = 2 + (1 if pressed else 0)
    for y, row in enumerate((LOCK_CLOSED if locked else LOCK_OPEN).strip("\n").split("\n")):
        for x, ch in enumerate(row):
            if ch in pal:
                c.fill_px(2 + x, oy + y, pal[ch])
    # A dark line under the body, as under the page arrows (inside the plate only).
    if oy + 7 <= h - 3:
        for x in range(3, 8):
            c.fill_px(x, oy + 7, pal["o"])
    return c
