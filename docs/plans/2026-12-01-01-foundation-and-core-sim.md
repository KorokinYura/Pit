# Plan 01: Unity DOTS foundation and core simulation — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** done (plan PRs #3, #4; code PR #5).

**Goal:** A Unity 6 project on Unity DOTS in which several groups of hired characters move freely and fight at the same time in different locations (manual control or autobattle), gain experience, gold and loot, die and return to the roster pool, fully covered by EditMode tests. The code is final: later plans add features on top of it, they do not rewrite it.

**Architecture:** One ECS `World`. All gameplay runs in `FixedStepSimulationSystemGroup` at 10 ticks per second, split into ordered subgroups (command → input → action → Unity Physics → resolve → reward). Movement is free (continuous positions): units are dynamic Unity Physics bodies (sphere colliders on the ground plane, no gravity, no rotation) that physics separates from walls and each other; navigation is A* over a coarse walkability grid baked from the location map, smoothed into straight segments with physics sphere casts. All locations live in the same world and the same physics world, each offset far apart in space, and are told apart by the `LocationId` shared component. Mechanics talk through request entities, event entities and enableable tags, never callbacks. Content is authored as ScriptableObjects and read at runtime from one `ContentBlob` blob asset. Managed code (composition root, command sender) uses VContainer DI.

**Tech Stack:** Unity 6 LTS, Entities, Burst, Collections, Mathematics, Transforms, Unity Physics, Unity Test Framework (NUnit, EditMode), VContainer (OpenUPM).

**Spec:** `docs/specs/2026-11-30-iso-rpg-design.md` in the project's shared folder (sections 5.1–5.3c, combat from 5.5, architecture in 7). Rules: `CLAUDE.md` and `docs/architecture/dots-guidelines.md` in this repository. Later plans are listed in the "Roadmap" at the end.

**Where it runs:** Unity cannot run in the cloud container. Every task is executed on Yura's PC (`E:\MyProjects\Pit`, the repository root is the Unity project root) through a Remote Control session. Prerequisite before Task 1: a Unity 6 LTS editor installed through Unity Hub and an active (free Personal) license.

## Global Constraints

- English only in code, comments, identifiers, logs, commits and docs.
- Dependency injection everywhere: managed services through VContainer constructor injection; ECS systems receive dependencies only as singleton components, blobs and lookups (never `static` fields, never service locators).
- `static` only where strictly necessary: Unity/Entities entry points, Baker classes, `[BurstCompile]` requirements. Rules and formulas are instance methods on config singleton components (`CombatRules`, `StatRules`, `EffectRules`, `LevelingRules`, `MovementRules`), so tests and later balance changes inject different values.
- Naming: short and informative. Methods are verb phrases (`CalculateDamage`, `TryAdd`, `FindPath`), parameters name their role (`float2 targetPosition`, `Entity killer`, `int attackSpeed`). No abbreviations except `id`, no `Manager`/`Helper`/`Util` suffixes, no `Data` suffix on components.
- SOLID: one system = one responsibility; new content = new data, not new code; new upgrade/effect kinds = new components, existing systems untouched; managed code depends on interfaces (`ISimCommandSender`).
- Free movement: positions are continuous (`float`), 1 world unit = 1 map tile. The simulation works on the flat ground plane (x, y; z is always 0); the isometric projection exists only in presentation (Plan 03).
- Rules math (HP, stats, damage, chances in permille 0–1000, percents) is integer only; positions, distances, ranges and speeds are `float`. Randomness only through the `SimRandom` singleton (`Unity.Mathematics.Random`).
- Distances between units are edge to edge: `distance(centers) - radiusA - radiusB`. Every skill/aggro/pickup range is compared against that.
- Determinism (same machine, same build): units of one location are processed in ascending `PersistentId` order; ties in "nearest" choices go to the smaller `PersistentId`; Unity Physics is deterministic for the same inputs.
- Location `i` (registry index) has its origin at `(i * LocationSpacing, 0)`; content positions are local to the location.
- Values (copied into config/rules defaults, Task 17 authoring defaults and `TestConfig` in tests): `TicksPerSecond = 10`, `GroundItemDespawnTicks = 600`, `InventorySlotCount = 20`, `SkillBarSlotCount = 8`, `MaxActiveCharacters = 4`, `LootSafeRadius = 5`, `PickupRadius = 0.3`, `XpBase = 50`, `MinSpeedPercent = 10`, `BaseMoveSpeed = 2.5` (units per second at MoveSpeed 100), `RepathIntervalTicks = 5`, `WaypointReachDistance = 0.1`, `RetargetDistance = 0.5`, `YieldDistance = 0.1`, `MinDamage = 1`, `HalfChanceResist = 100`, `ReturnHomeDistance = 0.2`, `LootScatter = 0.3`, `LocationSpacing = 1000`, `UnitRadius = 0.3` (default body radius of classes and enemies).
- Combat result must not depend on which group is observed (spec anti-goal), except manual orders for the observed group.
- A manually controlled character outside the observed group behaves as on autobattle (spec 5.3).
- Death: the character leaves the location and its group and goes to the pool; level, experience and inventory are kept (spec 5.2).
- Kill experience is split evenly among living members of the killer's group in the same location (spec 5.3).
- One instance per location; enemies respawn endlessly on the spawn point timer (spec 5.3a).
- Inventory: slot-limited, no weight; resources stack, equipment is 1 per slot; a full inventory still tops up existing stacks (spec 5.3b).
- Debuffs land with a chance reduced by the target's `DebuffResist`; buffs always land (spec 5.3c).
- Tests: `tools/run-editmode-tests.ps1` (Task 1). Every task ends with its tests green; run the full suite only in Task 19 or when a task says so.

## Review Focus

1. **A whole group dies** in an unobserved location: all members end up in the pool, the group is empty with no location, the location keeps ticking. → `AllMembersDie_GroupEmptied_LocationKeepsTicking` in Task 16.
2. **Two groups in one location** share enemies; only the killer's group gets experience. → `TwoGroupsSameLocation_XpOnlyToKillersGroup` in Task 16.
3. **Full inventory:** a resource with an existing stack is picked up, new equipment stays on the ground and disappears after 600 ticks. → `FullInventory_StacksResource_LeavesEquipment_ThenDespawns` in Task 15.
4. **Unreachable enemy** (behind a wall): the unit neither throws nor freezes the tick; it picks another target or stands. → `UnreachableEnemy_UnitIdlesWithoutException` in Task 14.
5. **Death from a DoT:** the kill is credited to the effect's source (experience and loot are given). → `DotKill_CreditsEffectSource` in Task 16.
6. **A crowd at a doorway:** several units walking through a one-tile gap don't get stuck forever or tunnel through walls. → `Crowd_PassesDoorwayWithoutTunneling` in Task 9.

---

## File structure

```
Packages/manifest.json                      Entities, Burst, Collections, Mathematics, Physics, Test Framework, VContainer
tools/run-editmode-tests.ps1                runs EditMode tests in batchmode
Assets/_Pit/Scripts/Sim/Pit.Sim.asmdef
  Core/        SimGroups.cs, SimClock.cs, SimClockSystem.cs, SimEvent.cs, PersistentId.cs, SimRandom.cs, SimConfig.cs, PersistentIdComparer.cs
  Content/     ContentId.cs, ContentBlob.cs (+ *Blob structs), ContentDatabase.cs, ContentDefinitions.cs (+ *Definition classes), ContentBlobBuilder.cs
  Stats/       StatType.cs, StatBlock.cs, StatModifier.cs, StatComponents.cs, StatRules.cs, RecalculateStatsSystem.cs
  Physics/     CollisionLayers.cs, ColliderLibrary.cs, ColliderLibrarySystem.cs, UnitBody.cs, UnitSensor.cs
  Navigation/  NavGridView.cs, GridPathfinder.cs, PathSmoother.cs, PathWaypoint.cs
  Locations/   LocationComponents.cs, LocationRegistry.cs, LocationBootstrapSystem.cs
  Units/       UnitComponents.cs, UnitFactory.cs
  Roster/      CharacterComponents.cs, GroupComponents.cs, RosterRequests.cs, HireCharacterSystem.cs, CreateGroupSystem.cs,
               DisbandGroupSystem.cs, SendGroupSystem.cs, RecallGroupSystem.cs, ObserveGroupSystem.cs
  Items/       InventorySlot.cs, InventoryEditor.cs
  Movement/    MoveComponents.cs, MovementRules.cs, UnitMovementSystem.cs
  Effects/     EffectComponents.cs, EffectRules.cs, ApplyEffectSystem.cs, EffectTickSystem.cs
  Combat/      CombatComponents.cs, CombatRules.cs, SkillExecutionSystem.cs, ApplyDamageSystem.cs, DeathSystem.cs
  AI/          DecisionRules.cs, EnemySpawnSystem.cs, EnemyDecisionSystem.cs, CharacterDecisionSystem.cs, ManualCommandSystem.cs
  Loot/        LootComponents.cs, LootDropSystem.cs, LootPickupSystem.cs, GroundItemDespawnSystem.cs
  Progression/ LevelingRules.cs, PlayerWallet.cs, KillRewardSystem.cs, LevelUpSystem.cs, EnemyDeathSystem.cs, CharacterDeathSystem.cs
Assets/_Pit/Scripts/Authoring/Pit.Authoring.asmdef   ContentAssets/*.cs (ScriptableObjects), ContentAssetConverter.cs, ContentCatalogAuthoring.cs, SimConfigAuthoring.cs
Assets/_Pit/Scripts/App/Pit.App.asmdef (+ csc.rsp)   PitLifetimeScope.cs, ISimCommandSender.cs, SimCommandSender.cs, SimTimestepSystem.cs
Assets/_Pit/Tests/EditMode/Pit.Tests.EditMode.asmdef
  Support/     SimTestWorld.cs, TestContent.cs, TestConfig.cs, SimStateHasher.cs
  <Feature>/   <Feature>Tests.cs   (mirrors Sim folders)
```

Namespaces mirror folders: `Pit.Sim.Core`, `Pit.Sim.Combat`, `Pit.Authoring`, `Pit.App`, `Pit.Tests.Combat`.

### Tick order (fixed for the whole plan)

```
FixedStepSimulationSystemGroup (Timestep = 1 / TicksPerSecond)
  SimCommandGroup   SimClockSystem (OrderFirst), LocationBootstrapSystem, HireCharacterSystem, CreateGroupSystem,
                    DisbandGroupSystem, SendGroupSystem, RecallGroupSystem, ObserveGroupSystem, ManualCommandSystem
  SimInputGroup     EnemySpawnSystem (OrderFirst), EnemyDecisionSystem, CharacterDecisionSystem
  SimActionGroup    UnitMovementSystem (sets velocities), SkillExecutionSystem, EffectTickSystem, LootPickupSystem
  PhysicsSystemGroup (Unity Physics: build world, step, write positions back)
  SimResolveGroup   ApplyEffectSystem, RecalculateStatsSystem, ApplyDamageSystem, DeathSystem
  SimRewardGroup    KillRewardSystem, LootDropSystem, EnemyDeathSystem, CharacterDeathSystem, LevelUpSystem, GroundItemDespawnSystem
```

`SimActionGroup` is `[UpdateBefore(typeof(PhysicsSystemGroup))]`, `SimResolveGroup` is `[UpdateAfter(typeof(PhysicsSystemGroup))]`. Spatial queries in input/action systems read `PhysicsWorldSingleton`, which holds the world built in the previous tick: a body found there can belong to an entity destroyed since, so every query result is checked with `Exists` and `Dead`.

Structural changes: main-thread systems record into a local `EntityCommandBuffer(Allocator.Temp)` and call `Playback(state.EntityManager)` at the end of `OnUpdate`, so the next system in the tick sees the result. Request entities are destroyed by the system that consumes them. Event entities carry the `SimEvent` tag and live until `SimClockSystem` destroys them at the start of the next tick (so presentation can read them between ticks).

---

### Task 1: Unity project, packages, assemblies, test runner

