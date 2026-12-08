# Main review fixes (after Large maps and Field art): implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** done (PR #28), 2026-12-08: Tasks 1–5, 3b and 6 (Task 6 asked by Yura after the milestone review: area write-ups moved to `presentation.md`, `maps.md`, `balance-report.md`; guidelines 118 → 100 KB) plus `fix: milestone review findings` on `claude/project-thread-fp3ym4` (approved scope: Yura, 2026-12-08, all five tasks, Task 3 as written; Task 3b and Task 4's four remembered enemies are his decision-card picks of 16:44 UTC). Task 1 ran in the cloud; Tasks 2–5, 3b and the milestone fix on Yura's PC through Remote Control, Tasks 3–5 without his go between tasks (his override of 15:39 UTC). Open: the guidelines are 118 KB, not under 90 KB (the rest is descriptive text, Yura's call where it goes).

**Goal:** fix what the whole-`main` review of 2026-12-08 (main at 27ac01e) found: open-ground path searches that flood the node budget, rendered performance tests that barely see a tick, missing validation and small code drift, test helpers that leak worlds, and docs that drifted (statuses, copied numbers, a guidelines file grown to 148 KB with measurement logs).

**Architecture:** no new mechanics beyond three behaviour changes Yura ruled: Task 3 changes the A* tie order; Task 3b searches a partial path again at the leg's middle and when the unit is stuck; Task 4 drops an unreachable autobattle target for `UnreachableRetryTicks`; and one builder ruling of the milestone fix (F0, coordinator, 2026-12-08): after a drop that pushes out an enemy still waiting, the character starts no walk to a new target before `RepathIntervalTicks` have passed since its failed search. Every other task is validation, tests or docs.

**Tech Stack:** Unity 6000.6.11f1, Entities 6.6.0, Burst 2.0.0, Collections 6.6.0, Unity Physics 6.6.0, Unity Test Framework, VContainer 1.19.0.

**Spec:** `docs/design/` and the review report `reviews/2026-12-08-main-review.md` in the project files (Important 1–5, the Minor lists). Yura's answers of 2026-12-08: open design questions go to `docs/design/README.md` section 6 ("вынеси", "move it out"); field numbers in the design doc are synced to content by naming fields ("синхронизируй", "sync it"); measurement history moves out of the guidelines ("вынеси", "move it out").

**Milestone:** one milestone, "review fixes", Tasks 1–5 and 3b, one branch (`claude/project-thread-fp3ym4`) and one PR, before the death-change plan's first task. Yura's go after every task (`CLAUDE.md`), until his override of 2026-12-08 15:39 UTC, "делай дальше до конца" ("keep going to the end"): Tasks 3–5 ran without his go between tasks.

## Global Constraints

