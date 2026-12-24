# Drawing speed: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** Yura agreed to the order and to start (2026-12-24). M1 is done (2026-12-24, PR #93). M3 (Task 7) is being built now on `drawing-speed-m3-paths`, with Plan 06 M8 merged. The next milestone, M2, is an outline with Task 6 as its only task. Tasks 4 and 5 are postponed (Yura, 2026-12-24; the roadmap's tech debt).

**Goal:** know how fast the built game is, and keep the biggest brawl fast enough for what comes on top of it: new classes, gear and locations, and later glowing gear, trails, particles and weather.

**Architecture:** first a way to run the rendered speed tests in a player build, since every number so far comes from the editor's batchmode. Then fewer path searches in movement (M3), and a probe, thrown away, of what the later effects would cost. Presentation and tests only, except M3.

**Tech Stack:** Unity 6.6, URP 2D, Unity Test Framework (its locked version), VContainer.

**Spec:** the roadmap's tech debt (Repeated path searches, the prewarming of `HitNumbers` and `HitEffects`), which this plan takes over; `docs/architecture/measurements.md`; `docs/design/character-graphics.md`, Planned: glowing gear; `docs/design/interface-and-graphics.md`, Planned: weather and night.

## Why the player comes first

The batchmode editor draws without a render thread (`kGfxThreadingModeNonThreaded` in its log, `measurements.md`), so there the main thread also hands every draw to the driver. A Windows player has a render thread by the project's settings (`m_MTRendering: 1`). So a draw call may cost the player's main thread much less than the tests say, and the simulation and the presentation's own work may matter more. What M2 holds was decided by Task 2's numbers, not by this plan.

## Decisions

