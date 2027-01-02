"""Draws small 3D models as pixel art: shapes given by their distance fields, lit, cut to flat clusters of a few tones.

Space: x to screen right (where a unit looks), y up, z toward the viewer, one unit is one art pixel; the origin is on the
ground between the feet. The camera looks down by PITCH without perspective. A shape is a function from an array of points
(..., 3) to their distances from its surface, negative inside.
"""
import math
from dataclasses import dataclass
from typing import Callable, Optional

import numpy as np

BLOCK = 4                 # the side of the blocks of pixels the tracer first tries with one wide ray
WIDTH, HEIGHT = 120, 108  # the canvas, in art pixels: whole blocks
FOOT = 22                 # rows below the ground line: feet and blades that come nearer to the viewer reach below it
PITCH = math.radians(18)
LIGHT = np.array([-0.58, 0.62, 0.53]) / np.linalg.norm([-0.58, 0.62, 0.53])
OUTLINE = np.array([16, 11, 7], np.uint8)
TONES = (.17, .32, .50, .70, .92)   # where the light value steps to the next of a ramp's six tones
FAR = 999.0

RIGHT = np.array([1.0, 0.0, 0.0])
UP = np.array([0.0, math.cos(PITCH), -math.sin(PITCH)])
INTO = np.array([0.0, -math.sin(PITCH), -math.cos(PITCH)])


def ramp(*tones, is_graded=True):
    """Six tones, dark to light. Graded: the light tones are pressed into the range of the map's tiles, so units don't glow on them."""
    colors = np.array([[int(tone[i:i + 2], 16) for i in (0, 2, 4)] for tone in tones], float)
    if not is_graded:
        return colors
    light = colors @ (.299, .587, .114)
    pressed = np.where(light > 120, (120 + (light - 120) * .62) / np.maximum(light, 1), 1)[:, None]
    colors, light = colors * pressed, light[:, None] * pressed
    return (light + (colors - light) * .94) * (1.0, .985, .93)


