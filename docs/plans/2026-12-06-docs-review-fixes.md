# Documentation fixes from the 2026-12-06 review: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md`.

**Status:** done (PR #14).

**Goal:** the architecture guidelines, `CLAUDE.md`, the plans, the roadmap and `docs/design/` describe the code on `main` as it really is, agree with each other, and tell an implementer where and how its work runs.

**Architecture:** documentation only, plus two comment-level code edits (`SimGroups.cs` summary, one `[Tooltip]` text). No behaviour changes; nothing to compile or test beyond reading. Code fixes from the same review (kill credit, group buffs, content validation, system order slots) and performance work are later tasks, not in this plan.

**Spec:** the review report `reviews/2026-12-06-docs-and-performance-review.md` in the project files (`/mnt/project-files/reviews/` in a cloud session), sections 1 and 2, and Yura's answers of 2026-12-06 recorded below. Every statement a task writes is checked against the code on this branch, not taken from the report on trust.

**Yura's answers (2026-12-06):**
- A damage-over-time kill whose source character was recalled to the hub before the kill still gives gold ("I see no problem", Yura). A source that died gives nothing (unchanged rule).
  Superseded by Yura on 2026-12-07 (see characters-and-progression, kill credit).
- Autobattle healing: when an ally's HP is low it heals the ally; when the healer's own HP is low it heals itself. "Low" is each character's own heal threshold (what the code does today).
- `RejoinDelayTicks = 0` in the shipped config is intended for now.
- Plan status format: the AI's choice. Chosen: one `**Status:**` line under each plan's header plus the roadmap table; step checkboxes are not ticked.

## Global Constraints

- English only in every file (`CLAUDE.md`, "Language").
- Numbers stay in content assets and the config; docs name the field instead of copying the value (`CLAUDE.md` rule 13). Do not add new copied numbers.
- Do not grow `docs/architecture/dots-guidelines.md`: a fix replaces wrong text, it does not add prose around it. Net size of the file must not increase by more than 2 KB.
- Do not touch `docs/architecture/dots-guidelines.md` section 6 beyond what Task 2 names: milestone M3 of Plan 03 (another branch) edits it for the stress tests.
- Every claim about the code is verified in the code (quote file and line in the task report).
- Do not edit history plans' design content (Plans 01, 02 are history); only their header and status lines, and the non-English text Task 2 names.

## Task 1: Correct the architecture guidelines

**Files:** `docs/architecture/dots-guidelines.md`; `Assets/_Pit/Scripts/Sim/Core/SimGroups.cs` (summary comment only).

Fix each item; the line numbers are from `main` @ `5f4c8d1`.

1. **Entity creation (1.1 table line ~22, section 2 line ~76, checklist section 8 line ~319).** The code has no entity prefabs, no `Prefabs/` folder and no `Instantiate(` in `Pit.Sim`; units and characters come from code factories (`UnitFactory`, `CharacterFactory`) built from blob data (the rule already written at 7.2, line ~311–314). Rewrite the 1.1 "EntityDefinition" row, drop `Prefabs/` from section 2, and rewrite the checklist step "Authoring: `XxxAuthoring` + `Baker` on the entity prefab" to the factory rule. Bakers stay for authored scene objects (`ContentCatalogAuthoring`, `SimConfigAuthoring`).
2. **`SystemBase` (4.2 line ~129).** Replace "presentation, UI bridge, saving" with the truth: `SystemBase` only for engine hooks such as `App/SimTimestepSystem.cs`; presentation, UI and saving are plain classes (section 5).
3. **Events (4.5 row at line ~184).** `DamageTakenEvent`, `JustDied` and `CleanupGroup` do not exist. Describe the real pattern: an event entity carrying the `SimEvent` tag (for example `UnitDiedEvent`), read by systems ordered after it and destroyed by `SimClockSystem` at the start of the next tick. Read `SimClockSystem` and the death systems to get the details right; do not duplicate the existing row at line ~187 if it already says this — merge them.
4. **`SimCommandGroup` order (4.3 lines ~145–150).** Rewrite the group's line from the real `[UpdateInGroup]/[UpdateAfter]/[UpdateBefore]` attributes (grep `Assets/_Pit/Scripts/Sim`). At `5f4c8d1` the chain is: clock (OrderFirst) → location bootstrap → player state bootstrap → hire → create group → disband → send → recall → observe (rejoin is only "after recall") → manual orders → item moves → locks → unload → skill bar → sell → buy → enhance → instance attach → dismantle → craft → heal threshold → skill learning → buyback → take quest → abandon → turn in. Verify every link yourself. Say that Rejoin has no fixed slot relative to observe/manual/item systems yet (fixed in a later code task). Check the other groups' lines (Input, Action, Resolve, Reward) the same way; `ReenterLocationSystem` has only `[UpdateInGroup(SimRewardGroup)]`, so say "reentering a location (no fixed slot yet)" where it is listed. Update the `SimGroups.cs` `SimCommandGroup` summary comment (line ~6) so it no longer omits items, shop, skills and quests; comment only.
5. **Timestep and copied numbers (4.3 lines ~142, ~145; 4.4 line ~174).** "The step is set once at bootstrap" is wrong: `SimTimestepSystem` re-applies `1 / TicksPerSecond` every frame so it survives a rebake. Replace "initially `1/10` s", "(10 per second)" and "(1000 units apart)" with the field names (`TicksPerSecond`, `LocationSpacing`; verify the real field names).
6. **Hub (4.4 line ~176).** No combat-system tags exist for the hub. A group is in the hub while `Group.Location` is null; the content flag `IsHub` is read only to refuse a send. Rewrite the sentence.
7. **Section 2 (structure and assemblies, lines ~55–95).** List the real folders under `Assets/_Pit/Scripts/Sim/` (and the other assemblies) with one short phrase each; `Sim/Common/` and `Spawning/` don't exist (`PersistentId` is in `Sim/Core/`, `LocationId` in `Sim/Locations/`); mark `UI/` / `Pit.UI` as Plan 05. Make each assembly's reference list match its `.asmdef` (`Pit.Sim` also references `Unity.Transforms`, `Unity.Physics`; `Pit.App` also `Pit.Presentation`, `Unity.Scenes`; check all).
8. **Smaller stale statements.** `AutoBattle` enableable example (4.1 line ~120; the real flag is `Control.Mode` — pick a real enableable example such as `StatsDirty` or `Fallen`); nav grid "`BlobAsset` baked from the Tilemap" (line ~100; today from the location content asset, Tilemap import is Plan 04); "a thin `PitLog`" (7.2 line ~308; doesn't exist, managed code uses `Debug.Log*` — drop the line or say so); "One public type per file" (7.2 line ~306) vs per-feature `…Components.cs` / `…Requests.cs` files: state the real convention; the `Health { Current, Max }` samples (lines ~119 and ~262: `Health` has only `Current`, max HP is a stat) — fix both samples so they would compile.
9. **Undocumented patterns (rule 12).** Add short entries (one or two lines each, in the section where they belong):
   - logic structs that wrap buffers or lookups (`InventoryEditor`, `StatModifierEditor`, `SkillCooldownEditor`, `ColliderLibraryEditor`, `EquipmentFit`, `SkillBarFit`, `LocationLookup`): constructed in `OnUpdate`, no state between ticks;
   - managed bake-time code inside `Pit.Sim` (`Sim/Content/ContentBlobBuilder`, `ContentDefinitions`: classes with `List`/`Dictionary`, run only when baking or in tests, never in a system);
   - `ColliderLibrarySystem`: the one exception to "structural changes only through an ECB" — it creates its singleton in `OnCreate` and stays disabled, existing only to dispose the colliders in `OnDestroy`.
10. **Save description (1.1 table cell line ~38, ~2.5 KB in one cell).** Move the save details out of the table into a short "4.9 Saving" subsection (same facts, no new ones), leaving a one-line pointer in the table. Keep it consistent with `docs/design/README.md` section 5 (rules there; mechanics here).

**Done when:** every item is fixed or explicitly reported as already correct (with the line that shows it), net file growth is under 2 KB, and the task report lists each item with the code evidence.

## Task 2: Status lines, process docs and design gaps

**Files:** `CLAUDE.md`; `docs/plans/roadmap.md`; `docs/plans/2026-12-01-01-foundation-and-core-sim.md`, `docs/plans/2026-12-01-02-items-and-economy.md`, `docs/plans/2026-12-03-03-playable-slice.md`, `docs/plans/2026-12-06-skills-in-process.md` (header/status lines and the named text only); `docs/architecture/dots-guidelines.md` section 6 (the runner sentence only); `docs/design/*.md`; `.gitignore`; `docs/.obsidian/workspace.json` (untrack); `Assets/_Pit/Scripts/Authoring/SimConfigAuthoring.cs` (one `[Tooltip]` text only).

1. **Status.** `docs/design/README.md` "State on 2026-12-03" paragraph (line ~75) and the roadmap table (line ~11, "03 — playable slice | next"): Plan 03 is in progress — M1 (PR #10) and M2 (PR #11) merged (drawing, input, selection, debug panel, Rejoin), M3 (Tasks 9–11: stress test, balance report) in progress. Verify against `git log --merges` and the code. Add this plan and the skills plan as "process and docs plans" in the roadmap (not numbered gameplay plans).
2. **Plan status format.** Add one `**Status:**` line under the header of each plan in `docs/plans/` (Plans 01 and 02: done, with their merge PRs from `git log`; Plan 03: M1–M2 done, M3 in progress; skills plan: done, PR #13; this plan: leave as written). In each header's "Steps use checkbox (`- [ ]`) syntax for tracking", say instead that status lives in the Status line and the roadmap and step checkboxes are not ticked. In `CLAUDE.md` Process, one line: plan status lives in the plan's Status line and in `docs/plans/roadmap.md`; the main session updates both when a milestone merges.
3. **Plan headers.** Plans 01–03 line 3 offer "or superpowers:executing-plans", which makes the main session the implementer (`CLAUDE.md` Process: "the main session only coordinates"). Remove it from the headers, and add to `CLAUDE.md` Overrides: a plan header written with `superpowers:writing-plans` names only `superpowers:subagent-driven-development`.
4. **Where work runs (`CLAUDE.md`).** Add a short paragraph (in Skills or Process, wherever it reads best): code tasks run on Yura's PC through Remote Control (the Unity editor, `unity-pipeline`, `unity docs` and `tools/run-editmode-tests.ps1` exist only there); a cloud session can do docs, plans and reviews, fetches Unity/DOTS API pages from docs.unity3d.com for the locked package versions and cites the URL instead of `unity docs`, and lists any test run it could not do as pending in its report. Also name the default test runner: the open editor (`test run --mode editor` through `unity-pipeline`) for per-task EditMode runs; `tools/run-editmode-tests.ps1` (editor closed) for performance tests, the balance report and every PlayMode run. Make guidelines section 6's runner sentence (line ~252) agree, in one or two sentences, without touching the rest of section 6.
5. **Small `CLAUDE.md` fixes.** Process line ~26 "reading only the task, `docs/design/` and the guidelines": add "(plus the skills it invokes)". Rule 10 "EditMode": mention the PlayMode smoke test run through the script.
6. **Skills plan and non-English text.** `2026-12-06-skills-in-process.md` line ~20 `unity docs --package com.unity.entities` lacks `--url` (the form `CLAUDE.md` forbids): add `--url`. Its line ~11 and Plan 02 line ~13 contain Russian text: translate (a Russian thread title becomes `the thread "Update the development process with skills" (title in Russian)`).
7. **Copied numbers.** `roadmap.md` line ~145 "trophies stack to 999" → name `MaxStack`; `economy.md` line ~16 "tens to tens of thousands of gold" → describe without numbers or name the fields.
8. **Save in the roadmap.** Roadmap Plan 05 line ~127 still describes the `.broken` rename as future; it is built (`Save/`). Reword to: the UI tells the player about a broken or partly loaded save (the rename and `.bak` are built).
9. **Obsidian.** `docs/.obsidian/workspace.json` is personal window state (absolute paths `E:/MyProjects/Pit/...`). `git rm --cached docs/.obsidian/workspace.json` and add `docs/.obsidian/workspace*.json` to `.gitignore`. Keep the other `.obsidian` files.
10. **Design gaps (`docs/design/`, tag new builder statements `[builder]`, Yura's `[Yura]`, following the docs' existing tag style).** Verify each in the code first and name fields, not values:
    - a new hire starts on autobattle with its class skills on the skill bar, looped (`CharacterFactory`); `skills.md` covers only learned skills;
    - a repeatable quest cannot raise the active character limit; a quest has a fixed maximum number of objectives (name where it is set: `QuestComponents` / `ContentBlobBuilder`);
    - enhancing also needs the scroll's container to be in the hub (`EnhanceItemSystem`);
    - loading puts living members back at the entry point at full health and drops effects, cooldowns, enemies and ground loot (save code);
    - autobattle's "no enemy near" uses `LootSafeRadius`, pickup reach is `PickupRadius` (verify names);
    - enemies use only enemy-targeted skills (`EnemyDecisionSystem`), until temperaments arrive;
    - damage over time ignores defense and `MinDamage` and deals its damage on global second boundaries (`EffectTickSystem`), so the number of hits depends on when it was applied;
    - healing on autobattle [Yura, 2026-12-06]: a character heals an ally whose HP is below that ally's own heal threshold, and itself when below its own; fix the wording in `combat.md` (~195) and `skills.md` (~165) that says "the character's own heal threshold";
    - kill credit [Yura, 2026-12-06]: a damage-over-time kill whose source was recalled to the hub still pays gold to the group (the source's group at the moment of the kill); add it next to the existing "source died → nothing" rule in `characters-and-progression.md` (~113);
      superseded by Yura on 2026-12-07 (see characters-and-progression, kill credit);
    - the open question on locked stash stacks (`README.md` ~88) also covers quest turn-in, which takes items from locked stash stacks (`TurnInQuestSystem`).
11. **Tooltip.** `SimConfigAuthoring.cs` (~42) `DefaultHealThresholdPercent` tooltip says only "autobattle drinks a healing potion"; it also gates heal skills. Reword the tooltip string only.

**Done when:** every item is done or reported as already correct with evidence; `git status` shows `workspace.json` deleted from the index and ignored; no non-English text remains in the touched docs except the `Скиллы: …` chat label in `CLAUDE.md`.
