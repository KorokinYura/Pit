# Visual pass: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-21, PR #65). M1 is done (2026-12-22, PR #69); M2 is done (2026-12-22, PR #72); M3 is in progress (detailed 2026-12-22 with Yura's answers).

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

**Out of this plan:** redrawing the characters so they look less flat (Yura: later); the cellar's look (a placeholder location) but for its walls and floor (M3); arrow and spell effects (they come with their skills in Plan 06, M5 and later; M2 only leaves them a place to plug in); weather and night; enhancement glow; key rebinding.

**Where it runs:** code tasks in the second clone `E:\MyProjects\Pit-visual` on Yura's PC, through a Remote Control session that only coordinates (`docs/process.md`); never in `E:\MyProjects\Pit`, where Plan 06 works. No editor stays open on the clone: every test run goes through the clone's own `tools/run-editmode-tests.ps1` (`-Filter` for a task's tests), which needs only the clone's editor closed. A `unity` command, if one is needed, always gets `--project-path E:\MyProjects\Pit-visual`; without it the command can reach Yura's editor. `tools/format.ps1` needs `Pit.slnx`, which is not in git: generate it in the clone before Task 1. Art is drawn in the cloud and imported by the PC session (the art flow). A performance test runs only while the other project's Unity is idle, since both share the machine.

**Milestones (one branch and PR to `main` each):**

| Milestone | Branch | What Yura sees |
|---|---|---|
| M1: a readable field | `visual-pass-m1-field` | Shadows, soft worn ground, bars over the wounded, Alt, loot icons and names, the helmet setting |
| M2: hits | `visual-pass-m2-hits` | A hit is seen on the attacker and on the one who is hit, in the medium style; a crit, a hit on a hero and a heal each look different |
| M3: map edges | `visual-pass-m3-edges` | No blue anywhere; the field and the village end in forest, the cellar in walls, and the camera stays over the map (the shore comes with Living world M3, mountains with the first mountain location) |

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

## M3: map edges (detailed)

The samples, composed from the shipped maps and the new art: `/mnt/project-files/visual-discussion/m3-edges/` (`rounded-left.png`, `rounded-right.png`, `rounded-near.png`, `rounded-far.png`, `rounded-hub.png`, `rounded-hubleft.png`, `cellar.png`; the script `edge_scene2.py`, called the sample's script below). In the village's sample the road stops at the bushes; in the game it runs on.

**Decisions (Yura, 2026-12-22):** the tree border on the near sides of the field gives way to bushes, stumps and boulders that still block; now only forest edges for the field and the village and a wall edge for the cellar, while the shore comes with the living water (Living world M3) and mountains with the first mountain location; the camera's center never leaves the map. After the first samples: the forest must not change into bushes abruptly, and since a stepped change still looked artificial, the location's corners are rounded; the ceiling of the switch into the field may rise, it isn't critical.

**What it looks like [builder unless marked]:**

- The sides, named as on the screen: `TopLeft` (past the last y), `TopRight` (past the last x), `BottomLeft` (x below 0), `BottomRight` (y below 0). The top two are far, the bottom two near.
- A forest edge is a strip 8 cells deep of dark grass: trees on the far sides, thickets, ferns, tall grass, boulders, stumps and logs on the near ones. The map's corners are rounded **[Yura]**: the left and the right one, where a far side meets a near one, in a wide arc along which trees, young trees, tall bushes and thickets follow each other, mixed over some 30 cells; the top and the bottom one a little. The forest's line wavers by a few cells, and single bushes, ferns and tall grass stand before it. The strip and its darkness follow the same rounded outline. It darkens row by row until only the darkness is left **[Yura: a strip, then darkness]**. The empty color of the whole scene is that darkness.
- The scenery stands a little off the cells' centers, so it doesn't show the grid's rows. It is the same every time a location is entered.
- A road that reaches the map's last cell runs on past it into the dark, with nothing standing on it (the village's road below the gate).
- The village gets the same near sides as the field: its border trees within three cells of a near side are replaced too (they hid the walkers as the field's hid the units).
- The cellar: stone walls 62 px high on the far sides, with a torch now and then (a picture, no light), walls cut 7 px low on the near ones, corner pieces, darkness right behind them. Its green placeholder floor becomes stone flags.
- Only scenery: no unit walks there, no cell, path or rule changes. The one change to the maps is their border (Task 3): it grows over the rounded corners, 907 of the field's 35,960 walkable cells and 290 of the village's 3,175, all at the edge; no zone, road, garden, walk spot or entry is touched, and what is left stays one region.

**Art (cloud, branch `visual-pass-m3-edges-art`, done):** `Art/Placeholders/` by `art/field/map_edges.py` with `map_edges.manifest.json`: `thicket_a` to `_c`, `tall_bush`, `young_tree`, `young_birch`, `young_pine`, `edge_shade`, `hall_wall_top_left_*` and `hall_wall_top_right_*` (`a`, `b`, `torch`), `hall_wall_bottom_left`, `hall_wall_bottom_right`, `hall_wall_corner_*` (`top`, `right`, `bottom`, `left`), and `floor`, `floor_dark`, `floor_light` redrawn in place.

**Beside others:** Plan 06 M5 changes `PresentationInstaller.cs`; whoever merges second resolves it. Living world M1 gives the edge's plants its material, so they stay on one tilemap renderer of their own.

### Task 1: dropped

It was to draw the inside of a patch of dark grass without blends, so that the strip doesn't lengthen the field's entry. Yura (2026-12-22): the entry's ceiling may rise, it isn't critical. If the village's entry doesn't fit its own ceiling (Task 2), this is the first remedy: a `MapTile.IsSolid` for tiles whose `Blend[15]` covers the whole diamond; a cell whose eight neighbors hold the same solid tile keeps its painted tile without an `Under`, and a corner between four such cells gets no blend tile.

### Task 2: the strip past the map

**Reviewers:** architecture, design, performance
**Read:** design world-and-locations.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, content, presentation-rules, testing, performance-tests

**Files:** import the art; create `ContentAssets/MapEdgeAsset.cs`, `Presentation/Map/MapEdges.cs`, the tiles (the thickets, the tall bush and the young trees on `Walls`), `Content/Locations/Edges/forest.asset`; modify `LocationAsset.cs`, `field.asset`, `hub.asset`, `MapView.cs`, `PresentationConfig.cs`, `PresentationInstaller.cs`, `Main.unity` (the camera's background); test new `Presentation/MapEdgesTests.cs`, `Content/MapEdgeContentTests.cs`, `MapViewTests.cs`, `MainSceneTests.cs`, `PresentationRig.cs`, `PresentationFrame.cs`, `ContentAssetConverterTests.cs`, PlayMode `BigFieldTests.cs`, `WallDenseFieldTests.cs`, `VillageTests.cs`.

**Interfaces:**

- `MapEdgeAsset : ScriptableObject`, one side's edge: `int Depth` (cells, at least 1); `MapTile? Ground` (empty: only the darkness lies under the props); `List<MapTile> Continued` (ground tiles that run on past the edge when the map's last cell holds one; the forest names `road_tile`); `List<EdgeProp> Props` (`MapTile Tile`, `int Weight`, `float From`, `float To`: the levels it grows at) with `float LevelFade` (cells over which a prop's weight rises from 0 at its `From` and falls to 0 at its `To`), `float LevelNoise` (a smooth noise, some 6 cells wide, that moves a cell's level up or down by up to this, so the ranges mix in patches) and `float Density` (the share of cells that get one); `float PropShift` (how far a prop may stand off its cell's center, in cells); `List<MapTile> Row` and `MapTile? Corner` (Task 4). `LocationAsset.Edges` holds one per side (`TopLeft`, `TopRight`, `BottomRight`, `BottomLeft`; the field and the village name the one `forest` on all four), any may be empty: darkness from the last cell on. Beside them two radii in cells, `SideRadius` (the left and the right corner; the field 34, the village 22) and `EndRadius` (the top and the bottom one; 14 and 6); the cellar's are 0. Presentation only: the converter reads none of it, and the bake must not depend on the edge assets (a test changes one and gets the same blob). The assets stay out of the catalog, as the villagers do; `ContentAssetConverterTests`' check of every asset under `Content/` exempts them.
- `MapEdges.Draw(LocationMap map, LocationAsset location)`, called by `MapView` between `HideZones` and `_blend.Draw`, works only on the drawn instance. The map's size is the instance's own `Ground` after [`CompressBounds`](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/tilemaps/tilemap/compressbounds) (an erased outer row leaves the bounds too large), read before the strip is painted:
  - the outline is the map's rectangle with its corners rounded by the two radii; a cell's distance is measured from its center to the outline, negative inside. The strip is every cell past the outline up to `Depth`, so it takes in the cut corners of the map itself, and none lies deeper past a corner;
  - the strip's ground goes onto the instance's own `Ground`, so `GroundBlend` blends the map into it and a road runs on without a seam. A cell past a side whose nearest map cell holds a `Continued` tile gets that tile and no prop. `MapView` passes `PropIndex` only the painted `Walls`, as today;
  - `EdgeProps`, a new tilemap with the material, layer, mode and sort order of the drawn `Walls`: the props, a tile per cell, tinted toward the darkness and shifted;
  - `EdgeShade`, a new tilemap in `Chunk` mode on the Ground layer at `PresentationConfig.EdgeShadeOrder` (above every blend, below `PathOrder`): the shade's diamond in `EdgeDarkness` with the alpha of its distance in half cells (16 steps for 8 cells), which darkens the ground and its blends together. It lies on the map's own cells past the outline too, whose `Walls` and `Decor` tiles get the props' tint on the drawn instance. One runtime tile per step carries the color, made and destroyed as `GroundBlend`'s, so plain `SetTiles` is enough; a step without darkness gets none;
  - a cell's level is its height on the screen over the corner where its far and near side meet, in cells: x + y minus the last y in the map's left half (x / width below y / height), minus the last x in its right one. So one list draws the far forest (high levels), the near low growth (low ones) and the way down between them. The ranges and weights are `GROW` in the sample's script (pine from 2, tree from 8, birch from 0, the young ones about -15 to 18, `tall_bush` -26 to 10, the low ones up to 3 to 10), its fade 10 cells, its noise 7;
  - a cell past two sides belongs to the one it is farther past; on a tie to the first of `TopLeft`, `TopRight`, `BottomRight`, `BottomLeft`;
  - the share of darkness: `AnimationCurve EdgeFade` over the distance, 0 at the outline and 1 at `Depth` (0 for an edge of one row); the last cell's width, nearly black, gets no props; the shipped curve is judged against the samples (the project blends in linear color, the samples in sRGB). The main camera's background is `EdgeDarkness`, (6, 8, 6) in the samples (`MainSceneTests` compares them).
  - the choice of prop, the gaps and the shift come from a hash of the cell and the location's key, never from `UnityEngine.Random`.
  - one batch call per tilemap: [`Tilemap.SetTiles(TileChangeData[], bool ignoreLockFlags)`](https://docs.unity.com/en-us/engine/6000.6/script-reference/unityengine/tilemaps/tilemap/settiles) for the props, with `ignoreLockFlags` true (the tiles lock their color). The arrays may be thrown away: a map is entered seldom. The tilemaps are children of the instance and go with it.
- A profiler marker `Pit.MapEdges.Draw`, printed by `BigFieldTests` beside `Pit.GroundBlend.Draw`.
- What takes the drawn Ground for the map: `MapViewTests.AssertSameMap` compares the prefab's cells only, and the three PlayMode tests take the size from `WatchedLocation.Size`.

- [ ] **Step 1: failing tests:** `MapEdgesTests`: `EverySide_StripOfItsDepth`, `EmptySide_NothingPastTheMap`, `CornerCell_BelongsToTheSideItIsFartherPast`, `CornerTie_FirstSideInOrder` (all four corners), `ErasedOuterRow_StripStartsAtTheMap`, `OneRow_NoDarkness`, `Prop_OnlyAtItsLevels`, `Level_FromTheCornerOfFarAndNear` (a map that isn't square), `Prefab_Untouched`, `SameLocation_SameScenery`, `OtherLocation_OtherScenery`, `RoadAtTheEdge_RunsOn_NoPropOnIt`, `Shade_DarkerWithDistance`, `RoundedCorner_StripFollowsTheArc`, `CutCorner_MapsOwnCellsDarken`, `ZeroRadius_SquareCorner`, `ShadeOrder_AboveBlendsBelowPath`, `PropsRenderer_LikeTheWalls`; `MapViewTests`: `DrawnMap_EdgeBlendsIntoTheGround`, `PropIndex_WithoutEdgeProps`, `LocationSwitch_EdgesGo`; `MapEdgeContentTests`: `FieldAndHub_ForestOnEverySide`, `NearSides_NoTallProp` (on a near side a `Row` sprite is at most `NearPropMaxHeight` high, a constant of the test, 72 px, and a higher `Props` sprite grows only from level -30 up), `EdgeAsset_ChangesNoBlob`; `MainSceneTests.CameraBackground_IsTheEdgeDarkness`, and its manifest check (`AssertManifestSprite`) reads `map_edges.manifest.json` too.
- [ ] **Step 2:** Import the art and implement.
- [ ] **Step 3:** Tests green, format, docs (maps.md, a Planned line of the design becomes built for this part). Measure in `BigFieldTests` (a quiet machine): the switch into the field stays under `EntryCeilingMs` (120; 74 to 99 seen; Yura, 2026-12-22: it may rise, "it isn't critical": if the runs don't fit, up to 150, noted in measurements.md; 109 to 121 are estimated), the switch to the hub under `HubEntryCeilingMs` (49, unchanged; 23 to 32 seen, 7 to 9 more estimated); if not, first the dropped Task 1, the props' `NativeArray` overload of `SetTiles` and a smaller `Depth`, then the coordinator; no other ceiling is raised. Compare the printed draw calls with and without the props' tint, and look for props popping at the screen's border while panning (the renderer's `Auto` culling bounds). Commit `feat: forest past the map's edges`.

### Task 3: the maps' borders: rounded, uneven, low on the near sides

**Reviewers:** architecture, design
**Read:** design world-and-locations.md; architecture maps.md; guidelines views-and-maps, content, testing

**Files:** put the `thicket_a` to `_c`, `tall_bush` and `young_*` tiles on the `Placeholders` palette; modify `field_map.prefab`, `hub_map.prefab`, `PlaceholderTiles.cs`, `LocationMapsTests.cs`.

- The new border is computed by the sample's script and handed over as data: `border_cells.json` (throwaway branch `visual-pass-m3-edges-samples`), for each map and tilemap the changed cells with their new tile (null: none). A throwaway editor script (batchmode, the clone, deleted afterwards) sets exactly those. The field: 2,246 `Walls` cells (907 of them were walkable), 1,207 of ground (dark grass under the border), 721 of `Decor` (the fringe before it); the village: 708, 792 and 172.
- By the script's own check no blocked cell opens, no zone cell, road, cobble, garden or flower bed is covered, every walkable cell stays reachable from the entry, and no cell near the border is left in a passage one cell wide. The bake and the content tests (`ShippedFieldTests`, `LocationMapsTests`: one region, zones, entry, walk spots, shares of blocked cells and decor) check it again. Saves keep no positions, so none can lie in a cell that is blocked now.
- maps.md says it for whoever repaints: the corners rounded, the forest's line uneven, near a near side only low blockers. The design's "a border of trees two cells deep closes the map" (the field) and "a belt of trees around it" (the village) change with it.

- [ ] **Step 1: failing test:** `LocationMapsTests.NearSides_NoTallProps`: on every shipped map no `Walls` tile in the two cells (the hub: three) nearest to a near side below level -30 has a sprite higher than 72 px (the same constant as Task 2's). Above it a unit may stand behind a young tree or a tall bush, which fades as any prop.
- [ ] **Step 2:** The script, the prefabs, the palette.
- [ ] **Step 3:** Tests green, docs; commit `feat: low borders on the near sides of the field and the village`.

### Task 4: the cellar's walls and floor

**Reviewers:** architecture, design
**Read:** design world-and-locations.md; architecture maps.md, art-pipeline.md; guidelines views-and-maps, content, testing

**Files:** modify `MapEdges.cs`; create `Content/Locations/Edges/hall_top_left.asset`, `hall_top_right.asset`, `hall_bottom_right.asset`, `hall_bottom_left.asset`, the wall tiles; modify `cellar.asset`; test `MapEdgesTests.cs`, `MapEdgeContentTests.cs`.

**Interfaces:** `MapEdgeAsset.Row`: tiles set one after another along the side in its first row, repeated (the far walls: `a`, `b`, `a`, `torch`, `a`, `b`), without shift or tint; `Corner`: the piece on the corner cell at the side's clockwise end, seen on the screen (`TopLeft` the top corner, `TopRight` the right, `BottomRight` the bottom, `BottomLeft` the left). A `Corner` takes its cell whatever the tie rule says, and may be tall on a near side (the left and the right corner are). They go onto `EdgeProps`, so a wall sorts against units by the cell it stands on. An edge has a `Row` or `Props`, not both (a content test). The hall edges have `Depth` 1 and no `Ground`. The wall tiles are not on a palette and not in `PlaceholderTiles`: they aren't painted, and their foot is 18 px up; views-and-maps.md gets the exception. They are not in `PropIndex`, so they never fade; none stands in front of a unit's body (the design's sentence on the cellar's walls, character-graphics.md, says so then).

- [ ] **Step 1: failing tests:** `Row_RepeatsAlongTheSide`, `Corners_AtTheClockwiseEnd`, `RowTiles_FullColor`; content: `Cellar_WallsOnEverySide`, `Edge_RowOrProps_NotBoth`, `NearSides_NoTallProp` covers the near walls.
- [ ] **Step 2:** Implement. The floor's three sprites keep their names, sizes and pivots, so the map isn't repainted.
- [ ] **Step 3:** Tests green, docs; commit `feat: walls and a stone floor for the cellar`.

### Task 5: the camera stays over the map

**Reviewers:** architecture, design
**Read:** design world-and-locations.md, interface-and-graphics.md (camera); architecture presentation-input-and-settings.md; guidelines presentation-rules, testing, performance-tests

**Files:** modify `Presentation/Follow/CameraRig.cs`; test `CameraRigTests.cs` (`Pan_DetachesAndMovesTargetAgainstDrag` starts in the middle of the map), PlayMode `ScreenshotTour.cs`, `BigFieldTests.cs`, `WallDenseFieldTests.cs`.

**Interfaces:** a pan moves the target no farther than the map: its place, local to the location (`IsoProjection.ToLocal`), is clamped per axis to 0 to `WatchedLocation.Size`, in the hub view too, so a drag along an edge slides along it. With neither a location nor the hub drawn nothing is clamped. Following is never clamped (a unit is always on the map). When the watched location changes and nobody can be followed (a group that has all fallen), the target goes to the location's `Entry`, as it does in the hub, instead of staying where the other location left it.

- [ ] **Step 1: failing tests:** `Pan_PastAnEdge_StopsAtIt`, `Pan_AlongAnEdge_Slides`, `Pan_BackFromTheEdge_MovesAtOnce`, `HubView_PanStopsAtTheVillagesEdge`, `NoMap_PanFree`, `LocationChange_NobodySelected_CameraAtEntry`.
- [ ] **Step 2:** Implement, and add the tour's frames and the performance cases of the milestone's end.
- [ ] **Step 3:** Tests green, docs (the design's free camera and "with none selected it stays where it is"); commit `feat: the camera stays over the map`.

**Review focus:** (1) a map repainted to another size, or one without a side's edge; (2) units at the very border: never behind an edge prop or a near wall; (3) entering a location again and again: nothing left behind, the same scenery; (4) the seam between the map and the strip at every zoom; (5) the tallest scenery at the far corner at `MaxZoom` on 1920x1080: the frame time.

**Milestone end:** the rendered performance tests, with a new `BigFieldTests` case at `MaxZoom` over the point of the field's border with the most wall, decor and edge tiles on the screen (by the art's numbers near (200, 70), more than at the top corner), under `FrameCeilingMs`, and one `WallDenseFieldTests` run of the humanoid crowd there, printed without a ceiling (about 1 ms more than in the middle is expected; over 16.67 ms goes to Yura, the first remedy being an atlas for the props); the tour with frames at the field's near and far corners, the village's gate and the whole cellar; the whole-PR review, `main` merged in, the PR with the pictures, Yura's go. Then Living world M1 may start.
