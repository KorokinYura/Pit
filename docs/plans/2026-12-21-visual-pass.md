# Visual pass: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-21, PR #65). M1 is done (2026-12-22, PR #69); M2 and M3 are outlines, each detailed with Yura before it starts.

**Goal:** The field reads better and hits are felt: shadows under units, soft worn ground, health bars only where they say something, loot drawn as itself with names on Alt, hits that show on the one who is hit, and a map edge that looks like a place instead of a blue void.

**Architecture:** Presentation only: nothing in `Pit.Sim` changes, no rule, no saved game field. Every piece extends the class that draws its neighbor today (`UnitViewFactory`, `UnitViews`, `LootViews`, `GroundBlend`, `HitNumbers`' reading of the hit events) and polls `GameSettings` each frame as `HitNumbers` does. Sizes, colors, times and strengths are `PresentationConfig` fields.

**Tech Stack:** Unity 6.6, URP 2D, the Input System, TextMeshPro, VContainer 1.19, uGUI (the settings window), Unity Test Framework; art: Python 3 + Pillow in the cloud (`art/`, `docs/architecture/art-pipeline.md`, skill `pit-pixel-art`).

**Spec:** `docs/design/`: character-graphics.md (Planned: shadows, the helmet setting), interface-and-graphics.md (Planned: health bars and loot on the field; hit feedback), interface-settings-and-debug.md (Planned lines), world-and-locations.md (Planned: map edges). Mocks (project files, outside the repo): `/mnt/project-files/visual-discussion/` (`v1/field-bars-labels.png` M1, `v3/hit-styles.gif` and `v3/hit-kinds.gif` M2, `v2/map-sides.png` M3).

**Decisions (Yura, 2026-12-21, in the visual pass thread):**

1. Unit shadows and ragged worn ground as in the mock.
2. Health bars only over the wounded by default. Alt shows every bar and the names of the loot; it works held and as a toggle. A setting shows the bars always.
3. Loot lies on the ground as its own item icon.
4. A setting "don't show the helmet".
5. Hits need effects and a reaction of the one who is hit, in the second of the four drawn styles (medium: a white trail and flash, a recoil, blood and dust, a crit in gold). Yura is not sure about its screen shake.
6. The map edge must be solved for all four sides, for indoor maps and mountains too. A forest is not always right; no cliff drop. The approach of the second mock is fine for now: an edge kind per side, tall things only on the far sides, low ones on the near sides, then darkness.
7. The work runs in a second clone of the project, beside Plan 06.

**Out of this plan:** redrawing the characters so they look less flat (Yura: later); the cellar's look (a placeholder location); arrow and spell effects (they come with their skills in Plan 06, M5 and later; M2 only leaves them a place to plug in); weather and night; enhancement glow; key rebinding.

**Where it runs:** code tasks in the second clone `E:\MyProjects\Pit-visual` on Yura's PC, through a Remote Control session that only coordinates (`docs/process.md`); never in `E:\MyProjects\Pit`, where Plan 06 works. No editor stays open on the clone: every test run goes through the clone's own `tools/run-editmode-tests.ps1` (`-Filter` for a task's tests), which needs only the clone's editor closed. A `unity` command, if one is needed, always gets `--project-path E:\MyProjects\Pit-visual`; without it the command can reach Yura's editor. `tools/format.ps1` needs `Pit.slnx`, which is not in git: generate it in the clone before Task 1. Art is drawn in the cloud and imported by the PC session (the art flow). A performance test runs only while the other project's Unity is idle, since both share the machine.

**Milestones (one branch and PR to `main` each):**

| Milestone | Branch | What Yura sees |
|---|---|---|
| M1: a readable field | `visual-pass-m1-field` | Shadows, soft worn ground, bars over the wounded, Alt, loot icons and names, the helmet setting |
| M2: hits | `visual-pass-m2-hits` | A hit is seen on the attacker and on the one who is hit, in the medium style; a crit, a hit on a hero and a heal each look different |
| M3: map edges | `visual-pass-m3-edges` | No blue anywhere; the field and the village end in forest, and the edge kinds for shore, mountains and indoor maps exist for later locations |

## Global Constraints

- `CLAUDE.md` and the guidelines hold; above all rule 8: presentation reads the world and never writes components. A drawn recoil, shake or stop never moves a body or the simulation's clock.
- Every size, color, duration and strength is a `PresentationConfig` field, never a literal.
- A steady frame allocates nothing; views are pooled; a renderer's value is written only when it changes.
- The frame ceilings of `docs/architecture/measurements.md` stay as they are: each milestone runs the rendered tests (`WallDenseFieldTests`, `BigFieldTests`) and writes the numbers there. A ceiling that would have to rise is Yura's decision.
- `settings.json` from before a milestone loads with the new settings at their defaults; enum values are only appended.
- `main` is merged into the milestone branch before its PR, since Plan 06 moves at the same time.
- Each milestone's PR carries the screenshot tour's pictures; the tour gets a frame for what the milestone adds.

## Review Focus

1. **Alt together with another key** (Alt+Enter switches the window mode, Alt+Tab leaves the game): the toggle must not flip, and Alt must not stay "held" after the focus is lost. → Task 3.
2. **A pooled view taken again** by another unit or item: no bar, shadow, icon or name left from the one before. → Tasks 1, 3 and 4.
3. **Much loot in one spot** (a boss, a long fight): the names don't cover each other into an unreadable heap. → Task 4.
4. **The helmet setting changed while characters are drawn:** units, lying bodies, village walkers and the inventory's drawing all follow at once, not at the next change of gear. → Task 5.
5. **Typing in a text field with Alt pressed** (AltGr letters on a Polish keyboard): nothing flips. → Task 3.

---

## M1: a readable field (detailed)

**Art (cloud, branch `visual-pass-m1-field-art`, before Tasks 1 to 3):** `unit_shadow.png` (one soft ellipse in the ground art's pixels, 2:1), `worn_grass_blend_00..15.png` (the 16 blend sprites, made with `field_art.py`'s `dual_set` like dirt's, in the mock's ragged look), `health_bar_frame.png` and `health_bar_fill.png` (the mock's thin framed bar), and their manifest (`visual_pass_m1.manifest.json`; the sprites' sizes and pivots). The worn ground lets the grass show through, so a wide patch reads as trampled, not dug.

### Task 1: shadows under units

**Reviewers:** architecture, design, performance
**Read:** design character-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, views-and-maps, testing, performance-tests

**Files:** modify `Presentation/Units/UnitViewFactory.cs`, `UnitView.cs`, `UnitViews.cs`, `Corpses.cs`, `Bodies.cs`, `PresentationConfig.cs`; test `Tests/EditMode/Presentation/UnitViewsTests.cs`, `BodiesTests.cs`.

**Interfaces:** produces `UnitView.Shadow` (`SpriteRenderer`, a child of the root at the feet, not of `Layers`, so it never mirrors) and the config fields `ShadowSprite` and `ShadowOrder` (ground layer: above the blends, the paths and the loot) and each look's own `BodyLook.ShadowWidth`, as wide as the drawn body in the mock.

- [ ] **Step 1: failing tests:** `UnitViewsTests.Unit_HasShadow_AtFeet_OnGroundLayer`, `Shadow_WidthFollowsLook` (the rat king's is wider than the rat's), `PooledView_ShadowSizedForNewLook`; `BodiesTests.LyingBody_HasNoShadow` and the same for a corpse (the shadow goes when the die clip starts).
- [ ] **Step 2:** Implement; the width is written in `UnitViewFactory.Apply`, where the bar is placed. Village walkers get it through the same factory.
- [ ] **Step 3:** The `Presentation` EditMode tests are green; `tools/format.ps1` run; the script prints no warning; design doc: Planned becomes built. Commit `feat: shadows under units`.

### Task 2: worn ground blends into the grass

**Reviewers:** design, performance
**Read:** design character-graphics.md (the field art), world-and-locations.md; architecture maps.md; guidelines views-and-maps, testing

**Files:** `Art/Placeholders/` (the 16 sprites), `Tiles/worn_grass_tile.asset`; test `Tests/EditMode/Content/LocationMapsTests.cs`.

- [ ] **Step 1: failing test:** `LocationMapsTests.BlendingGroundTiles_HaveTheirBlends` gets the row `("worn_grass_tile", "worn_grass", "grass_a_tile", 5)`: over dry grass (0), under dark grass (10), dirt and roads.
- [ ] **Step 2:** Import the sprites as dirt's are imported and set the tile. The order fields' tooltip rule still holds: `PathOrder` and `LootOrder` stay above one more blend tilemap.
- [ ] **Step 3:** Look at the tour's field frames: lone worn cells must read as small scuffs, not as dots in rows. If they still do, say so in the report with the picture; repainting the map is Yura's call. Tests green, docs (`maps.md`, character-graphics.md), commit `feat: worn ground blends into the grass`.

### Task 3: health bars over the wounded, and Alt

**Reviewers:** architecture, design, ui, performance
**Read:** design interface-and-graphics.md, interface-settings-and-debug.md; architecture presentation-input-and-settings.md, presentation-units-and-world.md; guidelines presentation-rules, saving, testing

**Files:** create `Presentation/Settings/HealthBarDisplay.cs`, `Presentation/Input/FieldDetails.cs`; modify `GameSettings.cs`, `App/SettingsStore.cs`, `UI/Settings/SettingsCatalog.cs`, `PitControls.inputactions` (World map, `Details`: left Alt), `UnitViews.cs`, `UnitViewFactory.cs`, `PresentationConfig.cs`, `PresentationLoop.cs`, `PresentationInstaller.cs`; tests beside theirs, plus `FieldDetailsTests`.

**Interfaces:**
- `enum HealthBarDisplay { Wounded = 0, Always = 1, KeyOnly = 2 }`, `GameSettings.HealthBars` (default `Wounded`). The settings line: Display, section "Field", a choice "Health bars" with the buttons "Wounded", "Always", "On Alt".
- `FieldDetails.IsShown` (`bool`), updated once per frame by `FieldDetails.Sync(float realTime)` in `PresentationLoop` before the units. Shown while Alt is held; a tap (released within `DetailsTapSeconds`, no other key or mouse button pressed meanwhile) flips the toggle. The toggle is off at each start and not saved.
- `UnitView.HealthBar` is active when `FieldDetails.IsShown`, or `Always`, or `Wounded` and the health fraction is below 1.

- [ ] **Step 1: failing tests:** `FieldDetailsTests`: `Held_Shows_ReleasedLate_Hides`, `Tap_TogglesOn_SecondTapOff`, `AltEnter_DoesNotToggle`, `FocusLost_WhileHeld_HidesAndDoesNotToggle`, `WhileTyping_Ignored`, `RightAlt_Ignored`; `UnitViewsTests`: `FullHealth_NoBar_WoundedHasOne`, `HealedToFull_BarGoes`, `DetailsShown_EveryBar`, `KeyOnly_WoundedHasNoBar`, `PooledView_NoBarLeftOver`; `GameSettingsTests` and the store's tests: an old file gives `Wounded`, an unknown value gives the default; `ControlsBindingTests` pins left Alt.
- [ ] **Step 2:** Implement, with the new framed bar: red, about half as wide as today's, for enemies and characters alike (the mock).
- [ ] **Step 3:** Tests green; docs; commit `feat: health bars over the wounded, all of them on Alt`.

### Task 4: loot as its own icon, names on Alt

**Reviewers:** architecture, design, performance
**Read:** design interface-and-graphics.md, items-and-enhancement.md; architecture presentation-units-and-world.md; guidelines presentation-rules, testing, performance-tests

**Files:** modify `Presentation/Loot/LootViews.cs`, `LootViewFactory.cs`, `LootView.cs`, `PresentationConfig.cs`, `PresentationLoop.cs`, `PresentationInstaller.cs`; create `Presentation/Loot/LootLabels.cs`; test `LootViewsTests.cs`, `LootLabelsTests.cs`.

**Interfaces:** `LootViews` draws `ContentAssetIndex.ItemIcon(itemId)` untinted, or `LootSprite` for an item without an icon, each scaled to `LootSize` from its own bounds whenever a view takes it (`LootSize` becomes 0.25 of a tile, the mock's size: an icon's 32 art pixels are then as fine as the units'). `LootLabels.Sync()` runs after `LootViews.Sync()`: while `FieldDetails.IsShown`, one pooled label per ground item on screen, its display name (and "x3" for a stack) in the rarity's color on a dark plate, on the overlay layer over the health bars and under the damage numbers. A partial pickup changes `GroundItem.Count` with no structural change, so the labels read the counts while they are shown instead of relying on `LootViews`' order version.

- [ ] **Step 1: failing tests:** `LootViewsTests`: `Item_ShowsItsOwnIcon`, `ItemWithoutIcon_ShowsPlaceholder`, `PooledView_TakesNewIcon`; `LootLabelsTests`: `Hidden_WithoutDetails`, `Shown_NameAndCount`, `LabelsOverlapping_StackUpward`, `MoreThanMax_NearestToScreenCenterShown` (`LootLabelMax`), `PickedUp_LabelGoes`, `PartlyPickedUp_CountFollows`, `SteadyFrame_NoAllocation`.
- [ ] **Step 2:** Implement; labels are laid out again only when the loot, a count, the camera or the switch changed.
- [ ] **Step 3:** Tests green; docs; commit `feat: loot drawn as its item, names on Alt`.

### Task 5: a setting that hides helmets

**Reviewers:** architecture, design, ui, performance
**Read:** design character-graphics.md, interface-settings-and-debug.md; architecture presentation-units-and-world.md, presentation-character-windows.md; guidelines presentation-rules, testing

**Files:** modify `GameSettings.cs`, `App/SettingsStore.cs`, `SettingsCatalog.cs`, `Presentation/Units/UnitLayers.cs`, `UnitViews.cs`, `Bodies.cs`, `Presentation/Village/HubWalkers.cs`, `UI/Common/PortraitLook.cs`; tests beside theirs.

**Interfaces:** `GameSettings.ShowHelmets` (default true). The settings line: Display, section "Characters", a switch "Helmets", tooltip "Helmets and hoods drawn on your characters. Off shows their hair; the helmet still protects." One place decides what is drawn: `UnitLayers.Choose` for a character skips the helmet slot, so its hair shows. A flipped setting fires none of today's restyle triggers, so each drawer's own check takes it in: `UnitViews` (new view or changed chunk), `Bodies` (walks only on a new tick or location), `HubWalkers` (compares each walker's items and look) and `PortraitLook.IsOther`. Villagers and enemies keep theirs.

- [ ] **Step 1: failing tests:** `UnitLayersTests.HelmetsOff_HairShown_HelmetNot`, `HelmetsOff_VillagerKeepsHeadwear`; `UnitViewsTests`, `BodiesTests`, the walkers' and the portrait's tests: `HelmetsSwitched_RedrawnNextFrame`, for the bodies also with no new tick (the game paused); the settings tests as in Task 3.
- [ ] **Step 2:** Implement. The equipment slot in the inventory still shows the helmet's icon.
- [ ] **Step 3:** Tests green; docs; commit `feat: a setting that hides helmets`.

**Milestone end:** the rendered performance tests and the tour (with a frame with Alt on), the whole-PR review, `main` merged in, the PR with the pictures, Yura's go.

## M2: hits (outline)

The style is number 2 of `v3/hit-styles.gif` (Yura, 2026-12-21); the kinds of hits are in `v3/hit-kinds.gif`.

- What is built: a weapon trail on the attacker's hit frame; a white flash of the one who is hit, a small drawn recoil away from the hit, blood and dust at the impact; a crit's flash and burst in gold and bigger (the numbers keep their colors); a hero being hit that is seen at a glance; a heal. Each reads the `HitEvent` and `HealEvent` that `HitNumbers` reads today; the events are read once and shared.
- The screen shake on a crit is a switch in the settings, off by default (**[builder]**, since Yura is not sure about it): he tries it in play and decides whether it stays. Where the switch stands is decided when M2 is detailed: Display has about one line of room left, so a section of its own there would make it scroll, and `docs/design/interface-settings-and-debug.md` says that none of the first categories does.
- Effects are pooled sprites with frames, not one particle system per hit, so 50 units fighting at once stay under the ceilings; a cap on how many play.
- Every strength is a config field, so it can be tuned after Yura has played with it.
- Arrows and spells: only the place where a skill names its hit effect; their art comes with Plan 06 M5 and later.
- **To ask before it starts:** whether heroes recoil too, whether a killing blow gets its own look, whether blood needs a switch, what the beasts' bites leave instead of a weapon's trail (**[builder]** proposal: no trail, only the impact).

## M3: map edges (outline)

- The camera's background becomes the darkness color the edges fade into.
- A location's asset names an **edge kind for each of its four sides** (forest, shore, mountains or wall). Beyond the map's cells the presentation draws the kind's ground and scenery, chosen by a fixed seed so it is the same every time, wide enough that the camera at its farthest zoom on an edge cell sees no end but the darkness. The bake never sees it: no cell, path or rule changes.
- Far sides may be tall; near sides get only low growth, low rocks or a cut wall, so nothing hides a unit.
- First used: the field and the village with forest edges; the cellar, a placeholder location, gets the wall kind as soon as it exists. Shore, mountains and wall get their art and a test map each; real locations use them in Plan 09.
- **To ask before it starts:** whether the field's own border of trees on the near sides (two cells deep, it hides units now) is thinned; how mountains look (their mock was rough); how far the camera may look past the edge.
