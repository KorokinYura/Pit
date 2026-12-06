# Specialised reviewer agents: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** in progress (one task, one PR).

**Goal:** every task review and every whole-`main` review is done by reviewers that each look through one fixed lens (clean code and architecture, game design and its docs, performance), chosen by a fixed table from what the diff touches, so that tasks are done correctly, the code stays clean and `docs/design/` is always current.

**Architecture:** project subagents in `.claude/agents/` (Claude Code reads them on Yura's PC and in cloud sessions; a file's body is the agent's system prompt, its `description` drives automatic choice). `CLAUDE.md` gets the deterministic table "what the diff touches → required reviewers", the `Reviewers:` line for plan tasks, an override of subagent-driven-development's general-purpose task reviewer, and the visibility line. Docs and agent definitions only; no game code.

**Tech Stack:** Claude Code project subagents (format: https://code.claude.com/docs/en/sub-agents), superpowers skills.

**Spec:** the design Yura approved in this thread (2026-12-06), recorded below.

## Design (approved by Yura, 2026-12-06)

- **Why (Yura):** "tasks done correctly, clean code, game documentation always current"; reviewers should be used by context, not depending on the coordinator remembering.
- **Approach A (chosen):** agent files in `.claude/agents/` plus a table in `CLAUDE.md`. Rejected: B, checklists in one doc pasted by the coordinator (depends on the coordinator remembering, no automatic choice: the problem being solved); C, a Pit skill that picks reviewers from the diff (Yura chose general skills over a Pit skill in PR #13; A gives nearly the same more simply).
- **Replace, not add (Yura):** the specialists replace subagent-driven-development's general-purpose task reviewer. Every specialist still runs the skill's task-review prompt (spec compliance + quality) and adds its own lens on top.
- **Roles:**
  1. `pit-architecture-reviewer`: clean code. DOTS rules and `CLAUDE.md` rules 1–13, DI, naming, `static`, duplication, SOLID, assemblies, system order, new patterns written into the guidelines (rule 12). Also tests: they check behaviour, every rules system has one, edge cases, test world hygiene. No separate test reviewer (it would make 3 reviewers per task; tests are part of the code).
  2. `pit-design-reviewer`: game docs current. Code against `docs/design/`; any rule change or Yura decision updates `docs/design/` in the same diff (rule 13); fields the docs name exist and mean what they say; no copied numbers; content validation of new content fields; plan/roadmap status lines.
  3. `pit-performance-reviewer`: Burst on every system method, allocations per tick/frame, sync points, hot paths (movement, A* and smoothing, sensors, AI, combat, presentation sync), the stress-test ceilings.
  4. `pit-ui-reviewer`: later, created with Plan 05 (presentation and UI only read the world, VContainer, UI Toolkit).
- **Table (what the diff touches → required reviewers):** systems, components or content in `Pit.Sim`/`Pit.Authoring` → architecture + design; movement, AI, physics queries, combat, presentation sync or a stress-test task → also performance; `Presentation/`, `DevTools/`, `Save/`, `App/`, `Commands/` → architecture (+ UI from Plan 05; + design when it shows or changes a game rule); docs-only → design; anything else (only `Tests/` or `tools/`) → architecture; whole-`main` review per plan → all. A plan task's `Reviewers:` line overrides the table. Two further rules (coordinator rulings, 2026-12-07, pending Yura's confirmation): a milestone's whole-PR review uses the table on the whole diff (the union of the roles its tasks touched); a fix-loop re-review is run by the reviewer(s) whose findings were fixed.
- **Visibility:** each task report has a line naming the reviewers used (like `Скиллы: …`); each PR description has a "Reviewers used" section.
- **Start:** from the next milestone; no running milestone changes process mid-way.

## Global Constraints

- English only in every file (`CLAUDE.md`, "Language"); the chat label for the reviewers line is Russian like `Скиллы: …` and is quoted, not translated.
- An agent file names its sources of truth (`CLAUDE.md`, `docs/architecture/dots-guidelines.md`, `docs/design/`, the plan's Global Constraints) and does not copy their rules: it lists what to look for and points to where the rule lives. Each agent file stays under 4 KB.
- Reviewers never edit files or spawn agents: `disallowedTools: Edit, Write, NotebookEdit, Agent`. They may read, search, run read-only git/shell commands, invoke skills and fetch Unity docs: `tools: Read, Grep, Glob, Bash, Skill, WebFetch, WebSearch`.
- `model: opus` in each agent file (reviewer quality is what this buys; the coordinator may pass a cheaper model for a small re-review).
- `CLAUDE.md` grows by at most 2 KB (raised from 1.5 KB by the coordinator, pending Yura's confirmation); the table goes where the Process section describes the per-task review, not in a new top-level section.

## Review Focus

- An agent whose `description` is too broad gets picked for unrelated work (e.g. a design reviewer for every question about the game): descriptions say "review" and the trigger, nothing else.
- A reviewer that forgets the task-review prompt and only reports its lens: each agent body says it first follows the task-review prompt it was given, then adds its lens.
- Two reviewers on one task contradicting each other: the coordinator rules per `CLAUDE.md` Rulings (code-level) or takes it to Yura (design).
- A session started before the files exist does not see the agents: `CLAUDE.md` says to fall back to a general-purpose reviewer given the agent file's body as its instructions.

---

### Task 1: Reviewer agents and the review table

**Files:**
- Create: `.claude/agents/pit-architecture-reviewer.md`, `.claude/agents/pit-design-reviewer.md`, `.claude/agents/pit-performance-reviewer.md`
- Modify: `CLAUDE.md` (Process: per-task review, per-plan review; Skills visibility line; Overrides), `docs/plans/roadmap.md` (process plans line; Plan 05: create `pit-ui-reviewer`)

**Interfaces:**
- Produces: agent names `pit-architecture-reviewer`, `pit-design-reviewer`, `pit-performance-reviewer` (used as `subagent_type` by the coordinator); the `Reviewers:` task line format `**Reviewers:** architecture, design` (short role names: `architecture`, `design`, `performance`, `ui`).

- [ ] **Step 1: Write the three agent files.** Frontmatter: `name`, `description` (one or two sentences: "Reviews a Pit diff for <lens>. Use for <trigger from the table>, and in every whole-main review."), `tools`, `disallowedTools`, `model` per Global Constraints. Body, in this order: (a) role in one line; (b) "First follow the review prompt you were given (spec compliance and quality, its output format); then add the findings of your lens under a heading `### <Lens> lens`"; (c) sources of truth to read for this diff; (d) the lens checklist, 8–15 short bullets, drawn from the design above, `CLAUDE.md`, guidelines section 9 (red flags) and the recurring findings in the two main reviews (the system order drifting from 4.3, copied numbers, unvalidated content fields, request ordering by content, test helpers leaking worlds, per-tick allocations, O(n²) physics casts); (e) "Verify every finding in the code and cite file:line; cite the docs.unity3d.com page for any DOTS API claim; never edit files; list the skills you used."
- [ ] **Step 2: Wire them into `CLAUDE.md`.**
  - Process, per task: the task review is done by the specialist reviewers the table names (they replace subagent-driven-development's general-purpose reviewer; each gets the skill's task-review prompt and adds its lens; independent reviewers of one task may run in parallel); the table from the design (compact, 6 rows); a task's `**Reviewers:**` line overrides it; if a session does not list the agents, dispatch general-purpose with the agent file's body prepended.
  - Process, per plan: the whole-`main` review uses all reviewers, split by area in parallel.
  - Visibility: each report has a line `Ревьюеры: …` (a quoted chat label, like `Скиллы: …`); each PR description has a "Reviewers used" section.
  - Overrides: `superpowers:writing-plans` gives each task a `**Reviewers:**` line.
- [ ] **Step 3: Roadmap.** Add this plan to the process and docs plans line (status filled at the end); under Plan 05, one bullet: create `pit-ui-reviewer` and add `ui` to the table.
- [ ] **Step 4: Verify.** Each agent file parses as YAML frontmatter + body (`python3 -c` with a YAML load of the frontmatter), is under 4 KB, has only English text; `CLAUDE.md` growth ≤ 2 KB (`wc -c` before/after); grep that every agent name used in `CLAUDE.md` matches a file.
- [ ] **Step 5: Commit** `docs: add specialised reviewer agents and the review table`.