**Files:**
- Create: Unity project at the repository root (`Assets/`, `Packages/`, `ProjectSettings/`) with the Unity 6 LTS editor ("Universal 2D" template).
- Modify: `Packages/manifest.json` — add the latest versions the Package Manager lists as compatible for: `com.unity.entities`, `com.unity.burst`, `com.unity.collections`, `com.unity.mathematics`, `com.unity.physics`, `com.unity.test-framework`, `jp.hadashikick.vcontainer` (scoped registry `https://package.openupm.com`, scope `jp.hadashikick.vcontainer`). Remove `com.unity.visualscripting`, `com.unity.collab-proxy`, `com.unity.multiplayer.center` if the template added them.
- Create: `Assets/_Pit/Scripts/Sim/Pit.Sim.asmdef` (refs: `Unity.Entities`, `Unity.Burst`, `Unity.Collections`, `Unity.Mathematics`, `Unity.Transforms`, `Unity.Physics`; `allowUnsafeCode: false`; `noEngineReferences: false` because Entities needs it).
- Create: `Assets/_Pit/Scripts/Authoring/Pit.Authoring.asmdef` (refs: `Pit.Sim`, `Unity.Entities`, `Unity.Entities.Hybrid`, `Unity.Collections`, `Unity.Mathematics`).
- Create: `Assets/_Pit/Scripts/App/Pit.App.asmdef` (refs: `Pit.Sim`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`, `VContainer`) and `Assets/_Pit/Scripts/App/csc.rsp` with `-nullable:enable`.
- Create: `Assets/_Pit/Tests/EditMode/Pit.Tests.EditMode.asmdef` (Editor platform only, `UNITY_INCLUDE_TESTS` constraint, refs: all four above, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`, `Unity.Transforms`, `Unity.Physics`, `VContainer`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, precompiled `nunit.framework.dll`) and `csc.rsp` with `-nullable:enable`.
- Create: `tools/run-editmode-tests.ps1`
- Test: `Assets/_Pit/Tests/EditMode/Core/ProjectSmokeTests.cs`

- [ ] **Step 1: Create the project and packages** as listed. Open once in the editor (or `Unity.exe -batchmode -quit -projectPath <repo>`) so `Packages/packages-lock.json` and `ProjectSettings/ProjectVersion.txt` are generated; commit both.

- [ ] **Step 2: Write `tools/run-editmode-tests.ps1`**

Parameters: `[string]$Filter = ""`. Reads the editor path from `$env:UNITY_EDITOR` (fails with a clear message if unset). Runs `& $env:UNITY_EDITOR -batchmode -nographics -projectPath (repo root) -runTests -testPlatform EditMode -testResults TestResults/editmode.xml` plus `-testFilter $Filter` when given; prints passed/failed counts from the XML; exits with the editor's exit code. Add `TestResults/` to `.gitignore`.

- [ ] **Step 3: Write the smoke test**

```csharp
public sealed class ProjectSmokeTests
{
    [Test]
    public void World_CanBeCreatedAndDisposed()
    {
        using var world = new World("Smoke");
        Assert.That(world.IsCreated, Is.True);
    }
}
```

- [ ] **Step 4: Run** `tools/run-editmode-tests.ps1` — expected: 1 passed, 0 failed, exit code 0.

- [ ] **Step 5: Commit** `chore: unity project with DOTS packages, assemblies and test runner`

---

### Task 2: Simulation core — groups, clock, events, ids, random, config, test world

**Files:**
- Create: `Sim/Core/SimGroups.cs`, `SimClock.cs`, `SimClockSystem.cs`, `SimEvent.cs`, `PersistentId.cs`, `SimRandom.cs`, `SimConfig.cs`, `PersistentIdComparer.cs`
- Create: `Tests/EditMode/Support/SimTestWorld.cs`, `TestConfig.cs`
- Test: `Tests/EditMode/Core/SimClockTests.cs`

**Interfaces:**
- Produces:
  - Groups (all `public partial class … : ComponentSystemGroup`): `SimCommandGroup` `[UpdateInGroup(typeof(FixedStepSimulationSystemGroup), OrderFirst = true)]`, `SimInputGroup` after `SimCommandGroup`, `SimActionGroup` after `SimInputGroup`, `SimResolveGroup` after `SimActionGroup`, `SimRewardGroup` after `SimResolveGroup`.
  - `struct SimClock : IComponentData { uint Tick; }` (singleton)
  - `struct SimEvent : IComponentData {}` (tag on event entities)
  - `partial struct SimClockSystem : ISystem` — `[UpdateInGroup(typeof(SimCommandGroup), OrderFirst = true)]`; `RequireForUpdate<SimClock>`; destroys all entities with `SimEvent`, then `Tick++`.
  - `struct PersistentId : IComponentData { ulong Value; }`; `struct PersistentIdAllocator : IComponentData { ulong NextValue; ulong Allocate(); }` (singleton, `Allocate` returns `NextValue++`, first value 1).
  - `struct SimRandom : IComponentData { Unity.Mathematics.Random Value; bool RollPermille(int chancePermille); }` (singleton; `RollPermille` = `Value.NextInt(0, 1000) < chancePermille`, mutates `Value`).
  - `struct SimConfig : IComponentData { int TicksPerSecond; int GroundItemDespawnTicks; int InventorySlotCount; int SkillBarSlotCount; int MaxActiveCharacters; float LootSafeRadius; float PickupRadius; float LootScatter /* added in Task 15 */; float LocationSpacing; }` (singleton)
  - `struct PersistentIdComparer : IComparer<Entity> { PersistentIdComparer(ComponentLookup<PersistentId> persistentIds); }` — compares by `PersistentId.Value`.
  - Test support: `sealed class SimTestWorld : IDisposable { SimTestWorld(ContentDefinitions? content = null, uint seed = 1); World World; EntityManager EntityManager; uint CurrentTick; void Tick(int count = 1); T GetSingleton<T>() where T : unmanaged, IComponentData; int CountEntitiesWith<T>(); void Dispose(); }` and `sealed class TestConfig { SimConfig CreateSimConfig(); }` with the Global Constraints values. Later tasks extend `TestConfig` with `CreateCombatRules()` etc. and `SimTestWorld` with request helpers.

`SimTestWorld` builds the world like this: `World = new World("SimTest")`; take `DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default)` filtered to types from the `Pit.Sim` assembly and pass them to `DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups(World, systems)`; set `FixedStepSimulationSystemGroup.RateManager = null`; create singletons `SimClock`, `PersistentIdAllocator { NextValue = 1 }`, `SimRandom { Value = new Random(seed) }`, `SimConfig` and (from Task 3 on) `ContentDatabase` built from `content ?? new TestContent().Create()`. `Tick(count)` loops: `World.SetTime(new TimeData(elapsed, 1f / TicksPerSecond))`, then `World.GetExistingSystemManaged<FixedStepSimulationSystemGroup>().Update()`. If the installed Entities version renamed `GetAllSystems`, use its replacement that returns system types; record the call in `docs/architecture/dots-guidelines.md` section 6.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Tick_AdvancesClockByOne()
{
    using var sim = new SimTestWorld();
    sim.Tick(3);
    Assert.That(sim.GetSingleton<SimClock>().Tick, Is.EqualTo(3u));
}
[Test] public void EventEntities_LiveUntilNextTick()
{
    using var sim = new SimTestWorld();
    var evt = sim.EntityManager.CreateEntity(typeof(SimEvent));
    Assert.That(sim.EntityManager.Exists(evt), Is.True);
    sim.Tick();
    Assert.That(sim.EntityManager.Exists(evt), Is.False);
}
[Test] public void PersistentIdAllocator_StartsAtOneAndIncrements()
{
    var allocator = new PersistentIdAllocator { NextValue = 1 };
    Assert.That(allocator.Allocate(), Is.EqualTo(1ul));
    Assert.That(allocator.Allocate(), Is.EqualTo(2ul));
}
[Test] public void SimRandom_RollPermilleBounds()
{
    var random = new SimRandom { Value = new Unity.Mathematics.Random(5) };
    for (int i = 0; i < 1000; i++)
    {
        Assert.That(random.RollPermille(0), Is.False);
        Assert.That(random.RollPermille(1000), Is.True);
    }
}
[Test] public void SameSeed_SameSequence()
{
    var a = new SimRandom { Value = new Unity.Mathematics.Random(9) };
    var b = new SimRandom { Value = new Unity.Mathematics.Random(9) };
    for (int i = 0; i < 100; i++) Assert.That(a.RollPermille(500), Is.EqualTo(b.RollPermille(500)));
}
```

- [ ] **Step 2: Run** `tools/run-editmode-tests.ps1 -Filter Pit.Tests.Core` — expected: FAIL (types missing, compile error).
- [ ] **Step 3: Implement** the types from Interfaces.
- [ ] **Step 4: Run** the same filter — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): system groups, clock, events, ids, random, config`

---

### Task 3: Content model and blob

**Files:**
- Create: `Sim/Content/ContentId.cs`, `ContentDefinitions.cs`, `ContentBlob.cs`, `ContentDatabase.cs`, `ContentBlobBuilder.cs`
- Create: `Sim/Stats/StatType.cs`, `StatBlock.cs`, `StatModifier.cs` (needed by content; stat logic comes in Task 6)
- Create: `Tests/EditMode/Support/TestContent.cs`
- Modify: `SimTestWorld` (create `ContentDatabase` singleton)
- Test: `Tests/EditMode/Content/ContentBlobTests.cs`

