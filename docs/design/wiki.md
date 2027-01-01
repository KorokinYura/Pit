# The wiki: enemies and items

**Planned [Yura, 2027-01-01]; the plan: [docs/plans/2027-01-01-11-wiki.md](../plans/2027-01-01-11-wiki.md).** A window of the game that answers two questions: what an enemy gives and where it lives, and where an item comes from and what it is for. It takes the place of the bestiary.

## What is open

- The wiki is for the player: it starts closed and opens as the player meets enemies and gets items. What is closed shows as "???". **[Yura]**
- **Enemies.** Every enemy type the player has met gets an entry. **[Yura]** Met is the first hit between it and one of the player's characters, either way, damage over time too, or its first counted kill. The training dummy has no entry.
- **Kills** are counted by the rule of the kill rewards, for all characters together and for good.
- **A drop** opens when that item first drops from that enemy by a counted kill, picked up or not.
- **Items.** An item opens, for good, once a character's bag or equipment or the stash has held it, or once it dropped from an enemy as above. Once the village is open, the shop's goods, the results and the ingredients of the recipes the player knows are open too.
- **"Show all"**, a checkbox in the editor and the test builds only, opens everything while it is on. **[Yura]** It changes nothing that is saved and is off at every start.
- What is open is saved. A save from before the wiki has met nobody and counts kills from zero; what its characters and its stash hold opens at once.

## The window

- It is a free window like the quests window, opened anywhere with `B` or with its button after Quests in the row over the groups. In the training it comes with the quest `no_water_today`.
- Two tabs, **Enemies** and **Items**, each with a search and a list on the left and the chosen entry on the right. The items also have the shop's category filter. Closed entries stand last, as "???", and can't be chosen; the search finds only open ones.
- Each tab keeps its chosen entry until the window closes. A name that leads to an open entry is a link: a click opens it, in the other tab too, and clears the search and the filter if they hide it.
- **An enemy's entry:** its picture, name and kind, the kills; health, attack (physical, magic or both, what it has), both defenses, the experience and the gold; whether it attacks first and whom it helps **[Yura]**; the open locations it lives in, "???" for a closed one; its drops with their chances. Its rare lists ("one of these") are shown as a row of slots with the chance of the whole list.
- **An item's entry:** its picture and the text of its card; how it is made, when the player knows the recipe; the shop's price; who drops it and with what chance, a line per enemy, "???" for an enemy whose drop isn't open; which quests give it, "???" for one never taken; which known recipes use it.
- A chance is that of one kill to drop the item, all its ways together. At 1% and above it has at most one decimal, below it two significant digits.
- Enemies have no level. A recommended level, written by hand and changing no rule, may come with the balance pass.

## Not here

- Nothing is edited in the game. A table of all enemies and items for editing is a tool of its own in the Unity editor, planned separately. **[Yura]**
