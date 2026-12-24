# Drawing speed: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** Yura agreed to the order and to start (2026-12-24). M1 is done (2026-12-24, PR #93). M3 (Task 7) is done (2026-12-24, PR #96). M2 (Task 6, the probe) is done (2026-12-24, PR #99): the planned effects fit into the frame; the numbers and the way to draw each are in `docs/architecture/measurements.md`, "What the planned effects cost". Tasks 4 and 5 are postponed (Yura, 2026-12-24; the roadmap's tech debt), so the plan is done.

**Goal:** know how fast the built game is, and keep the biggest brawl fast enough for what comes on top of it: new classes, gear and locations, and later glowing gear, trails, particles and weather.

**Architecture:** first a way to run the rendered speed tests in a player build, since every number so far comes from the editor's batchmode. Then fewer path searches in movement (M3), and a probe, thrown away, of what the later effects would cost. Presentation and tests only, except M3.

**Tech Stack:** Unity 6.6, URP 2D, Unity Test Framework (its locked version), VContainer.

**Spec:** two entries this plan took over from the roadmap's tech debt, where they no longer stand (repeated path searches toward a standing target; the prewarming of `HitNumbers` and `HitEffects`); `docs/architecture/measurements.md`; `docs/design/character-graphics.md`, Planned: glowing gear; `docs/design/interface-and-graphics.md`, Planned: weather and night.

## Why the player comes first

The batchmode editor draws without a render thread (`kGfxThreadingModeNonThreaded` in its log, `measurements.md`), so there the main thread also hands every draw to the driver. A Windows player has a render thread by the project's settings (`m_MTRendering: 1`). So a draw call may cost the player's main thread much less than the tests say, and the simulation and the presentation's own work may matter more. What M2 holds was decided by Task 2's numbers, not by this plan.

## Decisions