- English only in every file; numbers stay in content assets and the config; a design doc names the field, not the value (`CLAUDE.md` rule 13).
- No gameplay rule changes beyond the ones Yura ruled: Task 3's (which cells an equal-cost search returns), Task 3b's (a partial path searched again at the leg's middle and when stuck) and Task 4's (an unreachable autobattle target dropped for `UnreachableRetryTicks`), plus the milestone fix's F0 hold (a builder ruling, `combat.md`). Every other existing test stays green unchanged, and any edited test is listed with the reason in the task report.
- Determinism stays: same inputs, same results; order by content, never by entity index.
- A new pattern or exception updates `docs/architecture/dots-guidelines.md` in the same task (rule 12); new measurements go to `docs/architecture/measurements.md` (created in Task 1), not into the guidelines.
- Performance tests run only through `tools/run-editmode-tests.ps1` with the editor closed; never Play Mode in Yura's editor.

## Review Focus

1. A search on open ground with obstacles between start and goal (a fence line across the straight way): Task 3's tie order must still return a shortest path, the same length as before.
2. A goal beyond the node budget behind a long obstacle: the unit still reaches it in legs, and does not search again every `RepathIntervalTicks` while walking a partial path whose target did not move.
3. Rendered tests on a fast machine: the count of measured tick frames is what the assertion uses, not the count of frames.
4. Content edited in the inspector with an enemy that has no loot table, or two enemies with one table: the bake fails naming the asset keys.
5. A test whose setup throws in `SimTestWorld`'s constructor: no World is left in `World.All`.

---

### Task 1: Docs pass

**Reviewers:** design

**Files:** `docs/plans/2026-12-08-field-art-pass.md`, `docs/plans/2026-12-07-04-presentation.md`, `docs/plans/roadmap.md`, `docs/design/README.md`, `docs/design/world-and-locations.md`, `docs/architecture/dots-guidelines.md`, create `docs/architecture/measurements.md`, `README.md`.

- [ ] **Statuses.** Field art plan line 5 and roadmap row: "done (PR #27)". Plan 04's Status line starts with "done". Large maps row: "done (M1 PR #25, M2 PR #26)", without "whole-`main` review next". Add a roadmap row for this plan ("in progress"), and state the order: this fix PR, then the death change (before Plan 05); the map tile atlas stays "not planned yet, order not set".
- [ ] **Open questions** to `docs/design/README.md` section 6, each with the builder's recommendation: (a) a character stopped by the path budget on autobattle retries every `RepathIntervalTicks` forever (`world-and-locations.md` line 10); (b) the field holds fewer enemies than the aimed total (`world-and-locations.md` line 49); (c) zones are spaced by `DefaultSearchRadius` + `RegroupDistance`, but a player can raise a character's `SearchRadius` to `MaxSearchRadius`, so a group can be pulled into the next zone. In the body text, replace "pending Yura" with a pointer to section 6.
- [ ] **Rule 13 in `world-and-locations.md` line 49:** drop the per-kind zone count ranges, "at most 134" and the respawn ratios; keep the tested bound (the test's total range, by name of the test `ShippedFieldTests`), that each zone has its own `Count`, and the order rats respawn fastest and bandits slowest by `RespawnTicks` on each zone entry of `field`.
- [ ] **Measurements out of the guidelines.** Create `docs/architecture/measurements.md` (front: what it is, "newest first per test, same-day runs only are compared") and move every measured number and run history from the guidelines (mostly section 6, also any "Measured …" passages elsewhere) into it, per test. The guidelines keep for each test: what it measures, how, its ceilings by field name, and one pointer line to `measurements.md`. No rule or ceiling is lost; target size of the guidelines: under 90 KB.
- [ ] **Guidelines drift:** section 2 (`LocationMap` also points at `Zones`; describe the `Tiles/` folder by kinds and naming patterns, including `*_blend_00…15`, instead of listing every tile); 4.6 (the `DecisionRules` build argument and the enemy-reach check against `MinSearchRadius`, `CastSpeed` at least 1, `ImpactTicks` 0…`MaxImpactTicks`); the "props not in an atlas" sentence points at the roadmap's map tile atlas task; the test-only accessor list (section 6) gains `HitNumbers.ActiveCount`.
- [ ] **Root `README.md` debug panel:** add the per-character search distance slider, the group target mode switch (defend, focus, spread) and the damage and heal number toggles.
- [ ] Verify: `wc -c docs/architecture/dots-guidelines.md` under 90 000; `grep -n "pending Yura" docs/design` shows only pointers to section 6. Commit `docs: main review fixes, docs pass (Review fixes Task 1)`.

### Task 2: Honest performance tests

**Reviewers:** architecture, performance

**Files:** `Assets/_Pit/Tests/PlayMode/RenderedFrames.cs`, `BigFieldTests.cs`, `WallDenseFieldTests.cs`, `Assets/_Pit/Tests/EditMode/Performance/StressTests.cs`, `docs/architecture/dots-guidelines.md` (section 6), `docs/architecture/measurements.md`.

- [ ] `RenderedFrames` records, per measured frame, whether the simulation ticked in it (the `SimClock` tick changed since the previous frame). The measured loop runs until 300 tick frames are counted (a hard cap of 20 000 frames fails the test with a message).
- [ ] Both rendered tests assert the average of the **tick frames** under `FrameCeilingMs` (16.7), and their p99 under a new loose `TickFrameP99CeilingMs`, set after one measured run to about 1.5 times the measured p99 (rounded up to whole ms), at both screen sizes. They print the counts of tick and other frames, the averages and p99 of both kinds, and the worst frame.
- [ ] `BigFieldTests` builds its two switch recorder sets after the measured frames, with one unmeasured frame between.
- [ ] `StressTests` big field test asserts its worst tick under a new `BigFieldWorstTickCeilingMs` = 20.
- [ ] Run `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Performance` and `-Platform PlayMode` (editor closed); record the numbers in `measurements.md`; update section 6 of the guidelines with the new assertions. Commit `test: rendered tests assert on tick frames (Review fixes Task 2)`.

### Task 3: Path search ties toward the goal; partial paths searched again at their end

**Reviewers:** architecture, design, performance

**Decision (Yura, 2026-12-08):** this task as written, chosen over hierarchical search by 16×16 sectors (only if measurements after this task show a problem again) and over searches capped at 100 cells (units would stop behind fences or tree lines longer than the capped area). The Large maps Global Constraint "same cells, same tie order" is replaced by this task's rule (record it in that plan's Status line).

**Files:** `Assets/_Pit/Scripts/Sim/Navigation/GridPathfinder.cs` (`OpenNode`, its pushes), `Assets/_Pit/Scripts/Sim/Movement/UnitMovementSystem.cs` (~200–270), tests in `Assets/_Pit/Tests/EditMode/Navigation/` and `Movement/`, `docs/design/world-and-locations.md` line 10, guidelines 4.8, `measurements.md`.

- [ ] Failing tests first: `OpenGround_LongDiagonal_ClosesFewCells` (200×200 open grid, (0,0)→(199,100): result is Complete, path length equals the octile distance, closed cells under 1 000); `FenceAcross_PathStillShortest` (a 30-cell wall with a gap: same length as the old search's result, hard-coded); `PartialPath_TargetUnchanged_NoSearchBeforeEnd` (a unit walking a Partial path to an unchanged target runs no new search until it reaches the partial end or `PlannedTarget` moves; count searches through the existing search counter used by `BigField_PathSearchesPerTick_Printed`).
- [ ] `OpenNode` keeps the estimate `H`; `IsBefore` orders by `Score`, then lower `H`, then `Sequence`.
- [ ] `UnitMovementSystem`: a Partial path whose `PlannedTarget` did not change is not due at `RepathTick`; it is due when the unit reaches the partial end, or the target moved (the existing moved-target rule).
- [ ] Run the Navigation and Movement EditMode tests, then the performance run; record `BigField_PathSearchesPerTick_Printed` and the big field worst tick before and after in `measurements.md`. Update design line 10 and guidelines 4.8. Commit `perf: path search ties toward the goal (Review fixes Task 3)`.

### Task 4: Validation, small code fixes and unreachable autobattle targets

**Reviewers:** architecture, design, performance

**Files:** as named per step, plus their tests; `docs/design/combat.md` (autobattle) and `world-and-locations.md` line 10 for the new rule.

- [ ] **Unreachable autobattle target (Yura, 2026-12-08: "давай", "go ahead").** Today a character on autobattle whose path search to its target fails (the way around is longer than `MaxSearchNodes`) stands at the obstacle and searches again every `RepathIntervalTicks` until the target dies or moves away. New rule: when the character's path to its autobattle target fails, it drops that target and picks another enemy, and it does not pick the dropped enemy again for `UnreachableRetryTicks` (new `DecisionRules` field in `SimConfigAuthoring`, validated ≥ 1; the builder picks the default and says why). Up to 4 remembered enemies per character, each with its own retry tick, the oldest replaced when full (Yura, 2026-12-08: one component, not saved; content order rules unchanged). Also ruled by Yura on 2026-12-08: a dropped enemy within basic attack reach is still fought, and a failed search toward loot or the leader drops the enemy within `RetargetDistance` of that point. In focus mode a member that skips the leader's target picks as it does when the leader has no target. Failing tests first: `Autobattle_PathFails_PicksAnotherEnemy`, `Autobattle_DroppedTarget_NotPickedUntilRetryTicks`, `Autobattle_DroppedTarget_PickedAgainAfterRetryTicks`, `Focus_LeaderTargetUnreachable_MemberPicksOwn`. Design docs: the rule in combat (autobattle) tagged **[Yura, 2026-12-08]**, and `world-and-locations.md` line 10 no longer says the character stands at the obstacle.

- [ ] `SimConfigAuthoring.CreateCombatRules` throws unless 0 ≤ `DamageSpreadPercent` ≤ 100 (test in `SimConfigAuthoringTests`).
- [ ] `ManualCommandSystem` rejects a `ControlMode` other than `Auto`/`Manual` with a `CommandRejectedEvent` "Unknown control mode." (test); `SaveLoader` loads an undefined `Control` as `Auto` with a warning, as `TargetModeOf` does (test).
- [ ] `ContentBlobBuilder.BuildEnemies` rejects an enemy with no loot table, and two enemies with the same loot table, naming the enemy keys (tests in `ContentBlobTests`); test content that shares a table gets its own tables. Guidelines 4.6 lists the check.
- [ ] `SystemOrderTests` pins `CharacterDecisionSystem` after `EnemyDecisionSystem` and `SkillExecutionSystem` → `SkillImpactSystem` → `EffectTickSystem`; guidelines line ~188 says which slots the test pins.
- [ ] `DecisionRules.RegroupDistance` comment: "Defend and focus: …". `TargetPick` takes the context's `GroupMember` lookup instead of a second one.
- [ ] Remove `IsoProjection.ToViewWidth` and its test; `WorldPointerTests`' old-footprint helper computes the width itself.
- [ ] `GameScenes.Living` (PlayMode) is built from the `LivingUnits` definition (`Team`, `Dead` disabled, `LocationId`); drop `BodyRadius` from the `UnitViews` query and its comment.
- [ ] The debug panel does not rebuild character rows in a frame without `DecisionRules` (test in DevTools tests).
- [ ] Run the touched EditMode tests and the PlayMode run. Commit `fix: validation, small code fixes and unreachable autobattle targets (Review fixes Task 4)`.

### Task 5: Test hygiene

**Reviewers:** architecture

**Files:** `Assets/_Pit/Tests/EditMode/Support/SimTestWorld.cs`, `SaveStates.cs`, and the setup helpers in `BuybackTests`, `ShopTests`, `SaveLoaderTests`, `QuestLogTests`, `QuestProgressTests`, `DismantleTests`, `EnhancementTests`, `CraftTests`.

- [ ] `SimTestWorld`'s constructor disposes the World and the blob when anything after `new World` throws (test: a content that fails the bake leaves `World.All` as it was).
- [ ] Every listed helper that creates a `SimTestWorld` and does more work before returning it disposes it on throw (the `WithoutDecisions` try/catch pattern).
- [ ] `SimTestWorld.WithoutDecisions` (static) becomes a constructor option (`decisions: false`, `ticks`); its 15 callers are updated.
- [ ] Run the full EditMode suite. Commit `test: test worlds disposed on a failed setup (Review fixes Task 5)`.

### Task 3b: Partial paths: a stuck unit searches again, and a leg is searched again at its middle

**Reviewers:** architecture, design, performance

**Decision (Yura, 2026-12-08 16:44 UTC, decision card "Как доделать новый поиск пути для дальних походов?" ("How to finish the new path search for long walks?"), his pick "Вытаскивать + пересчёт на середине" ("pull out + re-search at the middle"): "Застрявший юнит снова ищет путь по таймеру; дальний путь пересчитывается на середине отрезка, не заходя в 'карман'" ("a stuck unit searches again on the timer; a long path is searched again at the middle of its leg instead of walking into the pocket")).** Follow-up to Task 3 (commit 7cc6ada), which made a Partial path with an unchanged target searched again only at its end (or when the target moves). Two effects came out of Task 3:
- (A) The big field's walker 0 arrives in 1408 ticks instead of 1169, because the end of each leg can lie in a pocket in front of an obstacle. With the tie order alone it took 1162.
- (B) A unit on a Partial path whose target does not move no longer searches on a timer, so a unit pushed into a wall corner stays stuck until the next order.

**Files:** `Assets/_Pit/Scripts/Sim/Movement/UnitMovementSystem.cs` (`ShouldReplan` and the partial-path state it needs), `PathState` if it needs a field, tests in `Assets/_Pit/Tests/EditMode/Movement/` and `Performance/StressTests.cs`, `docs/design/world-and-locations.md` line 10, guidelines 4.8, `docs/architecture/measurements.md`, and this plan (add this task's section after Task 5).

- [ ] Failing tests first:
  - `PartialPath_Stuck_SearchesAgainOnTimer`: a unit on a Partial path with an unchanged target that makes no progress (for example held against a wall, or its body blocked) searches again at `RepathTick`.
  - `PartialPath_Progressing_NoTimerSearch`: a unit on a Partial path walking normally does not search at `RepathTick`; the Task 3 test `PartialPath_TargetUnchanged_NoSearchBeforeEnd` stays green or is adjusted to the middle rule, with the reason given.
  - `PartialPath_SearchedAgainAtMiddle`: a unit on a Partial path with an unchanged target searches again once it has walked about half of the leg, measured along the path's waypoints or as the builder defines it (say how), before it reaches the leg's end.
- [ ] (B) **Stuck.** On a Partial path, `RepathTick` makes a search due again only when the unit made no progress since the last check. The builder defines "no progress" with a config field or an existing one, for example distance moved since the last `RepathTick` below a threshold. Name the field and validate it. Complete paths and failed paths keep their current rules.
- [ ] (A) **Middle of the leg.** A Partial path whose target did not change is due once the unit has passed the middle of the leg, so the next search starts before the pocket at the leg's end. It is still due at the leg's end, and still when the target moves. One search per half-leg at most; no per-tick searching.
- [ ] Determinism stays (no entity-index order). No allocations, Burst stays.
- [ ] Measurements, before (current head) and after, in `measurements.md`, through `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Performance` with the editor closed:
  - the big field's long orders: ticks to arrive per walker (walker 0 was 1169 before Task 3 and 1408 after);
  - `BigField_PathSearchesPerTick_Printed`: closed cells per tick (605 after Task 3) and the worst tick.
  - Every long order still arrives within `LongOrderTicks`.
- [ ] Update design `world-and-locations.md` line 10. The "What the player sees" sentence about walking into the pocket changes. Name fields, not values (rule 13), and tag the rule **[Yura, 2026-12-08]**. Update guidelines 4.8.
- [ ] Run the Movement and Navigation EditMode tests, the full EditMode suite, the performance run and the PlayMode run. Commit `perf: partial paths searched again at the middle and when stuck (Review fixes Task 3b)`.

### Task 6: Area write-ups out of the guidelines

**Reviewers:** design, architecture

Asked by Yura on 2026-12-08 after the milestone review ("вынеси если это имеет смысл"): every implementer and reviewer reads the whole guidelines file, but the long descriptive write-ups serve only tasks in one area.

**Files:** `docs/architecture/dots-guidelines.md`; create `docs/architecture/presentation.md`, `docs/architecture/maps.md`, `docs/architecture/balance-report.md` (names may differ if the content splits otherwise); `CLAUDE.md` only if it names a moved section; any doc or agent file (`.claude/agents/`) that points at a moved passage.

- [ ] Move, verbatim, the descriptive write-ups (how a system works in detail, walkthroughs, the history of a decision) of presentation (section 5), map painting and the map build script, and the balance report out of the guidelines into the area docs. The guidelines keep every rule (must / never / always, order, ownership, assembly boundaries, red flags) in one or two sentences each, plus a pointer line "Details: `docs/architecture/<area>.md`" where a section lost text. No rule is dropped or weakened; nothing moved is reworded beyond joining sentences.
- [ ] Each new doc starts with one line saying which tasks read it (e.g. "Read before work on presentation, views or the debug panel"). `CLAUDE.md`'s "Before any code work" line names the area docs as read-when-touching.
- [ ] Verify: `wc -c docs/architecture/*.md` (guidelines target under 90 000 bytes, report the result either way); every pointer resolves; `grep -c` of "never"/"must" in the guidelines before vs after plus the area docs shows no rule lost. Commit `docs: area write-ups out of the guidelines (Review fixes Task 6)`.

Left as tech debt in the roadmap (not in this plan): split `CharacterDecisionSystem` (manual-order following into a struct next to `TargetPick`, with the Plan 03 `SaveLoader` split), off-screen view culling, `EffectTickSystem` read-write access to every unit's buffers, `UnitSensor`'s per-call Temp list. `DeathSystem`'s change filter is not re-proposed: measured with no gain and reverted in `2026-12-07-kill-credit-and-performance.md`.
