"""The bandit (New look Task 12): the male body with its own outfit and weapon flattened into one sheet.

Its head is its own and the same on every bandit (Yura, 2026-12-09: one fixed look from the brigand references,
not a random hairstyle and beard): a ragged brown hood shadowing the eyes, a short dark beard and mustache.
Drawn on the humanoid rig and frame (82x116 sheet pixels, pivot at the feet).

Usage: python3 -I bandit.py <art root>   writes <art root>/Units/bandit.png and bandit.manifest.json
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image

sys.path.insert(0, str(Path(__file__).parent))
import body
import gear
import hair
import rig
from draw import Canvas, Material, W, H, SCALE, capsule, ellipse, polygon, dilate
from local import Frame

PAD = 2
TOP = 8   # rows above the head cut from every frame, so what is placed above the frame's top sits over the head
FRAME_RATES = {"idle": 4, "walk": 10, "attack": 10, "die": 8}
SKIN_TONES = {"skin_fair": (226, 172, 134), "skin_tan": (196, 140, 100)}
SKIN_TONE = "skin_tan"   # the sheet's baked skin tone: weathered, outdoors
SHIRT = Material((176, 164, 140), (146, 134, 112), (116, 104, 86), (84, 74, 60), grain=0.14)
VEST = Material((104, 90, 74), (80, 68, 56), (60, 50, 42), (40, 33, 28), grain=0.10)
TROUSERS = Material((96, 88, 78), (72, 66, 58), (54, 49, 44), (36, 33, 30), grain=0.12)
KERCHIEF = Material((150, 64, 52), (118, 46, 38), (88, 34, 30), (60, 24, 22), grain=0.08)
ROPE = (150, 128, 88)
NAIL = (196, 196, 188)
CLUB = Material((150, 112, 72), (118, 86, 52), (88, 62, 38), (60, 42, 26), grain=0.16)

Z_TROUSERS_F, Z_TROUSERS_N, Z_SHIRT, Z_VEST, Z_KERCHIEF = 20.2, 21.2, 31, 32, 36


def cutter(pose):
    """What hides a part at depth z: the parts of the body in front of it."""
    parts = body.items(pose, "male")

    def cut(z):
        m = np.zeros((H, W), bool)
        for pz, _, pm in parts:
            if pz > z:
                m |= pm
        return m
    return cut


def bare_body(pose, skin_tone):
    """The male body in the skin tone, before it is dressed."""
    canvas = Canvas()
    body.draw(canvas, pose, "male", 11)
    canvas.rgba[..., :3] *= np.array(SKIN_TONES[skin_tone]) / 255
    return canvas


def trousers(pose, side):
    hip, knee, foot = (getattr(pose, f"{j}_{side}") for j in ("hip", "knee", "foot"))
    cuff = (knee[0] + (foot[0] - knee[0]) * 0.62, knee[1] + (foot[1] - knee[1]) * 0.62)
    return capsule([hip, knee, cuff], 3.6, 2.9)


def draw_trousers(canvas, pose, seed, cut):
    for side, z in (("f", Z_TROUSERS_F), ("n", Z_TROUSERS_N)):
        m = trousers(pose, side) & ~cut(z)
        canvas.part(m, TROUSERS, seed + (0 if side == "f" else 1))
        # A patch on the near knee.
        if side == "n":
            k = pose.knee_n
            patch = ellipse(k[0] + 0.4, k[1] - 0.6, 1.6, 1.4) & m
            canvas.pixels(patch, VEST.shades[1])
            canvas.pixels(dilate(patch) & ~patch & m, TROUSERS.shades[3])


def draw_boots(canvas, pose, seed, cut):
    """Worn leather boots, tied with a strap."""
    for side, z in (("f", gear.Z_FAR_BOOT), ("n", gear.Z_NEAR_BOOT)):
        m = gear._boot(pose, side) & ~cut(z)
        canvas.part(m, VEST, seed + (0 if side == "f" else 1))
        k, f = getattr(pose, f"knee_{side}"), getattr(pose, f"foot_{side}")
        strap = capsule([(k[0] + (f[0] - k[0]) * 0.55 - 2.6, k[1] + (f[1] - k[1]) * 0.55),
                         (k[0] + (f[0] - k[0]) * 0.55 + 2.6, k[1] + (f[1] - k[1]) * 0.55)], 0.45) & m
        canvas.pixels(strap, VEST.shades[3])


def draw_shirt(canvas, pose, seed, cut):
    """A long, dirty linen shirt with a torn hem, rolled-up sleeves."""
    t = Frame.of_torso(pose)
    a, b = t.coords()
    canvas.part(gear._sleeve(pose, "f") & ~cut(gear.Z_FAR_SLEEVE), SHIRT, seed + 1)
    hem = np.floor(a + 20).astype(int) % 5
    ragged = b < (-10.2 + np.choose(np.clip(hem, 0, 4), [0.0, 1.4, 0.4, 1.8, 0.8]))
    shirt = gear.tunic(pose) & ~ragged & ~cut(Z_SHIRT)
    canvas.part(shirt, SHIRT, seed + 2)
    # Stains: a few darker blotches.
    rng = np.random.default_rng(seed)
    for _ in range(4):
        ca, cb = rng.uniform(-5, 5), rng.uniform(-9, 8)
        canvas.pixels(ellipse(*t.at(ca, cb), 1.0, 0.8) & shirt, SHIRT.shades[2])
    canvas.part(gear._sleeve(pose, "n"), SHIRT, seed + 3)


def draw_vest(canvas, pose, seed, cut):
    """A sleeveless leather jerkin, open at the front over the shirt, a rope belt."""
    t = Frame.of_torso(pose)
    hidden = cut(Z_VEST)
    for side in (-1, 1):
        half = polygon(t.poly([(side * 7.2, 14.4), (side * 3.2, 14.4), (side * 2.6, 8.0), (side * 3.0, -2.6),
                               (side * 7.0, -3.2), (side * 6.4, 2.0), (side * 6.2, 9.0)]))
        canvas.part(half & ~hidden, VEST, seed + (4 if side < 0 else 5))
        # Stitches down the edge.
        for b in (11.0, 8.0, 5.0, 2.0, -1.0):
            p = t.at(side * 3.9, b)
            canvas.pixels(body._px(p) & half & ~hidden, VEST.shades[3])
    belt = polygon(t.poly([(-6.4, 1.2), (6.6, 1.2), (6.6, -0.4), (-6.4, -0.4)]))
    canvas.part(belt & ~hidden, Material(ROPE, ROPE, tuple(c * 0.8 for c in ROPE), tuple(c * 0.6 for c in ROPE)),
                seed + 6)
    knot = ellipse(*t.at(-1.6, 0.0), 1.2, 1.2) | capsule([t.at(-1.6, 0.0), t.at(-2.4, -3.6)], 0.5)
    canvas.part(knot & ~hidden, Material(ROPE, ROPE, tuple(c * 0.8 for c in ROPE), tuple(c * 0.6 for c in ROPE)),
                seed + 7)


def draw_kerchief(canvas, pose, seed, cut):
    """A dark red kerchief tied around the neck: the bandits' mark."""
    t = Frame.of_torso(pose)
    hidden = cut(Z_KERCHIEF)
    scarf = polygon(t.poly([(-4.6, 15.8), (4.8, 15.8), (4.0, 13.2), (0.6, 10.4), (-3.6, 13.2)]))
    canvas.part(scarf & ~hidden, KERCHIEF, seed + 8)


