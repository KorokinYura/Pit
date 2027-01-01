# Block, parry and counter

A shield blocks and a weapon parries, so that both mean more than their numbers. **[Yura]** What the marks mean: [README.md](README.md). The block is built but for its sound ([Plan 07 M4](../plans/2027-01-01-07-m4-guardian.md)); parry and counter are planned, with the warrior after it.

## Block

- **Everyone who holds a shield blocks some of the physical hits on it, a tank more of them.** A blocked hit takes about half; magic isn't blocked. **[Yura]**
- **A shield's defense counts only on a hit it blocks. [Yura]** So a shield carries `BlockChance` (permille) and `BlockDefense`, never `Defense`, and its enhancement raises the second. No other item, effect, set or passive gives `BlockDefense`. The bake checks both. **[builder]**
- A blocked hit meets the holder's defense and the `BlockDefense` together, before spread and crit; its effect still lands. To halve a hit, a shield's `BlockDefense` has to be about as much as all of its holder's other defense. The level and every percent of `Defense` raise it too, so that a bonus to defense doesn't make the block weaker. **[builder]**
- **Only a held shield blocks:** a passive or a buff that raises the chance gives nothing without one. What they give is added in points. **[Yura]** for the Guardian's aura. The sum stops at `MaxBlockChance` (config). **[builder]**
- **What can be blocked:** basic attacks and physical skills, arrows too, and of a hit with two parts the physical one. Not a magic skill, though it has a physical part, as the arcane archer's arrows, and not damage over time. **[builder]**
- Each hit rolls for itself: every blow of a pair of weapons, every hit of a skill, everyone in an area. **[builder]**
- A stunned or pushed unit doesn't block, a swinging or walking one can. **[builder]**
- An enemy blocks only if its content says so; none does yet. **[builder]**
- **It is seen** as the word "Block", sparks on the shield and a short move of it. **[Yura]** The word stands beside the lowered number; the move plays only on a unit that stands still, so that it never cuts off a swing or a walk, and a step or a swing ends it. **[builder]** The rest: [interface-and-graphics.md](interface-and-graphics.md), Hit reactions, Hit effects and Damage and heal numbers.
- Planned with the sounds: a sound of its own. **[Yura]**

## Parry and counter (planned)

- After a block or a parry a character may counter. **[Yura]** The counter is a passive skill of the warrior. **[Yura]**
- A parry cancels the hit and its effect; its `ParryChance` comes from the warrior's sword passive. It meets the same hits as a block, arrows apart. Order: dodge, parry, block. **[builder]**
- A parried hit shows the word "Parry" instead of a number. **[builder]**
- A counter's chance is a field of the passive, not of gear: the basic attack becomes ready at once and, with the attacker in its range and no swing going on, starts as an ordinary swing, which can itself be blocked or parried. In either control mode. **[builder]**
- Enemies parry only if their content gives them the stat, and counter only with a counter skill. A stunned or pushed unit does neither, a swinging one can. **[builder]**
