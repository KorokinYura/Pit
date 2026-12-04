# Combat

## Hits and damage

- Every unit has a basic attack (from its class, or from its enemy definition) and may have skills. A hit deals attack × the skill's damage percent / 100 minus the target's defense, but never less than `MinDamage` (config). **[builder]**
- Attack speed shortens the basic attack's cooldown; other skills keep their own cooldown.
- Every hit lands instantly when the target is in range; there is no miss chance yet. (Planned later: accuracy and dodge, also for physical and magic skills. **[Yura, 2026-12-03]**)
- Rules math is whole numbers (HP, stats, chances in permille, percents).

## Critical hits **[Yura, 2026-12-03]**

- Crit chance and crit power exist separately for **basic attacks**, **physical skills** and **magic skills** (six stats). A skill is physical or magic by its `DamageKind`.
- Every character starts with the crit stats of its class asset (the crit fields of its base stats; Yura set the same chance and power for all three on the shipped classes); equipment, passive skills and effects change them like any other stat.
- A crit multiplies the final hit (after defense) by the crit power. Crit power never goes below 100%, crit chance never above 100%.
- **[builder]** Enemies have no crit chance unless their content gives one. Heals and damage over time never crit. Magic skills use the attack stat until a magic attack stat is planned.
- A crit shows as a bigger damage number (planned, with the presentation plan).

## Heals **[Yura, 2026-12-03]**

- A heal restores a percent of max HP, a flat amount, or both added up (`HealPercent`, `HealAmount` on the skill). Health never goes above max HP.
- Healing used automatically follows the character's heal threshold (see skills).

## Buffs and debuffs

- Buffs and debuffs come from skills or consumable items, and target the user only, a selected target, or the whole group. **[Yura]**
- Debuffs are applied by skills of both characters and enemies; only strong enemies have them. **[Yura]**
- A debuff has a chance to land, reduced by the target's debuff resist: chance × `HalfChanceResist` / (`HalfChanceResist` + resist), so at a resist of `HalfChanceResist` a debuff lands half as often. The same rule applies to characters' debuffs on enemies. Buffs always land. **[Yura]** (formula **[builder]**)
- An effect is data: stat modifiers, damage over time per second, duration. An effect the target already has is refreshed, not stacked. **[builder]** Content: `Assets/_Pit/Content/Effects/`.
- **Planned (Yura, 2026-12-03), exclusive buffs:** see skills.

## Enemies

- An enemy attacks the nearest living character within its aggro range that it can walk to or hit from where it stands (a character behind walls is ignored unless a skill reaches it): it uses its first ready skill in range (its skills, then the basic attack); in range with everything on cooldown it waits in place; otherwise it walks up to basic attack range. Without a target it walks back to its spawn point. **[builder]**

## Autobattle

- A character on autobattle, in order: uses looped skill-bar slots (skills and consumables) that are ready and needed — a looped attack skill on its target, a buff on itself, an ally or the group when the effect has ended there, a heal when health (its own, or an ally's for an ally heal) is below the heal threshold; picks up loot while no enemy is near; otherwise attacks the nearest reachable enemy of its location with its basic attack. **[builder]**
- A full inventory stops picking up new items, but the character keeps farming experience and gold. **[Yura]**

## Planned: damage types and monster tiers **[Yura, 2026-12-02]**

- Today damage is only physical or magic. Skills and basic attacks get a finer **damage type**: physical damage is split by weapon (a sword, a spear and a hammer deal different physical types), plus elemental types, poison and so on.
- Enemies get per-type modifiers in grades: a vulnerability (for example +25% damage taken) or a resistance (for example −25%). No grade gives full immunity.
- Enemies come in **tiers** (×2, ×4 and so on) that multiply their HP and the experience they give, and also raise gold and loot. Experience is not raised much above the HP multiplier for now. Tiered enemies appear in ordinary locations for variety (elites); later, hard locations may be built for well-geared characters.
- A tier's damage is not multiplied (how much it rises, if at all, is in the open questions).

## Planned: bows and ranged attacks **[Yura, 2026-12-03]**

- A bow makes any character an archer: the weapon replaces the class's basic attack with a bow shot (an equipped weapon can override the basic attack). A bow is two-handed.
- Shots hit instantly; there are no arrows for now.
- An archer may shoot point-blank, so the AI needs no kiting: it only stays within the shot's range.
