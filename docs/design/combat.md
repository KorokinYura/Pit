# Combat

What the marks mean: [README.md](README.md). Numbers live in the content assets and in the config (`SimConfigAuthoring`).

## Hits and damage

- **A hit's damage** has two parts: physical attack × the skill's `DamagePercent` minus defense, and magic attack × its `MagicDamagePercent` minus magic defense. **[Yura]** Each part stops at 0 by itself; the sum is at least `MinDamage` when either percent is above 0, and a skill with neither deals no damage.
- **Order:** the two parts are added up, then the damage spread, then the crit, last the attacker's `DamageDealt` (percent; again never below `MinDamage`). One number per hit.
- **Magic attack and magic defense [Yura]** are stats like the others, shown in the stats window beside "Physical attack" and "Physical defense". Armor gives defense, jewelry magic defense.
- Every basic attack is physical, a staff's and a bow's too **[Yura]**; only a bow's shot can carry a magic part (`ShotMagic`, see Bows).
- The rat king has a purely magic melee strike (`spark_strike`), so that magic defense matters in play. **[Yura]**
- Attack speed shortens the basic attack's cooldown; no speed changes a skill's own cooldown. **[Yura]**
- **Damage spread.** Every hit varies within ±`DamageSpreadPercent`, rolled after defense, never below `MinDamage`; damage over time and heals don't spread. **[Yura]** The simulation's seeded random rolls it, so a run stays reproducible.
- There is no miss chance yet. Planned: accuracy and dodge, for physical and magic skills too. **[Yura]**

## Critical hits

- Crit chance and crit power are separate for basic attacks, physical skills and magic skills: six stats, the same chance and power for all three on the shipped classes. **[Yura]** A character starts with its class's; equipment, passives and effects change them. **[Yura]**
- A crit multiplies the hit after defense and spread. Crit power is never below 100%, crit chance never above 100%. **[Yura]**
- A skill's `Kind` picks its crit stats and the speed that times it, never what its damage scales with: that is its two percents. **[Yura]**
- Enemies crit only if their content says so. Heals and damage over time never crit.

## Heals

- A heal gives a percent of the healed unit's max health, a flat amount, a percent of its user's magic attack, or a sum of them (`HealPercent`, `HealAmount`, `HealMagicPercent`), at least 1 and never above max health. **[Yura]**
- The part from magic attack makes a healer's level and wand count; potions and Second wind stay a share of max health. **[Yura]**
- Defense doesn't lower a heal; it has no crit and no spread.
- **Automatic heals follow the heal threshold of the unit to be healed**, not the healer's. **[Yura]** A looped mana potion follows its owner's mana threshold **[Yura]**, a skill that restores mana the threshold of the unit it restores.
- On autobattle a heal for one ally takes the most wounded one in range below its own threshold **[Yura]**; nobody walks to a wounded member out of range. Any other skill for one ally takes the first in the group's order that needs it.
- By hand the player picks the member, also one at full health; the character walks to one out of range. **[Yura]**

## Buffs and debuffs

- They come from skills or consumables and target the user, one selected target, or the group: its members within the skill's `Range` of the user. **[Yura]**
- **No skill or consumable puts a debuff on its user. [Yura]** Only a skill used on enemies may have one (checked by the bake). A drawback is a buff with a negative modifier, as in the stances. Planned: Ignite's burning ([classes.md](classes.md)) and a weapon's on-hit effect land on enemies, so each gets a field of its own instead of the skill's `Effect`.
- Characters and enemies both have debuffs, but of the enemies only the strong ones; this holds for control and damage over time too. **[Yura]**
- A debuff's chance is lowered by the target's debuff resist; buffs always land. **[Yura]** The formula: chance × `HalfChanceResist` / (`HalfChanceResist` + resist).
- **An effect the target already has is refreshed, not stacked**, and whoever refreshes it becomes its source. **[Yura]**
- A refresh, or a buff of the same exclusive group (see [skills.md](skills.md), Exclusive buffs), needs an equal or higher level. At an equal level the longer one stays: the new one lands only if it would last at least as long as the held one still has. **[Yura]** Damage over time and stuns have their own rules below.