RAMPS = {
    "skin": ramp("46202c", "74353a", "a85648", "d6835f", "efb083", "fcd9ac"),
    "linen": ramp("3a2c2e", "5e4a40", "857057", "ab946f", "cbb68b", "e6d6ae"),
    "pants": ramp("1e1a24", "302a35", "463d47", "60545a", "7c6e6c", "998a80"),
    "leather": ramp("2a1618", "46261f", "693c28", "8d5734", "b07844", "d09c5e"),
    "leather_dark": ramp("1c1013", "30191a", "4a2920", "663c2a", "845236", "a56e48"),
    "boot": ramp("1a1013", "2d1a1a", "452a22", "5f3e2d", "7b553b", "99704e"),
    "steel": ramp("23263a", "3c4358", "5e6a80", "8996a6", "b9c5cc", "eef4f2"),
    "iron": ramp("1c1c28", "2f3140", "4a4f5e", "6b727f", "9198a0", "c0c6c8"),
    "rusty": ramp("1f1514", "38231d", "553628", "744c36", "94684c", "b58c6c"),
    "mail": ramp("1a1b28", "2a2d3c", "3f4454", "586070", "79828e", "a0a9b0"),
    "gold": ramp("4a2618", "7a4420", "a96e28", "d49c3a", "f0c95c", "fff0a0"),
    "wood": ramp("2c1a18", "4a2c20", "6e452b", "936338", "b7854c", "d7a968"),
    "wood_violet": ramp("1a1230", "2c1f4e", "443174", "61499a", "8670bc", "b3a2dc"),
    "red": ramp("300e18", "521621", "7c2229", "a63831", "c95a40", "e58862"),
    "green": ramp("17231f", "24382b", "365138", "4d6c44", "6d8b54", "93ab6c"),
    "wool": ramp("241b18", "40322a", "5c4a3b", "77624d", "917a60", "ab9478"),
    "soot": ramp("17161a", "292729", "3e3b3b", "545050", "6c6763", "857f78"),
    "straw": ramp("4a2f1a", "7c5628", "ab8239", "d0a952", "e8cb78", "f8e6a8"),
    "hood": ramp("17161c", "282629", "3d3a38", "55514a", "716c5e", "918b76"),
    "cord": ramp("6a5c50", "8a7a68", "a89880", "c8b89c", "e4d8bc", "fbf4de"),
    "cord_pale": ramp("5a5a78", "7c7e9c", "9ca2be", "bcc4da", "d8e0ee", "f2f8ff"),
    "gem_blue": ramp("16305a", "24568e", "3b86c0", "66b6e0", "a5e0f4", "f0ffff", is_graded=False),
    "hair_brown": ramp("20120f", "391f17", "583220", "7a4a2b", "9d683b", "c08c54"),
    "hair_dark": ramp("0f0c12", "1c161d", "2c2229", "403238", "59474a", "78625f"),
    "hair_black": ramp("0d0b10", "18141a", "252026", "363035", "4c4549", "686064"),
    "hair_ash": ramp("1c181a", "322c2c", "4c4441", "68605a", "867c72", "a59a8c"),
    "hair_sandy": ramp("2c1e18", "4c3626", "705236", "947248", "b69360", "d6b680"),
    "hair_blond": ramp("4a2c1c", "744924", "a06f30", "c89644", "e3bb62", "f6dc92"),
    "hair_ginger": ramp("36150e", "5e2a16", "8a441e", "b4662c", "d48c44", "eeb468"),
    "hair_auburn": ramp("200c0a", "3a1611", "5c2618", "7e3a20", "9c5230", "ba7448"),
    "rat_fur": ramp("141012", "241d1f", "3a3031", "534542", "6e5d55", "8e7a6b"),
    "rat_king_fur": ramp("141013", "241c21", "392e33", "524447", "6f5e5a", "8f7c70"),
    "rat_belly": ramp("2e2120", "4c3a34", "6e584a", "927a64", "b49c80", "d0bc9c"),
    "bare_skin": ramp("43202a", "6e3a42", "9c5c5c", "c48478", "dea894", "f0c8b0"),
    "wolf_fur": ramp("151113", "292224", "42383a", "5f524d", "827164", "a69480"),
    "wolf_back": ramp("0e0c0f", "19161a", "272226", "393235", "504746", "6e625c"),
    "wolf_belly": ramp("352b2a", "574a44", "7d6e62", "a19280", "c0b29c", "dcd0ba"),
    "big_rat_fur": ramp("120e0c", "231a16", "3a2b22", "543f30", "715843", "907459"),
    "fox_fur": ramp("2a120c", "51210f", "823a16", "ad5821", "cb7a38", "e2a062"),
    "fox_back": ramp("240f0b", "451b0e", "702f13", "98491c", "b8672c", "d28a4c"),
    "fox_belly": ramp("4a3c34", "73614f", "a08c74", "c6b498", "ded0b6", "efe5cf"),
    "fox_paws": ramp("0e0b0c", "1a1415", "2a2020", "3c2e2b", "52413b", "6b574e"),
    "viper": ramp("1d1a15", "39342a", "5d5644", "857c60", "aca27f", "cfc6a2"),
    "viper_belly": ramp("231f1a", "443d33", "6a6150", "918671", "b3a88f", "cfc5ac"),
    "viper_dark": ramp("0c0a09", "161210", "221c18", "302822", "42382f", "564a3f"),
    "tongue": ramp("2a0a10", "4e1018", "7a1a22", "a82a2e", "cc4640", "e26a5c"),
    "blue": ramp("10162e", "1b2a54", "26407e", "365aa2", "527cc0", "82a6d8"),
    "blue_hem": ramp("0b0f20", "131a34", "1c284c", "283a66", "3c5282", "5a72a0"),
    "bright_mail": ramp("23263a", "434a5c", "6a7484", "929daa", "bac4cc", "e0e8ea", is_graded=False),
    "plate": ramp("2a2e42", "48526a", "74849a", "9fafbf", "c4d0d9", "eef4f5", is_graded=False),
    "arms_white": ramp("4a4c58", "7a7e88", "a6aab0", "cacdce", "e4e5e2", "f6f6f0", is_graded=False),
    "ivory": ramp("3a2a22", "6a5236", "9c8054", "c8ac7a", "e6d3a4", "fbf0cf", is_graded=False),
    "boar_fur": ramp("120d0b", "231814", "3a2921", "543d30", "705543", "8f7059"),
    "boar_bristle": ramp("0a0809", "151011", "231b1a", "362b28", "4c3f39", "685850"),
    "boar_snout": ramp("2a171a", "482a2c", "6c4342", "8f605a", "ae8074", "cba294"),
    "piglet_fur": ramp("22130d", "422617", "6a4024", "915d36", "b27f50", "cda274"),
    "piglet_stripe": ramp("4a3420", "735537", "9c7a52", "bf9d70", "d8bc90", "ead6b2"),
    "hoof": ramp("0d0a0b", "191415", "2a2222", "3e3331", "554845", "6f605a"),
    "dog_fur": ramp("23150e", "42291a", "6b472c", "926844", "b38a62", "cfab84"),
    "dog_back": ramp("16100e", "2b1e19", "463228", "644a3b", "826552", "a0836d"),
    "dog_belly": ramp("3c3029", "625245", "8c7a68", "b0a08c", "cdc0ab", "e4dac8"),
    "spider_fur": ramp("15100e", "281d18", "413026", "5e4736", "7c6049", "9b7c60"),
    "spider_shell": ramp("120d0c", "231815", "382721", "523a2e", "6e513f", "8c6b54"),
    "spider_leg": ramp("17100d", "2e1f18", "4b3426", "6b4c36", "8b674a", "a98560"),
    "spider_mark": ramp("5a4d38", "84745a", "a8977a", "c6b694", "dccfae", "ece2c6"),
    "fang": ramp("0c0809", "1a1011", "2e1c1b", "4a2e28", "6c463a", "8c6250"),
    "bear_fur": ramp("120c0a", "231711", "3a271c", "533929", "6e4f3a", "8a6a50"),
    "bear_dark": ramp("0c0908", "17100d", "261b16", "392920", "4f3b2e", "66503f"),
    "bear_muzzle": ramp("2c1f16", "4a3626", "6e533a", "937352", "b2926e", "ceb18c"),
    "claw": ramp("2a2420", "4a4038", "6e6152", "91826e", "b2a48c", "cec2aa"),
    "leader_fur": ramp("0f0d10", "1d1a1f", "302c31", "474248", "625c60", "817a7a"),
    "leader_back": ramp("09080b", "121015", "1d1a20", "2b272e", "3d383f", "555055"),
    "leader_belly": ramp("2b292c", "474448", "68645f" , "8a857e", "aaa59b", "c8c3b6"),
    "nose": ramp("171215", "2a2226", "40363a", "5a4e50", "766a68", "948882"),
    "tooth": ramp("6a5c50", "9a8c78", "c4b8a0", "e0d6be", "f2ead4", "fffaea", is_graded=False),
    "mouth": ramp("24080e", "3e0e16", "5e1a22", "822c30", "a4443f", "c0605a"),
    "mantle": ramp("1c0a10", "34101a", "561a22", "78262a", "983a34", "b65c48"),
    "rag": ramp("180e0c", "2c1b16", "462c20", "62402c", "7f573b", "9f7650"),
    "beard": ramp("120b0b", "20130f", "321f18", "482e22", "60402f", "7c5840"),
    "sand": ramp("33261c", "574231", "806548", "a68a62", "c4aa7e", "dcc89e"),
    "shirt": ramp("2c2523", "4a3f38", "6c5e50", "8e7f6a", "aa9b82", "c6b89c"),
    "leather_old": ramp("150f10", "271c1a", "3d2d26", "563f33", "705544", "8c6f58"),
    "scarf": ramp("260a12", "44121c", "6a1d26", "8f2e2f", "b0463c", "cc6a54"),
    "bronze": ramp("2e1612", "5e3020", "93552c", "c4833e", "e2b064", "f8dea0", is_graded=False),
    "copper": ramp("280f0e", "502216", "853e26", "b2623c", "d68e62", "f2c09c", is_graded=False),
    "bronze_gold": ramp("2a1a10", "50351c", "83602e", "af8740", "d2b064", "f0dca6", is_graded=False),
    "black_steel": ramp("08070b", "121117", "1f1d26", "322f3b", "5a5668", "a29db2", is_graded=False),
    "ember": ramp("3a0c0a", "7c1c10", "c23c14", "f0702a", "ffae52", "ffe6a4", is_graded=False),
    "pale_ore": ramp("2e3c48", "5a7080", "8ea6b2", "bcd0d6", "dfecec", "ffffff", is_graded=False),
    "night_cloth": ramp("0c0e20", "161b38", "232c56", "354278", "4c5d9a", "6c80ba"),
    "moss_cloth": ramp("10180f", "1e2c19", "304526", "476236", "62804a", "83a064"),
    "gem_amber": ramp("3c1c08", "7c4210", "c07a1c", "ecb03c", "fcdc84", "fffae0", is_graded=False),
    "gem_ice": ramp("123a4c", "1e6c86", "3ca8c0", "80dce6", "c4f6f8", "ffffff", is_graded=False),
    "castle_steel": ramp("10131f", "1f2638", "333e55", "4d5c76", "7788a0", "b4c4d4"),
    "castle_cloth": ramp("0f1119", "1b1f2c", "2a3040", "3b4355", "50596c", "6c7688"),
    "leather_black": ramp("120d10", "211a1d", "342a2b", "493c3a", "62524c", "827066"),
    "ash_wood": ramp("33261c", "5c4630", "8a6c4a", "b08f64", "cdb084", "e6d0a8"),
    "gem_green": ramp("0e3228", "176046", "2c9a68", "62cc92", "acf0c4", "f0fff4", is_graded=False),
    "gem_clear": ramp("2c3a4c", "50667c", "8098ac", "b0c4d0", "dae8ee", "ffffff", is_graded=False),
    "trousers": ramp("181517", "2a2526", "3f3836", "564d48", "6e645b", "887c70"),
}


