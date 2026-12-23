# Skills on one target, aimed: plan

> **For agentic workers:** REQUIRED SUB-SKILL: superpowers:subagent-driven-development, with Pit's overrides in `docs/process.md`.

**Status:** agreed with Yura (2026-12-23), Tasks 1 to 4 built on `target-aiming` (PR #88, not merged), a PR of its own after PR #86, which is merged.

**Goal:** a skill used by hand on one enemy, and the heal, is pressed first; then the player points at the target, which gets the yellow outline, and clicks. (The same key again used it at once until Task 4.)

**Spec:** `docs/design/interface-and-graphics.md`, Controls (Aimed by hand, At a unit). Yura, 2026-12-23: "the same system for buffs and skills on a target", and, on how skills on one enemy are used by hand, "choosing the target, a second press at once": press, point, click; the second press of the same key strikes at once, the enemy under the cursor or whom the game picks. Later the same day he chose the target by hand only, as in Dota 2: Task 3; and then that the slot pressed again does nothing: Task 4.

**Architecture:** PR #86 made `Aiming`, `AimedUnitReader`, `AimedStrike` and `UnitOutline` for a dead member's body. This adds two more kinds of target to them, a living enemy and a living ally, and the rules in `Pit.Sim` for a named ally and a binding target.

## Global constraints

- One answer for the click and the outline: `AimedUnitReader`.
- *(Replaced by `2026-12-23-skill-walk-to-target.md`: at a unit neither is asked, the character walks up.)* Reach and line are judged by the simulation's own rules (`CombatRules.ReachOf`, `SkillReach`, `ShotLine`) from simulated positions.
- Autobattle doesn't change. Skills on oneself, the group and all around, toggles, potions and place skills work as before.
- An unchanged frame allocates nothing. *(Replaced by `2026-12-23-skill-walk-to-target.md`: no ray at all.)* While a shot is aimed at an enemy one ray is cast for each tick the answer is asked in, and none otherwise: so at most one a frame, but for a refused click with a new tick before the same frame's outline, where the fresh answer is worth a second.
- English only; analyzer warnings PIT0001 to PIT0004: none. No new ceiling, and none raised.

## Decisions

- **Which skills [Yura]:** every skill on one enemy (`SkillBlob.TakesNamedEnemy`) and on one ally (`SkillTarget.Ally`, the heal today; a later buff on one ally comes with it).
- **The first press [builder]** aims whenever the skill could be used at once, also with no enemy near: enemies move.
- **Whom the cursor finds [builder]:** aimed at an enemy only enemies, aimed at an ally only living members of the watched group, the user included; whoever else stands in front is passed over. Where they are hit is where a click hits them today.
- **The outline [Yura]** is the same yellow one, only while a click would use the skill on that unit *(Replaced by `2026-12-23-skill-walk-to-target.md`: near or far.)*. **[builder]** No name: the figure stands and is known.
- **A click [Yura]** on the target uses the skill on it. **[builder]** It gives no attack order, selects nobody and walks nowhere. A click on nobody of the kind ("No enemy there.", for the heal "Only a living member of the group."), out of reach ("Out of range.") or behind a wall for a shot ("No clear shot.") uses nothing, says why, and the aiming goes on. *(Replaced by `2026-12-23-skill-walk-to-target.md`: out of reach and behind a wall the click is taken and the character walks up; only nobody of the kind is refused.)*
- *(Replaced by Tasks 3 and 4.)* **The second press [Yura]** strikes at once: the unit under the cursor if a click would, else whom the game picks as before (attack order's target, nearest; the most wounded). **[builder]** So over a target out of reach the game picks. Only the raising refuses there, as it costs a scroll or a long cast.
- *(Replaced by Task 4.)* **Two quick presses [builder]:** skills with a short cooldown (Spark, Holy bolt) are used often, so the second press works from the very next frame, or later in the same one, and nothing waits for the drawing. The ring of the reach appears only once a unit has been aimed at for `AimRingDelay` (`PresentationConfig`), so a double press doesn't flash it; the outline shows at once, since it marks who is hit. A place skill's shape shows at once, as before.
- **A clicked target is binding [builder]**, as for a body: gone, dead, out of reach or out of line when the use goes off (it may wait for a swing), it is refused with the reason, nothing is spent and nobody else is taken *(Replaced by `2026-12-23-skill-walk-to-target.md`: out of reach or out of line the character walks after it.)*. Once the skill's own swing has started, a target lost by the impact wastes it, as for any use (combat).
- *(Replaced by Tasks 3 and 4.)* **A second press only prefers its target [builder]**, since Yura's second press strikes at once, the enemy under the cursor or whom the game picks: when the unit it named can't be taken any more as the use goes off, the game picks as with nobody named. So `SkillAim` tells a preferred unit from a clicked one. Raising stays binding in both.
- **The clicks after an aiming [builder]:** for `AimClickGuard` (`PresentationConfig`) after an aiming of any kind ended by a click's use or by itself, left clicks on the world do nothing, so a double click doesn't also select, attack or walk. Not after `Esc`, a right click, another character or group (or, *until Task 4*, the slot's second press); a slot pressed meanwhile aims, and its clicks are its own.
- **Slots used at once name nobody any more [builder]:** the enemy under the cursor counted at the first press; now that press aims. `Aiming.AimAtUnit` goes.

## Review focus

- A crowd: the front unit of the wanted kind under the cursor, not one of the other kind before it.
- The target dies or leaves while the use waits for a swing.
- The heal on oneself, at full health, and on a member of another group.
- A shot past a tree: the outline, the click and the simulation agree.
- The character's attack order goes on during and after the aiming.

---

### Task 1: The rules in the simulation

**Files:** `Sim/AI/ManualOrders.cs`, `HandUseTarget.cs`, `HandUseRefusal.cs`, `Sim/Combat/SkillAim.cs`, `Sim/Content/ContentBlob.cs` (`TakesNamedAlly`, `TakesNamedUnit` where it saves a repeated choice).

- [ ] **Step 1: failing tests** in `HandUseTests`: a named ally in range is healed although another is more wounded; the user names itself; a named ally at full health is healed (as today's use is); nobody named: the most wounded; a named enemy in reach comes before the attack order's; a named enemy or ally that is dead, gone, in another location, of another group, out of reach, or for a shot out of line at the time of the use: refused with its reason, no mana, cooldown or item spent, nobody else hit or healed; the attack order beside it stays; an enemy named for a heal and an ally named for an attack are refused the same way; autobattle's picks unchanged.
- [ ] **Step 2:** implement. Existing tests that expect the fallback of a named enemy change to the new rule, each named in the report.

### Task 2: Aiming at enemies and allies

**Files:** `Presentation/Input/Aiming.cs`, `AimedUnitReader.cs`, `AimedStrike.cs`, `AimedPlaceReader.cs` (the ring), `WorldPointer.cs` (a pick of one kind), `Presentation/Units/AimedUnitHighlight.cs` (any view; the name only for a body), `UnitOutline.cs` (Step 3), `UI/BottomBar/BottomBarController.cs`, `UI/Common/ContentFacts.cs` ("Aimed with the mouse").

- [ ] **Step 1: failing tests**
  - Aiming and bar: the first press of an attack skill and of the heal aims and sends nothing, also with no enemy near; a click on the target sends that unit and ends the aiming; each refusal above says its reason, sends nothing, neither walk, attack nor selection, and keeps the aiming; the second press over a target in reach, over one out of reach, over the ground and over the UI; a second press in the next frame and in the same one sends the use without a frame of delay; `Esc`, the right click, a switch to Fireball and to the resurrection and back; self, group, around, toggle and potion slots at once.
  - Picking: an ally before an enemy and an enemy before an ally at one point; the front one of two of a kind.
  - Outline: only the unit a click would take; none on a blocked shot; it follows a walking target; gone when the target dies or the aiming ends; the ring not before `AimRingDelay`, with no flash on a double press, and at once for a place skill; no name on a standing unit, the name still on a body.
  - The outlined unit is the one a real click hits, at both edges of the reach, for a melee skill, a shot and the heal.
- [ ] **Step 2:** implement.
- [ ] **Step 3: the outline's draws** (left from PR #86's performance review): the copies join the merged draw by a property block and an order per layer, if a count in the style of `MergedDrawTests` shows fewer draws and the picture stays the same; else leave it and write down the count.
- [ ] **Step 4:** a stop of the screenshot tour: an enemy in a small crowd outlined by an attack skill, an ally outlined by the heal, the default zoom.
- [ ] **Step 5:** docs: `docs/design/interface-and-graphics.md` (the paragraph on an enemy under the cursor goes; At a unit covers all three kinds), `skills.md`, `interface-bars-and-panels.md`, `combat.md` and `characters-and-progression.md` where they speak of a named target, `docs/architecture/presentation-input-and-settings.md`, `presentation-units-and-world.md`; a row in `docs/plans/roadmap.md`. Yura's decisions as **[Yura, 2026-12-23]**, ours as **[builder]**.

### Task 3: The player picks, as in Dota 2

Yura, 2026-12-23, after seeing Task 2: "the idea is choosing the target by hand, as in Dota 2". It replaces what the Decisions and Tasks 1 and 2 say of the second press: the game picks no target for an aimed use by hand any more. Where they differ, this task holds.

- *(Replaced by Task 4.)* **A second press on one enemy [Yura]** uses the skill on the enemy under the cursor if a click there would. Else it uses nothing, says what that click would say, and the aiming goes on; over the UI there is nobody under the cursor ("No enemy there.").
- *(Replaced by Task 4.)* **A second press of the heal** (any skill on one ally) goes to the member under the cursor, at full health too **[Yura]**; with none there, also over the UI, to the user itself, as Dota's double press does **[builder]**. A member under the cursor out of reach is refused, as for a click.
- **It is as binding as a click [builder]:** lost before the use goes off, it is refused with the reason and nothing is spent. `SkillAim.IsPreferred`, its order within a tick, its place in the state hash and the fallback in `ManualOrders` go.
- *(Replaced by Task 4 but for `AimClickGuard` and autobattle.)* Raising, place skills, the ring's delay, `AimClickGuard` (not after a second press that used the skill), autobattle, and what a use without a named unit picks in the simulation (a request with no aim) stay.

**Files:** `Sim/Combat/SkillAim.cs`, `Sim/AI/ManualOrders.cs`, `ManualCommandSystem.cs`, `Presentation/Input/AimedStrike.cs`, `Aiming.cs`, `AimedUnitReader.cs`, `UI/BottomBar/BottomBarController.cs`, the tests of Tasks 1 and 2, `SimStateHasher`.

- [ ] **Step 1: failing tests** in `TargetAimingTests`: the second press over an enemy in reach, out of reach, behind a wall, over the ground, over an ally, over the UI, in the same frame as the first; the heal's over a wounded member, one at full health, one out of reach, the ground, an enemy, the UI. Each: what is sent, the words, whether the aiming goes on. In the simulation a unit named by a second press and lost while the use waits is refused.
- [ ] **Step 2:** implement; delete what only the preferred unit needed, its tests too.
- [ ] **Step 3:** docs: every line in `docs/design` and `docs/architecture` that says the second press falls back to the usual target, prefers a unit, or does what one press did before.

One commit per task. Reviewers: Task 1 architecture and design; Task 2 architecture, ui, design, performance.

### Task 4: An aimed slot pressed again does nothing

Yura, 2026-12-23 (20:02): "on a double press nothing may be done". It replaces the second press of Tasks 2 and 3 and of Plan 06 M6.

**Decisions**

- **The slot of the skill being aimed, pressed again [Yura]:** by its key or by a click on it, does nothing: nothing is used, nothing is said, and the aiming goes on. **[builder]** For every aimed skill: at a place, at an enemy, at an ally, at a body, and for the scroll; over the field and over the UI, and in the frame of the first press too. Only a left click in the world uses the skill; a right click and `Esc` call it off; another slot does what it did.
- **Healing oneself [builder]** is a click on oneself.
- **A use that names nobody [builder]** is no longer sent for a skill that raises either, so the game never picks whom to raise for the player. A first press with no body here still says that there is nobody to raise.
- **The ring [builder]** comes at once: its delay (`AimRingDelay`) was there only for the flash of a double press.
- The guard after a click (`AimClickGuard`) stays.

**Files:** `AimedStrike`, `Aiming`, `AimShape`, `PresentationConfig` and its asset, `BottomBarController`; in `Pit.Sim` what only a use that names nobody needed (after a check of its other callers); their tests, the screenshot tour, the docs.

- [ ] **Step 1: failing tests:** for each kind of aimed skill, by key and by a click on the slot, over a target, over the ground, over the UI and in the frame of the first press: nothing sent, nothing said, still aiming, and a click then uses it; a click on oneself heals oneself; the ring is there in the first frame.
- [ ] **Step 2:** implement: remove `StrikeAtCursor`, `isClick`, the delay and whatever else only the second press needed. The first press of a skill that can't be used now never lets the game pick somebody (a raising too).
- [ ] **Step 3:** docs: every line on the slot pressed again, and the ring's delay, in `docs/design/` and `docs/architecture/`, tagged as above; the older decisions of this plan marked as replaced.
