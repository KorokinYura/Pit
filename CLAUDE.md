# Pit: rules for AI

Pit is an isometric 2D party RPG in Unity. Code foundation: **Unity DOTS (Entities/ECS, Burst, Collections, Mathematics)**.

Before any code work, read `docs/architecture/dots-guidelines.md`. Short version:

1. **Don't write what DOTS already provides.** Entities, systems, update order, queries, fixed tick, transforms, random, math, containers and multithreading come from DOTS. We write only: the grid (also our spatial index) and A*, grid movement, AI, game rules, saving, 2D presentation, UI.
2. **Components are data** (unmanaged `struct`), **systems are logic** (`partial struct : ISystem` + `[BurstCompile]`). No "module" classes with logic.
3. **No callback events in the simulation.** Instead of an event bus: request entities, event buffers, enableable tags, change filters, system order.
4. **Structural changes only through `EntityCommandBuffer`** (main thread: local Temp ECB + `Playback` at the end of `OnUpdate`).
5. **Content** is edited as ScriptableObjects and read at runtime from a `BlobAsset` through a singleton.
6. **All gameplay logic runs in `FixedStepSimulationSystemGroup`**; all locations live in one `World`, told apart by `LocationId` (shared component).
7. **Presentation and UI are managed** and talk to the simulation only through snapshots (ECS → UI) and request entities (UI → ECS). They use VContainer constructor injection.
8. **Assemblies:** `Pit.Sim` knows nothing about `MonoBehaviour`, `GameObject` or UI.
9. **Tests:** EditMode, Unity Test Framework, a test `World`. Every rules system has a test.
10. Follow the active plan in `docs/plans/` task by task; one task = one commit with its tests green.
11. Found a new pattern or an exception → update `docs/architecture/dots-guidelines.md` in the same PR.

## Code quality (required)

- **Final code**, written in small pieces; later work extends it instead of rewriting it.
- **DI everywhere:** VContainer constructor injection for managed code, World singletons/blobs/lookups for ECS systems. No service locators, no global state.
- **`static` only when strictly necessary** (framework requirements, `const`). Formulas are methods on rules singletons.
- **Names are short and informative:** `CalculateDamage`, `Location currentLocation`, `int2 targetCell`. No `Manager`/`Helper`/`Util`/`Data`.
- **SOLID where possible.**

**Language: English only** in code, comments, identifiers, commit messages, PRs and all documents.
