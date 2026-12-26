# Agent docs split Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** approved by Yura (2026-12-14: "do it with the documents too"); plan reviewed (design reviewer, 2026-12-14) and fixed; Tasks 1 and 2 done on branch `agent-docs-split` (2026-12-14), PR #48 (merged after PR #47).

**Goal:** every implementer and reviewer reads a short core of the coding rules plus only the topics its work touches, and `CLAUDE.md` (loaded into every session and subagent) holds only what every agent needs.

**Architecture:** `docs/architecture/dots-guidelines.md` (133 KB, read whole by every agent today) becomes a core of the rules every code change needs, plus topic files in `docs/architecture/guidelines/`. Text moves **verbatim**: no rule is reworded, merged or dropped; only headings, the core's reading index, the old-numbers map (`guidelines/old-section-numbers.md`, kept out of the core so the core stays under 22 KB), short pointer lines and the cross-references are new. The coordinator-only parts of `CLAUDE.md` move verbatim to a new `docs/process.md`; what subagents need (the skills rule and implementer skills, `unity docs`, the editor bans, the test runner, where work runs) stays in `CLAUDE.md`.

**Tech Stack:** Markdown only; a throwaway Python check script (not committed).

**Spec:** Yura's ask of 2026-12-14 (`CLAUDE.md` and the guidelines are too big for agents; "do it with the documents too"), as relayed by the coordinator: a core of about 15–20 KB plus topic files, no rule lost, `CLAUDE.md` points agents at the core plus their topic, coordinator-only process to `docs/process.md`, Play Mode / console / editor-write bans stay in `CLAUDE.md`.

## Global Constraints

- English only. No rule text is reworded; a moved paragraph keeps every word except a rewritten cross-reference or a relative link fixed for its new folder. Pointer edits (a sentence that names where a rule or table now lives, such as "The table is a hint" or "(overrides below)") are allowed.
- Every rule lives in exactly one file (no copies to drift); the core may point at a topic file, never restate it.
- Core `dots-guidelines.md` at most 22 KB; each topic file at most 25 KB; `CLAUDE.md` a target of about 8 KB (nothing a subagent needs is cut to fit).
- The file name `docs/architecture/dots-guidelines.md` stays (old plans, agents, docs and about 30 code comments name it and its section numbers).
- Done plans in `docs/plans/` and code comments are not edited; their `section N` / `guidelines 4.x` references resolve through `guidelines/old-section-numbers.md` (linked from the core), which names, for each split section, where each bullet went by its first words.
- Another thread (branch `editor-play-save`) edits in parallel: the `CLAUDE.md` "Unity editor" block and "Test runner" bullet ("every PlayMode run" → "every PlayMode test run"), the guidelines' section 6 test-runner bullet (same words) and the `Pit.App` assembly bullet of section 2 (one sentence on `EditorSave/`). Both `CLAUDE.md` parts stay in `CLAUDE.md` word for word; when that PR merges first, this branch merges `main` and carries the two guidelines changes into `testing.md` and `structure.md`.
- Docs-only: no Unity test run applies (none pending).
- Yura's decision (2026-12-14, decision card "Named files as a minimum"): an implementer reads `docs/design/README.md` and the `docs/design/` files its task names, as a minimum, not the whole folder; a plan task names them, and the guidelines topics, on a `**Read:**` line. Task 2 writes it into the per-task bullet and the writing-plans override.

## Review Focus

1. A rule silently lost or duplicated in the move: the check script (Task 1 Step 3) lists zero missing, zero duplicated and zero unexplained new lines.
2. A cross-reference left pointing at an old number in a file this plan edits: the grep in Task 1 Step 4 returns nothing outside the old-numbers map.
3. An agent that reads only the core and its index rows misses a rule it needs: the index rows below were checked against where each rule lands (plan review finding 1).
4. A subagent loses a rule that was in `CLAUDE.md` and is now only in `docs/process.md`: the skills rule, the implementer skill rows, "Not for Pit", `unity docs`, the editor bans, the test runner and where work runs stay in `CLAUDE.md`.
5. The parallel `editor-play-save` change is lost on merge: Task 2 Step 5.

---

## File structure

