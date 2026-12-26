# Plan 09 — characters redrawn: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** M1's art is drawn and approved (2026-12-26); it reaches `main` with M2's PR. M2 is in work. M3 is an outline.

**Goal:** Every person and beast in the game has the approved look, and a character stands, walks and strikes by the weapon it holds.

**Architecture:** A unit is a small 3D model built from distance fields, posed by a table of motions, lit and cut to the art's pixel grid by a seeded script. The script draws each layer (body, hair, armor, weapon and so on) against the same model, so the layers fit together in every frame. In the game the held weapons choose the set of clips, and the skill chooses the motion.

**Tech Stack:** Python 3.12, numpy, Pillow (`art/requirements.txt`); in the game as in [Plan 07](2026-12-24-07-classes.md).

**Spec:** `docs/design/weapon-motions.md`, with character-graphics.md (layers, clips, hit frames). The approved samples and their scripts: the project files' `art/units/volume-sample-v4/`.

**Order:** before Plan 08 (Yura, 2026-12-26). Plan 08 then draws its own items and enemies with this generator.

| # | Milestone | What Yura sees | Where |
|---|---|---|---|
| M1 | The people's art | pictures: every shipped item on both bodies in every set of motions | cloud, branch `character-redraw-art` |
| M2 | In the game | characters move by their weapon, skills have their own motions, dual wield strikes twice, the villagers in the same look | cloud, then Yura's PC |
| M3 | Enemies | the rats, the wolf and the bandits in the same look | cloud, then Yura's PC |

## Global Constraints

- `CLAUDE.md`, `docs/process.md` and `docs/architecture/art-pipeline.md` hold.
- Content keys, item names and sheet names of shipped items never change.
- Every frame of a layer has the same pose as the body's frame of that name; a layer never decides a pose.
- Sheets are stored at one pixel for each art pixel, 64 pixels per unit. Today's are the same art written twice as big, so nothing is lost and a frame takes a quarter of the memory. Yura agreed (2026-12-26).
- Frames are trimmed and frames that repeat are stored once; the manifest holds each frame's rectangle and pivot.
- The speed ceilings stay (`docs/process.md`, "Test runs"), measured with 50 geared characters on the screen.

## Review Focus

1. A character changes its weapon in the middle of a swing. The figure stays whole, no layer plays another set's frames. → M2.
2. An item without art for a set (a new or broken look). The figure still moves and the game logs it once. → M2.
3. Thick armor with a shield, a cloak and a big weapon together, in every frame. No hand, blade or strap shows through or floats. → M1 Task 3.
4. A character killed or raised in any stance. It falls and gets up without a jump, with its gear. → M1 Task 2, M2.
5. The first of the two dual blows kills the target. The second goes into the air, as Double strike's does. → M2.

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

## M2 — in the game

Branch `characters-in-game`, which holds M1's art. Task 1 is drawn in the cloud, the rest is built on Yura's PC. Until M3 the bandits and the beasts keep their old sheets.

How it fits together: a character's body has one `BodyLook` for each weapon set, and an item one `GearClips` for each set. The hands choose the set once, when the look is chosen; from there a view holds the `BodyLook` of its set as it does today, so the animator and the corpses need to know nothing of sets.

### Task 1: the villagers' clothes on the new skeleton

The villagers are drawn on the characters' bodies, so they can't wait for M3.

**Reviewers:** architecture. **Read:** design weapon-motions.md, character-graphics.md; architecture art-pipeline.md.

**Produces:** in `art/units/villagers.py` the eight pieces of `villager.py` under their names (`villager_cap`, `villager_headscarf`, `villager_straw_hat`, `villager_shirt_apron`, `villager_smith_apron`, `villager_tunic_long`, `villager_tunic_short`, `villager_trousers_shoes`), written with the people's sheets into `Art/People/` and `people.manifest.json`; each sheet has the set `one_handed` with `idle` and `walk` only.

- [ ] Tests: each piece has those two clips and no other; what a villager's tint colors stays undyed (its brightest tone's channels lie within 16 of each other), leather and straw keep their colors; no leg shows bare with `villager_trousers_shoes` on, in every frame.
- [ ] Draw them; a picture of all ten shipped villagers, standing and walking, beside today's, for Yura.

