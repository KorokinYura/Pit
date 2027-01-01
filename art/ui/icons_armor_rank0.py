"""The armor of rank 0: the open helmet of plain heavy armor, the militia's step (blue quilt, bronze scales, boar hide), Greywatch's (dark steel, a thin gold line)."""
import numpy as np

from icons import DARK_LEATHER, GOLDM, LEATHER, LINEN, N, OL, TAN, paint, put
from icons_p08m2 import IVORY
from icons_p08m3 import BLUE
from icons_p08m4 import BEAR, SILK, WOOD
from icons_rank0 import BOAR, BRISTLE, BRONZE, CASTLE, GREEN, WORN, _part, recipe
from pix import Canvas, capsule, dilate, edge, ellipse, grid, polygon, rect

CLOTH = [(112, 122, 148), (78, 88, 112), (54, 62, 82), (34, 40, 56)]          # Greywatch's dark wool
BLACK_LEATHER = [(128, 108, 96), (92, 74, 68), (62, 50, 48), (40, 32, 33)]
DARK = (28, 24, 32)
MIDDLE = 15.5


def _mirrored(points):
    return [(2 * MIDDLE - x, y) for x, y in points]


def _pair(c, points, cols, dark):
    """A part on both sides, the far one a tone darker."""
    left, right = polygon(N, N, points), polygon(N, N, _mirrored(points))
    _part(c, left, cols)
    _part(c, right, [*cols[1:], dark])
    return left, right


def _belt(c, where, y, buckle):
    yy, xx = np.mgrid[0:N, 0:N]
    c.fill(where & (yy == y), DARK_LEATHER[1])
    c.fill(where & (yy == y + 1), DARK_LEATHER[3])
    put(c, [(14, y - 1), (15, y - 1), (16, y - 1), (17, y - 1), (14, y + 2), (15, y + 2), (16, y + 2), (17, y + 2), (14, y), (14, y + 1), (17, y), (17, y + 1)], buckle[1])
    put(c, [(14, y - 1), (15, y - 1)], buckle[0])


def _neck(c, color=DARK):
    c.fill(polygon(N, N, [(12.5, 3), (MIDDLE, 8), (18.5, 3)]), color)


SLEEVE = [(7, 5), (11, 6), (11, 13), (7, 21), (2, 19)]
SHIRT = [(8, 4), (13, 3), (MIDDLE, 7), (18, 3), (23, 4), (23.5, 12), (24, 28), (26, 30), (5, 30), (7, 28), (7.5, 12)]
GOWN = [(8, 3), (13, 2), (MIDDLE, 6), (18, 2), (23, 3), (22.6, 14), (26, 30), (5, 30), (8.4, 14)]
CHEST = [(8, 5), (12, 4), (MIDDLE, 8.4), (19, 4), (23, 5), (23.6, 13), (21.6, 20), (9.4, 20), (7.4, 13)]


# ---------- body armor ----------

