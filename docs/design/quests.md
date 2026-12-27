# Quests

- Quests are taken on the quest board in the hub or from the quests window anywhere (below), one-time or repeatable, and give a reward when claimed. **[Yura]** Taking, abandoning and claiming work from anywhere.
- A quest has one or more objectives, and all of them must be met **[Yura, 2026-12-02]**:
  - **kill** an enemy N times, optionally in one location;
  - **bring** N of an item: counted in the stash only, and taken from it when the quest is claimed;
  - **reach a level** with any hired character.
- Only kills credited to the player count, by the same rule as kill rewards (a character in a group; see characters).
- Progress is visible live per objective. The reward is given only when the player claims it. **[builder]** The progress is counted again on every tick something it depends on changed (a kill, the stash, a character's level, the quests taken) and kept as it was otherwise, so a quiet tick touches neither the quest log nor the stash; a refused take, claim or abandon changes nothing either.
- A quest's name and description, and the enemy names its objectives show, are fields of the content (`QuestAsset.DisplayName`, `QuestAsset.Description`, `EnemyAsset.DisplayName`), shown as written; the rules never read them. **[builder]**
- A quest may require another quest to be completed first (chains). A quest waiting for another one is not shown in the quests window until it can be taken **[Yura, 2026-12-17]**.
- A reward is gold, items (into the stash) and/or more active character slots. **[Yura]** A quest may ask for a trophy but never gives one as its reward **[Yura, 2026-12-14]** (the content build refuses it; see economy). A quest can't be claimed while its reward items don't all fit the stash ("The stash is full."): it stays finished and loses nothing. Slots freed by the brought items count as free. **[Yura, 2026-12-18]**
- A repeatable quest can't raise the active character limit (it may not give character slots), and a quest has a fixed maximum number of objectives (`ActiveQuest.MaxObjectives`; content that exceeds it fails the build). **[builder]**
- Claiming takes the brought items from the stash's non-upgraded stacks (instanced, upgraded items are skipped) without looking at their locks (a lock guards only selling, dismantling and unloading, see items and enhancement, Locks). **[builder]** (Yura agreed, 2026-12-12)
- The number of quests in progress at once is limited (`MaxActiveQuests`, config). **[builder]**
- **The quests window [Yura, 2026-12-17]** (built in Plan 05 M5). It opens anywhere, not only at the board (**[builder]** by the board, on the quests that can be taken; by the key `J` and the group panel's Quests button, on the quests taken when any is, else on those that can be), and stays open beside another global window (the stash, the shop, the forge, the groups window) **[Yura, 2026-12-17, 11:11]**. Its tabs are the quests taken ("Taken 2/M", M being `MaxActiveQuests`), the quests that can be taken (now, or once a quest is given up when the log is full; in the content's order) and the **completed** quests (completed at least once) **[Yura, 2026-12-17]**; **[builder]** the completed ones newest first completion first (the log keeps only a quest's first completion, so a repeatable quest claimed again keeps its place). A quest completed and taken again (a repeatable one) is in both tabs. See interface-village-windows, The quests window.
- **Progress lines. [builder]** Each objective is a line in the quest's order, its progress as the simulation counted it (the window counts nothing): "Kill Rat: 2/3", "Kill Rat in Field: 2/3", "Bring Rat tail: 1/5", "Reach level 3: 2/3"; a met objective is drawn in the success color. Quests not taken (the Available and Completed tabs) show only the need: "Kill Rat: 3", and a reach objective "Reach level 3", without ": 3" (the level is the need). A bring line's tooltip says where it is counted.
- **Claiming from the window. [builder]** Claim is on when every objective is met by the progress the window shows; the simulation checks again when it claims (the stash may have changed meanwhile), and a refusal shows on the window's line. "Claimed: Rat hunt." says a claim that happened. Abandon asks first ("Abandon Rat hunt? Its progress is lost."). **The mark [builder]:** while any taken quest is ready to claim, the group panel's Quests button carries a mark, so a finished quest is seen with the window closed; the ready quest's row is marked and its name drawn in the success color.

## Planned: the main chain and side quests **[Yura, 2026-12-20]**

- The game is about growing a squad, the story only ties it together ([demo](demo.md)), but it should not scare the player with a heap of content at once: a **main chain** of quests leads through the game and opens it step by step. **[Yura]**
- **Level gates:** finishing a main quest gives a valuable reward, and the next main quest can be taken only once a set level is reached. **[Yura]** The levels are not tuned now: they are balanced much later, once much of the game is built and it is clear how long its parts should take. **[Yura, 2026-12-20]** Whose level counts (any hired character, as the reach objective counts) is asked when the demo's main chain is planned.
- In the demo the chain follows the preparations for the siege ([demo](demo.md#the-story)) and opens the locations (see world, opening locations). **[Yura]**
- Besides the main chain each location has **side quests**, one-time and repeatable. **[Yura]** The one-time ones are given by an NPC in the location, the repeatable ones and the main chain by the board. **[Yura]** The demo's quests: [demo-story.md](demo-story.md#the-quest-chain).
- The tutorial (see [new-game-and-tutorial.md](new-game-and-tutorial.md)) gives the first main quest. **[Yura]**

## Planned: quest givers and new rewards **[Yura, 2026-12-07]**

- Friendly NPCs in combat locations give quests too, not only the quest board in the hub; the character walks up to the NPC to talk (see world). **[Yura]** They stand in camps, outposts and other safe places, in the outpost of the training and after it, and their places differ from location to location. **[Yura]** **[builder]** A quest taken from an NPC is claimed at the same NPC, an exception to claiming from anywhere; its progress is shown like any other quest's and it can be abandoned from anywhere.
- An NPC may have **dialog**: a few lines of text before its quests, used by the tutorial. **[Yura]** **[builder]** Dialog is plain text in content, without branching.
- New rewards: **opening a location** and **boss keys** (an item reward, see world). **[Yura]**
- **Planned [Yura, 2026-12-08]:** **reputation** with the settlement whose NPC gave the quest, a reward of settlement quests (contracts; see world, settlements and reputation). **[builder]** The amount is a field of the quest's reward; a quest from the hub's board gives none.
- The tutorial is a quest chain (see [new-game-and-tutorial.md](new-game-and-tutorial.md)), which also names the new objectives and rewards it needs.

Content: `Assets/_Pit/Content/Quests/`.