**Interfaces:**
- Produces:
  - `readonly struct ContentId : IEquatable<ContentId> { ContentId(string key); int Value; bool IsNone => Value == 0; }` — `Value` = `(int)xxHash3.Hash64(new FixedString64Bytes(key)).x`; `ContentId(string key)` throws `ArgumentException` for empty keys. `default` = none.
  - `enum StatType { MaxHp = 0, Attack = 10, Defense = 20, DebuffResist = 30, AttackSpeed = 40, MoveSpeed = 50 }`
  - `struct StatBlock { int MaxHp, Attack, Defense, DebuffResist, AttackSpeed, MoveSpeed; int Get(StatType stat); void Set(StatType stat, int value); }`
  - `struct StatModifier : IBufferElementData { StatType Stat; int Flat; int Percent; ContentId SourceEffectId; }`
  - `enum SkillTarget { Self = 0, Enemy = 10, Ally = 20, Group = 30 }`; `enum ItemKind { Resource = 0, Equipment = 10, Consumable = 20 }`
  - Managed definitions (plain `sealed class`es with public fields, used by the builder, tests and the authoring converter): `ContentDefinitions { List<ClassDefinition> Classes; List<SkillDefinition> Skills; List<EffectDefinition> Effects; List<EnemyDefinition> Enemies; List<ItemDefinition> Items; List<LootTableDefinition> LootTables; List<LocationDefinition> Locations; }`, `ClassDefinition { string Key; StatBlock BaseStats; StatBlock GrowthPerLevel; float BodyRadius; string BasicAttackSkill; List<string> Skills; }`, `SkillDefinition { string Key; SkillTarget Target; float Range; int CooldownTicks; int DamagePercent; string? Effect; int EffectChancePermille = 1000; }`, `EffectDefinition { string Key; bool IsDebuff; int DurationTicks; List<StatModifier> Modifiers; int DamagePerSecond; }`, `EnemyDefinition { string Key; StatBlock Stats; float BodyRadius; string BasicAttackSkill; List<string> Skills; int XpReward; int GoldMin; int GoldMax; string? LootTable; float AggroRange; }`, `ItemDefinition { string Key; ItemKind Kind; int MaxStack; }`, `LootEntryDefinition { string Item; int ChancePermille; int Min; int Max; }`, `LootTableDefinition { string Key; List<LootEntryDefinition> Entries; }`, `SpawnPointDefinition { float2 Position; string Enemy; int RespawnTicks; }`, `LocationDefinition { string Key; int2 Size /* nav grid cells = tiles */; List<int2> BlockedCells; List<SpawnPointDefinition> SpawnPoints; float2 EntryPosition; bool IsHub; }` (positions are local to the location).
  - Blob structs: `ClassBlob { ContentId Id; StatBlock BaseStats; StatBlock GrowthPerLevel; float BodyRadius; ContentId BasicAttackSkillId; BlobArray<ContentId> SkillIds; }`, `SkillBlob { ContentId Id; SkillTarget Target; float Range; int CooldownTicks; int DamagePercent; ContentId EffectId; int EffectChancePermille; }`, `EffectBlob { ContentId Id; bool IsDebuff; int DurationTicks; BlobArray<StatModifier> Modifiers; int DamagePerSecond; }`, `EnemyBlob { ContentId Id; StatBlock Stats; float BodyRadius; ContentId BasicAttackSkillId; BlobArray<ContentId> SkillIds; int XpReward; int GoldMin; int GoldMax; ContentId LootTableId; float AggroRange; }`, `ItemBlob { ContentId Id; ItemKind Kind; int MaxStack; }`, `LootEntryBlob { ContentId ItemId; int ChancePermille; int Min; int Max; }`, `LootTableBlob { ContentId Id; BlobArray<LootEntryBlob> Entries; }`, `SpawnPointBlob { float2 Position; ContentId EnemyId; int RespawnTicks; }`, `LocationBlob { ContentId Id; int2 Size; BlobArray<bool> Walkable /* index = y * Size.x + x */; BlobArray<SpawnPointBlob> SpawnPoints; float2 EntryPosition; bool IsHub; }`.
  - `struct ContentBlob { BlobArray<ClassBlob> Classes; BlobArray<SkillBlob> Skills; BlobArray<EffectBlob> Effects; BlobArray<EnemyBlob> Enemies; BlobArray<ItemBlob> Items; BlobArray<LootTableBlob> LootTables; BlobArray<LocationBlob> Locations; BlobArray<int> LocationOrder /* indices into Locations in definition order */; }` with instance lookups `int FindClass(ContentId id)`, `FindSkill`, `FindEffect`, `FindEnemy`, `FindItem`, `FindLootTable`, `FindLocation` — binary search over arrays sorted by `Id.Value`, return index or `-1`. Callers use `ref var skill = ref blob.Skills[index]`.
  - `struct ContentDatabase : IComponentData { BlobAssetReference<ContentBlob> Blob; }` (singleton)
  - `sealed class ContentBlobBuilder { BlobAssetReference<ContentBlob> Build(ContentDefinitions definitions); }` — sorts each array by id; throws `ArgumentException` (message contains the key) on a duplicate id within a kind and `KeyNotFoundException` (message contains the key) on a reference to an unknown skill/effect/enemy/item/loot table. `Allocator.Persistent`; the owner disposes it (`SimTestWorld.Dispose`, the baker via `AddBlobAsset`).
  - `sealed class TestContent { ContentDefinitions Create(); }` — exactly:
    - class `warrior`: body radius 0.3; base MaxHp 100, Attack 12, Defense 4, DebuffResist 0, AttackSpeed 100, MoveSpeed 100; growth MaxHp +10, Attack +2, Defense +1; basic attack `slash`; skills `slash`, `battle_cry`.
    - skills (ranges are edge distances in world units): `slash` Enemy, Range 0.5, Cooldown 10, 100%. `battle_cry` Group, Range 0, Cooldown 150, 0%, effect `battle_cry_fx`. `bite` Enemy, Range 0.5, Cooldown 12, 100%. `poison_bite` Enemy, Range 0.5, Cooldown 50, 50%, effect `poison`, chance 500.
    - effects: `battle_cry_fx` buff, 100 ticks, Attack +20%. `poison` debuff, 50 ticks, DamagePerSecond 3.
    - enemies (body radius 0.3): `rat` MaxHp 30, Attack 6, Defense 0, AttackSpeed 100, MoveSpeed 100; basic `bite`; no skills; XP 20; gold 1–3; loot `rat_loot`; AggroRange 5.0. `rat_king` MaxHp 120, Attack 10, Defense 2, speeds 100; basic `bite`; skills `poison_bite`; XP 100; gold 10–20; loot `rat_loot`; AggroRange 6.0.
    - items: `rat_tail` Resource, MaxStack 99. `rusty_sword` Equipment, MaxStack 1.
    - loot `rat_loot`: `rat_tail` 1000‰ ×1–1, `rusty_sword` 100‰ ×1–1.
    - locations (in this order, so registry indices are field 0, cellar 1, arena 2, hub 3): `field` 20×20, no walls, spawn `rat` at (10.5,10.5) respawn 100, entry (1.5,1.5). `cellar` 12×12, spawn `rat_king` at (6.5,6.5) respawn 300, entry (1.5,1.5). `arena` 10×10, no spawns, entry (1.5,1.5) (used by unit tests). `hub` 8×8, no spawns, entry (1.5,1.5), `IsHub = true`. Blob arrays are sorted by id, but `ContentBlobBuilder` keeps a `BlobArray<int> LocationOrder` with the definition order, and `LocationBootstrapSystem` assigns registry indices in that order.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void ContentId_SameKeySameValue() => Assert.That(new ContentId("rat"), Is.EqualTo(new ContentId("rat")));
[Test] public void ContentId_DefaultIsNone() => Assert.That(default(ContentId).IsNone, Is.True);
[Test] public void Build_FindEnemyByKey()
{
    using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
    var index = blob.Value.FindEnemy(new ContentId("rat"));
    Assert.That(blob.Value.Enemies[index].XpReward, Is.EqualTo(20));
}
[Test] public void Build_UnknownId_ReturnsMinusOne()
{
    using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
    Assert.That(blob.Value.FindSkill(new ContentId("nope")), Is.EqualTo(-1));
}
[Test] public void Build_DuplicateKey_Throws()
{
    var definitions = new TestContent().Create();
    definitions.Items.Add(new ItemDefinition { Key = "rat_tail", Kind = ItemKind.Resource, MaxStack = 1 });
    Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.ArgumentException.With.Message.Contains("rat_tail"));
}
[Test] public void Build_UnknownReference_Throws()
{
    var definitions = new TestContent().Create();
    definitions.Skills[0].Effect = "missing_fx";
    Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("missing_fx"));
}
[Test] public void Build_LocationWalkability()
{
    var definitions = new TestContent().Create();
    definitions.Locations.Find(l => l.Key == "arena").BlockedCells.Add(new int2(2, 3));
    using var blob = new ContentBlobBuilder().Build(definitions);
    ref var arena = ref blob.Value.Locations[blob.Value.FindLocation(new ContentId("arena"))];
    Assert.That(arena.Walkable[3 * 10 + 2], Is.False);
    Assert.That(arena.Walkable[0], Is.True);
}
```

(`using var blob` needs a tiny test-only `IDisposable` wrapper or an explicit `blob.Dispose()` in `finally`; pick one and use it everywhere.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Content` — expected: FAIL (compile).
- [ ] **Step 3: Implement** the types from Interfaces.
- [ ] **Step 4: Run** `-Filter Pit.Tests` (Core and Content) — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): content definitions and content blob`

---

### Task 4: Physics setup, navigation grid and location bootstrap

**Files:**
- Create: `Sim/Physics/CollisionLayers.cs`, `ColliderLibrary.cs`, `ColliderLibrarySystem.cs`, `UnitBody.cs`
- Create: `Sim/Navigation/NavGridView.cs`
- Create: `Sim/Locations/LocationComponents.cs`, `LocationRegistry.cs`, `LocationBootstrapSystem.cs`
- Modify: `SimTestWorld` — include the Unity Physics and Unity Transforms systems in the test world (types from assemblies `Unity.Physics` and `Unity.Transforms` besides `Pit.Sim`), create a `PhysicsStep` singleton with `Gravity = float3.zero`; add `Entity GetLocation(string key)` and `float2 ToWorld(string locationKey, float2 localPosition)`.
- Test: `Tests/EditMode/Navigation/NavGridViewTests.cs`, `Tests/EditMode/Locations/LocationBootstrapTests.cs`, `Tests/EditMode/Physics/UnitBodyTests.cs`

**Interfaces:**
- Consumes: `ContentBlob.Locations` (Task 3), `SimConfig`.
- Produces:
  - `struct CollisionLayers { const uint Wall = 1u << 0; const uint Player = 1u << 1; const uint Enemy = 1u << 2; CollisionFilter ForWall(); CollisionFilter ForUnit(TeamKind team); CollisionFilter ForQuery(uint layers); }` — walls collide with units; units collide with walls and all units. (`TeamKind` moves here from Task 8: `enum TeamKind { Players = 0, Enemies = 10 }`.) Constants are `const`, the filter builders are instance methods (a `default(CollisionLayers)` is enough to call them).
  - `struct ColliderLibrary : IComponentData {}` + `struct ColliderLibraryEntry : IBufferElementData { int Key; BlobAssetReference<Collider> Collider; }` (singleton entity with buffer). `struct ColliderLibraryEditor { ColliderLibraryEditor(DynamicBuffer<ColliderLibraryEntry> entries); BlobAssetReference<Collider> GetUnitSphere(float radius, TeamKind team) /* cached by key = radius in millimeters * 10 + team code */; BlobAssetReference<Collider> CreateWallBox(float2 size) /* not cached, still stored for disposal */; }`.
  - `partial struct ColliderLibrarySystem : ISystem` — creates the library singleton in `OnCreate`; in `OnDestroy` disposes every stored collider. Runtime colliders exist only through this library.
  - `readonly struct UnitBody { UnitBody(float2 position, float radius); float2 Position; float Radius; float EdgeDistanceTo(in UnitBody other) /* max(0, |a - b| - ra - rb) */; float EdgeDistanceTo(float2 point) /* max(0, |p - a| - ra) */; }`
  - `struct Location : IComponentData { ContentId DefinitionId; int Index; int ContentIndex; float2 Origin; }`, `struct LocationId : ISharedComponentData { int Index; }`.
  - `struct SpawnPointState : IBufferElementData { Entity AliveEnemy; uint RespawnTick; }` — one per `LocationBlob.SpawnPoints` entry, same order; initial `RespawnTick = 1`.
  - `struct LocationRegistry : IComponentData {}` + `struct LocationEntry : IBufferElementData { Entity Location; }`; `readonly struct LocationLookup { LocationLookup(DynamicBuffer<LocationEntry> entries); Entity GetLocation(int index); bool TryFindLocation(ContentId definitionId, ComponentLookup<Location> locations, out Entity location); }`.
  - `struct NavGridView { NavGridView(BlobAssetReference<ContentBlob> content, int locationContentIndex, float2 origin); int2 Size; bool IsWalkable(int2 cell) /* inside and not blocked */; int2 ToCell(float2 worldPosition) /* floor((p - origin)) */; float2 ToWorld(int2 cell) /* origin + cell + 0.5 */; bool TryFindWalkableCellNear(int2 cell, out int2 walkableCell) /* rings of growing Chebyshev radius, row-major inside a ring */; }`
  - `partial struct LocationBootstrapSystem : ISystem` — `SimCommandGroup` after `SimClockSystem`; `RequireForUpdate<ContentDatabase>`, `RequireForUpdate<ColliderLibrary>`; runs only while no `LocationRegistry` exists. For each entry of `ContentBlob.LocationOrder`, index `i` (registry index): creates the location entity (`Location { Origin = (i * LocationSpacing, 0) }`, `LocationId { i }`, `SpawnPointState` buffer) and static wall bodies: every horizontal run of blocked cells becomes one box (`LocalTransform` at the run's center, z = 0, box height 1 on z, `PhysicsCollider` from `CreateWallBox`, `PhysicsWorldIndex { 0 }`, `LocationId { i }`), plus four boundary boxes 1 unit thick just outside the map. Then the registry.

- [ ] **Step 1: Write failing tests**

```csharp
// NavGridViewTests (arena 10×10, origin (2000, 0), optional wall)
[Test] public void ToCell_RoundsDownFromOrigin() => Assert.That(Arena().ToCell(new float2(2003.7f, 4.2f)), Is.EqualTo(new int2(3, 4)));
[Test] public void ToWorld_IsCellCenter() => Assert.That(Arena().ToWorld(new int2(3, 4)), Is.EqualTo(new float2(2003.5f, 4.5f)));
[Test] public void OutOfBounds_NotWalkable() => Assert.That(Arena().IsWalkable(new int2(10, 0)), Is.False);
[Test] public void Wall_NotWalkable() => Assert.That(Arena(wall: new int2(2, 2)).IsWalkable(new int2(2, 2)), Is.False);
[Test] public void FindWalkableNear_SkipsWall() { Assert.That(Arena(wall: new int2(1, 1)).TryFindWalkableCellNear(new int2(1, 1), out var cell), Is.True); Assert.That(cell, Is.EqualTo(new int2(0, 0))); }

// UnitBodyTests
[Test] public void EdgeDistance_SubtractsRadii() => Assert.That(new UnitBody(new float2(0, 0), 0.3f).EdgeDistanceTo(new UnitBody(new float2(2, 0), 0.3f)), Is.EqualTo(1.4f).Within(1e-5f));
[Test] public void EdgeDistance_OverlapIsZero() => Assert.That(new UnitBody(new float2(0, 0), 0.3f).EdgeDistanceTo(new UnitBody(new float2(0.2f, 0), 0.3f)), Is.EqualTo(0f));

