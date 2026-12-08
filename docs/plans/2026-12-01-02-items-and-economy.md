# Plan 02: items and economy — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development to implement this plan task-by-task. Status lives in the Status line below and in `docs/plans/roadmap.md`; step checkboxes (`- [ ]`) are not ticked.

**Status:** done (plan PR #6; code PR #7).

**Goal:** Characters wear equipment that changes their stats (one-handed, two-handed, dual wield or weapon and shield), items move between inventories, equipment and an unlimited shared stash, a character's inventory is unloaded to the stash at any time except for locked items, gold flows through hiring, the shop (with buyback of recent sales) and quest chains (kill, bring items, reach a level), ranked main-slot gear is enhanced with scrolls of its rank (normal scrolls can destroy the item, stable ones cannot), equipment is dismantled into crystals and crafted from resources, parts and crystals, characters learn skills for their level, gold or skill books (an inventory expansion among them), buff and healing consumables sit on the skill bar and are used by autobattle when needed, hits can be critical (separate chance and power for basic attacks, physical and magic skills), heals restore a percent, a flat amount or both, quests can raise the number of active characters, and the whole player state is saved to JSON and loaded back. Everything is covered by EditMode tests and built on Plan 01's code without rewriting it.

**Architecture:** Every item operation is a request entity handled by one system in `SimCommandGroup` (moves by `ItemCommandSystem`; locking, unloading, buying, selling, buying back, enhancing, dismantling, crafting and quests by their own systems); invalid requests become `CommandRejectedEvent`s. A container is addressed by `ItemContainerRef { Owner, Kind }`: a character's or the stash's `InventorySlot` buffer, or a character's `EquipmentSlot` buffer; the stash grows instead of filling up. Item templates live in the content blob; an equipment piece gets its own instance entity (`ItemInstance`, `Enhancement`, `PersistentId`) only when it is first upgraded, until then its slot's `Instance` is `Entity.Null` and it is a fresh copy of its template. Equipment stats are stat modifiers tagged with `SourceItemId`, rebuilt by `ApplyPermanentStatsSystem` whenever a character's `PermanentStatsChanged` tag is enabled. Saving is managed code in a new `Pit.Save` assembly: a writer builds records keyed by `PersistentId`, Newtonsoft JSON stores them, a loader recreates the state through the same factories the simulation uses.

**Tech Stack:** Unity 6 LTS, Entities 6.6, Burst, Collections, Mathematics, Unity Physics, Unity Test Framework (EditMode), VContainer, `com.unity.nuget.newtonsoft-json`.

**Spec:** `docs/specs/2026-11-30-iso-rpg-design.md` in the project's shared folder (5.2 hiring and death, 5.3b loot, 5.3c consumables, 5.4 items, 5.5 hub and quests, 5.6 drag & drop, 6 first version, 7 saving), refined by Yura on 2026-12-02 in two rounds (listed in Global Constraints). Rules: `CLAUDE.md` and `docs/architecture/dots-guidelines.md`. Built on Plan 01 (`docs/plans/2026-12-01-01-foundation-and-core-sim.md`): its file layout, tick order, `SimTestWorld` and conventions apply unchanged.

**Where it runs:** on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session, one task at a time: implement, run all EditMode tests, independent reviewer agent, fix, one commit, short report in Russian, wait for Yura's go ("yes" / "next" in Russian).

## Global Constraints

- **No hardcoded balance (Yura):** every number and list a designer may want to change (prices, stats, chances, costs, limits, shop stock, recipes, quests, learnable skills) lives in content assets or the config object and reaches systems through the content blob or rules singletons. Code holds only rules (formulas, the hand rules of `EquipmentFit`, the equipment slot layout); tests set their own values through `TestContent`, `TestConfig` and `SimTestWorld.SetSingleton`.
- Everything in Plan 01's Global Constraints still holds (English only, DI, `static` only when required, naming, SOLID, integer rules math, randomness only through `SimRandom`, determinism by `PersistentId`, tests through `tools/run-editmode-tests.ps1`).
- **Equipment slots (Yura), first version:** drawn on the character (from Plan 03): main hand, off hand, helmet, armor, gloves, boots; stats only: 2 rings, 2 earrings, a necklace. 11 slots in this layout order: `MainHand, OffHand, Helmet, Armor, Gloves, Boots, Ring, Ring, Earring, Earring, Necklace`. The layout is a fixed table in code (`EquipmentLayout`), on purpose: a new slot always comes with code of its own (its upgrade method, its drawing), and a table that only code review can change can't be reordered by accident, which would break saves. More slots come later: the layout only ever grows by appending, so a slot's index never changes and old saves stay valid.
- **Main slots** are the drawn ones: weapons, shields and the four armor pieces (`EquipmentFit.IsMain`). Ranks and scroll enhancement apply only to them; jewelry has no rank and no enhancement (future slots get their own upgrade methods).
- **Hands:** a one-handed weapon fits either hand (two one-handed weapons = dual wield); a shield fits only the off hand; a two-handed weapon goes to the main hand and needs the off hand empty.
- **Ranks (Yura):** main-slot equipment has a `Rank` (0 = the starting rank). Each rank has several items of each type, from weaker to stronger; that grading is only content (stats and price), there is no grade field. The shop sells every item of the starting rank and the weakest items of the next rank; better items come from rare drops and crafting.
- Items are fixed templates, no random stats (spec 5.4). Upgrades live on the instance entity; a new upgrade kind is a new component plus its own system, never a new field on `InventorySlot`.
- Equipment, level, XP and inventory survive death (spec 5.2): nothing in this plan removes items when a character dies or is recalled.
- **The shared stash is unlimited** (Yura): it grows by appending slots, so nothing is ever rejected for lack of stash room.
- **Where items may move (Yura):** anything may go into the stash from anywhere, also from a character fighting in a location (unloading). An item may go to a character from another owner (the stash, another character, the shop) only while that character is in the hub. Moves inside one character (inventory ↔ equipment) are allowed anywhere. **Equipping (Yura, 2026-12-02):** a character equips only from its own inventory (or rearranges its own equipment); between different containers an item is only ever put into an inventory: dropped onto another container's item it goes into that inventory's free room (merging with the same stackable item), never swaps, and an equipped item dropped onto an inventory item is simply unequipped. Selling and dismantling use only the stash (Yura, 2026-12-02: never from a character), so they work anytime; enhancing needs the item's container in the hub (the stash always is). Crafting uses only the stash. Quests are taken and claimed from anywhere.
- **Loot tables (Yura, 2026-12-03):** every enemy in the shipped content has its own loot table asset (`rat_loot`, `rat_king_loot`), so one enemy's drops can be tuned without touching another's. `TestContent` keeps its shared table, so Plan 01's random sequences don't change (own tables since Review fixes Task 4).
- **Inventory (Yura):** the player should see what the characters farmed overnight without the game choking on full inventories, yet check them from time to time. So: unloading works anywhere, a full inventory stops picking up loot (Plan 01's rule) while the farming of XP and gold goes on, and a learnable passive skill expands a character's inventory.
- **Locks (Yura):** an inventory slot can be locked (the lock icon); unloading skips locked slots. Builder's call: a locked item can't be sold or dismantled either. A locked item can be enhanced (Yura, 2026-12-02). Builder's call, open for Yura: crafting takes locked stash stacks too. The lock moves with its stack inside inventories and is dropped when the item is equipped.
- **Economy (Yura):** no fast inflation: income grows with level, skills and gear, and there is always something to spend gold on and save for (hiring, shop items, scrolls, skills). The game starts with 0 gold; the first character is hired for free, later ones cost `HireCost` (1000, deliberately high early on). Only starter classes (`ClassDefinition.IsStarter`, self-sufficient solo) can be picked for the first character, which lowers the entry barrier. The tutorial around the first hire is UI (Plan 04).
- **Prices (Yura):** every item has a base price, also items the shop doesn't sell; starting rank items range from tens to tens of thousands of gold. Selling gives 25% of the base price; some items can't be sold at all (`IsSellable = false`). Items are sold only from the stash, never from a character's inventory or equipment (Yura, 2026-12-02). Normal scrolls are relatively expensive, stable ones much more expensive.
- **Active characters (Yura):** the number of characters that may be in groups at once starts at `StartingActiveCharacterLimit` and grows with progress, for now through quest rewards (`ActiveCharacterLimit`, saved).
- **Enhancement (Yura):** only main-slot items above the starting rank with `MaxEnhancementLevel > 0` (+10 at most for the current content). One attempt costs one scroll bought in the shop; a scroll has a rank and a category: weapon scrolls enhance weapons, armor scrolls enhance shields and armor pieces (builder's call: shields count as armor), and the scroll's rank must equal the item's rank. Success chance by the current level, the same for both scroll types: +0…+4 is safe (100%), +4→+6 60%, +6→+8 40%, +8→+10 10%. A **normal** scroll is cheap; on failure the item is destroyed and crystals go to the stash. A **stable** scroll is expensive; on failure the item and its level stay untouched.
- **Crystals, dismantling and crafting (Yura):** crystals are a required, but not the only, crafting ingredient. A crystal's value is tied to base prices: one crystal is worth `CrystalValue` (500) gold, and only equipment above the starting rank (the items that can be enhanced) can be dismantled, and it yields `Price / CrystalValue` crystals (rounded down). The same yield comes from an item broken by a normal scroll. Builder's call: enhancement levels don't add crystals, otherwise safe enhancement followed by dismantling would turn scrolls into cheap crystals. Selling crystals gives the same 25% as selling the item, so there is no gold loop. Crafting takes resources (`ItemKind.Resource`, e.g. iron ore, coal, leather), parts of a specific item (`ItemKind.Part`, e.g. a long sword blade) and crystals from the stash and puts the result there. Refining resources into better ones (5 leather → treated leather) is the same recipe mechanism.
- An enhanced item sells for its base price (enhancement is not refunded).
- **Buyback (Yura, 2026-12-02):** the shop remembers the last `BuybackCapacity` (10) sales; any of them can be bought back into the stash for exactly the gold the sale paid, so a mistaken sale costs nothing and earns nothing. An enhanced item comes back with its level: a sold item's instance lives on in the buyback list and is destroyed only when a newer sale pushes it out. The list is saved.
- **Quests (Yura):** a quest has one or more objectives (Yura, 2026-12-02), all of which must be met: **kill** an enemy N times (optionally in one location), **bring** N of an item (counted in the stash only and taken from it when the quest is claimed), or **reach a level** (any hired character). Progress is visible live per objective (`ActiveQuest.Progress`); the reward is given only when the player claims it (`TurnInQuestRequest`); a quest may require another quest to be completed first (chains); a reward may raise the active character limit. Kill credit uses Plan 01's kill reward rule: the killer must be a character in a group at the moment of the kill.
- **Skill bar consumables (Yura):** a slot that holds an item stays when the item runs out (the UI dims its icon while `InventoryEditor.CountOf` is 0) and is used again automatically as soon as the item is back in the character's inventory. Autobattle uses a buff consumable (potion or buff scroll) when its effect has ended on the character, and a healing potion when health falls below the character's own threshold (`HealThreshold`, set per character).
- **Skills (Yura):** active skills (attacks, heals, buffs, …) and passive skills: a few stats, utility (e.g. the inventory expansion), or an upgrade of one active skill (e.g. two hits instead of one, or area damage; that kind comes with a later plan, see Roadmap). The class's skills are known from the hire; other skills of the class are learned in the hub, some free (only a level requirement), some for gold, some for a skill book (`ItemKind.SkillBook`). Books are generic, not tied to one skill: one book (e.g. a Rare Spellbook) teaches any of several skills of one or more classes, and each learnable skill names the book it takes (Yura). Books have a rarity (`ItemRarity`, the UI colors items by it) and are bought in the shop for a lot of gold or dropped by bosses.
- Values (authoring defaults; `TestConfig` uses them too except where noted): `StartingGold = 0`, `HireCost = 1000` (TestConfig: 0), `FreeHires = 1`, `SellPricePercent = 25`, `StartingActiveCharacterLimit = 3` (Plan 01's `MaxActiveCharacters`, renamed; Yura, 2026-12-02; TestConfig keeps 4 so Plan 01 group tests stay valid), `MaxActiveQuests = 5`, `CrystalValue = 500`, `BuybackCapacity = 10`, `DefaultHealThresholdPercent = 50`, `EnhanceSuccessChancePermille = [1000, 1000, 1000, 1000, 600, 600, 400, 400, 100, 100]` (index = current level). TestConfig keeps hiring free so Plan 01 tests, which hire freely and assert exact gold, stay valid; economy tests set their own values with `SimTestWorld.SetSingleton`.
- **Critical hits (Yura, 2026-12-03):** crit chance and crit power exist separately for basic attacks, physical skills and magic skills (six stats). Every character starts with 5% and 200% in all three (class content defaults); equipment, passives and effects change them like any stat. Builder's calls: enemies have no crit chance unless content gives one; heals and damage over time never crit; magic skills use `Attack` until a magic attack stat is planned.
- **Heals (Yura, 2026-12-03):** a heal restores a percent of max HP, a flat amount, or both added up. Heals used automatically keep today's rule: a looped skill-bar slot is used below the character's heal threshold.
- Item requests are handled in an order derived from their content (owner `PersistentId`, container kind, slot, then the other fields), never by entity index (guidelines 4.2).
- Saves store `ContentId` values, `PersistentId`s and slot indices, never `Entity`; a save names its format version (`1`).

## Review Focus

1. **A two-handed weapon while the off hand is busy and the inventory is full:** the move is rejected and nothing is lost or duplicated; both hands keep their items and stats are unchanged. The same holds for unequipping into a full inventory. → `TwoHanded_OffHandBusy_FullInventory_Rejected`, `Unequip_IntoFullInventory_RejectedNothingLost` in Task 4.
2. **Unloading in a location:** every unlocked inventory item reaches the stash with its count, instance and stack merges, locked ones and the equipment stay, nothing is duplicated. → `Unload_MovesUnlockedOnly`, `Unload_InLocation_Allowed`, `Unload_KeepsInstances` in Task 5.
3. **An enhanced item changes hands or breaks:** moving keeps the same instance and level; a failed normal scroll or dismantling destroys the instance, selling hands it to the buyback list until a newer sale pushes it out, so no orphan instance entities remain. → `Move_KeepsInstanceAndLevel`, `NormalScroll_Failure_DestroysItemGivesCrystals` in Task 8; `Buyback_EnhancedItem_KeepsLevel`, `Buyback_PushedOut_DestroysInstance` in Task 13; `Dismantle_EnhancedItem_SameYield`, `Dismantle_EnhancedThisTick_NoOrphanInstance` in Task 9; `NoOrphanInstances_AfterLoop` in Task 23.
4. **Buying without the gold, into a full character inventory, or crafting without every ingredient:** rejected with the gold and every container unchanged. → `Buy_NotEnoughGold_Rejected`, `Buy_IntoFullInventory_RejectedGoldKept` in Task 7; `Craft_MissingIngredient_RejectedNothingUsed` in Task 10.
5. **A save made with content that no longer exists** (a removed class or item): the loader skips those records with warnings and loads everything else without throwing. → `Load_UnknownContent_SkippedWithWarnings` in Task 20.
6. **Safe enhancement then dismantling** gives no more crystals than dismantling the fresh item. → `Dismantle_EnhancedItem_SameYield` in Task 9.
7. **A looped consumable with none left:** autobattle skips that slot every tick and keeps attacking, and uses the item again once it is back. → `LoopedPotion_NoneLeft_AttacksContinue`, `LoopedPotion_Restocked_UsedAgain` in Task 11.
8. **Critical hits stay deterministic:** the same seed and requests give the same damage series, and content with no crit chance draws no random numbers, so loot, effects and enhancement rolls are unchanged. → `Crit_SameSeed_SameDamageSeries`, `Crit_ChanceZero_NeverCrits_DrawsNoRandom` in Task 17.

---

## File structure

```
Packages/manifest.json                     + com.unity.nuget.newtonsoft-json (Task 19)
Assets/_Pit/Scripts/Sim/
  Content/     EquipmentSlotKind.cs, EquipmentType.cs, ScrollCategory.cs, ScrollType.cs, SkillDamageKind.cs (+ ItemKind.Scroll, ItemKind.Part);
               ContentDefinitions.cs, ContentBlob.cs, ContentBlobBuilder.cs (extended per task)
  Core/        SimConfig.cs (renamed field), PlayerStateBootstrapSystem.cs
  Stats/       StatModifier.cs, StatModifierEditor.cs, StatType.cs, StatBlock.cs, StatRules.cs (extended; crit stats in Task 17)
  Combat/      CombatRules.cs, SkillExecutionSystem.cs (crits in Task 17, flat heals in Task 18)
  Items/       EquipmentComponents.cs, EquipmentFit.cs, ApplyPermanentStatsSystem.cs, SharedStash.cs, ContainerKind.cs,
               ItemContainerRef.cs, ItemStack.cs, ItemContainers.cs, ItemRequests.cs, ItemCommandSystem.cs,
               SetItemLockSystem.cs, UnloadInventorySystem.cs, ItemInstanceComponents.cs, ItemInstanceFactory.cs,
               EnhancementRules.cs, EnhanceItemSystem.cs, AttachItemInstanceSystem.cs, DismantleItemSystem.cs, ItemEvents.cs
  Crafting/    CraftRequests.cs, CraftItemSystem.cs
  Skills/      KnownSkill.cs, LearnSkillRequest.cs, LearnSkillSystem.cs, HealThreshold.cs, SetHealThresholdSystem.cs
  Economy/     EconomyRules.cs, ShopRequests.cs, BuyItemSystem.cs, SellItemSystem.cs, BuybackEntry.cs, BuybackItemSystem.cs
  Quests/      QuestObjectiveKind.cs, QuestComponents.cs, QuestRequests.cs, TakeQuestSystem.cs, AbandonQuestSystem.cs, QuestProgressSystem.cs, TurnInQuestSystem.cs
  Roster/      CharacterFactory.cs, ActiveCharacterLimit.cs, SetSkillBarSlotSystem.cs, SkillBarFit.cs, ReenterLocation.cs, ReenterLocationSystem.cs (+ HireCharacterSystem, CreateGroupSystem, RosterRequests extended)
Assets/_Pit/Scripts/Save/Pit.Save.asmdef   Records/*.cs, SaveWriter.cs, SaveLoader.cs, SaveLoadReport.cs, SaveSerializer.cs,
                                           ISaveStore.cs, FileSaveStore.cs, ISaveService.cs, SaveService.cs
Assets/_Pit/Scripts/App/                   SimRequestWriter.cs, I/ItemCommandSender.cs, I/ShopCommandSender.cs, I/CraftCommandSender.cs,
                                           I/CharacterCommandSender.cs, I/QuestCommandSender.cs, SaveInstaller.cs, SaveSession.cs
Assets/_Pit/Scripts/Authoring/ContentAssets/  ShopAsset.cs, RecipeAsset.cs, RecipeIngredientEntry.cs, QuestAsset.cs, QuestObjectiveEntry.cs, QuestRewardEntry.cs (+ ItemAsset extended)
Assets/_Pit/Tests/EditMode/  Items/, Crafting/, Skills/, Economy/, Quests/, Save/ (+ Support extended)
```

### Tick order after this plan (new systems in bold)

```
SimCommandGroup   SimClockSystem, LocationBootstrapSystem, **PlayerStateBootstrapSystem**, HireCharacterSystem, CreateGroupSystem,
                  DisbandGroupSystem, SendGroupSystem, RecallGroupSystem, ObserveGroupSystem, ManualCommandSystem,
                  **ItemCommandSystem, SetItemLockSystem, UnloadInventorySystem, SetSkillBarSlotSystem, SellItemSystem,
                  BuyItemSystem, EnhanceItemSystem, AttachItemInstanceSystem, DismantleItemSystem, CraftItemSystem,
                  SetHealThresholdSystem, LearnSkillSystem, BuybackItemSystem, TakeQuestSystem, AbandonQuestSystem, TurnInQuestSystem**
SimInputGroup     unchanged
SimActionGroup    unchanged (SkillExecutionSystem consumes items from Task 11)
SimResolveGroup   ApplyEffectSystem, **ApplyPermanentStatsSystem**, RecalculateStatsSystem, ApplyDamageSystem (+ heals), DeathSystem
SimRewardGroup    KillRewardSystem, **QuestProgressSystem** (before EnemyDeathSystem), LootDropSystem, EnemyDeathSystem, ...,
                  **ReenterLocationSystem** (Task 20; any order in the group)
```

Each new command system is `[UpdateAfter]` the one listed before it.

---

### Task 1: Equipment content and ranks

**Files:**
- Create: `Sim/Content/EquipmentSlotKind.cs`, `EquipmentType.cs`; `Sim/Items/EquipmentFit.cs`
- Modify: `Sim/Content/ContentDefinitions.cs`, `ContentBlob.cs`, `ContentBlobBuilder.cs`; `Sim/Stats/StatModifier.cs`
- Modify: `Authoring/ContentAssets/ItemAsset.cs`, `Authoring/ContentAssetConverter.cs`
- Modify: `Tests/EditMode/Support/TestContent.cs`; `Tests/EditMode/Authoring/ContentAssetConverterTests.cs` (the sword asset gets `Equipment = OneHandedWeapon`)
- Test: `Tests/EditMode/Content/ItemContentTests.cs`

**Interfaces:**
- Produces:
  - `enum EquipmentSlotKind { None = 0, MainHand = 10, OffHand = 20, Helmet = 30, Armor = 40, Gloves = 50, Boots = 60, Ring = 70, Earring = 80, Necklace = 90 }` — a place on the character.
  - `enum EquipmentType { None = 0, OneHandedWeapon = 10, TwoHandedWeapon = 20, Shield = 30, Helmet = 40, Armor = 50, Gloves = 60, Boots = 70, Ring = 80, Earring = 90, Necklace = 100 }` — what an item is; Task 3 maps types to slot kinds.
  - `StatModifier` gains `ContentId SourceItemId` (none except on modifiers that come from an item).
  - `ItemDefinition` gains `EquipmentType Equipment; int Rank; List<StatModifier> Modifiers`. `ItemBlob` gains `EquipmentType Equipment; int Rank; BlobArray<StatModifier> Modifiers` (built with `SourceItemId` = the item's id, like effect modifiers get `SourceEffectId`).
  - Builder validation (`ArgumentOutOfRangeException`, message contains the key): an `Equipment` item needs `Equipment != None` and `MaxStack == 1`; any other kind needs `Equipment == None` and no modifiers; `MaxStack >= 1` for all; `Rank >= 0`, and `Rank > 0` only on main-slot equipment.
  - `struct EquipmentFit { bool IsMain(EquipmentType type); }` — weapons, shield, helmet, armor, gloves, boots; a `default(EquipmentFit)` is enough to call it (as `CollisionLayers`). Task 3 adds `Fits`, Task 8 `ScrollCategoryOf`.
  - `ItemAsset` gains `EquipmentType Equipment`, `int Rank` and `List<StatModifierEntry> Modifiers` (the existing serializable row from `EffectAsset`); the converter maps them.
  - `TestContent` items (Plan 01 items keep their keys and kinds), all `Equipment` kind with MaxStack 1: rank 0 — `rusty_sword` one-handed, Attack +3 flat; `wooden_shield` shield, Defense +2 flat; `leather_cap` helmet, Defense +1 flat and MaxHp +5 flat. Rank 1 — `iron_sword` one-handed, Attack +6 flat; `iron_helmet` helmet, Defense +3 flat; `great_axe` two-handed, Attack +10 flat; `long_sword` one-handed, Attack +8 flat (crafted in Task 10). No rank — `copper_ring` ring, Attack +10 percent.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Build_EquipmentKeepsTypeRankAndTaggedModifiers()
{
    using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
    ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("iron_sword"))];
    Assert.That(sword.Equipment, Is.EqualTo(EquipmentType.OneHandedWeapon));
    Assert.That(sword.Rank, Is.EqualTo(1));
    Assert.That(sword.Modifiers[0].Stat, Is.EqualTo(StatType.Attack));
    Assert.That(sword.Modifiers[0].Flat, Is.EqualTo(6));
    Assert.That(sword.Modifiers[0].SourceItemId, Is.EqualTo(new ContentId("iron_sword")));
}
[Test] public void Build_EquipmentWithoutType_Throws() { /* rusty_sword.Equipment = None → ArgumentOutOfRangeException containing "rusty_sword" */ }
[Test] public void Build_ResourceWithType_Throws() { /* rat_tail.Equipment = Ring → throws containing "rat_tail" */ }
[Test] public void Build_StackedEquipment_Throws() { /* leather_cap.MaxStack = 2 → throws containing "leather_cap" */ }
[Test] public void Build_RankedJewelry_Throws() { /* copper_ring.Rank = 1 → throws containing "copper_ring" */ }
[Test] public void EquipmentFit_IsMain() { /* weapons, shield, helmet, armor, gloves, boots yes; ring, earring, necklace no */ }
// ContentAssetConverterTests
[Test] public void Convert_ItemTypeRankAndModifiers() { /* ItemAsset "cap" Equipment Helmet, Rank 1, one modifier Defense +1 → definition Equipment Helmet, Rank 1, Modifiers[0].Flat 1 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL (compile).
- [ ] **Step 3: Implement** the Interfaces.
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS (Plan 01 tests unaffected).
- [ ] **Step 5: Commit** `feat(sim): equipment types, ranks and item stat modifiers in content`

---

### Task 2: Character equipment and equipment stats

**Files:**
- Create: `Sim/Items/EquipmentComponents.cs`, `Sim/Items/ApplyPermanentStatsSystem.cs`, `Sim/Roster/CharacterFactory.cs`
- Modify: `Sim/Roster/HireCharacterSystem.cs` (creates characters through `CharacterFactory`), `Sim/Stats/StatModifierEditor.cs`
- Modify: `SimTestWorld` — `void Equip(Entity character, string itemKey, int slot)` (writes the `EquipmentSlot` at that layout index directly and enables `PermanentStatsChanged`; a setup shortcut, Task 4 adds real moves)
- Test: `Tests/EditMode/Items/EquipmentTests.cs`

**Interfaces:**
- Consumes: `ItemBlob.Modifiers`, `StatModifier.SourceItemId` (Task 1); `StatsDirty`, `RecalculateStatsSystem` (Plan 01).
- Produces:
  - `struct EquipmentSlot : IBufferElementData { EquipmentSlotKind Kind; ContentId ItemId; Entity Instance; bool IsEmpty => ItemId.IsNone; }` — `[InternalBufferCapacity(0)]`; one element per layout entry (Global Constraints), so the element index is the slot index and two elements may share a kind (rings, earrings).
  - `struct PermanentStatsChanged : IComponentData, IEnableableComponent {}` — enabled by anything that changes a character's permanent stat sources: its equipment, an equipped item's upgrades, and from Task 12 its passive skills.
  - `struct CharacterFactory { CharacterFactory(EntityCommandBuffer commands); Entity Create(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, in StatBlock baseStats, in SimConfig config); }` — records exactly what `HireCharacterSystem` created in Plan 01 (level 1, pool, empty inventory, skill bar from class skills) plus the `EquipmentSlot` buffer (one empty slot per entry of `EquipmentLayout`) and `PermanentStatsChanged` (disabled). Reused by the save loader (Task 20).
  - `struct EquipmentLayout { int Count; EquipmentSlotKind KindAt(int index); }` — the 11-slot table of Global Constraints (a `switch`, Burst-friendly, no static data); `default(EquipmentLayout)` is enough to call it. Appending is the only allowed change.
  - `StatModifierEditor.RemovePermanentModifiers()` — drops modifiers with `SourceItemId` set (Task 12 adds `SourceSkillId`). `RemoveEffectModifiers` is unchanged and keeps these modifiers (their `SourceEffectId` is none), so recall and death keep equipment and passive bonuses.
  - `partial struct ApplyPermanentStatsSystem : ISystem` — `SimResolveGroup`, `[UpdateAfter(typeof(ApplyEffectSystem))]`, `[UpdateBefore(typeof(RecalculateStatsSystem))]`; `IJobEntity` + `ScheduleParallel` over characters with enabled `PermanentStatsChanged`: `RemovePermanentModifiers`, then append the blob modifiers of every non-empty slot's item (slot order; an item missing from content adds nothing), enable `StatsDirty`, disable `PermanentStatsChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_HasElevenEmptySlotsInLayoutOrder() { /* kinds == MainHand, OffHand, Helmet, Armor, Gloves, Boots, Ring, Ring, Earring, Earring, Necklace; all empty; PermanentStatsChanged disabled */ }
[Test] public void EquipSword_AddsAttack()
{
    using var sim = new SimTestWorld();
    var hero = sim.Hire("a", "warrior");
    sim.Equip(hero, "rusty_sword", 0);
    sim.Tick();
    Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(15));
    Assert.That(sim.EntityManager.IsComponentEnabled<PermanentStatsChanged>(hero), Is.False);
}
[Test] public void PercentRing_Applies() { /* copper_ring in slot 6 → Attack 12 * 110 / 100 = 13 */ }
[Test] public void TwoRings_StackPercent() { /* copper_ring in slots 6 and 7 → Attack 12 * 120 / 100 = 14 */ }
[Test] public void SwordAndCap_StackModifiers() { /* → Attack 15, Defense 5, MaxHp 105 */ }
[Test] public void Unequip_RestoresBaseStats() { /* equip sword, tick, clear slot 0 + enable PermanentStatsChanged, tick → Attack 12 */ }
[Test] public void Recall_KeepsEquipmentBonus() { /* equip, send to arena, recall → Attack 15 */ }
[Test] public void EquipmentChange_KeepsActiveEffect() { /* in arena with battle_cry_fx active, equip sword → Attack (12 + 3) * 120 / 100 = 18 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Items|Pit.Tests.Roster"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): character equipment slots and equipment stats`

---

### Task 3: Unlimited stash and item containers

**Files:**
- Create: `Sim/Items/SharedStash.cs`, `ContainerKind.cs`, `ItemContainerRef.cs`, `ItemStack.cs`, `ItemContainers.cs`; `Sim/Core/PlayerStateBootstrapSystem.cs`
- Modify: `Sim/Items/InventorySlot.cs`, `InventoryEditor.cs`, `EquipmentFit.cs`
- Modify: `SimTestWorld` — `Entity Stash`, `void Give(Entity owner, string itemKey, int count)` (adds through the owner's `InventoryEditor`, asserts all fit), `ItemContainerRef InventoryOf(Entity owner)`, `ItemContainerRef EquipmentOf(Entity character)`, `ItemContainers CreateItemContainers()` (built from lookups of the never-updating `LookupSourceSystem`, like `GetLookup<T>`; add `GetBufferLookup<T>()` next to it)
- Test: `Tests/EditMode/Items/ContainerTests.cs`

**Interfaces:**
- Produces:
  - `InventorySlot` gains `Entity Instance` (`Entity.Null` for stacks and fresh equipment) and `bool IsLocked`.
  - `struct SharedStash : IComponentData {}` — tag on the stash singleton entity, whose `InventorySlot` buffer starts empty and grows.
  - `partial struct PlayerStateBootstrapSystem : ISystem` — `SimCommandGroup`, after `LocationBootstrapSystem`; while no `SharedStash` exists, creates it (Task 14 adds the quest log here, Task 15 the active character limit).
  - `EquipmentFit.Fits(EquipmentType type, EquipmentSlotKind slot)` — one-handed weapon → main or off hand; two-handed weapon → main hand; shield → off hand; every other type → the slot kind of the same name.
  - `enum ContainerKind { Inventory = 0, Equipment = 10 }`; `struct ItemContainerRef : IEquatable<ItemContainerRef> { Entity Owner; ContainerKind Kind; }` — `Inventory` is the owner's `InventorySlot` buffer (a character or the stash), `Equipment` is a character's `EquipmentSlot` buffer.
  - `struct ItemStack { ContentId ItemId; int Count; Entity Instance; bool IsLocked; bool IsEmpty => ItemId.IsNone; }` — what one slot holds, whatever the container; a filled equipment slot reads as `Count = 1`, `IsLocked = false`, and writing a stack into an equipment slot drops its lock.
  - `struct ItemContainers { ItemContainers(BufferLookup<InventorySlot> inventories, BufferLookup<EquipmentSlot> equipment, ComponentLookup<SharedStash> stashes, ComponentLookup<GroupMember> groupMembers, ComponentLookup<Group> groups); bool Exists(in ItemContainerRef container); bool IsUnlimited(in ItemContainerRef container); int SlotCount(in ItemContainerRef container); ItemStack Get(in ItemContainerRef container, int slot); void Set(in ItemContainerRef container, int slot, in ItemStack stack); InventoryEditor GetInventory(in ItemContainerRef container, BlobAssetReference<ContentBlob> content); bool Accepts(in ItemContainerRef container, int slot, in ItemStack stack, BlobAssetReference<ContentBlob> content); bool IsInHub(in ItemContainerRef container); }`
    - The stash is unlimited: `SlotCount` is its length + 1 (the next free slot), `Set` at index == length appends, and trailing empty slots are trimmed after every `Set`, so indices of filled slots never shift.
    - `Accepts`: an empty stack always; inventory slots take any known item; an equipment slot takes only an `Equipment` item that `EquipmentFit.Fits` the slot's kind.
    - `IsInHub`: the stash always; a character when `GroupMember.Group` is null or its `Group.Location` is null.
  - `InventoryEditor` gains a constructor `InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content, bool isUnlimited)` (the old one means `false`); an unlimited editor appends slots when the existing ones are full. New methods: `int CalculateCapacity(ContentId itemId)` (how many more fit: free space in its stacks plus `MaxStack` per empty slot; `int.MaxValue` when unlimited), `int TryRemove(ContentId itemId, int count)` (takes from stacks in descending slot order so the first stacks stay full; returns how many were removed; emptied slots are cleared) and `bool TryPlace(in ItemStack stack)` (an instanced or non-stackable stack goes whole to the first empty slot; a stackable one goes through `TryAdd` and only when all of it fits; keeps the instance and lock). `TryAdd` and `CountOf` behave as before for limited inventories.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Bootstrap_CreatesEmptyStash() { /* after 1 tick: one SharedStash entity with an empty buffer */ }
[Test] public void Stash_GrowsWithoutLimit() { /* Give the stash 500 caps → 500 slots, capacity still int.MaxValue */ }
[Test] public void Stash_RemovingTrailingItemTrims() { /* stash with caps in slots 0..2, Set slot 2 empty → length 2; Set slot 0 empty → length 2 (hole kept) */ }
[Test] public void Capacity_CountsStacksAndEmptySlots() { /* 2-slot inventory, rat_tail 98 in slot 0 → capacity(rat_tail) 100, capacity(rusty_sword) 1 */ }
[Test] public void TryRemove_TakesFromLastStackFirst() { /* tail 99 + 4 → remove 10 → slot 1 empty, slot 0 93, returns 10 */ }
[Test] public void TryRemove_MoreThanHeld_RemovesAll() { /* 5 held, remove 8 → returns 5, empty */ }
[Test] public void TryPlace_InstanceTakesEmptySlot() { /* stack with a marker Instance → first empty slot, Instance kept; a full limited inventory → false */ }
[Test] public void EquipmentFit_HandsRules() { /* one-handed: MainHand yes, OffHand yes; two-handed: MainHand yes, OffHand no; shield: OffHand only; ring: Ring only */ }
[Test] public void Equipment_AcceptsOnlyFittingItems() { /* ring slot 7: copper_ring yes, cap no, rat_tail no; inventory: all */ }
[Test] public void IsInHub_PoolAndStashYes_LocationNo() { /* pool hero true, stash true, hero sent to arena false, after recall true */ }
[Test] public void GetSet_RoundTripsBothKinds() { /* Set sword into slot 0 and a locked tail ×3 into inventory slot 2 → Get returns them; equipment Count reads 1, IsLocked false */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): unlimited shared stash and item container access`

---

### Task 4: Moving items (drag & drop, equip, unequip, hands)

**Files:**
- Create: `Sim/Items/ItemRequests.cs`, `Sim/Items/ItemCommandSystem.cs`
- Modify: `SimTestWorld` — `void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count = 0)` (request + tick)
- Test: `Tests/EditMode/Items/ItemCommandTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `EquipmentFit`, `InventoryEditor` (Task 3), `PermanentStatsChanged` (Task 2), `CommandRejections` (Plan 01).
- Produces:
  - `struct MoveItemRequest : IComponentData { ItemContainerRef From; int FromSlot; ItemContainerRef To; int ToSlot /* -1 = automatic */; int Count /* 0 = the whole stack */; }`
  - `partial struct ItemCommandSystem : ISystem` — `SimCommandGroup`, after `ManualCommandSystem`; main thread, Temp ECB; requests ordered by (From owner `PersistentId`, From kind, FromSlot, To owner `PersistentId`, To kind, ToSlot, Count). Rules, the first failing one rejects (reason in the event) and leaves every container as it was:
    1. Both containers exist, `FromSlot` is in range and not empty, `1 <= Count <= stack count` after resolving 0.
    2. Different owners → the target container `IsInHub` (the stash always is, so anything can be moved into it from a location; Global Constraints). An Equipment target needs the source to be the same character's inventory or equipment.
    3. `ToSlot == -1`: Equipment target → the first empty slot the item fits, else the first slot it fits (non-equipment items are rejected); Inventory target → stackables go through `TryAdd` semantics (partial is fine, nothing fitting rejects), equipment goes to the first empty slot.
    4. Same container and slot → nothing happens, no rejection.
    5. Inventory target: it must `Accepts` the item. Empty → move `Count` (a split leaves the rest; both parts keep the lock). Same stackable item, no instances → merge up to `MaxStack`; the target keeps its own lock; the rest stays inside one container and goes into the target's free room (step 3) from another container. Otherwise → inside one container: swap, only when the whole stack moves; from another container (also from equipment): automatic placement into the target (step 3), never a swap.
    6. Equipment target (the whole stack always moves): the slot must `Accepts` the item. The items it displaces are the slot's current item, plus the off-hand item when a two-handed weapon goes to the main hand, plus the main-hand item when it is a two-handed weapon and something goes to the off hand. The first displaced item takes the source slot if the source `Accepts` it; the rest go to the source container by automatic placement (step 3). If any displaced item has nowhere to go, the move is rejected.
    7. Instances and locks travel with their stack (an equipped item loses its lock). A change to an `Equipment` container enables its owner's `PermanentStatsChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Move_ToEmptySlot() { /* tail ×5 slot 0 → slot 4: slot 4 has 5, slot 0 empty */ }
[Test] public void Move_PartialSplitsStack() { /* tail ×5, count 2 → slot 0 has 3, slot 4 has 2 */ }
[Test] public void Move_MergeRespectsMaxStack() { /* slot 0 tail 98, slot 1 tail 5, move 1 → 0: slot 0 99, slot 1 4 */ }
[Test] public void Move_DifferentItems_Swap() { /* sword slot 0, tail slot 1, move 0 → 1: swapped */ }
[Test] public void Move_LockTravelsWithStack() { /* locked tail slot 0 → slot 4: slot 4 locked */ }
[Test] public void Equip_AutoSlot_AddsAttack() { /* sword in inventory, move to Equipment with ToSlot -1 → MainHand holds it, Attack 15 after the tick */ }
[Test] public void Equip_SecondOneHanded_GoesToOffHand() { /* two rusty_swords equipped with ToSlot -1 → MainHand and OffHand, Attack 18 */ }
[Test] public void Equip_SecondRing_GoesToSecondRingSlot() { }
[Test] public void Equip_ShieldIntoMainHand_Rejected() { }
[Test] public void TwoHanded_DisplacesBothHands() { /* sword + shield equipped, great_axe in inventory slot 5 → axe in MainHand, OffHand empty, sword in slot 5, shield in the first empty slot; Attack 22, Defense 4 */ }
[Test] public void OffHandItem_DisplacesTwoHanded() { /* great_axe equipped, equip shield into OffHand → axe back in the shield's old slot */ }
[Test] public void TwoHanded_OffHandBusy_FullInventory_Rejected()
{
    // sword + shield equipped, inventory: great_axe in slot 0 and 19 caps (full)
    // → moving the axe to MainHand needs room for the sword and the shield; only one slot frees up → rejected,
    //   sword and shield still equipped, axe in slot 0, Attack 15, Defense 6
}
[Test] public void Unequip_IntoFullInventory_RejectedNothingLost() { /* 20 swords in the inventory, sword equipped; move MainHand → Inventory ToSlot -1 → rejected, 20 + 1 swords, Attack 15 */ }
[Test] public void ToStash_FromCharacterInLocation_Allowed() { /* hero in arena, move tail → stash → moved */ }
[Test] public void FromStash_ToCharacterInLocation_Rejected() { /* hero in arena, stash tail → hero → rejected; after recall → moved */ }
[Test] public void EquipInLocation_Allowed() { /* hero in arena equips a sword from its own inventory → equipped */ }
[Test] public void Move_KeepsInstance() { /* slot with a marker Instance entity moved to the stash → the stash slot has the same Instance */ }
[Test] public void Unequip_OntoInventoryItem_JustUnequips() { /* sword equipped, dropped onto an iron_sword in inventory slot 0 → sword in the first free slot, nothing equipped */ }
[Test] public void DropOntoOtherContainersItem_NoSwap_GoesIntoFreeRoom() { /* hero in arena drops a sword onto the stash's tail → sword in the stash's free slot, nothing comes back */ }
[Test] public void DropPartOntoOtherContainersItem_GoesIntoFreeRoom() { /* 3 of 7 tails dropped onto the stash's sword → 3 tails in a free stash slot, 4 stay */ }
[Test] public void DropOntoOtherContainersSameStack_MergesRestIntoFreeRoom() { /* 10 tails onto the stash's 95 → 99 + 6 */ }
[Test] public void DropOntoOtherInventoryFull_Rejected() { }
[Test] public void Unequip_OntoItemOfFullInventory_Rejected() { }
[Test] public void GiveToOtherCharactersInventory_InHub_Allowed() { }
[Test] public void EquipFromStash_Rejected() { }
[Test] public void EquipFromOtherCharacter_Rejected() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.ItemCommandTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests.Items` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item moves between inventory, equipment and stash`

---

### Task 5: Item locks and unloading the inventory to the stash

**Files:**
- Create: `Sim/Items/SetItemLockSystem.cs`, `Sim/Items/UnloadInventorySystem.cs`
- Modify: `Sim/Items/ItemRequests.cs` (+ `SetItemLockRequest`, `UnloadInventoryRequest`); `SimTestWorld` — `SetItemLock(ItemContainerRef container, int slot, bool isLocked)`, `Unload(Entity character)`
- Test: `Tests/EditMode/Items/UnloadTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor.TryPlace` (Task 3).
- Produces:
  - `struct SetItemLockRequest : IComponentData { ItemContainerRef Container; int Slot; bool IsLocked; }` — `SetItemLockSystem`, after `ItemCommandSystem`; an `Inventory` container (a character or the stash), slot in range and not empty, allowed anywhere; otherwise rejected.
  - `struct UnloadInventoryRequest : IComponentData { Entity Character; }` — the UI's quick unload button. `UnloadInventorySystem`, after `SetItemLockSystem`; rejects a non-character; otherwise moves every non-empty, unlocked inventory slot of the character to the stash in slot order with `TryPlace` (stackables merge into existing stash stacks, instanced and equipment items take the first empty stash slot) and clears it. Allowed anywhere, also in a location; equipment and locked slots stay.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Lock_SetsAndClears() { /* lock slot 2 → IsLocked; unlock → not */ }
[Test] public void Lock_EmptyOrEquipmentSlot_Rejected() { }
[Test] public void Unload_MovesUnlockedOnly()
{
    // hero inventory: tail ×5 (slot 0), a locked rusty_sword (slot 1), cap (slot 3); the stash already has tail ×10 in slot 0
    // → stash: tail 15 in slot 0, cap in slot 1; the hero keeps only the locked sword in slot 1
}
[Test] public void Unload_InLocation_Allowed() { /* hero fighting in arena → unloaded, still in arena */ }
[Test] public void Unload_KeepsEquipment() { /* equipped sword stays, Attack 15 */ }
[Test] public void Unload_KeepsInstances() { /* inventory slot with a marker Instance → the stash slot has the same Instance */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.UnloadTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests.Items` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item locks and unloading the inventory to the stash`

---

### Task 6: Economy rules, starter classes, free first hire and hiring cost

**Files:**
- Create: `Sim/Economy/EconomyRules.cs`
- Modify: `Sim/Locations/LocationBootstrapSystem.cs` (wallet starts with `StartingGold`; `RequireForUpdate<EconomyRules>`), `Sim/Roster/HireCharacterSystem.cs` (`RequireForUpdate<PlayerWallet>` and `<EconomyRules>`; the wallet exists from the first tick because `LocationBootstrapSystem` runs earlier in the same group)
- Modify: content model (`ClassDefinition.IsStarter` → `ClassBlob.IsStarter`), `ClassAsset` (+ `IsStarter`), converter; `TestContent` (`warrior` is a starter; new test class `cleric`, a copy of the warrior that is not)
- Modify: `TestConfig.CreateEconomyRules()`; `SimTestWorld` creates it and gains `void SetSingleton<T>(T value) where T : unmanaged, IComponentData` (replaces a singleton, used before the first tick) and `long Gold { get; set; }` (the wallet)
- Modify: `Authoring/SimConfigAuthoring.cs` (economy fields with the Global Constraints defaults, `ItemAsset Crystal`, `CreateEconomyRules()`, baked onto the config entity) and the shipped `warrior` asset (`IsStarter`), so the game scene keeps bootstrapping and hiring after this task; Task 22 only assigns the crystal asset
- Test: `Tests/EditMode/Economy/EconomyTests.cs`

**Interfaces:**
- Produces:
  - `struct EconomyRules : IComponentData { long StartingGold; int HireCost; int FreeHires; int SellPricePercent; ContentId CrystalItemId; int CrystalValue; int CalculateHireCost(int hiredCount) /* hiredCount < FreeHires ? 0 : HireCost */; long CalculateSellPrice(int price, int count) /* (long)price * count * SellPricePercent / 100 */; int CalculateCrystalYield(int price) /* price / CrystalValue */; }` (singleton; TestConfig: `CrystalItemId = crystal`, the item arrives in Task 8). A cost that changes with progress later is a change inside `CalculateHireCost`.
  - `HireCharacterSystem`: `hiredCount` = characters that exist (characters are never destroyed) plus those hired earlier in this update; the first character (`hiredCount == 0`) must be of a starter class, else `CommandRejectedEvent` ("Only a starter class can be the first character."); wallet gold `< CalculateHireCost(hiredCount)` → rejected ("Not enough gold."); otherwise pay and hire.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Wallet_StartsWithStartingGold() { /* SetSingleton(economy with StartingGold 70), Tick → Gold 70 */ }
[Test] public void FirstHire_FreeWithNoGold() { /* StartingGold 0, HireCost 1000, FreeHires 1 → first Hire succeeds, Gold 0 */ }
[Test] public void SecondHire_NotEnoughGold_Rejected() { /* Gold 999 → a second Hire → Entity.Null, one rejection, Gold 999 */ }
[Test] public void SecondHire_PaysCost() { /* Gold 1200 after the first hire → second hire, Gold 200 */ }
[Test] public void SellPrice_PercentOfTotal() => Assert.That(Rules().CalculateSellPrice(40, 3), Is.EqualTo(30));
[Test] public void SellPrice_RoundsDown() => Assert.That(Rules().CalculateSellPrice(3, 1), Is.EqualTo(0));
[Test] public void CrystalYield_FollowsPrice() { /* CrystalValue 500: 1500 → 3, 499 → 0 */ }
[Test] public void FirstHire_NonStarterClass_Rejected() { /* Hire cleric first → rejected; warrior first, then cleric → both hired */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Economy` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS (TestConfig hiring is free).
- [ ] **Step 5: Commit** `feat(sim): economy rules, starter classes and hiring cost`

---

### Task 7: Shop: buying and selling

**Files:**
- Create: `Sim/Economy/ShopRequests.cs`, `BuyItemSystem.cs`, `SellItemSystem.cs`; `Authoring/ContentAssets/ShopAsset.cs`
- Modify: content model (definitions, blob, builder), `ItemAsset` (+ `Price`, `IsSellable`), converter; `TestContent`
- Modify: `SimTestWorld` — `Buy(string shopKey, string itemKey, int count, ItemContainerRef target)`, `Sell(int slot, string itemKey, int count = 0)` (a stash slot)
- Test: `Tests/EditMode/Economy/ShopTests.cs`

**Interfaces:**
- Consumes: `EconomyRules`, `PlayerWallet`, `ItemContainers` (`GetInventory`, `IsInHub`), `InventoryEditor.CalculateCapacity/TryAdd/TryRemove`.
- Produces:
  - `ItemDefinition.Price` / `ItemBlob.Price` (`int >= 0`, the base price, set for every item) and `ItemDefinition.IsSellable` / `ItemBlob.IsSellable` (default `true`). `ShopDefinition { string Key; List<string> Items; }` → `ShopBlob { ContentId Id; BlobArray<ContentId> ItemIds; bool Sells(ContentId itemId); }`, `ContentBlob.Shops` + `FindShop`; unknown item keys throw `KeyNotFoundException`; a negative price, an item listed twice in a shop or a shop item without a price (a free one would let one request fill the unlimited stash without end) throws `ArgumentOutOfRangeException`. `ShopAsset { List<ItemAsset> Items; }`. The shop lists its goods explicitly; the UI groups them by rank.
  - `TestContent` prices: `rat_tail` 4, `rusty_sword` 300, `wooden_shield` 250, `leather_cap` 250, `iron_sword` 1500, `iron_helmet` 1200, `great_axe` 3000, `long_sword` 4000, `copper_ring` 800 (not sellable); new item `rage_potion` (Consumable, MaxStack 20, price 50; its use skill arrives in Task 11); shop `general_store` sells the starting rank (`rusty_sword`, `wooden_shield`, `leather_cap`), the weakest rank 1 items (`iron_sword`, `iron_helmet`) and `rage_potion`. `great_axe`, `long_sword` and `copper_ring` are not sold.
  - `struct BuyItemRequest : IComponentData { ContentId ShopId; ContentId ItemId; int Count; ItemContainerRef Target; }`, `struct SellItemRequest : IComponentData { int Slot /* a stash slot */; ContentId ItemId /* the item the player saw there; a slot refilled by earlier commands in the tick is rejected, since a sale can't be undone */; int Count /* 0 = whole stack */; }`
  - `partial struct SellItemSystem : ISystem` — after `SetSkillBarSlotSystem` (Task 11; until then after `UnloadInventorySystem`); sells from the stash only (Yura), so it works anytime: slot not empty, not locked and holding `ItemId`, the item `IsSellable`, valid count → remove, `Gold += CalculateSellPrice(Price, count)`; requests in slot, item, then count order.
  - `partial struct BuyItemSystem : ISystem` — after `SellItemSystem`; known shop that `Sells` the item, `Count >= 1`, target is an `Inventory` container in the hub, `Gold >= Price * Count`, `CalculateCapacity >= Count` (always true for the stash) → subtract gold, `TryAdd`. Any failure rejects with gold and containers untouched.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Buy_IntoStash_TakesGold() { /* Gold 250, buy 2 rage_potion into the stash → Gold 150, stash has 2 */ }
[Test] public void Buy_IntoPoolCharacter() { /* buy rusty_sword into a pool hero's inventory → slot 0 sword, Instance Null */ }
[Test] public void Buy_NotEnoughGold_Rejected() { /* Gold 299, buy rusty_sword → rejected, Gold 299, stash empty */ }
[Test] public void Buy_IntoFullInventory_RejectedGoldKept() { /* hero inventory full of caps, Gold 1000, buy sword into it → rejected, Gold 1000 */ }
[Test] public void Buy_NotSoldHere_Rejected() { /* great_axe and copper_ring → rejected */ }
[Test] public void Buy_IntoEquipmentOrLocation_Rejected() { /* target Equipment → rejected; hero in arena as target → rejected */ }
[Test] public void Sell_StackGivesGold() { /* 10 rat_tail in the stash, sell all → 10 gold, stash empty */ }
[Test] public void Sell_Partial() { /* sell 4 of 10 → 4 gold, 6 left */ }
[Test] public void Sell_RankedItem_QuarterOfPrice() { /* iron_sword in the stash → 375 gold */ }
[Test] public void Sell_NotSellable_Rejected() { /* copper_ring → rejected, kept */ }
[Test] public void Sell_LockedOrEmpty_Rejected() { /* locked tail → rejected, kept; an empty slot → rejected */ }
[Test] public void Sell_TooMany_Rejected() { }
[Test] public void Sell_NegativeCount_Rejected() { }
[Test] public void Sell_StashSlots_KeepIndices() { /* selling a middle slot keeps later indices; trailing empties are trimmed */ }
[Test] public void Sell_SlotNoLongerHoldsItem_Rejected() { }
[Test] public void Sell_SeveralInOneTick_SlotThenCountOrder() { }
[Test] public void SellThenBuy_InOneTick_SaleFundsPurchase() { }
[Test] public void Sell_WhileGroupInLocation_Allowed() { /* the stash is always in the hub */ }
[Test] public void Build_ShopWithUnknownItem_Throws() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Economy|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): shop with buying and selling`

---

### Task 8: Item instances and scroll enhancement

**Files:**
- Create: `Sim/Content/ScrollCategory.cs`, `ScrollType.cs`; `Sim/Items/ItemInstanceComponents.cs`, `ItemInstanceFactory.cs`, `EnhancementRules.cs`, `EnhanceItemSystem.cs`, `AttachItemInstanceSystem.cs`, `ItemEvents.cs`
- Modify: `Sim/Content/ItemKind.cs` (+ `Scroll = 30`), `EquipmentFit` (+ `ScrollCategoryOf`), content model, `ItemAsset`, converter, `TestContent`; `Sim/Items/ItemRequests.cs` (+ `EnhanceItemRequest`), `ApplyPermanentStatsSystem` (enhancement bonus), `Sim/Economy/SellItemSystem.cs` (destroys the sold instance); `TestConfig.CreateEnhancementRules()` + `SimTestWorld` singleton and helper `Enhance(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot)`
- Test: `Tests/EditMode/Items/EnhancementTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor`, `EquipmentFit`, `SimRandom`, `PersistentIdAllocator`, `SharedStash`.
- Produces:
  - `enum ScrollCategory { None = 0, Weapon = 10, Armor = 20 }`, `enum ScrollType { Normal = 0, Stable = 10 }`. `EquipmentFit.ScrollCategoryOf(EquipmentType type)`: weapons → `Weapon`; shield, helmet, armor, gloves, boots → `Armor`; jewelry → `None`.
  - Content, items that can be enhanced: `ItemDefinition.MaxEnhancementLevel` (0 = cannot be enhanced), `List<StatModifier> EnhancementModifiers` (added once per level, tagged with `SourceItemId`). Scrolls: `ItemKind.Scroll` with `ItemDefinition.ScrollCategory`, `ScrollType` and `Rank`. Blob mirrors them. Builder: `MaxEnhancementLevel > 0` needs main-slot equipment with `Rank >= 1` and enhancement modifiers; a `Scroll` needs `ScrollCategory != None` and `Rank >= 1`; other kinds have none of these. `ItemAsset` gets all of these.
  - `TestContent`: `iron_sword` max 10, per level Attack +1; `iron_helmet` max 5, per level MaxHp +5; `great_axe` max 10, per level Attack +2; `long_sword` max 10, per level Attack +2; the other equipment max 0. New items: `crystal` (Resource, MaxStack 999, price 500), rank 1 scrolls `weapon_scroll` (Weapon, Normal, MaxStack 99, price 300), `stable_weapon_scroll` (Weapon, Stable, MaxStack 99, price 3000), `armor_scroll` (Armor, Normal, MaxStack 99, price 250); `general_store` also sells the three scrolls.
  - `struct ItemInstance : IComponentData { ContentId ItemId; }`, `struct Enhancement : IComponentData { int Level; }`, `struct PendingItemInstance : IComponentData { ItemContainerRef Container; int Slot; }`.
  - `struct ItemInstanceFactory { ItemInstanceFactory(EntityCommandBuffer commands); Entity Create(ContentId itemId, ulong persistentId, int enhancementLevel); }` — `ItemInstance`, `PersistentId`, `Enhancement`.
  - `struct EnhancementRules : IComponentData { FixedList128Bytes<int> SuccessChancePermille /* index = current level */; int CalculateSuccessChancePermille(int level) /* level < Length ? SuccessChancePermille[level] : 0 */; }` — one table for every main slot (Global Constraints).
  - `struct EnhanceItemRequest : IComponentData { ItemContainerRef Container; int Slot; ItemContainerRef ScrollContainer; int ScrollSlot; }` (the UI drops a scroll on an item); `enum EnhanceOutcome { Succeeded = 0, Failed = 10, Destroyed = 20 }`; `struct ItemEnhancedEvent : IComponentData { ItemContainerRef Container; int Slot; ContentId ItemId; int Level; EnhanceOutcome Outcome; int CrystalCount; }` (+ `SimEvent`).
  - `partial struct EnhanceItemSystem : ISystem` — after `BuyItemSystem`. Checks: both containers in the hub; the item has `MaxEnhancementLevel > 0`, its level is below it and the chance for its level is above 0 (a certain failure would only burn the scroll and, with a normal one, the item); the scroll slot holds a `Scroll` whose rank equals the item's rank and whose category equals `ScrollCategoryOf(item.Equipment)`; no other request this tick already touched this fresh slot (its instance is still pending) → otherwise reject, nothing used. Then remove one scroll and roll `SimRandom.RollPermille(CalculateSuccessChancePermille(level))`:
    - success: an existing instance's `Enhancement.Level++`; a fresh item gets `ItemInstanceFactory.Create(itemId, allocator.Allocate(), 1)` plus `PendingItemInstance { Container, Slot }`.
    - failure with a stable scroll: nothing else changes.
    - failure with a normal scroll: the slot is cleared, its instance (if any) destroyed, `EconomyRules.CalculateCrystalYield(Price)` crystals added to the stash (none for a cheap item).
    - emits `ItemEnhancedEvent`; an equipment container enables `PermanentStatsChanged`.
  - `partial struct AttachItemInstanceSystem : ISystem` — right after `EnhanceItemSystem`; for each `PendingItemInstance`: if the slot still holds that item with no instance → set `Instance`, else destroy the orphan; remove `PendingItemInstance`. (A command buffer entity is only real after playback, so the slot is filled one system later; guidelines 4.3.)
  - `ApplyPermanentStatsSystem` adds `EnhancementModifiers` × `Enhancement.Level` (Flat and Percent multiplied; `ComponentLookup<Enhancement>.TryGetComponent` gives 0 for a fresh item).
  - `SellItemSystem` destroys the sold stack's instance.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Rules_ChanceByLevel() { /* default table: 0 → 1000, 3 → 1000, 4 → 600, 5 → 600, 6 → 400, 7 → 400, 8 → 100, 9 → 100, 10 → 0 */ }
[Test] public void Enhance_FreshItem_CreatesInstanceAtLevelOne()
{
    // iron_sword and 2 weapon_scroll in the stash → after the tick: one ItemInstance entity, the stash slot's Instance is it,
    // Enhancement.Level 1, 1 scroll left, one ItemEnhancedEvent { Outcome = Succeeded, Level = 1 }
}
[Test] public void Enhance_Equipped_RaisesAttack() { /* equipped iron_sword enhanced twice → Attack 12 + 6 + 2 = 20 */ }
[Test] public void Enhance_SafeLevels_NeverFail() { /* iron_sword from +0 to +4 with normal scrolls under 20 different seeds → always level 4, never destroyed */ }
[Test] public void Enhance_WrongScrollCategory_Rejected() { /* armor_scroll on iron_sword → rejected, scroll kept */ }
[Test] public void Enhance_ArmorScroll_OnHelmet() { /* equipped iron_helmet + armor_scroll → level 1, Defense 7, MaxHp 105 */ }
[Test] public void Enhance_StartingRankOrJewelry_Rejected() { /* rusty_sword (rank 0) and copper_ring → rejected */ }
[Test] public void Enhance_ScrollOfOtherRank_Rejected() { /* a rank 2 weapon scroll (test-only content) on iron_sword → rejected */ }
[Test] public void Enhance_AtItemMax_Rejected() { /* iron_helmet at level 5 → rejected, scroll kept */ }
[Test] public void NormalScroll_Failure_DestroysItemGivesCrystals()
{
    // rules: SuccessChancePermille [1000, 0]; equipped iron_sword reaches level 1, the next attempt fails
    // → MainHand empty, no ItemInstance entities, stash crystal 1500 / 500 = 3, Attack 12, event Outcome Destroyed
}
[Test] public void StableScroll_Failure_KeepsItemAndLevel() { /* same rules, stable_weapon_scroll → still level 1, scroll used, event Failed */ }
[Test] public void Enhance_CharacterInLocation_Rejected() { }
[Test] public void Enhance_SameFreshItemTwiceInOneTick_OneInstance() { /* two requests → one instance, level 1, the second rejected and its scroll kept */ }
[Test] public void Move_KeepsInstanceAndLevel() { /* iron_sword at level 1 moved stash → hero inventory → equipped: same instance, Attack 19 */ }
[Test] public void Sell_DestroysInstance() { /* iron_sword at level 1 in the stash sold → no ItemInstance entities, gold +375 (25% of the base price) */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.EnhancementTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item instances and ranked scroll enhancement`

---

### Task 9: Dismantling equipment into crystals

**Files:**
- Create: `Sim/Items/DismantleItemSystem.cs`
- Modify: `Sim/Items/ItemRequests.cs` (+ `DismantleItemRequest`), `ItemEvents.cs` (+ `ItemDismantledEvent`); `SimTestWorld.Dismantle(int slot, string itemKey)`
- Test: `Tests/EditMode/Items/DismantleTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor`, `EconomyRules.CrystalItemId/CalculateCrystalYield` (Task 6), `ItemBlob.Price`.
- Produces:
  - `struct DismantleItemRequest : IComponentData { int Slot; ContentId ItemId; }` — a stash slot only (Yura: never from a character); `ItemId` is the item the player saw there, so a slot refilled earlier in the tick isn't dismantled by mistake; `struct ItemDismantledEvent : IComponentData { ContentId ItemId; ContentId CrystalItemId; int CrystalCount; }` (+ `SimEvent`).
  - `partial struct DismantleItemSystem : ISystem` — after `AttachItemInstanceSystem`; ordered by (`Slot`, `ItemId`); rejects an empty or locked stash slot or one that holds another item, an item that can't be enhanced (`MaxEnhancementLevel == 0`: the starting rank, jewelry, non-equipment), a yield of 0, or a crystal item missing from the content; otherwise clears the slot, destroys its instance, adds `CalculateCrystalYield(Price)` crystals to the stash (the enhancement level doesn't change it), emits the event.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Dismantle_GivesCrystalsToStash() { /* iron_sword in stash slot 0 → slot 0 holds crystal 3, one ItemDismantledEvent */ }
[Test] public void Dismantle_EnhancedItem_SameYield() { /* iron_sword at level 4 in the stash → crystal 3, no ItemInstance entities */ }
[Test] public void Dismantle_FromCharacter_Impossible() { /* the request names only a stash slot: a hero's inventory and equipped iron_sword stay */ }
[Test] public void Dismantle_StartingRankOrNotEquipment_Rejected() { /* rusty_sword (rank 0), copper_ring and rat_tail → rejected, items kept */ }
[Test] public void Dismantle_CrystalsMergeIntoStack() { }
[Test] public void Dismantle_CheapItem_Rejected() { /* a yield of 0 */ }
[Test] public void Dismantle_NoCrystalItem_Rejected() { }
[Test] public void Dismantle_WhileGroupInLocation_Allowed() { }
[Test] public void Dismantle_LockedEmptyOrOtherItem_Rejected() { }
[Test] public void Dismantle_SeveralInOneTick_AllCrystals() { }
[Test] public void Dismantle_SameSlotTwiceInOneTick_PaidOnce() { }
[Test] public void Dismantle_EnhancedThisTick_NoOrphanInstance() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.DismantleTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests.Items` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): dismantle equipment into crystals`

---

### Task 10: Crafting and refining

**Files:**
- Create: `Sim/Crafting/CraftRequests.cs`, `Sim/Crafting/CraftItemSystem.cs`; `Authoring/ContentAssets/RecipeAsset.cs`, `RecipeIngredientEntry.cs`
- Modify: `Sim/Content/ItemKind.cs` (+ `Part = 40`), content model, converter, `TestContent`; `SimTestWorld.Craft(string recipeKey, int times = 1)`
- Test: `Tests/EditMode/Crafting/CraftTests.cs`

**Interfaces:**
- Consumes: `SharedStash`, `InventoryEditor.CountOf/TryRemove/TryAdd/TryPlace`.
- Produces:
  - `ItemKind.Part` — a stackable part of one specific item (a long sword blade), obtained from drops; otherwise like a resource.
  - `RecipeDefinition { string Key; List<RecipeIngredientDefinition> Ingredients; string Result; int ResultCount; }`, `RecipeIngredientDefinition { string Item; int Count; }` → `RecipeBlob { ContentId Id; BlobArray<RecipeIngredientBlob> Ingredients; ContentId ResultItemId; int ResultCount; }`, `RecipeIngredientBlob { ContentId ItemId; int Count; }`, `ContentBlob.Recipes` + `FindRecipe`. Builder: unknown items → `KeyNotFoundException`; no ingredients, an ingredient listed twice, an ingredient that is not a `Resource` or `Part` (crystals are a resource), `Count < 1` or `ResultCount < 1` → `ArgumentOutOfRangeException`. `RecipeAsset { List<RecipeIngredientEntry> Ingredients; ItemAsset Result; int ResultCount; }`.
  - `TestContent`: resources `iron_ore`, `coal`, `leather`, `treated_leather` (MaxStack 999, price 2, 1, 2, 15), part `long_sword_blade` (MaxStack 99, price 50); recipes `treated_leather` (leather ×5 → treated_leather ×1) and `long_sword` (long_sword_blade ×1, iron_ore ×3, coal ×2, crystal ×5 → long_sword ×1).
  - `struct CraftItemRequest : IComponentData { ContentId RecipeId; int Times; }` — `CraftItemSystem`, after `DismantleItemSystem`; ordered by (`RecipeId`, `Times`); rejects an unknown recipe, `Times < 1`, a result total above `int.MaxValue`, or a stash that lacks `Count * Times` of any ingredient (nothing is taken); otherwise removes the ingredients from the stash and adds `ResultCount * Times` of the result there (fresh items, each equipment piece in its own slot).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Craft_ConsumesIngredientsFromStash() { /* stash: blade 1, ore 4, coal 2, crystal 6 → long_sword in the stash, ore 1, crystal 1, no blade or coal */ }
[Test] public void Craft_MissingIngredient_RejectedNothingUsed() { /* stash without coal → rejected, every count unchanged */ }
[Test] public void Refine_SeveralTimes() { /* leather 12, treated_leather ×2 → treated_leather 2, leather 2 */ }
[Test] public void Refine_TimesOverIngredients_Rejected() { /* leather 12, ×3 → rejected */ }
[Test] public void Craft_ResultIsFresh() { /* crafted long_sword has no instance and can be enhanced with weapon_scroll */ }
[Test] public void Craft_EquipmentResults_EachInOwnSlot() { }
[Test] public void Craft_RequestsShareTheStash() { }
[Test] public void Craft_WhileGroupInLocation_Allowed() { }
[Test] public void Craft_IngredientsInCharacterInventory_NotUsed() { }
[Test] public void Craft_UnknownRecipeOrBadTimes_Rejected() { }
[Test] public void Craft_ResultOverflow_Rejected() { }
[Test] public void Craft_IngredientOverflow_RejectedNothingUsed() { }
[Test] public void Build_Recipe() { }
[Test] public void Build_RecipeUnknownItem_Throws() { /* an unknown ingredient or result */ }
[Test] public void Build_RecipeWithEquipmentIngredient_Throws() { /* also a scroll */ }
[Test] public void Build_RecipeBadIngredients_Throws() { /* none, listed twice, Count 0, ResultCount 0 */ }
// ContentAssetConverterTests
[Test] public void Convert_RecipeReferencesBecomeKeys() { /* RecipeAsset with ItemAsset ingredients "leather" ×5 and result "treated_leather" */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Crafting|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): crafting and refining from the stash`

---

### Task 11: Buff and healing consumables on the skill bar

**Files:**
- Create: `Sim/Roster/SetSkillBarSlotSystem.cs`, `Sim/Content/ConsumableTrigger.cs`, `Sim/Combat/HealRequest.cs`, `Sim/Skills/HealThreshold.cs`, `Sim/Skills/SetHealThresholdSystem.cs`
- Modify: `Sim/Roster/CharacterComponents.cs` (`SkillBarSlot.ItemId`), `RosterRequests.cs` (+ `SetSkillBarSlotRequest`, `SetHealThresholdRequest`), `CharacterFactory` (adds `HealThreshold`); `Sim/Units/UnitComponents.cs` (`ActionIntent.ItemId`, `SkillUseResult.NoItem = 50`); `Sim/Combat/SkillExecutionSystem.cs`, `ApplyDamageSystem.cs`; `Sim/AI/CharacterDecisionSystem.cs`; `SellItemSystem` (now after `SetSkillBarSlotSystem`); `SimConfig` (+ `DefaultHealThresholdPercent`), `TestConfig`; content model (`ItemDefinition.UseSkill`, `UseTrigger`; `SkillDefinition.HealPercent`), `ItemAsset` (+ `SkillAsset UseSkill`, `UseTrigger`), `SkillAsset` (+ `HealPercent`), converter, `TestContent`
- Modify: `SimTestWorld` — `SetSkillBarSlot(Entity character, int slot, string? skillKey, string? itemKey, bool isLooped)`, `SetHealThreshold(Entity character, int percent)`; `OrderSkill` gets an optional `string? itemKey`
- Test: `Tests/EditMode/Items/ConsumableTests.cs`

**Interfaces:**
- Produces:
  - `enum ConsumableTrigger { EffectMissing = 0, LowHealth = 10 }` — when autobattle uses a looped consumable: a buff (potion or buff scroll) when its use skill's effect is not in the character's `ActiveEffect` buffer; a healing potion when `Health * 100 < FinalStats.MaxHp * HealThreshold.Percent`.
  - Content: `ItemDefinition.UseSkill` and `UseTrigger` (required for `Consumable`, forbidden for other kinds; `EffectMissing` needs a use skill with an effect, `LowHealth` one with `HealPercent > 0`; builder's call: the use skill targets Self or Group) → `ItemBlob.UseSkillId`, `UseTrigger`. `SkillDefinition.HealPercent` (`0…100`, percent of the target's `MaxHp` restored at once, at least 1 via `CombatRules.CalculateHeal`; never on an Enemy skill) → `SkillBlob.HealPercent`. `TestContent`: skill `drink_rage` (Self, Range 0, Cooldown 30, 0%, effect `rage_fx`), effect `rage_fx` (buff, 200 ticks, Attack +30%), `rage_potion.UseSkill = "drink_rage"`, trigger `EffectMissing`; skill `drink_heal` (Self, Range 0, Cooldown 30, 0%, HealPercent 40), item `heal_potion` (Consumable, MaxStack 20, price 40, `drink_heal`, `LowHealth`).
  - `struct HealRequest : IComponentData { Entity Target; Entity Source; int Amount; }` — written by `SkillExecutionSystem` for a skill with `HealPercent`; `ApplyDamageSystem` applies heals before damage in the same request order, capped at `MaxHp`, ignored for dead targets.
  - `struct HealThreshold : IComponentData { int Percent; }` on every character (`CharacterFactory`, `SimConfig.DefaultHealThresholdPercent`). `struct SetHealThresholdRequest : IComponentData { Entity Character; int Percent; }` — `SetHealThresholdSystem` (after `CraftItemSystem`), `0…100`, allowed anywhere.
  - `SkillBarSlot` gains `ContentId ItemId`; a slot holds a skill or an item, never both. Nothing clears an item slot when the item runs out (Global Constraints); the UI reads `InventoryEditor.CountOf` to dim it.
  - `ActionIntent` gains `ContentId ItemId` (none for plain skills). `SkillExecutionSystem`: after the cooldown check, an intent whose skill is not the item's use skill → `InvalidTarget`, a user whose inventory holds none → `NoItem`; when the skill is `Used`, one item is removed with `InventoryEditor.TryRemove`.
  - `CharacterDecisionSystem.TryUseLoopedSkill`: an item slot uses the item's `UseSkillId` only when its trigger holds and the character's inventory has the item, so it is used again as soon as the item is back; `Act` passes the item id.
  - `struct SetSkillBarSlotRequest : IComponentData { Entity Character; int Slot; ContentId SkillId; ContentId ItemId; bool IsLooped; }`; `partial struct SetSkillBarSlotSystem : ISystem` — `SimCommandGroup`, after `UnloadInventorySystem`. Rejects a slot out of range, both ids set, a skill that is not a non-basic skill of the character's class (Task 12 changes this to known skills), an item that is not a consumable. Both ids none clears the slot. The same skill or item in another slot is moved (that slot is cleared). Allowed anywhere, also during combat, also for an item the character has none of right now.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Build_ConsumableWithoutUseSkill_Throws() { }
[Test] public void Build_LowHealthTriggerWithoutHeal_Throws() { }
[Test] public void SetBarSlot_PotionLooped() { /* slot 2 ← rage_potion looped → bar[2] { ItemId = rage_potion, IsLooped = true } */ }
[Test] public void SetBarSlot_ForeignOrBasicSkill_Rejected() { /* "bite" and "slash" → rejected */ }
[Test] public void SetBarSlot_SameSkillMoves() { /* battle_cry from slot 0 to 3 → slot 0 empty */ }
[Test] public void BuffPotion_UsedOnlyWhenEffectEnded()
{
    // hero in arena, 3 potions, bar slot 1 = looped rage_potion (cooldown 30 < duration 200) → within 3 ticks rage_fx active, 2 left;
    // 150 ticks later still 2 (effect active); within 60 ticks after the effect ends 1 left
}
[Test] public void HealPotion_UsedBelowThreshold() { /* threshold 50; Health 60 of 100 → no potion used; Health 40 → one used, Health 80 */ }
[Test] public void HealThreshold_PerCharacter() { /* SetHealThreshold 30; Health 40 → not used; Health 25 → used */ }
[Test] public void Heal_CappedAtMaxHp() { /* Health 90, heal 40% → 100 */ }
[Test] public void LoopedPotion_NoneLeft_AttacksContinue() { /* field, looped potion, 0 potions → a rat dies within 600 ticks; the bar slot still holds the potion */ }
[Test] public void LoopedPotion_Restocked_UsedAgain() { /* the previous state, then Give 1 potion → rage_fx active within 3 ticks, 0 potions, bar slot unchanged */ }
[Test] public void ItemSkill_NoItem_Result() { /* OrderSkill drink_rage with item rage_potion and an empty inventory → LastSkillResult NoItem, no effect */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Items.ConsumableTests|Pit.Tests.Combat|Pit.Tests.AI"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): buff and healing consumables on the skill bar`

---

### Task 12: Learning skills, passive skills and skill books

**Files:**
- Create: `Sim/Skills/KnownSkill.cs`, `LearnSkillRequest.cs`, `LearnSkillSystem.cs`; `Sim/Content/ItemRarity.cs`; `Authoring/ContentAssets/LearnableSkillEntry.cs`
- Modify: `Sim/Content/ItemKind.cs` (+ `SkillBook = 50`), content model (`ItemDefinition.Rarity`, `ClassDefinition.Learnable`, `SkillDefinition.IsPassive`, `PassiveModifiers`, `InventorySlotBonus`), `ItemAsset`, `ClassAsset`, `SkillAsset`, converter, `TestContent`; `Sim/Stats/StatModifier.cs` (+ `SourceSkillId`), `StatModifierEditor`, `ApplyPermanentStatsSystem` (passive modifiers); `CharacterFactory` (fills `KnownSkill` from the class skills); `SetSkillBarSlotSystem` (known, non-passive skills); `SimTestWorld.Learn(Entity character, string skillKey)`, `SetLevel(Entity character, int level)` (writes `Character.Level` and `BaseStats`)
- Test: `Tests/EditMode/Skills/LearnSkillTests.cs`

**Interfaces:**
- Consumes: `PlayerWallet`, `SharedStash`, `InventoryEditor`, `ItemContainers.IsInHub`, `Character.Level` (Plan 01).
- Produces:
  - Content: `LearnableSkillDefinition { string Skill; int Level; int GoldCost; string? Book; }`; `ClassDefinition.Learnable` (list) → `ClassBlob.Learnable` of `LearnableSkillBlob { ContentId SkillId; int Level; int GoldCost; ContentId BookItemId; }`. A learnable skill is free when `GoldCost == 0` and `Book` is null. `SkillDefinition.IsPassive`, `PassiveModifiers` (stat modifiers, built with `SourceSkillId` = the skill's id) and `InventorySlotBonus` (both only on passive skills) → `SkillBlob`. `enum ItemRarity { Common = 0, Uncommon = 10, Rare = 20, Epic = 30, Legendary = 40 }`, `ItemDefinition.Rarity` (any item, default `Common`) → `ItemBlob.Rarity`; colors are presentation (Plan 04). Builder: unknown skill or book → `KeyNotFoundException`; a learnable skill that is also in `Skills` or listed twice, `Level < 1`, `GoldCost < 0`, a book that is not a `SkillBook`, a passive skill in `Skills` or as a basic attack, `InventorySlotBonus < 0`, passive data on an active skill → `ArgumentOutOfRangeException`.
  - `TestContent`: warrior learnable `pack_mule` (passive, +10 inventory slots, level 1, 500 gold), `toughness` (passive, MaxHp +10 percent, level 2, 300 gold), `whirlwind` (Enemy, Range 0.5, Cooldown 100, 150%, level 5, book `rare_spellbook`), `second_wind` (Self, Cooldown 300, HealPercent 30, level 3, free); cleric learnable `second_wind` (level 1, book `rare_spellbook`), so one book serves skills of two classes; item `rare_spellbook` (SkillBook, Rare, MaxStack 99, price 20000), sold by `general_store` (TestContent loot tables stay as they are, so Plan 01's random sequences don't change; the boss drop is set in the content assets, Task 22).
  - `struct KnownSkill : IBufferElementData { ContentId SkillId; }` on every character: the class skills from the hire, then every learned skill.
  - `struct LearnSkillRequest : IComponentData { Entity Character; ContentId SkillId; }` — `LearnSkillSystem`, after `SetHealThresholdSystem`; ordered by (character `PersistentId`, `SkillId`). Rejects a non-character, a character outside the hub, a skill not learnable by its class, a known skill, a level below the requirement, gold below the cost, or a book missing from the stash; otherwise pays, takes one book from the stash, appends `KnownSkill`; a passive skill with `InventorySlotBonus` appends that many empty slots to the character's inventory, one with `PassiveModifiers` enables `PermanentStatsChanged`. A learned active skill is not placed on the bar.
  - `StatModifier` gains `ContentId SourceSkillId`; `RemovePermanentModifiers` also drops modifiers with it set; `ApplyPermanentStatsSystem` appends the `PassiveModifiers` of every known passive skill after the equipment ones.
  - The character's inventory size is `SimConfig.InventorySlotCount` plus the bonuses of its known passive skills (the save loader recomputes it this way).
  - `SetSkillBarSlotSystem` accepts a skill the character knows and that is not passive or its basic attack.
  - `CharacterDecisionSystem`: a looped Self heal skill is used only when the character is below its `HealThreshold`; a Group heal also when any member is (a skill with an effect is still used when the effect is missing).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_KnowsClassSkills() { /* warrior knows battle_cry only */ }
[Test] public void Learn_PassiveExpandsInventory() { /* Gold 500, learn pack_mule → 30 slots, Gold 0, known */ }
[Test] public void Learn_StatPassive_RaisesStats() { /* level 2 (base MaxHp 110), Gold 300, learn toughness → MaxHp 121 after the tick; send and recall → still 121 */ }
[Test] public void StatPassive_StacksWithEquipment() { /* level 2, toughness + leather_cap → MaxHp (110 + 5) * 110 / 100 = 126 */ }
[Test] public void Learn_Free_NeedsOnlyLevel() { /* level 2 → second_wind rejected; level 3 → learned, gold unchanged */ }
[Test] public void Learn_Book_TakenFromStash() { /* level 5, rare_spellbook ×1 in the stash → learned, no book left; without a book → rejected */ }
[Test] public void Learn_NotEnoughGold_Rejected() { }
[Test] public void Learn_AlreadyKnown_Rejected() { }
[Test] public void Learn_InLocation_Rejected() { }
[Test] public void Learn_SameBook_ServesSkillsOfDifferentClasses() { /* rare_spellbook ×2: warrior learns whirlwind, cleric second_wind */ }
[Test] public void Learn_Book_OneTakenEvenFromLockedStack() { }
[Test] public void Learn_PackMule_KeepsFilledSlots() { }
[Test] public void Learn_InHubGroup_Allowed() { }
[Test] public void HealSkill_UsedOnlyBelowThreshold() { /* looped second_wind waits for the heal threshold */ }
[Test] public void Learn_NotLearnableOrNotCharacter_Rejected() { /* bite, battle_cry, the stash */ }
[Test] public void Learn_SameTick_OrderedByCharacter() { }
[Test] public void Learn_ActiveSkill_NotPlacedOnBar() { }
[Test] public void SetBarSlot_LearnedSkillAllowed_PassiveRejected() { /* second_wind learned → placed; pack_mule → rejected; whirlwind not learned → rejected */ }
[Test] public void Build_PassiveSkillInClassSkills_Throws() { }
[Test] public void Build_LearnableData() { }
[Test] public void Build_BadLearnable_Throws() { }
[Test] public void Build_BadPassiveData_Throws() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Skills|Pit.Tests.Content"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): learning skills, passive skills and skill books`

---

### Task 13: Buying back sold items

**Files:**
- Create: `Sim/Economy/BuybackEntry.cs`, `BuybackItemSystem.cs`
- Modify: `Sim/Economy/EconomyRules.cs` (+ `BuybackCapacity`), `ShopRequests.cs` (+ `BuybackItemRequest`), `SellItemSystem.cs` (records each sale), `PlayerStateBootstrapSystem` (creates the buyback list); `TestConfig`, `Authoring/SimConfigAuthoring.cs` (`BuybackCapacity = 10`, so the scene keeps working); `SimTestWorld` — `Buyback(int index, string itemKey)`, `BuybackEntry[] BuybackList`; `Tests/EditMode/Items/EnhancementTests.cs` (`Sell_DestroysInstance` becomes `Sell_KeepsInstanceForBuyback`)
- Test: `Tests/EditMode/Economy/BuybackTests.cs`

**Interfaces:**
- Consumes: `SellItemSystem`, `PlayerWallet`, `SharedStash`, `InventoryEditor.TryPlace`.
- Produces:
  - `EconomyRules.BuybackCapacity` (`int >= 0`; 0 turns buyback off).
  - `struct BuybackList : IComponentData {}` — singleton tag created by `PlayerStateBootstrapSystem` with the buffer `[InternalBufferCapacity(0)] struct BuybackEntry : IBufferElementData { ContentId ItemId; int Count; Entity Instance; long Price /* the gold the sale paid */; }`, oldest first.
  - `SellItemSystem` appends `{ ItemId, Count sold, Instance (only when the whole stack is sold), Price paid }` after each sale instead of destroying the instance; when the list is longer than `BuybackCapacity`, the oldest entries are removed and their instances destroyed.
  - `struct BuybackItemRequest : IComponentData { int Index; ContentId ItemId /* the item the player saw at that index */; }` — `BuybackItemSystem`, after `LearnSkillSystem`; rejects an index out of range, an entry that doesn't hold `ItemId` (earlier requests in the tick may have shifted the list) or `Gold < Price`; otherwise `Gold -= Price`, the stack (instance and all) is placed into the stash with `TryPlace` (the stash is unlimited, so it always fits) and the entry is removed. Requests are applied from the highest index down, so removing one entry never shifts the index of a later request; equal indices by `ItemId`. Once an entry is bought, a later request for the same or a higher index is rejected (it would land on a newer entry the player never picked).
  - Buying back is a new purchase, not an undo: nothing else that happened since the sale is rolled back.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Sell_AddsBuybackEntry() { /* sell 4 of 10 rat_tail → entry { rat_tail, 4, Price 4 } */ }
[Test] public void Buyback_ReturnsItemForSalePrice() { /* sell iron_sword (375 gold), buy it back → Gold back to the start, sword in the stash, list empty */ }
[Test] public void Buyback_EnhancedItem_KeepsLevel() { /* iron_sword +2 sold and bought back → same instance entity, level 2 */ }
[Test] public void Buyback_PushedOut_DestroysInstance() { /* BuybackCapacity 2; sell the +2 sword, then two tails → the sword's entry and its instance are gone */ }
[Test] public void Buyback_NotEnoughGold_Rejected() { /* sold for 375, Gold set to 374 → rejected, entry kept */ }
[Test] public void Buyback_WrongIndexOrItem_Rejected() { }
[Test] public void Buyback_TwoInOneTick_BothReturned() { /* indices 0 and 1 in one tick → both items back, list empty */ }
[Test] public void Buyback_SameIndexTwice_OnlyOneReturned() { }
[Test] public void Sell_SeveralIntoFullList_DropsOldestInOrder() { }
[Test] public void Buyback_ItemRemovedFromContent_Rejected() { }
[Test] public void Buyback_CapacityZero_KeepsNothing() { /* BuybackCapacity 0 → selling an enhanced item destroys its instance, list empty */ }
[Test] public void Buyback_WhileGroupInLocation_Allowed() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Economy|Pit.Tests.Items"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): buying back recently sold items`

---

### Task 14: Quests: objectives, chains and quest log

**Files:**
- Create: `Sim/Quests/QuestObjectiveKind.cs`, `QuestComponents.cs`, `QuestRequests.cs`, `TakeQuestSystem.cs`, `AbandonQuestSystem.cs`; `Authoring/ContentAssets/QuestAsset.cs`, `QuestObjectiveEntry.cs`, `QuestRewardEntry.cs`
- Modify: content model, converter, `TestContent`; `SimConfig` (+ `MaxActiveQuests`), `TestConfig`, `SimConfigAuthoring`; `PlayerStateBootstrapSystem` (creates the quest log); `SimTestWorld` — `TakeQuest(string key)`, `AbandonQuest(string key)`, `ActiveQuest[] ActiveQuests`, `ContentId[] CompletedQuests`
- Test: `Tests/EditMode/Quests/QuestLogTests.cs`

**Interfaces:**
- Produces:
  - `enum QuestObjectiveKind { Kill = 0, BringItems = 10, ReachLevel = 20 }`.
  - `QuestObjectiveDefinition { QuestObjectiveKind Kind; string? Enemy; string? Location /* Kill only; null = any location */; string? Item; int Count /* kills, items or the level */; }` → `QuestObjectiveBlob { QuestObjectiveKind Kind; ContentId EnemyId; ContentId LocationId; ContentId ItemId; int Count; }`.
  - `QuestDefinition { string Key; List<QuestObjectiveDefinition> Objectives; string? Requires /* a quest that must be completed first */; bool IsRepeatable; int RewardGold; int RewardActiveCharacterSlots; List<QuestRewardDefinition> RewardItems; }`, `QuestRewardDefinition { string Item; int Count; }` → `QuestBlob { ContentId Id; BlobArray<QuestObjectiveBlob> Objectives; ContentId RequiredQuestId; bool IsRepeatable; int RewardGold; int RewardActiveCharacterSlots; BlobArray<QuestRewardBlob> RewardItems; }`, `QuestRewardBlob { ContentId ItemId; int Count; }`, `ContentBlob.Quests` + `FindQuest`.
  - Builder: unknown enemy/location/item/required quest → `KeyNotFoundException`; no objectives or more than `ActiveQuest.MaxObjectives`; a Kill objective without an enemy or with an item; a BringItems objective without an item or with an enemy or location; a ReachLevel objective with an enemy, location or item; `Count < 1` (ReachLevel: `< 2`, every character starts at level 1); reward `Count < 1`; `RewardGold < 0`, `RewardActiveCharacterSlots < 0`; character slots on a repeatable quest; two BringItems objectives for the same item in one quest (each is checked against the whole stash, Task 15 review); a chain that loops back to itself → `ArgumentOutOfRangeException`.
  - `TestContent`: `rat_hunt` (Kill rat ×3 in `field`; repeatable; 30 gold, `rage_potion` ×1); `king_slayer` (Kill rat_king ×1, any location; requires `rat_hunt`; one-time; 100 gold, +1 active character slot, `long_sword_blade` ×1); `tail_collector` (Kill rat ×2, any location, and BringItems rat_tail ×3; repeatable; 40 gold); `veteran` (ReachLevel 3; one-time; 200 gold).
  - `struct QuestLog : IComponentData {}` (singleton tag) with buffers `ActiveQuest : IBufferElementData { const int MaxObjectives = 4; ContentId QuestId; int4 Progress /* per objective, in order */; }` (UI shows `Progress[i] / Count` live) and `CompletedQuest : IBufferElementData { ContentId QuestId; }` (every quest completed at least once, repeatable or not; chains and one-time quests read it). Four objectives fit one `int4` without a second buffer; the builder enforces the limit.
  - `struct TakeQuestRequest : IComponentData { ContentId QuestId; }`, `struct AbandonQuestRequest : IComponentData { ContentId QuestId; }`.
  - `TakeQuestSystem` — after `BuybackItemSystem`; rejects an unknown quest, one already active, a completed one-time quest, a quest whose required quest is not completed, or `MaxActiveQuests` reached; else appends `{ QuestId, 0 }`. `AbandonQuestSystem` — after it; removes the active entry (progress is lost), rejects when not active.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Take_AddsActiveWithZeroProgress() { }
[Test] public void Take_AlreadyActive_Rejected() { }
[Test] public void Take_ChainNotUnlocked_Rejected() { /* king_slayer before rat_hunt is completed → rejected */ }
[Test] public void Take_ChainUnlocked_Allowed() { /* CompletedQuest rat_hunt added by the test → king_slayer taken */ }
[Test] public void Take_CompletedOneTime_Rejected() { /* CompletedQuest rat_hunt and king_slayer → king_slayer rejected, rat_hunt (repeatable) allowed */ }
[Test] public void Take_OverLimit_Rejected() { /* MaxActiveQuests 1 → second quest rejected */ }
[Test] public void Take_FromLocation_Allowed() { }
[Test] public void Take_Unknown_Rejected() { }
[Test] public void Take_SeveralInOneTick_QuestIdOrder() { }
[Test] public void Take_SameQuestTwiceInOneTick_OneTaken() { }
[Test] public void TakeAndAbandon_InOneTick_TakeFirst() { }
[Test] public void Abandon_RemovesQuest() { }
[Test] public void Abandon_ThenTakeAgain_StartsFromZero() { }
[Test] public void Abandon_NotActive_Rejected() { }
[Test] public void Build_QuestObjectives() { /* tail_collector → two objectives in order; veteran → ReachLevel 3 */ }
[Test] public void Build_QuestUnknownReference_Throws() { /* enemy, location, reward item, required quest */ }
[Test] public void Build_BadObjectives_Throws() { /* none, five, Kill with an item, BringItems with an enemy, ReachLevel 1, Count 0 */ }
[Test] public void Build_QuestChainLoop_Throws() { /* rat_hunt.Requires = "king_slayer" → throws */ }
[Test] public void Build_RepeatableQuestWithCharacterSlots_Throws() { }
// ContentAssetConverterTests
[Test] public void Convert_QuestReferencesBecomeKeys() { /* QuestAsset with a Kill objective (EnemyAsset "rat", LocationAsset "field") and a BringItems objective (ItemAsset "rat_tail" ×2), Requires QuestAsset, reward ItemAsset "rat_tail" ×2, 1 character slot */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Quests|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): quest objectives, chains and quest log`

---

### Task 15: Quest progress, claiming rewards and the active character limit

**Files:**
- Create: `Sim/Quests/QuestProgressSystem.cs`, `TurnInQuestSystem.cs`; `Sim/Roster/ActiveCharacterLimit.cs`
- Modify: `QuestRequests.cs` (+ `TurnInQuestRequest`); `SimConfig.MaxActiveCharacters` renamed to `StartingActiveCharacterLimit` (with `TestConfig`, `SimConfigAuthoring`); `PlayerStateBootstrapSystem` (creates the limit); `CreateGroupSystem` (reads the limit instead of the config); `SimTestWorld.TurnInQuest(string key)`, `int ActiveCharacterLimit`
- Test: `Tests/EditMode/Quests/QuestProgressTests.cs`, `Tests/EditMode/Roster/ActiveCharacterLimitTests.cs`

**Interfaces:**
- Consumes: `UnitDiedEvent`, `UnitDiedEventOrder`, `LocationLookup`, `ItemContainers`, `InventoryEditor`, `PlayerWallet`, `Character.Level`.
- Produces:
  - `struct ActiveCharacterLimit : IComponentData { int Value; }` — singleton created by `PlayerStateBootstrapSystem` with `SimConfig.StartingActiveCharacterLimit`. `CreateGroupSystem` (`RequireForUpdate<ActiveCharacterLimit>`) rejects when the characters in groups would exceed `Value`; its Plan 01 tests keep passing because TestConfig keeps 4.
  - `partial struct QuestProgressSystem : ISystem` — `SimRewardGroup`, `[UpdateAfter(typeof(KillRewardSystem))]`, `[UpdateBefore(typeof(EnemyDeathSystem))]` (the victim entity still exists), runs every tick while a quest is active. **Kill:** deaths in `UnitDiedEventOrder`; a death counts when the victim is an enemy and the killer is a character in a group (`Progression/KillCredit`, shared with `KillRewardSystem`); every active Kill objective whose `EnemyId` matches the victim's definition and whose `LocationId` is none or the death location's definition gets `Progress = min(Count, Progress + 1)`. **BringItems:** `Progress = min(Count, the stash's CountOf(ItemId))`, refreshed every tick (shown live; items are taken only on claiming). **ReachLevel:** `Progress = min(Count, the highest Character.Level)`, refreshed every tick (a level gained this tick shows on the next one, since `LevelUpSystem` runs later). The current value of an objective comes from `struct ObjectiveProgress` (`Quests/ObjectiveProgress.cs`), shared with the claim check.
  - `struct TurnInQuestRequest : IComponentData { ContentId QuestId; }` — sent when the player clicks a finished quest; nothing is claimed automatically. `TurnInQuestSystem` — after `AbandonQuestSystem`; checks every objective now (Kill by its stored progress, BringItems by the stash count, ReachLevel by the highest level, since items may have moved earlier in the tick) and rejects a quest that isn't active or isn't finished; otherwise takes every BringItems objective's items from the stash (`TryRemove`, locked stacks included, as crafting does), adds every reward item to the stash (unlimited, so it always fits), `Gold += RewardGold`, `ActiveCharacterLimit.Value += RewardActiveCharacterSlots`, removes the active entry and records `CompletedQuest` if it is not there yet.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void KillInQuestLocation_Progresses() { /* rat_hunt; hero group in field; rat with 1 HP killed by a DamageRequest from the hero → progress 1 */ }
[Test] public void KillElsewhere_NotCounted() { /* the same in arena (SpawnEnemy) → progress 0 */ }
[Test] public void AnyLocationQuest_CountsEverywhere() { /* king_slayer unlocked; rat_king spawned in arena and killed → progress 1 */ }
[Test] public void Progress_CapsAtKillCount() { /* 4 rat kills → progress 3, quest still active (not claimed) */ }
[Test] public void KillByCharacterOutsideAGroup_NotCounted() { /* killer is a pool character entity → progress 0 */ }
[Test] public void BringItems_ProgressFollowsStash() { /* tail_collector; 2 tails in the stash → item progress 2; 5 → 3 (capped); tails in a hero's inventory don't count */ }
[Test] public void ReachLevel_ProgressIsHighestLevel() { /* veteran; heroes at levels 1 and 2 → progress 2; one reaches 3 → 3 */ }
[Test] public void TurnIn_MultiObjective_NeedsAll() { /* tail_collector with 2 kills and 2 tails → rejected; a third tail → claimed, 3 tails taken, the rest stays */ }
[Test] public void TurnIn_BringItems_ChecksStashNow() { /* 3 tails, progress 3; tails sold earlier in the same tick → rejected */ }
[Test] public void TurnIn_GivesGoldAndItemsToStash() { /* rat_hunt finished → Gold +30, stash rage_potion 1, quest gone, CompletedQuest has it, may be taken again */ }
[Test] public void TurnIn_UnlocksChain() { /* after claiming rat_hunt, TakeQuest king_slayer succeeds */ }
[Test] public void TurnIn_OneTime_CannotBeTakenAgain() { /* king_slayer claimed → Take rejected */ }
[Test] public void TurnIn_Unfinished_Rejected() { /* progress 2 of 3 → rejected, nothing given */ }
// ActiveCharacterLimitTests
[Test] public void Limit_StartsFromConfig() { /* after 1 tick → 4 (TestConfig) */ }
[Test] public void CreateGroup_OverLimit_Rejected() { /* limit 2 (SetSingleton config), group of 3 → rejected */ }
[Test] public void QuestReward_RaisesLimit() { /* king_slayer claimed → limit 5; a fifth character can join a group */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Quests|Pit.Tests.Roster"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): quest progress, claiming rewards and active character limit`

---

### Task 16: Command senders for items, shop, crafting, characters and quests

**Files:**
- Create: `App/SimRequestWriter.cs`, `IItemCommandSender.cs`, `ItemCommandSender.cs`, `IShopCommandSender.cs`, `ShopCommandSender.cs`, `ICraftCommandSender.cs`, `CraftCommandSender.cs`, `ICharacterCommandSender.cs`, `CharacterCommandSender.cs`, `IQuestCommandSender.cs`, `QuestCommandSender.cs`
- Modify: `App/SimInstaller.cs`
- Test: `Tests/EditMode/App/ItemEconomyCommandTests.cs`

**Interfaces:**
- Produces (one small interface per feature area, guidelines 7.1):
  - `sealed class SimRequestWriter { SimRequestWriter(World world); void Write<T>(T request) where T : unmanaged, IComponentData; }` — creates one request entity. `SimCommandSender` stays as it is.
  - `interface IItemCommandSender { void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count); void SetLock(ItemContainerRef container, int slot, bool isLocked); void Unload(Entity character); void EnhanceItem(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot); void DismantleItem(int stashSlot, ContentId itemId); }`
  - `interface IShopCommandSender { void Buy(ContentId shopId, ContentId itemId, int count, ItemContainerRef target); void Sell(int stashSlot, ContentId itemId, int count); void Buyback(int index, ContentId itemId); }`
  - `interface ICraftCommandSender { void Craft(ContentId recipeId, int times); }`
  - `interface ICharacterCommandSender { void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped); void SetHealThreshold(Entity character, int percent); void LearnSkill(Entity character, ContentId skillId); }`
  - `interface IQuestCommandSender { void Take(ContentId questId); void Abandon(ContentId questId); void TurnIn(ContentId questId); }`
  - Implementations take `SimRequestWriter` by constructor; `SimInstaller` registers the writer and the five senders as singletons.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Container_ResolvesFeatureSenders() { /* SimInstaller(world) → IItemCommandSender, IShopCommandSender, ICraftCommandSender, ICharacterCommandSender, IQuestCommandSender resolve */ }
[Test] public void ItemSender_WritesRequests() { /* each method → one request entity with the given fields */ }
[Test] public void ShopSender_WritesRequests() { /* Buy, Sell and Buyback */ }
[Test] public void CraftSender_WritesRequest() { }
[Test] public void CharacterSender_WritesRequests() { }
[Test] public void QuestSender_WritesRequests() { }
[Test] public void SentBuy_IsProcessedBySimulation() { /* SimTestWorld + ShopCommandSender, Gold 100 → after Tick the stash has the potion (price 50) */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.App` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — expected: PASS.
- [ ] **Step 5: Commit** `feat(app): command senders for items, shop, crafting, characters and quests`

---

### Task 17: Critical hits

**Files:**
- Create: `Sim/Content/SkillDamageKind.cs`
- Modify: `Sim/Stats/StatType.cs`, `StatBlock.cs`, `StatRules.cs`; `Sim/Progression/LevelingRules.cs`; `Sim/Combat/CombatRules.cs`, `SkillExecutionSystem.cs`; content model (`SkillDefinition.DamageKind`, `SkillBlob.DamageKind`), `ContentBlobBuilder` (crit stat checks for classes and enemies); `Authoring/ContentAssets/SkillAsset.cs`, `ClassAsset.cs`, `EnemyAsset.cs`, converter; `TestContent` (one magic skill)
- Test: `Tests/EditMode/Combat/CriticalHitTests.cs`; `Tests/EditMode/Stats/` (final stats), `Content/`, `Authoring/` (defaults, converter)

**Interfaces:**
- Consumes: `SimRandom`, `FinalStats`, `PersistentId` order of `SkillExecutionSystem` (Plan 01), the class/enemy basic attack skill.
- Produces:
  - `enum SkillDamageKind { Physical = 0, Magic = 10 }`; `SkillDefinition.DamageKind` → `SkillBlob.DamageKind` (default Physical). Magic skills hit with the same `Attack` stat for now (a magic attack stat may come with the class and skill content plan, see Roadmap).
  - `StatType` gains `BasicCritChance = 60, BasicCritPower = 70, PhysicalCritChance = 80, PhysicalCritPower = 90, MagicCritChance = 100, MagicCritPower = 110` with the same fields on `StatBlock` (`Get`/`Set`, growth in `LevelingRules.CalculateBaseStats`). Chance is in permille (50 = 5%), power in percent of the normal damage (200 = double). Final stats use the usual formula; chances are clamped to 0…1000, powers never go below 100. Equipment, passive skills and effects change them through ordinary `StatModifier`s.
  - Which pair applies: the user's basic attack (class or enemy) uses the Basic pair whatever its kind; any other skill uses the Physical or Magic pair by its `DamageKind`.
  - `CombatRules.ApplyCrit(int damage, int critPower)` → `damage * critPower / 100`. `SkillExecutionSystem` rolls once per target hit by a damaging skill (`DamagePercent > 0`), in its existing `PersistentId` order, with `SimRandom`: a roll is drawn only when the chance is between 1 and 999 (0 never crits, 1000 always crits, neither draws), so content without crits keeps every other random sequence unchanged. The crit multiplies the final hit after defense. Heals, damage over time and effect chances never crit.
  - Content defaults: `ClassAsset.BaseStats` starts with every crit chance 50 and every crit power 200 (Yura: every character has 5% and 200% in all three categories); `EnemyAsset.Stats` starts with chance 0 and power 200 (builder's call: enemies crit only when content gives them a chance). `TestContent` classes and enemies keep chance 0, so Plan 01 and earlier tests with exact damage stay valid; crit tests set stats themselves.
  - Builder: a class's base or an enemy's crit chance outside 0…1000, a negative crit power, or a chance above 0 with a power below 100 (an enemy hits with its raw stats on the tick it spawns) → `ArgumentOutOfRangeException`; a pair without a chance may leave its power at 0, as `TestContent` does.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FinalStats_CritStats_FlatAndPercent() { /* PhysicalCritChance base 50 + modifier +30 flat → 80; chance 990 + 50 → clamped 1000; power 200 −150 flat → 100 */ }
[Test] public void Crit_ChanceZero_NeverCrits_DrawsNoRandom() { /* 50 basic attacks → every hit normal; SimRandom state unchanged */ }
[Test] public void Crit_ChanceFull_DamageTimesPower() { /* BasicCritChance 1000, power 250 → damage = normal * 250 / 100 */ }
[Test] public void Crit_UsesThePairOfTheAttack() { /* only MagicCritChance 1000: the basic attack and a physical skill hit normally, the magic skill crits */ }
[Test] public void Crit_BasicAttackUsesBasicPairWhateverItsKind() { }
[Test] public void Crit_HealsNeverCrit() { }
[Test] public void Crit_SameSeed_SameDamageSeries() { /* chance 500, two worlds with one seed → the same damage per hit */ }
[Test] public void LevelGrowth_IncludesCritStats() { }
[Test] public void Build_BadCritStats_Throws() { /* class chance 1001, class power −1, enemy chance −1 */ }
[Test] public void ClassAsset_DefaultsTo5PercentAnd200() { }
[Test] public void Convert_SkillDamageKind() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Combat|Pit.Tests.Stats|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): critical hits for basic attacks, physical and magic skills`

---

### Task 18: Flat heals

**Files:**
- Modify: content model (`SkillDefinition.HealAmount`, `SkillBlob.HealAmount`, `SkillBlob.Heals`), `ContentBlobBuilder`; `Sim/Combat/CombatRules.cs` (`CalculateHeal`), `SkillExecutionSystem.cs`; `Sim/AI/CharacterDecisionSystem.cs`; `Authoring/ContentAssets/SkillAsset.cs`, converter; `TestContent`
- Test: `Tests/EditMode/Combat/HealTests.cs`; `Content/`, `Authoring/` (converter)

**Interfaces:**
- Produces:
  - `SkillDefinition.HealAmount` (HP restored at once, ≥ 0) next to `HealPercent`; both may be set and add up. `SkillBlob.Heals` is true when either is above 0, and replaces every `HealPercent > 0` check (decision AI for Self and Group heals, the `LowHealth` consumable trigger and the "an Enemy skill heals nobody" builder rule). An Ally skill now goes to the first group member in range it is worth using on (its effect missing, or a heal and the member below its threshold), so an Ally heal waits like the others (Task 18 review).
  - `CombatRules.CalculateHeal(int maxHp, int healPercent, int healAmount)` → `healAmount + maxHp * healPercent / 100`, at least 1 for a skill that heals, 0 for one that doesn't.
  - Auto-use stays as it is (Yura, 2026-12-03): a heal potion or heal skill in a looped skill-bar slot is used when HP is below the character's `HealThreshold`, whatever kind of heal it is.
  - Builder: `HealAmount < 0` → `ArgumentOutOfRangeException`.
  - `TestContent`: skill `drink_bandage` (Self, Cooldown 30, HealAmount 30) and consumable `bandage` (Price 15, `UseTrigger = LowHealth`).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FlatHeal_RestoresAmount() { /* hero at 20 HP of 100 uses bandage → 50 */ }
[Test] public void FlatAndPercent_AddUp() { /* HealAmount 30 + HealPercent 10 on MaxHp 100 → +40 */ }
[Test] public void FlatHealPotion_UsedBelowThreshold() { /* looped bandage slot: not used above the threshold, used below it */ }
[Test] public void FlatGroupHeal_UsedWhenAMemberIsLow() { }
[Test] public void FlatAllyHeal_GoesToTheMemberBelowThreshold() { }
[Test] public void Build_NegativeHealAmount_Throws() { }
[Test] public void Build_FlatHealOnEnemySkill_Throws() { }
[Test] public void Build_LowHealthConsumableWithFlatHeal_Valid() { }
[Test] public void Convert_HealAmount() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Combat|Pit.Tests.AI|Pit.Tests.Items|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): flat heals`

---

### Task 19: Save model, writer and JSON

**Files:**
- Modify: `Packages/manifest.json` (+ `com.unity.nuget.newtonsoft-json`, latest compatible version)
- Create: `Scripts/Save/Pit.Save.asmdef` (refs `Pit.Sim`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`; `overrideReferences: true`, precompiled `Newtonsoft.Json.dll`) + `csc.rsp` (`-nullable:enable`)
- Create: `Save/Records/SaveGame.cs`, `CharacterRecord.cs`, `GroupRecord.cs`, `ItemSlotRecord.cs`, `EquipmentSlotRecord.cs`, `SkillBarSlotRecord.cs`, `ItemInstanceRecord.cs`, `BuybackRecord.cs`, `QuestRecord.cs`; `Save/SaveWriter.cs`, `Save/SaveSerializer.cs`
- Modify: `Sim/Content/ContentId.cs` (+ `ContentId(int value)` for ids read back from saves); test asmdef refs `Pit.Save` and `Newtonsoft.Json.dll`
- Test: `Tests/EditMode/Save/SaveWriterTests.cs`

**Interfaces:**
- Produces (plain `sealed class`es with public fields; lists never null):
  - `SaveGame { int Version = 1; uint Tick; ulong NextPersistentId; uint RandomState; long Gold; int ActiveCharacterLimit; List<CharacterRecord> Characters; List<GroupRecord> Groups; List<ItemSlotRecord> Stash; List<ItemInstanceRecord> Instances; List<BuybackRecord> Buyback /* oldest first */; List<QuestRecord> ActiveQuests; List<int> CompletedQuests; }`
  - `CharacterRecord { ulong Id; string Name; int ClassId; int Level; long Xp; ControlMode Control; int HealThresholdPercent; List<int> LearnedSkills; List<ItemSlotRecord> Inventory; List<EquipmentSlotRecord> Equipment; List<SkillBarSlotRecord> SkillBar; }`; `GroupRecord { ulong Id; List<ulong> Members; int LocationId /* 0 = hub */; }`; `ItemSlotRecord { int Slot; int ItemId; int Count; ulong InstanceId /* 0 = none */; bool IsLocked; }`; `EquipmentSlotRecord { int Slot /* layout index */; int ItemId; ulong InstanceId; }`; `SkillBarSlotRecord { int Slot; int SkillId; int ItemId; bool IsLooped; }`; `ItemInstanceRecord { ulong Id; int ItemId; int EnhancementLevel; }`; `BuybackRecord { int ItemId; int Count; ulong InstanceId /* 0 = none */; long Price; }`; `QuestRecord { int QuestId; List<int> Progress /* per objective */; }`.
  - `sealed class SaveWriter { SaveGame Write(World world); }` — completes jobs first; only non-empty slots; characters, groups and instances ordered by `PersistentId`; a group's `LocationId` is its location's `DefinitionId` value; a group without members (all of them died) is not written; `LearnedSkills` are the known skills that are not the class's own skills (those come back from the class); instances still waiting for `AttachItemInstanceSystem` are skipped; a slot pointing at an entity that is not a live instance with a `PersistentId` throws `InvalidOperationException`.
  - `sealed class SaveSerializer { string Serialize(SaveGame save); SaveGame Deserialize(string json); }` — Newtonsoft, enums as names, indented; `Deserialize` throws `NotSupportedException` for `Version > 1` and `FormatException` for invalid JSON, a missing or non-positive `Version`, or an enum written as a number. A list written as `null` stays empty. `Save/link.xml` keeps `Pit.Save` from code stripping, since Newtonsoft fills the records through reflection.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Write_CapturesRosterAndItems()
{
    // gold 120, active character limit 5; hero "a" level 2 xp 30, heal threshold 35, learned pack_mule, inventory locked tail ×5 in slot 25, iron_sword at level 2 in MainHand,
    // copper_ring in slot 7; hero "b" in a hub group with "a"; stash potion ×2 in slot 0 and crystal ×4 in slot 2;
    // rat_hunt active with progress 1, tail_collector active with progress [2, 1]; rat_hunt completed before;
    // a sold iron_sword at level 1 and 4 sold rat tails in the buyback list
    // → every field above appears in the SaveGame with PersistentIds and slot indices, and Instances has the sword with level 2
}
[Test] public void Write_SkipsEmptySlots() { /* fresh hero → Inventory and Equipment empty lists, SkillBar has battle_cry only */ }
[Test] public void Write_GroupInLocation_StoresLocationId() { /* group in field → LocationId == ContentId("field").Value */ }
[Test] public void Serializer_RoundTrip() { /* Serialize → Deserialize → Serialize gives the same JSON */ }
[Test] public void Serializer_NewerVersion_Throws() { }
[Test] public void Serializer_MissingVersion_Throws() { /* "{}" is not an empty save */ }
[Test] public void Write_GroupWithoutMembers_Skipped() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Save` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — expected: PASS.
- [ ] **Step 5: Commit** `feat(save): save records, writer and JSON serializer`

---

### Task 20: Save loader

**Files:**
- Create: `Save/SaveLoader.cs`, `Save/SaveLoadReport.cs`; `Sim/Roster/ReenterLocation.cs`, `Sim/Roster/ReenterLocationSystem.cs`
- Test: `Tests/EditMode/Save/SaveLoaderTests.cs`, `Tests/EditMode/Save/SaveStates.cs` (Task 19's full state, shared)

**Interfaces:**
- Consumes: `CharacterFactory` (Task 2), `ItemInstanceFactory` (Task 8), `LevelingRules`, `ContentDatabase`, `SharedStash`, `QuestLog`, `PlayerWallet`, `ActiveCharacterLimit`.
- Produces:
  - `sealed class SaveLoadReport { IReadOnlyList<string> Warnings; }`
  - `sealed class SaveLoader { SaveLoadReport Load(World world, SaveGame save); }` — preconditions (else `InvalidOperationException`): the bootstrap ran (stash, quest log, active character limit and wallet exist) and no `Character` exists. One `EntityCommandBuffer` played back at the end; `SetBuffer` for buffers that hold instance entities so deferred entities are remapped (guidelines 4.3). A `null` record in any list is skipped with a warning. Order: clock tick, random state (0 is invalid for `Random` → warning, the current state is kept), gold, active character limit (never below the config's starting value); instances with their saved `PersistentId` (unknown item → warning, skipped; an instance that no slot or buyback entry points at is dropped); characters through `CharacterFactory` with saved id, then level, XP, `BaseStats = CalculateBaseStats(class, level)`, control mode, heal threshold, learned skills (unknown → warning) and the inventory size they give, inventory with locks, equipment by layout index, skill bar, `StatsDirty` and `PermanentStatsChanged` enabled (unknown class → character skipped with a warning; unknown item or skill → that slot left empty with a warning; an item that no longer fits its equipment slot → moved to the stash with a warning; inventory or layout indices past the current size → item moved to the stash with a warning); stash slots at their saved indices; the buyback list in order (unknown item → entry skipped with a warning; its instance is loaded like any other); quests with their progress per objective (unknown quest → warning; progress past the quest's current objectives dropped); groups with their saved id and the surviving members (none left → skipped); a group with a location gets `ReenterLocation` (unknown location → warning, it stays in the hub); `NextPersistentId = max(saved, highest loaded id + 1)`, and the entities the world made before the load (the first tick's enemies) get fresh ids after it, so no id is shared. Builder's call: a `SendGroupRequest` straight from the loader would be handled on the next tick before the stats are recalculated, so the members would enter with their base `MaxHp`, not the one their equipment gives. `ReenterLocationSystem` (SimRewardGroup) turns `ReenterLocation` into the request at the end of the first tick, so the group enters on the second tick with its real full health. Review additions: a stack above the item's current `MaxStack` keeps `MaxStack` and the rest goes to the stash; skill bar slots follow `SkillBarFit` (shared with `SetSkillBarSlotSystem`: active known skills and consumables only, no repeats); members past the active character limit stay in the pool; a stash index at or above 100 000 is corrupt and goes to the first free slot; saved character ids are reserved first, so an id clash costs an item its upgrades, never a character. An enum name the build doesn't know (e.g. a removed `ControlMode`) fails the whole save in `SaveSerializer`: enum values are never removed or renamed.
  - Not restored by design: positions, health, effects, cooldowns, enemies, ground items, the observed group (the game resumes in the hub view).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void RoundTrip_HubState_SameRecords()
{
    // world A: the state of Task 19's Write_CapturesRosterAndItems (groups in the hub) → SaveWriter → JSON
    // world B: Tick once (bootstrap), Load(Deserialize(json)) → SaveWriter on B serializes to the same JSON
}
[Test] public void Load_AppliesEquipmentStats() { /* iron_sword level 2 in MainHand → after one tick Attack 12 + 6 + 2 = 20 */ }
[Test] public void Load_GroupInLocation_ReentersWithFullHealth() { /* saved in field wearing a leather cap → after one tick still in the hub, after two members are units in field near the entry with 105 HP */ }
[Test] public void Load_AllocatorContinuesAfterLoadedIds() { /* next hired character gets a PersistentId above every loaded one */ }
[Test] public void Load_UnknownContent_SkippedWithWarnings()
{
    // JSON with a character of class 999 and a known character holding item 999 in slot 0
    // → one character loaded, its slot 0 empty, two warnings, no exception
}
[Test] public void Load_ItemsThatLostTheirSlot_MovedToStash() { /* iron_sword saved in the helmet slot, rat tails in inventory slot 99 → both in the stash, two warnings */ }
[Test] public void Load_OversizeStack_RestMovedToStash() { }
[Test] public void Load_TwoHandedWeapon_FreesOffHand() { }
[Test] public void Load_SkillBarEntriesTheBarRejects_Cleared() { }
[Test] public void Load_HugeStashIndex_GoesToFirstFreeSlot() { }
[Test] public void Load_OneInstanceInTwoSlots_SecondIsFresh() { }
[Test] public void Load_GroupOverActiveLimit_ExtraStaysInPool() { }
[Test] public void Load_LongBuybackList_KeepsTheNewestSales() { }
[Test] public void Load_IntoWorldWithCharacters_Throws() { }
[Test] public void Load_BeforeBootstrap_Throws() { }
[Test] public void Load_ZeroRandomState_KeepsCurrentWithWarning() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Save` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(save): save loader with content checks`

---

### Task 21: Save service and composition

**Files:**
- Create: `Save/ISaveStore.cs`, `FileSaveStore.cs`, `ISaveService.cs`, `SaveService.cs`; `App/SaveInstaller.cs`, `App/SaveSession.cs`
- Modify: `App/PitLifetimeScope.cs` (installs `SaveInstaller` with `Path.Combine(Application.persistentDataPath, "save.json")`), `Pit.App.asmdef` (+ `Pit.Save`)
- Test: `Tests/EditMode/Save/SaveServiceTests.cs`

**Interfaces:**
- Produces:
  - `interface ISaveStore { void Write(string json); bool TryRead(out string json); }`; `sealed class FileSaveStore : ISaveStore { FileSaveStore(string path); }` — writes to `path + ".tmp"` then replaces the file, so a crash never leaves half a save.
  - `interface ISaveService { void Save(); SaveLoadReport? Load(); }` (`null` = no save exists); `sealed class SaveService : ISaveService { SaveService(World world, ISaveStore store, SaveSerializer serializer, SaveWriter writer, SaveLoader loader); }`.
  - `sealed class SaveSession : ITickable, IInitializable, IDisposable { SaveSession(World world, ISaveService saves); }` — loads once, on the first tick where the stash exists (the bootstrap ran), logging the report's warnings through `Debug.LogWarning`; saves on `Application.quitting` through `SaveIfLoaded()`, only after a successful load: a save that can't be read (broken or newer) is logged and never overwritten, so that session's progress is not kept (builder's call; Plan 04 can move the broken file aside and show it in the UI). Saving from the hub UI, and on pause for mobile, comes with Plan 04.
  - `sealed class SaveInstaller : IInstaller { SaveInstaller(string savePath); }` — registers store, serializer, writer, loader, service and `RegisterEntryPoint<SaveSession>()`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FileStore_WriteThenRead() { /* temp directory; Write("x") → TryRead gives "x"; no .tmp file left */ }
[Test] public void FileStore_MissingFile_ReadsNothing() { }
[Test] public void Service_SaveThenLoadIntoFreshWorld() { /* in-memory ISaveStore; hire + gold in world A, Save; world B ticked once, Load → same character name and gold */ }
[Test] public void Session_LoadsOnceAfterBootstrap() { /* fake ISaveService counting Load calls: session.Tick() before the simulation's first tick → 0 loads; after sim.Tick() → 1; session.Tick() again → still 1 */ }
[Test] public void Session_UnreadableSave_LoggedNotRetried() { /* failed load → logged once, SaveIfLoaded writes nothing */ }
[Test] public void Session_SavesOnlyAfterLoading() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Save` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — expected: PASS. Enter Play Mode in `Main.unity` and exit: `save.json` appears in `persistentDataPath`; enter again: no errors or warnings in the console.
- [ ] **Step 5: Commit** `feat(app): save service, file store and save session`

---

### Task 22: Config authoring and content assets

**Files:**
- Modify: `Authoring/SimConfigAuthoring.cs` — fields `StartingActiveCharacterLimit` (renamed in Task 15), `MaxActiveQuests` (the economy fields arrived in Task 6, `BuybackCapacity` in Task 13 and `DefaultHealThresholdPercent` in Task 11; assign `Crystal`), `int[] EnhanceSuccessChancePermille` (defaults = Global Constraints; `OnValidate` clamps each entry to 0…1000 and the length to the list's capacity); `CreateEconomyRules()`, `CreateEnhancementRules()`; the baker adds both
- Authoring checks (Task 8 review): `Crystal` must be assigned while `CrystalValue > 0` (the baker logs an error otherwise, since broken items would silently yield nothing), and a test checks that the shipped crystal item exists and that no item's `MaxEnhancementLevel` exceeds the chance table's length.
- Create/modify: content assets under `Assets/_Pit/Content/` mirroring `TestContent` (starter flags on classes; equipment with types, ranks, modifiers, prices and enhancement fields; `crystal`, resources, `long_sword_blade`, the three scrolls, `rage_potion`, `heal_potion`, `bandage` (flat heal, Task 18), their skills and effect, every skill's `DamageKind` (Task 17), the classes' crit stats at 5% and 200% (the `ClassAsset` defaults), the learnable skills and `rare_spellbook`, shop `general_store` (the shipped one also sells `heal_potion` and `bandage`, so they can be bought), recipes `treated_leather` and `long_sword`, quests `rat_hunt`, `king_slayer`, `tail_collector`, `veteran`; `rat_king` gets its own loot table `rat_king_loot` (rat tails plus `rusty_sword`, `long_sword_blade` and `rare_spellbook` at low chances) and rats drop `leather`); the catalog in `SubScenes/Simulation.unity` lists them; re-save `SubScenes/Simulation.unity` so the stale `MaxActiveCharacters` key (renamed in Task 15) is gone and `StartingActiveCharacterLimit` shows 3
- Test: `Tests/EditMode/Authoring/SimConfigAuthoringTests.cs`, `ContentAssetConverterTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Defaults_MatchTestConfig() { /* extended: CreateEnhancementRules() chance table == TestConfig's (the Global Constraints table); the economy defaults stay in Defaults_Economy */ }
[Test] public void Enhancement_ChancesClampedToTheTable() { /* { 2000, -5, 500 } → { 1000, 0, 500 }; 100 entries → the list's capacity */ }
[Test] public void ShippedContentAssets_HaveItemsEconomyAndQuests() { /* the shipped assets build and contain crystal, general_store, weapon_scroll, the long_sword recipe, king_slayer requiring rat_hunt, bandage's flat heal and the warrior's learnables; no item's MaxEnhancementLevel exceeds the default chance table */ }
[Test] public void ShippedSubscene_ListsAllContentWithItemsEconomyAndQuests() { /* opens SubScenes/Simulation.unity additively: the catalog lists every asset under Content, Crystal is the crystal item, the shipped chance table equals the default */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Authoring` — expected: FAIL.
- [ ] **Step 3: Implement**, then create the assets with a throwaway editor script through `-executeMethod` (guidelines 6) and delete the script.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Authoring` — expected: PASS. Open `Main.unity`: the Entities Hierarchy shows `EconomyRules` and `EnhancementRules` on the config entity.
- [ ] **Step 5: Commit** `feat(authoring): economy, enhancement, crafting, skill and quest content`

---

### Task 23: Economy loop, determinism and docs

**Files:**
- Modify: `Tests/EditMode/Support/SimStateHasher.cs` — adds the stash, every character's equipment, locks, known skills and heal threshold, item instances (id, item, level), the buyback list, the quest log (with progress per objective), the active character limit
- Test: `Tests/EditMode/Integration/EconomyLoopTests.cs`
- Modify: `docs/architecture/dots-guidelines.md`; Roadmap below

- [ ] **Step 1: Write the tests**

```csharp
[Test] public void EconomyLoop_FarmUnloadClaimSellBuyEnhanceCraft()
{
    // economy: StartingGold 0, HireCost 1000, FreeHires 1. Hire (free), take rat_hunt, give the hero 3 rage_potion and lock them, send to field,
    // 3000 ticks, unload in the field (rat tails reach the stash), recall; claim rat_hunt, sell the rat tails, buy one tail back, Gold += 3500 (test top-up, recorded), learn pack_mule,
    // buy iron_sword, iron_helmet and armor_scroll, equip both, enhance the helmet (safe level), give craft ingredients (recorded) and craft long_sword
    // → 30 inventory slots, helmet at level 1, long_sword in the stash, the locked potions still on the hero,
    //   gold == every income minus 500 + 1500 + 1200 + 250 and the buyback price
}
[Test] public void SameSeedSameRequests_SameHash() { /* the loop above twice with seed 5 → equal StateHash */ }
[Test] public void NoOrphanInstances_AfterLoop() { /* every ItemInstance entity is referenced by exactly one container slot or buyback entry */ }
[Test] public void SaveLoad_AfterLoop_SameRecords() { /* save after the loop, load into a fresh world → SaveWriter gives the same JSON */ }
```

- [ ] **Step 2: Run** the full suite `tools/run-editmode-tests.ps1` — all PASS, including Plan 01's integration and performance tests. A failure is fixed in the task that owns the code, never by weakening the test.
- [ ] **Step 3: Update docs** — `dots-guidelines.md`: 4.7 (lazy item instances and `PendingItemInstance`, `ItemContainerRef`, the unlimited stash, where items may move, locks, the append-only equipment layout, main slots and ranks, equipment modifiers tagged with `SourceItemId`, item ops split into `ItemCommandSystem` for moves and one system per action, stash-slot requests carry the `ItemId` the player saw because earlier commands in the tick may refill the slot), 4.3 (`PlayerStateBootstrapSystem`; enhancement and crit rolls share `SimRandom` with combat, so the same requests are needed to reproduce a run; a crit chance of 0% or 100% draws nothing, unlike other rolls), section 2 (`Pit.Save` uses Newtonsoft JSON), anything else this plan decided.
- [ ] **Step 4: Commit** `test(sim): economy loop, determinism and save after play`

---

## Roadmap (after this plan)

> Superseded on 2026-12-03 by `docs/plans/roadmap.md` (order of plans) and `docs/design/` (the rules decided here). Kept as history.

- **Plan 03 — presentation:** as in Plan 01's roadmap, plus equipment sprites: `ItemAsset` gets its layered sprites, and the view draws the six main slots (main hand, off hand, helmet, armor, gloves, boots) from each character's `EquipmentSlot` buffer.
- **Plan 04 — UI and hub:** as in Plan 01's roadmap, using `IItemCommandSender`, `IShopCommandSender`, `ICraftCommandSender`, `ICharacterCommandSender`, `IQuestCommandSender` and `ISaveService`; the first-hire tutorial; the shop grouped by rank, selling and dismantling only from the stash, the buyback list; the stash with sorting and search (it is unlimited); the inventory's quick unload button and lock icons; the crafting window; the skill learning window; the per-character heal threshold; live quest progress per objective and claiming; dropping a scroll on an item to enhance it; skill bar item icons dimmed while none are left; manual one-shot use of skill-bar slots; autosave when the player returns to the hub view, and on pause for mobile. A save that can't be loaded (broken or newer) is renamed to `save.json.broken`, the UI says so, and the game then saves as usual (Yura, 2026-12-03; until then `SaveSession` only refuses to overwrite it).
- **Critical hits in the view (Plan 03):** a crit shows as a bigger damage number; that needs a hit event carrying an `IsCritical` flag from `SkillExecutionSystem` (today `DamageRequest` has no such flag, Task 17 adds none).
- **Skill upgrades (with the class and skill content plan):** passives that change one active skill (extra hits, area damage) need multi-hit and area attacks in `SkillExecutionSystem` first; they become a per-character skill modifier buffer rebuilt on learning, like permanent stats.
- **Damage types and monster tiers (Yura, 2026-12-02; with the class and skill content plan):** today damage is only Physical or Magic (`SkillDamageKind`, Task 17, used for crit stats). Skills and basic attacks get a finer damage type, and magic may get its own attack stat; enemies get per-type modifiers, a vulnerability (e.g. +25% damage taken) or a resistance (e.g. −25%), in grades. Enemies also come in tiers (×2, ×4 and so on) that multiply their HP and the XP they give. Yura's answers: physical damage is split by weapon (a sword, a spear and a hammer deal different physical types), plus elemental types, poison and so on; no grade gives full immunity; a tier also raises gold and loot, its damage at most a little (not multiplied; still open). Tiered enemies appear in ordinary locations for variety (elites), and later hard locations may be built for well-geared characters. XP is not raised much above the HP multiplier for now (Yura). Open: the grade steps.
- **Open from Plan 02 (asked, not yet answered by Yura):** crafting takes ingredients and learning takes a skill book even from locked stash stacks (a lock guards only selling, dismantling and unloading).
- **Craft event (Yura, 2026-12-03, added after Task 23):** `CraftItemSystem` emits `ItemCraftedEvent { RecipeId, ItemId, Count, Times }` per run request, for the Plan 04 crafting window and later craft objectives.
- **Content (with the class and skill content plan):** only the warrior ships today, so `rare_spellbook` teaches one skill of one class in the game; a second class with a learnable from the same book shows the shared-book rule in real content. Every new enemy gets its own loot table asset (Yura, 2026-12-03).
- **Toggle skills and exclusive buffs (Yura, 2026-12-03; with the class and skill content plan):** a toggle skill is switched on and stays on as a buff until switched off, and may cost mana per second (drained per tick as the per-second cost divided by the tick rate); toggles can be mutually exclusive (switching on the second switches off the first), and so can buffs. The game has no mana yet, so this needs a mana resource (max mana stat, regeneration, skill costs) first. Likely shape: an exclusivity group id on effects (a new effect in a group removes the others), a toggle flag on skills that applies an effect without a duration (new: effects today always have `DurationTicks`) and drains its upkeep, switching off when mana runs out. Yura's answers: every class has mana and skills cost mana to use; mana comes back by regeneration, potions and support skills, and buffs and items can raise HP and mana regeneration (new stats); a toggle switches itself off when mana runs out; toggles are switched only by the player (the AI never toggles); a toggle drains nothing in the hub and switches off on death. Exclusive buffs: a new buff of the same exclusivity group replaces the old one only if its priority (for example its skill level) is equal or higher, whoever cast it, so a buffer's stronger targeted attack buff replaces a warrior's own self-buff of that group, and a weaker one is simply not applied (it does not wait for the stronger one to end; Yura).
- **Bows (Yura, 2026-12-03):** today a character's basic attack comes from its class, and every attack hits instantly at its range. Bows need the weapon to set the basic attack (range, speed) or the class to be a ranged one, a ranged AI that keeps its distance, and a decision on projectiles (instant hit vs a flying arrow that can miss) and ammunition (none, or arrows as a consumable). Yura's answers: the bow makes any character an archer, its basic attack is simply a bow shot, so a weapon can override the class's basic attack (likely an optional basic-attack skill on the item definition, picked up with the equipment's stats); shots hit instantly; no arrows for now; an archer may shoot point-blank, so no kiting AI is needed (the AI only stays within the shot's range); a bow is two-handed. Later: an accuracy and dodge system, also for physical and magic skills.
- **Second layer (spec 6):** item sets and set bonuses, gem sockets (a `Socket` buffer on the instance plus its own system), recipe unlocks, special items with their own upgrades, new equipment slots with their own upgrade or synthesis methods (appended to the layout), other ways to raise the active character limit.
