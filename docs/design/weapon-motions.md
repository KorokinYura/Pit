# Stances and strikes

How a character stands, walks and strikes with each kind of weapon. The figure and every set are built: stances, walks, basic attacks, the skills' motions and the block. Yura approved the look and the motions on moving samples; what is marked **[Yura]** here he said on 2026-12-26. The rest of how units are drawn: [character-graphics.md](character-graphics.md).

## The figure

- Characters are redrawn so that they look less flat, and half-turned: the body and the face look a little to the side the unit faces, not straight at the viewer. **[Yura]**
- The weapon is in the leading hand, the one on the side the unit looks to; facing left is the mirror image. **[Yura]**
- The leading hand is the far one, so the shield or the second weapon is nearer to the viewer.
- Big head, short legs, about today's height. The brightest tones are held near those of the map tiles; units stay a little brighter than the map, so that a fight can be read.

## Motions by weapon

- Each kind of weapon has its own stance out of a fight, walk and basic attack. **[Yura]**
- A two-handed weapon is held in both hands. Out of a fight the two-handed sword is held in front of the body. **[Yura]**
- Dual wield makes two blows in a row, one with each hand. **[Yura]**
- A strike goes to the side the unit looks to and does not cross the whole body. **[Yura]**
- There is also a fight stance: a standing unit whose look has one is in it for `ReadySeconds` (`PresentationConfig`) after the impact of its last swing (a blow, a shot, a spell, a heal or a shout), or after that swing was cancelled. A walk interrupts it and doesn't start the time anew; a potion, a scroll or a toggle neither starts nor ends it.
- A character that just appeared or got up stands as out of a fight.

| Set | Held by | Out of a fight | Basic attack |
|---|---|---|---|
| One-handed | a one-handed sword, axe or staff, with or without a shield | the weapon lowered | one blow to the front |
| Dual wield | two one-handed weapons (planned: swords only) | both lowered | two blows |
| Two-handed | a two-handed sword or axe | upright in front of the body | a swing |
| Spear | a spear in both hands | its end on the ground | a thrust |
| Spear and shield | the Guardian | its end on the ground | a thrust past the shield |
| Bow | every bow | the bow lowered | a shot |
| Two-handed staff | a two-handed staff | its end on the ground | a swing |

With empty hands, or one weapon in the off hand alone, a character moves as with a one-handed weapon.

## Skills have motions of their own

- A skill's strike is not the basic attack's. **[Yura]**
- **A wide sweep** (Cleave) passes in front of the body, on the viewer's side, so the weapon is always seen. It starts at the shoulder with the arm bent, and the arm opens along the way. **[Yura]**
- **Double strike** with a two-handed weapon is a blow down, the weapon drawn back to the body, then a blow straight forward. It is played as fast as the time between its two hits needs. **[Yura]** With two weapons it is a sweep of the main one, then a cut from below with the second; with one, a blow and a backhand.
- Blade storm turns with the weapon held out, and Power shot is drawn longer and lower than a plain shot.
- Skills that look alike share a motion. Whirlwind (planned: Crushing blow), Rend (planned) and the blow that ends a Charge come down from overhead; Battle cry, Taunt, Second wind, Hunter's zeal and Ice spikes are a shout, the weapon raised; every spell raises what the hand holds, or the empty hand, before it is sent, and a bow, which has no cast, shoots it; the other shots are the bow's plain one.
- An enemy's skill is played as the basic attack, and so is a skill without a motion until its class is drawn.
- Shield bash drives the shield forward; beside a one-handed weapon it looks like a plain blow. Spear thrust is a longer thrust than the basic one, with a step into it; Wide sweep swings the spear across the front. Shield wall is a shout.
- A block lifts the shield in front of the body and lets it sink again.
- **A parry (planned)** has a motion of its own with the two swords: they cross in front of the chest, catch the blow and fling it aside. **[Yura]**

The numbers of dual wield: [stats-and-damage.md](stats-and-damage.md#dual-wield).