# The bare body is multiplied by a skin tone in the game, so it is drawn as light as it can be.
_LIGHTEST = RAMPS["skin"][-1]
RAMPS["skin_neutral"] = (RAMPS["skin"] / _LIGHTEST * 255).clip(0, 255)
RAMPS["underwear"] = (ramp("3a3432", "5a524c", "7e7468", "a09684", "bab09a", "d2c8b0") / _LIGHTEST * 255).clip(0, 255)
# Cloth that a tint dyes: near gray, light, its light tones not pressed, because the tint darkens them.
RAMPS["undyed"] = ramp("4c4844", "76726c", "a09b92", "c6c1b7", "dcd8ce", "eeeae0", is_graded=False)
RAMPS["undyed_pale"] = ramp("605c56", "8e8a82", "b8b4aa", "d8d4ca", "eae7de", "faf7ef", is_graded=False)
RAMPS["undyed_dark"] = ramp("3a3734", "5a5650", "7c7770", "9a958c", "aeaaa0", "c0bbb1", is_graded=False)


# ---------- shapes ----------

def vec(*values):
    return np.array(values, float)


def length(a):
    return np.sqrt((a * a).sum(-1))


def melt(k, *shapes):
    """A union with soft joints of about k."""
    def field(p):
        d = shapes[0](p)
        for shape in shapes[1:]:
            other = shape(p)
            h = np.clip(.5 + .5 * (d - other) / k, 0, 1)
            d = d * (1 - h) + other * h - k * h * (1 - h)
        return d
    return field