def militia_robe():
    """A long coat of blue quilt, its channels upright, edged with linen, a bronze buckle."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, SLEEVE, BLUE, BLUE[3])
    c.fill(c.mask & (yy > 7) & ((xx + yy) % 4 == 0), BLUE[3])
    for side in (SLEEVE, _mirrored(SLEEVE)):
        cuff = polygon(N, N, side) & (yy >= 18)
        c.fill(cuff, LINEN[1])
    gown = polygon(N, N, GOWN)
    _part(c, gown, BLUE)
    c.fill(gown & np.isin(xx, (8, 11, 20, 23)) & (yy > 6), BLUE[3])
    c.fill(gown & np.isin(xx, (9, 12)) & (yy > 6), BLUE[0])
    c.fill(gown & (yy % 7 == 4) & (xx % 2 == 0) & (yy > 6), BLUE[3])
    c.fill(gown & (xx >= 15) & (xx <= 16) & (yy > 6), LINEN[1])
    c.fill(gown & (xx == 16) & (yy > 6), LINEN[2])
    c.fill(gown & (yy >= 28), LINEN[1])
    c.fill(gown & (yy == 29), LINEN[2])
    collar = gown & (yy <= 5)
    c.fill(collar, LINEN[0])
    c.fill(collar & (xx > 16), LINEN[1])
    _neck(c)
    _belt(c, gown, 16, BRONZE)
    c.outline(OL)
    return c


def boarhide_armor():
    """Boar hide with its bristles over the shoulders, two belts crossed under an iron ring, linen sleeves."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, [(7, 5), (11, 6), (11, 12), (8, 17), (3, 15)], LINEN, LINEN[3])
    body = polygon(N, N, SHIRT)
    _part(c, body, BOAR)
    c.fill(body & (((xx * 3 + yy) % 7) == 0) & (yy > 8), BRISTLE[1])
    c.fill(body & (((xx * 5 + yy * 2) % 11) == 0) & (yy > 8), (176, 136, 100))
    for x in range(6, 26, 3):                      # the ragged hem
        c.rgba[29:31, x] = 0
    for cross in (xx - yy, 31 - xx - yy):
        belt = body & (np.abs(cross - 2) <= 1) & (yy < 21)
        c.fill(dilate(belt) & ~belt & body, OL)
        c.fill(belt, DARK_LEATHER[1])
        c.fill(belt & (cross == 1), DARK_LEATHER[0])
    left, right = _pair(c, [(3, 9), (5, 4), (10, 2), (14, 3), (13, 8), (9, 9), (6, 11)], BRISTLE, (22, 18, 20))
    c.fill((left | right) & ((xx * 2 + yy) % 5 == 0), BOAR[0])
    for x in (3, 5, 7, 24, 26, 28):
        put(c, [(x, 10 if x in (3, 28) else 11)], BRISTLE[2])
    ring = ellipse(N, N, MIDDLE + .5, 13.6, 3.1, 3.1)
    _part(c, ring, WORN[:4])
    _belt(c, body, 21, WORN)
    c.outline(OL)
    return c


def _scaled(c, where, cols, low=0):
    """Rows of round scales, each light on top and dark along its lower edge."""
    yy, xx = np.mgrid[0:N, 0:N]
    row = (yy - low) // 3
    across, down = (xx + row % 2 * 2) % 4, (yy - low) % 3
    c.fill(where & (down == 2) & (across != 0), cols[3])
    c.fill(where & (across == 0), cols[3])
    c.fill(where & (down == 0) & (across == 1), cols[0])


def militia_armor():
    """Bronze scales over a coat of blue quilt, scales on the shoulders too."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, SLEEVE, BLUE, BLUE[3])
    c.fill(c.mask & (yy > 9) & ((xx + yy) % 4 == 0), BLUE[3])
    skirt = polygon(N, N, [(8, 20), (23, 20), (26, 30), (5, 30)])
    _part(c, skirt, BLUE)
    c.fill(skirt & (xx % 4 == 3), BLUE[3])
    coat = polygon(N, N, [(8, 4), (13, 3), (MIDDLE, 7), (18, 3), (23, 4), (23.5, 12), (24, 26), (7, 26), (7.5, 12)])
    _part(c, coat, BRONZE)
    _scaled(c, coat & (yy > 6), BRONZE)
    _neck(c)
    for side in (-1, 1):
        cap = ellipse(N, N, MIDDLE + side * 9, 7.6, 4.8, 4.4) & (yy < 12)
        _part(c, cap, BRONZE if side < 0 else BRONZE[1:])
        _scaled(c, cap, BRONZE, 1)
    _belt(c, coat, 19, BRONZE)
    c.outline(OL)
    return c


def _gold_shoulders(c):
    yy, _ = np.mgrid[0:N, 0:N]
    for side in (-1, 1):
        cap = ellipse(N, N, MIDDLE + side * 9, 7.4, 4.8, 4.4) & (yy < 12)
        _part(c, cap, CASTLE[:4] if side < 0 else CASTLE[1:])
        c.fill(cap & (yy == 10), GOLDM[1] if side < 0 else GOLDM[2])


def greywatch_robe():
    """A long dark robe edged with gold, steel on the shoulders and the collar, a green stone on the chest."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, SLEEVE, CLOTH, CLOTH[3])
    for side in (SLEEVE, _mirrored(SLEEVE)):
        c.fill(polygon(N, N, side) & (yy == 18), GOLDM[1])
    gown = polygon(N, N, GOWN)
    _part(c, gown, CLOTH)
    c.fill(gown & np.isin(xx, (9, 23)) & (yy > 18), CLOTH[3])
    panel = gown & (np.abs(xx - MIDDLE) < 3) & (yy > 17)
    c.fill(panel, CASTLE[2])
    c.fill(panel & (xx < 15), CASTLE[1])
    c.fill(gown & (np.abs(np.abs(xx - MIDDLE) - 3) < .6) & (yy > 17), GOLDM[1])
    c.fill(gown & (yy == 28), GOLDM[1])
    c.fill(gown & (yy == 28) & (xx > 16), GOLDM[2])
    _gold_shoulders(c)
    collar = polygon(N, N, [(10, 3), (13, 2), (MIDDLE, 6), (18, 2), (21, 3), (20, 8), (MIDDLE, 12), (11, 8)])
    _part(c, collar, CASTLE[:4])
    c.fill(edge(collar, 1, 0), GOLDM[1])
    _neck(c)
    _part(c, ellipse(N, N, MIDDLE + .5, 12.4, 1.9, 2.3), GREEN)
    _belt(c, gown, 16, GOLDM)
    c.outline(OL)
    return c


