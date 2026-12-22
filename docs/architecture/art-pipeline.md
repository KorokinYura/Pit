# Art: how it is drawn and gets into the game

Read before you draw, change or import a sprite. Pit's sprites are drawn by seeded Python scripts in `art/` (numpy and Pillow), never painted by hand or copied: the same script draws the same pixels, so a change to the art is a change to code. `art/` lies outside `Assets/`, so Unity doesn't see it; the game gets the PNGs.

How it should look: `docs/design/character-graphics.md` (units), `docs/design/interface-and-graphics.md` (interface). What the game does with the sprites: [maps.md](maps.md) (tiles, buildings, painting a map), [presentation.md](presentation.md) (units, windows). What each `Art/` folder holds: [structure.md](guidelines/structure.md).

## Which script draws what

| Script in `art/` | Draws into `Assets/_Pit/Art/` | Sizes and pivots |
|---|---|---|
| `field/field_art.py` (on `field/gen.py`: canvas, palettes, foliage, noise) | `Placeholders/`: ground tiles, `<name>_blend_00` … `_15`, trees, rocks, decor | 64 pixels per unit; a tile is a 64×32 diamond, its pivot the center; a prop's pivot is the middle, 16 px above the bottom |
| `village/village_art.py` | `Village/`, and in `Placeholders/` the fences, `log` and `stump` | 64 pixels per unit; `village.manifest.json` |
| `units/units_art.py` (`rig`, `body`, `gear`, `hair`, `villager`) | `Units/`: bodies, hair, beards, gear and the villagers' clothes, one sheet each | 128 pixels per unit; `units.manifest.json` |
| `units/beasts.py`, `units/bandit.py` | `Units/`: `rat`, `rat_king`, `wolf`; `bandit` | 128 pixels per unit; `beasts.manifest.json`, `bandit.manifest.json` |
| `ui/ui_art.py` (`pix`, `kit*`, `icons`) | `UI/`, `Icons/`, `Paths/` | `ui.manifest.json` (it also holds the windows' layout numbers) |

`art/build.py` runs them all and lists, as `UNSCRIPTED`, the few PNGs that have no script (the first plain placeholders and the zone tiles). The font in `UI/Fonts/` is not ours: see its `LICENSE.md`.

## Commands

Once: `python3 -m pip install -r art/requirements.txt`. Then, from the repository root:

- `python3 -I art/build.py` draws everything and writes only the files that changed.
- `python3 -I art/build.py --check` writes nothing and lists every file that differs from what the scripts draw, and every PNG no script draws. It is the scripts' test: run it before a commit that touches `art/` or a generated file. Nothing runs it automatically.
- To look at a sample without touching `Assets/`: `python3 -I art/<folder>/<script>.py <folder to write>`. `art/village/village_scene.py <out.png> [<art root>]` places the field, the village and two people in one scene; `art/units/preview_set.py <out.png>` and `preview_villagers.py <out folder>` show dressed characters in every clip.

## From an idea to the game

1. **Sample.** A cloud session draws a few pieces and shows them to Yura in a scene next to people, before the whole set. Drawing goes on only after his OK. Samples and previews go to the project files, not to the repository.
2. **The set.** The script draws all of it, `art/build.py` writes it, and the session pushes the script, the PNGs and the manifest together on `<milestone branch>-art` (`docs/process.md`, "Art flow").
3. **Import.** On Yura's PC the session merges that branch into the milestone branch and imports the art in Unity: `Sprite`, point filter, no compression, no mipmaps, the pixels per unit, slices and pivots of the table and the manifest. The `.meta` files, the tile assets (`Placeholders/Tiles/`, `Village/Tiles/`) and the content fields that name the sprites are made there and committed.
4. **Check.** EditMode tests compare the import with the manifests (`UiArtImportTests`, `LooksTests`, `VillagerContentTests`), the screenshot tour shows the result in the game, and Yura sees the pictures before the merge.

## Rules

- **Change the script, not its output.** A PNG or a manifest edited by hand is lost at the next run. A layout number that changes while a window is built goes into `ui_art.py` or its `kit*` file, in the same commit.
- **Replacing a sprite:** keep its name, canvas size and pivot, so its `.meta`, tiles and maps stay valid.
- **A new sprite set:** extend the script of its area; a new script gets a `write(art_root)` and a line in `build.py`'s `SETS`.
- **Random numbers come from a fixed seed per sprite.** An extra draw from a generator moves every later one, so give a new detail its own seed.
- **Mocks** of windows and scenes (`art/ui/preview*.py` and others) stay in the project files: they show one draft each and nothing in the game is drawn by them.
