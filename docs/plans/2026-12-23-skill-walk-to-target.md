# Walking up to a skill's target: plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`.

**Status:** agreed with Yura (2026-12-23), 6 of 6 tasks built and reviewed on `skill-walk-to-target` (PR #89), not merged; left: the timed tests, `MergedDrawTests`, `UiSmokeTests` and the screenshot tour in one quiet slot; order of work: Tasks 1, 2, 4, 3, 5, 6; cut from `target-aiming` (PR #88), a PR of its own after that one.

**Goal:** a skill used by hand on a target out of its reach makes the character walk up and use it there, as in Dota 2.

**Spec:** `docs/design/interface-and-graphics.md`, Controls. Yura, 2026-12-23, on a click on a target out of reach: "walks up and uses it, as in Dota 2": the character walks to the target until the skill reaches it, and any new order cancels it.

**Architecture:** a use by hand already waits in `ManualOrder` until a swing ends, and an attack order already walks into reach and on to a clear line (`DecisionContext.Approach`). The waiting use gets that same walk; `AimedUnitReader` stops refusing for reach and line.

## Global constraints

- One rule for the walk: `DecisionContext.Approach`. Systems set move intents, never positions.
- One answer for the click and the outline: `AimedUnitReader`.
- Autobattle, place skills (cut to their reach, as before; until Task 5), and uses with no named unit don't change.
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
- **The slot pressed again** does nothing and only a click uses the skill: PR #88 (`2026-12-23-target-aiming.md`, Task 4).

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

- [ ] **Step 1: failing tests:** the outline and the click on an enemy, a member and a body out of reach and behind a wall; what is still refused (nobody there, a body that gets up); one click ends the aiming; no ray is cast any more for the outline; in a real run a far click ends in the use.
- [ ] **Step 2:** implement; remove what only the reach and the line needed (the ray and its cache).
- [ ] **Step 3:** the tour: an enemy outlined beyond the ring.
- [ ] **Step 4:** docs: Controls, `interface-bars-and-panels.md`, `presentation-input-and-settings.md`, `presentation-units-and-world.md`, the roadmap row.

### Task 3: The target from the group panel

Yura, 2026-12-23 (21:20), yes to: "while you pick the heal's target, a click on a member in the panel heals it, a click on yourself heals yourself", as in Dota 2.

**Decisions**

- **While a skill on one ally is aimed [Yura],** a left click on a member's entry in the group panel uses the skill on that member, on the user's own entry on the user itself. **[builder]** It is the click on the figure in every way: the same answer (`AimedUnitReader`), the same strike (`AimedStrike`), the guard after it, a far member is walked up to, and nobody is selected.
- **The resurrection and its scroll [builder]** take a dead member's entry the same way.
- **An entry the skill can't be used on [builder]** (another group's member, a dead one for the heal, a living one for the raising, one that already gets up) says what a click on the figure says, and the aiming goes on; it selects nobody.
- **Anything else aimed, an enemy or a place, or nothing [builder]:** the click selects as before, which ends the aiming when it is another character. So do a group's header and the rows of the groups window at all times. A right click on an entry stays the panel's.
- **The outline [builder]:** while the cursor is on the entry of a member the skill can be used on, that member's figure has the yellow outline, on the screen or off it. A body that is at least partly on the screen has its name as well, whole on the screen at each of its four edges; one wholly off it has none, since its entry says it.

**Review focus:** the click guard (a double click on an entry must not select after the use); the entry of a member who is off the screen, hidden behind a wall or in another location; the panel redrawn under a resting cursor; a member that dies between hover and click; an entry hovered while the aiming starts; one frame of outline on both the entry's member and a figure under the panel.

**Files:** `UI/GroupPanel/GroupPanelController.cs`, `MemberEntryView.cs`, `Presentation/Input/AimedUnitReader.cs`, `AimedStrike.cs`, `Aiming.cs`, `Presentation/Units/AimedUnitHighlight.cs`, their tests, the tour, the docs.

- [ ] **Step 1: failing tests** for each decision and each line of the focus, through the panel's real view.
- [ ] **Step 2:** implement: `AimedUnitReader` answers for a unit as it does for a screen point, by the same checks; the panel only says whose entry is clicked or hovered.
- [ ] **Step 3:** the tour: a heal aimed with the cursor on a member's entry, the figure outlined.
- [ ] **Step 4:** docs: Controls and the group panel in `docs/design/`, `presentation-input-and-settings.md`, the roadmap row.

