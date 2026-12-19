# Agent tooling Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task (Pit's overrides: `docs/process.md`). Steps use checkbox (`- [ ]`) syntax for tracking.

**Status:** Task 1 done (cloud, 2026-12-19); Tasks 2–4 next, on Yura's PC through Remote Control (Unity needed); Task 5 only if Yura says yes to CI.

**Goal:** cheaper agent work and checks a machine does instead of words: a model per kind of agent work, a code formatter and Roslyn analyzers, and a screenshot tour that lets an agent see the game.

**Architecture:** process rule for models (docs); `.editorconfig` read by `dotnet format` through a `tools/` script on the Unity-generated project files; Roslyn analyzer DLLs labelled `RoslynAnalyzer` with a `Default.ruleset` in the Unity compile; PlayMode tests in their own category that drive the real game through `GameScenes` and the UI's input actions and write PNGs into `TestResults/screenshots/`, run by `tools/run-editmode-tests.ps1 -Screenshots` with the editor closed.

**Tech Stack:** Unity 6000.6.11f1, Unity Test Framework 1.8, .NET SDK `dotnet format`, Microsoft.Unity.Analyzers (NuGet), PowerShell.

**Spec:** Yura's answers in the project thread "Провести аудит проекта Pit" (2026-12-19): "Модели — сделай как предложил", "Линтер и форматтер вместо слов — сделай как предложил", "Инструмент запуска игры со скриншотами для агентов — делай"; the proposals are in the project audit report (`reviews/2026-12-19-project-audit.md`, project files) and the thread.

## Global Constraints

- English only in code, comments, docs and commits; Pit's code rules (`CLAUDE.md`, `docs/architecture/dots-guidelines.md`) stay; the formatter and analyzers check them, they do not replace them.
- No Play Mode, PlayMode tests or screenshot tours in Yura's open editor: they run only through `tools/run-editmode-tests.ps1` (it passes `-pitSaveDir`), editor closed (`CLAUDE.md` "Unity editor").
- Nothing installed on Yura's PC without his OK in the thread (the .NET SDK for `dotnet format` included).
- The formatter's first pass is its own commit with whitespace and style only, no rename and no behavior change.
- One task = one commit with its tests green; Yura's go once per milestone (`docs/process.md`).

## Review Focus

- The existing code meets a new rule: the formatter or an analyzer flags hundreds of lines. Expect the first pass to touch many files once and every later run to report nothing.
- An analyzer rule that fights a DOTS pattern (`partial struct : ISystem`, `ref` lookups, source-generated code): it must be off for Pit, not suppressed line by line.
- A screenshot taken in batchmode comes out black or without the UI (Screen Space Overlay canvases are not in a camera render): Task 4's first step proves the capture method on one window before the tour is written.
- A tour left in a normal PlayMode run would slow every run and write files: tours run only when asked.
- A tour that depends on the content's names or counts breaks when the content plan adds classes and items: it finds things by kind (the first class, the first location), as `QuickStart` does.

---

### Task 1: Models by kind of agent work (cloud, docs) — done

**Files:** Modify: `docs/process.md`

- [x] Add "Models (Yura, 2026-12-19)" to `docs/process.md`: Opus (the agent files' `model: opus` and the session model) for code implementers, the architecture, performance and UI reviewers, the whole-`main` review and plan writing; Sonnet (the Agent call's `model: sonnet`) for a fix-loop re-review, the design reviewer on a docs-only or content-only diff, a content-only or docs-moving implementer, and searches (`Explore`); Fable only when Yura asks for it.
- [x] Commit: `docs: a model per kind of agent work`.

### Task 2: Formatter (`.editorconfig` and `tools/format.ps1`)

**Files:** Create: `.editorconfig`, `tools/format.ps1`. Modify: every `.cs` the first pass changes (its own commit), `docs/architecture/guidelines/structure.md` (one line: the format rules live in `.editorconfig`, checked by `tools/format.ps1`), `CLAUDE.md` (Code quality: run `tools/format.ps1` before a commit).

**Interfaces:** Produces `tools/format.ps1 [-Check]`: without `-Check` formats; with it exits 1 and lists the files that would change.

