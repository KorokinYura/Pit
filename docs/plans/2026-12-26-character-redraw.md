# Plan 09 — characters redrawn: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** Yura approved the look and the motions on samples (2026-12-26). M1 is being drawn. M2 and M3 are outlines.

**Goal:** Every person and beast in the game has the approved look, and a character stands, walks and strikes by the weapon it holds.

**Architecture:** A unit is a small 3D model built from distance fields, posed by a table of motions, lit and cut to the art's pixel grid by a seeded script. The script draws each layer (body, hair, armor, weapon and so on) against the same model, so the layers fit together in every frame. In the game the held weapons choose the set of clips, and the skill chooses the motion.

**Tech Stack:** Python 3.12, numpy, Pillow (`art/requirements.txt`); in the game as in [Plan 07](2026-12-24-07-classes.md).

**Spec:** `docs/design/weapon-motions.md`, with character-graphics.md (layers, clips, hit frames). The approved samples and their scripts: the project files' `art/units/volume-sample-v4/`.

**Order:** before Plan 08 (Yura, 2026-12-26). Plan 08 then draws its own items and enemies with this generator.

| # | Milestone | What Yura sees | Where |
|---|---|---|---|
| M1 | The people's art | pictures: every shipped item on both bodies in every set of motions | cloud, branch `character-redraw-art` |
| M2 | In the game | characters move by their weapon, skills have their own motions, dual wield strikes twice | Yura's PC |
| M3 | Enemies and villagers | the rats, the wolf, the bandits and the villagers in the same look | cloud, then Yura's PC |

## Global Constraints

- `CLAUDE.md`, `docs/process.md` and `docs/architecture/art-pipeline.md` hold.
- Content keys, item names and sheet names of shipped items never change.
- Every frame of a layer has the same pose as the body's frame of that name; a layer never decides a pose.
- Sheets are stored at one pixel for each art pixel, 64 pixels per unit. Today's are the same art written twice as big, so nothing is lost and a frame takes a quarter of the memory. Character graphics' sentence about twice the map tiles' detail is Yura's (2026-12-08): M2 changes it only after his yes.
- Frames are trimmed and frames that repeat are stored once; the manifest holds each frame's rectangle and pivot.
- The speed ceilings stay (`docs/process.md`, "Test runs"), measured with 50 geared characters on the screen.

## Review Focus

1. A character changes its weapon in the middle of a swing. The figure stays whole, no layer plays another set's frames. → M2.
2. An item without art for a set (a new or broken look). The figure still moves and the game logs it once. → M2.
3. Thick armor with a shield, a cloak and a big weapon together, in every frame. No hand, blade or strap shows through or floats. → M1 Task 3.
4. A character killed or raised in any stance. It falls and gets up without a jump, with its gear. → M1 Task 2, M2.
5. The first of the two dual blows kills the target. The second hits nobody and the swing ends as other swings do. → M2.

---

## M1 — the people's art

The files, in `art/units/`: `solid.py` (shapes, light, palettes, `render`), `motions.py` (sets, clips, hit frames), `figure.py` (the skeleton and bodies), `garments.py` (hair, beards, armor, cloak, helmets), `weapons.py` (what the hands hold), `people_art.py` (layers, sheets, manifest). `art/tests/` holds their tests, run with `python3 -m unittest discover art/tests`.

### Task 1: the renderer and the motions in the repository

**Reviewers:** architecture. **Read:** design weapon-motions.md, character-graphics.md.

**Produces:** `solid.render(parts, paint=None) -> Picture` with `color`, `depth` and `owner` for each pixel; `motions.SETS`: `one_handed`, `dual`, `two_handed`, `spear`, `spear_shield`, `bow`, `staff`; `motions.CLIPS[set] -> {clip: frame count}`; `motions.HIT_FRAMES[set][clip] -> list[int]`; `motions.pose(set, clip, i) -> Pose`.