Reviewers: ui, design, architecture.

### Task 4: A started use lands on the one the player named

Yura, 2026-12-23 (21:21), yes to: "a started skill is lost only when the target died or left the location; basic attacks and autobattle as before."

**Decisions**

- **A use by hand on a named enemy or member [Yura],** once its swing has begun, lands at every impact though the target left the reach meanwhile; it is lost only when the target is dead or gone from the location. Basic attacks (an attack order's too) and autobattle's uses keep the check of the range at the impact.
- **[builder]** The range is still asked when the swing starts. The side the skill wants is still asked at the impact. A clear line is not asked at the impact, as before. A resurrection keeps its own rules, as a body lies still.
- **[builder]** A swing remembers that its target was named by hand; the state hash holds it, and the save if it holds swings.

**Files:** the swing component and its start, `ManualOrders`, `SkillHits`, the impact system, a shot's arrow if it asks for the range again, the state hash, their tests; `docs/design/combat.md` (Hit timing, Bows), `interface-and-graphics.md` (Whom a waiting use takes).

- [ ] **Step 1: failing tests:** a heal, a melee skill with two hits and a shot, each on a target that leaves the reach after the start: lands; the target dead or in another location: lost as today; the same skills by autobattle and a basic attack: lost out of reach, as today.
- [ ] **Step 2:** implement. **Step 3:** docs.

Reviewers: architecture and design.

### Task 5: Walking up to a far place

Yura, 2026-12-23 (21:33), yes to: "a click past the reach leads the character until the point is in reach, and it strikes there; a cone as now."

**Decisions**

- **An area skill aimed at a point (Fireball) [Yura]:** a click past the reach is no longer cut to the reach: the character walks until the point is in reach and uses the skill there. **[builder]** The walk is that of Tasks 1 and 2 in every way: what drops it, "No way there.", nothing spent before the use.
- **A cone (Cleave) [Yura]** stays as it is: used at once, it points at the cursor.
- **A red place [Yura]** stays refused at the click. **[builder]** Near or far, it is red while a wall stands on the straight line from where the character stands to the point. *(Replaced by Task 6: only a place within the reach is red.)* Is the line blocked only once it has walked there, it walks on until it is clear, as toward a unit.
- **A later order [builder]:** a use that waits for a swing and lost its walk to one is refused out of reach ("Out of range."), not cut to the reach.
- **The shape [builder]** follows the cursor past the ring instead of stopping at its edge; the ring still shows the reach. A cone's shape is as before.
- **Autobattle** doesn't change.

**Review focus:** a point on a tree, in a wall, outside the map; the point exactly on the ring; a point in a closed room; a looped or stale aim; the cone at any distance.

**Files:** `ManualOrders`, `SkillAim` (`Clamped`), `ManualCommandSystem`, `AimedPlaceReader`, `AimShape`, their tests, the tour, the docs.

- [x] **Step 1: failing tests. Step 2:** implement; what only the cut to the reach needed goes, unless the cone needs it. **Step 3:** the tour: a Fireball's shape beyond the ring. **Step 4:** docs.

Reviewers: architecture, design, ui.

### Task 6: A far place behind an obstacle

Yura, 2026-12-23, yes to: "Red will be only a blocked place within the radius; to a far one the character walks up to where it can be seen from."

**Decisions**

- **Past the reach [Yura]** an obstacle in the way now doesn't make the place red: the click is sent, and the character walks until the point is in reach with a clear line. **[builder]** The reach is the drawn ring, by the comparison the simulation makes (`SkillReach.IsPointInRange`).
- **Within the reach [Yura]** a place behind an obstacle stays red, and its click refused.
- **A far point nobody can reach or stand on [builder]** has the normal color; the simulation says "No way there.", as in Task 5.

- [x] Failing tests, then `AimedPlaceReader`, then the docs.

One commit per task. Reviewers: Task 1 architecture and design; Task 2 architecture, ui, design, performance; Task 3 ui, design, architecture; Task 4 architecture and design; Task 5 architecture, design, ui; Task 6 architecture and design.