| File | Holds (old section → place) |
|---|---|
| `docs/architecture/dots-guidelines.md` (core) | intro; new "How to read" index and a link to the old-numbers map; 3; 4.1; 4.2 bullets "Default", "No `Entities.ForEach`", "In `OnCreate`", "A system does one thing", "Structural changes", "Systems that move units", "A `FixedString`", "Gameplay math", "No static mutable state"; 4.3 bullets "All gameplay logic", "Our own subgroups" with the group tree, "Time", "Request entities are destroyed"; 4.4 bullets "One `World`", "`LocationId.Index`", "Location `i`", "Rules systems run over all locations"; 4.5 table rows "Do X" to "The request was invalid" and the Cradle priorities line; 7; 8; 9 |
| `guidelines/old-section-numbers.md` | the old-numbers map (no topic intro line: it holds no rule) |
| `guidelines/structure.md` | 2 (project tree, assembly rules, folder rule) |
| `guidelines/systems.md` | 1.1 (the Cradle → DOTS replacement table: no coroutines, `Initialized`, no polymorphic objects…); 4.2: "An entity that gets many components", "Logic over buffers or lookups", "`RequireForUpdate` ignores enabled bits", "Exception … `ColliderLibrarySystem`"; 4.3: "`SimTimestepSystem`", "Running state is never baked", "An entity created in a command buffer" |
| `guidelines/tick.md` | 4.3: kill credit, death outcomes, death, reentering, command order, test tools in the simulation, player state bootstrap, random draws, the appearance roll, swings, `LivingUnits`/`GroupReach` |
| `guidelines/locations-and-groups.md` | 4.4: cross-owner distance rule, hub and formation, cooldowns kept, fallen members and bodies |
| `guidelines/requests.md` | 4.2: "Requests are handled in an order", "A request that changes several buffers", "A deal"; 4.5 rows "can't be carried out yet", "The UI waits for a request's outcome", "UI → ECS" (under a repeated table header) |
| `guidelines/content.md` | 4.6 |
| `guidelines/items.md` | 4.7 |
| `guidelines/movement.md` | 4.8 |
| `guidelines/saving.md` | 4.9 |
| `guidelines/presentation-rules.md` | 1.2 (what we take from Cradle: UI windows, `ObservableData`); 5: frame loop, reads, watched location, missing singletons, scene and config, view pools, settings, filters, changed work only, selection and camera, debug panel, UI, input |
| `guidelines/views-and-maps.md` | 5: projection, map, painting, tile art, blends, village, prop fade, unit views, interpolation, sizes and picking, looks, frame player, swings and deaths, layers, loot, damage numbers |
| `guidelines/testing.md` | 6 without the timed tests |
| `guidelines/performance-tests.md` | 6: rendered frame time, "Timed tests" and their list |
| `docs/process.md` | `CLAUDE.md` "Process" bullets milestones, per task, reviewers + the review table, per plan, plan status, art flow; the coordinator rows of the skill table (brainstorming, writing plans, executing, milestone PR, dispatching); the Overrides list except "No git worktrees" (every agent needs it; it stays in `CLAUDE.md`, the list points at it). The "Visibility" bullet and the review row stay in `CLAUDE.md` (subagents list their skills and use the review skills; Task 2 review) |
| `CLAUDE.md` | intro; rules 1–13 (the read line and rule 12 point at the core and its index); one line pointing the main session at `docs/process.md`; "Where work runs"; "Test runner"; the disagree line; the skills rule with the implementer rows of the table (TDD, debugging, verification, `unity-cli`, `unity-pipeline`, `ui`/`ui-ugui`, maps/sprites, packages), "Not for Pit" and the line that subagents list the skills they used; `unity docs`; the "Unity editor" block word for word; code quality; language |

Each topic file starts with `# <Topic>` and one line: "Part of Pit's coding rules: read the core (`../dots-guidelines.md`) first; a rule lives in one file only." Moved paragraphs keep their order.

**The core's "How to read" index** (always: `CLAUDE.md` and the core; rows add up: every row the work matches, and the first row too whenever the work adds or changes a system; rows extended after the Task 1 review):

