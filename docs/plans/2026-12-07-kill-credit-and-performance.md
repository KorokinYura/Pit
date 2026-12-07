# Kill credit and cheap performance fixes: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** done (PR #18). Task 3 kept only the forward-pass smoothing: the reused A* scratch (`PathfinderScratch`) measured inside run spread and was reverted, so Review Focus 4 does not apply. Task 4 kept only the batched component sets: the change-filtered death check showed no gain and was reverted. Task 5 left out the pool prewarm (the location-switch frame takes its views from the pool). **Yura replaced Task 1's rule on 2026-12-07** (follow-up task on PR #18): a damage-over-time hit is credited to its source only while the source is alive and in the target's location (`EffectTickSystem` decides the hit's source, `ActiveEffect.Source` stays), damage without a source is applied after all damage with a source in the tick, and `ForgetDeadSourcesSystem` is removed, so Review Focus 1–3 are replaced; the 528-unit stress tests also assert a spawn tick under 10 ms.

**Goal:** a character that died never earns gold or quest progress from damage over time it left behind (replaced 2026-12-07, see Status), and the simulation and presentation lose the cheap, measured costs the 2026-12-06 review found (path smoothing on winding paths, A* scratch (measured and reverted: see Status), spawn structural changes, per-frame view work).

**Architecture:** Task 1 is a rules fix: a small system forgets a dead unit as the source of the effects it left on other units, so every later damage-over-time hit and kill from them is uncredited (replaced 2026-12-07, see Status). Tasks 2–5 measure first (a walled stress scenario that makes paths wind), then change one area per task and print the numbers before and after. No new gameplay; no parallel jobs (review task 6, only if measured).

**Tech Stack:** Unity 6000.6.11f1, Entities 6.6.0, Burst 2.0.0, Collections 6.6.0, Unity Physics 6.6.0, Unity Test Framework (EditMode), VContainer.

**Spec:** `docs/design/` (kill credit: `characters-and-progression.md`, "Only kills made by a character in a group count"); the review report `reviews/2026-12-06-docs-and-performance-review.md` in the project files (R1, P1, "Minor (Sim)", "Minor (presentation, save, debug)"); Yura's answers of 2026-12-06 recorded in `2026-12-06-docs-review-fixes.md` (a source recalled to the hub still credits its damage-over-time kill; a source that died gives nothing) (replaced 2026-12-07, see Status).

**Milestone:** one milestone, "kill credit and measured speed-ups" (Tasks 1–5), one branch and one PR. Tasks run on Yura's PC through Remote Control (`CLAUDE.md`, "Where work runs"). **Yura (2026-12-07): run all five tasks without waiting for his go between them, then one final report with the problems found and questions** (overrides the per-task go in `CLAUDE.md` for this plan only; every task still gets its reviewers, fix loop and one commit).

## Global Constraints

- English only in every file; numbers stay in content assets and the config (`CLAUDE.md` rule 13).
- No behaviour change except Task 1's rule. Paths may get different waypoints in Task 3 (see there); every other existing test stays green unchanged, and any test a task edits is listed with the reason in its report.
- Determinism stays: same inputs, same results; no `SimRandom` draws added or removed.
- Every ISystem method stays `[BurstCompile]`; no per-tick `Persistent`/`TempJob` allocation; no managed allocation per frame in presentation.
- Performance numbers come only from `tools/run-editmode-tests.ps1` (editor closed, synchronous Burst). A performance task prints the stress numbers before and after in its report. A change that does not make its target measurably faster (or the spawn/worst tick less spiky) is reverted and reported instead of kept.
- Branch is based on `main` after PR #17 (Plan 03 review fixes: cooldowns saved, Rejoin/Reenter order slots). Never run batchmode Unity while another session uses the PC.

## Review Focus

1. A character that dies after putting a damage-over-time effect on an enemy, then its group is wiped: the kill pays no gold and counts for no quest (Task 1). (replaced, see Status)
2. The same character rejoins the location before the effect kills: still no credit; its new hits do credit (Task 1). (replaced, see Status)
3. A living character recalled to the hub before its effect kills: gold is paid, no experience (nobody of the group in the location) (Task 1). (replaced, see Status)
4. Two path searches in a row on locations of different sizes with one reused scratch give exactly the paths fresh searches give (Task 3). (measured and reverted: see Status)
5. A unit spawned with the batched component sets has exactly the components and initial values it had before (Task 4).

