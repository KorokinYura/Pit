# The demo's story

**Planned, but the outpost's soldiers, the training, Marta with the quests of the fields, and those of the old forest, Hask's and Odo's (`the_pack_leader` opens nothing until the mine is built).** The story, the people and the quests of the [demo](demo.md). The English texts: [demo-texts.md](demo-texts.md).

## What happened

- A foreign army invaded the kingdom. The count of Greywatch gave most of his soldiers and knights to the king and stayed in his castle with the garrison. **[Yura]**
- A robber knight took the castle, as such knights did in unstable times. The garrison was killed, the count is a prisoner, and a ransom is demanded for him. **[Yura]** So the knight's motive is money: the ransom, and the toll on the road below the castle.
- The duke, the count's lord, prepares a siege. He means to manage with his own men; mercenaries get the work he has no men for, and at the end they help in the assault. **[Yura]**
- The player's characters are such mercenaries.

## The tone

- Dry and grim, as in Stoneshard, with a rare dark joke from the soldiers. **[Yura]**
- People speak in short, plain sentences about their work. Nobody explains the world to the player, and nobody calls a mercenary a hero.
- The duke is a powerful figure behind the scenes: he is spoken of and his orders are carried out, but he is never met. He is neutral, and no text makes a villain of him. **[Yura]**

## The people

| Name | Who | Where |
|---|---|---|
| Duke Aldric | the lord who prepares the siege | never met |
| Count Vane | the count of Greywatch, held for ransom | in the castle, only spoken of |
| Sir Konrad Rask, "the Shrike" | the robber knight, the ringleader; named after a bird that hangs its prey on thorns | the castle |
| Sergeant Bruna | trains new mercenaries, tired, short of men | the outpost, then the siege lines |
| Odo | the duke's quartermaster, counts every plank and sack | signs the orders on the quest board |
| Marta | a farmer | the fields |
| Hask | the head woodcutter | the old forest |
| Wen | the mine's clerk, its only survivor | the mine |
| Sedge | a herbalist | the swamp |
| Finn | the duke's scout | the bandit road |

### The sides' colors

- Rask's bandits wear gray, burgundy and red. The bandit and the bandit archer already drawn stay as they are. **[Yura]**
- The duke's soldiers wear bright armor and blue cloth: mail under a long blue surcoat, a pointed helmet with a bar over the nose, or a great helm for a knight. **[Yura]** Their shields are blue with a white chevron, the duke's arms.

## Who gives which quest

- **Main quests** are Odo's orders. **[Yura]** An order is taken and claimed like any quest of the board. The training's quests in the outpost are Bruna's; its last two, in the village, are Odo's.
- Side quests, repeatable ones and the NPCs' places: [quests.md](quests.md#quests-of-an-npc-yura-2026-12-07). No enemy's zone or aggro range reaches an NPC's place, so nothing attacks a player who reads.

| Location | The NPC's place |
|---|---|
| Outpost | by the fire in the middle of the round camp |
| Fields | a farmyard at the far edge of the wheat |
| Old forest | a fresh clearing among stumps, off the path, not far from the entry |
| Abandoned mine | the weigh house, its door barred, across an empty settlement from the entry |
| Swamp | a hut on stilts on an islet, reached by a ford |
| Bandit road | a ditch behind an overturned cart, in sight of the first camp |
| Castle | the siege lines in front of the breach, among soldiers and wounded |

### The outpost's soldiers

- They are NPCs that only stand there, in their idle motion: nobody can talk to them, hit them or send them. **[Yura]**
- Now and then one says a remark over its head as a player's character passes. **[Yura]** It is said by chance to a living character of the watched group within a short distance, never the same words twice in a row, whoever says them; one soldier speaks seldom, one remark on the screen at a time and none while the group fights.
- Whoever comes near one while it can't speak hears nothing. The two across the road leave nothing to chance, so that a player learns why the road is closed: both speak, one after the other, when somebody comes near and nobody was. While one can't (its own silence, another remark, a fight, off the screen) it waits and speaks as soon as it can, if somebody is still near. Once the road is open they say nothing.
- The remarks belong to the NPC, the chance, the distance and the times to the presentation's config; the rules know nothing of them. The texts: `NpcAsset.Remarks`, and `AlwaysRemarks` for the two across the road, whose `Bars` names the location they close.

