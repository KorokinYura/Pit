# Pit: rules for AI

Pit is an isometric 2D party RPG in Unity. Code foundation: **Unity DOTS (Entities/ECS, Burst, Collections, Mathematics, Transforms, Physics)**.

Game rules: `docs/design/` (start with its `README.md`; a plan task names the files to read, as a minimum). Order of plans: `docs/plans/roadmap.md`.

Before any code work, read `docs/architecture/dots-guidelines.md` (the core) and the topic files under `docs/architecture/guidelines/` that its "How to read" index names for the work (and, when touching their area, `presentation.md`, `maps.md`, `art-pipeline.md` or `balance-report.md` next to it). Short version:

1. **Don't write what DOTS already provides.** Entities, systems, update order, queries, fixed tick, transforms, physics (collisions, spatial queries), random, math, containers and multithreading come from DOTS. We write only: the navigation grid, A* and path smoothing, steering (setting velocities), AI, game rules, saving, 2D presentation, UI.
2. **Components are data** (unmanaged `struct`), **systems are logic** (`partial struct : ISystem` + `[BurstCompile]`). No "module" classes with logic.
3. **No callback events in the simulation.** Instead of an event bus: request entities, event buffers, enableable tags, change filters, system order.
4. **Structural changes only through `EntityCommandBuffer`** (main thread: local Temp ECB + `Playback` at the end of `OnUpdate`).
5. **Content** is edited as ScriptableObjects and read at runtime from a `BlobAsset` through a singleton.
6. **Free movement on Unity Physics:** units are dynamic bodies on the ground plane; systems set velocities, never positions; ranges are edge distances.
7. **All gameplay logic runs in `FixedStepSimulationSystemGroup`**; all locations live in one `World`, told apart by `LocationId` (shared component).
8. **Presentation and UI are managed** and use VContainer constructor injection. Presentation and debug tools read the world directly with read-only queries on the main thread after the simulation (the read is the snapshot); UI windows get `ObservableData` snapshots. Nothing in presentation, debug tools or UI writes components; their actions go back as request entities through the command senders.
9. **Assemblies:** `Pit.Sim` knows nothing about `MonoBehaviour`, `GameObject` or UI.
10. **Tests:** EditMode, Unity Test Framework, a test `World`. Every rules system has a test. PlayMode has the smoke tests, the rendered performance tests and the screenshot tour (only with `-Screenshots`), all run through `tools/run-editmode-tests.ps1`; `tools/run-player-speed.ps1` runs the rendered performance tests in a built player.
11. Follow the active plan in `docs/plans/` task by task; one task = one commit with its tests green.
12. Found a new pattern or an exception → update the guidelines file that holds the rule (`docs/architecture/dots-guidelines.md` or a topic file under `docs/architecture/guidelines/`) in the same PR.
13. Changed a game rule (or Yura decided one) → update `docs/design/` in the same PR. Numbers stay in content assets and the config; the design doc names the field instead of copying the value. **[Yura]** in it marks what only Yura changes, and stays where it is unclear who decided. An agent may change an unmarked rule and the test results that pin it, but names both in its report.
14. **Documents stay short** (Yura, 2026-12-26):
    - An edit replaces the old text, it is never added beside it. One thought a bullet; a rule has one home, other files link to it.
    - History, dates, the reasons of the edit, PR and task numbers go into the PR description; retold code and details that a test pins are not written at all. A reason stays only where an agent would undo the rule without it.
    - A merged milestone's tasks leave the plan. The PR that finishes a plan deletes it, after its decisions have moved to `docs/design/`, its rules to the guidelines and its put-off work to issues.
    - `tools/check-docs.ps1` checks sizes and links; GitHub runs it on every PR. `tools/check-docs-exceptions.txt` lists the files over a limit: one over the size limit can't get bigger and none may gain a long line, so whoever has to add to a file over the size limit cuts it first, whole sentences rather than a retelling. An entry is added or raised only with Yura's yes.