---

### Task 1: A dead source credits nothing

> Replaced by Yura on 2026-12-07 (follow-up task on PR #18, see Status): the alive-and-in-location rule, sourceless damage last, `ForgetDeadSourcesSystem` removed. The steps below are kept as they were done.

**Reviewers:** architecture, design, performance

**Files:**
- Create: `Assets/_Pit/Scripts/Sim/Effects/ForgetDeadSourcesSystem.cs`
- Modify: `Assets/_Pit/Scripts/Sim/Progression/KillCredit.cs`, `Progression/KillRewardSystem.cs`, `Quests/QuestProgressSystem.cs` (the `KillCredit` constructor call only)
- Modify: `docs/design/characters-and-progression.md` (the kill-credit bullet, line ~24), `docs/plans/roadmap.md` ("Later": remove the open kill-credit question; Plan 03 paragraph: drop "and the kill credit question (Later)")
- Test: `Assets/_Pit/Tests/EditMode/Effects/ForgetDeadSourcesSystemTests.cs`, and kill-credit cases in the existing kill reward / quest progress test files

**Interfaces:**
- Produces: `ForgetDeadSourcesSystem : ISystem`, `[UpdateInGroup(typeof(SimRewardGroup))]`, `[UpdateAfter(typeof(KillRewardSystem))]`, `[UpdateAfter(typeof(QuestProgressSystem))]` (both in `SimRewardGroup`). Runs only when a `UnitDiedEvent` exists. For every `UnitDiedEvent.Victim` of this tick, every `ActiveEffect` in any unit's buffer whose `Source` is that victim gets `Source = Entity.Null`.
- Produces: `KillCredit(ComponentLookup<EnemyUnit>, ComponentLookup<GroupMember>, BufferLookup<GroupMemberEntry>)`: the `Fallen` check goes (a dead source can no longer be a killer, because its effects lost it as their source and its own hits stop when it dies); its summary states the rule: an enemy killed by a character in a group, including a character that died in this same tick or is in the hub alive.

**Why this design:** death ends the source's claim once, at the moment it happens, so wipes, recalls, rejoins and saves can't bring it back. The scan runs only on ticks with a death (a few per hour per group), and the effect buffers are short.

- [ ] **Step 1: Write the failing tests** (use the test content's `poison` effect):
  - `DeadSource_GroupWiped_DotKillPaysNothing`: two-member group; member A puts a DoT on an enemy, A dies, then B dies (group back in the hub, nobody fallen); the DoT kills the enemy → wallet gold unchanged, no quest kill progress.
  - `DeadSource_StillFallen_DotKillPaysNothing`: A dies while B lives; the DoT kills → no gold.
  - `DeadSource_Rejoined_DotKillPaysNothing`: A dies, rejoins (`RejoinDelayTicks` set to 0 in the test config), the old DoT kills → no gold; then A's own new hit kills another enemy → gold paid.
  - `RecalledSource_DotKillPaysGold`: A alive, group recalled, the DoT kills → gold paid within the enemy's range, no character gains experience.
  - `SourceDiesSameTickAsDotKill_Credited`: A dies in the tick its DoT kills → credited (existing rule).
  - `ForgetDeadSources_ClearsOnlyTheVictimsEffects`: effects from another living source keep their `Source`.
- [ ] **Step 2:** run them; the wiped, rejoined and (if it fails today) fallen cases fail.
- [ ] **Step 3:** implement `ForgetDeadSourcesSystem` (collect victims into a `NativeHashSet<Entity>` (Temp), then walk the `ActiveEffect` buffers; main thread, `state.CompleteDependency()` first, like the other reward systems) and the `KillCredit` change.
- [ ] **Step 4:** run the new tests and the Combat, Effects, Progression, Quests and Roster test folders: all green.
- [ ] **Step 5:** design doc: rewrite the bullet's second half as the rule: damage over time is credited to its source while the source has not died since it applied the effect; a source that died never credits it again (not after its group is wiped, recalled or it rejoins); a source recalled alive still pays the gold, and the experience goes as usual only to living members in the kill's location. Keep the `[Yura, …]` marks of the sentences that stay.
- [ ] **Step 6:** commit `fix: a dead source credits no damage-over-time kill`.

### Task 2: Walled stress scenario and baseline numbers

**Reviewers:** architecture, performance

**Files:**
- Modify: `Assets/_Pit/Tests/EditMode/Support/CrowdedContent.cs`, `Assets/_Pit/Tests/EditMode/Performance/StressTests.cs`

**Interfaces:**
- Produces: `CrowdedContent.Create(int locationCount, int enemiesPerLocation, int2 size, bool walled = false)`. Walled: in each location, wall rows at `y = 6, 12, 18, 24` across the whole width except a 2-cell gap, the gap at the right end on rows 6 and 18 and at the left end on rows 12 and 24 (a serpentine); spawn points on wall rows move up one cell. Use the location definition's walkability field the content builder reads (`ContentBlobBuilder`, `Walkable`).
- Produces: `CrowdRun.Measure()` also records the first tick's time (the mass spawn) and the worst measured tick; `Print` prints average, worst and spawn tick.
- Produces: test `WalledLocations_500Units_TickUnderCeiling` (12 walled 30×30 locations, the same enemy and tank counts as `ManyLocations_500Units_TickUnderCeiling`, same ceiling, `AssertTanksFoughtThroughout`).

- [ ] **Step 1:** add the walled option and the test; run the whole `Performance` category through `tools/run-editmode-tests.ps1` (editor closed).
- [ ] **Step 2:** the new test passes its ceiling, or, if it doesn't, report the number instead of raising the ceiling (that is Yura's call).
- [ ] **Step 3:** put the baseline table in the report: for every stress test, average / worst / spawn-tick ms and the view-sync ms. Later tasks compare against it.
- [ ] **Step 4:** commit `test: walled stress scenario and spawn/worst tick numbers`.

### Task 3: Path smoothing in one forward pass, reused A* scratch (the scratch measured and reverted: see Status)

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `Assets/_Pit/Scripts/Sim/Navigation/PathSmoother.cs`, `Navigation/GridPathfinder.cs`, `Movement/UnitMovementSystem.cs`
- Create: `Assets/_Pit/Scripts/Sim/Navigation/PathfinderScratch.cs`
- Test: `Assets/_Pit/Tests/EditMode/Navigation/` (existing smoother and pathfinder tests)

**Interfaces:**
- Produces: `PathfinderScratch : IDisposable` with `PathfinderScratch(int cellCount, Allocator allocator)`; holds the cost, parent and stamp arrays and the open list; a search bumps a generation number instead of clearing, and a cell's cost/parent count only when its stamp equals the current generation; it grows when a bigger map comes. (measured and reverted: see Status)
- Produces: `GridPathfinder.TryFindPath(in NavGridView map, int2 startCell, int2 goalCell, ref PathfinderScratch scratch, ref NativeList<int2> cells)`; same algorithm, same tie-breaking, same results. (measured and reverted: see Status)
- Consumes: `UnitMovementSystem` allocates one scratch (Temp) per `OnUpdate`, sized to the largest location, beside `step.Cells`. (measured and reverted: see Status)
- `PathSmoother.Smooth` keeps its signature. From the current point it walks forward through the candidates while the next one is clear and takes the last clear one; the adjacent candidate is always taken (as today). The start-to-goal shortcut stays. This does O(n) sphere casts instead of O(n²) on winding paths, and may keep a few more waypoints than the old farthest-first scan; every waypoint segment is still clear.

- [ ] **Step 1: tests**: `Pathfinder_ReusedScratch_SamePathsAsFresh` (Review Focus 4: a 24×24 and a 40×30 map, alternating searches, compared cell by cell with fresh scratches); `Smoother_Serpentine_EverySegmentClear` (a serpentine map like Task 2's: path from bottom-left to top-right, every consecutive waypoint pair is clear for the body radius, last waypoint is the goal). Run them: the scratch test fails to compile until the API exists.
- [ ] **Step 2:** implement. Existing smoother tests that pin the old farthest-first choice are changed only where the forward scan legitimately keeps an extra waypoint; list each one in the report.
- [ ] **Step 3:** Navigation, Movement and AI test folders green; then the `Performance` category through the script: report before/after (Task 2 table), mainly the walled scenario.
- [ ] **Step 4:** guidelines: if the scratch pattern is new (a Temp scratch owned by the system and passed into a helper), one line in `docs/architecture/dots-guidelines.md` (rule 12).
- [ ] **Step 5:** commit `perf: forward-pass path smoothing and reused A* scratch`.

### Task 4: Fewer structural changes when units spawn and die (`DeathSystem` part measured and reverted: see Status)

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `Assets/_Pit/Scripts/Sim/Units/UnitFactory.cs`, `Assets/_Pit/Scripts/Sim/Combat/DeathSystem.cs`
- Test: the existing unit factory / spawn / death tests; a new `UnitFactory_AddsTheSameComponents` if none checks the full set

**Interfaces:**
- `UnitFactory.AddUnitComponents` and `CreateEnemy` keep their signatures. They add the components through `ComponentTypeSet`s (as `RemoveUnitComponents` already removes them; read the `ComponentTypeSet` and `EntityCommandBuffer.AddComponent(Entity, in ComponentTypeSet)` pages for Entities 6.6 for the type limit), then set the values that are not default, and the enableable components' bits as today.
- `DeathSystem` reads only chunks whose `Health` changed since its last run (`SetChangedVersionFilter` on `Health`); check that every write that can bring health to 0 goes through a chunk version bump (`ApplyDamageSystem`'s lookup write does). (measured and reverted: see Status)

- [ ] **Step 1: test** (Review Focus 5): spawn an enemy and a character unit, assert the exact component set (types and initial values, enable bits) equals what the current code produces; write it first against the current code so it passes before the change.
- [ ] **Step 2:** implement both changes; run the Combat, Locations, Roster, Progression and Integration tests.
- [ ] **Step 3:** `Performance` category through the script: report the spawn tick and average before/after; revert the part that shows no gain and say so.
- [ ] **Step 4:** commit `perf: batched unit components and change-filtered death check`.

### Task 5: Presentation sync does only changed work

**Reviewers:** architecture, performance

**Files:**
- Modify: `Assets/_Pit/Scripts/Presentation/Loot/LootViews.cs`, `Presentation/Units/UnitViews.cs`, `Presentation/EntityViewSet.cs` (only if the pool needs a prewarm call)
- Test: `Assets/_Pit/Tests/EditMode/Presentation/LootViewsTests.cs`, `UnitViewsTests.cs`, `Performance/StressTests.cs`

**Interfaces:**
- `LootViews.Sync()` skips the copy and walk when the watched location is the same as last frame and no `GroundItem` was added or removed since (the entity manager's order version for `GroundItem`; check the Entities 6.6 API page), keeping the existing rule that new loot waits while content is missing.
- `UnitViews` reads each chunk once per frame (entities, transforms and the other components it shows in one pass) and writes to a view only when its value changed; same visible result.
- Pool prewarm: only if the view-sync stress test shows the first frame after a location switch as the worst frame; otherwise leave it and say so.

- [ ] **Step 1:** add `LootViews_NoChange_SkipsWork` (a second `Sync` with no loot change touches no view: track `EntityViewSet` gets or a counter the test can read without adding production-only hooks; if none is possible, assert through the stress test numbers and say so) and keep all presentation tests green.
- [ ] **Step 2:** implement; Presentation tests green; `Performance` category through the script: view-sync ms before/after.
- [ ] **Step 3:** commit `perf: loot and unit views sync only what changed`.

### Milestone close

- Whole-PR review by the table on the whole diff (architecture, design, performance); its fixes as one `fix: milestone review findings` commit.
- Update this plan's Status line and the roadmap's process-plans line, then the PR (superpowers:finishing-a-development-branch, PR option) with "Skills used" and "Reviewers used".
