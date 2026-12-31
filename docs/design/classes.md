# Classes

The eight classes: what each holds and wears, what it can do, and the rules they share. **Planned** (Plan 07, `docs/plans/2026-12-24-07-classes.md`) unless a line says it is built. Yura answered the questions on 2026-12-24; the skill lists are the builder's proposals he agreed to. **[Yura, 2026-12-24]** Every number is a placeholder and lives in the content assets once built; no balancing yet. Stats, levels, hiring and the first version of the Cleric: [characters-and-progression.md](characters-and-progression.md); how skills work: [skills.md](skills.md).

## Shared rules

- **Size.** About eight skills a class for a start, two or three of them known from the hire, the rest learned. **[Yura, 2026-12-24]**
- **Each class has a peculiarity of its own**, so that playing another one feels different. **[Yura]** The mage's is below; the others get theirs as their milestones are detailed.
- A skill's shot, or an area cast at a target, comes whatever the target does meanwhile (built): [combat](combat.md#hit-timing).
- **What is bound to a weapon.** A class's skills used on enemies need a weapon of one of its types; with another weapon it only basic-attacks. The elemental mage's and the Cleric's need none. **[Yura, 2026-12-28]** Skills that are no blow, such as Battle cry, Second wind and the stances, are not bound to a kind of weapon for now. **[Yura, 2026-12-24]** Read for every class: buffs, heals, mana, resurrection and toggles need none, so a weapon only makes a heal stronger, through its magic attack. The taunt stays free as well (Yura, 2026-12-23). **[builder]** A skill that is about an item needs it: the two shield skills need a shield, Enchanted arrows a bow.
- **Damage and healing over time** count from the attack of the one who applied them. **[Yura, 2026-12-24]** See combat, Buffs and debuffs.
- **Two new animations** for characters: shooting a bow and casting a spell (see character graphics, Shooting and casting). **[Yura, 2026-12-24; built, Plan 07 M1]**
- **In the tavern** all eight classes are hired from the start, for one price; the warrior, the archer or the elemental mage can be the first character. The demo has six: the shaman and the Runekeeper come after it ([demo](demo.md)). **[Yura]**
- **New items**, only what the classes lack, all sold in the general store: a one-handed axe, a two-handed sword, a spear, a two-handed staff (built) and a plain heavy body armor. **[builder]** All of the starting rank, since the shaman and the Guardian start with theirs. No magic bow of the starting rank: the lowest one, the shipped `rune_bow`, is a rank higher. **[Yura, 2026-12-24]**
- **Keys.** **[builder]** Shipped class and skill keys never change. New class keys: `arcane_archer`, `shaman`, `runekeeper`, `guardian`.
- A character that already knows a skill its class no longer teaches keeps it. **[Yura, 2026-12-24]** (Arcane arrow of an archer, the taunt of a warrior.) **[builder; built]** It keeps it on its bar, sees it in the skills window after its class's skills and can still raise it. This holds for a learned skill only: a save leaves out the skills the class gives at the hire, so one that a class later drops from its hire skills is lost with the next load, unless the save is migrated. A skill its class now gives at the hire it knows after the load, but its bar stays as it was.

## The classes

"Built" marks a skill that ships today, in some form.

### Archer (`archer`)

Physical; a physical bow; light armor; a starter class. **Built** (Plan 07 M1), with all it knows and learns below; it was a first version in Plan 06.

