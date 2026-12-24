# Living world: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura 2026-12-22 (PR #71). M1 (wind) merged 2026-12-23 (PR #77). M2 (meadow grass and wheat) done 2026-12-24 (PR #84). M3 (water), detailed with Yura 2026-12-24, done 2026-12-24 (PR #94).

**Goal:** Grass, trees and water move: a light wind sways every plant, meadow grass parts under whoever walks through it, and ponds ripple.

**Architecture:** Presentation only, except deep water, which stops feet and not shots (M3). A sprite shader shifts a plant's pixels by whole art pixels; how much each pixel moves is painted in a second texture that comes with the sprite (a **sway mask**), so the painted maps, their sorting, the fade over units and the hover stay as they are. One class, `Wind`, runs the clock and the gusts for every material that uses them.

**Tech Stack:** Unity 6.6, URP 2D (HLSL), Tilemaps, VContainer 1.19, Unity Test Framework; art: Python 3 + Pillow in the cloud (`art/`, `docs/architecture/art-pipeline.md`, skill `pit-pixel-art`).

**Spec:** `docs/design/interface-and-graphics.md` (The wind; Meadow grass and wheat; Planned: water), `docs/design/world-and-locations.md` (Meadows and wheat; Planned: water). The mock Yura approved (project files, outside the repo): `/mnt/project-files/living-world/v4/` (`index.html` runs in a browser; `template.html` holds the motion's formulas, `build.py` the tufts' and the reeds' drawing).

**Decisions (Yura, 2026-12-22, in the thread about bringing grass, trees and water to life):**

1. Grass, trees and water first; birds, weather, night and sound stay later ideas.
2. Tall grass that reacts to being stepped on, knee-high; waist-high in some places, and a small wheat field in the village (2026-12-23). It stands up again almost at once (a second was too long).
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
| M2: meadow grass | `living-world-m2-meadows` | Knee-high and waist-high meadows on the field and a wheat field in the village that part under whoever walks there |
| M3: water | `living-world-m3-water` | Ponds on the field and in the village and a stream with a bridge and fords: ripples, glints, foam, reeds, splashes under the feet |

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

## M2: meadow grass

**Decided by Yura (2026-12-23):** the eight meadows of the builder's map; loot and lying bodies press the grass too; the village gets a small meadow on its outskirts and a small wheat field that is trodden down like grass; in some places the grass is waist-high, elsewhere knee-high. Grass stays only a look. The samples (project files, outside the repo): `/mnt/project-files/living-world/v5/` (`index.html`, `template.html` with the pressing's formulas, `build.py` with the drawing of the three kinds); the maps in `/mnt/project-files/living-world/m2/` (`meadows-map.png`, `village-map.png`). He saw the samples on 2026-12-23, 15:06, with two proposals, wheat in place of the garden beds by the mill and only knee-high grass in the wolves' clearings, and answered with a thumbs-up.

**How it is drawn:** a sprite per tuft is out of the question (about 2 µs of a tick frame each, with 0.2 to 0.6 ms of room). So a meadow is drawn in **strips**: one mesh for all of the meadow's blades whose feet stand in one band across the screen, sorted among the units by the band's place. The bands are cut by the height on the screen, not by lines of cells: neighboring lines overlap in height, so farther rows would be drawn over nearer ones. A band is 16 art pixels high near and 32 at the wide zoom (Task 1's result). A meadow 16 cells across is a few dozen strips. A unit stands before or behind a whole strip; the error is at most half a strip, and there the grass is pressed down anyway. In a strip the blades are clumps 16 art pixels wide, in rows 4 art pixels apart, the farthest first: about 16 quads per cell, 22,000 on the field. All kinds share one texture, so one strip can hold knee-high and waist-high grass and all strips share one material of `Pit/Plant`. The meadows have about 180 bands of 16 in all; `MaxZoom` over (60, 108) shows about 56 of them (340 cells).

**What presses it:** a list of **stamps** the vertex shader reads, no texture (Task 1: 0.14 ms against 1.3). Whoever stands or lies in the seen part of the map has one stamp that goes with it: its foot, its half width, how far it reaches toward the viewer, its strength and the share of its height a blade loses. Every bit of its way it leaves another one behind, which is held for a moment, rises and goes. A Burst job writes them into one buffer, sorted into bins over the window, so a clump reads only the stamps of its bin; the strongest wins. On a frame that ran a simulation tick the job rests and the buffer stays as it was.
- The window is the camera's view plus a margin of the tallest blade below and one frame's pan around. The shader gets its bounds; a foot outside stands.
- Who comes into the window, or stands there after a jump of the camera or a change of the location, presses **at once**, so nothing sinks into the grass in view; who appears in it goes down in a moment. `GrassPress` runs before the camera moves, so on a jump or a change of the location it centers the window on the camera's target, not on the last frame's view.
- The buffer is always bound, also with no grass on the map: Unity draws nothing with a shader whose buffer is missing.

**Constraints of this milestone:** nothing in `Pit.Sim`; entering the field stays under its 150 ms (132 to 138 ms at M1's end), so a meadow is built when it first comes near the screen (by calculation under 2 ms each at bands of 16; all at once took 11); the brawl standing **in** the grass is measured, not only the one beside it.

### Task 1: a speed probe (done 2026-12-23, 17:46; thrown away)

The plan's first idea, three strips to a line of cells and a 512×512 press texture, cost 2.96 ms and is dropped. What came out, in the 1920×1080 brawl standing in the meadows (tick frames less the simulation's time, with and without in turn; details in `measurements.md`):

| | `MaxZoom` | Default zoom |
|---|---|---|
| The changed shader alone | −0.10 ±0.20 ms | |
| Bands of 16, list of stamps | +0.48 ±0.13 and +0.31 ±0.12 ms | +0.23 ±0.08 ms |
| Bands of 32, list of stamps | +0.22 ±0.11 ms | |

- The gate was 0.2 ms. The best way, bands of 16 near and 32 at the wide zoom, stands at that limit and isn't proven under it. **Yura (2026-12-23, 17:47):** the meadows stay as on the map, at about 0.2 ms in the biggest brawl. `FrameCeilingMs` stays; measured again at Task 4.
- Nearly all of it is the render call, about 4 µs for every strip on the screen (67 of 16 at `MaxZoom`, 34 of 32; 32 at the default zoom); SetPass calls don't grow. The graphics card: a full screen of waist-high grass 0.59 ms.
- A mesh is sorted by the middle of its bounds; 0.000004 units decide. On an exact tie units, arrows, fences, boulders and trees were drawn over the strip.
- For the real code: mix the bits of `math.hash`, or the choice of clumps shows diagonal stripes; the brawl reached 875 stamps, those left behind included. The probe's code is kept as a patch in the project files (`/mnt/project-files/living-world/m2/probe/`): a source of ideas, not to be copied unread.

**Seen on the probe's pictures (2026-12-23), for the tasks below:**
- A meadow's outline follows its cells like the teeth of a saw, and so does the border between the knee-high and the waist-high grass. **Yura (2026-12-23, 17:49):** the corners are too sharp at both. So not the cell but a soft share decides, at each clump's own foot (Task 3; the script of the picture shown to him: `/mnt/project-files/living-world/m2/edge.py`, the numbers go to `PresentationConfig`):
  - the share of meadow around the foot: every cell within 1.35 cells counts with the weight (1 − d²)², d its distance as a share of that; a clump stands where the share, plus smooth noise of ±0.17 (22×13 art pixels) and ±0.08 of its own, is above a half, so corners round off and edges fray; never on a blocked cell, a road or dirt. The same share for the high cells, with ±0.15 and ±0.1, decides between waist-high and knee-high;
  - heights slope: a clump at the outer edge has 0.55 of its height, growing inward; a waist-high one at the inner border 0.62, and the knee-high ones beside it grow a little. The clump's quad gets lower, as under a press, so no other sprites are needed;
  - a waist-high clump stands only where the meadow's own share, before the noise, is at least `HighGrassShare`: so a knee-high ring stands around a waist-high patch, and its dark foot never shows at the meadow's edge;
  - the wheat keeps its straight sides along the fence: its share is the cell itself, with a little of the noise.
- A cell with a bush or a small prop leaves a dark notch in the grass. Inside a meadow only what blocks stays (boulders, fences, trees), and the grass in front of it covers its foot, which is right (Task 4).
- In waist-high grass and wheat a rat, loot and a body were hardly seen although the grass was pressed, and the dents had hard, dark edges like holes. Under what lies and around beasts the blades go down to a few pixels as far toward the viewer as the blades are high; the dent's edge is soft (the press is read at both ends of a clump's root and goes from one to the other), and the blades in it don't darken much (Task 5: pictures of a rat, a wolf, a body and an item in all three kinds, looked at before the commit).

