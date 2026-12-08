# Plan 04: presentation — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** done. Approved by Yura (2026-12-07); M1 done (PR #21); M2 done (PR #22); M3 done (PR #23); the whole-`main` review after it was skipped (Yura, 2026-12-08).

**Goal:** The game looks like a game: attacks wind up and land at their impact with a damage number (crits bigger), maps are painted with an isometric Tilemap and baked into the nav grid from that one source, and every unit is a layered, animated sprite (idle, walk, attack timed to the impact, die) facing one of 4 diagonal directions, with the six main equipment slots drawn on characters.

**Architecture:** The simulation gets swings: `SkillExecutionSystem` starts a swing (cooldown, item, targets checked as today) and a new `SkillImpactSystem` lands it at its impact tick, re-checking the attacker and the targets through one shared "living unit in this location" definition. `ApplyDamageSystem` emits a `HitEvent` (with `IsCritical`) per applied hit and a `HealEvent` per heal, which presentation turns into colored numbers. Content assets move into their own assembly, `Pit.ContentAssets`, listed once in a `ContentCatalog` asset that both the baker and presentation read: a location asset references its painted map prefab (`LocationMap`), the baker reads walkability from it, and presentation instantiates the same prefab; class, enemy and item assets carry their looks (sprite clips), which presentation reads by `ContentId`. Unit views become a stack of sprite layers (body plus six equipment layers) driven by a small frame player of our own, timed from `Swing` and `UnitDiedEvent`.

**Tech Stack:** Unity 6.6, Entities 6.6, Unity Physics, URP 2D, Tilemap (+ 2D Tilemap Extras for palettes), TextMeshPro (in `com.unity.ugui` 2.6), Sprite Atlas V2, VContainer 1.19, Unity Test Framework (EditMode, the PlayMode smoke test).

**Spec:** `docs/design/` — combat.md ("Hit timing", "Critical hits"), interface-and-graphics.md ("Character graphics"), world-and-locations.md (maps), characters-and-progression.md (stats). Rules: `CLAUDE.md`, `docs/architecture/dots-guidelines.md` (sections 4.3, 4.6 and 5 are extended by this plan). Roadmap: `docs/plans/roadmap.md`, "Plan 04 — presentation".

**Out of this plan (Yura, 2026-12-07):** the group panel moves to Plan 05, so it is built once on Plan 05's window architecture. The death change (bodies stay in the location) is its own plan after this one; Task 9's corpses are presentation only and that plan replaces them for characters. Path display needs a settings window and stays with Plan 05. Telling the player about a broken save is Plan 05 (UI). Item icons (inventory, skill bar) and per-item ground sprites come with Plan 05's windows; this plan draws only worn gear.

**Where it runs:** on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session. The session only coordinates (`CLAUDE.md`, Process): per task a fresh implementer subagent (reads the task, `docs/design/`, the guidelines, invokes `superpowers:test-driven-development` and the Unity skills the task names), the reviewers of the task's `**Reviewers:**` line, fixes, one commit, a short report in Russian with `Скиллы: …` and `Ревьюеры: …`, then Yura's go. After the last task: the whole-`main` review by every role.

**Milestones (one branch and PR to `main` each; each PR's last change updates this plan's Status line, `docs/plans/roadmap.md` and the design README's "State on" paragraph, `CLAUDE.md` "Plan status"):**

| Milestone | Tasks | What Yura sees |
|---|---|---|
| M1 — hits land on the swing | 1–4 | Press Play: damage numbers pop a moment after an attack starts (white on enemies, orange and bigger for crits, red on characters), heals show green numbers; the debug panel switches damage and heal numbers off, and the choice survives a restart; a move order cancels a swing |
| M2 — painted maps | 5–7b | Open a location's map prefab, paint walls with the tile palette, press Play: the units walk around the new walls; paint bushes as decor, trees and fences as walls; a larger field with grass shades, a road, groves and fence lines in both directions, nearer props drawn over farther ones |
| M3 — characters | 8–11c | Units are animated sprites facing 4 directions: idle, walk, a swing whose hit frame meets the damage number, a death; a character's weapon, shield, helmet, armor, gloves and boots are drawn and change when re-equipped; a new character starts in cloth armor |

## Global Constraints

- Everything in the Global Constraints of Plans 01–03 still holds, except Plan 03's "body size comes from `BodyRadius`", which Task 8 replaces (a body is drawn at its sprite's size; placeholders are generated as wide as the footprint; since Task 11a about 1.5 times as wide) (English only, DI, `static` only when required, naming, SOLID, no hardcoded balance or look-and-feel, determinism, presentation never writes components, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor).
- **Hit timing (design: combat, hit timing):** a swing's time to impact is the attack's `ImpactTicks` (content) × 100 / the matching speed (basic attack and physical skills: `AttackSpeed`; magic skills: `CastSpeed`), integer division, never below 1 tick. **[builder, this plan]** An `ImpactTicks` of 0 lands in the tick the swing starts; test content uses it so existing combat tests keep their timing. An intent with an item ignores its skill's `ImpactTicks` (a consumable stays instant). `ImpactTicks` need not be below the cooldown: the next swing starts at the earliest in the tick after the impact. The cooldown starts at the swing's start. At the impact the hit, the heal and the effect land only on targets that are then alive, in the attacker's location, on the side the skill wants and in range (Group skills: living members in the location, range ignored, as today); a living attacker is required. A swing is never interrupted by being hit; an accepted manual move order cancels it. **[builder]** A swinging unit stands still (zero velocity) and its AI starts nothing new until the swing ends, potions included. Damage, crits and heals use the user's stats at the impact. An attack order mid-swing doesn't cancel it (the new target is attacked after). A swing is not saved: after a load its cooldown (saved) stays spent and the hit is lost.
- **One definition of "a living unit in this location"** (tech debt from the Plan 03 review): `LivingUnits` (Task 2) replaces the three copies (`SkillExecutionSystem.IsAliveInLocationOf`, `EffectTickSystem`'s source check, `CharacterDeathSystem`'s member check) and is used by the impact check.
- **Events are read once per new tick.** Presentation reads `HitEvent`, `HealEvent` and `UnitDiedEvent` only when `TickClock.IsNewTick`; when several ticks ran in one frame, only the newest tick's events still exist. A number or death animation of a skipped tick is lost, never an error.
- **Looks are content, not code.** Sprites, clip frame rates, hit frames, tints and layer orders live in the content assets' looks and `PresentationConfig`. The simulation never reads a look; the converter ignores them.
- **Content assets** (`Pit.ContentAssets`) are read at runtime only by presentation, only for looks and maps, and only through `ContentAssetIndex` (Task 5). Rules still read only the blob.
- **One source of truth for maps:** a location's walkable cells come only from its painted `LocationMap` prefab (ground tile present, no wall tile). `LocationAsset.Size` and `BlockedCells` are removed.
- **Projection unchanged:** an isometric `Grid` with cell size (1, 0.5, 1); every map prefab's grid matches the scene's (tested).
- **Unity skill vs `CLAUDE.md`:** `sprite-editor` and `create-tile-palette-or-rule-tiles` change importer settings through `script eval` in the open editor, which `CLAUDE.md` forbids. Asset generation and import settings go through a throwaway batchmode `-executeMethod` editor script (editor closed, guidelines section 6), deleted afterwards; tests check what it produced.
- **Performance ceilings stay:** the simulation tick ceilings of Plan 03 (10 ms) and 250 visible unit views synced under 2 ms per frame, now with layers and animation (Task 11).

## Review Focus

1. **A swing whose target dies, leaves or walks out of range before its impact** lands nothing on it, and the cooldown stays spent; the attacker's AI picks a new target after the swing. → `TargetDiesBeforeImpact_NoHit_CooldownSpent`, `TargetOutOfRangeAtImpact_NoHit`, `TargetRecalledBeforeImpact_NoHit` in Task 2.
2. **The attacker dies, is recalled or is ordered to move mid-swing:** no hit lands later (not even after the character comes back), and a move order is followed at once. → `AttackerDiesBeforeImpact_NoHit`, `DiedMidSwing_NoHitAfterRejoin`, `RecalledMidSwing_NoHitAfterSentAgain`, `ManualMoveCancelsSwing` in Task 2.
3. **Several ticks in one frame** (a hitch, `timeScale`): only the newest tick's numbers appear, a unit that died in a skipped tick just disappears, nothing throws. → `SeveralTicksInOneFrame_OnlyNewestTickNumbers` in Task 3, `DiedInSkippedTick_ViewReleasedWithoutCorpse` in Task 9.
4. **The watched location changes while things play:** numbers, corpses and the old map instance go; nothing from the old location is drawn in the new one. → `LocationSwitch_ReleasesNumbers` in Task 3, `LocationSwitch_DestroysOldMap` in Task 7, `LocationSwitch_ReleasesCorpses` in Task 9.
5. **Gear changes on a drawn character** (a field equip, an unequip) and **pooled views reused by another unit** never show stale gear or a stale animation. → `FieldEquip_RedrawsLayer`, `PooledView_OtherCharacter_ShowsItsGear` in Task 10; `PooledView_StartsIdle` in Task 8.

---

## File structure

