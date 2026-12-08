# Large maps and spawn zones — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-08); M1 done (PR #25); M2 done (PR #26); whole-main review next. Review fixes Task 3 (`2026-12-08-main-review-fixes.md`, Yura, 2026-12-08) replaced the Global Constraint "same cells, same tie order": equal scores now go toward the goal, so paths keep their length but not always their cells, and a partial path is searched again only at its end or when its target moves.

**Goal:** A combat location can be large (the field becomes about 200×200 cells) and holds several painted spawn zones with different enemies, easy near the entry and harder deeper in; characters on autobattle fight what is near them instead of crossing the map, and gather back to their group when nothing is near; every hit's damage varies a little; pathfinding stays cheap on a map that size; a click hits a unit where it is drawn.

**Architecture:** Spawn points are replaced by spawn zones: a zone is painted with its own tile on a new `Zones` tilemap of the location's map prefab, and the location asset says, per zone tile, which enemy lives there, how many at once and how fast they respawn. The bake turns each zone into the list of its walkable cells; at runtime a location has one spawn slot per enemy a zone holds, and a free slot respawns its enemy at the center of a random walkable cell of the zone (seeded random). `CharacterDecisionSystem` looks for enemies and loot only within each character's own `SearchRadius` (a per-character setting) and picks among them by its group's target mode: defend (the default; attackers of the group first) and focus fight around the group's leader (its first living member) and walk back to it when idle, spread gives each member its own enemy and stands when idle. `CombatRules` rolls a damage spread on each hit after defense. `GridPathfinder` gets persistent scratch memory reused between searches (stamped, never cleared per search) and a node budget, after which it returns a partial path toward the goal. Picking in `WorldPointer` uses the drawn body's sprite bounds.

**Tech Stack:** Unity 6.6, Entities 6.6, Unity Physics 6.6, Burst, Collections, URP 2D, Tilemap + 2D Tilemap Extras 9.0.1 (Random Brush), VContainer 1.19, Unity Test Framework (EditMode; PlayMode smoke and rendered performance tests through `tools/run-editmode-tests.ps1`).

**Spec:** `docs/design/` — combat.md ("Hits and damage": damage spread; "Autobattle": search radius and regrouping), world-and-locations.md ("Enemies and spawning", "Large maps with spawn zones"), interface-and-graphics.md (picking a unit), characters-and-progression.md (control modes). Rules: `CLAUDE.md`, `docs/architecture/dots-guidelines.md` (sections 4.6, 4.8, 5 and 6 are extended by this plan). Roadmap: `docs/plans/roadmap.md`, "Large maps and spawn zones".

**Decisions taken for this plan (2026-12-08):** four questions were asked of Yura with the builder's recommendations; his answers: (1) **[Yura]** Zones differ in difficulty through their enemies: rats near the entry, wolves deeper, bandits farthest; no difficulty number on a zone and no scaling to the player. (2) **[Yura]** The spread is rolled on the hit after defense; the crit multiplies the spread hit; `MinDamage` stays the floor; damage over time and heals don't spread. (3) **[Yura]** What an idle character does depends on its group's target mode (focus, defend, spread; planned since 2026-12-05 and built in this plan); the group's leader is its first member (the UI will let the player reorder members). **[builder]** Defend and focus fight around the leader and walk back to it when idle; spread searches from each character and stands. (4) **[Yura]** Zones are areas of the map such as a clearing with rats by the entry and wolves past a crossroads, apart enough that a character on autobattle doesn't wander over to the next one by itself; zones differ in size and in how many enemies they hold. **[builder]** They are painted on the map (a `Zones` tilemap); spawn points go away (a single boss is a one-cell zone). Also **[Yura]**: each character has its own autobattle setting for how far it looks for the next enemy.

**Out of this plan:** packs, patrols and spawn spread around a point (design: world, "Planned: spawn spread, packs and patrols"; the spread stays planned, around the zone cell a spawn rolls), rare elite spawns, spots with names for the group report, enemy temperament and leash, freezing empty locations (all stay planned in `docs/design/`). Gold only from humanoids stays planned: the new wolf drops gold like the rat for now. No balance report runs in this plan (Yura, 2026-12-07: only when he asks).

**Where it runs:** on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session. The session only coordinates (`CLAUDE.md`, Process): per task a fresh implementer subagent (reads the task, `docs/design/`, the guidelines, invokes `superpowers:test-driven-development` and the Unity skills the task names), the reviewers of the task's `**Reviewers:**` line, fixes, one commit, a short report in Russian with `Скиллы: …` and `Ревьюеры: …`, then Yura's go. After the last task: the whole-`main` review by every role.

