# The demo

**Planned, but the outpost, its cellar, the fields with their quests, the old forest with the pack leader's den and the weapons and armor of rank 0.** The first version of Pit for others: Yura's friends play it. What is in it, its story, its locations and the siege. The rules it needs are in the system files this file links to; how it is built: [the demo plan](../plans/2026-12-26-08-demo.md).

## What it is

- About 5 to 8 hours of play. In English, with sound and a main menu. **[Yura]**
- Six classes: the warrior, the archer, the arcane archer, the elemental mage, the Cleric and the Guardian. The shaman and the Runekeeper come after the demo. **[Yura]** ([classes.md](classes.md))
- Eight decorated locations of different sizes, each with its own enemies, harder one after another and opened over time. **[Yura]**
- Gear of ranks 0 and 1 and the low end of rank 2, all with icons. **[Yura]**
- The game goes on after the end: every open location can still be farmed. **[Yura]**
- The build has no test tools. **[Yura]**
- Not in it: the world map, settlements with reputation, generated dungeons, weather, alchemy, backgrounds.

## The story

- The player's character is a free mercenary. A robber knight and his bandits have taken a castle not far from the first locations, and the troops of the local duke gather for a siege. **[Yura]** Its details, the people, the names and the quest chain: [demo-story.md](demo-story.md).
- The game starts in one of the duke's outposts. The village (the hub) is the duke's too. The tavern hires other mercenaries. **[Yura]**
- Every location is tied to the preparations: the main chain sends the player there for something the siege needs, and the quests' texts say what. **[Yura]**
- The story is told only in NPC lines and quest texts, without cutscenes. **[Yura]** The texts: [demo-texts.md](demo-texts.md).
- After the castle comes one more quest, which can't be completed ([the last quest](demo-story.md#the-last-quest)). **[Yura]**

## Locations

The list, the order and what ties each to the siege: **[Yura]**. The names, the enemies and the bosses are a first list.

| Location | Size | Enemies | Boss | What the siege needs there |
|---|---|---|---|---|
| Outpost | medium | rats, vipers, foxes, big rats | none | the training |
| Rat cellar | tiny | big rats | the rat king, in the open | the camp's stores kept from the rats |
| Fields | large | young boars, boars, wild dogs | none | food |
| Old forest | medium | wolves, spiders, bears, weak bandits | the pack leader | timber for siege engines |
| Abandoned mine | medium | zombie miners, bats | the foreman | iron |
| Swamp | medium | drowned, toads | none | nothing: an optional location |
| Bandit road | large | bandits, archers, brutes | none | the castle cut off from help |
| Castle | medium | the garrison | the ringleader, Sir Konrad Rask | the siege itself |

