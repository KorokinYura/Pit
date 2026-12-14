# Pit: rules for AI

Pit is an isometric 2D party RPG in Unity. Code foundation: **Unity DOTS (Entities/ECS, Burst, Collections, Mathematics, Transforms, Physics)**.

Game rules: `docs/design/` (start with its `README.md`). Order of plans: `docs/plans/roadmap.md`.

Before any code work, read `docs/architecture/dots-guidelines.md` (and, when touching their area, `presentation.md`, `maps.md` or `balance-report.md` next to it). Short version:

1. **Don't write what DOTS already provides.** Entities, systems, update order, queries, fixed tick, transforms, physics (collisions, spatial queries), random, math, containers and multithreading come from DOTS. We write only: the navigation grid, A* and path smoothing, steering (setting velocities), AI, game rules, saving, 2D presentation, UI.
2. **Components are data** (unmanaged `struct`), **systems are logic** (`partial struct : ISystem` + `[BurstCompile]`). No "module" classes with logic.
3. **No callback events in the simulation.** Instead of an event bus: request entities, event buffers, enableable tags, change filters, system order.
4. **Structural changes only through `EntityCommandBuffer`** (main thread: local Temp ECB + `Playback` at the end of `OnUpdate`).
5. **Content** is edited as ScriptableObjects and read at runtime from a `BlobAsset` through a singleton.
6. **Free movement on Unity Physics:** units are dynamic bodies on the ground plane; systems set velocities, never positions; ranges are edge distances.
7. **All gameplay logic runs in `FixedStepSimulationSystemGroup`**; all locations live in one `World`, told apart by `LocationId` (shared component).
8. **Presentation and UI are managed** and use VContainer constructor injection. Presentation and debug tools read the world directly with read-only queries on the main thread after the simulation (the read is the snapshot); UI windows get `ObservableData` snapshots. Nothing in presentation, debug tools or UI writes components; their actions go back as request entities through the command senders.
9. **Assemblies:** `Pit.Sim` knows nothing about `MonoBehaviour`, `GameObject` or UI.
10. **Tests:** EditMode, Unity Test Framework, a test `World`. Every rules system has a test. PlayMode has the slice smoke test and the rendered performance test, both run through `tools/run-editmode-tests.ps1`.
11. Follow the active plan in `docs/plans/` task by task; one task = one commit with its tests green.
12. Found a new pattern or an exception → update `docs/architecture/dots-guidelines.md` in the same PR.
13. Changed a game rule (or Yura decided one) → update `docs/design/` in the same PR. Numbers stay in content assets and the config; the design doc names the field instead of copying the value.

## Process (required)

- **Milestones (Yura, 2026-12-04):** a plan is split into milestones of 3–6 tasks, each with a result Yura can see (for example "units are visible and walk"). Each milestone is its own branch and PR to `main`, merged when its tests are green and the whole PR has been reviewed. One commit per task stays. A new milestone may start in a fresh session that reads the plan, `docs/design/`, the guidelines and the previous milestone's PR.
- **Per task (Yura, 2026-12-04):** the main session only coordinates. A fresh implementer subagent implements the task and runs its tests, reading only the task, `docs/design/` and the guidelines (plus the area doc of what it touches, the skills it invokes and the code it touches). Then fresh reviewer subagents, one per role the review table names, review the diff; valid findings go back to an implementer. The main session commits (one task = one commit), reports to Yura and waits for the go before the next task.
- **Reviewers (Yura, 2026-12-06):** the project agents `pit-architecture-reviewer`, `pit-design-reviewer`, `pit-performance-reviewer` and `pit-ui-reviewer` (`.claude/agents/`; the table and `**Reviewers:**` lines use the middle word) replace subagent-driven-development's general-purpose task reviewer: each gets the skill's task-review prompt and adds its lens. Reviewers of one task may run in parallel. A plan task's `**Reviewers:**` line overrides the table. A milestone's whole-PR review uses the table on the whole diff (the union of the roles its tasks touched). A fix-loop re-review is run by the reviewer(s) whose findings were fixed (coordinator, 2026-12-07). A session that does not list the agents dispatches a general-purpose reviewer on `opus` (or a cheaper model for a small re-review) with the agent file's body prepended to its prompt and told it is read-only.