**Milestones (one branch and PR to `main` each; each PR's last change updates this plan's Status line, `docs/plans/roadmap.md` and the design README's state paragraph):**

| Milestone | Tasks | What Yura sees |
|---|---|---|
| M1 — fights that stay close | 1–6 | Press Play on today's field: the same attack shows slightly different numbers; on the debug panel each character's search distance is a slider and each group has a target mode switch: defend (enemies on a groupmate first, the group fights around its first member and comes back to it when the area is clear), focus (everyone on the first member's target), spread (each its own rat, standing where it is when done); a small search distance makes a character ignore rats farther away; a click on the drawn rat king (not only at its feet) attacks it |
| M2 — the big field | 7–11 | Send a group to the field: a 200×200 map with grass shades, roads, groves and fences; rats right by the entry, wolves farther, a bandit camp at the far end; open `field_map.prefab` and repaint zones with the zone tiles and grass with the mixed-grass brush; the stress test on the big field stays under the tick ceiling |

## Global Constraints

- Everything in the Global Constraints of Plans 01–04 still holds (English only, DI, `static` only when required, naming, SOLID, no hardcoded balance or look-and-feel, determinism through `SimRandom` only, presentation never writes components, `-pitSaveDir` for every run an agent starts, no Play Mode in Yura's editor, asset generation through a throwaway batchmode `-executeMethod` script with the editor closed, deleted afterwards).
- **No balance report** in this plan (Yura, 2026-12-07). Task steps that change numbers do not run `tools/run-balance-report.ps1`.
- **Every new number is config or content:** `CombatRules.DamageSpreadPercent`, `DecisionRules.DefaultSearchRadius`, `MinSearchRadius`, `MaxSearchRadius`, `RegroupDistance`, `RegroupStopDistance`, `MovementRules.MaxSearchNodes` are fields of `SimConfigAuthoring` (with `[Range]`/`[Min]` like their neighbors); zone counts and respawn times live on `LocationAsset`; enemy stats on enemy assets. Test config (`TestConfig`) sets `DamageSpreadPercent = 0` and a default search radius larger than any test map, so existing tests keep their numbers and targets; tests of the new rules set their own values.
- **A roll that cannot change the result draws nothing:** a spread of 0 draws no random number (as a crit chance of 0 doesn't), so content and tests without a spread keep every other random sequence.
- **Spawning is deterministic:** zones in content order, slots in zone order, the cell rolled by `SimRandom` from the zone's baked cell list (sorted by y, then x).
- **Paths:** A* results for searches under the node budget are exactly today's (same cells, same tie order); the scratch memory is allocated only when the largest location grows (never per search, never per tick), and disposed in `OnDestroy`.
- **Map files:** the 200×200 `field_map.prefab` is large YAML (an estimate of 15–20 MB); `.gitattributes` marks `Assets/_Pit/Content/Locations/Maps/*.prefab` as `-diff` (still text, LF), so PR diffs stay readable.
- **Performance ceilings stay:** simulation tick under 10 ms (EditMode stress tests), and the rendered frame ceilings recorded in guidelines section 6 (PlayMode), now also on the big field.

## Review Focus

1. **A freshly sent group on the big field starts fighting.** The entry stands within `DefaultSearchRadius` of a rat zone; otherwise a group arrives and stands forever. → `ShippedField_EntryWithinSearchRadiusOfAZone` in Task 10.
2. **A character hit by an enemy it isn't looking for** (an enemy's attack reaching farther than `SearchRadius`, or a member at the edge of its group hit in melee): it fights back an enemy within its own basic attack range, and no enemy's attack reaches beyond `SearchRadius`. (A ranged enemy hitting a melee member from beyond the leader's area is not covered; it comes with ranged enemies.) → `Defend_EnemyInOwnAttackRange_AlwaysCandidate` in Task 3 and `Build_EnemyRangeAboveMinSearchRadius_Throws` in Task 2.
3. **The leader is unreachable or gone** (dead, recalled, in another region of the map): idle characters stand instead of trying to walk there forever; when the leader dies, the next leader takes over the same tick. → `LeaderUnreachable_Stands`, `LeaderDies_NextMemberLeads_SameTick` in Task 3.
4. **A partial path** (node budget hit): the unit walks the partial path's end, not a straight line through walls to the target, and replans from there. → `PartialPath_LastWaypointIsPartialEnd_NotTarget`, `PartialPath_ReplansWhenReached` in Task 6.
5. **A zone whose cells are all occupied, blocked by a repaint, or painted with an unknown tile:** the bake rejects a zone with no walkable cell and a painted zone tile no zone entry names; several enemies may spawn on one cell and physics pushes them apart. → `Build_ZoneWithoutWalkableCell_Throws`, `Read_UnknownZoneTile_Throws`, `ZoneSmallerThanCount_SpawnsAll` in Tasks 7 and 8.

---

## File structure

```
Assets/_Pit/Scripts/
  Sim/Combat/CombatRules.cs                 DamageSpreadPercent, ApplySpread (Task 1)
  Sim/Combat/SkillHits.cs                   spread before the crit roll (Task 1)
  Sim/AI/DecisionRules.cs                   search range (Task 2), RegroupDistance, RegroupStopDistance (Task 3)
  Sim/AI/EnemyTarget.cs, EnemyDecisionSystem.cs   new: an enemy's current target (Task 3)
  Sim/AI/SearchRadius.cs, SetSearchRadiusSystem.cs   new: the per-character setting (Task 2)
  Sim/AI/CharacterDecisionSystem.cs         search radius (Task 2), defend and regroup (Task 3), focus and spread (Task 4)
  Sim/AI/GroupLeaders.cs                    new: the leader of each group in a location (Task 3)
  Sim/Roster/GroupTargetMode.cs, GroupTactics.cs, SetGroupTacticsSystem.cs   new: the group's target mode (Task 3)
  Commands/ICharacterCommandSender.cs, ISimCommandSender.cs   SetSearchRadius (Task 2), SetGroupTargetMode (Task 3)
  Save/Records/CharacterRecord.cs, GroupRecord.cs, SaveWriter.cs, SaveLoader.cs   the two settings (Tasks 2, 3)
  DevTools/                                 a search slider per character, a target mode switch per group (Tasks 2, 3)
  Presentation/Input/WorldPointer.cs        picks by drawn bounds (Task 5)
  Presentation/Units/VisibleUnit.cs, UnitViews.cs, UnitLooks.cs   PickBounds (Task 5)
  Sim/Navigation/GridPathfinder.cs          scratch + budget + partial result (Task 6)
  Sim/Navigation/PathScratch.cs             new (Task 6)
  Sim/Navigation/PathResult.cs              new enum (Task 6)
  Sim/Movement/MovementRules.cs, UnitMovementSystem.cs, MoveComponents.cs (PathState.IsPartial)   (Task 6)
  Sim/Content/ContentBlob.cs, ContentDefinitions.cs, ContentBlobBuilder.cs   SpawnZoneBlob replaces SpawnPointBlob (Task 7)
  Sim/Locations/LocationComponents.cs       SpawnSlotState replaces SpawnPointState (Task 7)
  Sim/Locations/LocationBootstrapSystem.cs  one slot per zone enemy (Task 7)
  Sim/AI/EnemySpawnSystem.cs                slots, random zone cell (Task 7)
  Sim/Units/UnitComponents.cs, UnitFactory.cs   EnemyUnit.SpawnSlotIndex (Task 7)
  Sim/Progression/EnemyDeathSystem.cs       frees the slot (Task 7)
  ContentAssets/MapLayer.cs                 MapLayer.Zones (Task 8)
  ContentAssets/LocationMap.cs              Zones tilemap (Task 8)
  ContentAssets/LocationAsset.cs            SpawnZones replace SpawnPoints (Task 8)
  Authoring/MapReader.cs, ContentAssetConverter.cs   zone cells (Task 8)
  Presentation/Map/MapView.cs               hides the Zones tilemap (Task 8)
Assets/_Pit/Art/Placeholders/Tiles/         zone_01 … zone_16 tiles (Task 8)
Assets/_Pit/Art/Palettes/                   Zones palette, GrassMix random brush (Tasks 8, 10)
Assets/_Pit/Content/Enemies/                wolf.asset, bandit.asset (Task 9)
Assets/_Pit/Content/LootTables/             wolf_loot.asset, bandit_loot.asset (Task 9)
Assets/_Pit/Content/Skills/                 wolf_bite.asset, bandit_slash.asset (Task 9)
Assets/_Pit/Art/Placeholders/Units/         wolf and bandit sheets, in UnitsAtlas (Task 9)
Assets/_Pit/Content/Locations/              field.asset, cellar.asset zones; Maps/field_map.prefab 200×200 (Tasks 8, 10)
Assets/_Pit/Tests/EditMode/…                per task
Assets/_Pit/Tests/EditMode/Performance/StressTests.cs   big field case (Task 11)
Assets/_Pit/Tests/PlayMode/BigFieldTests.cs new rendered case (Task 11)
.gitattributes                              map prefabs -diff (Task 10)
docs/design/combat.md, world-and-locations.md, interface-and-graphics.md, README.md
docs/architecture/dots-guidelines.md        sections 4.6, 4.8, 5, 6
```

### System order after this plan (only the changes)

`SimCommandGroup`: `SetSearchRadiusSystem` and then `SetGroupTacticsSystem` right after `SetHealThresholdSystem` (Tasks 2, 3); `EnemyTarget` is written by `EnemyDecisionSystem`, which already runs before `CharacterDecisionSystem`, so a setting sent in a frame applies before that tick's decisions. `GroupLeaders` is not a system: `CharacterDecisionSystem` fills it at the start of each location. `EnemySpawnSystem` stays first in `SimInputGroup`; `CharacterDecisionSystem` and `UnitMovementSystem` keep their places.

---

## M1 — fights that stay close

### Task 1: Damage spread

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `Sim/Combat/CombatRules.cs`, `Sim/Combat/SkillHits.cs`, `Authoring/SimConfigAuthoring.cs` (`[Range(0, 100)] public int DamageSpreadPercent = 10;` into `CreateCombatRules`), `Tests/EditMode/Support/TestConfig.cs` (0)
- Modify: `docs/design/combat.md` (the planned spread becomes the rule: "Hits and damage" and "Critical hits"), `docs/design/README.md` (table row)
- Test: `Tests/EditMode/Combat/CombatRulesTests.cs`, `Tests/EditMode/Combat/DamageSpreadTests.cs` (new), `Tests/EditMode/Authoring/SimConfigAuthoringTests.cs`

**Interfaces:**
- Produces: `CombatRules.DamageSpreadPercent` (int, 0–100); `int CombatRules.ApplySpread(ref SimRandom random, int damage)`.

- [ ] **Step 1: Write failing tests**

```csharp
// CombatRulesTests
[Test] public void ApplySpread_ZeroSpread_DrawsNothing()           // random state unchanged, damage unchanged
[Test] public void ApplySpread_StaysWithinPercent()                // spread 10, damage 100: 10 000 rolls all in [90, 110], both ends seen
[Test] public void ApplySpread_RoundsHalfUp()                      // spread 10, damage 12: results only in {11, 12, 13}
[Test] public void ApplySpread_NeverBelowMinDamage()               // MinDamage 1, damage 1, spread 50: always >= 1
[Test] public void ApplySpread_LargeDamage_NoOverflow()            // damage int.MaxValue, spread 100: <= int.MaxValue
// DamageSpreadTests (a test world, spread 10)
[Test] public void Hit_DamageVariesWithinSpread_AfterDefense()     // attack 120, defense 20, percent 100: every hit in [90, 110]
[Test] public void Crit_MultipliesTheSpreadHit()                   // crit chance 1000, power 200: every hit in [180, 220], even
[Test] public void DamageOverTime_DoesNotSpread()                  // an effect's per-second damage is exact
[Test] public void Heal_DoesNotSpread()
[Test] public void SameSeed_SameDamageSequence()                   // two worlds, same seed: identical HitEvent amounts
// SimConfigAuthoringTests
[Test] public void CreateCombatRules_CopiesDamageSpread()
```

- [ ] **Step 2: Run them (`test run --mode editor`, unity-pipeline), expect failures.**
- [ ] **Step 3: Implement.** `ApplySpread`: with `DamageSpreadPercent == 0` return `damage`; otherwise roll `percent = random.NextInt(-S, S + 1)` and return `clamp((damage * (100 + percent) + 50) / 100, MinDamage, int.MaxValue)` computed in `long`. `SkillHits.Request`: `CalculateDamage` → `ApplySpread` → crit roll → `ApplyCrit` (the spread draws before the crit, always in that order). `EffectTickSystem` and heals are untouched.
- [ ] **Step 4: Run the whole EditMode suite; it stays green with the test config's spread of 0.**
- [ ] **Step 5: Commit** `feat: damage spread on every hit (Large maps Task 1)`.

### Task 2: Search distance per character

**Reviewers:** architecture, design, performance

Yura (2026-12-08): every character has its own autobattle setting for how far from itself it looks for the next enemy, so autobattle can be tuned per character inside a zone.

**Files:**
- Create: `Sim/AI/SearchRadius.cs` (`public struct SearchRadius : IComponentData { public float Value; }`, on every character; in `Sim/AI` because only the decision system reads it, while `HealThreshold` sits in `Sim/Skills` next to the potions), `Sim/AI/SetSearchRadiusSystem.cs` (clamps to the config's range; modeled on `SetHealThresholdSystem`)
- Modify: `Sim/Roster/RosterRequests.cs` (`SetSearchRadiusRequest { Entity Character; float Value; }`, next to `SetHealThresholdRequest`)
- Modify: `Sim/AI/DecisionRules.cs` (`DefaultSearchRadius`, `MinSearchRadius`, `MaxSearchRadius`, floats, edge distances), `Authoring/SimConfigAuthoring.cs` (defaults 8, 3, 20; `CreateDecisionRules` throws `ArgumentException` unless `0 < Min <= Default <= Max`), `Sim/Roster/CharacterFactory.cs` (a new character gets `DefaultSearchRadius`), `Tests/EditMode/Support/TestConfig.cs` (default and max 1000, so existing tests keep their targets)
- Modify: `Sim/AI/CharacterDecisionSystem.cs` (candidates within the character's `SearchRadius`; loot too), `Sim/Content/ContentBlobBuilder.cs` + `Authoring/ContentCatalogAuthoring.cs` (the range check below; `Build` takes `DecisionRules` as it takes `EconomyRules`, default rules skip it)
- Modify: `Commands/ICharacterCommandSender.cs`, `CharacterCommandSender.cs` (`void SetSearchRadius(Entity character, float radius)`), `Save/Records/CharacterRecord.cs`, `SaveWriter.cs`, `SaveLoader.cs` (`SearchRadius`; a missing field reads as 0, which is below `MinSearchRadius`, so 0 loads as `DefaultSearchRadius`; no `Version` bump), `DevTools/` (a slider per character on the debug panel, until Plan 05's character window)
- Modify: `docs/design/combat.md` ("Autobattle": the search distance becomes the rule), `docs/design/interface-and-graphics.md` (the setting; its UI comes with Plan 05), `docs/design/README.md` (combat row), roadmap Plan 05 (the setting in the character window)
- Test: `Tests/EditMode/AI/CharacterSearchTests.cs` (new), `Tests/EditMode/Save/` (round trip, old save), `SimConfigAuthoringTests.cs`, `ContentBlobTests.cs`, DevTools panel test

**Rules [builder] unless marked:**
- An autobattle character's candidates are the living enemies of its location within its own `SearchRadius` (edge distance from its body) that are within basic attack range or reachable, nearest first, ties by `PersistentId`, as today; it re-picks every decision as today (no stored target: it walks toward its target, so a target rarely leaves the radius). **[Yura, 2026-12-08: the distance is a per-character setting]**
- Loot is picked up only within `SearchRadius` too. `LootSafeRadius` is checked against every living enemy of the location, before the radius filter, as today.
- The bake rejects an enemy whose basic attack or enemy-targeted skill range is above `MinSearchRadius`, so no enemy hits a character from outside its radius.
- Manual orders ignore the radius.

**Interfaces:**
- Produces: `SearchRadius`, `SetSearchRadiusRequest`, `SetSearchRadiusSystem`, `DecisionRules.DefaultSearchRadius/MinSearchRadius/MaxSearchRadius`, `ICharacterCommandSender.SetSearchRadius`, `CharacterRecord.SearchRadius`.

- [ ] **Step 1: Write failing tests**

```csharp
// CharacterSearchTests
[Test] public void EnemyOutsideRadius_Ignored_CharacterStands()
[Test] public void EnemyInsideRadius_Attacked()
[Test] public void NearestInsideRadius_Wins_FartherOutsideIgnored()
[Test] public void TwoCharacters_DifferentRadius_DifferentTargets()   // same spot, radius 3 vs 10
[Test] public void LootOutsideRadius_NotPickedUp()
[Test] public void LootSafeRadius_CountsEnemiesOutsideSearchRadius()   // LootSafeRadius above SearchRadius: no pickup with an enemy near
[Test] public void ManualCharacter_OrdersIgnoreRadius()
[Test] public void SetSearchRadius_ClampedToConfigRange()
[Test] public void NewCharacter_GetsDefaultSearchRadius()
// save
[Test] public void SearchRadius_SavedAndLoaded()
[Test] public void OldSave_WithoutSearchRadius_LoadsDefault()
// SimConfigAuthoringTests
[Test] public void CreateDecisionRules_CopiesSearchRange()
[Test] public void CreateDecisionRules_DefaultOutsideRange_Throws()
// ContentBlobTests
[Test] public void Build_EnemyRangeAboveMinSearchRadius_Throws()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Filter the candidate list by radius before sorting; the debug panel sends through `ICharacterCommandSender` only.
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: per-character autobattle search distance (Large maps Task 2)`.

### Task 3: Group leader, target modes and the defend mode

**Reviewers:** architecture, design, performance

Yura (2026-12-05, 2026-12-08): each group has a target mode (focus, defend, spread) that also decides what its idle members do; the group's leader is its first member (the UI will let the player reorder members). This task builds the leader, the setting and **defend** (the default); Task 4 adds focus and spread.

**Files:**
- Create: `Sim/Roster/GroupTargetMode.cs` (`public enum GroupTargetMode : byte { Defend = 0, Focus = 1, Spread = 2 }`: `Defend` is 0, so a missing field and `default` read as the default mode), `Sim/Roster/GroupTactics.cs` (`public struct GroupTactics : IComponentData { public GroupTargetMode Mode; }` on every group), `Sim/Roster/SetGroupTacticsSystem.cs`
- Create: `Sim/AI/GroupLeaders.cs` (filled once per location per tick: group → leader; keeps the leader logic out of `CharacterDecisionSystem`, already about 630 lines)
- Create: `Sim/AI/EnemyTarget.cs` (`public struct EnemyTarget : IComponentData { public Entity Value; }` on every enemy, written by `EnemyDecisionSystem` every tick, `Entity.Null` without a target; enemies decide before characters, so it is this tick's)
- Modify: `Sim/Roster/RosterRequests.cs` (`SetGroupTacticsRequest { Entity Group; GroupTargetMode Mode; }`), `Sim/Roster/CreateGroupSystem.cs` and `SaveLoader` (every group gets `GroupTactics`), `Sim/Units/UnitFactory.cs` (`EnemyTarget` on enemies), `Sim/AI/EnemyDecisionSystem.cs`, `Sim/AI/CharacterDecisionSystem.cs`
- Modify: `Sim/AI/DecisionRules.cs` (`RegroupDistance`, `RegroupStopDistance`), `Authoring/SimConfigAuthoring.cs` (defaults 4, 2; throws when stop is above regroup)
- Modify: `Commands/ISimCommandSender.cs` + `SimCommandSender.cs` (`void SetGroupTargetMode(Entity group, GroupTargetMode mode)`), `Save/Records/GroupRecord.cs` (`TargetMode`, missing reads as `Defend`), writer, loader, `DevTools/` (a target mode switch per group: defend, focus, spread)
- Modify: `docs/design/combat.md` ("Autobattle": the leader and the group target mode become rules; defend here, focus and spread in Task 4), `docs/design/characters-and-progression.md` (Groups: the leader, member order; reordering in Plan 05's group window), `docs/design/README.md`, roadmap (group target modes move from "Later" to this plan; Plan 05: reorder members and the mode in the group window)
- Test: `Tests/EditMode/AI/GroupLeaderTests.cs`, `DefendModeTests.cs` (new), save tests, `SimConfigAuthoringTests.cs`, DevTools panel test

**Rules [builder] unless marked:**
- **Leader** of a group: its first member in the group's order. **[Yura, 2026-12-08]** In a location, the first member in order that is alive there; when it dies or leaves, the next one leads from the same tick.
- **Defend** (the default): a member other than the leader first skips candidates (Task 2's, within its own `SearchRadius`) farther than its `SearchRadius` + `RegroupDistance` from the leader, attackers included (the own-attack-range exemption below still holds). Of what is left, the enemies attacking a member of the group (`EnemyTarget` is that member) come first, nearest first, then the others, nearest first. The picked target is kept apart from the candidate list sorted by distance, so the loot check (`LootSafeRadius`, against the nearest living enemy of the location) never reads a reordered list. Idle (no looped skill to use, no loot, no target), a member farther than `RegroupDistance` from the leader walks to it, stopping at `RegroupStopDistance`; else it stands. The leader, idle, stands.
- In every mode: an enemy within the character's own basic attack range is always a candidate (it fights back when hit in melee); a leader the character can't reach (`AreConnected`) is ignored (it stands); loot is not limited by the leader; a manual character follows its orders, and is the leader only if it is first.

**Interfaces:**
- Consumes: `SearchRadius` (Task 2).
- Produces: `GroupTargetMode`, `GroupTactics`, `SetGroupTacticsRequest`, `ISimCommandSender.SetGroupTargetMode`, `GroupLeaders` (a struct over Temp `NativeHashMap<Entity, GroupTurn>` filled at the start of each location: `GroupTurn { Entity Leader; Entity LeaderTarget; }`; `Entity LeaderOf(Entity group)`; Task 4 adds `LeaderTarget` and a Temp claimed-enemy set per group), `EnemyTarget`, `DecisionRules.RegroupDistance/RegroupStopDistance`, `GroupRecord.TargetMode`.

- [ ] **Step 1: Write failing tests**

```csharp
// GroupLeaderTests
[Test] public void Leader_IsFirstLivingMemberInOrder()
[Test] public void LeaderDies_NextMemberLeads_SameTick()                   // Review Focus 3
[Test] public void LeaderUnreachable_Stands()                              // Review Focus 3
[Test] public void ManualCharacter_LeadsOnlyWhenFirst()
// DefendModeTests
[Test] public void Defend_AttackerOfAGroupmateFirst_OverANearerIdleEnemy()
[Test] public void Defend_EnemyFarFromLeader_Skipped()
[Test] public void Defend_EnemyInOwnAttackRange_AlwaysCandidate()        // Review Focus 2
[Test] public void Defend_IdleFarFromLeader_WalksToLeader_StopsAtStopDistance()
[Test] public void Defend_IdleWithinRegroupDistance_Stands()
[Test] public void Defend_DenseZone_PickedTargetsNearLeader()            // 30 enemies around: at every decision, each member's picked target is within SearchRadius + RegroupDistance of the leader or within its own attack range
[Test] public void Defend_AttackerFarther_StillBlocksLootByNearest()
[Test] public void Defend_Rejoined_WalksToLeader()
[Test] public void NewGroup_IsDefend()
[Test] public void EnemyTarget_WrittenEachTick_NullWithoutTarget()     // also null for an enemy walking home
[Test] public void SameSeed_SameDecisions()                              // several groups in one location
// save
[Test] public void TargetMode_SavedAndLoaded()
[Test] public void OldSave_WithoutTargetMode_LoadsDefend()
// SimConfigAuthoringTests
[Test] public void CreateDecisionRules_StopAboveRegroup_Throws()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** `GroupLeaders` walks each group's `GroupMemberEntry` buffer in order; the regroup move goes through `context.Move(character, position, stopDistance)`. `SetGroupTacticsSystem` sits right after `SetSearchRadiusSystem`.
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: group leader, target modes, defend (Large maps Task 3)`.

### Task 4: Focus and spread modes

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `Sim/AI/CharacterDecisionSystem.cs` (leaders first), `GroupLeaders.cs` (fills `GroupTurn.LeaderTarget`; a Temp `NativeParallelMultiHashMap<Entity, Entity>` group → claimed enemies)
- Modify: `docs/design/combat.md` (focus and spread become rules)
- Test: `Tests/EditMode/AI/FocusModeTests.cs`, `SpreadModeTests.cs` (new)

**Rules [builder]:**
- **Focus:** the group's target is its leader's: the leader's manual attack target when it is under manual control, else the target the leader picks by the defend rule. Every other member attacks it while it is reachable (or in its basic attack range), within the member's own `SearchRadius` of the member and within that `SearchRadius` + `RegroupDistance` of the leader; otherwise, and while the leader has no target, the member acts as in defend. Idle, as in defend. Leaders decide first: in each location the decision pass handles the groups' leaders before the other characters (both in `PersistentId` order), so the leader's target is this tick's. A manual leader's order counts only while its group is watched (manual control works only there); otherwise the leader picks by the defend rule.
- **Spread:** in decision order (the leader first, then the others by `PersistentId`), each member picks the nearest candidate within its own `SearchRadius` that no earlier member of the group picked this tick; when every candidate is taken, the nearest one. It searches only from itself (no leader limit) and, idle, stands where it is (no regroup).
- A mode switch applies from the next decision; nothing is stored between ticks except the setting.

**Interfaces:**
- Consumes: `GroupTactics`, `GroupLeaders`, `EnemyTarget` (Task 3).

- [ ] **Step 1: Write failing tests**

```csharp
// FocusModeTests
[Test] public void Focus_MembersAttackLeadersTarget_NotTheirNearest()
[Test] public void Focus_ManualLeaderOrder_IsGroupTarget()
[Test] public void Focus_LeaderTargetOutOfMemberReach_MemberDefends()
[Test] public void Focus_LeaderIdle_MembersDefend()
[Test] public void Focus_LeaderDecidesFirst_SameTickTarget()
[Test] public void Focus_LeaderUnreachable_MembersDefend()
[Test] public void Focus_ManualLeader_GroupNotWatched_PicksByDefend()
// SpreadModeTests
[Test] public void Spread_ThreeMembersThreeEnemies_ThreeDifferentTargets()
[Test] public void Spread_MoreMembersThanEnemies_ExtraTakesNearest()
[Test] public void Spread_IdleStands_NoRegroup()
[Test] public void Spread_SearchesFromItself_NoLeaderLimit()
[Test] public void Spread_ClaimsFollowDecisionOrder()
[Test] public void ModeSwitch_AppliesNextTick()
[Test] public void SameSeed_SameDecisions()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole EditMode suite; the stress tests through the script (the leader-first pass must not raise the tick time).**
- [ ] **Step 5: Commit** `feat: focus and spread group target modes (Large maps Task 4)`.

### Task 5: Picking a unit by its drawn size

**Reviewers:** architecture, design

Yura (2026-12-08): only a small circle at the feet is pickable today, for example on the rat king, drawn twice a rat's size.

**Files:**
- Modify: `Presentation/Units/VisibleUnit.cs` (`Rect PickBounds`, view space), `Presentation/Units/UnitViews.cs` (fills it), `Presentation/Units/UnitLooks.cs` (the look's pick bounds, read once per look), `Presentation/Input/WorldPointer.cs`
- Modify: `docs/design/interface-and-graphics.md` (line 63's "clicking a unit still hits its footprint-wide circle" → the drawn body), guidelines section 5 ("Picking stays radius based" → the drawn bounds)
- Test: `Tests/EditMode/Presentation/WorldPointerTests.cs`, `UnitLooksTests.cs`

**Rules [builder]:** a unit's pick area is the bounds (`Sprite.bounds`, the trimmed mesh) of its look's first idle front frame, scaled as the view's `Layers` are (mirroring doesn't change it), with the feet at the drawn position; the area does not animate, so a click doesn't miss on a frame change. When several pick areas hold the point, the unit drawn in front wins: the lower feet on screen, then the smaller entity index. Who can be picked is unchanged (enemies and the watched group's characters; another group's characters are ground).

**Interfaces:**
- Consumes: `UnitLooks.ForClass` / `ForEnemy` (Plan 04 Task 8), `IsoProjection`.
- Produces: `VisibleUnit.PickBounds`; `Rect UnitLooks.PickBoundsOf(in BodyLook look)`.

- [ ] **Step 1: Write failing tests**

```csharp
// WorldPointerTests
[Test] public void ClickOnHead_PicksUnit()                    // a point inside the sprite bounds, above the old feet circle
[Test] public void ClickBesideSprite_IsGround()
[Test] public void RatKing_PickedOverItsWholeDrawnBody()      // shipped look: a point at 3/4 of its drawn height
[Test] public void Overlap_FrontUnitWins()                    // two units, the lower feet win, then the smaller index
[Test] public void OtherGroupCharacter_StillGround()          // unchanged rule, with the bigger area
[Test] public void MirroredUnit_SameArea()
// UnitLooksTests
[Test] public void PickBounds_FromFirstIdleFrontFrame()
[Test] public void FallbackLook_HasPickBounds()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole EditMode suite; the PlayMode smoke test through `tools/run-editmode-tests.ps1` (editor closed) or listed as pending.**
- [ ] **Step 5: Commit** `feat: pick units by their drawn body (Large maps Task 5)`.

### Task 6: Bounded pathfinding without per-search memory

**Reviewers:** architecture, design, performance

Today every search allocates and fills three arrays the size of the whole grid (40 000 cells on a 200×200 map) and may expand every cell of a region.

**Files:**
- Create: `Sim/Navigation/PathScratch.cs` (`Costs`, `Parents` (int), `Stamps` (uint, the search a cell's cost belongs to), `ClosedStamps` (uint), the open heap (`NativeList<OpenNode>`), all `Allocator.Persistent`; `EnsureCapacity(int cellCount)`, `Dispose()`; `uint BeginSearch()` that clears the stamps only when the counter wraps)
- Create: `Sim/Navigation/PathResult.cs` (`enum PathResult { NotFound, Found, Partial }`)
- Modify: `Sim/Navigation/GridPathfinder.cs` (`PathResult FindPath(in NavGridView map, int2 start, int2 goal, int maxSearchNodes, ref PathScratch scratch, ref NativeList<int2> cells)` replaces `TryFindPath`)
- Modify: `Sim/Movement/MovementRules.cs` (`MaxSearchNodes`, int), `Authoring/SimConfigAuthoring.cs` (default 8000, `[Min(1)]`), `Sim/Movement/UnitMovementSystem.cs` (owns one `PathScratch`, sized in `OnUpdate` to the largest location's cell count when that grows, disposed in `OnDestroy`), `Sim/Movement/MoveComponents.cs` (`PathState.IsPartial`; a partial path is not `PathFailed`, so `FollowMoveOrder` does not treat it as unreachable)
- Modify: guidelines 4.8 (paths: scratch, budget, partial paths)
- Test: `Tests/EditMode/Navigation/GridPathfinderTests.cs`, `Tests/EditMode/Movement/` (partial path movement)

**Rules [builder]:** the budget counts closed (expanded) cells. When it runs out before the goal, the result is `Partial`: the path to the closed cell with the lowest estimate to the goal (ties: the one closed first). A unit on a partial path walks to its end, whose last waypoint is the end cell's center and is not replaced by the target, then replans (also at `RepathTick` as today). `NotFound` stays as today (goal blocked or the open set empty).

**Interfaces:**
- Produces: `PathScratch`, `PathResult`, `GridPathfinder.FindPath(...)`, `MovementRules.MaxSearchNodes`, `PathState.IsPartial`.

- [ ] **Step 1: Write failing tests**

```csharp
// GridPathfinderTests (existing cases move to FindPath with a large budget and keep their expected cells)
[Test] public void UnderBudget_SameCellsAsBefore()                   // the existing golden paths, budget 1 000 000
[Test] public void BudgetExceeded_ReturnsPartialTowardGoal()         // open 200×200, budget 50: Partial, ends nearer the goal than the start
[Test] public void BudgetExceeded_Deterministic()                    // two runs, same cells
[Test] public void ReusedScratch_ManySearches_SameAsFresh()          // 500 searches on alternating maps with one scratch = each with a fresh one
[Test] public void StampWrap_ClearsAndStaysCorrect()                 // a scratch whose counter is set near uint.MaxValue
[Test] public void ScratchGrows_ForLargerMap()
// movement
[Test] public void PartialPath_LastWaypointIsPartialEnd_NotTarget()  // Review Focus 4
[Test] public void PartialPath_ReplansWhenReached()                  // the unit reaches the goal across a map larger than one budget
[Test] public void NoTempAllocationPerSearch()                      // a 200×200 map: UnitMovementSystem's scratch is the same buffer across ticks (pointer unchanged)
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.** Searches stay single-threaded in `UnitMovementSystem` (one scratch, units in their fixed order).
- [ ] **Step 4: Run the whole EditMode suite; the stress tests through `tools/run-editmode-tests.ps1` (report the tick times before and after).**
- [ ] **Step 5: Commit** `feat: bounded pathfinding with reused scratch memory (Large maps Task 6)`.

M1 ends: the milestone's whole-PR review (architecture, design, performance), its fixes as `fix: milestone review findings`, then the PR with the status lines updated.

---

## M2 — the big field

### Task 7: Spawn zones in the simulation

**Reviewers:** architecture, design, performance

**Files:**
- Modify: `Sim/Content/ContentBlob.cs` (`SpawnZoneBlob { BlobArray<int2> Cells; ContentId EnemyId; int Count; int RespawnTicks; }`, `LocationBlob.SpawnZones` replaces `SpawnPoints`), `ContentDefinitions.cs` (`SpawnZoneDefinition { List<int2> Cells; string Enemy; int Count; int RespawnTicks; }`, `LocationDefinition.SpawnZones`), `ContentBlobBuilder.cs` (cells sorted by y, then x, duplicates removed; checks below)
- Modify: `Sim/Locations/LocationComponents.cs` (`SpawnSlotState { int Zone; Entity AliveEnemy; uint RespawnTick; }` replaces `SpawnPointState`), `LocationBootstrapSystem.cs` (one slot per enemy of every zone, zones in content order), `Sim/AI/EnemySpawnSystem.cs`, `Sim/Units/UnitComponents.cs` + `UnitFactory.cs` (`EnemyUnit.SpawnSlotIndex`), `Sim/Progression/EnemyDeathSystem.cs`
- Modify: `Tests/EditMode/Support/TestContent.cs` (a helper `Zone(string enemy, int respawnTicks, params int2[] cells)` with count 1 per helper call by default, so the 11 test files with spawn points move over with few changes), every test that builds spawn points
- Modify: `Authoring/ContentAssetConverter.cs` (the temporary bridge: each spawn point on a location asset becomes a one-cell zone with `Count` 1; removed in Task 8), `Tests/EditMode/Authoring/ContentAssetConverterTests.cs`
- Modify: `docs/design/world-and-locations.md` ("Enemies and spawning" rewritten for zones, the planned section becomes the rule, line 8's fixed location difficulty reworded to difficulty by zone through its enemies, `MaxZoneEnemies` as **[builder]**; every other "spawn point" becomes the enemy's home or its zone: the planned spawn spread, packs, patrols, spots and rare spawns), `combat.md` (return home, temperament, leash: "its home"), `characters-and-progression.md` and `new-game-and-tutorial.md` (their spawn point mentions), guidelines 4.6 (bake checks) and 4.3/4.4 ("a spawn point's `AliveEnemy`" → a spawn slot's; the location entry's "spawn points" → spawn slots), the roadmap's "Enemy spawning" idea under Later (around a zone cell instead of a point)
- Test: `Tests/EditMode/AI/SpawnZoneTests.cs` (new), `Tests/EditMode/Content/ContentBlobTests.cs`, existing enemy and location tests

**Rules [builder]:** a zone holds `Count` enemies of one type at once. Each enemy has a slot; a free slot whose respawn tick has come spawns its enemy at the center of a random cell of the zone (`SimRandom`, uniform over the zone's baked cells, which are all walkable; a one-cell zone draws nothing); the enemy's home is that cell's center. When it dies, its slot waits `RespawnTicks` and rolls a new cell. On the first tick every slot spawns. Several enemies may share a cell (physics pushes them apart).

Bake checks (`ArgumentException` naming the location key and the zone index): no cells, a cell off walkable ground, `Count < 1`, `RespawnTicks < 1`, an unknown enemy, a zone in the hub, more than `MaxZoneEnemies` (code limit 1000 per zone, against content typos).

**Interfaces:**
- Produces: `SpawnZoneBlob`, `SpawnZoneDefinition`, `SpawnSlotState`, `EnemyUnit.SpawnSlotIndex`; `TestContent.Zone(...)`.

- [ ] **Step 1: Write failing tests**

```csharp
// SpawnZoneTests
[Test] public void FirstTick_EveryZoneFull()                     // two zones, counts 3 and 5: 8 enemies of the right types
[Test] public void Enemy_SpawnsOnACellCenterOfItsZone()
[Test] public void Enemy_HomeIsItsSpawnCell()
[Test] public void Death_SlotRespawnsAfterRespawnTicks()
[Test] public void Respawn_RollsANewCell()                       // over many deaths several cells are used
[Test] public void ZoneSmallerThanCount_SpawnsAll()              // 1 cell, count 4: four enemies; Review Focus 5
[Test] public void OneCellZone_SpawnsLikeAPoint_DrawsNothing()   // the cellar's rat king case; random state unchanged
[Test] public void SameSeed_SameSpawnCells()
// ContentBlobTests
[Test] public void Build_ZoneWithoutWalkableCell_Throws()        // Review Focus 5
[Test] public void Build_ZoneCellBlocked_Throws()
[Test] public void Build_ZoneCountBelowOne_Throws()
[Test] public void Build_ZoneUnknownEnemy_Throws()
[Test] public void Build_ZoneCellsSortedAndDistinct()
[Test] public void Build_ZoneInHub_Throws()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement**, moving the existing tests to zones.
- [ ] **Step 4: Run the whole EditMode suite; the stress tests through the script.** (Shipped content still has spawn points on its assets until Task 8: the converter maps each point to a one-cell zone with count 1 at the point's cell for this task only; Task 8 removes that.)
- [ ] **Step 5: Commit** `feat: spawn zones replace spawn points in the simulation (Large maps Task 7)`.

### Task 8: Zones painted on the map

**Reviewers:** architecture, design

Skills: `create-tile-palette-or-rule-tiles` (run as a batchmode script, see Global Constraints).

**Files:**
- Modify: `ContentAssets/MapLayer.cs` (`MapLayer.Zones`), `ContentAssets/LocationMap.cs` (a `Zones` tilemap reference), `ContentAssets/LocationAsset.cs` (`List<SpawnZone> SpawnZones` with `MapTile? Tile; EnemyAsset? Enemy; [Min(1)] int Count = 1; [Min(1)] int RespawnTicks = 100;`; `SpawnPoints` removed)
- Modify: `Authoring/MapReader.cs` (reads the `Zones` tilemap: cells per zone tile), `ContentAssetConverter.cs` (zone cells = the cells painted with the zone's tile; the point-to-zone bridge of Task 7 removed), the catalog baker's `DependsOn` (the Zones tilemap and its tiles)
- Modify: `Presentation/Map/MapView.cs` (disables the instance's `Zones` renderer, so zones are never drawn in play)
- Create (throwaway batchmode script): `Art/Placeholders/Tiles/zone_01_tile` … `zone_16_tile` (16 `MapTile`s on the `Zones` layer: a translucent colored diamond with its number, hues spread so neighbors differ; the big field needs up to 12 zones) on a new `Zones` palette (`Art/Palettes/Zones.prefab`); a `Zones` tilemap on every shipped map prefab (on `Overlay`, so it shows above units while painting in the prefab); `field.asset` and `cellar.asset` converted: the field's 12 rat points become one zone painted on their 12 cells with `Count` 12; the cellar's rat king becomes a one-cell zone
- Modify: `docs/design/world-and-locations.md` (painted zones, the bake checks), guidelines 4.6 (zones in maps) and 5 (painting zones: the `Zones` palette and tilemap, not drawn in play)
- Test: `Tests/EditMode/Authoring/MapReaderTests.cs`, `ContentAssetConverterTests.cs`, `Tests/EditMode/Content/LocationMapsTests.cs`, `MapViewTests.cs`

**Rules [builder]:** a zone is all cells of its tile on the location's `Zones` tilemap; only walkable cells count (a zone tile under a wall is ignored, not an error, so painting a zone over a grove is quick). Each zone tile names one zone of the location. Bake errors (`ArgumentException` naming the location, and the cell and tile where there is one): a zone entry without a tile or enemy, two entries with the same tile, a painted zone tile no entry names, a zone with no walkable cell, a non-`Zones` tile on the `Zones` tilemap or a zone tile on another tilemap, a zone tile without ground under it.

**Interfaces:**
- Consumes: `SpawnZoneDefinition` (Task 7).
- Produces: `MapLayer.Zones`, `LocationMap.Zones`, `LocationAsset.SpawnZones`, `MapReader` zone cells (`Dictionary<MapTile, List<int2>>` in its result).

- [ ] **Step 1: Write failing tests**

```csharp
// MapReaderTests
[Test] public void Read_ZoneCellsPerTile()
[Test] public void Read_ZoneUnderWall_Skipped()
[Test] public void Read_UnknownZoneTile_Throws()                // Review Focus 5
[Test] public void Read_ZoneTileOnGround_Throws()
[Test] public void Read_ZoneWithoutGround_Throws()
// ContentAssetConverterTests
[Test] public void Convert_ZoneEntry_GetsItsPaintedCells()
[Test] public void Convert_TwoEntriesSameTile_Throws()
[Test] public void Convert_EntryWithoutTile_Throws()
// LocationMapsTests
[Test] public void EveryShippedMap_HasZonesTilemapOnOverlay()
[Test] public void EveryShippedCombatLocation_EveryZonePainted()
// MapViewTests
[Test] public void DrawnMap_ZonesHidden()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement** and run the batchmode script; delete it after.
- [ ] **Step 4: Run the whole EditMode suite; the PlayMode smoke test through the script.**
- [ ] **Step 5: Commit** `feat: spawn zones painted on the map (Large maps Task 8)`.

### Task 9: Wolves and bandits

**Reviewers:** architecture, design

Skills: `sprite-editor`, `manage-sprite-atlas` (batchmode script).

**Files:**
- Create: `Content/Enemies/wolf.asset`, `bandit.asset`; `Content/LootTables/wolf_loot.asset`, `bandit_loot.asset` (each enemy its own table, design rule); `Content/Skills/wolf_bite.asset`, `bandit_slash.asset` (their basic attacks, `ImpactTicks` and hit frames like the rat's); all in `ContentCatalog`
- Create (batchmode script): placeholder sheets `Art/Placeholders/Units/wolf*.png` (a four-legged silhouette, gray, about 1.3× the rat's width) and `bandit*.png` (the humanoid shape with a dark hood and a short blade), every clip like the rat's, in `UnitsAtlas`
- Modify: `docs/design/world-and-locations.md` (shipped enemies list), `docs/design/combat.md` if a rule changes (none expected)
- Test: `Tests/EditMode/Content/LooksTests.cs` (new looks complete, sizes, ppu), `ItemContentTests.cs`/`ContentBlobTests.cs` (shipped content bakes; each enemy its own loot table)

**Starting numbers [builder, content; Yura tunes]:** wolf: MaxHp 70, Attack 10, Defense 2, AggroRange 6, experience 45, gold 2–5, loot: a wolf pelt resource (new item `wolf_pelt`, `IsSellable` with a low `Price`, `MaxStack` like other resources) and a small chance of a rank-1 item. Bandit: MaxHp 140, Attack 15, Defense 5, AggroRange 6, experience 100, gold 6–14, loot: rank-1 and rank-2 equipment at small chances, health potions. The rat and the rat king stay as they are. The order rat < wolf < bandit in HP, attack and rewards is tested, not the values.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void ShippedEnemies_EachHasItsOwnLootTable()          // extended to wolf and bandit
[Test] public void ShippedEnemies_DifficultyOrder_RatWolfBandit()   // MaxHp, Attack, experience strictly rising
[Test] public void ShippedLooks_WolfAndBandit_Complete()
[Test] public void ShippedLooks_InUnitsAtlas()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement** (script, then delete it).
- [ ] **Step 4: Run the whole EditMode suite.**
- [ ] **Step 5: Commit** `feat: wolves and bandits (Large maps Task 9)`.

### Task 10: The 200×200 field

**Reviewers:** architecture, design, performance

Skills: `create-tile-palette-or-rule-tiles` (batchmode script).

**Files:**
- Create (throwaway batchmode script, deleted after): repaints `field_map.prefab` at 200×200 and rewrites `field.asset`'s zones; creates `Art/Palettes/GrassMix.asset`, a 2D Tilemap Extras `RandomBrush` over `grass_a/b/c_tile` (so Yura paints mixed grass with one brush)
- Modify: `.gitattributes` (map prefabs `-diff`)
- Modify: `docs/design/world-and-locations.md` (the field: size, zones near and far), guidelines 5 (the GrassMix brush)
- Test: `Tests/EditMode/Content/LocationMapsTests.cs`, `Tests/EditMode/Content/ShippedFieldTests.cs` (new), tests that pin the old field (`ShippedContent` users, the converter's location count tests: they check the shipped list, not 34×34)

**Layout [builder; Yura repaints freely afterwards]:** ground: mixed grass (random a/b/c, seeded in the script so reruns match), a road from the entry across the map with a branch to each zone group; border of trees two cells deep; groves (tree clusters) and fence lines spread between zones, about 10% of cells blocked overall, every walkable cell in one region (tested); bushes on `Decor`. Entry near the (8, 8) corner. Zones (about 150 enemies): zones differ in size and count (Yura); 5 rat zones of 6–14 within 40 cells of the entry, the nearest within `DefaultSearchRadius` of it; 4 wolf zones of 8–10 between 60 and 120 cells away; a bandit camp (2–3 zones of 6–8, inside a fenced clearing with two openings) in the far corner. Respawn: rat zones as the field's rats today, wolves about 1.5 times that, bandits about 3 times.

- [ ] **Step 1: Write failing tests**

```csharp
// ShippedFieldTests
[Test] public void ShippedField_Is200x200()
[Test] public void ShippedField_OneWalkableRegion()
[Test] public void ShippedField_EntryWithinSearchRadiusOfAZone()     // Review Focus 1, uses the shipped SimConfigAuthoring's DefaultSearchRadius
[Test] public void ShippedField_ZonesOfDifferentEnemiesApartByMoreThanDefaultSearch() // nearest cells of a rat and a wolf zone (or wolf and bandit) farther apart than DefaultSearchRadius + RegroupDistance
[Test] public void ShippedField_ZonesByDistance_RatsNearWolvesMidBanditsFar()
[Test] public void ShippedField_AboutAHundredFiftyEnemies()        // total count in [120, 180]
[Test] public void ShippedField_BlockedShareAboutTenPercent()      // in [5%, 15%]
// LocationMapsTests: the existing checks (ground under props, tiles on their layers) run on the new field unchanged
[Test] public void GrassMixBrush_UsesTheThreeGrassTiles()
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement** (script, then delete it).
- [ ] **Step 4: Run the whole EditMode suite; the PlayMode smoke test through the script with a screenshot of the field around the entry.**
- [ ] **Step 5: Commit** `feat: the 200x200 field with rat, wolf and bandit zones (Large maps Task 10)`.

### Task 11: Measured on the big field

**Reviewers:** architecture, performance

**Files:**
- Modify: `Tests/EditMode/Performance/StressTests.cs` (a case on the shipped field content)
- Create: `Tests/PlayMode/BigFieldTests.cs` (rendered, like `WallDenseFieldTests`)
- Modify: guidelines section 6 (the measured numbers and ceilings)

- [ ] **Step 1: Write the tests**

```csharp
// StressTests
[Test] public void BigField_FourGroups_TickUnderCeiling()
// the shipped field: all zones full (about 150 enemies), four groups of four tanks fighting in four different zones,
// one character per group ordered across the map every 50 ticks (long paths, partial paths), 600 measured ticks:
// average < TickCeilingMs, spawn tick < SpawnTickCeilingMs, p99 and worst printed
[Test] public void BigField_PathSearchesPerTick_Printed()   // searches, expanded cells and partial paths per tick, printed for the report
// BigFieldTests (PlayMode, rendered)
[UnityTest] public IEnumerator BigField_WatchedGroupInRatZone_FrameUnderCeiling()   // the ceiling of section 6's rendered case
```

- [ ] **Step 2: Run through `tools/run-editmode-tests.ps1` (editor closed).** Over a ceiling: `superpowers:systematic-debugging`, profile, fix in this task (the likely knobs: `MaxSearchNodes`, `RepathIntervalTicks`, the wall tilemaps' sort mode); a fix that changes a rule goes to Yura first.
- [ ] **Step 3: Record the numbers in guidelines section 6 and the task report.**
- [ ] **Step 4: Commit** `test: stress and rendered frame on the big field (Large maps Task 11)`.

### Task 11b: Spread reserves a manual member's target

**Reviewers:** architecture, design, performance

**Origin:** Yura, 2026-12-08 (answer to M1's open question 4, "spread mode doesn't reserve a manual member's target": reserve it).

**Files:**
- Modify: `Sim/AI/CharacterDecisionSystem.cs` (before a location's members decide, claim the attack target of each manual-control member of a spread group in `GroupLeaders`, in `PersistentId` order; a target that is no longer a living enemy of that location claims nothing)
- Modify: `docs/design/combat.md` ("Spread": the rule below)
- Modify: `docs/plans/roadmap.md` (under "Death: bodies stay in the location": **[Yura, 2026-12-08]** a rejoined first member first walks to its group and the next living member leads meanwhile; no code in this plan)
- Test: `Tests/EditMode/AI/SpreadModeTests.cs`

**Rule [Yura, 2026-12-08]:** in a group's spread target mode, a member under manual control whose current attack target is an enemy reserves that enemy exactly like an autobattle member's pick does, so the group's autobattle members pick another enemy when one is available; when no other candidate is available they fall back as spread does today (they may share the reserved enemy).

**Constraints:** no new random draws; deterministic order (claims collected in the existing member order); no allocation per tick beyond the existing containers.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Spread_ManualMemberTarget_Reserved()                     // manual member attacks enemy A; an autobattle member with A and B in range picks B
[Test] public void Spread_ManualTargetOnlyEnemy_AutobattleStillAttacks()     // only A exists: the autobattle member still attacks A (fallback as today)
[Test] public void Spread_ManualMemberWithoutAttackTarget_ReservesNothing()  // manual member moving/idle: nothing reserved
[Test] public void Focus_And_Defend_Unchanged_ByManualTarget()               // other modes keep today's picks
```

- [ ] **Step 2: Run, expect failures.**
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run the whole EditMode suite through `tools/run-editmode-tests.ps1` (editor closed), the stress tests included.**
- [ ] **Step 5: Commit** `feat: spread mode reserves a manual member's target (Large maps Task 11b)`.

M2 ends: the milestone's whole-PR review (architecture, design, performance), its fixes, the PR with the status lines updated; then the whole-`main` review of the plan by every role.
