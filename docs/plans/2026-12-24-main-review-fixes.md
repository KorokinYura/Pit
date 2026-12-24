# Main review fixes (after Plan 06 "combat mechanics"): implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md` and `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** done (2026-12-24, PR #95), from branch `main-review-fixes-2026-12-24`: Task 1 (099d0e2c), Task 2 (8fb451a1), Task 3 (86dc1dd6), Task 4 (8121acc3), Task 5 (dee4e5e7), Task 6 (5b7ef89b) and the whole-PR review's doc fixes (d47a1100, 2fb4fbd4). What it put off: `roadmap.md`, "Tech debt from the 2026-12-24 main review".

**Goal:** fix what the whole-`main` review of 2026-12-24 (main at c74d6e94) found: one wrong tooltip a player meets, small gaps in content checks, UI, docs and CI, and the `Pit.Sim` folder task the roadmap set for this review.

**Architecture:** no new mechanics; one rule change, Yura's answer to an open question of Plan 06 M8 (Task 6). `Pit.Sim/Core` stops importing features; the content checks of effects get their own builder; readers of open windows skip frames without a tick; docs catch up.

**Tech Stack:** as the project's (`Packages/manifest.json`); no new packages.

**Spec:** `docs/design/` and the review report `reviews/2026-12-24-main-review.md` in the project files.

**Milestone:** one, Tasks 1 to 6, one branch and one PR. Tasks 1 and 2 run in the cloud, Tasks 3 to 6 on Yura's PC through Remote Control.

## Global Constraints

- English only; numbers stay in content assets and the config (`CLAUDE.md` rule 13). No rule, content or balance changes beyond the words named below and Task 6's rule.
- Every existing test stays green; an edited one is listed with its reason in the task's report. `SimStateHasher` results stay the same.
- Test runs: `docs/process.md`, "Test runs" (affected tests on the PC, the full suite on GitHub). No Play Mode in Yura's editor.
- **Files other threads hold:** path search (`drawing-speed-m3-paths`): `Sim/Movement`, `Authoring/SimConfigAuthoring`'s tooltip, `MovementTests`, `PathRequestReasons`, `CrowdRun`, `StressTests`, `guidelines/movement.md`, `measurements.md`. Water (`living-world-m3-water`): `Presentation/Map`, the plant shaders, maps; in Sim `MapTile`, `MapReader`, `MapCells`, `LocationContentBuilder`, `LocationBlob`, `CollisionLayers`, `ColliderLibrary`, `ManualOrders`, `ManualCommandSystem`, `EnemyDecisionSystem`, `UnitFactory`, `DecisionContext`; later `UnitViews`, `HubWalkers`, `PresentationLoop`, `PresentationConfig`, `PresentationInstaller`. Change none of them beyond a `using`.
- A timed run or a full suite on the PC is agreed with both threads first.

## Review Focus

