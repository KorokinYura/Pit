# Stances, strikes and dual wield

How a character stands, walks and strikes with each kind of weapon, and what a second weapon does. **Planned** ([the plan](../plans/2026-12-26-character-redraw.md)); Yura agreed to the look and the motions on moving samples. **[Yura, 2026-12-26]** The rest of how units are drawn: [character-graphics.md](character-graphics.md).

## The figure

- Characters are drawn half-turned: the body and the face look a little to the side the unit faces, not straight at the viewer. **[Yura, 2026-12-26]**
- The weapon is in the leading hand, the one on the side the unit looks to; the shield or the second weapon is in the other, nearer to the viewer. Facing left is the mirror image. **[Yura, 2026-12-26]**
- **[builder]** Big head, short legs, about today's height. The brightest tones are held near those of the map tiles: units stay a little brighter than the map, so that a fight can be read.

## A set of motions for each kind of weapon **[Yura, 2026-12-26]**

- Each kind of weapon has its own stance out of a fight, walk and basic attack.
- **[builder]** It also has a fight stance: the character stands in it between its strikes and for a moment after the last one.

| Set | Held by | Out of a fight | Basic attack |
|---|---|---|---|
| One-handed | a one-handed sword, axe, staff or a wand, with or without a shield | the weapon lowered | one blow to the front |
| Dual wield | two one-handed weapons | both lowered | two blows in a row, one with each hand **[Yura]** |
| Two-handed | a two-handed sword or axe | upright in front of the body, in both hands **[Yura]** | a swing with both hands |
| Spear | a spear in both hands | its end on the ground | a thrust |
| Spear and shield | the Guardian | its end on the ground | a thrust past the shield |
| Bow | every bow | the bow lowered | a shot |
| Two-handed staff | a two-handed staff | its end on the ground | a swing with both hands |

- **[builder]** With empty hands a character moves as with a one-handed weapon.
- A strike goes to the side the unit looks to and does not cross the whole body. **[Yura, 2026-12-26]**

## Skills have motions of their own **[Yura, 2026-12-26]**

- A skill is not drawn as the basic attack.
- **A wide sweep** (Cleave) passes in front of the body, on the viewer's side, so the weapon is always seen. It starts at the shoulder with the arm bent, and the arm opens along the way. **[Yura, 2026-12-26]**
- **[builder]** Seen by Yura on the samples: Crushing blow is a two-handed blow from overhead, Shield bash drives the shield forward, Power shot is drawn longer and lower than a plain shot, and a spell raises the staff or the wand high before it is sent.
- **[builder]** Every other skill gets a motion when its class is drawn. Skills that look alike may share one.

## Dual wield

- With two weapons each weapon counts for 60% in the damage, so that a second weapon doesn't double it (`DualWieldWeaponPercent`, combat config). **[Yura, 2026-12-26]** **[builder]** This holds for the physical and the magic attack a weapon gives, its enhancement included, and for skills too. The stats window shows the attack that results.
- **[builder]** The two blows of the basic attack share one blow's damage: each takes half of the attack and half of the target's defense, and rolls its own crit. With the whole defense taken from each, two swords would hit weaker than one: a new warrior with one iron sword deals 13 to a bandit, with two 14, and only 9 if the defense counted twice.
