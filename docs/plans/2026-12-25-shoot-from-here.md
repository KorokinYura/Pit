# Whoever can reach its target from this side does so: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md` and `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** Tasks 1 to 3 done; the review of the whole and the full runs are left. Branch `shoot-from-here`.

**Goal:** a unit whose way to its target leads round something goes to the nearest place from which its skill reaches that target, and round only when there is no such place.

**Architecture:** one bounded search, `StandSearch`, over the navigation grid: best-first by the way walked, it ends at the first cell the skill covers the target from. One component, `ChosenStand`, holds the answer. Both decision systems and `ManualOrders` ask through one struct, `Stands`. The search made for a place on or across deep water (`ManualOrders.TryFindStand`, `ManualOrder.UseStand`) goes; its uses move to the general one.

**Tech Stack:** as the project's (`Packages/manifest.json`); no new packages.

**Spec:** the rule below; `2026-12-24-chase-memory.md`, last section.

**Milestone:** one, Tasks 1 to 3, one branch and one PR.

## Decided

- **[Yura, 2026-12-24]** Ideally, whoever can reach the enemy from its own shore shoots without going round.
- **[Yura, 2026-12-25]** The rule is for all: enemies with bows get it too. On today's field it shows little: the bandits' camps have fences, which stop arrows, and no water.
- Everything else here is **[builder]**. It is read as one general rule: whatever stands between, water or a fence.

## The rule