def cut(shape, hole):
    return lambda p: np.maximum(shape(p), -hole(p))


def both(*shapes):
    return lambda p: np.maximum.reduce([shape(p) for shape in shapes])


def grow(shape, by):
    return lambda p: shape(p) - by


def shell(shape, thickness):
    return lambda p: np.abs(shape(p)) - thickness


def above(y):
    return lambda p: y - p[..., 1]


def below(y):
    return lambda p: p[..., 1] - y


def band(low, high):
    return both(above(low), below(high))


def in_front(p):
    return -p[..., 2]


def rib(x, half_width):
    """An endless upright wall around x, to cut a strip out of a shape."""
    return lambda p: np.abs(p[..., 0] - x) - half_width


def capsule(a, b, radius, end_radius=None):
    a, b = vec(*a), vec(*b)
    end_radius = radius if end_radius is None else end_radius
    axis = b - a
    square = axis @ axis + 1e-9

    def field(p):
        t = np.clip(((p - a) @ axis) / square, 0, 1)
        return length(p - a - t[..., None] * axis) - (radius + (end_radius - radius) * t)
    return field


def chain(points, radii):
    links = [capsule(points[i], points[i + 1], radii[i], radii[i + 1]) for i in range(len(points) - 1)]
    return lambda p: np.minimum.reduce([link(p) for link in links])


