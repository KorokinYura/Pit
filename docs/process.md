# Pit: the development process

For the main (coordinating) session. Implementers and reviewers need only "Test runs" below, `CLAUDE.md`, the guidelines and the files their task or agent file names.

## Process (required)

- **Milestones (Yura, 2026-12-04):** a plan is split into milestones of 3–6 tasks, each with a result Yura can see (for example "units are visible and walk"). Each milestone is its own branch and PR to `main` (a draft from the first code push, "Test runs"), merged when its tests are green and the whole PR has been reviewed. One commit per task stays. A new milestone may start in a fresh session that reads the plan, `docs/design/`, the guidelines and the previous milestone's PR.
- **Per task (Yura, 2026-12-04):** the main session only coordinates. A fresh implementer subagent implements the task and runs its tests ("Test runs"), reading the task, `docs/design/README.md` and the `docs/design/` files the task names, the guidelines core and the topic files the task names (both as a minimum: it opens more where its work leads; Yura, 2026-12-14), plus the area doc of what it touches, the skills it invokes and the code it touches. Then fresh reviewer subagents, one per role the review table names, review the diff; valid findings go back to an implementer. The main session commits (one task = one commit), pushes, reports to Yura and goes on to the next task without waiting: Yura's go is asked once per milestone, before its PR merges (Yura, 2026-12-19). A design, balance or plan conflict still stops the work until Yura answers.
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

- **The build (Yura, 2026-12-27):** a milestone ends with a build of the game for Yura to play: `tools/build-game.ps1` on his PC, editor closed, from the milestone's branch after its last test runs there and before he is asked for his go. The newest is always `D:\MyProjects\Pit_Builds\Pit\Pit.exe`; the report names its version. These builds have the test tools and are only for Yura: others get the game when he says the demo is ready.
- **Per plan:** after a plan's last task, independent reviewers of every role, split by area and run in parallel, review **what changed on `main` since the last whole-`main` review** (the diff from the commit `docs/plans/roadmap.md` names, read with the code around it; the review's PR writes its own commit there), not just the plan's last diff (a per-task review only sees its own diff, so problems between tasks slip through), plus one cross-cutting pass over the boundaries between areas and the docs' drift (Yura, 2026-12-19). A review of the whole codebase runs only when Yura asks. Their valid findings are fixed in their own PR before the next plan's first task.
- **Screenshots (coordinator, 2026-12-19):** a milestone that changes what the screen shows attaches a run of the screenshot tour (`tools/run-editmode-tests.ps1 -Screenshots`, editor closed; `guidelines/testing.md`), and its UI reviewer gets the pictures.
- **Branches (Yura, 2026-12-19):** a branch is deleted once its PR merges into `main` (GitHub deletes a PR's branch on merge); a milestone's `-art` branch, which has no PR, is deleted by the main session after the milestone's PR merges.
- **Plan status:** it lives in the plan's `**Status:**` line and in `docs/plans/roadmap.md`, which holds only the current and the next work. The main session updates both in the milestone's PR, as its last change before merge, and takes the merged milestone's tasks out of the plan; the PR that finishes the plan deletes it (`CLAUDE.md` rule 14). A status written before the merge says "PR #n", never "not merged".
- **Documents:** a file over the size limit of `tools/check-docs.ps1` is cut by the milestone that has to add to it, as a commit of its own; a fresh reviewer compares the old and the new text for lost rules and decisions of Yura's until a pass is clean.
- **Art flow (Yura, 2026-12-09):** a cloud session may draw art with the scripts in `art/` ([art-pipeline.md](architecture/art-pipeline.md)) and push them with the PNGs and manifests on its own `<milestone branch>-art` branch; the PC Remote Control session merges that branch into the milestone branch and imports the art as the task's commit. The art commit and the merge are the exception to "one task = one commit".

## Test runs (Yura, 2026-12-22)

Yura's PC is shared by every code thread and by Yura, so it runs what only it can, and everything else runs on GitHub. This section wins over an older plan's step that asks for more.

| When | On Yura's PC | On GitHub |
|---|---|---|
| After a task and each of its fix rounds | the affected EditMode tests | the full EditMode suite, on the task's push |
| A task that can slow the game down (a hot path: movement, AI, physics queries, combat, a view or window drawn every frame) | also the speed tests of what it touches, by `-Filter`, once, before its performance review, or at the end of its review if it has none | |
| A task whose result only PlayMode shows (a shader, input, scene loading, a new tour stop) | also those PlayMode tests or stops, by `-Filter` | |
| The milestone's end, after the whole-PR review's fixes and the last merge of `main` | through the script, once each: the full EditMode suite (its speed tests and `SaveQuitTests` run nowhere else) and the PlayMode suite with the rendered speed tests, until the demo's end only the short list of them (below), with the comparisons against `main` that the plan asks for | the full EditMode suite |
| A milestone that changes what the screen shows | the screenshot tour, before the whole-PR review; after it only the stops its fixes change | |

- **Affected tests** are the test folders of the areas the diff touches and of the code that uses what it changed (search for the changed types), with the checks that guard the whole: `SystemOrderTests` for a new or moved system, `CoreImportsTests` for `Sim/Core`, `ReadOnlyPresentationTests` for UI or presentation, `Content` for an asset or a content field, `Save` and every fixture that writes and loads a save, in `Integration` too, for saved state.
- `Balance` and `Integration` take a third of the suite's time in 30 tests: only for a change to what they play. A change that touches everything (every unit's archetype) runs its own area's tests and leaves the rest to GitHub.
- **Only what failed runs again**, by `-Filter`: a red test, then its fixture once it is fixed. A speed test that is red runs again alone on a quiet PC before anyone looks for a cause in the code (`guidelines/performance-tests.md`). A commit after the milestone's runs repeats only the runs whose result it can change.
- **Until the demo's end, a short list of rendered speed tests (Yura, 2027-01-02):** a milestone's end runs the PlayMode tests that are no speed tests and five that are, at 1920×1080: the brawl, the big field as played, the entry into it, the village's walkers and the group panel. The whole set (the script without `-Filter`) runs at the end of Plan 08's M7, the siege, and of M8; with M8 this rule ends. The command, in single quotes (`dll$` keeps out the assembly itself, whose match would run every test):

