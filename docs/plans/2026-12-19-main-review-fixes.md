# Main review fixes (after Plan 05 "UI and hub"): implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md` and `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** done and merged (PR #55, 2026-12-19, merge a67a97f), from branch `main-review-fixes-2026-12-19`: Task 1 (4d02e5c, e47fa0e), Task 2 (4de2d1b), Task 3 (46f0c43), Task 4 (4a5852e) and the milestone review fixes (9eacc41). Yura approved the six proposed p99 ceilings (2026-12-19), set in the PR (`measurements.md`, the group panel's heading). Approved scope: Yura, 2026-12-19 ("Делай всё кроме игрового баланса и наполнения": every fix below; no balance or content work).

**Goal:** fix what the whole-`main` review of 2026-12-19 (main at 10fe870) found: the every-window frame budget, a roster read that walks every frame, open questions missing from the design README, and small sim, managed, UI, test and docs drift.

**Architecture:** no new mechanics and no rule changes. Presentation reads skip tickless frames; the windows layer is measured with Pixel Perfect overridden off; sim systems index read-write lookups only after their checks pass; tests give back what they change; docs catch up.

**Tech Stack:** Unity 6000.6.11f1, Entities 6.6.0, Burst 2.0.0, Collections 6.6.0, Unity Physics 6.6.0, uGUI 2.6.0 (builtin), TextMeshPro, Unity Test Framework, VContainer 1.19.0.

**Spec:** `docs/design/` and the review report `reviews/2026-12-19-main-review.md` in the project files. Yura's answers of 2026-12-19: do every fix except game balance and content ("сейчас очень мало контента и нет смысла его продумывать"), so `great_axe`'s source, coal and iron ore and Dual wield's needs wait for more content; the review's recommended answers stand: crafting only at the forge, the dismantle list as one all-or-nothing deal, village props never fade, Shift+click to the stash from outside the hub sends nothing.

**Milestone:** one milestone, "review fixes", Tasks 1–4, one branch and one PR. Task 1 runs in the cloud; Tasks 2–4 on Yura's PC through Remote Control (editor not free: no Play Mode in it). Yura's "делай всё" covers all four tasks: no go between tasks, one report at the end, progress with completion times on the thread checklist.

## Global Constraints

- English only in every file; numbers stay in content assets and the config; a design doc names the field, not the value (`CLAUDE.md` rule 13).
- No gameplay rule changes and no content or balance changes. Every existing test stays green unchanged; any edited test is listed with the reason in the task report.
- Determinism stays: same inputs, same results; order by content, never by entity index. `SimStateHasher` results unchanged.
- Rule 8 stays: presentation, UI and debug tools only read the world.
- A new pattern or exception updates the guidelines file that holds the rule (rule 12); new measurements go to `docs/architecture/measurements.md`.
- PlayMode and performance tests run only through `tools/run-editmode-tests.ps1` with the editor closed; never Play Mode in Yura's editor. No balance report.

## Review Focus

