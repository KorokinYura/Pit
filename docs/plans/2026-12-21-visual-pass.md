# Visual pass: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-21, PR #65). M1 is done (2026-12-22, PR #69); M2 is detailed with Yura (2026-12-22) and in progress; M3 is an outline, detailed with Yura before it starts.

**Goal:** The field reads better and hits are felt: shadows under units, soft worn ground, health bars only where they say something, loot drawn as itself with names on Alt, hits that show on the one who is hit, and a map edge that looks like a place instead of a blue void.

**Architecture:** Presentation only: no rule and no saved game field changes; `Pit.Sim` gets one field on its hit event (M2 Task 1). Every piece extends the class that draws its neighbor today (`UnitViewFactory`, `UnitViews`, `LootViews`, `GroundBlend`, `HitNumbers`' reading of the hit events) and polls `GameSettings` each frame as `HitNumbers` does. Sizes, colors, times and strengths are `PresentationConfig` fields.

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

## M2: hits (detailed)

The style is number 2 of `v3/hit-styles.gif` (Yura, 2026-12-21); the kinds of hits are in `v3/hit-kinds.gif`; the drawn frames in a scene: `/mnt/project-files/visual-discussion/m2-hits/hits-frames.gif`.

**Decisions (Yura, 2026-12-22):** heroes don't recoil; a killing blow looks like any other; no switch for the blood; a beast's bite leaves only the impact, no trail.

**What it looks like [builder unless marked]:**

- A hit is seen at its swing's impact, in the tick its number appears: the trail of the attacker's weapon, a star where it lands, blood and dust, the flash and the recoil all start together.
- One who is hit flashes: an enemy white, a character red, so a hero in trouble is seen at a glance. An enemy also slides a few pixels away from the attacker and back; a character stays **[Yura]**. The feet the game knows never move: the picking, the bar, the number and the shadow stay where they are.
- A crit's trail and star are gold and bigger, its blood is more, its recoil a little longer.
- An enemy that dies of the hit flashes, falls and bleeds as usual, without the recoil (it is already falling).
- Damage over time makes no flash, blood or recoil. A poison tick comes with a small cloud of sour gas around the one it hurts **[Yura, 2026-12-22]**; each effect names its own cloud, so a later bleeding or burning gets another.
- Of several events on one unit in one tick a hit wins over a heal and a crit over a plain hit; a heal never cuts a recoil short.
- A heal (a skill's or a potion's, on each unit healed) shows a green ring and rising crosses at the feet and a short green flash; regeneration and restored mana show nothing new.
- The trail belongs to the weapon's look: a one-handed blade, a two-handed one (wider), or none (bare hands, beasts, bows). A character swings its main hand's, else its off hand's; one trail per swing, with two weapons too, gold if any of its hits crit.
- The shake moves only the drawn picture by a pixel or two for a fraction of a second, when one of the player's characters lands a crit in the watched location.

**Art (cloud, branch `visual-pass-m2-hits-art`, before Task 3):** `Art/Hits/` by `art/field/hit_effects.py`: `trail`, `trail_crit`, `trail_wide`, `trail_wide_crit`, `impact`, `impact_crit`, `blood_0`, `blood_1`, `blood_crit`, `dust`, `heal`, `poison`, with `hits.manifest.json` (64 pixels per unit, 20 frames per second, a pivot per sheet).

**Beside Plan 06 M5:** its branch changes `EffectTickSystem`, `ApplyDamageSystem` and `PresentationLoop` too; whoever merges second resolves it. An arrow's hit comes as an ordinary `HitEvent`, so it gets the flash, the recoil, the star and the blood with no work of its own; a bow's trail is `None`. `short_bow` and `rune_bow` are two-handed, so with them `LooksTests.ShippedGear_WeaponsNameTheirTrail`, which expects `Wide` of every two-handed weapon, needs a case for a bow (`None`); a bow never gets `Wide`. The merge keeps M2's two effect sections (`presentation-units-and-world.md`: hit reactions, hit effects) and settles the frame order, in `PresentationLoop` and in `guidelines/presentation-rules.md`.

### Task 1: the hit events read once, damage over time marked

**Reviewers:** architecture, design, performance
**Read:** design combat.md, interface-and-graphics.md; architecture presentation-units-and-world.md; guidelines systems, requests, presentation-rules, testing

**Files:** modify `Sim/Combat/CombatComponents.cs`, `Sim/Combat/ApplyDamageSystem.cs`, `Sim/Effects/EffectTickSystem.cs`, `Presentation/Hits/HitNumbers.cs`, `PresentationLoop.cs`, `PresentationInstaller.cs`; create `Presentation/Hits/CombatEvents.cs`; test `Combat/HitEventTests.cs`, `Presentation/HitNumbersTests.cs`, new `Presentation/CombatEventsTests.cs`.

**Interfaces:** the plan's one change in `Pit.Sim`, no rule: `ContentId EffectId` on `DamageRequest` (set by `EffectTickSystem`, none for a blow) and copied to `HitEvent`, whose `IsOverTime` asks whether there is one; `ApplyDamageSystem`'s `HealthChange` carries it and compares it last, so a blow and a poison tick alike in everything else keep a fixed order. `CombatEvents.Sync()` runs after `TickClock.Observe`; `IReadOnlyList<HitEvent> Hits`, `IReadOnlyList<HealEvent> Heals`, `IReadOnlyList<ManaEvent> Restores` hold the newest tick's events of the watched location, and are empty on a frame without a new tick and in the hub view (on the frame the watched location changed they are the new location's, as the numbers show today). Lists reused, no allocation; an empty query costs one check. `HitNumbers` takes `CombatEvents` instead of its three queries and shows what it showed.

