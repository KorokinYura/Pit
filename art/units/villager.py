"""The villagers' outfits (Plan 05 Task 15b): gear pieces drawn once on the shared rig, as the characters' gear is.

Dyed cloth is drawn in neutral undyed shades, so a villager's `GearLook.Tint` (it multiplies the sprite) gives it
its color: the same tunic is red on one villager and blue on another. Leather, straw and the smith's apron keep
their own colors (white tint). The trousers come with the shoes (`villager_trousers_shoes`, Boots, drawn under the
armor), in fixed undyed wool, so a dyed tunic never dyes the legs too and villagers never show bare legs.
"""
import numpy as np

from draw import Material, capsule, ellipse, polygon, dilate
from local import Frame
from gear import Z_FAR_SLEEVE, Z_TUNIC, Z_NEAR_SLEEVE, Z_HELMET, Z_FAR_BOOT, Z_NEAR_BOOT, LEATHER

# Undyed cloth: light warm grays the tint colors.
CLOTH = Material((238, 232, 220), (208, 200, 186), (170, 162, 148), (128, 120, 108), grain=0.12)
CLOTH_PALE = Material((250, 248, 240), (228, 224, 212), (192, 186, 172), (148, 142, 130), grain=0.08)
# The shirt under an apron: darker than the apron, so the two stay apart under any dye (a multiply keeps ratios).
CLOTH_MID = Material((190, 184, 172), (162, 155, 142), (130, 124, 112), (98, 92, 82), grain=0.1)
TROUSERS = Material((170, 162, 148), (138, 130, 118), (110, 102, 92), (80, 74, 66), grain=0.1)  # the cap's band
WOOL_TROUSERS = Material((146, 128, 104), (118, 102, 82), (90, 78, 62), (64, 54, 42), grain=0.1)
ROPE = ((214, 196, 150), (150, 128, 88))
# Fixed colors (white tint).
APRON = Material((150, 104, 64), (116, 78, 46), (86, 56, 32), (58, 38, 22), grain=0.12)
SMITH_SHIRT = Material((120, 116, 108), (92, 88, 82), (70, 66, 62), (48, 46, 44), grain=0.1)
STRAW = Material((236, 214, 140), (206, 178, 104), (168, 140, 76), (124, 100, 52), grain=0.16)
SHOE = Material((122, 86, 54), (92, 64, 40), (68, 46, 28), (46, 30, 18), grain=0.06)
SOOT = (40, 30, 24)

Z_FAR_LEG, Z_NEAR_LEG = 20, 21


def _oval(frame, a0, b0, ra, rb):
    """An ellipse on a frame's own axes (it turns with the head when the body falls)."""
    a, b = frame.coords()
    return ((a - a0) / ra) ** 2 + ((b - b0) / rb) ** 2 <= 1.0


def _point(p, q, t):
    return (p[0] + (q[0] - p[0]) * t, p[1] + (q[1] - p[1]) * t)


def _ankle(pose, side):
    k, f = getattr(pose, f"knee_{side}"), getattr(pose, f"foot_{side}")
    return _point(f, k, 0.16)


def _trouser_leg(pose, side):
    hip, knee = getattr(pose, f"hip_{side}"), getattr(pose, f"knee_{side}")
    return capsule([hip, knee, _ankle(pose, side)], 3.4, 2.6)


def _sleeve(pose, side, reach):
    """A sleeve from the shoulder down the arm: reach 0.55 ends above the elbow, 1.5 at the forearm's middle,
    1.85 at the wrist (the elbow is 1)."""
    s, e, h = (getattr(pose, f"{j}_{side}") for j in ("shoulder", "elbow", "hand"))
    if reach <= 1.0:
        return capsule([s, _point(s, e, reach)], 3.0, 2.8)
    return capsule([s, e, _point(e, h, reach - 1.0)], 3.0, 2.4)


def _cuff(pose, side, reach):
    """The sleeve's last pixel ring: a rolled or hemmed edge."""
    s, e, h = (getattr(pose, f"{j}_{side}") for j in ("shoulder", "elbow", "hand"))
    end = _point(s, e, reach) if reach <= 1.0 else _point(e, h, reach - 1.0)
    return ellipse(*end, 2.6, 2.4)


def _legs(canvas, pose, cut, material, seed):
    for side, z in (("f", Z_FAR_LEG), ("n", Z_NEAR_LEG)):
        m = _trouser_leg(pose, side) & ~cut(z)
        canvas.part(m, material, seed + (0 if side == "f" else 1))


