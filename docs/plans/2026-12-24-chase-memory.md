# A chased target is remembered on the way round: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task by task, with the Pit overrides in `CLAUDE.md` and `docs/process.md`. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes are not ticked.

**Status:** all four tasks done 2026-12-25, milestone review done (plan reviewed 2026-12-24), PR #102, branch `chase-memory` from `main` at 26de0791.

**Goal:** an enemy, or a character on autobattle, that goes round something after its target keeps that target until it gets there, whatever stands between them.

**Architecture:** one component, `ChasedTarget`, and one unmanaged struct, `ChaseMemory`, that both decision systems use. The length of the way is read from the waypoints the unit already follows: no search, no ray, no change to movement. The rule made for water (`RoundWaterTarget`, `WaterChaseTicks`) goes.

**Tech Stack:** as the project's (`Packages/manifest.json`); no new packages.

**Spec:** the rule below, and the entries on autobattle and on a slowed enemy in `docs/plans/roadmap.md`, "Tech debt from the Living world M3 (water)".

**Milestone:** one, Tasks 1 to 4, one branch and one PR.

## Decided

- **[Yura, 2026-12-24]** A character on autobattle remembers its target while it goes round, as enemies do; the rule must not be tied to water.
- Everything else here is **[builder]**.

## The rule

