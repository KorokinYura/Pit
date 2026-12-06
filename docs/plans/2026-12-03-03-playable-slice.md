# Plan 03: playable slice — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** in progress: M1 (PR #10) and M2 (PR #11) merged, M3 (Tasks 9–11) in progress.

**Goal:** Yura presses Play and plays: one combat location is drawn in isometric view with placeholder sprites, the camera follows the selected character, a click walks or attacks, arrow keys walk, `Space` returns a character to autobattle, units show HP bars, loot lies visibly on the ground until picked up, and a debug panel (in its own assembly) shows gold, levels, experience and inventories and hires, groups, sends, watches and recalls characters. Next to the game: a stress test that holds the tick under a time ceiling with hundreds of units, and a headless balance report of gold and experience per hour by location and gear.

**Architecture:** A new managed assembly `Pit.Presentation` reads the simulation `World` once per frame, after the simulation, through `EntityQuery`s filtered to the watched location, and keeps pooled `GameObject` views (`UnityEngine.Pool.ObjectPool`) in dictionaries keyed by `Entity`. It never writes components: every player action goes through the command senders, which move from `Pit.App` into a new `Pit.Commands` assembly so presentation and the debug tools can use them without a cycle. All presentation classes are plain classes with VContainer constructor injection, driven in a fixed order by one entry point (`PresentationLoop : ILateTickable`); the scene objects they need come in through a reference-only `PresentationScene` component, and every tunable look-and-feel value lives in a `PresentationConfig` asset. The isometric projection is Unity's own isometric `Grid` (`CellToLocalInterpolated`), the map is two Tilemaps drawn from the location's content blob, the camera is Cinemachine following a target transform. The debug panel is UI Toolkit in `Pit.DevTools`, compiled only in the editor and development builds, loaded as an additive scene with its own child `LifetimeScope`. The stress test and the balance report are EditMode tests on `SimTestWorld`; the balance report runs shipped content with the shipped config and is excluded from normal test runs.

**Tech Stack:** Unity 6.6, Entities 6.6, Unity Physics, URP 2D, Tilemap, Input System 1.20, Cinemachine 6.6 (new; the builtin core package that follows 3.1), UI Toolkit (runtime), VContainer 1.19, Unity Test Framework (EditMode and one PlayMode smoke test).

**Spec:** `docs/design/` (interface-and-graphics.md: camera, controls; world-and-locations.md; characters-and-progression.md: control modes). Rules: `CLAUDE.md`, `docs/architecture/dots-guidelines.md` (section 5 is rewritten by this plan). Built on Plans 01 and 02 unchanged, and on the fixes of the whole-codebase review of `main` (2026-12-03): start Task 1 only after those fixes are merged.

**Where it runs:** on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session. The session only coordinates (`CLAUDE.md`, Process): for each task a fresh implementer subagent reads the task, `docs/design/` and `docs/architecture/dots-guidelines.md`, implements it and runs the task's tests; a separate fresh reviewer subagent reviews the diff; valid findings go back to an implementer; the session makes one commit, sends a short report in Russian (with the smoke screenshot from Task 8 on) and waits for Yura's go. After the last task: the whole-codebase review of `main`.