- **[Yura, 2026-12-24]** Existing slowness is not left to pile up under new features. The order: measure the built game, cheaper drawing, the hitch of the first hits, fewer repeated path searches.
- **[Yura, 2026-12-24]** Later effects to keep in mind: visual effects on the map; at high enhancement levels of some items glowing gear and weapons, glowing trails behind the character, particles around it; weather with effects of its own (rain, snow, fog, cloud shadows, night with fireflies: `docs/design/interface-and-graphics.md`, Planned: weather and night). **[builder]** Weather lies over the whole screen and comes on top of a brawl, so the brawl's spare time has to hold both.
- **[builder; agreed by Yura]** So a character's gear is **not** baked into one sprite: each item must be able to glow alone. The roadmap's last step of "Humanoid crowd draw cost" falls away.
- **[builder; agreed by Yura]** The aim for the biggest brawl (`WallDenseMap_50Hitting`, tick frames on average, 1920×1080) is about **12 ms** (16.0 to 16.4 in `measurements.md` on 2026-12-23; about 15 in the living world thread's comparison that night, whose entry comes with its branch), to leave room for those effects. An aim, not a ceiling: no test holds it, and `FrameCeilingMs` stays.
- **[builder]** A change that is not shown to be faster is reverted, and its numbers are written down.
- **[Yura, 2026-12-24]** The built game's brawl already meets the 12 ms aim (Task 2), so Task 6 (the probe of glow, particles and weather) and Task 7 (fewer path searches) stay; Tasks 4 (the unit layers drawn merged) and 5 (the ground, the atlas) are postponed.

## Global constraints

- `CLAUDE.md` and the guidelines hold; presentation never writes components.
- **The same picture:** no task may change what is drawn. A change to how something is drawn is compared pixel by pixel, paused.
- No ceiling is raised. A steady frame allocates nothing.
- **Comparing:** where a switch can choose between the old and the new way while the game runs, the task adds a throwaway one, the variants take turns inside one process, and the switch goes before the commit (two runs of one commit differ by up to 1.7 ms in the harness). Each difference comes with its standard error, plus the same variant against itself. What can't be switched, or happens once in a process (the first hits), is compared by separate processes in turn, old, new, new, old, at least four of each. "Faster" is a difference of more than two standard errors and at least 0.3 ms on tick frames, in the player; in the harness it must not be slower.
- Counts and sizes to tune are `PresentationConfig` fields.
- Numbers go to `measurements.md`, never here.

## Where it runs

- Code tasks in a third clone, `E:\MyProjects\Pit-speed` (Yura, 2026-12-24), with no editor open there, under the rules of the second clone (`CLAUDE.md`, Skills). Never in `E:\MyProjects\Pit` or `E:\MyProjects\Pit-visual`. It is deleted after the last milestone, and with it, by hand in the NVIDIA Control Panel, the driver profile "Pit speed tests", which turns vertical sync off for the player built there.
- **Before a timed run** the main session asks the threads that work on the PC for a quiet window and tells them when it ends. Compiling and untimed tests need no window.

| Milestone | Branch | What Yura sees |
|---|---|---|
| M1: the built game measured | `drawing-speed-m1-player` | The frame times of the built game (a development build, so a little slower than a release) beside the editor's, and no hitch at the first hits |
| M2: what the effects would cost (next, after M3; Task 6 only) | `drawing-speed-m2-draws` | What glow, particles and weather would cost, and pictures to choose from |
| M3: fewer path searches (being built now) | `drawing-speed-m3-paths` | Large fights with archers without spikes. One task, a PR of its own because it changes movement and nothing that is drawn |

## Review focus

1. A speed player that reads or overwrites the player's real save. → Task 1.
2. A normal test run or a normal build that turns into a speed player by itself. → Task 1.
3. The window hidden or unfocused, or vertical sync on, during a timed run: the numbers would be the monitor's. → Task 1.
4. Prewarmed numbers or effects seen for a frame, or left on the screen. → Task 3.

---

## M1: the built game measured

### Task 1: The rendered speed tests in a player build

**Reviewers:** architecture, performance
**Read:** guidelines performance-tests, testing, structure; architecture measurements.md (the header and the brawl's newest entries)

**Files:**
- Create: `tools/run-player-speed.ps1`; an editor-only build modifier in `Assets/_Pit/Scripts/Build/` or in an editor test assembly, wherever its references allow; a run callback in `Assets/_Pit/Tests/PlayMode/`.
- Modify: `Tests/PlayMode/RenderedFrames.cs`, `GameScenes.cs`; `.gitignore` if the build's folder isn't covered; guidelines performance-tests.md; `CLAUDE.md` (the third clone, the script).

**Produces:** `tools/run-player-speed.ps1 -Filter <regex> [-Width 1920] [-Height 1080] [-SkipBuild]`. It builds a Windows test player into `Builds/Speed/`, runs it, and prints the tests' `[Perf]` lines and the passed and failed counts from `TestResults/player.xml`.

- [ ] **Step 1: the build.** An `ITestPlayerBuildModifier` (Test Framework manual, "Split build and run") that acts only when the editor was started with `-pitSpeedPlayer <folder>`: no `AutoRunPlayer`, the location set, still a development build (`Pit.Tests.PlayMode` needs `DEVELOPMENT_BUILD`). Without the argument it changes nothing: a test on the options it returns in both cases. The filter is fixed when the player is built, so `-SkipBuild` refuses another filter than the last build's.
- [ ] **Step 2: the run.** The script starts the player with `-pitSaveDir` (an emptied scratch folder; `GameScenes.UsesScratchSave` already reads it), the window's size, windowed, a log file and `-pitResults <file>`. A run callback writes the results' XML there and quits; without `-pitResults` it does nothing. The script fails when no test ran, when the player ends without results, and after a time limit.
- [ ] **Step 3: honest frames.** In a player the game's camera draws to the window by itself, so `RenderedFrames` must not render it a second time: there it only waits for the frame, and asserts that the window has the set's size. During a set `vSyncCount` is 0, `targetFrameRate` -1 and `runInBackground` on, all restored after. The window has one size, so a player run takes only the fixture of that size: the fixtures' names hold it (`WallDenseFieldTests(1920,1080)`), the script adds it to the filter, and a fixture of another size ignores itself in a player. A second size is a second run. In the editor nothing changes.
- [ ] **Step 4: what the time goes to.** The player's printout adds, from `FrameTimingManager`, the main thread, the render thread and the graphics card per frame (check on its manual page that development builds have it on), and names the graphics API, the threading mode and the scripting backend.
- [ ] **Step 5:** `WallDenseMap_50Hitting` runs in the player at 1920×1080 and prints all of this; the same test through `tools/run-editmode-tests.ps1` still passes. Revert the shader prefiltering fields a build rewrites in the URP and project settings; the script warns when they changed.
- [ ] **Step 6: commit** `test: the rendered speed tests run in a player build`.

### Task 2: The built game's numbers

**Reviewers:** design, performance
**Read:** guidelines performance-tests

**Files:** Modify: `docs/architecture/measurements.md`; this plan (M2's order).

- [ ] **Step 1:** in a quiet window, one commit, player and harness in turn, two runs each: the brawl, 250 humanoids, the rats, the big field as played, the village with 40 walkers; 1920×1080.
- [ ] **Step 2:** write down for each: tick and other frames on average and p99, the main thread, the render thread, the graphics card, draw calls, the first hits' frame, the entry into the field.
- [ ] **Step 3:** say beside them that a development build carries the profiler's cost; from the markers, name the five largest costs of a brawl frame in the player.
- [ ] **Step 4: decide with them.** What limits the frame (main thread, render thread or graphics card) sets M2's order. If the brawl is at 12 ms or less in the player already, say so to Yura and ask which of M2's tasks are still worth doing.
- [ ] **Step 5: commit** `docs: the frame times of a player build`.

### Task 3: No hitch at the first hits

**Reviewers:** architecture, performance
**Read:** guidelines presentation-rules, views-and-maps; architecture presentation-units-and-world.md (hit effects and numbers)

**Files:**
- Modify: `Presentation/ViewPool.cs`, `Presentation/Hits/HitNumbers.cs`, `HitEffects.cs`, `PresentationConfig.cs` and its asset, and what starts the presentation.
- Test: `Tests/EditMode/Presentation/HitNumbersTests.cs`, `HitEffectsTests.cs`, a new `ViewPoolTests.cs` if there is none.

**Produces:** `ViewPool<TView>.Prewarm(int count)`: makes views until the pool holds `count` hidden ones, never fewer than before. `PresentationConfig.HitNumberPrewarm` and `HitEffectPrewarm` (at least 0, the second at most `HitEffectMax`), checked where the config's other fields are.

- [ ] **Step 1: failing tests.** `Prewarm_MakesHiddenViews_GetTakesThem` (no view is created by the next `count` calls of `Get`); `Prewarm_Twice_KeepsCount`; `Dispose_AfterPrewarm_DestroysAll`; for both classes: after the start, as many numbers or effects at once as the config prewarms create no object, and none is active or drawn before the first hit.
- [ ] **Step 2:** implement. The pools are filled once, at the game's start and **not** at the entry into a location, which is near `EntryCeilingMs` already. A number's text is laid out once while hidden, so the font's code and mesh are ready. The flash's and the numbers' shaders are warmed at the same moment.
- [ ] **Step 3: measure** the first hits' frame of `WallDenseMap_50Hitting` before and after, in the player and in the harness (about 62 ms in the harness, `measurements.md`). Aim: under two frames at 60 a second. What is left is named by marker.
- [ ] **Step 4: commit** `feat: the first hits of a session cause no hitch`.

---

## M2: what the effects would cost (outline)

The next milestone, after M3; Task 6 is its only task. Detailed then, with Task 2's numbers, after asking Yura.

**[builder]** The built game meets the 12 ms aim (Task 2; the harness, where the aim was set, still reads about as before; `measurements.md`, the drawing worst case). Task 6 is still needed before the effects are built, since only it shows whether they fit. It also answers a question the postponed merging of the unit layers depends on: whether an item's glow can travel with the sprite's vertices or be a material shared by all glowing layers (the roadmap's "Humanoid crowd draw cost").

Before its first measurement `WallDenseFieldTests` gives its walk orders by tick, not every 120 frames (`OrderFrames`): faster frames now bring more orders per tick, which hides part of a drawing gain.

### Task 6: What glow, particles and weather would cost (a probe, thrown away)

- 50 characters in full gear in the brawl, each with glowing layers, a trail and particles, drawn in the ways worth comparing; particles for all of them from one system with one common cap, as `HitEffectMax` caps the effects.
- Bloom over the whole screen beside a glow drawn into the sprites: the cost, and a picture of both for Yura, since bloom may blur the pixel art.
- Weather, in the same brawl: heavy rain and a blizzard (the most particles), fog and cloud shadows (layers over the whole screen, so the graphics card's time is measured too), each alone, and the worst pair at night together with the glowing gear. Weather particles live around the camera, so their number depends on the screen and not on the map, and they have a cap of their own: a storm must not take the particles away from the gear, nor the other way round.
- Night decides how glow is drawn: glowing gear and fireflies must shine through the darkness, while units, numbers and the health bars stay readable. So the probe compares a dark layer with the glow drawn above it with URP's 2D lights, and Yura sees a picture of both.
- The result: numbers, one recommended way, and the design document updated with what Yura picks. The effects themselves are not built here.
- If the chosen way changes the render target's format or its anti-aliasing, `HitPipelines` must be recorded again (`docs/architecture/presentation-units-and-world.md`).

## M3: fewer path searches

Starts after Plan 06 M8, which changes `UnitMovementSystem` in three tasks. Written against M8's branch (89e92a5a).

### Task 7: Search again only when needed

**Files:**
- Modify: `Assets/_Pit/Scripts/Sim/Movement/UnitMovementSystem.cs` (its summary too), `MoveComponents.cs` (`PathState`), `MovementRules.cs` (the comments of `RepathIntervalTicks` and `StuckDistance`), `Scripts/Authoring/SimConfigAuthoring.cs` (the tooltip of `StuckDistance` names partial paths only)
- Test: `Assets/_Pit/Tests/EditMode/Movement/MovementTests.cs`, `Tests/EditMode/Performance/PathRequestReasons.cs`, `CrowdRun.cs` and `StressTests.cs`
- Docs: `docs/design/world-and-locations.md` (the paragraph on path searches), `guidelines/movement.md` (the entries on smoothing and on partial legs), `measurements.md`, `roadmap.md`

**Reviewers:** architecture, design, performance

**The rule.** Today a unit on a complete path searches the whole path again at every `RepathTick` (every `RepathIntervalTicks`), although its target stands. In the walled crowd with bows 92 % of the requests are such repeats, and the ticks where they land together make its p99 of about 19 ms. The walls of a location never change, so the way toward a standing target stays the shortest one; a repeated search only smooths it again from where the unit is now, which can straighten it a little around walls. At `RepathTick` a complete path is searched again only when:

1. the target is farther than `WaypointReachDistance` from `PlannedTarget`. It moved, though less than `RetargetDistance`: the last waypoint follows it, and without a new search the last leg could end up behind a corner. This stays as often as it is today;
2. or the unit is stuck: `MovementRules.IsStuck`, the way left shrank by less than `StuckDistance` since the last check, as on a partial path. That covers a wall in the way and bodies in the way;
3. or a wall is between the unit and its next waypoint: a ray from its center, without a body's width, so a wide body that touches a wall isn't taken for blocked. It covers a unit that other bodies shoved around a corner: it slides along the wall and seems nearer. Cast only when neither 1 nor 2 has made the search due, and on complete paths only.

At `RepathTick` a unit also leaves out waypoints it has passed, without a search, because the search that used to do it is gone:

- a wide body (radius 0.5 or more) whose center is in the cell of its next waypoint drops it when another follows, before the stuck check. A wall beside the way holds it off the cell's center, and a slowed one, whose step is shorter than that, would be stuck at every cell;
- a unit on a complete path that gets on drops its next waypoint when its body has a clear way to the one after it (one sweep; the ray of 3 only when that way isn't clear). Bodies may have shoved it past a corner, and it would turn back.

And once at once, in the first free step after a push or a charge: the way left is measured straight to the next waypoint, walls ignored, so a unit thrown across a corner may seem nearer although a wall is now between. This holds for partial paths too.

Otherwise only the check moves on (`RepathTick`, `ProgressRemaining`), without a search.

**What must stay as it is:**
- A failed search (`PathFailed`) is tried again at `RepathTick`: `DroppedTarget.HoldTick`, `AutobattleTargets` and `ManualOrders` count on it.
- A target farther than `RetargetDistance` from the planned one is searched at once, before `RepathTick`.
- Partial paths: the leg's middle, its end and the same-end guard (now in `CheckPath`, one method for both kinds of path).
- A held unit (a swing, a stun, a push, a charge) returns before all of this. After a swing or a stun a unit that got no nearer counts as stuck at the next check and searches once.
- A wide body that a wall holds off its next waypoint gets on without standing: at `RepathTick` it drops that waypoint when it is in its cell and another follows, so a slowed one is no slower than with the timer's searches (`WideEnemy_*` in `MovementTests`; `guidelines/movement.md`).
- The order of the units, and the check and the search sharing one write of `PathState`, so the result stays deterministic.

**Interfaces:** `PathState.ProgressRemaining` now belongs to complete paths too, set after every search that found a path. The progress check is one method for partial and complete paths, `CheckPath`. No new config field: `StuckDistance` and `WaypointReachDistance` have the meaning needed. `PathRequestReasons.Requests.Interval` splits into `IntervalStuck` (no progress) and `IntervalTargetShifted` (the target moved, but less than `RetargetDistance`); a request that is both counts as shifted. `IntervalWallInTheWay` is the third rule's, and `IntervalProgressing` (nothing but the timer asks) must be 0 after the change.

- [x] **Step 1: count first.** Before the change, split the interval requests of `WalledLocations_500Units_WithBows`, of the melee run in `WalledLocations_ArchersAgainstMelee_BySystem_Printed` and of `BigField_Archers` (which records no reasons yet: add them) into: progressing with a standing target (these go), a shifted target, a stuck unit. A complete path stores no way left before the change, so the counter works it out itself from the positions and the waypoints at the last search. If fewer than half of the first crowd's requests would go, stop and write to the main session.
- [x] **Step 2: failing tests** in `MovementTests`, on a complete path:
  - `CompletePath_StandingTarget_NoTimerSearch`: a free walk on open ground over three intervals makes no search after the first and arrives, in as many ticks as before the change.
  - `CompletePath_Stuck_SearchesAgainOnTimer`: a unit held in place by `Teleport` searches at each `RepathTick`.
  - `CompletePath_TargetShifted_SearchesAtRepathTick`: a target moved by more than `WaypointReachDistance` and less than `RetargetDistance` is searched at `RepathTick`, not sooner.
  - `CompletePath_TargetShiftedBehindCorner_Arrives`: the same around the end of a wall; the unit gets there.
  - `CompletePath_PushedBehindWall_FindsItsWay`: a unit put on the other side of a wall in the middle of its walk, where it still seems to get on, searches at the next `RepathTick` and arrives.
  - `WideEnemy_AlongWall_SearchesOnce`: a wide body pressed against a wall all along its walk makes no search after the first.
  - `WideEnemy_SlowedAlongWall_DropsWaypointsItCannotReach`: the same walk, slowed so that its step is shorter than the distance the wall holds it off, takes no more ticks than with the timer's searches, on a partial path too.
  - `NarrowUnit_InWaypointsCell_KeepsTheWaypoint`: a narrow unit in its next waypoint's cell at `RepathTick` doesn't drop it by that.
  - `CompletePath_ShovedPastCorner_DropsTheCorner`: a slowed unit put a tile past the corner on its way takes no more ticks than with the timer's searches, without a search.
  - `PartialPath_PushedNearItsStart_KeepsItsMiddle`: a push near the start of a leg, whose search finds the same end, leaves the leg its search at the middle.
  - `Push_AcrossACorner_SearchesInTheFirstFreeStep`: a real `Push` (not `Teleport`) throws a walking unit across the end of a wall; it searches in its first free step and arrives. The same on a partial path, and after a charge that broke off.
  - `CompletePath_BlockedByStandingUnit_KeepsSearching`: no arrival is needed, but the unit is never left without a path or an intent.
  - `NoPath_NotSearchedAgainBeforeRepathInterval` gains the retry at `RepathTick`, if no test holds it yet.
- [x] **Step 3:** implement. The way left is measured only in a tick where a check can pass: at `RepathTick`, or on a partial leg from `RepathIntervalTicks` after its search on, when its middle may be reached.
- [x] **Step 4: the affected EditMode tests:** Movement, AI, Combat, Performance's counters, and `Balance` and `Integration` (a change to every unit's walk changes what they play). A test that expects exact ticks or positions is changed only after its new value is understood and written into the report.
- [x] **Step 5: measure**, before and after in turn, in a quiet window: `WalledLocations_500Units_WithBows`, `WalledLocations_500Units`, `OneCrowdedLocation_200Units`, `BigField_Archers`, with requests and closed cells a tick, the requests by reason and the p99. Also the ticks a long walk around walls takes (at most 2 % more than before), the ticks of the `WideEnemy_*` walks, and how many enemies reach their target in the first 100 ticks, so that a saving isn't units standing about. In the built game: the brawl's p99 of the tick frames.
- [x] **Step 6: commit** `perf: a path is searched again only when its target moves or the unit is stuck`.

**Review focus:** a unit that stands for good where today's timer would have freed it; a target that creeps (many small moves, none over `RetargetDistance` from the planned point); a slowed unit whose progress in one interval is less than `StuckDistance`; the last waypoint of a shifted target behind a wall; ticks where many searches still land together after a group order.

**Left out on purpose:** skipping the search of a stuck unit that hasn't moved since its last one. The search would give the same path, but waypoints it passed are gone from the unit's own, so a unit pushed back behind a corner would never be freed. If Step 1 shows that stuck units make most of what remains, that is a task of its own.

## Out of this plan

Tasks 4 (the unit layers drawn merged) and 5 (the ground, the atlas), postponed: the roadmap's tech debt ("Humanoid crowd draw cost", "Map tile atlas" and the two entries after it). The cheaper steps of "Humanoid crowd draw cost" (pooled effects hidden by `enabled`, no effects started outside the view), views for units off the screen, freezing locations without a group, larger maps, a release build profile: they stay in the roadmap.