1. The *ordinary rules* are today's: an enemy's taunter, aggro range and last attacker; a character's pick by its group's target mode.
2. A unit that walks after a target of the ordinary rules, on a way longer than the straight line by more than `DetourPercent`, remembers it together with a *walk left*: the length of the way still ahead, and `ChaseRoomPercent` more. Each tick in which that holds sets it anew, so it shrinks as the unit gets nearer. It is after that target from the tick it sets out in, but how long the way is shows only a tick later, once movement has planned it. So that tick notes the target without a walk left, and in the very next one the way is measured by the same question also when the ordinary rules hold nobody any more: long, it is remembered with the whole walk, as if it were still held; not long, or not planned in between, it is forgotten. Whatever ends a memory ends the note. A way hardly longer than `DetourPercent` may be less than that after the first step, and a target at the very edge of sight may still be lost there. Accepted too: when a target already remembered moves so far that a new path is due, and sight of it is lost in the very next tick, the rest of the old walk counts and the new way isn't measured. The unit then gives up earlier only if the new way is much longer than the old. To measure it there the memory would have to say that it was held in the last tick, which "no walk left" says for a note; a full one would need a field more or a write each tick it is held, and renewing it by its tick alone would renew it for ever.
3. A tick in which the way is not that much longer neither renews nor ends the memory of the same target: a unit just round the corner still arrives.
4. Only when the ordinary rules hold nobody is the remembered one the target. Each such tick takes the way the unit really went off the walk left: at most what it can walk in a tick at its present speed, at least `BlockedStepPercent` of that, and nothing while it is held (`PathState.IsHeld`: a stun, a swing, a push). At 0 it gives up. So waiting in a queue costs little, and one that others block for good still gives up, after at most four times the ticks as shipped. Being remembered alone never renews it, also when the path is searched again. So a slow costs no chase, and nobody is followed for longer than that way.
5. It ends when the walk left is used up; when the target dies, falls, leaves the location or can no longer be got at; when the unit stands within the reach it fights at (an enemy's basic attack; a character's too, or its looped attack skills' while it holds the basic attack back), while a skill used on the way ends nothing; when the ordinary rules hold another one. For a character also when the player takes control by hand, with or without an order; when its search distance is made smaller or its group's mode is changed; and when the target is dropped (`DroppedTarget`).
6. In defend and focus a member keeps a remembered target only within its leash to the leader (`SearchRadius` + `RegroupDistance`), as any other. The leader and a character in spread have no leash.

**What Yura will feel:** nothing changes on open ground or past a lone tree. An enemy whose way round a grove, a fence or water leads out of its aggro range no longer turns back halfway. It goes to where its target is now, so it trails one who walks on, for as long as that way and a share more. Over water it gives up sooner than today where the way is short. A character on autobattle walks the whole way round, also beyond its search distance, and its group follows it by the rules of its mode.

## For Yura, with the milestone's report

1. **A group on autobattle may cross the stream after an enemy and stay there.** A leader has no leash, so nothing brings it back. It is what remembering means; the leash and healing plan is the place to change it. Task 3 lists the ways that pass another zone.
2. **A limit on the way a character walks round?** Recommended: none. Past a limit it would set out and turn back again and again, which is the fault this plan ends; a limit would have to stop it from choosing such a target at all. Task 3 gives the longest ways.
3. **An enemy that was shot comes on past `RetaliationTicks`** while it goes round something. Today only water does that; Yura's rule there says "for now".
4. **The charge's words** (Task 4).
5. **Bandit archers that step to the shore to shoot** (the last section): part of the next plan.

## Not in this plan

- **Healing after a chase is given up:** decided with the leash of enemies to their home (roadmap).
- **Two targets, each nearest from the other's side of a wall:** both are held by the ordinary rules, so memory is not asked. If Task 1's test shows that a unit turns back and forth between them on `main`, it goes to the roadmap with its layout.
- **A partial path** (`PathState.IsPartial`, a search out of its budget) counts as its leg, which is too short. Task 3 asserts that no sampled way has one.

## Global Constraints

- English only; numbers live in the config, the docs name the field (`CLAUDE.md` rule 13).
- No new path search, ray or physics query per tick. `Sim/Movement` changes only by moving one method (Task 1).
- `Enemy_ChunkHoldsSixteen` holds.
- Only a test whose name or comment is about water time changes its expectation; each is listed with its reason in the task's report.
- `main` is merged before any speed run; the comparison is with the merge base.
- Test runs: `docs/process.md`, "Test runs". Work in the clone `E:\MyProjects\Pit-visual`, no open editor there; timed runs only in an agreed slot.

## Review Focus

1. The target runs away for good round a wall, and the path is searched again and again: the chase must still end (Task 1).
2. A unit is slowed, hastened, stunned or pushed only after the ordinary rules lost the target (Task 1).
3. The player takes over by hand halfway round and gives the character back later: the old target must not come back (Task 2).
4. A remembered enemy outside the search distance must not keep a character from loot, nor pull a member away from its leader (Task 2).
5. A buff that costs mana goes off on the way because a remembered target counts as one: as for any target it walks to, no more often (Task 2).

---

### Task 1: The memory, and enemies on it

**Reviewers:** architecture, performance, design

**Read:** guidelines `movement.md`, `tick.md`, `testing.md`; design `combat.md`, `world-and-locations.md`.

**Files:**
- Create: `Sim/AI/ChasedTarget.cs`, `Sim/AI/ChaseMemory.cs`, `Sim/Navigation/PathLength.cs`; test `AI/ChaseMemoryTests.cs`.
- Delete: `Sim/AI/RoundWaterTarget.cs`.
- Modify: `Sim/AI/{DecisionRules,EnemyDecisionSystem}.cs`, `Sim/Units/UnitFactory.cs`, `Sim/Movement/UnitMovementSystem.cs` (only the moved method), `Authoring/SimConfigAuthoring.cs`, `Scenes/SubScenes/Simulation.unity` (the three fields).
- Tests that name the old ones: `RoundWaterTests` (renamed `ChaseRoundWaterTests`), `SimConfigAuthoringTests`, `ShippedWaterTests`, `SimStateHasher` and its tests, `TestConfig`, `UnitFactoryTests`, `ZoneRoundTheStream`; `LongWaysRound` clears the memory when it puts the bandits back.

**Interfaces, produced:**

```csharp
// On every unit (UnitFactory.StateTypes). Not saved. 16 bytes.
public struct ChasedTarget : IComponentData
{
    public Entity Unit;          // Entity.Null: none
    public float WalkLeft;       // world units; 0: given up, or only noted
    public uint RememberedTick;  // the last tick the ordinary rules held it on a long way; for "fallen since"
}

public readonly struct PathLength   // moved out of UnitMovementSystem.CalculateRemainingLength
{
    public float From(float2 position, DynamicBuffer<PathWaypoint> waypoints);  // 0 without waypoints
}

// Made in each decision system's OnCreate, updated each tick (Update(ref SystemState), like the systems' other lookups).
// Holds ChasedTarget (written), PathState, PathWaypoint, FinalStats, PhysicsVelocity, Fallen, Team, Dead and LocalTransform; the system hands Update the rules and the tick.
public struct ChaseMemory
{
    // The unit walks toward a target the ordinary rules hold (rules 2 and 3; another target replaces the old one).
    public void Remember(Entity unit, Entity target, in UnitBody body, float2 targetPosition);
    // The ordinary rules hold this target, whether the unit walks toward it or not: a memory of another one goes.
    public void ForgetOthers(Entity unit, Entity target);
    // The remembered one, while there is walk left and it is alive here and has not fallen since; also the one noted in the last tick,
    // when the way planned since is long. That one it writes down as remembered, and nothing else.
    public bool TryRecall(Entity unit, in UnitBody body, out Entity target);
    // Once in a tick the remembered one is the target (rule 4).
    public void Spend(Entity unit);
    public void Forget(Entity unit);
    public void Update(ref SystemState state, in DecisionRules decisions, in MovementRules movement, uint tick);
}

// DecisionRules
public int DetourPercent;      // at least 1
public int ChaseRoomPercent;   // at least 0
public int BlockedStepPercent; // 1 to 100
```

`Remember` asks the cheap things first: no waypoints, a failed search or a single waypoint (a straight way) end the question, and an older memory of the same target stays; then whether `PathState.PlannedTarget` lies within `MovementRules.RetargetDistance` of the target, then the length. The straight line is measured to the last waypoint, so a target that moves makes no false detour. Decisions run before movement, so in the tick a unit sets out there is no path yet: the target is noted (`WalkLeft` 0, `RememberedTick` now), and remembered from the next tick on, held or not (`TryRecall`).

Starting values: `DetourPercent` 25, `ChaseRoomPercent` 25, `BlockedStepPercent` 25. Task 3 measures and may correct them.

- [ ] **Step 1: the empty component** on the units and the three config fields, so that tests compile; nothing uses them yet.
- [ ] **Step 2: tests,** with an enemy as in `RoundWaterTests` and the same map with walls in place of the stream:
  - `Enemy_AggroRoundAWall_Arrives`, `Enemy_ShotRoundAWall_Arrives`, `Enemy_TauntEndsOnTheWayRoundAWall_StillFollows`;
  - `OpenGround_LostInTheSameTickAsBefore`, `LoneTree_LostInTheSameTickAsBefore`: the tick is written as a number taken from `main`;
  - `JustRoundTheCorner_OrdinaryRulesLoseIt_StillArrives` (rule 3);
  - `HalfTheWay_HalfTheWalkLeft`: after half the way `WalkLeft` is about half of the first;
  - `TargetRunsOnRoundAWall_GivenUp`: from the last tick it was held the rat walks no more than `WalkLeft` then was, though the path was searched again;
  - `SlowedAfterItIsLost_StillArrives`, `StunnedAfterItIsLost_StillArrives`, `SlowedWhileHeld_ThenFree_WalksNoFarther`;
  - `TwelveThroughANarrowFord_AllArrive`: twelve rats that lost their target go through an opening one body wide. Whoever stands blocked in the crowd isn't held, so it pays for ticks in which it doesn't move; printed: the least `WalkLeft` anyone had left on arrival. (Found in Task 1: paid by speed it ran out, 0.00 and 0.68 left; by the way really gone 7.18 and 8.72.)
  - `AnotherTargetHeld_ForgetsTheFirst`; `TwoTargetsAcrossAWall_Printed`: a layout that makes a unit turn back and forth on `main`, or the note that none was found;
  - `TargetFellAndCameBack_Forgotten`, `TargetRecalled_WalksHome`, `Arrived_Forgets`, `WayGone_WalksHome` carried over.
- [ ] **Step 3: run `ChaseMemoryTests`:** those round a wall fail because the rat turns back, those on open ground pass.
- [ ] **Step 4: move `CalculateRemainingLength`,** then write `ChaseMemory`; `EnemyDecisionSystem` uses it where it used `RoundWaterTarget`. Its `CanGetAt` still decides whether a remembered one can be got at, asked last.
- [ ] **Step 5: the old rule goes,** with its config field and the tests that only a wall now repeats: `Enemy_NoWaterBetween_LosesTargetAsBefore` and `Field_LongestWayRound_FitsWaterChaseTicks` (Task 3 walks the ways instead). `Enemy_TargetWalksOff_…` counts by the way. Every other water test stays.
- [ ] **Step 6: green:** `ChaseMemoryTests|ChaseRoundWaterTests|EnemyTests|RetaliationTests|TauntTests|SimConfigAuthoringTests|ShippedWaterTests|SimStateHasherTests|UnitFactoryTests|MovementTests` (`Enemy_ChunkHoldsSixteen` is in `TauntTests`); no PIT warnings; format; commit.
- [ ] **Step 7: speed,** in an agreed quiet slot, against the merge base: `WalledLocations_500Units_WithBows_TickUnderCeiling` and `WalledLocations_ArchersAgainstMelee_BySystem_Printed` (`EnemyDecisionSystem`). Then the reviews.

### Task 2: Characters on autobattle

**Reviewers:** architecture, performance, design

**Read:** design `combat.md` (autobattle, search distance, group target modes); guidelines `tick.md`.

**Files:** `Sim/AI/{CharacterDecisionSystem,DecisionContext,AutobattleTargets}.cs`, `Sim/AI/SetSearchRadiusSystem.cs`, `Sim/Roster/SetGroupTacticsSystem.cs` (they forget, rule 5); tests `AI/ChaseAutobattleTests.cs`, `Content/ShippedWaterTests.cs`, `SimStateHasher`.

**Interfaces:** consumes `ChaseMemory` as above. Produces `AutobattleTargets.TryFindRemembered(Entity character, Entity leader, in NavGridView map, in SkillReach attackReach, ref DecisionContext context, out Entity target)`, asked only when `FindReachableTarget` returned nobody. It uses `TargetReach` and `IsDropped` as the pick does, and asks for a ray last.

- [ ] **Step 1: show the fault on the shipped field:** `Field_AutobattleAcrossTheStream_Arrives`: a character at cell (26, 44), a rat that stands at (21, 33), `DefaultSearchRadius`. On the code of Task 1 it should fail: the character stops or turns back. If this pair passes, take others from the sample behind the roadmap's numbers. Then the same round a wall on the test map. **If no pair and no wall fails, stop, write no character code, and report.**
- [ ] **Step 2: tests of the rule for characters,** red:
  - `Defend_`, `Focus_` and `Spread_RoundAWall_Arrives`;
  - `Member_RememberedBeyondTheLeash_TurnsBack`;
  - `ManualOrderOnTheWay_WinsAndForgets`, and given back to autobattle it does not take the old target up; the same with manual control and no order;
  - `SearchDistanceMadeSmaller_Forgotten`, `GroupModeChanged_Forgotten`;
  - `TargetDropped_Forgotten`, `TargetDies_Forgotten`, `Recalled_Forgotten`;
  - `LootOnTheWay_AsToday`: with no enemy near the character still picks it up;
  - `LeaderRemembers_FocusFollows`: the leader's remembered target is the group's focus, for a member that has it within its own search distance and leash; `Spread_RememberedIsClaimed`: a later member takes another enemy.
- [ ] **Step 3: write it.** The remembered target takes the place of a picked one in `Decide`, before `SetLeaderTarget`, so everything after it treats both alike (looped skills too: a buff that needs a target counts it). In spread it is claimed, also in `Decide`. `Remember` follows a walk toward a picked target, `Forget` the reach the character fights at once that covers it. `Spend` follows a walk toward a remembered one, and any looped skill or consumable used while one is remembered. A walk to loot or to a body to raise leaves the memory as it is. A character under manual control forgets.
- [ ] **Step 4: green:** `ChaseAutobattleTests|CharacterAITests|DefendModeTests|FocusModeTests|SpreadModeTests|CharacterSearchTests|AutobattleReviveTests|BasicAttackUseTests|HandUseTests|ShippedWaterTests|SimStateHasherTests|UnitFactoryTests`; format; commit.
- [ ] **Step 5: speed,** as in Task 1, with `CharacterDecisionSystem`. Then the reviews.

### Task 3: The field, the two shares, and the cost

**Reviewers:** performance, design

**Files:** `Content/ShippedChaseTests.cs` (new), `Performance/ZoneRoundTheStream.cs`, `Simulation.unity`, `measurements.md`.

- [ ] **Step 1: how long ways are.** For pairs within the search distance on the shipped field, printed: the smoothed way against the straight line past a lone tree, past a group of trees, round a fence, round the water. `DetourPercent` lies above the lone trees, and only that is asserted: round fences and water the share runs down to nothing near their ends, where the way is as good as straight.
- [ ] **Step 2: how long walking takes.** Units really walk sampled ways round the stream and the camp's fence, alone and twelve together; printed: the distance `Spend` would count against the way's length, and the longest a unit stood blocked. `ChaseRoomPercent` covers the slowest that isn't stuck. **If twelve together need more than 50, report before raising it.**
- [ ] **Step 3: `Field_AcrossTheStream_Arrives`,** enemies and characters, sampled by a fixed seed, a slowed enemy among them. Everyone arrives whose way is longer by `DetourPercent` still after the first step, when it is first measured, whether it saw its target, up to the very edge of its aggro range or search distance, or was shot. The others are printed, since they may be lost as on open ground; those whose way was longer when they set out, hardly above the share, are counted. It prints how many arrived only by memory, the longest way and the longest `WalkLeft`, and asserts that no path was partial.
- [ ] **Step 4: `Field_WaysRound_PastOtherZones_Printed`:** the sampled ways of characters that come within `DefaultSearchRadius` of another enemy type's zone, for Yura's first point.
- [ ] **Step 5: cost,** in an agreed quiet slot, in the order base, branch, branch, base: the two of Task 1, `BigField_FourGroups_TickUnderCeiling`, `BigField_LongWaysRound_Printed` (searches and closed cells too: here units chase longer), `BigField_ZoneRoundTheStream_TickUnderCeiling` with its walking round. Printed too: how many units a tick follow by memory alone and the searches of these, for a crowd whose target keeps moving (`LongWaysRound` clears the memory each round), and the worst tick and its cells for `BigField_FourGroups`, since a leader's remembered target may send its whole group on a long way at once. The ceilings stay.
- [ ] **Step 6:** numbers into `measurements.md`; commit.

### Task 4: "No clear way." for a charge at a near enemy behind water, and the docs

**Reviewers:** architecture, design

**Today:** the charge's minimum range is asked before its way. So a named enemy across a narrow stream or behind a tree, nearer than `MinRange`, is refused with "Too close.", though the straight way to it is blocked as well: whoever steps back as told does not charge, but walks round.

**Proposed:** when the enemy is too near *and* the way there is blocked, the words are "No clear way.", which the game already has. "Too close." stays for a free way. For a shot with a minimum range, "No clear shot." in the same way. Nothing else changes: it is refused at once, and nobody walks round. Next to a tree the player may step aside and then read "Too close."; both were true. "Too close." is Yura's word for the minimum, so this goes into the report.

**Files:** `Sim/AI/ManualOrders.cs`, `Sim/Combat/SkillReach.cs`; test `AI/HandUseTests.cs`; design `skills.md` (Range by level and minimum range; Charge), `interface-and-graphics.md` (Out of reach; the refusals), `combat.md` (the rule itself, by Search distance, with what waiting costs, that a rest of the walk stays while the way is straight, and that nothing of it is saved; Autobattle; the group target modes, in Defend also that an enemy that only remembers a member counts as attacking it; Taunt, that its end doesn't end a chase round something; Enemies answer; the planned passive enemies, whose calming down must say which of the two wins; Leash and the other place that points to Water), `world-and-locations.md` (the provisional entry goes; the stream's `WaterChaseTicks`; what the zones' spacing promises), `README.md` (State on); guidelines `tick.md`, `testing.md`; `roadmap.md` (the entries on autobattle and the slowed enemy go, the plan's row).

**Interfaces:** `SkillReach.HasClearLine(in UnitBody user, in UnitBody target, in ShotLine line)`: true for a skill that needs none; `Covers` calls it.

- [ ] **Step 1: tests,** red: `ByHand_TooCloseAcrossWater_NamesTheWay` and `ByHand_TooCloseBehindATree_NamesTheWay` ("No clear way.", nothing spent, it stands), the shot's case ("No clear shot."); `ByHand_TooClose_SaysSo_StandsStill` and `ByHand_WayCleared_ThenTooClose_SaysTooClose` stay as they are.
- [ ] **Step 2: write it** in `ManualOrders.TryHandUse`: `IsStartRefused` gets "the way is blocked" also for a start that is `TooClose` without a clear line. The swing start (`SkillHits`) and autobattle keep their order of checks, so they cast no ray more.
- [ ] **Step 3: docs,** green (`HandUseTests|ChargeTests|SkillExecutionTests`), format, commit.

## Next, on its own branch: whoever can reach the enemy from this shore shoots from it

**[Yura, 2026-12-24]** Ideally, whoever can reach the enemy from its own shore shoots without going round. **[builder]** This is read as one general rule: for an attack order, a skill used by hand on a named unit and a character on autobattle, whatever stands between, water or a fence, a heal for a named ally too. Whoever needs to stand next to its target, and the charge, go round as before.

**Today:** whoever has the target in reach with a clear line shoots from where it stands. Otherwise it follows the path to the target and stops at the first place on it from which reach and line hold. That path leads to the bridge, not to the shore opposite. So an archer a few steps short of its reach walks on, often most of the way round. Only a use at a *place* on or across deep water picks the nearest cell that reaches it (`ManualOrders.TryFindStand`).

**Two questions, kept apart:** *whom* a unit keeps after is the chase rule of this plan, *where* it stands to use its skill is the next one. Tasks 1 to 4 build nothing of the second and leave its place free: `ChaseMemory` only names a target, and the walk toward it is set in one place in each decision system. The next plan has one thing to settle here: while a unit walks to a stand, its path leads there and says nothing about the way to the target.

**For the next plan:**
- The nearest cell is the nearest by the way walked, not as the crow flies, or it may lie on the far bank.
- **Cost:** a choice may cast up to about a hundred rays (estimated), too many for a crowd each tick. The chosen cell, or "there is none", stays until the target has moved `RetargetDistance`; cells nearest to the unit are asked first; only so many units may choose in one tick, and the others walk on as today until their turn. A speed test with archers on autobattle behind fences and water comes with it. It also prints a case no test shows yet: several enemy zones that go round something after a moving party in the same tick as the walkers' long searches, estimated at about 13 ms beside the ceiling of 20 ms (`BigFieldWorstTickCeilingMs`).
- **Enemies with bows:** proposed, the same rule, since a rule for one side only would be a special case. It makes them harder: a bandit archer a few steps short of its reach steps up and shoots within a second or two, where today it spends the way round walking. It also stays on its own side, so whoever steps back out of its reach is not run down from behind. This change of difficulty is Yura's to decide.