def _sleeves_and_body(canvas, pose, cut, body_mask, material, sleeve_material, reach, seed):
    """Far sleeve, the garment's body, then the near sleeve over it (the near arm is in front of the torso)."""
    far = _sleeve(pose, "f", reach) & ~cut(Z_FAR_SLEEVE)
    canvas.part(far, sleeve_material, seed + 1)
    canvas.pixels(_cuff(pose, "f", reach) & far & ~dilate(~far), sleeve_material.shades[2])
    canvas.part(body_mask & ~cut(Z_TUNIC), material, seed + 2)
    near = _sleeve(pose, "n", reach)
    if reach > 1.0:
        near &= ~cut(Z_NEAR_SLEEVE)  # the bare hand stays in front
    canvas.part(near, sleeve_material, seed + 4)
    canvas.pixels(_cuff(pose, "n", reach) & near & ~dilate(~near), sleeve_material.shades[2])


def _garment(pose, hem, flare, neck):
    t = Frame.of_torso(pose)
    body = polygon(t.poly([(-7.0, 15.0), (7.4, 15.0), (7.2, 10.0), (5.8, 4.6), (6.0, 0.0), (6.6 + flare * 0.4, -5.0),
                           (7.0 + flare, hem), (3.0, hem - 0.4), (-2.0, hem + 0.2), (-6.6 - flare, hem - 0.3),
                           (-6.4 - flare * 0.4, -5.0), (-5.8, 0.0), (-5.6, 4.6), (-6.9, 10.0)]))
    body |= ellipse(*pose.shoulder_n, 3.0, 2.8) | ellipse(*pose.shoulder_f, 3.0, 2.8)
    return body & ~polygon(t.poly(neck))


ROUND_NECK = [(-2.6, 15.6), (3.2, 15.6), (2.4, 13.2), (0.4, 12.6), (-1.6, 13.2)]
V_NECK = [(-2.2, 15.6), (2.8, 15.6), (0.4, 9.8)]


def _hem_line(canvas, pose, garment, material, hem):
    t = Frame.of_torso(pose)
    a, b = t.coords()
    canvas.pixels(garment & (b < hem + 1.6) & (b > hem + 0.4), material.shades[2])


def _folds(canvas, pose, garment, material, below):
    t = Frame.of_torso(pose)
    a, b = t.coords()
    canvas.pixels(garment & (b < below) & (np.floor(a + 30.5) % 4 == 0) & ~dilate(~garment), material.shades[2])


def draw_tunic_long(canvas, pose, seed, cut):
    """A long wool tunic to the shins (reads as a dress on the female body), long sleeves, a twisted rope belt."""
    lying = pose.lying > 0.3  # fallen: the skirt lies bunched, no longer than the thighs, inside the frame
    hem = -8.6 if lying else -12.4
    g = _garment(pose, hem, 0.6 if lying else 1.6, ROUND_NECK)
    _sleeves_and_body(canvas, pose, cut, g, CLOTH, CLOTH, 1.8, seed)
    hidden = cut(Z_TUNIC)
    shown = g & ~hidden
    _folds(canvas, pose, shown, CLOTH, -2.0)
    _hem_line(canvas, pose, shown, CLOTH, hem)
    t = Frame.of_torso(pose)
    a, b = t.coords()
    belt = shown & (b < 1.4) & (b >= -0.4)
    canvas.pixels(belt & (np.floor(a * 1.0 + b + 40) % 2 == 0), ROPE[0])
    canvas.pixels(belt & (np.floor(a * 1.0 + b + 40) % 2 == 1), ROPE[1])
    ends = capsule([t.at(-2.6, 0.2), t.at(-3.2, -4.6)], 0.6) & ~hidden
    canvas.pixels(ends, ROPE[1])
    canvas.finish()