- From the hire: Power shot and **Hobbling shot** (`hobbling_shot`: a weak shot that slows its target's walk, not its attacks), both looped on a new archer's bar.
- Learned, active: **Hunter's zeal** (`hunters_zeal`: its own attack speed for a while), **Serrated arrow** (`serrated_arrow`: a hit and bleeding), **Rain of arrows** (`rain_of_arrows`: everyone in a circle, also aimed at a place).
- Learned, passive: Eagle eye, Bursting shot and **Light step** (`light_step`: all three crit chances, in light armor).
- **[Yura, 2026-12-24]** for this split and the trial numbers of its skills. Not his but an agent's: mana costs, raises, prices and the effects' chances. **[builder]** Its shots need a physical bow, as Power shot does; Hunter's zeal needs none. The arrows of the rain fall from above: they need no clear line, and Eagle eye, which lengthens shots, does not lengthen it.

### Arcane archer (`arcane_archer`, the planned magic archer)

Hybrid; any bow, best a magic one; light armor; not a starter class. **Built** (Plan 07 M1), with all it knows and learns below.

- **It starts with the plain Short bow**; a magic bow comes later. **[Yura, 2026-12-24]** So its skills work with any bow, and a magic bow makes them stronger through its magic attack. Otherwise a new one could use no skill until it buys a magic bow. This replaces "with a magic bow only" for Arcane arrow.
- From the hire: Arcane arrow (the archer's until Plan 07; counts from both attacks) and **Frost arrow** (`frost_arrow`: both attacks, slows its target's walk and attacks), both looped on a new arcane archer's bar.
- Learned, active: **Enchanted arrows** (`enchanted_arrows`: a toggle for any bow; while it works a basic shot also carries a share of the magic attack; drains mana as the warrior's stances do), **Bursting arrow** (`bursting_arrow`: both attacks, bursts on everyone in a circle).
- Learned, passive: Eagle eye (shared with the archer), **Arcane string** (`arcane_string`: more magic attack with any bow in hand), **Clear mind** (`clear_mind`: more mana in light armor).
- **[Yura, 2026-12-24]** for this split and the trial numbers of its skills. Not his but an agent's: mana costs, raises, prices, the effects' chances, its base stats, Frost arrow's cooldown and the levels it learns Eagle eye, Arcane string and Clear mind at.
- Its arrows are magic skills: they use the magic crit and the cast speed. Enchanted arrows fly the plain arrow; the buff's icon and the numbers tell. Hobbling shot's slow and Frost arrow's are two effects, so on one target they add up, down to the floor every slow has (`MinSpeedPercent`). An archer that already learned Arcane arrow has the new one, with any bow.

### Elemental mage (`elemental_mage`)

Magic; any weapon; a robe; a starter class. **Built**, with all it knows and learns below.

- **It casts with any weapon, or none.** **[Yura, 2026-12-28]** It starts with a one-handed staff. Of one rank a staff is its best weapon, through its magic attack. **[builder]**
- **A glass cannon** **[Yura]**: much damage in a short time, badly protected. Its peculiarity is to be the only one in a group who deals damage, the others being supports. **[Yura]** So nothing of its own raises its defense. **[builder]**
- **It eats mana**, for its weakest spell too: to cast without a pause it needs a support that gives mana, or many mana potions. **[Yura]**
- From the hire: Fireball and Spark, nothing more. **[Yura]**
- Learned, active: **Ring of frost** (`ring_of_frost`), Force wave, **Ice spikes** (`ice_spikes`), **Meteor** (`meteor`).
- Learned, passive: **Robe mastery** (`robe_mastery`), **Ignite** (`ignite`), and one for each staff **[Yura]**: `two_handed_focus` and `one_handed_focus` (working names).

**Casting:**

- Its spells take 3 to 5 s to cast, so Fireball and Spark hit rarely but hard, for much mana **[Yura, 2026-12-29]**, and so do Ring of frost and Meteor. Force wave takes 0.3 s, since it is the way out when an enemy has come near. **[Yura]**
- While it casts, the spell is born in front of it and grows until it leaves. **[Yura]** Its size shows how much of the cast is left, so there is no cast bar. **[builder]**
- Without mana it stands at its distance and gathers mana ([combat](combat.md#auto-attack-on-autobattle)). **[Yura]**

**The skills:**

- **Spark** costs mana, or the mage would do too well without help. **[Yura]** It looks like blue lightning. **[Yura]**
- **Ring of frost** and **Ignite**: see [skills.md](skills.md), Weapon skills and Skill upgrades.
- **The two staffs** ([their numbers](stats-and-damage.md#attack-comes-from-the-weapon)): the passives add magic attack for the two-handed one and cast speed for the one-handed one, so the one-handed staff wins where the damage is enough anyway. **[Yura]**
- **Ice spikes**: the rules are in [skills.md](skills.md), Weapon skills. Learned with the Rare spellbook, the book the warrior's Whirlwind takes, so one book teaches skills of two classes.
- **Meteor**: it falls where the target is when the cast ends, or last was if it died; by hand it is aimed at a place. **[Yura]** The rest: [skills.md](skills.md), Weapon skills; how it looks: [interface-and-graphics.md](interface-and-graphics.md), Hit effects.
- Fire and frost work on bosses in full, landing by the debuff chance. **[Yura]**

### Shaman (`shaman`)

To settle with Yura before it is built: its Bloodlust and Stoneskin, and the Runekeeper's runes, do much of what the Cleric's two blessings do.

Magic; a two-handed staff; a robe; slow casts of 2 to 3 s.

- Active: **Spirit strike**, **Bloodlust** (attack and cast speed of the whole group, 10 s), **Stoneskin** (defense of the whole group, 10 s), **Curse of weakness** (enemies in a circle deal less damage), **Curse of frailty** (they have less defense), **Poison cloud** (an area).
- Passive: two.
- **Its buffs are its own**: they share no exclusive group with another class's, so they add up with the Runekeeper's. **[Yura, 2026-12-24]** (With the rule "at an equal level the longer one stays" a buff of 10 s would nearly always lose to one of 5 minutes.)

### Cleric (`healer`, called Healer until Plan 07 M3)

Magic; any weapon; a robe; not a starter class. Its first version (Heal, Resurrection, Holy bolt) is built; the rest comes with Plan 07 M3. **[Yura, 2027-01-01]** for the name and all that is marked so below; the key stays `healer`.

- **Its peculiarity:** its mana holds the whole group: it keeps it alive, strong and supplied with mana, and hardly hits. **[Yura]**
- **It uses its skills with any weapon, or none.** **[Yura, 2026-12-28]** It starts with a one-handed staff, which its own passive makes the best for healing.
- From the hire: Heal, Resurrection, Holy bolt.
- Learned, active: **Renewal** (`renewal`), **Group heal** (`group_heal`), **Mana transfer** (`mana_transfer`), **Blessing of war** (`war_blessing`), **Blessing of protection** (`guard_blessing`).
- Learned, passive: **Mending staff** (`mending_staff`), **Inner peace** (`inner_peace`), Robe mastery (shared with the mage).
- No skill that removes debuffs for now: only the rat king applies any. **[Yura, 2026-12-24]**

**Healing:**

- Its healing spells are cheap: about a third of what they cost before Plan 07 M3. **[Yura]** Resurrection is counted among them. **[builder]**
- Its casts are long enough to be felt, so that cast speed matters: Holy bolt and Renewal are the shortest, so that they hold up no heal, Resurrection is the longest. **[Yura]** A light grows in front of it while it casts, as the mage's spells do. **[Yura]**
- **Group heal** heals the Cleric and every member near it. On autobattle it waits until at least two of them are below their own heal thresholds; one wounded is Heal's. **[Yura]**
- **Renewal** heals one ally over time. On autobattle only one below its heal threshold who has none yet gets it. Of two on one unit the stronger stays, as of two bleedings. **[Yura]** It counts from the Cleric's magic attack when it lands and comes by the clock, as [damage over time](combat.md#damage-over-time) does. **[builder]**

**Mana transfer:**

- It gives an ally a fixed number of points, twice what it costs; both grow with the level. **[Yura]** The next cast waits, so it doesn't cover all a mage can spend. **[builder]**
- Never on itself or on another who knows it: two Clerics would have endless mana. **[builder, Yura didn't object]**
- On autobattle it goes to the ally with the lowest share of mana among those below their own mana threshold, and only while the Cleric's own mana is not below its own. **[builder, Yura didn't object]**

**The two blessings:**

- **Blessing of war** raises physical and magic attack, attack speed and cast speed; **Blessing of protection** physical and magic defense. **[Yura]**
- Each goes to the whole group and lasts minutes, so it takes little of the time and mana that healing needs. **[builder]**
- They belong to no exclusive group: they add up with Battle cry, a rage potion and each other. In one group with Battle cry, a higher cry would take the mage's magic attack away. **[builder]**

**The passives:**

- **Mending staff:** its heals are stronger with a one-handed staff in hand. **[Yura]** Only what a heal counts from magic attack grows, so no potion does. **[builder]**
- **Inner peace:** its mana comes back twice as fast. **[builder]**

### Runekeeper (`runekeeper`, the planned buffer)

Hybrid; a one-handed staff and a shield; light armor. It stands by the fighters and strikes between its buffs. **[Yura, 2026-12-24]**

- Active: **Rune strike**, **Rune of might** (both attacks), **Rune of warding** (defense), **Rune of haste**. Mana transfer, planned for it, is the Cleric's; what it gets instead is still to settle. **[builder]**
- Passive: two.
- A rune is a buff on one ally for 5 minutes, for 6 mana. Three runes on four characters cost 72 mana, what a Runekeeper with 120 mana regains in those 5 minutes.
- **[builder]** The three runes are of three different exclusive groups, so a character holds all of them; Rune of might's is Battle cry's (`attack`), so of the two the higher level stays, as decided in Plan 06 M3. A higher Battle cry ends the rune for good, so beside a warrior that loops its cry the Runekeeper casts it again and again: to settle with Yura before M3 of the plan.

### Warrior (`warrior`)

Physical; one- and two-handed swords and axes, two one-handed ones at once; light and heavy armor; a starter class. Its skills differ by its weapon. **[Yura, 2026-12-08, 2026-12-24]**

- Swords, one- and two-handed: Double strike (built), **Parry** (a passive).
- Axes, one- and two-handed: Cleave (built), **Rend** (bleeding).
- A two-handed sword or axe: Whirlwind becomes the main two-handed blow, about 400%, and is called **Crushing blow** (its key stays `whirlwind`).
- **[builder]** Today each of these three built skills works with any sword or axe. A warrior that knows one keeps it, and with another weapon it is dimmed and its tooltip names what it needs, as for any skill.
- Any of its weapons: Blade storm and Charge (built). No weapon needed: Battle cry, Second wind, the two stances. Passive: Toughness, Pack mule, Second spin, Dual wield (all built), **Counter**.
- Dual wield keeps its level and gold (`Level` and `GoldCost` on the warrior's `Learnable` list), without a book. **[Yura, 2026-12-24]** Two swords, two axes or one of each; **[builder]** the off hand still takes any one-handed weapon, as built, but the class's skills need a sword or an axe.
- **[Yura, 2026-12-24]** It starts with the Rusty sword besides the leather armor (built): without a weapon it could use none of its blows.
- It has Double strike from the hire, and learns Battle cry at the level the [training](new-game-and-tutorial.md#the-training) asks for in step 4. **[Yura]** A warrior of a save from before that keeps its Battle cry with the level it has.
- It no longer teaches the taunt: that is the Guardian's.

### Guardian (`guardian`, the planned tank)

Physical; a spear and a shield; heavy armor.

- Active: Taunt (built, known from the hire), **Spear thrust**, **Shield bash** (a stun), **Wide sweep**, **Shield wall** (a much higher block chance for a few seconds).
- Passive: Toughness (built, shared with the warrior), **Shield mastery**, **Steadfast** (the stat `Resistance` of Plan 06 M8, so it shortens control and debuffs alike), and from the hire the one that lets it hold a shield beside a spear.
- **Spear and shield:** a spear takes both hands for everyone else; the Guardian may hold a shield beside it. **[Yura, 2026-12-24]** See items, Equipment slots.
- A spear's blow reaches a little farther than a sword's. **[builder]** As a bow does, a spear gives its holder a basic attack of its own, whoever holds it; the range of the Guardian's spear skills is theirs.
- It blocks more often than others who hold a shield. **[Yura, 2026-12-24]** See combat, Planned: block, parry and counter.