- [ ] **Step 1: failing tests:** `HitEventTests.PoisonTick_HitIsOverTime`, `Swing_HitIsNotOverTime`, `EqualBlowAndPoison_FixedOrder`; `CombatEventsTests`: `NewTick_EventsOfWatchedLocation`, `SameTickNextFrame_Empty`, `OtherLocation_LeftOut`, `HubView_Empty`, `NoEvents_NoAllocation`. The `HitNumbers` tests stay green unchanged but for their setup.
- [ ] **Step 2:** Implement.
- [ ] **Step 3:** Tests green, format, docs; commit `refactor: hit events read once for the presentation`.

### Task 2: the one who is hit flashes and recoils

**Reviewers:** architecture, design, performance
**Read:** design interface-and-graphics.md (hit feedback), character-graphics.md; architecture presentation-units-and-world.md; guidelines presentation-rules, testing, performance-tests

**Files:** create `Presentation/Hits/HitReactions.cs`, `Presentation/Hits/FlashMaterials.cs`, `Presentation/Units/FlashKind.cs`, a sprite shader `SpriteFlash` beside `PixelTextOutline`; modify `UnitView.cs`, `UnitViews.cs`, `UnitViewFactory.cs`, `Corpses.cs`, `Bodies.cs`, `PresentationConfig.cs`, `PresentationLoop.cs`, `PresentationInstaller.cs`; test new `Presentation/HitReactionsTests.cs`, PlayMode `SpriteFlashTests.cs`, `MainSceneTests.cs`, `PresentationLoopTests.cs`, `UnitViewsTests.cs`, `PresentationRig.cs`.

**Interfaces:** consumes `CombatEvents`. `UnitViews.TryGetDrawn(Entity unit, out UnitView view)` gives the unit's view, or the corpse's or body's view that fell on this tick (`Corpses` and `Bodies` each keep a map from victim to view for the newest tick). `HitReactions.Sync(float now)` runs after `UnitViews.Sync`, on scaled time. The reaction's state lives on `UnitView`, and one reset clears it with the material and the offset: called by the restore the unit set gets (it has none today), by `Corpses` when it takes and releases a view, and by `Bodies`' restore. So a view pooled and taken again within a frame, before this sync, starts clean.

