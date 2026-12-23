# Walking up to a skill's target: plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`.

**Status:** agreed with Yura (2026-12-23), in work on `skill-walk-to-target`, cut from `target-aiming` (PR #88), a PR of its own after that one.

**Goal:** a skill used by hand on a target out of its reach makes the character walk up and use it there, as in Dota 2.

**Spec:** `docs/design/interface-and-graphics.md`, Controls. Yura, 2026-12-23, on a click on a target out of reach: "walks up and uses it, as in Dota 2": the character walks to the target until the skill reaches it, and any new order cancels it.

**Architecture:** a use by hand already waits in `ManualOrder` until a swing ends, and an attack order already walks into reach and on to a clear line (`DecisionContext.Approach`). The waiting use gets that same walk; `AimedUnitReader` stops refusing for reach and line.

## Global constraints

- One rule for the walk: `DecisionContext.Approach`. Systems set move intents, never positions.
- One answer for the click, the second press and the outline: `AimedUnitReader`.
- Autobattle, place skills (cut to their reach, as before), and uses with no named unit don't change.
- An unchanged frame allocates nothing. English only; analyzer warnings PIT0001 to PIT0004: none. No new ceiling, and none raised.

## Decisions

- **Whom [Yura]:** every named target of an aimed skill: **[builder]** an enemy, a member of the group, a dead member's body.
- **The walk [Yura]** goes on until the skill reaches the target; **[builder]** for a shot until its line is clear too, as a bow's attack order walks. A moving target is followed.
- **What cancels it [Yura]:** any new order. **[builder]** A move or attack order that arrives while the character walks for a use drops the use, silently; another use that is accepted replaces it; `Space`, the recall, death and a switch of the watched group drop it as they drop any waiting use. Selecting another character doesn't.
- **A use that still waits for a swing [builder]** survives a move or attack order, as before, but no longer walks after it: the later order wins, so out of reach when the swing ends it is refused ("Out of range.", "No clear shot.").
- **The orders beside it [builder]:** an attack order given before goes on after the use. A move order given before ends when the walk starts. On its way the character makes no basic attacks.
- **When it ends without a use [builder],** with the reason and nothing spent: the target dies, leaves or can't be raised any more (the words of today), no path leads there ("No way there."), or the skill can't be used any more (mana, gear, item, cooldown: asked each tick, so it doesn't walk for nothing).
- **Aiming [builder]:** the outline marks every valid target, near or far; the ring still shows the reach. A click on it ends the aiming. "Out of range.", "Too far to raise." and "No clear shot." are no longer said for a click on a unit.
- **Raising [builder]:** walks to the body as well; the scroll is used up only when the reading starts, as today.
- **The slot pressed again does nothing [Yura, 2026-12-23]** ("on a double press nothing may be done"): **[builder]** for every aimed skill, at a place too, and for the scroll: nothing is used or said, and the aiming goes on; only a click uses the skill. It replaces the second press of PR #88 and of Plan 06 M6. Healing oneself is a click on oneself. A first press of a raising with no body in the location stays a use that says there is nobody to raise.

## Review focus

- A target that keeps just out of reach; one that dies on the way; two members walking to raise the same body.
- An order in the same tick as the use, before and after it.
- Melee reach of 0.5 against a walking enemy: the use goes off and doesn't stutter.
- A healer that names itself never walks.
- A target behind a wall, in a closed room, on the edge of the map.

---

### Task 1: The walk in the simulation

**Files:** `Sim/Roster/CharacterComponents.cs` (`ManualOrder`: whether the waiting use may walk), `Sim/AI/ManualOrders.cs`, `ManualCommandSystem.cs`, `DecisionContext.cs`, `HandUseRefusal.cs`, `RaiseTargets.cs`, the state hash.

- [ ] **Step 1: failing tests** in `HandUseTests` and `AimedUseTests`: for an enemy (melee, shot), a member and a body, each out of reach: the character walks, uses it from reach, spends mana, cooldown and item only then, and stands or goes on with its attack order; a shot behind a wall walks to a clear line; a walking target is followed; each cancel and each ending of the Decisions, with its words and nothing spent; the swing case, with and without a later order; a move order before; an order and a use in one tick; no basic attack on the way; the member itself; autobattle unchanged. Existing tests that expect a refusal for reach or line change, each named in the report.
- [ ] **Step 2:** implement.
- [ ] **Step 3:** docs: the lines of `docs/design/interface-and-graphics.md`, `combat.md`, `characters-and-progression.md` and `docs/architecture/guidelines/systems.md` on a use out of reach.

### Task 2: Aiming at far targets

**Files:** `Presentation/Input/AimedUnitReader.cs`, `AimedStrike.cs`, `Aiming.cs`, `Presentation/Units/AimedUnitHighlight.cs`, their tests, `Tests/PlayMode/ScreenshotTour.cs`.

- [ ] **Step 1: failing tests:** the outline and the click on an enemy, a member and a body out of reach and behind a wall; what is still refused (nobody there, a body that gets up); the slot pressed again, by key and by click, for each kind of aimed skill, over a target, over the ground, over the UI and in the frame of the first: nothing sent or said, still aiming; one click ends the aiming; no ray is cast any more for the outline; in a real run a far click ends in the use.
- [ ] **Step 2:** implement; remove what only the reach and the line needed (the ray and its cache), and what only the second press needed (`AimedStrike`, `Aiming`, `BottomBarController`).
- [ ] **Step 3:** the tour: an enemy outlined beyond the ring.
- [ ] **Step 4:** docs: Controls, `interface-bars-and-panels.md`, `presentation-input-and-settings.md`, `presentation-units-and-world.md`, the roadmap row.

One commit per task. Reviewers: Task 1 architecture and design; Task 2 architecture, ui, design, performance.