def ellipsoid(center, radii):
    center, radii = vec(*center), vec(*radii)

    def field(p):
        q = p - center
        k = length(q / radii)
        return k * (k - 1) / (length(q / (radii * radii)) + 1e-9)
    return field


def box(center, half, rounding=.3):
    center, half = vec(*center), vec(*half)

    def field(p):
        q = np.abs(p - center) - half + rounding
        return length(np.maximum(q, 0)) + np.minimum(q.max(-1), 0) - rounding
    return field


def lathe(profile, folds=None):
    """An elliptic body along y. profile: (y, radius x, radius z[, center x[, center z]]); folds(angle, y) dents it."""
    rows = np.array(sorted(tuple(row) + (0,) * (5 - len(row)) for row in profile), float)

    def field(p):
        y = np.clip(p[..., 1], rows[0, 0], rows[-1, 0])
        rx, rz, cx, cz = (np.interp(y, rows[:, 0], rows[:, i]) for i in range(1, 5))
        x, z = p[..., 0] - cx, p[..., 2] - cz
        out = np.sqrt((x / rx) ** 2 + (z / rz) ** 2) + 1e-9
        r = np.sqrt(x * x + z * z)
        d = r - r / out
        if folds is not None:
            d = d + folds(np.arctan2(x, z), p[..., 1])
        over = np.abs(p[..., 1] - y)
        return np.where(over > 0, np.sqrt(np.maximum(d, 0) ** 2 + over ** 2), d) * .8
    return field


def scaled(shape, by):
    return lambda p: shape(p / by) * by


def rotation(yaw=0.0, pitch=0.0, roll=0.0):
    """Degrees; the columns are where the shape's own axes point. A positive yaw turns the front to screen right."""
    y, x, z = (math.radians(a) for a in (yaw, pitch, roll))
    turn = np.array([[math.cos(y), 0, math.sin(y)], [0, 1, 0], [-math.sin(y), 0, math.cos(y)]])
    nod = np.array([[1, 0, 0], [0, math.cos(x), -math.sin(x)], [0, math.sin(x), math.cos(x)]])
    tip = np.array([[math.cos(z), -math.sin(z), 0], [math.sin(z), math.cos(z), 0], [0, 0, 1]])
    return turn @ nod @ tip


def placed(shape, origin=(0, 0, 0), axes=None):
    origin = vec(*origin)
    if axes is None:
        return lambda p: shape(p - origin)
    return lambda p: shape((p - origin) @ axes)


# ---------- parts and pictures ----------

@dataclass(frozen=True)
class Part:
    ramp: str
    shape: Callable
    layer: str = "Body"
    bias: float = 0.0                       # lighter or darker than its light
    texture: Optional[Callable] = None      # (points, x, y) -> added to the light value; it keeps lone pixels too
    is_lined: bool = True                   # it draws a dark line where it ends in front of a farther part
    name: str = ""
    keeps_lone_pixels: bool = False         # a small or finely shaded part is not cleaned of them

    def moved(self, origin, axes):
        """The part carried along with a body that is turned as a whole."""
        texture = self.texture
        carried = None if texture is None else (lambda p, x, y: texture((p - vec(*origin)) @ axes, x, y))
        return Part(self.ramp, placed(self.shape, origin, axes), self.layer, self.bias, carried, self.is_lined, self.name, self.keeps_lone_pixels)


@dataclass
class Picture:
    color: np.ndarray   # (HEIGHT, WIDTH, 4), uint8
    depth: np.ndarray   # along the view, FAR where nothing is
    owner: np.ndarray   # the index of the part, -1 where nothing is


def project(point):
    """The pixel (x, y) a point of the space falls on."""
    return math.floor(WIDTH / 2 + point @ RIGHT), math.floor(HEIGHT - FOOT - point @ UP)


