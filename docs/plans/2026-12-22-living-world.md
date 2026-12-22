# Living world: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** written 2026-12-22, waits for Yura's OK. M1 is detailed; M2 and M3 are outlines, each detailed with Yura before it starts.

**Goal:** Grass, trees and water move: a light wind sways every plant, tall grass parts under whoever walks through it, and ponds ripple.

**Architecture:** Presentation only, except the one flag that makes a water tile block (M3). A sprite shader shifts a plant's pixels by whole art pixels; how much each pixel moves is painted in a second texture that comes with the sprite (a **sway mask**), so the painted maps, their sorting, the fade over units and the hover stay as they are. One class, `Wind`, runs the clock and the gusts for every material that uses them.

**Tech Stack:** Unity 6.6, URP 2D (HLSL), Tilemaps, VContainer 1.19, Unity Test Framework; art: Python 3 + Pillow in the cloud (`art/`, `docs/architecture/art-pipeline.md`, skill `pit-pixel-art`).

**Spec:** `docs/design/interface-and-graphics.md` (Planned: living grass, trees and water), `docs/design/world-and-locations.md` (Planned: water). The mock Yura approved (project files, outside the repo): `/mnt/project-files/living-world/v4/` (`index.html` runs in a browser; `template.html` holds the motion's formulas, `build.py` the tufts' and the reeds' drawing).

**Decisions (Yura, 2026-12-22, in the thread "Оживить траву, деревья и воду"):**

1. Grass, trees and water first; birds, weather, night and sound stay later ideas.
2. Tall grass that reacts to being stepped on, knee-high. It stands up again almost at once (a second was too long).
3. No wind effect on the flat ground itself (moving light bands looked strange); short swaying tufts on it instead.
4. A light wind.
5. The order: wind for all plants, then meadows on the field, then ponds (one or two on the field, one in the village), not walkable.

**Approaches** (chosen by the builder; Yura left the how open):

| Way | For | Against |
|---|---|---|
| **A shader with a sway mask per sprite (chosen)** | One pass over what is drawn anyway; gusts travel across the map; the same wind bends grass, reeds and water; can react to steps; works with a later tile atlas | A mask must be drawn for each plant |
| Drawn frames (`AnimatedTile`) | No shader | Many frames per tree, every tree of a kind in step, no gusts, can't react to steps |
| A GameObject with a script per plant | Simple code | Thousands of plants on the field; the maps' tiles would have to be replaced |

**Out of this plan:** the windy weather and every other weather, night, birds and insects, sound, the windmill's turning sails, falling leaves; enemies that wander (planned as patrols, `docs/design/world-and-locations.md`).

**Where it runs:** code tasks in the second clone `E:\MyProjects\Pit-visual` on Yura's PC, under the visual pass plan's rules for that clone ("Where it runs" there). It starts when the visual pass is done, so the two never share a branch or the clone. Art is drawn in the cloud and imported by the PC session (the art flow).

**Milestones (one branch and PR to `main` each):**

| Milestone | Branch | What Yura sees |
|---|---|---|
| M1: wind | `living-world-m1-wind` | Every tree, bush, flower and tuft on the field and in the village sways in travelling gusts |
| M2: tall grass | `living-world-m2-tall-grass` | Knee-high meadows on the field that part under characters and enemies |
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
- Each milestone's PR carries the screenshot tour's pictures; a still can't show motion, so it also carries a short GIF made from frames the PlayMode test writes.

## Review Focus

1. **A prop without a mask** (a boulder, a fence, a house strip) drawn right after a tree: it must not take the tree's mask and wobble. → Task 2.
2. **A tree fading over a unit while it sways**: the crown fades as today, and the unit stays visible. → Task 2.
3. **The game left running for a day** (farming in the background): the wind still moves smoothly, with no jumps from a large clock. → Task 3.
4. **A long frame or the window restored after hours**: plants don't jump across the screen or freeze. → Task 3.
5. **Zoomed out to the farthest**: thousands of moving pixels don't shimmer or flicker. → Task 2, looked at in the GIF at `MaxZoom`.

---

## M1: wind (detailed)

**Art (cloud, branch `living-world-m1-wind-art`, before Task 1):** `art/field/wind.py`, a new set in `build.py`'s `SETS`, draws:

- the **sway masks** `<sprite>_sway.png`, each the size of its sprite and filled over the whole canvas (the shader reads the mask where the shifted pixel lands, also where the sprite is transparent), for `tree`, `pine`, `birch`, `dead_tree`, `bush`, `fern`, `tall_grass`, `flowers_red`, `flowers_yellow` and the village's `flower_bed` and `garden_row`. Channels: **R** the bend at a full gust (255 = 8 art pixels), 0 at and below the foot, growing with height to the power 1.5; **G** the leaves' flutter (255 = 2 art pixels), 0 on trunks and bare branches; **B** the pixel's height above the foot in art pixels; **A** its distance right of the pivot in art pixels plus 128. The mock's values (`TREE`, `PINE`, `BIR` and the props in `template.html`) are the start;
- the **short tufts** `grass_tuft_a.png` to `grass_tuft_c.png` (64×44, pivot like `flowers_red`: the middle, 16 px above the bottom), each with about five tufts of 3 to 5 blades, 9 to 13 px high, in the ground's own greens (the mock's `low`), and their masks.