1. The sorted system lists of every group and the systems' `OnCreate` order before and after Task 3, and one seeded run's `SimStateHasher` result.
2. A window opened between two ticks, or in the frame of a load, shows its character at once (Task 5's skipped reads).
3. A shipped asset that a new content check would refuse.
4. A row rebound under a still pointer: name, hint and an emptied row.

---

### Task 1: Docs

**Reviewers:** design

**Read:** design `README.md`, `combat.md`, `skills.md`, `interface-character-windows.md`; `docs/process.md`; the files below.

**Files:** `docs/design/{README,combat,classes,skills,world-and-locations,interface-character-windows}.md`, `docs/plans/roadmap.md`, the Status lines of `2026-12-23-target-aiming.md`, `2026-12-23-skill-walk-to-target.md` and `2026-12-24-drawing-speed.md`, `docs/process.md`, `README.md`, `docs/architecture/presentation-ui-framework.md`, `presentation-character-windows.md`, `guidelines/{tick,structure,saving}.md`.

- [ ] **Design README, section 6:** Plan 06 M8's open questions, one line each with a link to its system file: autobattle's force wave counts only the mage's own target; the charge's raises change only its `Range`; the wave's `ManaCost` stays while its `CooldownTicks` falls; a stunned character can change gear and trade; the tooltip's words for a stun. The open questions that only system files hold: buyback's list over `ShopListCapacity`, the wind choice once there is weather, the crit's shake, a taunt against the leash. `treated_leather` joins the content gaps. The "Next" paragraph says Plan 06 is done and links the roadmap instead of listing milestones.
- [ ] **`combat.md`:** what a stunned character may still do in code (gear, handing items over, learning, raising, enhancing, crafting), tagged **[builder]** with a link to section 6; the weapon's on-hit effect marked Planned.
- [ ] **`interface-character-windows.md`, `presentation-character-windows.md`:** resistance is left out of the stats window too. **`presentation-ui-framework.md`:** the key of the kept next-level lines has the shot range.
- [ ] **Copied numbers:** `classes.md` (Dual wield's level and gold), `skills.md` (how many levels four skills have), `world-and-locations.md` (tuft shares, zone distances): name the field or the test constant.
- [ ] **Statuses:** the aiming plans merged as PRs #88 and #89; the drawing speed row and Status line wait only for Yura's choice, checked against that plan's current text; this plan's row. `process.md`, "Plan status": the status written before a merge says "PR #n", never "not merged".
- [ ] **Roadmap:** the folder task's entry goes (Task 3 does it), its "Later steps" stay under tech debt with the new counts (47 pairs before, 34 after); a group "Tech debt from the 2026-12-24 main review" with the report's "Put off" list; the resistance note goes to Plan 08.
- [ ] **Root `README.md`, Controls:** aimed skills (key, then a click; right click or `Esc` calls it off), left Alt, the group panel's entries as targets; each checked against the input code and `docs/design/interface-settings-and-debug.md`.
- [ ] **Guidelines:** `tick.md` lists `AimedUnitReader`'s living-enemy test and why it needs no location; `structure.md` lists `UI/Village/`; `saving.md` has the full list of what is not saved (positions, health, mana and regeneration fractions, effects, swings, charges, pushes, projectiles, a rise, rejoining, enemies, ground items), checked against `SaveGame` and the loader.

### Task 2: CI shows the analyzers

**Reviewers:** architecture

**Read:** guidelines `testing.md`, `analyzers.md`, `structure.md`; `tools/run-editmode-tests.ps1`.

**Files:** `.github/workflows/ci.yml`, `docs/architecture/guidelines/testing.md`, `analyzers.md`.

- [ ] A step after the tests, also when they failed, finds the `PIT` warnings in the editor log with the same pattern as `run-editmode-tests.ps1`, each once, writes them as annotations and fails the job when there is one. No log is no warning.
- [ ] A separate job runs `tools/analyzers/Pit.Analyzers.Tests` with `dotnet test`, on the same triggers; the actions pinned to a commit like the others, no secrets.
- [ ] The docs say what the step sees (only assemblies compiled in that run) and what stays with the local script.

### Task 3: `Sim/Setup`

**Reviewers:** architecture

**Read:** guidelines core, `structure.md`, `tick.md`, `systems.md`, `testing.md`.

**Files:** `Sim/Core/ISimSettings.cs`, `Sim/Core/PlayerStateBootstrapSystem.cs`, `Sim/Locations/LocationBootstrapSystem.cs` to `Sim/Setup/` (`git mv` with their `.meta`), `Sim/Roster/HireCharacterSystem.cs`, `Authoring/SimConfigAuthoring.cs`, the tests that name them (`Support/TestConfig.cs`, `Support/SimTestWorld.cs`, `Balance/BalanceRun.cs`, `Balance/BalanceRunTests.cs`), `Core/SystemOrderTests.cs`, a new `Core/CoreImportsTests.cs`, `guidelines/structure.md`, `docs/architecture/balance-report.md`.

- [ ] **Before the move:** `SystemOrderTests` cases for location bootstrap → player bootstrap → hire. Save the sorted system list of every Pit group, the systems in `OnCreate` order and the `SimStateHasher` result of one seeded run.
- [ ] **`CoreImportsTests.CoreFolder_ImportsNoFeature`** reads the `.cs` files of `Sim/Core` (and asserts that it found some), strips comments and strings, and fails with file and line on a name of another `Pit.Sim` folder, whole (`Pit.Sim.Items`) or from the parent namespace (`Items.InventorySlot`); the folder names come from the disk. Red before the move, naming the two files.
- [ ] **The move:** namespace `Pit.Sim.Setup`, the usings. `HireCharacterSystem` drops its `[UpdateAfter(typeof(LocationBootstrapSystem))]`: `PlayerStateBootstrapSystem` already stands between the two by its own attributes, and so Roster imports no Setup. Nothing else changes in `LocationBootstrapSystem`, so git follows the rename for the water branch.
- [ ] **After:** the three saved outputs are the same. A difference stops the task: report it.
- [ ] `structure.md`: `Setup` in the folder tree and as the exception to "one folder = one feature" (it knows the features, so that `Core` knows none), with the test's name; `balance-report.md`: the namespace.

### Task 4: Content checks and small sim fixes

**Reviewers:** architecture, design

**Read:** design `skills.md`, `combat.md`; guidelines `content.md`, `items.md`, `testing.md`.

**Files:** `Sim/Content/SkillContentBuilder.cs`, a new `Sim/Content/EffectContentBuilder.cs`, `Sim/Content/ContentBlobBuilder.cs`, `Sim/Items/ItemEvents.cs`, `Sim/Items/DismantleItemSystem.cs`, comments in `Sim/Units/UnitComponents.cs`, `Save/Records/SaveGame.cs`, `Save/SaveLoader.cs`, `Save/Load/CharacterRestorer.cs`; tests `Content/ContentBlobTests.cs`, `Content/BuffChanceContentTests.cs`, `Items/DismantleTests.cs`, `Items/DismantleDealTests.cs`, `Combat/ChargeTests.cs`, the tests of `LoopedSkills`; `guidelines/content.md`, `dots-guidelines.md` ("Events").

- [ ] **Split first, no behaviour change:** `BuildEffects` and the checks of effects on skills (chancy buffs and stuns, taunts, raised shot range) move to a sealed `EffectContentBuilder`; the order of the checks stays, since tests tell which fails first. `content.md` lists the builder.
- [ ] **Debuff on friends:** `Build_DebuffOnSkillForFriends_Throws` (Self, Ally, Group; a stun and a poison), then the check: a skill that is not `IsUsedOnEnemies` has no debuff. The taunt's own message stays for a taunt. A potion is covered through its use skill.
- [ ] **Effect chance:** `Build_EffectChanceOutsideRange_Throws` (-1, 1001), then the check: 0 to 1000 for every skill. The shipped content bakes.
- [ ] **`ItemDismantledEvent`** goes; the tests that counted it assert the crystals in the stash and `ShopDealAnswers.Dismantle` instead, with the same cases. The guidelines' event table drops "dismantled".
- [ ] **Range by level:** tests of `LoopedSkills.TryFindAllyInNeed`, `IsWantedByGroup` and `TryFindBodyToWalkTo`, through autobattle, with a skill whose raise gives a longer `Range`: a target between the two ranges is taken at the raised level and not at the first. They may pass at once (missing coverage): then break the level read on purpose to see them red.
- [ ] **Small:** `ChargeTests.OrdersSim` disposes its world when setup throws; `LastSkillResult`'s comment says it is read by tests; `CharacterRestorer`'s comment names `KnownSkillsOf`; `SaveGame` and `SaveLoader` point to `saving.md`'s list.

### Task 5: UI and presentation

**Reviewers:** architecture, ui, performance

**Read:** design `interface-character-windows.md`, `interface-village-windows.md`, `interface-settings-and-debug.md`; guidelines `presentation-rules.md`, `testing.md`; `presentation-ui-framework.md`, `presentation-character-windows.md`.

**Files:** `UI/Tavern/ClassRowView.cs`, `UI/Tavern/HubRowView.cs`, `UI/Quests/QuestRowView.cs`, `UI/Quests/ObjectiveLineView.cs`, `UI/Forge/RecipeRowView.cs`, `Presentation/Units/PathLines.cs`, `Presentation/Input/Rejections.cs`, `DevTools/QuickStart.cs`, `DevTools/RejectionLog.cs`, `Presentation/Items/ItemsReader.cs`, the skills window's `SkillsReader.cs`, the effect assets `battle_cry_fx`, `rage_fx`, `berserker_stance_fx`, `guard_stance_fx` and the skill and item assets with the same words; their tests; `presentation-rules.md`.

- [ ] **Class rows:** a test that scrolls the tavern's list by one row and asserts each row's tooltip name (red), then the tooltip is written when the class changes too.
- [ ] **Rows under a still pointer:** a test for each of the four views: the tooltip shows, the row is given another name (for the objective also another hint), the tooltip follows; then `Refresh()` after each write.
- [ ] **Stat names:** the descriptions say "physical attack" and "physical defense", as the stat lines do.
- [ ] **Goal ring:** `PathLinesTests`: a stunned, and a pushed, character whose order has ended draws no line and no ring; then `SyncLines` skips a character whose `MoveIntent` is disabled, after checking that no walking unit has it disabled.
- [ ] **`Rejections`:** a version of the tick's reasons alone; Quick start and the Debug window's list read that. Test: a line said by the UI neither stops Quick start nor enters the list.
- [ ] **Readers:** `ItemsReader` and `SkillsReader` walk on their first read, when `RosterReader.HasWalked`, and when a walk is still owed (missing content or buffers), as `BottomBarReader` does; every caller outside the frame order is checked first. Tests like `BottomBarReader`'s: no tick, no walk; a new tick; a window opened between ticks; a load on the same tick number.

### Task 6: The force wave for any enemy near

**Reviewers:** architecture, design, performance

**Read:** design `skills.md` (Force wave), `combat.md` (Autobattle, Area hits); guidelines core, `systems.md`, `testing.md`, `performance-tests.md`.

**Files:** `Sim/AI/LoopedSkills.cs`, `Sim/AI/CharacterDecisionSystem.cs`; `Sim/AI/DecisionContext.cs` only for a lookup it lacks (the water branch changes it too); `AI/CharacterAITests.cs`; `docs/design/skills.md`, `combat.md`, `README.md` (section 6).

**[Yura, 2026-12-24]** On autobattle the mage's wave is used on any enemy near, not only on the mage's own target; it goes by slot order also when only a boss, which nothing pushes, stands near.

- [ ] **The rule:** on autobattle a looped skill that pushes around its user (by its data: `PushDistance` and an area around the user; shipped: the force wave alone) is used when any enemy it would hit stands within its circle at the known level. **[builder]** No current target is needed. **[builder]** Who counts is whom the skill itself would hit, by the same code as the hit, so the choice and the hit can't differ; never an enemy of another location. The other area skills and the taunt still ask for their target; slot order, mana, cooldown and use by hand stay.
- [ ] **Tests first (`CharacterAITests`):** a wolf within the circle and the target far: the wave is used, and the mage goes on toward its target; only a boss near: used; no target and an enemy near: used; an enemy just outside the circle, and one in another location: not used; on cooldown or without mana: not used; Blade storm with an enemy near that is not the target: as before.
- [ ] The space is asked only when the skill is ready to use, with the query the area hits use and no allocation. `StressTests.OneCrowdedLocation_200Units_ForceWaves` runs once, alone, in an agreed quiet window.
- [ ] The design files state the rule with its tags; the question leaves section 6 of the README.