def snapped(point):
    """The point moved in the plane of the picture to the middle of its pixel, so that what hangs on it keeps its pixels from frame to frame."""
    across, along = point @ RIGHT, point @ UP
    return point + (round(across) - across) * RIGHT + (round(along) - along) * UP


def _rays():
    y, x = np.mgrid[0:HEIGHT, 0:WIDTH]
    across, along = x + .5 - WIDTH / 2, HEIGHT - FOOT - (y + .5)
    return across[..., None] * RIGHT + along[..., None] * UP - 60 * INTO


RAYS = _rays()


def _near(parts, points):
    return np.array([part.shape(points) for part in parts])


def _starts(parts):
    """Where each pixel's ray may start, FAR where its block meets nothing: one ray through the middle of a block, as wide as the block."""
    middle = BLOCK // 2
    rays = RAYS[middle::BLOCK, middle::BLOCK] - .5 * RIGHT + .5 * UP
    radius = BLOCK * math.sqrt(.5) + .1
    start = np.full(rays.shape[:2], FAR)
    y, x = (a.ravel() for a in np.mgrid[0:rays.shape[0], 0:rays.shape[1]])
    t = np.zeros(len(x))
    for _ in range(60):
        nearest = _near(parts, rays[y, x] + t[:, None] * INTO).min(0)
        is_met = nearest < radius
        start[y[is_met], x[is_met]] = t[is_met]
        t = t + np.maximum(nearest - radius, .5) * .8
        goes_on = ~is_met & (t < 120)
        y, x, t = y[goes_on], x[goes_on], t[goes_on]
        if not len(x):
            break
    return np.repeat(np.repeat(start, BLOCK, 0), BLOCK, 1)[:HEIGHT, :WIDTH]


def trace(parts):
    """What each pixel's ray meets first: the depth and the part."""
    depth, owner, start = np.full((HEIGHT, WIDTH), FAR), np.full((HEIGHT, WIDTH), -1), _starts(parts)
    y, x = np.where(start < FAR)
    t = start[y, x]
    for _ in range(90):
        if not len(x):
            break
        fields = _near(parts, RAYS[y, x] + t[:, None] * INTO)
        nearest = fields.min(0)
        is_hit = nearest < .04
        depth[y[is_hit], x[is_hit]] = t[is_hit]
        owner[y[is_hit], x[is_hit]] = fields[:, is_hit].argmin(0)
        t = t + nearest * .8
        goes_on = ~is_hit & (t < 120)
        y, x, t = y[goes_on], x[goes_on], t[goes_on]
    return depth, owner


@dataclass(frozen=True)
class Stand:
    """What a layer is drawn on: it hides, shades and is lined by the layer, but isn't drawn."""
    parts: list
    depth: np.ndarray
    owner: np.ndarray

    @staticmethod
    def of(parts):
        return Stand(parts, *trace(parts))


def render(parts, paint=None, stand=None):
    """The parts as pixel art. paint(color, owner) may draw over the lit pixels, before the outline.

    With a stand only the parts' own pixels are drawn, and the lines they draw on the stand and around themselves.
    """
    if not parts:
        return Picture(np.zeros((HEIGHT, WIDTH, 4), np.uint8), np.full((HEIGHT, WIDTH), FAR), np.full((HEIGHT, WIDTH), -1))
    depth, owner = trace(parts)
    count = len(parts)
    if stand is not None:
        is_hidden = stand.depth <= depth
        owner = np.where(is_hidden, np.where(stand.owner >= 0, stand.owner + count, -1), owner)
        depth = np.where(is_hidden, stand.depth, depth)
        parts = [*parts, *stand.parts]
    is_own = (owner >= 0) & (owner < count)
    y, x = np.where(is_own)
    color = np.zeros((HEIGHT, WIDTH, 4), np.uint8)
    if not len(y):
        return Picture(color, depth, owner)
    points = RAYS[y, x] + depth[y, x][:, None] * INTO
    nearest = lambda p: _near(parts, p).min(0)
    light = _light(points, nearest)
    owned = owner[y, x]
    for i in np.unique(owned):
        part, mine = parts[i], owned == i
        light[mine] += part.bias
        if part.texture is not None:
            light[mine] += part.texture(points[mine], x[mine], y[mine])
    tone = np.zeros((HEIGHT, WIDTH), int)
    tone[y, x] = np.digitize(light, TONES)
    names = sorted({part.ramp for part in parts})
    ramp_of = np.array([names.index(part.ramp) for part in parts] + [-1])[owner]
    is_plain = np.array([part.texture is None and not part.keeps_lone_pixels for part in parts] + [False])[owner]
    for _ in range(2):
        tone = _without_lone_pixels(tone, ramp_of, is_plain)
    table = np.array([RAMPS[name] for name in names])
    color[y, x, :3] = table[ramp_of[y, x], tone[y, x]].clip(0, 255)
    color[y, x, 3] = 255
    lined = _inner_lines(depth, owner, np.array([part.is_lined for part in parts] + [False]), is_own)
    color[lined] = np.concatenate([(table[ramp_of[lined], 0] * .5).clip(0, 255), np.full((lined.sum(), 1), 255)], 1)
    if paint is not None:
        paint(color, owner)
    color[_around(is_own) & (owner < 0)] = (*OUTLINE, 255)
    return Picture(color, depth, owner)