The largest shift must fit the sprite's empty margin at that height; `wind.py` stops with the sprite's name if it doesn't (all listed sprites have at least 7 px but `dead_tree`, which has none on its right: its bend is small enough for its upper branches to stay inside, or 0).

### Task 1: the masks come into the game

**Reviewers:** architecture, design
**Read:** design interface-and-graphics.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, content, testing

**Files:** `Art/Placeholders/`, `Art/Village/Objects/` (the masks and tufts with their `.meta`; each plant sprite's `.meta` names its mask); create `Art/Placeholders/Tiles/grass_tuft_a_tile.asset` to `_c_tile.asset` and put them on the `Placeholders` palette; modify `Tests/EditMode/Support/PlaceholderTiles.cs`, `Tests/EditMode/Content/LocationMapsTests.cs`.

**Interfaces:** produces the secondary texture name `_SwayMask` on every plant sprite: data, not color (sRGB off, alpha is not transparency), point filter, no compression, no mipmaps. The tufts' tiles are `MapLayer.Decor`.

- [ ] **Step 1: failing tests:** `LocationMapsTests.Plants_HaveASwayMaskOfTheirSize` (every plant tile of the list above: its sprite has one secondary texture `_SwayMask` with the sprite's width and height), `ThingsThatStandStill_HaveNoSwayMask` (boulder, log, stump, stone, pebbles, mushrooms, branch, every fence, wall, building strip and village object but the two plants), `SwayMasks_AreImportedAsData`.
- [ ] **Step 2:** Import the art. `PlaceholderTiles.Decor` gets the three tufts. `ShippedField_*` asks every outdoor tile on the field: until Task 4 paints the tufts, list them there as not painted yet, and take that out in Task 4.
- [ ] **Step 3:** Tests green, docs (`maps.md`: the masks and their channels; `art-pipeline.md`: the script's row), commit `feat: sway masks for the plants, short grass tufts`.

### Task 2: plants bend in the wind

**Reviewers:** architecture, performance
**Read:** design interface-and-graphics.md; architecture maps.md, presentation-units-and-world.md; guidelines views-and-maps, presentation-rules, testing, performance-tests

**Files:** create `Assets/_Pit/Presentation/Wind.hlsl` (the gusts, shared with M2's and M3's shaders), `Plant.shader` (`Pit/Plant`), `Plant.mat`, `Scripts/Presentation/Map/Wind.cs`; modify `MapView.cs`, `PresentationConfig.cs` and its asset, `PresentationInstaller.cs`; tests `Tests/EditMode/Presentation/WindTests.cs`, `MapViewTests.cs`, `Tests/PlayMode/PlantShaderTests.cs` (built like `HitNumberOutlineTests`).

**Interfaces:**
- `PresentationConfig.PlantMaterial` (`Material`).
- `sealed class Wind : IDisposable`, `Material PlantMaterial { get; }`: a runtime copy of the config's material, so play never changes the asset, destroyed through `ViewDestroyer`.
- `MapView.Sync` gives `Wind.PlantMaterial` to the drawn instance's `Walls` and `Decor` renderers after `HideZones`; the prefabs keep their painted material.

`Plant.shader` starts from the locked URP's `Shaders/2D/Sprite-Lit-Default.shader` (the maps' material today, so 2D lights keep working for the night) and changes only where the sprite is sampled: from the mask, `foot = position - (A - 128, B) / 64`; the gust and the slow sway at `foot`, so a whole plant bends together; the flutter per clump of 6×5 art pixels; `shift = round(R * bend + G * flutter)` in texels, and `_MainTex` is read at `uv - shift`. `_SwayMask`'s default is `"black"`: no mask, no motion.

- [ ] **Step 1: a probe, before anything else:** whether a tile without `_SwayMask`, drawn right after one with it by the same `Individual` tilemap, gets the material's default. Unity's manual doesn't say it (the forum confirms only per-sprite secondary textures in `Individual` mode: https://discussions.unity.com/t/separate-normal-maps-for-separate-tiles-on-a-tilemap/835293). If it doesn't, every `Walls` and `Decor` sprite gets a mask, the still ones a shared black one per size, and Task 1's second test turns around. Report the result.
- [ ] **Step 2: failing tests:** `WindTests.PlantMaterial_IsACopy`, `Dispose_DestroysIt`; `MapViewTests.DrawnMap_WallsAndDecorUseThePlantMaterial`, `DrawnMap_GroundKeepsItsMaterial`, `Prefab_KeepsItsMaterial`; `PlantShaderTests`, with the wind's values set by the test: `NoWind_DrawsTheSpriteAsIs` (pixel for pixel like `Sprite-Lit-Default`), `Wind_MovesTheCrown_NotTheFoot`, `Wind_DrawsOnlyTheSpritesOwnColors` (whole pixels: nothing is blended), `PropBesideATree_DoesNotMove`, `FadedTree_KeepsItsAlpha`.
- [ ] **Step 3:** Implement, with fixed values for the time and the gusts until Task 3. Tests green; `tools/format.ps1`; docs (`maps.md`, Drawing a map); commit `feat: plants bend in the wind`.

### Task 3: gusts travel across the map

**Reviewers:** architecture, performance
**Read:** design interface-and-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, testing

**Files:** modify `Wind.cs`, `PresentationLoop.cs`, `PresentationConfig.cs` and its asset, `guidelines/presentation-rules.md` (the frame order); tests `WindTests.cs`, `PresentationLoopTests.cs`.

**Interfaces:**
- `Wind.Sync(float deltaTime)`, called by `PresentationLoop` right after `PropFade.Sync` with `Time.unscaledDeltaTime`. It advances a clock and the distance the gusts have travelled, both kept as `double`, and writes them with the strength to every material it holds (M2 and M3 add theirs).
- `PresentationConfig`, header "Wind", with the mock's light wind as the start: `WindStrength` 0.42 (0: no wind), `GustSpeed` 0.63 (tiles per second), `GustSize` (1.5, 0.95) (tiles), `MaxWindStep` 0.1 (seconds: a longer frame moves the wind by this much).

- [ ] **Step 1: failing tests:** `Sync_MovesTheGusts`, `NoStrength_WritesNoBend`, `LongFrame_MovesAtMostMaxWindStep`, `AfterADay_AFrameStillMovesTheClock` (the value the material gets, a `float`, still grows by one 60 fps frame's step within a tenth of it: wrap both values where the shader's pattern repeats), `AtTheWrap_ThePatternIsTheSame`, `SteadyFrame_NoAllocation`; `PresentationLoopTests`: the wind is synced after the fade, also at time scale 0.
- [ ] **Step 2:** Implement. The gust pattern repeats after a whole number of its cells and every sway and flutter speed is a whole multiple of the clock's base turn, so wrapping shows no jump.
- [ ] **Step 3:** Compare a GIF of the field with the mock at the same zoom; tune the config, not the shader. Tests green; docs; commit `feat: gusts of wind travel across the map`.

### Task 4: short tufts on the flat grass

**Reviewers:** design, performance
**Read:** design world-and-locations.md (the big field, the hub), interface-and-graphics.md; architecture maps.md; guidelines views-and-maps, testing, performance-tests

**Files:** `Content/Locations/Maps/field_map.prefab`, `hub_map.prefab`; tests `Tests/EditMode/Content/ShippedFieldTests.cs`, `LocationMapsTests.cs`.

- [ ] **Step 1: failing tests:** `ShippedFieldTests.ShippedField_TuftsOnTheFlatGrass`: tufts stand on 12 to 20% of the walkable cells whose ground is plain grass, none on roads, dirt, worn grass or the entry; `ShippedField_DecorOnAboutATenthOfWalkableCells` counts the decor without the tufts, its bounds unchanged. The same two checks for the village.
- [ ] **Step 2:** Paint them once with a throwaway batchmode script (editor closed, a fixed seed, in loose groups, only on cells without decor), as the field art pass did. No other tile of the maps changes: the test run compares ground, walls and zones with `main`.
- [ ] **Step 3:** Tests green; `world-and-locations.md` (the big field: the tufts' share); commit `feat: short tufts of grass on the field and in the village`.

**Milestone end:** `WallDenseFieldTests`, `BigFieldTests` and `VillageTests` against `main`; the tour; the GIF at the default zoom and at `MaxZoom`; the design docs' Planned rules for the wind and the flat ground become built; the whole-PR review; `main` merged in; the PR with the pictures; Yura's go.

## M2: tall grass (outline)

- A new `Decor` tile `meadow_grass` is painted for a meadow's cells. When a map is drawn, each meadow cell becomes a few rows of blades, one behind another (runtime tilemaps, as `GroundBlend` makes them), so a unit stands between the rows: the blades nearer to the viewer cover its feet.
- What presses the grass is a small texture over the visible part of the map, written once a frame from the feet of the drawn units: which way the blades lean and how far. It fades within about half a second after a short hold (0.15 s, config). The grass shader reads it together with `Wind.hlsl`. Nothing of it reaches the simulation.
- Loot and lying bodies press the grass down too, so neither is hidden (**[builder]**, to be agreed with Yura).
- Measured first: the meadow's rows are the most sprites this plan adds; a ceiling for the number of meadow cells on one screen comes out of that measurement.
- **To ask before it starts:** where the meadows lie on the field and how large they are; whether loot and bodies press the grass; whether the village gets a small one.

## M3: water (outline)

- `MapTile` gets a flag that its ground tile blocks; `MapReader` counts such a cell as blocked (the bake's rule and `docs/design/world-and-locations.md` change together). Water blends into the shore on the dual grid like the other ground; its blend tilemap is drawn with a water shader: depth tones, ripples from two moving noise layers, glints, foam that breathes along the shore, rings now and then.
- Reeds are a `Decor` tile with a sway mask. The visual pass's shore edge (M3 there) uses the same water, so a location by a lake has one water.
- The field and the village are repainted by hand for the ponds. The field stays one walkable region, no zone or road loses a cell, no passage narrows to one cell; the village's walk spots stay linked.
- **To ask before it starts:** where the ponds lie; whether a stream with a bridge is wanted; whether arrows fly over water (they do unless Plan 06 M5 decided otherwise); whether fish ripple the water.
