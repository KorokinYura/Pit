# Roadmap

Which plan builds what, in order. The rules themselves are in `docs/design/`; this file only says where they get built. It holds only what is open: the state table, the next work, the tech debt and the later ideas; what the done plans built is in their files and in `roadmap-history.md`.

Process (see `docs/process.md`): plans are executed in milestones of 3–6 tasks, one PR each; every task by a fresh implementer agent and reviewed by the specialist reviewer agents that the review table in `docs/process.md` names; once per plan an independent review of what changed on `main` since the last such review (Yura, 2026-12-19). Each step uses the superpowers and Unity skills that fit it, with Pit's overrides of their defaults (see the Skills section of `CLAUDE.md` and the overrides in `docs/process.md`).

| Plan | State |
|---|---|
| 01 — Unity DOTS foundation and core simulation | done (PRs #3, #4, #5) |
| 02 — items and economy | done (PRs #6, #7) |
| 03 — playable slice | done (`2026-12-03-03-playable-slice.md`; PRs #10, #11, #15) |
| 04 — presentation | done (`2026-12-07-04-presentation.md`; PRs #21, #22, #23); its whole-`main` review was skipped (Yura, 2026-12-08) |
| Large maps and spawn zones | done (`2026-12-08-large-maps-and-spawn-zones.md`; PRs #25, #26) |
| Field art pass | done (`2026-12-08-field-art-pass.md`; PR #27) |
| Main review fixes (after Large maps and Field art) | done (`2026-12-08-main-review-fixes.md`; PR #28) |
| Death and the new look | done (`2026-12-08-death-and-new-look.md`; PRs #31, #32, #33) |
| Main review fixes (after Death and the new look) | done (`2026-12-09-main-review-fixes.md`; PR #34) |
| 05 — UI and hub | done (`2026-12-09-05-ui-and-hub.md`; PRs #36 to #45 and #49 to #53); open questions: design README section 6 |
| Stash cap | done (`2026-12-18-stash-cap.md`; PR #54) |
| Main review fixes (after Plan 05) | done (`2026-12-19-main-review-fixes.md`; PR #55) |
| Agent tooling | done (`2026-12-19-agent-tooling.md`; PRs #58 and #57, the CI) |
| **06 — combat mechanics** | **done** (2026-12-24): plan approved (`2026-12-20-06-combat-mechanics.md`, PR #61; 8 milestones); M1 done (PR #62); M2 done (weapon and armor types, magic attack and defense, armor sets; PR #63); M3 done (skill levels, exclusive buffs; PR #66); M4 done (mana, regeneration, toggles; PR #68); M5 done (projectiles, bows, the archer, the bandit archer; PR #75); M6 done (area, cone, burst and several-hit skills, skill upgrades, the basic attack setting, the elemental mage, aiming with the mouse; PR #76); M7 done (taunt, resurrection as a skill and a scroll, the healer; PR #82); M8 done (stun, resistance, knockback, the charge; PR #91) |
| Visual pass | **done** (2026-12-23): plan approved (`2026-12-21-visual-pass.md`; 3 milestones: a readable field, hits, map edges, PR #65); M1 done (unit shadows, worn ground, health bars and loot names on Alt, loot icons, the helmet setting; PR #69); M2 done (flashes and recoil, weapon trails, blood, dust, a heal's light, a cloud on a poison tick, the screen shake setting; PR #72); M3 done (the forest past the field and the village, their uneven borders, the darkness, the cellar's walls and floor, the camera kept over the map; PR #74); ran beside 06 in a second clone |
| Living world | **done** (2026-12-24): plan approved (`2026-12-22-living-world.md`, PR #71; 3 milestones: wind, meadow grass, water); M1 merged (PR #77: plants that sway in travelling gusts, short tufts of grass on the flat ground, a stronger wind that comes by itself or by a setting in the test tab Weather; the brawl at 1920×1080 is under its ceiling, `measurements.md`); M2 done (PR #84: eight meadows of knee-high and waist-high grass on the field, a meadow and a wheat field in the village, pressed by whoever walks or lies in them and by loot, with paths, aimed shapes and loot seen in it; 0.2 to 0.4 ms in the brawl); M3 done (PR #94: water that ripples and foams, two ponds and a stream with a bridge and two fords on the field, a pond with a jetty in the village; deep water stops feet, not shots; far water is walked up to; enemies come round it; rings and splashes when wading); ran beside 06 in the visual pass's second clone. Next: one general rule for a target that is gone round to, for enemies and autobattle (Tech debt from the Living world M3, below) |
| Chase memory | **in progress** (2026-12-25; `2026-12-24-chase-memory.md`, PR #102): an enemy, or a character on autobattle, keeps its target while it goes round something, for as long as the way there is. One general rule in place of the one for water |
| The body a press would raise | **done** (2026-12-23, PR #86): a yellow outline, and the skill pressed before the body is picked (`2026-12-23-raise-body-highlight.md`, one task after Plan 06 M7): a resurrection or its scroll is pressed first and aimed; the dead member under the cursor that it reaches, picked by its lying figure, is then outlined with its name, and a click raises that one or nobody |
| Aiming at enemies and allies | **done** (2026-12-23, PR #88): a skill used by hand on one enemy, and the heal, is pressed first, then the target under the cursor is outlined and clicked; the same slot pressed again does nothing, and the game never picks for the player (`2026-12-23-target-aiming.md`, after the body a click would raise) |
| Walking up to a skill's target | **done** (2026-12-23, PR #89): a skill used by hand on a target out of its reach makes the character walk up and use it there, any new order cancels it; the target under the cursor is outlined and clicked near or far; a heal and a raising also take a member's entry on the group panel; an area aimed at a point past the reach is walked up to as well, round an obstacle too (`2026-12-23-skill-walk-to-target.md`, 6 of 6 tasks) |
| Main review fixes (after Plan 06) | done (`2026-12-24-main-review-fixes.md`; PR #95) |
| 07 — classes | **in progress** (`2026-12-24-07-classes.md`; 4 milestones: ranged, magic, support, melee): M1 done (PR #97: the archer's full set, the arcane archer, bleeding, damage over time from the attack, the motions of shooting and casting); next M2 (magic), detailed with Yura before it starts |
| 08 — items and crafting | after 07; plan not written yet |
| 09 — the start of the game and the world | after 08; plan not written yet |
| Drawing speed | **done** (2026-12-24), beside 06 and the living world, in a third clone: `2026-12-24-drawing-speed.md`, 3 milestones: M1 done (the built game measured, no hitch at the first hits; PR #93); M3 done (fewer path searches, Task 7; PR #96); M2 done (a probe of what glow, particles, weather and night would cost: all of it together fits; PR #99); the merged unit layers, the ground and the atlas postponed (Tech debt below; Yura, 2026-12-24) |
| Second layer | later |
| Final version (Yura's ideas of 2026-12-07) | ideas, not planned yet |

What each done plan built: its plan file, its PRs and `roadmap-history.md` (the old state table and the done plans' sections, kept verbatim).

## Content for several hours of play (Plans 06 to 09; Yura, 2026-12-19 and 2026-12-20)

**[Yura, 2026-12-19]** The next work is content, enough for several hours of dense play, before any full balance pass: 5 to 10 playable classes, several locations of different difficulty, a main quest chain that leads the player through the game, and many new weapons and armor with their crafting or other sources. A full balance pass waits until that content is in.

**[Yura, 2026-12-20]** The rules decided for it are in `docs/design/` as planned (characters, planned classes; skills; combat, bows; items; quests, the main chain; world, opening locations; new game and tutorial). The work is built **by layers**, mechanics before the classes that use them (Yura chose it as better for the code), as four plans in this order. Each is only an outline here: before a plan is written, and again before each of its milestones is detailed, Yura is asked about its details, since much may change (Yura, 2026-12-20). The milestones below are a first cut, one line each, and change when the plan is written. Level gates and the experience curve are not tuned in these plans (Yura, 2026-12-20: balanced much later).

Every new mechanic of Plan 06 ships with at least one skill or item that uses it, so it can be tried in play and not only in tests: on first versions of the planned classes (hired in the tavern, reworked in place by Plan 07), or added to what already exists (the warrior, the current enemies and items) until the classes of Plan 07 replace them (Yura, 2026-12-20).

### Plan 06 — combat mechanics

Written on 2026-12-20: `2026-12-20-06-combat-mechanics.md` (Yura's answers in its Decisions). Milestones: M1 preparation (split `CharacterDecisionSystem` and `SaveLoader`, one skill usability check; done, PR #62); M2 weapon and armor types, magic attack and magic defense, armor sets (done, 2026-12-21, PR #63); M3 skill levels and exclusive buffs (done, 2026-12-22); M4 mana, regeneration and toggles (done, 2026-12-22); M5 projectiles and bows (done, 2026-12-23); M6 area and multi-hit attacks, skill upgrades, the basic attack setting, the elemental mage and aiming with the mouse (done, 2026-12-23); M7 taunt, resurrection and the healer (done, 2026-12-23); M8 stun, resistance, knockback and charge (done, 2026-12-24, PR #91). Block, parry and counter go to the tank in Plan 07 or later; damage types, accuracy and dodge, life steal stay later.

### Plan 07 — classes

Written on 2026-12-24: `2026-12-24-07-classes.md` (Yura's answers in its Decisions; the classes in `docs/design/classes.md`). Milestones, each detailed with Yura before it starts (M2 to M4 are outlines with a "To ask" list):

1. M1 ranged: the archer, the arcane archer, damage over time from the attack, the shooting and casting motions (done, 2026-12-24, PR #97).
2. M2 magic: the elemental mage (with ice spikes), the shaman.
3. M3 support: the healer, the Runekeeper (the buffer).
4. M4 melee: the warrior by weapon, the Guardian (the tank), block, parry and counter.

The shared skill book rule (one book teaches skills of several classes) shows here: the Rare spellbook teaches the warrior's Crushing blow (Whirlwind) and the mage's Ice spikes.

### Plan 08 — items and crafting

1. Gear by type and rank: weapons of every class's types and robe, light and heavy armor across the ranks, with their looks.
2. Recipe unlocks: the forge's basic recipes; the others bought from the trader, given by quests or dropped.
3. Sources by theme: ore, coal and the other resources dropped by the enemies they fit; the current dead ends closed (coal and iron ore, `treated_leather`, `great_axe`).

To decide there: a small resistance does nothing to the shipped poison (its few hits round back up; design: combat, Resistance), which matters once gear gives the stat.

### Plan 09 — the start of the game and the world

1. The start: a new game in the allied camp with a palisade in the starting location, the camp NPC's monologue and the first main quest, the hub closed until the tutorial opens it.
2. The main chain: level-gated main quests with valuable rewards, opening locations as their rewards. To ask: whose level a gate checks, which tutorial quests belong to the main chain, how side quests are taken (the board, or something in the location).
3. New locations, one or two per milestone: each with its own look, enemies with their own loot tables, drops by theme and side quests (one-time and repeatable).
4. A check that the content holds several hours of play.

Kept from the older lists and not yet placed in a plan: monster tiers (design: combat).

**After the content (not a task of the content plan):** the balance pass below.

- Balance pass, measured with the headless balance report (`tools/run-balance-report.ps1`). Yura (2026-12-06): not critical now, tuned over time. The first report (Plan 03) shows levelling far too fast (a solo warrior goes from level 1 to 14 in 2 hours in the field, about 23k experience per hour: the `XpBase` curve is too flat for rats giving 20 experience on a 10 s respawn), a hire paid from about 25 minutes of gold (about 5 minutes with the loot sold), gear and level changing the results by only about 5% because respawn timers cap the kills, and 6–11 deaths per hour.
- For the balance pass (Plan 07 M1): with a physical bow the arcane archer's Arcane arrow is weaker than the archer's Power shot, and a hybrid's hit pays both defenses.

## Tech debt

Found by reviews and deferred, grouped by the review that found it; each is best done when the code around it changes.

### From the state table (moved here on 2026-12-19)

- **Map tile atlas:** postponed (Yura, 2026-12-24; asked by Yura, 2026-12-08). It was Task 5 of `2026-12-24-drawing-speed.md`, together with the two entries below. Why it waits: the built game's brawl already meets the 12 ms aim (tick frames 7.45 and 7.35 ms on average, p99 11.89 and 11.23; `measurements.md`, the drawing worst case), and the main thread limits the frame, of whose work drawing is only a part. Its own small task: one sprite atlas for the `Chunk`-mode map tilemaps (ground, blend layers), to win back the draw calls the field art pass added (376 → 568 in `BigFieldTests`, 1304 → 1624 in `WallDenseFieldTests`). It may also help the group panel's fight at `MaxZoom`, where none of `GroupPanelFieldTests`' five sets has a ceiling (Yura, 2026-12-23: the case measures at `DefaultZoom`): every window open took about 16.8 ms per tick frame on average, over `FrameCeilingMs` (16.67 ms), and every path drawn about 16.3 ms. **Not the plants:** `Plant.shader` doesn't know a sprite's edges (`SortedSpriteMaterial`), so a swaying plant from an atlas would show its neighbours. Plants join only if the shader learns the sprite's rectangle, a step of its own with its own measurement. Boulders, fences and other props that never sway share the plants' shader and are looked at in the same step. The entry into the field stays under `EntryCeilingMs`. As for any drawing change, the picture is compared pixel by pixel and the speed by the drawing speed plan's Global constraints, with the brawl's walk orders given by tick first ("Walk orders by tick" below).
- **Fewer ground tiles drawn twice:** postponed with the map tile atlas above (Yura, 2026-12-24; Yura's idea, 2026-12-23), its own small task, best together with it; it changes the ground, as the living world's water (its M3) does: `GroundBlend` draws every cell of a blending ground tile twice, its `Under` and the blend tiles over it, though only a patch's rim needs that. Why it matters: about 1,700 more blend tiles under the meadows cost the brawl 0.9 to 1.2 ms (Living world M2, 2026-12-23; about 0.5 ms of it the graphics driver making a new resource every frame, probably past some size of the tilemaps' vertices). Two ways, to be measured against each other first: (a) inside a patch, where all eight cells around are the same, draw one tile of its own on `Ground` and no blend: on the field about 5,000 of its 22,600 blend tiles go, and each of the five kinds needs one new sprite, since the plain tile's texture doesn't join the full blend's (compared pixel by pixel; the new sprites are drawn by the art flow); (b) the whole ground as one static mesh per kind, as `TuftMesh` does for the short tufts, in blocks of cells, so that what is off the screen is left out and a larger map costs no more to draw. The performance review of the living world's M3 Task 3 on the two (2026-12-24, estimates from a busy PC): reading, blending and writing the ground take about 36 ms of the entry into the field, nearly all of it `SetTiles`, 0.8 to 1 µs a tile (the read 2.5 to 3.1 ms, the write 13 to 17, the blend 20 to 24). (b), its blocks built in Burst jobs as the waters' meshes are, would save 25 to 30 ms of the entry and the brawl's 0.9 to 1.2 ms a frame; (a) only 4 to 5 ms. Baking the blend into the prefab would cost some 20 ms more of `Instantiate`, a gain of 15 at best. `Instantiate` itself takes 46 to 51 ms for the field's 55,040 cells: after (b) the Ground could leave the drawn instance too, up to about 35 ms more. It goes to the drawing speed plan once the living world's M3 is merged.
- **Rendered frames with areas on the screen:** postponed with the map tile atlas above (Yura, 2026-12-24) (found by the M6 milestone review of Plan 06, 2026-12-23): no rendered frame test draws an area skill's clip; add a printed variant of the brawl (`WallDenseFieldTests`) that raises `AreaHitEvent`s, together with the map tile atlas.
- **Humanoid crowd draw cost:** tech debt in presentation (found by the M3 milestone review of Death and the new look, 2026-12-09). Drawing the unit layers merged, Task 4 of `2026-12-24-drawing-speed.md`, is postponed (Yura, 2026-12-24): the built game's brawl already meets the 12 ms aim (the numbers: "Map tile atlas" above). The numbers below are the harness's, whose frames are about twice the built game's: the binding `FrameCeilingMs` case is the humanoid crowd with 50 of its units hitting each other (`WallDenseFieldTests.WallDenseMap_50Hitting_FrameUnderCeiling`, since visual pass M2): with the living world's M1 its tick-frame average is 1 to 4 % under the ceiling at 1920×1080 (16.00 to 16.43 ms, 2026-12-23), less than the spread between runs, so the next thing drawn in a fight may break it (it broke with the field's waters, 2026-12-24: red in most runs at 1920×1080, 15.82 to 18.22 ms, main without them 15.26 to 16.86; the table and what it comes from are in `measurements.md`; since then the case stands on a lighter screen without water, and the one by the pond has no ceiling [Yura, 2026-12-24]); on a busy PC the same day both `main` and Plan 06 M7 were over it (17.19 and 17.78 ms); by the field's border, where no ceiling holds it, it was over in the last whole-suite run (16.79 ms, and 16.83 before the wind; 15.81 to 16.11 in shorter runs; `measurements.md`). The crowd holds Yura's limit of characters with layers on one screen (2026-12-09; the test constant `MaxLayeredCharactersOnScreen`), bandits for the rest. Partly done in Plan 06 M5: the shadows and the health bars are drawn merged, 1872 draw calls instead of 2644 and about 0.9 ms less in the brawl at 1920×1080 (in the test harness, measured before the fix of 2026-12-23; the merging itself isn't measured in a player build), and since that fix they stay merged after left Alt and on pooled views too (`measurements.md`; `MergedDrawTests` holds it): 1876 draw calls against `main`'s 2630 in the brawl after another case, which pays for the wind. Cheaper steps first, from the visual pass M2 review (estimates, not measured): pooled effects hidden by the renderer's `enabled` instead of `SetActive` (up to 0.1 ms); no effects and numbers started outside the camera's view. Then: measure its vertices (printed since the M3 review fixes; see `measurements.md` for what they showed); draw the unit layers merged too, as the shadows are (offscreen, without walls, props and flashes, 1542 layers went from 1542 draws to 7, the picture the same; the field is estimated at about 707 layers, of which about 450 draws would go for certain, since a character's ten layers lie together; but every wall, prop or flashing unit between them cuts the run and an SRP batch with it, so the SetPass calls may rise by hundreds, and the merging itself costs processor time); baking a character's static gear into one sprite per look and clip, the step after that, falls away: each item must be able to glow alone (design: character graphics, Planned: glowing gear). For the merging: the layers get the property block that already merges the shadows and the bars (`UnitViewFactory`, `_merged`); the meadow strips between units cut the runs too, so only a measurement tells; `MergedDrawTests` gains the layers (draws counted for a crowd in gear, also after a flash, after left Alt and on pooled views, where a reused view must not be drawn one by one again; the picture compared). For the later glow: a value of its own in one renderer's block stops it from merging with its neighbours, so an item's glow travels in the renderer's shader user value, which costs an unmerged layer no draw call (the drawing speed plan's Task 6, 2026-12-24). What the merging gave when Task 6 counted it: 1781 → 1330 draw calls, but 41 → 134 SetPass calls, and glows of different colors take most of the gain back; so it must be timed, not only counted; the merging must not close the way for the glow

### Tech debt from the drawing speed plan

From M1 (2026-12-24, `2026-12-24-drawing-speed.md`): what its milestone review found and deferred, and a proposal that came from its numbers.

- **Walk orders by tick:** `WallDenseFieldTests` still gives its walk orders every 120 frames (`OrderFrames`), so faster frames bring more orders per tick and hide part of a drawing gain. The probe of Task 6 gave them by tick; its patch is in the project files (`visual-discussion/effects-probe/effects-probe.patch`). To do before the next change to drawing is measured (the map tile atlas, the merged unit layers); the older numbers don't compare after it.
- **What the effects need when they are built:** the cause of the long first frame of a night with lights, a light in a built scene, denser trail copies measured again (`measurements.md`, "What the planned effects cost").
- The brawl's "units flash" floor (`WallDenseFieldTests`, `BrawlFewestReacting`) takes the lowest count over all measured frames, so one stall of about 0.3 s turns it red (it happened in two runs on a busy PC). Leave out the frames with more than one tick, or print the worst frame's ticks.
- **[builder]** Proposed, Yura decides: move the rendered frame ceilings to the built game, since the harness's frames are about twice as long and its brawl is close to its ceiling (`measurements.md`, the drawing worst case). The cost: a build of a few minutes for each run, Yura's PC, every ceiling set anew, and no comparison with the older entries.
- **A ceiling on the p99 of the crowd with bows:** `WalledLocations_500Units_WithBows` could get one; today its p99 is only printed. It is now about 9.7 ms, in single runs 9.21 to 11.15 (2026-12-24, the harness, `measurements.md`).
- **Garbage at the field's entry** (found by the living world thread, 2026-12-24, in the harness): entering the field makes about 1.7 MB of garbage in one frame, 0.14 MB of it from the meadows, the map's instantiation and the ground's blend the most. A collection inside that frame costs up to 5.4 ms, and the entry test was over `EntryCeilingMs` in 3 of 48 plain entries. To do after the living world's water is merged: measure it in the built game first, then cut the largest.

- **A session's first visit to the field still shows one long frame:** the frame of the switch, before the fade darkens, takes about 61 ms the first time and 9 ms later (`measurements.md`, "The fade between two places"). Making the unit views at the start of the game saves only about 16 ms of it and costs 20 ms there, so it was not taken. To do: find what else `UnitViews.Sync` pays the first time (20 ms), or draw the new place's units only once the screen is black.

### Tech debt from the Living world M2 review

Found by the whole-PR review (2026-12-24), none of it wrong today:

- **The entry's margin:** the switch into the field keeps under `EntryCeilingMs` (150 ms) at the field's entry, but with the group in the meadow around (64, 84) at `MaxZoom` it takes 10 ms more than before the meadows, 147.6 ms on average and once 162.4 (2026-12-24, `measurements.md`), and no test enters there. The built game takes about half as long. M3 needs this margin for its ponds: plan it with a budget.
- **`VillageTests` hardly sees the village's grass:** its picture looks over (31, 28), the meadow and the wheat lie at or past the screen's edge. A stop over them, or a printed count of strips, would tell.
- **The grass's vertex stage asks for the press eight times a clump** (two ends for each of four corners), each time over the whole bin. Nothing to do while the graphics card has room; a dense pack in one meadow is the worst case.
- **A sped-up game leaves a longer trail in the grass,** since it rises in real time: at the debug panel's 8x, 250 walkers may pass the press buffer, which then drops the farthest stamps and sorts all of them at every step. It matters only if players ever get a speed button.
- **The graphics card hung once, and the cause is not proven:** on 2026-12-24 at 05:35:51 a run of the screenshot tour lost the card (D3D12 `887a0006`, nvlddmkm 153, LiveKernelEvent 141), after the pictures of `TallGrassWalk` and before the first one of `TauntedPack`. The same stops passed before and since. The one place in Pit's shaders where a wrong number could keep the card busy, the loop over a blade's stamps in `Plant.shader`, had no limit; it has one since, and the press buffer carries its own grid. If the card hangs again, that loop is not the cause: keep the log and Unity's `crash.dmp`, and note what else ran.

### Tech debt from the Living world M3 (water)

- **A named unit across deep water is walked to all the way round:** a use by hand on an enemy or a member of the group, an attack order and an archer's basic attack follow the path to the unit until the reach and the line allow it, though a step to the character's own shore may be enough. Only a use at a place picks a shore cell (`ManualOrders.TryFindStand`); a unit moves, so its cell would have to be picked again and again.
- **A character on autobattle has the loop that enemies had:** it sees an enemy across the water, sets out round it, loses it from its search distance halfway and turns back. Enemies remember such a target (`RoundWaterTarget`); characters don't. Since the field has its stream (living world M3 Task 4) it has a place: a rat zone by the entry comes within 1.4 cells of the water. At `DefaultSearchRadius` it holds for most pairs but not all. An estimate of 2026-12-24 (pairs sampled on the painted field, the rat standing, grid paths not smoothed): the rat drifts out of the distance on the way round in 167 of 1652 pairs for `zone_04` and 108 of 1015 for `zone_05`, up to 15.7 tiles off. At `MinSearchRadius` most pairs over the water lose it. Then the target is dropped, and a leader with nothing else to do stands. Planned for right after the living world's M3, on its own branch: one general rule for enemies and for characters on autobattle. A target held by the ordinary rules is remembered for as long as the way to it takes (the length of the way the unit walks, at its speed) and a small share more, whatever stands between them, walls or water. No fixed time and nothing about water stays in it: `RoundWaterTarget`, `WaterChaseTicks` and the use of `IsDeepWaterBetween` for them go. A player's order always wins. **[Yura, 2026-12-24]** for autobattle remembering its target and for not tying it to water; the rest **[builder]**.
- **A slowed enemy may give up halfway round:** `WaterChaseTicks` counts ticks, not the way, and is meant for the usual speed. Since Plan 07 has slows (hobbled, chilled) this can happen. It can wait: each new hit makes the attacker a target by the ordinary rules again, and across the water that starts the time anew, so only an enemy that is no longer hit may give up. The general rule of the entry above ends it, since it goes by the way and the unit's speed.
- **Two targets can keep an enemy turning back and forth for good:** its aggro range goes through walls and it takes the nearest it sees. A corridor between two rooms does it: one character behind the upper wall near the left end, whose room has its door at the right end, the other behind the lower wall near the right end, with the door at the left. On the way to either door the other character becomes the nearest, so the rat stands in the middle and reaches neither (193 changes of target in 200 ticks, before and after the chase memory, which is not asked while the ordinary rules hold somebody; `ChaseMemoryTests.TwoTargetsAcrossAWall_Printed`). Rare: in a rough grid model of the shipped field with four standing characters no enemy did it from any of 2100 random starts (2026-12-25; no crowd, no real physics). Proposed cure, small and the same for every obstacle: a unit that goes a long way round after a target it still sees (`ChasedTarget`) walks on to that one until a skill of it reaches somebody or it is taunted, instead of asking anew each tick who is nearest. Nearer by a share as the crow flies would not do: in that corridor either one becomes nearer by any share. The price: it walks past somebody nearer whom it can't reach yet. The nearest first is a rule of the design, so Yura decides.
- **An enemy whose way round is hardly longer than `DetourPercent` can go to and fro for good:** its target stands at the edge of its sight, the first step round leads out of it, and after that step the way is no longer long enough to be remembered. It turns home, sees the target again and sets out again. On the shipped field: a bandit at (13, 49) and its target at (7, 51), 30 % longer at the start and under 25 a step later, 1499 set-outs in 3000 ticks; 1 of 1800 sampled walkers that saw their target (2026-12-25, `ShippedChaseTests.Field_ManyWaysRound_Report`). It ends when the target moves. A lower share only shifts the edge: some way is always just above it.

- **What drawing the water costs a fight:** the brawl by the field's far pond spends about 0.45 ms a frame more in the camera render than the same code on the field without water, with 26 more draw calls (1902 against 1876 at 1920×1080, 2026-12-24, two rounds, `measurements.md`), and its tick frames are over the 60 frames a second in most runs of the harness. Not known: how much of it is the water's own meshes and how much the reeds, the pads and the other ground under them. Measure that first, by hiding one after the other in one run; `WallDenseMap_50Hitting_ByThePond_Printed` shows whether a cure works. Where no water is on the screen the camera render is still about 0.2 ms longer than on main before the waters, with 3 more draw calls (quiet runs in turn, 2026-12-24): find that too. About 0.1 ms more goes to looking who stands in the shallows with none near the screen (`Standers`, `WaterSteps`).
- **The entry reads the field's Decor tilemap twice** (`TuftMesh`, `FlatDecor`): `Pit.FlatDecor.Draw` is about 1 ms of an entry of 140 (2026-12-24, `measurements.md`). Share the read only if the entry needs the room.

### Tech debt from the Plan 03 review

Found by the whole-`main` review of Plan 03 and deferred; each is small, best done when the code around it changes.

- Several mouse wheel notches in one frame make one zoom step (the design says one step per notch).
- `tools/run-editmode-tests.ps1` and `tools/run-balance-report.ps1` repeat about 40 lines.
- `ShouldYield` sorts where it needs no sort.
- `QuestProgressSystem` and `LootDropSystem` have no order between them.

### Tech debt from the 2026-12-08 main review

Found by the whole-`main` review after the Large maps plan (`2026-12-08-main-review-fixes.md`) and deferred.

- Off-screen view culling: every unit of the watched location gets a view, on screen or not.
- `EffectTickSystem` takes read-write access to every unit's buffers, not only those of units with active effects.
- `UnitSensor` builds a Temp list on every call.
- No stress case covers failed or partial path searches: a wall pocket, a wedged group, five or more unreachable enemies.
- More than `DroppedTarget.Capacity` unreachable enemies: capped at main's rate (F0 of the review fixes: at most one failed search per `RepathIntervalTicks` per character); a stress case is still needed.

### Tech debt from the 2026-12-09 main review

Found by the whole-`main` review after Death and the new look (`2026-12-09-main-review-fixes.md`) and deferred.

- Every unit view builds all its layer renderers, though enemies use one.
- The `Bodies` pool is not prewarmed.
- `HitNumbers` and `HitEffects` have the same list of active views, `ReleaseAt` and `ReleaseAll`, which one shared class can hold (visual pass M2 Task 3; their pools are filled at the game's start since `2026-12-24-drawing-speed.md`, Task 3).
- The first mass kill of a session costs one long frame, most of it in the presentation and the UI (`measurements.md`, the Kill enemies burst): measure `LootViews` in it, then consider prewarming its `ViewPool` (Plan 05 M5d review). `LootLabels` belongs to the same item: the first Alt over a field full of loot builds up to `LootLabelMax` texts in one frame (`LootLabels_500Items_SyncUnderCeiling` prints it, filtered to that test with the process's first use of TextMeshPro and its code's compilation included, which `HitPrewarm` now moves to the game's start; the numbers: `measurements.md`; Visual pass Task 4 review).
- `BigFieldTests` should place its own hero by the entry, so it does not depend on fixture order (the smoke test leaves the hero at its lone spot; putting it back raised `WallDenseFieldTests`' tick p99 about 4 ms, mechanism not found).
- `guidelines/locations-and-groups.md`'s body mechanism bullet and `measurements.md`'s superseded runs could move out to their own documents.

### Tech debt from the Plan 05 M5d review

Found by the milestone review of M5d (2026-12-18) and deferred.

- Structural changes one by one where a cached archetype would make one: `DeathSystem` makes each death event with `CreateEntity` and two `AddComponent`s (three changes a death), and `GroundItemFactory` adds four components to each drop's entity. Give both a cached archetype, as `ApplyDamageSystem` has for its events, when either is next touched, measured with `StressTests`.
- An autosave of a late game is a visible hitch: the whole save is built, serialized and written in one frame, and it grows with the roster and the stash (`measurements.md`, One save). The stash cap (2026-12-18) bounds the stash's part: an autosave with a full stash of plain stacks (no enhanced items, so not an upper bound) measured 25.70 ms instead of about 240 ms with 10 000 slots; with a late game's roster it still took up to 87.73 ms. One option: build the records on the main thread, serialize and write them off it.

### Tech debt from the 2026-12-19 main review

Found by the whole-`main` review of 2026-12-19 (`2026-12-19-main-review-fixes.md` fixes the rest) and deferred.

- The groups window reads `GroupMember` directly at drop time: deliberate "still true now" checks, left as they are.
- The enhancement window's scroll row pool: its views are reused and the list is short.
- Content gaps (Yura, 2026-12-19: wait for more content): a source for `great_axe`, coal and iron ore (design README, section 6).
- `DismantlePage` fixes a line's crystals when the line is listed, so they go stale if the content changes while it is listed (an editor re-bake only).
- The quests and settings windows over the drawn field are not timed: the village sets time them over the hub view, the group panel's sets open neither.
- No stress crowd has quests taken, so `QuestProgressSystem`'s work and its early-out are not loaded by the tick tests.
- `VillageTests`' other sets assert "the field kept fighting" by the living units of any side, so they pass with a dead hero: `HasLivingMember` would say it, with `GameScenes.RestoreHealth` before each set. `ScreenshotTour.HealWatchedGroup` can go through `RestoreHealth` too (Plan 07 M1).
- No test ties a real `SaveSession` load to the readers that wait for it (`RosterReader`, `BottomBarReader`): their tests finish `LoadStatus` by hand.

### Tech debt from the Agent tooling plan

Found during the plan (2026-12-19, `2026-12-19-agent-tooling.md`) and deferred.

- **`DEVELOPMENT_BUILD` is deprecated (UAC0009, 20 places):** it decides which builds contain the test tools. The rule is off in `Assets/Default.ruleset` until Yura picks the replacement; the asmdef constraints of `Pit.DevTools` and the PlayMode tests and `DevToolsSceneStripper` change with it. Best done before a Unity upgrade removes the symbol.
- 11 compiler nullability warnings (CS86xx), all in EditMode tests.
- Nine findings of `UNT` rules left at Info or off: UNT0039 in `CharacterRowView` (2), UNT0021 in `PointerTip`; in tests UNT0024 in `UnitAnimatorTests` (2), UNT0017 in `PresentationRig`, UNT0034 in `UiLoopTests`, UNT0042 in `GroupPanelViewTests`, UNT0044 in `ForgeViewTests`.
- `SlotGridTests` has no case for `Rewind` and `Forget` on a grid without a scroll.
- `StressTests.PropFade_250UnitsAmongWalls_UnderCeiling` went over its 0.5 ms ceiling in two runs on 2026-12-19 (0.591 and 0.507 ms, the second with a game running); 0.31–0.38 ms otherwise.

### Tech debt from the UI text fixes

Found by the reviews of the UI text fixes (2026-12-19) and deferred.

- One shared home for the pixel scale formula (screen pixels per world unit, from the camera's height and orthographic size): `CameraRig.Pan` and `ScreenPixels` each compute it.

### Tech debt from the 2026-12-24 main review

Found by the whole-`main` review of 2026-12-24 (`2026-12-24-main-review-fixes.md` fixes the rest) and deferred.

- **Later steps after the `Sim/Setup` move (proposed, not decided by Yura).** The move (Task 3 of the fixes plan) takes the pairs of `Pit.Sim` folders that use each other's types both ways from 47 to 34. Further: named phases in the tick instead of the 41 `UpdateAfter`/`UpdateBefore` attributes between features, with `ContentId` moved to `Core` (about 23 pairs would stay, counted on 0952834d): it risks the tick order, and `ContentId` is used in about 385 files. Worth it when the chain of command systems gets in the way of adding commands. The pairs left after that mostly come from the game itself (`UnitFactory` and `CharacterFactory` build a unit from many features, `Content` describes them all, combat, skills and effects work together): the proposal is to leave them and keep `Pit.Sim` one assembly.
- **`HitNumbers` has no limit of shown numbers:** `HitNumbers.Show` always takes a view, while `HitEffects` beside it stops at `HitEffectMax`, so past the prewarmed `HitNumberPrewarm` numbers are instantiated in mid-fight. Which numbers go is to be decided with Yura. Take it with the variant of the brawl with area skills' clips (`2026-12-24-drawing-speed.md`, Task 5).
- **The small stress cases share `ViewSyncCeilingMs` and `TickCeilingMs`** (`StressTests`: `ProjectileViews_100Flying`, `AimShape_ShotWhileWalking`, `HitEffects_50Fighting`, the charges' and force waves' crowds), 7 to 32 times over what they measure, so a system could become many times slower unseen. Give each its own ceiling of about three times the measured value; new ceilings need Yura's OK.
- **Two tooltips on a tavern class row:** on a dimmed row the reason disappears when the pointer goes from the name to the rest of the row, since the row and its name each have a tooltip (found in Task 5 of the fixes; older than them). One tooltip on the row is enough.
- **A lost blow's attack pose:** a unit whose push is first drawn only after its lost blow was due keeps that blow's attack pose (Plan 06 M8's review). It needs a start tick on `Push` (`Sim/Movement/Push.cs`) that `UnitViews` reads. Best after the path search and water work, which hold those files.

## Later

- Release builds: add a release build profile with its own scene list (`overrideGlobalScenes`) that leaves out `DevTools.unity`; keep `DevToolsSceneStripper` as the safety net for builds started any other way. The build ships the interface font's license (`Assets/_Pit/Art/UI/Fonts/LICENSE.md`). Check that the first release build has no wrench, no Debug window and no test requests.

- Accuracy and dodge.
- A dead member's body behind a tree or a wall seen through it, as a living unit is: `PropFade` knows only living units, so a body to raise can lie hidden (an idea from the review of `2026-12-23-skill-walk-to-target.md`, not decided by Yura).
- A member's entry on the group panel shows that the aimed skill can be used on it (an idea from the same review, not decided by Yura).
- Ideas from Yura (2026-12-05), order not set:
  - Enemy spawning: a random spot around a zone cell instead of a point, packs of several enemies in one zone, patrols near the enemy's home cell (design: world).
  - Enemy temperament: aggressive, passive, social, and a leash range (design: combat).
  - Life steal, one stat (design: combat).
  - Gold only from humanoid enemies; beasts drop trophies that only sell to the shop. Trophies stack as high as the materials that stack highest (`MaxStack`, Yura 2026-12-14) and are cheap, a low `Price` (design: economy). The trophy item kind itself, the rat tail and the wolf tail, is built (Plan 05 M4d, Task 19f, Yura 2026-12-13); the wolf pelt stays a resource. What is left is the humanoid-only gold rule.
- Second layer: item sets, gem sockets, special items with their own upgrades, new equipment slots, other ways to raise the active character limit (design: items). Recipe unlocks moved to Plan 08, armor sets to Plan 06 (M2).

## Final version (Yura, 2026-12-07)

Ideas for the final version of the game, recorded as planned rules in `docs/design/`; plans and their order are not set yet.

- Death: bodies staying in the location are built (Death and the new look, M1); resurrection is built too (Plan 06 M7: the healer's skill and a scroll any class can use; design: characters).
- Large locations with spots of different difficulty, friendly NPCs that a character walks up to (dialog, quests), rare elite spawns (design: world, quests).
- Opening locations: few open at the start, more by quest rewards and found passages; sending a group through a passage; the world map and its send window (design: world, interface).
- Boss locations: boss keys (a new item kind from quests, crafting and drops), an instance per group per key, the run's end, auto re-entry (design: world, items).
- Freezing a combat location that has no group in it (design: world). Also a performance gain, so it may come earlier, once locations grow.
- A new game in the allied camp and the tutorial quest chain; a new craft objective (design: new-game-and-tutorial, quests).
- Skills: the mage's ice spikes (projectiles and the elemental mage are built, Plan 06 M5 and M6; only the launch from a buff is missing, Plan 07), the warrior's charge with a minimum and a maximum range (built, Plan 06 M8) (design: skills).
- Hub building upgrades, the tavern raising the active character limit (design: world, economy). This fills "other ways to raise the active character limit" of the second layer.
- Tracking: the group report, the bestiary, the loot filter and the full inventory icon (design: tracking, items).

## Wider game (Yura, 2026-12-08)

Ideas mostly taken from Stoneshard (generated dungeons and weather are Yura's own), recorded as planned rules in `docs/design/`; plans and their order are not set yet.

- Weapon skills: each weapon type has its own active and passive skills (design: skills). Who learns which was decided on 2026-12-20 (each class is bound to its weapon types); they come with Plans 06 and 07.
- More damage over time: burning (Plan 07; poison, bleeding, stun and knockback are built) (design: combat).
- Block, parry and counter (the counter a warrior passive, Yura 2026-12-08), new stats (design: combat). Goes well with accuracy and dodge.
- Backgrounds for new characters in the character editor (design: characters). Needs the editor (Plan 05).
- Alchemy and cooking: potions and meals from ingredients, herb zones on maps (design: items). Meals share an exclusive buff group (exclusive buffs built in Plan 06 M3).
- Settlements and reputation: contracts, a trader whose goods open with reputation (design: world). Needs the friendly NPCs of the final version.
- Generated dungeons: locations of their own, entered from the send window (Yura, 2026-12-08), next to the painted locations (design: world). Needs the boss locations' instances and the world map's send window.
- Weather and night, only the look (design: interface). Presentation only, so it can come at any time.