def greywatch_leathers():
    """Dark leather whose rivets hold small plates, a gold line down the front and along the hem, steel on the shoulders."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, SLEEVE, CLOTH, CLOTH[3])
    body = polygon(N, N, SHIRT)
    _part(c, body, BLACK_LEATHER)
    row = (yy - 9) // 4
    c.fill(body & (yy > 8) & ((yy - 9) % 4 == 0) & ((xx + row % 2 * 2) % 4 == 1), CASTLE[0])
    c.fill(body & (yy > 9) & ((yy - 9) % 4 == 1) & ((xx + row % 2 * 2) % 4 == 1), BLACK_LEATHER[3])
    c.fill(body & (xx == 15) & (yy > 6), GOLDM[1])
    c.fill(body & (xx == 16) & (yy > 6), BLACK_LEATHER[3])
    c.fill(body & (yy == 28), GOLDM[1])
    c.fill(body & (yy == 28) & (xx > 16), GOLDM[2])
    _neck(c)
    _gold_shoulders(c)
    _belt(c, body, 20, GOLDM)
    c.outline(OL)
    return c


def greywatch_armor():
    """A dark breastplate with a gold line across the chest, plates over the thighs and the shoulders, the arms in dark cloth."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, SLEEVE, CLOTH, CLOTH[3])
    skirt = polygon(N, N, [(8, 19), (23, 19), (26, 30), (5, 30)])
    _part(c, skirt, CASTLE[1:])
    c.fill(skirt & (yy % 4 == 1), CASTLE[4])
    c.fill(skirt & (yy % 4 == 2) & (xx < 15), CASTLE[0])
    c.fill(skirt & (np.abs(xx - MIDDLE) < 1), OL)
    chest = polygon(N, N, CHEST)
    _part(c, chest, CASTLE[:4])
    c.fill(chest & (xx == 15) & (yy > 8), CASTLE[0])
    c.fill(chest & (xx == 16) & (yy > 8), CASTLE[4])
    line = chest & (np.abs(yy - 15 + np.abs(xx - MIDDLE) * .5) < .7)
    c.fill(line, GOLDM[1])
    c.fill(line & (xx > 16), GOLDM[2])
    _belt(c, chest | skirt, 20, GOLDM)
    _gold_shoulders(c)
    c.outline(OL)
    return c


# ---------- helmets, hoods, caps ----------

def _open_face(c, low=27):
    inside = rect(N, N, 9, 18, 22, low)
    c.fill(inside, (44, 34, 34))
    c.fill(inside & (np.mgrid[0:N, 0:N][0] <= 20), (24, 18, 22))


def _flaps(c, cols, dark, low=27):
    return _pair(c, [(4, 17), (10, 17), (10, low - 2), (7, low), (4, low - 2)], cols, dark)