| The work | Also read |
|---|---|
| A new rules system, or a system order change | systems, tick, requests, testing (+ structure for a new folder or assembly) |
| Items, economy, the shop, crafting | items, requests, systems, locations-and-groups, tick, testing |
| Groups, death, Rejoin, the hub | locations-and-groups, tick, systems, requests, saving, testing |
| Content fields and bake checks | content, testing |
| Movement, AI, physics queries | movement, systems, tick, locations-and-groups, requests, testing, performance-tests |
| A save field | saving, structure (the `Pit.Save` assembly line), items (the equipment layout), locations-and-groups (fallen on load), testing (the state hasher) |
| Presentation: views, camera, looks | presentation-rules, views-and-maps, testing, + `presentation.md` for the part touched |
| A UI window, the bars, the group panel | presentation-rules, requests, items, content (presentation's content reads), structure, testing, + `presentation.md#ui` |
| Maps, tiles, map art | views-and-maps, content, testing, + `maps.md` |
| The debug panel, Quick start | presentation-rules, requests, structure, testing |
| A stress or frame-time test | performance-tests, testing, + `measurements.md` |
| A new file, folder or assembly | structure |
| A review | the files of the work it reviews, by the rows above |

---

### Task 1: Split the guidelines into a core and topic files

**Reviewers:** architecture, design

**Files:**
- Modify: `docs/architecture/dots-guidelines.md`
- Create: the 14 files under `docs/architecture/guidelines/` listed above
- Modify (pointers only): `CLAUDE.md` read line and rule 12; `README.md` and `docs/design/README.md` if needed (they name only the core, which stays); `docs/design/combat.md` (its "guidelines 4.8"); headers and section references of `docs/architecture/presentation.md`, `maps.md`, `measurements.md`, `balance-report.md`; `.claude/agents/*.md` (their "guidelines 4.x / section N" references); `docs/plans/roadmap.md` (its "section 4.4" tech-debt line).

- [ ] **Step 1:** Move each paragraph of the old file to its place in the table, verbatim, keeping the order inside each file. Old subsection headings become headings of the topic file. The two relative links `[presentation.md](presentation.md)` become `../presentation.md` where they move into `guidelines/`.
- [ ] **Step 2:** Rewrite every cross-reference in the moved text (`section 4.3`, `sections 5, 4.9`, `(4.1)`, `section 7.2`) to the file that now holds it (`[tick.md](guidelines/tick.md)` from the core, `[tick.md](tick.md)` between topics). Write the core's "How to read" index (rows above) and the old-numbers map in `guidelines/old-section-numbers.md`, linked from the core: 1.1 → systems, 1.2 → presentation-rules, 2 → structure; for 4.2, 4.3, 4.4, 4.5, 5 and 6 one row per destination naming its bullets by their first words (e.g. "4.2 'Requests are handled in an order', 'A request that changes several buffers', 'A deal' → requests"); 4.6 content; 4.7 items; 4.8 movement; 4.9 saving; 3, 4.1, 7, 8, 9 → core. The core's checklist line "Update this document" becomes "update the guidelines file that holds the rule".
- [ ] **Step 3: Lossless check.** A throwaway script reads the old file (`git show origin/main:docs/architecture/dots-guidelines.md`) and the new files, skips headings, blank lines, `---`, code-fence lines and table header/separator lines, strips every section reference and guidelines link from both sides before comparing, and reports (a) each old line found in zero or in more than one new file and (b) each new line not in the old file that is not a heading, the topic files' first line, a pointer line, the index or the old-numbers map. Expected: `missing 0, new 0`, and `duplicated` only the repeated 4.5 table header. Also `wc -c`: core ≤ 22 KB, each topic ≤ 25 KB.
- [ ] **Step 4:** Update the pointers named under Files. `grep -rnE "(sections?|guidelines'?) [1-9](\.[0-9])?\b|\([1-9]\.[0-9]\)" CLAUDE.md README.md docs/architecture docs/design .claude docs/plans/roadmap.md` returns only hits that name another document's own section or the old-numbers map.
- [ ] **Step 5: Commit** `docs: split the DOTS guidelines into a core and topic files (Docs split Task 1)`.

### Task 2: Move the coordinator's process out of CLAUDE.md

**Reviewers:** architecture, design

**Files:**
- Create: `docs/process.md`
- Modify: `CLAUDE.md`; `.claude/agents/pit-design-reviewer.md` (its "Plan status", "Rulings" and "Visibility" references); `docs/plans/roadmap.md` (its "the review table in `CLAUDE.md`"); `README.md` if it names a moved part.

- [ ] **Step 1:** Move verbatim to `docs/process.md` what the table lists for it. Header line: "For the main (coordinating) session. Implementers and reviewers need only `CLAUDE.md`, the guidelines and the files their task or agent file names."
- [ ] **Step 2:** In the per-task bullet, the implementer's reading becomes "the task, `docs/design/README.md` and the `docs/design/` files the task names, the guidelines core and the topic files the task names (both as a minimum: it opens more where its work leads)", tagged with Yura's decision of 2026-12-14; the writing-plans override adds: each task gets a `**Read:**` line naming its `docs/design/` files and guidelines topics, e.g. `**Read:** design combat.md, items-and-enhancement.md; guidelines systems, requests, items, testing`.
- [ ] **Step 3:** `CLAUDE.md` keeps what the table lists for it. Expected `wc -c CLAUDE.md` about 8 KB.
- [ ] **Step 4:** Repoint references: `grep -rn "CLAUDE.md" .claude docs/architecture docs/design README.md docs/plans/roadmap.md` — each hit names a part still in `CLAUDE.md` or now names `docs/process.md`.
- [ ] **Step 5:** Before the PR: `git fetch origin main`; if `editor-play-save` has merged, merge `origin/main`, keep its `CLAUDE.md` wording and carry its two guidelines sentences into `testing.md` and `structure.md`; rerun Task 1's check against the merged old file.
- [ ] **Step 6:** Plan Status line updated and an entry for this plan added to `docs/plans/roadmap.md`, as the last change. **Commit** `docs: move the coordinator's process to docs/process.md (Docs split Task 2)`.

Not in this plan (candidates for later, for Yura): `docs/design/interface-and-graphics.md` (91 KB), `docs/architecture/presentation.md` (94 KB) and `measurements.md` (110 KB, read by nobody by default). Expected saving: a typical task reads the core (about 20 KB) plus two to five topics, about 35–70 KB instead of 133 KB.
