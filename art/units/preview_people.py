"""Pictures of the people as the game puts them together, from the shipped sheets.

Usage: python3 -I preview_people.py <out folder>
looks.png: every hairstyle, beard and item, gear on both bodies. moves_<set>.gif: every clip of a set, side by side.
villagers.gif: all of them walking.
"""
import json
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

sys.path.insert(0, str(Path(__file__).parent))
import sheets
import solid

SHIPPED = Path(__file__).parents[2] / "Assets/_Pit/Art/People"
GRASS, ZOOM = (74, 92, 56), 3
TICK = 40    # milliseconds; fine enough to skip no frame of the fastest clip
BASIC = ["cloth_armor", "cloth_boots"]
HERO = {   # who shows each set's moves: (body, skin, sheets)
    "one_handed": ("body_male", "skin_fair", ["hair_short", "beard_short", "leather_armor", "cloth_gloves", "cloth_boots", "iron_sword", "wooden_shield"]),
    "dual": ("body_female", "skin_light", ["hair_tail", "leather_armor", "cloth_boots", "cloth_cloak", "cloth_cloak_over", "long_sword", "iron_sword_offhand"]),
    "two_handed": ("body_male", "skin_tan", ["iron_helmet", "beard_full", "iron_armor", "cloth_gloves", "cloth_boots", "great_axe"]),
    "spear": ("body_male", "skin_tan", ["hair_shaggy", "leather_armor", "cloth_boots", "militia_spear"]),
    "spear_shield": ("body_male", "skin_fair", ["hair_short", "beard_short", "battered_cuirass", "cloth_gloves", "cloth_boots", "old_spear", "wooden_shield"]),
    "bow": ("body_female", "skin_fair", ["cloth_hood", "leather_armor", "cloth_gloves", "cloth_boots", "short_bow"]),
    "staff": ("body_female", "skin_light", ["hair_long", "cloth_armor", "cloth_boots", "tall_staff"]),
}


class Wardrobe:
    """The shipped sheets, cut and stacked by the manifest alone."""

    def __init__(self, folder=SHIPPED):
        self.folder, self.sheets = Path(folder), {}
        self.manifest = json.loads((self.folder / "people.manifest.json").read_text(encoding="utf-8"))

    def pixels(self, name):
        if name not in self.sheets:
            with Image.open(self.folder / f"{name}.png") as image:
                self.sheets[name] = np.array(image)
        return self.sheets[name]

    def layer(self, name, motion_set, clip, i, tint=(255, 255, 255)):
        entry = self.manifest["sheets"][name]
        canvas = sheets.unpacked(self.pixels(name), entry["sprites"][entry["frames"][motion_set][clip][i]])
        canvas[..., :3] = canvas[..., :3] * (np.array(tint) / 255)
        return canvas

    def dressed(self, body, skin, names, motion_set, clip, i, tints=None):
        """A character on the whole canvas; headgear hides the hair. tints: {sheet: color} of what is worn dyed."""
        layer_of = lambda name: self.manifest["sheets"][name]["layer"]
        has_helmet = any(layer_of(name) == "Helmet" for name in names)
        worn = [name for name in names if not (has_helmet and layer_of(name) == "Hair")]
        tint_of, out = {body: self.manifest["appearance"]["skinTones"][skin], **(tints or {})}, np.zeros((solid.HEIGHT, solid.WIDTH, 4), np.uint8)
        for name in sorted([body, *worn], key=lambda name: self.manifest["layerOrder"].index(layer_of(name))):
            picture = self.layer(name, motion_set, clip, i, tint_of.get(name, (255, 255, 255)))
            is_shown = picture[..., 3] > 0
            out[is_shown] = picture[is_shown]
        return Image.fromarray(out)

    def villager(self, looks, clip, i):
        """One of the manifest's villagers."""
        tints = {piece["sheet"]: piece["tint"] for piece in looks["outfit"]}
        names = [looks["hair"], *([looks["beard"]] if looks["beard"] else []), *tints]
        return self.dressed(self.manifest["appearance"]["bodies"][looks["body"]], looks["skin"], names, "one_handed", clip, i, tints)