def _light(points, nearest):
    step = .35
    normal = np.stack([nearest(points + step * axis) - nearest(points - step * axis) for axis in np.eye(3)], -1)
    normal /= length(normal)[:, None] + 1e-9
    shadow, t = np.ones(len(points)), np.full(len(points), 1.2)
    for _ in range(18):
        d = nearest(points + normal * .5 + t[:, None] * LIGHT)
        shadow = np.minimum(shadow, np.clip(5 * d / t + .15, 0, 1))
        t += np.clip(d, .5, 3)
    closed = sum((reach - nearest(points + normal * reach)) / reach * weight for reach, weight in ((1.2, 1.4), (2.8, 1.4), (5, 1.2)))
    open_air = np.clip(1 - .16 * closed, .25, 1)
    rim = np.clip(normal @ (.75, .1, .2), 0, 1) ** 2 * .10
    direct = np.clip(normal @ LIGHT, 0, 1)
    value = (.24 + .14 * np.clip(normal[:, 1], -.6, 1) + .72 * direct * (.45 + .55 * shadow) + rim) * (.45 + .55 * open_air)
    return .5 + (value - .5) * 1.12


def _shifted(a, dy, dx, fill):
    out = np.full_like(a, fill)
    h, w = a.shape
    out[max(0, -dy):h - max(0, dy), max(0, -dx):w - max(0, dx)] = a[max(0, dy):h - max(0, -dy), max(0, dx):w - max(0, -dx)]
    return out


def _without_lone_pixels(tone, ramp_of, is_plain):
    """A pixel whose tone few neighbors of its material share takes the commonest tone around it: flat clusters."""
    counts = np.zeros((len(TONES) + 1, HEIGHT, WIDTH), int)
    for dy in (-1, 0, 1):
        for dx in (-1, 0, 1):
            if dy or dx:
                is_same = (_shifted(ramp_of, dy, dx, -2) == ramp_of) & (ramp_of >= 0)
                near = _shifted(tone, dy, dx, 0)
                for k in range(len(counts)):
                    counts[k] += is_same & (near == k)
    own = np.take_along_axis(counts, tone[None], 0)[0]
    return np.where(is_plain & (own <= 2) & (counts.sum(0) >= 4), counts.argmax(0), tone)


def _inner_lines(depth, owner, is_lined, is_own):
    """The dark pixels where a nearer part ends in front of another one, as far as either of the two is drawn."""
    lines = np.zeros((HEIGHT, WIDTH), bool)
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        other = _shifted(owner, dy, dx, -1)
        is_border = (owner >= 0) & (other >= 0) & (other != owner) & (is_own | _shifted(is_own, dy, dx, False))
        lines |= is_border & (depth - _shifted(depth, dy, dx, FAR) > 1.1) & is_lined[other]
    return lines


def _around(mask):
    ring = np.zeros_like(mask)
    for dy, dx in ((0, 1), (1, 0), (0, -1), (-1, 0)):
        ring |= _shifted(mask, dy, dx, False)
    return ring & ~mask
