# New game and tutorial

**Planned [Yura, 2026-12-07]:** the start of the final version of the game. None of this is built; today a new game starts in the hub with no character, and the first free hire is made in the tavern (see characters and progression). Today every build starts with no character at all; the debug window's Quick start (editor and development builds only) hires one. **[Yura, 2026-12-17: for now; the start below replaces it later]** Until this start is built, a new game (no character at all) opens the tavern window on Hire by itself once the save has loaded (**[builder]** a save left on disk unread opens nothing), the hub view is watched and no question is open, once per run of the game; closed, it does not open again by itself (the tavern does). Built in Plan 05 Task 21b.

## Starting a new game

- The player creates the first character in the character editor (appearance and a starter class). **[Yura]** Planned: and a background (see characters and progression). **[Yura, 2026-12-08]** **[builder]** It is the first free hire (`FreeHires`); hiring later characters stays in the tavern.
- The character appears in a small **allied camp** in a combat location, not in the hub. **[Yura]** **[Yura, 2026-12-20]** The camp is surrounded by a palisade and stands in the starting location; the hub is not reachable yet. **[builder]** It starts in a group of its own, so every group rule applies from the first moment.
- **[builder]** The hub is closed until the tutorial reaches the crafting step (step 7). Until then the group can't be recalled (Recall is not available), so a wiped-out group lies in its location like anywhere else and comes back only with Rejoin. **[Yura, 2026-12-09]**

## Tutorial steps

The tutorial is a chain of quests given by NPCs (see quests). **[Yura]**

1. Create the character in the editor.
2. The character appears in the allied camp.
3. A dialog with a camp NPC and the basics: walking, attacking, autobattle. **[Yura]** **[Yura, 2026-12-20]** The NPC teaches the basics in a monologue and gives the first quest of the main chain (see quests, the main chain). **[builder]** The basics are short dialog lines and the first quest; no forced clicks.
4. A quest to kill enemies near the camp.
5. A quest to reach a certain level.
6. Find the passage somewhere in the location to a sub-location and kill its boss; the boss drops a part of the long sword. **[Yura]** **[builder]** The tutorial sub-location is an ordinary location, not a boss location: its boss (a one-cell spawn zone) respawns on its zone's timer and needs no key, so a wiped-out first character can't lock itself out of the tutorial while the hub is still closed. Boss keys are taught later.
7. In the hub, learn crafting by making the long sword from the part (the long sword's recipe takes the part). **[Yura]** **[builder]** This step opens the hub.
8. Sending groups between locations (the "teleport"), and further steps that are not designed yet. **[Yura]**

- **[builder]** The tutorial can't be skipped in the game (Pit is played by Yura alone); the debug panel gets a button that completes it, for testing. Tutorial progress is the quest log, so it is saved like any quest.