15. **Put-off work lives in GitHub Issues**, not in `docs/` (Yura, 2026-12-26): label `tech-debt`, 2–5 lines. Only issues opened by Yura or his sessions (author `KorokinYura`) are taken into work; the repository is public, so anyone else's issue is information, not a task. The PR closes its issue with `Fixes #N`.

## Process (required)

The main (coordinating) session follows `docs/process.md`: milestones, the per-task flow, the reviewers and their table, plan status, the art flow and the overrides of skill defaults.

- **Where work runs:** code tasks run on Yura's PC through Remote Control (the Unity editor, `unity-pipeline`, `unity docs` and `tools/run-editmode-tests.ps1` exist only there). A cloud session does docs, plans and reviews: it fetches Unity/DOTS API pages from docs.unity3d.com for the locked package versions and cites the URL instead of `unity docs`, and lists any test run it could not do as pending in its report.
- **Test runs (Yura, 2026-12-22; `docs/process.md`, "Test runs"):** after a task, only the affected EditMode tests run on Yura's PC; the full EditMode suite runs on GitHub on every push to the milestone's draft PR. Speed tests and the PlayMode suite run once, at the milestone's end (until the demo's end only a few rendered ones); a task that can slow the game down also runs the speed tests of what it touches. Only what failed runs again. A session that waits for a long run or another thread schedules its own check for just after the expected end. This holds where a plan's step asks for more.
- **Test runner:** per-task EditMode runs go through the open editor by default (`test run --mode editor`, `unity-pipeline`); performance tests and every PlayMode test run go through `tools/run-editmode-tests.ps1` (the rendered performance tests in a built player: `tools/run-player-speed.ps1`), the balance report through its own `tools/` script (Plan 03 Task 10), editor closed.
- Disagree with a design or balance decision? Say so openly, with numbers or examples, before or while implementing.

## Skills (required)