### Damage over time

- **Damage over time from the attack [Yura].** Each hit is a percent of the source's physical or magic attack (`HitAttackPercent`, `HitMagicAttackPercent`), so it stays felt at high levels. Planned: healing over time counts the same way.
- The attack is taken once, when the effect lands (a shot's, when it left); the source's later death or change of gear changes nothing. A hit is at least 1.
- It ignores defense and `MinDamage` **[Yura]**, and never crits or spreads.
- **It hits on the shared tick clock**, at multiples of `HitIntervalTicks`, not counted from the application, so a refresh never holds the next hit back. The duration must be a multiple of the interval. **[Yura]**
- Poison hits every few seconds, not every second. **[Yura]**
- **The stronger one stays.** Of two bleedings on one unit the one with more damage per second stays; an equal or stronger one replaces the held one and starts its time anew, a weaker one does nothing, whoever applied them; poison doesn't add up either. **[Yura]** The same for poison on poison and later burning on burning; different effects don't meet, both hit.
- Skill level and time left don't count in that comparison. A bleeding whose source is dead or gone still keeps off a weaker one, and its kill is credited to nobody.
- Damage without a source is applied after all damage with one in the same moment, so a living attacker's blow takes the kill. **[Yura]**

## Enemies

- An enemy attacks the nearest living character within its aggro range that it can walk to or hit from where it stands. It uses its first ready skill on enemies that is in range, in the order of its content, then the basic attack.
- With everything on cooldown it waits in basic attack range; otherwise it walks up (an archer until its line opens, see Autobattle, Using a skill from this side). Without a target it walks back to its home, the center of the cell it spawned on.
- An enemy that was hit goes for its attacker (see Bows, Enemies answer). One that goes round something keeps its target longer (see Autobattle).

### Taunt

- A tank holds enemies with a taunt: every enemy around it attacks only the taunter for a few seconds. **[Yura]** Chosen over a threat table, which would change every enemy's AI.
- It deals no damage, and the taunted enemies deal much less damage while it lasts (the effect's `DamageDealt`). **[Yura]** The cut is on the final damage, not on the attack, which defense would turn into a far deeper one; poison and arrows already in the air are not cut.
- It lands by the debuff chance, on a boss too; the rat king has a base `DebuffResist`. **[Yura]**
- **Every taunt skill applies the same effect, `taunted`**: of two different ones on one enemy, the first would hold it against the later.
- Taunted enemies follow the taunter anywhere, also past their aggro range; one that can neither walk to it nor hit it picks its target as usual meanwhile. **[Yura]** The taunt ends when the taunter dies **[Yura]** or leaves the location, and doesn't come back with a Rejoin.
- A taunt is no hit: the enemy doesn't answer it once it ends.
- Autobattle uses a looped taunt as any attack skill, also when the character fights alone. **[Yura]**
- The first taunt is the warrior's: learned for gold, usable with any weapon, a shorter cooldown each level. **[Yura]** Its radius stays a little under the enemies' aggro ranges, so that it wakes nobody else. Planned: it becomes the tank's, and a warrior that knows it keeps it. **[Yura]**

### Planned: temperament

- **Aggressive** (today's behavior): attacks any character within its aggro range. **[Yura]** **Passive:** ignores characters until one attacks it, then fights back against that one. **[Yura]** A field of every enemy type; others may come later. **[Yura]**
- **Social**, a flag beside either: when a character attacks an enemy within its `AssistRange`, it joins the fight against that character, even if it is passive. **[Yura]**
- To attack means that a hit or a debuff attempt reaches the enemy, also a debuff that fails to land. A passive enemy calms down once its attacker is dead or out of its aggro range, but finishes a chase round something first.
- **Leash:** an enemy farther than `LeashRange` (per type) from its home drops its target and walks home; on the way it picks no target. **[Yura]** It doesn't heal on the way.
- The leash has to leave room for the way round water, or an archer on the far bank kills the enemy for free. Whether a taunt overrides it: ask Yura when it is planned.
- To reconcile when built: today's enemy also goes for whoever hit it from any distance; Enemies answer counts no debuff without damage; and a passive one would calm down while an archer shoots it from beyond its aggro range.
- Postponed: fleeing at low health. **[Yura]**

## Hit timing

- **Nothing is instant but consumables and toggles. [Yura]** An attack starts a swing, a skill a cast, and the damage lands at the impact, on the hit frame of the animation. **[Yura]** Attack speed shortens the time to impact of basic attacks and physical skills, cast speed that of magic skills (by `Kind`, also when the skill only heals or buffs). **[Yura]** Neither speed counts below `MinSpeedPercent`.
- The time to impact is content (`ImpactTicks`; 0 lands in the tick of the start). The cooldown starts and the mana is spent when the swing starts, and both stay spent when it is lost.
- **At the impact** the attacker must be alive and the target alive, in the same location and in range; otherwise the swing is wasted. A shot's clear line is not asked for again. A resurrection's target is a dead member, still in the same death.
- **A target the player named by hand** for a skill on one enemy or ally isn't lost by walking away: once the swing has begun, every hit lands on it however far it went, unless it died or left. **[Yura]** The range counts only at the start. **[Yura]** Basic attacks and autobattle's uses do ask for it again.
- **What breaks a swing:** a stun **[Yura]**, a push **[Yura]** and a move order. Being hit doesn't, nor does switching the control mode or a move order that is refused. An attack order given meanwhile waits for the swing's end.
- A unit in a swing stands still and starts nothing else, a potion included, until the last hit.
- A charge spends its cooldown and mana as it sets out; its swing starts on arrival, and it starts nothing on the way.
- The user's stats at the impact count, not at the start (for a shot see Bows, What counts when).
- Swings and charges are not saved: after a load the cooldown stays spent and the hits are lost.

### Several hits in one use

- A skill may land several hits (`HitCount`, plus upgrades). Mana and cooldown are spent once, each hit rolls its own damage, crit and effect chance, and the rest is lost when the target is dead or gone. **[Yura]** They come `HitIntervalTicks` apart, shortened by the same speed as the impact.
- Each hit is checked as an impact of its own, at the skill level of the start. One that reaches nobody ends the use, so a target that steps out of reach and back is safe from the rest (not one named by hand).
- An area around the user and a cone look anew for whoever is in them at each hit; an area around a target ends with its target.
- A shot sends one projectile per hit and none once its target is dead, gone or, unless named by hand, out of range; those in the air fly on.

## Area hits

- Three shapes: a circle around the user, a circle around the target and a cone in front of the user. **[Yura]** In the content: `Target` `EnemiesAround` (reach `Range`), an `AreaRadius` (from the target's center, the target always hit) and `Target` `EnemiesInCone`. The range to a target is asked of the target alone. A passive may widen an area or give one to a skill without it (Bursting shot).
- Every enemy hit has its own damage, crit, effect chance and number. **[Yura]** An area never hurts its own side. Every kill is the user's (a burst's as an arrow's, see Bows). `MaxTargets` caps the enemies of an area (0: all): the nearest stay, the target itself first.
- Walls and deep water don't stop an area, as they don't stop a blow. **[Yura]**
- **The cone** points where it did when the swing began, whatever its target does meanwhile, and hits whoever stands in it at the impact. **[Yura]** `ConeAngle` is the whole opening. An enemy is hit when its body touches the cone.
- Around the user and in a cone, a use with nobody in the area is refused and costs nothing, unless it is aimed at a place; whoever is there at the impact is hit.
- **A shot that bursts.** A shot with an area bursts at its target, or, with the target gone, where that one last was. **[Yura]** The burst is around where the target stands when the shot arrives, hurts only the shooter's enemies, and happens also with nobody there or after the shooter died.
- Autobattle uses an area skill on a single enemy too and doesn't wait for a crowd. The force wave goes on any enemy near, not only on the target. **[Yura]**
- **Aimed at a place.** By hand, a cone and a skill with an `AreaRadius` of its own (Cleave, Fireball) are aimed at a place; Blade storm goes at once. **[Yura]** Out of range or line the character walks up first **[Yura]**, but a cone points there from where the character stands.
- A use at a place needs nobody there and still costs its mana and cooldown; the place is fixed when the swing starts. An area that only an upgrade gives doesn't make a skill an aimed one. Autobattle and enemies always use a skill on a target.

## Control effects

How control and taunt look: [interface-and-graphics.md](interface-and-graphics.md), Signs over a head and Hit effects.

Planned: burning (Plan 07) **[Yura]**; a weapon's on-hit effect with a chance (a dagger that makes a target bleed), by its holder's basic attacks.

### Resistance

- **`Resistance` (percent) shortens any control and any debuff**, poison too: at 50% a stun of 4 s lasts 2 s and a push goes half as far, at 100% nothing lands. **[Yura]** Poison keeps its damage per hit and loses whole hits. Buffs are never shortened.
- Debuff resist is another stat: it lowers the chance that a poison or a taunt lands at all.
- **A boss is fully protected from stun and knockback** (`IsControlImmune`); a poison and a taunt land on it by their chance, so the tank and the poisons mean something there too. **[Yura]**
- No item or skill gives the stat yet; it is there for the gear of Plan 08.

### Stun

- A stunned unit (`IsStun` on the effect) does nothing: no walking, attack, skill or potion **[Yura]**, no picking up. It can be hit, healed and pushed, and damage doesn't wake it. Health and mana come back as usual.
- The swing or cast in progress is lost, with its mana and cooldown. **[Yura]**
- **It lands for sure**: no chance, and debuff resist does nothing to it. **[Yura]**
- A new stun starts the time anew, it doesn't add up **[Yura]**, and never shortens a longer one; levels don't count. There is no immunity after a stun: the resistance is the answer to chains. **[Yura]**
- **Orders:** the last move or attack order given meanwhile is carried out after the stun; a skill or potion by hand is refused ("Stunned.") and not remembered. **[Yura]** So is one that was waiting when the stun landed, and an aiming in progress.
- **Stances** go on working and draining mana and can't be switched on or off. **[Yura]** So a working one can't be taken off the bar, only moved.
- A stunned character can still change gear, hand items over, learn, raise and enhance (an open question, [README.md](README.md), section 6).
- Who stuns: the warrior's charge and the rat king's `tail_strike` (one target, a weaker blow, a long cooldown); common enemies don't. **[Yura]**

### Knockback

- The target is pushed quickly away from the attacker by the skill's `PushDistance`, the same on every level. A wall stops it and does no damage. **[Yura]** Deep water and fences aren't crossed either; at an angle it slides along.
- Only velocities push (`PushSpeed`), never positions. The way is from the attacker's center to the target's, a shot's along its flight, a burst's from its middle. A second push replaces the first.
- It breaks a swing, a cast **[Yura]** or a charge. Where the resistance leaves nothing of the push, nothing is broken. **[Yura]**
- A pushed unit starts nothing for that moment, but its orders stay and a skill by hand waits instead of being refused. It still picks up loot it passes.
- Only the mage's force wave pushes; neither the warrior nor the archer does. **[Yura]**

## Planned: block, parry and counter

- A shield blocks and a weapon parries, so that both mean more than their numbers. **[Yura]** After a block or a parry a character may counter. **[Yura]** The counter is a passive skill of the warrior. **[Yura]**
- **The shield's rule [Yura].** A shield's defense counts only on a hit the shield blocks, for everyone who holds one; the tank blocks more often.
- So a shield carries `BlockChance` (permille) and `BlockDefense` instead of `Defense` (the bake refuses `Defense` on it), and its enhancement raises the second. A blocked hit adds it to the defense of its physical part, before spread and crit; the hit's effect still lands. Only a held shield blocks. The shipped shield needs a higher number than its defense of today, or it would be worth a fraction.
- A parry cancels the hit and its effect; its `ParryChance` comes from the warrior's sword passive. Order: dodge, parry, block.
- Only basic attacks and physical skills can be blocked or parried, an arrow only blocked; magic skills and damage over time neither.
- A counter's chance is a field of the passive, not of gear: the basic attack becomes ready at once and, with the attacker in its range and no swing going on, starts as an ordinary swing, which can itself be blocked or parried. In either control mode.
- Enemies block and parry only if their content gives them the stats, and counter only with a counter skill. A stunned or pushed unit does none of it, a swinging one can.
- A parry shows only the word "Parry", a block "Block" beside its lowered number.

## Planned: life steal

- One stat, `LifeSteal`, for basic attacks and skills: it heals the attacker by a share of the damage it deals. **[Yura]** It is in permille of each hit's final damage. Damage over time heals nothing. It comes from equipment, passives and effects, and an enemy may have it.

## Autobattle

What a character does, the first that applies:

1. Uses a looped slot of its skill bar that is ready, usable and needed (below).
2. Walks to a dead member's body it can raise, while no enemy is near **[Yura]**, within its search distance and only while the skill or scroll can be used.
3. Picks up loot within its search distance while no living enemy is within `LootSafeRadius` (a pickup reaches `PickupRadius`). With a full inventory it picks up nothing new and keeps farming experience and gold. **[Yura]**
4. Attacks the reachable enemy its group's target mode picks (ties by id), else the one it goes round something after.
5. Idle, it keeps to its leader as the mode says.

When a looped slot is needed:

- An attack skill: on its target, in range and with a clear line for a shot, no nearer than `MinRange`, with a clear way for a charge. The force wave: on any enemy near ([skills.md](skills.md), Force wave).
- A buff: when a unit it reaches holds neither the effect nor one of its exclusive group at that level or higher. One that costs mana and gives nothing but a buff also needs a target or an enemy near.
- Heals and mana: see Heals.
- A raise: the first dead member in range in the group's order, the leader's place first, in the middle of a fight too, and never one that another member already raises. **[Yura]** Walking to a body reserves nothing.

### Search distance

- On autobattle a character looks only for enemies and items within its own `SearchRadius`, a setting of each character, so on a large map it doesn't run across the whole of it. **[Yura]** Manual orders ignore it.
- It starts at `DefaultSearchRadius` **[Yura]** and lies within `MinSearchRadius`…`MaxSearchRadius`. The spacing of the spawn zones holds for the default: with a raised one a group may be drawn into the next zone, by the player's choice. **[Yura]**
- It doesn't limit whom the basic attack reaches from where the character stands, nor the one it already goes round something after.
- **Nothing hits a character from outside its search distance. [Yura]** So no enemy skill, a bandit archer's shot or an area included, reaches farther than `MinSearchRadius` (checked by the bake), and no effect used on an enemy may raise `ShotRange`.
- A saved value below the minimum loads as the minimum, silently **[Yura]**; other wrong ones are clamped with a warning.

### Using a skill from this side

- **Whoever can reach its target from its own side of water, a fence or a grove does so and doesn't go round**, enemies too. **[Yura]**
- It counts when the way there is longer than the straight line by `DetourPercent`, or there is none. With no way at all only an order or a use by hand looks for a place; an enemy and autobattle leave such a target.
- The place is the nearest by the way walked: in range, with a clear line for a shot, nobody on it or on the way. Who finds no room goes round instead of waiting.
- For attack orders, skills by hand (a heal and a raise too), autobattle, its walk to a body to raise, and enemies whose basic attack is a shot. Not for a charge or a skill with a range below `MinStandRange`: these have to be beside their target.
- A place that still reaches the target is kept. A unit turns back from its way round only once, later only when the target has stood still for a while, so a target that shuttles along the bank can't keep it from ever arriving.
- The searches of one tick have limits (`StandCellsPerTick` for enemies and as much again for characters, `StandSearchCells` for one search); whoever has to wait goes on as before.
- A group can split over water: the archer stays, the warrior goes round. The leash to the leader counts to the enemy, not to the place.

### Going round something after a target

- **A character on autobattle and an enemy that go round something remember their target until they get there**, whatever stands between them. **[Yura]**
- The target is remembered from the first step of a way longer than the straight line by `DetourPercent`; the unit goes on after it only when the usual rules hold nobody.
- The unit walks on to where the target is now, for as long as the way was and `ChaseRoomPercent` more: it trails one that walks on for that long and no longer.
- The way really walked counts, not the time: a slow, a stun, a swing or a push costs nothing. A unit that others block pays `BlockedStepPercent` of a step, so one blocked for good still gives up.
- With a place chosen on this side, the way to that place counts, and one close by is no way round: an archer that sees its target only over water gives it up sooner, as on open ground.
- It ends when the walk is used up, the target dies, falls or leaves, the usual rules hold another one, or the unit stands in the reach it fights at. For a character also with manual control, a smaller search distance, another group mode, or the target dropped as unreachable.
- A remembered enemy counts as a picked one for skills and modes; loot and a body to raise still come first. The leader and a character in spread have no leash, so they stay where the chase took them.
- An enemy comes on past `RetaliationTicks` and past a taunt's end while it goes round something. Nothing of it is saved.

### Basic attack between skills

- Each character has a setting for whether it uses its basic attack on autobattle while its skills cool down. **[Yura]** Off, it waits at the shortest range of its looped attack skills and strikes nobody meanwhile, not even an enemy beside it.
- Only skills that nothing but the cooldown keeps from use count, never buffs, heals, a taunt, the force wave or skills with a `MinRange`; with none left it uses the basic attack, so it never waits for a skill that can't come.
- Under manual control the setting does nothing. A new character starts with its class's `HoldsBackBasicAttack`: on for the healer **[Yura]** and the elemental mage.

### The group's leader

- **The leader** is the first member in the group's order. **[Yura]** Only those alive in the location count: when it falls or leaves, the next one leads at once. A manual character leads only when it is first.
- A member that can't walk to its leader searches and stands on its own. **[Yura]**
- A member back with Rejoin first walks to its group; until it is there, the first living member not on its way back leads. **[Yura]** On its way it fights as a member in defend, whatever the mode.

### Unreachable target

- When the way to a target fails, the character drops it, picks another and doesn't try it again for `UnreachableRetryTicks`; it remembers up to `DroppedTarget.Capacity` of them, the oldest replaced. **[Yura]** The bodies it walks to are dropped the same way. Leaving the location forgets them.
- A dropped enemy within the character's own basic attack range is still fought. **[Yura]** For a shot it takes a clear line too. The enemy dropped is the one nearest the point the failed walk aimed at, within `RetargetDistance`, also when the walk was toward loot or the leader.
- With more unreachable ones than it can remember it stands until `RepathIntervalTicks` have passed, also with a reachable one behind them: one failed search per interval instead of one every tick. **[Yura]**

### Group target mode

Each group has a setting for how its characters on autobattle pick enemies. **[Yura]** In every mode an enemy that the character can attack from where it stands is a candidate. A new mode applies from the next decision and ends the members' chases.

- **Defend:** first the enemies already fighting the group. **[Yura]** The default, so a group doesn't wake passive enemies while aggressive ones are on it. The enemies attacking a member come first, nearest first, then the nearest other one.
- In defend a member skips enemies farther than its search distance + `RegroupDistance` from the leader. Idle, one farther than `RegroupDistance` walks back until it is within `RegroupStopDistance`; the leader stands.
- **Focus:** all attack one target. **[Yura]** It is the leader's: its manual attack target, or its pick by the defend rule. A member that can't reach it within its search distance and the leash, or has dropped it, picks as in defend. Idle as in defend.
- **Spread:** different characters attack different enemies. **[Yura]** Each member picks the nearest enemy that no earlier member picked this tick (the leader first), or the nearest one when all are taken. There is no leash, and idle it stands where it is.
- In spread an attack order of a manual member reserves its enemy as a pick does. **[Yura]** A move order or a hit on whoever is in reach doesn't.

## Planned: damage types and monster tiers

- Skills and basic attacks get a finer damage type: physical split by weapon (sword, spear, mace), and elements, poison and so on. **[Yura]** Bleeding, poison and burning deal their own type, so a resistance to fire weakens burning.
- Enemies get per-type vulnerabilities and resistances in grades (for example ±25%), never full immunity. **[Yura]**
- Tiers (×2, ×4 and so on) multiply an enemy's health and experience and raise gold and loot; experience not much above the health multiplier for now. **[Yura]** They appear in ordinary locations as elites; later maybe hard locations for well-geared characters. **[Yura]**
- A tier doesn't multiply damage; whether it raises it at all is an open question. **[Yura]**

## Bows and ranged attacks

- A bow replaces its holder's basic attack with a shot, whatever the class (`BasicAttack` on the item), and is two-handed. **[Yura]** A skill tied to other weapon types doesn't work with it, one tied to none does. **[Yura]** Planned: each class is bound to its weapon types ([classes.md](classes.md)). **[Yura]**
- All basic attacks of a unit share one cooldown, the one the last attack started, so swapping weapons never gives an extra blow. A swing already begun ends as the attack it was.
- **A shot against a blow.** A bow hits harder than a melee weapon and shoots less often; attack speed speeds it up. **[Yura]** Defense is taken from every hit, so a rare strong shot loses less to it. Both shipped bows shoot `bow_shot`.
- **Range.** The skill's `Range` plus the stat `ShotRange` (tenths of a tile), which passives raise **[Yura]** (Eagle eye); for everything that flies, never for melee.
- **A clear line.** A shot needs a straight line between the two centers that crosses nothing tall: no wall, tree or rock; what is low blocks feet, not the line. **[Yura]** Low is: deep water, fences, stumps, fallen logs. Units never block a shot. Otherwise the shooter walks until the line opens.
- The line is asked for only at the swing's start, so a target that steps behind a tree is still hit.
- A shot by hand goes to the enemy the player picks, walks to it when needed and never takes another one. **[Yura]** A manual character without orders shoots the nearest in range and doesn't walk for one.
- **The arrow [Yura].** It leaves at the impact and flies after its target at `ProjectileSpeed`, much faster than anyone walks, through every other unit: nobody walks out of its way. When the target dies or leaves, it vanishes, so several archers on one weak enemy waste arrows (a shot with an area bursts instead).
- Any active skill on an enemy but a toggle may have a `ProjectileSpeed`; keep it well above walking speed, nothing checks that. All arrows from bows share one speed, which Yura set **[Yura]**; the flying spells have their own. A target that fell and came back by Rejoin is not hit. Arrows aren't saved.
- **What counts when [Yura]:** the shooter's stats are fixed when the arrow leaves; the target's defense, the spread and the crit are taken at the hit. An arrow whose shooter is dead or gone still hurts, but its kill gives no experience or gold.
- An archer may shoot point-blank and doesn't run from an enemy that reaches it: the AI needs no kiting. **[Yura]**
- **Enemies answer [Yura, for now].** An enemy that was hit goes for its attacker from any distance and walks home when nobody hit it for `RetaliationTicks`.
- It does so only while no character it can reach is in its aggro range, so a warrior in front protects the archer behind. It answers the last one that hit it; damage over time counts while its source lives. Its neighbors don't join. An attacker that fell is forgotten, also after a Rejoin, or every enemy it had hit would meet it at the entry.
- There are physical bows (the archer's) and magic bows; the arcane archer uses either, and a magic one makes its skills stronger by its higher magic attack. **[Yura]** Only bows shoot: a staff's basic attack is melee, and its magic is in its holder's skills. **[Yura]**
- While Enchanted arrows works, the bow's own shots also carry a share of the magic attack **[Yura]** (`ShotMagic`, only for a basic attack that flies); that part meets magic defense, and the whole hit crits as a basic attack.
