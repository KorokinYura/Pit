# Pit: the development process

For the main (coordinating) session. Implementers and reviewers need only `CLAUDE.md`, the guidelines and the files their task or agent file names.

## Process (required)

- **Milestones (Yura, 2026-12-04):** a plan is split into milestones of 3–6 tasks, each with a result Yura can see (for example "units are visible and walk"). Each milestone is its own branch and PR to `main`, merged when its tests are green and the whole PR has been reviewed. One commit per task stays. A new milestone may start in a fresh session that reads the plan, `docs/design/`, the guidelines and the previous milestone's PR.
- **Per task (Yura, 2026-12-04):** the main session only coordinates. A fresh implementer subagent implements the task and runs its tests, reading the task, `docs/design/README.md` and the `docs/design/` files the task names, the guidelines core and the topic files the task names (both as a minimum: it opens more where its work leads; Yura, 2026-12-14), plus the area doc of what it touches, the skills it invokes and the code it touches. Then fresh reviewer subagents, one per role the review table names, review the diff; valid findings go back to an implementer. The main session commits (one task = one commit), reports to Yura and goes on to the next task without waiting: Yura's go is asked once per milestone, before its PR merges (Yura, 2026-12-19). A design, balance or plan conflict still stops the work until Yura answers.
- **Reviewers (Yura, 2026-12-06):** the project agents `pit-architecture-reviewer`, `pit-design-reviewer`, `pit-performance-reviewer` and `pit-ui-reviewer` (`.claude/agents/`; the table and `**Reviewers:**` lines use the middle word) replace subagent-driven-development's general-purpose task reviewer: each gets the skill's task-review prompt and adds its lens. Reviewers of one task may run in parallel. A plan task's `**Reviewers:**` line overrides the table. A milestone's whole-PR review uses the table on the whole diff (the union of the roles its tasks touched). A fix-loop re-review is run by the reviewer(s) whose findings were fixed (coordinator, 2026-12-07). A session that does not list the agents dispatches a general-purpose reviewer on `opus` (or a cheaper model for a small re-review) with the agent file's body prepended to its prompt and told it is read-only.

| The diff touches | Reviewers |
|---|---|
| Systems, components or content in `Pit.Sim`/`Pit.Authoring` | architecture, design |
| Only content assets (`Assets/_Pit/Content/`, their art and the docs that describe them; no code) | design (Yura, 2026-12-19); also performance for a new or changed location map or spawn zone (coordinator, 2026-12-19) |
| Movement, AI, physics queries, combat, presentation sync, a stress test | also performance |
| `Presentation/`, `DevTools/`, `Save/`, `App/`, `Commands/` | architecture (+ design if it shows or changes a game rule) |
| `UI/`, a window, the bottom bar or the group panel | architecture, ui (+ design if it shows or changes a game rule) |
| Docs only | design |
| Anything else (only `Tests/`, `tools/` or `art/`) | architecture |
| Whole-`main` review per plan (what changed since the last one) | all |

- **Per plan:** after a plan's last task, independent reviewers of every role, split by area and run in parallel, review **what changed on `main` since the last whole-`main` review** (the diff from the commit it reviewed, named in the last review-fixes plan's Goal line, or in `roadmap-history.md` when a review needed no fixes, read with the code around it), not just the plan's last diff (a per-task review only sees its own diff, so problems between tasks slip through), plus one cross-cutting pass over the boundaries between areas and the docs' drift (Yura, 2026-12-19). A review of the whole codebase runs only when Yura asks. Their valid findings are fixed in their own PR before the next plan's first task.
- **Screenshots (coordinator, 2026-12-19):** a milestone that changes what the screen shows attaches a run of the screenshot tour (`tools/run-editmode-tests.ps1 -Screenshots`, editor closed; `guidelines/testing.md`), and its UI reviewer gets the pictures.
- **Branches (Yura, 2026-12-19):** a branch is deleted once its PR merges into `main` (GitHub deletes a PR's branch on merge); a milestone's `-art` branch, which has no PR, is deleted by the main session after the milestone's PR merges.
- **Plan status:** it lives in the plan's `**Status:**` line, in `docs/plans/roadmap.md` and in the design README's "State on" paragraph; the main session updates all three in the milestone's PR, as its last change before merge.
- **Art flow (Yura, 2026-12-09):** a cloud session may draw art with the scripts in `art/` ([art-pipeline.md](architecture/art-pipeline.md)) and push them with the PNGs and manifests on its own `<milestone branch>-art` branch; the PC Remote Control session merges that branch into the milestone branch and imports the art as the task's commit. The art commit and the merge are the exception to "one task = one commit".

## Models (Yura, 2026-12-19)

- **Opus** (the agent files' `model: opus` and the session's model): code implementers, the architecture, performance and UI reviewers, the whole-`main` review and writing a plan.
- **Sonnet** (the Agent call's `model: sonnet`): a fix-loop re-review, the design reviewer on a docs-only or content-only diff, an implementer of a content-only or docs-moving task, and searches (`Explore`).
- **Fable:** only when Yura asks for it.

## Skills of the main session

The rule, the visibility lines and the implementers' and reviewers' skills: `CLAUDE.md` "Skills".

| Step | Skill |
|---|---|
| Design talks, a new mechanic or rule (output to `docs/design/`) | `superpowers:brainstorming` |
| Writing a plan (into `docs/plans/`) | `superpowers:writing-plans` |
| Executing a plan | `superpowers:subagent-driven-development` |
| A milestone PR | `superpowers:finishing-a-development-branch` |
| The whole-`main` review per plan, split by area | `superpowers:dispatching-parallel-agents` |

## Overrides (Pit wins over skill defaults)

- A plan header written with `superpowers:writing-plans` names only `superpowers:subagent-driven-development` (the main session only coordinates); each task gets a `**Reviewers:**` line from the review table, e.g. `**Reviewers:** architecture, design`, and a `**Read:**` line naming the `docs/design/` files and the guidelines topic files its implementer reads (Yura, 2026-12-14), e.g. `**Read:** design combat.md, items-and-enhancement.md; guidelines systems, requests, items, testing`.
- Designs go to `docs/design/`, not `docs/superpowers/specs/`; plans go to `docs/plans/`, not `docs/superpowers/plans/`.
- No git worktrees: `CLAUDE.md` "Skills" (every agent needs it).
- Yura's go once per milestone (Yura, 2026-12-19; before that, after every task): the main session reports after each task and goes on, and stops for Yura only at the milestone's PR and on a design, balance or plan conflict.
- One task = one commit: the subagent-driven-development implementer commits itself, so the main session squashes the task's commits (implementer and fix rounds) into one before reporting. The fixes from a milestone's whole-PR review (subagent-driven-development's final review fix wave) land as one separate commit `fix: milestone review findings`, reported to Yura like a task.
- Milestones and reviews stay as in Process: each milestone ends in a PR to `main` (finishing-a-development-branch's PR option, never a local merge), and after a plan's last task the whole-`main` review still runs.
- Rulings: subagent-driven-development's "rulings, not stalls", its preflight rulings and parking a finding at the fix-loop cap cover only code-level choices. A design, balance or plan conflict goes to Yura in the task report (say so openly), and every `Ruling:` or parked line from the ledger is listed in that report.