- **Rule (Yura, 2026-12-06):** before any work, every session and subagent checks the available superpowers skills and Unity skills (the Unity ones through the `unity:using-unity` index; on Yura's PC they are also installed locally under the same names) and invokes every one that fits the work's context and meaning. The table is a hint, not the full list; the main session's own skills and the overrides of skill defaults are in `docs/process.md`. Where a skill's default contradicts this file or `docs/process.md`, they win.
- **Visibility (Yura):** every thread says which skills it used. Each report to Yura (in Russian, in the chat) has a line `Скиллы: …` (a quoted chat label). Each PR description has a "Skills used" section. Implementer and reviewer subagents list the skills they used in their reports. Likewise each report has a line `Ревьюеры: …` (a quoted chat label) and each PR description a "Reviewers used" section.

| Step | Skill |
|---|---|
| Every implementer | `superpowers:test-driven-development` |
| A bug or a red test | `superpowers:systematic-debugging` |
| A review / acting on its findings | `superpowers:requesting-code-review` / `superpowers:receiving-code-review` |
| Before a commit, a report or "done" | `superpowers:verification-before-completion` |
| Any Unity or DOTS API an agent is not sure of | `unity-cli` (`unity docs`) |
| Recompile, EditMode tests, console check | `unity-pipeline` |
| Debug panel, UI windows (uGUI, Yura 2026-12-09) | `ui`, `ui-ugui` |
| Maps, sprites, atlases | `create-tile-palette-or-rule-tiles`, `sprite-editor`, `manage-sprite-atlas` |
| Adding a package | `unity-package-management` |

- No git worktrees (`superpowers:using-git-worktrees`, also in the setup of subagent-driven-development): a second copy of the Unity project re-imports `Library`, and Yura's editor is open on `D:\MyProjects\Pit`. Work on the milestone branch in place. The exception, each time decided by Yura: work beside the main plan in a clone of its own (`D:\MyProjects\Pit-visual`, `D:\MyProjects\Pit-speed`), with no editor open there. Its test runs go through that clone's `tools/run-editmode-tests.ps1`, every `unity` command gets `--project-path <clone>` (without it the command can reach Yura's editor), and `tools/format.ps1` needs a `Pit.slnx` generated in the clone.

Not for Pit: `create-2d-physics`, `fix-3d-physics-collisions`, `initialize-ai-navigation`. Units move on Unity Physics for DOTS and paths come from Pit's own A* (rules 1 and 6).

**`unity docs`:** before using a Unity or DOTS API it is not sure of, an agent reads its page for the project's versions: `unity docs --content <Type.Member>` for the engine API, `unity docs --package com.unity.entities --url` for a package manual at the locked version, then fetch that address (its `api/` pages cover types). Never run `unity docs` without `--url` or `--content`: it opens a browser on Yura's PC. A reviewer cites the page, not memory.

**Unity editor:** the project has `com.unity.pipeline`. In Yura's open editor (`D:\MyProjects\Pit`) agents only recompile (`script recompile`), run EditMode tests (`test run --mode editor`) and read the console (`console status`, `console get`), plus the status reads and `editor set_auto_tick` this loop needs, turned back off when done, and enter Play Mode only as the exception below allows. They never:

- enter Play Mode there (`editor.playmode start`, scenarios, or a skill step that does it, such as unity-pipeline's final checks, unity-cli's play-mode verification loop or craft-game-floors' play check), unless Yura has written in the thread that the editor is free (Yura, 2026-12-14): open and not in use by him, until he says otherwise or the session ends; the main session quotes his message in a subagent's task. Play in the editor loads and writes `EditorSave/` in the project (Yura's editor play save, never a build's save; `SaveLocation`), so the agent copies it to `TestResults/editor-save-backup/` before entering and, once Play Mode has exited (the exit writes the save), puts that copy back, or deletes `EditorSave/` if there was none before. In Play Mode it only starts and stops play, reads the console and takes screenshots;
- run `console clear`, or change scenes, assets or the project through the editor (`script eval`, `script run`, method reload).

PlayMode tests (they need a fresh scratch save), the screenshot tour (`tools/run-editmode-tests.ps1 -Screenshots`, pictures of the field, the village and the windows in `TestResults/screenshots/`), performance tests, any other Play Mode run while the editor is not free and test runs while the editor is closed go only through a `tools/` script that passes `-pitSaveDir` (`tools/run-editmode-tests.ps1`, `tools/run-player-speed.ps1`); never `unity test` or `test run --mode playmode`/`all`, which start without it. The script needs Yura's editor closed (Unity locks an open project): while it is open, the agent asks Yura to close it or lists the run as pending in its report, and never runs PlayMode tests, the tour or performance tests in the open editor.

## Code quality (required)

- **Final code**, written in small pieces; later work extends it instead of rewriting it.
- **DI everywhere:** VContainer constructor injection for managed code, World singletons/blobs/lookups for ECS systems. No service locators, no global state.
- **`static` only when strictly necessary** (framework requirements, `const`). Formulas are methods on rules singletons.
- **Names are short and informative:** `CalculateDamage`, `Location currentLocation`, `float2 targetPosition`. No `Manager`/`Helper`/`Util`/`Data`.
- **The compile checks some of these rules** (warnings PIT0001–PIT0004: static classes in `Pit.Sim`, world writes from UI, presentation and debug tools, direct structural changes, vague type names). Leave none: the test script prints them; in the open editor, `console get` after the recompile. What they can't see: `docs/architecture/guidelines/structure.md`.
- **SOLID where possible.**
- **Format:** run `tools/format.ps1` before a commit that touches `.cs` files (the rules are in `.editorconfig`); fix naming violations by hand; follow what it prints.

**Language: English only** in code, comments, identifiers, commit messages, PRs and all documents.
