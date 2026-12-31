# Quests

- Quests are taken on the quest board in the hub or from the quests window anywhere (below), one-time or repeatable, and give a reward when claimed. **[Yura]** Abandoning works from anywhere, and so do taking and claiming, but for [an NPC's quest](#quests-of-an-npc-yura-2026-12-07).
- A quest has one or more objectives, and all of them must be met **[Yura, 2026-12-02]**:
  - **kill** an enemy N times, optionally in one location;
  - **bring** N of an item: counted in the stash only, and taken from it when the quest is claimed;
  - **reach a level** with any hired character;
  - **talk to** an NPC, once;
  - **hit** an enemy type N times; damage over time doesn't count;
  - **hit on autobattle**: a character on autobattle hits any enemy;
  - **wear** an item: some character wears it now;
  - **learn a skill**: some character knows one its class didn't start with;
  - **craft** with an item N times **[Yura]**: each run of any recipe that takes it;
  - **hire**: the player has N characters, the dead too;
  - **visit** a location together: N living members of one group stand in it at once. The hub can't be named.
- Worn items, learned skills, levels, characters and brought items count as they are now, also from before the quest was taken, and are checked again at the claim. Kills, talks, hits, crafts and visits count from the take on, a visit with the most who stood there together; but a training quest that names an enemy's location starts with those of them that lie dead there and haven't come back, so nobody waits for a king killed too early.
- Only kills credited to the player count, by the same rule as kill rewards (a character in a group; see characters).
- Progress is visible live per objective. The reward is given only when the player claims it. The progress is counted again on every tick something it depends on changed (a kill, a talk, a craft, a hit or a visit it asks for, the stash, a character's level, gear or skills, the quests taken) and kept as it was otherwise, so a quiet tick touches neither the quest log nor the stash; a refused take, claim or abandon changes nothing either.
- A quest's name and description, and the enemy names its objectives show, are fields of the content (`QuestAsset.DisplayName`, `QuestAsset.Description`, `EnemyAsset.DisplayName`), shown as written; the rules never read them. **[builder]**
- A quest may require another quest to be completed first (chains). A quest waiting for another one is not shown in the quests window until it can be taken **[Yura, 2026-12-17]**.
- A reward is gold, items (into the stash; an NPC's into a bag), more active character slots **[Yura]**, [free hires](economy.md#gold-in-and-out) and/or [opened locations](world-and-locations.md#opening-locations) (`QuestAsset.OpensLocations`) **[Yura]**; the windows say it in one line, "Opens Fields". A quest may ask for a trophy but never gives one as its reward **[Yura, 2026-12-14]** (the content build refuses it; see economy).
- A quest that isn't an NPC's can't be claimed while its reward items don't all fit the stash ("The stash is full."): it stays finished and loses nothing. Slots freed by the brought items count as free. **[Yura, 2026-12-18]**
- A repeatable quest can't raise the active character limit (it may not give character slots) or give free hires, and a quest has a fixed maximum number of objectives (`ActiveQuest.MaxObjectives`; content that exceeds it fails the build). **[builder]**
- Claiming takes the brought items from the stash's non-upgraded stacks (instanced, upgraded items are skipped) without looking at their locks (a lock guards only selling, dismantling and unloading, see items and enhancement, Locks). **[builder]** (Yura agreed, 2026-12-12)
- **The training's quests** (`QuestAsset.IsTraining`) can't be abandoned ([new game](new-game-and-tutorial.md#the-training)). An unload leaves in the bag what one of them that is taken, or comes next, asks to wear: with the hub closed nothing brings it back from the stash.
- A training quest without a giver, one of Odo's, is taken by itself when the one before it is claimed. It is claimed from the quests window, and its reward goes into the stash. Its kills name no location, since it starts at zero.
- The number of quests in progress at once is limited (`MaxActiveQuests`, config). **[builder]** The limit never stops a training quest without a giver from being taken, nor drops any training quest at loading.
- **Retired quests** (`QuestAsset.IsRetired`: [the old board quests](demo-story.md#the-old-board-quests)) are neither listed nor taken, but for one whose required quest is a retired one that is completed. One that is taken goes on, is claimed and stays among the completed. No live quest may require a retired one.
- **The quests window [Yura, 2026-12-17]** (built in Plan 05 M5). It opens anywhere, not only at the board (**[builder]** by the board, on the quests that can be taken; by the key `J` and the group panel's Quests button, on the quests taken when any is, else on those that can be), and stays open beside another global window (the stash, the shop, the forge, the groups window) **[Yura, 2026-12-17, 11:11]**. Its tabs are the quests taken ("Taken 2/M", M being `MaxActiveQuests`), the quests that can be taken (now, or once a quest is given up when the log is full; in the content's order) and the **completed** quests (completed at least once) **[Yura, 2026-12-17]**; **[builder]** the completed ones newest first completion first (the log keeps only a quest's first completion, so a repeatable quest claimed again keeps its place). A quest completed and taken again (a repeatable one) is in both tabs. See interface-village-windows, The quests window.
- **Progress lines. [builder]** Each objective is a line in the quest's order, its progress as the simulation counted it (the window counts nothing): "Kill Rat: 2/3", "Kill Rat king in Rat cellar: 0/1", "Bring Rat tail: 1/5", "Reach level 3: 2/3"; a met objective is drawn in the success color. Quests not taken (the Available and Completed tabs) show only the need: "Kill Rat: 3", and a reach objective "Reach level 3", without ": 3" (the level is the need). A bring line's tooltip says where it is counted.
- Hiring reads "Have 2 characters: 1/2" and a visit "Go to Fields with 2 characters: 1/2", its tooltip saying who counts; on the quest plate, which is narrow, "Go to Fields together". **[builder]**
- **Claiming from the window. [builder]** Claim is on when every objective is met by the progress the window shows; the simulation checks again when it claims (the stash may have changed meanwhile), and a refusal shows on the window's line. "Claimed: Rat hunt." says a claim that happened. Abandon asks first ("Abandon Rat hunt? Its progress is lost."). **The mark [builder]:** while any taken quest is ready to claim, the group panel's Quests button carries a mark, so a finished quest is seen with the window closed; the ready quest's row is marked and its name drawn in the success color.

## Quests of an NPC **[Yura, 2026-12-07]**

- Friendly NPCs in combat locations give quests too, not only the quest board in the hub (`QuestAsset.Giver`); the character walks up to the NPC to talk. **[Yura]** They stand in camps, outposts and other safe places, in the outpost of the training and after it, and their places differ from location to location. **[Yura]**
- A click on the NPC sends the selected character there. **[Yura]** It is the right one, as every order, and only an NPC with a quest to take, taken or to claim takes it; on any other the click is the ground's. It walks to the free place beside the NPC and talks once it stands within `TalkRange` of it. An NPC it can't reach is walked towards, as any place, without a talk.
- Such a quest is taken and claimed only by a living character within `TalkRange` of its giver, an exception to claiming from anywhere. Its progress is shown like any other quest's, and it can be abandoned from anywhere. In the quests window it says "From Sergeant Bruna" and has no Take and no Claim.
- An NPC may have **dialog**: a few lines of text. **[Yura]** It says them before a quest is taken, while one is taken, or when it is claimed (`OfferLines`, `MetLines`, `DoneLines`; without `MetLines` the offer's again). Dialog is plain text in content, without branching.
- The NPC's window opens as the character arrives. **[Yura]** An arrival while another group is watched opens nothing, then or later. The window says the lines one after another (Next), and the last one comes with the reward and Take or Claim. A refusal shows under the lines, which stay.
- First comes a quest to claim, then one to take, then a taken one. After a take or a claim it goes on to the next quest to claim or to take. When there is none it closes after a take, and stays after a claim, without buttons, to say "Claimed: Rat hunt."; it also closes when the character dies, goes out of `TalkRange` or is of a group no longer watched.
- The reward items of a quest claimed at an NPC go into the bag of the character who claims it, since nothing can be taken from the stash outside the hub, and they arrive locked, so an unload leaves them there; a stack they top up becomes locked whole. While they don't all fit, the claim is refused ("The bag is full. Unload it to the stash first.") and nothing changes.

## Planned: the main chain and side quests **[Yura, 2026-12-20]**

- The game is about growing a squad, the story only ties it together ([demo](demo.md)), but it should not scare the player with a heap of content at once: a **main chain** of quests leads through the game and opens it step by step. **[Yura]**
- **Level gates:** finishing a main quest gives a valuable reward, and the next main quest can be taken only once a set level is reached. **[Yura]** The quest of a lair or the siege has no gate of its own, since the quest before it gives the key. The levels are not tuned now: they are balanced much later, once much of the game is built and it is clear how long its parts should take. **[Yura, 2026-12-20]**
- The highest level among the player's characters counts. A quest whose level isn't reached is listed gray with the level it needs, one that waits for another quest stays hidden. **[Yura]**
- In the demo the chain follows the preparations for the siege ([demo](demo.md#the-story)) and opens the locations (see world, opening locations). **[Yura]**
- Besides the main chain each location has **side quests**, one-time and repeatable. **[Yura]** The one-time ones are given by an NPC in the location, the repeatable ones and the main chain by the board. **[Yura]** The demo's quests: [demo-story.md](demo-story.md#the-quest-chain).
- The tutorial (see [new-game-and-tutorial.md](new-game-and-tutorial.md)) gives the first main quest. **[Yura]**

## Planned: new rewards **[Yura, 2026-12-07]**

- A new reward: **boss keys** (an item reward, see world). **[Yura]**
- **Planned [Yura, 2026-12-08]:** **reputation** with the settlement whose NPC gave the quest, a reward of settlement quests (contracts; see world, settlements and reputation). **[builder]** The amount is a field of the quest's reward; a quest from the hub's board gives none.

Content: `Assets/_Pit/Content/Quests/`.
