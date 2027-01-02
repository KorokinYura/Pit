# Stats and damage

Where a unit's stats come from and what a hit deals. Weapons, defense and base stats work about as in Lineage 2. **[Yura]**

What the marks mean: [README.md](README.md). Numbers live in the content assets and in the config (`SimConfigAuthoring`).

## The six base stats

- A character has Strength, Dexterity, Vitality, Intelligence, Wisdom and Willpower. The class sets them; they don't grow with the level, and the player gives out no points. Items, armor sets and passives change them. **[Yura]** Effects may too.
- Each multiplies other stats. **[Yura]** Every point above `NeutralBaseStat` adds that stat's percent, every point below takes it off (for each pair, config, in tenths of a percent). A bonus never takes more than 90%.

| Base stat | What it multiplies **[Yura]** |
|---|---|
| Strength | physical attack, crit power |
| Dexterity | move speed, attack speed, crit chance |
| Vitality | max health and health regeneration |
| Intelligence | magic attack, the crit power of magic skills |
| Wisdom | cast speed, the crit chance of magic skills |
| Willpower | max mana and mana regeneration |

- Strength's crit power and Dexterity's crit chance are those of basic attacks and physical skills. Heals grow with Intelligence, through the magic attack.
- A regeneration is a share of the maximum, so it grows with it and gets no second bonus.
- The bonus to move speed is small (`DexterityMoveSpeedPermille`), and it stays though a group stretches on a long walk. **[Yura]** The slower fall behind by the difference in speed; idle on autobattle, they come back to a leader that has stopped, except in spread ([combat](combat.md#group-target-mode)).
- Planned with accuracy and dodge: both from Dexterity.
- Enemies have no base stats: their assets hold the attack, the defense and the rest as they are in a fight.

## How a stat is counted

- **One formula for all:** (base + all flat) × the level's bonus × the base stat's bonus × what the hands make of it × (100 + all percent) / 100, rounded down once at the end. Neither the flat sum (`DamageDealt`'s and `HealDealt`'s apart) nor a percent factor goes below 0, so two debuffs never multiply into a gain. A factor that doesn't concern the stat is 1; the hands' is the weapon's speed and a pair's attack percent.
- **The level's bonus** is `LevelBonusPercent` for each level above 1, on both attacks, both defenses and the block defense. Health and mana grow by the class's growth per level instead. So the level gives little damage and the weapon most of it.
- Flat and percent modifiers come from the same places as before: gear with its enhancement, armor sets, passives, effects.
- **Fractions count.** Health, both attacks, both defenses, the block defense, damage and heals are kept to a hundredth of a point, so that a bonus of 1% isn't lost. **[Yura]** for health. The assets hold whole points. The screen shows whole numbers: a hit and a stat rounded to the nearest, health rounded up, so nothing alive shows 0.

## Attack comes from the weapon

- The base of both attacks is the weapon in the hands: its flat `Attack` and `MagicAttack`, enhancement included. **[Yura]** So a better weapon is better by the same share at every level.
- Every weapon has both; a staff has much magic attack and little physical, a sword the other way round. Of two bows of one step the magic one has more magic attack. A two-handed staff has only a tenth more magic attack than a one-handed one of its step **[Yura]**, and a slower blow **[builder]**.
- With no weapon the base is the class's bare hands (`Attack` and `MagicAttack` of its `BaseStats`), much weaker than any weapon.
- Each weapon has an attack speed (`AttackSpeed` on the item, percent). Attack speed shortens the basic attack's cooldown; no speed changes a skill's own cooldown. **[Yura]** How it times a swing: [combat](combat.md#hit-timing).
- A two-handed weapon and a pair have a higher attack and a lower speed, a bow a higher attack still and the lowest speed. **[Yura]**
- A skill counts from the whole attack, so one struck with a slow weapon hits harder and is ready again as soon as any other. The percents of the skills bound to such a weapon are set with that in mind.

## Dual wield

- A second weapon never lowers the damage a second, however weak it is. **[Yura]** So two weapons deal what the stronger one does plus a share of the weaker. This holds while all one-handed weapons have one attack speed.
- **The attack of a pair** = (the stronger weapon + `DualWieldWeakerPercent` of the weaker one + the other flat attack) × `DualWieldAttackPercent`; **its speed** = the stronger weapon's × `DualWieldSpeedPercent`. The last two together never make less than 1 (checked by the bake). The basic attack's cooldown is the stronger weapon's in whole ticks, lengthened by the speed percent and rounded down, so rounding takes nothing from the pair either.
- The stronger weapon is the one with the higher physical attack × speed, enhancement included (at a tie the main hand's); the magic attack takes the higher of the two as its stronger one. A weapon alone in either hand counts in full.
- The basic attack is two blows, one with each hand **[Yura]**: two hits of one use ([combat](combat.md#several-hits-in-one-use)), `DualWieldHitIntervalTicks` apart. They share the pair's attack as the two weapons' attacks stand to each other. Each rolls its own spread, crit and effect chance; the second is lost when the first one kills.
- Each hand's part is fixed when the swing starts; a weapon changed between the blows changes only the attack they count from.
- A blow's effect counts the whole attack, not its hand's part.
- The pair's speed percent slows the basic attack only, not a physical skill's time to impact.
- A skill is one blow with both weapons: it counts from the pair's whole attack.

## What a hit deals

- **Damage = attack × the skill's percent × `DefenseUnit` / defense.** Twice the defense is half the damage; nothing is ever subtracted. **[Yura]** At a defense of `DefenseUnit` a hit deals its attack.
- A hit has two such parts, the physical attack with `DamagePercent` against defense and the magic attack with `MagicDamagePercent` against magic defense. **[Yura]** Magic has the same formula, without the square root of Lineage 2: magic attack has to be worth as much as physical.
- A skill's strength is a percent of the attack, not a number of its own as in Lineage 2, so a skill grows with the weapon.
- Magic attack and magic defense are stats like the others, shown in the stats window. **[Yura]**
- The sum is at least `MinDamage` when either percent is above 0, and a skill with neither deals no damage.
- **Order:** a [parry](block-and-parry.md#parry-and-counter) is rolled first and ends the hit, then a [block](block-and-parry.md) is rolled and adds the shield's `BlockDefense` to the defense of the physical part, then the two parts are added up, then the damage spread, then the crit, last the attacker's `DamageDealt` (percent; again never below `MinDamage`). One number per hit.
- **Defense** is the class's body plus the armor (a shield's: [block](block-and-parry.md)); magic defense the class's body plus the jewelry. **[Yura]** for armor and jewelry. Both are at least 1, and every class and enemy has some of both.
- Because defense divides, a buff or a debuff of it is a percent.