| The diff touches | Reviewers |
|---|---|
| Systems, components or content in `Pit.Sim`/`Pit.Authoring` | architecture, design |
| Movement, AI, physics queries, combat, presentation sync, a stress test | also performance |
| `Presentation/`, `DevTools/`, `Save/`, `App/`, `Commands/` | architecture (+ design if it shows or changes a game rule) |
| `UI/`, a window, the bottom bar or the group panel | architecture, ui (+ design if it shows or changes a game rule) |
| Docs only | design |
| Anything else (only `Tests/` or `tools/`) | architecture |
| Whole-`main` review per plan | all |

- **Per plan:** after a plan's last task, independent reviewers of every role, split by area and run in parallel, review the **whole codebase on `main`**, not just the plan's diff (a per-task review only sees its own diff, so problems between tasks slip through). Their valid findings are fixed in their own PR before the next plan's first task.
- **Plan status:** it lives in the plan's `**Status:**` line and in `docs/plans/roadmap.md`; the main session updates both in the milestone's PR, as its last change before merge.
- **Where work runs:** code tasks run on Yura's PC through Remote Control (the Unity editor, `unity-pipeline`, `unity docs` and `tools/run-editmode-tests.ps1` exist only there). A cloud session does docs, plans and reviews: it fetches Unity/DOTS API pages from docs.unity3d.com for the locked package versions and cites the URL instead of `unity docs`, and lists any test run it could not do as pending in its report.
- **Art flow (Yura, 2026-12-09):** a cloud session may draw art with a generator in the project files' `art/units/` folder (outside the repo) and push the PNGs and manifests on its own `<milestone branch>-art` branch; the PC Remote Control session merges that branch into the milestone branch and imports the art as the task's commit. The art commit and the merge are the exception to "one task = one commit".
- **Test runner:** per-task EditMode runs go through the open editor by default (`test run --mode editor`, `unity-pipeline`); performance tests and every PlayMode test run go through `tools/run-editmode-tests.ps1`, the balance report through its own `tools/` script (Plan 03 Task 10), editor closed.
- Disagree with a design or balance decision? Say so openly, with numbers or examples, before or while implementing.

## Skills (required)