**Milestones (one branch and PR to `main` each, merged when its tests are green and the whole PR is reviewed; a milestone may start in a fresh session that reads this plan, the design doc and the previous milestone's PR):**

| Milestone | Tasks | What Yura sees |
|---|---|---|
| M1 — the field comes alive | 1–4 | Press Play on a save with a group in the field: the map, the units walking and fighting with HP bars, loot appearing and disappearing |
| M2 — playable | 5–8 | Quick start from the debug panel, the camera on the hero, click, arrows, `Space`, zoom; hire, group, send, recall; the first real play. Extra task (Yura 2026-12-05): fallen stay in group, Rejoin (design: characters, Death and Groups) |
| M3 — measured | 9–11 | The stress test numbers against the ceilings and the first balance report table |

## Global Constraints

- Everything in Plan 01's and Plan 02's Global Constraints still holds (English only, DI, `static` only when required, naming, SOLID, no hardcoded balance, determinism, tests through `tools/run-editmode-tests.ps1`).
- **Presentation and the debug tools never write ECS components and never create entities themselves.** They read the world on the main thread after the simulation step and act only through `ISimCommandSender` and the feature senders (guidelines 4.5). Watching, drawing or clicking must not change the simulation's outcome: the state hash with presentation running equals the hash without it.
- Presentation queries are built with `ComponentType.ReadOnly` for every component, so reading never bumps the change versions that simulation change filters look at.
- **Yura's save is never touched by an agent's run.** `SaveLocation` (Task 1) picks the save directory: `-pitSaveDir <dir>` on the command line wins, otherwise `Application.persistentDataPath`. Every editor or player run an agent starts passes `-pitSaveDir "<project>/TestResults/save"`; looking at the game in the editor's Play mode is Yura's (the report asks for it) and plays on Yura's own save as any session does.
- Presentation draws only the watched location (`ObservedGroup` → `Group.Location`). The hub view (no watched group, or a watched group in the hub) draws no map and no units.
- **No hardcoded look-and-feel values:** sprites, colors, sizes, sorting layers, zoom range and step, interpolation snap distance, arrow-key step, debug panel refresh rate live in `PresentationConfig` / `DevToolsConfig` assets. Code holds only rules (the projection, the order of drawing).
- **Controls (design: interface-and-graphics, builder's call for the slice):** a left click on a character of the watched group selects it; a left click on the ground walks the selected character there, on an enemy attacks it; arrow keys walk the selected character in screen directions; a character on autobattle takes none of these orders (changed by Yura 2026-12-04; it was "any of these orders first switches an autobattle character to manual control"): `Space` switches it to manual first; `Space` toggles the selected character between autobattle and manual; the mouse wheel zooms. Clicks over the debug panel never reach the world.
- **Selection and camera:** watching a group selects its first living character by `PersistentId`; when the selected character dies, leaves or its group stops being watched, the next living character of the watched group is selected, or none. The camera follows the selected character's view; with none it stays where it is. A middle-button drag frees it until `Enter` or a selection (Task 6, Yura's addition).
- **Isometric projection:** simulation position (x, y) in tiles is the continuous cell coordinate of an isometric `Grid` with cell size (1, 0.5, 1); a tile's center is (i + 0.5, j + 0.5). Units, loot and HP bars sort along the custom axis (0, 1, 0) of the 2D renderer; sprites pivot at their feet.
- **Placeholder art:** generated in the project (plain shapes), no imported art. Characters, enemies, walls, floor and loot are told apart by shape and color; body size comes from `BodyRadius`.
- `Pit.DevTools` is referenced by no other assembly except the tests; its asmdef has `defineConstraints: ["UNITY_EDITOR || DEVELOPMENT_BUILD"]`, so release builds contain no debug code. Its namespace is `Pit.DevTools` (a `Pit.Debug` namespace would hide `UnityEngine.Debug` in every `Pit.*` file).
- **Performance ceilings (measured in a batchmode EditMode run on Yura's PC, safety checks on):** a simulation tick with about 500 units across 12 locations, and with about 200 units in one location, stays under **10 ms** (one tenth of the 100 ms tick interval); syncing 250 visible unit views stays under **2 ms** per frame. A test over its ceiling is reported to Yura with the profile before anything is optimized; the ceiling is never raised silently.
- **Balance report:** shipped content and the shipped config (the `SimConfigAuthoring` values in `SubScenes/Simulation.unity`), scenarios from an editable asset, several seeds per scenario, numbers per hour of game time. It never runs in the normal suite.

## Review Focus

1. **The watched group changes under the views:** switching to a group in another location, recalling the watched group, or its last member dying releases every old view, redraws or clears the map, and never reads a destroyed entity. → `SwitchWatchedGroup_ReleasesOldViewsAndRedrawsMap`, `WatchedGroupRecalled_ClearsViewsAndMap` in Task 3; `WatchedGroupWipedOut_ClearsViews` in Task 3; `SelectedDies_SelectsNextLiving`, `LastMemberDies_SelectionNone` in Task 5.
2. **An entity index reused in the same frame** (an enemy dies and a new one takes its index): the new unit gets a fresh view at its own position, without sliding from the old one. → `ReusedEntityIndex_FreshViewNoSlide` in Task 3.
3. **A hitch or a pause:** two or more ticks in one frame, or a long frame, never move a view past its newest position; a unit that jumps far (sent into the location, respawned) snaps instead of sliding across the map. → `SeveralTicksInOneFrame_NoOvershoot`, `FarJump_Snaps` in Task 3.
4. **Clicks that must do nothing:** a click over the debug panel, in the hub view, with nothing selected, or on an enemy in the hub view sends no request; a click on an own character of another group doesn't select it. → `PointerOverUi_NoRequest`, `HubView_ClickSendsNothing`, `NoSelection_GroundClickSendsNothing` in Task 6.
5. **The balance report survives a wipe and stays reproducible:** a group whose members all die is re-sent and the deaths are counted (it never silently stops farming), and the same seed gives the same numbers. → `GroupWipedOut_ResentAndCounted`, `SameSeed_SameMetrics` in Task 10.

---

## File structure

```
Packages/manifest.json                        + com.unity.cinemachine (Task 5)
Assets/Settings/Renderer2D.asset              transparency sort: custom axis (0, 1, 0) (Task 2)
ProjectSettings/TagManager.asset              sorting layers Ground, Units, Overlay (Task 2)
ProjectSettings/EditorBuildSettings.asset     Main.unity, DevTools.unity (Task 7)
Assets/_Pit/Scripts/
  Commands/  Pit.Commands.asmdef            (moved from App, Task 1) ISimCommandSender, SimCommandSender, SimRequestWriter,
                                            I/ItemCommandSender, I/ShopCommandSender, I/CraftCommandSender,
                                            I/CharacterCommandSender, I/QuestCommandSender
  Sim/Content/ContentBlob.cs, ContentBlobBuilder.cs   + Key on class, item, enemy and location blobs (Task 1)
  Sim/Roster/EntryFormation.cs, RejoinGroupSystem.cs   (extra task 2026-12-05: fallen stay in their group, Rejoin;
                                            + Fallen in CharacterComponents.cs, RejoinGroupRequest in RosterRequests.cs,
                                            SimConfig.RejoinDelayTicks, ISimCommandSender.RejoinGroup)
  Sim/Core/ISimSettings.cs                  (Task 10)
  Authoring/SimConfigAuthoring.cs           implements ISimSettings (Task 10)
  Presentation/ Pit.Presentation.asmdef, csc.rsp
    PresentationScene.cs, PresentationConfig.cs, PresentationInstaller.cs, PresentationLoop.cs   (Task 2, extended per task)
    IView.cs, EntityViewSet.cs                                                       (Task 3, shared with Task 4)
    Map/       IsoProjection.cs, WatchedLocation.cs, MapView.cs                      (Task 2)
    Units/     TickClock.cs, UnitView.cs, UnitViewFactory.cs, UnitViews.cs, VisibleUnit.cs   (Task 3)
    Loot/      LootView.cs, LootViewFactory.cs, LootViews.cs                                             (Task 4)
    Follow/    Selection.cs, CameraRig.cs (namespace Pit.Presentation.Follow)        (Task 5)
    Input/     PitControls.inputactions (+ generated PitControls.cs), IPointerOverUi.cs, EventSystemPointer.cs, PointerBlockers.cs,
               WorldPointer.cs, PointerHit.cs, PointerHitKind.cs, CharacterOrders.cs, PlayerOrders.cs, WorldInput.cs   (Task 6)
  DevTools/  Pit.DevTools.asmdef, csc.rsp                                            (Task 7)
    DevToolsBootstrap.cs, DevToolsLifetimeScope.cs, DevToolsInstaller.cs, DevToolsConfig.cs, ContentKeys.cs,
    DebugSnapshot.cs, IEntityRow.cs, CharacterRow.cs, GroupRow.cs, DebugSnapshotReader.cs, GroupDraft.cs, Recruiter.cs, QuickStart.cs, PanelPointer.cs,
    PanelLayout.cs, CharacterView.cs, GroupView.cs, DebugPanel.cs
  App/       SaveLocation.cs (Task 1), PitLifetimeScope.cs (+ save directory, presentation fields), SimInstaller.cs (registers types from Pit.Commands)
Assets/_Pit/Art/Placeholders/               unit.png, floor.png, wall.png, loot.png, bar.png, floor_tile.asset, wall_tile.asset (Task 2)
Assets/_Pit/Presentation/PresentationConfig.asset (Task 2), DevToolsConfig.asset, DebugPanel.uss, PanelSettings.asset, DevToolsTheme.tss (Task 7)
Assets/_Pit/Balance/BalanceScenarios.asset  (Task 10)
Assets/_Pit/Scenes/Main.unity               Grid, Tilemaps, view root, camera target, Cinemachine camera, EventSystem (Tasks 2, 5, 6)
Assets/_Pit/Scenes/DevTools.unity           DevToolsLifetimeScope, UIDocument (Task 7)
Assets/_Pit/Content/Locations/field.asset   walls and more spawn points (Task 2)
Assets/_Pit/Tests/EditMode/                 Presentation/, DevTools/, Performance/, Balance/ (with BalanceScenarioSet.cs) (+ Support: PresentationRig.cs,
                                            CrowdedContent.cs, XpTotals.cs); Roster/FallenTests.cs (extra task 2026-12-05)
Assets/_Pit/Tests/PlayMode/                 Pit.Tests.PlayMode.asmdef, SliceSmokeTests.cs (Task 8)
tools/run-editmode-tests.ps1                (+ -Platform), tools/run-balance-report.ps1 (Task 10)
.gitignore                                  + BalanceReports/ (Task 10)
```

### Frame order (Pit.Presentation)

```
Update            VContainerUpdate (inserted before ScriptRunBehaviourUpdate), so before this frame's ticks:
                  WorldInput.Tick (ITickable): reads actions, sends requests (handled by the next tick)
                  DebugPanel.Tick (DevTools, ITickable): collects rejections, advances Quick start, reads and
                  refreshes RefreshPerSecond times a second; it sees the world as the previous frame's ticks left it
                  ScriptRunBehaviourUpdate: the EventSystem dispatches UI clicks (the panel's buttons send their requests)
                  default World: SimulationSystemGroup (appended at the end of Update by Entities) →
                  FixedStepSimulationSystemGroup (0..n ticks)
PreLateUpdate     PresentationLoop.LateTick: WatchedLocation.Refresh → MapView.Sync → TickClock.Observe →
                  UnitViews.Sync → LootViews.Sync → Selection.Sync → CameraRig.Sync
```

---

### Task 1: Command senders in their own assembly, content keys in the blob

**Files:**
- Move (with `.meta`, `git mv`): `Scripts/App/{ISimCommandSender, SimCommandSender, SimRequestWriter, IItemCommandSender, ItemCommandSender, IShopCommandSender, ShopCommandSender, ICraftCommandSender, CraftCommandSender, ICharacterCommandSender, CharacterCommandSender, IQuestCommandSender, QuestCommandSender}.cs` → `Scripts/Commands/`; namespace `Pit.Commands`
- Create: `Scripts/Commands/Pit.Commands.asmdef` (references `Pit.Sim`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`), `csc.rsp` (`-nullable:enable`)
- Modify: `Scripts/App/Pit.App.asmdef` (+ `Pit.Commands`), `SimInstaller.cs` (`using Pit.Commands`); `Tests/EditMode/Pit.Tests.EditMode.asmdef` (+ `Pit.Commands`); tests that `using Pit.App` for senders
- Modify: `Sim/Content/ContentBlob.cs`, `ContentBlobBuilder.cs`
- Create: `Scripts/App/SaveLocation.cs`; modify `PitLifetimeScope.cs` (uses it), `SaveSession.cs` (its comments point to Plan 05, the UI plan, after the renumbering)
- Modify: `docs/architecture/dots-guidelines.md` section 2 (the `Pit.Commands` assembly and its dependency rules)
- Test: `Tests/EditMode/Content/ContentBlobTests.cs`, `Tests/EditMode/App/CompositionTests.cs`

**Interfaces:**
- Produces:
  - Assembly `Pit.Commands`, namespace `Pit.Commands`: every sender type above, unchanged in signature. `SimInstaller` (still in `Pit.App`) keeps registering them. `Pit.Presentation` and `Pit.DevTools` reference `Pit.Commands`, never `Pit.App`.
  - `ClassBlob`, `ItemBlob`, `EnemyBlob`, `LocationBlob` gain `FixedString64Bytes Key` (the definition key; `ContentId` is its hash). The builder copies it and rejects a key longer than 61 UTF-8 bytes with `ArgumentOutOfRangeException` naming the key. For display and debugging only: no rule reads it, saves keep `ContentId`.
  - `sealed class SaveLocation` (namespace `Pit.App`): `string ChooseDirectory(IReadOnlyList<string> commandLine, string defaultDirectory)` — the argument after `-pitSaveDir`, else the default. `PitLifetimeScope` calls it with `Environment.GetCommandLineArgs()` and `Application.persistentDataPath` and passes `Path.Combine(directory, "save.json")` to `SaveInstaller`.

- [ ] **Step 1: Write failing tests**

```csharp
// ContentBlobTests
[Test] public void Build_KeepsKeys()
{
    using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
    ref var content = ref blob.Value;
    Assert.That(content.Items[content.FindItem(new ContentId("rat_tail"))].Key.ToString(), Is.EqualTo("rat_tail"));
    Assert.That(content.Classes[content.FindClass(new ContentId("warrior"))].Key.ToString(), Is.EqualTo("warrior"));
    Assert.That(content.Enemies[content.FindEnemy(new ContentId("rat"))].Key.ToString(), Is.EqualTo("rat"));
    Assert.That(content.Locations[content.FindLocation(new ContentId("field"))].Key.ToString(), Is.EqualTo("field"));
}
// CompositionTests (existing tests keep passing with the new namespace)
[Test] public void CommandSenders_LiveInCommandsAssembly() { /* typeof(ISimCommandSender).Assembly.GetName().Name == "Pit.Commands"; same for IItemCommandSender */ }
[Test] public void SaveLocation_CommandLineOverride() { /* { "Unity.exe", "-pitSaveDir", "X:/tmp" } → "X:/tmp"; no flag, or the flag last with no value → the default */ }
// ContentBlobTests
[Test] public void Build_KeyTooLong_Throws() { /* an item key of 62 ASCII characters → ArgumentOutOfRangeException containing its first 20 characters */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Content|Pit.Tests.App"` — expected: FAIL (compile).
- [ ] **Step 3: Implement** the move and the keys; update the guidelines' assembly list (`Pit.Commands` → `Pit.Sim`; `Pit.App`, `Pit.Presentation`, `Pit.DevTools` → `Pit.Commands`).
- [ ] **Step 4: Run** the full suite `tools/run-editmode-tests.ps1` (the move touches many files) — expected: PASS.
- [ ] **Step 5: Commit** `refactor(commands): command senders in Pit.Commands, content keys in the blob, save directory override`

---

### Task 2: Presentation assembly, placeholder art, the scene and the map

**Files:**
- Create: `Scripts/Presentation/Pit.Presentation.asmdef` (references `Pit.Sim`, `Pit.Commands`, `Unity.Entities`, `Unity.Transforms`, `Unity.Collections`, `Unity.Mathematics`, `VContainer`; later tasks add `Unity.InputSystem`, `Unity.Cinemachine`), `csc.rsp`
- Create: `PresentationScene.cs`, `PresentationConfig.cs`, `PresentationInstaller.cs`, `PresentationLoop.cs`, `Map/IsoProjection.cs`, `Map/WatchedLocation.cs`, `Map/MapView.cs`
- Create: placeholder PNGs and tile assets under `Assets/_Pit/Art/Placeholders/`, `Assets/_Pit/Presentation/PresentationConfig.asset` — through a throwaway editor script (`-executeMethod`, deleted afterwards, guidelines 6)
- Modify: `Scripts/App/PitLifetimeScope.cs`, `Pit.App.asmdef` (+ `Pit.Presentation`); `Main.unity`; `Assets/Settings/Renderer2D.asset`; `ProjectSettings/TagManager.asset`; `Content/Locations/field.asset`
- Modify: `Tests/EditMode/Pit.Tests.EditMode.asmdef` (+ `Pit.Presentation`); create `Tests/EditMode/Support/PresentationRig.cs`
- Test: `Tests/EditMode/Presentation/IsoProjectionTests.cs`, `MapViewTests.cs`, `MainSceneTests.cs`

**Interfaces:**
- Produces:
  - `sealed class PresentationScene : MonoBehaviour` — references only, no logic: `Grid Grid`, `Tilemap FloorTilemap`, `Tilemap WallTilemap`, `Transform ViewRoot`, `Transform CameraTarget`, `Camera Camera` (Task 5 adds `CinemachineCamera FollowCamera`).
  - `sealed class PresentationConfig : ScriptableObject` (`[CreateAssetMenu(menuName = "Pit/Presentation Config")]`): `TileBase FloorTile`, `TileBase WallTile`; Task 3 adds `Sprite UnitSprite`, `Color CharacterColor`, `Color EnemyColor`, `Sprite BarSprite`, `Color HealthBarBack`, `Color HealthBarFill`, `Vector2 HealthBarSize`, `float HealthBarOffset`, `float SnapDistance`, sorting layer names `UnitLayer`, `OverlayLayer`; Task 4 adds `Sprite LootSprite`, `float LootSize`, `Color[] RarityColors` (index = `ItemRarity` / 10), `string GroundLayer`; Task 5 `float MinZoom`, `float MaxZoom`, `float ZoomStep`, `float DefaultZoom`; Task 6 `float SteerDistance`.
  - `sealed class IsoProjection` (ctor `PresentationScene scene`): `Vector3 ToView(float2 localPosition)` = `Grid.CellToLocalInterpolated(new Vector3(x, y, 0))` in the view root's space; `float2 ToLocal(Vector3 viewPosition)` = the inverse via `LocalToCellInterpolated`; `float2 ToLocalDirection(Vector2 screenDirection)` — the normalized local direction that moves along the screen direction (screen up = (0.7071, 0.7071)).
  - `sealed class WatchedLocation` (ctor `World world`): `void Refresh()` reads `ObservedGroup` → `Group.Location` → `Location`; properties `bool IsLocation`, `Entity Group`, `int Index` (`LocationId.Index`), `int ContentIndex`, `float2 Origin`, `bool Changed` (true for one refresh after the index or `IsLocation` changed). Missing singletons (before the first tick) = not a location.
  - `sealed class MapView` (ctor `World world, WatchedLocation watched, PresentationScene scene, PresentationConfig config`): `void Sync()` — when `watched.Changed`: clears both tilemaps, then (if a location) puts `FloorTile` on every walkable cell and `WallTile` on every blocked cell of the location's `LocationBlob`.
  - `sealed class PresentationLoop : ILateTickable` (ctor takes the per-frame classes): `LateTick()` calls them in the Frame order above. This task: `WatchedLocation.Refresh`, `MapView.Sync`.
  - `sealed class PresentationInstaller : IInstaller` (ctor `PresentationScene scene, PresentationConfig config`): registers the instances, every presentation class as a singleton and `PresentationLoop` as the entry point. `PitLifetimeScope` gets `[SerializeField] PresentationScene _presentationScene` and `[SerializeField] PresentationConfig _presentationConfig` and installs it after `SimInstaller`.
  - `PresentationRig` (tests): builds the scene objects in code (isometric `Grid` with cell size (1, 0.5, 1), two Tilemaps, view root, camera target, an orthographic camera) and a `PresentationConfig` with 4×4 generated sprites and tiles; `IDisposable` destroys them.
- Scene and settings: `Main.unity` gets the `Grid` (Isometric layout, cell size (1, 0.5, 1)) with `Floor` (Tilemap renderer mode Chunk, sorting layer `Ground`) and `Walls` (mode Individual, sorting layer `Units`) tilemaps, `Views`, `CameraTarget`, the `PresentationScene` component wired to them, and `PitLifetimeScope` wired to it and to the config asset. Sorting layers in order: `Default`, `Ground`, `Units`, `Overlay`. `Renderer2D.asset`: transparency sort mode Custom Axis (0, 1, 0).
- Placeholder art (PNGs written with `Texture2D.EncodeToPNG`, imported as sprites, Point filter): `floor.png` 64×32 diamond, pivot center, 64 PPU (one tile wide); `wall.png` 64×64 block (a diamond top on two darker faces), pivot (0.5, 0.25); `unit.png` 64×64 circle, pivot bottom center, 64 PPU; `loot.png` 16×16 diamond, 64 PPU; `bar.png` 4×4 white, pivot left center. `floor_tile.asset` and `wall_tile.asset` are `Tile`s with those sprites.
- Content: `field.asset` becomes 24×24 with three wall clusters (an L, a 4×1 bar, a 2×2 block) that leave every floor cell reachable, the entry at (1.5, 1.5), and 8 `rat` spawn points spread over the map, at least 5 tiles from the entry.

- [ ] **Step 1: Write failing tests**

```csharp
// IsoProjectionTests
[Test] public void ToView_TileCenter_MatchesTilemapCellCenter() { /* rig: projection.ToView((3.5, 2.5)) == FloorTilemap.GetCellCenterLocal((3, 2, 0)) within 1e-4 */ }
[Test] public void ToLocal_InvertsToView() { /* for (0,0), (7.25, 3.5), (23.9, 0.1): ToLocal(ToView(p)) == p within 1e-4 */ }
[Test] public void ToLocalDirection_ScreenUpAndRight() { /* up → (0.7071, 0.7071); right → (0.7071, -0.7071) within 1e-3 */ }
// MapViewTests (SimTestWorld + rig; TestContent field has blocked cells)
[Test] public void HubView_DrawsNothing() { /* nothing observed, Tick, Refresh + Sync → both tilemaps empty (GetUsedTilesCount == 0) */ }
[Test] public void WatchedLocation_DrawsFloorAndWalls() { /* hire, group, send to field, observe, Tick ×2; Sync → floor tile on every walkable cell, wall tile on every blocked cell, counts == Size.x * Size.y in total */ }
[Test] public void SwitchToHub_ClearsMap() { /* then Observe(Entity.Null), Tick, Sync → empty */ }
[Test] public void SameLocation_NotRedrawn() { /* paint a marker tile at (−1, −1) after the first Sync; second Sync with no change keeps it (no clear) */ }
// MainSceneTests (opens Main.unity additively in EditMode)
[Test] public void MainScene_PresentationWired() { /* PresentationScene found, every reference set; Grid layout Isometric, cell size (1, 0.5, 1); PitLifetimeScope's config and scene set */ }
[Test] public void ShippedField_EveryFloorCellReachable() { /* build the shipped field location blob; every walkable cell's region == the entry cell's region; 8 spawn points */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Presentation` — expected: FAIL (compile).
- [ ] **Step 3: Implement** the Interfaces; generate the art and wire the scene with a throwaway editor script; delete the script.
- [ ] **Step 4: Run** `-Filter "Pit.Tests.Presentation|Pit.Tests.App|Pit.Tests.Authoring"` — expected: PASS. The report asks Yura to press Play in `Main.unity` (on a save with a group in the field the map shows; otherwise nothing) and to say whether the console is clean.
- [ ] **Step 5: Update docs:** `CLAUDE.md` rule 8 and the "ECS → UI" row of the guidelines' 4.5 table: presentation and debug tools read the world directly with read-only queries on the main thread after the simulation (the read is the snapshot); UI windows (Plan 05) keep the `ObservableData` snapshots. `dots-guidelines.md` section 5 is rewritten: presentation is plain classes with constructor injection driven by `PresentationLoop` (a managed system can't take constructor parameters, and the presentation needs no system ordering beyond "after the simulation"); views are keyed by `Entity` in dictionaries (no `ViewLink` component); the map is drawn from the location blob until the Tilemap import (Plan 04); the projection is the isometric `Grid`.
- [ ] **Step 6: Commit** `feat(presentation): presentation assembly, placeholder art and the isometric map`

---

### Task 3: Unit views with interpolation and HP bars

**Files:**
- Create: `Presentation/IView.cs`, `EntityViewSet.cs` (shared with Task 4), `Presentation/Units/TickClock.cs`, `UnitView.cs`, `UnitViewFactory.cs`, `UnitViews.cs`, `VisibleUnit.cs`
- Modify: `PresentationConfig.cs`, `PresentationConfig.asset`, `PresentationInstaller.cs`, `PresentationLoop.cs`
- Test: `Tests/EditMode/Presentation/TickClockTests.cs`, `UnitViewsTests.cs`

**Interfaces:**
- Consumes: `WatchedLocation`, `IsoProjection`, `PresentationScene.ViewRoot`, `PresentationConfig` (Task 2).
- Produces:
  - `sealed class TickClock` (ctor `World world`): `now` is always the scaled `Time.time` (the simulation follows scaled time, so a sped-up test stays smooth). `void Observe(float now)` reads `SimClock.Tick` and `SimConfig.TicksPerSecond`; remembers `now` as the moment the newest tick was first seen. `uint Tick`, `bool IsNewTick` (true for one `Observe` after the tick changed), `float Alpha(float now)` = clamp((now − seenAt) × TicksPerSecond, 0, 1).
  - `readonly struct VisibleUnit { Entity Entity; float2 LocalPosition; float Radius; TeamKind Team; bool IsCharacter; }` — the latest tick's state, for picking (Task 6) and the camera (Task 5).
  - `interface IView { GameObject Root { get; } }`; `sealed class EntityViewSet<TView> where TView : class, IView` (ctor `EntityQuery query, Func<TView> create, Action<TView> destroy`): the pooled views of the entities one query matches. Per frame: `BeginFrame()`, `SelectLocation(int locationIndex)` (points the query's `LocationId` filter at the location; when the location changed, every view is released), `Get(Entity, out bool isNew)` for every entity the query returns, `EndFrame()` (releases the views not asked for). Views are keyed by the whole `Entity`. `UnitViews` and `LootViews` both use it.
  - `sealed class UnitView : IView` — `GameObject Root`, `SpriteRenderer Body`, `Transform HealthFill`, `float2 Previous`, `float2 Current`, `uint Tick`. Plain data holder, no `MonoBehaviour`.
  - `sealed class UnitViewFactory` (ctor `PresentationScene scene, PresentationConfig config, IsoProjection projection`): `UnitView Create()` builds the GameObject under `ViewRoot` (body on `UnitLayer`, bar back and fill on `OverlayLayer`); `void Apply(UnitView view, TeamKind team, float radius)` sets color and size (the body is as wide as the projected ground footprint, `IsoProjection.ToViewWidth(2r)`, not 2 × radius tiles); `void Destroy(UnitView view)`.
  - `sealed class UnitViews` (ctor `World world, WatchedLocation watched, IsoProjection projection, TickClock clock, UnitViewFactory factory, PresentationConfig config`): `void Sync(float now)`; `IReadOnlyList<VisibleUnit> Visible`; `bool TryGetViewPosition(Entity unit, out Vector3 viewPosition)`. One query: `LocalTransform`, `Team`, `BodyRadius`, `Health`, `FinalStats`, `LocationId` filtered to `watched.Index`, `WithNone<Dead>` (an enableable component: matches while it is disabled). Views live in an `EntityViewSet<UnitView>`; a unit not in this frame's query is released, and when the watched location changes every view is released (positions are local to the old origin). On `clock.IsNewTick`, `Previous = Current; Current = newest local position`; a new view, or a jump longer than `SnapDistance`, sets both to the newest position. Drawn position = `ToView(lerp(Previous, Current, clock.Alpha(now)))`. HP bar: fill scale x = `Health.Current / FinalStats.Value.MaxHp` (0 when it is 0), placed `HealthBarOffset` above the body.

- [ ] **Step 1: Write failing tests**

```csharp
// TickClockTests (SimTestWorld)
[Test] public void Alpha_GrowsOverOneTickAndClamps() { /* Observe(10.0) after a tick → Alpha(10.0)==0, Alpha(10.05)==0.5 at 10 ticks/s, Alpha(11.0)==1 */ }
[Test] public void IsNewTick_OnlyOnceAfterATick() { /* Tick; Observe → true; Observe again → false */ }
// UnitViewsTests (SimTestWorld + PresentationRig; a hero in the field, observed)
[Test] public void WatchedUnits_GetViewsAtTheirPositions() { /* Tick until a rat exists; Sync(alpha 1) → one view per living unit; each at ToView(local position) within 1e-3 */ }
[Test] public void Views_InterpolateBetweenTicks() { /* order a move, Tick, Observe at t, Sync(t + half a tick) → view halfway between the two tick positions */ }
[Test] public void SeveralTicksInOneFrame_NoOvershoot() { /* Tick ×3 between two Syncs, Sync at a late time → view exactly at the newest position */ }
[Test] public void FarJump_Snaps() { /* Teleport the hero 10 tiles, Tick, Sync at alpha 0 → view at the new position */ }
[Test] public void HealthBar_ShowsHealthFraction() { /* set Health to half of MaxHp; Sync → fill scale x == 0.5 */ }
[Test] public void DeadEnemy_ViewReleased() { /* kill a rat (damage request), Tick; Sync → its view inactive (back in the pool), Visible doesn't hold it */ }
[Test] public void ReusedEntityIndex_FreshViewNoSlide() { /* Sync; destroy a rat and SpawnEnemy at another spot before the next Sync; Assume the new entity has the old Index (other Version); Sync → the old view released, the new entity's view at its own position at alpha 0 */ }
[Test] public void SwitchWatchedGroup_ReleasesOldViewsAndRedrawsMap() { /* two groups in field and cellar; observe field, Sync; observe cellar, Tick, Refresh + Sync → only cellar units have views; map shows cellar size */ }
[Test] public void WatchedGroupRecalled_ClearsViewsAndMap() { /* Recall the observed group, Tick, Sync → no active views, empty tilemaps */ }
[Test] public void WatchedGroupWipedOut_ClearsViews() { /* set the hero's Health to 0 via a damage request, Tick until it is back in the pool; Sync → no views, no exception */ }
[Test] public void ViewSync_DoesNotChangeSimulation() { /* run 600 ticks twice with seed 3, once with Refresh + Sync after every tick → equal SimStateHasher hashes (Task 7 widens this to every reader) */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Presentation` — expected: FAIL.
- [ ] **Step 3: Implement** the Interfaces; add the config fields and values to the asset (characters blue, enemies red, HP bar 0.8 × 0.08 tiles, offset 0.15 above the body, snap distance 2 tiles).
- [ ] **Step 4: Run** `-Filter Pit.Tests.Presentation` — expected: PASS.
- [ ] **Step 5: Commit** `feat(presentation): unit views with interpolation and HP bars`

---

### Task 4: Loot on the ground

**Files:**
- Create: `Presentation/Loot/LootView.cs`, `LootViewFactory.cs`, `LootViews.cs`
- Modify: `PresentationConfig.cs` and asset, `PresentationInstaller.cs`, `PresentationLoop.cs`
- Test: `Tests/EditMode/Presentation/LootViewsTests.cs`

**Interfaces:**
- Consumes: `WatchedLocation`, `IsoProjection`, `PresentationConfig` (Task 2); the content blob's `ItemBlob.Rarity`.
- Produces:
  - `sealed class LootViewFactory` (ctor `PresentationScene scene, PresentationConfig config`): `LootView Create()` builds the GameObject under `ViewRoot` on `GroundLayer` with sorting order `PresentationConfig.LootOrder` (above the floor); `void Destroy(LootView view)`.
  - `sealed class LootViews` (ctor `World world, WatchedLocation watched, IsoProjection projection, LootViewFactory factory, PresentationConfig config`): `void Sync()`. Query: `GroundItem`, `LocalTransform`, `LocationId` = watched. One `LootView : IView` (`GameObject Root`, `SpriteRenderer Icon`) per ground item entity from an `EntityViewSet<LootView>` (every view is released when the watched location changes), sized `LootSize`, tinted `RarityColors[(int)rarity / 10]` (an item missing from content: the first color). Ground items don't move, so there is no interpolation.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void GroundItems_ShownTintedByRarity() { /* DropItem rare_spellbook (Rare) and rat_tail (Common) in the observed field; Sync → two views at ToView(local), colors RarityColors[2] and RarityColors[0] */ }
[Test] public void PickedUp_ViewReleased() { /* drop rat_tail next to the hero, Tick until picked up; Sync → no active loot view */ }
[Test] public void Despawned_ViewReleased() { /* drop far away, Tick past GroundItemDespawnTicks; Sync → none */ }
[Test] public void OtherLocationLoot_NotShown() { /* drop in cellar while field is watched → no view */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Presentation.LootViewsTests` — expected: FAIL.
- [ ] **Step 3: Implement**; rarity colors in the asset: gray, green, blue, purple, orange.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Presentation` — expected: PASS.
- [ ] **Step 5: Commit** `feat(presentation): loot on the ground`

---

### Task 5: Selection and the follow camera

**Files:**
- Modify: `Packages/manifest.json` (+ `com.unity.cinemachine` `6.6.0`, the builtin core package Unity 6.6 ships, successor of 3.1.x), `Pit.Presentation.asmdef` (+ `Unity.Cinemachine`), `Tests/EditMode` asmdef (+ `Unity.Cinemachine`)
- Create: `Presentation/Follow/Selection.cs`, `CameraRig.cs` (namespace `Pit.Presentation.Follow`: a `Camera` namespace would hide `UnityEngine.Camera`)
- Modify: `PresentationScene.cs` (+ `CinemachineCamera FollowCamera`), `PresentationConfig.cs` and asset, `PresentationInstaller.cs`, `PresentationLoop.cs`, `Main.unity` (`CinemachineBrain` on the main camera; a `CinemachineCamera` following `CameraTarget` with a `CinemachinePositionComposer`, orthographic lens; the brain's `LensModeOverride` enabled with default mode Orthographic, so the lens mode applies)
- Test: `Tests/EditMode/Presentation/SelectionTests.cs`, `CameraRigTests.cs`

**Interfaces:**
- Consumes: `WatchedLocation` (Task 2), `UnitViews.TryGetViewPosition` (Task 3).
- Produces:
  - `sealed class Selection` (ctor `World world, WatchedLocation watched`): `Entity Selected` (`Entity.Null` = none); `bool TrySelect(Entity character)` — only a living character of the watched group; `void Sync()` keeps the rule from Global Constraints (re-picks by `PersistentId` when the selected entity is gone, dead, not a unit, or not in the watched group).
  - `sealed class CameraRig` (ctor `PresentationScene scene, PresentationConfig config, Selection selection, UnitViews units`): `void Sync()` moves `CameraTarget` to the selected view's position (no selection: it stays); `void Zoom(float steps)` changes the follow camera's orthographic size by `steps × ZoomStep`, clamped to `[MinZoom, MaxZoom]` (starts at `DefaultZoom`); `float CurrentZoom`.
  - Note: `UnitViews.TryGetViewPosition` returns positions in the ViewRoot's space (as `IsoProjection.ToLocal` expects them), and `CameraTarget` is a world-space transform. `CameraRig` converts through `PresentationScene.ViewRoot` (`TransformPoint`) when it moves the target. Today `Views` sits at identity in `Main.unity`, so a missing conversion would not show up until the root moves.

- [ ] **Step 1: Write failing tests**

```csharp
// SelectionTests (SimTestWorld; group of a, b, c in field, observed)
[Test] public void WatchingAGroup_SelectsFirstLivingByPersistentId() { /* Sync → a */ }
[Test] public void TrySelect_OwnGroupMember() { /* TrySelect(c) == true, Selected == c */ }
[Test] public void TrySelect_EnemyOrOtherGroup_Refused() { /* a rat, a pool character, a member of another group → false, Selected unchanged */ }
[Test] public void SelectedDies_SelectsNextLiving() { /* kill a, Tick until it leaves; Sync → b */ }
[Test] public void LastMemberDies_SelectionNone() { /* solo group wiped out → Selected == Entity.Null, no exception */ }
[Test] public void HubView_SelectionNone() { /* Observe(Entity.Null), Tick; Sync → none */ }
// CameraRigTests (rig with a CinemachineCamera)
[Test] public void Sync_TargetFollowsSelectedView() { /* after UnitViews.Sync, CameraTarget.position == the selected view's position */ }
[Test] public void NoSelection_TargetStays() { /* select none → position unchanged */ }
[Test] public void Zoom_Clamped() { /* Zoom(+100) → MaxZoom; Zoom(−100) → MinZoom */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Presentation` — expected: FAIL.
- [ ] **Step 3: Implement**; config: `DefaultZoom` 6, `MinZoom` 3, `MaxZoom` 12, `ZoomStep` 1 (orthographic size in world units).
- [ ] **Step 4: Run** `-Filter Pit.Tests.Presentation` — expected: PASS.
- [ ] **Step 5: Commit** `feat(presentation): selection and the follow camera`

---

### Task 6: World input: click, arrow keys, autobattle toggle, zoom, free camera

**Files:**
- Create: `Presentation/Input/PitControls.inputactions` (map `World`: `Click` button = `<Mouse>/leftButton`, `Point` value = `<Pointer>/position`, `Steer` 2D vector = arrow keys, `ToggleAuto` = `<Keyboard>/space`, `Zoom` axis = `<Mouse>/scroll/y`, `Pan` button = `<Mouse>/middleButton`, `Follow` button = `<Keyboard>/enter` and `<Keyboard>/numpadEnter`; "Generate C# Class" on in the `.meta` → `PitControls.cs`, generated by the importer and committed, namespace `Pit.Presentation.Input`: it hides only `UnityEngine.Input`, the old input manager, which the project switches off; recorded as the folder-name exception in the guidelines)
- Create: `IPointerOverUi.cs`, `EventSystemPointer.cs`, `PointerBlockers.cs`, `PointerHit.cs`, `PointerHitKind.cs`, `WorldPointer.cs`, `CharacterOrders.cs`, `PlayerOrders.cs`, `WorldInput.cs`
- Modify: `Pit.Presentation.asmdef` (+ `Unity.InputSystem`, `UnityEngine.UI` for the EventSystem), `PresentationConfig.cs` and asset (`PanSpeed`, `SteerDistance`), `PresentationInstaller.cs`, `Follow/CameraRig.cs` (pan and follow), `Map/WatchedLocation.cs` (+ `int2 Size`, the map size from the content blob, for "off the map"), `Units/VisibleUnit.cs` and `UnitViews.cs` (+ `Entity Group`, so picking tells the watched group's characters from others), `Main.unity` (an `EventSystem` with `InputSystemUIInputModule` and the package's default UI actions)
- Test: `Tests/EditMode/Presentation/WorldPointerTests.cs`, `CharacterOrdersTests.cs`, `PlayerOrdersTests.cs`, `SteerTests.cs`, `CameraRigTests.cs`, `MainSceneTests.cs`; Support: `RecordingCommandSender.cs` (+ `SentCommand`, `SentCommandKind`), `PresentationRig` (a 1280×720 target texture on the camera, `ToScreen`, the input values)

**Interfaces:**
- Consumes: `IsoProjection`, `WatchedLocation` (Task 2), `UnitViews.Visible` (Task 3), `Selection`, `CameraRig.Zoom` (Task 5), `ISimCommandSender` (Task 1).
- Produces:
  - `interface IPointerOverUi { bool IsPointerOverUi(); }`; `sealed class EventSystemPointer : IPointerOverUi` (`EventSystem.current.IsPointerOverGameObject()`; false without an EventSystem); `sealed class PointerBlockers : IPointerOverUi` (ctor `EventSystemPointer eventSystem`) — true when the EventSystem or any blocker added with `void Add(IPointerOverUi blocker)` says so. `PointerBlockers` is what `PlayerOrders` gets (registered as itself and as `IPointerOverUi`; `EventSystemPointer` as itself only); a later UI (the debug panel in Task 7) adds its own check to it, because a child scope's registration can't replace what the root scope already injected.
  - `enum PointerHitKind { None = 0, Ground = 10, OwnCharacter = 20, Enemy = 30 }`; `readonly struct PointerHit { PointerHitKind Kind; Entity Unit; float2 LocalPosition; }` (for a unit hit, `LocalPosition` is the unit's position).
  - `sealed class WorldPointer` (ctor `PresentationScene scene, IsoProjection projection, WatchedLocation watched, UnitViews units`): `PointerHit Pick(Vector2 screenPosition)` — screen → world via `Camera.ScreenToWorldPoint`, then into the ViewRoot's space (z dropped) → `ToLocal`; the unit whose drawn body holds the point (hit-tested in view space, see the note below), nearest center first, ties by smaller `Entity.Index`: an enemy is `Enemy`, a character of the watched group (`VisibleUnit.Group == WatchedLocation.Group`) `OwnCharacter`, a character of another group is skipped in the body search (so an enemy overlapping it is still hit; milestone review 2026-12-05) and with nothing else there counts as `Ground` (a click there walks); outside the map (`WatchedLocation.Size`) or in the hub view: `None`; otherwise `Ground`.
  - `sealed class CharacterOrders` (ctor `World world, ISimCommandSender commands, WatchedLocation watched`): `void MoveTo(Entity character, float2 localPosition)` and `void Attack(Entity character, Entity target)` — send `OrderMove(character, watched.Origin + localPosition)` / `OrderAttack` only when `bool TakesOrders(Entity character)` (its `Control.Mode` is `Manual`), never a mode change (changed by Yura 2026-12-04: before, an order to an `Auto` character sent `SetControlMode(Manual)` first); `void ToggleAuto(Entity character)` sends the other mode.
  - `sealed class PlayerOrders` (ctor `WorldPointer pointer, IPointerOverUi ui, Selection selection, CharacterOrders orders, CameraRig camera, UnitViews units, IsoProjection projection, PresentationConfig config`; `IsoProjection` for `ToLocalDirection`): `void Click(Vector2 screenPosition)` (UI over the pointer or no hit: nothing; own character: select and `camera.Follow()`; ground: move the selection; enemy: attack with the selection; no selection: nothing); `void Steer(Vector2 screenDirection, bool isNewTick)` (orders go out only when `isNewTick`: while the direction is non-zero, a move to the selection's latest position + `ToLocalDirection(direction) × SteerDistance`; once it is zero, or another character is selected, one move of the steered character to its latest position, which stops it. Only a character that `TakesOrders` is steered; one on autobattle (also one switched to it while a key is held) gets no steer move and no stop (Yura 2026-12-04). Deferred to a new tick because input runs before the simulation in Update: the last steer move has been handled by then, so the stop is alone in its tick (`ManualCommandSystem` keeps one of several moves per character in a tick, by content, which could be the steer move). A direction held again before that tick replaces the pending stop with a steer move); `void ToggleAuto()`; `void Zoom(float scroll)` → `camera.Zoom(-sign(scroll))` (the wheel forward zooms in, as in most games; nothing over the UI); `void BeginPan()` (a middle-button press: the drag pans unless it starts over the UI, until the next press); `void Pan(Vector2 screenDelta)` → `camera.Pan` during an accepted drag; `void Follow()` → `camera.Follow()`.
  - `CameraRig` (Task 5) gains: `bool IsFollowing` (true at start); `void Pan(Vector2 screenDelta)` — the pointer's screen delta to a world delta through the main camera (orthographic: world units per pixel = 2 × `orthographicSize` / `pixelHeight`, along the camera's right and up), moves `CameraTarget` by `−worldDelta × PanSpeed`, sets `IsFollowing` false, and warps the follow camera with it (`CinemachineCamera.OnTargetObjectWarped(target, delta)`) so the composer's damping doesn't lag behind the drag; `void Follow()` sets `IsFollowing` true. `Sync()` moves the target only while following; when `Selection.Selected` differs from the entity it followed last frame, it sets `IsFollowing` true first.
  - `sealed class WorldInput : IStartable, ITickable, IDisposable` (ctor `PlayerOrders orders, TickClock clock`): creates its `PitControls` and enables the `World` map on start (not in the constructor, so building the container starts no input), polls in `Tick` (never from action callbacks: `IsPointerOverGameObject` is only valid there): `Click.WasPerformedThisFrame()` with `Point`, `Steer` every frame with `TickClock.IsNewTick` (seen by the previous frame's loop), `ToggleAuto.WasPerformedThisFrame()`, `Zoom` when non-zero, `Pan.WasPressedThisFrame()` → `BeginPan`, then while pressed the `Point` delta since last frame → `Pan`, `Follow.WasPerformedThisFrame()` → `Follow`; disables and disposes the actions. No logic beyond forwarding.
  - `PresentationConfig`: `SteerDistance` (1.5 tiles), `PanSpeed` (1).
  - Note on picking: `WorldPointer.Pick` must hit the drawn body, not the ground circle. The body sprite stands on its feet and is `ToViewWidth(2r)` wide, so hit-test in view space against a circle centred at `ToView(local)` raised by half of `ToViewWidth(2r)`, with radius half of that width. `Pick_OnEnemyBody_Enemy` clicks the body centre. The world point from `ScreenToWorldPoint` is converted with `PresentationScene.ViewRoot.InverseTransformPoint` before `ToLocal` (the same ViewRoot-space rule as in Task 5).
  - Free camera rule (Yura, 2026-12-04; design: interface-and-graphics, camera): a middle-button drag pans and stops following; `Enter` brings following back, and so does selecting a character (a click on an own character, even the selected one, and any change of `Selection.Selected`); while free, clicks, arrows, `Space` and zoom work as usual.

- [ ] **Step 1: Write failing tests**

```csharp
// WorldPointerTests (SimTestWorld + rig, the camera looking at the map)
[Test] public void Pick_OnEnemyBody_Enemy() { /* screen point of a rat's body centre → Enemy with that rat */ }
[Test] public void Pick_AboveTheFeet_HitsTheBodyNotTheGround() { }
[Test] public void Pick_OverlappingBodies_NearestCenter() { }
[Test] public void Pick_OnOwnCharacter_OwnCharacter() { }
[Test] public void Pick_OnOtherGroupsCharacter_Ground() { }
[Test] public void Pick_OnFloor_GroundWithLocalPosition() { /* screen point of ToView((5.5, 6.5)) → Ground, (5.5, 6.5) within 1e-3 */ }
[Test] public void Pick_OutsideMapOrHubView_None() { }
// CharacterOrdersTests (SimTestWorld with the real SimCommandSender)
[Test] public void MoveTo_AutoCharacter_SendsNothing() { /* no request; Control.Mode stays Auto (Yura 2026-12-04) */ }
[Test] public void Attack_AutoCharacter_SendsNothing() { }
[Test] public void ToggleAuto_ThenMoveTo_Moves() { /* ToggleAuto, Tick, MoveTo, Tick → ManualOrder Move to origin + local; Tick 50 → hero within 0.2 of the point */ }
[Test] public void MoveTo_ManualCharacter_SendsOnlyTheMove() { }
[Test] public void Attack_ManualCharacter_SetsAttackOrder() { }
[Test] public void ToggleAuto_FlipsMode() { }
// PlayerOrdersTests (fake IPointerOverUi; a recording ISimCommandSender)
// (both characters under manual control unless a test says otherwise)
[Test] public void ClickGround_MovesSelection() { }
[Test] public void AutoCharacter_GroundClickEnemyClickAndArrowsSendNothing() { }
[Test] public void AutoCharacter_ClickOwnCharacterSelects() { }
[Test] public void ClickEnemy_AttacksWithSelection() { }
[Test] public void PointerOverUi_NoRequest() { }
[Test] public void PointerBlockers_AnyBlockerBlocks() { /* no EventSystem, one added blocker returning true → true; none → false */ }
[Test] public void HubView_ClickSendsNothing() { }
[Test] public void NoSelection_GroundClickSendsNothing() { }
[Test] public void ClickOwnCharacter_SelectsWithoutRequests() { }
[Test] public void ClickOwnCharacter_FollowsAgain() { /* pan, click the already-selected character → IsFollowing, no requests */ }
[Test] public void ClickOtherGroupsCharacter_NotSelected() { /* two groups in one location: a click on the other group's character is Ground for this group → a move order, never a selection */ }
[Test] public void Steer_SendsOneMovePerTickAndStopsOnRelease() { /* direction up for 3 frames over 2 new ticks → 2 moves along (0.7071, 0.7071) × SteerDistance; then zero → nothing until the next new tick, then one move to the latest position */ }
[Test] public void Steer_HeldAgainBeforeTheStop_KeepsWalking() { }
[Test] public void Steer_SelectionChangesWhileHeld_StopsTheSteeredCharacter() { }
[Test] public void Steer_SwitchedToAutoWhileHeld_NoStop() { }
[Test] public void Steer_SwitchedToManualWhileHeld_Walks() { }
// SteerTests (real SimCommandSender, frames in the game's order: input, tick, presentation loop)
[TestCase(right), TestCase(up)] public void Release_StopsWhereItWas() { /* manual hero; steer 2 ticks, let go between ticks, 10 more ticks → within 1.5 ticks' walk of the release point */ }
[Test] public void AutoHero_ArrowsWalkOnlyAfterSpace() { /* arrows held on autobattle → no ManualOrder; Space in a frame → manual, the hero walks */ }
// PlayerOrdersTests, continued
[Test] public void ToggleAuto_SendsTheOtherMode() { /* both ways */ }
[Test] public void ToggleAuto_NoSelection_Nothing() { }
[Test] public void Zoom_WheelForwardZoomsIn() { }
[Test] public void Zoom_OverUi_Ignored() { }
[Test] public void Pan_MovesCameraAndFollowBringsItBack() { }
[Test] public void Pan_OverUi_Ignored() { /* a drag that starts over the UI never pans, even after leaving it; the next one does */ }
// CameraRigTests (added)
[Test] public void Pan_DetachesAndMovesTargetAgainstDrag() { /* drag right by N pixels → target moves left by N × 2 × size / pixelHeight × PanSpeed, IsFollowing false */ }
[Test] public void Panned_SyncLeavesTargetWhereItIs() { }
[Test] public void Follow_SyncReturnsToSelectedView() { }
[Test] public void SelectionChanged_FollowsAgain() { /* pan, then another group watched → Sync follows its character */ }
// MainSceneTests: an EventSystem with InputSystemUIInputModule; SteerDistance and PanSpeed positive
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Presentation` — expected: FAIL.
- [ ] **Step 3: Implement**; config `SteerDistance` 1.5 tiles, `PanSpeed` 1; register `EventSystemPointer`, `PointerBlockers` (as itself and `IPointerOverUi`), `WorldPointer`, `CharacterOrders`, `PlayerOrders` and `WorldInput` as an entry point.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Presentation` — expected: PASS. The report asks Yura to try the controls in Play mode on a save with a group in the field: click to walk and attack, arrows, `Space`, wheel, middle-button drag and `Enter`.
- [ ] **Step 5: Commit** `feat(presentation): click, arrow keys, autobattle toggle, zoom and free camera`

---

### Task 7: Debug panel

**Files:**
- Create: `Scripts/DevTools/Pit.DevTools.asmdef` (references `Pit.Sim`, `Pit.Commands`, `Pit.Presentation`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`, `Unity.InputSystem` (the pointer position for `PanelPointer`), `VContainer`; `defineConstraints: ["UNITY_EDITOR || DEVELOPMENT_BUILD"]`; `autoReferenced: false`, so the predefined assemblies don't reference it either), `csc.rsp`
- Create: `DevToolsBootstrap.cs`, `DevToolsLifetimeScope.cs`, `DevToolsInstaller.cs`, `DevToolsConfig.cs`, `ContentKeys.cs`, `DebugSnapshot.cs`, `IEntityRow.cs`, `CharacterRow.cs`, `GroupRow.cs`, `DebugSnapshotReader.cs`, `GroupDraft.cs`, `Recruiter.cs`, `QuickStart.cs`, `PanelPointer.cs`, `PanelLayout.cs`, `CharacterView.cs`, `GroupView.cs`, `DebugPanel.cs`
- Create: `Assets/_Pit/Scenes/DevTools.unity` (`DevToolsLifetimeScope` with parent `PitLifetimeScope`, a `UIDocument` with a `PanelSettings` asset), `Assets/_Pit/Presentation/DevToolsConfig.asset`, `DebugPanel.uss` (the panel's look, `DevToolsConfig.Style`), `PanelSettings.asset` with `DevToolsTheme.tss` (the default runtime theme; without a theme the built-in controls are unstyled); `EditorBuildSettings`: `Main.unity` first, `DevTools.unity` second
- Modify: `Tests/EditMode` asmdef (+ `Pit.DevTools`)
- Test: `Tests/EditMode/DevTools/DebugSnapshotReaderTests.cs`, `GroupDraftTests.cs`, `QuickStartTests.cs`, `DebugPanelTests.cs` (the container resolves the panel, the tree builds in edit mode, a double click on Quick start hires once, Select selects a living watched character and follows after a pan and is disabled for a dead or unwatched one, the mode toggle sends the other mode, Rejoin sends one request and is disabled in the hub or without a fallen member, nothing takes keyboard focus and Enter after a click presses nothing, a destroyed document blocks nothing), `DevToolsSceneTests.cs` (build settings, the scene's wiring, the asmdef rules), `Tests/EditMode/Presentation/ReadOnlyPresentationTests.cs`

**Interfaces:**
- Consumes: `Key` on blobs (Task 1); the senders (Task 1); `Selection` (Task 5) to show and change the selected character and `CameraRig.Follow` (Task 6) to follow it; `PointerBlockers` (Task 6).
- Produces:
  - `static class DevToolsBootstrap` with `[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)] static void Load()` → `SceneManager.LoadScene("DevTools", LoadSceneMode.Additive)` when the scene is in the build settings, the active scene is the main one (build index 0, whose `PitLifetimeScope` is the parent; a Play Mode test's start scene loads nothing) and DevTools isn't loaded yet (the one static entry point: a Unity framework requirement).
  - `sealed class ContentKeys` (ctor `World world`): `string Of(ContentId id)` — the key from the item, class, enemy or location blobs (cached in a dictionary on first use), `"?"` for unknown.
  - `sealed class DebugSnapshot`: `uint Tick`, `long Gold`, `int ActiveCharacterLimit`, `IReadOnlyList<CharacterRow> Characters`, `IReadOnlyList<GroupRow> Groups`, `IReadOnlyList<string> LocationKeys` (non-hub), `IReadOnlyList<string> ClassKeys` (starter classes first), `IReadOnlyList<string> Rejections` (newest first, at most `DevToolsConfig.RejectionCount`). `CharacterRow`: `Entity Entity`, `string Name`, `string ClassKey`, `int Level`, `long Xp`, `long XpToNext`, `int Health`, `int MaxHealth` (0 in the hub), `Entity Group`, `string Place` (`"pool"`, `"hub"` or the location key; a fallen character is in the hub), `bool IsFallen` (extra task 2026-12-05), `ControlMode Mode`, `IReadOnlyList<string> Inventory` (`"rat_tail ×12"`, `" (locked)"` suffix). `GroupRow`: `Entity Entity`, `IReadOnlyList<string> MemberNames`, `string Place`, `bool IsInLocation`, `bool HasFallen` (a member is fallen; both for the Rejoin button, extra task 2026-12-05), `bool IsWatched`. Rows sorted by `PersistentId`.
  - `sealed class DebugSnapshotReader` (ctor `World world, ContentKeys keys, DevToolsConfig config`): `void CollectRejections()` — called every frame, unthrottled: once per new tick it appends that tick's `CommandRejectedEvent`s (they live one tick; a frame with several ticks sees only the last one's, acceptable for a debug tool); `DebugSnapshot Read()` — the throttled full read, rejections from the collected list.
  - `sealed class GroupDraft`: the pool characters ticked for a new group. `int Count`, `void Toggle(Entity character)`, `bool Contains(Entity character)`, `void Sync(DebugSnapshot snapshot)` (drops characters that left the pool; `CharacterRow.IsInPool`), `IReadOnlyList<Entity> Take()` (returns them in `PersistentId` order of the snapshot and clears).
  - `sealed class PanelPointer : IPointerOverUi` (ctor `UIDocument document`): true when `document.rootVisualElement.panel.Pick` at the pointer (converted with `RuntimePanelUtils.ScreenToPanel`) hits an element of the panel other than its root; false while the document has no panel or is destroyed (the blockers keep it for the root scope's life). `DebugPanel.Start` adds it to `PointerBlockers`.
  - `sealed class Recruiter` (ctor `World world, ISimCommandSender commands`): `void Hire(ContentId classId)` sends a hire named `Hero N` (N = characters so far + 1); the one source of that name for the Hire button and Quick start.
  - `sealed class QuickStart` (ctor `World world, ISimCommandSender commands, Recruiter recruiter`): `bool IsRunning`; `void Start()` (ignored while running, so a double click hires once; the button is also disabled in its click handler; ignored too while the watched group is in a location, so it never hires again or switches the watch away; milestone review 2026-12-05); `void Advance()` called each frame — one step per new tick, starting with the begin step: a group waiting in the hub with members (the smallest `PersistentId`, e.g. one whose last living member died; extra task 2026-12-05) is sent to the first non-hub location and watched; otherwise hire a `Hero N` of the first starter class when the pool is empty → group the first pool character → send it to the first non-hub location → watch it; done when the watched group is in a location. Rejections stop it, and so does a step whose result isn't there on the next tick (a frame that ran several ticks may miss the rejection itself).
  - `PanelLayout` (the fixed parts), `CharacterView` and `GroupView` (one row each; `CharacterRow`, `GroupRow` and the views implement `IEntityRow`, so one comparison decides whether a list is rebuilt): elements only, wired by `DebugPanel`.
  - `sealed class DebugPanel : IStartable, ITickable` (ctor `UIDocument document, DebugSnapshotReader reader, GroupDraft draft, QuickStart quickStart, Recruiter recruiter, ISimCommandSender commands, IItemCommandSender items, Selection selection, CameraRig camera, PointerBlockers blockers, PanelPointer pointer, DevToolsConfig config`): builds the UI Toolkit tree in code once, on the first `Tick` whose document has a root (a collapsible panel on the left: header with tick, gold and limit; Quick start; Hire with a class dropdown; one foldout per character with level, XP, HP, place, mode toggle (`SetControlMode` with the other mode), Select, Unload, its inventory and, while in the pool, a "for new group" checkbox (`GroupDraft`); a Create group button (`CreateGroup(draft.Take())`, disabled while the draft is empty); one row per group with Send (location dropdown), Recall, Rejoin (`RejoinGroup`, enabled while `GroupRow.IsInLocation && GroupRow.HasFallen`; extra task 2026-12-05), Disband, Watch; Watch hub; the rejections list; a fallen character's row shows "fallen" from `CharacterRow.IsFallen`); no element of the tree takes keyboard focus (`focusable = false` on the whole subtree when the layout and each row are built), because the EventSystem sends Enter and the arrow keys to the focused element and the game uses them; calls `CollectRejections` and `QuickStart.Advance` every frame, refreshes the texts `RefreshPerSecond` times a second and only then rebuilds rows whose set changed. Every button sends exactly one sender call (Quick start calls `QuickStart.Start`). Select (enabled only for a living character of the watched group; others: Watch their group first) sends nothing: it calls `selection.TrySelect(character)` and then `camera.Follow()`, so it also brings the camera back after a free pan (Yura, 2026-12-04: "follow the character selected in the UI").
  - `sealed class DevToolsLifetimeScope : LifetimeScope` registers the above through `DevToolsInstaller` (ctor `UIDocument document, DevToolsConfig config`, so tests build the same container); the `UIDocument` and `DevToolsConfig` (`RefreshPerSecond` 4, `RejectionCount` 10, `Style` = `DebugPanel.uss`) are serialized fields.

- [ ] **Step 1: Write failing tests**

```csharp
// DebugSnapshotReaderTests (SimTestWorld)
[Test] public void Read_GoldTickAndLimit() { }
[Test] public void Read_CharacterInPool_PlaceAndNoHealth() { /* Place "pool", MaxHealth 0, Level 1, ClassKey "warrior" */ }
[Test] public void Read_CharacterInField_HealthPlaceAndInventory() { /* give rat_tail ×3 and lock it → Inventory[0] == "rat_tail ×3 (locked)", Place "field", Health == MaxHealth */ }
[Test] public void Read_Groups_WatchedFlag() { }
[Test] public void Read_RejectionsNewestFirst() { /* two rejected requests in two ticks → both listed, newest first; reading twice in one tick doesn't duplicate */ }
[Test] public void Read_StarterClassesFirst() { }
// QuickStartTests (SimTestWorld + real SimCommandSender)
[Test] public void QuickStart_EmptyRoster_HiresGroupsSendsWatches() { /* Start, then Advance + Tick up to 10 times → IsRunning false, the watched group in field with one member */ }
[Test] public void QuickStart_PoolCharacterExists_NoNewHire() { /* one character in the pool → no hire, gold unchanged */ }
[Test] public void QuickStart_Rejected_Stops() { /* active character limit 0 → IsRunning false after the rejection, nothing watched */ }
// GroupDraftTests (SimTestWorld)
[Test] public void Take_ReturnsTickedPoolCharactersInOrderAndClears() { }
[Test] public void Sync_DropsCharactersThatLeftThePool() { /* toggle a, then a joins a group through the sender, Tick, Sync → draft empty */ }
[Test] public void DraftedGroup_CanBeSent() { /* Take → sender.CreateGroup, Tick → a group with both members in the hub */ }
// ReadOnlyPresentationTests (SimTestWorld + PresentationRig; the whole PresentationLoop, the input-free classes and the reader)
[Test] public void PresentationAndDebugReads_DoNotChangeSimulation() { /* 600 ticks with seed 3 twice, once with PresentationLoop.LateTick, CollectRejections and Read after every tick → equal SimStateHasher hashes */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.DevTools|Pit.Tests.Presentation"` — expected: FAIL.
- [ ] **Step 3: Implement** the Interfaces and the scene.
- [ ] **Step 4: Run** `-Filter "Pit.Tests.DevTools|Pit.Tests.Presentation"` — expected: PASS. The report asks Yura to press Play: Quick start, then the field is drawn, the hero fights on autobattle, loot appears and disappears, the panel's gold and XP grow, a click on the panel moves nobody.
- [ ] **Step 5: Update docs:** guidelines section 2 (`Pit.DevTools`: editor and development builds only, referenced by nothing but tests, its own additive scene and child scope) and section 5 (the debug panel reads like presentation and writes only through senders).
- [ ] **Step 6: Commit** `feat(devtools): debug panel with quick start, roster, groups and inventories`

---

### Task 8: End-to-end smoke test and the first play

**Files:**
- Create: `Assets/_Pit/Tests/PlayMode/Pit.Tests.PlayMode.asmdef` (PlayMode, references `Pit.Sim`, `Pit.Commands`, `Pit.Presentation`, `Pit.DevTools`, `Unity.Entities`, `VContainer`, test assemblies), `SliceSmokeTests.cs`
- Modify: `tools/run-editmode-tests.ps1` → parameter `-Platform` (`EditMode` default, `PlayMode`); for PlayMode it drops `-nographics` (so the screenshot renders), empties `TestResults/save` and passes `-pitSaveDir "<project>/TestResults/save"`
- Modify: `README.md` — how to play the slice (open `Main.unity`, Play, Quick start, the controls)

**Interfaces:**
- Consumes: everything above; `QuickStart` (Task 7).
- Consumes: `SaveLocation` (Task 1): the scene saves on leaving play mode, which in a test run happens after every test has finished, so the save directory must be the scratch one from the very first frame.

- [ ] **Step 1: Write the tests**

```csharp
// SliceSmokeTests (PlayMode)
[UnityTest] public IEnumerator QuickStart_FieldDrawnHeroFightsNoErrors()
{
    // Before loading anything: new SaveLocation().ChooseDirectory(Environment.GetCommandLineArgs(), persistentDataPath)
    //   equal to persistentDataPath means the run was started without -pitSaveDir
    //   → Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode"); Main.unity is never loaded.
    // Load Main.unity and DevTools.unity additively (SceneManager.LoadSceneAsync; the test's own start scene means
    //   DevToolsBootstrap doesn't fire, so the test loads DevTools.unity itself), wait until SimConfig and the DevTools
    //   scope exist (≤ 10 s, real time).
    // Resolve QuickStart from the DevTools scope, Start it, run 60 s of game time at Time.timeScale = 4, then 0.
    // → the hero reached the field and didn't die on the way ("the hero died during the smoke run: balance changed?",
    //   watched every frame: a solo hero's death brings its group back to the hub); the floor tilemap has tiles; one
    //   unit view per living unit of the field; the hero gained experience (Level > 1 || Xp > 0); CameraTarget within
    //   0.5 of the selected view; no error or exception logged (LogAssert.NoUnexpectedReceived).
    // Saves TestResults/slice-smoke.png (the main camera rendered into a texture with RenderPipeline.SubmitRenderRequest:
    //   a batchmode editor has no Game view for ScreenCapture) for the report.
}
```

- [ ] **Step 2: Run** `tools/run-editmode-tests.ps1 -Platform PlayMode` — expected: PASS and the PNG exists (an all-black PNG under batchmode is noted in the report, not a failure). Yura's save file has the same modification time as before the run.
- [ ] **Step 3: First play by Yura** (the report asks for it): Play, Quick start, walk, attack, zoom, toggle autobattle, hire a second hero after farming the hire cost, tick both for a new group, create it, send it, recall. Anything Yura finds becomes a fix in this task or a line in the roadmap.
- [ ] **Step 4: Commit** `test(slice): play mode smoke test and how to play`

---

### Task 9: Stress test with many units

**Files:**
- Create: `Tests/EditMode/Support/CrowdedContent.cs` (the crowded-locations content moved out of `MultiGroupRunTests`, parameterized), `Tests/EditMode/Support/XpTotals.cs` (`TotalXp` moved out of `MultiGroupRunTests`)
- Modify: `Tests/EditMode/Integration/MultiGroupRunTests.cs` (uses both; its own performance test stays as it is)
- Test: `Tests/EditMode/Performance/StressTests.cs` (`[Category("Performance")]`)

**Interfaces:**
- Produces:
  - `sealed class CrowdedContent`: `ContentDefinitions Create(int locationCount, int enemiesPerLocation, int2 size)` — `TestContent` plus the sturdy `tank` starter class and `locationCount` open locations `crowd0…` of `size`, enemies on a grid of spawn points.
  - `sealed class XpTotals` (ctor `LevelingRules rules`): `long Of(Character character)`.

- [ ] **Step 1: Write the tests**

```csharp
private const double TickCeilingMs = 10.0;   // one tenth of the 100 ms tick interval (Global Constraints)
private const double ViewSyncCeilingMs = 2.0;

[Test] public void ManyLocations_500Units_TickUnderCeiling() { /* 12 locations 30×30, 40 enemies and 4 tanks each (528 units); warm up 100 ticks; measure 600 → ms per tick printed, < TickCeilingMs; every tank alive and gaining XP */ }
[Test] public void OneCrowdedLocation_200Units_TickUnderCeiling() { /* 1 location 30×30, 192 enemies, 8 tanks → same checks */ }
[Test] public void Scaling_Printed() { /* 3, 6 and 12 locations of the first test: prints ms per tick and per unit for each, asserts only that every run finished; shows whether cost grows faster than the unit count */ }
[Test] public void UnitViews_250Visible_SyncUnderCeiling() { /* one observed location with 250 units, PresentationRig; 100 frames of Sync with a new tick each → average ms printed, < ViewSyncCeilingMs */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Performance` — expected: PASS, with the measured numbers in the report. Over a ceiling: stop, profile (Unity Profiler on a batchmode run or `ProfilerRecorder` per system group) and report to Yura with the numbers before changing anything.
- [ ] **Step 3: Update docs:** guidelines section 6 — the stress tests, their ceilings and the measured numbers next to Plan 01's baseline.
- [ ] **Step 4: Commit** `test(perf): stress tests with hundreds of units and visible views`

---

### Task 10: Headless balance report

**Files:**
- Create: `Sim/Core/ISimSettings.cs`; `Tests/EditMode/Balance/BalanceScenarioSet.cs` (a test-only asset type: nothing in the game needs it); `Assets/_Pit/Balance/BalanceScenarios.asset`
- Modify: `Authoring/SimConfigAuthoring.cs` (implements `ISimSettings`), `Tests/EditMode/Support/TestConfig.cs` (implements it), `SimTestWorld.cs` (optional `ISimSettings settings` parameter, default `new TestConfig()`)
- Create: `Tests/EditMode/Balance/BalanceSetup.cs`, `BalanceRun.cs`, `BalanceMetrics.cs`, `BalanceReportWriter.cs`, `BalanceRunTests.cs`, `BalanceReport.cs`
- Create: `tools/run-balance-report.ps1`; modify `.gitignore` (+ `BalanceReports/`)

**Interfaces:**
- Produces:
  - `interface ISimSettings` (namespace `Pit.Sim.Core`): `SimConfig CreateSimConfig(); StatRules CreateStatRules(); LevelingRules CreateLevelingRules(); MovementRules CreateMovementRules(); CombatRules CreateCombatRules(); EffectRules CreateEffectRules(); DecisionRules CreateDecisionRules(); EconomyRules CreateEconomyRules(); EnhancementRules CreateEnhancementRules();` — the methods both classes already have. `SimTestWorld(ContentDefinitions? content = null, uint seed = 1, ISimSettings? settings = null)`.
  - `sealed class BalanceScenarioSet : ScriptableObject` (`[CreateAssetMenu(menuName = "Pit/Balance Scenarios")]`): `float Hours` (2), `List<int> Seeds` ({1, 2, 3}), `int UnloadEveryMinutes` (10), `List<BalanceScenario> Scenarios`; `[Serializable] sealed class BalanceScenario`: `string Name`, `LocationAsset Location`, `ClassAsset Class`, `int Characters` (1), `int Level` (1), `List<ItemAsset> Gear`; `BalanceSetup ToSetup()` (keys = the assets' names).
  - `sealed class BalanceSetup`: `string Name`, `string LocationKey`, `string ClassKey`, `int Characters`, `int Level`, `IReadOnlyList<string> GearKeys` — what a run needs, by content key, so tests build it from `TestContent` keys without assets.
  - `readonly struct BalanceMetrics`: `double GoldPerHour`, `double XpPerHour`, `double KillsPerHour`, `double LootValuePerHour` (sell value of every item that reached the stash, `EconomyRules.CalculateSellPrice`), `double DeathsPerHour`, `double EndLevel` (mean over characters), `double TickMs`.
  - `sealed class BalanceRun` (ctor `ContentDefinitions content, ISimSettings settings`): `BalanceMetrics Run(BalanceSetup setup, int seed, float hours, int unloadEveryMinutes)` — a fresh `SimTestWorld`; hires `Characters` of the class (the wallet is set to the hire cost before each hire and to 0 after the last, so gold is measured from 0), sets `Level`, equips each gear item into the first empty layout slot it fits (`EquipmentLayout`, `EquipmentFit.Fits`) under the hand rules (a two-handed weapon needs the off hand empty and then keeps it empty; nothing goes into the off hand next to one), throwing `ArgumentException` naming an item that can't be placed, groups and sends them; ticks `hours × 3600 × TicksPerSecond`; every `unloadEveryMinutes` unloads every character (so full inventories never cap the loot); counts `UnitDiedEvent`s after each tick (a victim that is one of the run's characters is a death, any other a kill); when the group is empty it is re-created from the pool and re-sent in the same tick; XP through `XpTotals`.
  - `sealed class BalanceReportWriter`: `string Write(IReadOnlyList<(BalanceSetup setup, BalanceMetrics mean)> rows, float hours, IReadOnlyList<int> seeds)` — a Markdown table (scenario, location, class, level, gear count, the metrics rounded to whole numbers, `TickMs` to 0.01) with a header line naming the date, hours and seeds; numbers with the invariant culture.
  - `BalanceReport` test fixture: `[Category("Balance")]`, `[Explicit("Run with tools/run-balance-report.ps1")]` — `Write_ShippedScenarios()` loads the shipped content (catalog in `SubScenes/Simulation.unity` → `ContentAssetConverter`) and the shipped `SimConfigAuthoring` from the same scene, runs every scenario × seed, averages per scenario, writes `BalanceReports/balance-<yyyy-MM-dd-HHmm>.md` and prints it.
  - Shipped scenarios: `field` and `cellar` × warrior level 1 with no gear, with the rank-0 set (`rusty_sword`, `wooden_shield`, `leather_cap`), and level 5 with the rank-1 pieces (`iron_sword`, `iron_helmet`, `wooden_shield`); 6 scenarios.
  - `tools/run-balance-report.ps1`: like the test script with `-testFilter Pit.Tests.Balance.BalanceReport` (and `-testCategory Balance`), prints the report path.

- [ ] **Step 1: Write failing tests**

```csharp
// BalanceRunTests — normal suite, TestContent and TestConfig, 10 game minutes
[Test] public void ShortRun_FieldWarrior_EarnsGoldXpAndKills() { /* all metrics > 0 except DeathsPerHour; EndLevel ≥ 1 */ }
[Test] public void SameSeed_SameMetrics() { /* two runs, seed 4 → every metric equal except TickMs */ }
[Test] public void GroupWipedOut_ResentAndCounted() { /* a level 1 warrior against a content variant where rats hit for 1000: DeathsPerHour > 0 and kills keep coming after the first death (KillsPerHour > 0) */ }
[Test] public void Gear_EquippedIntoFreeFittingSlots() { /* two rusty_swords → main hand and off hand; a third → ArgumentException naming it */ }
[Test] public void Gear_TwoHandedBlocksOffHand() { /* great_axe then wooden_shield → ArgumentException naming wooden_shield; wooden_shield then great_axe → naming great_axe */ }
[Test] public void Writer_TableHasEveryScenarioRow() { /* two rows → header + separator + 2 lines, names present, invariant decimals */ }
[Test] public void ShippedSettings_ImplementISimSettings() { /* new GameObject().AddComponent<SimConfigAuthoring>() as ISimSettings != null; its CreateSimConfig() == the authoring defaults */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Balance` — expected: FAIL (compile). The explicit `BalanceReport` must not run here.
- [ ] **Step 3: Implement** the Interfaces, the asset and the script.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Balance` — expected: PASS, `BalanceReport` skipped. Then `tools/run-balance-report.ps1` — expected: a report file with 6 rows. Check that the normal full suite skips it. If `-testFilter` doesn't select an explicit test on this Unity version, drop `[Explicit]` and exclude the category in `run-editmode-tests.ps1` with `-testCategory "!Balance"` instead; note which in the guidelines.
- [ ] **Step 5: Update docs:** guidelines section 6 (the balance report: what it runs, where the scenarios live, how to run it, that it never runs in the normal suite); `README.md` (how to run it). Put the first report's table into the task report for Yura, with an opinion on anything that looks off (for example gold per hour against `HireCost`).
- [ ] **Step 6: Commit** `feat(balance): headless balance report of gold and experience per hour`

---

### Task 11: Full suite and wrap-up

**Files:**
- Modify: `docs/plans/roadmap.md` (the slice is done; anything Yura found in the first play that is not fixed goes under the right plan), `docs/design/` (only if a rule changed during the slice, for example a control Yura wanted differently)

- [ ] **Step 1: Run** the full EditMode suite and the PlayMode smoke test — all PASS. A failure is fixed in the task that owns the code, never by weakening a test.
- [ ] **Step 2: Check** that nothing outside the tests references `Pit.DevTools` (search the asmdefs) and that a development build compiles with it and a release build without it (`-executeMethod` throwaway build script, deleted afterwards; the release build lists only `Main.unity`, so no scene with missing scripts ships).
- [ ] **Step 3: Update** the roadmap and the design doc as above.
- [ ] **Step 4: Commit** `docs: playable slice done`
- [ ] **Step 5:** the whole-codebase review of `main` once the PR is merged (`CLAUDE.md`, Process).