def _dome(c, cols, rx=12.0, ry=13.5, low=17):
    yy, _ = np.mgrid[0:N, 0:N]
    dome = ellipse(N, N, MIDDLE + .5, low, rx, ry) & (yy <= low)
    _part(c, dome, cols)
    return dome


def _brim(c, cols, top=16, low=19):
    yy, _ = np.mgrid[0:N, 0:N]
    brim = rect(N, N, 3, top, 28, low)
    _part(c, brim, cols)
    c.fill(brim & (yy == top), cols[0])
    return brim


def battered_helmet():
    """An iron cap hammered from plates, dented, on a leather band with a chin strap; the face is open."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _open_face(c)
    _pair(c, [(5, 17), (9, 17), (10, 24), (13, 29), (10, 29), (6, 25)], LEATHER + [LEATHER[2]], LEATHER[2])
    dome = _dome(c, WORN[:4], 11.6, 13)
    c.fill(dome & (xx == 15), WORN[0])
    c.fill(dome & (xx == 16), WORN[4])
    dent = ellipse(N, N, 9.6, 10.6, 2.6, 2.2)
    c.fill(dent & dome, WORN[3])
    c.fill(edge(dent, 1, 0) & dome, WORN[0])
    put(c, [(20, 8), (21, 9), (21, 10), (23, 13)], WORN[4])
    put(c, [(22, 12), (19, 14), (11, 14)], (140, 88, 58))
    brim = _brim(c, DARK_LEATHER)
    c.fill(brim & (yy == 18) & (xx % 4 == 1), WORN[0])
    c.outline(OL)
    return c


def _hood(c, cols, rim_cols):
    """A hood with a short cape, front on; its face opening in the dark."""
    yy, xx = np.mgrid[0:N, 0:N]
    hood = polygon(N, N, [(MIDDLE, 1), (21, 3), (24.6, 8), (25.4, 15), (25, 19), (29, 23), (30, 29), (1, 29), (2, 23), (6, 19), (5.6, 15), (6.4, 8), (10, 3)])
    paint(c, hood, cols)
    face = ellipse(N, N, MIDDLE + .5, 16, 5.8, 7.2)
    rim = dilate(face, 2) & ~face
    c.fill(dilate(rim) & ~rim & ~face & hood, OL)
    c.fill(rim, rim_cols[0])
    c.fill(rim & (xx > 16), rim_cols[1])
    c.fill(face, (34, 28, 30))
    c.fill(face & (yy < 13), (20, 16, 20))
    return hood & ~dilate(face, 3)


def militia_hood():
    """A padded hood of blue quilt with a linen edge, a bronze ring at the brow."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    cloth = _hood(c, BLUE, LINEN)
    c.fill(cloth & (np.abs(xx - MIDDLE).astype(int) % 4 == 2), BLUE[3])
    c.fill(cloth & (yy % 6 == 2) & (xx % 2 == 0), BLUE[3])
    c.fill(cloth & (yy == 28), LINEN[1])
    _part(c, ellipse(N, N, MIDDLE + .5, 7.6, 2.3, 2.3), BRONZE)
    c.outline(OL)
    return c


