# Main review fixes (after Death and the new look): implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** done (2026-12-09), branch `claude/project-thread-7ldieo`, PR pending: Tasks 1–4 and the milestone review fixes. Approved scope: Yura, 2026-12-09 (Tasks 1–4 below; the review's draw-call budget test for the humanoid crowd dropped by him).

**Goal:** fix what the whole-`main` review of 2026-12-09 (main at 38dc55c) found: a root README with the old death rules, PlayMode fixtures that leak a wiped hero and its gear into each other, an untested Disband branch, and small test, code and docs drift.

**Architecture:** no new mechanics. One content change Yura ruled: the rat king's `BodyRadius` grows to match its drawing (Task 2). Everything else is tests, small code fixes and docs.

**Tech Stack:** Unity 6000.6.11f1, Entities 6.6.0, Burst 2.0.0, Collections 6.6.0, Unity Physics 6.6.0, Unity Test Framework, VContainer 1.19.0.

**Spec:** `docs/design/` and the review report `reviews/2026-12-09-main-review.md` in the project files. Yura's answers of 2026-12-09: no draw-call budget test ("не планирую что когда либо будет даже 50 персонажей в кадре", he never expects even 50 characters on one screen, so no unrealistic test); the rat king's radius grows ("увеличить радиус"); the cloud art-branch flow goes into `CLAUDE.md` ("давай"); a dead member's refused hub action keeps its current reason for now ("давай пока что так").

**Milestone:** one milestone, "review fixes", Tasks 1–4, one branch and one PR. Task 1 runs in the cloud; Tasks 2–4 on Yura's PC through Remote Control. Yura's go after every task (`CLAUDE.md`).

## Global Constraints

- English only in every file; numbers stay in content assets and the config; a design doc names the field, not the value (`CLAUDE.md` rule 13).
- No gameplay rule changes beyond the rat king's `BodyRadius`. Every other existing test stays green unchanged; any edited test is listed with the reason in the task report.
- Determinism stays: same inputs, same results; order by content, never by entity index.
- A new pattern or exception updates `docs/architecture/dots-guidelines.md` in the same task (rule 12); new measurements go to `docs/architecture/measurements.md`.
- PlayMode and performance tests run only through `tools/run-editmode-tests.ps1` with the editor closed; never Play Mode in Yura's editor.

## Review Focus

1. A PlayMode run where `BigFieldTests` runs first and its hero dies: every later fixture still starts with a living hero in the field.
2. A save loaded with a dead member in a group that was in a location, disbanded in the first tick: the member is alive in the pool with no body, and the pending re-send is rejected.
3. The rat king with its new radius in its zone: it still spawns, walks, and melee reaches it at its drawn edge, not its center.
4. Two look picks on one character with a debug panel refresh between them: both picks land.
5. A future command system declared after `SetAppearanceSystem`: `SystemOrderTests` fails.

---

### Task 1: Docs pass

**Reviewers:** design

**Files:** `README.md`, `CLAUDE.md`, `docs/design/characters-and-progression.md`, `docs/design/README.md`, `docs/plans/2026-12-08-death-and-new-look.md`, `docs/plans/roadmap.md`, `docs/architecture/dots-guidelines.md`, `docs/architecture/presentation.md`, `docs/architecture/measurements.md`.

