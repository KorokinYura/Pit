# Pit: measured performance numbers

One line a test: its ceiling, the last value, when and on which commit, under what conditions; then what the numbers mean for later work. A new measurement replaces its test's line; the old one stays in git (every older run: `git show 061554ec:docs/architecture/measurements.md`). What a test sets up stands in its code and in `guidelines/performance-tests.md`.

- Everything is measured on Yura's PC. "Harness" is `tools/run-editmode-tests.ps1` (`-Filter Pit.Tests.Performance`, or `-Platform PlayMode` for the rendered tests, editor closed), "built game" is `tools/run-player-speed.ps1 -Filter <regex>`. The two don't compare.
- Only runs of the same day, in turn on one quiet PC, compare: the noise from day to day is larger than most changes.

## The drawing worst case (`WallDenseFieldTests`)

Frame times are tick frames average / p99, other frames average / p99, ms, on Yura's PC. "Harness" is `tools/run-editmode-tests.ps1 -Platform PlayMode`; "built game" is `tools/run-player-speed.ps1`.

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `WallDenseFieldTests.WallDenseMap_250Units_FrameUnderCeiling` (rats) | `FrameCeilingMs` 16.67, `TickFrameP99CeilingMs` 38 | harness 13.09 / 20.65, 9.82 / 12.51 | 2026-12-24, 3f1833a6 | 1920×1080, full PlayMode suite, before the water was merged |
| `WallDenseFieldTests.FieldBorder_250Humanoids_Printed` | printed | tick average / p99: 14.77 / 22.83 at 1920×1080, 14.32 / 20.75 at 640×480 | 2026-12-27, after be817575 | harness, the rendered tests in one run |
| `WallDenseFieldTests.FieldBorder_50Hitting_Printed` | printed | tick average / p99: 16.47 / 23.49 at 1920×1080, 16.47 / 24.58 at 640×480 | 2026-12-27, after be817575 | same run |
| `WallDenseMap_50Hitting` alone, the first hits' two frames | aim: under 33.3 | frame that shows the hits / next: built 14.56 ± 0.38 / 11.47 ± 1.81; harness 34.36 ± 1.28 / 17.63 ± 0.41 | 2026-12-24, on 0c1050c7 with the pools and the pipelines' warm-up | 1920×1080, 50 hit at once, four runs of each |
| Entry into the field (`BigFieldTests` switch back) and `Pit.HitPrewarm.Start` | - | worst frame built 76.40 and 77.11, harness 131.54 and 142.56; prewarm built 60.71 and 56.58, harness 60.94 and 65.30, later 69.43 to 76.19 | 2026-12-24, 0193cc69 | the five-scene runs |

Built game beside harness, two runs of each (2026-12-24, 0193cc69, 1920×1080, before the water), tick frames average / p99, run 1; run 2:

| Scene | Built game | Harness |
|---|---|---|
| Brawl (`WallDenseMap_50Hitting`; ceilings 16.67 and 35; its screen has since moved to a dry one) | 7.45 / 11.89; 7.35 / 11.23 | 15.79 / 23.80; 16.03 / 25.34 |
| 250 humanoids (same ceilings) | 6.79 / 11.40; 7.12 / 12.49 | 14.93 / 23.68; 14.31 / 22.06 |
| Rats | 6.19 / 11.32; 6.51 / 13.16 | 13.11 / 23.42; 12.70 / 22.68 |
| `BigFieldTests` as played | 3.55 / 6.81; 3.38 / 6.73 | 8.52 / 15.09; 8.37 / 14.24 |
| `Village_40Walkers_FieldFighting` | 3.96 / 6.54; 3.27 / 4.21 | 8.84 / 13.62; 8.68 / 11.97 |

**What it means for later work:**
- The harness's frames are about twice as long as the built game's, 2.0 to 2.4 times on tick frames and 2.3 to 2.5 on the others: its ceilings guard against the game getting slower and don't tell a player's frame time.
- In the built game the main thread limits the frame; in a brawl's tick frame the simulation's fixed step (2.48 ms, `UnitMovementSystem` 1.75 of it) leads, drawing leads in the other frames.
- Walk orders come every 120 frames, so faster frames bring more orders per tick (about 2.5 times as often in the built game): its crowds' p99 and worst frames compare neither with the harness nor with play, and movement's place among the costs isn't settled until orders go by tick.
- A graphics driver that forces vertical sync holds the built game at 16.7 ms a frame; such a run's frame times say nothing, and its card's time reads high (2.87 ms against 1.43).
- The pools take about 28 ms off the first hits' frame in the built game; the pipelines' warm-up (`HitPipelines.WarmUp()`) takes 2.37 ± 0.54 ms more off with Unity's pipeline cache moved aside, so it stays, though no gain is shown with a warm cache.
- `TickFrameP99CeilingMs` 38 looked loose while the rats' p99 was 15.80 to 21.42 ms (to 2026-12-09); since then it has reached 23.42, so the old thought of about 33 ms no longer holds.
- The `FieldBorder_*` cases have no ceiling, and their tick-frame p99 is over 16.67 ms.

## The humanoid crowd

The fixture `WallDenseFieldTests`, harness, tick frames, ms, at 1920×1080 and 640×480. Ceilings: `FrameCeilingMs` = 1000 / 60 (16.67), `HumanoidTickFrameP99CeilingMs` = 35 (1.5 × the largest p99 of the runs that set it, 22.76, rounded up).

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `WallDenseFieldTests.WallDenseMap_250Humanoids_FrameUnderCeiling` | `FrameCeilingMs` 16.67, `HumanoidTickFrameP99CeilingMs` 35 | tick frames average / p99 14.51 / 24.78 at 1920×1080, 14.44 / 21.95 at 640×480; with left Alt held 15.47 and 15.36 on average | 2026-12-27, after be817575 | the redrawn people on one atlas page; `MaxLayeredCharactersOnScreen` layered characters among 250 units |
| `WallDenseFieldTests.WallDenseMap_50Hitting_FrameUnderCeiling` | `FrameCeilingMs` 16.67, `HumanoidTickFrameP99CeilingMs` 35 | average / p99 15.85 / 23.29 at 1920×1080, 15.82 / 25.16 at 640×480, among the other rendered tests; 16.98 (red) in a full suite before (0e950e1f) | 2026-12-27, after be817575 | the fullest screen without water; 24 of the 50 characters with two swords |
| `WallDenseFieldTests.WallDenseMap_50Hitting_ByThePond_Printed` | printed, none [Yura] | average, two runs: 15.99 / 16.07 and 16.01 / 15.96 | 2026-12-24, bc94b3e6 | by the field's far pond, quiet PC |
| `WallDenseFieldTests.WallDenseMap_50Hitting_WithSigns_Printed` | printed | tick frames average / p99 16.65 / 24.71, other frames 12.19 / 16.59; draw calls with / without signs 1878 / 1876 (74924837) | 2026-12-24, 3f1833a6 | 1920×1080, full PlayMode suite, before the waters |
| `WallDenseFieldTests.WallDenseMap_50Hitting_InGrass_Printed` | printed | tick frames' average with / without grass: `MaxZoom` 15.93 / 15.67 (1920×1080) and 15.14 / 15.04 (640×480), default zoom 14.26 / 14.12 and 14.11 / 13.67 | 2026-12-24, a9dcd4ce | quiet PC, one run |
| `WallDenseFieldTests.WallDenseMap_50Hitting_InAFord_Printed` | printed | wading adds 2.42 and 2.70 to a tick frame net; first all-wading frame 70.18 and 52.92 | 2026-12-24, - | 260 units in a planted ford |