- **Rule (Yura, 2026-12-06):** before any work, every session and subagent checks the available superpowers skills and Unity skills (the Unity ones through the `unity:using-unity` index; on Yura's PC they are also installed locally under the same names) and invokes every one that fits the work's context and meaning. The table is a hint, not the full list. Where a skill's default contradicts this file, this file wins (overrides below).
- **Visibility (Yura):** every thread says which skills it used. Each report to Yura (in Russian, in the chat) has a line `Скиллы: …` (a quoted chat label). Each PR description has a "Skills used" section. Implementer and reviewer subagents list the skills they used in their reports. Likewise each report has a line `Ревьюеры: …` (a quoted chat label) and each PR description a "Reviewers used" section.

| Step | Skill |
|---|---|
| Design talks, a new mechanic or rule (output to `docs/design/`) | `superpowers:brainstorming` |
| Writing a plan (into `docs/plans/`) | `superpowers:writing-plans` |
| Executing a plan | `superpowers:subagent-driven-development` |
| Every implementer | `superpowers:test-driven-development` |
| A bug or a red test | `superpowers:systematic-debugging` |
| A review / acting on its findings | `superpowers:requesting-code-review` / `superpowers:receiving-code-review` |
| Before a commit, a report or "done" | `superpowers:verification-before-completion` |
| A milestone PR | `superpowers:finishing-a-development-branch` |
| The whole-`main` review per plan, split by area | `superpowers:dispatching-parallel-agents` |
| Any Unity or DOTS API an agent is not sure of | `unity-cli` (`unity docs`) |
| Recompile, EditMode tests, console check | `unity-pipeline` |
| Debug panel, UI windows (uGUI, Yura 2026-12-09) | `ui`, `ui-ugui` |
| Maps, sprites, atlases | `create-tile-palette-or-rule-tiles`, `sprite-editor`, `manage-sprite-atlas` |
| Adding a package | `unity-package-management` |

Not for Pit: `create-2d-physics`, `fix-3d-physics-collisions`, `initialize-ai-navigation`. Units move on Unity Physics for DOTS and paths come from Pit's own A* (rules 1 and 6).

**`unity docs`:** before using a Unity or DOTS API it is not sure of, an agent reads its page for the project's versions: `unity docs --content <Type.Member>` for the engine API, `unity docs --package com.unity.entities --url` for a package manual at the locked version, then fetch that address (its `api/` pages cover types). Never run `unity docs` without `--url` or `--content`: it opens a browser on Yura's PC. A reviewer cites the page, not memory.

**Unity editor:** the project has `com.unity.pipeline`. In Yura's open editor (`E:\MyProjects\Pit`) agents only recompile (`script recompile`), run EditMode tests (`test run --mode editor`) and read the console (`console status`, `console get`), plus the status reads and `editor set_auto_tick` this loop needs, turned back off when done, and enter Play Mode only as the exception below allows. They never:

- enter Play Mode there (`editor.playmode start`, scenarios, or a skill step that does it, such as unity-pipeline's final checks, unity-cli's play-mode verification loop or craft-game-floors' play check), unless Yura has written in the thread that the editor is free (Yura, 2026-12-14): open and not in use by him, until he says otherwise or the session ends; the main session quotes his message in a subagent's task. Play in the editor loads and writes `EditorSave/` in the project (Yura's editor play save, never a build's save; `SaveLocation`), so the agent copies it to `TestResults/editor-save-backup/` before entering and, once Play Mode has exited (the exit writes the save), puts that copy back, or deletes `EditorSave/` if there was none before. In Play Mode it only starts and stops play, reads the console and takes screenshots;
- run `console clear`, or change scenes, assets or the project through the editor (`script eval`, `script run`, method reload).

PlayMode tests (they need a fresh scratch save), performance tests, any other Play Mode run while the editor is not free and test runs while the editor is closed go only through a `tools/` script that passes `-pitSaveDir` (`tools/run-editmode-tests.ps1`); never `unity test` or `test run --mode playmode`/`all`, which start without it. The script needs Yura's editor closed (Unity locks an open project): while it is open, the agent asks Yura to close it or lists the run as pending in its report, and never runs PlayMode or performance tests in the open editor.

**Overrides (Pit wins over skill defaults):**
- A plan header written with `superpowers:writing-plans` names only `superpowers:subagent-driven-development` (the main session only coordinates); each task gets a `**Reviewers:**` line from the review table, e.g. `**Reviewers:** architecture, design`.
- Designs go to `docs/design/`, not `docs/superpowers/specs/`; plans go to `docs/plans/`, not `docs/superpowers/plans/`.
- No git worktrees (`superpowers:using-git-worktrees`, also in the setup of subagent-driven-development): a second copy of the Unity project re-imports `Library`, and Yura's editor is open on `E:\MyProjects\Pit`. Work on the milestone branch in place.
- Yura's go after every task stays: it overrides subagent-driven-development's continuous execution. The main session reports after each task and waits.
- One task = one commit: the subagent-driven-development implementer commits itself, so the main session squashes the task's commits (implementer and fix rounds) into one before reporting. The fixes from a milestone's whole-PR review (subagent-driven-development's final review fix wave) land as one separate commit `fix: milestone review findings`, reported to Yura like a task.
- Milestones and reviews stay as in Process: each milestone ends in a PR to `main` (finishing-a-development-branch's PR option, never a local merge), and after a plan's last task the whole-`main` review still runs.
- Rulings: subagent-driven-development's "rulings, not stalls", its preflight rulings and parking a finding at the fix-loop cap cover only code-level choices. A design, balance or plan conflict goes to Yura in the task report (say so openly), and every `Ruling:` or parked line from the ledger is listed in that report.

## Code quality (required)

- **Final code**, written in small pieces; later work extends it instead of rewriting it.
- **DI everywhere:** VContainer constructor injection for managed code, World singletons/blobs/lookups for ECS systems. No service locators, no global state.
- **`static` only when strictly necessary** (framework requirements, `const`). Formulas are methods on rules singletons.
- **Names are short and informative:** `CalculateDamage`, `Location currentLocation`, `float2 targetPosition`. No `Manager`/`Helper`/`Util`/`Data`.
- **SOLID where possible.**

**Language: English only** in code, comments, identifiers, commit messages, PRs and all documents.
