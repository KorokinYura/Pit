# Combat

## Hits and damage

- Every unit has a basic attack (from its class, or from its enemy definition) and may have skills. A hit deals attack × the skill's damage percent / 100 minus the target's defense, but never less than `MinDamage` (config). **[builder]**
- Attack speed shortens the basic attack's cooldown; other skills keep their own cooldown.
- A hit lands at its swing's impact (see hit timing below; a bow's arrow: see planned bows); there is no miss chance yet. (Planned later: accuracy and dodge, also for physical and magic skills. **[Yura, 2026-12-03]**)
- Rules math is whole numbers (HP, stats, chances in permille, percents).
- **Damage spread (Yura, 2026-12-07; rolled after defense, 2026-12-08).** Every hit's damage varies randomly by a whole percent within ±`DamageSpreadPercent` (config, `CombatRules`; 0 turns it off and draws no random number), so the same attack does not always deal the same damage. The hit is the attack's damage after defense; the spread result is rounded to the nearest whole number (halves up) and never below `MinDamage`. The simulation's seeded random rolls it, so a run stays reproducible. The spread is rolled first and a crit multiplies the spread hit (see critical hits); damage over time and heals don't spread. **[builder]**

## Critical hits **[Yura, 2026-12-03]**

- Crit chance and crit power exist separately for **basic attacks**, **physical skills** and **magic skills** (six stats). A skill is physical or magic by its `Kind` (`SkillKind`; it also picks the speed that times its hit, see hit timing).
- Every character starts with the crit stats of its class asset (the crit fields of its base stats; Yura set the same chance and power for all three on the shipped classes); equipment, passive skills and effects change them like any other stat.
- A crit multiplies the final hit (after defense and the damage spread) by the crit power. Crit power never goes below 100%, crit chance never above 100%.
- **[builder]** Enemies have no crit chance unless their content gives one. Heals and damage over time never crit. Magic skills use the attack stat until a magic attack stat is planned.
- **[builder]** A crit shows as a bigger damage number (`CritNumberScale` in `PresentationConfig`; see interface and graphics, damage and heal numbers).

## Heals **[Yura, 2026-12-03]**

- A heal restores a percent of max HP, a flat amount, or both added up (`HealPercent`, `HealAmount` on the skill). Health never goes above max HP.
- Healing used automatically follows the heal threshold of the unit to be healed: an ally below its own threshold, the healer itself below its own (see skills). **[Yura, 2026-12-06]**
- **[builder]** Every heal shows the HP it restored as a number (healing a character in green, **[Yura, 2026-12-07]**; see interface and graphics). A heal that restored nothing (at full health) shows none.

## Buffs and debuffs

- Buffs and debuffs come from skills or consumable items, and target the user only, a selected target, or the whole group. **[Yura]**
- Debuffs are applied by skills of both characters and enemies; only strong enemies have them. **[Yura]**
- A debuff has a chance to land, reduced by the target's debuff resist: chance × `HalfChanceResist` / (`HalfChanceResist` + resist), so at a resist of `HalfChanceResist` a debuff lands half as often. The same rule applies to characters' debuffs on enemies. Buffs always land. **[Yura]** (formula **[builder]**)
- An effect is data: stat modifiers, damage over time per second, duration. An effect the target already has is refreshed, not stacked; the character who refreshes an effect becomes its source. **[builder]** **[Yura, 2026-12-07]** Damage over time ignores defense and `MinDamage` and is dealt on every global second boundary of the tick clock (`TicksPerSecond`), not counted from when the effect was applied, so the number of hits an effect makes depends on the tick it was applied on. **[builder]** Damage without a source (see characters and progression, kill credit) is applied after all damage with a source in the same moment, so a living attacker's blow in that moment takes the kill. **[Yura, 2026-12-07]** Content: `Assets/_Pit/Content/Effects/`.
- **Planned (Yura, 2026-12-03), exclusive buffs:** see skills.

## Enemies

- An enemy attacks the nearest living character within its aggro range that it can walk to or hit from where it stands (a character behind walls is ignored unless a skill reaches it): it uses its first ready enemy-targeted skill in range (its skills, then the basic attack; skills aimed at itself or allies are never used); in range with everything on cooldown it waits in place; otherwise it walks up to basic attack range. Without a target it walks back to its spawn point. **[builder]**

### Planned: temperament **[Yura, 2026-12-05]**

