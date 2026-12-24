# Art: how it is drawn and gets into the game

Read before you draw, change or import a sprite. Pit's sprites are drawn by seeded Python scripts in `art/` (numpy and Pillow), never painted by hand or copied, so a change to the art is a change to code. `art/` lies outside `Assets/`, so Unity doesn't see it; the game gets the PNGs. These scripts are the only copy to work on: the older ones in the project files (`/mnt/project-files/art/`) are retired.

How it should look: `docs/design/character-graphics.md` (units), `docs/design/interface-and-graphics.md` (interface), the references in the project files (`/mnt/project-files/art/references/`, for the style only, never copied). How to draw it: invoke the `pit-pixel-art` skill first. What the game does with the sprites: [maps.md](maps.md) (tiles, buildings, painting a map), [presentation.md](presentation.md) (units, windows). What each `Art/` folder holds: [structure.md](guidelines/structure.md).

## Which script draws what

| Script in `art/` | Draws into `Assets/_Pit/Art/` | Sizes and pivots |
|---|---|---|
| `field/field_art.py` (on `field/gen.py`: canvas, palettes, foliage, noise) | `Placeholders/`: ground tiles, `<name>_blend_00` … `_15`, trees, rocks, decor | 64 pixels per unit; a tile is a 64×32 diamond, its pivot the center; a prop's pivot is the middle, 16 px above the bottom; no manifest |
| `field/visual_pass.py` | `Placeholders/`: `worn_grass_blend_00` … `_15`, `unit_shadow`, `health_bar_frame`, `health_bar_fill` | 64 pixels per unit; `visual_pass_m1.manifest.json` |
| `field/hit_effects.py` | `Hits/`: weapon trails, impact, blood, dust, heal, poison, one sheet of frames each, drawn for a blow to the right; the area effects (`blade_storm_ring`, `arrow_burst`, `fire_burst`), each for its own radius: a ground circle of r tiles is an ellipse of half-width r × 45.25 and half-height r × 22.6 pixels around the pivot; Cleave's sweep, a sheet for each way on the screen: `cleave_0` straight up, then every 22.5 degrees clockwise to `cleave_8` straight down, the left side mirrored by the game, the pivot at the attacker's feet; the taunt's `taunt_wave` (its frames in rows of two, since one row would be too wide for a texture) and `taunt_mark`, one sprite that stands over a head, and `rise`, the light a raised member gets up in; `stun_stars`, a loop that stands over a head, `charge_streak_0` to `charge_streak_8`, one step of a charge for each way as Cleave's, `push_dust` and `force_wave_ring` (rows of two) | 64 pixels per unit; pivots, frames and the frame rate in `hits.manifest.json` |
| `field/map_edges.py` | `Placeholders/`: `young_tree`, `young_birch`, `young_pine`, `hall_wall_*` (strips, torches, corners), `floor`, `floor_dark`, `floor_light` | 64 pixels per unit; pivots in `map_edges.manifest.json` (a wall's is 18 px above the bottom) |
| `field/wind.py` | `<sprite>_sway.png`, a plant's sway mask, beside each plant's sprite in `Placeholders/` and `Village/Objects/`; `Placeholders/`: `grass_tuft_a` … `_c` | a mask is as big as its sprite, which it is drawn from, so this set runs last; a tuft is a prop as above; no manifest |
| `field/meadow.py` | `Placeholders/`: `meadow_blades` (one texture with the clumps of the tall grass, the waist-high grass and the wheat) and its manifest; `Village/Ground/`: `wheat_soil` and `wheat_soil_blend_00` … `_15` | a clump is 16 art pixels of roots with 4 of overhang on each side, its pivot in the middle of its lowest row; no sway mask, blades bend by their height. Imported as one texture with a sprite per clump (`meadow_grass_0` … `_7`, `meadow_grass_high_0` …, `wheat_0` …; the manifest has their places); a new clump goes on this texture, since all strips share one material |
| `field/water.py` | `Water/`: `water_bed` (the ford's bed, repeats every 128 pixels: a plain texture, not a sprite, wrap mode Repeat, named by `Water.mat`), `water_<look>_<depth>` (what a map is painted with; the game draws the surface instead), `reeds_a` … `_c` with sway masks, `lily_pads_a` … `_d`, `bridge_00` …, `jetty_00` …, `bridge_rail_*`, the sheets `water_feet` and `water_ring` for a human, `_small` for a rat and `_wide` for a wolf and the rat king (how wide and how deep: `FEET`), `water_splash`, `water_splash_small` | 64 pixels per unit; `water.manifest.json`: a deck's piece names its cell from the anchor cell and has its pivot in that cell's center; the sheets are gray and take the look's colors |
| `village/village_art.py` | `Village/`, and in `Placeholders/` the fences, `log` and `stump` | 64 pixels per unit; pivots and strips only from `village.manifest.json` |
| `units/units_art.py` (`rig`, `body`, `gear`, `bows`, `hair`, `villager`) | `Units/`: bodies, hair, beards, gear and the villagers' clothes, one sheet each | 128 pixels per unit; `units.manifest.json` |
| `units/beasts.py`, `units/bandit.py`, `units/bandit_archer.py` | `Units/`: `rat`, `rat_king`, `wolf`; `bandit`; `bandit_archer` | 128 pixels per unit; `beasts.manifest.json`, `bandit.manifest.json`, `bandit_archer.manifest.json` |
| `units/projectiles.py` | `Projectiles/`: what flies (`arrow`, `arcane_arrow`, `fireball`, `spark`, `holy_bolt`), pointing right and the same above and below its middle, since the game turns it in flight | 64 pixels per unit, pivot in the middle; `projectiles.manifest.json` |
| `ui/ui_art.py` (`pix`, `kit*`, `icons`) | `UI/`, `Icons/`, `Paths/` | 32 pixels per unit, `Paths/` 64; `ui.manifest.json`, which also holds the windows' layout numbers |

`art/build.py` runs them all and lists, as `UNSCRIPTED`, the few PNGs that have no script (the first plain placeholders and the zone tiles). The font in `UI/Fonts/` is not ours: see its `LICENSE.md`.

## Commands

Once: `python3 -m pip install -r art/requirements.txt` (Python 3.12 or newer; on Windows `py -3` instead of `python3`). Then, from the repository root:

- `python3 -I art/build.py` draws everything and writes only the files that changed.
- `python3 -I art/build.py --check` writes nothing and lists every file that differs from what the scripts draw, and every PNG no script draws. It is the scripts' test: run it before a commit that touches `art/` or a generated file. Nothing runs it automatically.
- The pixels repeat with the pinned versions on an x86-64 processor with AVX2 (the cloud's). On another machine a few building sheets differ by single pixels: if only buildings you didn't touch are listed, it is the machine, so don't commit them.
- To look at a sample without touching `Assets/`: `python3 -I art/<folder>/<script>.py <folder to write>`. `art/village/village_scene.py <out.png> [<sample folder>]` places the field, the village and two people in one scene, taking what the sample lacks from the shipped art; `art/units/preview_set.py <out.png>` and `preview_villagers.py <out folder>` show dressed characters in every clip.

## From an idea to the game

1. **Sample.** A cloud session draws a few pieces and shows them to Yura in a scene next to people, before the whole set. Drawing goes on only after his OK. Samples and previews go to the project files, not to the repository.
2. **The set.** The script draws all of it, `art/build.py` writes it, and the session pushes the script, the PNGs and the manifest together on `<milestone branch>-art` (`docs/process.md`, "Art flow").
3. **Import.** On Yura's PC the session merges that branch into the milestone branch and imports the art with a throwaway batchmode script (`-executeMethod`, the editor closed, deleted afterwards; never through Yura's open editor, `CLAUDE.md`): `Sprite`, point filter, no compression, no mipmaps, the pixels per unit, slices and pivots of the table and the manifest. A sway mask is data, not a `Sprite`: texture type Default, sRGB off, alpha is not transparency, Non-Power of 2 None, clamped, point filter, no compression, no mipmaps; its plant's importer names it as the secondary texture `_SwayMask` (`LocationMapsTests`). The `.meta` files, the tile assets (`Placeholders/Tiles/`, `Village/Tiles/`) and the content fields that name the sprites are made there and committed; a new map tile also goes onto its palette ([maps.md](maps.md)).
4. **Check.** EditMode tests compare the interface, the units, the villagers and the sheets of the wading with their manifests (`UiArtImportTests`, `LooksTests`, `VillagerContentTests`, `WadeArtImportTests`); nothing compares the village and the field with theirs, so look at them in the screenshot tour's pictures, and Yura sees the pictures before the merge.

## Rules

- **Change the script, not its output.** A PNG or a manifest edited by hand is lost at the next run. A layout number that changes while a window is built goes into `ui_art.py` or its `kit*` file in the same commit; a session on a machine without Python makes the same edit in the script and in the manifest, and the next `--check` proves they agree.
- **Replacing a sprite:** keep its name, canvas size and pivot, so its `.meta`, tiles and maps stay valid. A plant's sway mask is drawn from its sprite: run `build.py` and commit both.
- **The health bar's sprites** are named one by one in `Placeholders/HealthBarAtlas.spriteatlasv2`; one left out of it would undo the bars' merged drawing (`MainSceneTests.HealthBarSprites_InOneAtlas`).
- **A new sprite set:** extend the script of its area; a new script gets a `write(art_root)` and a line in `build.py`'s `SETS`.
- **Random numbers come from a fixed seed per sprite.** An extra draw from a generator moves every later one, so give a new detail its own seed.
- **Window mocks** (`preview*.py` in the project files' `art/ui/`) stay there: each shows one old draft and nothing in the game is drawn by them. A new mock imports the kit from the repository.