- [ ] **Step 1:** Ask Yura in the report before installing anything: `dotnet --list-sdks` on the PC; if no SDK 8 or newer, stop and ask him to install it (or OK its install).
- [ ] **Step 2:** Write `.editorconfig` from the code as it is (measure it, don't invent): 4 spaces, CRLF or LF as `.gitattributes` says (LF), Allman braces, `using` order (System first), `var` where the type is apparent, private fields `_camelCase`, constants and statics PascalCase, interfaces `I` prefix; naming rules at `warning`, formatting rules for `dotnet format`.
- [ ] **Step 3:** Write `tools/format.ps1`: regenerate the project files if missing (the editor's "Regenerate project files" or `-executeMethod` is not allowed in Yura's editor: use the `.csproj` files Unity already wrote; if absent, say so and stop), run `dotnet format whitespace` and `dotnet format style --severity warn` on each `Pit.*.csproj` (not packages' projects), `--verify-no-changes` with `-Check`.
- [ ] **Step 4:** Run `tools/format.ps1 -Check` on `main`: record the count of files it flags in the report.
- [ ] **Step 5:** Run `tools/format.ps1`, then recompile in the open editor (`script recompile`) and run the EditMode suite (`test run --mode editor`): green, same count as before (3284 passed, 1 skipped on 2026-12-19). Commit the reformat alone: `style: first pass of tools/format.ps1`.
- [ ] **Step 6:** `tools/format.ps1 -Check` reports nothing. Commit `.editorconfig`, the script and the doc lines: `tools: code formatter and its rules`.

### Task 3: Roslyn analyzers

**Files:** Create: `Assets/_Pit/Analyzers/Microsoft.Unity.Analyzers.dll` (+ `.meta` with the `RoslynAnalyzer` label, Editor and Standalone off), `Assets/Default.ruleset`. Modify: code the analyzers flag, `docs/architecture/guidelines/structure.md` (which analyzers run and where their rules are set).

- [ ] **Step 1:** Read Unity's pages for the locked version (cite the URLs): install an existing analyzer, rule set files, analyzer scope (`docs.unity3d.com/6000.x/Documentation/Manual/install-existing-analyzer.html`, `ruleset-files.html`, `analyzer-scope-and-diagnostics.html`).
- [ ] **Step 2:** Add the latest Microsoft.Unity.Analyzers DLL from its NuGet package (`analyzers/dotnet/cs`), labelled as the page says, at a folder whose scope covers every `Pit.*` assembly.
- [ ] **Step 3:** `Assets/Default.ruleset`: the Unity analyzers at their defaults, plus `IDE`/`CA` rules that match Pit's written rules and need no custom code, each as `Warning`; any rule that fights DOTS or VContainer patterns set to `None` with a comment why.
- [ ] **Step 4:** `script recompile`, `console get`: list every analyzer warning in Pit's assemblies; fix them (or turn the rule off in the ruleset with a reason); recompile until the console shows none from Pit's code.
- [ ] **Step 5:** EditMode suite green. Commit: `tools: Roslyn analyzers in the compile`.

### Task 4: Screenshot tour

**Files:** Create: `Assets/_Pit/Tests/PlayMode/ScreenshotTour.cs`. Modify: `tools/run-editmode-tests.ps1` (a `-Screenshots` switch), `docs/architecture/guidelines/testing.md` (the tour: what it shows, how to run it, where the pictures go), `CLAUDE.md` ("Unity editor": the tour runs only through the script, editor closed), `.claude/agents/pit-ui-reviewer.md` (look at the tour's pictures when the task attaches them), `docs/process.md` (a milestone that changes what the screen shows attaches a tour run).

**Interfaces:**
- Consumes: `GameScenes` (`Load`, `StartFresh`, `NextTick`, `Container`), the input actions the `UiSmokeTests` drive, the Debug window's Quick start.
- Produces: `tools/run-editmode-tests.ps1 -Screenshots` → `TestResults/screenshots/<NN>-<name>.png` at 1920×1080, one per stop, and the list printed; the tour's tests are `[Explicit]` and `[Category("Screenshots")]`, so a normal PlayMode run never takes them.

- [ ] **Step 1 (spike):** In a throwaway test, open the inventory in the real game and take the frame with `ScreenCapture.CaptureScreenshotAsTexture()` after `WaitForEndOfFrame` in the script's batchmode PlayMode run. Expected: the window is in the picture. If the picture is black or has no UI, try the next method (a `Camera` render with the canvases switched to Screen Space Camera for the shot only); keep the first that works and say which in the report.
- [ ] **Step 2:** The tour, one `[UnityTest]` per stop, each starting from `StartFresh` with the game at 1920×1080: `01-field-fight` (Quick start, the group fighting for 5 s), `02-village` (the hub view), `03-inventory`, `04-skills`, `05-stats`, `06-groups`, `07-quests`, `08-stash`, `09-shop`, `10-forge`, `11-tavern`, `12-settings`, `13-debug`. Each asserts its window is open (or the field has a living member) before the shot, and that the PNG exists and is not one flat color.
- [ ] **Step 3:** `-Screenshots` in the script: runs `-testPlatform PlayMode -testCategory Screenshots` (check with Unity Test Framework 1.8's docs that the category filter runs `[Explicit]` tests; if not, use `-testFilter` with the tour's class), empties `TestResults/screenshots/` first, prints each file written.
- [ ] **Step 4:** Run the tour (editor closed): 13 pictures; the cloud session stages them and looks at each. Normal `-Platform PlayMode` run: 35 passed, the tour not run.
- [ ] **Step 5:** Docs lines above. Commit: `tools: a screenshot tour for agents`.

### Task 5 (only with Yura's yes): CI on pull requests

Decided after Yura's answer on CI for the private repository. If yes: a GitHub Actions workflow on Linux (GameCI test runner, a cached `Library`), compile and EditMode on a PR to `main` when it is opened or marked ready and on demand, not on every push, plus `tools/format.ps1 -Check`; the Unity licence from repository secrets. Its first step is to prove the Personal licence activates on the runner; if it can't, the task stops and says so.
