# Quests

- Quests are taken on the quest board in the hub (**Planned (Plan 05 M5)**: or from the quests window anywhere, below), one-time or repeatable, and give a reward when claimed. **[Yura]** Taking, abandoning and claiming work from anywhere.
- A quest has one or more objectives, and all of them must be met **[Yura, 2026-12-02]**:
  - **kill** an enemy N times, optionally in one location;
  - **bring** N of an item: counted in the stash only, and taken from it when the quest is claimed;
  - **reach a level** with any hired character.
- Only kills credited to the player count, by the same rule as kill rewards (a character in a group; see characters).
- Progress is visible live per objective. The reward is given only when the player claims it. **[builder]** The progress is refreshed every tick but kept as it was when nothing changed (a kill, the stash's count, the highest level), so a quiet tick touches neither the quest log nor the stash; a refused take, claim or abandon changes nothing either.
- A quest's name and description, and the enemy names its objectives show, are fields of the content (`QuestAsset.DisplayName`, `QuestAsset.Description`, `EnemyAsset.DisplayName`), shown as written; the rules never read them. **[builder]**
- A quest may require another quest to be completed first (chains). **Planned (Plan 05 M5):** a quest waiting for another one is not shown in the quests window until it can be taken **[Yura, 2026-12-17]**.
- A reward is gold, items (into the stash) and/or more active character slots. **[Yura]** A quest may ask for a trophy but never gives one as its reward **[Yura, 2026-12-14]** (the content build refuses it; see economy).
- A repeatable quest can't raise the active character limit (it may not give character slots), and a quest has a fixed maximum number of objectives (`ActiveQuest.MaxObjectives`; content that exceeds it fails the build). **[builder]**
- Claiming takes the brought items from the stash's non-upgraded stacks (instanced, upgraded items are skipped) without looking at their locks (a lock guards only selling, dismantling and unloading, see items and enhancement, Locks). **[builder]** (Yura agreed, 2026-12-12)
- The number of quests in progress at once is limited (`MaxActiveQuests`, config). **[builder]**
- **Planned (Plan 05 M5): the quests window [Yura, 2026-12-17].** It opens anywhere, not only at the board (**[builder]** by the board, a key and a group panel button), and stays open beside another global window (the stash, the shop, the forge, the groups window) **[Yura, 2026-12-17, 11:11]**. Its tabs are the quests taken, the quests that can be taken (now, or once a quest is given up when the log is full), and the **completed** quests (completed at least once) **[Yura, 2026-12-17]**; see interface and graphics.

## Planned: quest givers and new rewards **[Yura, 2026-12-07]**

- Friendly NPCs in combat locations give quests too, not only the quest board in the hub; the character walks up to the NPC to talk (see world). **[Yura]** **[builder]** A quest taken from an NPC is claimed at the same NPC, an exception to claiming from anywhere; its progress is shown like any other quest's and it can be abandoned from anywhere.
- An NPC may have **dialog**: a few lines of text before its quests, used by the tutorial. **[Yura]** **[builder]** Dialog is plain text in content, without branching.
- New rewards: **opening a location** and **boss keys** (an item reward, see world). **[Yura]**
- **Planned [Yura, 2026-12-08]:** **reputation** with the settlement whose NPC gave the quest, a reward of settlement quests (contracts; see world, settlements and reputation). **[builder]** The amount is a field of the quest's reward; a quest from the hub's board gives none.
- The tutorial is a quest chain (see [new-game-and-tutorial.md](new-game-and-tutorial.md)), including a new **craft** objective (craft an item); killing the tutorial boss is an ordinary kill objective. **[builder]**

Content: `Assets/_Pit/Content/Quests/`.
