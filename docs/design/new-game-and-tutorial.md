# New game and tutorial

**Planned**, for the [demo](demo.md). Today a new game starts in the hub with no character: the tavern window opens on Hire by itself once the save has loaded, once per run of the game, and the first free hire is made there. The debug window's Quick start (editor and development builds only) hires one too.

## The main menu

- The game opens on a menu: Continue, New game, Settings, Exit. **[Yura]** Continue loads the slot played last and is off when there is none.
- There are several save slots, so that a player can try different characters at the start. **[Yura]** ([Saving](README.md#5-saving)) New game takes a free slot, or asks before it replaces one. A slot shows its first character's name, class and level and the date of the save.
- The menu is also reached from the settings window in the game; leaving saves first.

## Starting a new game

- The player creates the first character in the character editor: a name, the looks and a starter class (the warrior, the archer or the elemental mage). **[Yura]** It is the first free hire (`FreeHires`). Later characters are hired in the tavern. Planned after the demo: a background (see [characters](characters-and-progression.md)). **[Yura]**
- The character appears in the **outpost**, a small location of the duke's: a round camp with a palisade, guards at its entrance and NPCs inside, and rats outside it. **[Yura]** It is in a group of its own, so every group rule applies from the first moment. The guards keep enemies out, so nothing attacks a player who reads.
- The hub is closed until the tutorial opens it. Until then Recall is not available, and a wiped-out group comes back only with Rejoin. **[Yura]**

## The training

A chain of quests. An NPC of the camp explains each step in a few lines and gives a reward. The order may change while it is tried. **[Yura]** Who gives which: [demo-story.md](demo-story.md#who-gives-which-quest). The texts: [demo-texts.md](demo-texts.md#the-training). The first quest is taken by itself, and none of them can be abandoned.

| # | Quest | What it teaches |
|---|---|---|
| 1 | Walk up to the NPC | walking, the camera |
| 2 | Hit a training dummy | attacking |
| 3 | Kill a few rats | picking up loot, the inventory |
| 4 | Put on the reward of step 3, reach level 2 and learn a skill | wearing gear, learning a skill, putting it on the skill bar |
| 5 | Kill more rats | autobattle, looping skills, potions |
| 6 | Kill the rat king in its burrow | a boss |
| 7 | Craft a weapon in the village's forge | the village, the stash, crafting |
| 8 | Hire a second character, free, and go to the fields as a group | groups, sending, the group's orders |

- **The king's fang.** The rat king drops the key part of a rank 0 weapon of the step below the top. One fang serves every class: each weapon type that has a rank 0 has a recipe of its own that takes it (the arcane archer's is the plain bow's). The quest makes sure of the first one, later ones drop rarely. **[Yura]**
- The first character starts on manual control, since on autobattle it takes no orders; step 5 switches autobattle on.
- Every starter class has a skill to learn at the level of step 4, and the training gives the gold it costs.
- The quest of step 7 counts a weapon made before it was taken.
- A quest before the rat king gives health and mana potions for that fight **[Yura]**: step 5.
- The other ingredients of that recipe drop from the rats, or the quest gives them, so the first craft never needs farming elsewhere.
- **Buttons appear step by step:** a window's button and key come with the quest that teaches it. After the training all are there. **[Yura]** A character that has no quest left in the training sees them all, so a save never locks a window.
- The group reaches the rat burrow by a passage from the outpost and leaves it by one back ([world](world-and-locations.md#opening-locations)). Claiming the king's quest opens the village: from then on Recall and sending work. The quest of step 7 opens the fields and gives the free hire.
- The rat burrow is an ordinary location: no key, Rejoin works, and the king respawns, so a new player can't get stuck. **[Yura]**
- The training can't be skipped in the game; the debug panel gets a button that completes it. Its progress is the quest log, saved like any quest.
- New for quests: talking to an NPC, a training dummy, wearing an item, learning a skill, switching on autobattle, crafting, hiring and going to a location as objectives, and a free hire as a reward (see [quests](quests.md)).