// LocationBootstrapTests
[Test] public void FirstTick_CreatesAllLocationsOnce() { using var sim = new SimTestWorld(); sim.Tick(2); Assert.That(sim.CountEntitiesWith<Location>(), Is.EqualTo(4)); }
[Test] public void Locations_AreFarApart() { using var sim = new SimTestWorld(); sim.Tick(); Assert.That(sim.EntityManager.GetComponentData<Location>(sim.GetLocation("cellar")).Origin, Is.EqualTo(new float2(1000, 0))); }
[Test] public void WallRun_BecomesOneBody()
{
    var content = new TestContent().Create();
    var arena = content.Locations.Find(l => l.Key == "arena");
    arena.BlockedCells.AddRange(new[] { new int2(2, 5), new int2(3, 5), new int2(4, 5) });
    using var sim = new SimTestWorld(content);
    sim.Tick(2);  // bodies exist after physics built the world once
    var world = sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld;
    Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(3.5f, 5.5f)), 0), 0.1f, default(CollisionLayers).ForQuery(CollisionLayers.Wall)), Is.True);
    Assert.That(world.CheckSphere(new float3(sim.ToWorld("arena", new float2(3.5f, 7.5f)), 0), 0.1f, default(CollisionLayers).ForQuery(CollisionLayers.Wall)), Is.False);
}
```

(`Arena(wall)` builds a blob from `TestContent` with the optional wall and wraps `NavGridView` with origin `(2000, 0)` — arena is location index 2.)

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Navigation|Pit.Tests.Locations|Pit.Tests.Physics"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same filter — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): physics layers, collider library, nav grid and location bootstrap`

---

### Task 5: Pathfinding and path smoothing

**Files:**
- Create: `Sim/Navigation/GridPathfinder.cs`, `PathSmoother.cs`, `PathWaypoint.cs`
- Test: `Tests/EditMode/Navigation/GridPathfinderTests.cs`, `PathSmootherTests.cs`

**Interfaces:**
- Consumes: `NavGridView`, `CollisionLayers`, `PhysicsWorldSingleton` (Task 4).
- Produces:
  - `struct GridPathfinder { bool TryFindPath(in NavGridView map, int2 startCell, int2 goalCell, ref NativeList<int2> cells); }`
    - 8 directions, neighbor order fixed: (1,0), (-1,0), (0,1), (0,-1), (1,1), (1,-1), (-1,1), (-1,-1). Step cost 10 straight, 14 diagonal; octile heuristic. A diagonal step is forbidden if either adjacent orthogonal cell is not walkable (no corner cutting).
    - Units are not obstacles (physics separates them); only walls are.
    - `cells` is cleared, then filled without the start cell, ending at `goalCell`. Start equals goal → `true`, empty. Unwalkable goal or no path → `false`, empty.
    - Open set ties broken by insertion order (deterministic). Scratch collections use `Allocator.Temp`. Burst-compatible.
  - `struct PathWaypoint : IBufferElementData { float2 Position; }`
  - `struct PathSmoother { PathSmoother(CollisionWorld collisionWorld, CollisionLayers layers); void Smooth(float2 start, float2 goal, in NavGridView map, NativeList<int2> cells, float bodyRadius, ref DynamicBuffer<PathWaypoint> waypoints); }` — string pulling: the candidate points are the cell centers of `cells` followed by `goal`; from the current point, take the farthest candidate that a sphere of `bodyRadius` can sweep to (`CollisionWorld.SphereCast` against walls only) without a hit, append it, repeat until `goal` is appended. Clears `waypoints` first. The direct segment start → goal is used when it is clear (one waypoint).

- [ ] **Step 1: Write failing tests**

```csharp
// GridPathfinderTests
[Test] public void StraightPath() => Assert.That(Find(Open(10), (0,0), (3,0)), Is.EqualTo(new[]{ new int2(1,0), new int2(2,0), new int2(3,0) }));
[Test] public void DiagonalPath_UsesDiagonals() => Assert.That(Find(Open(10), (0,0), (4,4)).Length, Is.EqualTo(4));
[Test] public void StartIsGoal_EmptyTrue() { Assert.That(TryFind(Open(10), (2,2), (2,2), out var cells), Is.True); Assert.That(cells, Is.Empty); }
[Test] public void Wall_NoPath() => Assert.That(TryFind(WallColumn(10, x: 5), (0,0), (9,0), out _), Is.False);
[Test] public void NoCornerCutting() => Assert.That(TryFind(Blocked(3, (1,0), (0,1)), (0,0), (1,1), out _), Is.False);
[Test] public void UnwalkableGoal_False() => Assert.That(TryFind(Blocked(5, (4,4)), (0,0), (4,4), out _), Is.False);

// PathSmootherTests (SimTestWorld with an "arena" variant: wall column x = 5 for y = 0..7, gap at y = 8..9)
[Test] public void OpenField_SingleWaypointToGoal() { /* start (1.5,1.5) → goal (8.5,1.5) in open arena → waypoints == [goal] */ }
[Test] public void AroundWall_WaypointsAvoidWall()
{
    // start (1.5,1.5) → goal (8.5,1.5) with the column wall
    // → 2 or more waypoints, last == goal, every segment between consecutive points (start included) is clear of walls by SphereCast radius 0.3
}
```

(`Open/WallColumn/Blocked` build a `NavGridView` over a test blob; `Find` returns `int2[]`; `TryFind` wraps the call. Smoother tests run inside `SimTestWorld` after 2 ticks so the physics world contains the walls.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Navigation` — FAIL.
- [ ] **Step 3: Implement** A* and string pulling as specified.
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): grid A* and physics-based path smoothing`

---

### Task 6: Stats

**Files:**
- Create: `Sim/Stats/StatComponents.cs`, `StatRules.cs`, `RecalculateStatsSystem.cs`
- Modify: `TestConfig` — `StatRules CreateStatRules()`; `SimTestWorld` creates the `StatRules` singleton
- Test: `Tests/EditMode/Stats/StatRulesTests.cs`, `RecalculateStatsSystemTests.cs`

**Interfaces:**
- Consumes: `StatBlock`, `StatModifier`, `StatType` (Task 3).
- Produces:
  - `struct BaseStats : IComponentData { StatBlock Value; }`, `struct FinalStats : IComponentData { StatBlock Value; }`, `struct StatsDirty : IComponentData, IEnableableComponent {}`, `struct Health : IComponentData { int Current; }`.
  - `struct StatRules : IComponentData { int MinSpeedPercent; StatBlock CalculateFinalStats(in StatBlock baseStats, DynamicBuffer<StatModifier> modifiers); }` — per stat: `(base + Σflat) * (100 + Σpercent) / 100`, integer division, floor at 0; `AttackSpeed` and `MoveSpeed` floor at `MinSpeedPercent`.
  - `partial struct RecalculateStatsSystem : ISystem` — `SimResolveGroup` after `ApplyEffectSystem` (attribute added in Task 10; until then `OrderFirst`); for every entity with enabled `StatsDirty`: `FinalStats = CalculateFinalStats(BaseStats, modifiers)`, clamp `Health.Current` to the new `MaxHp` if the entity has `Health`, disable `StatsDirty`. `IJobEntity` with `ScheduleParallel` (independent per entity).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FlatThenPercent() => Assert.That(Calc(attack: 10, (StatType.Attack, 10, 0), (StatType.Attack, 0, 50)).Attack, Is.EqualTo(30));
[Test] public void NeverNegative() => Assert.That(Calc(attack: 5, (StatType.Attack, -50, 0)).Attack, Is.EqualTo(0));
[Test] public void SpeedFloor() => Assert.That(Calc(attack: 1, (StatType.AttackSpeed, 0, -500)).AttackSpeed, Is.EqualTo(10));
[Test] public void System_RecalculatesDirtyAndClampsHealth()
{
    using var sim = new SimTestWorld();
    var unit = sim.CreateStatEntity(maxHp: 100, currentHp: 100);              // helper: BaseStats, FinalStats, Health, StatModifier buffer, StatsDirty enabled
    sim.EntityManager.GetBuffer<StatModifier>(unit).Add(new StatModifier { Stat = StatType.MaxHp, Flat = -40 });
    sim.Tick();
    Assert.That(sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp, Is.EqualTo(60));
    Assert.That(sim.EntityManager.GetComponentData<Health>(unit).Current, Is.EqualTo(60));
    Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(unit), Is.False);
}
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Stats` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): stat rules and stat recalculation`

---

### Task 7: Inventory

**Files:**
- Create: `Sim/Items/InventorySlot.cs`, `InventoryEditor.cs`
- Test: `Tests/EditMode/Items/InventoryEditorTests.cs`

**Interfaces:**
- Consumes: `ContentBlob.FindItem`, `ItemBlob.MaxStack` (Task 3).
- Produces:
  - `struct InventorySlot : IBufferElementData { ContentId ItemId; int Count; bool IsEmpty => ItemId.IsNone; }` — the buffer always has exactly `SimConfig.InventorySlotCount` entries.
  - `struct InventoryEditor { InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content); int TryAdd(ContentId itemId, int count) /* returns how many were added */; bool CanAcceptAny(ContentId itemId); int CountOf(ContentId itemId); }` — `TryAdd` first tops up existing stacks of the same item in ascending slot order up to `MaxStack`, then fills empty slots in ascending order. Moving items between slots/containers is Plan 02.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Resources_StackInOneSlot() { var inv = Inventory(3); inv.TryAdd(Tail, 5); inv.TryAdd(Tail, 7); Assert.That(Slot(0).Count, Is.EqualTo(12)); Assert.That(Slot(1).IsEmpty, Is.True); }
[Test] public void Equipment_OnePerSlot() { var inv = Inventory(3); Assert.That(inv.TryAdd(Sword, 2), Is.EqualTo(2)); Assert.That(Slot(1).ItemId, Is.EqualTo(Sword)); }
[Test] public void Full_ReturnsPartial() { var inv = Inventory(1); Assert.That(inv.TryAdd(Sword, 2), Is.EqualTo(1)); }
[Test] public void Full_ButExistingStack_StillAccepts() { var inv = Inventory(1); inv.TryAdd(Tail, 1); Assert.That(inv.CanAcceptAny(Tail), Is.True); Assert.That(inv.CanAcceptAny(Sword), Is.False); }
[Test] public void StackOverflow_SpillsToNextSlot() { var inv = Inventory(2); inv.TryAdd(Tail, 98); inv.TryAdd(Tail, 5); Assert.That(Slot(0).Count, Is.EqualTo(99)); Assert.That(Slot(1).Count, Is.EqualTo(4)); }
[Test] public void CountOf_SumsStacks() { var inv = Inventory(2); inv.TryAdd(Tail, 98); inv.TryAdd(Tail, 5); Assert.That(inv.CountOf(Tail), Is.EqualTo(103)); }
```

(`Tail`/`Sword` = `new ContentId("rat_tail")`/`("rusty_sword")`; `Inventory(n)` creates an entity with `n` empty slots and returns an editor; `Slot(i)` reads the buffer.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): slot inventory with stacking`

---

### Task 8: Units, roster and groups

**Files:**
- Create: `Sim/Units/UnitComponents.cs`, `UnitFactory.cs`
- Create: `Sim/Roster/CharacterComponents.cs`, `GroupComponents.cs`, `RosterRequests.cs`, `HireCharacterSystem.cs`, `CreateGroupSystem.cs`, `DisbandGroupSystem.cs`, `SendGroupSystem.cs`, `RecallGroupSystem.cs`, `ObserveGroupSystem.cs`
- Create: `Sim/Progression/LevelingRules.cs` (base stats per level are needed at hire time)
- Modify: `LocationBootstrapSystem` — also creates the `ObservedGroup { Entity.Null }` singleton.
- Modify: `SimTestWorld` — helpers `Entity Hire(string name, string classKey)`, `Entity CreateGroup(params Entity[] characters)`, `void SendGroup(Entity group, string locationKey)`, `void Recall(Entity group)`, `void Observe(Entity group)`; each creates the request entity and calls `Tick()`. `TestConfig.CreateLevelingRules()`.
- Test: `Tests/EditMode/Roster/RosterTests.cs`

