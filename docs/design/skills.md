# Skills

## Kinds

- **Active skills:** attacks, heals, buffs and debuffs, used by the player or by autobattle. **[Yura]**
- **Passive skills:** a few stats, a utility (for example more inventory slots), or an upgrade of one active skill (for example two hits instead of one, or area damage; planned, see below). **[Yura]**
- Content: `Assets/_Pit/Content/Skills/` (target, range, cooldown, damage percent and kind, effect and its chance (`EffectChancePermille`; a buff's is always 100%, and a content bake refuses a skill whose effect is not a debuff with less **[Yura, 2026-12-12]**), heal, passive modifiers, inventory bonus, `AllowsDualWield`, `Category`).
- **Dual wield (warrior, passive) [Yura, 2026-12-12]:** while it is known, a one-handed weapon fits the off hand (see items, Equipment slots). **[builder]** It is the skill field `AllowsDualWield` (a passive only; refused on an active skill when content is baked), in the Weapon category; its tooltip says "A one-handed weapon fits the off hand." The warrior learns it; its needs (level, gold, book) are placeholders on the class's `Learnable` list; Yura set them aside until there is more content **[Yura, 2026-12-19]** (see the README, Open questions).
- **Categories [Yura, 2026-12-12]:** each skill a character can know has a category, how the skills window groups it under a header: active skills Physical, Magic, Buffs, Debuffs or Toggles; passive ones Class, Weapon or Items (see interface-character-windows, Character windows). **[builder]** It is a presentation field of the skill asset (`Category`), like its name: no rule reads it. The basic attack, enemies' skills and consumables' use skills have none.

## Learning

- A character knows its class's starting skills from the hire. Other skills of the class are learned later (from the character's skills window): some are free (only a level requirement), some cost gold, some take a **skill book**. **[Yura]** The list per class: `Learnable` on the class asset. Skills are learned anywhere, also in a location; a book comes from the character's own inventory anywhere and from the stash only while the character is in the hub; a dead character learns nothing (see characters, Death). **[Yura, 2026-12-09]** **[builder]** The gold is the player's, so it is paid anywhere; with a book in both, the character's own is taken first; a book in a locked slot is taken too.
- Books are generic, not tied to one skill: one book (for example a Rare Spellbook) teaches any of several skills of one or more classes, and each learnable skill names the book it takes. **[Yura]**
- Books have a rarity, are bought in the shop for a lot of gold or dropped by bosses. **[Yura]**
- A new hire starts on autobattle with the class's starting skills (other than the basic attack) on its skill bar, already looped, in the class's order, as many as the bar has slots (`SkillBarSlotCount`, config). **[builder]**
- A learned active skill is not put on the skill bar by itself.

## The skill bar

- A known active skill is dragged onto the bar from the character's skills window (see interface-character-windows, Character windows); a passive one can't be. **[builder]**
- Skills are placed on the bar; right click on a slot **loops** it, so the character uses it on autobattle. **[Yura]**
- **Pages. [Yura, 2026-12-10]** The bar holds `SkillBarSlotCount` slots (config), shown in pages of `SlotsPerPage` (`UiConfig`) on the bottom bar (see interface-bars-and-panels, the bottom bar). A looped slot works on every page, also a hidden one; autobattle goes through the slots in slot order (page 1 first) and uses the first looped one worth using. **[builder]** Old saves stay valid: a loaded bar is resized to `SkillBarSlotCount` with the new slots empty.
- Consumables (potions, buff scrolls) go on the bar too and can be looped. **[builder]**
- The player uses a slot once by hand, for a character under manual control in the watched group; looped or not, and whether or not autobattle would find it worth using (a heal at full health too), if it is ready (see interface, Controls, for when it waits for a swing, its target and its refusals; not ready, it is not used: **[Yura, 2026-12-10]**). **[builder]** By a left click on a slot of the bottom bar, or the key `1` to `9` or `0` for the visible page's first to tenth slot (see interface-bars-and-panels, the bottom bar). **[Yura, 2026-12-10]** for the keys.
- A slot holding an item stays when the item runs out (its icon is dimmed) and is used again automatically as soon as the character's inventory has the item again. **[Yura]**
- Autobattle uses a looped buff (skill or consumable) when its effect has ended on the character, and a looped heal when health falls below the **heal threshold** (set per character; default `DefaultHealThresholdPercent`, config) **[Yura]** of the unit it would heal: a character heals an ally whose health is below that ally's own threshold, and itself when it is below its own **[Yura, 2026-12-06]**. A group buff is used when its effect has ended on the character or on a living member of the group within its range (`Range`, content, edge to edge; a member who came near, for example one who rejoined and walked back), a group heal when any of them is below its own threshold (see combat, Autobattle). **[builder]** **[Yura, 2026-12-12]** for the range. A group buff used by hand needs nobody near: it reaches its user, and its cooldown is spent. **[Yura, 2026-12-12]**
- Cooldowns (skills, and the use skills of consumables such as potions) are not reset by leaving a location: a character that dies, is recalled or is wiped out with its group still waits out every cooldown it started, measured in game time, when it comes back. **[Yura, 2026-12-06]** Cooldowns also survive save and load: a skill that was cooling down when the game was saved waits out the rest of its cooldown after a load. **[Yura, 2026-12-06]**

## Planned: mana and toggles **[Yura, 2026-12-03]**

- Every class has mana, and skills cost mana to use. Mana comes back by regeneration, potions and support skills; buffs and items can raise HP and mana regeneration (new stats).
- A **toggle** skill is switched on and stays on as a buff until it is switched off; it may cost mana per second. Toggles can be mutually exclusive: switching on the second switches off the first.
- A toggle switches itself off when mana runs out, drains nothing in the hub and switches off on death. Toggles are switched only by the player; the AI never toggles.
- **[Yura, 2026-12-20, Plan 06]** The basic attack costs no mana. Enemies have no mana: their skills only have cooldowns. HP and mana regenerate all the time, in combat too: a share of max HP and of max mana every few seconds (Yura's example: 1% every 5 s), raised by items and buffs. **[builder]** The share and the interval are config (`CombatRules`); regeneration stats from gear and effects add to it. The details (the mana potion, which skills cost what) are asked before the mana milestone.

## Planned: exclusive buffs **[Yura, 2026-12-03]**

- Buffs can belong to an exclusivity group. A new buff of the group replaces the old one only if its priority (its skill's level, see planned skill levels below; **[Yura, 2026-12-20, Plan 06]**) is equal or higher, whoever cast it. **[builder]** A consumable's buff (a potion, a scroll) takes the level set on its use skill's item. So a support character's stronger targeted attack buff replaces a warrior's own weaker self-buff of the same group, and a weaker buff is simply not applied (it does not wait for the stronger one to end).

## Planned: skill levels **[Yura, 2026-12-20, Plan 06]**

- Skills have levels, so they can be raised. **[Yura]** A skill's level is raised in the character's skills window, like learning: each level has its own needs, the character's level, gold and sometimes a skill book. **[Yura, chosen over skill points per level or raising by use]**
- **[builder, Yura agreed 2026-12-20]** A skill asset lists its levels (its maximum level is the length of the list); each level holds the values that change with it (damage percents, mana cost, cooldown, the effect's strength, the heal) and its needs. Learning a skill gives level 1. Passive skills have levels too. Enemies' skills have one level. A character's skill levels are saved with it; a save from before skill levels loads every known skill at level 1. The skill's level feeds the exclusive buffs' priority (above).

## Planned: new skills **[Yura, 2026-12-07]**

- **Ice spikes** (mage): a buff on the mage that makes several ice spikes appear above its head. Each spike flies at the nearest enemy, hits it, and appears above the head again a few seconds later, for as long as the buff lasts. **[Yura]** It is expensive to learn, not to use. **[Yura]** **[builder]** Learning it costs a lot of gold or a rare skill book. The buff has a duration like other buffs, and autobattle casts it again when it ends if its slot is looped. The number of spikes, a spike's damage percent, its search range and the time before it appears again are fields of the skill asset. A spike is a magic hit by the mage (its crit stats, its kill credit). Spikes need projectiles, which the game does not have yet, and the planned elemental mage (see characters, planned classes).
- **Charge** (warrior): the warrior rushes at an enemy. **[Yura]** It can be used only when the target is between a minimum and a maximum distance. **[Yura]** **[builder]** The maximum is the skill's existing `Range`; the minimum is a new skill field `MinRange` that other skills may use too; both are edge to edge, like every range. **[builder]** The warrior moves at a much higher speed (a field of the skill) straight at the target, and on arrival hits it with the skill's damage percent; an effect with a chance (for example a stun) can be added through the skill's existing effect fields. Like all movement it only sets velocities, so walls and bodies stop it. Autobattle uses it, when its slot is looped, on its target when the target is in that distance band.
- **Counter** (warrior, passive) **[Yura, 2026-12-08]**: after the warrior blocks or parries a hit, it may strike back (see combat, block, parry and counter). **[builder]** Its chance is a field of the skill (`CounterChancePermille`).

## Planned: weapon skills **[Yura, 2026-12-08]**

- Each weapon type (sword, axe, mace, spear, dagger, bow and so on) has its own set of skills, active and passive, so characters of one class play differently by their weapon: a warrior with an axe is not a warrior with a mace. **[Yura]** (Idea taken from Stoneshard's weapon skill trees.)
- **[builder]** The weapon type is a field of the weapon item. A weapon skill is usable only while the character holds a weapon of its type (in either hand, so a character with two different weapons may use both types' skills) (an active one is not used by autobattle otherwise, a passive one gives nothing otherwise). Weapon skills are learned like class skills (free with a level, for gold or from a skill book) and go on the skill bar like any skill. Who may learn which weapon's skills: **[Yura, 2026-12-20]** each class is bound to its own weapon types (see characters, planned classes), so a weapon's skills are skills of the classes bound to that weapon, on their `Learnable` lists; another class holding that weapon only basic-attacks with it. A skill may also be tied to an armor type (robe, light, heavy) and then works only while that armor is worn, the same way. **[Yura, 2026-12-20]** The armor counts by the body piece: a skill tied to heavy armor works while the worn armor is heavy (**[Yura, 2026-12-20, Plan 06]**; see items, planned weapon and armor types). The weapon type also picks the hit's physical damage type once damage types exist (see combat).

## Planned: skill upgrades

- Passives that change one active skill (extra hits, area damage) need multi-hit and area attacks first. **[builder]**

## Planned: skill damage from two attacks **[Yura, 2026-12-20]**

- Physical, magic and hybrid classes (see characters, planned classes) need a second attack stat. **[builder, Yura agreed 2026-12-20]** Magic attack is a new stat, and a damaging skill names a percent of physical attack and a percent of magic attack (either may be 0); a hybrid class's skills use both. Until it is built, magic skills use the attack stat (see combat, critical hits).