def greywatch_hood():
    """A dark hood under a steel band with a gold line, a green stone at the brow."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    cloth = _hood(c, CLOTH, CLOTH[1:])
    c.fill(cloth & np.isin(xx, (8, 12, 20, 24)) & (yy > 22), CLOTH[3])
    c.fill(cloth & (yy == 27), GOLDM[1])
    c.fill(cloth & (yy == 27) & (xx > 16), GOLDM[2])
    bar = polygon(N, N, [(5.6, 9), (10, 7), (MIDDLE, 6.4), (21, 7), (25.4, 9), (25.6, 13), (21, 10.4), (MIDDLE, 9.8), (10, 10.4), (5.4, 13)])
    _part(c, bar, CASTLE[:4])
    c.fill(edge(bar, -1, 0), GOLDM[1])
    _part(c, ellipse(N, N, MIDDLE + .5, 8.4, 2.1, 2.5), GREEN)
    c.outline(OL)
    return c


def boarhide_cap():
    """The boar's scalp: ears up, a crest of bristles, its tusks at the brow."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _pair(c, [(5, 11), (1, 3), (4, 2), (10, 7)], BOAR, BOAR[3])
    _open_face(c)
    left, right = _flaps(c, BOAR, BOAR[3], 29)
    c.fill((left | right) & ((xx * 2 + yy) % 5 == 0), BRISTLE[1])
    dome = _dome(c, TAN, 11.6, 12.5)
    c.fill(dome & (((xx * 3 + yy) % 9) == 0), TAN[2])
    crest = polygon(N, N, [(13, 16), (12, 6), (11, 3), (13, 3), (14, 1), (15.5, 2), (17, 0), (18, 3), (20, 3), (19, 6), (18, 16)])
    _part(c, crest, BRISTLE)
    c.fill(crest & (xx % 3 == 0), BRISTLE[3])
    _brim(c, DARK_LEATHER)
    for points in ([(9, 20), (6, 19), (4.4, 14)], _mirrored([(9, 20), (6, 19), (4.4, 14)])):
        _part(c, capsule(N, N, points, 1.7, .7), IVORY)
    c.outline(OL)
    return c


