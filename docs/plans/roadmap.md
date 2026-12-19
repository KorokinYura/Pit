# Roadmap

Which plan builds what, in order. The rules themselves are in `docs/design/`; this file only says where they get built. It replaces the "Roadmap" sections at the end of Plans 01 and 02 (kept there as history); the list of later plans is unchanged, apart from the playable slice inserted before them.

Process (see `docs/process.md`): plans are executed in milestones of 3–6 tasks, one PR each; every task by a fresh implementer agent and reviewed by the specialist reviewer agents that the review table in `docs/process.md` names; once per plan an independent review of the whole codebase on `main`. Each step uses the superpowers and Unity skills that fit it, with Pit's overrides of their defaults (see the Skills section of `CLAUDE.md` and the overrides in `docs/process.md`).

| Plan | State |
|---|---|
| 01 — Unity DOTS foundation and core simulation | done (plan PRs #3, #4; code PR #5) |
| 02 — items and economy | done (plan PR #6; code PR #7) |
| 03 — playable slice | done (`2026-12-03-03-playable-slice.md`; M1 PR #10, M2 PR #11, M3 PR #15) |
| 04 — presentation | done (`2026-12-07-04-presentation.md`, approved 2026-12-07; M1 "hits land on the swing" PR #21, M2 "painted maps" PR #22, M3 "characters" PR #23); the whole-`main` review after it was skipped (Yura, 2026-12-08) |
| Large maps and spawn zones | plan approved by Yura (2026-12-08, `2026-12-08-large-maps-and-spawn-zones.md`); done (M1 "fights that stay close" PR #25, M2 "the big field" PR #26) |
| Field art pass | done (PR #27): asked by Yura (2026-12-08, `2026-12-08-field-art-pass.md`); one milestone: the field redrawn in the reference style, dual-grid ground blends, see-through props over units, ground variety and fence variants |
| Main review fixes (after Large maps and Field art) | done (PR #28; `2026-12-08-main-review-fixes.md`, one milestone, Tasks 1–5 and 3b): the fixes of the whole-`main` review of 2026-12-08. Order: this fix PR first, then the death change (before Plan 05) |
| Map tile atlas | not planned yet, order not set (asked by Yura, 2026-12-08), its own small task: one sprite atlas for the `Chunk`-mode map tilemaps (ground, blend layers) and the props, to win back the draw calls the field art pass added (376 → 568 in `BigFieldTests`, 1304 → 1624 in `WallDenseFieldTests`) |
| Humanoid crowd draw cost | not planned yet, order not set (found by the M3 milestone review of Death and the new look, 2026-12-09), tech debt in presentation: the humanoid crowd (`WallDenseFieldTests.WallDenseMap_250Humanoids_FrameUnderCeiling`) is the binding `FrameCeilingMs` case. Since Yura's limit of characters with layers on one screen (2026-12-09; the test constant `MaxLayeredCharactersOnScreen`, the test spawns exactly that many, bandits for the rest) its tick-frame average keeps several times the run-to-run noise to spare (far more than with the ~120-character crowd; figures in `measurements.md`), so this follow-up is needed only if the character limit grows. Steps then: measure its vertices (printed since the M3 review fixes; see `measurements.md` for what they showed); try FullRect unit sheets with dynamic batching instead of the SRP Batcher for sprites; only if that does not win back about 2 ms, bake a character's static gear into one sprite per look and clip |
| Death and the new look | before Plan 05 (Yura, 2026-12-07); plan approved by Yura (2026-12-08, PR #29, `2026-12-08-death-and-new-look.md`); M1 "bodies stay" done (PR #31, with Task 5b: a wiped group lies in its location until Recall, Yura 2026-12-08); M2 "the new character look" done (PR #32: front-only drawing, appearance, the cloak slot and hood, the humanoid set in the new art); M3 "the enemies redrawn" done (PR #33: rat, rat king and wolf side-on, one fixed bandit look, the humanoid crowd measured); plan done; its whole-`main` review ran on 2026-12-09, fixed by "Main review fixes" |
| Main review fixes (after Death and the new look) | done (PR #34) (`2026-12-09-main-review-fixes.md`, one milestone, Tasks 1–5 and the milestone review fixes; Task 5 on `claude/project-thread-dqxzfe`, on top of the PR): the fixes of the whole-`main` review of 2026-12-09; the number of characters drawn at once stays Yura's limit `MaxLayeredCharactersOnScreen` (2026-12-09) |
| 05 — UI and hub | plan approved by Yura (2026-12-10, PR #35, `2026-12-09-05-ui-and-hub.md`); five milestones: M1 "the bottom bar" done (the window layer, hand use of slots, the bar with looping and the autobattle switch); M2 "groups" done (group names, reordering and moving members, the group panel, the groups window with the location list, selecting a character in the hub); M3 "character windows" done (PR #38: inventory, skills, stats and enhancement windows, the debug panel trimmed); M3b "Yura's notes on the character windows" done (PR #39; Tasks 14c to 14f, 2026-12-12: keys, short tooltip, gold on the group panel, a red padlock, handing items over in a location, group skills with a radius, reused window views; open with Yura: the windows' p99 ceilings, the 60 fps run on a quieter PC rerun on PR #39, a canvas per window); M3c "Yura's second notes on the windows" done (PR #40; Tasks 14g to 14l and the review fixes, 2026-12-12: a top bar, keys and content facts in tooltips, skills window tabs, Dual wield, crystals into the owner's bag); M4 "the village" done (Tasks 15 to 17 and the review fixes, 2026-12-13, PR #41: the hub drawn as a painted village, its five buildings with windows lit and named under the pointer, villagers and the player's characters walking between spots, a click on one's own walker selects it); M4b "the stash and the shop" done (Tasks 17b to 19 and the review fixes, 2026-12-13, PR #42: the stash window with sort, search, locks, drag and drop, Shift+click to a hub character's bag and its own enhancement window; the shop window with Buy by rank, Sell from the stash and Buyback); M4c "the shop with lists" done (Tasks 19a to 19c and the review fixes, 2026-12-13, PR #43: from Yura's notes on the shop, each tab a grid and a list, a right click lists, the list confirmed as one deal, all or nothing, a refused list kept, Reset); M4d "the shop's category filter" detailed (Tasks 19d, 19f and 19e, 2026-12-13, from Yura's notes on M4c: icon tabs by category over the shop's left grid on Buy and Sell; Yura 2026-12-13, 23:37: an Other tab for trophies, a new item kind, the rat tail and the wolf's new wolf tail, Task 19f; Yura 2026-12-14, 00:41: a search field on Buy too, decision 24); M4d done (Tasks 19d, 19f, 19e and the review fixes, 2026-12-14, PR #44: the trophy kind with the rat and wolf tails, a category filter and a search on Buy and Sell); M4e "the shop's long list" done (2026-12-14, PR #45, Tasks 19g and 19h, from Yura's answer of 2026-12-14, 02:12: Buy's and Sell's list up to `UiConfig.ShopListCapacity` lines, Buyback's up to `BuybackCapacity`, each with a scroll bar, the window a bit wider); M5 "the quest board and the forge" done (2026-12-17, PR #49, Tasks 20a, 20, 20b, 22, 22b, 22c and the review fixes: the quests window from the quest board, `J` or the group panel's Quests button, anywhere, with Taken, Available and Completed tabs and a mark while a quest is ready; the forge window with Craft and Dismantle, dismantling a list as one deal); the old M5 split in four: M5b "the tavern and the character editor" (Tasks 21a, 21, 21b, 21c, done on branch `plan05-m5b-tavern`, 2026-12-17, PR #50, with the milestone review fixes, and Task 21d, Yura's note of 2026-12-18: the tavern window with Hire (a class, a name with a die, body, hairstyle, beard, skin tone, Random look, the price or the free hires left) and Appearance (a hub character's hairstyle, beard and skin tone changed, free; the body is fixed at the hire), a new game opening it on Hire, the roll's odds and the name lists in content), M5b2 "men's and women's hairstyles" (Tasks 21e, 21f, done on branch `plan05-m5b2-hairstyles`, 2026-12-18, PR #51: each hairstyle one body's, six new ones, in content, the simulation's roll and checks, the save, the tavern's editor and the debug panel), M5c "the game settings, autosave and the save messages" (Tasks 23a, 23, 23b, 23c, 24, done on branch `plan05-m5c-settings-autosave`, 2026-12-18, PR #52: the settings window by categories, the dashed path line, autosave on a timer, the save messages), M5d "the debug panel on uGUI" (Tasks 25a, 25, 25b, 25c, done on branch `plan05-m5d-debug-panel`, 2026-12-18, PR #53: the Debug window behind a wrench beside the hub button and the `` ` `` key, in the editor and development builds only, with Quick start, the game speed, gold, Kill enemies, Heal group, the selected character's experience, items and bag, and the rejected commands); the whole-`main` review of 2026-12-19 is fixed by "Main review fixes (after Plan 05)" below; open questions: design README section 6 |
| Stash cap | done (`2026-12-18-stash-cap.md`, PR #54, asked by Yura, 2026-12-18; three tasks): the shared stash holds at most `StashCapacity` filled slots, the forge's Max counts its room, and the debug panel's Heal group takes a wholly fallen watched group |
| Main review fixes (after Plan 05) | done (PR #55, branch `main-review-fixes-2026-12-19`; `2026-12-19-main-review-fixes.md`, one milestone: Task 1 4d02e5c and e47fa0e, Task 2 4de2d1b, Task 3 46f0c43, Task 4 4a5852e, the milestone review fixes 9eacc41; Yura, 2026-12-19: every fix except game balance and content; the six proposed p99 ceilings approved and set): the frame budget of the windows layer, a roster read that skips tickless frames, open questions in the design README, small sim, managed, UI, test and docs fixes |
| Class and skill content | after the first playable hub, order with 05 open |
| Second layer | later |
| Final version (Yura's ideas of 2026-12-07) | ideas, not planned yet |

Process, docs and fix plans (not numbered gameplay plans): `2026-12-06-skills-in-process.md` (done, PR #13), `2026-12-06-docs-review-fixes.md` (done, PR #14), `2026-12-07-reviewer-agents.md` (done, PR #16), `2026-12-07-kill-credit-and-performance.md` (done, PR #18) and `2026-12-14-agent-docs-split.md` (done, PR #48: the guidelines split into a core and topic files, the main session's process moved to `docs/process.md`).

## Plan 03 — playable slice

One combat location drawn with placeholders, the camera on the selected character, click and arrow-key orders, autobattle, HP bars, visible loot, a debug panel in its own assembly (gold, experience, inventories, hire, send, recall), a stress test with many units against a tick time ceiling, and a headless balance report (gold and experience per hour by location and gear). It builds a first, final part of the presentation plan (the map drawn from content, pooled placeholder views with interpolation, the follow camera, world input), so Plan 04 extends that code instead of starting over.

Done in three milestones: M1 "the field comes alive" (PR #10), M2 "playable" (PR #11), M3 "measured" (stress tests and the headless balance report, PR #15). What it found but did not fix is listed under the plans below: the balance pass (Class and skill content), the debug panel's duplicated rules (Plan 05) and the tech debt from the whole-`main` review (under Plan 05).

## Plan 04 — presentation

Plan: `2026-12-07-04-presentation.md` (three milestones: hits land on the swing, painted maps, characters). It also gives "a living unit in this location" one definition (tech debt below). The group panel moved to Plan 05 (Yura, 2026-12-07).

- Done in M1 "hits land on the swing" (PR #21): hit timing (damage lands at the swing's or cast's impact; attack speed shortens the basic attack's swing and cooldown and physical skills' casts, the new cast speed stat shortens magic skills' casts; the skill field is `Kind` (`SkillKind`), content assets rewritten; design: combat, **[Yura, 2026-12-05]**), hit and heal events with damage and heal numbers (crits bigger; colors **[Yura, 2026-12-07]**) and the switches that turn them off (design: interface-and-graphics), and `LivingUnits` as the one definition of a living unit in a location.
- Done in M2 "painted maps" (PR #22): content assets in their own assembly with one catalog that the baker and presentation both read; each location's map is a painted prefab (isometric Tilemap with ground, wall and decor layers) that is the only source of its nav grid and is drawn as is (design: world-and-locations, **[Yura, 2026-12-07]**); a placeholder tile palette (floor and grass shades, road, wall, bush as decor, tree and fences as walls); tiles know their layer; the field is 34×34 with 12 rats.
- Done in M3 "characters" (PR #23): layered sprite views facing 4 diagonal directions (2 drawn, mirrored), idle and walk, an attack clip whose hit frame meets the impact, a die clip and a fading corpse; the six main equipment slots drawn from each character's equipment (looks on class, enemy and item assets; design: interface-and-graphics); placeholder sheets for every shipped class, enemy and main-slot item in one sprite atlas; a cloth armor, gloves and boots set in the general store (**[Yura, 2026-12-07]**); the view sync and a rendered wall-dense field measured. (The second class comes with the class and skill content plan.)

## Large maps and spawn zones (after Plan 04 M3)

Plan: `2026-12-08-large-maps-and-spawn-zones.md` (two milestones: M1 "fights that stay close" with damage spread, a per-character search distance, the group's leader and the group target modes (focus, defend, spread), picking by drawn size and bounded pathfinding; M2 "the big field" with painted spawn zones, wolves and bandits, the 200×200 field and its measurements). Decisions of 2026-12-08 are in the plan's header and in `docs/design/` (combat, world-and-locations).

Yura (2026-12-07): one plan right after Plan 04's M3 (so **[builder]** before the death change, which only has to come before Plan 05). His items:

- Damage spread: every hit's outgoing damage varies by ±`DamageSpreadPercent` (design: combat, hits and damage).
- A limited enemy search distance for characters on autobattle (design: combat, autobattle).
- Several spawn zones with different enemies on one map (design: world-and-locations, "Large maps with spawn zones").
- The map painted in the same plan: the field at about 200×200 cells with the zones.
- Picking a unit matches its drawn size: today only a small circle at the feet is pickable, for example on the rat king, drawn twice a rat's size. **[Yura, 2026-12-08]**

**[builder]** What a map that large needs besides: pathfinding that scales with it (no scratch memory for the whole grid on every search, a bounded search) and a stress test on a 200×200 map against the tick ceiling; the field's spawns, entry and invariant tests updated; possibly spawn spread and packs (design: world-and-locations, "Planned: spawn spread, packs and patrols"); a tile brush that mixes the grass shades (built in M2: `GrassMix`).

## Death and the new look (before Plan 05)

Yura (2026-12-07): built before Plan 05, so the UI is built once for the new rule. A dead character's body stays in the location until Rejoin, gets no experience and can't take hub actions (design: characters, "Death"). It changes `Fallen`, Rejoin, recall and wipe handling, and the save.

**[Yura, 2026-12-08]** A rejoined first member first walks to its group, and the next living member leads meanwhile (built in Death Task 3).

**[Yura, 2026-12-08]** Added to the same plan: every unit redrawn in the reference style (Stoneshard screenshots, style only): one drawn side, humanoids from the front and beasts side-on **[Yura, 2026-12-09]**, a bare male and a bare female body on one rig with hair, beard and skin tone per character (gear and hair drawn once), a drawn cloak slot and a hood as headgear, and the enemies redrawn (the rat, the rat king, the wolf and the bandit; only the `FallbackLook` stays a placeholder), measured with a screen crowded by geared characters and bandits (`measurements.md`). Patrols and packs stay later (a pack always helps its own). Plan: `2026-12-08-death-and-new-look.md`.

## Plan 05 — UI and hub

Plan: `2026-12-09-05-ui-and-hub.md`. Yura's decisions of 2026-12-09 (in the plan's header and `docs/design/`): a pixel-art interface and icons like Stoneshard's, built on **uGUI** (the debug panel moves to it too); movable character windows and global windows (these movable too since 2026-12-11); a bottom bar with the selected character's skills and items; the hub a village with buildings where villagers and the player's characters walk; no trainer (skills learned anywhere); enhancement from the inventory in its own window, also in a location. The items below are the roadmap's list; the plan places each in a task.

- Group panel (HP bars, "in combat" icon, click to watch), moved here from Plan 04 so it is built once on the window architecture (Yura, 2026-12-07). Done (Plan 05 M2).
- Window architecture (from Cradle) with VContainer, on uGUI (Yura, 2026-12-09); the hub as an isometric village with clickable buildings (Yura, 2026-12-09).
- Stash (sorting and search; since 2026-12-18 it holds at most `SimConfig.StashCapacity` stacks, `2026-12-18-stash-cap.md`), shop (grouped by rank, selling only from the stash, the buyback list), quest board (live progress per objective, claiming), tavern with the simple character editor (no first-hire tutorial: the new-game tutorial of the final version replaces it, Yura 2026-12-07), crafting window (uses `ItemCraftedEvent`; dismantling the stash's items moved to it, the forge, Yura 2026-12-12). The skill learning window and the per-character heal threshold and autobattle search distance: done, as the skills and stats windows (Plan 05 M3). The group window (reorder a group's members, the first leads; choose its autobattle target mode): done, as the group settings of the groups window below (Plan 05 M2).
- Skill bar with right-click looping, manual one-shot use of slots, item icons dimmed while none are left, the autobattle toggle.
- Drag & drop inventory, a right click equips or takes off (on a scroll: opens the enhancement window), a left click shows the item's card with the lock, the quick unload button (Plan 05 M3, Yura 2026-12-11). Done (Plan 05 M3), with the enhancement window.
- Pool the windows' views (Plan 05 M3 review): opening a window costs a 31 to 44 ms frame and is paid again on every reopen, since a closed window's view is destroyed (`measurements.md`). Done in Plan 05 Task 14f (Yura, 2026-12-12): a pool per window id, views prepared once and prewarmed, the reopening frames in `measurements.md`.
- A groups window (Yura, 2026-12-05; done, Plan 05 M2): the existing groups as tiles at the top with a "+" that opens a detailed create-group window; the characters without a group as a grid below; a click on a group opens its settings (likely the same window).
- **Done (Plan 05 Task 25b, M5d):** resolve the duplications the slice's debug panel left (Pit.DevTools): the rule for which character is selected is written again in the debug panel, the panel walks the content's `LocationOrder` itself in two places (`DebugSnapshotReader`, `QuickStart`), and several places look up "the first entity by `PersistentId`" with their own scans. The UI gets one shared read for each, used by the panel too. The Debug window that replaced the panel reads `Selection`, `SendableLocations`, `RosterReader` and `Rejections`; only Quick start's steps and its first starter class are its own.
- Create the `pit-ui-reviewer` agent (presentation and UI only read the world, VContainer, uGUI since Yura's choice of 2026-12-09) and add `ui` to the review table in `CLAUDE.md` (now in `docs/process.md`). Done (Plan 05 Task 1).
- Uses the command senders (`ISimCommandSender`, `IItemCommandSender`, `IShopCommandSender`, `ICraftCommandSender`, `ICharacterCommandSender`, `IQuestCommandSender`) and `ISaveService`.
- Saving: autosave on a timer only (Yura, 2026-12-18); the UI tells the player about a broken or partly loaded save and a failed save (the rename to `.broken` and the `.bak` backup are built, in `Save/`). Plan 05 M5c Done (Plan 05 Task 24): the timer, the tick guard and the save message.
- Moving a character between groups: the design promises it (characters and progression), but there was no command for it (Yura, 2026-12-06). Done (Plan 05 M2).
- UX question for right-click equip (Plan 03 review): a one-handed weapon equipped while a two-handed one is held goes into the empty off hand and unequips the two-handed one, leaving the main hand empty; the player probably expects it in the main hand. Done (Plan 05 M3): it goes into the main hand.

### Tech debt from the Plan 03 review

Found by the whole-`main` review of Plan 03 and deferred; each is small, best done when the code around it changes.

- Split `SaveLoader` (restorers for characters, stash, groups and quests over one load context) and `CharacterDecisionSystem`; both are large, split later.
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
- Neither is `HitNumbers`' pool: the first mass kill of a session costs one long frame, most of it in the presentation and the UI (`measurements.md`, the Kill enemies burst). Measure `HitNumbers` against `LootViews` in it, then consider prewarming their `ViewPool`s (Plan 05 M5d review).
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
- Content gaps (Yura, 2026-12-19: wait for more content): a source for `great_axe`, coal and iron ore, and Dual wield's level, gold and book needs (design README, section 6).
- `DismantlePage` fixes a line's crystals when the line is listed, so they go stale if the content changes while it is listed (an editor re-bake only).
- The quests and settings windows over the drawn field are not timed: the village sets time them over the hub view, the group panel's sets open neither.
- No stress crowd has quests taken, so `QuestProgressSystem`'s work and its early-out are not loaded by the tick tests.
- No test ties a real `SaveSession` load to the readers that wait for it (`RosterReader`, `BottomBarReader`): their tests finish `LoadStatus` by hand.

## Class and skill content

- The second class of the first version, with a learnable skill from the same book as the warrior's, so the shared-book rule shows in real content. Every new enemy gets its own loot table.
- Found in Plan 05 M1: whirlwind hits a single target; coal and iron ore have no source, so the long sword can't be crafted; treated leather can be made but no recipe takes it.
- Skill upgrades (passives that change one active skill): multi-hit and area attacks first.
- Damage types, enemy vulnerabilities and resistances, monster tiers (design: combat).
- Mana, mana and HP regeneration, toggle skills, exclusive buffs (design: skills).
- Bows: a weapon that overrides the basic attack (design: combat); arrows fly, damage on hit (Yura, 2026-12-07).
- Balance pass, measured with the headless balance report (`tools/run-balance-report.ps1`). Yura (2026-12-06): not critical now, tuned over time. The first report (Plan 03) shows levelling far too fast (a solo warrior goes from level 1 to 14 in 2 hours in the field, about 23k experience per hour: the `XpBase` curve is too flat for rats giving 20 experience on a 10 s respawn), a hire paid from about 25 minutes of gold (about 5 minutes with the loot sold), gear and level changing the results by only about 5% because respawn timers cap the kills, and 6–11 deaths per hour.

## Later

- Release builds: add a release build profile with its own scene list (`overrideGlobalScenes`) that leaves out `DevTools.unity`; keep `DevToolsSceneStripper` as the safety net for builds started any other way. The build ships the interface font's license (`Assets/_Pit/Art/UI/Fonts/LICENSE.md`). Check that the first release build has no wrench, no Debug window and no test requests.

- Accuracy and dodge.
- Ideas from Yura (2026-12-05), order not set:
  - Enemy spawning: a random spot around a zone cell instead of a point, packs of several enemies in one zone, patrols near the enemy's home cell (design: world).
  - Enemy temperament: aggressive, passive, social, and a leash range (design: combat).
  - Life steal, one stat (design: combat).
  - Gold only from humanoid enemies; beasts drop trophies that only sell to the shop. Trophies stack as high as the materials that stack highest (`MaxStack`, Yura 2026-12-14) and are cheap, a low `Price` (design: economy). The trophy item kind itself, the rat tail and the wolf tail, is built (Plan 05 M4d, Task 19f, Yura 2026-12-13); the wolf pelt stays a resource. What is left is the humanoid-only gold rule.
- Second layer: item sets, gem sockets, recipe unlocks, special items with their own upgrades, new equipment slots, other ways to raise the active character limit (design: items).

## Final version (Yura, 2026-12-07)

Ideas for the final version of the game, recorded as planned rules in `docs/design/`; plans and their order are not set yet.

- Death: bodies staying in the location are built (Death and the new look, M1); the resurrection skill for some classes comes later (design: characters).
- Large locations with spots of different difficulty, friendly NPCs that a character walks up to (dialog, quests), rare elite spawns (design: world, quests).
- Opening locations: few open at the start, more by quest rewards and found passages; sending a group through a passage; the world map and its send window (design: world, interface).
- Boss locations: boss keys (a new item kind from quests, crafting and drops), an instance per group per key, the run's end, auto re-entry (design: world, items).
- Freezing a combat location that has no group in it (design: world). Also a performance gain, so it may come earlier, once locations grow.
- A new game in the allied camp and the tutorial quest chain; a new craft objective (design: new-game-and-tutorial, quests).
- Skills: the mage's ice spikes (needs projectiles and a mage class), the warrior's charge with a minimum and a maximum range, a new skill field `MinRange` (design: skills).
- Hub building upgrades, the tavern raising the active character limit (design: world, economy). This fills "other ways to raise the active character limit" of the second layer.
- Path display setting: Off, the selected character or all (Yura, 2026-12-18; design: interface), a dashed line. Done (Plan 05 Task 23c). Small; Plan 05, since it needs the settings window (Plan 04 plan, 2026-12-07).
- Tracking: the group report, the bestiary, the loot filter and the full inventory icon (design: tracking, items).

## Wider game (Yura, 2026-12-08)

Ideas mostly taken from Stoneshard (generated dungeons and weather are Yura's own), recorded as planned rules in `docs/design/`; plans and their order are not set yet.

- Weapon skills: each weapon type has its own active and passive skills (design: skills). They wait until new classes are added, together with the question of who learns which (Yura, 2026-12-08).
- Control effects (stun, knockback) and more damage over time (bleeding, poison, burning) (design: combat).
- Block, parry and counter (the counter a warrior passive, Yura 2026-12-08), new stats (design: combat). Goes well with accuracy and dodge.
- Backgrounds for new characters in the character editor (design: characters). Needs the editor (Plan 05).
- Alchemy and cooking: potions and meals from ingredients, herb zones on maps (design: items). Needs exclusive buffs for meals.
- Settlements and reputation: contracts, a trader whose goods open with reputation (design: world). Needs the friendly NPCs of the final version.
- Generated dungeons: locations of their own, entered from the send window (Yura, 2026-12-08), next to the painted locations (design: world). Needs the boss locations' instances and the world map's send window.
- Weather and night, only the look (design: interface). Presentation only, so it can come at any time.