**What it means for later work:**
- Sprites outside the SRP Batcher merge in URP with a shared `MaterialPropertyBlock`, as counts show: shadows and bars took the brawl from 2644 to 1872 draw calls at 1920×1080, about 0.9 ms faster (harness, not measured in a player build).
- The block must hold a value (`_DrawnMerged`): with an empty one a renderer whose object was switched off and on is drawn on its own again (bars after left Alt on a paused field: 184 draws against 1).
- Offscreen, 1542 unit layers merged from 1542 draws into 7 (not shipped); bars merge only with both sprites in one atlas (two textures stay 514 draws).
- Don't retry: GPU instancing on the sprites' material (bars stay 514 draws), or a shader copy the SRP Batcher refuses (bars of two textures drawn with the wrong texture).
- A shader of their own on the plants alone breaks the batches (about 85 to 140 SetPass calls more in a crowd), so units and projectiles are drawn by it too (`SortedSpriteMaterial`); the crowd's render still took about 0.2 to 0.4 ms more, cause not proven.
- Short tufts as ordinary `Decor` sprites were too dear (brawl 16.19 to 17.07 ms, red), so they are drawn together (`TuftMesh`); merged shadows and bars pay for the wind, which is not free.
- The tufts as one mesh took 0.1 to 0.27 ms off the camera's render in the brawl, compared across two sessions; in the humanoid crowd nothing past the noise.
- Don't retry: writing the wind's values into the shared material once instead of every frame gains nothing.
- The meadows cost about 0.1 ms in the brawl, and all of the living world's M2 0.2 to 0.4 ms; the grass's press shows nothing on tick frames and 0.3 ms on the others.
- **The ground under the tall grass:** a soil of its own under the meadows on the dark-grass blend tilemap (about 1,700 more tiles) cost the brawl about 1 ms a frame and is gone: the driver made a new resource every frame (why is not proven), so measure before adding many blend tiles.
- Tall grass over a mark is cut by depth: a stencil number of the grass's own doubled the SetPass calls (61 against 31).
- Strips of tall grass cost about 4 µs of render call each, and pressing them through a press texture costs 1.3 to 1.4 ms on the main thread, so bands and a list of stamps are used.
- Water over the whole screen cost 0.57 ms; the brawl's screen with the painted waters spends about 0.45 ms more in the camera render with 26 more draw calls, and where no water is on screen the waters' milestone still costs about 0.5 ms at 1920×1080 and 0.3 at 640×480, not all explained.
- The brawl's screen was over `FrameCeilingMs` with the waters (18.22 and 17.91 in a full suite), so it moved to a dry screen [Yura]; that made nothing faster, and its numbers don't compare with those before.
- The case by the pond has no ceiling [Yura, 2026-12-24].
- Proven to fit: 250 units with `MaxLayeredCharactersOnScreen` layered characters, Yura's limit [Yura]; it costs 0.6 to 1.7 ms per tick frame over the rat crowd, so draw cost needs work mainly if the limit grows (a ~120-character crowd drew about 520 to 700 more draw calls).
- A layer is a `SpriteRenderer` of its own, so layered characters cost draw calls; vertices explain little of the extra cost.
- The 50 arrows are a volley's peak, harsher than play; they add 50 draw calls and about 0.5 to 1.0 ms, within the noise.
- The brawl hits each unit as often as a single sword's swing lands; at double that load it was over the ceiling at 640×480 (16.71 ms).
- The brawl has little room under `FrameCeilingMs` and two runs of one commit differ by up to 1.5 ms: judge a red average on two quiet runs, or against an older commit run in turn with the load logged, before blaming the code.
- On a busy PC two runs a side can differ by half a millisecond or more in one direction every time: compare again, with the split by system, before looking for a cause in the code.

## What the planned effects cost

A probe, no test keeps it; none of it is in the game. 2026-12-24, Yura's PC, built development player, 1920×1080, `MaxZoom`, V-Sync off, card held at 1515 MHz, effects drawn over the brawl; the patch and raw tables are in the project files (`visual-discussion/effects-probe/`, on c7db04ba).

**The way to build each,** with the load that is proven to fit (more needs a new measurement):

| Effect | Way | Proven load |
|---|---|---|
| Glow | The item's pixels brightened in the unit shader, the color in the user value, a halo sprite behind each glowing layer (Yura's look, `docs/design/character-graphics.md`) | 50 characters with 6 glowing items |
| Pool of light at night | A 2D point light for each glowing character, its falloff in steps in the light's picture | 50 with a radius of 1.375, or 100 with half of them a quarter as wide, as fireflies |
| Night | A global 2D light, and a white one on `Overlay`, or the bars and numbers turn black | One |
| Trail | Fading copies of the weapon's sprite, pooled: drawn in whole pixels, and in time not told apart from the ribbon, though with 251 draw calls against 49. The probe's looked too sparse and hard; denser ones are measured again | 50 characters with 5 copies each |
| Particles | Two systems for all characters, one behind the units and one over them; never one for each character | 4,000 alive in all |
| Rain, snow | One mesh of quads that the vertex shader moves; not a particle system | 5,000 on the screen |
| Fog, cloud shadows | One quad over the screen, noise fixed to the map | Two layers; one |