### Task 2: the sheets imported, the set chosen by the hands

**Reviewers:** architecture, design, performance, ui. **Read:** design weapon-motions.md, character-graphics.md; guidelines structure, content, views-and-maps, testing; architecture art-pipeline.md, presentation-units-and-world.md.

**Produces:**

- `WeaponSet` in `ContentAssets`: `OneHanded = 0`, `Dual = 10`, `TwoHanded = 20`, `Spear = 30`, `SpearShield = 40`, `Bow = 50`, `Staff = 60`, never renumbered.
- `SwingClip { SwingMotion Motion; SpriteClip Clip; int[] HitFrames; }`. `BodyLook.Swings` and `GearClips.Swings` (lists of it; gear leaves the hit frames empty) replace `Attack`, `Shoot`, `Cast` and their hit frames; the enemies', the classes' and the fallback's looks are moved over. `Strike` is the attack of whatever is held, a shot for a bow, so `SwingMotion.Shoot` goes and the skills that named it strike.
- All values of Task 4 and `Ready` of Task 3 are declared here, so that the import fills them; until those tasks nothing plays them, and a clip with two hit frames plays to its first one and then its last frame.
- `BodyLook.Frame`, a `Rect` in world units from the feet: what a click hits and what the health bar, a sign over the head, the hit effects and tall grass measure the body by. Empty: the first idle frame's bounds. The people's is today's frame.
- `AppearanceAsset.MaleBody` and `FemaleBody` hold a `BodyLook` for each set, an item's `Worn`, `OffHand` and `Over` and a hairstyle's or beard's look a `GearClips` for each set.
- `HeldSet` tells a character's set from its hands' `WeaponType` (`ItemAsset.Weapon`, through `ContentAssetIndex`): a bow `Bow`; a two-handed staff `Staff`; a two-handed sword or axe `TwoHanded`; a spear `Spear`, beside a shield `SpearShield`; a one-handed weapon in each hand `Dual`; everything else `OneHanded`.
- `UnitClip`: `Idle`, `Walk`, `Swing`, `Die`; the view keeps the motion it plays, which is `Strike` when the asked one is missing.

- [ ] Tests: `HeldSet` for each row of the design's table, empty hands and a lone off hand; a body without the held set stands in `OneHanded` with all its gear, an item without it is alone not drawn, each logged once; a look with a single `BodyLook` (a class's, the fallback) counts as `OneHanded`; the weapon changed in the middle of a swing: every layer shows the new set at the clip's same moment, or its strike.
- [ ] Tests: a villager's piece needs only `OneHanded`'s idle and walk, in `UnitLayers` and in the bake (`ContentAssetConverter.CheckOutfit`), and a broken one is still refused; a portrait shows the new set's idle after a weapon change; every shipped skill's `Motion` is a defined value; in each look the hit frames rise and lie inside their clip, no motion is there twice and `Strike` is there; every sprite's rectangle, pivot and pixels per unit equal the manifest's, and every look's frames are the manifest's.
- [ ] `Art/People/` joins `UnitsAtlas`. Old and new sheets together may need a second page until Task 6.
- [ ] Import with a throwaway batchmode script that builds every look from `frames` (art-pipeline.md, Import).
- [ ] What reads a sprite's own size: the outline is as wide on a person as on a rat, whose sheet has twice the pixels, and as wide as today (`TargetOutlineWidth` counts the map's art pixels, `ArtPixelsPerUnit`); a portrait (`CharacterPortrait.Fit`, the inventory, the tavern's editor and its rows' head crop) keeps its size on the canvas; a recoil still settles on whole art pixels, wading still fits the feet.
- [ ] Character graphics says what is built: the clip set, looks by set, the click area, the leading hand on the far side, and 64 pixels per unit in place of the sentence about twice the detail (Yura's yes, 2026-12-26). The off hand is drawn on a fallen body, falling with its hand (Yura's yes, 2026-12-26): `HideOffHand` goes.

### Task 3: the fight stance

**Reviewers:** architecture, design. **Read:** design weapon-motions.md, character-graphics.md; guidelines testing; architecture presentation-units-and-world.md.