BEARD = Material((92, 74, 62), (68, 54, 46), (50, 40, 34), (34, 27, 24), grain=0.2)
HOOD = Material((112, 88, 64), (86, 66, 46), (64, 48, 34), (44, 32, 22), grain=0.14)


def draw_head(out, pose, seed, cut):
    """A short dark beard and mustache, and a ragged brown hood whose brim shadows the eyes."""
    from body import _px, FACE_AXIS
    h = gear._head_axes(pose)[0]
    c = Canvas()
    m = (hair.short_beard(pose)[0] | hair.mustache(pose)[0]) & ~cut(hair.Z_BEARD)
    c.part(m, BEARD, seed + 1)
    if pose.lying <= 0.5:
        for da in (-1, 0, 1):
            c.pixels(_px(h.at(FACE_AXIS + da, -6)), (30, 20, 16))
    c.finish(soft=hair._face(pose), soft_color=BEARD.shades[3])
    out[c.mask] = c.rgba[c.mask]
    draw_hood(out, pose, seed + 2, cut, HOOD)


def draw_hood(out, pose, seed, cut, cloth):
    """The cloth hood's cut, ragged at its lower edge; the face under the brim in shadow."""
    h, a, b = gear._head_axes(pose)
    hood = ellipse(*h.at(0.0, 0.8), 9.8, 9.8)
    hood |= polygon(h.poly([(-9.8, 0.0), (-10.2, -7.0), (-8.8, -10.4), (8.8, -10.4), (10.2, -7.0), (9.8, 0.0)]))
    opening = ellipse(*h.at(0.0, -2.4), 6.2, 6.6) & (b <= 3.4)
    hood &= ~opening
    hood &= ~((b < -9.0) & (np.floor(a + 30) % 3 == 0))   # torn hem
    hidden = cut(gear.Z_HELMET)
    shade_band = opening & (b > 0.6) & (b <= 3.4) & (out[..., 3] > 0)
    out[shade_band, :3] *= 0.62
    c = Canvas()
    c.part(hood & ~hidden, cloth, seed)
    c.pixels(dilate(opening) & hood & ~hidden, cloth.shades[3])
    c.pixels(hood & ~hidden & (b < -6) & (np.floor(a + 31) % 4 == 0), cloth.shades[2])
    c.finish()
    out[c.mask] = c.rgba[c.mask]