**Interfaces:**
- Consumes: `PersistentIdAllocator`, `ContentDatabase`, `LocationLookup`, `NavGridView`, `ColliderLibraryEditor`, `CollisionLayers`, `TeamKind`, `StatRules`, `InventorySlot`, `SimConfig`.
- Produces:
  - Unit components: `struct Team : IComponentData { TeamKind Value; }`, `struct BodyRadius : IComponentData { float Value; }`, `struct HomePosition : IComponentData { float2 Value; }`, `struct LastDamagedBy : IComponentData { Entity Source; }`, `struct Dead : IComponentData, IEnableableComponent {}`, `struct SkillCooldown : IBufferElementData { ContentId SkillId; uint ReadyTick; }`, `struct MoveIntent : IComponentData, IEnableableComponent { float2 TargetPosition; float StopDistance /* edge distance */; }`, `struct ActionIntent : IComponentData, IEnableableComponent { ContentId SkillId; Entity Target; }`, `struct ActiveEffect : IBufferElementData { ContentId EffectId; Entity Source; int RemainingTicks; }`, `struct EnemyUnit : IComponentData { ContentId DefinitionId; int SpawnPointIndex; }`, `enum SkillUseResult { None = 0, Used = 10, OnCooldown = 20, OutOfRange = 30, InvalidTarget = 40 }`, `struct LastSkillResult : IComponentData { SkillUseResult Value; ContentId SkillId; }` (written by Task 12, read by AI and UI).
  - Character components: `struct Character : IComponentData { ContentId ClassId; int Level; long Xp; }`, `struct CharacterName : IComponentData { FixedString64Bytes Value; }`, `enum ControlMode { Auto = 0, Manual = 10 }`, `struct Control : IComponentData { ControlMode Mode; }`, `struct SkillBarSlot : IBufferElementData { ContentId SkillId; bool IsLooped; }`, `struct GroupMember : IComponentData { Entity Group; }` (`Entity.Null` = in the pool), `enum ManualOrderKind { None = 0, Move = 10, Attack = 20 }`, `struct ManualOrder : IComponentData { ManualOrderKind Kind; float2 Position; Entity Target; }` (used from Task 14).
  - Group components: `struct Group : IComponentData { Entity Location; }` (`Entity.Null` = not sent), `struct GroupMemberEntry : IBufferElementData { Entity Character; }`, `struct ObservedGroup : IComponentData { Entity Group; }` (singleton, created by `LocationBootstrapSystem` with `Entity.Null`).
  - Requests (each on its own entity, destroyed by its system): `HireCharacterRequest { FixedString64Bytes Name; ContentId ClassId; }`, `CreateGroupRequest {}` + buffer `CreateGroupRequestMember { Entity Character; }`, `DisbandGroupRequest { Entity Group; }`, `SendGroupRequest { Entity Group; ContentId LocationId; }`, `RecallGroupRequest { Entity Group; }`, `ObserveGroupRequest { Entity Group; }`.
  - Event: `struct CommandRejectedEvent : IComponentData { FixedString128Bytes Reason; }` + `SimEvent` tag; created instead of applying an invalid request.
  - `struct LevelingRules : IComponentData { int XpBase; long CalculateXpToNextLevel(int level) /* XpBase * level * (level + 1) */; StatBlock CalculateBaseStats(in StatBlock baseStats, in StatBlock growthPerLevel, int level) /* base + growth * (level - 1) per stat */; }`
  - `struct UnitFactory { UnitFactory(EntityCommandBuffer commands); void AddUnitComponents(Entity unit, int locationIndex, float2 position, float2 homePosition, TeamKind team, float bodyRadius, BlobAssetReference<Collider> collider, int maxHp); void RemoveUnitComponents(Entity unit); }` — adds/removes exactly: `LocationId`, `LocalTransform { Position = (position, 0), Scale = 1 }`, `PhysicsCollider { collider }`, `PhysicsVelocity`, `PhysicsMass` (`PhysicsMass.CreateDynamic(collider mass properties, 1)` with `InverseInertia = float3.zero`), `PhysicsDamping { Linear = 0, Angular = 0 }`, `PhysicsGravityFactor { 0 }`, `PhysicsWorldIndex { 0 }`, `Team`, `BodyRadius`, `HomePosition`, `Health { Current = maxHp }`, `LastDamagedBy`, `Dead` (disabled), `SkillCooldown` buffer, `MoveIntent` (disabled), `PathState`, `PathWaypoint` buffer, `ActionIntent` (disabled), `ActiveEffect` buffer, `LastSkillResult`, and `ManualOrder` when `team == Players`. (`PathState` and `PathWaypoint` are defined in Tasks 9 and 5; define `PathState` here and let Task 9 use it.) The collider comes from `ColliderLibraryEditor.GetUnitSphere(bodyRadius, team)`.
  - `UnitFactory.CreateEnemy(ref EnemyBlob enemy, int locationIndex, int spawnPointIndex, float2 position, ulong persistentId, BlobAssetReference<Collider> collider) : Entity` — creates the entity with `PersistentId`, `EnemyUnit`, `BaseStats` = enemy stats, `FinalStats` = same, `StatModifier` buffer, `StatsDirty` (enabled), then `AddUnitComponents(..., homePosition: position, TeamKind.Enemies, enemy.BodyRadius, collider, enemy.Stats.MaxHp)`. Used by `EnemySpawnSystem` (Task 13) and the `SimTestWorld.SpawnEnemy` helper (Task 12).
  - `HireCharacterSystem`: creates a character with `PersistentId`, `CharacterName`, `Character { Level = 1, Xp = 0 }`, `BaseStats` (class base at level 1), `FinalStats`, `StatModifier` buffer, `StatsDirty` (enabled), `Control { Auto }`, `GroupMember { Null }`, `InventorySlot` × `InventorySlotCount` empty, `SkillBarSlot` × `SkillBarSlotCount`: class skills except the basic attack, in class order from slot 0, `IsLooped = true`; the rest empty. Unknown class → `CommandRejectedEvent`. (Hiring cost: Plan 02.)
  - `CreateGroupSystem`: rejects (`CommandRejectedEvent`) when a listed character is missing, already in a group, or the total of characters in groups would exceed `MaxActiveCharacters`; otherwise creates the group (`PersistentId`, `Group { Null }`, members buffer) and sets each `GroupMember`.
  - `DisbandGroupSystem`: only for a group with `Location == Null`; members back to `GroupMember { Null }`; destroys the group.
  - `SendGroupSystem`: only for a group with `Location == Null` and a known location id; member `k` (buffer order) is placed at `EntryPosition + FormationOffset(k)` in world space, where the offsets are (0,0), (-0.8,0), (0,-0.8), (-0.8,-0.8), (0.8,0), (0,0.8), (0.8,0.8), (-0.8,0.8) (a `const` table inside the system); an offset landing on an unwalkable cell falls back to the cell center from `TryFindWalkableCellNear`. `AddUnitComponents` with `maxHp = FinalStats.MaxHp`, `homePosition = EntryPosition` (world), class body radius. Sets `Group.Location`. Instant travel (spec 5.3a). Physics pushes overlapping bodies apart on the first step.
  - `RecallGroupSystem`: for each member: `RemoveUnitComponents`; clears its `ActiveEffect`-derived `StatModifier` entries (`SourceEffectId` not none) and enables `StatsDirty`; `Group.Location = Null`.
  - `ObserveGroupSystem`: sets `ObservedGroup.Group` (accepts `Entity.Null` = hub view).
  - All roster systems: `SimCommandGroup`, after `LocationBootstrapSystem`, in the order listed in "Tick order".

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_CreatesLevelOneCharacterInPool()
{
    using var sim = new SimTestWorld();
    var hero = sim.Hire("a", "warrior");
    Assert.That(sim.EntityManager.GetComponentData<Character>(hero).Level, Is.EqualTo(1));
    Assert.That(sim.EntityManager.GetComponentData<GroupMember>(hero).Group, Is.EqualTo(Entity.Null));
    Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.EqualTo(20));
    var bar = sim.EntityManager.GetBuffer<SkillBarSlot>(hero);
    Assert.That(bar[0].SkillId, Is.EqualTo(new ContentId("battle_cry")));
    Assert.That(bar[0].IsLooped, Is.True);
}
[Test] public void ActiveLimit_Enforced()
{
    using var sim = new SimTestWorld();
    var heroes = Enumerable.Range(0, 5).Select(i => sim.Hire($"c{i}", "warrior")).ToArray();
    sim.CreateGroup(heroes.Take(3).ToArray());
    var rejected = sim.CreateGroup(heroes.Skip(3).ToArray());
    Assert.That(rejected, Is.EqualTo(Entity.Null));
    Assert.That(sim.CountEntitiesWith<CommandRejectedEvent>(), Is.EqualTo(1));
}
[Test] public void CharacterInTwoGroups_Rejected() { /* same pattern: second CreateGroup with the same hero returns Entity.Null */ }
[Test] public void SendGroup_PlacesMembersNearEntryWithFullHp()
{
    using var sim = new SimTestWorld();
    var a = sim.Hire("a", "warrior"); var b = sim.Hire("b", "warrior");
    var group = sim.CreateGroup(a, b);
    sim.SendGroup(group, "arena");
    Assert.That(LocalPosition(sim, a), Is.EqualTo(new float2(1.5f, 1.5f)));
    Assert.That(LocalPosition(sim, b), Is.EqualTo(new float2(0.7f, 1.5f)));
    Assert.That(sim.EntityManager.GetComponentData<Health>(a).Current, Is.EqualTo(100));
}
[Test] public void Recall_RemovesUnitsKeepsGroup()
{
    using var sim = new SimTestWorld();
    var a = sim.Hire("a", "warrior"); var group = sim.CreateGroup(a);
    sim.SendGroup(group, "arena"); sim.Recall(group);
    Assert.That(sim.EntityManager.HasComponent<LocalTransform>(a), Is.False);
    Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
    Assert.That(sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(1));
}
[Test] public void SendGroupAlreadyInLocation_Rejected() { /* send to arena, send again to field → CommandRejectedEvent, still in arena */ }
[Test] public void Disband_InLocation_Rejected() { /* send, disband → rejected, group exists */ }
[Test] public void XpCurve() { var rules = new TestConfig().CreateLevelingRules(); Assert.That(rules.CalculateXpToNextLevel(1), Is.EqualTo(100)); Assert.That(rules.CalculateXpToNextLevel(2), Is.EqualTo(300)); }
[Test] public void BaseStats_GrowWithLevel() { /* warrior level 3 → MaxHp 120, Attack 16, Defense 6 */ }
```

(`CreateGroup` returns the created group or `Entity.Null`; `LocalPosition(sim, unit)` returns the position minus the location origin.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Roster` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — PASS.
- [ ] **Step 5: Commit** `feat(sim): units, roster, groups and travel`

---

### Task 9: Free movement

**Files:**
- Create: `Sim/Movement/MoveComponents.cs`, `MovementRules.cs`, `UnitMovementSystem.cs`
- Create: `Sim/Combat/CombatRules.cs` (attack cooldown speed rules; damage is used from Task 12)
- Modify: `TestConfig.CreateMovementRules()`, `CreateCombatRules()`; `SimTestWorld` creates both singletons; helper `void OrderMove(Entity unit, float2 localTarget, float stopDistance = 0)` (sets and enables `MoveIntent` with the world position)
- Test: `Tests/EditMode/Movement/MovementTests.cs`

