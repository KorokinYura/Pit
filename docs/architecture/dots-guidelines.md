# Pit: coding and architecture guidelines on Unity DOTS (ECS)

A document for AI and people writing Pit code. Project foundation: Unity DOTS (Entities, Burst, Collections, Mathematics, Transforms, Physics). Source of ideas: the [Cradle](https://github.com/MaximKorokin/Cradle) project (a top-down 2D RPG on classic Unity + VContainer). Anything Cradle wrote by hand that DOTS provides out of the box is taken from DOTS in Pit.

The main rule: **before writing infrastructure, check whether DOTS already has it.** Only what DOTS lacks may be hand-written (list in "What we write ourselves" below).

Game design: `docs/design/` (the rules, kept up to date in the same PR as any rule change). This document covers only *how* to write code. Area docs (`presentation.md`, `maps.md`, `art-pipeline.md`, `balance-report.md`) hold the how-it-works detail; a rule they repeat is changed in the guidelines first and there in the same diff.

## How to read

Every code task reads `CLAUDE.md` and this core. The rules of one topic live in one file under `guidelines/`; read the ones your work touches (a task's `**Read:**` line names them, as a minimum). Rows add up: take every row the work matches, and the first row too whenever the work adds or changes a system:

| The work | Also read |
|---|---|
| A new rules system, or a system order change | [systems](guidelines/systems.md), [tick](guidelines/tick.md), [requests](guidelines/requests.md), [testing](guidelines/testing.md) (+ [structure](guidelines/structure.md) for a new folder or assembly) |
| Items, economy, the shop, crafting | [items](guidelines/items.md), [requests](guidelines/requests.md), [systems](guidelines/systems.md), [locations-and-groups](guidelines/locations-and-groups.md), [tick](guidelines/tick.md), [testing](guidelines/testing.md) |
| Groups, death, Rejoin, the hub | [locations-and-groups](guidelines/locations-and-groups.md), [tick](guidelines/tick.md), [systems](guidelines/systems.md), [requests](guidelines/requests.md), [saving](guidelines/saving.md), [testing](guidelines/testing.md) |
| Content fields and bake checks | [content](guidelines/content.md), [testing](guidelines/testing.md) |
| Movement, AI, physics queries | [movement](guidelines/movement.md), [systems](guidelines/systems.md), [tick](guidelines/tick.md), [locations-and-groups](guidelines/locations-and-groups.md), [requests](guidelines/requests.md) (orders that wait), [testing](guidelines/testing.md), [performance-tests](guidelines/performance-tests.md) |
| A save field | [saving](guidelines/saving.md), [structure](guidelines/structure.md) (the `Pit.Save` assembly), [items](guidelines/items.md) (the equipment layout), [locations-and-groups](guidelines/locations-and-groups.md) (fallen on load), [testing](guidelines/testing.md) (the state hasher) |
| Presentation: views, camera, looks | [presentation-rules](guidelines/presentation-rules.md), [views-and-maps](guidelines/views-and-maps.md), [testing](guidelines/testing.md), + the file for the part touched, from [presentation.md](presentation.md)'s index |
| A UI window, the bars, the group panel | [presentation-rules](guidelines/presentation-rules.md), [requests](guidelines/requests.md), [items](guidelines/items.md) (windows that move or name items), [content](guidelines/content.md) (presentation's content reads), [structure](guidelines/structure.md), [testing](guidelines/testing.md), + [presentation-ui-framework.md](presentation-ui-framework.md) and the window's own file ([character windows](presentation-character-windows.md), [village windows](presentation-village-windows.md)) |
| Maps, tiles, map art | [views-and-maps](guidelines/views-and-maps.md), [content](guidelines/content.md), [testing](guidelines/testing.md), + [maps.md](maps.md) |
| Drawing, changing or importing a sprite | [art-pipeline.md](art-pipeline.md), [structure](guidelines/structure.md), + the row for where it appears: maps, presentation or a UI window |
| The Debug window, Quick start | [presentation-rules](guidelines/presentation-rules.md), [requests](guidelines/requests.md) (the command hold), [structure](guidelines/structure.md), [testing](guidelines/testing.md) |
| A stress or frame-time test | [performance-tests](guidelines/performance-tests.md), [testing](guidelines/testing.md), + [measurements.md](measurements.md) |
| A new file, folder or assembly | [structure](guidelines/structure.md) |
| A change under `tools/analyzers/`, an Entities update | [analyzers](guidelines/analyzers.md), [structure](guidelines/structure.md) |
| A review | the files of the work it reviews, by the rows above |

An old section number (in older plans and code comments) is looked up in [old-section-numbers.md](guidelines/old-section-numbers.md).

---

## What we write ourselves (DOTS doesn't have it)

Only this, and only as Burst systems/jobs:

1. **Navigation grid**: a coarse walkability grid per location (one cell per tile, `BlobAsset` built from the location's painted map prefab), position ↔ cell conversion. Movement itself is free; the grid only feeds pathfinding.
2. **A\* pathfinding** on that grid plus path smoothing (string pulling checked with physics sphere casts): Burst code. AI Navigation's NavMesh doesn't work with ECS, so we write our own.
3. **Steering**: a system that sets each unit's `PhysicsVelocity` toward the next waypoint. Unity Physics does the rest (integration, collisions with walls and other units).
4. **Autobattle AI**: an action-selection system that writes intents.
5. **Game rules**: damage, stats, effects, loot, experience, quests, economy, items.
6. **Saving** (DOTS has no versioned format).
7. **2D rendering** of layered sprites: Entities Graphics doesn't support `SpriteRenderer`, so the view is a pool of GameObjects ([presentation-rules.md](guidelines/presentation-rules.md)).
8. **UI**.

Everything else (lifecycle, update order, queries, storage, structural changes, multithreading, spatial queries, transforms, time, random, containers) comes from DOTS.

---

## Simulation (ECS)

### Components

- `IComponentData` = `struct`, data only, no methods with logic (pure helper properties like `IsFull` are fine). Exception: **rules singletons** (`CombatRules`, `StatRules`, `EffectRules`, `LevelingRules`) hold balance values and expose pure calculation methods (`CalculateDamage`). This replaces `static` formula classes: the values are injected through the World and tests can swap them.
- Only blittable/unmanaged fields: `int`, `float`, `float2`, `Entity`, `FixedString64Bytes`, `BlobAssetReference<T>`. No `string`, `class`, `List`.
- One component = one idea. `Health { Current }` (max HP is a stat, `StatType.MaxHp`), not a 20-field "creature module". Split when fields are read by different systems.
- Frequently toggled state flags: `IEnableableComponent` (`Dead`, `Fallen`, `StatsDirty`). Adding/removing a component (a structural change) only for rare transitions.
- Lists on an entity: `DynamicBuffer<T>` (inventory, stat modifiers, active effects, skill bar). Buffers that can grow large or vary a lot (inventories, the stash, equipment, quest and buyback lists) use `[InternalBufferCapacity(0)]`, so the chunk keeps only a header. Without the attribute a buffer takes 128 bytes of the chunk on every unit; one that is short on enemies gets a smaller number (`SkillCooldown`: 4 entries, 32 bytes; `StatModifier`: 3, since few enemies carry more; whoever has more keeps them on the heap).
- **The chunk budget: an enemy's chunk holds at least 16 (Plan 06 M7), with one exception, below.** A chunk is 16 KB whatever is in it, so every byte on a unit leaves room for fewer of them, and the queries over all units (movement, AI, effects) load more chunks for the same crowd; chunks are split by location besides. A new stat costs an enemy 8 bytes (base and final). `TauntTests.Enemy_ChunkHoldsSixteen` holds the budget: when it fails, make components smaller or move a buffer out of the chunk, don't lower the number.
- **The exception:** a kind with `CanCharge` pays for its `Charge` and may hold fewer (`TauntTests.ChargingEnemy_ChunkHoldsFifteen`).
- Reference to another entity: an `Entity` field. Check `SystemAPI.Exists(e)` / `HasComponent` before use.
- Stable id for saves and UI: `PersistentId { ulong Value }`. `Entity` itself is not stable across sessions.
- Content data is not copied into every entity: a component holds a `BlobAssetReference<…>` or a definition index/hash.
- No aspects (`IAspect`): they are deprecated.

### Systems

- Default: `public partial struct XxxSystem : ISystem` with `[BurstCompile]` on `OnUpdate`. `SystemBase` (managed) only for engine hooks, such as `App/SimTimestepSystem.cs`; presentation, UI and saving are plain classes ([presentation-rules.md](guidelines/presentation-rules.md), [saving.md](guidelines/saving.md)).
- No `Entities.ForEach` (deprecated). Loops: `foreach (var (a, b) in SystemAPI.Query<RefRW<A>, RefRO<B>>())` for simple cases, `IJobEntity` + `ScheduleParallel()` for bulk work.
- In `OnCreate`: `state.RequireForUpdate<…>()` for everything the system is meaningless without (singletons, content). A system that handles several request types requires one `WithAny<A, B>()` query: `RequireAnyForUpdate` takes a managed array, which Burst rejects.
- A system does one thing. Name by meaning, verb-first: `ApplyDamageSystem`, `TickStatusEffectsSystem`, `RecalculateStatsSystem`.
- Structural changes (create/destroy entity, add/remove component) only through an `EntityCommandBuffer`. Main-thread systems: a local `new EntityCommandBuffer(Allocator.Temp)` played back with `Playback(state.EntityManager)` at the end of `OnUpdate`, so the next system in the same tick sees the result. Jobs: an ECB system singleton, `ParallelWriter` with `[ChunkIndexInQuery]` as the sortKey.
- Systems that move units, pick targets or resolve per-location conflicts run on the main thread with Burst, per location, units sorted by `PersistentId` (determinism). Independent per-entity work (stat recalculation, timers) uses `IJobEntity` + `ScheduleParallel`. Exception: per-entity work that creates request entities consumed later in the same tick (effect ticks creating `DamageRequest`s) is a main-thread Burst `foreach` with a Temp ECB, since a job's ECB system would delay the requests by a tick.
- A `FixedString` built from a literal in Burst code is assigned (`FixedString128Bytes reason = "…";`, or passed where one is expected), never made with `new FixedString128Bytes("…")`: the constructor reads `string.Length`, Burst refuses it (BC1016, only in the log), and the simulation runs much slower without failing a rule test (Plan 05 Task 14b: the big field's worst tick went from about 8 to 45 ms). A `const string` is a literal too: words said by several systems and the UI live once in a holder of constants (`ShopRefusals`) and are assigned the same way.
- Gameplay math is integer only; randomness only through the `SimRandom` singleton (one cosmetic exception, a hire's look: [tick.md](guidelines/tick.md)).
- No static mutable state. Global state = a singleton component.

### Order and tick

- All gameplay logic lives in `FixedStepSimulationSystemGroup` with a step from config (`1 / SimConfig.TicksPerSecond`).
- Our own subgroups inside it; order is set by attributes, not registration:

```
FixedStepSimulationSystemGroup
  SimCommandGroup    one [UpdateAfter] chain: state bootstrap (first) → clock → location bootstrap → player state bootstrap → complete training (a test tool) →
                     hire → start game → create group →
                     move member → reorder group → disband → send → recall → use passage → rejoin → heal group → revive → dismiss → observe → give item →
                     give gold → give experience → kill enemies (completing the training, the heal, the gives and the kill are the debug panel's
                     test tools; editor and development builds only) → manual commands (modes, then uses by hand, the slots' before the bag's,
                     then orders) → item moves → locks → unload → skill bar → skill bar swap → sell →
                     buy → enhance → instance attach → dismantle → learn recipe → craft → heal and mana thresholds → search distance →
                     auto-attack and auto-loot → group tactics → group name → skill learning → skill raise → toggle switch → buyback →
                     take quest → abandon → turn in → set appearance (last: a look changes no rule). Rejoin runs before
                     every other hub command, so a rejoining character arrives on up-to-date stats.
  SimInputGroup      freezing and thawing of locations (first) → enemy spawn → called enemies → enemy decisions →
                     rejoin arrivals → character decisions (intents from AI and manual orders)
  SimActionGroup     movement (velocities, first) → counters after a parry (order the blow) → skill execution
                     (starts swings and charges) → charges (end, start their blow) → skill impact (lands due swings,
                     launches shots) → effect launches (the shots an effect sends by itself) → projectile flight →
                     effect ticks → regeneration, with toggle upkeep between skill impact and effect ticks; loot pickup last
  PhysicsSystemGroup Unity Physics step
  SimResolveGroup    apply effects (first) → permanent stats (equipment, passives) and pushes → stat recalculation →
                     mana restores → damage (heals first) → calls for help → death → health of enemies led out → finding passages
  SimRewardGroup     kill rewards (first) → loot drops → enemy death → character death → boss runs → level-ups → reentering a location;
                     quest progress and recording the enemies met and killed after rewards, before enemy death; at the end
                     recording the items found, then despawn
PresentationSystemGroup
  none of ours: presentation runs in PresentationLoop at PreLateUpdate ([presentation-rules.md](guidelines/presentation-rules.md))
```

- Time: the tick counter is the `SimClock { uint Tick }` singleton; timers store "ready at tick N".
- Request entities are destroyed by the system that consumes them. Event entities carry the `SimEvent` tag and are destroyed by `SimClockSystem` at the start of the next tick, so presentation can read them between ticks.

### Several locations at once

- One `World`. Every location entity carries `LocationId` (`ISharedComponentData`), so chunks are split by location automatically.
- `LocationId.Index` is an index into the `LocationRegistry` singleton's `LocationEntry` buffer, which maps it to the location entity (origin, nav grid, spawn slots).
- Location `i` has its origin at `(i * SimConfig.LocationSpacing, 0)`, so one `PhysicsWorld` serves all locations and spatial queries never reach a neighbor. Content positions are local; world = origin + local.
- Rules systems run over all locations at once. A location filter (`WithSharedComponentFilter`) is needed only for presentation and for logic that concerns one location.

### How to replace events

| Need | How |
|---|---|
| "Do X" (command, damage, apply effect) | A request entity with an `XxxRequest` component. A handler system reads all requests, applies them and destroys them via ECB in the same group. |
| "A fact happened that UI or later rules need" (a unit died, a hit or heal landed, an item crafted or enhanced) | An event entity with an `XxxEvent` component (`UnitDiedEvent`, `HitEvent`, `HealEvent`, `ManaEvent`) and the `SimEvent` tag, created through the system's command buffer. Systems ordered after the creator read it; `SimClockSystem` destroys it at the start of the next tick, so presentation can read it between ticks. |
| "A value changed" | `WithChangeFilter<T>()` or an enableable `XxxDirty`. |
| ECS → presentation, debug tools | They read the world directly on the main thread after the simulation step, with queries built from `ComponentType.ReadOnly` only (reading never bumps the change versions simulation change filters look at); that read is the snapshot. They never write components or create entities themselves; their actions go through the command senders ([presentation-rules.md](guidelines/presentation-rules.md)). |
| ECS → UI | A reader collects a snapshot from the world (read-only queries) and puts it into `ObservableData`; the views draw it and never reach into ECS ([presentation-rules.md](guidelines/presentation-rules.md)). |
| "The request was invalid" | The handling system changes nothing and records a `CommandRejectedEvent { Reason }` (an event entity, through `CommandRejections`), so the UI can tell the player why. |

More rows (an order that waits, a kept answer, UI → ECS): [requests.md](guidelines/requests.md).

Cradle's subscriber priorities (`priority`, `int.MaxValue`) are replaced by explicit system order.

---

## Code quality and style

### Quality requirements (Yura, 2026-12-01)

- **Final code.** Write code meant to stay; later work extends it, it doesn't rewrite it. Plans are split into small tasks so code is written in small pieces.
- **Composition:** `AppLifetimeScope` (VContainer's root scope) holds what outlives the scenes; `PitLifetimeScope` (Main) and `MenuLifetimeScope` are its children. Only `PitLifetimeScope` and `SceneSwap`, which gives every game a new world, touch `World.DefaultGameObjectInjectionWorld`; registrations live in VContainer `IInstaller`s (`SimInstaller`) so tests build the same container. Each feature area gets its own small command interface instead of growing `ISimCommandSender`; feature senders depend on the shared `SimRequestWriter` (one request entity per call; `IDevCommandSender`, the debug panel's test tools, is one more, compiled only in the editor and development builds and called only by `Pit.DevTools`), and `ISimCommandSender` stays frozen; the exceptions are `RejoinGroup`, next to `SendGroup` and `RecallGroup` (Yura's rule, 2026-12-05), and `UseSkillBarSlot`, `UseBagItem`, `OrderFollow`, `OrderApproach` and `OrderStop`, orders next to `OrderMove` and `OrderAttack`. Group commands since go into `IGroupCommandSender` (reorder, move member, rename; Plan 05 Task 7); `CreateGroup` only changed its signature then (the mode and the name), which is not a new command.
- **Dependency injection is required.** Managed classes get dependencies through constructor injection registered in VContainer (the lifetime scopes) and depend on interfaces (`ISimCommandSender`), never on concrete singletons or service locators. ECS systems get dependencies from the World: singleton components, blobs, `ComponentLookup`/`BufferLookup`. Nothing reaches for global state.
- **`static` only when strictly necessary:** framework requirements (Unity entry points, `[BurstCompile]` static methods when Burst demands them), compile-time constants (`const`). No static classes for logic, no static mutable state, no extension-method grab bags. Formulas live on rules singletons ([Components](#components)).
- **Naming: short and informative, not bulky.** Methods are verb phrases that say what they do (`CalculateDamage`, `TryAdd`, `FindPath`). Parameters and locals name their role (`Location currentLocation`, `float2 targetPosition`, `Entity killer`). No vague words (`Manager`, `Helper`, `Util`, `Data`, `Info`, `Handle`; the one exception is `ObservableData<T>`, a name these rules use themselves), no type names repeated in variable names, no abbreviations except `id`.
- **SOLID where possible:** a system or class has one reason to change; new content is new data, new mechanics are new components and systems (existing ones stay closed); interfaces are small and specific; high-level code depends on abstractions.

### Style (from Cradle)

- **English only** in code, comments, identifiers, logs, commit messages and documents.
- C# with nullable reference types in managed assemblies, switched on per assembly by a `csc.rsp` with `-nullable:enable` next to the asmdef; `Pit.Sim` doesn't need it (structs). A nullable warning is fixed at its cause, never switched off; the compiler doesn't learn from an `Assert.That`, so after one that proves a value is there, a test writes `!` at the first member access (`view!.Look`), which covers the later ones; a value that is only passed on gets its `!` where it is assigned, since `Take(value!)` teaches the compiler nothing.
- `PascalCase` for types, methods, properties, public component fields. `_camelCase` for private class fields. `camelCase` for locals and parameters.
- Classes are `sealed` by default. Event data and contexts are `readonly struct`.
- Serialized authoring/ScriptableObject fields: `[field: SerializeField] public T Name { get; private set; }` or public fields in Authoring.
- Enum values in steps of 10 (`None = 0, Action = 10, Item = 30`) to allow insertions; bit flags via `[Flags]` and `1 << n`.
- Early return instead of nested `if`. The `TryGet…(out …)` pattern.
- One main type per file, file name = type name. Exceptions: small related components, requests and events of a feature share one file (`CombatComponents.cs`, `ShopRequests.cs`, `ItemEvents.cs`); an authoring keeps its nested `Baker` (`SimConfigAuthoring.cs`).
- No LINQ and no allocations in simulation systems (Cradle calls `ToArray()` in ticks; we must not).
- Logging: `Debug.Log*` in managed code; in Burst only `Debug.Log` with string literals/`FixedString`.
- Comments explain "why", not "what".
- Magic numbers go to config (a singleton component from authoring), not code.
- Content-driven simulation entities (enemies, ground items, hired characters, groups) are created in code from blob data through small factories (`UnitFactory`, `CharacterFactory`, `GroupFactory`); a factory is shared by every path that creates the entity (hiring and the save loader both use `CharacterFactory`: `CreateNew` for a hire, dressed in its class's starting gear, `Create` with empty equipment for the loader, which restores the saved equipment); bakers are for authored scene objects (config, content catalog).

---

## Checklist: add a mechanic

- [ ] Data: components (`Sim/<Feature>/…Components.cs`), buffers and enableable tags if needed.
- [ ] Content: ScriptableObject definition in `Authoring`, fields in the `ContentDatabase` blob, baking.
- [ ] Creation: a code factory (`UnitFactory`, `CharacterFactory`) from blob data, shared by every path that creates the entity ([Style](#style-from-cradle)); a `Baker` only for an authored scene object.
- [ ] Systems: `ISystem` + `[BurstCompile]`, the right subgroup and `[UpdateBefore/After]`, `RequireForUpdate`.
- [ ] Interaction with other mechanics only through components, requests and event buffers ([How to replace events](#how-to-replace-events)).
- [ ] Saving: fields in the `Pit.Save` records, `SaveWriter` and the load's restorer ([saving.md](guidelines/saving.md)) if the state must survive a restart.
- [ ] Presentation/UI: a presentation class called from `PresentationLoop` (read-only queries) and a view if the player sees the mechanic.
- [ ] EditMode tests for every rules system.
- [ ] Update the guidelines file that holds the rule (the core or a topic file) if a new pattern or an exception appeared.

## Review red flags

- A `class` with logic holding entity state (a Cradle-style module).
- A custom event bus, `Action`/`event` in the simulation, subscriptions.
- A custom runner, `Update()` in a MonoBehaviour for game logic.
- `GetComponent`, `GameObject`, `Transform` inside `Pit.Sim`.
- Structural changes inside a query loop without an ECB.
- `List`, `Dictionary`, `string`, LINQ in components or Burst systems.
- A hand-written timer/random/vectors/entity pool instead of DOTS.
- `Resources.Load`, MonoBehaviour singletons.
- A `static` class or member that isn't strictly necessary; a concrete dependency where an injected one belongs.
- Vague or bulky names (`DoStuff`, `HandleData`, `characterListManagerHelper`).
- Non-English text in code or documents.