- Flash: for its time the view's renderers get a flash material (`sharedMaterial`); its shader (`PresentationConfig.FlashShader`) starts from the locked URP version's `Sprite-Lit-Default`, the one the views are drawn with, so the tint, the skin tone, the mirroring and a corpse's fade stay, and mixes the color toward the flash color in sRGB, after the lights, keeping the alpha. `FlashMaterials` makes one material per color and step at start, so flashing units still batch and no property block is used, and destroys them through `ViewDestroyer`. Steps: `EnemyFlashSteps` (0.9, 0.6, 0.2 of the color), the softer `CharacterFlashSteps` and `HealFlashSteps` (0.5, 0.33, 0.11; after Task 2's pictures, so a hero hit by many stays readable), `FlashStepSeconds` (0.05); colors `EnemyFlashColor` (white), `CharacterFlashColor` and `HealFlashColor` (the damage and heal numbers' red and green).
- Recoil: the sorting group moves to a new still parent of `Layers`, at the feet, so the recoil never changes what the unit is drawn in front of; the recoil is an offset of `Layers` in the view's space, away from the attacker's drawn feet, out and back (half a sine) over `RecoilSeconds` (0.3) by `RecoilDistance` screen tiles (0.11, the mock's 7 px), times `CritRecoilScale` (1.35), settled on whole pixels of the unit sheets (their sprites' pixels per unit). Only a standing enemy; none without a source view (gone, killed on that tick and already pooled, or damage without a source) or with the two at one spot.
- A hit during a reaction starts the flash again; the newest color wins. A new recoil goes on from the current offset, never beyond `RecoilDistance` x `CritRecoilScale`, and is at zero `RecoilSeconds` after the last hit; a hit that can start no recoil lets a running one finish. A view released, pooled or taken as a corpse gets its own material and a zero offset back in the one place that restores it.

- [ ] **Step 1: failing tests:** `Enemy_FlashesWhite_ThenOwnMaterial`, `Character_FlashesRed_NoRecoil`, `Enemy_RecoilsAwayFromAttacker_AndReturns`, `Recoil_RootBarShadowAndPickStay`, `Crit_RecoilsFarther`, `MirroredEnemy_RecoilsAwayToo`, `KilledEnemy_FlashesNoRecoil`, `OverTime_NoReaction`, `NoSource_FlashOnly`, `HitAgain_StartsAgain`, `PooledView_CleanMaterialAndOffset`, `Heal_FlashesGreen_RegenerationNot`, `GearSwappedDuringFlash_AllLayersFlash`, `ViewRetakenSameFrame_NoReaction`, `Recoil_SortPointStays`, `HitAndHealInOneTick_HitWins`, `CorpseFading_AlphaKept`, `SteadyFrame_NoAllocation`.
- [ ] **Step 2:** Implement; gear and hair layers flash with the body.
- [ ] **Step 3:** Tests green, format, docs (Planned becomes built for this part); a rendered look at the shader in PlayMode (`HitNumberOutlineTests` is the model): a flashing unit is white with its alpha unchanged, and a tinted one looks between the steps as its own material draws it. Commit `feat: the one who is hit flashes, enemies recoil`.

### Task 3: trails, impacts, blood, dust and the heal

**Reviewers:** architecture, design, performance
**Read:** design interface-and-graphics.md (hit feedback), items-and-enhancement.md; architecture presentation-units-and-world.md, art-pipeline.md; guidelines presentation-rules, items, testing, performance-tests

**Files:** import `Art/Hits/`; create `Presentation/Hits/HitEffects.cs`, `HitEffectView.cs`, `HitEffectClips.cs`, `ContentAssets/SwingTrail.cs`; modify `GearLook.cs`, `BodyLook.cs`, `EffectAsset.cs`, `ContentAssetIndex.cs`, `WornGear.cs`, `UnitLooks.cs`, `ClipPlayer.cs`, the weapons' and the bandit's assets, `UnitLayers.cs` or `UnitStyler.cs` (which trail a view swings), `UnitView.cs`, `PresentationConfig.cs`, `PresentationLoop.cs`, `PresentationInstaller.cs`; test new `Presentation/HitEffectsTests.cs`, `Content/LooksTests.cs`, `MainSceneTests.cs`, `Content/HitArtImportTests.cs`, `Performance/StressTests.cs`, PlayMode `WallDenseFieldTests.cs`.

**Interfaces:** `enum SwingTrail { None = 0, Blade = 10, Wide = 20 }`, a field of `GearLook` (weapons: one-handed `Blade`, two-handed `Wide`) and of `BodyLook` (the bandit `Blade`, beasts `None`); a character swings its main hand's trail, `UnitView.Trail`. The effects are `SpriteClip`s in a `HitEffectClips` block of `PresentationConfig`; a damage over time's is `SpriteClip TickClip` on its effect's own asset (presentation only, the converter doesn't read it; empty: the number alone), found by `ContentId EffectId` on `HitEvent` (Task 1). `poison` ships with the `poison` sheet. `HitEffects.Sync(float now)` runs after `HitReactions.Sync` and before the numbers: per hit not over time a star and blood at the target's `HitHeightShare` (0.45) of its look's first idle frame, dust at its feet; per hit over time its effect's clip at the target's feet, facing right; and once per attacker and tick its trail at the attacker's feet (none for an attacker without a drawn view); per heal that isn't regeneration the heal at the feet. An effect stays where it started, plays once on scaled time, faces away from the attacker (the trail as the attacker faces) by `flipX`, to the right without one or straight above or below it; a target without a drawn view gets them at the event's position, the height that of the fallback look, and sorts on `OverlayLayer` below the health bars (`HitEffectOrder`); dust and the heal's ring too. A pooled view per effect, with two limits: new blood, dust and clouds only while fewer than `HitDebrisMax` (100) effects are drawn, anything new only below `HitEffectMax` (150). A change of the watched location releases all.