def draw_club(canvas, pose, clip, i, seed):
    """A heavy wooden club studded with nails, in the near hand, swung like the swords."""
    dx, dy = gear._dir(gear.MAIN_ANGLE[clip][i])
    hx, hy = pose.hand_n[0], pose.hand_n[1] + 0.4
    px, py = -dy, dx
    at = lambda t, s=0.0: (hx + dx * t + px * s, hy + dy * t + py * s)
    club = capsule([at(-2.0), at(4.0), at(12.0)], 0.8, 1.9)
    canvas.part(club, CLUB, seed)
    canvas.part(capsule([at(-1.6), at(1.6)], 1.0), gear.GRIP, seed + 1)
    for t_, s_ in ((7.4, 1.5), (9.6, -1.8), (11.4, 1.9), (8.8, 0.1)):
        canvas.pixels(ellipse(*at(t_, s_), 0.55, 0.55), NAIL)


def draw(pose, clip, i, seed=91):
    """The flattened bandit frame on the art grid: body, trousers, boots, shirt, vest, kerchief, club."""
    cut = cutter(pose)
    out = np.zeros((H, W, 4), float)

    def layer(paint):
        c = Canvas()
        paint(c)
        c.finish()
        m = c.mask
        out[m] = c.rgba[m]

    skin = bare_body(pose, SKIN_TONE)
    out[skin.mask] = skin.rgba[skin.mask]
    layer(lambda c: draw_trousers(c, pose, seed, cut))
    layer(lambda c: draw_boots(c, pose, seed + 10, cut))
    layer(lambda c: (draw_shirt(c, pose, seed + 20, cut), draw_vest(c, pose, seed + 30, cut)))
    layer(lambda c: draw_kerchief(c, pose, seed + 40, cut))
    draw_head(out, pose, seed + 60, cut)
    layer(lambda c: draw_club(c, pose, clip, i, seed + 50))
    return out


def image(rgba):
    im = Image.fromarray(rgba.clip(0, 255).astype(np.uint8), "RGBA")
    return im.resize((W * SCALE, H * SCALE), Image.NEAREST).crop((0, TOP * SCALE, W * SCALE, H * SCALE))


def write_unit(art_root, key, draw_frame, poses, skin_tone):
    """One flattened humanoid unit: <key>.png and <key>.manifest.json, a row per clip of the shared rig."""
    out = Path(art_root) / "Units"
    out.mkdir(parents=True, exist_ok=True)
    fw, fh = W * SCALE, (H - TOP) * SCALE
    cell_w, cell_h = fw + PAD, fh + PAD
    width = max(n for _, n in rig.CLIPS) * cell_w
    height = len(rig.CLIPS) * cell_h
    sheet = Image.new("RGBA", (width, height))
    rects = []
    for row, (clip, count) in enumerate(rig.CLIPS):
        for i in range(count):
            x, y = i * cell_w, row * cell_h
            sheet.alpha_composite(image(draw_frame(poses[clip](i), clip, i)), (x, y))
            rects.append({"name": f"{key}_{clip}_{i}", "clip": clip, "index": i, "x": x, "y": height - y - fh,
                          "width": fw, "height": fh})
    sheet.save(out / f"{key}.png")
    manifest = {"pixelsPerUnit": 128, "frameSize": [fw, fh], "pivot": [0.5, 0.0], "filter": "point",
                "attackHitFrame": rig.ATTACK_HIT_FRAME, "clips": dict(rig.CLIPS),
                "frameRates": {clip: FRAME_RATES[clip] for clip, _ in rig.CLIPS},
                "skinTone": skin_tone, "sheets": {key: {"layer": "Body", "frames": rects}}}
    (out / f"{key}.manifest.json").write_text(json.dumps(manifest, indent=1), newline="\n")


def write(art_root):
    write_unit(art_root, "bandit", draw, rig.POSES, SKIN_TONE)


if __name__ == "__main__":
    write(sys.argv[1])