- [ ] Tests: every set has `idle` (4), `ready` (4), `walk` (6), `attack` and `die` (4); all but `bow` have `cast`, `bow` has `power_shot`, and those that hold a sword or an axe have the warrior's skill motions: `sweep` (Cleave), `spin` (Blade storm), `heavy` (Whirlwind) and `double` (Double strike); `spear_shield` has `bash`. `dual`'s `attack` and every `double` have two hit frames, other strikes one; a hit frame lies inside its clip; two calls of `render` give the same bytes; no pose's hand is farther from its shoulder than `motions.REACH` (the short arms stretch over the big head).
- [ ] Port the sample's `vol4.py`, `fighters.py` and `moves.py` into the files above, without the first samples' leftovers. Add `die`.
- [ ] The tests pass; a picture of every set beside the sample shows the same motions.

### Task 2: bodies, hair, beards

**Reviewers:** architecture. **Read:** design weapon-motions.md, character-graphics.md; architecture art-pipeline.md.

**Consumes:** Task 1. **Produces:** `people_art.layer(sheet, set, clip, i)` (RGBA pixels) for `body_male`, `body_female`, the ten hairstyles and the three beards that ship; the four skin tones stay a tint of the body.

- [ ] Tests: hair and beards keep their shape in a clip and only move with the head; every pose has a layer of every sheet; the body is gray enough for a tint (its brightest channel is above 0.8 of white somewhere on the face).
- [ ] Draw them and look at each hairstyle and beard on both bodies at the game's scale.

### Task 3: the gear of every shipped item

**Reviewers:** architecture. **Read:** design weapon-motions.md, character-graphics.md; architecture art-pipeline.md.

**Produces:** layers for every key of today's `units_art.ITEMS`; a held item only in the sets that can hold it (`weapons.HELD[item]`).

- [ ] Test: a figure stacked from its layers in `LayerOrder` shows the same layer as the figure drawn in one piece in at least 97% of its pixels, a one-pixel rim around each patch let pass (thick clothes reach a little over what is in front of the bare body); the armors in turn, with helmet, cloak and shield, a weapon of each set, every third frame.
- [ ] Draw them. The cloth armor gets the color of its icon.

### Task 4: the sheets

**Reviewers:** architecture, performance. **Read:** design weapon-motions.md, character-graphics.md; architecture art-pipeline.md.

**Produces:** `Assets/_Pit/Art/People/<sheet>.png` and `people.manifest.json` (only the sets a shipped item is held in, so today no spear and no two-handed staff; `pixelsPerUnit` 64; `sets`, `clips`, `hitFrames`, `frameRates`, `layerOrder`; for each sheet its sprites with `rect` and `pivot`, and each clip's frames as numbers of sprites), a line in `build.py`'s `SETS`. Today's `Art/Units/` stays until M2 has replaced it.

- [ ] Tests: each frame read back from its sheet at its pivot equals its layer; all sheets together take under 40 MB unpacked.
- [ ] `python3 -I art/build.py --check` names nothing; the time it takes is in the report.
- [ ] Pictures for Yura: every item on both bodies, a moving sheet of every set, a scene at the game's scale.

## M2 — in the game (outline)

1. The sheets imported; a look holds its clips by set; the held weapons choose the set (`UnitLayers`, `WornGear`, `UnitAnimator`). What reads a sprite's pixel size is checked at 64 pixels per unit (the outline, wading, the atlas), and what reads the first idle frame's bounds keeps today's box, since frames are trimmed (the click, the health bar). `LooksTests` compares sprites with the manifest's `rect` and `pivot`, no longer with one frame size. `Art/People` joins `UnitsAtlas` and the sheets it replaces leave it, else it takes a second page.
2. The fight stance.
3. A motion for each skill: more values of `SwingMotion`, the clips of the shipped skills; `shout` is for those that strike nobody (Battle cry, Taunt). The two-handed `double` has 0.47 s between its blows, Double strike's `HitIntervalTicks` 0.3 s: the clip is played faster, unless Yura wants a longer interval.
4. Dual wield: `DualWieldWeaponPercent`, the two blows and their halves (weapon-motions.md, Dual wield).
5. Speed with 50 geared characters, the screenshot tour, the old sheets and scripts removed.

## M3 — enemies and villagers (outline)

1. The bandit and the bandit archer, on the people's sets.
2. The rat, the rat king, the wolf.
3. The villagers' clothes.
4. In the game; the old scripts removed.
