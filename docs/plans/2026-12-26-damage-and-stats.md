# Plan 10 — damage and base stats: implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** written, waits for Yura's yes. No code yet.

**Goal:** Attack comes from the weapon, defense divides damage, six base stats strengthen the rest, and two weapons strike twice.

**Architecture:** The rules stay where they are: the damage formula in `CombatRules`, the final stats in `StatRules`. A character gets two small components, its base stats and what its hands hold; the stat job reads them, and enemies, which have neither, count as today. The weapon's flat `Attack` stays an ordinary item modifier, so enhancement, item cards and the shop need no new path.

**Tech Stack:** as in [Plan 07](2026-12-24-07-classes.md).

**Spec:** `docs/design/stats-and-damage.md`.

**Approaches:** (1) six base stats fixed by the class, over a weapon's attack; (2) the same with points given out at each level, which needs a window, a reset and a save field, and can be added later without touching a formula; (3) only the new formulas, without base stats. Yura chose the first.

**Order:** one milestone, one PR, branch `damage-and-base-stats-code`, on Yura's PC after Plan 09 M2, whose `Swing.HitIndex` draws the second blow. Before the demo's items (Plan 08 M3), which are then made with the new numbers.

## Global Constraints

- `CLAUDE.md` and the guidelines hold. Every number is content or config, a placeholder; no balance reports.
- **The chunk budget:** an enemy's chunk still holds sixteen (`TauntTests.Enemy_ChunkHoldsSixteen`): the new components are only on characters, and `StatBlock` gets no new field.
- **Old saves load as they are:** a save holds the level and the items, not the stats. No key changes.
- **Each task moves the numbers its own rule needs**, by a throwaway batchmode script, so its tests with the shipped content are green; Task 3 sets the rest and looks at the whole.
- **Hundredths:** health, both attacks, both defenses, damage and heals are `int` hundredths of a point in the simulation, as the regeneration is today; assets and modifiers stay whole points, and only `StatRules`, the content builders and `SimConfigAuthoring` (`MinDamage`) multiply. What is at least 1 today, a hit, a heal, a hit of damage over time, stays at least a whole point.
- The speed ceilings stay (`docs/process.md`, "Test runs").

## Review Focus

1. A pair with a very weak second weapon, also with a passive's flat attack, a stance and an enhanced weapon. Its basic attacks never deal less a second than the stronger weapon alone. → Task 4.
2. The weapon is swapped, taken off or destroyed by a scroll in the middle of a swing. No division by zero, no blow with the wrong share. → Tasks 2, 4.
3. Defense lowered by several debuffs at once. It never reaches 0 and damage never overflows. → Task 1.
4. A new hire of every class with its starting gear, on autobattle against a rat and a bandit. It wins or loses about as fast as today, and nobody hits for `MinDamage` alone. → Task 3.
5. Members of one group with different Dexterity on a long walk. They stay a group. → Task 2.

---

### Task 1: defense divides

**Reviewers:** architecture, design, performance. **Read:** design stats-and-damage.md, combat.md; guidelines content, testing.

**Produces:**

- `CombatRules.DefenseUnit` (100), set on `SimConfigAuthoring`; `CalculateDamage` with attack × percent × `DefenseUnit` / defense for each part, computed in `long` (attack and defense in hundredths, `DefenseUnit` in points: the result is in hundredths); a floor of 1 point for both defenses in `StatRules`; the bake refuses a class or an enemy without defense or magic defense.
- `Health`, `DamageRequest`, `HealRequest`, `HitEvent`, `HealEvent`, a hit of damage over time and the final `MaxHp`, attacks and defenses in hundredths;
- Regeneration adds its hundredths straight to health, so `HealthRegen.Fraction` goes, and `StatRules.ApplyRegen` takes its share of a maximum that is in hundredths already; mana keeps its whole points and fraction. A `HealEvent` of regeneration is raised for the whole points gained.
- The shown numbers go through one place in the UI, presentation and the debug panel (whole points; health rounded up).