- [ ] **Step 1: failing tests:** `Hit_StarAndBloodAtTarget_DustAtFeet`, `Crit_GoldAndBigger`, `Trail_OfMainHandWeapon`, `TwoHanded_WideTrail`, `BareHands_NoTrail`, `Beast_ImpactOnly`, `TwoTargetsOneSwing_OneTrail`, `AttackerLeft_Mirrored`, `KilledTarget_EffectsAtItsPlace`, `SmallTarget_LowerImpact`, `PoisonTick_CloudAtFeet_NoStarNoBlood`, `EffectWithoutTickClip_NumberOnly`, `Heal_Shown_RegenerationNot`, `ClipOver_BackToPool`, `Paused_Stands`, `Limits_BloodAndDustStopFirst`, `OffHandWeaponOnly_ItsTrail`, `OneOfTwoCrits_GoldTrail`, `NoSource_FacesRight`, `WatchedChanged_Released`, `SteadyFrame_NoAllocation`; the content tests: every shipped weapon names its trail, every clip is complete, the sheets match the manifest.
- [ ] **Step 2:** Import the art and implement.
- [ ] **Step 3:** `StressTests.HitEffects_50Fighting_SyncUnderCeiling`; the rendered field test gets a case with 50 units each hit once per shipped swing (every 10 ticks), under the shipped ceilings (none is raised).
- [ ] **Step 4:** Tests green, format, docs; commit `feat: weapon trails, blood and dust, a heal's light`.

### Task 4: the screen shake, a setting

**Reviewers:** architecture, design, ui
**Read:** design interface-settings-and-debug.md, interface-and-graphics.md; architecture presentation-input-and-settings.md; guidelines presentation-rules, testing

