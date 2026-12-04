# Pit: rules for AI

Pit is an isometric 2D party RPG in Unity. Code foundation: **Unity DOTS (Entities/ECS, Burst, Collections, Mathematics, Transforms, Physics)**.

Game rules: `docs/design/` (start with its `README.md`). Order of plans: `docs/plans/roadmap.md`.

Before any code work, read `docs/architecture/dots-guidelines.md`. Short version:

1. **Don't write what DOTS already provides.** Entities, systems, update order, queries, fixed tick, transforms, physics (collisions, spatial queries), random, math, containers and multithreading come from DOTS. We write only: the navigation grid, A* and path smoothing, steering (setting velocities), AI, game rules, saving, 2D presentation, UI.
2. **Components are data** (unmanaged `struct`), **systems are logic** (`partial struct : ISystem` + `[BurstCompile]`). No "module" classes with logic.
3. **No callback events in the simulation.** Instead of an event bus: request entities, event buffers, enableable tags, change filters, system order.
4. **Structural changes only through `EntityCommandBuffer`** (main thread: local Temp ECB + `Playback` at the end of `OnUpdate`).
5. **Content** is edited as ScriptableObjects and read at runtime from a `BlobAsset` through a singleton.
6. **Free movement on Unity Physics:** units are dynamic bodies on the ground plane; systems set velocities, never positions; ranges are edge distances.
7. **All gameplay logic runs in `FixedStepSimulationSystemGroup`**; all locations live in one `World`, told apart by `LocationId` (shared component).
8. **Presentation and UI are managed** and use VContainer constructor injection. Presentation and debug tools read the world directly with read-only queries on the main thread after the simulation (the read is the snapshot); UI windows get `ObservableData` snapshots. Nothing in presentation, debug tools or UI writes components; their actions go back as request entities through the command senders.
9. **Assemblies:** `Pit.Sim` knows nothing about `MonoBehaviour`, `GameObject` or UI.
10. **Tests:** EditMode, Unity Test Framework, a test `World`. Every rules system has a test.
11. Follow the active plan in `docs/plans/` task by task; one task = one commit with its tests green.
12. Found a new pattern or an exception → update `docs/architecture/dots-guidelines.md` in the same PR.
13. Changed a game rule (or Yura decided one) → update `docs/design/` in the same PR. Numbers stay in content assets and the config; the design doc names the field instead of copying the value.

## Process (required)

- **Milestones (Yura, 2026-12-04):** a plan is split into milestones of 3–6 tasks, each with a result Yura can see (for example "units are visible and walk"). Each milestone is its own branch and PR to `main`, merged when its tests are green and the whole PR has been reviewed. One commit per task stays. A new milestone may start in a fresh session that reads the plan, `docs/design/`, the guidelines and the previous milestone's PR.
- **Per task (Yura, 2026-12-04):** the main session only coordinates. A fresh implementer subagent implements the task and runs its tests, reading only the task, `docs/design/` and the guidelines (plus the code it touches). Then a separate fresh reviewer subagent reviews the diff; valid findings go back to an implementer. The main session commits (one task = one commit), reports to Yura and waits for the go before the next task.
- **Per plan:** after a plan's last task, an independent reviewer reviews the **whole codebase on `main`**, not just the plan's diff (a per-task review only sees its own diff, so problems between tasks slip through). Its valid findings are fixed in their own PR before the next plan's first task.
- Disagree with a design or balance decision? Say so openly, with numbers or examples, before or while implementing.

## Code quality (required)

- **Final code**, written in small pieces; later work extends it instead of rewriting it.
- **DI everywhere:** VContainer constructor injection for managed code, World singletons/blobs/lookups for ECS systems. No service locators, no global state.
- **`static` only when strictly necessary** (framework requirements, `const`). Formulas are methods on rules singletons.
- **Names are short and informative:** `CalculateDamage`, `Location currentLocation`, `float2 targetPosition`. No `Manager`/`Helper`/`Util`/`Data`.
- **SOLID where possible.**

**Language: English only** in code, comments, identifiers, commit messages, PRs and all documents.
