# Field art pass — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** asked by Yura (2026-12-08, "давай" on the field art sample); one milestone, one PR.

**Goal:** The field's tiles are redrawn in the style Yura chose (Stoneshard-like pixel art: leafy crowns lit from the upper left, muted olive greens, warm browns, soft ground shadows), roads and dirt patches get ragged edges that fit their neighbors, and a tree crown that hides a unit turns see-through.

**Architecture:** The art is generated outside Unity (a seeded Python script kept in the project files, `/mnt/project-files/art/field-set/`) and lands as PNGs with the same names, so every tile asset, palette and map keeps working; only sprite sizes and pivots change. Props may be wider than a cell (still pivoted at their foot, the cell's center). A `MapTile` may carry 16 edge sprites: it then picks its sprite from which of its four edge neighbors hold the same tile (`GetTileData`, refreshed with `RefreshTile`), so a painted road or dirt patch blends into grass with no extra painting and no change to the bake. `PropFade` (presentation) fades the drawn `Walls` tiles whose sprite covers a drawn unit.

**Tech Stack:** Unity 6.6, Tilemap (`Tile.GetTileData`, `TileBase.RefreshTile`, `Tilemap.SetTileFlags`/`SetColor`), URP 2D, VContainer, Unity Test Framework (EditMode; PlayMode smoke and rendered tests through `tools/run-editmode-tests.ps1`).

**Spec:** Yura's request in the thread "Перерисовать тайлы в стиле Stoneshard" (2026-12-08): redraw the tiles after his references (Stoneshard screenshots), keep the names, one PR. `docs/design/interface-and-graphics.md` (graphics), guidelines section 5 (maps and painting).

## Global Constraints

- Everything in the Global Constraints of Plans 01–04 still holds (English only, DI, `static` only when required, naming, SOLID, no hardcoded look-and-feel: new values go to `PresentationConfig`, presentation never writes components, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor, asset generation only through a throwaway batchmode script with the editor closed or a safe text edit).
- **No balance report** (Yura, 2026-12-07).
- PNG names stay; pixels per unit stay 64 for map tiles; ground sprites stay 64×32 diamonds pivoted at their center; a prop's pivot is (width / 2, 16 px), the wall's foot.
- Our own drawings in the reference's style; nothing is copied from the references.
- Edge mask bits (cell neighbors, Unity isometric layout, +x up-right and +y up-left on screen): bit 0 = (x+1, y) (upper-right edge), bit 1 = (x, y−1) (lower-right), bit 2 = (x−1, y) (lower-left), bit 3 = (x, y+1) (upper-left); a set bit means that neighbor holds the same tile, so that edge does not blend. `road_15`/`dirt_15` equal `road`/`dirt` (all four neighbors the same).
- Performance ceilings stay (guidelines section 6): the rendered frame on the big field and on the wall-dense field under their ceilings with the larger sprites and the fade.

## Review Focus

1. **A road cell on the map's border** (a neighbor cell outside the painted area): it blends on that side like any grass neighbor; no exception and no missing sprite. → `Edges_NeighborOffMap_Blends` in Task 2.
2. **A unit standing behind a grove** (several trees in front of it): every tree whose sprite covers the unit fades, and each comes back when the unit leaves. → `TwoTreesInFront_BothFade_BothReturn` in Task 3.
3. **The watched location changes while trees are faded:** the new map starts unfaded; nothing touches a destroyed tilemap. → `LocationChange_ClearsFades` in Task 3.
4. **A tile with edges painted next to a different tile with edges** (road beside dirt): each blends toward grass on that side (accepted look), nothing throws. → `Edges_DifferentEdgeTile_Blends` in Task 2.
5. **A prop sprite wider than its cell at the map's edge:** drawn, never read by the bake as covering a neighbor cell (blocking stays one cell per wall tile). → `WideProp_BlocksOnlyItsCell` in Task 1.

---

### Task 1: The field set redrawn; props wider than a cell

**Reviewers:** architecture, performance

**Files:**
- Modify (art, already generated): every field PNG in `Assets/_Pit/Art/Placeholders/` (grass a/b/c, worn grass, road, dirt, tree, pine, birch, dead tree, boulder, fence, fence_y, log, stump, bush, stone, pebbles, flowers red and yellow, tall grass, mushrooms) and its `.meta` `spritePivot`
- Create (art, already generated): `road_00.png` … `road_15.png`, `dirt_00.png` … `dirt_15.png` with their `.meta` (ground import settings of `grass_a.png.meta`); Task 2 wires them
- Modify: `Tests/EditMode/Content/LocationMapsTests.cs` (`PropTiles_StandOnTheirCellLikeTheWall`: a prop is at least one cell wide, an even number of pixels, pivot (width / 2, the wall's pivot y)); `Tests/EditMode/Authoring/MapReaderTests.cs` (`WideProp_BlocksOnlyItsCell`)
- Modify: guidelines section 5 (a prop may be wider than its cell; the art is generated by the project-files script, PNG names kept), `docs/design/interface-and-graphics.md` (the placeholder art follows Yura's reference style, **[Yura, 2026-12-08]**)

- [ ] **Step 1:** Change the prop test and add `WideProp_BlocksOnlyItsCell` (a map with one tree tile whose sprite is 144 px wide: only its cell is blocked). Run; the prop test fails on the old rule only if the art is in place, so check it fails with a 128-px-wide sprite on the old assertion first.
- [ ] **Step 2:** Run the whole EditMode suite (the art is in place): green.
- [ ] **Step 3:** PlayMode through the script: smoke (screenshot of the field around the entry) and the rendered tests (`BigField`, `WallDense`), numbers before (on `main`) and after into the report.
- [ ] **Step 4: Commit** `feat: field tiles redrawn in Yura's reference style (Field art Task 1)`.

### Task 2: Ragged edges for road and dirt

**Reviewers:** architecture

**Files:**
- Modify: `Scripts/ContentAssets/MapTile.cs`: `public Sprite[] Edges = Array.Empty<Sprite>();` (empty, or exactly 16 indexed by the edge mask); override `GetTileData` (with 16 edges: `tileData.sprite = Edges[mask]`, the rest as `Tile` does) and `RefreshTile` (refresh itself and its four edge neighbors when it has edges, else as `Tile`)
- Modify: `Art/Placeholders/Tiles/road_tile.asset`, `dirt_tile.asset` (`Edges` = `road_00` … `road_15`, `dirt_00` … `dirt_15`, by a text edit with the sprites' GUIDs or the batchmode script)
- Modify: guidelines section 5 (painting roads and dirt: paint `road_tile`/`dirt_tile`, the edges follow), `Tests/EditMode/Content/LocationMapsTests.cs`
- Test: `Tests/EditMode/Content/MapTileEdgesTests.cs` (new; a test `Grid` + `Tilemap` in EditMode, `RefreshAllTiles` then `GetSprite`)

**Interfaces:**
- Produces: `MapTile.Edges`, `MapTile.EdgeMask(Vector3Int cell, ITilemap tilemap)` (public for the tests, returns 0–15 by the bits in Global Constraints).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Edges_Alone_AllBlend()                 // a lone road cell: Edges[0]
[Test] public void Edges_NeighborBits()                   // neighbors at +x and -y: Edges[0b0011]
[Test] public void Edges_Surrounded_FullSprite()          // four neighbors: Edges[15]
[Test] public void Edges_NeighborOffMap_Blends()          // Review Focus 1
[Test] public void Edges_DifferentEdgeTile_Blends()       // road beside dirt: both blend on that side; Review Focus 4
[Test] public void Edges_PaintingANeighbor_RefreshesIt()  // SetTile next to a road cell changes that cell's sprite
[Test] public void Edges_None_PlainSprite()               // a tile without edges draws its sprite, as Tile does
// LocationMapsTests
[Test] public void EdgeTiles_SixteenEdgesOrNone()        // every shipped MapTile; edges share the tile's rect, ppu and pivot
[Test] public void RoadAndDirt_HaveEdges()
```

- [ ] **Step 2:** Run, expect failures. **Step 3:** Implement. **Step 4:** Whole EditMode suite; the PlayMode smoke through the script (road edges on the screenshot).
- [ ] **Step 5: Commit** `feat: road and dirt blend into grass at their edges (Field art Task 2)`.

### Task 3: Crowns fade over units

**Reviewers:** architecture, performance

**Files:**
- Create: `Scripts/Presentation/Map/PropFade.cs` (`sealed class PropFade : IDisposable`, injected `MapView`, `UnitViews`, `WatchedLocation`, `PresentationConfig`; `Sync(float deltaTime)` after `UnitViews.Sync` in `PresentationLoop`)
- Modify: `PresentationConfig.cs` (`PropFadeAlpha` [0..1], `PropFadeSeconds` [Min(0)]), the shipped config asset (0.45 and 0.15 as **[builder]** starting values), `PresentationInstaller.cs`, `PresentationLoop.cs`
- Modify: guidelines section 5 (frame order and the fade), `docs/design/interface-and-graphics.md` (a prop hiding a unit turns see-through, **[builder]**)
- Test: `Tests/EditMode/Presentation/PropFadeTests.cs` (new)

**Rules [builder]:** each frame, for every drawn unit (`UnitViews.Visible`), the `Walls` cells nearer to the viewer than the unit's cell (smaller x + y) within the widest prop's reach whose sprite bounds, placed at the cell's center, overlap the unit's drawn pick bounds are covered. A covered cell's tile color alpha moves toward `PropFadeAlpha`, an uncovered faded one back to 1, at a rate of 1 / `PropFadeSeconds` per second (0 = at once); a cell back at 1 leaves the faded set. The tile's flags lose `LockColor` once, when it first fades. Only cells in the faded set are written. A watched-location change (or no map) clears the set without touching the old tilemap. Decor never fades.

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

The milestone ends with the whole-PR review (architecture, performance), its fixes as `fix: milestone review findings`, and the status: this plan's Status line and its row in `docs/plans/roadmap.md`.