```
Assets/_Pit/Scripts/
  Sim/Content/SkillKind.cs                  renamed from SkillDamageKind.cs (Task 1)
  Sim/Content/ContentBlob.cs, ContentDefinitions.cs, ContentBlobBuilder.cs   Kind, ImpactTicks, CastSpeed checks (Tasks 1, 2)
  Sim/Stats/StatType.cs, StatBlock, StatRules.cs                              CastSpeed (Task 1)
  Sim/Combat/CombatComponents.cs            Swing, HitEvent, HealEvent, DamageRequest.IsCritical (Tasks 2, 3)
  Sim/Combat/CombatRules.cs                 CalculateImpactTicks (Task 2)
  Sim/Combat/SkillExecutionSystem.cs        starts swings (Task 2)
  Sim/Combat/SkillImpactSystem.cs           new (Task 2)
  Sim/Combat/SkillHits.cs                   new: the hit, heal and effect requests of one target (Task 2)
  Sim/Combat/ApplyDamageSystem.cs           emits HitEvent and HealEvent (Task 3)
  Sim/Units/LivingUnits.cs                  new (Task 2)
  Sim/Units/UnitFactory.cs, UnitComponents.cs   Swing on every unit, SkillUseResult.Swinging (Task 2)
  Sim/Movement/UnitMovementSystem.cs, Sim/AI/*DecisionSystem.cs, Sim/AI/ManualCommandSystem.cs   (Task 2)
  ContentAssets/  Pit.ContentAssets.asmdef  moved from Authoring/ContentAssets (Task 5)
    ContentCatalog.cs                        new (Task 5)
    LocationMap.cs                           new (Task 6)
    SpriteClip.cs, BodyLook.cs, GearLook.cs  new (Task 8, GearLook Task 10)
  Presentation/Settings/DisplaySettings.cs  new (Task 4)
  App/SettingsStore.cs                      new: settings.json apart from the save (Task 4)
  DevTools/                                 number toggles on the debug panel (Task 4)
  Authoring/ContentCatalogAuthoring.cs      reads ContentCatalog (Task 5)
  Authoring/MapReader.cs                    new (Task 6)
  Presentation/ ContentAssetIndex.cs        new (Task 5)
    ViewPool.cs                              extracted from EntityViewSet (Task 3)
    Hits/HitNumbers.cs, HitNumberView.cs     new (Task 3)
    Map/MapView.cs                           instantiates the map prefab (Task 7)
    Units/Facing.cs, ClipPlayer.cs, UnitLayers.cs   new (Tasks 8–10); UnitView, UnitViewFactory, UnitViews extended
Assets/_Pit/Content/ContentCatalog.asset    (Task 5)
Assets/_Pit/Content/Items/                  cloth_armor, cloth_gloves, cloth_boots; Shops/general_store.asset (Task 11)
Assets/_Pit/Content/Locations/Maps/         field_map.prefab, cellar_map.prefab, hub_map.prefab (Task 6)
Assets/_Pit/Art/Palettes/Placeholders.prefab, Art/Placeholders/Tiles/   (Task 7)
Assets/_Pit/Art/Placeholders/Units/, Gear/, UnitsAtlas.spriteatlasv2    (Tasks 8, 11)
Assets/TextMesh Pro/                         TMP essential resources (Task 3)
Assets/_Pit/Presentation/PresentationConfig.asset   new fields per task
docs/design/combat.md, interface-and-graphics.md, world-and-locations.md, characters-and-progression.md, items-and-enhancement.md, economy.md, README.md
docs/architecture/dots-guidelines.md        sections 2, 4.3, 4.6, 5, 6
```

### Frame order after this plan

```
PreLateUpdate  PresentationLoop.LateTick: WatchedLocation.Refresh → MapView.Sync → TickClock.Observe →
               UnitViews.Sync (views, layers, animation, corpses) → HitNumbers.Sync → LootViews.Sync →
               Selection.Sync → CameraRig.Sync
```

### System order after this plan (only the changes)

```
SimActionGroup   movement (first) → skill execution (starts swings) → skill impact (lands due swings) → effect ticks; loot pickup last
SimResolveGroup  ... damage (emits HitEvent) → death ...
```

---

## M1 — hits land on the swing

### Task 1: Skill kind and cast speed

**Reviewers:** architecture, design

**Files:**
- Rename: `Sim/Content/SkillDamageKind.cs` → `SkillKind.cs` (`git mv`, keep the `.meta`): `public enum SkillKind { Physical = 0, Magic = 10 }`
- Modify: `ContentBlob.cs` (`SkillBlob.Kind`), `ContentDefinitions.cs` (`SkillDefinition.Kind`), `ContentBlobBuilder.cs`, `Authoring/ContentAssets/SkillAsset.cs` (`[FormerlySerializedAs("DamageKind")] public SkillKind Kind;`), `ContentAssetConverter.cs`, `SkillExecutionSystem.cs` (`CritOf` takes `SkillKind`)
- Modify: `Sim/Stats/StatType.cs` (`CastSpeed = 120`), the `StatBlock` struct (field `CastSpeed`, appended), `StatRules.CalculateFinalStats` (floor `MinSpeedPercent`), every other place that walks all stats (find with `grep -rn MoveSpeed`)
- Modify: `ContentBlobBuilder` checks: a class's and an enemy's `CastSpeed` at least 1 (as `AttackSpeed`)
- Modify: `Content/Classes/warrior.asset`, `Content/Enemies/rat.asset`, `rat_king.asset`: `CastSpeed: 100`; the `ClassAsset`/`EnemyAsset` field initializers: `CastSpeed = 100`
- Modify: tests that use `DamageKind`/`SkillDamageKind` (`CriticalHitTests`, `TestContent`, `ContentBlobTests`, `ContentAssetConverterTests`); every test definition that sets `AttackSpeed` gets `CastSpeed = 100` too (`TestContent`, `CrowdedContent`, `SimTestWorld`, the inline definitions in `ContentBlobTests` and `ContentAssetConverterTests`): `TestContent` classes and enemies get `CastSpeed = 100`
- Modify: `docs/design/combat.md` (the field is `Kind` now; drop "planned rename"), `docs/design/characters-and-progression.md` (stat list: cast speed, "used from Plan 04's hit timing")
- Test: `Tests/EditMode/Stats/` (or where `StatRules` tests live), `ContentBlobTests`, `ContentAssetConverterTests`