def draw_tunic_short(canvas, pose, seed, cut):
    """A hip-length tunic with a laced V neck, sleeves rolled to the elbow, a leather belt with a pouch."""
    hem = -6.2
    g = _garment(pose, hem, 0.6, V_NECK)
    _sleeves_and_body(canvas, pose, cut, g, CLOTH, CLOTH, 0.95, seed)
    hidden = cut(Z_TUNIC)
    shown = g & ~hidden
    _hem_line(canvas, pose, shown, CLOTH, hem)
    t = Frame.of_torso(pose)
    from body import _px
    for b in (14.2, 12.6, 11.0):
        canvas.pixels(_px(t.at(-0.6, b)) & ~hidden, LEATHER.shades[3])
        canvas.pixels(_px(t.at(1.4, b)) & ~hidden, LEATHER.shades[3])
    belt = polygon(t.poly([(-6.0, 1.4), (6.2, 1.4), (6.2, -0.6), (-6.0, -0.6)])) & ~hidden
    canvas.part(belt, LEATHER, seed + 5)
    pouch = polygon(t.poly([(2.6, -0.4), (5.6, -0.4), (5.4, -4.2), (2.8, -4.2)])) & ~hidden
    canvas.part(pouch, LEATHER, seed + 6)
    canvas.pixels(polygon(t.poly([(2.6, -0.4), (5.6, -0.4), (5.6, -1.6), (2.6, -1.6)])) & pouch, LEATHER.shades[2])
    canvas.finish()


def draw_shirt_apron(canvas, pose, seed, cut):
    """A linen shirt, sleeves to the forearm, and a long pale apron tied at the waist (the shop, the tavern)."""
    hem = -5.4
    g = _garment(pose, hem, 0.4, ROUND_NECK)
    _sleeves_and_body(canvas, pose, cut, g, CLOTH_MID, CLOTH_MID, 1.45, seed)
    hidden = cut(Z_TUNIC)
    t = Frame.of_torso(pose)
    apron = polygon(t.poly([(-4.8, 1.6), (5.2, 1.6), (5.8, -6.0), (6.2, -11.6), (2.0, -12.0), (-2.0, -11.6),
                            (-5.6, -12.0), (-5.4, -6.0)])) & ~hidden
    canvas.part(apron, CLOTH_PALE, seed + 7)
    _folds(canvas, pose, apron, CLOTH_PALE, -3.0)
    canvas.pixels(apron & ~dilate(~apron) & dilate(~apron, 1) & ~g, CLOTH_PALE.shades[3])
    strings = polygon(t.poly([(-6.0, 1.6), (6.2, 1.6), (6.2, 0.4), (-6.0, 0.4)])) & ~hidden
    canvas.pixels(strings & g, CLOTH_PALE.shades[2])
    knot = capsule([t.at(-5.4, 0.8), t.at(-6.6, -3.0)], 0.6) & ~hidden
    canvas.pixels(knot, CLOTH_PALE.shades[2])
    canvas.finish()


def draw_smith_apron(canvas, pose, seed, cut):
    """The smith's heavy leather apron from the chest to the knees on a neck strap, over a dark shirt with the
    sleeves rolled up; scorch marks; its own colors."""
    hem = -4.0
    g = _garment(pose, hem, 0.2, ROUND_NECK)
    _sleeves_and_body(canvas, pose, cut, g, SMITH_SHIRT, SMITH_SHIRT, 0.9, seed)
    hidden = cut(Z_TUNIC)
    t = Frame.of_torso(pose)
    a, b = t.coords()
    apron = polygon(t.poly([(-3.8, 11.8), (4.4, 11.8), (5.2, 8.0), (6.0, 2.0), (6.6, -6.0), (6.8, -10.4),
                            (0.6, -11.0), (-6.0, -10.4), (-5.8, -6.0), (-5.2, 2.0), (-4.4, 8.0)])) & ~hidden
    canvas.part(apron, APRON, seed + 8)
    strap = (capsule([t.at(-3.2, 11.6), t.at(-2.2, 15.0)], 0.6) | capsule([t.at(3.8, 11.6), t.at(2.8, 15.0)], 0.6))
    canvas.pixels(strap & ~hidden, APRON.shades[3])
    tie = polygon(t.poly([(-6.4, 1.4), (6.6, 1.4), (6.6, 0.4), (-6.4, 0.4)])) & ~hidden
    canvas.pixels(tie & ~apron, APRON.shades[3])
    pocket = polygon(t.poly([(-2.4, 6.6), (2.8, 6.6), (2.8, 3.6), (-2.4, 3.6)])) & apron
    canvas.pixels(pocket & ~dilate(~pocket), APRON.shades[2])
    canvas.pixels(pocket & (b > 6.0), APRON.shades[3])
    rng = np.random.default_rng(seed)
    scorch = apron & (b < -2.0) & (rng.random(apron.shape) < 0.07) & ~dilate(~apron)
    canvas.pixels(scorch, SOOT)
    canvas.finish()