1. A save loaded on the same tick number the roster last showed: the roster, group panel and bottom bar show the loaded state on the next frame, not the old one.
2. A refused item move, unload or learn: the stash and bag windows do not re-read (the source's `InventorySlot` change version is unchanged), and an accepted one still re-reads.
3. A quest whose progress changes only through a stash item arriving (BringItems), only through a level-up, or only through a kill: progress still updates on that tick after the early-out.
4. The windows layer with Pixel Perfect off: a window dragged to any position still lands on whole pixels and its text stays crisp.
5. A PlayMode run where `VillageTests` runs before the field tests: the field tests see the same roster, gold and stash as when run alone (or the exception is documented and harmless).

---

### Task 1: Docs pass

**Reviewers:** design

**Read:** design `README.md`, `items-and-enhancement.md`, `interface-and-graphics.md`, `world-and-locations.md`, `new-game-and-tutorial.md`, `skills.md`; guidelines `presentation-rules.md`, `tick.md`; `docs/process.md`.

**Files:** `docs/design/README.md`, `docs/design/items-and-enhancement.md`, `docs/design/interface-and-graphics.md`, `docs/design/world-and-locations.md`, `docs/design/new-game-and-tutorial.md`, `docs/design/skills.md`, `README.md`, `CLAUDE.md`, `docs/process.md`, `docs/plans/roadmap.md`, `docs/plans/2026-12-09-05-ui-and-hub.md`, `docs/architecture/guidelines/presentation-rules.md`.

- [ ] **Yura's answers tagged:** crafting only at the forge (`items-and-enhancement.md` ~74), the dismantle list as one all-or-nothing deal (`items-and-enhancement.md` ~66, `interface-and-graphics.md` ~143), village props never fade (`world-and-locations.md` ~66), Shift+click to the stash from outside the hub sends nothing (`interface-and-graphics.md` ~177): drop "for Yura to confirm"/**[builder]** and tag **[Yura, 2026-12-19]**.
- [ ] **Design README section 6 "Open questions":** add what is still open from Plan 05: the stash window's own sort order (`interface-and-graphics.md` ~108), the windows' p99 ceilings (pending Task 2's measurement), and, deferred by Yura until there is more content (2026-12-19), a source for `great_axe`, coal and iron ore, and Dual wield's level, gold and book needs (`skills.md` ~8).
- [ ] **Statuses:** Plan 05's Status line names every milestone's PR (incl. #45, #49–#53 and #51 M5b2) and is cut to the current state (history stays in the milestones' rows); its open list points to design README section 6. `roadmap.md` line ~20: the same PR numbers; add the row for this plan ("in progress").
- [ ] **Copied numbers:** `README.md` ~81 "five each" → names `AppearanceAsset.MaleHairstyles`/`FemaleHairstyles` only; `interface-and-graphics.md` ~187 "the last 8" → `DevToolsConfig.RejectionCount`; `roadmap.md` ~85 drop the line counts of `SaveLoader` and `CharacterDecisionSystem` ("large; split later").
- [ ] **Stale roadmap debt:** remove "a living unit defined three times" (~87, done as `LivingUnits`) and the quit-save end-to-end test (~89, done); the trophy bullet under "Later" says the trophy kind is built (Plan 05 M4d). Add "Tech debt from the 2026-12-19 main review": items this plan leaves (Task 4's set-aside list) and the content gaps above.
- [ ] **`new-game-and-tutorial.md` line 3:** one consistent sentence: every build starts with no character; the debug window's Quick start (editor and development builds) hires one.
- [ ] **Root `README.md`:** line ~55 the PlayMode run is "the PlayMode tests (the slice smoke test, the UI smoke test, the field, village and group panel performance tests)"; line ~15 mentions the autosave timer (`SaveSettings` interval) besides the save when play ends. `CLAUDE.md` rule 10: "PlayMode has the smoke tests and the rendered performance tests".
- [ ] **Plan status location:** `docs/process.md` "Plan status" also names the design README "State on" paragraph, as Plan 05 does.
- [ ] **`presentation-rules.md` frame order (~18):** add `ScreenMode.Sync` first and `PathLines.Sync` between `Selection.Sync` and `RosterReader.Read`, matching `PresentationLoop.cs`.
- [ ] Verify: `grep -rn "for Yura to confirm" docs/design` lists only what section 6 names; `grep -n "five each\|the last 8" README.md docs/design` finds nothing. Commit `docs: main review fixes, docs pass (Review fixes Task 1)`.

### Task 2: Presentation performance

**Reviewers:** performance, ui, architecture

**Read:** design `interface-and-graphics.md`; guidelines `presentation-rules.md`, `tick.md`, `performance-tests.md`, `testing.md`; `docs/architecture/presentation.md`, `measurements.md`.

**Files:** `Assets/_Pit/Scripts/Presentation/Roster/RosterReader.cs`, `Assets/_Pit/Scripts/UI/BottomBar/BottomBarReader.cs`, `Assets/_Pit/Scripts/UI/Windowing/WindowStack.cs`, the portrait canvases in `Assets/_Pit/Presentation/UI/{InventoryWindow,SkillsWindow,StatsWindow,GroupsWindow,EnhancementWindow}.prefab`, tests `Tests/EditMode/Presentation/RosterReaderTests.cs`, `Tests/EditMode/UI/BottomBarReaderTests.cs` (or the existing bottom bar tests), `Tests/EditMode/UI/WindowStackTests.cs`, `Tests/EditMode/UI/UiPrefabTests.cs`, `Tests/PlayMode/VillageTests.cs`, `docs/architecture/measurements.md`, `presentation.md`, `guidelines/presentation-rules.md`.

- [ ] **Tests first (EditMode, test world):** `RosterReader_NoNewTick_SkipsWalk` (a world change made between two reads without a tick, e.g. gold written directly by the test, is not shown until the next tick; the snapshot instance is unchanged); `RosterReader_NewTick_Reads`; `RosterReader_AfterLoad_SameTickNumber_Reads` (a load that leaves `SimClock.Tick` equal to the last seen value still re-reads); the same three for `BottomBarReader`. Run red.
- [ ] **`RosterReader.Read` and `BottomBarReader.Read`:** walk only on `TickClock.IsNewTick`, on the first read, and after a load. Use the existing load signal the save session exposes to presentation if there is one; otherwise add one read-only signal (e.g. a load counter on the save session, injected) and name it in `presentation-rules.md`. Keep `FindTargeted` on the new tick. Green.
- [ ] **Pixel Perfect measurement:** first run `GroupPanelFieldTests` twice at both sizes on today's code (baseline, same machine state). Then set the "Windows" layer canvas (`WindowStack.CreateLayer`) to `overridePixelPerfect = true`, `pixelPerfect = false`, and the same on the M1–M3 windows' portrait canvases (as the stash, shop and forge already do); `WindowDrag` and `WindowStack` placement keep windows on whole units. Run twice more. Keep the change only if the every-window average and `UpdateBatches` drop; otherwise revert it. Either way record both in `measurements.md` and the outcome in `presentation.md` ("One canvas" paragraph). If kept: a `WindowStackTests` assert that the layer overrides Pixel Perfect off, and a `UiPrefabTests` assert that every window prefab's nested canvases override it off.
- [ ] **Window ceilings:** from the runs above, propose `WindowsTickFrameP99CeilingMs` and `SettingsTickFrameP99CeilingMs` (1.5 × the highest p99, rounded up) for Yura's OK in the report; do not change them without it.
- [ ] **Village windows timed set:** `VillageTests` gets one set with the Tavern, Quests, Shop (Buy, then Buyback) and Settings windows opened over the fighting field, asserting `FrameCeilingMs` and the existing `WindowsTickFrameP99CeilingMs`.
- [ ] **Fresh numbers:** one `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Performance` run and one full PlayMode run at the task's head, recorded in `measurements.md`.
- [ ] Run the EditMode suite (open editor, `unity-pipeline`) and the PlayMode suite (script, editor closed), all green. Commit `perf: main review fixes, presentation (Review fixes Task 2)`.

### Task 3: Simulation minors

**Reviewers:** architecture, performance

**Read:** design `items-and-enhancement.md`, `quests.md`; guidelines `systems.md`, `requests.md`, `items.md`, `testing.md`.

**Files:** `Assets/_Pit/Scripts/Sim/Items/ItemCommandSystem.cs`, `Items/UnloadInventorySystem.cs`, `Skills/LearnSkillSystem.cs`, `Loot/LootPickupSystem.cs`, `Crafting/CraftItemSystem.cs`, `Items/EnhanceItemSystem.cs`, `Quests/TurnInQuestSystem.cs`, `Quests/AbandonQuestSystem.cs`, `Quests/QuestProgressSystem.cs`, tests under `Tests/EditMode/Items`, `Skills`, `Loot`, `Crafting`, `Quests`, `docs/architecture/guidelines/requests.md`.

- [ ] **Tests first:** `Move_Refused_SourceVersionUnchanged` (a move refused as TooFar/NotHere/bad count leaves the source container chunk's `InventorySlot` change version unchanged; an accepted one moves it), `Unload_NothingToUnload_StashVersionUnchanged`, `Unload_StashFull_StashVersionUnchanged`, `Learn_BookMissing_StashVersionUnchanged`, `Pickup_NothingInRange_InventoryVersionUnchanged`. Read versions with `ArchetypeChunk.GetChangeVersion` against the version before the tick. Run red.
- [ ] **Read-only checks first:** in `ItemCommandSystem`, `UnloadInventorySystem`, `LearnSkillSystem`, every refusal check reads through read-only lookups; the read-write lookup is indexed only once the request will be applied (as `SellItemSystem` and `DismantleItemSystem` do). `LootPickupSystem` builds its `InventoryEditor` only once an item is within `pickupRadius`. Green; every existing test unchanged.
- [ ] **Event archetypes:** `CraftItemSystem` and `EnhanceItemSystem` create their event entities from an archetype cached in `OnCreate` (one structural change per event, as `DismantleItemSystem` does). Existing event tests green.
- [ ] **Quest lookups:** `TurnInQuestSystem` (~150, ~163) and `AbandonQuestSystem` (~59) use `QuestTakeRule.IsTaken`/`IsCompleted` and one index lookup; no copied loops.
- [ ] **`QuestProgressSystem` early-out:** tests `Progress_StashItemArrives_Updates`, `Progress_LevelUp_Updates`, `Progress_Kill_Updates`, `Progress_NewQuestTaken_Updates` (each the only change on its tick) stay or become green; then return before the full pass when there are no deaths this tick and the change versions of the stash's `InventorySlot`, `Character` and `ActiveQuest` did not move since the last pass (store the last seen version in the system's state; a load counts as a change). Green.
- [ ] **Guidelines `requests.md`:** the "index read-write only after the checks" rule lists `LootPickupSystem` and the quest progress early-out as examples; the M5d tech-debt line about per-event structural changes drops `CraftItemSystem`/`EnhanceItemSystem` if fixed.
- [ ] Run the EditMode suite (open editor, `unity-pipeline`) and the stress test (script), all green, `SimStateHasher` results unchanged. Commit `fix: main review fixes, simulation (Review fixes Task 3)`.

### Task 4: Managed code, UI and test hygiene

**Reviewers:** architecture, ui

**Read:** design `interface-and-graphics.md`, `economy.md`; guidelines `presentation-rules.md`, `tick.md`, `testing.md`, `structure.md`.

**Files:** `Assets/_Pit/Tests/EditMode/App/SaveQuitTests.cs`, `Tests/PlayMode/VillageTests.cs`, `Scripts/Presentation/Follow/Selection.cs`, `Scripts/Presentation/Roster/HandOverReach.cs`, `Scripts/Presentation/Roster/CharacterHealth.cs` (or a new `CharacterPlace.cs` beside it), `Scripts/Authoring/ContentAssetConverter.cs`, `Scripts/Presentation/Units/UnitLayers.cs`, `Scripts/UI/Common/ConfirmDialog.cs`, `Scripts/UI/BottomBar/BottomBarView.cs`, `Scripts/UI/GroupPanel/GroupPanelController.cs`, `Scripts/UI/Groups/GroupsWindowController.cs`, `Scripts/UI/Windowing/WindowStack.cs`, `Scripts/UI/Shop/BuyPage.cs`, `Scripts/UI/Shop/SellPage.cs`, `Scripts/UI/Tavern/TavernView.cs`, matching tests, `docs/architecture/guidelines/tick.md`, `testing.md`.

- [ ] **`SaveQuitTests`:** a `[UnityTearDown]` that leaves Play Mode (`yield return new ExitPlayMode()`) when `Application.isPlaying`; the tests' own `ExitPlayMode` steps stay.
- [ ] **`VillageTests` tear-down:** gives back the gold, stash and roster it changed through the existing command senders (dev senders included) where one exists; whatever no sender can undo (e.g. hired characters) becomes a documented exception in `guidelines/testing.md`, with why no later fixture depends on it (the field tests pick their own hero, not the roster size). Remove the line ~541 comment's caveat once true.
- [ ] **One live "in the hub" and "fallen" read:** `CharacterPlace.IsInHub(Entity character)` in `Pit.Presentation` (injected), with `Selection`'s answer for a group entity that no longer exists (not in the hub); `Selection` and `HandOverReach` use it and `CharacterHealth.IsFallen` instead of their own copies. Tests: `IsInHub_PoolCharacter_True`, `IsInHub_GroupInLocation_False`, `IsInHub_DestroyedGroup_False`. `tick.md` names the shared reads beside `LivingUnits`.
- [ ] **Drawn slots agree:** a test `DrawnSlots_AuthoringMatchesPresentation` asserts for every `EquipmentSlotKind` that `ContentAssetConverter`'s drawn-slot answer equals `UnitLayers`' (make the two methods `internal` and visible to the tests assembly if needed; no new runtime dependency between Authoring and Presentation).
- [ ] **UI minors:** `ConfirmDialog.Center` writes `anchoredPosition` only when it changed (as `MessageDialog`); `BottomBarView.PlaceLines` places the two lines without allocating an array; `GroupPanelController` opens a group through a small interface `IOpensOnGroup { void OpenGroup(Entity group); }` on the groups window's controller instead of a cast (beside `IOpensOnTab`); `WindowStack` drops `_positions` entries of a character whose window closed because the character no longer exists; `BuyPage`/`SellPage` sum each listed line at the current snapshot price (`Goods` / `TryGetPrice`) so the total always equals the charge; `TavernView.DrawClass(null)` writes its texts once, not every frame. Each with a test where it has behaviour: `Total_AfterPriceChange_UsesCurrentPrice`, `GroupGear_OpensGroupThroughInterface`, `Positions_CharacterGone_EntryDropped`, `DrawClass_NullTwice_WritesOnce`; the allocation and write guards are covered by the existing no-allocation tests.
- [ ] **Set aside (into the roadmap's 2026-12-19 tech-debt list by Task 1):** the groups window's direct `GroupMember` reads at drop time (deliberate "still true now" checks), the enhancement window's scroll row pool (views reused, list short).
- [ ] Run the EditMode suite (open editor, `unity-pipeline`) and the PlayMode suite (script, editor closed), all green. Commit `fix: main review fixes, managed code and UI (Review fixes Task 4)`.