def militia_helmet():
    """A round bronze helmet with a ridge and a knob, blue quilt at the cheeks."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _open_face(c)
    left, right = _flaps(c, BLUE, BLUE[3], 29)
    c.fill((left | right) & (xx % 3 == 0), BLUE[3])
    dome = _dome(c, BRONZE)
    c.fill(dome & np.isin(xx, (9, 22)) & (yy > 6), BRONZE[3])
    _part(c, rect(N, N, 14, 4, 17, 17), BRONZE)
    _part(c, ellipse(N, N, MIDDLE + .5, 2.8, 2.1, 2.1), BRONZE)
    brim = _brim(c, BRONZE)
    c.fill(brim & (yy == 18) & (xx % 4 == 1), BRONZE[4])
    c.outline(OL)
    return c


def greywatch_cap():
    """Dark leather with rivets under ribs and a brow of steel, a gold line."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _open_face(c)
    _flaps(c, BLACK_LEATHER, BLACK_LEATHER[3])
    dome = _dome(c, BLACK_LEATHER, 11.6, 12.5)
    c.fill(dome & (yy % 4 == 2) & ((xx + yy // 4 % 2 * 2) % 4 == 1) & (yy > 6), CASTLE[0])
    _part(c, rect(N, N, 14, 4, 17, 17), CASTLE[:4])
    brim = _brim(c, CASTLE[:4])
    c.fill(brim & (yy == 16), GOLDM[1])
    c.fill(brim & (yy == 16) & (xx > 16), GOLDM[2])
    c.outline(OL)
    return c


def greywatch_helmet():
    """A dark helmet with a low crest, plates down the cheeks, a gold line round the brow; the face is open."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    _open_face(c)
    left, right = _flaps(c, CASTLE[:4], CASTLE[4], 30)
    c.fill((left | right) & (yy == 26), GOLDM[1])
    dome = _dome(c, CASTLE)
    c.fill(dome & np.isin(xx, (8, 23)) & (yy > 7), CASTLE[3])
    _part(c, polygon(N, N, [(14, 17), (14, 3), (15.5, 0), (17, 3), (17, 17)]), CASTLE[:4])
    brim = _brim(c, CASTLE[:4])
    c.fill(brim & (yy == 16), GOLDM[1])
    c.fill(brim & (yy == 16) & (xx > 16), GOLDM[2])
    c.outline(OL)
    return c


# ---------- gloves, boots, cloaks ----------

def _glove(hand_cols, cuff_cols, line):
    """A glove, palm out, in a wide cuff with a line above and below."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    hand = polygon(N, N, [(8, 15), (8, 5), (11, 4), (12, 11), (13, 2), (16, 2), (17, 11), (18, 3), (21, 4), (21, 12), (22, 7), (25, 7), (25, 13), (23, 20), (22, 22), (9, 22)])
    thumb = polygon(N, N, [(9, 15), (5, 11), (3, 12), (3, 15), (8, 21)])
    paint(c, thumb, hand_cols)
    _part(c, hand, hand_cols)
    for x in (12, 17, 21):
        c.fill(hand & (xx == x) & (yy > 3) & (yy < 13), hand_cols[3])
    cuff = polygon(N, N, [(8, 19), (23, 19), (25, 30), (6, 30)])
    _part(c, cuff, cuff_cols)
    c.fill(cuff & ((yy == 20) | (yy == 28)), line[1])
    c.fill(cuff & ((yy == 20) | (yy == 28)) & (xx > 16), line[2])
    return c, hand, cuff


def militia_gloves():
    c, _, cuff = _glove(TAN, BLUE, LINEN)
    yy, xx = np.mgrid[0:N, 0:N]
    c.fill(cuff & (xx % 4 == 3) & (yy > 20) & (yy < 28), BLUE[3])
    c.outline(OL)
    return c


def greywatch_gloves():
    c, _, cuff = _glove(BLACK_LEATHER, CASTLE[:4], GOLDM)
    yy, xx = np.mgrid[0:N, 0:N]
    c.fill(cuff & (yy == 24), CASTLE[4])
    c.fill(cuff & (yy == 25) & (xx < 17), CASTLE[0])
    knuckles = rect(N, N, 9, 13, 22, 16)
    _part(c, knuckles, CASTLE[:4])
    c.fill(knuckles & np.isin(xx, (12, 17, 21)), CASTLE[4])
    c.outline(OL)
    return c


def _boots(cols, cuff_cols, line):
    """A pair in profile, toes to the right, the far one darker. Gives the near boot and its cuff."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    boot = lambda dx, dy: polygon(N, N, [(5 + dx, 3 + dy), (15 + dx, 3 + dy), (15 + dx, 16 + dy), (22 + dx, 19 + dy), (24 + dx, 22 + dy), (24 + dx, 24 + dy), (4 + dx, 24 + dy), (5 + dx, 16 + dy)])
    far, near = boot(5, 1), boot(0, 4)
    paint(c, far, [cols[2], cols[3], cols[3], tuple(tone * 2 // 3 for tone in cols[3])])
    _part(c, near, cols)
    c.fill(near & (yy >= 26), DARK_LEATHER[2])
    c.fill(near & (yy == 28), DARK_LEATHER[3])
    cuff = rect(N, N, 4, 7, 16, 11)
    _part(c, cuff, cuff_cols)
    c.fill(cuff & (yy == 11), line[1])
    return c, near, cuff


def militia_boots():
    c, near, cuff = _boots(TAN, BLUE, LINEN)
    yy, xx = np.mgrid[0:N, 0:N]
    c.fill(cuff & (xx % 4 == 2) & (yy < 11), BLUE[3])
    strap = near & (np.abs(yy - 19 + (xx - 10) * .3) < 1.2)
    c.fill(strap, DARK_LEATHER[1])
    _part(c, ellipse(N, N, 13, 18.6, 2.2, 2.2), BRONZE)
    c.outline(OL)
    return c


def greywatch_boots():
    c, near, _ = _boots(BLACK_LEATHER, CASTLE[:4], GOLDM)
    yy, xx = np.mgrid[0:N, 0:N]
    shin = polygon(N, N, [(10, 12), (15.6, 12), (15.6, 19), (12, 21), (10, 18)])
    toe = near & (xx >= 17) & (yy < 26)
    for plate in (shin, toe):
        _part(c, plate, CASTLE[:4])
    c.fill(toe & (xx == 20), CASTLE[4])
    c.outline(OL)
    return c


def _cloak(cols, trim, lining, clasp, fur=None):
    """A cloak, front on, hanging open from its clasp."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    body = polygon(N, N, [(10, 3), (22, 3), (26, 6), (27, 12), (28, 22), (30, 29), (24, 30), (19, 29), (13, 30), (8, 29), (2, 29), (4, 22), (5, 12), (6, 6)])
    paint(c, body, cols)
    opening = polygon(N, N, [(16, 9), (21, 30), (11, 30)])
    edges = dilate(opening) & ~opening & body
    for x, tone in ((7, cols[2]), (11, cols[3]), (21, cols[3]), (25, cols[2])):
        c.fill(body & (np.abs(xx - (x + (yy - 10) * (x - 16) / 36)) < .6) & (yy > 12), tone)
    c.fill(opening & body, lining[0])
    c.fill(opening & body & (xx > 16), lining[1])
    hem = body & ~opening & ~edges & (yy >= 27)
    c.fill(edges | hem, trim[1])
    c.fill((edges | hem) & (xx > 16), trim[2])
    collar = polygon(N, N, [(9, 2), (23, 2), (26, 7), (16, 10), (6, 7)])
    _part(c, collar, fur or cols)
    if fur:
        c.fill(collar & ((xx * 2 + yy) % 5 == 0), fur[3])
        c.fill(collar & ((xx * 2 + yy) % 5 == 2), fur[0])
    _part(c, ellipse(N, N, 16, 9, 2.5, 2.5), clasp)
    c.outline(OL)
    return c


def militia_cloak():
    return _cloak(BLUE, LINEN, ((36, 42, 66), (26, 30, 50)), BRONZE)


def greywatch_cloak():
    return _cloak(CLOTH, GOLDM, ((66, 30, 34), (46, 22, 28)), GOLDM, [(150, 138, 126), (112, 100, 92), (80, 70, 66), (54, 46, 46)])


# ---------- the rare parts of its second step ----------

def fine_silk():
    """A spool wound with the finest silk: even threads with a golden sheen, a loose end."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    gilt = [(255, 255, 244), (250, 236, 190), (222, 196, 136), (164, 134, 92)]
    wound = polygon(N, N, [(7, 9), (24, 9), (26, 16), (24, 23), (7, 23), (5, 16)])
    paint(c, wound, gilt)
    c.fill(wound & (yy % 3 == 0), gilt[2])
    c.fill(wound & (yy % 3 == 0) & (xx > 19), gilt[3])
    c.fill(wound & (yy % 3 == 1) & (xx > 8) & (xx < 14), SILK[0])
    for y in (4, 23):
        _part(c, rect(N, N, 5, y, 26, y + 4), WOOD)
    c.fill(capsule(N, N, [(24, 20), (29, 21), (28, 26), (30, 30)], .6), gilt[1])
    c.outline(OL)
    return c


def thick_bear_hide():
    """An old bear's hide, folded: the dark shaggy fur outside, the pale skin at the fold, tied with a cord."""
    c, (yy, xx) = Canvas(N, N), np.mgrid[0:N, 0:N]
    fold = polygon(N, N, [(4, 20), (28, 20), (29, 26), (26, 29), (6, 29), (3, 26)])
    paint(c, fold, TAN)
    c.fill(fold & (yy == 24), TAN[3])
    fur = polygon(N, N, [(5, 5), (9, 3), (23, 3), (27, 5), (30, 12), (29, 21), (26, 23), (22, 21), (18, 24), (14, 21), (9, 24), (6, 21), (3, 22), (2, 12)])
    _part(c, fur, BEAR)
    c.fill(fur & ((xx * 2 + yy) % 5 == 0), BEAR[3])
    c.fill(fur & ((xx * 2 + yy) % 5 == 2) & (xx + yy < 30), (206, 156, 104))
    cord = (np.abs(xx - 16) <= 1) & (fur | fold)
    _part(c, cord, LINEN)
    c.fill(cord & (yy % 3 == 0), LINEN[3])
    _part(c, ellipse(N, N, 16.5, 13, 2.8, 2.4), LINEN)
    c.outline(OL)
    return c


ARMOR = {draw.__name__: draw for draw in (
    battered_helmet, militia_robe, militia_hood, boarhide_armor, boarhide_cap, militia_armor, militia_helmet, militia_gloves, militia_boots, militia_cloak,
    greywatch_robe, greywatch_hood, greywatch_leathers, greywatch_cap, greywatch_armor, greywatch_helmet, greywatch_gloves, greywatch_boots, greywatch_cloak)}
ITEMS = {**ARMOR, "fine_silk": fine_silk, "thick_bear_hide": thick_bear_hide, **{f"recipe_{key}": (lambda draw=draw: recipe(draw, tones=(100, 52))) for key, draw in ARMOR.items() if key.startswith("greywatch_")}}