```powershell
tools/run-editmode-tests.ps1 -Platform PlayMode -Filter '^Pit\.Tests\.PlayMode\.((?!dll$|WallDenseField|BigField|Village|GroupPanelField|LocationFrames|MeadowBuild)\w|.*\(1920,1080\)\.(WallDenseMap_50Hitting_F|BigField_(Watched|EntryInto)|Village_40Walkers|EightGroupsOfFour))'
```

  The filter leaves out new speed tests in the old fixtures, so a milestone's own ones, as `LocationFramesTests` of its new location, run by a second `-Filter`. A small slowdown may be found later this way.

- **The milestone's draft PR:** the main session opens it to `main` with the milestone's first code push, because GitHub runs the suite only for a PR; at the milestone's end it completes the description and marks the PR ready. A PR that conflicts with `main` gets no run: merge `origin/main` first.
- **Nobody waits for GitHub between tasks:** the next task starts while the run is going. The main session reads the run's result before it pushes that next task, since a newer push cancels the older run. A red run is a red test or a compiler or analyzer warning (`guidelines/testing.md`): its fix is pushed first, as a commit of its own (`fix: …`), and is named in the next report.
- **Before the merge** the last commit that changes more than docs has a green GitHub run whose push or PR event came after the last code merge into `main`: a run tests the PR together with `main` as it was then. Otherwise merge `origin/main` and wait for the new run. Merge with a merge commit, never a squash. After the merge the main session reads the run on `main`; a red one is fixed before anything else merges.
- **`[skip ci]`:** a docs-only commit (only paths of `ci.yml`'s `paths-ignore`) that is pushed on its own to a PR with code, such as the milestone's status update, has it in its message, or the whole suite runs again for it. Never put it on a commit that changes anything else, or push it together with one. It skips the documents' check too: run `tools/check-docs.ps1` before that push, or leave `[skip ci]` out where PowerShell is missing.
- **A speed ceiling is Yura's:** it is never raised silently. A test over its ceiling goes to Yura with the numbers and the profile before anything is optimized or thinned out. Existing slowness is not left to pile up under new features **[Yura]**. Two averages may pass `FrameCeilingMs` until the demo's end (Yura, 2027-01-02): `BrawlFrameCeilingMs` (#199) and `PathsFrameCeilingMs` (#197). Until then every milestone's report to Yura names both measured averages.
- **Is it faster?** Compare the old and the new way in one process, taking turns behind a throwaway switch, with the standard error and the same variant against itself; what can't be switched runs as separate processes, old, new, new, old, at least four of each. Faster is more than two standard errors and at least 0.3 ms on tick frames in the built player, and not slower in the harness. A change that isn't is reverted and its numbers are written down. A change to how something is drawn is also compared pixel by pixel, paused.
- **A quiet PC:** before a timed run the main session asks the threads that work on the PC for a quiet window and tells them when it ends. Nothing is installed on the PC without Yura's OK.
- **Check-in after a long run:** a session that waits for a long run on the PC, for GitHub, for another thread or for a promised window on the PC schedules its own check (`send_later`) for just after the expected end, before it ends its turn. If the result is not there at the check, it finds out why, and schedules the next check or tells Yura. A Remote Control session without `send_later` gives the expected end to the thread that started it, and that thread schedules the check. A finished run does not always wake the session that waits for it.

How long they take (2026-12-22; correct this table when a run shows otherwise):

| Run | Time |
|---|---|
| The full EditMode suite on Yura's PC, Unity's start and the speed tests included | about 24 minutes (measured 2027-01-02) |
| The full PlayMode suite on Yura's PC | about 51 minutes (measured 2027-01-01, 188 tests; the 53 rendered speed tests take 47 minutes of it) |
| The same with the short list of speed tests | about 10 minutes (measured 2027-01-02, 140 tests; the group panel takes 5 of them) |
| The screenshot tour on Yura's PC | 9 minutes (190 pictures) |
| GitHub, with a saved `Library` | 29 to 43 minutes (2027-01-01) |
| GitHub, new packages (nothing saved) | 18 minutes (2026, not measured since) |
| GitHub, if the repository is private again (half the processors) | 25 to 35 minutes (2026, not measured since) |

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

There is no skill of Pit's own for this cycle: Yura prefers the general ones for now.

## Overrides (Pit wins over skill defaults)

- A plan header written with `superpowers:writing-plans` names only `superpowers:subagent-driven-development` (the main session only coordinates); each task gets a `**Reviewers:**` line from the review table, e.g. `**Reviewers:** architecture, design`, and a `**Read:**` line naming the `docs/design/` files and the guidelines topic files its implementer reads (Yura, 2026-12-14), e.g. `**Read:** design combat.md, items-and-enhancement.md; guidelines systems, requests, items, testing`.
- Designs go to `docs/design/`, not `docs/superpowers/specs/`; plans go to `docs/plans/`, not `docs/superpowers/plans/`.
- No git worktrees: `CLAUDE.md` "Skills" (every agent needs it).
- Yura's go once per milestone (Yura, 2026-12-19; before that, after every task): the main session reports after each task and goes on, and stops for Yura only at the milestone's PR and on a design, balance or plan conflict.
- One task = one commit: the subagent-driven-development implementer commits itself, so the main session squashes the task's commits (implementer and fix rounds) into one before reporting. A red GitHub run found after the push is the exception: a commit of its own ("Test runs"). The fixes from a milestone's whole-PR review (subagent-driven-development's final review fix wave) land as one separate commit `fix: milestone review findings`, reported to Yura like a task.
- Milestones and reviews stay as in Process: each milestone ends in a PR to `main` (finishing-a-development-branch's PR option, never a local merge; the draft is open already, so it is marked ready instead of created), and after a plan's last task the whole-`main` review still runs.
- Rulings: subagent-driven-development's "rulings, not stalls", its preflight rulings and parking a finding at the fix-loop cap cover only code-level choices. A design, balance or plan conflict goes to Yura in the task report (say so openly), and every `Ruling:` or parked line from the ledger is listed in that report.
