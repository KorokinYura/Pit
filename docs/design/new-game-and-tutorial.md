# New game and tutorial

## The main menu

- The game opens on a menu: Continue, New game, Settings, Credits, Exit. **[Yura]** Continue loads the slot played last and is off when there is none.
- There are five save slots, so that a player can try different characters at the start. **[Yura]** ([Saving](README.md#5-saving)) New game shows the slots: a free one starts at once, a taken one asks before it is replaced, and a save can also be continued from there. A slot shows its first character's name, class and level and the date of the save, or that its save can't be read.
- The old save stays until the new game's first save, and a game without a character is never saved: whoever turns back before the first character has lost nothing. The first save keeps the old one as the backup, the next one replaces that too. What can't be read, the save or its backup, is kept aside (`.broken`) before the first save.
- A slot whose save can't be read shows its backup's character, as a load would take it; Continue passes over a slot with neither. "Played last" is the newest date of a save.
- A save without a character (older versions wrote them) counts as none: its slot is free. If its backup has a character, the slot shows and loads the backup, and that save is kept aside (`.no-character`).
- What has just appeared in the menu takes no clicks for a moment (`UiConfig.MenuClickDelaySeconds`), so that a double click doesn't press what the first click brought. While a game loads, every button is off.
- **Credits** names the works of others in the game: for each its title, author, license and source, both as links, and what we changed in it. The licenses of the music and the sounds ask for it. The rows are content.
- The menu is also reached from the settings window in the game; leaving saves first ([Settings](interface-settings-and-debug.md)). The menu's Settings is the same window without the ways out of a game.

## Starting a new game

- The player creates the first character on a screen of its own: a name, the looks and a starter class (the warrior, the archer or the elemental mage). **[Yura]** It is the first free hire (`FreeHires`). The screen shows only these three classes, each with two lines on how it plays and the icons of its first skills with their tooltips; its stats stand smaller below. **[Yura]** Later characters are hired in the tavern. Planned after the demo: a background (see [characters](characters-and-progression.md)). **[Yura]**
- The screen covers the whole game while it has no character, after a load that brought none too; the keys of the game do nothing under it. It opens with a random look and name and the first class chosen, so Begin is enough; the name and the looks work as in [the tavern's character editor](interface-village-windows.md#the-tavern-window). Begin is off while the start would be refused, with the reason in its tooltip. Back to the menu keeps nothing.
- The screen closes by itself once the character stands in the outpost. The start location is the config's (`StartLocation`), its place there the location's entry.
- The character appears in the **outpost**, a location of the duke's: a round camp with a high palisade, guards at its entrance and NPCs inside. **[Yura]** It is in a group of its own, so every group rule applies from the first moment. Nothing attacks first there, so a player can read in peace.
- **The outpost's map** is several screens large, with a ruined house on the side opposite to the camp: the rat king lives in its cellar. **[Yura]** Between them each kind of enemy has a place of its own, in the order of the quests: rats by the palisade, vipers round a pond, foxes in a clearing of the wood, big rats before the ruins. It has no human enemies. **[Yura]** Soldiers close the road to the village until the training opens the village; from then on the road is a passage to the hub.
- The hub is closed until the tutorial opens it. Until then Recall is not available, and a wiped-out group comes back only with Rejoin. **[Yura]** What else waits for it: [opening locations](world-and-locations.md#opening-locations).

## The training

A chain of quests. An NPC of the camp explains each step in a few lines and gives a reward. The order may change while it is tried. **[Yura]** Who gives which: [demo-story.md](demo-story.md#who-gives-which-quest). The texts are the quests' own (`QuestAsset`). The first quest is taken by itself, and none of them can be abandoned.

| # | Quest | What it teaches |
|---|---|---|
| 1 | Walk up to the NPC | walking, the camera |
| 2 | Hit a training dummy | attacking |
| 3 | Kill a few rats | picking up loot, the inventory, the auto-attack, holding a place |
| 4 | Put on the reward of step 3, reach level 2 and learn a skill | wearing gear, learning a skill, putting it on the skill bar |
| 5 | Kill more rats | autobattle, looping skills |
| 6 | Kill vipers | poison, potions, the wiki |
| 7 | Kill foxes | enemies that help their own |
| 8 | Kill big rats | enemies that attack first |
| 9 | Kill the rat king in its cellar | a boss |
| 10 | Craft a weapon in the village's forge | the village, the stash, crafting |
| 11 | Hire a second character, free, and go to the fields as a group | groups, sending, the group's orders |

- **The training lasts to level 5 [Yura]:** the kills its quests ask for bring a character there before the rat king.
- **The king's fang.** The rat king drops the key part (`kings_fang`) of a rank 0 weapon of the step below the top. The quest makes sure of the first one, later ones drop rarely. **[Yura]** It can't be sold, one fang serves every class, each weapon type that has a rank 0, but the shield, has a recipe of its own that takes it (the arcane archer's is the plain bow's). **[Yura]**
- The first character starts on manual control, as every new one ([control modes](characters-and-progression.md#control-modes)); step 5 switches autobattle on. **[builder]** In the last step, while somebody is in the village and until the visit is made, the plate says to select the companion and, once anybody is selected, names the key again: the companion starts on manual control too.
- The auto-attack and holding a place are taught on the first rats (step 3). **[Yura]**
- A first character that is a mage keeps the auto-attack off, as every mage does, and learns to cast on the dummy. **[Yura]**
- Every starter class has a skill to learn at the level of step 4, and none it can learn there needs other gear than its starting one. The training's quests give the gold for one skill at each of the levels 2, 3 and 4: the first by step 3, the others at the claim of the step in which the level is reached.
- Step 5 gives a few potions for the vipers. Step 8 gives ten health and ten mana potions, more than the rat king takes, so that some are left for later. **[Yura]** The big rats also drop a potion now and then, so that a character that has used up its own can go on without the shop.
- Every recipe of the fang takes the same other ingredients. The king's quest gives them with the first fang and the king always drops some, so the first craft never needs farming elsewhere.
- **Buttons appear step by step:** a window's button and key come with the quest that teaches it, but the groups window is there from the start, since only it has Rejoin. After the training all are there. **[Yura]** The inventory and the stats come with step 3, where the auto-attack's box is taught, the skills with step 4, [the wiki](wiki.md) with step 6 (`UiConfig.TrainingSteps`). A character that has no quest left in the training sees them all, so a save never locks a window.
- The group reaches the rat cellar by a passage in the ruins, which it finds by walking up to the door, and leaves it by one back ([world](world-and-locations.md#opening-locations)). Claiming the king's quest opens the village: from then on Recall and sending work. The quest of step 10 opens the fields and gives the free hire.
- The rat cellar is an ordinary location: no key, Rejoin works, and the king respawns after ten minutes (its zone's `RespawnTicks`), so a new player can't get stuck. **[Yura]**
- The quests' gold, the king's stats and the zones' respawns are content. **[Yura]**
- **The quest plate:** a small plate in the screen's top right corner shows the training quest's name, its objectives with their counters and, below them, the controls the step needs, each a mouse button or a key and what it does. **[Yura]** The keys are read from the input actions. Bruna's lines never name a control.
- Once the objectives are met, and between two quests, the plate says only to talk to the sergeant; a met step of Odo's says to claim it in the quests window, also when nobody in the group lives. While the selected character is on autobattle, controls that do nothing then (orders, skills used by hand) give way to how to end it. A control that only leads to the objective's location is left out once the watched group is there. When nobody in the watched group lives, its one control is the groups window, for Rejoin.
- The plate takes no click, windows open clear of it (a character's window with its top below the plate; one too tall for that, or a building's in its way, left of it, the character's over a part of the stash), and the statistics stand left of it.
- A control that works only with somebody in the village is shown while a living character is there, whatever is watched; until then the plate says how to Recall. In the last step it says so while any group of the player's is out in a location, a wiped-out one too, until the visit is made. The tavern's stays, since it hires with nobody there.
- A control that serves one objective is left out once that is met. In step 10 the way to put the king's gifts into the stash is left out once the stash holds them all.
- The training can't be skipped in the game; the debug panel's Complete training does it. Its progress is the quest log, saved like any quest. A save from before the demo has it completed. One whose last quest claimed was the king's, from before step 10 was built, gets that step as it loads, and in the stash whatever it holds fewer of than the king's quest gives.
- The last two steps are Odo's: each is taken by itself when the one before it is claimed.
- The last step asks to hire and to go to a location as a group; the free hire is of any class, at level 1, as every hire. **[Yura]** A character hired earlier counts as the second one. With the last claim the training is over.
- A character on autobattle in the cellar goes for the king by itself once the big rats are dead. **[Yura]**