**What it means for later work:**
- Everything together (halos on all six gear pieces of 50 characters, trails, 4,000 particles, night with 50 lights, fog, rain or blizzard of 5,000) adds 1.10 to 1.35 ms to a tick frame: the brawl goes from 7.36–7.99 to 8.46–9.24 ms on average (aim 12), p99 from 11.7–13.0 to 12.8–14.8, the card from 1.27 to 1.98 ms, draw calls from 1826 to 2491, SetPass calls from 59 to 127.
- The cheapest ways together add 0.50 and 0.54 ms.
- A halo glow on 6 items costs 0.46 to 0.58 ms and 350 draw calls; rain or snow as a particle system costs 0.55 to 0.79 ms, as a shader-moved mesh next to nothing.
- Closer (`DefaultZoom`) the card pays little more; what a weak card pays isn't known.
- The glow's color travels free: `SetShaderUserValue` on the item's `SpriteRenderer` adds neither draw calls nor SetPass calls, so no item needs a material or a property block of its own.
- The first frame of a night with lights takes 94 to 95 ms (and 15 ms four frames later), bloom 39 to 42, everything together 102 to 103; warming Unity's pipeline cache alone does not help and the cause isn't found, so look for it first, then draw the night once while the game loads and measure that frame again.
- A build strips the shader variants of 2D lights that no built scene uses (`m_Strip2DUnusedVariants`), so a light has to stand in a built scene.
- With lights on, `Pit/SpriteFlash` draws with `USE_SHAPE_LIGHT_TYPE_0`, so `HitPipelines` is valid by day and is recorded again with lights on when the night is built (concluded from the pipeline list; no hit was recorded at night).

## The big field as played

Harness unless "built game" is named; ms; pairs "a / b" in Conditions order are 1920×1080 / 640×480 unless said otherwise.

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `BigFieldTests.BigField_WatchedGroupInRatZone_FrameUnderCeiling` | `FrameCeilingMs` 16.7; `TickFrameP99CeilingMs` 24; `EntryCeilingMs` 150; `HubEntryCeilingMs` 49 | Tick frames average / p99, run 1; run 2: harness 8.52 / 15.09; 8.37 / 14.24, built game 3.55 / 6.81; 3.38 / 6.73. Other frames: harness 6.68 / 10.73; 6.48 / 9.09, built game 2.74 / 4.18; 2.68 / 4.15 | 2026-12-24, 0193cc69 | 1920×1080, harness and built game in turn |
| the same, 640×480 | the same | Tick frames average / p99 7.26 / 9.93; other frames 5.63 / 7.68; worst 12.73 | 2026-12-23, 88cc206a | no other Unity |
| the same, switch into the field (worst frame) | `EntryCeilingMs` 150 | Harness 135.0 and 126.8; built game 76.40 and 77.11 (two runs, 1920×1080) | 2026-12-24, 900c1de4; built game 0193cc69 | harness: 1920×1080 / 640×480, full PlayMode suite |
| the same, switch to the hub (worst frame) | `HubEntryCeilingMs` 49 | 37.91 / 31.92 | 2026-12-23, 88cc206a | no other Unity |
| `BigFieldTests.BigField_FullestBorder_FrameUnderCeiling` | `FrameCeilingMs` 16.7 (p99 printed) | Tick frames average / p99 7.94 / 10.69 and 7.56 / 11.07; other frames 6.53 / 8.90 and 6.15 / 8.26; worst 12.82 and 12.54; 1697 and 1492 draw calls | 2026-12-23, 88cc206a | before the short tufts and the waters |
| `BigFieldTests.BigField_EntryIntoTheDearestMeadow_MedianUnderCeiling` | `EntryCeilingMs` 150, held against the median | Median / single worst: 139.5 / 162.2 and 138.3 / 160.8 at 1920×1080; 137.3 / 146.9 and 141.6 / 157.3 at 640×480 (two runs) | 2026-12-24, 757ecc5a | with the painted waters, `MaxZoom`, group by (64, 84), 15 entries, quiet PC |

**What it means for later work:**
- `EntryCeilingMs` rose from 120 to 150 ms for the forest past the map, which is drawn once at the entry; Yura let it rise to 150 ms at most ("it isn't critical", 2026-12-22) [Yura].
- The entry's margin is thin: with the group around (64, 84) at `MaxZoom` the median is 139.5 and 138.3 ms at 1920×1080 and one switch took 162.2 (2026-12-24, 757ecc5a); plan anything added to the entry with a budget.
- The entry is mostly `Instantiate` (about 46 ms) and `Pit.GroundBlend.Draw` (36 to 40 ms); the ground's cost is the tilemap's own `SetTiles` (about 0.7 µs a tile), not the mask computation, so a single corner pass did not shorten the switch measurably.
- One switch proves nothing: single entries of one build differ by 7 to 8 ms (standard deviation) and scatter from 125 to 181 ms, about one in five with a 3 to 7 ms collection; judge by medians and by the parts' markers, not by the whole frame.
- Waters cost the entry about 3.5 ms at (8, 8) and 2.8 at (64, 84) (3 to 4 ms are accepted); what is left is mostly making textures (over 64 KB: 0.5 to 1 ms, smaller: 0.05), and one texture for all waters saves nothing.
- Meadows are built as bands in sight (`Pit.MeadowStrips.Build` over (64, 84) 1.37 ms); looking only at the cells of the clumps in sight saves nothing beside the bands, and reused arrays in `Draw` cut garbage but saved no time.
- The entry reads the Decor tilemap twice (`TuftMesh`, `FlatDecor`); `Pit.FlatDecor.Draw` takes 0.9 to 1.8 ms, too little so far to share the read.
- The map edge's darkness is one mesh (`EdgeShade`): 8182 vertices and 14692 triangles on the field, 2750 and 4916 in the village (counted, 2026-12-23).
- One run's tick-frame p99 moves by half between runs, and the p99 of 300 tick frames is only the third largest; `TickFrameP99CeilingMs` is about 1.5 times the worst p99 of two runs.

## The village

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `VillageTests.Village_40Walkers_FieldFighting_FrameUnderCeiling` | `FrameCeilingMs` 16.7; `VillageTickFrameP99CeilingMs` 14 | Tick frames average / p99: whole suite 9.16 / 14.59 (red); alone 8.92 / 10.74 and 8.83 / 11.08 | 2026-12-25, f2ead981 | 1920×1080, `MaxZoom`; `main` alone in turn (926700f7) 9.00 / 13.72, 8.79 / 11.73 |
| the same, 640×480 | the same | 7.65 average, p99 9.68 | 2026-12-24, 900c1de4 | full PlayMode suite |
| the same, built game | - | Tick frames average / p99, run 1; run 2: built 3.96 / 6.54; 3.27 / 4.21, harness 8.84 / 13.62; 8.68 / 11.97 | 2026-12-24, 0193cc69 | 1920×1080, built game and harness in turn |
| `VillageTests.Village_Stash1000Items_Scrolled_FrameUnderCeiling` | `FrameCeilingMs` 16.7; `WindowsTickFrameP99CeilingMs` 38 | Tick frames average / p99 8.53 / 12.10 and 8.26 / 12.48; opening frame (2026-12-18) 28.62 / 31.27, sort 0.14 / 0.18 | 2026-12-23, 59b57338 | `DefaultZoom` |
| `VillageTests.Village_ShopSell1000Items_Scrolled_FrameUnderCeiling` | the same | Tick frames 8.57 / 11.37 and 8.35 / 12.26; opening frame (2026-12-18) 13.29 / 10.32, sort 0.20 / 0.17 | 2026-12-23, 59b57338 | `DefaultZoom` |
| `VillageTests.Village_ForgeDismantle1000Items_QuestTaken_Scrolled_FrameUnderCeiling` | the same | Tick frames 7.84 / 10.90 and 7.53 / 10.38; opening frame (2026-12-18) 28.66 / 19.50, sort 4.05 (cold) / 0.18 | 2026-12-23, 59b57338 | `DefaultZoom` |
| `VillageTests.Village_TavernShopQuestsSettings_Open_FrameUnderCeiling` | `FrameCeilingMs` 16.7; `VillageWindowsTickFrameP99CeilingMs` 13 | Tick frames average / p99, 1920×1080 and 640×480: tavern 4.98 / 6.76 and 4.90 / 7.39; Buy 5.38 / 7.49 and 5.23 / 7.11; Buyback 5.06 / 6.90 and 5.04 / 7.02. Buy at 640×480 once had a p99 of 13.47 in the whole suite, red, and 9.62 alone (74924837) | 2026-12-23, 59b57338 | `DefaultZoom`; opening frames (2026-12-19) 11.05 / 13.03, 24.11 / 23.89, 9.77 / 8.46 |