1. **Who:** an attack order; a skill used by hand on a named unit or at a place; a heal or a raise on a named member; and on autobattle the reach a character fights at and its walk to a body it can raise. A charge, and a skill whose range is below `MinStandRange` (1.5 to start with: above the melee ranges, below the resurrection scroll's), go round as before: they have to stand beside the target. Autobattle walks for no heal today, and that stays.
2. **When:** the skill doesn't cover the target from here, no answer is held for it, and
   - the path planned to this target (`HasPathTo`) is long by the question `ChaseMemory` asks (`DetourPercent`), or is partial; or
   - no path can exist: the two are cut off from each other (`IsCutOff`), or the place is on deep water. Any other blocked place is refused as today.

   On open ground and past a lone tree nothing is asked and nothing changes. On autobattle a target whose path fails is dropped, as today.
3. **Where:** the nearest cell by the way walked from whose center the skill covers the target: in range with `ReachDistance` to spare, not nearer than `MinRange`, the line clear, and nobody else standing still on it or holding it as its stand. Its way must be shorter than the way left round (when there is one), so nobody turns back for a place that saves nothing. With no way to the target at all and no free cell, the nearest one somebody stands on will do: a friend there is no reason to refuse.
4. **Three answers.** *A stand:* the unit walks there. *None* (the search looked at everything worth it): it goes round; a use by hand no path leads to is refused as today ("No way there."). *Not known* (the search ran out of its bounds): it goes on as today and asks again, also when the target stands still. Nothing is refused because a search ran out: with no way to the target the unit walks to where the search got nearest to the range and asks again there at once. Only when that gets it no nearer is the answer none.
5. **It stops as soon as the skill covers the target,** also before the stand: that is asked every tick already.
6. **Asked again,** at most once in `RepathIntervalTicks`, but for the two arrivals, another target and another reach below:
   - The target has moved more than `RetargetDistance` since the answer: a stand that no longer covers it is chosen anew. One that still does is kept, with the new position (one ray), but when the way left to it is long the unit looks for a nearer one, since the target may have come up to this side. It turns off its way at once only the first time: a target that walks to the water and back would else turn it each time. A turn is a new stand that lies on another side of water or a wall from the place the unit was on its way to, a stand or the target itself, however it came to it: the straight way there is blocked, and the way round is longer than it by more than `Stands.LongestBend`. A stand farther along the same shore is none, also round a bend or a tree of it, nor is one just over a ford: that is a step. A target that shuttles a tile or two draws the unit to and fro between two stands of one side as well (Task 3), so steps are counted too: the first `Stands.FreeSteps` are made at once, which is enough to follow a target that walks off; after them the unit keeps each stand, goes there and waits there, until the target is farther than `Stands.HeldLooks` times `RetargetDistance` from where the stand reaches it or as many times `RepathIntervalTicks` have passed. The target that shuttles comes back meanwhile, and one that stops out of reach is waited for that long only (doubled with each step, as it first was, the hold came to half a minute; whole-PR review). Only leaving a stand that no longer does is a step, not one that somebody took and not a change to a nearer one, and another target has free steps again. Before every further turn the target must have stood still for `RepathIntervalTicks`, doubled with each turn made, since nobody clicks on autobattle; with a wait that didn't grow, a target whose rests are just longer kept the unit turning for good (Task 2). A unit that lost its stand and may not turn goes round to the target itself; with no way to the target it takes the new stand all the same. Turns and steps are counted until a skill covers the target, the order ends or the unit goes after nobody; a new order or use by hand, on the same target too, starts anew.
   - On autobattle the unit goes after another target: as one target that moved there, but looked at at once. A stand that covers the new one too is kept, and so are the turns. The same holds for another reach, when the skill it waits for is another.
   - The unit is on its stand and doesn't cover the target: at once. Does the cell's center cover it, only the body doesn't, that cell counts as none until the target moves, and the next one is chosen. If the same happens there, there is none until the target moves.
   - Somebody else stands on the stand, seen from 2 tiles off: the unit chooses anew. Beside a held cell, taken for want of a free one, it looks again later and later. Once that wait has reached `UnreachableRetryTicks`, a use by hand is refused ("No room there.", [builder]); an attack order goes on trying.
   - It has arrived where a search that ran out got to, with no way to the target: at once.
   - After "none" the wait doubles each time, up to `UnreachableRetryTicks`, and so it does after "not known" with no way to the target. A unit that walks on round after "not known" gets nearer all the time, so its wait doesn't grow. A free stand resets the wait, and so does a target that has moved more than `RetargetDistance`: it is asked for after `RepathIntervalTicks`.
7. **Fair turns:** the searches of one tick share `StandCellsPerTick` cells, a ray counted as one, for each decision system its own: neither can spend the other's. When they are spent, whoever still asks keeps the answer it had, so it walks on as before, and asks again in the next tick. Only a use by hand never waits; its cells are counted all the same, so autobattle may wait in that tick. Everybody has a turn: when askers were refused in the last tick, whoever is served now asks again later by as many ticks as serving those takes (`Stands.QueueTicks`), at the usual pace when one long search took the tick's cells; not a use by hand. After targets with no way to them, whose searches cost several times the usual, that is too soon, and the last may wait longer: about 31 ticks, 3 s, for the last of twelve archers ordered there at once; accepted, since only an order to such a place does it (Task 3).

**With the chase memory.** *Whom* and *where* stay apart: `ChaseMemory` names the target, `Stands` the place. The memory reads the way to where the unit walks for its target, the stand if it holds one, else the target itself; the straight line is measured to the same place.
- A stand close by is a short way: no detour, nothing new is remembered. An older memory of the same target stays as it is.
- A stand behind a long bend is a long way like any other, so a unit that loses sight on the way there doesn't turn back.
- When the stand is lost, the way round begins, and the memory measures it one tick later, while the ordinary rules hold the target. One that is only remembered is followed for the walk left.
- A remembered target is asked for a stand like a held one. A character under manual control remembers nobody, as now.

**With the leash.** It limits which enemy a member may go for, by the enemy's distance from the leader; a stand changes nothing of that.

## What it changes for the player

- An archer, a mage or a healer a few steps short steps to the bank instead of walking round. Fences stop shots, so there an archer steps to a gap or past the fence's end, if that is nearer than the way round; heals and Rain of arrows go over a fence.
- **Ranged characters get safer over water.** A level 1 archer with a short bow shoots every 3 s or so and kills a rat with 1 hit, a wolf with 2, a bandit with 5. The longest way round the stream takes about 19 s. So a lone rat or wolf dies before it arrives; a pack doesn't. That already happens to whoever stands in reach by chance; now it is the rule. Recommended: accept it. It is what Yura asked for, and it makes water a place worth using. If it gets too easy, the answer is in the enemies, not in making the archer walk.
- **A group splits over the water:** the archer stays, the warrior goes round and fights alone, perhaps out of the healer's reach.

## For Yura

1. **The archer stays on this bank while the warrior goes round and fights alone. Fine?** Recommended: yes for now, since it follows from the wish; look at it in play.
2. **Archers without room on their bank go round instead of waiting. Fine?** Recommended: yes.
3. **An enemy with a bow gives up sooner a target it sees only over the water and that walks off out of sight** (226 of 300 sampled still shoot, 297 before). Fine? Recommended: yes, as on open ground.
4. **A body behind a fence is raised from outside it.** Fine? Recommended: yes: raising needs no clear line, and before this only the walk was longer.
5. **No limit on the way round: 34 s at worst round the bandits' fence.** Fine? Recommended: yes; a gap in the fence if it bothers him.

## Cost

- **The search** is best-first: the way walked plus a lower bound of the way still missing to the range, so the first cell it closes that covers the target is the nearest. Counted offline on simplified maps: 20 to 110 cells and 1 ray over a stream at 12 to 20 tiles, 140 to 550 cells and up to 50 rays along a fence of 13 to 25 tiles (measured in Task 1: 0.33 µs a cell, 0.25 µs a ray).
- **Its bound:** `StandSearchCells` (600), a ray counted as one cell, for everybody while a way to the target exists, orders and uses by hand too. With no way at all it is `MaxSearchNodes`.
- **A tick:** `StandCellsPerTick` (1600, about 0.55 ms) for each decision system, rays among them; one search may run over it, and the small one that tells a bend from a turn. With enemies searching too (Task 3) that is twice 1600 cells, about 1.1 ms, and what the last search of each runs over: up to 1200 cells for the enemies (2800 in all), and for a character's attack order with no way to the target `MaxSearchNodes` (8000, so 9600 in all). The worst tick of both is then about 12400 cells, 4.1 ms (estimated), and uses by hand come on top. Measured with everything at once: 10 293 cells and rays, the whole tick 17.4 of 20 ms (`measurements.md`, Big field tick stress).
- **The trigger** compares the length of the way with the straight line; orders don't measure it today, so that is new for them.
- The first long search to the target still happens, since the trigger needs it; only the later ones of the way round are saved.
- **Memory:** a `PathScratch` a system, 640 KB on 200 x 200, sized in `OnUpdate` as movement does.

## Not in this plan

- Stepping back from a target that is too near; keeping a distance; choosing a stand by safety or cover.
- Choosing *which* enemy to go for by where one could stand: the pick stays, so an enemy no path leads to is still not picked beyond reach.
- The leash of the leader; two targets that turn a unit back and forth (roadmap).

## Global Constraints

- English only; numbers live in the config, the docs name the field (`CLAUDE.md` rule 13). The starting values above (`MinStandRange`, `StandSearchCells`, `StandCellsPerTick`) are set in the task that first uses them and confirmed by Task 3's runs.
- No managed allocation, no structural change.
- Ceilings stay as they are. `main` is merged before any speed run.
- `ChosenStand` is hashed (`SimStateHasher`) and not saved: a loaded unit chooses anew. Since Task 3 every unit has it (`UnitFactory.StateTypes`): with it an enemy's chunk held 15, and with four `SkillCooldown` entries in the chunk instead of eight it holds 16 again (`Enemy_ChunkHoldsSixteen`).
- Test runs: `docs/process.md`, "Test runs". Work in the clone `E:\MyProjects\Pit-visual`, no open editor there.

## Review Focus

1. A target that walks to and fro on the far bank: the unit must not turn back and forth without ever shooting (Task 2).
2. Twelve archers and one good cell: they spread at once, not one every two seconds (Tasks 1 and 2).
3. A target that moves less than `RetargetDistance`, or a body a little off the cell's center: nobody stands idle on its stand (Task 1).
4. The unit loses sight of its target on the way to the stand (Task 2).
5. An attack order and a use that waits, on one target, with different reaches (Task 1).

---

### Task 1: The search, orders and uses by hand

**Reviewers:** architecture, performance, design

**Files:** create `Sim/Navigation/StandSearch.cs`, `Sim/AI/Stands.cs`, `Sim/AI/ChosenStand.cs`; change `ManualOrders.cs`, `ManualCommandSystem.cs`, `DecisionContext.cs`, `CharacterDecisionSystem.cs` (owns `Stands` and its scratch), `CharacterComponents.cs` (`UseStand` and its fields go), `DecisionRules.cs`, `SimConfigAuthoring.cs`, `Simulation.unity`, `UnitFactory.PlayerTypes`, `SimStateHasher`; tests `Navigation/StandSearchTests.cs`, `AI/StandTests.cs`, `AI/AimedUseTests.cs`, `AI/HandUseTests.cs`.

**Interfaces:**
- `ChosenStand : IComponentData`: `Entity Target`, `float2 TargetPosition`, `SkillReach Reach` (another reach is another question), `StandAnswer Answer` (`NotAsked`, `Stand`, `None`, `NotKnown`), `float2 Place`, `uint AskAgainTick`, `int WaitTicks`, `bool HasFailedPlace`, `float2 FailedPlace`, since Task 3 `byte Steps`, and since Task 2 `byte Turns` (before it `bool HasTurned` and `bool HasLostStand`) and `uint SeenTick` (as built; no test needed `Round`). A use at a place has `Entity.Null` and is told apart by `Answer` and `TargetPosition`.
- `Stands.TryFind(Entity unit, Entity target, in UnitBody targetBody, in SkillReach reach, in NavGridView map, in ShotLine line, bool mayWait, out float2 place)`: keeps, renews or searches by rules 2 to 7; false: go on as today. Taken cells are collected once a location and tick, at the first search.
- `Stands.Forget(Entity unit)`: when the order, the use or the target ends.
- `Approach` stays (since Task 3 in `Stands`). A caller whose reach doesn't cover the target asks `TryFind` and walks there with `Move(place, 0)` instead: since Task 2 in one place for attack orders and autobattle, since Task 3 `Stands.WalkIntoReach`, for enemies too.

- [ ] **Step 1: tests,** red: `Order_AcrossTheStream_StepsToTheShore_Shoots`, the same for a named skill, a heal and a raise; `NearestByWayWalked_NotAcrossTheWater`; `None_GoesRound`; `CutOff_ButAStand_Used`; `CutOff_None_Refused`; `Charge_GoesRound`, `Melee_GoesRound`; `LoneTree_NothingAsked`; `FarOrder_StillTarget_FindsTheShore`; `FarPlaceOnWater_StillUsed`; `FarPlaceOnTree_StillRefused`; `TargetMoved_StandStillCovers_Kept`, `TargetMoved_StandLost_ChoosesAnew`; `TargetMovedLessThanRetarget_NotStuck`; `BodyOffCenter_LineBlocked_GoesRound`; `StandHeld_ChoosesAnother`; `OrderAndUse_DifferentReaches_EachItsOwn`; `SearchRanOut_AsksAgain`; the search against a full one on random maps (fixed seed).
- [ ] **Step 2: write it;** ask in the two places that set a walk to a target: `ManualOrders`' attack order and `TryWalkToUse`.
  Keep the state small: `Round` and the like go in only when a test fails without them (`MoreAskersThanCells_EveryoneGetsATurn`, `StandHeld_ChoosesAnother`, everyone finding none); what isn't needed stays out, here or in Task 2, and the report says so.
- [ ] **Step 3: the old one goes:** `TryFindStand`, `IsOnOrAcrossWater`, `HasUseStand`, `UseStand`, `ManualOrder.StandStillTicks`. Tests whose rule changes are listed with the reason, `OutOfReachOnArrival_Refused` and the room cases of the two `…NoWayThere_RefusedAtOnce` among them.
- [ ] **Step 4:** green (`StandSearch|StandTests|AimedUse|HandUse|ManualOrder|SimStateHasher|SimConfigAuthoring`), a ray's and a search's time printed, format, commit.

### Task 2: Autobattle, with the chase memory

**Reviewers:** architecture, performance, design

**Files:** change `CharacterDecisionSystem.cs`, `ChaseMemory.cs`, `Stands.cs`, `ChosenStand.cs`, `DecisionContext.cs`, `ManualOrders.cs`, `ManualCommandSystem.cs`, `LoopedSkills.cs`, `RaiseTargets.cs`, `DecisionRules.cs`, `SimConfigAuthoring.cs`, `Simulation.unity`, `SimStateHasher`; tests `AI/StandAutobattleTests.cs`, `AI/StandFixture.cs` (shared with `StandTests`), `AI/ChaseAutobattleTests.cs` (a helper).

**Interfaces:** `ChaseMemory` reads `ChosenStand` (read-only): its `Place` when it holds a stand for the chased unit, else the target's position. Its signatures stay.

- [ ] **Step 1: tests,** red: arrives at the stand and shoots in defend, focus and spread; `LosesSightOnTheWayToTheStand_StillArrives`; `StandLost_GoesRound_Remembered`; `ShortWayToAStand_NothingRemembered`; `TargetToAndFro_ShootsAtLast`; `TwelveArchers_AllShoot` (with the time until all do); `HoldsBackItsBasicAttack_StandForItsLoopedReach`; `BodyAcrossTheStream_RaisedFromTheShore`; `MoreAskersThanCells_EveryoneGetsATurn`; a member on its leash.
- [ ] **Step 2: write it,** one place in `Decide` where the walk is set. Every test of the chase memory stays green unchanged, with one exception: the helper `IsAfter` of `ChaseAutobattleTests` also accepts the stand a character holds for the unit, since one that holds back its basic attack now walks round to a place at its looped skill's reach, not to the rat itself (`HoldsBackBasicAttack_ArrivesAtItsSkillsReach_Forgets`). No assertion changed.
- [ ] **Step 3:** green (`Stand|Chase|Autobattle|CharacterAI|DefendMode|FocusMode|SpreadMode|BasicAttackUse`), format, commit.

### Task 3: Enemies with bows, the field, the cost, the docs

**Reviewers:** architecture (Step 1), performance, design

- [ ] **Step 1: enemies,** the same call in `EnemyDecisionSystem` for a basic attack at `MinStandRange` or more; tests as in Task 2 with a bandit archer, and one that whoever leaves its reach is given up on by the chase rule.
- [ ] **Step 2: the shipped field,** sampled with a fixed seed round the stream, the ponds and the bandits' fence, for characters and archers: how many found a stand, how much shorter the way was, how often a search ran out, and that everybody who shot from the way round before still shoots.
- [ ] **Step 3: speed,** quiet PC, `main` against the branch: the two walled tests, the `BigField` cases, and new ones: more archers than the tick has cells for, behind fences and water, after targets that never stop; the same with no stand for anyone; a whole group ordered across the stream; targets 20 tiles away; and several enemy zones that go round something after a moving party in the tick of the walkers' long searches, which no test shows yet (estimated at about 13 ms beside `BigFieldWorstTickCeilingMs`). They print searches, cells and rays a tick and the longest wait for a turn. Into `measurements.md`.
- [ ] **Step 4: docs:** `combat.md` (Autobattle, orders, that a short way to a stand ends a note), `skills.md` (Range; a use at a place), `characters-and-progression.md` (raising), `interface-and-graphics.md` (Out of reach, "walked to all the way round"), `world-and-locations.md` (what water and fences do), `README.md` (State on; open questions), guidelines `systems.md`, `movement.md`, `tick.md`, `performance-tests.md`; the roadmap entry goes, the plan's row. Commit.