def draw_straw_hat(canvas, pose, seed, cut):
    """A wide straw hat: a flat brim seen from above, a low crown on it, a dark band; woven texture."""
    h = Frame.of_head(pose)
    a, b = h.coords()
    hidden = cut(Z_HELMET)
    # Fallen, the hat tips on the head: a narrower brim keeps it inside the frame.
    flat = pose.lying > 0.5  # on the ground the hat is pressed flat against the head
    brim = _oval(h, 0.0, 3.0 if flat else 4.2, 9.0 if pose.lying > 0.3 else 12.6, 2.4 if flat else 3.0)
    crown = _oval(h, 0.0, 5.0 if flat else 6.6, 6.6, 3.6 if flat else 4.4) & (b >= (3.0 if flat else 4.0))
    canvas.part(brim & ~hidden, STRAW, seed)
    weave = (np.floor(a + 40) + np.floor(b * 2 + 40)) % 3 == 0
    canvas.pixels(brim & weave & ~hidden & ~dilate(~brim), STRAW.shades[2])
    canvas.pixels(brim & (b < 2.0) & ~hidden, STRAW.shades[2])
    canvas.part(crown & ~hidden, STRAW, seed + 1)
    canvas.pixels(crown & weave & (b > 6.0) & ~hidden & ~dilate(~crown), STRAW.shades[2])
    band = crown & (b < (4.2 if flat else 5.4)) & ~hidden
    canvas.pixels(band, (96, 62, 40))
    canvas.finish()


def draw_cap(canvas, pose, seed, cut):
    """A soft cloth cap slouched to the far side, with a rolled band."""
    h = Frame.of_head(pose)
    a, b = h.coords()
    hidden = cut(Z_HELMET)
    cap = ellipse(*h.at(0.0, 2.4), 9.0, 8.4) & (b >= 2.4)
    if pose.lying <= 0.5:  # the slouched top; lying on the ground it falls flat (and stays inside the frame)
        cap |= ellipse(*h.at(3.0, 7.4), 6.4, 3.2)
    canvas.part(cap & ~hidden, CLOTH, seed)
    canvas.pixels(cap & (b > 7.4) & (a > 2.0) & (np.floor(a + b + 40) % 4 == 0) & ~hidden & ~dilate(~cap),
                  CLOTH.shades[2])
    band = ellipse(*h.at(0.0, 2.4), 9.2, 8.6) & (b >= 1.8) & (b < 4.2)
    canvas.part(band & ~hidden, TROUSERS, seed + 1)
    canvas.finish()


def draw_headscarf(canvas, pose, seed, cut):
    """A kerchief over the head and the hair, folded back over the forehead, falling to the nape; the face shows."""
    h = Frame.of_head(pose)
    a, b = h.coords()
    hidden = cut(Z_HELMET)
    scarf = ellipse(*h.at(0.0, 0.8), 9.2, 9.4)
    scarf |= polygon(h.poly([(-9.2, 0.6), (-9.0, -6.6), (-7.0, -9.0), (7.0, -9.0), (9.0, -6.6), (9.2, 0.6)]))
    face = ellipse(*h.at(0.0, -2.8), 6.6, 6.2) & (b <= 2.6)
    scarf &= ~face
    canvas.part(scarf & ~hidden, CLOTH, seed)
    fold = scarf & (b > 2.0) & (b < 4.2) & (np.abs(a) < 7.6)
    canvas.pixels(fold & ~hidden, CLOTH.shades[0])
    canvas.pixels(scarf & (b >= 4.2) & (b < 5.0) & (np.abs(a) < 7.0) & ~hidden, CLOTH.shades[2])
    canvas.pixels(fold & (np.floor(a + 40) % 3 == 0) & ~hidden, CLOTH.shades[2])
    canvas.pixels(dilate(face) & scarf & ~hidden, CLOTH.shades[3])
    canvas.finish()


def _shoe(pose, side):
    f = getattr(pose, f"foot_{side}")
    t = Frame.of_torso(pose)
    dx, dy = f[0] - t.o[0], f[1] - t.o[1]
    a, b = dx * t.r[0] + dy * t.r[1], dx * t.u[0] + dy * t.u[1]
    toe = t.at(a + 2.2, b - 0.3)
    return capsule([_ankle(pose, side), f], 2.5, 2.4) | capsule([f, toe], 1.9)


