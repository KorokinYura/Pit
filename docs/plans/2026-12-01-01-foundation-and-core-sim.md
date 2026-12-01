# Plan 01: Unity DOTS foundation and core simulation — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** A Unity 6 project on Unity DOTS in which several groups of hired characters fight at the same time in different locations (manual control or autobattle), gain experience, gold and loot, die and return to the roster pool, fully covered by EditMode tests. The code is final: later plans add features on top of it, they do not rewrite it.

**Architecture:** One ECS `World`. All gameplay runs in `FixedStepSimulationSystemGroup` at 10 ticks per second, split into ordered subgroups (command → input → action → resolve → reward). All locations live in the same world and are told apart by the `LocationId` shared component; a `LocationRegistry` singleton maps a location index to its entity. Mechanics talk through request entities, event entities and enableable tags, never callbacks. Content is authored as ScriptableObjects and read at runtime from one `ContentBlob` blob asset. Managed code (composition root, command sender) uses VContainer DI.

**Tech Stack:** Unity 6 LTS, Entities, Burst, Collections, Mathematics, Unity Test Framework (NUnit, EditMode), VContainer (OpenUPM).

**Spec:** `docs/specs/2026-11-30-iso-rpg-design.md` in the project's shared folder (sections 5.1–5.3c, combat from 5.5, architecture in 7). Rules: `CLAUDE.md` and `docs/architecture/dots-guidelines.md` in this repository. Later plans are listed in the "Roadmap" at the end.

**Where it runs:** Unity cannot run in the cloud container. Every task is executed on Yura's PC (`E:\MyProjects\Pit`, the repository root is the Unity project root) through a Remote Control session. Prerequisite before Task 1: a Unity 6 LTS editor installed through Unity Hub and an active (free Personal) license.

## Global Constraints

- English only in code, comments, identifiers, logs, commits and docs.
- Dependency injection everywhere: managed services through VContainer constructor injection; ECS systems receive dependencies only as singleton components, blobs and lookups (never `static` fields, never service locators).
- `static` only where strictly necessary: Unity/Entities entry points, Baker classes, `[BurstCompile]` requirements. Rules and formulas are instance methods on config singleton components (`CombatRules`, `StatRules`, `EffectRules`, `LevelingRules`), so tests and later balance changes inject different values.
- Naming: short and informative. Methods are verb phrases (`CalculateDamage`, `TryAdd`, `FindPath`), parameters name their role (`int2 targetCell`, `Entity killer`, `int attackSpeed`). No abbreviations except `id`, no `Manager`/`Helper`/`Util` suffixes, no `Data` suffix on components.
- SOLID: one system = one responsibility; new content = new data, not new code; new upgrade/effect kinds = new components, existing systems untouched; managed code depends on interfaces (`ISimCommandSender`).
- Gameplay math is integer only (no `float` in rules): HP, stats, chances in permille (0–1000), percents as `int`. Randomness only through the `SimRandom` singleton (`Unity.Mathematics.Random`).
- Determinism: units of one location are processed in ascending `PersistentId` order; ties in "nearest" choices go to the smaller `PersistentId`.
- Values (copied into `SimConfig` and rules defaults, Task 17 authoring defaults and `TestConfig` in tests): `TicksPerSecond = 10`, `GroundItemDespawnTicks = 600`, `BaseMoveIntervalTicks = 4`, `InventorySlotCount = 20`, `SkillBarSlotCount = 8`, `MaxActiveCharacters = 4`, `LootSafeRadius = 5`, `XpBase = 50`, `MinSpeedPercent = 10`.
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

---

## File structure

```
Packages/manifest.json                      Entities, Burst, Collections, Mathematics, Test Framework, VContainer
tools/run-editmode-tests.ps1                runs EditMode tests in batchmode
Assets/_Pit/Scripts/Sim/Pit.Sim.asmdef
  Core/        SimGroups.cs, SimClock.cs, SimClockSystem.cs, SimEvent.cs, PersistentId.cs, SimRandom.cs, SimConfig.cs, PersistentIdComparer.cs
  Content/     ContentId.cs, ContentBlob.cs (+ *Blob structs), ContentDatabase.cs, ContentDefinitions.cs (+ *Definition classes), ContentBlobBuilder.cs
  Stats/       StatType.cs, StatBlock.cs, StatModifier.cs, StatComponents.cs, StatRules.cs, RecalculateStatsSystem.cs
  Grid/        GridPosition.cs, GridMapView.cs, GridPathfinder.cs, CellOccupant.cs
  Locations/   LocationComponents.cs, LocationRegistry.cs, LocationBootstrapSystem.cs
  Units/       UnitComponents.cs, UnitFactory.cs
  Roster/      CharacterComponents.cs, GroupComponents.cs, RosterRequests.cs, HireCharacterSystem.cs, CreateGroupSystem.cs,
               DisbandGroupSystem.cs, SendGroupSystem.cs, RecallGroupSystem.cs, ObserveGroupSystem.cs
  Items/       InventorySlot.cs, InventoryEditor.cs
  Movement/    MoveComponents.cs, GridMovementSystem.cs
  Effects/     EffectComponents.cs, EffectRules.cs, ApplyEffectSystem.cs, EffectTickSystem.cs
  Combat/      CombatComponents.cs, CombatRules.cs, SkillExecutionSystem.cs, ApplyDamageSystem.cs, DeathSystem.cs
  AI/          EnemySpawnSystem.cs, EnemyDecisionSystem.cs, CharacterDecisionSystem.cs, ManualCommandSystem.cs
  Loot/        LootComponents.cs, LootDropSystem.cs, LootPickupSystem.cs, GroundItemDespawnSystem.cs
  Progression/ LevelingRules.cs, KillRewardSystem.cs, LevelUpSystem.cs, EnemyDeathSystem.cs, CharacterDeathSystem.cs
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
  SimActionGroup    GridMovementSystem, SkillExecutionSystem, EffectTickSystem, LootPickupSystem
  SimResolveGroup   ApplyEffectSystem, RecalculateStatsSystem, ApplyDamageSystem, DeathSystem
  SimRewardGroup    KillRewardSystem, LootDropSystem, EnemyDeathSystem, CharacterDeathSystem, LevelUpSystem, GroundItemDespawnSystem
```

Structural changes: main-thread systems record into a local `EntityCommandBuffer(Allocator.Temp)` and call `Playback(state.EntityManager)` at the end of `OnUpdate`, so the next system in the tick sees the result. Request entities are destroyed by the system that consumes them. Event entities carry the `SimEvent` tag and live until `SimClockSystem` destroys them at the start of the next tick (so presentation can read them between ticks).

---

### Task 1: Unity project, packages, assemblies, test runner