**What it means for later work:**
- A scrolled list needs its content on a nested `Canvas` with Pixel Perfect off (`overridePixelPerfect`): on the windows' Pixel Perfect canvas the stash window took 18.30 and 18.41 ms a tick frame (red; `UpdateBatches` 11.3 ms), on its own canvas 8.96 and 9.05 ms (`UpdateBatches` 2.8 ms).
- Lists draw only the shown slots, so scrolled frames cost about the same with 1000 slots as with 10 000, and a 100-line list costs what a screenful does.
- A warm `Pit.StashOrder.Sort` of 10 000 items takes about 1.3 to 1.75 ms; a run's first sort also carries a one-time cold cost.
- The windows' p99 ceilings were set with Yura's OK (2026-12-19) at 1.5 times the highest p99 measured [Yura]; the runs behind them drew at `MaxZoom`, so they are looser at `DefaultZoom`, which the window sets use since 2026-12-23 (older window numbers don't compare).
- The 40 walkers' p99 has gone red in a whole suite twice (14.36 on 0193cc69, 14.59 on f2ead981) and was green alone, averages unmoved, cause not found (the first hits' prewarm not ruled out); one pair can't judge this p99 (green runs of one night spanned 10.24 to 13.62), so no ceiling was raised: look at it in the next whole suite on `main`.
- A busy PC turns these sets red: another program's build put the tavern's p99 at 20.27 ms (4.44 alone on average, p99 6.22), and on a slow evening the village's p99 was 14.33 and the Sell tab's 47.14.
- The window sets time the overlay canvas at the batchmode screen's 640×480 whatever the fixture's size; no set times the quests and settings windows over the drawn field.
- The walkers' first frame costs under 1 ms, so their pool needs no prewarm.

## The fade between two places

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| Switch from the village into the field, longest frame (no test) | - | 89 to 96 ms, in full darkness; without the fade about 100 ms are seen | 2026-12-24, - | built development game, 1920×1080, held at 60 fps, before the water |
| First visit, the frame of the switch, still bright (no test) | - | 76 ms, against 152 to 160 without the fade | 2026-12-24, - | same |

**What it means for later work:**
- The switch's frame took 60.7 and 62.1 ms on the first visit, 8.6 and 9.3 on the second (2026-12-24). Making the 124 unit views at the game's start (about 20 ms there) saves only about 16 of the 61; `Pit.UnitViews.Sync` still takes 20 ms then (about 2 on the second visit).

## The Kill enemies burst

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| Kill enemies three times in the full field (throwaway test) | - | worst frame 66.6 / 12.6 / 16.9 ms, second worst 7.4 / 5.0 / 6.0 ms; before each kill 3.61 / 3.12 / 3.19 ms average, worst 5.57 / 4.82 / 5.28 ms | 2026-12-18, - | 123 enemies and the hero, x1, 1920×1080 |

**What it means for later work:**
- Of the first kill's 66.6 ms, 58.7 ms is `VContainerLateUpdate`, likely views made for the first time; the split between `HitNumbers` and `LootViews` is not known.

## The full group panel

`GroupPanelFieldTests.EightGroupsOfFour_InTheField_FrameUnderCeiling`, one line a measured set. Steady tick frames, average / p99, ms, in the harness.

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| The panel, no window | `TickFrameP99CeilingMs` 32 (p99); `FrameCeilingMs` 16.67 (average) | 11.56 / 19.60 | 2026-12-23, 8df84fa8 | 1920×1080, `DefaultZoom`, run after `BigFieldTests`, quiet PC |
| The groups window on its settings | `SettingsTickFrameP99CeilingMs` 33; `FrameCeilingMs` | 12.83 / 20.40 | 2026-12-23, 8df84fa8 | the same run |
| Two inventories | `WindowsTickFrameP99CeilingMs` 38; `FrameCeilingMs` | 12.83 / 21.18 | 2026-12-23, 8df84fa8 | the same run |
| Every M1-M3 window | `WindowsTickFrameP99CeilingMs` 38; `FrameCeilingMs` | 16.84 / 28.25, red, in the full suite; alone 14.80 / 23.38 and 14.71 / 23.13 (be1e8520 15.12 and 14.61) | 2026-12-26, 0e950e1f, alone 848b4500 | two `L2.bin` windows open |
| Every path | `PathsTickFrameP99CeilingMs` 33; `FrameCeilingMs` | 12.23 / 20.08 | 2026-12-23, 8df84fa8 | the panel's run, quiet PC |
| Opening frames | printed | hero's inventory 35.54, warrior's 27.98, skills + stats + groups 34.09, enhancement 15.24; groups window 19.26 | 2026-12-12, 800d69d | 1920×1080, single frames, whole suite, editor and Medal closed |
| Reopening frames from the pools | printed | medians: hero's inventory 23.25, warrior's 20.54, skills + stats + groups 23.68, enhancement 18.80; max 32.64 | 2026-12-12, 2a34504 | 1920×1080, 10 reopenings, whole suite, Medal not checked, a single run, not a baseline |

