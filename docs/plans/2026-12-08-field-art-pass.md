# Field art pass — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** done (PR pending). Asked by Yura on 2026-12-08 (his go on the field art sample); one milestone, one PR.

**Decisions after the milestone (Yura, 2026-12-08):** (1) see-through props replace the 12-07 "no see-through" rule; (2) every living unit triggers the fade, and the fade holds in every location (the cellar's walls fade too), as built; (3) the ~81 ms switch into the field is fine for now, and `BigFieldTests` asserts a 120 ms ceiling on its worst frame (first 100 ms, raised to 120 ms because the session's later entry, in the second fixture of a full PlayMode run, measures about 98 ms); (4) a sprite atlas for the map tiles comes as its own task (roadmap), not now; (5) the decor density (about a tenth of the walkable cells) is fine; (6) the rendered tests also run at 1920×1080 (16:9). Landed as the follow-up commit "test: field entry ceiling and a 16:9 rendered run (Field art follow-ups)".

**Goal:** The field's tiles are redrawn in the style Yura chose (Stoneshard-like pixel art: leafy crowns lit from the upper left, muted olive greens, warm browns, soft ground shadows), roads and dirt patches blend softly into the grass, and a tree crown that hides a unit turns see-through.

**Architecture:** The art is generated outside Unity (a seeded Python script kept in the project files, `/mnt/project-files/art/field-set/`) and lands as PNGs with the same names, so every tile asset, palette and map keeps working; only sprite sizes and pivots change. Props may be wider than a cell (still pivoted at their foot, the cell's center). A ground `MapTile` may carry 16 blend sprites and an `Under` tile: painting shows its plain diamond, and in play `GroundBlend` (presentation) draws the blends on a dual grid (between cell centers) over the Under, so a painted road or dirt patch blends into grass with no extra painting and no change to the bake. `PropFade` (presentation) fades the drawn `Walls` tiles whose sprite covers a drawn unit.

**Tech Stack:** Unity 6.6, Tilemap (`Tilemap.SetTiles`, `GetTilesBlockNonAlloc`, `tileAnchor`, `SetTileFlags`/`SetColor`), URP 2D, VContainer, Unity Test Framework (EditMode; PlayMode smoke and rendered tests through `tools/run-editmode-tests.ps1`).

**Spec:** Yura's request in the thread "Redraw the tiles in Stoneshard's style" (2026-12-08): redraw the tiles after his references (Stoneshard screenshots), keep the names, one PR. `docs/design/interface-and-graphics.md` (graphics), guidelines section 5 (maps and painting).

## Global Constraints

- Everything in the Global Constraints of Plans 01–04 still holds (English only, DI, `static` only when required, naming, SOLID, no hardcoded look-and-feel: new values go to `PresentationConfig`, presentation never writes components, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor, asset generation only through a throwaway batchmode script with the editor closed or a safe text edit).
- **No balance report** (Yura, 2026-12-07).
- PNG names stay; pixels per unit stay 64 for map tiles; ground sprites stay 64×32 diamonds pivoted at their center; a prop's pivot is (width / 2, 16 px), the wall's foot.
- Our own drawings in the reference's style; nothing is copied from the references.
- Corner mask for the blend tile placed at cell (i,j): bit0 Ground(i,j) holds this tile, bit1 (i+1,j), bit2 (i,j+1), bit3 (i+1,j+1); off-map = not. The blend tile for (i,j) sits on the corner shared by those four cells: its tilemap uses tileAnchor (1,1,0), so it lands at grid.CellToWorld(new Vector3Int(i+1, j+1, 0)).
- Performance ceilings stay (guidelines section 6): the rendered frame on the big field and on the wall-dense field under their ceilings with the larger sprites and the fade.

## Review Focus

1. **A road cell on the map's border** (a neighbor cell outside the painted area): the cells beyond the map are not road, so it blends on that side like any grass neighbor; no exception and no missing sprite. → `Blend_OffMapCorners_NotTerrain` in Task 2.
2. **A unit standing behind a grove** (several trees in front of it): every tree whose sprite covers the unit fades, and each comes back when the unit leaves. → `TwoTreesInFront_BothFade_BothReturn` in Task 3.
3. **The watched location changes while trees are faded:** the new map starts unfaded; nothing touches a destroyed tilemap. → `LocationChange_ClearsFades` in Task 3.
4. **A blending tile painted next to a different blending tile** (road beside dirt): each draws on its own blend tilemap, the higher `BlendOrder` over the lower, nothing throws. → `Blend_LayersByBlendOrder` in Task 2.
5. **A prop sprite wider than its cell at the map's edge:** drawn, never read by the bake as covering a neighbor cell (blocking stays one cell per wall tile). → `WideProp_BlocksOnlyItsCell` in Task 1.

---

### Task 1: The field set redrawn; props wider than a cell

**Reviewers:** architecture, performance

**Files:**
- Modify (art, already generated): every field PNG in `Assets/_Pit/Art/Placeholders/` (grass a/b/c, worn grass, road, dirt, tree, pine, birch, dead tree, boulder, fence, fence_y, log, stump, bush, stone, pebbles, flowers red and yellow, tall grass, mushrooms) and its `.meta` `spritePivot`
- Create (art, already generated): `road_00.png` … `road_15.png`, `dirt_00.png` … `dirt_15.png` with their `.meta` (ground import settings of `grass_a.png.meta`); Task 2 wires them (removed in Task 2; replaced by the `*_blend_00` … `_15` sets)
- Modify: `Tests/EditMode/Content/LocationMapsTests.cs` (`PropTiles_StandOnTheirCellLikeTheWall`: a Walls prop is at least one cell wide (decor may be narrower), an even number of pixels, pivot (width / 2, the wall's pivot y)); `Tests/EditMode/Authoring/MapReaderTests.cs` (`WideProp_BlocksOnlyItsCell`)
- Modify: guidelines section 5 (a prop may be wider than its cell; the art is generated by the project-files script, PNG names kept), `docs/design/interface-and-graphics.md` (the placeholder art follows Yura's reference style, **[Yura, 2026-12-08]**)

- [ ] **Step 1:** Change the prop test and add `WideProp_BlocksOnlyItsCell` (a map with one tree tile whose sprite is 144 px wide: only its cell is blocked). Run; the prop test fails on the old rule only if the art is in place, so check it fails with a 128-px-wide sprite on the old assertion first.
- [ ] **Step 2:** Run the whole EditMode suite (the art is in place): green.
- [ ] **Step 3:** PlayMode through the script: smoke (screenshot of the field around the entry) and the rendered tests (`BigField`, `WallDense`), numbers before (on `main`) and after into the report.
- [ ] **Step 4: Commit** `feat: field tiles redrawn in Yura's reference style (Field art Task 1)`.

### Task 2: Road and dirt blend into grass on a dual grid

(Replaces the plan's earlier per-cell 16-edge Task 2; spec from the plan owner, 2026-12-08 11:59 UTC, after Yura's note that the clearing and the road look angular.)

**Reviewers:** architecture, design, performance

Why: per-cell edges keep the diamond staircase (mocked). A dual grid draws terrain between cell centers, so diagonals and patches come out smooth.

- `MapTile` (ContentAssets): `public Sprite[] Blend = Array.Empty<Sprite>();` (empty, or exactly 16 indexed by the corner mask), `public MapTile? Under;` (drawn in the cell under a blend in play, required with Blend), `public int BlendOrder;` (low draws first). The tile's own sprite (full diamond) is what the editor shows while painting; the bake (MapReader) is unchanged and never sees blends.
- Corner mask for the blend tile placed at cell (i,j): bit0 Ground(i,j) holds this tile, bit1 (i+1,j), bit2 (i,j+1), bit3 (i+1,j+1); off-map = not. The blend tile for (i,j) sits on the corner shared by those four cells: its tilemap uses tileAnchor (1,1,0), so it lands at grid.CellToWorld(new Vector3Int(i+1, j+1, 0)) (test this exact point).
- `Presentation/Map/GroundBlend.cs` (new, sealed, constructor-injected deps; `MapView` calls it right after instantiating a map): for each distinct blend tile on the drawn instance's Ground tilemap, ordered by BlendOrder then name, a child "Blend <tile>" Tilemap under the instance's Grid, renderer on the Ground sorting layer in Chunk mode, sortingOrder above the Ground tilemap and below `PresentationConfig.LootOrder` (if no room, move LootOrder up and say so); fill every (i,j) in [-1, size-1]^2 with mask != 0 in one `SetTiles` batch, using 16 runtime `Tile`s per blend tile (`ScriptableObject.CreateInstance<Tile>()`, created per drawn map, destroyed through `ViewDestroyer` when the map goes); then set every Ground cell holding a blend tile to its `Under` tile (one batch; only the drawn instance changes, never the prefab). Nothing per frame.
- Art (already generated, PNG + .meta, 64x32, pivot center): road_blend_00..15, dirt_blend_00..15 (_00 is fully transparent, never drawn). The full tiles road/dirt are the painting sprites.
- Wire: road_tile Blend = road_blend_00..15, Under = grass_a_tile, BlendOrder 30; dirt_tile: dirt_blend_00..15, Under grass_b_tile, BlendOrder 20. (Task 4 wires grass_dark_tile and grass_dry_tile; not this task.) No per-cell Edges anywhere.
- Tests `Tests/EditMode/Presentation/GroundBlendTests.cs`: `Blend_CornerMask` (a 2x2 road block: masks of all 9 corners), `Blend_TileSitsOnTheSharedCorner`, `Blend_CellsUnderGetUnderTile`, `Blend_LayersByBlendOrder`, `Blend_OffMapCorners_NotTerrain`, `Blend_NoBlendTiles_NoLayers`, `Blend_MapChange_DestroysRuntimeTiles`; LocationMapsTests `BlendTiles_SixteenOrNone_WithUnder` (each blend sprite has the floor's rect, ppu, pivot), `BlendingGroundTiles_HaveTheirBlends`.
- Measure the field entry (M2: 47-57 ms, map instantiate) with the blends: report before/after (the controller runs the PlayMode measurement).
- Docs: guidelines section 5 (painting shows diamonds; play draws blends; the dual-grid rule), design interface-and-graphics (roads and patches blend into grass, **[builder]**). Also update the plan file docs/plans/2026-12-08-field-art-pass.md: replace its Task 2 section with this task text and the Global Constraints "Edge mask bits" line with the corner-mask rule above.
- Commit `feat: road and dirt blend into grass on a dual grid (Field art Task 2)`.
- Blend sprites have semi-transparent edge pixels: blend tilemaps draw with normal alpha blending over Ground (default sprite material).

### Task 3: Crowns fade over units

**Reviewers:** architecture, performance

**Files:**
- Create: `Scripts/Presentation/Map/PropFade.cs` (`sealed class PropFade : IDisposable`, injected `MapView`, `UnitViews`, `WatchedLocation`, `PresentationConfig`; `Sync(float deltaTime)` after `UnitViews.Sync` in `PresentationLoop`)
- Modify: `PresentationConfig.cs` (`PropFadeAlpha` [0..1], `PropFadeSeconds` [Min(0)]), the shipped config asset (0.45 and 0.15 as **[builder]** starting values), `PresentationInstaller.cs`, `PresentationLoop.cs`
- Modify: guidelines section 5 (frame order and the fade), `docs/design/interface-and-graphics.md` (a prop hiding a unit turns see-through, **[builder]**)
- Test: `Tests/EditMode/Presentation/PropFadeTests.cs` (new)

**Rules [builder]** (superseded where built, see guidelines section 5: depth is taken from the feet's continuous cell coordinates, not the unit's cell, and a full fade takes `PropFadeSeconds`, a rate of (1 - `PropFadeAlpha`) / `PropFadeSeconds` per second): each frame, for every drawn unit (`UnitViews.Visible`), the `Walls` cells nearer to the viewer than the unit's cell (smaller x + y) within the widest prop's reach whose sprite bounds, placed at the cell's center, overlap the unit's drawn pick bounds are covered. A covered cell's tile color alpha moves toward `PropFadeAlpha`, an uncovered faded one back to 1, at a rate of 1 / `PropFadeSeconds` per second (0 = at once); a cell back at 1 leaves the faded set. The tile's flags lose `LockColor` once, when it first fades. Only cells in the faded set are written. A watched-location change (or no map) clears the set without touching the old tilemap. Decor never fades.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void TreeInFrontOfUnit_Fades()
[Test] public void TreeBehindUnit_StaysOpaque()
[Test] public void UnitLeaves_TreeReturns()
[Test] public void TwoTreesInFront_BothFade_BothReturn()   // Review Focus 2
[Test] public void LocationChange_ClearsFades()             // Review Focus 3
[Test] public void FadeSecondsZero_Instant()
[Test] public void Decor_NeverFades()
[Test] public void NoUnits_WritesNothing()                  // no SetColor when nothing is or was faded
```

- [ ] **Step 2:** Run, expect failures. **Step 3:** Implement. **Step 4:** Whole EditMode suite; PlayMode rendered tests and smoke through the script, numbers after.
- [ ] **Step 5: Commit** `feat: tree crowns fade over the units they hide (Field art Task 3)`.

### Task 4: Ground variety and detail on the field

**Reviewers:** architecture, design, performance

Asked by Yura (2026-12-08: "more visual detail so the field looks less flat"; fence variants "for example a broken one"; the field's roads read well with the blends).

**Files:**
- Create (art, already generated on the art branch, PNG + `.meta`): `grass_dark.png`, `grass_dry.png` with `grass_dark_blend_00` … `_15`, `grass_dry_blend_00` … `_15` (64×32, pivot center, `_00` fully transparent); `grass_leaves.png`, `grass_twigs.png`, `grass_clover.png` (ground variants, 64×32, pivot center); `fern.png` (64×52), `branch.png` (64×40) (decor, pivot (w/2, 16 px)); `fence_broken.png`, `fence_y_broken.png`, `fence_post.png` (64×72, pivot (32, 16)).
- Create: `MapTile` assets in `Art/Placeholders/Tiles` on the Placeholders palette, listed in the tests' `PlaceholderTiles`: Ground `grass_dark_tile` (Blend = `grass_dark_blend_00` … `_15`, Under `grass_a_tile`, BlendOrder 10), `grass_dry_tile` (Blend = `grass_dry_blend_00` … `_15`, Under `grass_c_tile`, BlendOrder 0), `grass_leaves_tile`, `grass_twigs_tile`, `grass_clover_tile` (plain variants); Decor `fern_tile`, `branch_tile`; Walls `fence_broken_tile`, `fence_y_broken_tile`, `fence_post_tile`. The GrassMix brush stays as it is.
- Modify: the field map prefab by a throwaway seeded batchmode script (editor closed, deleted after): ground `grass_dark` in a 1–3 cell band around groves and tree clusters (never on road or dirt); `grass_dry` meadow patches in open grass by smooth seeded noise, about 12–18% of the open grass; about 12% of the remaining plain grass cells become leaves (preferably near trees), twigs or clover; decor added so roughly 10–12% of walkable cells hold decor (ferns near groves, branches, more tall grass, bushes, flowers, stones); the field's roads are 2 cells wide everywhere (ground only); about 1 in 5 fence cells becomes a broken fence of the same direction, and a lone post stands where a fence line ends (all of them block their cell as fences do, so no gap opens). Walls otherwise, zones, entry, the blocked share and the one-region rule stay unchanged.
- Modify: `Tests/EditMode/Content/LocationMapsTests.cs` (the new tiles: layers, palette, blend sets of 16 with the floor's rect, ppu and pivot and an `Under`), the shipped-field tests (the field uses each new ground kind and each fence variant; decor stays within 8–15% of walkable cells; roads at least 2 cells wide); existing `ShippedFieldTests` stay green.
- Modify: guidelines section 5 painting text (the new tiles and what they are for).

- [ ] **Step 1:** Write the failing tile and field tests. **Step 2:** Create the tiles and wire the palette. **Step 3:** Repaint the field by the seeded script. **Step 4:** Whole EditMode suite; PlayMode rendered `BigField` and `WallDense` (decor is Individual-mode sorted) and the smoke screenshot of the field around the entry; a missed ceiling goes to the report as a question with numbers before thinning the decor.
- [ ] **Step 5: Commit** `feat: ground variety and detail on the field (Field art Task 4)`.

The milestone ends with the whole-PR review (architecture, design, performance) over Tasks 1–4, its fixes as `fix: milestone review findings`, and the status: this plan's Status line and its row in `docs/plans/roadmap.md`.