**Files:**
- Create: Unity project at the repository root (`Assets/`, `Packages/`, `ProjectSettings/`) with the Unity 6 LTS editor ("Universal 2D" template).
- Modify: `Packages/manifest.json` — add the latest versions the Package Manager lists as compatible for: `com.unity.entities`, `com.unity.burst`, `com.unity.collections`, `com.unity.mathematics`, `com.unity.test-framework`, `jp.hadashikick.vcontainer` (scoped registry `https://package.openupm.com`, scope `jp.hadashikick.vcontainer`). Remove `com.unity.visualscripting`, `com.unity.collab-proxy`, `com.unity.multiplayer.center` if the template added them.
- Create: `Assets/_Pit/Scripts/Sim/Pit.Sim.asmdef` (refs: `Unity.Entities`, `Unity.Burst`, `Unity.Collections`, `Unity.Mathematics`; `allowUnsafeCode: false`; `noEngineReferences: false` because Entities needs it).
- Create: `Assets/_Pit/Scripts/Authoring/Pit.Authoring.asmdef` (refs: `Pit.Sim`, `Unity.Entities`, `Unity.Entities.Hybrid`, `Unity.Collections`, `Unity.Mathematics`).
- Create: `Assets/_Pit/Scripts/App/Pit.App.asmdef` (refs: `Pit.Sim`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`, `VContainer`) and `Assets/_Pit/Scripts/App/csc.rsp` with `-nullable:enable`.
- Create: `Assets/_Pit/Tests/EditMode/Pit.Tests.EditMode.asmdef` (Editor platform only, `UNITY_INCLUDE_TESTS` constraint, refs: all four above, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`, `VContainer`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`, precompiled `nunit.framework.dll`) and `csc.rsp` with `-nullable:enable`.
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
  - `struct SimConfig : IComponentData { int TicksPerSecond; int GroundItemDespawnTicks; int InventorySlotCount; int SkillBarSlotCount; int MaxActiveCharacters; int LootSafeRadius; }` (singleton)
  - `struct PersistentIdComparer : IComparer<Entity> { PersistentIdComparer(ComponentLookup<PersistentId> persistentIds); }` — compares by `PersistentId.Value`.
  - Test support: `sealed class SimTestWorld : IDisposable { SimTestWorld(ContentDefinitions? content = null, uint seed = 1); World World; EntityManager EntityManager; uint CurrentTick; void Tick(int count = 1); T GetSingleton<T>() where T : unmanaged, IComponentData; void Dispose(); }` and `sealed class TestConfig { SimConfig CreateSimConfig(); }` with the Global Constraints values. Later tasks extend `TestConfig` with `CreateCombatRules()` etc. and `SimTestWorld` with request helpers.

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
  - Managed definitions (plain `sealed class`es with public fields, used by the builder, tests and the authoring converter): `ContentDefinitions { List<ClassDefinition> Classes; List<SkillDefinition> Skills; List<EffectDefinition> Effects; List<EnemyDefinition> Enemies; List<ItemDefinition> Items; List<LootTableDefinition> LootTables; List<LocationDefinition> Locations; }`, `ClassDefinition { string Key; StatBlock BaseStats; StatBlock GrowthPerLevel; string BasicAttackSkill; List<string> Skills; }`, `SkillDefinition { string Key; SkillTarget Target; int Range; int CooldownTicks; int DamagePercent; string? Effect; int EffectChancePermille = 1000; }`, `EffectDefinition { string Key; bool IsDebuff; int DurationTicks; List<StatModifier> Modifiers; int DamagePerSecond; }`, `EnemyDefinition { string Key; StatBlock Stats; string BasicAttackSkill; List<string> Skills; int XpReward; int GoldMin; int GoldMax; string? LootTable; int AggroRange; }`, `ItemDefinition { string Key; ItemKind Kind; int MaxStack; }`, `LootEntryDefinition { string Item; int ChancePermille; int Min; int Max; }`, `LootTableDefinition { string Key; List<LootEntryDefinition> Entries; }`, `SpawnPointDefinition { int2 Cell; string Enemy; int RespawnTicks; }`, `LocationDefinition { string Key; int2 Size; List<int2> BlockedCells; List<SpawnPointDefinition> SpawnPoints; int2 EntryCell; bool IsHub; }`.
  - Blob structs: `ClassBlob { ContentId Id; StatBlock BaseStats; StatBlock GrowthPerLevel; ContentId BasicAttackSkillId; BlobArray<ContentId> SkillIds; }`, `SkillBlob { ContentId Id; SkillTarget Target; int Range; int CooldownTicks; int DamagePercent; ContentId EffectId; int EffectChancePermille; }`, `EffectBlob { ContentId Id; bool IsDebuff; int DurationTicks; BlobArray<StatModifier> Modifiers; int DamagePerSecond; }`, `EnemyBlob { ContentId Id; StatBlock Stats; ContentId BasicAttackSkillId; BlobArray<ContentId> SkillIds; int XpReward; int GoldMin; int GoldMax; ContentId LootTableId; int AggroRange; }`, `ItemBlob { ContentId Id; ItemKind Kind; int MaxStack; }`, `LootEntryBlob { ContentId ItemId; int ChancePermille; int Min; int Max; }`, `LootTableBlob { ContentId Id; BlobArray<LootEntryBlob> Entries; }`, `SpawnPointBlob { int2 Cell; ContentId EnemyId; int RespawnTicks; }`, `LocationBlob { ContentId Id; int2 Size; BlobArray<bool> Walkable /* index = y * Size.x + x */; BlobArray<SpawnPointBlob> SpawnPoints; int2 EntryCell; bool IsHub; }`.
  - `struct ContentBlob { BlobArray<ClassBlob> Classes; BlobArray<SkillBlob> Skills; BlobArray<EffectBlob> Effects; BlobArray<EnemyBlob> Enemies; BlobArray<ItemBlob> Items; BlobArray<LootTableBlob> LootTables; BlobArray<LocationBlob> Locations; }` with instance lookups `int FindClass(ContentId id)`, `FindSkill`, `FindEffect`, `FindEnemy`, `FindItem`, `FindLootTable`, `FindLocation` — binary search over arrays sorted by `Id.Value`, return index or `-1`. Callers use `ref var skill = ref blob.Skills[index]`.
  - `struct ContentDatabase : IComponentData { BlobAssetReference<ContentBlob> Blob; }` (singleton)
  - `sealed class ContentBlobBuilder { BlobAssetReference<ContentBlob> Build(ContentDefinitions definitions); }` — sorts each array by id; throws `ArgumentException` (message contains the key) on a duplicate id within a kind and `KeyNotFoundException` (message contains the key) on a reference to an unknown skill/effect/enemy/item/loot table. `Allocator.Persistent`; the owner disposes it (`SimTestWorld.Dispose`, the baker via `AddBlobAsset`).
  - `sealed class TestContent { ContentDefinitions Create(); }` — exactly:
    - class `warrior`: base MaxHp 100, Attack 12, Defense 4, DebuffResist 0, AttackSpeed 100, MoveSpeed 100; growth MaxHp +10, Attack +2, Defense +1; basic attack `slash`; skills `slash`, `battle_cry`.
    - skills: `slash` Enemy, Range 1, Cooldown 10, 100%. `battle_cry` Group, Range 0, Cooldown 150, 0%, effect `battle_cry_fx`. `bite` Enemy, Range 1, Cooldown 12, 100%. `poison_bite` Enemy, Range 1, Cooldown 50, 50%, effect `poison`, chance 500.
    - effects: `battle_cry_fx` buff, 100 ticks, Attack +20%. `poison` debuff, 50 ticks, DamagePerSecond 3.
    - enemies: `rat` MaxHp 30, Attack 6, Defense 0, AttackSpeed 100, MoveSpeed 100; basic `bite`; no skills; XP 20; gold 1–3; loot `rat_loot`; AggroRange 5. `rat_king` MaxHp 120, Attack 10, Defense 2, speeds 100; basic `bite`; skills `poison_bite`; XP 100; gold 10–20; loot `rat_loot`; AggroRange 6.
    - items: `rat_tail` Resource, MaxStack 99. `rusty_sword` Equipment, MaxStack 1.
    - loot `rat_loot`: `rat_tail` 1000‰ ×1–1, `rusty_sword` 100‰ ×1–1.
    - locations: `field` 20×20, no walls, spawn `rat` at (10,10) respawn 100, entry (1,1). `cellar` 12×12, spawn `rat_king` at (6,6) respawn 300, entry (1,1). `arena` 10×10, no spawns, entry (1,1) (used by unit tests). `hub` 8×8, no spawns, entry (1,1), `IsHub = true`.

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

### Task 4: Grid view and location bootstrap

**Files:**
- Create: `Sim/Grid/GridPosition.cs`, `CellOccupant.cs`, `GridMapView.cs`
- Create: `Sim/Locations/LocationComponents.cs`, `LocationRegistry.cs`, `LocationBootstrapSystem.cs`
- Modify: `SimTestWorld` — add `Entity GetLocation(string key)`
- Test: `Tests/EditMode/Grid/GridMapViewTests.cs`, `Tests/EditMode/Locations/LocationBootstrapTests.cs`

**Interfaces:**
- Produces:
  - `struct GridPosition : IComponentData { int2 Cell; int DistanceTo(int2 otherCell); }` — Chebyshev distance.
  - `struct CellOccupant : IBufferElementData { Entity Unit; }` — on the location entity, length = width × height, `Entity.Null` = free.
  - `struct LocationId : ISharedComponentData { int Index; }` — index into the registry.
  - `struct Location : IComponentData { ContentId DefinitionId; int Index; int ContentIndex /* index in ContentBlob.Locations */; }`
  - `struct SpawnPointState : IBufferElementData { Entity AliveEnemy; uint RespawnTick; }` — one per `LocationBlob.SpawnPoints` entry, same order; initial `RespawnTick = 1`.
  - `struct LocationRegistry : IComponentData {}` + `struct LocationEntry : IBufferElementData { Entity Location; }` (singleton entity with buffer; buffer index = `LocationId.Index`) with instance helper on a wrapper `readonly struct LocationLookup { LocationLookup(DynamicBuffer<LocationEntry> entries); Entity GetLocation(int index); bool TryFindLocation(ContentId definitionId, ComponentLookup<Location> locations, out Entity location); }`.
  - `partial struct LocationBootstrapSystem : ISystem` — in `SimCommandGroup` after `SimClockSystem`; `RequireForUpdate<ContentDatabase>`; runs only while no `LocationRegistry` exists: creates one location entity per `ContentBlob.Locations` entry in blob order (`Location`, `LocationId`, `CellOccupant` buffer filled with `Entity.Null`, `SpawnPointState` buffer), then the registry.
  - `struct GridMapView { GridMapView(BlobAssetReference<ContentBlob> content, int locationContentIndex, DynamicBuffer<CellOccupant> occupants); int2 Size; bool IsInside(int2 cell); bool IsWalkable(int2 cell) /* inside and not a wall */; bool IsFree(int2 cell) /* walkable and no occupant */; Entity GetOccupant(int2 cell); void SetOccupant(int2 cell, Entity unit); bool TryFindFreeCellNear(int2 cell, out int2 freeCell); }` — `TryFindFreeCellNear` searches rings of growing Chebyshev radius around `cell` (radius 0 first), inside each ring in row-major order (y ascending, then x ascending); returns false if the map has no free cell.

- [ ] **Step 1: Write failing tests**

```csharp
// GridMapViewTests: build blob from TestContent with arena walls, wrap a NativeList-backed buffer via a test entity.
[Test] public void OutOfBounds_NotWalkable() => Assert.That(Arena().IsWalkable(new int2(10, 0)), Is.False);
[Test] public void Wall_NotWalkable() => Assert.That(Arena(wall: new int2(2, 2)).IsWalkable(new int2(2, 2)), Is.False);
[Test] public void Occupied_NotFree()
{
    var map = Arena(); map.SetOccupant(new int2(1, 1), someUnit);
    Assert.That(map.IsFree(new int2(1, 1)), Is.False);
    Assert.That(map.GetOccupant(new int2(1, 1)), Is.EqualTo(someUnit));
}
[Test] public void FindFreeCellNear_SkipsOccupiedEntry()
{
    var map = Arena(); map.SetOccupant(new int2(1, 1), someUnit);
    Assert.That(map.TryFindFreeCellNear(new int2(1, 1), out var cell), Is.True);
    Assert.That(cell, Is.EqualTo(new int2(0, 0)));
}
[Test] public void DistanceTo_IsChebyshev() => Assert.That(new GridPosition { Cell = new int2(0, 0) }.DistanceTo(new int2(3, 5)), Is.EqualTo(5));

// LocationBootstrapTests
[Test] public void FirstTick_CreatesAllLocationsOnce()
{
    using var sim = new SimTestWorld();
    sim.Tick(2);
    var query = sim.EntityManager.CreateEntityQuery(typeof(Location));
    Assert.That(query.CalculateEntityCount(), Is.EqualTo(4));
}
[Test] public void Location_HasOccupancySizedToMap()
{
    using var sim = new SimTestWorld();
    sim.Tick();
    Assert.That(sim.EntityManager.GetBuffer<CellOccupant>(sim.GetLocation("field")).Length, Is.EqualTo(400));
}
```

(`Arena(wall)` and `someUnit` are test-file helpers: an entity with a `CellOccupant` buffer of 100 entries and a blob built from `TestContent` with the optional wall added to `arena`.)

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Grid|Pit.Tests.Locations"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** the same filter — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): grid map view and location bootstrap`

---

### Task 5: Pathfinding

**Files:**
- Create: `Sim/Grid/GridPathfinder.cs`
- Test: `Tests/EditMode/Grid/GridPathfinderTests.cs`

**Interfaces:**
- Consumes: `GridMapView` (Task 4).
- Produces: `struct GridPathfinder { bool TryFindPath(in GridMapView map, int2 startCell, int2 goalCell, int range, Entity self, ref NativeList<int2> path); }`
  - 8 directions, neighbor order fixed: (1,0), (-1,0), (0,1), (0,-1), (1,1), (1,-1), (-1,1), (-1,-1). Step cost 10 straight, 14 diagonal; octile heuristic. A diagonal step is forbidden if either adjacent orthogonal cell is not walkable (no corner cutting).
  - Cells occupied by a unit other than `self` are blocked. Because the path stops at the first cell within `range`, an occupied goal cell is still reachable when `range >= 1`.
  - `path` is cleared, then filled without the start cell, ending at the first cell whose Chebyshev distance to `goalCell` is `<= range`. Already in range → `true` with an empty path. No path → `false`, `path` empty.
  - Open set ties broken by insertion order (deterministic). Scratch collections use `Allocator.Temp`. Burst-compatible (no managed types).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void StraightPath() { Assert.That(Find(Open(10), (0,0), (3,0), 0), Is.EqualTo(new[]{ new int2(1,0), new int2(2,0), new int2(3,0) })); }
[Test] public void DiagonalPath_UsesDiagonals() => Assert.That(Find(Open(10), (0,0), (4,4), 0).Length, Is.EqualTo(4));
[Test] public void StopsAtRange() => Assert.That(Find(Open(10), (0,0), (5,0), 1).Last(), Is.EqualTo(new int2(4,0)));
[Test] public void AlreadyInRange_EmptyPathTrue() { Assert.That(TryFind(Open(10), (0,0), (1,1), 1, out var path), Is.True); Assert.That(path, Is.Empty); }
[Test] public void Wall_NoPath() => Assert.That(TryFind(WallColumn(10, x: 5), (0,0), (9,0), 0, out _), Is.False);
[Test] public void NoCornerCutting() => Assert.That(TryFind(Blocked(3, (1,0), (0,1)), (0,0), (1,1), 0, out _), Is.False);
[Test] public void OccupiedCell_RoutedAround() => Assert.That(Find(OccupiedAt(3, (1,0)), (0,0), (2,0), 0), Does.Not.Contain(new int2(1,0)));
[Test] public void OccupiedGoal_ReachableWithRange() => Assert.That(TryFind(OccupiedAt(10, (5,0)), (0,0), (5,0), 1, out _), Is.True);
```

(`Open/WallColumn/Blocked/OccupiedAt` build a `GridMapView` over a test location; `Find` returns the path as `int2[]`; `TryFind` wraps the call.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Grid.GridPathfinderTests` — FAIL.
- [ ] **Step 3: Implement** A* as specified.
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): grid A* pathfinder`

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
- Consumes: `PersistentIdAllocator`, `ContentDatabase`, `LocationLookup`, `GridMapView`, `StatRules`, `InventorySlot`, `SimConfig`.
- Produces:
  - Unit components: `enum TeamKind { Players = 0, Enemies = 10 }`, `struct Team : IComponentData { TeamKind Value; }`, `struct HomeCell : IComponentData { int2 Cell; }`, `struct LastDamagedBy : IComponentData { Entity Source; }`, `struct Dead : IComponentData, IEnableableComponent {}`, `struct SkillCooldown : IBufferElementData { ContentId SkillId; uint ReadyTick; }`, `struct MoveIntent : IComponentData, IEnableableComponent { int2 TargetCell; int Range; }`, `struct MoveCooldown : IComponentData { uint NextMoveTick; }`, `struct ActionIntent : IComponentData, IEnableableComponent { ContentId SkillId; Entity Target; }`, `struct ActiveEffect : IBufferElementData { ContentId EffectId; Entity Source; int RemainingTicks; }`, `struct EnemyUnit : IComponentData { ContentId DefinitionId; int SpawnPointIndex; }`, `enum SkillUseResult { None = 0, Used = 10, OnCooldown = 20, OutOfRange = 30, InvalidTarget = 40 }`, `struct LastSkillResult : IComponentData { SkillUseResult Value; ContentId SkillId; }` (written by Task 12, read by AI and UI).
  - Character components: `struct Character : IComponentData { ContentId ClassId; int Level; long Xp; }`, `struct CharacterName : IComponentData { FixedString64Bytes Value; }`, `enum ControlMode { Auto = 0, Manual = 10 }`, `struct Control : IComponentData { ControlMode Mode; }`, `struct SkillBarSlot : IBufferElementData { ContentId SkillId; bool IsLooped; }`, `struct GroupMember : IComponentData { Entity Group; }` (`Entity.Null` = in the pool), `enum ManualOrderKind { None = 0, Move = 10, Attack = 20 }`, `struct ManualOrder : IComponentData { ManualOrderKind Kind; int2 Cell; Entity Target; }` (used from Task 14).
  - Group components: `struct Group : IComponentData { Entity Location; }` (`Entity.Null` = not sent), `struct GroupMemberEntry : IBufferElementData { Entity Character; }`, `struct ObservedGroup : IComponentData { Entity Group; }` (singleton, created by `LocationBootstrapSystem` with `Entity.Null`).
  - Requests (each on its own entity, destroyed by its system): `HireCharacterRequest { FixedString64Bytes Name; ContentId ClassId; }`, `CreateGroupRequest {}` + buffer `CreateGroupRequestMember { Entity Character; }`, `DisbandGroupRequest { Entity Group; }`, `SendGroupRequest { Entity Group; ContentId LocationId; }`, `RecallGroupRequest { Entity Group; }`, `ObserveGroupRequest { Entity Group; }`.
  - Event: `struct CommandRejectedEvent : IComponentData { FixedString128Bytes Reason; }` + `SimEvent` tag; created instead of applying an invalid request.
  - `struct LevelingRules : IComponentData { int XpBase; long CalculateXpToNextLevel(int level) /* XpBase * level * (level + 1) */; StatBlock CalculateBaseStats(in StatBlock baseStats, in StatBlock growthPerLevel, int level) /* base + growth * (level - 1) per stat */; }`
  - `struct UnitFactory { UnitFactory(EntityCommandBuffer commands); void AddUnitComponents(Entity unit, int locationIndex, int2 cell, TeamKind team, int2 homeCell, int maxHp); void RemoveUnitComponents(Entity unit); }` — adds/removes exactly: `LocationId`, `GridPosition`, `Team`, `HomeCell`, `Health { Current = maxHp }`, `LastDamagedBy`, `Dead` (disabled), `SkillCooldown` buffer, `MoveIntent` (disabled), `MoveCooldown { NextMoveTick = 0 }`, `ActionIntent` (disabled), `ActiveEffect` buffer, `LastSkillResult`, and `ManualOrder` when `team == Players`. The caller updates `CellOccupant`.
  - `UnitFactory.CreateEnemy(ref EnemyBlob enemy, int locationIndex, int spawnPointIndex, int2 cell, ulong persistentId) : Entity` — creates the entity with `PersistentId`, `EnemyUnit`, `BaseStats` = enemy stats, `FinalStats` = same, `StatModifier` buffer, `StatsDirty` (enabled), then `AddUnitComponents(..., TeamKind.Enemies, homeCell: cell, maxHp: enemy.Stats.MaxHp)`. Used by `EnemySpawnSystem` (Task 13) and the `SimTestWorld.SpawnEnemy` helper (Task 12).
  - `HireCharacterSystem`: creates a character with `PersistentId`, `CharacterName`, `Character { Level = 1, Xp = 0 }`, `BaseStats` (class base at level 1), `FinalStats`, `StatModifier` buffer, `StatsDirty` (enabled), `Control { Auto }`, `GroupMember { Null }`, `InventorySlot` × `InventorySlotCount` empty, `SkillBarSlot` × `SkillBarSlotCount`: class skills except the basic attack, in class order from slot 0, `IsLooped = true`; the rest empty. Unknown class → `CommandRejectedEvent`. (Hiring cost: Plan 02.)
  - `CreateGroupSystem`: rejects (`CommandRejectedEvent`) when a listed character is missing, already in a group, or the total of characters in groups would exceed `MaxActiveCharacters`; otherwise creates the group (`PersistentId`, `Group { Null }`, members buffer) and sets each `GroupMember`.
  - `DisbandGroupSystem`: only for a group with `Location == Null`; members back to `GroupMember { Null }`; destroys the group.
  - `SendGroupSystem`: only for a group with `Location == Null` and a known location id; for each member in buffer order: free cell near `EntryCell` via `TryFindFreeCellNear`, `AddUnitComponents` with `maxHp = FinalStats.MaxHp`, `HomeCell = EntryCell`, occupy the cell; sets `Group.Location`. Instant travel (spec 5.3a).
  - `RecallGroupSystem`: for each member: clear its cell, `RemoveUnitComponents`; clears its `ActiveEffect`-derived `StatModifier` entries (`SourceEffectId` not none) and enables `StatsDirty`; `Group.Location = Null`.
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
    Assert.That(sim.EntityManager.GetComponentData<GridPosition>(a).Cell, Is.EqualTo(new int2(1, 1)));
    Assert.That(sim.EntityManager.GetComponentData<GridPosition>(b).Cell, Is.EqualTo(new int2(0, 0)));
    Assert.That(sim.EntityManager.GetComponentData<Health>(a).Current, Is.EqualTo(100));
}
[Test] public void Recall_RemovesUnitsKeepsGroup()
{
    using var sim = new SimTestWorld();
    var a = sim.Hire("a", "warrior"); var group = sim.CreateGroup(a);
    sim.SendGroup(group, "arena"); sim.Recall(group);
    Assert.That(sim.EntityManager.HasComponent<GridPosition>(a), Is.False);
    Assert.That(sim.EntityManager.GetComponentData<Group>(group).Location, Is.EqualTo(Entity.Null));
    Assert.That(sim.EntityManager.GetBuffer<GroupMemberEntry>(group).Length, Is.EqualTo(1));
}
[Test] public void SendGroupAlreadyInLocation_Rejected() { /* send to arena, send again to field → CommandRejectedEvent, still in arena */ }
[Test] public void Disband_InLocation_Rejected() { /* send, disband → rejected, group exists */ }
[Test] public void XpCurve() { var rules = new TestConfig().CreateLevelingRules(); Assert.That(rules.CalculateXpToNextLevel(1), Is.EqualTo(100)); Assert.That(rules.CalculateXpToNextLevel(2), Is.EqualTo(300)); }
[Test] public void BaseStats_GrowWithLevel() { /* warrior level 3 → MaxHp 120, Attack 16, Defense 6 */ }
```