def draw_trousers_shoes(canvas, pose, seed, cut):
    """Undyed wool trousers to the ankle and plain low leather shoes with a strap over the instep; own colors."""
    _legs(canvas, pose, cut, WOOL_TROUSERS, seed + 10)
    for side, z in (("f", Z_FAR_BOOT), ("n", Z_NEAR_BOOT)):
        m = _shoe(pose, side) & ~cut(z)
        canvas.part(m, SHOE, seed + (0 if side == "f" else 1))
        f = getattr(pose, f"foot_{side}")
        strap = capsule([(f[0] - 2.0, f[1] - 1.2), (f[0] + 2.0, f[1] - 1.2)], 0.5) & m & ~dilate(~m)
        canvas.pixels(strap, SHOE.shades[3])
    canvas.finish()


# sheet: (layer, drawer(canvas, pose, seed, cut), seed)
PIECES = {
    "villager_tunic_long": ("Armor", draw_tunic_long, 141),
    "villager_tunic_short": ("Armor", draw_tunic_short, 142),
    "villager_shirt_apron": ("Armor", draw_shirt_apron, 143),
    "villager_smith_apron": ("Armor", draw_smith_apron, 144),
    "villager_straw_hat": ("Helmet", draw_straw_hat, 151),
    "villager_cap": ("Helmet", draw_cap, 152),
    "villager_headscarf": ("Helmet", draw_headscarf, 153),
    "villager_trousers_shoes": ("Boots", draw_trousers_shoes, 161),
}

# Tints (0..255, multiplied with the sprite): muted dyes in the field's palette.
UNDYED, MADDER, WOAD, OLIVE, OCHRE, UMBER, ASH, WHITE = (
    [255, 246, 226], [206, 128, 104], [138, 162, 190], [164, 176, 120], [222, 182, 112], [170, 134, 102],
    [186, 186, 180], [255, 255, 255])


def _gear(slot, sheet, tint=WHITE):
    return {"slot": slot, "sheet": sheet, "tint": tint}


SHOES = _gear("Boots", "villager_trousers_shoes")
# Ten villagers, every one different (decision 9). Body "Male"/"Female", appearance keys as in the appearance block;
# a hidden hairstyle still names one (a helmet hides the hair, as on the characters).
VILLAGERS = [
    {"key": "smith", "body": "Male", "hair": "hair_cropped", "beard": "beard_full", "skin": "skin_tan",
     "outfit": [_gear("Armor", "villager_smith_apron"), SHOES]},
    {"key": "shopkeeper", "body": "Male", "hair": "hair_short", "beard": "beard_mustache", "skin": "skin_fair",
     "outfit": [_gear("Armor", "villager_shirt_apron", UNDYED), _gear("Helmet", "villager_cap", UMBER), SHOES]},
    {"key": "innkeeper", "body": "Female", "hair": "hair_tail", "beard": None, "skin": "skin_light",
     "outfit": [_gear("Armor", "villager_shirt_apron", OCHRE), SHOES]},
    {"key": "farmer_a", "body": "Male", "hair": "hair_short", "beard": "beard_short", "skin": "skin_tan",
     "outfit": [_gear("Armor", "villager_tunic_short", OLIVE), _gear("Helmet", "villager_straw_hat"), SHOES]},
    {"key": "farmer_b", "body": "Male", "hair": "hair_cropped", "beard": None, "skin": "skin_dark",
     "outfit": [_gear("Armor", "villager_tunic_long", UMBER), _gear("Helmet", "villager_straw_hat"), SHOES]},
    {"key": "farmer_c", "body": "Female", "hair": "hair_long", "beard": None, "skin": "skin_fair",
     "outfit": [_gear("Armor", "villager_tunic_long", OLIVE), SHOES]},
    {"key": "woman_headscarf", "body": "Female", "hair": "hair_long", "beard": None, "skin": "skin_light",
     "outfit": [_gear("Armor", "villager_tunic_long", WOAD), _gear("Helmet", "villager_headscarf", MADDER), SHOES]},
    {"key": "old_man", "body": "Male", "hair": "hair_shaved", "beard": "beard_full", "skin": "skin_light",
     "outfit": [_gear("Armor", "villager_tunic_long", ASH), _gear("Helmet", "villager_cap", ASH), SHOES]},
    {"key": "milkmaid", "body": "Female", "hair": "hair_tail", "beard": None, "skin": "skin_tan",
     "outfit": [_gear("Armor", "villager_shirt_apron", WOAD), _gear("Helmet", "villager_headscarf", UNDYED), SHOES]},
    {"key": "woodcutter", "body": "Male", "hair": "hair_short", "beard": None, "skin": "skin_dark",
     "outfit": [_gear("Armor", "villager_tunic_short", MADDER), _gear("Helmet", "villager_cap", WOAD), SHOES]},
]
