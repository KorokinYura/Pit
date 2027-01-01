# The wiki: enemies and items

**Planned [Yura, 2027-01-01]; the plan: [docs/plans/2027-01-01-11-wiki.md](../plans/2027-01-01-11-wiki.md).** A window of the game that answers two questions: what an enemy gives and where it lives, and where an item comes from and what it is for. It takes the place of the bestiary.

## What is open

- The wiki is for the player: it starts closed and opens as the player meets enemies and gets items. What is closed shows as "???". **[Yura]**
- **Enemies.** Every enemy type the player has met gets an entry. **[Yura]** Met is the first hit between it and one of the player's characters, either way, damage over time too, or its first counted kill. The training dummy has no entry.
- **Kills** of each type by the player's characters are counted. **[Yura]** They count by the rule of the kill rewards, for all characters together and for good.
- **A place that a new game can't reach** (it isn't open, and no quest that is still given, no passage and not the game's start leads there, such as the old field) is left out, and so is an enemy that lives only in such places and wasn't met.
- **An item that a new game can't get** is left out until it is open. It can be got if an enemy in a place a new game can reach drops it, the shop sells it, a quest that is still given or dismantling gives it, a character starts with it, or a recipe the player can learn makes it of ingredients that can all be got.
- **A drop** opens when that item first drops from that enemy by a counted kill, picked up or not.
- **Items.** An item opens, for good, once a character's bag or equipment or the stash has held it, or once it dropped from an enemy as above. From the moment the village is open, so are the shop's goods and the results and ingredients of the recipes the player knows; before it none of these opens an item.
- **"Show all"**, a checkbox in the editor and the test builds only, opens everything while it is on, also what a new game can't reach. **[Yura]** It changes nothing that is saved and is off at every start.
- What is open is saved. A save from before the wiki has met nobody and counts kills from zero; what its characters and its stash hold opens at once.

## The window

- It is a free window like the quests window, opened anywhere with `B` or with its button after Quests in the row over the groups. In the training it comes with the quest `no_water_today`. It opens first in the middle of the screen, clear of the quest plate.
- Two tabs, **Enemies** and **Items**, each with a search and a list on the left and the chosen entry on the right. The items also have the shop's category filter, which shows a category's closed entries too. Closed entries stand last, as "???", and can't be chosen; the search finds only open ones.
- Each tab keeps its chosen entry until the window closes. A name that leads to an open entry is a link: a click opens it, in the other tab too, and clears the search and the filter if they hide it, and scrolls the list until its row shows.
- **An enemy's entry** shows its experience, its drops, where it lives, the kills, whether it attacks first and whom it helps. **[Yura]** Also its picture, name and kind, health, attack (physical, magic or both, what it has), both defenses and the gold.
  - Who helps it: the enemies of its clan, "???" for one not met. Where it lives: the open locations, "???" for a closed one.
  - Each drop has its own chance, and its count when that can be more than one. A closed one is "???" without a chance, after the open ones, since its place would tell its chance.
  - A rare list ("one of these") is a row of slots, a closed item's with "?", and the chance of the whole list, which shows once one of its items is open.
- **An item's entry** shows its stats, who drops it and how it is made. **[Yura]** Also its picture, whether the shop sells it, which quests give it and which recipes use it.
  - Its stats are the text of its card, the same as everywhere: the price is there, and the names of a set's pieces and of what a recipe item teaches show though they may be closed here.
  - Who drops it: a line per enemy with the chance, the likeliest first, then "???" for each whose drop isn't open; an enemy the list leaves out is left out here too. A quest that is neither taken now nor completed is "???"; quests no longer given are left out. Only recipes the player knows are shown.
  - Crystals say that dismantling equipment of rank 1 or higher gives them, and equipment that breaks while being enhanced. An item with no source to show says "No known source."
- The chance on an item's entry is that of one kill to drop it, all its ways together. At 1% and above it has at most one decimal, below it two significant digits.
- Enemies have no level, and the list has no order of its own. **[Yura]**

## Not here

- Nothing is edited in the game. **[Yura]**