- [ ] **Root `README.md` debug panel:** replace the old death bullet (lines 40–44) with the current rules: a dead member lies where it died and shows as dead on the panel; **Rejoin** brings members dead for at least `RejoinDelayTicks` back at the location's entry at full health; a group whose members are all dead stays in its location until **Recall** or **Rejoin**. Add the **Body**, **Hair**, **Beard** and **Skin** pickers on a character's row (`DevTools/CharacterView.cs`).
- [ ] **`CLAUDE.md`, Process "Where work runs":** add the art flow M2 and M3 used: a cloud session may draw art with a project-files generator and push it on its own `<milestone branch>-art` branch; the PC session merges that branch into the milestone branch and imports the art as the task's commit (the art commit and the merge are the exception to "one task = one commit") (Yura, 2026-12-09).
- [ ] **`characters-and-progression.md`:** line 5 "appearance (skin, face, hair)" → no face option yet (planned layer); line 6: merge the repeated beard sentence and add "an unknown body in a save loads as the male body, with a warning" (`SaveLoader.cs`); line 34: "(planned exception: boss runs end on a wipe, see world)"; line 45: one **[builder]** sentence: disbanding a group loaded into the hub before its re-send raises its dead members into the pool.
- [ ] **`docs/design/README.md` line 81:** condense the "State on 2026-12-09" paragraph to the current state per plan (what is built now, one or two sentences per plan); add Yura's limit of drawn characters on one screen by its name `MaxLayeredCharactersOnScreen`.
- [ ] **Death plan:** Review Focus item 4 (line 45) and the Task 4 test list (line 199): name `Load_AllFallen_StaysInLocation_BodiesAtEntry` and the Task 5b rule instead of "a group saved with nobody alive is in the hub" (a history note: "replaced by Task 5b").
- [ ] **Roadmap:** tech debt `SaveLoader` "about 900 lines"; add under "Tech debt from the 2026-12-09 main review": every unit view builds all layer renderers (enemies use one), the `Bodies` pool is not prewarmed, guidelines 4.4's body mechanism bullet and `measurements.md`'s superseded runs could move out; add the row for this plan ("in progress").
- [ ] **The number 50:** `presentation.md`, `measurements.md` and the roadmap row name `MaxLayeredCharactersOnScreen` (Yura's limit) instead of repeating the value; the design doc keeps the one statement of the limit.
- [ ] Verify: `grep -n "fallen, in the hub\|returns to the hub" README.md` finds nothing; `grep -rn "Load_AllFallen_GroupInHub" docs` only in the history note. Commit `docs: main review fixes, docs pass (Review fixes Task 1)`.

### Task 2: Simulation tests, small code and the rat king's radius

**Reviewers:** architecture, design, performance

**Files:** `Assets/_Pit/Tests/EditMode/Save/SaveLoaderTests.cs` (or `Roster/FallenTests.cs`), `Tests/EditMode/Core/SystemOrderTests.cs`, `Tests/EditMode/Roster/AppearanceTests.cs`, `Tests/EditMode/Integration/SimStateHasherTests.cs`, `Scripts/Sim/Progression/CharacterDeathSystem.cs`, `Scripts/Sim/AI/RejoinArrivalSystem.cs`, `Content/Enemies/rat_king.asset`, `Tests/EditMode/Content/LooksTests.cs`, `docs/architecture/dots-guidelines.md`, `docs/design/interface-and-graphics.md`.

- [ ] **Test `Load_DeadMember_DisbandBeforeSend_RaisedInPool`:** load a save with a group in a location holding one dead and one living member; in the first tick request `DisbandGroup`; assert the dead character has `Fallen` disabled, `GroupMember.Group == Entity.Null`, no `FallenBody` exists for it, `AssertNoBodyLeaks` passes, and the pending re-send (`ReenterLocation`) is rejected with "Group does not exist." (or the system's existing reason). Run it red first by commenting out the `Raise` call locally, then restore.
- [ ] **`SystemOrderTests.CommandGroup_SetAppearanceComesLast`:** also assert that no other system of `SimCommandGroup` is ordered after `SetAppearanceSystem` (no system declares `[UpdateAfter(typeof(SetAppearanceSystem))]` and `SetAppearanceSystem` is the last of the group's sorted systems).
- [ ] **`AppearanceTests`** order-independence test: `[Values(false, true)] bool reversed` queues the two requests in both orders; same result both ways.
- [ ] **`SimStateHasherTests`:** `Appearance_ChangesHash` and `Rejoining_ChangesHash`, shaped like the body tests; `FallenBodyOfTwo` uses `SimTestWorld.CreateDeadMember` instead of its own setup.
- [ ] **`CharacterDeathSystem.OnUpdate`:** return on `_deadCharacters.IsEmpty` before `CompleteDependency` and the lookup fetches (rule 4.2). **`RejoinArrivalSystem.OnUpdate`:** the `IsEmpty` return comes before `state.CompleteDependency()`. Existing tests stay green.
- [ ] **Rat king radius:** `rat_king.asset` `BodyRadius` = 0.45 (under the bake's `MaxBodyRadius` 0.5; the drawing is about twice a rat's, so about 1.5 times its footprint like the other units). `LooksTests.RatKing_DrawnAboutTwiceARat` summary drops "though its body radius may match"; add an assertion that the rat king's `BodyRadius` is larger than the rat's. Any test that fails because of the radius (zone spacing, reach) is reported, not silently retuned. `interface-and-graphics.md` line 71: the rat king's `BodyRadius` is larger than a rat's, sized to its drawing (**[Yura, 2026-12-09]**); name the field, no value.
- [ ] **Guidelines 4.2:** the `RejoinArrivalSystem` idle cost sentence matches the new code (the `IsEmpty` return comes before `CompleteDependency`).
- [ ] Run the EditMode suite (open editor, `unity-pipeline`), all green. Commit `test: main review fixes, simulation (Review fixes Task 2)`.

### Task 3: PlayMode fixtures isolated again

**Reviewers:** architecture, performance

**Files:** `Assets/_Pit/Tests/PlayMode/GameScenes.cs`, `SliceSmokeTests.cs`, `WallDenseFieldTests.cs`, `BigFieldTests.cs`, `RenderedFrames.cs`, `docs/architecture/presentation.md` (line 30).

- [ ] **`GameScenes.StartFresh()`** (an `IEnumerator`): if the watched group is in a location and has no living member, send `ISimCommandSender.RecallGroup(group)` (resolved from the container, as a player's click), wait (bounded, real time) until the group is in the hub, then start `QuickStart` and wait for its hero in the field, as the fixtures do today. Every PlayMode fixture calls it instead of starting `QuickStart` itself.
- [ ] **Smoke test tear-down** gives back the hero's equipment it changed with `Dress` (record the slots before, restore after) and its position stays a harmless leftover only if no later fixture reads it; say which in a comment. `presentation.md` line 30 says what a tear-down gives back, now true again.
- [ ] **`RenderedFrames`**: no allocation inside measured frames: preallocate the marker arrays and per-frame lists to `MaxFrames`, no LINQ in the per-frame path.
- [ ] Run `tools/run-editmode-tests.ps1 -Platform PlayMode` (editor closed), all green; record the numbers in `measurements.md` only if they moved. Commit `test: PlayMode fixtures isolated (Review fixes Task 3)`.

### Task 4: Presentation and debug panel fixes

**Reviewers:** architecture

**Files:** `Assets/_Pit/Scripts/DevTools/CharacterView.cs`, `DebugPanel.cs`, `ContentKeys.cs`, `Scripts/Presentation/Units/Corpses.cs`, `Scripts/Presentation/Follow/Selection.cs`, tests `Tests/EditMode/DevTools/DebugPanelTests.cs`, `Tests/EditMode/Presentation/ReadOnlyPresentationTests.cs`, `UnitViewsTests.cs`, `docs/architecture/presentation.md`.

- [ ] **Look pickers hold the sent look** per character until the world shows it, as `SearchRadiusEdits` holds the slider. Test `AppearancePicker_RefreshBetweenPicks_SecondKeepsTheFirst`: pick hair, refresh the panel before the tick, pick a beard, tick: both are applied.
- [ ] **Unload** is disabled on a dead character's row, like Select. Test in `DebugPanelTests`.
- [ ] **`ContentKeys`**: one dictionary per content kind (items, classes, enemies, locations, appearance options), so equal keys of two kinds don't overwrite each other. Test: an appearance key equal to an item key shows both correctly.
- [ ] **`Corpses`**: drop the `UnitLayers` dependency (only enemies leave corpses since Death Task 5b) and the "no-op kept" sentence in `presentation.md`.
- [ ] **`Selection`**: key the cached failed search on a characters-only query (`Character` + `LocationId`), so enemy spawns and deaths don't reset it; fix the comment. Existing selection tests stay green.
- [ ] **`ReadOnlyPresentationTests`**: a case where a member dies (its body drawn) while the loop runs; the state hash is unchanged by the presentation.
- [ ] **`UnitViewsTests.CreateViews`** keeps and disposes the `Bodies` it gets.
- [ ] Run the EditMode suite, all green. Commit `fix: main review fixes, presentation and debug panel (Review fixes Task 4)`.
