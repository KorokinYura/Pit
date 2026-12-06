# Pit: coding and architecture guidelines on Unity DOTS (ECS)

A document for AI and people writing Pit code. Project foundation: Unity DOTS (Entities, Burst, Collections, Mathematics, Transforms, Physics). Source of ideas: the [Cradle](https://github.com/MaximKorokin/Cradle) project (a top-down 2D RPG on classic Unity + VContainer). Anything Cradle wrote by hand that DOTS provides out of the box is taken from DOTS in Pit.

The main rule: **before writing infrastructure, check whether DOTS already has it.** Only what DOTS lacks may be hand-written (list in section 3).

Game design: `docs/design/` (the rules, kept up to date in the same PR as any rule change). This document covers only *how* to write code.

---

## 1. What we take from Cradle and what we don't

Cradle is useful as a domain example (stats, items with traits, status effects, item commands, UI windows) and as a code style reference. Its infrastructure (custom entities, modules, systems, runner, event bus, queries, factories) is **not ported** to Pit: ECS replaces it.

### 1.1 Replacement table

| In Cradle (hand-written) | In Pit (DOTS) |
|---|---|
| `Entity` (class with a dictionary of modules), `EntityRepository` | `Entity` + `EntityManager` / `World`. No separate repository. |
| `IEntityModule`, `EntityModuleBase`, `HealthModule` etc. | `IComponentData` (unmanaged struct), `IBufferElementData`, tag components. A component holds data, no logic. |
| `RestrictionState` (Dead, Disabled, Stunned as flags in a module) | `IEnableableComponent` tags: `Dead`, `Stunned`, `Feared`… Toggled without structural changes. |
| `EntityDefinition` (ScriptableObject with `[SerializeReference]` modules) + `EntityFactory` + `I…ModuleFactory` | A blob entry (`ContentDatabase`) + a code factory (`UnitFactory`, `CharacterFactory`) that creates the entity from it; no entity prefabs. Bakers only for authored scene objects (`ContentCatalogAuthoring`, `SimConfigAuthoring`). |
| `DefinitionCatalogBase` (`Resources.LoadAll`), definition catalogs | ScriptableObjects stay as authoring only. At runtime content lives in a `BlobAsset` (`BlobAssetReference<ItemDatabase>`) on a singleton entity, accessed via `SystemAPI.GetSingleton`. |
| `SystemBase`/`EntitySystemBase`, `SystemRunner`, `ITickSystem`/`IFixedTickSystem`/`ILateTickSystem`, `DispatcherService` | `ISystem` (Burst) or `SystemBase` (managed), system groups, `[UpdateInGroup]`, `[UpdateBefore/After]`. Fixed tick: `FixedStepSimulationSystemGroup`. |
| `EntityQuery` with `Type[]` and lambda predicates | `SystemAPI.Query<…>().WithAll/WithNone/WithDisabled/WithChangeFilter`, `EntityQueryBuilder`. Other conditions are checked inside the loop or job. |
| `IterateMatchingEntities` + `foreach` | `IJobEntity` (`ScheduleParallel`) or `foreach (… in SystemAPI.Query<…>())`. |
| `EventBusCore`, `GlobalEventBus`, `entity.Publish/Subscribe`, subscriber priorities | No callback events. Instead: request entities, `DynamicBuffer` of events on the target, enableable flags, change filters. Order comes from system order, not subscription priority (section 4.5). |
| `TrackEntityAdded`, `TrackEntityCreatedEvent`, `MarkCreated` | Initialization: query `WithNone<Initialized>` → a system adds components and `Initialized`. Cleanup: `ICleanupComponentData`. |
| `SpatialModule` (position, facing) | `LocalTransform` (Unity Transforms) on the ground plane (z = 0) + `BodyRadius`; facing comes later with presentation. |
| `KinematicsModule`, `MoveControl2D`, `Rigidbody2D` | Unity Physics dynamic bodies (sphere collider, no gravity, no rotation); our movement system only sets `PhysicsVelocity` along the path (section 4.8). |
| `EntitySensor`, `UnityWorldQuery` (`Physics2D.Overlap…`), `Collision2DTriggerDetector`, `Trigger2D` | Unity Physics queries: `CollisionWorld.OverlapAabb` / `CheckSphere` / `SphereCast` with `CollisionFilter` layers (walls, players, enemies), wrapped in a small `UnitSensor` (section 4.8). |
| `CooldownCounter`, `TimeCounter`, `CoroutinesHandler`, coroutines | Timer fields in components decremented by a system using `SystemAPI.Time.DeltaTime`, or "ready at tick N" (`uint ReadyTick`). No coroutines in the simulation. |
| `MonoBehaviourDispatcher`, `MonoBehaviourSingleton`, `GameBootstrap` | Systems and singleton components. Bootstrap: subscene + an init system. |
| `MyMath`, `Mathf`, `Vector2/3` | `Unity.Mathematics` (`float2`, `int2`, `math.*`). |
| `System.Random`, `UnityEngine.Random` | `Unity.Mathematics.Random` (seed in a component or singleton). |
| `List<T>`, `Dictionary<K,V>` in state | `DynamicBuffer<T>`, `NativeList`, `NativeHashMap`, `FixedList…`, `FixedString…`. |
| `PoolService` for game objects | No pool needed for entities (chunks). A pool stays only for GameObject views and UI (section 5). |
| `GameSaveRepository`, `PersistenceModule`, codecs | Our own saving (DOTS has no versioned save format), managed code in `Pit.Save`; mechanics in section 4.9. Don't use `SerializeUtility` for saves. |
| `StatsController` with `StatChanged` events | `DynamicBuffer<StatModifier>` + a final-stats component; recalculated by a system via change filter or an enableable `StatsDirty` tag. |
| `IInteractionStep` (Sequence/Parallel/Wait as objects) | A skill is data in a blob (list of effects, timings). Execution state: an `ActionState` component (phase, timer). Effects: request entities `DamageRequest`, `ApplyEffectRequest`. No polymorphic objects in the simulation. |
| `IControlProvider` (Player/AI/Stun/Fear), `IntentModule` | The idea stays: player input and AI write the same `MoveIntent` / `ActionIntent` component, other systems read only the intent. Stun/fear: enableable tags checked by intent systems. |
| `ItemCommandHandler` + `IItemCommand` | A command is a request entity: moves (`MoveItemRequest`) are handled by `ItemCommandSystem`, every other item action by its own system (section 4.7). An invalid request changes nothing and becomes a `CommandRejectedEvent` (section 4.5). UI creates requests through the command senders. |
| `VContainer` (DI) | DI stays (section 7.1). Managed code: VContainer constructor injection. ECS systems: dependencies are injected by the World as singleton components, blobs and lookups. |

### 1.2 What we take from Cradle nearly as is

- **UI windows** (`Documentation/WindowArchitecture.md` in Cradle): WindowManager → window controller → view controller → data aggregator → view, `[Window(WindowId…)]`, the "add a window" checklist. DOTS has no UI, so this layer stays managed (uGUI or UI Toolkit) and may use VContainer.
- **`ObservableData<T>`** as the bridge between an ECS snapshot and a view.
- **Item traits** as an idea (Equippable, Usable, StatModifiers, Enchantable, Price, Restriction…), but in Pit they are data in the item blob + components on the instance entity.
- **Code style** (section 7).
- **Feature doc format**: "Flow → Types and dependencies → Add-a-X checklist" (like `WindowArchitecture.md`).

---

## 2. Project structure

```
Assets/_Pit/
  Scripts/
    Sim/            Pit.Sim.asmdef           simulation components + systems (ISystem, Burst)
      Core/         clock, config, group order, SimEvent, PersistentId, SimRandom
      Content/      content blob and the bake-time blob builder
      Locations/    LocationId, registry, bootstrap      Navigation/  nav grid, A*      Movement/  path state, steering
      Physics/      colliders, unit sensor               Units/ Roster/  units, intents, characters, groups
      Stats/ Skills/ Effects/ Combat/ AI/ Progression/ Items/ Economy/ Crafting/ Loot/ Quests/
    Authoring/      Pit.Authoring.asmdef     MonoBehaviour authorings, bakers, ScriptableObject content definitions
    Presentation/   Pit.Presentation.asmdef  presentation classes driven by PresentationLoop: Map/, Units/, Loot/ (views), Follow/ (camera, selection), Input/
    UI/             Pit.UI.asmdef            Plan 05, not created yet: windows, controllers, data aggregators (VContainer)
    Save/           Pit.Save.asmdef          save records, writer, loader, JSON (Newtonsoft), file store
    Commands/       Pit.Commands.asmdef      command senders (UI -> ECS request entities), SimRequestWriter
    App/            Pit.App.asmdef           composition root (VContainer), save session, save location
    DevTools/       Pit.DevTools.asmdef      debug panel (UI Toolkit, built in code), Quick start; editor and development builds only
  Tests/
    EditMode/       Pit.Tests.EditMode.asmdef system tests on a test World
    PlayMode/       Pit.Tests.PlayMode.asmdef the slice smoke test on the real scenes
  Content/          ScriptableObject definitions (items, skills, effects, enemies, loot, quests)
  Art/Placeholders/ generated placeholder sprites and tiles
  Presentation/     PresentationConfig.asset (every look-and-feel value); DevToolsConfig.asset, DebugPanel.uss, PanelSettings.asset + DevToolsTheme.tss (the debug panel)
  Scenes/
    Main.unity      isometric Grid with Floor/Walls tilemaps, view root, camera target, main camera with a CinemachineBrain,
                    follow camera (CinemachineCamera), EventSystem (InputSystemUIInputModule), PresentationScene, PitLifetimeScope
                    + SubScenes/Simulation.unity (content catalog and simulation config); painted location maps come with Plan 04
    DevTools.unity  DevToolsLifetimeScope (child of PitLifetimeScope) and the debug panel's UIDocument; loaded additively by DevToolsBootstrap
```

Assembly dependency rules:
- `Pit.Sim` references only DOTS packages (`Unity.Entities`, `Unity.Burst`, `Unity.Collections`, `Unity.Mathematics`, `Unity.Transforms`, `Unity.Physics`). No `MonoBehaviour`, `GameObject`, UI, VContainer.
- `Pit.Authoring` → `Pit.Sim`, DOTS packages (+ `Unity.Entities.Hybrid`, `Unity.Physics`). Authoring and baking only.
- `Pit.Presentation`, `Pit.UI` (Plan 05), `Pit.Save` → `Pit.Sim`. The simulation does not know about them. `Pit.Presentation` also references `Pit.Commands`, DOTS packages (with `Unity.Transforms`), VContainer, Cinemachine (`com.unity.cinemachine`, a core package of the editor version), the Input System (`Unity.InputSystem`) and uGUI (`UnityEngine.UI`, for the EventSystem), never `Pit.App`; `Pit.App` installs it.
- `Pit.Commands` references only `Pit.Sim` and DOTS packages (`Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`). The command senders live here so that `Pit.Presentation`, `Pit.UI` and `Pit.DevTools` (→ `Pit.Commands`) can send commands without referencing `Pit.App`.
- `Pit.DevTools` → `Pit.Sim`, `Pit.Commands`, `Pit.Presentation`, DOTS packages, VContainer and the Input System (for the pointer over the panel). Editor and development builds only (`defineConstraints: ["UNITY_EDITOR || DEVELOPMENT_BUILD"]`, `autoReferenced: false`), so a release build has no debug code; no assembly references it but the two test assemblies (`DevToolsSceneTests` checks every asmdef). It has its own scene, `DevTools.unity` (second in the build settings, after `Main.unity`), which `DevToolsBootstrap` (a `RuntimeInitializeOnLoadMethod`, the one static entry point) loads additively when the game starts in the main scene; its `DevToolsLifetimeScope` is a child scope whose parent reference is `PitLifetimeScope` and registers through `DevToolsInstaller`, so tests build the same container. Its namespace is `Pit.DevTools` (a `Pit.Debug` namespace would hide `UnityEngine.Debug`).
- `Pit.App` (the composition root) → `Pit.Sim`, `Pit.Commands`, `Pit.Save`, `Pit.Presentation`, DOTS packages (+ `Unity.Scenes`), VContainer; it wires command senders and the save session into the `LifetimeScope`. `-pitSaveDir <dir>` on the command line moves the save file's directory (`SaveLocation`).
- `Pit.Save` serializes with Newtonsoft JSON (`com.unity.nuget.newtonsoft-json`): records are plain classes with public fields, enums are written as names (numbers are rejected on load), `Version` is required. It reads and writes a `World` on the main thread between ticks; `link.xml` keeps the assembly from being stripped.
- One folder = one feature. Namespace mirrors the path: `Pit.Sim.Combat`, `Pit.UI.Windows`. A folder is never named after a `UnityEngine` type (`Camera`, `Debug`): its namespace would hide that type in every file of the parent namespace, so camera code lives in `Presentation/Follow/` (`Pit.Presentation.Follow`). One exception: `Presentation/Input/` (`Pit.Presentation.Input`) hides `UnityEngine.Input`, the old input manager, which this project switches off (Player Settings, Active Input Handling: Input System), so no code may use it anyway.

---

## 3. What we write ourselves (DOTS doesn't have it)

Only this, and only as Burst systems/jobs:

1. **Navigation grid**: a coarse walkability grid per location (one cell per tile, `BlobAsset` built from the location content asset; Tilemap import is Plan 04), position ↔ cell conversion. Movement itself is free; the grid only feeds pathfinding.
2. **A\* pathfinding** on that grid plus path smoothing (string pulling checked with physics sphere casts): Burst code. AI Navigation's NavMesh doesn't work with ECS, so we write our own.
3. **Steering**: a system that sets each unit's `PhysicsVelocity` toward the next waypoint. Unity Physics does the rest (integration, collisions with walls and other units).
4. **Autobattle AI**: an action-selection system that writes intents.
5. **Game rules**: damage, stats, effects, loot, experience, quests, economy, items.
6. **Saving** (DOTS has no versioned format).
7. **2D rendering** of layered sprites: Entities Graphics doesn't support `SpriteRenderer`, so the view is a pool of GameObjects (section 5).
8. **UI**.

Everything else (lifecycle, update order, queries, storage, structural changes, multithreading, spatial queries, transforms, time, random, containers) comes from DOTS.

---

## 4. Simulation (ECS)

### 4.1 Components

- `IComponentData` = `struct`, data only, no methods with logic (pure helper properties like `IsFull` are fine). Exception: **rules singletons** (`CombatRules`, `StatRules`, `EffectRules`, `LevelingRules`) hold balance values and expose pure calculation methods (`CalculateDamage`). This replaces `static` formula classes: the values are injected through the World and tests can swap them.
- Only blittable/unmanaged fields: `int`, `float`, `float2`, `Entity`, `FixedString64Bytes`, `BlobAssetReference<T>`. No `string`, `class`, `List`.
- One component = one idea. `Health { Current }` (max HP is a stat, `StatType.MaxHp`), not a 20-field "creature module". Split when fields are read by different systems.
- Frequently toggled state flags: `IEnableableComponent` (`Dead`, `Fallen`, `StatsDirty`). Adding/removing a component (a structural change) only for rare transitions.
- Lists on an entity: `DynamicBuffer<T>` (inventory, stat modifiers, active effects, skill bar). Buffers that can grow large or vary a lot (inventories, the stash, equipment, quest and buyback lists) use `[InternalBufferCapacity(0)]`, so the chunk keeps only a header.
- Reference to another entity: an `Entity` field. Check `SystemAPI.Exists(e)` / `HasComponent` before use.
- Stable id for saves and UI: `PersistentId { ulong Value }`. `Entity` itself is not stable across sessions.
- Content data is not copied into every entity: a component holds a `BlobAssetReference<…>` or a definition index/hash.
- No aspects (`IAspect`): they are deprecated.

### 4.2 Systems

- Default: `public partial struct XxxSystem : ISystem` with `[BurstCompile]` on `OnUpdate`. `SystemBase` (managed) only for engine hooks, such as `App/SimTimestepSystem.cs`; presentation, UI and saving are plain classes (sections 5, 4.9).
- No `Entities.ForEach` (deprecated). Loops: `foreach (var (a, b) in SystemAPI.Query<RefRW<A>, RefRO<B>>())` for simple cases, `IJobEntity` + `ScheduleParallel()` for bulk work.
- In `OnCreate`: `state.RequireForUpdate<…>()` for everything the system is meaningless without (singletons, content). A system that handles several request types requires one `WithAny<A, B>()` query: `RequireAnyForUpdate` takes a managed array, which Burst rejects.
- A system does one thing. Name by meaning, verb-first: `ApplyDamageSystem`, `TickStatusEffectsSystem`, `RecalculateStatsSystem`.
- Structural changes (create/destroy entity, add/remove component) only through an `EntityCommandBuffer`. Main-thread systems: a local `new EntityCommandBuffer(Allocator.Temp)` played back with `Playback(state.EntityManager)` at the end of `OnUpdate`, so the next system in the same tick sees the result. Jobs: an ECB system singleton, `ParallelWriter` with `[ChunkIndexInQuery]` as the sortKey.
- Systems that move units, pick targets or resolve per-location conflicts run on the main thread with Burst, per location, units sorted by `PersistentId` (determinism). Independent per-entity work (stat recalculation, timers) uses `IJobEntity` + `ScheduleParallel`. Exception: per-entity work that creates request entities consumed later in the same tick (effect ticks creating `DamageRequest`s) is a main-thread Burst `foreach` with a Temp ECB, since a job's ECB system would delay the requests by a tick.
- Requests are handled in an order derived from their content (`PersistentId`s of target and source, then other fields), never by entity index: indices are reused, so unrelated entity churn (a UI request, which group is observed) would change who gets which random roll. Two requests for the same subject in one tick (a double click, a reentry after a load) are expected: the lookups still show the state before the first one plays back, so the system keeps a Temp `NativeHashSet` of the subjects it already handled this tick and rejects the repeat (`GroupRequestKey` orders group commands by group `PersistentId`, then a detail such as the location id).
- A request that changes several buffers and may fail half way (an item move that displaces other items) backs up the touched buffers into Temp arrays first and restores them on rejection, so a rejected request leaves no trace; final invariants (two-handed weapon with a free off hand) are checked once after the change, before it is kept.
- Gameplay math is integer only; randomness only through the `SimRandom` singleton.
- No static mutable state. Global state = a singleton component.
- Logic over buffers or lookups lives in small structs (`InventoryEditor`, `StatModifierEditor`, `SkillCooldownEditor`, `ColliderLibraryEditor`, `LocationLookup`): built in `OnUpdate` from the system's buffers and lookups, no state kept between ticks; stateless rule structs (`EquipmentFit`, `SkillBarFit`) are called through `default(T)`.
- Exception to "structural changes only through an ECB": `ColliderLibrarySystem` creates its singleton in `OnCreate` and stays disabled; it exists only to dispose the colliders in `OnDestroy`.

### 4.3 Order and tick

- All gameplay logic lives in `FixedStepSimulationSystemGroup` with a step from config (`1 / SimConfig.TicksPerSecond`).
- Our own subgroups inside it; order is set by attributes, not registration:

```
FixedStepSimulationSystemGroup
  SimCommandGroup    one [UpdateAfter] chain: clock (first) → location bootstrap → player state bootstrap → hire → create group →
                     disband → send → recall → observe → manual orders → item moves → locks → unload → skill bar → sell →
                     buy → enhance → instance attach → dismantle → craft → heal threshold → skill learning → buyback →
                     take quest → abandon → turn in. Rejoin is unordered against the systems after recall.
  SimInputGroup      enemy spawn (first) → enemy decisions → character decisions (intents from AI and manual orders)
  SimActionGroup     movement (velocities, first) → skill execution → effect ticks; loot pickup last
  PhysicsSystemGroup Unity Physics step
  SimResolveGroup    apply effects (first) → permanent stats (equipment, passives) → stat recalculation → damage → death
  SimRewardGroup     kill rewards (first) → loot drops → enemy death → character death → level-ups; quest progress after
                     rewards, before enemy death; despawn last; reentering a location (no fixed slot yet)
PresentationSystemGroup
  none of ours: presentation runs in PresentationLoop at PreLateUpdate (section 5)
```

- `SimTimestepSystem` in `Pit.App` sets `FixedStepSimulationSystemGroup.Timestep` every frame it differs from `1 / SimConfig.TicksPerSecond`, so the step survives a rebake of the config subscene. It sits on purpose outside `Pit.Sim`: `SimTestWorld` takes only `Pit.Sim` (and physics/transforms) systems and runs one fixed step per `Tick()` itself.
- Time: the tick counter is the `SimClock { uint Tick }` singleton; timers store "ready at tick N".
- **Decision (2026-12-01, Yura): kill credit for damage over time.** A kill goes to the group the killer is in at the moment of the kill. If the effect's source died in an earlier tick, that kill gives no gold or XP to anyone: since 2026-12-05 a dead character stays in its group as fallen, so `KillCredit` skips a killer with `Fallen` enabled. Accepted for now; the alternative, if it is ever needed, is to store the source's group in `ActiveEffect`.
- Death outcomes happen in the death tick (`SimRewardGroup`): rewards and loot first, then dead enemies are destroyed and dead characters go back to the hub, fallen in their group (`CharacterDeathSystem`). `UnitDiedEvent.Victim` may therefore be destroyed (enemy) or no longer a unit (character): presentation uses the event's `Position` and `LocationIndex`. A dead character's `FinalStats` are recalculated right there (`StatRules.CalculateFinalStats` after its effect modifiers are dropped), not through `StatsDirty`: its group may be sent or it may rejoin on the very next tick, whose command systems run before `SimResolveGroup`. Systems that roll random numbers per death take the events through `UnitDiedEventOrder` (victim `PersistentId` order).
- Death: `ApplyDamageSystem` stops applying requests to a target once its health is 0, so the killing blow (in request order) keeps `LastDamagedBy`; `DeathSystem` marks it `Dead` in the same tick and emits `UnitDiedEvent`, the only death signal for `SimRewardGroup`. A system that enables a component its own query filters on collects the entities first and flips the bits after iterating.
- To store an entity created in a command buffer inside a buffer of another entity (a spawn point's `AliveEnemy`), rewrite that buffer with `commands.SetBuffer<T>` in the same command buffer: playback replaces deferred entities in buffer elements with the real ones. `SetBuffer` snapshots the whole buffer at record time, so it can't be used when the system also writes that buffer directly afterwards; then link the entity in a later system (section 4.7, `PendingItemInstance`).
- A request that needs this tick's recalculated stats (a loaded group going back into its location) is marked with a component (`ReenterLocation`) and turned into the real request in `SimRewardGroup`, so it is handled on the next tick after `SimResolveGroup` has run.
- `PlayerStateBootstrapSystem` creates the player's shared state on the first tick: the stash, the buyback list, the quest log and the active character limit; the wallet with `EconomyRules.StartingGold` comes from `LocationBootstrapSystem` on the same tick. Command systems that read them are ordered after the bootstrap in the same tick; `SaveLoader`, which runs outside the systems, needs that first tick to be over.
- Enhancement, loot, gold, debuff landing and crit rolls all draw from the one `SimRandom`, in system order, so reproducing a run needs the same seed and the same requests in the same ticks. A crit chance of 0 or 1000 permille draws nothing (content without crits leaves every other sequence unchanged); every other roll, including a 1000-permille enhancement, always draws.
- Request entities are destroyed by the system that consumes them. Event entities carry the `SimEvent` tag and are destroyed by `SimClockSystem` at the start of the next tick, so presentation can read them between ticks.

### 4.4 Several locations at once

- One `World`. Every location entity carries `LocationId` (`ISharedComponentData`), so chunks are split by location automatically.
- `LocationId.Index` is an index into the `LocationRegistry` singleton's `LocationEntry` buffer, which maps it to the location entity (origin, nav grid, spawn points).
- Location `i` has its origin at `(i * SimConfig.LocationSpacing, 0)`, so one `PhysicsWorld` serves all locations and spatial queries never reach a neighbor. Content positions are local; world = origin + local.
- Rules systems run over all locations at once. A location filter (`WithSharedComponentFilter`) is needed only for presentation and for logic that concerns one location.
- A group is in the hub while `Group.Location` is null; there are no hub tags or hub-only systems. The simulation reads the content flag `IsHub` only in `SendGroupSystem`, to refuse a send to the hub; a group returns with a recall. A sent group stands in rings around the entry point, `2 × largest member radius + MovementRules.FormationGap` apart; spots on walls are skipped, so members of one group never overlap (two groups sent to the same location share the entry and are pushed apart by physics). `EntryFormation` holds that placement; `SendGroupSystem` and `RejoinGroupSystem` both place characters through it.
- A dead member stays in its group's `GroupMemberEntry` buffer with the enableable `Fallen { Tick }` enabled: not a unit, in the hub, still active for the character limit. A group stays in its location while a member is alive there; the death that leaves none (`CharacterDeathSystem`) and a recall bring the whole group to the hub and disable `Fallen` on every member, so a hub group has no fallen members (except a loaded group in the one tick before it reenters; `SendGroupSystem` sends only members that are not fallen, and a disband clears the flag). `RejoinGroupSystem` (after sends and recalls) places members fallen for at least `SimConfig.RejoinDelayTicks`. Code that asks "is this character in the hub" counts a fallen one (`ItemContainers.IsInHub`); code that needs a unit checks for unit components, as before.

### 4.5 How to replace events

| Need | How |
|---|---|
| "Do X" (command, damage, apply effect) | A request entity with an `XxxRequest` component. A handler system reads all requests, applies them and destroys them via ECB in the same group. |
| "A fact happened that UI or later rules need" (a unit died, an item crafted, enhanced, dismantled) | An event entity with an `XxxEvent` component (`UnitDiedEvent`) and the `SimEvent` tag, created through the system's command buffer. Systems ordered after the creator read it; `SimClockSystem` destroys it at the start of the next tick, so presentation can read it between ticks. |
| "A value changed" | `WithChangeFilter<T>()` or an enableable `XxxDirty`. |
| ECS → presentation, debug tools | They read the world directly on the main thread after the simulation step, with queries built from `ComponentType.ReadOnly` only (reading never bumps the change versions simulation change filters look at); that read is the snapshot. They never write components or create entities themselves; their actions go through the command senders (section 5). |
| ECS → UI | UI windows (Plan 05) get a snapshot collected from the world and put into their `ObservableData`. UI never reaches into ECS. |
| "The request was invalid" | The handling system changes nothing and records a `CommandRejectedEvent { Reason }` (an event entity, through `CommandRejections`), so the UI can tell the player why. |
| UI → ECS | UI calls a command sender (`ISimCommandSender` and the feature senders such as `IShopCommandSender`), which creates a request entity on the main thread. No direct component writes from UI. |

Cradle's subscriber priorities (`priority`, `int.MaxValue`) are replaced by explicit system order.

### 4.6 Content (definitions)

- Designer data (items, skills, effects, classes, enemies, loot tables, quests) is edited as ScriptableObjects in `Content/`.
- `ContentCatalogAuthoring` in `SubScenes/Simulation.unity` lists the assets; its baker converts them (`ContentAssetConverter` → `ContentBlobBuilder`), calls `AddBlobAsset` and puts the blob into the `ContentDatabase` singleton. `SimConfigAuthoring` on the same GameObject bakes the config, rules and starting state singletons onto the same entity.
- An authoring that turns fields into components exposes `Create…` methods for them, so EditMode tests check its values without baking.
- `ContentBlobBuilder` rejects content a system can't handle, with the asset key in the message, so a bad value fails the bake instead of the game: unknown references, duplicate keys or a key hashing to 0, out-of-range numbers (a unit's MaxHp, AttackSpeed and MoveSpeed of at least 1, since an enemy acts with its raw stats on its spawn tick; gold `0 ≤ GoldMin ≤ GoldMax`), damage on non-Enemy skills, a skill listed twice, spawn points off walkable cells. A new field that a formula divides by or rolls on gets its check here, with a `Build_…_Throws` test.
- At runtime systems access content only through the blob: `ref var item = ref db.Items.Value.Items[itemIndex];`.
- A reference to a definition in state and saves is a numeric `ContentId` (hash of the definition key, which is the asset's name), not an array index. Class, item, enemy and location blobs also keep the key itself (`Key`, a `FixedString64Bytes`; the builder rejects one over 61 UTF-8 bytes) for display and debugging: no rule reads it. Renaming a content asset changes its id: `SaveLoader` skips saved state that names an unknown id with a warning, so shipped content is not renamed (a map from old keys would be the way out if one ever must be).
- The baked `SimClock`, `PersistentIdAllocator` and `SimRandom` are starting state: reloading the simulation subscene at runtime resets them, so it is loaded once per session.
- In `Pit.Sim`, managed code is allowed only at bake time and in tests: `Sim/Content/ContentBlobBuilder` and `ContentDefinitions` are classes with `List`/`Dictionary`, run when baking and never in a system.
- No `Resources.LoadAll`.

### 4.7 Items

- Item definition (kind, equipment type, rank, modifiers, price, enhancement fields) = data in the content blob.
- An inventory slot holds `{ ItemId, Count, Instance, IsLocked }`; an equipment slot `{ Kind, ItemId, Instance }`. A fresh item is just its template id; an instance entity (`ItemInstance { ItemId }`, `Enhancement { Level }`, later `Socket` buffers…) is created lazily on its first upgrade. A command buffer can't remap a deferred entity inside a buffer it also writes directly, so the new instance carries `PendingItemInstance { Container, Slot }` and `AttachItemInstanceSystem`, ordered right after `EnhanceItemSystem`, links it in the same tick once the command buffer has played back (or destroys it if the slot changed). New upgrade kinds are new components on the instance; existing code is untouched.
- Containers: a character's `InventorySlot` and `EquipmentSlot` buffers and the `SharedStash` singleton's `InventorySlot` buffer, which is unlimited (it grows) and always in the hub. Requests address a container with `ItemContainerRef { Owner, Kind }`; `ItemContainers` wraps the lookups.
- Where items may move: into another owner's container only while it is in the hub (a fallen character is); equipping only from the character's own inventory or equipment; the quick unload sends a character's unlocked slots to the stash from anywhere. Selling, dismantling and crafting work only with the stash. A lock guards selling, dismantling and unloading, not enhancing or using; crafting and learning also take from locked stash stacks (still open with Yura).
- Equipment layout: `EquipmentLayout` is a fixed table of 11 slots, append-only because saves store slot indices. Ranks exist only for main-slot items (weapons and armor pieces); only items above the starting rank can be enhanced and dismantled.
- Every instance is referenced by exactly one place: a container slot, or a `BuybackEntry` after its item was sold. A buyback entry owns its instance until a newer sale pushes it out of the list, which destroys it; breaking an item on a failed scroll and dismantling destroy the instance too.
- Equipment modifiers are copied into the character's `StatModifier` buffer tagged with `SourceItemId` (passive skills with `SourceSkillId`); `ApplyPermanentStatsSystem` drops and rebuilds all permanent modifiers when `PermanentStatsChanged` is enabled.
- Item operations: `ItemCommandSystem` handles moves only; every other action (lock, unload, enhance, dismantle, sell, buy, buyback, craft) has its own system and request. A request that points at a slot (move, lock, enhance with both the item and the scroll, sell, dismantle) names the `ItemId` the player saw there, because earlier commands in the same tick may have refilled that slot; a mismatch is rejected. A buyback names its entry by `BuybackEntry.SaleId` (a counter on `BuybackList`), since sales and buybacks shift the list; sale ids are not saved: a load numbers the restored entries on from the world's current counter. Only enhancing names the item's `Instance` too, because a failed normal scroll destroys it.

### 4.8 Movement, physics and spatial queries

- **Decision (2026-12-01, Yura): free movement.** Positions are continuous (`float`, 1 unit = 1 tile) on the ground plane; z is always 0. The isometric look exists only in presentation.
- Units are Unity Physics dynamic bodies: `PhysicsCollider` (sphere, `BodyRadius`), `PhysicsVelocity`, `PhysicsMass` with `InverseInertia = 0` (no rotation), `PhysicsGravityFactor = 0`, no damping. Walls are static box bodies created from the nav grid (runs of blocked cells merged). Physics keeps units out of walls and pushes units apart.
- The movement system only sets velocities (before `PhysicsSystemGroup`); it never writes positions. A unit with no move intent gets zero velocity every tick.
- `MoveIntent.StopDistance` is the edge distance from the body to the target point that the unit stops within (it ends up to `WaypointReachDistance` inside it); `0` means standing on the point. The velocity is capped so one step never carries the body past its stop point.
- Colliders are frictionless: bodies slide along walls and past each other. Crowds don't use avoidance: a moving unit waits while a moving unit with a smaller `PersistentId` touches it from ahead, which is deterministic and never cycles.
- A main-thread system that reads `PhysicsWorldSingleton` or writes body components calls `state.CompleteDependency()` first: the previous tick's physics jobs may still be running.
- Spatial queries go through `CollisionWorld` (`OverlapAabb`, `CheckSphere`, `SphereCast`) with `CollisionFilter` layers: `Wall`, `Player`, `Enemy`. Results come from the physics world built in the previous tick, so always check `Exists` and `Dead`. `UnitSensor` widens its query box by `MovementRules.SensorMargin` for units that moved since that step and re-measures every hit from current positions.
- A body's radius is above 0 and below 0.5 (half a cell): A* and region connectivity treat every one-cell corridor as passable, so `ContentBlobBuilder` rejects wider bodies. Bigger units would need clearance-aware pathfinding.
- Ranges (attack, aggro, pickup) are **edge distances**: center distance minus both radii (`UnitBody.EdgeDistanceTo`). They ignore walls: a target in melee range across a one-tile wall can be hit.
- Reachability ("can this unit walk there at all") is `NavGridView.AreConnected`: connected regions of the static nav grid, baked into the location blob. A* runs only to plan a path. AI never picks a target it can't walk to unless a skill reaches it from where it stands (characters: the basic attack range; enemies: their longest enemy-targeted skill range); a move toward an unreachable point would make every replan search the whole region.
- Runtime colliders (unit spheres per radius and team, wall boxes) are created only through `ColliderLibrary` and disposed when it is destroyed.
- Rules math stays integer (HP, stats, chances); positions, distances and speeds are `float`.

### 4.9 Saving

- Managed code in `Pit.Save`: `SaveWriter` builds records keyed by `PersistentId` → Newtonsoft JSON; `SaveLoader` recreates the state with one Temp command buffer and the simulation's own factories (`CharacterFactory`, `ItemInstanceFactory`), rewriting buffers that hold deferred entities with `SetBuffer` (section 4.3). Entities the world made before a load (the first tick's enemies) get fresh ids after the loaded ones, in old-id order. Don't use `SerializeUtility`.
- In `Pit.App`, `SaveSession` loads on the first frame where `SharedStash` exists and saves on quit only after the load. An unreadable or newer save is moved aside to `save.json.broken` and its backup is loaded instead (if that is broken too, it goes aside as well and a new save starts). A load with warnings first copies the file to `save.json.before-repair`. Copies and set-aside files are numbered (`.broken.2`, ...) and never overwritten. When moving or copying fails, or the load fails for another reason, the file is not overwritten that session; a failing quit save is logged and keeps the previous file.
- `FileSaveStore` writes a flushed `.tmp` file and then replaces the save, keeping the replaced one as `save.json.bak`; a missing save with a `.bak` left (a write cut off between its two renames, or a save just set aside) is read back from the backup.
- A group with a pending `ReenterLocation` or `SendGroupRequest` is written in that location, so a quit right after a load doesn't bring it home.
- A fallen character is saved with `IsFallen` and `FallenTicks` (how long before the saved `Tick` it fell; the clock is restored, so the wait survives). The loader marks it fallen again only in a group going back into a location that has a living member, otherwise it loads living with a warning.
- The watched group is saved as `ObservedGroupId` (its `PersistentId`, 0 = none). The loader asks for it with an `ObserveGroupRequest` in its command buffer (without one, the lowest-id group going back into a location), so `ObserveGroupSystem` stays the only code that switches `ObservedGroup`; the writer writes the group pending observe requests would leave watched.
- A new record field that reads as its default when missing (as `ObservedGroupId` does in older saves) needs no `Version` bump; a bump is for a change an older reader would misread. Corrupt counts are bounded on load: at most 100 overflow stacks per slot reach the stash, a buyback entry keeps at most `MaxStack`.

## 5. Presentation (render only the watched location)

- `Pit.Presentation` is plain managed classes with VContainer constructor injection (`PresentationInstaller`), driven once per frame by one entry point, `PresentationLoop : ILateTickable`, in a fixed order (Plan 03, "Frame order"): `WatchedLocation.Refresh` → `MapView.Sync` → `TickClock.Observe` → `UnitViews.Sync` → loot views → selection → camera. Not managed systems: a system can't take constructor parameters, and presentation needs no ordering beyond "after the simulation", which `PreLateUpdate` gives (the frame's ticks run in `Update`).
- It reads the world on the main thread with queries built from `ComponentType.ReadOnly` only, and never writes components or creates entities itself: player actions go through `ISimCommandSender` and the feature senders. Watching or drawing never changes the simulation's outcome.
- Only the watched location is drawn: `WatchedLocation` follows `ObservedGroup` → `Group.Location` → `Location` and flags a change for one frame. The hub view (nothing observed, or the observed group in the hub) draws no map and no units.
- Presentation and debug tools tolerate a missing content singleton (or any baked singleton) for a frame: in the editor, a SubScene whose baked artifact changed during play is unloaded and streamed in again, so `ContentDatabase` and `SimConfig` are gone between the two while the runtime entities (units, locations, groups, `ObservedGroup`) stay. They read it with `TryGetSingleton`, and presentation freezes for the gap frame: `WatchedLocation` keeps its last reading with no change while the watched location is the same (it reads as the hub view only if the location changed meanwhile, since its size can't be read), so the map, the unit and loot views (`LootViews` skips the frame; new loot waits), the selection and the camera are not reset. `WatchedLocation.Changed` and `ContentKeys` follow the content query's order version (`GetCombinedComponentOrderVersion(false)`, kept through a gap), so a replaced content entity redraws the map and reloads the keys, and nothing outlives the blob it was read from.
- The scene objects come in through `PresentationScene`, a reference-only component (grid, tilemaps, view root, camera target, camera, follow camera); every look-and-feel value (sprites, tiles, colors, sizes, sorting layers, the zoom range and step, the pan speed, the arrow-key step) lives in the `PresentationConfig` asset. Code holds only rules: the projection and the order of drawing. Placeholder art is generated in the project (`Assets/_Pit/Art/Placeholders/`).
- Projection: a simulation position (x, y) local to the location is the continuous cell coordinate of an isometric `Grid` with cell size (1, 0.5, 1), so tile (i, j) has its center at (i + 0.5, j + 0.5) (`IsoProjection`, via `CellToLocalInterpolated` / `LocalToCellInterpolated`). Sorting layers `Default`, `Ground`, `Units`, `Overlay`; the 2D renderer sorts along the custom axis (0, 1, 0), and sprites pivot at their feet, so units, walls (an `Individual`-mode tilemap on `Units`), loot and bars overlap correctly.
- The map is drawn from the location's content blob (`MapView`: a floor tile on every walkable cell, a wall tile on every blocked one) only when the watched location changes, until location maps are painted as Tilemaps and imported into the blob (Plan 04).
- Entities Graphics doesn't render 2D sprites, so a unit on screen is a pooled GameObject (`UnityEngine.Pool.ObjectPool`). Views are kept in dictionaries keyed by `Entity` in the presentation classes (no `ViewLink` component): a view is created when its entity appears in the watched location and released when it disappears or the watched location changes. The key is the whole `Entity` (index and version), so an index reused in the same frame gets a fresh view; a released entity is never read again (views read only the current query's arrays).
- Interpolation: the simulation ticks at `SimConfig.TicksPerSecond` while frames come faster, so a view is drawn between its unit's two newest tick positions, one tick behind. `TickClock.Observe(Time.time)` notes when the newest tick was first seen; `Alpha(now)` goes from 0 there to 1 one tick later and stays at 1 (several ticks in one frame or a long frame never draw past the newest position). Scaled `Time.time`, because the fixed step follows it. A move longer than `PresentationConfig.SnapDistance` between the two newest observed ticks (which can be several simulation ticks apart after a hitch; sent in, respawned, teleported) snaps instead of sliding. When the watched location changes, every view is released first, even of a unit that is in both locations (its tick positions are local to the old origin). Body sprites are as wide on screen as the projected ground footprint (`IsoProjection.ToViewWidth`), so bodies that touch in the simulation touch on screen. Picking uses the newest tick's state (`UnitViews.Visible`); the camera follows the drawn position (`UnitViews.TryGetViewPosition`).
- Loot: `LootViews` draws one pooled sprite per `GroundItem` of the watched location on the `Ground` layer, tinted by the item's rarity from the content blob (`PresentationConfig.RarityColors`, indexed by rarity value / 10). Ground items don't move, so a view is placed once and there is no interpolation. Loot sorts above the floor tilemap on the same layer (`PresentationConfig.LootOrder`); flat ground items pivot at their center, which is their foot point. The unit and loot views share `EntityViewSet<TView>` (pool, entity-keyed dictionary, drawn/gone tracking, the filter switch and release-all on a location change) and destroy their views: `UnitViews` and `LootViews` are `IDisposable`, so the container disposes them when the scope goes, and `EntityViewSet.Dispose` destroys every view, drawn or pooled. A view is destroyed in one place, `EntityViewSet`: skipped when its object went with the scene already (leaving play mode destroys the scene before the container is disposed), `Object.Destroy` in play mode, `Object.DestroyImmediate` outside it. Outside play mode matters because the project enters play mode without a domain reload, and then Unity clears every live `UnityEngine.Pool` pool (`PoolManager.Reset`) once it is back in edit mode, where `Object.Destroy` only logs an error. Pools of `GameObject`s are therefore always created through `EntityViewSet` (or destroy the same way).
- A shared-component filter on a presentation query (`LocationId` = the watched index) is set only when the watched index changes; enableable tags like `Dead` go in the query's `None`, which matches while they are disabled.
- Selection and camera: `Selection` holds the selected character: the first living (`Dead` disabled, health above 0) member of the watched group by `PersistentId`, picked again whenever the selected one is gone, dead, no longer a unit or not in the watched group; none in the hub view. `TrySelect` takes only such a character. `CameraRig` moves `PresentationScene.CameraTarget` (a world-space transform, so the view position is converted from the view root's space with `ViewRoot.TransformPoint`) to the selected character's drawn view each frame and leaves it where it is with nothing selected. `CameraRig.IsFollowing` turns false when the player pans (`CameraRig.Pan`: the target moves against the pointer's drag, converted through the main camera's orthographic size and pixel height, times `PresentationConfig.PanSpeed`, and `CinemachineCamera.OnTargetObjectWarped` moves the follow camera with it so the composer's damping doesn't trail the drag); while it is false `Sync` leaves the target alone. It turns true again on `Follow()` and whenever `Selection.Selected` differs from the character followed last frame. The main camera carries a `CinemachineBrain` with `LensModeOverride` enabled (default mode Orthographic; without it the brain ignores a camera's lens mode); a `CinemachineCamera` with a `CinemachinePositionComposer` follows the target with an orthographic lens looking along +z, and the zoom is its orthographic size (`PresentationConfig.DefaultZoom`, clamped to `MinZoom`..`MaxZoom`, `ZoomStep` per step). The game runs in the background (`runInBackground`), so the simulation keeps ticking while the window is unfocused.
- Debug panel (`Pit.DevTools`): presentation rules apply. `DebugSnapshotReader` reads the world with read-only queries and `GetBuffer(entity, isReadOnly: true)` into a `DebugSnapshot` (rows sorted by `PersistentId`, content shown by its blob `Key` through `ContentKeys`), `DevToolsConfig.RefreshPerSecond` times a second; rejections (`CommandRejectedEvent`s live one tick) are collected every frame, once per new tick. `DebugPanel` (an `IStartable`/`ITickable` entry point, so it runs in `Update` before the frame's ticks) builds its UI Toolkit tree (`PanelLayout`, `CharacterView`, `GroupView`) in code once, on the first frame its document has a root (its look is `DebugPanel.uss`, `DevToolsConfig.Style`; the panel settings need a theme, `DevToolsTheme.tss`), refreshes texts and rebuilds only rows whose entity set changed. It writes nothing: every button is exactly one sender call (a group's Rejoin is enabled while the group is in a location with a fallen member; a fallen character's row says "hub" and "fallen"); Select only selects (`Selection.TrySelect`) and follows (`CameraRig.Follow`), so it also ends a free pan; `QuickStart` (a group waiting in the hub, lowest id first, is sent and watched; otherwise hire if the pool is empty → group → send → watch) takes one step per new tick through `ISimCommandSender` (hires through `Recruiter`, the one source of the "Hero N" name), ignores `Start` while running (and its button disables itself on the click, so a double click hires once) and while the watched group is in a location (nothing to start: it never hires again or switches the watch away), and stops on a rejection or a step that didn't take. No element of the panel takes keyboard focus (`focusable = false` on the layout and every row as they are built): the EventSystem sends Submit (Enter) and Navigate (the arrows) to the focused element, which the game uses for following and steering, so a clicked button would be pressed again by Enter. `PanelPointer` (`IPanel.Pick` at the pointer, the full-screen root excluded; false once the document is gone, since the blockers keep it) is added to `PointerBlockers`, so clicks over the panel never reach the world. `ReadOnlyPresentationTests` checks that the presentation loop and the panel's reads leave the state hash unchanged.
- Input: the Input System's generated `PitControls` class (from `Presentation/Input/PitControls.inputactions`, "Generate C# Class" on; the importer writes `PitControls.cs`, which is committed). `WorldInput` (an `IStartable`/`ITickable` entry point, so it runs in `Update`; requests it sends are handled on the next tick) polls the `World` map once per frame and only forwards to `PlayerOrders`; it never uses action callbacks, because `EventSystem.IsPointerOverGameObject` is valid only in `Update`. `PlayerOrders` holds the rules: `WorldPointer.Pick` hits the drawn body (a body-wide circle standing on its feet, in the view root's space, nearest center first) of an enemy or a watched-group character as of the newest tick, else the map's ground (other groups' characters are skipped, so an enemy behind one is still hit); `CharacterOrders` holds the one check of the rule that only a character under manual control takes orders (`TakesOrders`, `Control.Mode` read as of the newest tick): `MoveTo` and `Attack` send nothing to a character on autobattle and never switch its mode (only `ToggleAuto` does), and `PlayerOrders.Steer` steers only a character that takes orders, so one on autobattle gets no steer move and no stop (`ManualCommandSystem` rejects such an order anyway and leaves the mode alone). Held arrow keys send one move per new tick (`TickClock.IsNewTick`, as the last presentation frame saw it), and the stop after the release (or a selection change) waits for the next new tick too, so it never shares a tick with the last steer move: `ManualCommandSystem` keeps only one of several moves per character in a tick, chosen by content. Whether the pointer is over the UI comes from `PointerBlockers` (the EventSystem plus checks a later UI adds with `Add`, since a child scope can't replace what the root scope already injected); a click, the wheel and the start of a pan over the UI never reach the world. The EventSystem in `Main.unity` has an `InputSystemUIInputModule` with the package's default UI actions.

---

## 6. Testing

- Tests run with Unity Test Framework. Per-task EditMode runs go through the open editor (`test run --mode editor`, `unity-pipeline`); performance tests and every PlayMode run go through `tools/run-editmode-tests.ps1` (`Unity -batchmode -runTests`), the balance report through its own script (Plan 03 Task 10), editor closed. There is no separate `dotnet test` anymore.
- `tools/run-editmode-tests.ps1` passes `-pitSaveDir TestResults/save`, emptied first, on every run (EditMode and PlayMode), so no run through the script can read or write the player's save.
- One PlayMode test, `SliceSmokeTests` (`Tests/PlayMode`), plays the real scenes: `tools/run-editmode-tests.ps1 -Platform PlayMode` runs it without `-nographics` (so the camera renders); the save directory matters here, because the game loads its save on the first frame and writes it when play mode ends. Without that flag the test is ignored before anything loads, so a run from the editor's Test Runner never touches the player's save; the runner fails a PlayMode run with any skipped test, so a lost flag can't silently switch the smoke test off. Its asmdef includes every platform, which is what makes the test runner treat it as PlayMode, so an EditMode run never picks it up; it carries the DevTools define constraint too. Play mode starts in the runner's own scene, so `DevToolsBootstrap` doesn't fire: the test loads `Main.unity` and `DevTools.unity` additively itself, waits (real time, bounded) for `SimConfig` and the DevTools scope, resolves what it needs from that scope's container, drives the game only through what a player has (`QuickStart`), watches every frame that the solo hero doesn't die (a death would fail with its own message, not a misleading one), speeds it up with `Time.timeScale` and sets it to 0 before checking, so no tick lands between the world and the views it compares. Its screenshot renders the main camera into a texture with `RenderPipeline.SubmitRenderRequest`, since a batchmode editor has no Game view for `ScreenCapture`. Behaviour belongs in EditMode tests; this test only proves the pieces work together.
- System test: create a `World`, the needed systems and entities; set time; call `Update`; check components.

```csharp
var world = new World("Test");
var em = world.EntityManager;
var sys = world.CreateSystem<ApplyDamageSystem>();
var target = em.CreateEntity(typeof(Health));
em.SetComponentData(target, new Health { Current = 10 });
var req = em.CreateEntity(typeof(DamageRequest));
em.SetComponentData(req, new DamageRequest { Target = target, Amount = 3 });
sys.Update(world.Unmanaged);
// if the system writes through the ECB singleton: create and update
// EndFixedStepSimulationEntityCommandBufferSystem after it
Assert.AreEqual(7, em.GetComponentData<Health>(target).Current);
world.Dispose();
```

- Formulas (damage, debuff chance, experience curve) are methods on rules singletons and are tested by constructing the struct directly, without a World.
- The shared test world (`SimTestWorld`) builds a World with all `Pit.Sim` systems, sets `FixedStepSimulationSystemGroup.RateManager = null` and advances one tick per `Tick()`.
  - Systems come from `DefaultWorldInitialization.GetAllSystems(WorldSystemFilterFlags.Default)` (Entities 6.6) filtered to the `Pit.Sim` assembly and are added with `DefaultWorldInitialization.AddSystemsToRootLevelSystemGroups`.
  - That call attaches a system to its `[UpdateInGroup]` parent only if the parent is in the same list; otherwise it logs "could not be added to group" and the system never updates. So the test world takes every system from the `Pit.Sim`, `Unity.Physics` and `Unity.Transforms` assemblies and adds the `Unity.Entities` systems they hang on explicitly: `FixedStepSimulationSystemGroup` and the `BeginSimulation`/`BeginFixedStepSimulation`/`EndFixedStepSimulation` command buffer systems (without them the sorter logs "Ignoring invalid [UpdateAfter]" warnings).
  - Physics in tests needs a `PhysicsStep` singleton (`Gravity = 0`); `SimTestWorld.Tick` calls `CompleteAllTrackedJobs()` so tests can read `PhysicsWorldSingleton` right away.
  - The test world has no `InitializationSystemGroup`, so nothing runs `WorldUpdateAllocatorResetSystem`: `SimTestWorld.Tick` calls `World.Unmanaged.ResetUpdateAllocator()` after every fixed step itself. Without it every `WorldUpdateAllocator` allocation (system queries, Unity Physics) stays for the world's lifetime. Short tests never noticed; the balance report's game-hour runs did (see below).
- `EntityManager` has no `GetComponentLookup` in Entities 6.6: test code that needs lookups (for example to build a `UnitSensor`) takes them from `SimTestWorld.GetLookup<T>()`, backed by the never-updating `LookupSourceSystem`.
- Tests that set intents or requests themselves call `SimTestWorld.DisableDecisions()` (character and enemy AI off); tests that inspect a dead unit also disable `CharacterDeathSystem`/`EnemyDeathSystem`, since death outcomes remove the unit in its death tick.
- Determinism is checked with `SimStateHasher` (tick, gold, random state, id allocator, active character limit, stash, characters with inventory locks, equipment, known skills, heal threshold and fallen state, item instances, buyback list, quest log, enemies with effects and cooldowns, spawn timers, ground items, the watched group; positions bit for bit): same seed → same hash, switching the observed group (and ending in the same view) or manual control of an unobserved character while another group is observed → same hash, different seed → different hash, and the full economy loop (farm, unload, claim, sell, buy back, learn, buy, enhance, craft) twice → same hash; after that loop no item instance is orphaned and a save, loaded into a fresh world, writes the same records (except the id allocator, which moves past the first tick's enemies) (`Tests/EditMode/Integration`).
- Performance baseline (Plan 01): 4 locations × 26 rats with a sturdy hero fighting in each, physics included, measured in a batchmode EditMode test run (Burst compiled synchronously, safety checks on); the test (`[Category("Performance")]`) fails above 5 ms per tick. Measured: about 0.8 ms per tick.
- Stress tests (Plan 03, `Tests/EditMode/Performance/StressTests.cs`, `[Category("Performance")]`, run with `-Filter Pit.Tests.Performance`), against the plan's ceilings: a tick stays under 10 ms with 12 locations × (40 rats + 4 tanks) = 528 units and with one 30×30 location of 192 rats and 8 tanks; syncing 250 visible unit views stays under 2 ms per frame (`UnitViews.Sync` only, after 10 warm-up frames that fill the pool; with the AI off everyone shuttles along x in step, so every view moves every frame, which the test checks). Each tick test warms up 100 ticks, measures 600 and checks that every tank survived and kept earning experience (`Scaling_Printed` checks that too, and prints 3, 6 and 12 locations without asserting time). The crowded content (`CrowdedContent`) and `XpTotals` live in `Tests/EditMode/Support`, shared with the Plan 01 baseline. Timed tests need Burst compiled synchronously: by default the editor compiles Burst in the background and runs managed code until it is done, so a timed run soon after a `Pit.Sim` change measured that fallback (528 units 8.2 ms per tick, the Plan 01 baseline 2.4 ms). `tools/run-editmode-tests.ps1` passes the editor flag `--burst-force-sync-compilation`, and every timed test ignores itself without it (`SynchronousBurst.Require`), so a run from the editor's Test Runner skips them. `BurstCompiler.Options.EnableBurstCompileSynchronously` set from a test is not enough (most likely because the systems' Burst code is requested at domain load, before any test runs): two cold runs with only that switch measured 1.56 and 6.2 ms. With the flag, a cold run measured 1.38 ms, as warm runs do. Measured (full suite run, batchmode, safety checks on): 528 units 1.48 ms per tick, 200 units in one location 1.06 ms, 3/6/12 locations 0.76/1.05/1.50 ms (5.8/4.0/2.8 µs per unit: cost grows slower than the unit count), view sync 0.36 ms; the Plan 01 baseline measured 0.64 ms in the same run.
- Balance report (Plan 03, `Tests/EditMode/Balance`): a headless run of the **shipped** content (the catalog in `SubScenes/Simulation.unity`, converted by `ContentAssetConverter`) with the **shipped** `SimConfigAuthoring` from the same scene. `SimTestWorld` takes any `ISimSettings` (`Pit.Sim.Core`; `SimConfigAuthoring` and `TestConfig` implement it), so the same test world runs either config. The scenarios live in `Assets/_Pit/Balance/BalanceScenarios.asset` (`BalanceScenarioSet`, a test-only asset type: game hours, seeds, unload interval, and per scenario a location, class, character count, level and gear assets). `BalanceRun` plays one scenario × seed as a player who leaves a group farming: it hires with the wallet set to each hire cost and empties it after, sets the level, puts each gear item into the first free layout slot it fits (`BalanceLoadout`: `EquipmentLayout`, `EquipmentFit`, a two-handed weapon keeps the off hand empty), groups and sends; a `BalanceSession` then plays the run in pieces, and each tick it queues the player's requests for that tick: a send when the group was wiped out (back in the hub), and every few game minutes (and on the last tick) an unload of every character. With more than one character a fallen member is not sent back with a Rejoin (`RejoinDelayTicks` stays 0 and there is no auto-Rejoin, Yura's ruling): only a wiped group is sent again, so a multi-character scenario's numbers are lower bounds. It counts `UnitDiedEvent`s (a victim of its own is a death, any other a kill) and reports gold, experience (`XpTotals`), kills, loot sell value reaching the stash and deaths per game hour, the end level and wall-clock ms per tick. `BalanceReport` (`Tests/EditMode/Reports`, `[Category("Balance")]`, `[Explicit]`) averages each scenario over the seeds and writes a Markdown table to `BalanceReports/balance-<date>.md` (git-ignored). It is a `[UnityTest]` that plays one game minute per editor frame: the engine frees `Allocator.Temp` memory (which every system update and command buffer uses) only between frames, so a game-hour run inside one frame grew the batchmode editor by about 1.5 GB per wall-clock minute, to over 40 GB; with the per-step `ResetUpdateAllocator` and a frame per game minute it stays flat at about 1.2 GB. Its `[Timeout]` is raised, since a `UnityTest` stops after 3 minutes by default. It never runs in the normal suite: run it with `tools/run-balance-report.ps1` (`-testFilter Pit.Tests.Reports.BalanceReport -testCategory Balance`, plus `-pitSaveDir` and synchronous Burst like the test script). On this Test Framework (1.8) `[Explicit]` behaves as in NUnit: a run without a filter (the full suite) skips it, and a filter that matches the test's own full name selects it. `-testFilter` is a regex matched anywhere in the full name, so any filter that matches part of an explicit test's name runs it: `-Filter Balance`, `-Filter Report` or `-Filter Pit.Tests` all start the report. Keep filters narrow (a namespace or class, such as `Pit.Tests.Balance`). That is why the report sits in its own namespace `Pit.Tests.Reports`, outside `Pit.Tests.Balance`, and `-Filter Pit.Tests.Balance` runs only the balance run's tests. The report also ignores itself unless a `tools/` script started the editor (`ScriptedRun.Require`, `Tests/EditMode/Support`: batchmode, a `-pitSaveDir` and `--burst-force-sync-compilation`), because it opens and closes the Simulation subscene, which in an open editor could drop the user's unsaved edits; it closes the subscene only if it was not loaded before. The run logic itself is tested in the normal suite on the test content (`BalanceRunTests`).
- Editor-side checks that need the Editor (creating scenes) run as a throwaway editor script through `-executeMethod` in batchmode and are deleted afterwards. Opening a scene in such a script unloads assets held only by C# references, so an asset created before `OpenScene` is loaded again by path before it is assigned to a scene object. What they generate is checked by tests (`MainSceneTests`), not by eye.
- Every rules system is covered by a test. TDD by default.

---

## 7. Code quality and style

### 7.1 Quality requirements (Yura, 2026-12-01)

- **Final code.** Write code meant to stay; later work extends it, it doesn't rewrite it. Plans are split into small tasks so code is written in small pieces.
- **Composition:** `PitLifetimeScope` is the only class that touches `World.DefaultGameObjectInjectionWorld`; registrations live in VContainer `IInstaller`s (`SimInstaller`) so tests build the same container. Each feature area gets its own small command interface instead of growing `ISimCommandSender`; feature senders depend on the shared `SimRequestWriter` (one request entity per call), and `ISimCommandSender` stays frozen; the one exception is `RejoinGroup`, next to `SendGroup` and `RecallGroup` (Yura's rule, 2026-12-05).
- **Dependency injection is required.** Managed classes get dependencies through constructor injection registered in VContainer (`PitLifetimeScope`) and depend on interfaces (`ISimCommandSender`), never on concrete singletons or service locators. ECS systems get dependencies from the World: singleton components, blobs, `ComponentLookup`/`BufferLookup`. Nothing reaches for global state.
- **`static` only when strictly necessary:** framework requirements (Unity entry points, `[BurstCompile]` static methods when Burst demands them), compile-time constants (`const`). No static classes for logic, no static mutable state, no extension-method grab bags. Formulas live on rules singletons (4.1).
- **Naming: short and informative, not bulky.** Methods are verb phrases that say what they do (`CalculateDamage`, `TryAdd`, `FindPath`). Parameters and locals name their role (`Location currentLocation`, `float2 targetPosition`, `Entity killer`). No vague words (`Manager`, `Helper`, `Util`, `Data`, `Info`, `Handle`), no type names repeated in variable names, no abbreviations except `id`.
- **SOLID where possible:** a system or class has one reason to change; new content is new data, new mechanics are new components and systems (existing ones stay closed); interfaces are small and specific; high-level code depends on abstractions.

### 7.2 Style (from Cradle)

- **English only** in code, comments, identifiers, logs, commit messages and documents.
- C# with nullable reference types in managed assemblies, switched on per assembly by a `csc.rsp` with `-nullable:enable` next to the asmdef; `Pit.Sim` doesn't need it (structs).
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
- Content-driven simulation entities (enemies, ground items, hired characters) are created in code from blob data through small factories (`UnitFactory`, `CharacterFactory`); a factory is shared by every path that creates the entity (hiring and the save loader both use `CharacterFactory`); bakers are for authored scene objects (config, content catalog).

---

## 8. Checklist: add a mechanic

- [ ] Data: components (`Sim/<Feature>/…Components.cs`), buffers and enableable tags if needed.
- [ ] Content: ScriptableObject definition in `Authoring`, fields in the `ContentDatabase` blob, baking.
- [ ] Creation: a code factory (`UnitFactory`, `CharacterFactory`) from blob data, shared by every path that creates the entity (section 7.2); a `Baker` only for an authored scene object.
- [ ] Systems: `ISystem` + `[BurstCompile]`, the right subgroup and `[UpdateBefore/After]`, `RequireForUpdate`.
- [ ] Interaction with other mechanics only through components, requests and event buffers (section 4.5).
- [ ] Saving: fields in the `Pit.Save` records, `SaveWriter` and `SaveLoader` if the state must survive a restart.
- [ ] Presentation/UI: a presentation class called from `PresentationLoop` (read-only queries) and a view if the player sees the mechanic.
- [ ] EditMode tests for every rules system.
- [ ] Update this document if a new pattern or an exception appeared.

## 9. Review red flags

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