- A location's size, its enemies' numbers and its zones are content. The fields get a new map, much smaller than the shipped `field`; the shipped one stays in the project for the speed tests and is not in the demo. **[Yura]**
- Its spots differ: in some the enemies stand close together, in others they are spread over a clearing, so that social ones come in crowds or one by one. **[Yura]**
- Weak enemies that are neither aggressive nor social stand at the fields' entry, since a new companion starts at level 1. **[Yura]** Boars are passive and alone, and charge at whoever hits them; wild dogs are weak, aggressive and social, in packs. **[Yura]**
- The best things of rank 0 come from weak bandits in the old forest. **[Yura]**
- The active character limit stays as a new game has it until near the end, where one more place opens. **[Yura]**
- The rat cellar is made from the shipped `cellar`. **[Yura]** It is reached by a passage from the outpost.
- The main chain opens the locations; the swamp opens by a passage found in the old forest. **[Yura]** ([Opening locations](world-and-locations.md#opening-locations))
- The campfires in the looters' camps and in the duke's camp burn. **[Yura]**
- Early enemies are mostly passive and not social, later ones aggressive and social. **[Yura]** ([Temperament](combat.md#temperament))

### The fields

- The boars are spread over the wheat, and a dog pack lives at each empty farm. `fields` holds the zones, `ShippedFieldsTests` their distances: beasts of different kinds stand farther apart than a group reaches by itself, and none reaches the entry or Marta.
- From young boar to wild dog to boar, health, `Attack`, experience and what a kill is worth rise.
- A boar's charge (`boar_charge`) is a warrior's ([skills.md](skills.md), Charge) but for its numbers and without a stun, used from farther than its gore reaches.

### The old forest

- Old dark oaks, moss, ferns and clearings with stumps, in dim light.
- `old_forest` holds the zones, `ShippedForestTests` their distances, kept as in the fields; the first pack of wolves stands where a group on autobattle finds it from the entry. Hask stands on the woodcutters' clearing, and the way into the den lies among the rocks.
- **Wolves [Yura]** are passive and social, and stronger than boars.
- **Spiders [Yura]** are aggressive and alone, with the viper's poison.
- **Bears [Yura]** are rare and passive, the strongest there, with a swipe at everyone in front. **[builder]** Their rare part drops more often than the other animals', since only three of them live there.
- **Looters** are its weak bandits, Rask's men who robbed the castle: aggressive, social, one kind, without archers. **[Yura]** They drop Greywatch steel rarely (1 in 500), and each of Hask's two side quests gives one sure steel. **[Yura]** Their `AssistRange` is 5. **[Yura]** They drop iron ore often and have three looks, as the bandit has.

### The abandoned mine (planned)

- One map: at the entry an empty settlement, safe, with Wen's weigh house; behind it a rock with the way in, then galleries and halls. The dead stay inside. **[Yura]**
- **Zombie miners [Yura]** are slow and tough, aggressive and social. They drop ore, coal and the tags with their numbers, a trophy.
- **Bats [Yura]** are fast and weak, aggressive and alone.
- The dead carry no gold. **[Yura]**

### The swamp (planned)

- The passage to it lies at the old forest's right edge, past the far spiders, and opens for whoever walks there. Hask hints at it. **[Yura]**
- **The drowned [Yura]** are aggressive and social, and their blow slows.
- **Toads [Yura]** are passive and alone. They spit poison from afar, and the spit's damage is magic.
- **Only there [Yura]:** the black moss that grows on the drowned. A ring and a necklace are made of it, about one and a half times as good as the shop's and of use to every class; Sedge's quests give their recipes. So the swamp is worth the way, but nobody has to go.

## Bosses

- A location doesn't need a boss: one is rather an exception. **[Yura]** The demo has four, of which the pack leader and the foreman have lairs, small locations of their own ([boss locations](boss-locations.md)).
- A boss has at least 100 times the health of its location's ordinary enemies: it is a fight for a group. **[Yura]** The old forest's rare bear is not counted among them.
- The rat king is the exception, since one new character has to beat it: about 30 times a rat's health and a weak attack, for a character of level 5 with potions. Yura tests it himself. **[Yura]**
- **The pack leader [Yura]**: its den is a cave. Its bite is physical, so a shield blocks it. It leaps on the farthest character, up to 8 away, and makes it bleed: the one blow from outside a [search distance](combat.md#search-distance), since it lands beside its target. At 70% and at 35% of its health it howls, and four wolves come.
- `pack_leader` holds its numbers, `pack_leader_den` its den, where it sees nobody at the entry and a group on autobattle finds it from there (`ShippedDenTests`). The rules of its skills:
  - **The farthest:** with a target to fight, the enemy uses such a skill (`PicksFarthest`) on the farthest living character that it covers and that stands in its territory. Its ordinary target stays what it was. A taunted enemy uses it on its taunter or not at all.
  - Only such a charge may reach past `MinSearchRadius`, and no farther than `DefaultSearchRadius`.
  - **The howl:** when the enemy's health falls to one of the skill's `HealthTriggers` or below, it calls `SummonCount` others (`Summon`) before it does anything else, as soon as it isn't busy. Each trigger counts once, when the howl lands, so one broken off is made again and healing brings none back. A blow past two gives two howls, one after the other. An enemy that dies first calls nobody.
  - They come on random free cells `SummonMinDistance` to `SummonMaxDistance` from it, or on the nearest free ones when there are too few. They act as if its target had attacked them, within their own territory, passive ones too; without a living target they come calm. They give experience, loot and quest kills as any other and never come again. Only an enemy of a boss location may call, since the end of the run clears away whom it called.
- **The foreman (planned) [Yura]:** about 20000 health. His hammer's blow is physical, so a shield blocks it. He brings rocks down on his target and everyone near it, and the place is marked before they fall, so a group should not stand in a crowd. At 80, 60, 40 and 20% of his health he rings a bell, and three miners come. His key, the Shift bell, comes as the pack leader's does.
- Every boss drops a part of its own, which recipes for better gear take. The Rare spellbook is a rare drop of the pack leader, no longer of the rat king. **[Yura]** The pack leader always gives its part and two crystals, the spellbook in 1 of 10 kills. **[Yura]** Planned: the foreman gives his part and three crystals, miners and the drowned rarely one. **[Yura]**

## Items

- The kinds: every weapon type with the shield (the magic bow starts at rank 1, see [classes](classes.md#shared-rules)), the four pieces of armor, and the cloak ([items](items-and-enhancement.md#ranks-yura)).
- Steps inside a rank are not marked anywhere, only the stats differ: 4 steps for weapons and shields, 3 for armor and cloaks. **[Yura]** Rank 2 has one step in the demo.
- **The armor of rank 0 [Yura]:** on each step only the body armor and the helmet differ by armor type; gloves and boots are shared ([items](items-and-enhancement.md#item-model)), and cloaks have recipes of their own. **[builder]** A step has one cloak. **[Yura]** The second step is blue quilt for the robe, boar hide for light armor and copper scales for heavy (planned; bronze until then); the third is dark cloth, studded leather and plate, all with Greywatch steel. The prices: [economy](economy.md).
- **The weapons of rank 1 (planned) [Yura]**, by step: bronze for 65000 in the shop, then iron for 100000, black steel for 150000 and pale ore for 200000 by recipes. The first three rise by about a tenth each, the last is the strongest. Pale ore comes from the cave under the mine. Nothing is made of the pack leader's claw: Yura doesn't like such weapons.
  - Recipes of iron and black steel are sold in the shop, those of pale ore drop rarely from the foreman. **[Yura]** All take steel, smelted from the mine's iron and coal **[Yura]**, and black steel the foreman's part too. **[Yura]** Pale ore takes the part and the ore.
  - The pack leader's claw waits for the armor of rank 1.
- Every item has an icon of its own. On a character the steps of one rank share a drawing and differ in color and details. **[Yura]**
- Whole items drop rarely from ordinary enemies: 0.1% a kill for rank 0 and 0.01% for rank 1, for all items of the rank together. Resources and parts drop more often. **[Yura]** A boss's drops roll each on its own.
- A higher step of rank 0 drops only from stronger ordinary enemies; the loot tables (`Assets/_Pit/Content/LootTables/`) say which. The top step drops only from looters.
- Shipped items become steps of their type and rank and keep their keys.

## The siege

- The castle is the last location of the main chain. The player's groups go in through a breach while the duke's soldiers attack. **[Yura]**
- The soldiers really fight: they come in waves and hold the ordinary defenders. They deal little damage, so the player's groups decide the battle. **[Yura]**
- The soldiers never attack the ringleader, so his death always counts for the player.
- A soldier's kill gives no experience and no loot. **[Yura]**
- After the ringleader's death the game shows a closing message. The siege can be fought again for a key. **[Yura]**
- Soldiers are a third side in combat, allies: enemies and soldiers attack each other, the player gives them no orders, and no skill of the player's side harms them. Heals and buffs don't reach them either. The outpost's soldiers stay [NPCs](world-and-locations.md#the-outpost-its-people-and-its-dummy).
- The siege is a run by the rules of a boss location (a key, an instance, no Rejoin), so the waves start anew on every entry. Unlike in a lair, the ringleader stands among the garrison. The main chain gives the first key, a repeatable quest of the bandit road more of them.

## Sound

- Effects, ambience and music are ready-made, taken from free libraries whose license allows it, never generated. Yura hears examples before they go in. **[Yura]**
- Music doesn't tire: no sharp sounds, and between two pieces only the background is heard for one to three minutes; a location may have several pieces. The reference is Disco Elysium: long pieces that don't loop, without tension. **[Yura]**
- An ordinary fight doesn't change the music. Only bosses and the siege have battle music of their own. **[Yura]**
- Background sounds, such as crickets, are not constant: they come from time to time and take turns. The music supports the atmosphere they make. The wind is heard as strong as it blows at the moment. **[Yura]**
- Hits have sounds, skills have separate ones, and a character cries out when a strong hit wounds it, not more often than once in a few seconds. **[Yura]**
- A sound comes from its source: its direction is heard, and so is how far the camera is. **[Yura]** A source farther from the middle of the view is quieter. Only the place in view is heard, the village included.
- The [settings window](interface-settings-and-debug.md#the-settings-window-yura-2026-12-18) gets a category Sound, which names the piece of music playing now. **[Yura]** The piece's author stands beside its title; between two pieces the line says that nothing plays. The volumes are there too: all, effects, music.
- The file list with each sound's source and license is kept in the project.