- **[Yura, 2026-12-24]** Existing slowness is not left to pile up under new features. The order: measure the built game, cheaper drawing, the hitch of the first hits, fewer repeated path searches.
- **[Yura, 2026-12-24]** Later effects to keep in mind: visual effects on the map; at high enhancement levels of some items glowing gear and weapons, glowing trails behind the character, particles around it; weather with effects of its own (rain, snow, fog, cloud shadows, night with fireflies: `docs/design/interface-and-graphics.md`, Planned: weather and night). **[builder]** Weather lies over the whole screen and comes on top of a brawl, so the brawl's spare time has to hold both.
- **[builder; agreed by Yura]** So a character's gear is **not** baked into one sprite: each item must be able to glow alone. The roadmap's last step of "Humanoid crowd draw cost" falls away.
- **[builder; agreed by Yura]** The aim for the biggest brawl (`WallDenseMap_50Hitting`, tick frames on average, 1920×1080) is about **12 ms** (16.0 to 16.4 in `measurements.md` on 2026-12-23; about 15 in the living world thread's comparison that night, whose entry comes with its branch), to leave room for those effects. An aim, not a ceiling: no test holds it, and `FrameCeilingMs` stays.
- **[builder]** A change that is not shown to be faster is reverted, and its numbers are written down.
- **[Yura, 2026-12-24]** Glowing items look as in Task 6's way (b), with a pool of light on the ground at night, without bloom (chosen on the pictures of Step 3).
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
| M2: what the effects would cost (done; Task 6 only) | `drawing-speed-m2-effects-probe` (never merged), `drawing-speed-m2-effects-cost` (the result, docs only) | What glow, particles and weather would cost, and pictures to choose from |
| M3: fewer path searches (done, PR #96) | `drawing-speed-m3-paths` | In large fights with archers the spikes are about halved. One task, a PR of its own because it changes movement and nothing that is drawn |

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

## M2: what the effects would cost

Done (the Status line). Task 6, written in detail below, was its only task.

**[builder]** The built game meets the 12 ms aim (Task 2; the harness, where the aim was set, still reads about as before; `measurements.md`, the drawing worst case). Task 6 is still needed before the effects are built, since only it shows whether they fit. It also answers a question the postponed merging of the unit layers depends on: whether an item's glow can travel with the sprite's vertices or be a material shared by all glowing layers (the roadmap's "Humanoid crowd draw cost").

For its measurements the probe's `WallDenseFieldTests` gave its walk orders by tick, not every 120 frames (`OrderFrames`): faster frames now bring more orders per tick, which hides part of a drawing gain. On `main` the orders still go by frames (the roadmap's tech debt from this plan).

### Task 6: What glow, particles and weather would cost (a probe, thrown away)

Written in detail 2026-12-24, after Yura kept it (above).

**The question:** do glowing gear, trails, particles, weather and night fit into the built game's frame together, and which way of drawing each should the later plans build? The effects themselves are not built here, and no probe code is merged.

**What it runs in:** the brawl of `WallDenseFieldTests` at 1920×1080 in the built game (`tools/run-player-speed.ps1`), 50 characters in full gear among 250 units. The aim: the brawl with everything on stays at or under 12 ms on tick frames on average (today about 7.4 ms, its p99 11 to 12, `measurements.md`; the p99 stands beside every average), and the graphics card's time is given for every way, since Yura's card is faster than many.

**Files:** all on the branch `drawing-speed-m2-effects-probe`, which is never merged:
- `Assets/_Pit/Scripts/Presentation/EffectsProbe/`: one small class for each way below, switched on and off while the game runs, and their shaders.
- `Assets/_Pit/Tests/PlayMode/EffectsProbeTests.cs`: takes the brawl's setup and measures the ways in turn, one test for each row of the table with a `Timeout` of its own. Walk orders go by tick, not by frame, or a slower way would get fewer path searches per tick and look cheaper than it is.
- Changed on that branch only: `Plant.shader` and `SpriteFlash.shader` (the glow; a shader of its own would break the batches, and a glow in the first alone would go out at every hit), `Pit.Presentation.asmdef` and the test one (URP's assemblies), URP's global settings (below), `tools/run-player-speed.ps1` (passes a way on to the player).

It is a probe, so it needs no failing tests first, no config fields and no content; numbers stand in the code. **Reviewer:** performance, on the way of measuring, before the timed run.

**Known before it starts:**
- A value per sprite without a material or a property block of its own: `SetShaderUserValue(SpriteRenderer, uint)`, 32 bits, read in the shader as `unity_RendererUserValue` ([script reference](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/u2d/spriterendererdataaccessextensions/setshaderuservalue), [manual](https://docs.unity.com/en-us/engine/6000.6/manual/materials-and-shaders/shaders/renderer-shader-user-value/intro)). The manual says it doesn't interfere with batching and doesn't name the SRP Batcher, so the draw calls are counted.
- The main scene has no 2D light, its camera allows HDR and has no post-processing. The units' and plants' shaders are lit by the 2D lights already (`CommonLitFragment`), and `SpriteFlash` mixes its color in after them: a glow added at the same place shines in the dark by itself.
- That value isn't serialized: a view that gets new gear gets it again.
- **A build leaves out the shader variants of 2D lights that no built scene uses, and of post-processing that no profile uses** (`m_Strip2DUnusedVariants` and `m_StripUnusedPostProcessingVariantsAndResources` are 1 in the list of `UniversalRenderPipelineGlobalSettings.asset`; [manual](https://docs.unity.com/en-us/engine/6000.6/manual/render-pipelines/universal-render-pipeline/urp-reference/urp-global-settings)). A light or bloom switched on by code would then draw nothing and seem free. So both switches are off on the probe's branch before the first build, shaders that only code uses (halo, particles, weather) lie in a `Resources` folder there, and Step 6 says what the real effects need instead: a light in a built scene, a profile with bloom.
- Bloom works on what is brighter than its `Threshold` (0.9 by default, a gamma value); `Filter`, `Downscale` and `Max Iterations` are its cheaper settings ([manual](https://docs.unity.com/en-us/engine/6000.6/manual/post-processing-and-full-screen-effects/urp/effect-list/bloom)). The threshold has a soft knee of half its linear value (read in the package's sources), so at 0.9 the pixel art itself blurs: the probe takes about 1.4, where bloom starts just over the art's white, and a glow well above it.
- 2D lights cost by blend style, by the light texture's scale (half the screen here) and by groups of sorting layers with different lights ([manual](https://docs.unity3d.com/6000.4/Documentation/Manual/urp/2d-lights-optimize-methods.html), the page of 6000.4). So: one blend style, no normal maps, no shadows, the same lights on `Ground` and `Units`, and a white global light of its own on `Overlay`, so that the bars and numbers stay as bright as by day: once any 2D light exists, a layer without one is drawn black (read in the package's sources, 2026-12-24). It costs one more batch and light texture.

**The ways to compare:**

| What | Ways | Load |
|---|---|---|
| Glow of an item | (a) its own pixels brightened in the shader, the color in the user value; (b) = (a) and a soft halo sprite right behind each glowing layer, within the unit, blurred from its sheet when the game starts; (c) = (a) brighter than white, and bloom, threshold as above, with the default settings and with the cheapest (`Kawase`, `Quarter`, 3 iterations); its "nothing" is post-processing on with bloom at 0, and that against post-processing off is a pair of its own | 50 characters with 2 glowing layers (weapon, armor), then with 6 (all gear) |
| Trail | (a) a `TrailRenderer` for each character; (b) fading copies of the weapon's sprite, pooled | 50 characters, all moving |
| Particles round a character | (a) one system for all, over the units; (b) two for all, one behind the units and one over them; (c) one for each character, sorted with it (expected about 50 draws more; the first to go if time is short) | 1,000 and 4,000 alive in all |
| Rain, snow | (a) one particle system round the camera; (b) one mesh of quads that the vertex shader moves by the time, nothing on the processor | 1,500 and 5,000 on the screen |
| Fog, cloud shadows | One quad over the screen each, noise fixed to the map, not to the camera | Fog of two layers; shadows of one |
| Night | (a) a dark layer over `Units`, with every glow drawn again above it; (b) a global 2D light and a point light for each glowing character; (c) the global light alone, with halo sprites in place of the point lights | 50 point lights, then 100 (fireflies) |

Expected, to be proven or not: night (b) or (c), because in (a) a glow drawn above the dark layer also shines through the trees and walls in front of its owner. One timing and one picture of (a) are enough.

Everything moves and is drawn by whole art pixels, as the wind and the plants do; only the `TrailRenderer` is a smooth ribbon, which its picture must show. The gear's particles and the weather's have a cap each, so neither takes from the other.

- [ ] **Step 1: the glow's user value.** Way (a) on 50 characters: count draw calls and SetPass calls with it and without, in the built game. If either grows, say so before going on: the other ways build on it. Also say whether sprites with different values would still merge as the shadows do (`UnitViewFactory`, `_merged`); that decides what the postponed Task 4 may do later.
- [ ] **Step 2: the ways of the table,** each with its switch. Look at each once on a screenshot **from the built player, never from the editor**, so that no timed run measures something that isn't drawn. By day and by night the bars and numbers have the same pixels.
- [ ] **Step 3: pictures for Yura,** from the built game, paused at one moment of the brawl, at `DefaultZoom`, as PNG at 1920×1080: no effects; glow (a), (b), (c); the same three at night; night (a), (b) and (c); heavy rain, blizzard, fog, cloud shadows; a storm at night with glowing gear. And two films of 4 seconds at 30 frames a second, stepped by `Time.captureDeltaTime`, the wind calm (it goes by real time and would jump), as numbered pictures: trails and particles by day, the storm at night. Copy them out of `Builds/Speed` before the next build deletes them. They go to the main session by the usual way; it makes the films and shows them to Yura.
- [ ] **Step 4: the timed run,** in two quiet windows of about 45 minutes, split by the table's rows (`-TimeLimitSeconds 5400`), after the pictures of Steps 2 and 3, which alone prove that a layer, a light or the weather's mesh is drawn:
  - Per way, nothing against the way in turns, in the order A B B A, at least 8 turns a side, and nothing against nothing once. The first 30 frames after a switch don't count. The standard error is taken over the turns' means: frames that follow each other are not independent.
  - "Nothing" already holds the shaders' new branch, so it is compared once with the unchanged shaders, in separate processes.
  - The load is really there: `maxParticles` above it, a switched-on system given one lifetime to fill, and the fewest particles, trails, halos and lights in any measured frame asserted and printed, the weather's those on the screen. A `TrailRenderer` has no trail behind a standing character, so of its 50 at least 25 must be alive.
  - **The graphics card** lowers its clock when it has little to do, and its time was known for only two thirds of the brawl's frames (`measurements.md`). So its clock is noted before and after, its time comes as the turns' difference with the standard error, and each layer over the whole screen is also drawn 8 times over and the difference divided by 8. If the clock moves, only an order of magnitude is given, or the main session asks Yura for the driver's full power mode in the "Pit speed tests" profile.
  - Halos, lights and particles once more at `DefaultZoom`, the 50 characters walked onto that smaller screen first, for the card only: there they cover four times the pixels they do at `MaxZoom`.
  - Then everything together: glow, trails and particles with heavy rain and with a blizzard, at night with fog, in the ways that were cheapest and again in the ways that look best.
  - For each: tick frames and other frames (average, p99), main thread, render thread, graphics card, draw calls, SetPass calls, `GC Allocated In Frame`.
- [ ] **Step 5: the first frame** in which each effect shows, one build, the way passed on the command line, at least four processes for each way in mixed order, the state of the pipeline cache named as in Task 3: a storm that starts or a first glowing sword must not hitch as the first hits did (Task 3). Name which pipelines are new, and whether the render target's format changes (probably not, HDR is on already): then `HitPipelines` must be recorded again when the effects are built (`presentation-units-and-world.md`).
- [ ] **Step 6: the result,** on a branch of its own, `drawing-speed-m2-effects-cost`, docs only: the numbers in `measurements.md`; one recommended way for each row here, with the caps it allows; after Yura has seen the pictures, what Yura picks in `character-graphics.md` and `interface-and-graphics.md`. The probe's code is saved as a patch in the project files, then its branch is deleted.

**Done when** each row has a number, a picture and a recommendation. A way that fails to work within about an hour is reported as such and left out.

## M3: fewer path searches

Starts after Plan 06 M8, which changes `UnitMovementSystem` in three tasks. Written against M8's branch (89e92a5a).

### Task 7: Search again only when needed

**Files:**
- Modify: `Assets/_Pit/Scripts/Sim/Movement/UnitMovementSystem.cs` (its summary too), `MoveComponents.cs` (`PathState`), `MovementRules.cs` (the comments of `RepathIntervalTicks` and `StuckDistance`), `Scripts/Authoring/SimConfigAuthoring.cs` (the tooltip of `StuckDistance` names partial paths only)
- Test: `Assets/_Pit/Tests/EditMode/Movement/MovementTests.cs`, `Tests/EditMode/Performance/PathRequestReasons.cs`, `CrowdRun.cs` and `StressTests.cs`
- Docs: `docs/design/world-and-locations.md` (the paragraph on path searches), `guidelines/movement.md` (the entries on smoothing and on partial legs), `measurements.md`, `roadmap.md`

**Reviewers:** architecture, design, performance

**The rule.** Today a unit on a complete path searches the whole path again at every `RepathTick` (every `RepathIntervalTicks`), although its target stands. In the walled crowd with bows 92 % of the requests come at that interval (85.0 % of all from a unit that gets on toward a standing target, 6.8 % toward one that shifted a little), and the ticks where they land together make its p99 of about 19 ms. The walls of a location never change, so the way toward a standing target stays the shortest one; a repeated search only smooths it again from where the unit is now, which can straighten it a little around walls. At `RepathTick` a complete path is searched again only when:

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

- [ ] **Step 1: count first.** Before the change, split the interval requests of `WalledLocations_500Units_WithBows`, of the melee run in `WalledLocations_ArchersAgainstMelee_BySystem_Printed` and of `BigField_Archers` (which records no reasons yet: add them) into: progressing with a standing target (these go), a shifted target, a stuck unit. A complete path stores no way left before the change, so the counter works it out itself from the positions and the waypoints at the last search. If fewer than half of the first crowd's requests would go, stop and write to the main session.
- [ ] **Step 2: failing tests** in `MovementTests`, on a complete path:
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
- [ ] **Step 3:** implement. The way left is measured only in a tick where a check can pass: at `RepathTick`, or on a partial leg from `RepathIntervalTicks` after its search on, when its middle may be reached.
- [ ] **Step 4: the affected EditMode tests:** Movement, AI, Combat, Performance's counters, and `Balance` and `Integration` (a change to every unit's walk changes what they play). A test that expects exact ticks or positions is changed only after its new value is understood and written into the report.
- [ ] **Step 5: measure**, before and after in turn, in a quiet window: `WalledLocations_500Units_WithBows`, `WalledLocations_500Units`, `OneCrowdedLocation_200Units`, `BigField_Archers`, with requests and closed cells a tick, the requests by reason and the p99. Also the ticks a long walk around walls takes (at most 2 % more than before), the ticks of the `WideEnemy_*` walks, and how many enemies reach their target in the first 100 ticks, so that a saving isn't units standing about. In the built game: the brawl's p99 of the tick frames.
- [ ] **Step 6: commit** `perf: a path is searched again only when its target moves or the unit is stuck`.

**Review focus:** a unit that stands for good where today's timer would have freed it; a target that creeps (many small moves, none over `RetargetDistance` from the planned point); a slowed unit whose progress in one interval is less than `StuckDistance`; the last waypoint of a shifted target behind a wall; ticks where many searches still land together after a group order.

**Left out on purpose:** skipping the search of a stuck unit that hasn't moved since its last one. The search would give the same path, but waypoints it passed are gone from the unit's own, so a unit pushed back behind a corner would never be freed. If Step 1 shows that stuck units make most of what remains, that is a task of its own.

## Out of this plan

Tasks 4 (the unit layers drawn merged) and 5 (the ground, the atlas), postponed: the roadmap's tech debt ("Humanoid crowd draw cost", "Map tile atlas" and the two entries after it). The cheaper steps of "Humanoid crowd draw cost" (pooled effects hidden by `enabled`, no effects started outside the view), views for units off the screen, freezing locations without a group, larger maps, a release build profile: they stay in the roadmap.