The numbers of this task: the defense of classes, armor, jewelry, sets and enemies. A new character without armor about 60, in full gear of rank 0 about 130, of rank 1 about 200; magic defense about the same; enemies from 60 for a rat to 150 for a bandit. Flat defense in effects becomes a percent.

- [ ] Tests: attack 200 against defense 50, 100, 200 and 400 gives 400, 200, 100 and 50; a physical and a magic part each meet their own defense and are added; `MinDamage`; a skill without percents gives 0; the largest stats don't overflow; a defense of 0 counts as 1.
- [ ] Tests, hundredths: a hit of 16.35 takes 16.35 and shows 16; a unit with 0.3 health lives and shows 1; a kill, a heal to full, the heal threshold and a regeneration step count to the hundredth; the largest health doesn't overflow.
- [ ] Damage over time still ignores defense, and heals too.

### Task 2: the weapon and the base stats

**Reviewers:** architecture, design, performance. **Read:** design stats-and-damage.md, characters-and-progression.md; guidelines systems, content, items, saving, testing.

**Produces:**

- `ItemAsset.AttackSpeed` (percent, weapons only) and `ItemBlob.AttackSpeed`; the bake asks for it above 0 on every weapon but the shield, with a flat `Attack` and `MagicAttack` above 0, and refuses it elsewhere.
- `BaseStatBlock` with the six stats on `ClassAsset`; `StatType` gets `Strength = 220`, `Dexterity = 230`, `Vitality = 240`, `Intelligence = 250`, `Wisdom = 260`, `Willpower = 270`, which only modifiers use and `StatBlock` refuses, with a check in the bake that an enemy's effect never changes one.
- `CharacterStats` (the class's six) and `HeldWeapons` (the attack and magic attack of each hand, enhancement included, and its speed) on characters, by `CharacterFactory`. `ApplyPermanentStatsSystem` writes `HeldWeapons` and leaves a weapon's flat attacks out of the modifiers, so they never count twice.
- `StatRules` with `NeutralBaseStat`, a percent for each pair of the design's table and `LevelBonusPercent`; `CalculateFinalStats` by the design's one formula. A level-up marks the stats dirty as today; `GrowthPerLevel` keeps health and mana only, checked by the bake.

The numbers of this task:

- Every weapon's attacks and speed, the classes' bare hands and base stats. `rusty_sword` 15 attack, `iron_sword` 20, `long_sword` 23. For weapons of one step, compared with a one-handed one: two-handed 150% attack and 80% speed, a bow 200% and 50%.
- Base stats between 20 and 40, `NeutralBaseStat` 30: the warrior leads in Strength and Vitality, the archer in Dexterity, the arcane archer has Dexterity and Intelligence, the mage Intelligence and Wisdom, the healer Wisdom and Willpower.
- The trial percents a point: 3 for both attacks and health, 1 for the rest, half a percent for the move speed.
- The warrior starts with the Rusty sword (classes.md; brought forward from Plan 07 M4), or it would fight with bare hands.

- [ ] Tests, the formula: level 1 and 10; each base stat above, at and below `NeutralBaseStat` on each stat it multiplies and on no other; a bonus not below 10%; one rounding, at the end; an enemy's stats as today.
- [ ] Tests, the weapon: armed takes the weapon's attack and not the bare hands'; bare hands without one; a shield alone counts as bare hands; the weapon's speed multiplies a haste instead of adding to it; `MinSpeedPercent` holds; enhancement raises the attack.
- [ ] Tests: a base stat from an item, a set, a passive and an effect counts, and goes with it.
- [ ] Regeneration stays a share of the raised maximum. A walk of a group whose members differ in Dexterity by the most the content has keeps it within `RegroupDistance`.

### Task 3: the numbers

**Reviewers:** design. **Read:** design stats-and-damage.md, items-and-enhancement.md, classes.md; guidelines content, testing.

**Produces:** the rest of the shipped content in the new numbers; the table of old and new values goes into the PR.

- Health stays as it is. Enemies' attacks are set one by one, not by a factor: today's armor swallows most of them, so the same attack would hurt many times more.
- `bow_shot` becomes 100% with the cooldown of `slash`: the bow's own attack and speed make it a rare strong shot. The `DamagePercent` of bow skills is divided by the 2.5 it had, so that they stand to a plain shot as today; their `MagicDamagePercent` stays. `ImpactTicks` of the bow shot and of physical bow skills are halved, since the bow's speed doubles them.
- Flat attacks of passives and effects are looked at again beside the new weapons.

- [ ] Tests: every shipped weapon has its type's speed; in one step a two-handed weapon has a higher attack and a lower speed than a one-handed one, and a bow the highest and the lowest; the tests that pin shipped numbers follow.
- [ ] By a test that prints it: for each class at levels 1 and 10 with its starting gear, the blows a rat and a bandit take and the share of its health their blow takes, before and after. No blow is `MinDamage`. The table goes to Yura.

### Task 4: two weapons, two blows

**Reviewers:** architecture, design, performance. **Read:** design stats-and-damage.md (Dual wield), combat.md (Several hits in one use), weapon-motions.md; guidelines systems, items, requests, testing.

**Produces:**

- `DualWieldWeakerPercent` (20), `DualWieldAttackPercent` (125) and `DualWieldSpeedPercent` (80) on `StatRules`, `DualWieldHitIntervalTicks` (3) on `CombatRules`, all from `SimConfigAuthoring`, which refuses an attack and a speed percent whose product is below 1.
- The pair's attack, its speed and the main hand's share, counted from `HeldWeapons`.
- The pair's cooldown from the stronger weapon's in whole ticks (`CalculateCooldownTicks`), so `FinalStats.AttackSpeed` leaves the pair's percent out and it is applied once, there and in the swing's time.
- `Swing.IsDual`, fixed at the start; a share on `HitOrigin` that only the damage formula reads. `SimStateHasher` hashes what `Swing` gains.

- [ ] Tests, the numbers: attacks 20 and 20 give 30 and two blows of 15; 20 and 5 give 26.25 and blows of 21 and 5.25; the stronger one in the off hand gives the same sum; the magic attack takes its own stronger weapon; one weapon in either hand, or one with a shield, counts in full.
- [ ] Test, the promise: attack ÷ cooldown ticks of the pair is never below the stronger weapon's alone, for second weapons from very weak to equal, every attack speed from `MinSpeedPercent` to 250, weapons of different speeds, with flat and percent modifiers.
- [ ] Tests, the two blows: `DualWieldHitIntervalTicks` apart, shortened by attack speed; each rolls its spread, crit and effect chance; a target killed by the first takes no second, and neither does one that left; a skill, a shot and an enemy's attack are one blow as before.
- [ ] Tests: a weapon taken off between the blows changes the attack they count from, not their number; a move order, a stun and a push break off the second blow, an attack order waits for it, and so do autobattle's potions and skills; a save made between the blows loads without the second.
- [ ] `Swing.HitIndex` draws the second blow with the other hand.

### Task 5: the windows

**Reviewers:** architecture, design, ui. **Read:** design stats-and-damage.md, interface-character-windows.md, interface-village-windows.md (the tavern); guidelines presentation-rules, content, testing; architecture presentation-character-windows.md.

**Produces:** the six base stats in the stats window above the others, each with a tooltip that says what it gives; the attack speed on a weapon's card and in its tooltip; the tavern's class card with the six; a stat line for each, so that an item that gives one names it.

- [ ] Tests: the lines and their order; the shown value counts gear and effects; the window's height with every line; a weapon's card shows both attacks and the speed, a shield's none.
- [ ] The stats window shows a pair's attack speed with its percent in.
- [ ] Pictures of the stats window, a weapon's card and the tavern for Yura before the milestone's test runs.
- [ ] `stats-and-damage.md` loses its "Planned", characters-and-progression.md its "Built today"; combat.md, items-and-enhancement.md and skills.md name what changed.
