# Whoever can reach its target from this side does so: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md` and `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** draft, before its review. Branch `shoot-from-here`; code starts once PR #102 (chase memory) is merged.

**Goal:** a unit whose way to its target leads round something goes to the nearest place from which its skill reaches that target, and round only when there is no such place.

**Architecture:** one bounded search, `StandSearch`, over the navigation grid: it spreads from the unit in order of the way walked and ends at the first cell the skill covers the target from. One component, `ChosenStand`, holds the answer. Both decision systems and `ManualOrders` ask through one struct, `Stands`. The search made for a place on or across deep water (`ManualOrders.TryFindStand`, `ManualOrder.UseStand`) goes; its uses move to the general one.

**Tech Stack:** as the project's (`Packages/manifest.json`); no new packages.

**Spec:** the rule below; `2026-12-24-chase-memory.md`, last section.

**Milestone:** one, Tasks 1 to 3, one branch and one PR.

## Decided

- **[Yura, 2026-12-24]** Ideally, whoever can reach the enemy from its own shore shoots without going round.
- Everything else here is **[builder]**. It is read as one general rule: whatever stands between, water or a fence.

## The rule

1. **Who:** an attack order, a skill used by hand on a named unit or at a place, a heal or a raise on a named member, and a character on autobattle with the reach it fights at. A charge, and a skill whose range is below `MinStandRange`, go round as before: they have to stand beside the target. Autobattle walks for no heal today, and that stays.
2. **When:** the skill doesn't cover the target from here, and the way there is long by the question `ChaseMemory` asks (`DetourPercent`), or the path is partial or failed, or no path can exist (`NavGridView.AreConnected`). On open ground and past a lone tree nothing is asked and nothing changes.
3. **Where:** the nearest cell by the way walked from whose center the skill covers the target: in range with `ReachDistance` to spare, not nearer than `MinRange`, the line clear, and nobody else standing still on it. The way round leads through such a cell too, if through any, so the stand is never farther than where the unit would have stopped going round (to a cell's width).
4. **None** within the search's bounds: it goes round, as today. A named use whose target no path leads to is refused as today ("No way there.").
5. **It stops as soon as the skill covers the target,** also before the stand: `Approach` asks that every tick already.
6. **The target moves:** only when it has moved more than `RetargetDistance` since the choice is the stand asked again whether it still covers the target (one ray). If not, a new one is searched, at most once in `RepathIntervalTicks`; with none, the way round begins. "None" is asked again under the same two conditions.
7. **Somebody holds the stand,** and the unit has stood still beside it for `StandStillIntervals`: it chooses anew. A use by hand is refused only when there is no other.
8. **Choices in one tick:** at most `StandChoicesPerTick` for units that decide themselves, in the systems' fixed order; whoever waits walks on as today and asks in the next tick. Uses by hand and orders never wait. Whoever holds an answer doesn't ask, so everybody gets a turn.

**With the chase memory.** *Whom* and *where* stay apart: `ChaseMemory` names the target, `Stands` the place. Today the memory reads the way from a path that leads to the target. From now on it reads it from the path to where the unit walks for that target, the stand or the target itself:
- A stand close by is a short way: no detour, nothing is remembered.
- A stand behind a long bend is a long way like any other: the target is remembered with that way, so a unit that loses sight on the way to its stand doesn't turn back.
- When the stand is lost, the way round begins, and the memory measures it one tick later, as when setting out.
- A remembered target is asked for a stand like a held one. A manual character remembers nobody, as now.

**With the leash.** It limits which enemy a member may go for, by the enemy's distance from the leader; a stand changes nothing of that. The member ends up nearer to its group than by going round.

## What it changes for the player

- An archer, a mage or a healer a few steps short steps to the bank or the fence instead of walking round. A fence stops shots, so there it helps heals, and shots only past its end or a gap.
- **Ranged characters get safer.** A rat hit across the stream needs up to about 11 s to come round (Task 3 of the chase plan), and the archer shoots all that time. That already happens to whoever stands in reach by chance; now it is the rule. Recommended: accept it. It is what Yura asked for, and it makes water a place worth using. If it gets too easy, the answer is in the enemies (they retreat out of reach), not in making the archer walk.

## For Yura

**Do enemies with bows get the rule too?** Recommended: yes, because a rule for one side only would be a special case. Bandit archers get harder: one that stands a few steps short shoots within a second or two, where today it spends the way round walking. In return it stays on its side, and whoever steps back out of its reach is left alone sooner. Tasks 1 and 2 don't depend on the answer; without it Task 3 leaves the enemies out.

## Cost

- **A choice** closes at most `StandSearchCells` cells (400 to start with; at the 0.3 to 0.4 µs a cell of the path search that is about 0.15 ms, estimated) and casts at most `StandSearchRays` rays (48 to start with; a ray's time is measured in Task 1). Range and minimum are asked before a ray. A search that runs out of either answers "none".
- **A tick:** `StandChoicesPerTick` (4 to start with) times that, well under 1 ms (estimated).
- **No choice** costs a unit one comparison: the length of the way is summed once a tick and shared with `ChaseMemory`.
- A stand saves path searches: the way to it is short, where the way round closes thousands of cells.

## Not in this plan

- Stepping back from a target that is too near; keeping a distance; choosing a stand by safety or cover.
- Choosing *which* enemy to go for by where one could stand: the pick stays as it is, so an enemy no path leads to is still not picked beyond reach.
- The leash of the leader; two targets that turn a unit back and forth (roadmap).

## Global Constraints

- English only; numbers live in the config, the docs name the field (`CLAUDE.md` rule 13). The starting values above are set in Task 1 and confirmed by Task 3's runs.
- No managed allocation, no structural change; the scratch is one `PathScratch`, created once for each system.
- Ceilings stay as they are. `main` is merged before any speed run.
- `Enemy_ChunkHoldsSixteen` holds. `ChosenStand` is hashed (`SimStateHasher`) and not saved: a loaded unit chooses anew.
- Test runs: `docs/process.md`, "Test runs". Work in the clone `E:\MyProjects\Pit-visual`, no open editor there.

## Review Focus

1. A target that walks to and fro on the far bank: the unit must not turn back and forth without ever shooting (Task 2).
2. Twelve archers and one good cell: they spread, none stands idle behind another for good (Tasks 1 and 2).
3. A stand from which the ray is clear, but the body stops a little off the cell's center and the line is blocked (Task 1).
4. The unit loses sight of its target on the way to the stand (Task 2).
5. A use by hand at a place on deep water behaves as today, except that the nearest cell is by the way walked (Task 1).

---

### Task 1: The search, orders and uses by hand

**Reviewers:** architecture, performance, design

**Files:** create `Sim/Navigation/StandSearch.cs` (the spreading search, on `PathScratch`), `Sim/AI/Stands.cs`, `Sim/AI/ChosenStand.cs`; change `ManualOrders.cs`, `DecisionContext.cs`, `CharacterComponents.cs` (`UseStand` and its fields go), `DecisionRules.cs`, `SimConfigAuthoring.cs`, `Simulation.unity`, `UnitFactory.StateTypes`, `SimStateHasher`; tests `Navigation/StandSearchTests.cs`, `AI/StandTests.cs`, `AI/AimedUseTests.cs`, `AI/HandUseTests.cs`.

**Interfaces:**
- `ChosenStand : IComponentData`: `Entity Target`, `float2 TargetPosition`, `float2 Place`, `bool HasPlace`, `uint ChosenTick`, `int StandStillTicks`.
- `Stands.TryFind(Entity unit, Entity target, in UnitBody targetBody, in SkillReach reach, in NavGridView map, bool mayWait, out float2 place)`: keeps, renews or searches by rules 3 to 8; false: go round. A place counts as a target of radius 0 with `Entity.Null`.
- `Stands.Forget(Entity unit)`: when the order, the use or the target ends.

- [ ] **Step 1: tests,** red: `Order_AcrossTheStream_StepsToTheShore_Shoots`, `NamedSkill_…`, `Heal_AcrossTheStream_…`, `Raise_…`; `NearestByWayWalked_NotAcrossTheWater` (a cell on the far bank is nearer as the crow flies); `NoStand_GoesRound`; `NoPath_ButAStand_Used`; `NoPathNoStand_Refused`; `Charge_GoesRound`, `Melee_GoesRound`; `LoneTree_NothingAsked`; `TargetMoved_StandStillCovers_Kept`, `TargetMoved_StandLost_ChoosesAnew`; `StandHeld_ChoosesAnother`; `BudgetSpent_None`; the search itself against a full search on random maps (fixed seed).
- [ ] **Step 2: write it.** The stand is asked for in the two places that set a walk to a target, `Engage`/`Approach` for the order and `TryWalkToUse` for the use.
- [ ] **Step 3: the old one goes:** `TryFindStand`, `IsOnOrAcrossWater`, `HasUseStand`, `UseStand`, `ManualOrder.StandStillTicks`. `AimedUseTests` stay; each one whose expected cell changes is listed with its reason.
- [ ] **Step 4:** green (`StandSearch|StandTests|AimedUse|HandUse|ManualOrder|SimStateHasher|SimConfigAuthoring`), a ray's and a search's time printed, format, commit.

### Task 2: Autobattle, with the chase memory

**Reviewers:** architecture, performance, design

**Files:** `CharacterDecisionSystem.cs`, `ChaseMemory.cs`, `DecisionRules.cs`; tests `AI/StandAutobattleTests.cs`, `AI/ChaseMemoryTests.cs`.

**Interfaces:** `ChaseMemory.Remember` and `TryRecall` take the place the unit walks to for its target in place of the target's own position; everything else of it stays.

- [ ] **Step 1: tests,** red: arrives at the stand and shoots in defend, focus and spread; `LosesSightOnTheWayToTheStand_StillArrives`; `StandLost_GoesRound_Remembered`; `ShortWayToAStand_NothingRemembered`; `TargetToAndFro_ShootsAtLast`; `TwelveArchers_AllShoot`; `HoldsBackItsBasicAttack_StandForItsLoopedReach`; `MoreThanStandChoicesPerTick_AllGetOne`; member on its leash.
- [ ] **Step 2: write it,** one place in `Decide` where the walk is set. Every test of the chase memory stays green unchanged.
- [ ] **Step 3:** green (`Stand|Chase|Autobattle|CharacterAI|DefendMode|FocusMode|SpreadMode|BasicAttackUse`), format, commit.

### Task 3: Enemies with bows (if Yura agrees), the field, the cost, the docs

**Reviewers:** performance, design

- [ ] **Step 1: enemies,** the same call in `EnemyDecisionSystem` for a basic attack at `MinStandRange` or more; tests as in Task 2 with a bandit archer, and one that whoever leaves its reach is given up on by the chase rule.
- [ ] **Step 2: the shipped field,** sampled with a fixed seed round the stream, the ponds and the bandits' fence, for characters and archers: how many found a stand, how much shorter the way was, and that everybody who shot from the way round before still shoots. The bounds (`StandSearchCells`, `StandSearchRays`) are confirmed by how often the search ran out.
- [ ] **Step 3: speed,** quiet PC, `main` against the branch: the two walled tests, the `BigField` cases, and two new ones: archers on autobattle behind fences and water who all choose in the same ticks, after standing and after moving targets; and several enemy zones that go round something after a moving party in the tick of the walkers' long searches, which no test shows yet (estimated at about 13 ms beside `BigFieldWorstTickCeilingMs`). Prints choices, cells and rays a tick. Into `measurements.md`.
- [ ] **Step 4: docs:** `combat.md` (Autobattle, orders), `skills.md` (Range; a use at a place), `interface-and-graphics.md` (Out of reach), `world-and-locations.md` (what water and fences do), guidelines `systems.md`, `movement.md`, `tick.md`, `performance-tests.md`; the roadmap entry goes, the plan's row. Commit.