### Task 2: groundwork in the tests

**Reviewers:** architecture
**Files:** `Tests/EditMode/Support/PresentationRig.cs` and every test that builds a `MapView` or a `UnitViewFactory`; `Tests/PlayMode/GameScenes.cs`, `MergedDrawTests.cs`, `WallDenseFieldTests.cs`, `ScreenshotTour.cs`.

- [ ] `PresentationRig.CreateMapView(...)` and `CreateUnitViewFactory(...)`: the only places in the tests that call the two constructors.
- [ ] One method in `GameScenes` creates one enemy at a place; `MergedDrawTests.Spawn`, `WallDenseFieldTests.SpawnOnScreen` and `ScreenshotTour.SpawnEnemies` call it and keep what is their own (geared characters, the order, the restore). No test changes what it checks; the affected tests are green. Commit `refactor: one place in the tests makes map views and spawns enemies`.

### Task 3: the grass and the wheat stand

**Reviewers:** architecture, performance, design
**Read:** design interface-and-graphics.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, content, testing, performance-tests

**Files:** art `art/field/meadow.py` (cloud) → `Art/Placeholders/meadow_blades.png` with `meadow_blades.manifest.json` (each clump's rectangle and pivot), `Art/Village/Ground/wheat_soil.png` and its 16 blends, all on the branch `living-world-m2-meadows-art`; tiles `meadow_grass_tile` and `meadow_grass_high_tile` in `Art/Placeholders/Tiles/` on the `Placeholders` palette, `wheat_tile` in `Art/Village/Tiles/` on the `Village` palette, beside `garden_row_tile`; `Scripts/ContentAssets/MapTile.cs`; create `Scripts/Presentation/Map/MeadowStrips.cs`; modify `MapView.cs`, `Wind.cs`, `Plant.shader`, `PresentationConfig.cs`, `PresentationInstaller.cs`, `Pit.Presentation.asmdef` (Burst and what its jobs need; the first job in presentation, so `guidelines/structure.md` says so); tests `MeadowStripsTests.cs`, `MapViewTests.cs`, `PlantShaderTests.cs`, `LocationMapsTests.cs`.

**Interfaces:**
- `MapTile.Clumps` (`Sprite[]`, empty for every other tile): a `Decor` tile with clumps is drawn in play as grass on its whole cell; its own sprite is only for painting. All clumps of all kinds are cut from one texture (checked by a test).
- `sealed class MeadowStrips`, `Draw(LocationMap map)` and `Clear()` as `TuftMesh`: takes the cells with clumps off the drawn `Decor`, builds the strips under the map on `UnitLayer`, a strip per meadow and band (so those off the screen are culled). A meadow is a group of touching cells (`MeadowFinder`). Which band height is drawn goes by the zoom (`GrassWideZoom`, `PresentationConfig`); each is built once. What overlaps the screen (in the first `Sync` of a map the screen around the camera's target) is built at once, in the height the zoom shows; everything else within a screen of it, and the other height of what is near, at most one meadow in one height a frame, the shown height before the other, the nearest first. A zoom switch before the other height exists builds it at once for what is on the screen. Which clump and how far it is moved in its row comes from the cell's own coordinates, so a map looks the same on every visit.
- `Wind.CreateGrassMaterial()`: `CreateMaterial(Sprite)` is for a sprite that is its whole texture; this one leaves `_SpriteFrame` at 0 and sets `_Grass` to 1, a value in `UnityPerMaterial` that is 0 on every other material. Each vertex carries its clump's foot, its rectangle in the texture and its height, which only `_Grass` 1 reads: what a shader gets for a sprite, which has none of these, is not documented. The wind bends a blade by its height above the foot, not by a sway mask (the sheet has none), and a clump's quad leans with it in the vertex shader, so the rectangles stay tight; nothing is read outside of them.
- `MapTile.Soil` (a ground `MapTile`, only with `IsSown`): what the drawn `Ground` gets under what is sown. The tall grass has none, the ground there stays as painted: at first it had `grass_dark_tile`, whose about 1,700 more blending tiles made the brawl's tick frames 0.91 ±0.17 ms (1920×1080) and 1.15 ±0.10 ms (640×480) longer (`measurements.md`, 2026-12-23). So which ground a meadow's edge may fray onto is said by the ground itself: `MapTile.IsBare` (road, dirt, cobbles, the floors, the wheat's soil) bars it. Wheat has a new `wheat_soil_tile` (furrowed earth, blending like the cobbles, `Art/Village/Tiles/`). `MeadowStrips.Draw` changes the drawn `Ground`'s cells before `GroundBlend.Draw`; the prefab's ground stays as painted.

- [ ] **Step 1: failing tests:** a meadow far away isn't built, one that comes near is, once; the zoom switches the heights and nothing is drawn twice; the cells leave `Decor`, everything else stays; a strip per band and meadow, every row whole in the band its feet stand in; the farther strip is sorted behind the nearer one, and a unit in between lies between them; two draws of a map are alike; `Clear` destroys meshes and gives the material back; no clump cell on a map: no object; the shader: no wind draws a clump pixel for pixel, wind moves the tip and not the foot, no neighbor's pixel of the sheet ever shows, a sprite is drawn as before.
- [ ] **Step 2:** implement; the two meadow tiles stay out of `PlaceholderTiles.Outdoor()` until Task 4 paints them (as M1's tufts did), or the shipped field's test is red. Entering a test map with the final number of cells, and the brawl in it, against the probe's numbers.
- [ ] **Step 3:** tests green, `maps.md`, `art-pipeline.md`, `guidelines/views-and-maps.md` (its whole-texture and one-mesh rules); commit `feat: meadow grass and wheat, drawn in strips`.

### Task 4: meadows on the field, a meadow and wheat in the village

**Reviewers:** design, performance
**Read:** design world-and-locations.md; architecture maps.md; guidelines views-and-maps, testing

**Files:** `field_map.prefab`, `hub_map.prefab`; tests `ShippedFieldTests.cs`, `LocationMapsTests.cs`; `ScreenshotTour.cs`.

- [ ] **The field:** the eight meadows, center and half sizes in cells: (35, 48) 8×7, (51, 37) 8×6, (105, 102) 12×11, split by the road, (119, 128) 9×8, (82, 60) 6×6, (27, 96) 6×6, (155, 76) 10×8, (63, 145) 9×8; an uneven outline; only on plain, dark or strewn grass (no dry grass, dirt or road, none next to a road or dirt, no blocked cell); about 1,400 cells. Tufts, bushes and small decor there go; what blocks stays. **Waist-high** patches of 15 to 40 cells in five of them, around (31, 45) in the 1st, (109, 98) in the 3rd, (119, 129) in the 4th, (155, 76) in the 7th and (63, 145) in the 8th (the middles of the 1st and the 3rd are dirt and road). The 5th and 6th lie in the wolves' clearings and stay knee-high, so a fight there is easy to read.
- [ ] **The village:** wheat takes the place of the garden beds by the windmill, cells (6..11, 50..55), its fence and gap as they are; a meadow of about 90 cells around (56, 51) at the far edge by the trees, waist-high in its middle. Only walkers walk here, in straight lines between linked walk spots (`VillageConfig.LinkCells`), so new walk spots lead through both: (9, 53) in the wheat, linked through the gap to the spot at (9, 48); (54, 45) by the meadow, linked to (54, 38), and (56, 51) in its middle, linked to that one. Without them nobody would ever tread either down.
- [ ] **Failing tests first:** `ShippedField_MeadowsOnGrass` (the count, the ground, walkable, no road beside, no waist-high cell on a wolf's spawn cell), `Village_WheatInItsFence`, the new walk spots linked to the others; the decor's and the tufts' shares count no meadow cell. Painted with a throwaway script and a fixed seed; ground, walls and zones are the same as on `main` but for the three walk spots. `PlaceholderTiles.Outdoor()` takes the two meadow tiles now.
- [ ] Once painted: entering the field and the brawl, in turn with `main`, at a fixed cell. `world-and-locations.md`; commit `feat: meadows on the field, a meadow and wheat in the village`.

### Task 5: the grass gives way

**Reviewers:** architecture, performance, design
**Read:** design interface-and-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, testing, performance-tests

**Files:** create `Scripts/Presentation/Map/GrassPress.cs`; modify `Plant.shader`, `Wind.cs`, `PresentationLoop.cs`, `PresentationConfig.cs`, `PresentationInstaller.cs`, and what must tell where its things are drawn, read-only: the unit views, `Corpses` and `Bodies`, `LootViews`, `HubWalkers`; if the wide strips' sorting moves, `MeadowStrips.cs`; tests `GrassPressTests.cs`, `PlantShaderTests.cs`, `PresentationLoopTests.cs`, `MeadowPictureTests.cs`.

**Interfaces:**
- `sealed class GrassPress : IDisposable`, `Sync(float deltaTime)` right after `HubWalkers.Sync`, when everything that presses is in its place for the frame. Unscaled time, at most `MaxWindStep` a frame: the grass rises in real time, also while the game is paused or sped up.
- Who presses: every drawn unit and every walker of the village at its feet, as wide as its body; loot and lying bodies, flatter. For whoever is drawn lower than `GrassTallUnit` (`PresentationConfig`, in units, against the height of the first idle frame's drawn pixels; between beasts and humans, about 45 art pixels: a human is 52 to 54, a wolf and the rat king 31 to 37, a rat 17 to 20; a test over the shipped enemies checks who is on which side) and for loot and bodies the patch reaches farther toward the viewer, by the blades' own height, so the stalks before them don't cover them. The others keep the grass up to their waist.
- `PresentationConfig`, header "Grass", the samples' values as the start: `GrassPressSpeed` 14 per second, `GrassHoldSeconds` 0.15, `GrassRiseSeconds` 0.5, `GrassPressed` 0.62 and `GrassFlat` 0.86 (the share of its height a blade loses under a walker and under what lies), `GrassTallUnit`.
- No meadow in the window: no job, no upload.
- **Built otherwise than planned (2026-12-24):** `GrassPress.Sync` runs after `CameraRig.Sync` and `MeadowStrips.Sync`, not right after `HubWalkers.Sync`: only there is the camera's target in its place on a new map, and the grass built. Loot stays on the ground layer, under all units; the grass lies flat around it, and over the icon itself no blade is drawn: at first by a bare place in the stamp, which failed with three items close together; since Task 6 by depth.
- A person in waist-high grass is seen from about the waist up at `MaxZoom` too, its legs still covered, as the design doc says. After Task 3 hardly more than the hair shows there: a wide strip covers whoever stands in its middle also with the grass of up to 16 pixels behind. If the press alone doesn't do it, try sorting the wide strips nearer to their far edge, never in an exact tie with a cell's middle.

- [x] **Step 1: failing tests:** a unit's feet press, a unit farther away doesn't; the lean points away; it holds and then rises within its time; standing keeps it pressed; loot and a body press flatter; a picked item's grass rises; the rat's patch reaches farther than the bandit's; the camera panning and jumping: no old press shows; a walker's way behind it rises in the order it was trodden; more stamps than the buffer holds: the farthest from the screen's middle go, nothing breaks; a location with units already in the grass is pressed on its first frame; a foot outside the window stands; a person in waist-high grass at `MaxZoom` is seen from about the waist up and its legs aren't, with its feet at the worst place in a wide strip (`MeadowPictureTests`, and a picture looked at before the commit); the steady frame allocates nothing; the shader draws a pressed clump lower, with only the sprite's own colors.
- [x] **Step 2:** implement. Timed at the milestone's end (2026-12-24, `measurements.md`): the press costs the brawl nothing that shows on tick frames, 0.3 ms on the others and nothing on the graphics card.
- [x] **Step 3:** tests green, docs (`presentation-rules.md`: the frame order); commit `feat: grass bends under feet, loot and bodies`.

### Task 6: marks on the ground stay in sight

**Reviewers:** architecture, design
**Files:** `GroundMark.shader`, `Plant.shader`, `LootViewFactory.cs`, `PathLines.cs`, `AimShape.cs`, `ScreenshotTour.cs`; tests `MarkPictureTests.cs`, `MeadowPictureTests.cs`.

Marks lie on the ground layer, under the grass, so aiming and a path in a meadow would be blind. **[builder]** No blade is drawn over a mark's own pixels, and the grass beside them stands as it did: a mark writes a depth of its own, behind which the tall grass stands (`Pit/GroundMark`, `docs/architecture/maps.md`). The same for a ground item's icon, in place of Task 5's bare place, which failed with three items close together.

- **Built otherwise than planned (2026-12-24):** the plan had the blades pressed to nothing by stamps, reaching toward the viewer by the blades' height. A stamp is an ellipse of a limited size with a soft edge, so a line would have been a wide lane, a ring a chain of stamps, and each would have counted against the buffer. No mark makes a stamp now. The inside of an aimed area cuts nothing: it lies under the blades, so in standing grass only the area's edge shows. A landed area on the ground (the taunt's wave) has a shader of its own, `Pit/GroundArea`, whose edge cuts the grass and whose faint inside doesn't.

- [x] **Failing tests first:** in all three grasses, at the default zoom and at `MaxZoom`, no blade covers a pixel of a path line, its ring, a circle, a cone or the range's ring, and every pixel beside them shows the grass it had (`MarkPictureTests`); two and three items close together are seen whole (`MeadowPictureTests`); moving the aim allocates nothing (`AimShapeTests`).
- [x] The tour gets pictures in the meadow, in the waist-high patch with rats, loot and a body, of the wheat, and of aiming in the grass; the film gets a walk through it. Docs; commits `fix: loot in the grass is never covered`, `feat: paths and aimed shapes part the grass`.

**Milestone end:** as M1's: speed against `main` (the brawl in a meadow and by the border, `BigFieldTests`, `VillageTests`), the PlayMode suite, the tour, a GIF; the design docs' Planned rules become built; the whole-PR review; the PR; Yura's go.

**To watch (Review Focus of M2):** (1) aiming and path lines in the grass (Task 6); (2) rats, loot and bodies in waist-high grass; (3) the camera panning or jumping to another group: no ghost of an old press; (4) a crowd in one meadow: speed; (5) a paused and a sped-up game: the grass rises in the same real time.

## M3: water

**Decided by Yura (2026-12-24, 01:50, on ten questions with samples):** the look of the samples; different waters may have different colors, above all in different locations; two ponds on the field and one by the village's mill with a jetty, as on the maps; deep water is a ground tile that blocks (an exception to his rule of 2026-12-07 that what blocks is on the wall layer); arrows and the fireball fly over it; a fireball aimed at a far place on water walks up to it; a stream with a bridge in one place and, in another, shallow water that characters wade through; rare rings of fish; the shore as a map edge waits for the first location by water. From his notes: whoever walks in shallow water splashes. The limit of blocked cells was never his: it is the builder's to set.

**Shown to him, the builder's calls (his to change):** two fords, one on each side of the bridge, so the way round stays short (the longest grows by 18 cells); wading costs no speed; the field's two ponds marsh green (`marsh`), the stream and the village's pond bluer (`lake`). **Told to him with the plan:** an enemy that set out round deep water keeps its target long enough to get there (Task 2; bounded in time since, `WaterChaseTicks`); a click on deep water walks to the nearest shore (Task 2).

The samples (project files, outside the repo): `/mnt/project-files/living-world/m3/` (`index.html` runs in a browser; `src/template.html` holds the water's formulas and colors, `src/bake.py` the shore, the bed of the ford and the cells, `src/deck.py` the bridge and the jetty; `field-map.png`, `village-map.png`; `cells.json`: every cell for the maps, written by `src/cells.py`, which gives pockets the water would cut off to the water, leaves no cell of the field tight for a wide enemy, and names the shallow cells and those covered by the bridge and the jetty).

**How it is drawn:** a water's cells are taken off the drawn `Ground` (their `Under` lies there instead) and each water, a group of touching cells of one look, becomes one mesh on the ground layer: one draw. Its shader reads a small baked picture of the water (how near the shore, how shallow) and makes everything else from noise and the clock: the shore's frayed line, the earth bank under the far shore, the tones by depth, ripples, glints, breathing foam, the rings. So nothing of it costs script time in a frame, and shapes stay free of the grid as the meadows' do. Flat things on the water (the bridge's deck, the jetty, lily pads) lie above it on the ground layer; what stands (reeds, the bridge's rails) stays on `Decor` among the units.

**Constraints of this milestone:**
- It starts when M2 is merged. Plan 06 M8's charge changes `CollisionLayers` and `ShotLine` too: whichever is merged second takes the other in and adds Task 1's last step (1b), knockback and charge at the water; no other task waits for M8.
- **Entering a location comes first.** On M2's final build the shipped test enters the field in 131 to 137 ms, but a group standing in the dearest meadow (64, 84) in 147.6 on average against 138.0 without meadows, one entry of six at 162 (`main` too had one at 164), with a ceiling of 150 (`measurements.md`). So Task 3 starts by finding those 10 ms (what the strips do before the first frame that could wait, or run in jobs beside the ground's baking) and adds that place to the shipped test; then baking the field's three waters stays under 3 ms, in Burst jobs, and the ceiling stays 150.
- The brawl beside and in the stream stays under `FrameCeilingMs`. **Not met by the far pond (2026-12-24):** its tick frames are over it in most runs at 1920×1080 (`measurements.md`). [Yura, 2026-12-24]: merge; the brawl under the ceiling moves to the fullest screen without water, the one by the pond is measured on its own and watched.
- The files of the ground's drawing (`GroundBlend`, `MapView`, the blend tiles, `Plant.shader`, `Wind.hlsl`) are this milestone's until it is merged; the drawing speed plan's M2 (`2026-12-24-drawing-speed.md`) starts with the unit layers (agreed 2026-12-24). The water tiles stay out of its atlas: their cells are not drawn as tiles.
- The balance of enemies near the water isn't tuned.

### Task 1: deep and shallow water in the simulation

**Reviewers:** architecture, design, performance
**Read:** design world-and-locations.md, combat.md (Bows, A clear line; Knockback; Charge in skills.md); guidelines movement, content, systems, testing; architecture maps.md (the map bake)

**Files:** `Scripts/ContentAssets/MapTile.cs`, create `WaterDepth.cs`; `Scripts/Authoring/MapReader.cs`, `MapCells.cs`, `ContentAssetConverter.cs`; `Scripts/Sim/Content/` (`LocationDefinition`, `LocationBlob`, `LocationContentBuilder.cs`), `Physics/CollisionLayers.cs`, `Physics/ColliderLibrary.cs`, `Locations/LocationBootstrapSystem.cs`, `Navigation/PathSmoother.cs`, `Navigation/NavGridView.cs` (`IsDeepWater`); for 1b M8's `ShotLine` body sweep and `GetUnitSphere`; tests `MapReaderTests.cs`, `ContentBlobTests.cs`, `MovementTests.cs`, the shot line's and the charge's fixtures.

**Interfaces:**
- `enum WaterDepth { None, Deep, Shallow, Covered }`, field `MapTile.Water`, only on the `Ground` layer (the bake refuses it elsewhere). `Deep` blocks its cell. `Shallow` and `Covered` are walkable; `Covered` is the water under a bridge or a jetty: it looks deep and nobody gets wet there. So a bridge needs no rule of its own.
- `MapCells.BlockedCells` holds the deep cells too; `MapCells.DeepWaterCells` lists the deep ones without a wall tile. `LocationBlob.IsDeepWater` (a `BlobArray<bool>` beside `Walkable`): true where only water blocks.
- `CollisionLayers.Water`, a layer beside `Wall`: units collide with both; the ray of `ShotLine` asks for `Wall` alone, `PathSmoother` for `Wall | Water`. `CreateWalls` makes its runs per kind, so a run never holds both. `ColliderLibrary` keeps wall boxes by their size alone and always with the wall's filter: the key gets the layer (`GetWallBox(size, layer)`), or a pond's box would stop arrows and a row of trees let them through.
- 1b, with M8: whether a **body** fits through (the charge's sweep) asks for `Wall | Water`, and the charging body's own collider (`passesUnits`) collides with both. A push needs nothing: it only sets a velocity.

- [ ] **Step 1: failing tests:** `Read_DeepWater_Blocks`, `Read_ShallowAndCovered_Walkable`, `Read_WaterOnAnotherLayer_Throws`, `Read_WallOnDeepWater_IsNoWater`; a unit ordered across deep water goes round, one pushed or crowded against it stays out; a path isn't straightened over it; a wall and a water run of one length in one world: only the wall stops a shot; a bow shoots across it and not through a tree beside it; an enemy on the far shore is a target for a bow and not for a sword that has no way; a path leads through shallow and covered cells at the usual speed; a map without water makes the same wall bodies with the same filters. 1b: `Push_AtWater_StopsBeforeIt`, `Charge_AcrossWater_Refused`, `TargetWalksBehindWater_BodyStops`.
- [ ] **Step 2:** implement. **Step 3:** affected tests green, `world-and-locations.md` (Planned: water), `combat.md` (A clear line), `guidelines/movement.md`, `maps.md`; commit `feat: deep water stops feet, not shots`.

### Task 2: the way round, and aiming at the water

**Reviewers:** architecture, design
**Read:** design interface-and-graphics.md (Controls), combat.md (Enemies answer; the planned leash), world-and-locations.md; guidelines requests, systems, testing
**Files:** `Scripts/Sim/AI/ManualOrders.cs`, `ManualCommandSystem.cs`, `EnemyDecisionSystem.cs`, `UnitFactory.cs`, `DecisionContext.cs`, `ManualOrder`'s component; tests `AimedUseTests.cs`, `TargetAimingTests.cs`, the enemy decision and manual order fixtures.

- **A place on water past the reach.** Within reach with a clear line it is a good one already after Task 1. Otherwise `TryWalkToUse` refuses every cell nobody can stand on, "No way there.". Now, when the place is water, or ground one can stand on with deep water on the straight line there (else the character would go all the way round to a place it can hit from its own shore), the character picks **once**, when the walk starts, a cell to use the skill from and keeps it in the order: of the walkable cells of its own region whose center has the place in reach with `WaypointReachDistance` to spare and, for a shot, a clear line, the one nearest to the character. It walks there and uses the skill as soon as it is in reach with a clear line. No such cell, or refused on arrival: "No way there.". The search is bounded by the reach, runs once a walk and allocates nothing. A place on a wall, a tree or a rock stays refused. A named unit across water is walked to as before (tech debt, `roadmap.md`).
- **A click on deep water with no skill** walks to the walkable cell of the character's own region nearest to the clicked place, picked once when the order is taken; the order holds that cell's center (ponds make this click common; today such an order ends without a word). On other blocked cells nothing changes.
- **An enemy going round the water. [builder]** It sees a character straight across, and the way to a bridge or a ford leads it out of its aggro range, or takes longer than `RetaliationTicks`: today it would give up halfway, walk home, see the character again and turn back, and an archer would kill it for free. So an enemy that walks after a target it holds by the rules above (its taunter, one it sees in its aggro range, or its attacker within `RetaliationTicks`) with deep water on the straight line between them remembers it, in a component of its own added by `UnitFactory` (`RoundWaterTarget`): the target and the tick. Every further such tick renews it; a clear line, or holding the target by the memory alone, never does. For `WaterChaseTicks` (config, beside `RetaliationTicks`) from the last such tick that target stays the last candidate, after a taunter, those in the aggro range and the attacker, also once the water is behind it and the line is clear. So it gets to whoever stands on the other shore, and gives up on one who walks off, only later than without water. It is cleared earlier when a skill reaches the target, another target is chosen, the target falls or leaves, or no way is left; a fall counts from the last renewed tick, so a character that fell and came back is forgotten, and one seen again across the water in its new life is not. Its value, first an estimate, was settled in Task 4 at 220: a test measures the longest way round on the painted field and fails when it leaves less than 15 % of room. Without water between them every rule is as today. The planned leash (`combat.md`) has to keep this exception.

- [ ] **Failing tests first:** `FarPlaceOnWater_WalksUpAndUses`, `NearestShoreBehindTree_TakesClearOne`, `NearestShoreIsCutOff_TakesOneItCanReach`, `PlaceInTheMiddleOfAWideWater_Refused`, `FarPlaceOnTree_StillRefused`, `NewOrder_CancelsTheWalk`, `ShoreIsPickedOnce`, `FarPlaceAcrossWater_UsedFromTheShore`; `MoveOrder_OnWater_WalksToTheShore`; `Enemy_AggroAcrossWater_Arrives`, `Enemy_ShotAcrossWater_Arrives`, `Enemy_PastTheBridge_StillFollows`, `Enemy_TargetFellAndCameBack_Forgotten`, `Enemy_NoWaterBetween_LosesTargetAsBefore`, `Enemy_WayGone_WalksHome`, `Enemy_TargetWalksOff_GivesUpAfterWaterChaseTicks`, `Enemy_TargetInSightOnAClearLine_DoesNotRenew`. The speed test of the walled crowd once.
- [ ] Docs (`interface-and-graphics.md`, Controls; `world-and-locations.md`; `combat.md`; `guidelines/requests.md`, `systems.md`, `tick.md`); commit `feat: far water is walked up to, and enemies come round it`.

### Task 3: the water's surface

**Reviewers:** architecture, performance, design
**Read:** design interface-and-graphics.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, structure, testing, performance-tests; Unity's pages on URP 2D lit HLSL shaders and `Texture2D.GetPixelData` for the locked version

**Files:** create `Scripts/ContentAssets/WaterLook.cs`, `Scripts/Presentation/Map/WaterSurface.cs` with its jobs, `Water.shader`; modify `MapTile.cs`, `MapView.cs`, `Wind.cs`, `MeadowStrips.cs` or `IsBare`'s doc, `PresentationConfig.cs`, `PresentationInstaller.cs`; content `Art/Placeholders/Tiles/water_*_tile.asset` on the `Placeholders` palette, two looks in `Content/`; art `art/field/water.py` (the ford's bed, a tiling picture; the tiles' painting sprites); tests `WaterSurfaceTests.cs`, `WaterShaderTests.cs`, `MapViewTests.cs`, `LocationMapsTests.cs`, `MainSceneTests.cs`.

**Interfaces:**
- `WaterLook` (a ScriptableObject, menu `Pit/Content/Water Look`): eight tones from the darkest to the lightest, the glint's and the foam's color, the ripples' speed, how clear the shallows are. `MapTile.WaterLook`, required with `Water`; `MapTile.Under` is required there too. A new location's water is a new look and its three tiles, no code. Shipped looks: `marsh` and `lake`, the sample's first two rows of `TONES`; mountain and cave wait for their locations.
- `sealed class WaterSurface`, `Draw(LocationMap, GroundTiles)` after `MeadowStrips.Draw` (whose edges read `IsBare` from the drawn ground) and before `GroundBlend.Draw`, and `Clear()`, as `MeadowStrips`. It keeps the depth and the look of every cell it took: `TryGetShallow(int2 cell, out WaterLook look)` for Task 5. It finds the waters (touching cells of one look, at any depth), puts `Under` in their cells, bakes one texture a water (8 texels a cell; only blocks within a cell of water are computed, the stream's bounds are mostly land; two channels: the softened share of water around the point, the share of shallow) and builds a mesh a water over its cells and one cell around, for the bank. A shore follows the same rule as a meadow's edge: a softened share plus noise passes one half (`WaterEdge`, `PresentationConfig`), never past a cell that isn't touched by the water. A bank cell between two waters belongs to one of them (the nearer, on a tie the first), or both would draw a shore there.
- `PresentationConfig.WaterOrder` on the ground layer above `TuftOrder` and below the new `FlatOrder` (Task 4), both below `EdgeShadeOrder`: the darkness past the outline lies over the water too. `MainSceneTests.GroundLayerOrders_InSequence_NoneShared` gets both.
- `Pit/Water` includes `Wind.hlsl` for the noise and the clock (`Wind.CreateWaterMaterial(WaterLook)`, written to by `Sync` as the others): ripples run faster in a stronger wind and slowly in a calm. How far they have run is summed up frame by frame in `Wind`, one phase a look, wrapped at the noise's period, as the gusts' way is: a time multiplied by a speed jumps when the wind changes. All moves by whole art pixels. The rings of fish come from a hash of the clock and a coarse grid, none in shallow water, their pace a whole number of cycles in `Wind.ClockPeriod` (`PresentationConfig`), so nothing jumps when the clock wraps; no script runs for them.
- `IsBare` on every water tile, so a meadow never frays onto it; no tuft, bush or loose decor is painted on it, only reeds and `Flat` tiles (Task 4).
- The water tiles are a list of their own in the tests' `PlaceholderTiles` (`Water`), checked as painted tiles and bare ground are, but outside `Outdoor()`: not every look and depth belongs on the field. `LocationMapsTests.BlendTiles_SixteenOrNone_WithUnder` lets a water tile have an `Under` without a blend.

- [ ] **Step 1: failing tests:** a map without water makes no object and no texture; each water one mesh, two looks that touch are two; the cells get their `Under`, the prefab stays as painted; the shore passes within a cell of the painted one and never into a cell without a water beside it; a corner is rounded; two draws are alike; `Clear` destroys mesh, texture and material; the shader: deep water shows only the look's colors, the shallows let the bed through, the picture at the clock's and at a phase's wrap is the same, a change of the wind moves no ripple by more than a frame's way, a calm wind still gives a picture; the steady frame allocates nothing.
- [ ] **Step 2:** implement against a test map; entering the field with the final number of cells; a screen full of water on the graphics card and the frame with and without it in turn. A picture beside the sample's, looked at before the commit.
- [ ] **Step 3:** docs (`maps.md`, `views-and-maps.md`: the ground layer's orders, one mesh a water; `art-pipeline.md`); commit `feat: water with ripples, foam and a bank`.
- **Result (2026-12-24, quiet PC):** the three waters add 3.5 ms (at (8, 8)) and 2.8 ms (over (64, 84)) to the entry into the field, `WaterSurface.Draw`, its `Finish` and the `Under`s in `GroundTiles.Write` together; about 7 before the ground was read once for the waters and the blend. The aim was 3; 3 to 4 are accepted and it stops there. The whole frame scatters too much to show them (`measurements.md`).

### Task 4: ponds, the stream, the bridge and the jetty

**Reviewers:** design, performance, architecture
**Read:** design world-and-locations.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, testing

**Files:** art `art/field/water.py` → reeds (3 with sway masks), lily pads (4), the bridge's deck and its rail pieces, the jetty, on the branch `living-world-m3-water-art` (all of the milestone's art, in `Art/Water/` with `water.manifest.json`: pieces by their cell from an anchor); `MapTile.cs`, `MapView.cs` or a small `FlatDecor.cs`; `field_map.prefab`, `hub_map.prefab`; tests `ShippedFieldTests.cs`, `LocationMapsTests.cs`; `ScreenshotTour.cs`.

**Interfaces:** `MapTile.Flat` (`Sprite?`, a `Decor` tile): drawn in play on the ground layer at `FlatOrder`, over the water and under paths, loot, shadows and units; the tile's own sprite, when it has one, stays on `Decor`. The deck of the bridge and of the jetty is cut into one such tile a cell, as a building is into strips, so the cells a deck covers are the cells painted with it (deck and rail tiles are a list of their own in `PlaceholderTiles`, outside `Outdoor()`, as the jetty's are only in the village; the tests of the two maps check them); the rails are `Decor` pieces, one a cell, on the cells beside the bridge (deep but for its ends, where a post may stand on the bank).

- [ ] **The field:** the cells of `cells.json`: pond 1 by the road around (94, 78), 103 cells; pond 2 around (51, 113), 176; the stream, 202 deep cells, between the rats' zones and the first two meadows from forest to forest, its ends under the trees of the border, so that no dry way leads round them; the bridge where the road crosses it, as wide as the road, its anchor on (34, 35); the fords at x − y about −31 and 30, some 10 cells long. Reeds in clumps along the shores, not at the fords or before a walker's way; lilies in the ponds.
- [ ] **The village:** the pond around (16, 56) between the mill and the forest, 64 deep cells, with the jetty from its near shore, its anchor on (15, 51) and three cells over the water; a walk spot at the jetty's end linked to one on the shore, so walkers go out on it.
- [ ] **Failing tests first:** `ShippedField_Water`: the count of deep cells in a range, no water under a spawn zone or a meadow, every road cell walkable and those across the stream `Covered`, the field and the village one region each, no way past the stream but the bridge and the fords, no cell that the water makes a tight passage (`LocationContentBuilder`'s rule; about 166 cells of the field are tight without it, and no wide enemy lives there); from the entry's side to the far side a path is found within `MovementRules.MaxSearchNodes` from the places where the way round is longest; `MostBlockedShare` 0.17 (15.9 % by calculation); the longest way round fits `WaterChaseTicks`, read from the shipped config, with room for a pack jammed at a ford; the village's walk spots linked, none in water; every deck tile without a rail on water lies on a `Covered` cell and every `Covered` cell has one (a rail over the water stands on a sliver of the deck beside the way, over deep water).
- [ ] Painted with a throwaway script and a fixed seed from the sample's cells, then looked at in the tour. Entering the field, the brawl beside the stream, `BigFieldTests` (more search around the water) in turn with `main`. A speed case of its own: a full zone of the painted field provoked from the far shore, so that all of it goes round at once; it prints the path requests, the closed cells and the worst tick, under `TickCeilingMs` and `BigFieldWorstTickCeilingMs`.
- [ ] Looks: both field ponds `marsh`, the stream and the village's pond `lake` (settled with the coordinator; Yura may change it).
- [ ] Docs (`world-and-locations.md`: Planned: water becomes built); commit `feat: ponds, a stream with a bridge and fords`.
- **Result (2026-12-24):** painted. The longest way round between a shooter and the enemy it can just hit (the farthest shot with all a class can learn, the widest enemy of the field) is 47.1 cells, 189 ticks along the grid, so `WaterChaseTicks` went from 120, an estimate, to 220, with 15 % of room, which a test asks for. Timed at the milestone's end against `main` without the waters (`measurements.md`): the entry and the average tick are the same, (the waters' 3.5 ms of an entry were won back at the meadows), the brawl's screen took 0.3 ms more in one run a side, but later runs in turn 0.3 to 2.1 ms, over its ceiling in most at 1920×1080 (see the decision at the top of M3), the slowest single tick of the big field is 9.9 against 6.8 ms (ceiling 20), the bridge costs 0.2 to 0.3 ms.

### Task 5: wading

**Reviewers:** architecture, performance, design
**Read:** design interface-and-graphics.md (Hit effects); architecture presentation-units-and-world.md; guidelines presentation-rules, testing
**Files:** create `Scripts/Presentation/Map/WaterSteps.cs`; modify `UnitViewFactory.cs`, `UnitViews.cs`, `HubWalkers.cs` (the shadow, where they are drawn), `PresentationLoop.cs`, `PresentationConfig.cs`, `PresentationInstaller.cs`; art `art/field/water.py` (a splash and a ring around the feet, in gray, tinted by the look's foam); tests `WaterStepsTests.cs`, `PresentationLoopTests.cs`; `ScreenshotTour.cs`.

`sealed class WaterSteps`, `Sync(float now)` after `HitReactions` moved the views and beside `GrassPress`: whoever is drawn on a shallow cell (units and the village's walkers, all by where they are drawn, from the gathering `GrassPress` already does; the cell from `WaterSurface.TryGetShallow`) has a pooled ring of water around its feet, sorted just in front of it, that covers the lowest `WadeDepth` art pixels, and its shadow is hidden; every `SplashStride` of its way it starts a pooled one-shot splash, smaller for beasts (`GrassTallUnit` tells them apart). Standing still: the ring, no splash. A body or loot lying in the shallows is drawn as on the ground. At most `SplashMax` at once. A push's dust and a charge's streaks (`MoveTrails`) are not left on shallow cells: there only splashes.

- [ ] **Failing tests first:** on shallow ground a ring, on the shore none, on the bridge none; a splash per stride and none while standing; the pause stops them; a change of the location clears all; a dying unit's ring goes; a pooled view that waded has its shadow back in its next life; the steady frame allocates nothing.
- [ ] The brawl standing in a ford against the one beside it. The tour gets the ponds, the bridge, the ford with people and rats, the jetty; the film a walk through the ford. Docs; commit `feat: splashes and wet feet in the shallows`.

**Result (2026-12-24), where it differs from the above:** the water around the feet is two clips, a patch and a ring of foam (`WadeClips`), drawn for three sizes of body: a human, a beast and a wide beast; how deep a body wades is how high its patch is drawn, so there is no `WadeDepth`. The ring isn't pooled: it hangs on its unit's view, made once and kept; only the splashes are pooled. Right under the far bank, where the patch would lie on the earth, a body has its shadow and no ring but splashes all the same; the ring comes back `WadeReturnSeconds` after there is room again.

**Milestone end:** as M2's.

**To watch (Review Focus of M3):** (1) an enemy across the water while a bow shoots it: it comes round, by bridge or ford, and doesn't stand at the shore; (2) a crowd at the bridge: nobody is pushed into the water or stuck in its corner; (3) loot and bodies: nothing falls where nobody can pick it up (a killed enemy lies where it stood; a knockback ends on land); (4) the click on water with no skill: the group walks to the nearest shore it can get to, not into a jam at one cell.
