# Stances, strikes and dual wield

How a character stands, walks and strikes with each kind of weapon, and what a second weapon does. The figure is built, and so are the stances out of a fight, walks and basic attacks of the one-handed, dual wield (one blow of its two), two-handed and bow sets; the rest is **planned** ([the plan](../plans/2026-12-26-character-redraw.md)). Yura approved the look and the motions on moving samples; what is marked **[Yura]** here he said on 2026-12-26. The rest of how units are drawn: [character-graphics.md](character-graphics.md).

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
- There is also a fight stance: the character stands in it between its strikes and for a moment after the last one.

| Set | Held by | Out of a fight | Basic attack |
|---|---|---|---|
| One-handed | a one-handed sword, axe, staff or a wand, with or without a shield | the weapon lowered | one blow to the front |
| Dual wield | two one-handed weapons | both lowered | two blows |
| Two-handed | a two-handed sword or axe | upright in front of the body | a swing |
| Spear | a spear in both hands | its end on the ground | a thrust |
| Spear and shield | the Guardian | its end on the ground | a thrust past the shield |
| Bow | every bow | the bow lowered | a shot |
| Two-handed staff | a two-handed staff | its end on the ground | a swing |

With empty hands, or one weapon in the off hand alone, a character moves as with a one-handed weapon.

## Skills have motions of their own

- A skill's strike is not the basic attack's. **[Yura]**
- **A wide sweep** (Cleave) passes in front of the body, on the viewer's side, so the weapon is always seen. It starts at the shoulder with the arm bent, and the arm opens along the way. **[Yura]**
- **Double strike** with a two-handed weapon is a blow down, the weapon drawn back to the body, then a blow straight forward. **[Yura]** It is played as fast as the time between its two hits needs.
- Crushing blow is a two-handed blow from overhead, Shield bash drives the shield forward, Power shot is drawn longer and lower than a plain shot, and a spell raises the staff or the wand high before it is sent.
- Every other skill gets a motion when its class is drawn. Skills that look alike may share one.

## Dual wield

- With two weapons each weapon's part in the damage is multiplied by 0.6 (`DualWieldWeaponPercent`, the combat config), so that a second weapon doesn't double it. **[Yura]**
- This holds for the physical and the magic attack a weapon gives, its enhancement included, and for skills too. A weapon alone in either hand counts in full. The two weapons' parts are added up and then rounded down once; the stats window shows the attack that results.
- The two blows of the basic attack are two hits of one use (combat, Several hits in one use): each rolls its own spread, crit and effect chance, and the second is lost when the first one kills.
- Together they deal one blow's damage: each takes half of the attack and half of the target's defense, the first one the odd point of both. With the whole defense taken from each, two swords would hit weaker than one.