**Interfaces:**
- Produces: `SkillKind` (`Pit.Sim.Content`), `SkillBlob.Kind`, `SkillDefinition.Kind`, `SkillAsset.Kind`; `StatType.CastSpeed`, `StatBlock.CastSpeed` (percent, 100 = base). Task 2 reads them.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FinalStats_CastSpeed_FlooredAtMinSpeed()        // base 100, flat -500 → MinSpeedPercent
[Test] public void FinalStats_CastSpeed_ModifiedLikeAttackSpeed()  // +20 flat, +10% → as AttackSpeed would be
[Test] public void Build_ClassCastSpeedZero_Throws()               // ArgumentOutOfRangeException naming the class key
[Test] public void Build_EnemyCastSpeedZero_Throws()
[Test] public void Build_SkillKind_Copied()                        // replaces Build_CritStatsAndDamageKind_Copied's kind half
[Test] public void Convert_SkillKind()                             // replaces Convert_SkillDamageKind
[Test] public void ShippedSkills_KeepTheirKind()                   // every shipped skill asset still reads Physical (FormerlySerializedAs worked)
[Test] public void ShippedUnits_CastSpeed100()                     // warrior, rat, rat_king
```

- [ ] **Step 2: Run them, expect compile errors / failures** — `test run --mode editor` filtered to the touched fixtures (`unity-pipeline`).
- [ ] **Step 3: Implement** the rename (every reference; no alias left), the stat and the checks. A modifier `StatType` added at the end of the enum keeps every saved and serialized value.
- [ ] **Step 4: Run the touched fixtures, then the whole EditMode suite** — all green; open the shipped skill assets' YAML: still `DamageKind:` keys until Unity re-serializes them (that is fine; `FormerlySerializedAs` reads them). The M1 review renamed the keys to `Kind:` by hand.
- [ ] **Step 5: Commit** `feat: skill kind and cast speed (Plan 04 Task 1)`.

### Task 2: Swings: hits land at the impact

**Reviewers:** architecture, design, performance

**Files:**
- Create: `Sim/Units/LivingUnits.cs`, `Sim/Combat/SkillImpactSystem.cs`, `Sim/Combat/SkillHits.cs`
- Modify: `CombatComponents.cs` (`Swing`), `UnitComponents.cs` (`SkillUseResult.Swinging = 60`), `UnitFactory.cs` (`Swing`, disabled, in the unit's state set; removed with the unit components), `CombatRules.cs`, `SkillExecutionSystem.cs`, `UnitMovementSystem.cs`, `CharacterDecisionSystem.cs`, `EnemyDecisionSystem.cs`, `ManualCommandSystem.cs`, `EffectTickSystem.cs` and `CharacterDeathSystem.cs` (use `LivingUnits`)
- Modify: `ContentDefinitions.cs`, `ContentBlob.cs`, `ContentBlobBuilder.cs` (`ImpactTicks`: rejected below 0 or above the code constant `MaxImpactTicks` (a limit against overflow, not a tunable), and non-zero on a passive skill; the message names the skill key), `SkillAsset.cs` (`[Min(0)] public int ImpactTicks;` with a tooltip), `ContentAssetConverter.cs`
- Modify: shipped skills: `slash` 4, `bite` 4, `whirlwind` 6, `poison_bite` 6, `battle_cry` 5, `second_wind` 5; `drink_*` 0 (instant anyway); passives untouched. (Builder's starting values at the shipped `TicksPerSecond`; Yura tunes them in the assets.)
- Modify: `Tests/EditMode/Support/SimStateHasher.cs` (hash `Swing` of every unit: enabled, skill, target's `PersistentId`, start and impact ticks)
- Modify: `docs/design/combat.md` (hit timing: from Planned to the rule, each [builder] line of Global Constraints' hit timing written in tagged **[builder]**: ImpactTicks 0, items ignore it, standing still and no new action (potions too) while swinging, stats at the impact, an attack order doesn't cancel, `ImpactTicks` need not be below the cooldown (the next swing starts at the earliest in the tick after the impact), a swing is not saved (also in README section 5, Saving); "Every hit lands instantly" goes; the hit-frame line stays Planned until Task 9), design `README.md` systems table (combat.md no longer lists hit timing as planned), guidelines 4.2 (`LivingUnits` among the small structs), 4.3 (order: execution → impact; the swing rules; the system list)
- Test: `Tests/EditMode/Combat/SwingTests.cs` (new), `CombatRulesTests.cs`, `Tests/EditMode/Units/LivingUnitsTests.cs` (new), `ContentBlobTests.cs`

**Interfaces:**
- Consumes: `SkillKind`, `StatBlock.CastSpeed` (Task 1).
- Produces:
  - `public struct Swing : IComponentData, IEnableableComponent { public ContentId SkillId; public Entity Target; public ContentId ItemId; public uint StartTick; public uint ImpactTick; }` — enabled from its start until its impact is handled; presentation (Tasks 8–9) reads `StartTick`, `ImpactTick` and `Target`.
  - `public int CombatRules.CalculateImpactTicks(int baseImpactTicks, int speedPercent)` — 0 for 0, else `max(1, base * 100 / speed)`.
  - `public struct LivingUnits` built from `ComponentLookup<Team>` (read-only) and `ComponentLookup<Dead>` (read-only) plus the `EntityManager`: `bool IsAlive(Entity unit)` (has unit components, `Dead` disabled) and `bool IsAliveIn(Entity unit, int locationIndex)`.
  - `SkillBlob.ImpactTicks`, `SkillDefinition.ImpactTicks`, `SkillAsset.ImpactTicks`.
  - `SkillImpactSystem` (`SimActionGroup`, `[UpdateAfter(SkillExecutionSystem)]`, `[UpdateBefore(EffectTickSystem)]`).

- [ ] **Step 1: Write failing tests** (`SwingTests`, on `SimTestWorld` with `TestContent` where one skill gets `ImpactTicks = 3`; decisions disabled where the test sets intents)

```csharp
[Test] public void ImpactTicksZero_LandsInStartTick()                     // today's behavior, unchanged
[Test] public void Swing_LandsAtImpactTick_NotBefore()                    // health unchanged for 2 ticks, reduced on the 3rd
[Test] public void Swing_CooldownStartsAtStart()                          // SkillCooldown.ReadyTick == start + cooldown
[Test] public void AttackSpeed_ShortensBasicAndPhysicalSwing()            // AttackSpeed 200 → impact after 1 tick (3*100/200)
[Test] public void CastSpeed_ShortensMagicSwing()                         // Kind Magic, CastSpeed 300, AttackSpeed 100 → 1 tick
[Test] public void ImpactNeverBelowOneTick()                              // ImpactTicks 1, speed 1000 → 1 tick
[Test] public void ItemUse_Instant()                                      // a consumable with a use skill of ImpactTicks 3 heals in the start tick
[Test] public void TargetDiesBeforeImpact_NoHit_CooldownSpent()
[Test] public void TargetOutOfRangeAtImpact_NoHit()                       // target teleported away (LocalTransform) mid-swing
[Test] public void TargetRecalledBeforeImpact_NoHit()
[Test] public void AttackerDiesBeforeImpact_NoHit()
[Test] public void DiedMidSwing_NoHitAfterRejoin()                        // Swing removed with the unit; no request after the rejoin
[Test] public void RecalledMidSwing_NoHitAfterSentAgain()
[Test] public void ImpactTicksAboveCooldown_NextSwingAfterImpact()
// ContentBlobTests
[Test] public void Build_ImpactTicksOnPassive_Throws()
[Test] public void Build_ImpactTicksAboveMax_Throws()
[Test] public void ManualMoveCancelsSwing()                               // Swing disabled the tick the move is accepted; no hit
[Test] public void Swinging_StandsStill()                                 // PhysicsVelocity zero while Swing enabled, MoveIntent kept
[Test] public void Swinging_IntentRejected()                              // a second ActionIntent mid-swing → LastSkillResult.Swinging
[Test] public void Autobattle_AttacksAgainAfterSwing()                    // decisions on: two hits, one cooldown apart, none mid-swing
[Test] public void GroupSkill_HitsMembersAliveAtImpact()                  // a member that died mid-swing gets no buff
[Test] public void CritRolledAtImpact_SameSequenceAsBefore()              // ImpactTicks 0: the crit tests' fixed-seed results stand
[Test] public void Build_NegativeImpactTicks_Throws()
// CombatRulesTests: CalculateImpactTicks(0, 100) == 0, (4, 100) == 4, (4, 200) == 2, (4, 300) == 1, (1, 1000) == 1
// LivingUnitsTests: IsAlive false for Dead enabled, a destroyed entity, a character in the hub; IsAliveIn false for another location
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
  - `SkillExecutionSystem` keeps its checks and order; for a usable intent it starts the cooldown, uses the item, sets `Swing` (impact = tick + impact ticks; 0 when the intent has an item) and enables it; it no longer creates requests. A unit with `Swing` enabled gets `SkillUseResult.Swinging` and no new swing.
  - `SkillImpactSystem` takes every living unit whose enabled `Swing` has `ImpactTick <= tick`, by `PersistentId`; collects the targets again (the same rules `CollectTargets` has today, moved into `SkillHits` so both systems share them, checked through `LivingUnits`), rolls each target's crit and creates the damage, heal and effect requests (`SkillHits`), then disables `Swing`. Crits use the user's stats at the impact.
  - `UnitMovementSystem`: a unit with `Swing` enabled gets zero velocity. Both decision systems issue no `ActionIntent` to a swinging unit. `ManualCommandSystem` disables `Swing` when it accepts a move request (not an attack request, not a mode change).
  - `LivingUnits` replaces the three existing copies; behavior there stays exactly as tested today.
- [ ] **Step 4: Run `SwingTests`, `CombatRulesTests`, `LivingUnitsTests`, then the whole EditMode suite** (the integration hash tests must stay green: same seed same hash, observed group changes nothing).
- [ ] **Step 5: Performance:** run `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Performance` (editor closed; otherwise list it as pending in the report) and report the three tick tests (`ManyLocations_500Units_TickUnderCeiling`, `WalledLocations_500Units_TickUnderCeiling`, `OneCrowdedLocation_200Units_TickUnderCeiling`) against the numbers measured in guidelines section 6. Run `tools/run-balance-report.ps1` too and report the deltas of gold, experience and deaths per hour to Yura (wasted swings and standing still change them).
- [ ] **Step 6: Commit** `feat: swings, hits land at the impact (Plan 04 Task 2)`.

