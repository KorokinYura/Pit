# Plan 09 — characters redrawn: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** M1 and M2 are done, M3 is in work, its samples are approved.

**Goal:** Every person and beast in the game has the approved look, and a character stands, walks and strikes by the weapon it holds.

**Architecture:** A unit is a small 3D model built from distance fields, posed by a table of motions, lit and cut to the art's pixel grid by a seeded script. The script draws each layer (body, hair, armor, weapon and so on) against the same model, so the layers fit together in every frame. In the game the held weapons choose the set of clips, and the skill chooses the motion.

**Tech Stack:** Python 3.12, numpy, Pillow (`art/requirements.txt`); in the game as in [Plan 07](2026-12-24-07-classes.md).

**Spec:** `docs/design/weapon-motions.md`, with character-graphics.md (layers, clips, hit frames). The approved samples and their scripts: the project files' `art/units/volume-sample-v4/`.

**Order:** before Plan 08 (Yura, 2026-12-26). Plan 08 then draws its own items and enemies with this generator.

| # | Milestone | What Yura sees | Where |
|---|---|---|---|
| M1 | The people's art | done | |
| M2 | In the game | done | |
| M3 | Enemies | the rats, the wolf and the bandits in the same look | cloud, then Yura's PC |

## Global Constraints

- `CLAUDE.md`, `docs/process.md` and `docs/architecture/art-pipeline.md` hold.
- Content keys, item names and sheet names of shipped items never change.
- Every frame of a layer has the same pose as the body's frame of that name; a layer never decides a pose.
- Sheets are stored at one pixel for each art pixel, 64 pixels per unit. **[Yura]**
- Frames are trimmed and frames that repeat are stored once; the manifest holds each frame's rectangle and pivot.
- The speed ceilings stay (`docs/process.md`, "Test runs"), measured with 50 geared characters on the screen.

## Review Focus

1. An enemy killed in any pose falls without a jump.
2. The rat king is as wide as the canvas allows: a lunge must not be cut.
3. The bandits on the people's sets: no hand, blade or strap shows through or floats, in every frame.

---

## M3 — enemies

The approved samples and their draft scripts: the project files' `art/units/enemies-v1/` (`creatures.py`, `bandits.py`). Sizes stay as `LooksTests` holds them, measured by a look's `Frame`, since a tail or a club may reach past it.

### Task 1: the beasts

**Reviewers:** architecture. **Read:** design character-graphics.md; architecture art-pipeline.md.

**Files:** create `art/units/sheets.py` (trimming, packing and manifest entries, moved out of `people_art.py`), `art/units/creatures.py`, `art/units/enemies_art.py`, `art/tests/test_enemies_art.py`; a line in `build.py`'s `SETS`.

**Produces:** `creatures.draw(name, clip, i) -> pixels` for `rat`, `rat_king`, `wolf`; `enemies_art.write(art_root)`, which writes `Enemies/<sheet>.png` and `Enemies/enemies.manifest.json`: `pixelsPerUnit` 64 and, for each sheet, `sprites` and `clips` as the people's, `hitFrames`, `frameRates` and `frame` (the box a click hits, from the feet, in pixels).

- [ ] Tests: each beast has `idle` (4), `walk` (6), `attack` (5, hit frame 2) and `die` (4); no frame touches the canvas's edge; a frame read back from its sheet at its pivot equals its drawing; no eye is open in the last frame of `die`; the people's sheets stay the same to the byte.
- [ ] Port the draft without its leftovers; the beast is turned a little to the viewer.

### Task 2: the bandits

**Reviewers:** architecture. **Read:** design character-graphics.md, weapon-motions.md; architecture art-pipeline.md.

**Produces:** in `art/units/bandits.py`, on `figure` and `motions`: `bandit` (hood), `bandit_shaved`, `bandit_bandana` in the `one_handed` set and `bandit_archer` in the `bow` set, each flattened to one sheet with `idle`, `ready`, `walk`, `attack` and `die`.

Their colors are muted a little (`MUTED`: the shares of color and light that stay), skin and weapon too, so that nobody takes them for the player's characters. **[Yura]**

- [ ] Click box as the person's (x -20.5, width 41, from 5 px below the feet), hit frames only of the clips the sheet has, frame rates from `people_art`.
- [ ] Tests: the clips and hit frames are those of `motions`; a bandit is duller than the same parts unmuted; from the archer's hit frame on no arrow is on the string; the kerchief's red shows on every bandit in every frame of `idle`.
- [ ] Look at every frame of every clip at three times its size: nothing floats or shows through.
- [ ] Pictures for Yura: every clip of every enemy, a scene at the game's scale.

### Task 3: in the game

**Reviewers:** architecture, design, performance. **Read:** design character-graphics.md, weapon-motions.md; guidelines content, views-and-maps, testing; architecture art-pipeline.md.

**Produces:** `EnemyAsset.OtherLooks` (`List<BodyLook>`, empty for most); `UnitLooks.ForEnemy(ContentId id, int entityIndex)`: one of `Look` and `OtherLooks`, evenly by the index. The look decides nothing in the game: stats, loot and name are the enemy's.

- [ ] Tests: neighboring entity indices get different looks, one entity keeps its look while it is drawn and as a corpse; an incomplete other look falls back as `Look` does; the sheets are cut as `enemies.manifest.json` says; every sprite is on the atlas's one page.
- [ ] Import `Art/Enemies/` at 64 pixels per unit, set the looks with `Frame`, and `Ready` for the bandits; `UnitsAtlas` packs `Art/Enemies/` in place of `Art/Units/`.
- [ ] The wading sheets (`water.py`, `FEET`) still fit the new feet.
- [ ] Remove `Art/Units/`, `beasts.py`, `bandit.py`, `bandit_archer.py` and what only they use of `body.py`, `bows.py`, `draw.py`, `gear.py`, `hair.py`, `local.py` and `rig.py`.
- [ ] Update character-graphics.md (three looks of the bandit and their muted colors **[Yura]**, the beasts, 64 pixels per unit), art-pipeline.md and guidelines structure.md (`Art/Enemies/`).