**What it means for later work:**
- No ceiling holds any of the five sets at `MaxZoom` [Yura: the test sets `DefaultZoom`]; there every window open took up to 16.82 ms and every path up to 16.32 ms per tick frame on average.
- The p99 ceilings are about 1.5 × the highest p99 of full runs at 1366×768, partly at `MaxZoom` [Yura OK'd them], so they are loose at 1920×1080 and `DefaultZoom`.
- [Yura] Only 1920×1080 is measured, with 500 steady tick frames for a window or paths set, so p99 is the 5th slowest frame: compare with older runs only at this size, and the p99 with care.
- The PlayMode tests share one loaded game: every window open read 16.75 and 16.82 ms (red) with the camera left at `MaxZoom` by `BigFieldTests` and 14.20 alone; a test that depends on the zoom sets it and puts it back.
- Whole-suite runs are slower than `-Filter` runs, and a game or a recorder on the PC breaks `FrameCeilingMs`; full runs of one commit have differed by 2 ms on average and 13.85 against 24.48 ms at p99, so compare builds in turn on a quiet PC.
- The bar and the group panel stay on one canvas: with every bar redrawn each tick its cost was 0.34 and 0.31 ms a frame on average, worst 2.76 and 2.32 ms (1366×768 and 1920×1080); with class icons and effects it is 0.68 to 0.96 ms, worst 4.43 to 9.56.
- The canvas is also updated inside the test's own camera render (`UIEvents.WillRenderCanvases`), which the UI canvas time leaves out: 0.63 to 1.48 ms more on average without the character windows, 2.35 to 3.01 with every window open.
- The windows' layer is a nested canvas: with every window open it lowered the canvas's cost by a fifth (1.71 to 1.48 ms at 1366×768, 2.13 to 1.70 ms at 1920×1080).
- A nested `Canvas` and `GraphicRaycaster` on every window did not pay, don't repeat it: `UpdateBatches` 2.95 to 3.90 ms against 2.92 to 3.95 ms, slowest frames 35.12 to 49.21 against 33.14 to 45.49 ms.
- With every window open the slowest steady tick frames (30.10 to 45.83 ms in six runs) are canvas batching (`UGUI.Rendering.UpdateBatches`, 23 to 37 ms of them), not the readers, the simulation or garbage collection.
- Pixel Perfect off on the windows' canvases was kept: `UpdateBatches` 2.14 to 2.10 ms (noise) and 2.03 to 1.85 ms, every window's p99 5.8 ms lower at 1366×768 and 7.8 ms at 1920×1080, and no pixel differed at 1366×768 (not compared at 1920×1080).
- Pooled, prewarmed views cut reopening to about one missed frame (17 to 25 ms); the rest is probably drawing the window whole (estimate), rows made on demand still cost on a first opening, and whether a canvas per window, disabled instead of hidden, pays is open.
- The paths set with the path display Off and All differs by about a run's noise: its extra p99 comes from the walking orders, not the lines.

## Prop fade

`PropFade.Sync` alone, EditMode harness, ms per frame on average (worst), idle / busy; `PropFadeCeilingMs` holds the average of each phase, not the worst.

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `StressTests.PropFade_250UnitsAmongWalls_UnderCeiling` | `PropFadeCeilingMs` 0.5 | 0.028 / 0.080; 8669 writes | 2026-12-25, fd695254 | 19 to 22 units on the screen, 173 cells faded at rest, two `L2.bin` windows open |
| `StressTests.PropFade_250UnitsOnOneScreenByTheEdge_UnderCeiling` | `PropFadeCeilingMs` 0.5 | 0.238 (0.495) / 0.295 (0.439) | 2026-12-23, 88cc206a | 250 packed by the field's low side, 373 cells faded, no game or other Unity |
| `PropFade_UnitsSpreadOverOneScreen_UnderCeiling(250)` | `PropFadeCeilingMs` 0.5 | 0.165 / 0.246; 640 faded, 10,832 writes | 2026-12-24, d899e7fc | screen (10, 120), 70 places, 633 props, one ordinary run |
| `PropFade_UnitsSpreadOverOneScreen_UnderCeiling(120)` | `PropFadeCeilingMs` 0.5 | 0.120 / 0.195; 637 faded, 11,009 writes | 2026-12-24, d899e7fc | the same run |
| `StressTests.PropFade_250UnitsUnderMostPropsByTheEdge_UnderCeiling` | `PropFadeCeilingMs` 0.5 | 0.161 (0.225) / 0.249 (0.519) | 2026-12-23, 88cc206a | spread over (100, 8), 589 cells faded, no game or other Unity |

**What it means for later work:**
- Only units on the screen fade props because of this cost: with every unit fading wherever it stood, busy was 0.785 to 0.938 ms, over the ceiling, at about 2 µs a `SetColor`.
- Don't walk a cell box with `GetSprite` per candidate cell per unit and hash sets: that first version cost about 3.4 ms a frame.
- With units packed close, most of the busy cost is finding the props (the search alone at least 0.214 of 0.295 ms), since few cells change.
- A map change moves the cases' places and the chosen screen, so faded cells and writes, and the times, don't compare across it.

## The big field's ticks

All on Yura's PC, the EditMode harness, ms per tick as average / p99 / worst; two or more values are separate runs.

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `StressTests.BigField_FourGroups_TickUnderCeiling` | `TickCeilingMs` 10 (average), `BigFieldWorstTickCeilingMs` 20, `SpawnTickCeilingMs` 10 | 1.183 / 2.027 / 5.154 and 1.079 / 2.349 / 4.665; spawn tick 3.231 (2026-12-24, 757ecc5a) | 2026-12-25, fd695254 | whole EditMode suite and the touched tests alone; two `L2.bin` windows open, CPU about 10 % |
| `StressTests.BigField_FullLoopedBars_TickUnderCeiling` | `TickCeilingMs` 10, `BigFieldWorstTickCeilingMs` 20 | 1.192 / 1.868 / 4.886 and 1.160 / 1.897 / 5.520 | 2026-12-27, right after 1cd8671c | among 6811 tests and among 94 |
| `StressTests.BigField_Archers_TickUnderCeiling` | `TickCeilingMs` 10, `BigFieldWorstTickCeilingMs` 20 | 1.338 / 2.567 / 6.778; arrows in the air in over 250 of 600 ticks (floor 60), 1.03 on average | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `StressTests.BigField_EveryoneInAStance_TickUnderCeiling` | `TickCeilingMs` 10, `BigFieldWorstTickCeilingMs` 20 | 1.184 / 2.577 / 3.814 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `StressTests.BigField_LongWaysRound_Printed` | printed | 1.255 / 3.734 / 4.565 and 1.179 / 3.628 / 4.494 | 2026-12-25, fd695254 | two `L2.bin` windows open; camp walled (`WalledCamp`) |
| `StressTests.BigField_ZoneRoundTheStream_TickUnderCeiling` | `TickCeilingMs` 10, `BigFieldWorstTickCeilingMs` 20 | 1.323 / 2.331 / 2.956 and 1.065 / 1.705 / 2.074; its round with a walking shooter 1.170 / 2.098 / 2.183 and 1.093 / 1.716 / 1.818 (2026-12-25, bc51a8e2) | 2026-12-25, fd695254 | two `L2.bin` windows open |
| `StressTests.BigField_GroupsRoundObstacles_TickUnderCeiling` | `TickCeilingMs` 10, `BigFieldWorstTickCeilingMs` 20 | average and worst: standing targets 1.350, 4.376, walking 1.542, 6.003; with bows 1.432, 5.007 and 1.745, 7.251. Once 33.207 (red, 2026-12-26; a tick with no path request) | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `StressTests.BigField_ZonesRoundObstacles_TickUnderCeiling` | `TickCeilingMs` 10, `BigFieldWorstTickCeilingMs` 20 | with clans alone 4.396 / 11.895 / 21.149 (red), 4.214 / 12.100 / 18.931, among 23 tests worst 20.332 (red); before clans (7a8d887e) worst 16.341 to 19.943 alone, 19.368 in the suite, 20.788 to 24.368 under load | 2026-12-27, Plan 08 M1 | camp walled; `L2.bin` open |
| `StressTests.BigField_PathSearchesPerTick_Printed` | `LongOrderTicks` (arrival of the long orders) | 1.513 and 1.466 average, worst 8.625 and 10.538, run system by system (4f89a515). Long orders (a996467b): 1149 and 1147 ticks for 274 cells, 1005 and 1012 for 250, all arrived | 2026-12-22, 4f89a515; 2026-12-23, a996467b | 4f89a515 with `L2.bin` running; a996467b quiet |
| `StressTests.BigField_StanceAgainstPlain_BySystem_Printed` | printed | plain 1.434 to 1.604 average, p99 7.452 to 8.300; stance 1.426 to 1.563, p99 5.316 to 6.977 | 2026-12-22, 85105002 | four runs, `L2.bin` running |
| `StandCrowdTests.MoreAskersThanCells_Printed` | printed (asserts only the stand searches' share) | average at a wall 13.568 and 13.419, over a stream 7.857 and 7.577; worst ticks 32 to 36 (2026-12-25, the run with the stands) | 2026-12-25, fd695254 | 48 characters and 48 enemies with bows; two `L2.bin` windows open |
| `StandCrowdTests.GroupOrderedAcross_TickUnderCeiling` | `TickCeilingMs` 10 (average) | across a stream 0.9 average, worst 8.421; no way 2.4 average, worst 6.535; later no way worst 42.910 and, second run, 4.990 | 2026-12-25, c91141a3 (the no way 42.910 and 4.990: fd695254) | 12 ordered in one tick |

**What it means for later work:**
- `BigField_ZonesRoundObstacles` is nearest `BigFieldWorstTickCeilingMs` (20). Its tick 500 closes 38 472 cells: compare the cells of a red run, not only its time.
- No run is its bound: both decision systems may close about 12 400 cells in a tick, about 18 ms (estimate), and a skill by hand with no way to its target in that tick (also at a fence or a stump) adds up to 2.6 ms, which could pass 20; rare, and no test covers it.
- A path search costs about 0.33 µs per closed cell with the smoothing, one request closes at most `MaxSearchNodes` (8000); the worst ticks are searches landing on one tick. Estimate, not measured: a wedged group of 4 on partial paths costs about 10.6 ms in one tick of every `RepathIntervalTicks`; no stress case covers it.
- 96 units searching a long way round in one tick make ticks of 32 to 36 ms, with or without the stand rule; so `StandCrowdTests` asserts only that stand searches keep to their share.
- Repeating a path search only when needed (2026-12-24) took `BigField_Archers`' requests over 600 ticks from 3440 to 2769 and closed cells from 778 258 to 69 665.
- Stands (shooting from the own side) cost nothing without bows. With bows they about doubled `CharacterDecisionSystem`'s time (0.9 to 1.6 ms).
- All stands of 48 characters lost in one tick cost at worst 14.361 ms in the six ticks from there, mostly path searches.
- With the field's waters the slowest ticks grew (9.9 against 6.8 ms, 8.1 against 5.9: more cells closed), still half of the ceiling; averages are the same. The water's rules change no path on dry maps.
- A pack taunted from behind a fence (1.779 / 4.976 / 5.466) pays for its long walk round, which goes on well after the taunt: don't read it as the price of a taunt.
- Walking each partial leg to its end without searching on the way made a long order slower (1408 ticks against 1169): don't go back to it.
- Walls must be created with their whole archetype and one collider per size: before that `LocationBootstrapSystem` took 2.9 to 3.3 ms of the spawn tick, after it 0.68 to 0.69.
- Comparisons break when the scenario changes: the walkers' cells (runs before 3d04c30b are not comparable), and since 2026-12-25 the camp's new gates (non-walled `BigField_*` cases can't be compared cell for cell with older runs).
- Don't read an outlier or a p99 as the code's: the PC alone gave single ticks of 13.6, 42.910 and 52.3 ms; the stance field's worst tick once took 29.523 ms with 3.737 inside the systems; the garbage collector was found in some such ticks. Path requests and closed cells of one commit are deterministic, compare those too.

## Stress tests (`StressTests`)

`StressTests` in the EditMode harness on Yura's PC, not the built game. Ticks are average / p99 / worst ms, views average / worst ms; "a; b" is two runs.

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `ManyLocations_500Units_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 1.983 average | 2026-12-23, 74924837 | 12 open locations; not quiet |
| `WalledLocations_500Units_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 2.191 / 3.237 / 3.945, spawn tick 4.560 | 2026-12-24, 757ecc5a | one run, quiet PC |
| `WalledLocations_500Units_WithBows_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10; p99 printed | 4.170 / 11.534 / 14.284 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `WalledLocations_ArchersAgainstMelee_BySystem_Printed` | printed | melee 6.629 / 10.408 / 14.629; 5.799 / 10.223 / 13.156. With bows 7.618 / 10.687 / 11.169; 6.901 / 10.059 / 10.563. Every rat provoked 5.047 / 11.754 / 14.539; 4.571 / 11.087 / 22.171 | 2026-12-26, caaf83e8 | jobs completed after each system; two `L2.bin` windows open, CPU 20 to 42 % |
| `AutoAttackCrowds_BySystem_Printed` | printed | melee: autobattle 6.663 / 11.387 / 14.203; 5.844 / 10.219 / 17.508, auto-attack 6.686 / 11.074 / 17.561; 5.924 / 10.030 / 11.675. Bows: autobattle 7.609 / 10.744 / 12.445; 6.856 / 10.538 / 13.079, auto-attack 6.306 / 9.678 / 10.720; 5.506 / 8.965 / 12.862, holding the place 3.589 / 4.909 / 5.105; 2.822 / 4.231 / 10.718 | 2026-12-26, caaf83e8 | the same runs |
| `WalledLocations_500Units_AreaSkills_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 2.339 / 3.574 / 4.105 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `WalledLocations_500Units_BurstingShots_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 3.846 / 7.064 / 8.339 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `WalledLocations_500Units_BurstingShotsHeldBack_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 5.933 / 10.132 / 11.056 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `HeldBackCrowds_BySystem_Printed` | printed | basic attack used, then held back: area skills 6.170 / 9.803 / 13.603 and 5.859 / 8.968 / 11.663; bursting shots 9.827 / 15.618 / 18.453 and 8.788 / 17.007 / 20.851 | 2026-12-23, 25f6a2e2 | 720 units, 20 tanks a location |
| `AreaSkillCrowds_BySystem_Printed` | printed | bursting crowd's `UnitMovementSystem` 5.075, 12.952 in the six slowest ticks | 2026-12-23, 25f6a2e2 | average tick |
| `WalledLocations_500Units_Raisers_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 3.344 / 4.948 / 5.379 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `WalledLocations_500Units_Taunters_TickUnderCeiling` | `TickCeilingMs` 10, `SpawnTickCeilingMs` 10 | 4.574 / 8.531 / 10.482 (p99 and worst are the approach) | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `RaisersAndTaunters_BySystem_Printed` | printed | raisers `CharacterDecisionSystem` 1.046 (0.594 without raising), `ReviveSystem` 0.079; group of 50 2.311 / 4.382 / 6.197 | 2026-12-23, 74924837 | not quiet |
| `OneCrowdedLocation_200Units_TickUnderCeiling` | `TickCeilingMs` 10 | 1.07 / 1.40 / 1.61 to 1.92 | 2026-12-24, - | per-tick medians of 3 runs, mean of 3 seeds, worst = seeds' range |
| `OneCrowdedLocation_200Units_TwoSwords_TickUnderCeiling` | `TickCeilingMs` 10 | 1.443 / 2.377 / 4.150 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `OneCrowdedLocation_200Units_AreaSkills_TickUnderCeiling` | `TickCeilingMs` 10 | 1.343 / 2.143 / 2.644 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `OneCrowdedLocation_200Units_OneClan_TickUnderCeiling` | `TickCeilingMs` 10 | 1.241 / 1.904 / 2.259; `CallForHelpSystem` 0.017 | 2026-12-27, Plan 08 M1 | `L2.bin` open |
| `OneCrowdedLocation_200Units_ForceWaves` | `TickCeilingMs` 10 | 1.875 / 2.725 / 3.277 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `OneCrowdedLocation_200Units_Charges` | `TickCeilingMs` 10 | 1.288 / 1.999 / 2.230 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `WalledLocation_OneGroupOf50Chargers_TickUnderCeiling` | `TickCeilingMs` 10 | 1.850 / 7.044 / 8.096 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `Scaling_Printed` | printed | 3/6/12 locations, average: 0.754 / 1.118 / 1.543; 0.805 / 1.093 / 1.563 | 2026-12-22, 4f89a515 | game running |
| `SyncViews_250_WithLayersAndAnimation_UnderCeiling` | `ViewSyncCeilingMs` 2, `ViewSyncWorstCeilingMs` 15 | 0.928 / 1.755 | 2026-12-24, - | 250 geared views |
| `SyncViews_FightingCrowd_UnderCeiling` | 2, worst 15 | 0.250 / 0.833 | 2026-12-24, - | |
| `SyncViews_FightingCrowd_AllTaunted_UnderCeiling` | 2, worst 15 | 0.259 / 1.088; 0.248 / 0.872. Frame first showing 220 signs 13.205; 6.294 | 2026-12-24, 3f1833a6 | alone; whole suite |
| `MoveTrails_50PushedAnd50Charging_SyncUnderCeiling` | `ViewSyncCeilingMs` 2, worst 15 | 0.543 / 1.783; 0.500 / 1.548 | 2026-12-24, 3f1833a6 | with `UnitViews.Sync`; alone; whole suite |
| `HitEffects_50Fighting_SyncUnderCeiling` | 2 | 0.134 / 0.959, new-tick frames 0.498 | 2026-12-24, - | |
| `HitEffects_50Areas_SyncUnderCeiling` | 2 | 0.432 / 2.721, new-tick frames 1.253 | 2026-12-24, - | |
| `HitNumbers_150Active_SyncUnderCeiling` | 2 | 0.887 / 1.466 | 2026-12-27, 7a8d887e | full suite, two `L2.bin` windows open |
| `ProjectileViews_100Flying_SyncUnderCeiling` | 2, worst 15 | 0.062 average | 2026-12-23, 74924837 | 100 arrows |
| `AimShape_ShotWhileWalking_SyncUnderCeiling` | 2 (average) | 0.073 / 0.120 | 2026-12-23, 075bb616 | |
| `AimedUnitHighlight_AnotherTargetEveryFrame_SyncUnderCeiling` | 2, worst 2 | enemy 0.038 / 0.086, member 0.107 / 0.295 (10 layers), body 0.101 / 0.270 (9 layers and name) | 2026-12-23, 075bb616 | 510 drawn units |
| `PathLines_50LongPaths_SyncUnderCeiling` | `PathLinesCeilingMs` 1.3, pending Yura's OK | 0.863 / 1.282 | 2026-12-23, 25f6a2e2 | |
| `PathLines_50LongPaths_AllLaidWholeInOneFrame_UnderCeiling` | `PathLinesWholeCeilingMs` 10, pending Yura's OK | 6.947 / 9.316 | 2026-12-23, 25f6a2e2 | |
| `LootViews_NoChange_SkipsWork` | printed | 0.0003 no change, 0.0912 after an item fell elsewhere | 2026-12-19, - | 1000 items |
| `LootLabels_500Items_SyncUnderCeiling` | `ViewSyncCeilingMs` 2 (steady, moving) | steady 0.010, camera moving 0.333 (worst 1.350), after a drop 0.620, from the pool 1.457, first show 17.974 in the suite, 151 to 160 alone | 2026-12-22, 229c9d23 | 24 of 500 items named |
| `MultiGroupRunTests.FourLocationsThirtyUnits_TickUnder5ms` | 5 ms per tick | 0.61 ms per tick | -, - | 4 locations × 26 rats, a hero fighting in each, physics; batchmode EditMode, safety checks on |

**What it means for later work:**
- Paths are searched again only when needed: with bows the harness tick average fell from 7.23 to 3.52 ms (requests 34 556 → 5947), in `BigField_Archers` from 1.60 to 1.11; the crowd without bows, the one crowded location and the force waves showed no difference.
- In the built game's brawl (`WallDenseMap_50Hitting`) that change gave tick frames 7.50 → 7.25 ms, under the 0.3 ms bar, so no gain there; it stays for the crowd with bows, which was not timed in a player.
- Don't bring back the repeated search while two or more waypoints are left (29 440 requests, 7.18 million cells, nearly the whole saving lost by these counts, never timed), and don't drop the sweep of a passed corner (a shoved unit then needs 66 ticks instead of 48).
- A ceiling on the p99 of the crowd with bows is only proposed (single runs of 2026-12-24: 9.21 to 11.15 ms); its slow ticks are path searches in `UnitMovementSystem`.
- A first-run cost dominates the frame that first shows 220 signs (13.205 ms in a short run, 6.294 in the suite, ceiling 15; red at 21.759 and 16.507 alone, also on the commit before that task), so a red on a loaded PC or alone doesn't prove a regression.
- Run timed tests with `--burst-force-sync-compilation`: without it a run soon after a `Pit.Sim` change measured the managed fallback, 8.2 ms a tick against 1.38 with the flag.
- Another PC load alone moves results: the walled averages read 17 to 29 % higher the same day, and a busy first run was 30 to 50 % above the next; compare against `main` in turn on one PC.
- The walled tick's spread between runs of one commit is 0.123 to 0.255 ms. Three pairs of a branch and `main` read 4 to 6 % apart in four crowds, six more mostly didn't: a gap is the code's only when a second series repeats it.
- The auto-attack costs no more than autobattle: with bows `CharacterDecisionSystem` takes 0.36 to 0.38 ms more, but the whole tick is shorter, since its characters walk less.
- The 12 open locations can have a single slow tick of 18.4 to 61.8 ms (3 of 290 repeats, at different ticks of one seed, no garbage collection; in two the main thread was mostly off the CPU); no system could be named, and average and p99 don't show it.

## The forge's room

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `CraftRule.RunsOf`, every recipe, full stacks of leather (throwaway test) | - | 0.056 ms after a stash change, 0.008 ms asked again (199 800 runs) | 2026-12-18, - | Mono batchmode editor, 1000 filled slots, 2 test recipes, best of 30 |
| The same, five ingredients mixed | - | 0.065 and 0.016 ms (39 960 runs) | 2026-12-18, - | same |
| The same, worst case (1000 stacks of 1 leather, unstackable result) | - | 3.3 ms | 2026-12-18, - | same |
| One `Fits`, asked once a frame for Make | - | 0.003 ms, no allocation | 2026-12-18, - | same |

## One save

| Test | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `SaveQuitTests.LeavingPlay_WritesSave_PrintsSaveTime` (`Pit.Save` marker) | printed | 10.88 ms | 2026-12-18, - | a new game |
| Autosave in `VillageTests`, stash window | - | 25.70 ms of a 32.30 ms frame; with 10 000 slots 235 to 242 ms | 2026-12-18, - | full stash of 1000 plain stacks, 640×480 |
| Autosave in `GroupPanelFieldTests`, every M1 to M3 window open | - | 75.50 ms of 83.92 ms; highest seen 87.73 ms of 97.15 ms | 2026-12-18, - | eight groups of four and the hero, 1366×768 |
| Autosave in `GroupPanelFieldTests`, paths drawn | - | 18.27 ms of 27.39 ms | 2026-12-18, - | same roster, 1920×1080 |

**What it means for later work:**
- A late game's autosave is a hitch the player sees; a save grows with the roster and the stash, and the full-stash figure is no upper bound, since it held no enhanced items.
- An autosave (every 5 minutes) can fall into a measured set of the rendered tests and be its worst frame; the printout then names `Pit.Save`.

## Atlas pages

| Atlas | Ceiling | Last value | When, commit | Conditions |
|---|---|---|---|---|
| `UnitsAtlas.spriteatlasv2` (throwaway script) | 1 page (`LooksTests.UnitSprites_OnOnePage`) | 4473 sprites on 1 page, 2048×4096 RGBA32, 32 MB, 47 % full (rectangles with padding); limited to 2048 it was 2 pages, 18 MB, and drew no faster: brawl's tick frames 15.96 ± 0.05 ms on 2 pages, 15.63 ± 0.17 on 1 in the harness, main thread 7.15 on both built, the same draw calls (be817575) | 2026-12-27, 921650ea | StandaloneWindows64, padding 2 |
| `HitsAtlas.spriteatlasv2` (throwaway script) | 1 page of 2048 | 313 sprites on 1 page, 2048×2048 RGBA32 | 2026-12-24, - | an atlas of its own, apart from the units' |

## Balance report memory (`BalanceReport`)

**What it means for later work:**
- A game-hour run inside one editor frame grows the batchmode editor by about 1.5 GB a wall-clock minute, to over 40 GB, since `Allocator.Temp` is freed only between frames; with `ResetUpdateAllocator` every step and one frame a game minute it stays at about 1.2 GB.
- A `UnityTest` stops after 3 minutes by default, so the report's `[Timeout]` is raised.

## What the ceilings were set from

A p99 ceiling is about 1.5 times the highest p99 measured until then, rounded up; the tests' comments name the same numbers.

| Test, ceiling | Set from | When |
|---|---|---|
| `WallDenseFieldTests`, `TickFrameP99CeilingMs` 38 | 24.77 at 1920×1080 (22.83 at 640×480) | 2026-12-08 |
| `WallDenseFieldTests`, `HumanoidTickFrameP99CeilingMs` 35 | 22.76 at 640×480; 37 over the crowd of about 120 characters (24.46) | 2026-12-09 |
| `BigFieldTests`, `TickFrameP99CeilingMs` 24 | 15.60 at 1920×1080, the second of two runs | 2026-12-08 |
| `BigFieldTests`, `HubEntryCeilingMs` 49 | the switch's worst frame, 32.01 at 1920×1080 | 2026-12-13 |
| `BigFieldTests`, `MainCapacity` 14000 frames | about twice the most frames recorded, 6884 | 2026-12-09 |
| `VillageTests`, `VillageTickFrameP99CeilingMs` 14 | 9.19 at 640×480 [Yura's OK] | 2026-12-19 |
| `VillageTests`, `VillageWindowsTickFrameP99CeilingMs` 13 | 8.48, Buy at 1920×1080 [Yura's OK] | 2026-12-19 |
| `GroupPanelFieldTests`, fight 32, settings 33, windows 38, paths 33 | 20.84, 21.58, 24.87, 21.79 [Yura's OK] | 2026-12-19 |
| `StressTests`, `PathLinesCeilingMs` 1.3, `PathLinesWholeCeilingMs` 10 | averages 0.859 and 6.582, pending Yura's OK | 2026-12-18 |
| `StressTests`, the crowds' floors (`Fewest…`) | about half of what was counted (`FewestGroupsWithBodies`: 30 of 33), such as 114 charges started and 102 blows landed; the other counts are in the old file in git | 2026-12-22 to 2026-12-24 |
