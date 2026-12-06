# Skills in the development process: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides this plan adds to `CLAUDE.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** done (PR #13).

**Goal:** every session on Pit uses the superpowers and Unity skills that fit its work, says which ones it used, and follows Pit's own rules where a skill's default disagrees; the project gets `com.unity.pipeline` so agents can compile, run EditMode tests and read the console in Yura's open editor.

**Architecture:** no project-specific skill (Yura, 2026-12-06: the universal way first). `CLAUDE.md` gets a "Skills" section: the rule to check and invoke fitting skills, a hint table from process step to skill, the visibility rule, and the list of Pit overrides of skill defaults. The Unity Pipeline package is added with the Unity CLI on Yura's PC.

**Tech Stack:** superpowers skills, Unity skills (index `unity:using-unity`), Unity CLI on Yura's PC, `com.unity.pipeline`.

**Spec:** the design Yura approved in the thread "Update the development process with skills" (title in Russian) (2026-12-06), recorded below.

## Design (approved by Yura, 2026-12-06)

- **Approach:** option 1 of three. A step → skill hint table in `CLAUDE.md` (chosen); a Pit skill in `.claude/skills/` that encodes the whole cycle (rejected for now: Yura prefers the universal way while he learns the skills); plain superpowers with short overrides (rejected: its default runs all tasks without Yura's go).
- **Rule:** before any work, a session checks the available superpowers and Unity skills (Unity through the `unity:using-unity` index) and invokes every one that fits the work's context and meaning.
- **Visibility (Yura):** every thread says which skills it used: each report to Yura has a line `Скиллы: …`, each PR description has a "Skills used" section, and implementer and reviewer subagents list the skills they used in their reports.
- **Pit wins over skill defaults:** game design goes to `docs/design/` (not `docs/superpowers/specs/`); plans go to `docs/plans/`; no git worktrees (a second Unity project copy re-imports `Library`, and Yura's editor is open on `E:\MyProjects\Pit`); Yura's go after every task stays (overrides "continuous execution"); one task = one commit (the main session squashes an implementer's and its fix rounds' commits into one); milestones and the full-main review per plan stay.
- **`com.unity.pipeline`:** installed with `unity pipeline install`. In Yura's open editor agents only recompile, run EditMode tests and read the console. They never enter Play Mode there (it plays on Yura's own save) and never clear the console. PlayMode tests and screenshots stay in `tools/run-editmode-tests.ps1` with `-pitSaveDir`.
- **`unity docs`:** before using a Unity or DOTS API it is not sure of, an agent reads its page for the project's versions (`unity docs --content <Type.Member>`, `unity docs --package com.unity.entities --url`); a reviewer cites the page, not memory.

## Global Constraints

- English only in every file (`CLAUDE.md`, rule "Language").
- Yura's save is never touched by an agent's run (Plan 03 Global Constraints).
- Nothing in `Assets/` changes; the package task changes only `Packages/manifest.json` and `Packages/packages-lock.json`.

## Review Focus

1. A skill default that contradicts a numbered `CLAUDE.md` rule or the Process section and is not listed as overridden. → Task 2 reviewer checks every superpowers skill named in the table against `CLAUDE.md`.
2. An instruction that would let an agent enter Play Mode in Yura's editor (directly or through a Unity skill such as `craft-game-floors` or the CLI's play-mode verification loop). → Task 2 text.
3. The package breaks compilation or a test. → Task 1 runs the full EditMode suite.

---

### Task 1: add `com.unity.pipeline`

Runs on Yura's PC (`E:\MyProjects\Pit`) through Remote Control, on branch `claude/project-thread-rd4kff`.

**Files:**
- Modify: `Packages/manifest.json`, `Packages/packages-lock.json` (by the CLI)

- [ ] **Step 1:** `unity self-update --check --format json`; report a newer CLI to Yura instead of updating it.
- [ ] **Step 2:** with the Unity editor closed, `unity pipeline install --project-path E:\MyProjects\Pit`.
- [ ] **Step 3:** run the full EditMode suite: `tools/run-editmode-tests.ps1`. Expected: all tests pass, same count as on `main` before the change.
- [ ] **Step 4:** `git diff --stat` shows only the two package files.
- [ ] **Step 5:** commit `build: add the Unity Pipeline package for agent editor control`.

### Task 2: the Skills section in `CLAUDE.md`

**Files:**
- Modify: `CLAUDE.md` (new section `## Skills (required)` after `## Process (required)`)
- Modify: `docs/plans/roadmap.md` (the Process paragraph points to the new section)

- [ ] **Step 1:** write the section with four parts, from the Design above: the rule; the hint table (brainstorming → design talks and new mechanics, output to `docs/design/`; writing-plans → plans in `docs/plans/`; subagent-driven-development → executing a plan; test-driven-development → every implementer; systematic-debugging → a bug or a red test; requesting-code-review / receiving-code-review → reviews and their findings; verification-before-completion → before a commit, a report or "done"; finishing-a-development-branch → a milestone PR; dispatching-parallel-agents → the full-main review split by area; `unity-cli` (`unity docs`) → any unsure Unity or DOTS API; `unity-pipeline` → recompile, EditMode tests, console check; `ui` / `ui-uitk` → debug panel and UI windows; `create-tile-palette-or-rule-tiles`, `sprite-editor`, `manage-sprite-atlas` → maps, sprites and atlases; `unity-package-management` → adding packages); the visibility rule; the overrides list. Also name the Unity skills that do not fit Pit and why: `create-2d-physics`, `fix-3d-physics-collisions`, `initialize-ai-navigation` (Pit uses Unity Physics for DOTS and its own A*, rules 1 and 6).
- [ ] **Step 2:** fresh reviewer checks the text against `CLAUDE.md`, the Review Focus above, and the skills it names (the names must match the installed skills).
- [ ] **Step 3:** commit `docs: use superpowers and Unity skills in the process`.