**Produces:** `BodyLook.Ready` and `GearClips.Ready` (may be empty: idle), `UnitClip.Ready`, `PresentationConfig.ReadySeconds` = 4 (an archer's three seconds between shots fit in).

- [ ] Tests: a character that stands within `ReadySeconds` of its last swing's impact stands ready, later idle; it walks and comes back to the stance in that time; a cancelled swing counts from its cancel; a swing without a clip (a potion, a scroll, a stance) neither starts nor ends it; a stun or a push that breaks a swing off freezes the stance's first frame, not idle's; a view just taken, a portrait, a villager and an enemy stand idle.

### Task 4: a motion for each skill

**Reviewers:** architecture, design. **Read:** design weapon-motions.md, character-graphics.md, combat.md (Several hits in one use); guidelines content, testing.

**Produces:** `SwingMotion`: `Strike = 0`, `Cast = 20`, `Sweep = 30` (Cleave), `Spin = 40` (Blade storm), `Heavy = 50` (Crushing blow, key `whirlwind`, and Charge's blow), `Double = 60` (Double strike), `PowerShot = 70` (Power shot), `Shout = 80` (Battle cry, Taunt, Second wind, Hunter's zeal). The other shots keep the bow's strike. `Swing.HitIndex` (0 for a use's first hit) tells the animator which blow it draws. Between two drawn hits the frames share the time evenly, without `HitHoldSeconds`; so the two-handed Double strike runs faster than drawn, to fit 0.3 s (Yura's yes, 2026-12-26).

- [ ] Tests: every shipped skill that a set can use has its motion's clip in that set, else it strikes; the second hit's frame shows at the second impact at any attack speed; a view first seen between the hits, or after a frame of several ticks, draws the right blow; more hits than hit frames (an upgraded Blade storm) wind up to the last one again as today; a use whose first hit reached nobody shows that hit frame and then the clip's last frame, not the second blow.
- [ ] Tests: one whose first hit killed plays the second into the air; `Cast` and `Shout` leave no weapon's trail, a strike in their place does.

### Task 5: dual wield

**Reviewers:** architecture, design, performance. **Read:** design weapon-motions.md (Dual wield), combat.md; guidelines systems, items, requests, content, testing.

**Produces:** `DualWieldWeaponPercent` = 60 (`StatRules`) and `DualWieldHitIntervalTicks` = 3 (`CombatRules`), both set on `SimConfigAuthoring`; `Swing.IsDual`, fixed at the start, from which come the second hit and its interval; a share on `HitOrigin` that only the damage formula reads, so that an effect counts from the whole attack. `SimStateHasher` hashes what `Swing` gains.

- [ ] Tests, the weapons' part: attack 3 and 3 give 3 (3.6 rounded down once), not 1 + 1; enhancement counts inside it; magic attack too; other stats of a weapon stay whole; one weapon in either hand, or one with a shield, stays whole; the second one taken off restores the first.
- [ ] Tests, the two blows: a basic attack that is a blow, with a weapon in each hand, lands twice, `DualWieldHitIntervalTicks` apart, shortened by attack speed; attack 11 against defense 3 deals 6 − 2 and 5 − 1; each blow rolls its spread, crit and effect chance; at least `MinDamage` each; a target killed by the first blow takes no second, and neither does one that left.
- [ ] Tests: a weapon taken off between the blows changes neither their number nor the halves, only the attack they count from (combat.md: the stats at the impact); a skill, a shot and an enemy's attack are as before; a move order, a stun and a push break off the second blow, an attack order waits for it, and so do autobattle's potions and skills; a save made between the blows loads without the second.
- [ ] The stats window shows the attack that results.

### Task 6: speed, pictures, the old art out

**Reviewers:** architecture, performance. **Read:** guidelines performance-tests, testing; architecture art-pipeline.md.

- [ ] The old people's and villagers' sheets, `units_art.py` and what only it uses are removed (what `bandit.py` and `bandit_archer.py` import stays until M3); `UnitsAtlas` packs what is left on one page, of 4096 pixels if 2048 are too few.
- [ ] The rendered crowd tests against `main`, the full suites and the screenshot tour ("Test runs"); pictures of the tour and a moving one of each set for Yura.
- [ ] The design docs say what is built.

## M3 — enemies (outline)

1. The bandit and the bandit archer, on the people's sets.
2. The rat, the rat king, the wolf.
3. In the game; the old scripts removed.
