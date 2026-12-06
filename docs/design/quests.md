# Quests

- Quests are taken on the quest board in the hub, one-time or repeatable, and give a reward when claimed. **[Yura]** Taking, abandoning and claiming work from anywhere.
- A quest has one or more objectives, and all of them must be met **[Yura, 2026-12-02]**:
  - **kill** an enemy N times, optionally in one location;
  - **bring** N of an item: counted in the stash only, and taken from it when the quest is claimed;
  - **reach a level** with any hired character.
- Only kills credited to the player count, by the same rule as kill rewards (a character in a group; see characters).
- Progress is visible live per objective. The reward is given only when the player claims it.
- A quest may require another quest to be completed first (chains).
- A reward is gold, items (into the stash) and/or more active character slots. **[Yura]**
- A repeatable quest can't raise the active character limit (it may not give character slots), and a quest has a fixed maximum number of objectives (`ActiveQuest.MaxObjectives`; content that exceeds it fails the build). **[builder]**
- Claiming takes the brought items from the stash's non-upgraded stacks (instanced, upgraded items are skipped) without looking at their locks (see the open question on locked stacks). **[builder]**
- The number of quests in progress at once is limited (`MaxActiveQuests`, config). **[builder]**

Content: `Assets/_Pit/Content/Quests/`.