### Task 3: Hit and heal events, damage and heal numbers

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `CombatComponents.cs` (`DamageRequest.IsCritical`; `HitEvent`), `SkillHits.cs` (sets `IsCritical`), `ApplyDamageSystem.cs` (one `HitEvent` with `SimEvent` per applied damage request, one `HealEvent` per heal that restored at least 1 HP, through its command buffer)
- Import: TextMeshPro essential resources (`Assets/TextMesh Pro/`) with a throwaway batchmode script (`AssetDatabase.ImportPackage` on the package's `TMP Essential Resources.unitypackage`; check the path with `unity docs` for com.unity.ugui 2.6), deleted afterwards. Use the `optimize-text-mesh-pro` skill for the font asset settings (one SDF font, no fallbacks).
- Create: `Presentation/ViewPool.cs` (the pool and destroy rule extracted from `EntityViewSet`, which now uses it), `Presentation/Hits/HitNumberView.cs`, `Presentation/Hits/HitNumbers.cs`
- Modify: `Pit.Presentation.asmdef` (+ `Unity.TextMeshPro`), `PresentationConfig.cs` + asset (`NumberFont`, `EnemyHitColor`, `EnemyCritColor`, `CharacterHitColor`, `HealColor`, `NumberSize` (screen tiles), `CritNumberScale`, `NumberRise` (screen tiles), `NumberSeconds`), `PresentationInstaller.cs`, `PresentationLoop.cs` (after `UnitViews.Sync`)
- Modify: `docs/design/combat.md` (crit numbers: built; every hit shows its damage, damage over time too; every heal shows what it restored), `interface-and-graphics.md` (numbers rise and fade; **[Yura, 2026-12-07]** colors: damage to an enemy white, a crit on an enemy orange, damage to a character red, healing green; **[builder]** a crit is bigger on either side (a crit on a character stays red), a heal on an enemy is green too, a heal at full health shows nothing; the colors themselves are the `PresentationConfig` fields), guidelines 4.5 (HitEvent among events), 5 (`ViewPool`, `HitNumbers`)
- Test: `Tests/EditMode/Combat/HitEventTests.cs`, `Tests/EditMode/Presentation/HitNumbersTests.cs`

**Interfaces:**
- Produces:
  - `public struct HitEvent : IComponentData { public Entity Target; public Entity Source; public int Amount; public bool IsCritical; public TeamKind TargetTeam; public int LocationIndex; public float2 Position; }` — `Position` is the target's world position at the hit, like `UnitDiedEvent`; `TargetTeam` because a killed enemy is destroyed before presentation reads the event.
  - `public struct HealEvent : IComponentData { public Entity Target; public int Amount; public int LocationIndex; public float2 Position; }` — `Amount` is the HP actually restored (never above max HP).
  - `public sealed class ViewPool<TView> : IDisposable where TView : class, IView` — `ViewPool(Func<TView> create)`, `TView Get()`, `void Release(TView view)`; `Dispose` destroys every view (the existing destroy rule: skip objects already gone, `Destroy` in play mode, `DestroyImmediate` outside).
  - `public sealed class HitNumbers : IDisposable` — `void Sync(float now)`; `int ActiveCount { get; }` (for tests).

- [ ] **Step 1: Write failing tests**

```csharp
// HitEventTests (SimTestWorld)
[Test] public void AppliedHit_EmitsEventWithAmountAndLocation()
[Test] public void CritHit_EventIsCritical()                    // crit chance 1000
[Test] public void DamageOverTime_EmitsEventNotCritical()
[Test] public void HitOnDeadTarget_NoEvent()                    // ApplyDamageSystem skips it, so no event
[Test] public void HitAndHealEvents_GoneNextTick()               // both carry SimEvent, so SimClockSystem destroys them with the other events
[Test] public void Heal_EmitsEventWithRestoredAmount()          // 30 missing HP, heal 50 → Amount 30
[Test] public void HealAtFullHealth_NoEvent()
// HitNumbersTests (PresentationRig)
[Test] public void NewTick_ShowsNumberPerHitOfWatchedLocation()
[Test] public void HitInOtherLocation_NoNumber()
[Test] public void HitOnEnemy_EnemyHitColor()
[Test] public void CritOnEnemy_BiggerAndEnemyCritColor()        // scale == CritNumberScale × normal
[Test] public void HitOnCharacter_CharacterHitColor()           // a crit on a character: CharacterHitColor, bigger
[Test] public void Heal_HealColor()
[Test] public void SameTickTwice_NoDuplicate()                  // two frames, no new tick → still one number
[Test] public void SeveralTicksInOneFrame_OnlyNewestTickNumbers()
[Test] public void Number_RisesFadesAndIsReleasedAfterNumberSeconds()
[Test] public void LocationSwitch_ReleasesNumbers()
[Test] public void HubView_NoNumbers()
[Test] public void Number_StartsAtTargetsDrawnPosition()        // UnitViews.TryGetViewPosition when the target has a view, else Position
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** `HitNumbers` reads `HitEvent` and `HealEvent` with read-only queries on a new tick, filters by the watched location index, takes a `HitNumberView` (a `TextMeshPro` on the `Overlay` layer) from its `ViewPool`, and moves and fades active numbers every frame. `ReadOnlyPresentationTests` stays green.
- [ ] **Step 4: Run the new fixtures, the presentation fixtures and the whole EditMode suite.**
- [ ] **Step 5: Smoke:** `tools/run-editmode-tests.ps1 -Platform PlayMode` (editor closed) and attach the screenshot with numbers to the report; otherwise pending.
- [ ] **Step 6: Commit** `feat: hit and heal events, damage and heal numbers (Plan 04 Task 3)`.

### Task 4: Display settings: damage and heal numbers on or off

**Reviewers:** architecture, design

Yura (2026-12-07): the player can switch the damage and heal numbers off. The settings window comes with Plan 05; until then the debug panel holds the two switches. **[builder]** Two separate switches (damage numbers, heal numbers), both on by default; settings are saved in their own file apart from the game save (as the design already says for path display), so they survive a new game and a broken save.

**Files:**
- Create: `Presentation/Settings/DisplaySettings.cs`, `Presentation/Settings/ISettingsStore.cs`, `App/SettingsStore.cs` (DevTools reaches the store through `ISettingsStore`, so it never references `Pit.App`)
- Modify: `HitNumbers.cs` (shows a kind only while its switch is on; switching a kind off releases its active numbers), `PresentationInstaller.cs` / `PitLifetimeScope.cs` (the settings instance and the store, the file in the directory `SaveLocation` picks, so `-pitSaveDir` covers it), `DevTools` (`PanelLayout`, `DebugPanel`: two toggles "Damage numbers", "Heal numbers"; each change is one call to `DisplaySettings` and one save)
- Modify: interface-and-graphics.md (a "Settings" part: **[Yura, 2026-12-07]** damage and heal numbers can be switched off; **[builder]** two switches, on by default, saved apart from the game save in `settings.json`, set from the debug panel until the settings window), design README section 5 (Saving: settings are a separate file), guidelines 5 (settings: a plain presentation class, persisted by `SettingsStore` in `Pit.App`; presentation never reads the file itself)
- Test: `Tests/EditMode/Presentation/DisplaySettingsTests.cs`, `Tests/EditMode/App/SettingsStoreTests.cs`, `Tests/EditMode/DevTools/` (the toggles)

**Interfaces:**
- Consumes: `HitNumbers` (Task 3), `SaveLocation` (Plan 03).
- Produces:
  - `public sealed class DisplaySettings` — `bool ShowDamageNumbers { get; set; } = true`, `bool ShowHealNumbers { get; set; } = true`; no change events: readers poll it each frame (`HitNumbers.Sync`).
  - `public interface ISettingsStore` (namespace `Pit.Presentation.Settings`) — `void Save(DisplaySettings settings)`; registered by `PitLifetimeScope` as the `SettingsStore`.
  - `public sealed class SettingsStore : ISettingsStore` (namespace `Pit.App`) — `SettingsStore(string path)`, `void Load(DisplaySettings settings)` (a missing file leaves the defaults; an unreadable one logs a warning, keeps the defaults and is replaced on the next save), `void Save(DisplaySettings settings)` (copies the switches into a private `[Serializable]` record with public fields, since `JsonUtility` skips properties, and writes it to `settings.json` through a `.tmp` file and a replace). Plan 05's path display setting is stored here too.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void DamageNumbersOff_HitShowsNoNumber()
[Test] public void HealNumbersOff_HealShowsNoNumber_DamageStillShown()
[Test] public void SwitchingOff_ReleasesActiveNumbersOfThatKind()
[Test] public void Settings_RoundTrip()                          // save, load into a fresh instance: same switches
[Test] public void MissingFile_Defaults()
[Test] public void BrokenFile_DefaultsAndWarning()
[Test] public void SettingsFile_InTheSaveDirectory_NotTheSave()   // next to save.json, never inside it
[Test] public void PanelToggle_ChangesAndSavesSetting()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** The settings load once at start, before the first presentation frame.
- [ ] **Step 4: Run the new fixtures, the presentation and DevTools fixtures and the whole EditMode suite; the PlayMode smoke test through the script** (editor closed; otherwise pending).
- [ ] **Step 5: Commit** `feat: switch damage and heal numbers off (Plan 04 Task 4)`. M1's PR follows (whole-PR review: architecture, design, performance).

---

## M2 — painted maps

### Task 5: Content assets in their own assembly, one catalog

**Reviewers:** architecture, design

**Files:**
- Move (`git mv` with `.meta`): `Scripts/Authoring/ContentAssets/*` → `Scripts/ContentAssets/`; namespace `Pit.ContentAssets`
- Create: `Scripts/ContentAssets/Pit.ContentAssets.asmdef` (references `Pit.Sim`, `Unity.Mathematics`; no Entities.Hybrid), `csc.rsp` (`-nullable:enable`), `ContentCatalog.cs`
- Create: `Assets/_Pit/Content/ContentCatalog.asset` holding the list now on `ContentCatalogAuthoring.Assets` (same order: locations register in list order)
- Modify: `ContentCatalogAuthoring.cs` (`public ContentCatalog Catalog`; `DependsOn` the catalog and each listed asset), `SubScenes/Simulation.unity` (the field set), `Pit.Authoring.asmdef`, `Pit.Presentation.asmdef`, tests asmdef (+ `Pit.ContentAssets`)
- Create: `Presentation/ContentAssetIndex.cs`; modify `PitLifetimeScope.cs` (serialized `ContentCatalog` field, registered as an instance), `Main.unity` (field set), `PresentationInstaller.cs`
- Modify: `ContentAssetConverterTests`, `BalanceReport` and every test reading `ContentCatalogAuthoring.Assets` (read `Catalog.Assets`)
- Modify: guidelines 2 (assembly list and dependency rules: `Pit.ContentAssets` is referenced by `Pit.Authoring` and `Pit.Presentation`; nothing in it bakes), 4.6 (one catalog; presentation reads looks and maps through `ContentAssetIndex` only)
- Test: `Tests/EditMode/Presentation/ContentAssetIndexTests.cs`, `Tests/EditMode/Authoring/ContentCatalogTests.cs`
- (removed in the M2 review: `Catalog_SameAssetsAsBefore` and `Bake_FromCatalog_SameBlobAsBefore` verified the migration once and then pinned the catalog Yura is meant to edit; `ContentCatalogTests` now checks that the subscene bakes the shipped catalog and that it lists each asset once)

**Interfaces:**
- Produces:
  - `[CreateAssetMenu(menuName = "Pit/Content/Catalog")] public sealed class ContentCatalog : ScriptableObject { public List<ScriptableObject> Assets; }`
  - `public sealed class ContentAssetIndex` — constructed from `ContentCatalog`; `bool TryGetClass(ContentId id, out ClassAsset asset)`, `TryGetEnemy`, `TryGetItem`, `TryGetLocation` (key = asset name, id = `new ContentId(name)`).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Index_FindsEveryShippedAssetByItsContentId()     // for each catalog asset of the four kinds
[Test] public void Index_UnknownId_False()
[Test] public void Catalog_SameAssetsAsBefore()                     // the shipped catalog lists exactly the keys the authoring listed, in the same order (copy the list into the test before moving)
[Test] public void Bake_FromCatalog_SameBlobAsBefore()              // converter output of the catalog equals the definitions converted from the old list (keys, counts)
[Test] public void MainScene_ScopeHasCatalog()                      // MainSceneTests
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement** the move (no behavior change), the catalog and the index. Reopen `Simulation.unity` in a batchmode script to set `Catalog` (editor closed), or ask Yura to drag the asset in once if the editor must stay open.
- [ ] **Step 4: Run the whole EditMode suite** (everything that converts content).
- [ ] **Step 5: Commit** `refactor: content assets assembly and one catalog (Plan 04 Task 5)`.

### Task 6: Maps baked from a painted Tilemap

**Reviewers:** architecture, design

**Files:**
- Create: `Scripts/ContentAssets/LocationMap.cs`, `Scripts/Authoring/MapReader.cs`
- Modify: `LocationAsset.cs` (remove `Size`, `BlockedCells`; add `public LocationMap? Map;`), `ContentAssetConverter.cs` (fills `Size` and blocked cells from `MapReader`; a location without a map throws `ArgumentException` naming the key), `ContentCatalogAuthoring.cs` (`DependsOn` each location's map prefab)
- Create (throwaway batchmode script, deleted after): `Content/Locations/Maps/field_map.prefab`, `cellar_map.prefab`, `hub_map.prefab`, each a `Grid` (isometric, cell size (1, 0.5, 1)) with `LocationMap` and two `Tilemap` children `Ground` (the floor tile on every cell of the old `Size`) and `Walls` (the wall tile on every old blocked cell); renderer settings copied from `Main.unity`'s current tilemaps (Ground on `Ground`; Walls on `Units`, `Individual` mode, sort order `BottomLeft` as the scene's wall tilemap had). Before deleting the fields, copy each location's old `Size` and `BlockedCells` into the golden test.
- Modify: `ContentBlobBuilder.BuildLocation` (new check: the entry point inside the map on a walkable cell, the location key in the message; guidelines 4.6 lists it)
- Modify: world-and-locations.md (maps are painted: a cell is walkable when it has a ground tile and no wall tile; spawn points and the entry stay in the location asset), guidelines 4.6 (maps), `README.md` of design if its state line names hand-filled maps
- Test: `Tests/EditMode/Authoring/MapReaderTests.cs`, `ContentAssetConverterTests.cs`
- (removed in the M2 review: `ShippedMaps_BakeToTheOldGrids` verified the migration once and then pinned the painted layout Yura is meant to edit; the shipped maps keep their invariant tests: entries and spawn points walkable, every field cell reachable)

**Interfaces:**
- Produces:
  - `public sealed class LocationMap : MonoBehaviour { public Tilemap Ground = null!; public Tilemap Walls = null!; }` on the prefab's root (with its `Grid`).
  - `public sealed class MapReader` — `MapCells Read(LocationMap map, string locationKey)`; `public readonly struct MapCells { public int2 Size; public IReadOnlyList<int2> BlockedCells; }`. Size is (max x + 1, max y + 1) over the ground tiles; a cell inside it is blocked when it has no ground tile or has a wall tile; a tile at a negative cell or a wall outside the ground's size throws `ArgumentException` naming the key. Reads tiles with `HasTile` over `cellBounds` without compressing (the prefab asset is never modified).

- [ ] **Step 1: Write failing tests**

```csharp
// MapReaderTests (maps built in the test from Tilemaps under a Grid, destroyed in TearDown)
[Test] public void GroundOnly_AllWalkable_SizeFromMaxCell()
[Test] public void WallTile_Blocked()
[Test] public void HoleInGround_Blocked()
[Test] public void NegativeCell_Throws()
[Test] public void WallOutsideGround_Throws()
// ContentAssetConverterTests
[Test] public void ShippedMaps_BakeToTheOldGrids()        // field, cellar, hub: Size and blocked cells equal the copied old values
[Test] public void Location_WithoutMap_Throws()
[Test] public void Build_EntryOnBlockedCell_Throws()                 // new builder check
[Test] public void ShippedSpawnPointsAndEntries_OnWalkableCells()   // through the shipped catalog
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement** the reader and the converter change; generate the three prefabs; remove the old fields.
- [ ] **Step 4: Run the whole EditMode suite** (the balance and integration tests bake the shipped content).
- [ ] **Step 5: Commit** `feat: location maps painted as tilemaps (Plan 04 Task 6)`.

### Task 7: The painted map on screen and a palette to paint with

**Reviewers:** architecture, design, performance

Skills: `create-tile-palette-or-rule-tiles` (the palette; run its steps as a batchmode script, see Global Constraints).

**Files:**
- Modify: `MapView.cs` (instantiates the watched location's `LocationMap` prefab under `PresentationScene.MapRoot`, destroying the previous instance; nothing in the hub view or without content; frozen for a missing-content frame as today), `PresentationScene.cs` (`Transform MapRoot`; `FloorTilemap`, `WallTilemap` removed), `PresentationConfig.cs` + asset (`FloorTile`, `WallTile` removed), `Main.unity` (the two scene tilemaps removed, `MapRoot` under the `Grid`), `PresentationRig`, `MapViewTests`, `MainSceneTests`, `MissingContentTests`, `SliceSmokeTests`, `IsoProjectionTests` (whatever used the scene tilemaps)
- Create: `Art/Placeholders/Tiles/` (move `floor_tile.asset`, `wall_tile.asset` there; add `floor_dark_tile.asset`, `floor_light_tile.asset` from tinted copies of `floor.png`), `Art/Palettes/Placeholders.prefab` (a tile palette with the four tiles)
- Modify: guidelines 5 (the map paragraph: drawn by instantiating the painted prefab; how to paint a map: open the prefab, the palette, `Ground` for floor, `Walls` for walls), interface-and-graphics.md only if a visible rule changes (it does not: "the map is drawn" stays)
- Test: `Tests/EditMode/Presentation/MapViewTests.cs`, `Tests/EditMode/Content/LocationMapsTests.cs`

**Interfaces:**
- Consumes: `ContentAssetIndex.TryGetLocation` (Task 5), `LocationAsset.Map` (Task 6).
- Produces: `PresentationScene.MapRoot`; `MapView.Instance` (`LocationMap?`, the drawn map, for tests).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void WatchedLocation_DrawsItsMapPrefab()
[Test] public void LocationSwitch_DestroysOldMap()
[Test] public void HubView_NoMap()
[Test] public void MissingContentFrame_KeepsMap()                     // as MissingContentTests does today
[Test] public void EveryShippedMap_MatchesSceneGridAndLayers()        // isometric, cell size (1, 0.5, 1), Ground on Ground, Walls on Units in Individual mode with sort order BottomLeft (the scene wall tilemap's), references set (Task 7a extends it to Decor)
[Test] public void Palette_HasThePlaceholderTiles()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** The old `MapView` painting code goes. The prefab is instantiated once per location change, never per frame.
- [ ] **Step 4: Run the presentation fixtures and the whole EditMode suite; the PlayMode smoke test through the script** (editor closed; otherwise pending).
- [ ] **Step 5: Commit** `feat: draw the painted map, placeholder palette (Plan 04 Task 7)`. The report tells Yura how to paint: open `field_map.prefab`, Window → 2D → Tile Palette → `Placeholders`, pick the `Walls` tilemap, paint, save, press Play.

### Task 7a: Non-blocking decor layer and prop tiles

**Reviewers:** architecture, design

Added by Yura (2026-12-07) at the end of M2: bushes are painted as decor (drawn, never blocking), trees and fences as walls (whole-cell blockers).

Skills: `create-tile-palette-or-rule-tiles` (adding the tiles to the palette), `sprite-editor` (the pivots); both run as a batchmode script (see Global Constraints).

**Files:**
- Modify: `LocationMap.cs` (`public Tilemap Decor = null!;`), `TestMaps` (a `Decor` tilemap, `PaintDecor`); `MapReader` is unchanged (it never reads `Decor`)
- Create (throwaway batchmode script, deleted after): `Art/Placeholders/bush.png`, `tree.png`, `fence.png` (one cell wide, 64 px; pivot at the foot, the cell's center, as the wall's: 16 px up) and their tiles `Art/Placeholders/Tiles/bush_tile.asset`, `tree_tile.asset`, `fence_tile.asset` (no collider) on the `Placeholders` palette; a `Decor` child tilemap on `field_map`, `cellar_map` and `hub_map` (renderer as `Walls`: `Units`, `Individual`, sort order `BottomLeft`), with a few bushes on the field
- Modify: world-and-locations.md (decor is drawn and never blocks; anything blocking is painted on the wall layer and takes a whole cell; props larger than a cell are split per cell), guidelines 2 (file tree), 4.6 (maps) and 5 (the map paragraph, painting a map)
- Test: `MapReaderTests.cs`, `LocationMapsTests.cs`

**Interfaces:**
- Produces: `LocationMap.Decor` (`Tilemap`), drawn with the rest of the prefab by `MapView`; never read by the bake.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void DecorTile_StaysWalkable()                         // decor on ground, on a wall and outside the ground: size and blocked cells unchanged
[Test] public void EveryShippedMap_MatchesSceneGridAndLayers()        // extended: Decor set, a child at the origin, on Units in Individual mode with sort order BottomLeft
[Test] public void Palette_HasThePlaceholderTiles()                   // extended: bush, tree and fence tiles
[Test] public void PropTiles_StandOnTheirCellLikeTheWall()            // one cell wide, pivot at the wall's foot, white, no collider
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement**: the `Decor` field; generate the sprites, tiles, palette entries and `Decor` tilemaps.
- [ ] **Step 4: Run the whole EditMode suite; the PlayMode smoke test through the script.**
- [ ] **Step 5: Commit** `feat: decor layer and prop tiles (Plan 04 Task 7a)`. M2's PR follows (whole-PR review: architecture, design, performance). The report tells Yura how to paint decor (Tile Palette active target → `Decor`, the bush tile) and blockers (`Walls`, the tree or fence tile).

### Task 7b: Road, grass and fence tiles, prop sorting, a larger field

**Reviewers:** architecture, design, performance

Added by Yura (2026-12-07) after painting the field himself: a second fence tile for the map's y direction, a road tile and a few grass tiles slightly different in color (no see-through props for now); a farther tree must never be drawn over a nearer one; fences block; grass lies under every fence and tree; the field is enlarged and repainted with the new tiles.

**Root cause of what Yura saw (investigated before this task, his paint backed up to `TestResults/yura-paint-2026-12-07/`):** his 2 trees (cells (9,3), (9,4)) and 7 fences (cells (2..8, 7)) landed on the `Ground` tilemap. A tile there replaces the floor tile of its cell (no grass under it, the background shows), counts as walkable ground for `MapReader` (the fence does not block), and is drawn by a `Chunk`-mode renderer on the `Ground` sorting layer with sort order `BottomLeft`: inside a chunk, cells draw from the bottom-left, so the farther cell (9,4) is drawn after, over, the nearer (9,3). `Walls` and `Decor` already sort correctly (`Units` layer, `Individual` mode, the 2D renderer's custom transparency sort axis (0, 1, 0), prop pivots at the cell's center). So the fix is to make painting on the wrong tilemap impossible to miss, not to change sorting; the sorting settings are pinned by a test.

Skills: `create-tile-palette-or-rule-tiles`, `sprite-editor` (run as a batchmode script, see Global Constraints).

**Files:**
- Create: `Scripts/ContentAssets/MapTile.cs` (`public sealed class MapTile : Tile { public MapLayer Layer; }`, `public enum MapLayer { Ground, Walls, Decor }`); the existing placeholder tiles become `MapTile`s with their layer, keeping their GUIDs (so painted maps keep their references)
- Modify: `MapReader.cs` (reads Decor too; every painted tile must be a `MapTile` of its tilemap's layer, and every `Walls` or `Decor` tile must stand on a ground tile; otherwise `ArgumentException` naming the location, the cell, the tile and the tilemap), `LocationMap.cs` (doc comment), `TestMaps` (paints `MapTile`s)
- Create (throwaway batchmode script, deleted after): `Art/Placeholders/fence_y.png` (rails along the map's y axis; `fence.png` keeps x), `road.png`, `grass_a.png`, `grass_b.png`, `grass_c.png` (floor-shaped, subtle but visible hue/brightness steps) and their `MapTile`s `fence_y_tile` (Walls), `road_tile`, `grass_a_tile`, `grass_b_tile`, `grass_c_tile` (Ground) in `Art/Placeholders/Tiles/`, on the `Placeholders` palette. `floor_tile` and its shades stay (cellar and hub floors).
- Modify (same script): `field_map.prefab` repainted about twice the old area (24×24 → about 34×34): mixed grass variants, a road crossing it, tree groves, fence lines along both axes (Yura's fence row and trees kept, moved to `Walls`), bushes on `Decor`, stone walls kept or redrawn, grass under every prop; `field.asset` spawn points spread over the larger map, the entry on a walkable cell
- Modify: world-and-locations.md (a map's tiles belong to one layer each and walls and decor stand on ground [builder]), guidelines 4.6 (the new bake checks) and 5 (painting a map: which tiles go on which tilemap, what the bake reports)
- Test: `MapReaderTests.cs`, `LocationMapsTests.cs`, a nav-grid or pathfinder test for a fence line

Follow-up (Yura, 2026-12-07): the field has 12 rat spawn points, restoring the old enemy density on the larger map.

**Interfaces:**
- Produces: `MapTile` (`Layer`), `MapLayer`; `MapReader.Read` rejects a misplaced tile and a wall or decor tile without ground under it.

- [ ] **Step 1: Write failing tests**

```csharp
// MapReaderTests
[Test] public void PropTileOnGround_Throws()                    // message names the location, the cell, the tile and "Ground"
[Test] public void FloorTileOnWalls_Throws()
[Test] public void PlainTile_Throws()                            // a Tile that is not a MapTile, on any tilemap
[Test] public void WallWithoutGround_Throws()                   // inside the ground's size, on a hole
[Test] public void DecorWithoutGround_Throws()
// LocationMapsTests
[Test] public void EveryShippedMap_GroundUnderEveryPropAndWall()
[Test] public void EveryShippedTile_IsAMapTileOnItsOwnLayer()    // the palette's tiles and every painted cell of every shipped map
[Test] public void PropSorting_NearerCellDrawnOver()            // pins the 2D renderer's sort mode CustomAxis and axis (0, 1, 0), Walls/Decor Individual on Units, unit bodies on Units; of two adjacent cells the one lower on screen sorts later
[Test] public void Palette_HasThePlaceholderTiles()            // extended: fence_y, road, grass_a/b/c
[Test] public void PropTiles_StandOnTheirCellLikeTheWall()      // extended: fence_y_tile
[Test] public void GrassShades_TintedCopiesOfTheFloorShape()    // distinct sprites, same rect, ppu and pivot as the floor
// navigation
[Test] public void FenceLine_StraightAndDiagonal_CannotBeCrossed() // no path from one side to the other through a fence line along x, along y and on a map diagonal
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement** `MapTile`, the reader checks, the tiles and the repainted field.
- [ ] **Step 4: Run the whole EditMode suite; the stress/performance tests and the balance report through the `tools/` scripts (report the deltas); the PlayMode smoke test through the script with a screenshot of the new field.**
- [ ] **Step 5: Commit** `feat: road, grass and fence tiles, prop sorting, larger field (Plan 04 Task 7b)`.

---

## M3 — characters

### Task 8: Looks, facing and the frame player (idle, walk)

**Reviewers:** architecture, design, performance

Skills: `sprite-editor` (pivots, filtering, through the batchmode script).

**Files:**
- Create: `ContentAssets/SpriteClip.cs`, `ContentAssets/BodyLook.cs`; modify `ClassAsset.cs`, `EnemyAsset.cs` (`public BodyLook Look = new BodyLook();`)
- Create: `Presentation/Units/Facing.cs`, `Presentation/Units/ClipPlayer.cs`
- Modify: `UnitView.cs` (body renderer under a `Layers` transform with a `SortingGroup` on the `Units` layer; facing, animation, clip start time, the look it shows), `UnitViewFactory.cs` (the body is drawn at its sprite's own size, no footprint scaling; the health bar sits `HealthBarOffset` above the top of the look's first idle front frame), `UnitViews.cs` (picks the look by `Character.ClassId` / `EnemyUnit.DefinitionId` through `ContentAssetIndex`, the facing from the drawn movement, the clip from moving or not), `PresentationConfig.cs` + asset (`UnitSprite`, `CharacterColor`, `EnemyColor` removed; `FallbackLook`: a `BodyLook` for content without one or with an incomplete clip (no frames, front and back of different lengths, a hit frame outside the attack clip: that clip comes from the fallback, logged once per look); `MoveThreshold`: the screen distance per tick under which a unit counts as standing)
- Create (throwaway batchmode script, deleted after): placeholder sheets in `Art/Placeholders/Units/` for `warrior`, `rat`, `rat_king`: idle 2 frames, walk 4, attack 4 (hit frame 2), die 3, front and back; pivot at the feet (bottom center), the PPU of the existing placeholders (64), point filtering; the body as wide as the projected footprint of the asset's `BodyRadius` (keeps Plan 03's "bodies that touch touch on screen" for placeholders); fill the three assets' looks
- Modify: interface-and-graphics.md, new rules tagged **[builder]** (character graphics: 2 drawn directions mirrored; facing follows movement, and the target while attacking; a standing unit keeps its last facing; the clip set), guidelines 5 (looks, the frame player, sprite size rule replacing footprint scaling)
- Test: `Tests/EditMode/Presentation/FacingTests.cs`, `ClipPlayerTests.cs`, `UnitViewsTests.cs`, `Tests/EditMode/Content/LooksTests.cs`

**Interfaces:**
- Produces:
  - `[Serializable] public sealed class SpriteClip { public Sprite[] Front = Array.Empty<Sprite>(); public Sprite[] Back = Array.Empty<Sprite>(); [Min(0.01f)] public float FramesPerSecond = 8f; }`
  - `[Serializable] public sealed class BodyLook { public SpriteClip Idle, Walk, Attack, Die; [Min(0)] public int AttackHitFrame; public Color Tint = Color.white; }`
  - `public enum Facing { FrontRight, FrontLeft, BackRight, BackLeft }` and `public readonly struct FacingRules` with `Facing From(Vector2 screenDelta, Facing previous, float threshold)` (x ≥ 0 right, y > 0 back; under the threshold the previous one), `bool IsMirrored(Facing)`, `bool IsBack(Facing)`.
  - `public readonly struct ClipPlayer` with `int LoopFrame(int frameCount, float framesPerSecond, float elapsed)` and `int OnceFrame(int frameCount, float framesPerSecond, float elapsed)` (holds the last frame); Task 9 adds the attack timing.
  - `UnitView.Facing`, `UnitView.Clip` (`UnitClip { Idle, Walk, Attack, Die }`), `UnitView.ClipStart` (seconds).

- [ ] **Step 1: Write failing tests**

```csharp
[TestCase(1f, -1f, Facing.FrontRight)] [TestCase(-1f, -1f, Facing.FrontLeft)]
[TestCase(1f, 1f, Facing.BackRight)]  [TestCase(-1f, 1f, Facing.BackLeft)]
public void Facing_FromScreenDelta(float x, float y, Facing expected)
[Test] public void Facing_BelowThreshold_KeepsPrevious()
[Test] public void LoopFrame_Wraps()                           // 4 frames at 8 fps: 0.5 s → frame 0, 0.375 s → 3
[Test] public void OnceFrame_HoldsLast()
[Test] public void WalkingUnit_PlaysWalk_StandingUnit_PlaysIdle()
[Test] public void MovingLeft_Mirrored_UsesFrontOrBackSprites()  // root x scale -1, Back sprites when moving up
[Test] public void EnemyAndCharacter_UseTheirContentLooks()
[Test] public void NoLook_UsesFallbackLook()
[Test] public void IncompleteLook_UsesFallbackClip()
[Test] public void PooledView_StartsIdle()                     // a released walking view taken by another unit shows its look, idle, frame 0
[Test] public void EveryShippedClassAndEnemy_HasCompleteLook()  // every clip has front and back frames of equal count; hit frame inside the attack clip
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** A sprite is written only when the frame, facing or look changes (the view remembers them, as it does its position). `WorldPointer` picking stays radius based.
- [ ] **Step 4: Run the presentation fixtures and the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: unit looks, facing, idle and walk (Plan 04 Task 8)`.

### Task 9: Attack timed to the impact, death

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `ClipPlayer.cs` (`AttackFrame`), `UnitViews.cs` (reads `Swing` read-only: a new `StartTick` starts the attack clip, facing toward the target's newest position; reads `UnitDiedEvent` of the watched location on a new tick: the victim's view becomes a corpse instead of being released), `UnitView.cs` (the swing it plays), `PresentationConfig.cs` + asset (`CorpseSeconds`: how long a corpse lies after its die clip; `CorpseFadeSeconds`)
- Modify: interface-and-graphics.md, new rules tagged **[builder]** (every swing plays the attack clip, buffs and self-heals too; the attack clip's hit frame meets the impact; a fallen unit plays its die clip where it fell and fades; presentation only, the death plan changes characters), combat.md (hit timing: "the impact is the hit frame" now built), guidelines 5
- Test: `ClipPlayerTests.cs`, `UnitViewsTests.cs`

**Interfaces:**
- Consumes: `Swing` (Task 2), `UnitDiedEvent`, `BodyLook.AttackHitFrame` (Task 8).
- Produces: `int ClipPlayer.AttackFrame(int frameCount, int hitFrame, float framesPerSecond, float elapsed, float secondsToImpact)` — frames before the hit frame are spread evenly over `secondsToImpact` (the hit frame shows exactly at it), the rest play at `framesPerSecond`, then the clip ends (returns -1, the view goes back to idle or walk). `UnitViews.CorpseCount` (tests).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void AttackFrame_HitFrameAtImpact()               // 4 frames, hit 2, 0.4 s to impact: 0.0 → 0, 0.2 → 1, 0.4 → 2
[Test] public void AttackFrame_AfterHit_PlaysAtClipRate_ThenEnds()
[Test] public void Swing_StartsAttackClip_FacingTarget()
[Test] public void SameSwing_NotRestarted()                     // frames of one swing keep the clip time
[Test] public void ImpactTicksZero_NoAttackClipNeeded()         // a swing never seen enabled plays nothing, no error
[Test] public void UnitDied_ViewBecomesCorpse_PlaysDieThenFadesThenReleased()
[Test] public void DiedInSkippedTick_ViewReleasedWithoutCorpse()
[Test] public void LocationSwitch_ReleasesCorpses()
[Test] public void Corpse_NotPickable()                         // WorldPointer ignores corpses (they are not in UnitViews.Visible)
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Corpses read nothing from the world after their entity is gone (guidelines 5).
- [ ] **Step 4: Run the presentation fixtures, the whole EditMode suite and the PlayMode smoke test** (script, editor closed; otherwise pending).
- [ ] **Step 5: Commit** `feat: attack clip timed to the impact, death clip (Plan 04 Task 9)`.

### Task 10: Equipment drawn on characters

**Reviewers:** architecture, design, performance

**Files:**
- Create: `ContentAssets/GearLook.cs`; modify `ItemAsset.cs` (`public GearLook Look = new GearLook();`, used only by main-slot equipment)
- Create: `Presentation/Units/UnitLayers.cs`
- Modify: `UnitView.cs`, `UnitViewFactory.cs` (six layer renderers under `Layers`, hidden by default), `UnitViews.cs` (reads `EquipmentSlot` read-only; re-reads a chunk's equipment only when `chunk.DidChange(ref equipmentHandle, lastSyncVersion)` (`lastSyncVersion` = `EntityManager.GlobalSystemVersion` at the previous sync; https://docs.unity3d.com/Packages/com.unity.entities@6.6/api/Unity.Entities.ArchetypeChunk.DidChange.html) or for a view just taken; layers play the body's clip frame), `PresentationConfig.cs` + asset (`FrontLayerOrder`, `BackLayerOrder`: arrays of `UnitLayer`, bottom first)
- Modify: interface-and-graphics.md, new rules tagged **[builder]** (the six layers and their order; a two-handed weapon is drawn on the main hand layer; a one-handed weapon in the off hand (dual wield) uses its look's off-hand clips; an item without a look, or with clips that don't match the body's frame counts, is not drawn), items-and-enhancement.md only if a visible rule changes, guidelines 5
- Test: `Tests/EditMode/Presentation/UnitLayersTests.cs`, `UnitViewsTests.cs`, `LooksTests.cs`

**Interfaces:**
- Consumes: `ContentAssetIndex.TryGetItem` (Task 5), the frame player (Tasks 8–9), `EquipmentLayout` (slots 0–5 are MainHand, OffHand, Helmet, Armor, Gloves, Boots).
- Produces:
  - `[Serializable] public sealed class GearClips { public SpriteClip Idle, Walk, Attack, Die; }` and `[Serializable] public sealed class GearLook { public GearClips Worn = new GearClips(); public GearClips OffHand = new GearClips(); public Color Tint = Color.white; }` — `OffHand` is used only by a one-handed weapon in the off hand.
  - `public enum UnitLayer { Body, MainHand, OffHand, Helmet, Armor, Gloves, Boots }` (appearance layers of the character editor append later).
  - `public sealed class UnitLayers` — `void Apply(UnitView view, DynamicBuffer<EquipmentSlot> equipment)` (sets each layer's look or hides it), `void Order(UnitView view, Facing facing)` (sorting orders from the config arrays).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void EquippedItems_DrawnOnTheirLayers()
[Test] public void EmptySlot_LayerHidden()
[Test] public void ItemWithoutLook_LayerHidden()
[Test] public void Layers_PlayTheBodysFrame()                   // same frame index as the body in walk and attack
[Test] public void FacingBack_UsesBackLayerOrder()              // e.g. the shield behind the body
[Test] public void FieldEquip_RedrawsLayer()                    // equip in a location; the next frame shows it
[Test] public void PooledView_OtherCharacter_ShowsItsGear()
[Test] public void Enemy_NoGearLayers()
[Test] public void UnchangedEquipment_NotReread()               // DidChange false → Apply not called (a counting seam on UnitLayers)
[Test] public void OffHandWeapon_UsesOffHandLook()
[Test] public void GearWithFewerFrames_LayerHidden()               // logged once
[Test] public void EveryShippedGearLook_MatchesTheHumanoidRig()  // every main-slot item's look: its Worn clips (and OffHand clips for every one-handed weapon) have the same frame counts per clip and direction as the warrior's body
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the presentation fixtures and the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: equipment drawn on characters (Plan 04 Task 10)`.

### Task 11: Shipped looks, atlas, measured

**Reviewers:** architecture, design, performance

Skills: `manage-sprite-atlas` (V2 atlas, batchmode), `sprite-editor` (slicing and pivots, through the batchmode script).

**Files:**
- Create (throwaway batchmode script, deleted after): `Art/Placeholders/Gear/` one placeholder sheet per drawn slot kind (one-handed weapon with its off-hand clips, two-handed weapon, shield, helmet, armor, gloves, boots; armor, gloves and boots for the three new items below) on the humanoid rig of Task 8, drawn white so an item's `Tint` colors it; fill the look of every shipped main-slot item (`rusty_sword`, `iron_sword`, `long_sword`, `great_axe`, `wooden_shield`, `leather_cap`, `iron_helmet`, `cloth_armor`, `cloth_gloves`, `cloth_boots`, and any other main-slot item in the catalog) with its kind's sheet and a tint of its own
- Create: placeholder gear items (Yura, 2026-12-07) `cloth_armor` (Armor), `cloth_gloves` (Gloves), `cloth_boots` (Boots) in `Content/Items/`, modeled on `leather_cap` (starting rank, rarity, a small `Defense`/`MaxHp` modifier, the same kind of price; Yura tunes them), listed in `ContentCatalog` and sold by `general_store`; update any test that counts shipped items or shop entries, and items-and-enhancement.md / economy.md where they list the shipped gear or the shop's goods
- Create: `Art/Placeholders/UnitsAtlas.spriteatlasv2` (unit and gear sheets; packing on for players; the project's sprite packer mode left as it is if already enabled)
- Modify: `Tests/EditMode/Performance/StressTests.cs` (the 250-view sync test now with the warrior's look, four gear layers and walking: still under 2 ms; prints the numbers)
- Create: a wall- and decor-dense test map (M2 review: walls and decor render in `Individual` mode, so every painted tile is a sprite sorted each frame; at least the shipped field's prop density, 165 Walls and Decor tiles over 34×34 after Task 7b, or the shipped `field_map` itself) and a `[Category("Performance")]` PlayMode test in `Tests/PlayMode/` that draws it with 250 units and measures the frame time in a rendered run through `tools/run-editmode-tests.ps1 -Platform PlayMode` (that run does not pass `-nographics`; EditMode runs neither render nor sort); its ceiling and the measured numbers go into guidelines 6
- Modify: `Tests/PlayMode/SliceSmokeTests.cs` (asserts that the hero's view draws the warrior's look, not the fallback; a new hire wears nothing, so gear is covered by Task 10's EditMode tests)
- Modify: design README state line (Plan 04 done), interface-and-graphics.md (placeholders cover every shipped class, enemy and main-slot item), guidelines 6 (the measured numbers), `docs/plans/roadmap.md` and this plan's Status (in the milestone PR, last change)
- Test: `LooksTests.cs`, `StressTests.cs`, `SliceSmokeTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void ShippedGear_CoversAllSixDrawnSlots()          // weapon, shield, helmet, armor, gloves, boots each have a shipped item
[Test] public void GeneralStore_SellsTheClothSet()
[Test] public void EveryShippedMainSlotItem_HasCompleteGearLook()   // Worn clips; OffHand clips too for every one-handed weapon
[Test] public void UnitSheets_InTheAtlas()                       // every look sprite is packed by UnitsAtlas
[Test] public void SyncViews_250_WithLayersAndAnimation_UnderCeiling()   // [Category("Performance")]
[UnityTest] public IEnumerator WallDenseMap_250Units_FrameUnderCeiling()  // PlayMode, rendered: the wall- and decor-dense map, 250 units; prints the average and worst frame
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Generate the sheets and the atlas; fill the looks.**
- [ ] **Step 4: Run the whole EditMode suite, `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Performance` and `-Platform PlayMode`** (editor closed). A ceiling missed goes to Yura with the profile before anything is optimized.
- [ ] **Step 5: Commit** `feat: shipped placeholder looks and atlas (Plan 04 Task 11)`. M3's PR follows; then the whole-`main` review by every role.

### Task 11a: Bigger, finer unit looks; shield in front when facing front

**Reviewers:** architecture, design, performance

Skills: `sprite-editor` (slicing, pivots, PPU, through the batchmode script), `manage-sprite-atlas` (the atlas keeps every sheet).

Yura's answers to M3's report (2026-12-08): units should look bigger and finer without changing their physical size, and the shield is drawn in front of the body when the unit faces front.

**Files:**
- Create (throwaway batchmode script, deleted after): every placeholder unit sheet (`Art/Placeholders/Units/`: `warrior`, `rat`, `rat_king`, `generic`) and gear sheet (`Art/Placeholders/Gear/`) regenerated at twice the pixel resolution with 128 pixels per unit (one pixel-art cell keeps its world size, the art gets twice the detail), point filtering, pivot at the feet, frames still cut at the top of the body (the warrior's keep room for a helmet) so the health bar sits right. Humanoid and rat bodies are drawn about 1.5 times as wide on screen as the projected footprint of their `BodyRadius`; `rat_king` is drawn about twice the size of a `rat` (its `BodyRadius` stays). Gear sheets keep matching the humanoid rig (frame counts per clip and direction, the same frame size and pivot as the warrior). The looks of the shipped classes, enemies and items keep pointing at the regenerated sprites; `UnitsAtlas` still packs them all. The 64-PPU map tiles stay as they are.
- Unchanged: colliders, `BodyRadius`, pathing, picking (`WorldPointer`'s body-wide circle).
- Modify: `Assets/_Pit/Presentation/PresentationConfig.asset` `FrontLayerOrder` (off hand above the body, armor, gloves, boots and helmet; main hand stays on top); `BackLayerOrder` keeps the off hand under the body
- Modify: `Tests/EditMode/Content/LooksTests.cs` (the size check: a body sheet is wider than its projected footprint, about 1.5 times; `rat_king` about twice a `rat`; every sheet at 128 PPU), `UnitLayersTests.cs`
- Modify: interface-and-graphics.md ("a body is drawn as wide as the footprint, bodies that touch touch on screen" becomes: the look is drawn larger than the body, feet on the body's center; overlapping sprites in a crowd are expected; the shield in front of the body facing front and behind it facing back, replacing "items over the body"), guidelines 5 (the same size rule), guidelines 6 (the 250-view and rendered numbers, re-measured if they change)
- Test: `LooksTests.cs`, `UnitLayersTests.cs`, `UnitSheets_InTheAtlas`, the 250-view performance tests, the rendered PlayMode test

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FacingFront_ShieldOverBody()                // shipped config: OffHand sorts above Body, Armor, Gloves, Boots, Helmet; MainHand on top
[Test] public void FacingBack_ShieldUnderBody()
[Test] public void ShippedBodies_DrawnLargerThanTheirFootprint()  // about 1.5x the projected footprint
[Test] public void RatKing_DrawnAboutTwiceARat()
[Test] public void UnitAndGearSheets_At128PixelsPerUnit()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Regenerate the sheets (editor closed), re-fill the looks if sprite references change, change the layer order.**
- [ ] **Step 4: Run the whole EditMode suite, `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Performance` and `-Platform PlayMode`** (editor closed).
- [ ] **Step 5: Commit** `feat: bigger finer unit looks, shield in front (Plan 04 Task 11a)`.

### Task 11b: Starting body armor, a stronger rat king, copper ring in the shop

**Reviewers:** architecture, design

Yura's answers to M3's report (2026-12-08).

**Files:**
- Modify: `ContentAssets/ClassAsset.cs` (`public List<ItemAsset> StartingGear = new List<ItemAsset>();` with a tooltip: main-slot equipment a new character of this class starts wearing), the content converter and `ContentDefinitions.cs` / `ContentBlob.cs` / `ContentBlobBuilder.cs` (the class blob gets its starting gear as item ids and their slots; the builder rejects an entry that is not main-slot equipment or two entries for one slot, as it rejects other bad content), `Content/Classes/warrior.asset` (`StartingGear`: `cloth_armor`)
- Modify: character creation (`HireCharacterSystem` and the first character of a new game, through one shared path such as the unit factory or a roster rule): a new character is created wearing its class's starting gear fresh and unenhanced, held as a bought item is (no instance entity); no gold is spent and nothing goes to the inventory. Characters in existing saves are untouched (no migration).
- Modify: `Content/Enemies/rat_king.asset`: raise `rat_king`'s `Attack` (the builder's number, Yura tunes it; Yura asked for a stronger boss instead of a weaker cloth set); any test that pins `rat_king`'s attack
- Modify: `Content/Shops/general_store.asset` sells the jewelry `copper_ring` too (**[builder]**; the shop sells every starting-rank main-slot item, and jewelry has no rank); tests that count shop entries
- Modify: `Tests/PlayMode/SliceSmokeTests.cs` if it asserts that the hero wears nothing (the hero now wears `cloth_armor`)
- Modify: characters-and-progression.md (a new character starts in its class's starting gear, **[Yura, 2026-12-08]**), economy.md (the shop's goods list: `copper_ring`), any design doc that names `rat_king`'s attack (the field name, not the value), `CLAUDE.md` rule 10 (PlayMode has the smoke test and the rendered performance test, both through `tools/run-editmode-tests.ps1`)
- Test: roster/hire tests, new-game bootstrap tests, content converter and blob tests, `Tests/EditMode/Content/` shipped-content checks

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_WearsClassStartingGear()               // cloth_armor in the Armor slot, enhancement 0
[Test] public void NewGame_FirstCharacter_WearsStartingGear()
[Test] public void StartingGear_NotFromGold()                  // gold unchanged, inventory unchanged
[Test] public void Converter_BakesStartingGear()               // the class blob lists the items
[Test] public void Builder_RejectsStartingGearOutsideMainSlots() // and two items for one slot
[Test] public void EveryShippedClass_StartingGearFitsMainSlots()
[Test] public void GeneralStore_SellsEveryStartingRankItem()   // every starting-rank main-slot item, and copper_ring
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Starting gear is content: no item key appears in code.
- [ ] **Step 4: Run the touched fixtures and the whole EditMode suite.** Report `rat_king`'s real damage per hit against the warrior at level 1 naked, in the rank-0 kit, and in the full kit with the cloth set (from the shipped stats and `CombatRules`), old and new.
- [ ] **Step 5: Commit** `feat: starting body armor, stronger rat king, copper ring in shop (Plan 04 Task 11b)`.

### Task 11c: Ring sellable, no shield on the fallen

**Reviewers:** architecture, design

Yura's answers to Task 11a/11b's report (2026-12-08).

**Files:**
- Modify: `Content/Items/copper_ring.asset` (`IsSellable` on, like the other shop items); any test or doc that pins its flag or lists the unsellable items (economy.md, items-and-enhancement.md only if they mention it)
- Modify: `Presentation/Units/` (`UnitLayers` and its callers, such as `Corpses` or `UnitAnimator`): the off-hand layer (a shield or an off-hand weapon) is hidden while a unit plays its die clip (a corpse), in both facings, so it no longer stands upright over the fallen body. Presentation only. A pooled view taken afterwards shows its off hand again when its equipment has one.
- Modify: interface-and-graphics.md ("Character graphics": the off hand is not drawn on a fallen unit, **[Yura, 2026-12-08]**; the off-hand weapon drawn in front of the body facing the viewer like the shield is kept by Yura, **[Yura, 2026-12-08]**)
- Modify: `docs/plans/roadmap.md`, "Large maps and spawn zones": picking a unit matches its drawn size (today only a small circle at the feet is pickable, for example on the rat king, drawn twice a rat's size) **[Yura, 2026-12-08]**
- Test: `Tests/EditMode/Presentation/` (corpse and layer tests), `Tests/EditMode/Content/` shipped-content checks, economy sell tests if they pin the ring

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void CopperRing_IsSellable()
[Test] public void Corpse_OffHandLayerHidden()                 // facing front and facing back
[Test] public void PooledView_AfterCorpse_ShowsOffHand()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the touched fixtures and the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: ring sellable, no shield on the fallen (Plan 04 Task 11c)`.
