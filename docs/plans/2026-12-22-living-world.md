# Living world: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura 2026-12-22 (PR #71); started right after the visual pass (Yura). M1 (wind) is built and measured, PR open (2026-12-23; the final runs on d724ac93: PlayMode 58 of 58, the tour 42 of 42, EditMode 4850 of 4851 and one skipped). Next M2 (meadow grass), then M3 (water): both are outlines, each detailed with Yura before it starts.

**Goal:** Grass, trees and water move: a light wind sways every plant, meadow grass parts under whoever walks through it, and ponds ripple.

**Architecture:** Presentation only, except the one flag that makes a water tile block (M3). A sprite shader shifts a plant's pixels by whole art pixels; how much each pixel moves is painted in a second texture that comes with the sprite (a **sway mask**), so the painted maps, their sorting, the fade over units and the hover stay as they are. One class, `Wind`, runs the clock and the gusts for every material that uses them.

**Tech Stack:** Unity 6.6, URP 2D (HLSL), Tilemaps, VContainer 1.19, Unity Test Framework; art: Python 3 + Pillow in the cloud (`art/`, `docs/architecture/art-pipeline.md`, skill `pit-pixel-art`).

**Spec:** `docs/design/interface-and-graphics.md` (The wind; Planned: meadow grass and water), `docs/design/world-and-locations.md` (Planned: water). The mock Yura approved (project files, outside the repo): `/mnt/project-files/living-world/v4/` (`index.html` runs in a browser; `template.html` holds the motion's formulas, `build.py` the tufts' and the reeds' drawing).

**Decisions (Yura, 2026-12-22, in the thread about bringing grass, trees and water to life):**

1. Grass, trees and water first; birds, weather, night and sound stay later ideas.
2. Tall grass that reacts to being stepped on, knee-high. It stands up again almost at once (a second was too long).
3. No wind effect on the flat ground itself (moving light bands looked strange); short swaying tufts on it instead.
4. A light wind. A stronger one can be chosen, and by default the wind changes by itself (2026-12-23, Task 5).
5. The order: wind for all plants, then meadows on the field, then ponds (one or two on the field, one in the village), not walkable.

**Approaches** (chosen by the builder; Yura left the how open):

| Way | For | Against |
|---|---|---|
| **A shader with a sway mask per sprite (chosen)** | One pass over what is drawn anyway; gusts travel across the map; the same wind bends grass, reeds and water; can react to steps; works with a later tile atlas | A mask must be drawn for each plant |
| Drawn frames (`AnimatedTile`) | No shader | Many frames per tree, every tree of a kind in step, no gusts, can't react to steps |
| A GameObject with a script per plant | Simple code | Thousands of plants on the field; the maps' tiles would have to be replaced |

**Out of this plan:** the windy weather and every other weather, night, birds and insects, sound, the windmill's turning sails, falling leaves; enemies that wander (planned as patrols, `docs/design/world-and-locations.md`).

**Where it runs:** code tasks in the second clone `E:\MyProjects\Pit-visual` on Yura's PC, under the visual pass plan's rules for that clone ("Where it runs" there). It started when the visual pass was done, so the two never share a branch or the clone. `CLAUDE.md` (Skills, no git worktrees) allows that clone for the visual pass and, after it, for this plan (Yura, 2026-12-22). Art is drawn in the cloud and imported by the PC session (the art flow).

**Milestones (one branch and PR to `main` each):**

| Milestone | Branch | What Yura sees |
|---|---|---|
| M1: wind | `living-world-m1-wind` | Every tree, bush, flower and tuft on the field and in the village sways in travelling gusts |
| M2: meadow grass | `living-world-m2-meadow-grass` | Knee-high meadows on the field that part under characters and enemies |
| M3: water | `living-world-m3-water` | Ponds on the field and in the village with ripples, glints, foam and reeds |

## Global Constraints

- `CLAUDE.md` and the guidelines hold; above all rule 8: presentation reads the world and never writes components. M1 and M2 change nothing in `Pit.Sim` or `Pit.Authoring`.
- Every strength, speed and size is a `PresentationConfig` field (or, per plant, its mask), never a literal in code.
- Motion moves by whole art pixels (texels of the sprite), never between them.
- Wind runs on unscaled time: it goes on while the game is paused and doesn't race when it is sped up.
- A steady frame allocates nothing and writes no tile.
- A sprite that exists keeps its name, canvas and pivot; sprites are not redrawn for the wind.
- The frame ceilings of `docs/architecture/measurements.md` stay as they are; each milestone runs `WallDenseFieldTests`, `BigFieldTests` and `VillageTests` against `main` in turn and writes the numbers there. A ceiling that would have to rise is Yura's decision.
- `main` is merged into the milestone branch before its PR, since Plan 06 moves at the same time.
- Each milestone's PR carries the screenshot tour's pictures; a still can't show motion, so it also carries a short GIF (Task 3 builds what writes its frames).

## Review Focus

1. **A prop without a mask** (a boulder, a fence, a house strip) drawn right after a tree: it must not take the tree's mask and wobble. → Task 2.
2. **A tree fading over a unit while it sways**: the crown fades as today, and the unit stays visible. → Task 2.
3. **The game left running for a day** (farming in the background): the wind still moves smoothly, with no jumps from a large clock. → Task 3.
4. **A long frame or the window restored after hours**: plants don't jump across the screen or freeze. → Task 3.
5. **A zoom where an art pixel is no whole number of screen pixels**, and the farthest one: an art pixel never tears in two and the crowns don't shimmer. → Task 2, and looked at in Task 3's GIF at `MaxZoom`.

---

## M1: wind (detailed)

**First, a probe (PC, before the art; thrown away after it):** the whole approach rests on a custom secondary texture reaching a custom shader through an `Individual` tilemap. Unity's manual doesn't say so; a forum answer confirms it for normal maps (https://discussions.unity.com/t/separate-normal-maps-for-separate-tiles-on-a-tilemap/835293), and a fixed Unity bug once made such textures white for atlas sprites (https://issuetracker.unity.com/issues/15817/secondary-textures-appear-white-when-sampling-them-from-the-sprite-atlas-in-tilemaps-in-a-shader). **Done 2026-12-23 on the PC, in the editor on Direct3D 12 (not in a player build): the approach holds.** A tile gets its own mask, a tile without one gets the default (black), and both hold for a tile whose color was changed as `PropFade` does; also from a `SpriteAtlas` (v2), and over 400 overlapping tiles with the SRP batcher on and off. What it showed for the shader:

- `_SwayMask_TexelSize` is always (1, 1), and `_MainTex_TexelSize` is right only where it makes the shader incompatible with the SRP batcher: take the size from `_MainTex.GetDimensions`.
- The mask shares the sprite's uv exactly, and every plant's mesh is its whole canvas. In an atlas the uv is the sprite's rect on the page, so the later map tile atlas needs padding or a clamp of at least the largest shift.
- In an `Individual` tilemap the translation of `UNITY_MATRIX_M` is the tile's pivot in world space, so the shader knows a plant's foot without the mask.
- GPU instancing stays off on `Plant.mat`: with an atlas and a shader the SRP batcher can't take, tiles were drawn with other tiles' sprites.

**Art (cloud, branch `living-world-m1-wind-art`, after the probe, before Task 1):** `art/field/wind.py`, a new set in `build.py`'s `SETS`, draws:

- the **sway masks** `<sprite>_sway.png`, each the size of its sprite and filled over the whole canvas (the shader reads the mask where the shifted pixel lands, also where the sprite is transparent), for `tree`, `pine`, `birch`, `dead_tree`, `bush`, the visual pass's `young_tree`, `young_birch`, `young_pine`, `fern`, `tall_grass`, `flowers_red`, `flowers_yellow` and the village's `flower_bed` and `garden_row`. Channels: **R** how far the pixel shifts at `bend` = 1 (255 = 8 art pixels): the plant's `sway` times (height above the foot / the plant's height) to the power 1.5, 0 at and below the foot; **G** the leaves' flutter (255 = 2 art pixels), 0 on trunks and bare branches; B and A are unread. The low plants (fern, tall grass, flowers, tufts) bend stalk by stalk, each from its own root; in the village's beds only what grows moves. The mock's values (`TREE`, `PINE`, `BIR` and the props in `template.html`) are the start. The mock's `bend` (`bendAt` plus the trees' slow sway) reaches about 2 times the wind's strength: about 0.8 in the light wind;
- the **short tufts** `grass_tuft_a.png` to `grass_tuft_c.png` (64×44, pivot like `flowers_red`: the middle, 16 px above the bottom), each with nine tufts of 4 to 6 blades, 5 to 14 px high, from a dark root to a light tip, spread over the cell (five paler ones, as first drawn, could not be seen in the game), and their masks.

At strength 1 (`bend` = 2, room for the windy weather) the shift must fit the sprite's empty margin at every height; `wind.py` stops with the sprite's name if it doesn't. `dead_tree` has no margin on its right near its top, so its sway eases off toward that edge; the others fit with the mock's values.

### Task 1: the masks come into the game

**Reviewers:** architecture, design
**Read:** design interface-and-graphics.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, content, testing

**Files:** `Art/Placeholders/`, `Art/Village/Objects/` (the masks and tufts with their `.meta`; each plant sprite's `.meta` names its mask); create `Art/Placeholders/Tiles/grass_tuft_a_tile.asset` to `_c_tile.asset` and put them on the `Placeholders` palette; modify `Tests/EditMode/Support/PlaceholderTiles.cs`, `Tests/EditMode/Content/LocationMapsTests.cs`.

**Interfaces:** produces the secondary texture name `_SwayMask` on every plant sprite: data, not color (texture type Default, sRGB off, alpha is not transparency, Non-Power of 2: None), point filter, no compression, no mipmaps. The tufts' tiles are `MapLayer.Decor`.

- [ ] **Step 1: failing tests:** `LocationMapsTests.Plants_HaveASwayMaskOfTheirSize` (every plant tile of the list above: its sprite has one secondary texture `_SwayMask` with the sprite's width and height), `ThingsThatStandStill_HaveNoSwayMask` (boulder, log, stump, stone, pebbles, mushrooms, branch, every fence, wall, building strip and village object but the two plants), `SwayMasks_AreImportedAsData`.
- [ ] **Step 2:** Import the art. `PlaceholderTiles.Decor` gets the three tufts. `ShippedField_*` asks every outdoor tile on the field: until Task 4 paints the tufts, list them there as not painted yet, and take that out in Task 4.
- [ ] **Step 3:** Tests green, docs (`maps.md`: the masks and their channels; `art-pipeline.md`: the script's row and the masks' import, which is not `Sprite`), commit `feat: sway masks for the plants, short grass tufts`.

### Task 2: plants bend in the wind

**Reviewers:** architecture, performance
**Read:** design interface-and-graphics.md; architecture maps.md, presentation-units-and-world.md; guidelines views-and-maps, presentation-rules, testing, performance-tests

**Files:** create `Assets/_Pit/Presentation/Wind.hlsl` (the gusts, shared with M2's and M3's shaders), `Plant.shader` (`Pit/Plant`), `Plant.mat`, `Scripts/Presentation/Map/Wind.cs`; modify `MapView.cs`, `PresentationConfig.cs` and its asset, `PresentationInstaller.cs`, and what draws the visual pass's map edges; for the shared shader (below) create `Scripts/Presentation/Map/SortedSpriteMaterial.cs` and modify `UnitViewFactory.cs`, `ProjectileViews.cs`; test support `Tests/EditMode/Support/PresentationRig.cs` (owns one `Wind` and disposes it), `PresentationFrame.cs`; tests `Tests/EditMode/Presentation/WindTests.cs`, `MapViewTests.cs`, `MainSceneTests.cs`, `SortedSpriteMaterialTests.cs`, `Tests/PlayMode/PlantShaderTests.cs` (built like `HitNumberOutlineTests`).

**Interfaces:**
- `PresentationConfig.PlantMaterial` (`Material`).
- `sealed class Wind : IDisposable`, `Material PlantMaterial { get; }`: a runtime copy of the config's material, so play never changes the asset, destroyed through `ViewDestroyer`.
- `MapView.Sync` gives `Wind.PlantMaterial` to the drawn instance's `Walls` and `Decor` renderers after `HideZones`; the prefabs keep their painted material. The trees past the map's edges stand on the drawn `Walls` too (visual pass M3), so they get it with them. A hall's walls (`EdgeWalls`) take the drawn `Ground`'s material and never sway. Indoors there is nothing to turn off yet: the cellar has no plants, and `IsIndoor` comes with the weather.
- `sealed class SortedSpriteMaterial : IDisposable`, `Material Material { get; }`: a second runtime copy of the config's material whose wind strength is always 0, for what sorts among the plants without being one: the units' layers (`UnitViewFactory`) and the projectiles (`ProjectileViews`). Added after the measurement of Step 3: a renderer starts a new batch wherever the shader changes between two sprites, and with the plants alone on `Pit/Plant` a crowd took about 85 to 140 SetPass calls more than on `main` (`docs/architecture/measurements.md`). A flashing sprite keeps `Pit/SpriteFlash`. Tests: `SortedSpriteMaterialTests.UnitsAndTiles_ShareTheShader`, `Material_HasNoWind`, `Material_HasNoInstancing`, `Dispose_DestroysIt`; `PlantShaderTests.NoWind_DrawsAUnitAsIs`.

`Plant.shader` starts from the locked URP's `Shaders/2D/Sprite-Lit-Default.shader` (the maps' material today, so 2D lights keep working for the night) and changes only where the sprite is sampled: `foot` is the tile's pivot (the translation of `UNITY_MATRIX_M`); the mask is read at the texel's center (`texel = floor(uv * size) + 0.5`, `size` from `_MainTex.GetDimensions`), so every screen pixel of an art pixel computes the same shift and none tears; the gust and the slow sway at `foot`, so a whole plant bends together; the flutter per clump of 6×5 texels; `shift = round(R * bend + G * flutter)` in texels, and `_MainTex` is read at `uv - shift`. `_SwayMask`'s default is `"black"`: no mask, no motion. The shader stays compatible with the SRP batcher, and the material's GPU instancing stays off.

- [ ] **Step 1: failing tests:** `WindTests.PlantMaterial_IsACopy`, `Dispose_DestroysIt`; `MapViewTests.DrawnMap_WallsAndDecorUseThePlantMaterial`, `DrawnMap_GroundKeepsItsMaterial`, `Prefab_KeepsItsMaterial`, `EdgePlants_UseThePlantMaterial`; `MainSceneTests`: the config has its `PlantMaterial` and its shader has no errors; `PlantShaderTests`, with the wind's values set by the test: `NoWind_DrawsTheSpriteAsIs` (pixel for pixel like `Sprite-Lit-Default`), `Wind_MovesTheCrown_NotTheFoot`, `Wind_DrawsOnlyTheSpritesOwnColors` (nothing is blended), `Wind_EveryTexelStaysWhole` (at 1.4 and at 5 screen pixels per texel, over several wind times: all screen pixels of a texel are equal), `PropBesideATree_DoesNotMove`, `FadedTree_KeepsItsAlpha`.
- [ ] **Step 2:** Implement, with fixed values for the time and the gusts until Task 3.
- [ ] **Step 3:** Run `WallDenseFieldTests` against `main` now, before the maps get more sprites, and report the difference. Tests green; `tools/format.ps1`; docs (`maps.md`, Drawing a map); commit `feat: plants bend in the wind`.

### Task 3: gusts travel across the map

**Reviewers:** architecture, performance
**Read:** design interface-and-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, testing

**Files:** modify `Wind.cs`, `PresentationLoop.cs`, `PresentationConfig.cs` and its asset, `guidelines/presentation-rules.md` (the frame order), `Tests/PlayMode/ScreenshotTour.cs`; tests `WindTests.cs`, `PlantShaderTests.cs`.

**Interfaces:**
- `Wind.Sync(float deltaTime)`, called by `PresentationLoop` right after `PropFade.Sync` with `Time.unscaledDeltaTime`. It advances a clock and the distance the gusts have travelled, both kept as `double`, and writes them with the strength to every material it holds (M2 and M3 add theirs).
- `PresentationConfig`, header "Wind", with the mock's light wind as the start: `WindStrength` 0.42 (0: no wind), `GustSpeed` 0.63 (tiles per second), `GustSize` (1.5, 0.95) (tiles), `MaxWindStep` 0.1 (seconds: a longer frame moves the wind by this much).

- [ ] **Step 1: failing tests:** `Sync_MovesTheGusts`, `NoStrength_WritesNoBend`, `LongFrame_MovesAtMostMaxWindStep`, `AfterADay_AFrameStillMovesTheClock` (the value the material gets, a `float`, still grows by one 60 fps frame's step within a tenth of it: wrap both values where the shader's pattern repeats), `SteadyFrame_NoAllocation`; `PlantShaderTests.AtTheWrap_ThePictureIsTheSame` (drawn just before and just after the wrap), `Paused_TheWindGoesOn` (PlayMode, `Time.timeScale` 0, as `HitNumberOutlineTests` does).
- [ ] **Step 2:** Implement. The gust pattern repeats after a whole number of its cells and every sway and flutter speed is a whole multiple of the clock's base turn, so wrapping shows no jump.
- [ ] **Step 3:** The screenshot tour also writes 60 numbered frames of the field, 1/15 s apart, at the default zoom and at `MaxZoom` (`TestResults/screenshots/wind/`, which git ignores). `captureDeltaTime` doesn't change unscaled time, so the frames are spaced in real time and turned into PNGs only after the last one. The PC session pushes them to the branch `living-world-m1-wind-shots` (deleted after the merge); the cloud session joins them into the GIF with Pillow.
- [ ] **Step 4:** Compare the GIF with the mock at the same zoom; tune the config, not the shader. Tests green; docs; commit `feat: gusts of wind travel across the map`.

### Task 4: short tufts on the flat grass

**Reviewers:** design, performance
**Read:** design world-and-locations.md (the big field, the hub), interface-and-graphics.md; architecture maps.md; guidelines views-and-maps, testing, performance-tests

**Files:** `Content/Locations/Maps/field_map.prefab`, `hub_map.prefab`; tests `Tests/EditMode/Content/ShippedFieldTests.cs`, `LocationMapsTests.cs`.

**Built differently (2026-12-23):** the tufts were to be ordinary `Decor` sprites. Measured so, they were too dear: the brawl's tick frames at 1920×1080 went from 16.19 to 17.07 ms on average, over `FrameCeilingMs` (16.67 ms). They are still painted on `Decor`, but `MapView` takes them off the drawn map and draws them together, in one mesh (`TuftMesh`; `maps.md`, Drawing a map; numbers in `measurements.md`). At the milestone's end the brawl at 1920×1080 is under that ceiling, 16.05 and 16.00 ms, since the shadows and health bars stay merged.

- [ ] **Step 1: failing tests:** `ShippedFieldTests.ShippedField_TuftsOnTheFlatGrass`: tufts stand on 12 to 20% of the walkable cells whose ground is plain grass (`grass_a_tile`, `grass_b_tile`, `grass_c_tile`), none on any other ground or on the entry; `ShippedField_DecorShareInRange` counts the decor without the tufts, its bounds unchanged. For the village only the tufts' check: it has no rule for its decor's share.
- [ ] **Step 2:** Paint them once with a throwaway batchmode script (editor closed, a fixed seed, in loose groups, only on cells without decor), as the field art pass did. No other tile of the maps changes: the test run compares ground, walls and zones with `main`.
- [ ] **Step 3:** The tufts up to double the field's decor sprites (about 2,600 to 4,400 beside today's 4,000), so run `WallDenseFieldTests` before the commit; if a ceiling breaks, lower the share and say so in the report.
- [ ] **Step 4:** Tests green; `world-and-locations.md` (the big field: the tufts' share); commit `feat: short tufts of grass on the field and in the village`.

### Task 5: a stronger wind, and a Weather tab to try it

**Reviewers:** architecture, design, ui; performance confirms in one line that only numbers sent to the shader change
**Read:** design interface-and-graphics.md, interface-settings-and-debug.md; architecture maps.md, presentation-input-and-settings.md; guidelines presentation-rules, testing

**Added 2026-12-23, after Yura saw the milestone's film:** he asked for a stronger wind as a variant, as in the mock, chose that the settings offer it and that the wind also changes by itself, which is the default, and asked for a test tab "Weather" in the settings for it. Names, levels, lengths and numbers are the builder's.

**Files:** create `Scripts/Presentation/Settings/WindChoice.cs`, `Scripts/Presentation/Map/WindLevel.cs`; modify `GameSettings.cs`, `SettingsStore.cs`, `SettingsCatalog.cs`, `Wind.cs`, `PresentationConfig.cs` and its asset; tests `WindTests`, `WindLevelTests`, `SettingsStoreTests`, `SettingsControllerTests`, `SettingsViewTests`, the picture tests, the tour and the speed tests (light wind).

**Interfaces:**
- `GameSettings.Wind`: `WindChoice` `Changing` (default), `Calm`, `Light`, `Strong`, kept in `settings.json`; an older file reads `Changing`.
- `PresentationConfig`, header "Wind": `LightWindStrength` 0.42 and `LightGustSpeed` 0.63 (Task 3's `WindStrength` and `GustSpeed`), `StrongWindStrength` 1, `StrongGustSpeed` 1.45, `ChosenWindEase` 1.4 and `ChangingWindEase` 0.08 (strength per second), the spells' `LightSpellSecondsMin`/`Max` 180 and 360, `StrongSpellSecondsMin`/`Max` 60 and 120.
- `WindLevel(config, settings, seed)`: how hard the wind blows (the choice, the spells, the easing); `Advance(step)`, `Strength`, `GustSpeed`. `Wind` keeps the clock, the gusts' way and the materials. The installer gives the seed, another one at every start.

- [ ] **Step 1: failing tests:** every level is reached exactly and without a jump of the strength or of the gusts' way; the gusts wrap at the strong speed; spells take turns within their lengths, the same for one seed; a hitch skips none; no allocation; the setting goes through the file; the tab's lines.
- [ ] **Step 2:** `Wind` follows the setting; the tab in the catalog; the tour, the film and the speed tests take the light wind and put the setting back.
- [ ] **Step 3:** The film at the strong wind for both zooms and a picture of the tab; no crown or tuft cut at its sprite's border, no gap between trunk and crown. Docs; commit `feat: a stronger wind, and a Weather tab to try it`.

**Milestone end:** `WallDenseFieldTests`, `BigFieldTests` and `VillageTests` against `main`; the tour; the GIF at the default zoom and at `MaxZoom`; the design docs' Planned rules for the wind and the flat ground become built; the whole-PR review; `main` merged in; the PR with the pictures; Yura's go.

## M2: meadow grass (outline)

- First step: `PresentationRig` gets the factories `CreateMapView` and `CreateUnitViewFactory` (deferred by M1's review), so a new constructor parameter changes one place in the tests.
- Small item: the spawning of enemies stands three times in the PlayMode tests (`MergedDrawTests.Spawn`, `WallDenseFieldTests.SpawnOnScreen`, `ScreenshotTour.SpawnEnemies`); it becomes one method in `GameScenes`.
- A new `Decor` tile `meadow_grass` is painted for a meadow's cells (in place of the tufts there; neither the decor's nor the tufts' share counts it, and `world-and-locations.md`, the big field, says so). When a map is drawn, each meadow cell becomes a few rows of blades, one behind another (runtime tilemaps, as `GroundBlend` makes them), so a unit stands between the rows: the blades nearer to the viewer cover its feet.
- What presses the grass is a small texture over the visible part of the map, written once a frame from the feet of the drawn units: which way the blades lean and how far. Pressed grass waits `GrassHoldSeconds`, then rises over `GrassRiseSeconds` (`PresentationConfig`; the mock's values are the start). The shader reads it together with `Wind.hlsl`. Nothing of it reaches the simulation.
- The blades sort on the units' layer, so they use this same shader and variant (`Pit/Plant`), not one of their own: another shader there breaks the units' batches (M1 Task 2).
- Loot and lying bodies press the grass down too, so neither is hidden (**[builder]**, to be agreed with Yura).
- Measured first: the meadow's rows are the most sprites this plan adds; a ceiling for the number of meadow cells on one screen comes out of that measurement. From M1: a sprite among the units' costs about 2 µs of a tick frame (measured at 640×480 only), and at M1's end the brawl on the fullest screen stood at 16.02 of 16.67 ms at 1920×1080 against `main` and at 16.43 in the whole suite. So there is room for 0.6 ms at best, about 300 blade rows, and 0.2 ms at worst, about 100 (an estimate). By the field's border take none for granted: the brawl took 16.79 ms there in the whole suite (printed only, no ceiling; `measurements.md`).
- **To ask before it starts:** where the meadows lie on the field and how large they are; whether loot and bodies press the grass; whether the village gets a small one.

## M3: water (outline)

- `MapTile` gets a flag that its ground tile blocks; `MapReader` counts such a cell as blocked (the bake's rule and `docs/design/world-and-locations.md` change together). Water blends into the shore on the dual grid like the other ground; its blend tilemap is drawn with a water shader: depth tones, ripples from two moving noise layers, glints, foam that breathes along the shore, rings now and then.
- `Wind.CreateMaterial` copies only the plants' material, and `GroundBlend` gives its tilemaps the painted `Ground`'s: the water's shader needs a way through both (M1's review).
- What of the water sorts on the units' layer (the reeds) uses this same shader and variant (`Pit/Plant`), for the same reason as M2's blades.
- Reeds are a `Decor` tile with a sway mask. The shore as a map edge comes with this milestone too (Yura, 2026-12-22: the visual pass M3 draws only forest and wall edges): an edge asset whose ground is this water (`MapEdgeAsset`, visual pass M3 Task 2).
- The field and the village are repainted by hand for the ponds. The field stays one walkable region, no zone or road loses a cell, no passage narrows to one cell; the village's walk spots stay linked.
- A skill aimed at a place (Fireball) and clicked past its reach on a cell nobody can stand on is refused, "No way there." (`ManualOrders.TryWalkToUse`). With ponds that would be common, since a shot's line over water is clear and the place isn't red: the character should then walk to the nearest cell the place is in reach from.
- **To ask before it starts:** whether water may block as a ground tile (Yura's rule of 2026-12-07: what blocks is painted on the wall layer); where the ponds lie; whether a stream with a bridge is wanted; whether arrows fly over water (they do unless Plan 06 M5 decided otherwise); whether fish ripple the water; how the ponds fit under the limit of blocked cells: a pond counts as blocked, the field stands at about 14.7 % and `ShippedFieldTests.MostBlockedShare` (15 %) leaves about 113 cells, so Yura chooses between raising it, counting water apart and thinning the forest.