## The quest chain

The keys are the content's future names. How many enemies or items a quest asks for, its reward and its level gate are content.

### The training

The steps and what each teaches: [new game](new-game-and-tutorial.md#the-training).

### The main chain (Odo)

| Key | Location | Objective | What it is for | Opens |
|---|---|---|---|---|
| `bread_for_an_army` | Fields | kill boars | the harvest can be brought in | |
| `meat_will_do` | Fields | bring boar meat | food until there is bread | the old forest |
| `timber` | Old forest | kill wolves | the woodcutters can work | the pack leader's lair |
| `the_pack_leader` | its lair | kill the pack leader | the big oaks for the ram | the mine |
| `no_word_from_the_mine` | Abandoned mine | talk to Wen | why the iron stopped | |
| `the_shift_goes_on` | Abandoned mine | kill zombie miners, bring iron ore | iron for the siege | the foreman's lair |
| `the_foreman` | its lair | kill the foreman | the iron can be carted out again | the bandit road |
| `cut_the_road` | Bandit road | kill bandits | the castle gets no more food | |
| `count_the_nails` | Bandit road | bring crates of nails | the stolen siege stores | |
| `under_seal` | Bandit road | bring a sealed letter | shows where the wall is weak | the castle |
| `the_breach` | Castle | kill Rask | the siege | the last quest |

- **Keys.** The quest before a lair or the siege gives its first key and opens it. After a failed run a [repeatable quest](#repeatable-quests) gives another, so the chain can't get stuck.
- After Rask's death the game shows the closing message, and the count is freed in it.

### Side quests

| Key | NPC | Objective |
|---|---|---|
| `nobodys_dogs` | Marta | kill wild dogs |
| `tusks_for_the_fence` | Marta | bring boar tusks |
| `webs_in_the_crowns` | Hask | kill spiders |
| `winter_coats` | Hask | bring bear hides |
| `lights_out` | Wen | kill bats |
| `paid_in_full` | Wen | bring miners' tags |
| `the_drowned` | Sedge | kill the drowned |
| `toad_skins` | Sedge | bring toad skins |
| `black_moss` | Sedge | bring black moss |
| `shoot_back` | Finn | kill bandit archers |
| `the_big_ones` | Finn | kill brutes |

### Repeatable quests

| Key | Location | Objective | A key as the reward |
|---|---|---|---|
| `boars_again` | Fields | kill boars | |
| `wolves_again` | Old forest | kill wolves | the pack leader |
| `another_cart` | Abandoned mine | bring iron ore | the foreman |
| `road_duty` | Bandit road | kill bandits | the siege |
| `off_the_path` | Swamp | kill toads | |

Each comes on the board once its location's first main quest is done, `another_cart` once `the_shift_goes_on` is, whose lair its key is for, the swamp's once `the_drowned` is. The castle has only the siege.

### The last quest

- After the castle one more quest appears: **О чём поют киты?** Its name is in Russian, the only Russian text in the game, and it has no description. **[Yura]**
- It can't be completed. It is a reference and the end of the demo. **[Yura]**
- It has no objectives either. Built, it needs a rule of its own: today the content build refuses a quest without objectives, and one with none would count as finished.
- It can be taken and abandoned like any other and gives no reward.

### The old board quests

- The four quests of the board from before the demo (`king_slayer`, `veteran`, `rat_hunt`, `tail_collector`) and the old `field` are not in new games. An old save loses nothing: it finishes the chain it began, and keeps the field it has open. **[Yura]**

## The dead in the mine

- Goods from the settlement by the mine almost stopped coming, and the player finds only the risen dead there. **[Yura]**
- The miners by accident broke into a cave, and the infection began there. **[Yura]** They had dug deeper because the war needed more iron. The sick died one after another and came back to work, so the carts grew fewer and then stopped: the dead still cut ore, and the foreman still keeps the count. That is why they drop ore.
- The mine's water runs down to the swamp, so the drowned rise there, and a black moss grows on them. The swamp can be visited before or after the mine, so neither place's texts assume the other.
- What is in the cave stays open in the demo. After it the cave becomes a dungeon of its own ([world](world-and-locations.md#generated-dungeons-yura-2026-12-08)).