(`CreateGroup` returns the created group or `Entity.Null`; `CountEntitiesWith<T>` is a `SimTestWorld` helper.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Roster` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — PASS.
- [ ] **Step 5: Commit** `feat(sim): units, roster, groups and travel`

---

### Task 9: Grid movement

**Files:**
- Create: `Sim/Movement/GridMovementSystem.cs`, `Sim/Combat/CombatRules.cs` (movement interval lives with combat speed rules)
- Modify: `TestConfig.CreateCombatRules()`, `SimTestWorld` creates `CombatRules`; helper `void OrderMove(Entity unit, int2 cell, int range = 0)` (enables `MoveIntent`)
- Test: `Tests/EditMode/Movement/GridMovementTests.cs`

**Interfaces:**
- Consumes: `GridPathfinder`, `GridMapView`, `LocationLookup`, `MoveIntent`, `MoveCooldown`, `FinalStats`, `SimClock`, `PersistentIdComparer`.
- Produces:
  - `struct CombatRules : IComponentData { int BaseMoveIntervalTicks; int CalculateDamage(int attack, int damagePercent, int defense); int CalculateCooldownTicks(int baseCooldownTicks, bool isBasicAttack, int attackSpeed); int CalculateMoveIntervalTicks(int moveSpeed); }` — damage: `damagePercent == 0 ? 0 : max(1, attack * damagePercent / 100 - defense)`; cooldown: basic attack `baseCooldownTicks * 100 / attackSpeed`, other skills `baseCooldownTicks`; move interval: `max(1, BaseMoveIntervalTicks * 100 / moveSpeed)`.
  - `partial struct GridMovementSystem : ISystem` — `SimActionGroup`, first. For each location in registry order, units with enabled `MoveIntent` and without enabled `Dead`, sorted by `PersistentId`: if `Tick < NextMoveTick` skip; find path (`self` = the unit); no path → disable `MoveIntent`; empty path (in range) → disable `MoveIntent`; otherwise move one cell (update occupancy and `GridPosition`), `NextMoveTick = Tick + CalculateMoveIntervalTicks(MoveSpeed)`; if now in range → disable `MoveIntent`. Main thread, Burst.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Damage_FloorsAtOne() => Assert.That(Rules().CalculateDamage(5, 100, 50), Is.EqualTo(1));
[Test] public void Damage_Percent() => Assert.That(Rules().CalculateDamage(20, 50, 4), Is.EqualTo(6));
[Test] public void Damage_ZeroPercentIsZero() => Assert.That(Rules().CalculateDamage(20, 0, 0), Is.EqualTo(0));
[Test] public void AttackSpeed_ShortensBasicCooldown() => Assert.That(Rules().CalculateCooldownTicks(10, true, 200), Is.EqualTo(5));
[Test] public void MoveInterval_Default4() => Assert.That(Rules().CalculateMoveIntervalTicks(100), Is.EqualTo(4));
[Test] public void Unit_ReachesCellRespectingInterval()
{
    using var sim = new SimTestWorld();
    var hero = SoloIn(sim, "arena");                 // hire + group + send, at (1,1)
    sim.OrderMove(hero, new int2(1, 4));
    sim.Tick(1); Assert.That(Cell(sim, hero), Is.EqualTo(new int2(1, 2)));
    sim.Tick(3); Assert.That(Cell(sim, hero), Is.EqualTo(new int2(1, 2)));
    sim.Tick(1); Assert.That(Cell(sim, hero), Is.EqualTo(new int2(1, 3)));
    sim.Tick(10); Assert.That(Cell(sim, hero), Is.EqualTo(new int2(1, 4)));
    Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(hero), Is.False);
}
[Test] public void Occupancy_FollowsUnit() { /* after a step the old cell is free and the new cell holds the unit */ }
[Test] public void NoPath_DisablesIntent() { /* target a cell walled off in a custom location → intent disabled, unit stays */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Movement` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — PASS.
- [ ] **Step 5: Commit** `feat(sim): grid movement and combat speed rules`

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
  - `struct EffectRules : IComponentData { int CalculateLandChancePermille(int chancePermille, int debuffResist) /* chancePermille * 100 / (100 + debuffResist) */; }`
  - `partial struct ApplyEffectSystem : ISystem` — `SimResolveGroup`, first. Requests in creation order (sorted by entity index); skip if target missing or `Dead` enabled. Debuff: roll `SimRandom.RollPermille(CalculateLandChancePermille(...))`; buff: always lands and does not touch the random. Landing: if the target already has this effect → refresh `RemainingTicks` and `Source`; else add `ActiveEffect` and one `StatModifier` per effect modifier with `SourceEffectId = EffectId`; enable `StatsDirty`. Destroys the request.
  - `partial struct EffectTickSystem : ISystem` — `SimActionGroup` after `SkillExecutionSystem` (until Task 12 exists: after `GridMovementSystem`). For each unit with effects, not `Dead`: for each effect with `DamagePerSecond > 0` and `Tick % TicksPerSecond == 0` → create `DamageRequest { Source = effect.Source, Amount = DamagePerSecond }`; then `RemainingTicks--`; at 0 remove the effect and its `StatModifier` entries, enable `StatsDirty`.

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
  - `struct UnitDiedEvent : IComponentData { Entity Victim; Entity Killer; int LocationIndex; int2 Cell; }` (+ `SimEvent` tag)
  - `partial struct ApplyDamageSystem : ISystem` — `SimResolveGroup` after `RecalculateStatsSystem`; requests sorted by entity index; skip missing or `Dead` targets; `Health.Current = max(0, Current - Amount)`; `LastDamagedBy.Source = request.Source` when `Amount > 0`; destroy requests.
  - `partial struct DeathSystem : ISystem` — after `ApplyDamageSystem`; every unit with `Health.Current == 0` and `Dead` disabled: enable `Dead`, clear its cell in `CellOccupant`, disable `MoveIntent`/`ActionIntent`, create `UnitDiedEvent { Killer = LastDamagedBy.Source }`. Removal of the entity or its unit components happens in Task 16.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Damage_ReducesHealthAndRecordsSource() { /* DamageRequest 12 on 30 HP → 18, LastDamagedBy = source */ }
[Test] public void Damage_NeverBelowZero() { /* 50 on 30 → 0 */ }
[Test] public void Death_EnablesDeadFreesCellEmitsEvent()
{
    // unit at (3,3) with 5 HP, DamageRequest 10 from killer
    // → Dead enabled, CellOccupant at (3,3) == Entity.Null, one UnitDiedEvent with Killer == killer, Cell == (3,3)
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
- Consumes: `ActionIntent`, `SkillCooldown`, `CombatRules`, `ContentBlob` (skills, classes, enemies), `GroupMember`, `Group`, `GroupMemberEntry`, `Team`, `GridPosition`, `FinalStats`.
- Produces:
  - Writes `LastSkillResult` (Task 8) on every attempt.
  - `partial struct SkillExecutionSystem : ISystem` — `SimActionGroup` after `GridMovementSystem`; units with enabled `ActionIntent`, not `Dead`, sorted by `PersistentId`:
    - cooldown: `Tick < ReadyTick` for this skill → `OnCooldown`.
    - targets: `Self` → user; `Enemy` → `Target` alive, other team, same location, `DistanceTo <= Range`; `Ally` → alive, same team, same location, in range; `Group` → all alive members of the user's group in the same location (enemies: only the user).
    - invalid target → `InvalidTarget`; out of range → `OutOfRange`.
    - used: for each target with `DamagePercent > 0` → `DamageRequest { Amount = CalculateDamage(user.Attack, DamagePercent, target.Defense) }`; with an effect → `ApplyEffectRequest { ChancePermille = EffectChancePermille }`; `ReadyTick = Tick + CalculateCooldownTicks(CooldownTicks, isBasicAttack, user.AttackSpeed)` where `isBasicAttack` = skill is the user's class/enemy basic attack.
    - always disables `ActionIntent`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Slash_HitsAdjacentEnemy() { /* hero (1,1), rat (2,1) → after 1 tick rat HP 30 - 12 = 18, LastDamagedBy = hero */ }
[Test] public void OutOfRange_NoDamage() { /* rat at (3,1) → LastSkillResult OutOfRange, HP 30 */ }
[Test] public void Cooldown_Blocks() { /* slash, then slash next tick → OnCooldown; after 10 ticks → Used */ }
[Test] public void GroupBuff_HitsOwnGroupOnly() { /* three warriors: a,b in group 1, c in group 2, all in arena; a uses battle_cry → a and b have battle_cry_fx, c has none */ }
[Test] public void DeadTarget_Invalid() { /* rat Dead enabled → InvalidTarget */ }
[Test] public void AttackSpeed200_HalvesBasicCooldown() { /* modifier AttackSpeed +100% → ReadyTick = Tick + 5 */ }
```

(Enemy units in tests: `sim.SpawnEnemy("rat", "arena", new int2(2, 1))` helper — calls `UnitFactory.CreateEnemy` (Task 8) and occupies the cell.)

- [ ] **Step 2: Run** `-Filter Pit.Tests.Combat` — FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — PASS.
- [ ] **Step 5: Commit** `feat(sim): skill execution with targeting, range and cooldowns`

---

### Task 13: Enemy spawning and enemy AI

**Files:**
- Create: `Sim/AI/EnemySpawnSystem.cs`, `EnemyDecisionSystem.cs`
- Consumes: `UnitFactory.CreateEnemy` (Task 8)
- Test: `Tests/EditMode/AI/EnemyTests.cs`

**Interfaces:**
- Produces:
  - `partial struct EnemySpawnSystem : ISystem` — `SimInputGroup`, `OrderFirst`; for each location and spawn point: if `AliveEnemy == Null` and `Tick >= RespawnTick` and the cell (or a free cell near it) is free → create the enemy, occupy, set `AliveEnemy`.
  - `partial struct EnemyDecisionSystem : ISystem` — `SimInputGroup` after `EnemySpawnSystem`; enemies not `Dead`, sorted by `PersistentId`: target = nearest living player unit in the same location within `AggroRange` of the enemy (ties → smaller `PersistentId`). With a target: first ready skill from `EnemyBlob.SkillIds` whose range covers the target, else the basic attack if in range → enable `ActionIntent`; otherwise → `MoveIntent { TargetCell = target cell, Range = basic attack range }`. No target and not at `HomeCell` → `MoveIntent` home (range 0). Readiness = `Tick >= ReadyTick` from `SkillCooldown`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void EnemySpawnsOnFirstTick() { /* field: after 1 tick one rat at (10,10) */ }
[Test] public void Rat_IgnoresHeroOutsideAggro() { /* hero at (1,1) in field, 50 ticks → rat still at (10,10) */ }
[Test] public void Rat_ChasesAndBitesHeroInAggro() { /* hero placed at (6,10) (manual, no orders) → within 60 ticks hero HP < 100 */ }
[Test] public void RatKing_UsesPoisonBite() { /* cellar, hero adjacent, run 200 ticks with fixed seed → hero had poison at some tick (assert via a flag captured each tick) */ }
[Test] public void Enemy_ReturnsHomeWhenTargetLeaves() { /* lure, recall hero group → rat walks back to (10,10) */ }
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
- Test: `Tests/EditMode/AI/CharacterAITests.cs`

**Interfaces:**
- Produces:
  - Requests: `ManualMoveRequest { Entity Character; int2 Cell; }`, `ManualAttackRequest { Entity Character; Entity Target; }`, `SetControlModeRequest { Entity Character; ControlMode Mode; }`.
  - `partial struct ManualCommandSystem : ISystem` — `SimCommandGroup`, last; `SetControlModeRequest` always applies; move/attack requests apply only if the character is in a location, in `Manual` mode and its group is `ObservedGroup.Group`, else `CommandRejectedEvent`.
  - `partial struct CharacterDecisionSystem : ISystem` — `SimInputGroup` after `EnemyDecisionSystem`; living player units sorted by `PersistentId`. Manual branch when `Control.Mode == Manual` and the group is observed, otherwise the auto branch (spec 5.3).
    - Auto: (1) looped skill-bar skills in slot order: `Self`/`Group` buff → if the user lacks that effect; `Ally` → a group member in range without that effect; `Enemy` → the current target if in range; first ready one → `ActionIntent`, stop. (2) No living enemy within `LootSafeRadius` and a ground item exists that `InventoryEditor.CanAcceptAny` accepts → `MoveIntent` to the nearest such item (range 0). (3) Else target = nearest living enemy in the location that has a path (`GridPathfinder`); in basic-attack range → `ActionIntent` basic attack; else `MoveIntent` range = basic attack range. Unreachable enemies are skipped. (4) Nothing → stand.
    - Manual: `Move` → `MoveIntent` to the cell, clear the order when reached; `Attack` → chase and basic-attack the target, clear when the target is dead; `None` → basic attack an enemy already in range, never move.
  - Ground item lookup is added in Task 15; until then step (2) is skipped behind a query that returns no items.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void AutoWarrior_KillsRat() { /* field, 600 ticks → at least one UnitDiedEvent with an enemy victim was seen */ }
[Test] public void GroupBuff_UsedWhenLooped() { /* arena with one rat far away; after 1–2 ticks hero has battle_cry_fx */ }
[Test] public void Manual_Observed_MoveCommandReachesCell() { /* manual + observed, ManualMoveRequest (1,6) → after 40 ticks at (1,6) */ }
[Test] public void Manual_NotObserved_BehavesAsAuto() { /* manual, ObservedGroup = Null → same StateHash as auto after 500 ticks (SimStateHasher from Task 19 may be pulled forward: implement the hasher here) */ }
[Test] public void ManualCommand_RejectedWhenNotObserved() { /* request → CommandRejectedEvent, no move */ }
[Test] public void Manual_NoOrders_AttacksInRangeWithoutMoving() { /* hero next to rat, manual observed → position unchanged after 30 ticks, rat damaged */ }
[Test] public void UnreachableEnemy_UnitIdlesWithoutException() { /* custom location with the spawn walled in → 300 ticks, no exception, hero position unchanged */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.AI` — FAIL.
- [ ] **Step 3: Implement** (move `SimStateHasher` into `Tests/EditMode/Support/` now: tick, gold, per character level/xp/inventory/cell/hp ordered by `PersistentId`, per location units and ground items).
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
  - `struct GroundItem : IComponentData { ContentId ItemId; int Count; uint DespawnTick; }` (entities also carry `LocationId`, `GridPosition`, `PersistentId`; they do not occupy cells).
  - `partial struct LootDropSystem : ISystem` — `SimRewardGroup` after `KillRewardSystem`; for each `UnitDiedEvent` whose victim is an enemy with a loot table: each entry rolls `SimRandom.RollPermille(ChancePermille)`, count = `Value.NextInt(Min, Max + 1)`, one ground item per dropped entry at the victim's cell, `DespawnTick = Tick + GroundItemDespawnTicks`.
  - `partial struct LootPickupSystem : ISystem` — `SimActionGroup`, last; each living character standing on a ground item's cell: `InventoryEditor.TryAdd`; remainder stays (same `DespawnTick`); count 0 → destroy.
  - `partial struct GroundItemDespawnSystem : ISystem` — `SimRewardGroup`, last; destroys ground items with `Tick >= DespawnTick`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void DeadRat_DropsTail() { /* kill a rat with a DamageRequest → a GroundItem rat_tail ×1 at its cell */ }
[Test] public void GroundItem_DespawnsAfter600() { /* drop at tick T → exists at T+599, gone at T+600 */ }
[Test] public void Pickup_AddsToInventory() { /* hero walks onto the tail → inventory CountOf(rat_tail) == 1, item gone */ }
[Test] public void FullInventory_StacksResource_LeavesEquipment_ThenDespawns()
{
    // inventory: rat_tail ×1 + 19 rusty_sword; drop rat_tail and rusty_sword on the hero's cell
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
- Create: `Sim/Progression/KillRewardSystem.cs`, `LevelUpSystem.cs`, `EnemyDeathSystem.cs`, `CharacterDeathSystem.cs`
- Modify: `LocationBootstrapSystem` also creates the `PlayerWallet` singleton
- Test: `Tests/EditMode/Progression/ProgressionTests.cs`

**Interfaces:**
- Produces:
  - `struct PlayerWallet : IComponentData { long Gold; }` (singleton)
  - `partial struct KillRewardSystem : ISystem` — `SimRewardGroup`, first; for each `UnitDiedEvent` with an enemy victim and a killer that is a character in a group: gold `SimRandom.Value.NextInt(GoldMin, GoldMax + 1)` to `PlayerWallet`; `XpReward` split evenly (integer) among living members of the killer's group in the same location, remainder to the member with the smallest `PersistentId`. The killer may already be dead (DoT); then the split goes to the remaining living members; if none, no XP.
  - `partial struct EnemyDeathSystem : ISystem` — after `LootDropSystem`; for each dead enemy: spawn point `AliveEnemy = Null`, `RespawnTick = Tick + RespawnTicks`; destroy the enemy entity.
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
[Test] public void CharacterDeath_ReturnsToPoolKeepingProgress() { /* set level 2, xp 30, item in inventory; kill → no GridPosition, GroupMember Null, level/xp/inventory kept */ }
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
- Create: `Authoring/ContentAssetConverter.cs`, `ContentCatalogAuthoring.cs`, `SimConfigAuthoring.cs`
- Test: `Tests/EditMode/Authoring/ContentAssetConverterTests.cs`

**Interfaces:**
- Consumes: `ContentDefinitions`, `ContentBlobBuilder`, all config/rules singletons.
- Produces:
  - Each asset mirrors its definition; references are asset references (e.g. `SkillAsset.Effect : EffectAsset`), so typos are impossible in the editor. `LocationAsset` has `Size`, `BlockedCells`, `SpawnPoints`, `EntryCell`, `IsHub` (the Tilemap import arrives in Plan 03 and fills these fields).
  - `sealed class ContentAssetConverter { ContentDefinitions Convert(IReadOnlyList<ScriptableObject> assets); }` — key = `asset.name`; references become keys.
  - `sealed class ContentCatalogAuthoring : MonoBehaviour { List<ScriptableObject> Assets; }` + nested `Baker` — `DependsOn` every asset, converts, builds the blob, `AddBlobAsset`, adds `ContentDatabase` to `GetEntity(TransformUsageFlags.None)`.
  - `sealed class SimConfigAuthoring : MonoBehaviour` with serialized fields for every `SimConfig`/rules value (defaults = Global Constraints) and `uint RandomSeed`; Baker adds `SimConfig`, `StatRules`, `CombatRules`, `EffectRules`, `LevelingRules`, `SimClock`, `PersistentIdAllocator { NextValue = 1 }`, `SimRandom` to one entity.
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
- Create: `App/ISimCommandSender.cs`, `SimCommandSender.cs`, `PitLifetimeScope.cs`, `SimTimestepSystem.cs`
- Modify: `Main.unity` — add a `PitLifetimeScope` GameObject
- Test: `Tests/EditMode/App/CompositionTests.cs`

**Interfaces:**
- Consumes: request types from Tasks 8 and 14.
- Produces:
  - `interface ISimCommandSender { void Hire(FixedString64Bytes name, ContentId classId); void CreateGroup(IReadOnlyList<Entity> characters); void DisbandGroup(Entity group); void SendGroup(Entity group, ContentId locationId); void RecallGroup(Entity group); void ObserveGroup(Entity group); void OrderMove(Entity character, int2 cell); void OrderAttack(Entity character, Entity target); void SetControlMode(Entity character, ControlMode mode); }`
  - `sealed class SimCommandSender : ISimCommandSender { SimCommandSender(World world); }` — each method creates the matching request entity through `world.EntityManager`. UI (Plan 04) depends only on the interface.
  - `sealed class PitLifetimeScope : LifetimeScope` — `Configure`: `builder.RegisterInstance(World.DefaultGameObjectInjectionWorld)`; `builder.Register<ISimCommandSender, SimCommandSender>(Lifetime.Singleton)`. Later plans add their registrations here.
  - `partial class SimTimestepSystem : SystemBase` — `InitializationSystemGroup`; `RequireForUpdate<SimConfig>`; once: `FixedStepSimulationSystemGroup.Timestep = 1f / SimConfig.TicksPerSecond`, then `Enabled = false`.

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
[Test] public void FourLocationsThirtyUnits_TickUnder5ms() { /* content with 4 locations × 26 enemies + 4 heroes; warm up 100 ticks; measure 600 ticks; average < 5 ms per tick in the editor */ }
```

(Total XP = Σ `CalculateXpToNextLevel` over passed levels + current `Xp`. The performance test adds its own locations to `TestContent().Create()`.)

- [ ] **Step 2: Run** the full suite `tools/run-editmode-tests.ps1` — all PASS. A failure is fixed in the task that owns the code, never by weakening the test.
- [ ] **Step 3: Update docs** — `docs/architecture/dots-guidelines.md`: anything this plan decided that the guidelines don't say yet (exact Entities API names that differed, the world-building call in `SimTestWorld`).
- [ ] **Step 4: Commit** `test(sim): multi-group integration, determinism and performance`

---

## Roadmap (written after this plan is done)

- **Plan 02 — items and economy:** equipment slots (~8, visible and stat-only), item instance entities with upgrades (`Enhancement`, later `Socket`), enhancement, moving items between slots and containers (inventory, shared stash, equipment) via `ItemCommandSystem`, shop, buff consumables on the skill bar, hiring cost, quests (one-time and repeatable kill quests), saving and loading (DTO by `PersistentId` → JSON).
- **Plan 03 — presentation:** Tilemap → `LocationAsset` import, view pool of layered sprites (4 directions, 2 mirrored) synced from the watched location with interpolation, Cinemachine camera on the selected character, Input System → `ISimCommandSender`, group panel, placeholder sprites; first-version content (2 classes, 2 locations of different difficulty, a strong enemy with a debuff).
- **Plan 04 — UI and hub:** window architecture (from Cradle) with VContainer, hub as an isometric location with clickable buildings, stash/shop/quest board/tavern with a simple character editor, skill bar with RMB looping and the autobattle toggle, drag & drop inventory and right-click equip.