- Every enemy type has a temperament in its content:
  - **Aggressive** (today's behavior): attacks any character within its aggro range.
  - **Passive:** ignores characters until one of them attacks it, then fights back against that character.
- **Social** is a separate flag that combines with either: when a character attacks an enemy within the social enemy's assist range (`AssistRange`, content), the social enemy joins the fight against that character, even if it is passive.
- **[builder]** A character "attacks" an enemy when its hit or its debuff attempt reaches the enemy (a debuff that fails to land still counts). A passive enemy that fought back calms down once its attacker is dead or out of its aggro range, and walks back to its spawn point.
- **Leash** **[Yura, 2026-12-05]**: an enemy that gets farther than `LeashRange` (content, per enemy type) from its spawn point drops its target and walks back to the point; while walking back it picks no new target. **[builder]** It does not heal on the way back.
- Postponed (Yura, 2026-12-05): fleeing at low health. Other temperaments may come later.

## Hit timing **[Yura, 2026-12-05]**

- An attack is not instant: it starts a swing (for a skill, a cast), and the damage lands at its impact. Attack speed shortens both the basic attack's cooldown and the time from the swing's start to its impact.
- Skills are not instant either: a physical skill's cast is shortened by attack speed, a magic skill's by **cast speed**. A skill's cooldown is not changed by either. **[Yura, 2026-12-05]**
- **[builder]** The time to impact is content data of each attack (the basic attack's and each skill's, `ImpactTicks` on the skill), in ticks, scaled by the matching speed (attack speed for the basic attack and physical skills, cast speed for magic skills; whole ticks) and never below one tick, unless it is 0 (see below). A skill is physical or magic by its kind, also when it only heals or buffs; since the kind picks the cast speed and not only the crit stats, the skill field is `Kind` (enum `SkillKind`, renamed from `DamageKind`), which also keeps it apart from the planned damage types. **[Yura, 2026-12-05]** Using a consumable stays instant. Cast speed is a stat like the others (class base, equipment, passives, effects) with the same `MinSpeedPercent` floor. The cooldown starts when the swing starts.
- **[builder]** `ImpactTicks` is capped by a code limit against overflow, `MaxImpactTicks` (`ContentBlobBuilder`); a skill above it is a content error. An `ImpactTicks` of 0 lands in the tick the swing starts. Using a consumable ignores its use skill's `ImpactTicks`. A passive skill has none.
- **[builder]** The damage, the heal and any effect the attack applies land only if at the impact the attacker is still alive and the target is alive, in the attacker's location, on the side the skill wants and within the attack's range (a group skill: the members alive in the attacker's location then, range ignored); otherwise the swing is wasted and its cooldown stays spent. Being hit does not interrupt a swing; a move order (manual control) cancels it, and its cooldown stays spent. **[builder]** Switching the control mode mid-swing does not cancel it, and neither does a move order that is rejected.
- **[builder]** A swinging unit stands still, and its AI starts nothing new (a potion included) until the swing has landed; a move it was walking keeps waiting and goes on after the impact (its view then drops the rest of the attack clip and walks, see interface and graphics, character graphics).
- **[builder]** Damage, crits and heals use the user's stats at the impact, not at the start (a bow's arrow: see planned bows).
- **[builder]** An attack order given mid-swing doesn't cancel the swing: the new target is attacked after it.
- **[builder]** `ImpactTicks` need not be below the cooldown: the next swing starts at the earliest in the tick after the impact.
- **[builder]** A swing is not saved: after a load its cooldown (saved) stays spent and the hit is lost.
- Every hit shows its damage as a number when it lands (see interface and graphics, damage and heal numbers; the colors are **[Yura, 2026-12-07]**). **[builder]** Damage over time shows its numbers too. The number is the hit's damage, even when it is more than the HP the target had left.
- The impact is the hit frame of the attack animation: the attack clip is timed so that its hit frame and the damage number appear together (see interface and graphics, character graphics).

## Planned: life steal **[Yura, 2026-12-05]**

- Life steal heals the attacker by a share of the damage it deals.
- It is one stat, `LifeSteal`, for basic attacks and skills alike **[Yura, 2026-12-05]**. **[builder]** It is in permille of the final damage of each hit (after defense and crit); damage over time heals nothing. Health never goes above max HP. Like any stat it comes from equipment, passive skills and effects (a vampiric buff, for example), and an enemy may have it from its content.

## Autobattle

- A character on autobattle, in order: uses looped skill-bar slots (skills and consumables) that are ready and needed — a looped attack skill on its target, a buff on itself, an ally or the group when the effect has ended there, a heal when the health of the unit to heal (its own, or an ally's for an ally or group heal) is below that unit's own heal threshold; picks up loot within its search distance while no enemy is near (no living enemy of the location within `LootSafeRadius`, config, counting enemies beyond the search distance too; a pickup reaches `PickupRadius` from the body's edge); otherwise attacks, with its basic attack, the reachable enemy within its search distance that its group's target mode picks (ties by id), and with none it is idle: it keeps to its group's leader as the mode says. It picks again every decision; it keeps no target. **[builder]**
- **Search distance (Yura, 2026-12-07).** On autobattle a character only looks for enemies within a limited distance of itself, instead of anywhere in its location, so on a large map it does not run across the whole map to the nearest enemy. Each character has its own search distance, an autobattle setting the player changes per character, for flexible autobattle inside a zone. **[Yura, 2026-12-08]** **[builder]** The distance (`SearchRadius` on the character) is an edge distance from its body (to an enemy's edge, or to an item), starts at `DefaultSearchRadius` for a new character and is set within `MinSearchRadius`…`MaxSearchRadius` (config, `DecisionRules`; a value outside is clamped). Manual orders ignore it. No enemy's basic attack or enemy-targeted skill reaches farther than `MinSearchRadius` (checked when content is baked), so nothing hits a character from outside its search distance. It is saved with the character. **[builder]** A save without it (or with 0, or not a number) loads the default; a saved value outside `MinSearchRadius`…`MaxSearchRadius` loads clamped into it, with a warning. Until the character window (Plan 05) it is set with a slider on the debug panel.
- **The group's leader (Yura, 2026-12-08).** The group's **leader** is its first member in the group's order (the group window, Plan 05, will let the player reorder members). **[Yura]** **[builder]** In a location the leader is the first member, in order, alive there; when it dies or leaves, the next one leads from the same tick (from the first decision after it fell). A manually controlled character follows its orders, and leads only when it is first. A member that can't walk to its leader (no path on the map) ignores it: it searches and stands on its own.
- A full inventory stops picking up new items, but the character keeps farming experience and gold. **[Yura]**
- **Group target mode (Yura, 2026-12-05).** Each group has a setting for how its characters on autobattle pick enemies: **focus** (all attack one target), **defend** (first the enemies already fighting the group, for example when many attack at once) and **spread** (different characters attack different enemies). **[builder]** Defend is the default, so a group does not wake passive enemies while aggressive ones are on it; the mode replaces the "nearest reachable enemy" step above. What an idle character does is part of the mode too. **[Yura, 2026-12-08]** **[builder]** In every mode a character looks only within its own search distance, an enemy within the character's own basic attack range is always a candidate (it fights back when hit in melee), a leader the character can't reach is ignored, and loot is not limited by the leader. The mode is saved with the group (a save without it loads defend); until the group window (Plan 05) it is switched on the debug panel.
- **Defend** (the default). **[Yura, 2026-12-08]** **[builder]** The enemies attacking a member of the group come first, nearest first, then the nearest other enemy; an enemy attacks a member when that member is its target in that moment (enemies pick before characters). A member other than the leader skips enemies farther than its search distance + `RegroupDistance` (config, `DecisionRules`) from the leader (edge distances), so the group fights around its leader. Idle, a member farther than `RegroupDistance` from the leader walks back to it and stops at `RegroupStopDistance` (config, at most `RegroupDistance`); one already walking when it becomes idle (after a kill or a pickup) also walks on until it is within `RegroupStopDistance`; otherwise it stands. The leader, idle, stands. The "LootSafeRadius" check above always counts the nearest living enemy, whatever the mode picks.
- **Focus.** **[Yura, 2026-12-08]** **[builder]** The group's target is its leader's: the leader's manual attack target while it is under manual control (manual control works only while the group is watched; otherwise the leader picks by the defend rule), else the enemy the leader picks by the defend rule. Every other member attacks it while it can reach it (a path to its cell, or within its basic attack range), within its own search distance and within its search distance + `RegroupDistance` of the leader (edge distances); otherwise, and while the leader has no target, the member picks as in defend. A member that can't walk to its leader acts as in defend on its own. Idle, as in defend. In each location the groups' leaders decide before the other characters (both in the order of their ids), so the members follow the leader's target of the same tick.
- **Spread.** **[Yura, 2026-12-08]** **[builder]** In decision order (the leader first, then the others in the order of their ids), each member picks the nearest reachable enemy within its own search distance that no earlier member of the group picked this tick; when every one is taken, the nearest one. It searches only from itself (no leader limit) and, idle, stands where it is (no regroup).
- **[builder]** A mode switch applies from the next decision (the tick the request is handled); nothing but the setting is kept between ticks.

## Planned: damage types and monster tiers **[Yura, 2026-12-02]**

- Today damage is only physical or magic. Skills and basic attacks get a finer **damage type**: physical damage is split by weapon (a sword, a spear and a hammer deal different physical types), plus elemental types, poison and so on.
- Enemies get per-type modifiers in grades: a vulnerability (for example +25% damage taken) or a resistance (for example −25%). No grade gives full immunity.
- Enemies come in **tiers** (×2, ×4 and so on) that multiply their HP and the experience they give, and also raise gold and loot. Experience is not raised much above the HP multiplier for now. Tiered enemies appear in ordinary locations for variety (elites); later, hard locations may be built for well-geared characters.
- A tier's damage is not multiplied (how much it rises, if at all, is in the open questions).

## Planned: bows and ranged attacks **[Yura, 2026-12-03]**

- A bow makes any character an archer: the weapon replaces the class's basic attack with a bow shot (an equipped weapon can override the basic attack). A bow is two-handed.
- A bow shot launches an arrow that flies to its target, and the damage is calculated when the arrow hits, not when it leaves. **[Yura, 2026-12-07]** **[builder]** The shot has its swing like any attack, and the arrow leaves at the impact (the checks of hit timing apply then); the crit is rolled and the user's stats are read when the arrow hits, an exception to "stats at the impact" above. The arrow's flight details are open questions (see README, section 6).
- An archer may shoot point-blank, so the AI needs no kiting: it only stays within the shot's range.