**Interfaces:**
- Consumes: `GridPathfinder`, `PathSmoother`, `NavGridView`, `LocationLookup`, `MoveIntent`, `PathWaypoint`, `FinalStats`, `SimClock`, `PersistentIdComparer`, `UnitBody`.
- Produces:
  - `struct MovementRules : IComponentData { float BaseMoveSpeed; int RepathIntervalTicks; float WaypointReachDistance; float RetargetDistance; float YieldDistance; float CalculateMoveSpeed(int moveSpeedPercent) /* BaseMoveSpeed * moveSpeedPercent / 100 */; float CalculateDistanceToStop(in UnitBody body, float2 targetPosition, float stopDistance) /* stopDistance > 0: edge distance to the target - stopDistance + WaypointReachDistance (the unit ends inside its stop distance); 0: center distance to the target */; }`
  - `struct PathState : IComponentData { uint RepathTick; float2 PlannedTarget; bool PathFailed; }` (a failed search toward the same target is not retried before `RepathTick`, so AI re-issuing an unreachable move doesn't run A* every tick)
  - `struct CombatRules : IComponentData { int MinDamage; int CalculateDamage(int attack, int damagePercent, int defense); int CalculateCooldownTicks(int baseCooldownTicks, bool isBasicAttack, int attackSpeed); }` — damage: `damagePercent == 0 ? 0 : max(MinDamage, attack * damagePercent / 100 - defense)`; cooldown: basic attack `baseCooldownTicks * 100 / attackSpeed`, other skills `baseCooldownTicks`.
  - `partial struct UnitMovementSystem : ISystem` — `SimActionGroup`, first. Per location in registry order, living units sorted by `PersistentId`:
    - without enabled `MoveIntent`: `PhysicsVelocity.Linear = 0`, waypoints cleared.
    - with `MoveIntent`: if `CalculateDistanceToStop` is `<= WaypointReachDistance` (a positive `StopDistance` is an edge distance; `StopDistance = 0` means standing on the point) → velocity 0, disable the intent, clear waypoints. Else replan when `Tick >= RepathTick` or `|TargetPosition - PlannedTarget| > RetargetDistance` or waypoints are empty: `TryFindPath` from the body's cell to the target's cell, then `Smooth`; no path → velocity 0, disable the intent; `RepathTick = Tick + RepathIntervalTicks`. The last waypoint is always set to `TargetPosition`. Drop leading waypoints closer than `max(WaypointReachDistance, one step)` (never the last one); set `PhysicsVelocity.Linear = normalize(waypoint - position) * CalculateMoveSpeed(MoveSpeed)` with z = 0, but never longer than the remaining distance to the stop point divided by the tick step (no overshoot).
    - Yield: a moving unit waits (velocity 0) while a moving unit with a smaller `PersistentId` is within `YieldDistance` edge distance on the side it is heading to (`CollisionWorld.OverlapSphere` over unit layers); this keeps two bodies from wedging in a one-tile doorway.
    - `PhysicsVelocity.Angular` is always 0. Unit and wall colliders are frictionless, so bodies slide along walls and each other.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Damage_FloorsAtOne() => Assert.That(Combat().CalculateDamage(5, 100, 50), Is.EqualTo(1));
[Test] public void Damage_Percent() => Assert.That(Combat().CalculateDamage(20, 50, 4), Is.EqualTo(6));
[Test] public void Damage_ZeroPercentIsZero() => Assert.That(Combat().CalculateDamage(20, 0, 0), Is.EqualTo(0));
[Test] public void AttackSpeed_ShortensBasicCooldown() => Assert.That(Combat().CalculateCooldownTicks(10, true, 200), Is.EqualTo(5));
[Test] public void MoveSpeed_ScalesWithPercent() => Assert.That(Movement().CalculateMoveSpeed(200), Is.EqualTo(5f));
[Test] public void Unit_ReachesPointAtExpectedSpeed()
{
    using var sim = new SimTestWorld();
    var hero = SoloIn(sim, "arena");                       // at entry (1.5, 1.5)
    sim.OrderMove(hero, new float2(1.5f, 6.5f));
    sim.Tick(10);                                          // 1 s at 2.5 u/s
    Assert.That(LocalPosition(sim, hero).y, Is.EqualTo(4.0f).Within(0.3f));
    sim.Tick(20);
    Assert.That(math.distance(LocalPosition(sim, hero), new float2(1.5f, 6.5f)), Is.LessThan(0.15f));
    Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
}
[Test] public void Unit_WalksAroundWall() { /* column wall x = 5 with a gap at the top; move from (1.5,1.5) to (8.5,1.5) → arrives within 120 ticks, never inside a wall cell */ }
[Test] public void StopDistance_StopsShort() { /* stop distance 1 → final edge distance to target in [0.9, 1.1] */ }
[Test] public void NoPath_DisablesIntentAndStands() { /* target inside a closed room → intent disabled, velocity 0 */ }
[Test] public void Units_PushApartInsteadOfOverlapping() { /* two heroes ordered to the same point → after 40 ticks centers are at least 0.5 apart (radii 0.3 + 0.3 minus solver slop) */ }
[Test] public void Crowd_PassesDoorwayWithoutTunneling() { /* 4 heroes through a 1-tile gap → all arrive within 200 ticks, none ever inside a wall cell, all z == 0 */ }
```

(`SoloIn` = hire + group + send; `LocalPosition` returns the position minus the location origin.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Movement` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): free movement with pathfinding and physics`

---

### Task 10: Effects (buffs and debuffs)

**Files:**
- Create: `Sim/Effects/EffectComponents.cs`, `EffectRules.cs`, `ApplyEffectSystem.cs`, `EffectTickSystem.cs`
- Create: `Sim/Combat/CombatComponents.cs` (`DamageRequest`, needed by DoT)
- Modify: `RecalculateStatsSystem` attribute → `[UpdateAfter(typeof(ApplyEffectSystem))]`; `TestConfig.CreateEffectRules()`
- Test: `Tests/EditMode/Effects/EffectTests.cs`

**Interfaces:**
- Consumes: `SimRandom`, `SimConfig.TicksPerSecond`, `ActiveEffect`, `StatModifier`, `StatsDirty`, `FinalStats.DebuffResist`.
- Produces:
  - `struct ApplyEffectRequest : IComponentData { Entity Target; Entity Source; ContentId EffectId; int ChancePermille; }`
  - `struct DamageRequest : IComponentData { Entity Target; Entity Source; int Amount; }`
  - `struct EffectRules : IComponentData { int HalfChanceResist; int CalculateLandChancePermille(int chancePermille, int debuffResist) /* chancePermille * HalfChanceResist / (HalfChanceResist + debuffResist) */; }`
  - `partial struct ApplyEffectSystem : ISystem` — `SimResolveGroup`, first. Requests in a stable order: by target `PersistentId`, source `PersistentId`, effect id, chance (never entity index: indices are reused); skip if target missing or `Dead` enabled. Debuff: roll `SimRandom.RollPermille(CalculateLandChancePermille(...))`; buff: always lands and does not touch the random. Landing: if the target already has this effect → refresh `RemainingTicks` and `Source`; else add `ActiveEffect` and one `StatModifier` per effect modifier with `SourceEffectId = EffectId`; enable `StatsDirty`. Destroys the request.
  - `partial struct EffectTickSystem : ISystem` — `SimActionGroup` after `SkillExecutionSystem` (until Task 12 exists: after `UnitMovementSystem`). For each unit with effects, not `Dead`: for each effect with `DamagePerSecond > 0` and `Tick % TicksPerSecond == 0` → create `DamageRequest { Source = effect.Source, Amount = DamagePerSecond }`; then `RemainingTicks--`; at 0 remove the effect and its `StatModifier` entries, enable `StatsDirty`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Buff_AlwaysLands_EvenWithHugeResist() { /* target DebuffResist 1000, request battle_cry_fx chance 1000 → effect present, Attack +20% after the tick */ }
[Test] public void Debuff_ChanceReducedByResist()
{
    int Landed(int resist) { /* 2000 fresh targets, poison chance 500, count landed */ }
    Assert.That(Landed(0), Is.InRange(900, 1100));
    Assert.That(Landed(100), Is.InRange(400, 600));
}
[Test] public void Reapply_RefreshesNotStacks() { /* apply buff, set RemainingTicks 3, apply again → 1 effect, RemainingTicks 100, 1 modifier */ }
[Test] public void Expiry_RemovesModifierAndRecalculates() { /* buff 100 ticks → after 100 ticks Attack back to base */ }
[Test] public void Poison_DamagesOncePerSecondThenExpires()
{
    // target HP 100, poison with RemainingTicks 50 added at clock tick 0, source = 'attacker'
    // after 60 ticks: HP 85, no effects, LastDamagedBy == attacker (ApplyDamageSystem arrives in Task 11; until then assert 5 DamageRequests of 3 were created)
}
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Effects` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): buffs, debuffs and damage over time`

---

### Task 11: Damage and death

**Files:**
- Create: `Sim/Combat/ApplyDamageSystem.cs`, `DeathSystem.cs`
- Modify: `Sim/Combat/CombatComponents.cs` (`UnitDiedEvent`); finish the poison test of Task 10 with HP and `LastDamagedBy` asserts
- Test: `Tests/EditMode/Combat/DamageAndDeathTests.cs`

**Interfaces:**
- Produces:
  - `struct UnitDiedEvent : IComponentData { Entity Victim; Entity Killer; int LocationIndex; float2 Position /* world */; }` (+ `SimEvent` tag)
  - `partial struct ApplyDamageSystem : ISystem` — `SimResolveGroup` after `RecalculateStatsSystem`; requests in a stable order: by target `PersistentId`, source `PersistentId`, amount (never entity index); skip `Amount <= 0` and targets that are missing, `Dead` or already at 0 health (the killing blow keeps the credit); `Health.Current = max(0, Current - Amount)`; `LastDamagedBy.Source = request.Source`; destroy requests.
  - `partial struct DeathSystem : ISystem` — after `ApplyDamageSystem`; every unit with `Health.Current == 0` and `Dead` disabled: enable `Dead`, set `PhysicsVelocity` to zero, disable `MoveIntent`/`ActionIntent`, create `UnitDiedEvent { Killer = LastDamagedBy.Source }`. Removal of the entity or its unit components happens in Task 16.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Damage_ReducesHealthAndRecordsSource() { /* DamageRequest 12 on 30 HP → 18, LastDamagedBy = source */ }
[Test] public void Damage_NeverBelowZero() { /* 50 on 30 → 0 */ }
[Test] public void Death_EnablesDeadEmitsEvent()
{
    // unit at local (3.5,3.5) with 5 HP, DamageRequest 10 from killer
    // → Dead enabled, velocity 0, one UnitDiedEvent with Killer == killer, Position == the unit's world position
}
[Test] public void DeadUnit_IgnoresFurtherDamage() { /* second request after death changes nothing, no second event */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Combat|Pit.Tests.Effects"` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): damage application and death`

---

### Task 12: Skill execution

**Files:**
- Create: `Sim/Combat/SkillExecutionSystem.cs`
- Modify: `SimTestWorld` helper `void OrderSkill(Entity user, string skillKey, Entity target)` (enables `ActionIntent`)
- Test: `Tests/EditMode/Combat/SkillExecutionTests.cs`

**Interfaces:**
- Consumes: `ActionIntent`, `SkillCooldown`, `CombatRules`, `ContentBlob` (skills, classes, enemies), `GroupMember`, `Group`, `GroupMemberEntry`, `Team`, `LocalTransform`, `BodyRadius`, `UnitBody`, `FinalStats`.
- Produces:
  - Writes `LastSkillResult` (Task 8) on every attempt.
  - `partial struct SkillExecutionSystem : ISystem` — `SimActionGroup` after `UnitMovementSystem`; units with enabled `ActionIntent`, not `Dead`, sorted by `PersistentId`:
    - cooldown: `Tick < ReadyTick` for this skill → `OnCooldown`.
    - targets: `Self` → user; `Enemy` → `Target` alive, other team, same location, edge distance (`UnitBody.EdgeDistanceTo`) `<= Range`; `Ally` → alive, same team, same location, in range; `Group` → all alive members of the user's group in the same location (enemies: only the user).
    - invalid target → `InvalidTarget`; out of range → `OutOfRange`.
    - used: for each target with `DamagePercent > 0` → `DamageRequest { Amount = CalculateDamage(user.Attack, DamagePercent, target.Defense) }`; with an effect → `ApplyEffectRequest { ChancePermille = EffectChancePermille }`; `ReadyTick = Tick + CalculateCooldownTicks(CooldownTicks, isBasicAttack, user.AttackSpeed)` where `isBasicAttack` = skill is the user's class/enemy basic attack.
    - always disables `ActionIntent`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Slash_HitsAdjacentEnemy() { /* hero at local (1.5,1.5), rat at (2.5,1.5): edge distance 0.4 ≤ 0.5 → after 1 tick rat HP 30 - 12 = 18, LastDamagedBy = hero */ }
[Test] public void OutOfRange_NoDamage() { /* rat at (3.0,1.5): edge distance 0.9 → LastSkillResult OutOfRange, HP 30 */ }
[Test] public void Cooldown_Blocks() { /* slash, then slash next tick → OnCooldown; after 10 ticks → Used */ }
[Test] public void GroupBuff_HitsOwnGroupOnly() { /* three warriors: a,b in group 1, c in group 2, all in arena; a uses battle_cry → a and b have battle_cry_fx, c has none */ }
[Test] public void DeadTarget_Invalid() { /* rat Dead enabled → InvalidTarget */ }
[Test] public void AttackSpeed200_HalvesBasicCooldown() { /* modifier AttackSpeed +100% → ReadyTick = Tick + 5 */ }
```