def _board(cells, columns, box, zoom=ZOOM):
    """Labeled pictures in rows, cut to the box (left, top, right, bottom) of the canvas."""
    width, height = (box[2] - box[0]) * zoom, (box[3] - box[1]) * zoom
    board = Image.new("RGB", (columns * width, -(-len(cells) // columns) * height), GRASS)
    draw = ImageDraw.Draw(board)
    for k, (label, picture) in enumerate(cells):
        at = k % columns * width, k // columns * height
        cut = picture.crop(box).resize((width, height), Image.NEAREST)
        board.paste(cut, at, cut)
        draw.text((at[0] + 6, at[1] + 4), label, fill=(236, 232, 214))
    return board


def looks(wardrobe):
    cells, looks_of = [], wardrobe.manifest["appearance"]
    bodies = (("body_male", "skin_fair", looks_of["maleHairstyles"]), ("body_female", "skin_light", looks_of["femaleHairstyles"]))
    for body, skin, hairstyles in bodies:
        cells += [(hair, wardrobe.dressed(body, skin, [hair, *BASIC], "one_handed", "idle", 0)) for hair in hairstyles]
    cells += [(beard, wardrobe.dressed("body_male", "skin_tan", ["hair_cropped", beard, *BASIC], "one_handed", "idle", 0)) for beard in looks_of["beards"]]
    cells += [(skin, wardrobe.dressed(body, skin, [hair], "one_handed", "idle", 0))
              for skin, body, hair in zip(looks_of["skinTones"], ("body_female", "body_male") * 2, ("hair_long", "hair_short", "hair_bob", "hair_topknot"))]
    for item, worn in wardrobe.manifest["items"].items():
        for body, skin, hairstyles in bodies:
            name = worn["Worn"]
            sets = list(wardrobe.manifest["sheets"][name]["frames"])
            basic = [other for other in BASIC if not other.endswith(item.split("_")[-1])]
            cells.append((item, wardrobe.dressed(body, skin, [hairstyles[0], *basic, *worn.values()] if "Over" in worn else [hairstyles[0], *basic, name], sets[0], "ready", 0)))
    return _board(cells, 10, (28, 22, 104, 92))


def moves(wardrobe, motion_set):
    """Frames of a moving picture in which every clip of the set runs beside the others."""
    clips, rates = wardrobe.manifest["clips"][motion_set], wardrobe.manifest["frameRates"][motion_set]
    pictures = {clip: [wardrobe.dressed(*HERO[motion_set], motion_set, clip, i) for i in range(count)] for clip, count in clips.items()}
    out = []
    for tick in range(60):
        cells = []
        for clip, frames in pictures.items():
            i = int(tick * TICK / 1000 * rates[clip] + 1e-6)
            is_loop = clip in ("idle", "ready", "walk")
            is_over = not is_loop and clip != "die" and i >= len(frames)
            cells.append((clip, pictures["ready"][0] if is_over else frames[i % len(frames) if is_loop else min(i, len(frames) - 1)]))
        out.append(_board(cells, 4, (4, 4, 116, 108)))
    return out


def villagers(wardrobe, clip="walk"):
    """The frames of a clip, all the villagers in each."""
    return [_board([(looks["key"], wardrobe.villager(looks, clip, i)) for looks in wardrobe.manifest["villagers"]], 5, (28, 22, 104, 92))
            for i in range(wardrobe.manifest["clips"]["one_handed"][clip])]


def save_moving(frames, path, tick):
    palette = frames[min(4, len(frames) - 1)].quantize(255, dither=Image.Dither.NONE)
    frames = [frame.quantize(palette=palette, dither=Image.Dither.NONE) for frame in frames]
    frames[0].save(path, save_all=True, append_images=frames[1:], duration=tick, loop=0)


def main(folder):
    out, wardrobe = Path(folder), Wardrobe()
    out.mkdir(parents=True, exist_ok=True)
    looks(wardrobe).save(out / "looks.png")
    for motion_set in wardrobe.manifest["sets"]:
        save_moving(moves(wardrobe, motion_set), out / f"moves_{motion_set}.gif", TICK)
    save_moving(villagers(wardrobe), out / "villagers.gif", 1000 // wardrobe.manifest["frameRates"]["one_handed"]["walk"])


if __name__ == "__main__":
    main(sys.argv[1])
