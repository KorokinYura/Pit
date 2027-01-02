# Block, parry and counter

A shield blocks and a pair of swords parries, so that both mean more than their numbers. **[Yura]** What the marks mean: [README.md](README.md). Block, parry and counter are built but for what is marked planned ([the plan](../plans/2027-01-02-07-warrior.md)).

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

## Parry and counter

- **Parry** (`parry`) is a passive skill of the warrior (planned: no class teaches it yet) that works only with a sword in each hand. **[Yura]** So it never stands beside a block, and neither a shield nor a two-handed sword parries.
- **A parry cancels the whole hit:** its damage, its effect, its stun and its push. **[builder]** Planned: the word "Parry" stands in the number's place. **[Yura]** for the word.
- **What can be parried:** what a shield blocks (above), arrows apart: basic attacks and physical skills that strike from near, each hit for itself. Planned dodge is rolled before it. **[builder]**
- A stunned or pushed unit doesn't parry, a swinging or walking one can. **[builder]**
- A parried hit is still an attack: the group panel shows the warrior as attacked. **[builder]**
- **The counter is a part of Parry**, not a skill of its own: after a parry the warrior may strike back with its basic attack. **[Yura]** After a shield's block nobody strikes back. **[builder]**
- **How it strikes back:** a moment after the parry (`CounterDelayTicks`, config), so that the parry is seen, its basic attack is ready again. If the attacker is then in its reach and it stands free, it strikes that attacker, an ordinary basic attack with both swords. **[builder]**
- **It doesn't strike back** while it swings, walks, is stunned or pushed, when it is about to use something else, or when the player has ordered it to attack another enemy: an order is never cut off. Its basic attack is ready all the same. It does strike back in both control modes, also with its auto-attack off. **[builder]**
- Only one counter waits at a time: a parry meanwhile gives none. It is lost when the warrior falls, even if raised since, leaves its location or no longer holds the pair. **[builder]**
- Both chances are fields of the passive (`ParryChancePermille`, `CounterChancePermille`). The counter's is **[Yura]**, the parry's **[builder]**. No item, set or effect raises them for now, and no enemy parries. **[builder]**
- **Planned: it is seen** as the word, sparks where the swords cross and a motion of its own for the two swords ([weapon-motions.md](weapon-motions.md)). **[Yura]** It plays as a block's does: only on one that stands still. No blood, no flash. **[builder]**
- Planned with the sounds: a sound of its own. **[builder]**