(Enemy units in tests: `sim.SpawnEnemy("rat", "arena", new float2(2.5f, 1.5f))` helper — calls `UnitFactory.CreateEnemy` (Task 8) with a local position. Units in skill tests stand still: no `MoveIntent`, so physics doesn't move them unless they overlap.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Combat` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — PASS.
- [ ] **Step 5: Commit** `feat(sim): skill execution with targeting, range and cooldowns`

---

### Task 13: Enemy spawning and enemy AI

**Files:**
- Create: `Sim/AI/EnemySpawnSystem.cs`, `EnemyDecisionSystem.cs`
- Consumes: `UnitFactory.CreateEnemy` (Task 8)
- Create: `Sim/Physics/UnitSensor.cs`
- Test: `Tests/EditMode/AI/EnemyTests.cs`

**Interfaces:**
- Produces:
  - `struct UnitSensor { UnitSensor(CollisionWorld collisionWorld, ComponentLookup<PersistentId> persistentIds, ComponentLookup<Dead> dead, ComponentLookup<BodyRadius> radii, ComponentLookup<LocalTransform> transforms); bool TryFindNearest(in UnitBody origin, float maxEdgeDistance, uint layers, Entity self, out Entity nearest); bool HasAny(in UnitBody origin, float maxEdgeDistance, uint layers, Entity self); }` — `CollisionWorld.OverlapAabb` around the origin (half extent = `maxEdgeDistance + origin.Radius + 1`), keeps bodies whose entity exists, isn't `self`, isn't `Dead`, and whose edge distance from the current `LocalTransform` is `<= maxEdgeDistance`; nearest by edge distance, ties → smaller `PersistentId`. Locations are 1000 units apart, so a query never sees another location.
  - `partial struct EnemySpawnSystem : ISystem` — `SimInputGroup`, `OrderFirst`; for each location and spawn point: if `AliveEnemy == Null` and `Tick >= RespawnTick` → create the enemy at the spawn position (world = origin + local), set `AliveEnemy`.
  - `partial struct EnemyDecisionSystem : ISystem` — `SimInputGroup` after `EnemySpawnSystem`; enemies not `Dead`, sorted by `PersistentId`: target = `UnitSensor.TryFindNearest` over `CollisionLayers.Player` within `AggroRange`. With a target: first ready `Enemy`-target skill from `EnemyBlob.SkillIds` whose range covers the target, else the basic attack if ready and in range → enable `ActionIntent`, disable `MoveIntent`; in basic attack range with everything on cooldown → disable `MoveIntent` and wait; otherwise → `MoveIntent { TargetPosition = target position, StopDistance = basic attack range + target radius }` (edge distance to the target's center; movement stops inside it, so the target is in range on arrival). No target and farther than `DecisionRules.ReturnHomeDistance` (0.2) from `HomePosition` → `MoveIntent` home (stop distance 0). Readiness through `SkillCooldownEditor` (shared with `SkillExecutionSystem`). Readiness = `Tick >= ReadyTick` from `SkillCooldown`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void EnemySpawnsOnFirstTick() { /* field: after 1 tick one rat at local (10.5,10.5) */ }
[Test] public void Rat_IgnoresHeroOutsideAggro() { /* hero at entry (1.5,1.5) in field, 50 ticks → rat still within 0.05 of (10.5,10.5) */ }
[Test] public void Rat_ChasesAndBitesHeroInAggro() { /* hero moved to local (6.5,10.5) (manual, observed, no orders) → within 60 ticks hero HP < 100 */ }
[Test] public void RatKing_UsesPoisonBite() { /* cellar, hero adjacent, run 200 ticks with fixed seed → hero had poison at some tick (assert via a flag captured each tick) */ }
[Test] public void Enemy_ReturnsHomeWhenTargetLeaves() { /* lure, recall hero group → within 100 ticks rat within 0.2 of (10.5,10.5) */ }
[Test] public void Sensor_IgnoresOtherLocations() { /* hero in arena, rat in field at the same local position → TryFindNearest from the rat finds nothing */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.AI.EnemyTests` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): enemy spawning and enemy AI`

---

### Task 14: Character AI and manual control

**Files:**
- Create: `Sim/AI/CharacterDecisionSystem.cs`, `ManualCommandSystem.cs`
- Modify: `Sim/Roster/RosterRequests.cs` (manual requests)
- Modify: `SimTestWorld` — a way to switch off the decision systems (`EnemyDecisionSystem`, `CharacterDecisionSystem`) for tests that set intents directly (`MovementTests`, `SkillExecutionTests`, `DamageAndDeathTests`), otherwise AI overwrites their `MoveIntent`/`ActionIntent` in `SimInputGroup`. The same applies to `EnemyDecisionSystem` from Task 13 for tests with enemies.
- Test: `Tests/EditMode/AI/CharacterAITests.cs`

**Interfaces:**
- Produces:
  - Requests: `ManualMoveRequest { Entity Character; float2 Position /* world */; }`, `ManualAttackRequest { Entity Character; Entity Target; }`, `SetControlModeRequest { Entity Character; ControlMode Mode; }`.
  - `partial struct ManualCommandSystem : ISystem` — `SimCommandGroup`, last; `SetControlModeRequest` always applies; move/attack requests apply only if the character is in a location, in `Manual` mode and its group is `ObservedGroup.Group`, else `CommandRejectedEvent`.
  - `partial struct CharacterDecisionSystem : ISystem` — `SimInputGroup` after `EnemyDecisionSystem`; living player units sorted by `PersistentId`. Manual branch when `Control.Mode == Manual` and the group is observed, otherwise the auto branch (spec 5.3).
    - Auto: (1) looped skill-bar skills in slot order: `Self`/`Group` buff → if the user lacks that effect; `Ally` → a group member in range without that effect; `Enemy` → the current target if in range; first ready one → `ActionIntent`, stop. (2) No living enemy within `LootSafeRadius` (checked against the enemy candidates of step (3), current positions) and a ground item in the location that `InventoryEditor.CanAcceptAny` accepts → `MoveIntent` to the nearest such item (stop distance 0). (3) Else target = nearest living enemy in the location (all enemies with the same `LocationId`, by edge distance) whose cell is reachable (same region); in basic-attack range → `ActionIntent` basic attack when ready (otherwise hold position); else `MoveIntent` with stop distance = basic attack range + target radius (as for enemies, Task 13). Enemies already within basic-attack range count as reachable without a search. Unreachable enemies are skipped. (4) Nothing → stand.
    - Manual: `Move` → `MoveIntent` to the position, clear the order when reached; `Attack` → chase and basic-attack the target, clear when the target is dead; `None` → basic attack an enemy already in range, never move.
  - Ground item lookup is added in Task 15; until then step (2) is left out.
  - Reachability is `NavGridView.AreConnected` (connected regions baked into `LocationBlob.Regions` by `ContentBlobBuilder`), not an A* per candidate: walls are static and paths never cut corners, so same region = reachable.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void AutoWarrior_KillsRat() { /* field, 600 ticks → at least one UnitDiedEvent with an enemy victim was seen */ }
[Test] public void GroupBuff_UsedWhenLooped() { /* arena with one rat far away; after 1–2 ticks hero has battle_cry_fx */ }
[Test] public void Manual_Observed_MoveCommandReachesPoint() { /* manual + observed, ManualMoveRequest to local (1.5,6.5) → after 30 ticks within 0.15 of it */ }
[Test] public void Manual_NotObserved_BehavesAsAuto() { /* manual, ObservedGroup = Null → same StateHash as auto after 500 ticks (SimStateHasher from Task 19 may be pulled forward: implement the hasher here) */ }
[Test] public void ManualCommand_RejectedWhenNotObserved() { /* request → CommandRejectedEvent, no move */ }
[Test] public void Manual_NoOrders_AttacksInRangeWithoutMoving() { /* hero next to rat, manual observed → position unchanged after 30 ticks, rat damaged */ }
[Test] public void UnreachableEnemy_UnitIdlesWithoutException() { /* custom location with the spawn walled in → 300 ticks, no exception, hero within 0.05 of its start */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.AI` — FAIL.
- [ ] **Step 3: Implement** (move `SimStateHasher` into `Tests/EditMode/Support/` now: tick, per character level/xp/inventory/position (rounded to 0.001)/hp ordered by `PersistentId`, per location units; gold and ground items are added to it by the tasks that introduce them).
- [ ] **Step 4: Run** `-Filter Pit.Tests.AI` — PASS.
- [ ] **Step 5: Commit** `feat(sim): character autobattle and manual control`

---

### Task 15: Loot on the ground

**Files:**
- Create: `Sim/Loot/LootComponents.cs`, `LootDropSystem.cs`, `LootPickupSystem.cs`, `GroundItemDespawnSystem.cs`
- Modify: `CharacterDecisionSystem` step (2) uses the ground item query
- Test: `Tests/EditMode/Loot/LootTests.cs`

**Interfaces:**
- Produces:
  - `struct GroundItem : IComponentData { ContentId ItemId; int Count; uint DespawnTick; }` (entities also carry `LocationId`, `LocalTransform`, `PersistentId`; no collider: they don't block anyone).
  - `partial struct LootDropSystem : ISystem` — `SimRewardGroup` after `KillRewardSystem` (until Task 16: `OrderFirst`); deaths handled by victim `PersistentId`; for each `UnitDiedEvent` whose victim is an enemy with a loot table: each entry rolls `SimRandom.RollPermille(ChancePermille)`, count = `Value.NextInt(Min, Max + 1)`, one ground item per dropped entry at the victim's position plus a random offset of up to `SimConfig.LootScatter` (0.3) on each axis (`SimRandom`), `DespawnTick = Tick + GroundItemDespawnTicks`.
  - `partial struct LootPickupSystem : ISystem` — `SimActionGroup`, last; each living character whose body edge is within `PickupRadius` of a ground item in the same location: `InventoryEditor.TryAdd`; remainder stays (same `DespawnTick`); count 0 → destroy.
  - `partial struct GroundItemDespawnSystem : ISystem` — `SimRewardGroup`, last; destroys ground items with `Tick >= DespawnTick`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void DeadRat_DropsTail() { /* kill a rat with a DamageRequest → a GroundItem rat_tail ×1 within 0.3 of its position on each axis */ }
[Test] public void GroundItem_DespawnsAfter600() { /* drop at tick T → exists at T+599, gone at T+600 */ }
[Test] public void Pickup_AddsToInventory() { /* hero walks onto the tail → inventory CountOf(rat_tail) == 1, item gone */ }
[Test] public void FullInventory_StacksResource_LeavesEquipment_ThenDespawns()
{
    // inventory: rat_tail ×1 + 19 rusty_sword; drop rat_tail and rusty_sword at the hero's position
    // → tail count 2, sword stays on the ground, gone after 600 ticks
}
[Test] public void AutoWarrior_KillsRat_AndPicksUpTail() { /* field auto, 600 ticks → CountOf(rat_tail) >= 1 */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Loot` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter "Pit.Tests.Loot|Pit.Tests.AI"` — PASS.
- [ ] **Step 5: Commit** `feat(sim): loot drops, pickup and ground despawn`

---

### Task 16: Rewards, leveling and death outcomes

**Files:**
- Create: `Sim/Progression/PlayerWallet.cs`, `KillRewardSystem.cs`, `LevelUpSystem.cs`, `EnemyDeathSystem.cs`, `CharacterDeathSystem.cs`; `Sim/Combat/UnitDiedEventOrder.cs` (shared with `LootDropSystem`); `Sim/Stats/StatModifierEditor.cs` (shared with `RecallGroupSystem`, `EffectTickSystem`)
- Modify: `SendGroupSystem` rejects a group without members (possible once members die)
- Modify: `LootDropSystem` — replace `OrderFirst` with `[UpdateAfter(typeof(KillRewardSystem))]` (the order decides whether gold or loot draws random numbers first)
- Modify: `LocationBootstrapSystem` also creates the `PlayerWallet` singleton
- Test: `Tests/EditMode/Progression/ProgressionTests.cs`

**Interfaces:**
- Produces:
  - `struct PlayerWallet : IComponentData { long Gold; }` (singleton)
  - `partial struct KillRewardSystem : ISystem` — `SimRewardGroup`, first; for each `UnitDiedEvent` with an enemy victim and a killer that is a character in a group: gold `SimRandom.Value.NextInt(GoldMin, GoldMax + 1)` to `PlayerWallet`; `XpReward` split evenly (integer) among living members of the killer's group in the same location, remainder to the member with the smallest `PersistentId`. The killer may have died in the same tick (it is still in its group then); the split goes to the remaining living members; if none, no XP. A killer that died in an earlier tick has left its group, so such a kill gives no reward. Deaths are handled by victim `PersistentId` (`UnitDiedEventOrder`, shared with `LootDropSystem`).
  - `partial struct EnemyDeathSystem : ISystem` — after `LootDropSystem`; for each dead enemy: spawn point `AliveEnemy = Null`, `RespawnTick = Tick + RespawnTicks` (skipped when `SpawnPointIndex < 0`: an enemy not created by a spawn point, e.g. by the `SpawnEnemy` test helper); destroy the enemy entity.
  - `partial struct CharacterDeathSystem : ISystem` — after `EnemyDeathSystem`; for each dead character: `RemoveUnitComponents`, remove effect modifiers and enable `StatsDirty`, remove from the group's members, `GroupMember = Null`; a group with no members gets `Location = Null`. Level, XP and inventory unchanged (spec 5.2).
  - `partial struct LevelUpSystem : ISystem` — after `CharacterDeathSystem`; while `Xp >= CalculateXpToNextLevel(Level)`: subtract, `Level++`; then `BaseStats = CalculateBaseStats(class base, growth, Level)` and enable `StatsDirty`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void KillGivesGoldAndXp() { /* solo in field, run until first enemy death → gold in 1..3, xp 20 */ }
[Test] public void XpSplitEqually() { /* two heroes same group → 10 and 10 */ }
[Test] public void XpRemainder_ToSmallestPersistentId() { /* three heroes, rat XP 20 → 20 / 3 = 6 each, remainder 2 to the smallest PersistentId → 8, 6, 6 */ }
[Test] public void TwoGroupsSameLocation_XpOnlyToKillersGroup() { /* two solo groups in field → after first kill the other hero has 0 xp */ }
[Test] public void AddXp_MultipleLevels() { /* set Xp 450 at level 1 → after tick Level 3, Xp 50, MaxHp 120 */ }
[Test] public void DeadEnemy_RespawnsAfterTimer() { /* rat dies at tick T → new rat at T+100 */ }
[Test] public void CharacterDeath_ReturnsToPoolKeepingProgress() { /* set level 2, xp 30, item in inventory; kill → no LocalTransform, GroupMember Null, level/xp/inventory kept */ }
[Test] public void AllMembersDie_GroupEmptied_LocationKeepsTicking() { /* solo in cellar with 1 HP → within 300 ticks group empty and Location Null; 100 more ticks no exception */ }
[Test] public void DotKill_CreditsEffectSource() { /* rat 1 HP with poison from hero → xp 20 after the DoT tick */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Progression` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — PASS.
- [ ] **Step 5: Commit** `feat(sim): kill rewards, leveling, enemy respawn and death to pool`

---

### Task 17: Content and config authoring

**Files:**
- Create: `Authoring/ContentAssets/ClassAsset.cs`, `SkillAsset.cs`, `EffectAsset.cs`, `EnemyAsset.cs`, `ItemAsset.cs`, `LootTableAsset.cs`, `LocationAsset.cs` (`ScriptableObject`s, `[CreateAssetMenu(menuName = "Pit/Content/…")]`, key = asset name)
- Create: `Authoring/ContentAssetConverter.cs`, `ContentCatalogAuthoring.cs`, `SimConfigAuthoring.cs`; `Authoring/ContentAssets/StatModifierEntry.cs` (serializable modifier row for `EffectAsset`)
- Modify: `StatBlock` gets `[Serializable]` so assets can hold stats; `Pit.Authoring` references `Unity.Physics` and gets `csc.rsp` with `-nullable:enable`
- Test: `Tests/EditMode/Authoring/ContentAssetConverterTests.cs`

**Interfaces:**
- Consumes: `ContentDefinitions`, `ContentBlobBuilder`, all config/rules singletons.
- Produces:
  - Each asset mirrors its definition; references are asset references (e.g. `SkillAsset.Effect : EffectAsset`), so typos are impossible in the editor. `LocationAsset` has `Size`, `BlockedCells`, `SpawnPoints` (local positions), `EntryPosition`, `IsHub` (the Tilemap import arrives in Plan 03 and fills these fields).
  - `sealed class ContentAssetConverter { ContentDefinitions Convert(IReadOnlyList<ScriptableObject> assets); }` — key = `asset.name`; references become keys.
  - `sealed class ContentCatalogAuthoring : MonoBehaviour { List<ScriptableObject> Assets; }` + nested `Baker` — `DependsOn` every asset, converts, builds the blob, `AddBlobAsset`, adds `ContentDatabase` to `GetEntity(TransformUsageFlags.None)`.
  - `sealed class SimConfigAuthoring : MonoBehaviour` with serialized fields for every `SimConfig`/rules value (defaults = Global Constraints) and `uint RandomSeed`; Baker adds `SimConfig`, `StatRules`, `CombatRules`, `EffectRules`, `LevelingRules`, `MovementRules`, `DecisionRules`, `PhysicsStep { Gravity = float3.zero, SimulationType = UnityPhysics }`, `SimClock`, `PersistentIdAllocator { NextValue = 1 }`, `SimRandom` to one entity.
  - Scene: `Assets/_Pit/Scenes/Main.unity` with subscene `Assets/_Pit/Scenes/SubScenes/Simulation.unity` holding both authoring components and test content assets under `Assets/_Pit/Content/` mirroring `TestContent` (warrior, rat, rat_king, field, cellar, hub).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Convert_UsesAssetNamesAsKeys() { /* create SkillAsset "slash" + ClassAsset "warrior" via ScriptableObject.CreateInstance → definitions contain keys "slash", "warrior" and class.BasicAttackSkill == "slash" */ }
[Test] public void Convert_EffectReferenceBecomesKey() { /* SkillAsset.Effect = EffectAsset "poison" → SkillDefinition.Effect == "poison" */ }
[Test] public void Convert_ThenBuild_Succeeds() { /* assets mirroring TestContent → ContentBlobBuilder.Build finds rat with XpReward 20 */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Authoring` — FAIL.
- [ ] **Step 3: Implement** assets, converter, authorings and the scene.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Authoring` — PASS. Then open `Main.unity` in the editor: the Entities Hierarchy shows one entity with `ContentDatabase` and the config singletons.
- [ ] **Step 5: Commit** `feat(authoring): content assets, config authoring and simulation subscene`

---

### Task 18: Composition root and command sender (DI)

**Files:**
- Create: `App/ISimCommandSender.cs`, `SimCommandSender.cs`, `SimInstaller.cs` (VContainer `IInstaller` used by the scope and the tests), `PitLifetimeScope.cs`, `SimTimestepSystem.cs`
- Modify: `Main.unity` — add a `PitLifetimeScope` GameObject
- Test: `Tests/EditMode/App/CompositionTests.cs`

**Interfaces:**
- Consumes: request types from Tasks 8 and 14.
- Produces:
  - `interface ISimCommandSender { void Hire(FixedString64Bytes name, ContentId classId); void CreateGroup(IReadOnlyList<Entity> characters); void DisbandGroup(Entity group); void SendGroup(Entity group, ContentId locationId); void RecallGroup(Entity group); void ObserveGroup(Entity group); void OrderMove(Entity character, float2 position); void OrderAttack(Entity character, Entity target); void SetControlMode(Entity character, ControlMode mode); }`
  - `sealed class SimCommandSender : ISimCommandSender { SimCommandSender(World world); }` — each method creates the matching request entity through `world.EntityManager`. UI (Plan 04) depends only on the interface.
  - `sealed class PitLifetimeScope : LifetimeScope` — `Configure`: `builder.RegisterInstance(World.DefaultGameObjectInjectionWorld)`; `builder.Register<ISimCommandSender, SimCommandSender>(Lifetime.Singleton)`. Later plans add their registrations here.
  - `sealed partial class SimTimestepSystem : SystemBase` — `InitializationSystemGroup` after `SceneSystemGroup`; `RequireForUpdate<SimConfig>`; keeps `FixedStepSimulationSystemGroup.Timestep = 1f / SimConfig.TicksPerSecond` (writes only when it differs, so a rebaked config applies).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Container_ResolvesCommandSender()
{
    using var world = new World("DI");
    var builder = new ContainerBuilder();
    builder.RegisterInstance(world);
    builder.Register<ISimCommandSender, SimCommandSender>(Lifetime.Singleton);
    using var container = builder.Build();
    Assert.That(container.Resolve<ISimCommandSender>(), Is.TypeOf<SimCommandSender>());
}
[Test] public void Hire_CreatesRequestEntity()
{
    using var world = new World("DI");
    new SimCommandSender(world).Hire("a", new ContentId("warrior"));
    var query = world.EntityManager.CreateEntityQuery(typeof(HireCharacterRequest));
    Assert.That(query.CalculateEntityCount(), Is.EqualTo(1));
}
[Test] public void SentHire_IsProcessedBySimulation() { /* SimTestWorld + SimCommandSender(sim.World) → after Tick one Character entity */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.App` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS. Enter Play Mode in `Main.unity` once: no errors in the console, `SimClock.Tick` grows by ~10 per second (Entities Hierarchy).
- [ ] **Step 5: Commit** `feat(app): composition root, command sender and tick rate`

---

### Task 19: Multi-group run, determinism and performance

**Files:**
- Test: `Tests/EditMode/Integration/MultiGroupRunTests.cs`

**Interfaces:**
- Consumes: `SimTestWorld`, `SimStateHasher`, `ISimCommandSender`.

- [ ] **Step 1: Write the tests**

```csharp
[Test] public void TwoGroupsInTwoLocations_BothProgress() { /* a solo in field, b+c in cellar, observe g1, 6000 ticks → total xp of a > 0 and of b+c > 0 */ }
[Test] public void ObservedGroup_DoesNotChangeOutcome_WhenAllAuto() { /* same seed, switch observed group every 500 ticks vs never observe → equal StateHash after 3000 ticks */ }
[Test] public void UnobservedManual_BehavesAsAuto() { /* manual vs auto, observed Null, 2000 ticks → equal StateHash */ }
[Test] public void SameSeed_SameResult() { /* two runs seed 5, 3000 ticks → equal StateHash */ }
[Test] public void FourLocationsThirtyUnits_TickUnder5ms() { /* content with 4 locations × 26 enemies + 4 heroes; warm up 100 ticks; measure 600 ticks; average < 5 ms per tick in the editor, physics included */ }
```

(Total XP = Σ `CalculateXpToNextLevel` over passed levels + current `Xp`. The performance test adds its own locations to `TestContent().Create()`.)

- [ ] **Step 2: Run** the full suite `tools/run-editmode-tests.ps1` — all PASS. A failure is fixed in the task that owns the code, never by weakening the test.
- [ ] **Step 3: Update docs** — `docs/architecture/dots-guidelines.md`: anything this plan decided that the guidelines don't say yet (exact Entities API names that differed, the world-building call in `SimTestWorld`).
- [ ] **Step 4: Commit** `test(sim): multi-group integration, determinism and performance`

---

## Roadmap (written after this plan is done)

> Superseded on 2026-12-03 by `docs/plans/roadmap.md` (order of plans) and `docs/design/` (the rules decided here). Kept as history.

- **Plan 02 — items and economy:** equipment slots (~8, visible and stat-only), item instance entities with upgrades (`Enhancement`, later `Socket`), enhancement, moving items between slots and containers (inventory, shared stash, equipment) via `ItemCommandSystem`, shop, buff consumables on the skill bar, hiring cost, quests (one-time and repeatable kill quests), saving and loading (DTO by `PersistentId` → JSON).
- **Plan 03 — presentation:** Tilemap → `LocationAsset` import, view pool of layered sprites (4 directions, 2 mirrored) synced from the watched location with interpolation, Cinemachine camera on the selected character, Input System → `ISimCommandSender`, group panel, placeholder sprites; first-version content (2 classes, 2 locations of different difficulty, a strong enemy with a debuff).
- **Plan 04 — UI and hub:** window architecture (from Cradle) with VContainer, hub as an isometric location with clickable buildings, stash/shop/quest board/tavern with a simple character editor, skill bar with RMB looping and the autobattle toggle, drag & drop inventory and right-click equip.