**Files:** create `Presentation/Follow/CameraShake.cs`; modify `GameSettings.cs`, `App/SettingsStore.cs`, `SettingsCatalog.cs`, `SettingsWindow.prefab`, `ScreenPixels.cs`, `PresentationConfig.cs`, `PresentationScene.cs`, the main scene's follow camera, `PresentationLoop.cs`, `PresentationInstaller.cs`; tests beside theirs, `MainSceneTests.cs`.

**Interfaces:** `GameSettings.ShakeOnCrit` (default false, saved like the others). The line: Display, the section "Combat text" becomes "Combat", its fourth switch "Screen shake", tooltip "The view shakes a little when one of your characters lands a critical hit." The category still fits without scrolling (it is then full: the next line there needs a higher window). `CameraShake.Sync(float unscaledNow)`: a crit in `CombatEvents.Hits` on an enemy starts a shake of `ShakeSeconds` (0.2) by at most `ShakePixels` (2) art pixels, in whole screen pixels, going round `ShakeTurns` (3) times and fading out; a crit during a shake starts it again, never adds up; a change of the watched location ends it. It writes a `CinemachineCameraOffset` on `FollowCamera` (Apply After: Noise, after everything that places the camera: [the manual](https://docs.unity3d.com/Packages/com.unity.cinemachine@6.6/manual/CinemachineCameraOffset.html); in the locked 6.6.0 it adds only to the state's `PositionCorrection`, which every update starts from zero), never `CameraTarget`: after it the camera is exactly where it would be, and panning and following are not disturbed. The pointer reads the camera as drawn, so for that moment its place in the world is off by the same pixel or two; accepted.

- [ ] **Step 1: failing tests:** `Off_CritNoShake`, `On_CritShakes_ReturnsExactly`, `On_PlainHitNoShake`, `CharacterCritted_NoShake`, `OtherLocation_NoShake`, `CritAgain_NoStrongerThanMax`, `SwitchedOffDuringShake_StopsAtOnce`, `LocationChanged_StopsAtOnce`, `Panning_NotDisturbed`; the settings tests: saved, loaded, an old file without it reads off, Reset puts it off, the category doesn't scroll.
- [ ] **Step 2:** Implement.
- [ ] **Step 3:** Tests green, format, docs; commit `feat: a setting that shakes the screen on a crit`.

**Docs in Tasks 1 to 4:** the frame order in `guidelines/presentation-rules.md` and the area doc change with each task's commit.

**Review focus:** (1) a unit hit on the very tick it dies, leaves or is recalled; (2) a pooled view with the flash or offset of the unit before; (3) game speed x5 and pause: several ticks in one frame, effects standing still; (4) 50 units hitting at once: the cap, batching, no allocation; (5) a helmet or weapon changed in the middle of a flash.

**Milestone end:** the rendered performance tests and the tour (with a frame at a hit's impact, one at a crit's and one of a heal, each set up so that it is the same every run), the whole-PR review, `main` merged in, the PR with the pictures, Yura's go.

## M3: map edges (outline)

- The camera's background becomes the darkness color the edges fade into.
- A location's asset names an **edge kind for each of its four sides** (forest, shore, mountains or wall). Beyond the map's cells the presentation draws the kind's ground and scenery, chosen by a fixed seed so it is the same every time, wide enough that the camera at its farthest zoom on an edge cell sees no end but the darkness. The bake never sees it: no cell, path or rule changes.
- Far sides may be tall; near sides get only low growth, low rocks or a cut wall, so nothing hides a unit.
- First used: the field and the village with forest edges; the cellar, a placeholder location, gets the wall kind as soon as it exists. Shore, mountains and wall get their art and a test map each; real locations use them in Plan 09.
- **To ask before it starts:** whether the field's own border of trees on the near sides (two cells deep, it hides units now) is thinned; how mountains look (their mock was rough); how far the camera may look past the edge.
