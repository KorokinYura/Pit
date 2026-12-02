# Plan 02: items and economy — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Characters wear equipment that changes their stats (one-handed, two-handed, dual wield or weapon and shield), items move between inventories, equipment and an unlimited shared stash, gold flows through hiring, a tiered shop and kill quest chains, the best gear is enhanced with scrolls bought in the shop (normal scrolls can destroy the item, stable ones cannot), buff consumables sit on the skill bar and are used by autobattle, and the whole player state is saved to JSON and loaded back. Everything is covered by EditMode tests and built on Plan 01's code without rewriting it.

**Architecture:** Every item operation is a request entity handled by one system in `SimCommandGroup` (moves by `ItemCommandSystem`, buy/sell/enhance/quests by their own systems); invalid requests become `CommandRejectedEvent`s. A container is addressed by `ItemContainerRef { Owner, Kind }`: a character's or the stash's `InventorySlot` buffer, or a character's `EquipmentSlot` buffer; the stash grows instead of filling up. Item templates live in the content blob; an equipment piece gets its own instance entity (`ItemInstance`, `Enhancement`, `PersistentId`) only when it is first upgraded, until then its slot's `Instance` is `Entity.Null` and it is a fresh copy of its template. Equipment stats are stat modifiers tagged with `SourceItemId`, rebuilt by `ApplyEquipmentStatsSystem` whenever a character's `EquipmentChanged` tag is enabled. Saving is managed code in a new `Pit.Save` assembly: a writer builds records keyed by `PersistentId`, Newtonsoft JSON stores them, a loader recreates the state through the same factories the simulation uses.

**Tech Stack:** Unity 6 LTS, Entities 6.6, Burst, Collections, Mathematics, Unity Physics, Unity Test Framework (EditMode), VContainer, `com.unity.nuget.newtonsoft-json`.

**Spec:** `docs/specs/2026-11-30-iso-rpg-design.md` in the project's shared folder (5.2 hiring and death, 5.3b loot, 5.3c consumables, 5.4 items, 5.5 hub and quests, 5.6 drag & drop, 6 first version, 7 saving), refined by Yura on 2026-12-02 (slots, unlimited stash, starting gold and free first hire, shop tiers, scroll enhancement, quest chains and manual claiming; listed in Global Constraints). Rules: `CLAUDE.md` and `docs/architecture/dots-guidelines.md`. Built on Plan 01 (`docs/plans/2026-12-01-01-foundation-and-core-sim.md`): its file layout, tick order, `SimTestWorld` and conventions apply unchanged.

**Where it runs:** on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session, one task at a time: implement, run all EditMode tests, independent reviewer agent, fix, one commit, short report in Russian, wait for Yura's "да/дальше".

## Global Constraints

- Everything in Plan 01's Global Constraints still holds (English only, DI, `static` only when required, naming, SOLID, integer rules math, randomness only through `SimRandom`, determinism by `PersistentId`, tests through `tools/run-editmode-tests.ps1`).
- **Equipment slots (Yura, 2026-12-02), first version:** drawn on the character (from Plan 03): main hand, off hand, helmet, armor, gloves, boots; stats only: 2 rings, 2 earrings, a necklace. 11 slots in this layout order: `MainHand, OffHand, Helmet, Armor, Gloves, Boots, Ring, Ring, Earring, Earring, Necklace`. More slots come later: the layout only ever grows by appending, so a slot's index never changes and old saves stay valid.
- **Hands:** a one-handed weapon fits either hand (two one-handed weapons = dual wield); a shield fits only the off hand; a two-handed weapon goes to the main hand and needs the off hand empty.
- Items are fixed templates, no random stats (spec 5.4). Upgrades live on the instance entity; a new upgrade kind is a new component plus its own system, never a new field on `InventorySlot`.
- Equipment, level, XP and inventory survive death (spec 5.2): nothing in this plan removes items when a character dies or is recalled.
- **The shared stash is unlimited** (Yura, 2026-12-02): it grows by appending slots, so nothing is ever rejected for lack of stash room.
- Item moves inside one character (inventory ↔ equipment) are allowed anywhere; moves between owners, the stash, the shop and enhancement need every involved character to be in the hub (not in a location). Quests are taken and claimed from anywhere.
- **Economy (Yura, 2026-12-02):** the game starts with 0 gold; the first character is hired for free, later ones cost `HireCost`. The shop sells items in tiers (`ItemDefinition.Tier`) the player saves up for; better items come from rare drops (loot tables) and, in the second layer, crafting.
- **Enhancement (Yura, 2026-12-02):** only items whose `MaxEnhancementLevel > 0` can be enhanced (the best shop tier and better; up to +10 for the current content); jewelry has none. One attempt costs one scroll bought in the shop; weapon scrolls enhance weapons, armor scrolls enhance shields and clothing (builder's call: shields count as armor). A **normal** scroll is cheap; on failure the item is destroyed and crystals (a resource) go to the stash. A **stable** scroll is expensive; on failure the item and its level stay untouched. Success chance falls with the current level.
- **Crystals and dismantling (Yura, 2026-12-02):** crystals are the material for crafting equipment (second layer). Unneeded equipment that has a crystal yield can be dismantled into crystals in the hub; an enhanced item yields more (the same formula as a broken item).
- An enhanced item sells for its base price (enhancement is not refunded).
- **Quests (Yura, 2026-12-02):** progress is visible live (`ActiveQuest.Progress` of `KillCount`); the reward is given only when the player claims it (`TurnInQuestRequest`); a quest may require another quest to be completed first (chains). Kill credit uses Plan 01's kill reward rule: the killer must be a character in a group at the moment of the kill.
- Values (authoring defaults; `TestConfig` uses them too except where noted): `StartingGold = 0`, `HireCost = 50` (TestConfig: 0), `FreeHires = 1`, `SellPricePercent = 25`, `MaxActiveQuests = 5`, `EnhanceChanceDropPerLevelPermille = 80`, `EnhanceMinChancePermille = 200`. TestConfig keeps hiring free so Plan 01 tests, which hire freely and assert exact gold, stay valid; economy tests set their own values with `SimTestWorld.SetSingleton`.
- Item requests are handled in an order derived from their content (owner `PersistentId`, container kind, slot, then the other fields), never by entity index (guidelines 4.2).
- Saves store `ContentId` values, `PersistentId`s and slot indices, never `Entity`; a save names its format version (`1`).

## Review Focus

1. **A two-handed weapon while the off hand is busy and the inventory is full:** the move is rejected and nothing is lost or duplicated; both hands keep their items and stats are unchanged. The same holds for unequipping into a full inventory. → `TwoHanded_OffHandBusy_FullInventory_Rejected`, `Unequip_IntoFullInventory_RejectedNothingLost` in Task 4.
2. **An enhanced item changes hands or breaks:** moving keeps the same instance and level; selling or a failed normal scroll destroys the instance, so no orphan instance entities remain. → `Move_KeepsInstanceAndLevel`, `Sell_DestroysInstance`, `NormalScroll_Failure_DestroysItemGivesCrystals` in Task 7; `NoOrphanInstances_AfterLoop` in Task 17.
3. **Buying without the gold, or into a full character inventory:** rejected with the gold and every container unchanged. → `Buy_NotEnoughGold_Rejected`, `Buy_IntoFullInventory_RejectedGoldKept` in Task 6.
4. **A save made with content that no longer exists** (a removed class or item): the loader skips those records with warnings and loads everything else without throwing. → `Load_UnknownContent_SkippedWithWarnings` in Task 14.
5. **A looped consumable with none left:** autobattle skips that slot every tick and keeps attacking. → `LoopedPotion_NoneLeft_AttacksContinue` in Task 9.

---

## File structure

```
Packages/manifest.json                     + com.unity.nuget.newtonsoft-json (Task 13)
Assets/_Pit/Scripts/Sim/
  Content/     EquipmentSlotKind.cs, EquipmentType.cs, ScrollCategory.cs, ScrollType.cs;
               ContentDefinitions.cs, ContentBlob.cs, ContentBlobBuilder.cs (extended per task)
  Core/        PlayerStateBootstrapSystem.cs
  Stats/       StatModifier.cs, StatModifierEditor.cs (extended)
  Items/       EquipmentComponents.cs, EquipmentFit.cs, ApplyEquipmentStatsSystem.cs, SharedStash.cs, ContainerKind.cs,
               ItemContainerRef.cs, ItemStack.cs, ItemContainers.cs, ItemRequests.cs, ItemCommandSystem.cs,
               ItemInstanceComponents.cs, ItemInstanceFactory.cs, EnhancementRules.cs, EnhanceItemSystem.cs,
               AttachItemInstanceSystem.cs, DismantleItemSystem.cs, ItemEvents.cs
  Economy/     EconomyRules.cs, ShopRequests.cs, BuyItemSystem.cs, SellItemSystem.cs
  Quests/      QuestComponents.cs, QuestRequests.cs, TakeQuestSystem.cs, AbandonQuestSystem.cs, QuestProgressSystem.cs, TurnInQuestSystem.cs
  Roster/      CharacterFactory.cs, SetSkillBarSlotSystem.cs (+ HireCharacterSystem, RosterRequests extended)
Assets/_Pit/Scripts/Save/Pit.Save.asmdef   Records/*.cs, SaveWriter.cs, SaveLoader.cs, SaveLoadReport.cs, SaveSerializer.cs,
                                           ISaveStore.cs, FileSaveStore.cs, ISaveService.cs, SaveService.cs
Assets/_Pit/Scripts/App/                   SimRequestWriter.cs, I/ItemCommandSender.cs, I/ShopCommandSender.cs, I/QuestCommandSender.cs,
                                           SaveInstaller.cs, SaveSession.cs
Assets/_Pit/Scripts/Authoring/ContentAssets/  ShopAsset.cs, QuestAsset.cs, QuestRewardEntry.cs (+ ItemAsset extended)
Assets/_Pit/Tests/EditMode/  Items/, Economy/, Quests/, Save/ (+ Support extended)
```

### Tick order after this plan (new systems in bold)

```
SimCommandGroup   SimClockSystem, LocationBootstrapSystem, **PlayerStateBootstrapSystem**, HireCharacterSystem, CreateGroupSystem,
                  DisbandGroupSystem, SendGroupSystem, RecallGroupSystem, ObserveGroupSystem, ManualCommandSystem,
                  **ItemCommandSystem, SetSkillBarSlotSystem, SellItemSystem, BuyItemSystem, EnhanceItemSystem,
                  AttachItemInstanceSystem, DismantleItemSystem, TakeQuestSystem, AbandonQuestSystem, TurnInQuestSystem**
SimInputGroup     unchanged
SimActionGroup    unchanged (SkillExecutionSystem consumes items from Task 9)
SimResolveGroup   ApplyEffectSystem, **ApplyEquipmentStatsSystem**, RecalculateStatsSystem, ApplyDamageSystem, DeathSystem
SimRewardGroup    KillRewardSystem, **QuestProgressSystem** (before EnemyDeathSystem), LootDropSystem, EnemyDeathSystem, ...
```

Each new command system is `[UpdateAfter]` the one listed before it.

---

### Task 1: Equipment content

**Files:**
- Create: `Sim/Content/EquipmentSlotKind.cs`, `EquipmentType.cs`
- Modify: `Sim/Content/ContentDefinitions.cs`, `ContentBlob.cs`, `ContentBlobBuilder.cs`; `Sim/Stats/StatModifier.cs`
- Modify: `Authoring/ContentAssets/ItemAsset.cs`, `Authoring/ContentAssetConverter.cs`
- Modify: `Tests/EditMode/Support/TestContent.cs`; `Tests/EditMode/Authoring/ContentAssetConverterTests.cs` (the sword asset gets `Equipment = OneHandedWeapon`)
- Test: `Tests/EditMode/Content/ItemContentTests.cs`

**Interfaces:**
- Produces:
  - `enum EquipmentSlotKind { None = 0, MainHand = 10, OffHand = 20, Helmet = 30, Armor = 40, Gloves = 50, Boots = 60, Ring = 70, Earring = 80, Necklace = 90 }` — a place on the character.
  - `enum EquipmentType { None = 0, OneHandedWeapon = 10, TwoHandedWeapon = 20, Shield = 30, Helmet = 40, Armor = 50, Gloves = 60, Boots = 70, Ring = 80, Earring = 90, Necklace = 100 }` — what an item is; Task 3 maps types to slot kinds.
  - `StatModifier` gains `ContentId SourceItemId` (none except on modifiers that come from an item).
  - `ItemDefinition` gains `EquipmentType Equipment; List<StatModifier> Modifiers`. `ItemBlob` gains `EquipmentType Equipment; BlobArray<StatModifier> Modifiers` (built with `SourceItemId` = the item's id, like effect modifiers get `SourceEffectId`).
  - Builder validation (`ArgumentOutOfRangeException`, message contains the key): an `Equipment` item needs `Equipment != None` and `MaxStack == 1`; any other kind needs `Equipment == None` and no modifiers; `MaxStack >= 1` for all.
  - `ItemAsset` gains `EquipmentType Equipment` and `List<StatModifierEntry> Modifiers` (the existing serializable row from `EffectAsset`); the converter maps them.
  - `TestContent` items (Plan 01 items keep their keys and kinds), all `Equipment` kind with MaxStack 1: `rusty_sword` one-handed, Attack +3 flat; `iron_sword` one-handed, Attack +6 flat; `great_axe` two-handed, Attack +10 flat; `wooden_shield` shield, Defense +2 flat; `leather_cap` helmet, Defense +1 flat and MaxHp +5 flat; `copper_ring` ring, Attack +10 percent.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Build_EquipmentKeepsTypeAndTaggedModifiers()
{
    using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
    ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("rusty_sword"))];
    Assert.That(sword.Equipment, Is.EqualTo(EquipmentType.OneHandedWeapon));
    Assert.That(sword.Modifiers[0].Stat, Is.EqualTo(StatType.Attack));
    Assert.That(sword.Modifiers[0].Flat, Is.EqualTo(3));
    Assert.That(sword.Modifiers[0].SourceItemId, Is.EqualTo(new ContentId("rusty_sword")));
}
[Test] public void Build_EquipmentWithoutType_Throws() { /* rusty_sword.Equipment = None → ArgumentOutOfRangeException containing "rusty_sword" */ }
[Test] public void Build_ResourceWithType_Throws() { /* rat_tail.Equipment = Ring → throws containing "rat_tail" */ }
[Test] public void Build_StackedEquipment_Throws() { /* leather_cap.MaxStack = 2 → throws containing "leather_cap" */ }
// ContentAssetConverterTests
[Test] public void Convert_ItemTypeAndModifiers() { /* ItemAsset "cap" Equipment Helmet, one modifier Defense +1 → definition Equipment Helmet, Modifiers[0].Flat 1 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL (compile).
- [ ] **Step 3: Implement** the Interfaces.
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS (Plan 01 tests unaffected).
- [ ] **Step 5: Commit** `feat(sim): equipment types and item stat modifiers in content`

---

### Task 2: Character equipment and equipment stats

**Files:**
- Create: `Sim/Items/EquipmentComponents.cs`, `Sim/Items/ApplyEquipmentStatsSystem.cs`, `Sim/Roster/CharacterFactory.cs`
- Modify: `Sim/Roster/HireCharacterSystem.cs` (creates characters through `CharacterFactory`), `Sim/Stats/StatModifierEditor.cs`
- Modify: `SimTestWorld` — `void Equip(Entity character, string itemKey, int slot)` (writes the `EquipmentSlot` at that layout index directly and enables `EquipmentChanged`; a setup shortcut, Task 4 adds real moves)
- Test: `Tests/EditMode/Items/EquipmentTests.cs`

**Interfaces:**
- Consumes: `ItemBlob.Modifiers`, `StatModifier.SourceItemId` (Task 1); `StatsDirty`, `RecalculateStatsSystem` (Plan 01).
- Produces:
  - `struct EquipmentSlot : IBufferElementData { EquipmentSlotKind Kind; ContentId ItemId; Entity Instance; bool IsEmpty => ItemId.IsNone; }` — `[InternalBufferCapacity(0)]`; one element per layout entry (Global Constraints), so the element index is the slot index and two elements may share a kind (rings, earrings).
  - `struct EquipmentChanged : IComponentData, IEnableableComponent {}` — enabled by anything that changes a character's equipment or an equipped item's upgrades.
  - `struct CharacterFactory { CharacterFactory(EntityCommandBuffer commands); Entity Create(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, in StatBlock baseStats, in SimConfig config); }` — records exactly what `HireCharacterSystem` created in Plan 01 (level 1, pool, empty inventory, skill bar from class skills) plus the `EquipmentSlot` buffer (the 11-slot layout, a `const`-style table inside the factory, all empty) and `EquipmentChanged` (disabled). Reused by the save loader (Task 14).
  - `StatModifierEditor.RemoveItemModifiers()` — drops modifiers with `SourceItemId` set. `RemoveEffectModifiers` is unchanged and keeps item modifiers (their `SourceEffectId` is none), so recall and death keep equipment bonuses.
  - `partial struct ApplyEquipmentStatsSystem : ISystem` — `SimResolveGroup`, `[UpdateAfter(typeof(ApplyEffectSystem))]`, `[UpdateBefore(typeof(RecalculateStatsSystem))]`; `IJobEntity` + `ScheduleParallel` over characters with enabled `EquipmentChanged`: `RemoveItemModifiers`, then append the blob modifiers of every non-empty slot's item (slot order; an item missing from content adds nothing), enable `StatsDirty`, disable `EquipmentChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_HasElevenEmptySlotsInLayoutOrder() { /* kinds == MainHand, OffHand, Helmet, Armor, Gloves, Boots, Ring, Ring, Earring, Earring, Necklace; all empty; EquipmentChanged disabled */ }
[Test] public void EquipSword_AddsAttack()
{
    using var sim = new SimTestWorld();
    var hero = sim.Hire("a", "warrior");
    sim.Equip(hero, "rusty_sword", 0);
    sim.Tick();
    Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(15));
    Assert.That(sim.EntityManager.IsComponentEnabled<EquipmentChanged>(hero), Is.False);
}
[Test] public void PercentRing_Applies() { /* copper_ring in slot 6 → Attack 12 * 110 / 100 = 13 */ }
[Test] public void TwoRings_StackPercent() { /* copper_ring in slots 6 and 7 → Attack 12 * 120 / 100 = 14 */ }
[Test] public void SwordAndCap_StackModifiers() { /* → Attack 15, Defense 5, MaxHp 105 */ }
[Test] public void Unequip_RestoresBaseStats() { /* equip sword, tick, clear slot 0 + enable EquipmentChanged, tick → Attack 12 */ }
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
- Create: `Sim/Items/SharedStash.cs`, `EquipmentFit.cs`, `ContainerKind.cs`, `ItemContainerRef.cs`, `ItemStack.cs`, `ItemContainers.cs`; `Sim/Core/PlayerStateBootstrapSystem.cs`
- Modify: `Sim/Items/InventorySlot.cs`, `InventoryEditor.cs`
- Modify: `SimTestWorld` — `Entity Stash`, `void Give(Entity owner, string itemKey, int count)` (adds through the owner's `InventoryEditor`, asserts all fit), `ItemContainerRef InventoryOf(Entity owner)`, `ItemContainerRef EquipmentOf(Entity character)`, `ItemContainers CreateItemContainers()` (built from lookups of the never-updating `LookupSourceSystem`, like `GetLookup<T>`; add `GetBufferLookup<T>()` next to it)
- Test: `Tests/EditMode/Items/ContainerTests.cs`

**Interfaces:**
- Produces:
  - `InventorySlot` gains `Entity Instance` (`Entity.Null` for stacks and fresh equipment).
  - `struct SharedStash : IComponentData {}` — tag on the stash singleton entity, whose `InventorySlot` buffer starts empty and grows.
  - `partial struct PlayerStateBootstrapSystem : ISystem` — `SimCommandGroup`, after `LocationBootstrapSystem`; while no `SharedStash` exists, creates it (Task 10 adds the quest log here).
  - `struct EquipmentFit { bool Fits(EquipmentType type, EquipmentSlotKind slot); }` — one-handed weapon → main or off hand; two-handed weapon → main hand; shield → off hand; every other type → the slot kind of the same name. A `default(EquipmentFit)` is enough to call it (as `CollisionLayers`).
  - `enum ContainerKind { Inventory = 0, Equipment = 10 }`; `struct ItemContainerRef : IEquatable<ItemContainerRef> { Entity Owner; ContainerKind Kind; }` — `Inventory` is the owner's `InventorySlot` buffer (a character or the stash), `Equipment` is a character's `EquipmentSlot` buffer.
  - `struct ItemStack { ContentId ItemId; int Count; Entity Instance; bool IsEmpty => ItemId.IsNone; }` — what one slot holds, whatever the container; a filled equipment slot reads as `Count = 1`.
  - `struct ItemContainers { ItemContainers(BufferLookup<InventorySlot> inventories, BufferLookup<EquipmentSlot> equipment, ComponentLookup<SharedStash> stashes, ComponentLookup<GroupMember> groupMembers, ComponentLookup<Group> groups); bool Exists(in ItemContainerRef container); bool IsUnlimited(in ItemContainerRef container); int SlotCount(in ItemContainerRef container); ItemStack Get(in ItemContainerRef container, int slot); void Set(in ItemContainerRef container, int slot, in ItemStack stack); InventoryEditor GetInventory(in ItemContainerRef container, BlobAssetReference<ContentBlob> content); bool Accepts(in ItemContainerRef container, int slot, in ItemStack stack, BlobAssetReference<ContentBlob> content); bool IsInHub(in ItemContainerRef container); }`
    - The stash is unlimited: `SlotCount` is its length + 1 (the next free slot), `Set` at index == length appends, and trailing empty slots are trimmed after every `Set`, so indices of filled slots never shift.
    - `Accepts`: an empty stack always; inventory slots take any known item; an equipment slot takes only an `Equipment` item that `EquipmentFit.Fits` the slot's kind.
    - `IsInHub`: the stash always; a character when `GroupMember.Group` is null or its `Group.Location` is null.
  - `InventoryEditor` gains a constructor `InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content, bool isUnlimited)` (the old one means `false`); an unlimited editor appends slots when the existing ones are full. New methods: `int CalculateCapacity(ContentId itemId)` (how many more fit: free space in its stacks plus `MaxStack` per empty slot; `int.MaxValue` when unlimited) and `int TryRemove(ContentId itemId, int count)` (takes from stacks in descending slot order so the first stacks stay full; returns how many were removed; emptied slots are cleared). `TryAdd`'s behavior for limited inventories is unchanged.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Bootstrap_CreatesEmptyStash() { /* after 1 tick: one SharedStash entity with an empty buffer */ }
[Test] public void Stash_GrowsWithoutLimit() { /* Give the stash 500 caps → 500 slots, capacity still int.MaxValue */ }
[Test] public void Stash_RemovingTrailingItemTrims() { /* stash with caps in slots 0..2, Set slot 2 empty → length 2; Set slot 0 empty → length 2 (hole kept) */ }
[Test] public void Capacity_CountsStacksAndEmptySlots() { /* 2-slot inventory, rat_tail 98 in slot 0 → capacity(rat_tail) 100, capacity(rusty_sword) 1 */ }
[Test] public void TryRemove_TakesFromLastStackFirst() { /* tail 99 + 4 → remove 10 → slot 1 empty, slot 0 93, returns 10 */ }
[Test] public void TryRemove_MoreThanHeld_RemovesAll() { /* 5 held, remove 8 → returns 5, empty */ }
[Test] public void EquipmentFit_HandsRules() { /* one-handed: MainHand yes, OffHand yes; two-handed: MainHand yes, OffHand no; shield: OffHand only; ring: Ring only */ }
[Test] public void Equipment_AcceptsOnlyFittingItems() { /* ring slot 7: copper_ring yes, cap no, rat_tail no; inventory: all */ }
[Test] public void IsInHub_PoolAndStashYes_LocationNo() { /* pool hero true, stash true, hero sent to arena false, after recall true */ }
[Test] public void GetSet_RoundTripsBothKinds() { /* Set sword into slot 0 and tail ×3 into inventory slot 2 → Get returns them; equipment Count reads 1 */ }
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
- Consumes: `ItemContainers`, `EquipmentFit`, `InventoryEditor` (Task 3), `EquipmentChanged` (Task 2), `CommandRejections` (Plan 01).
- Produces:
  - `struct MoveItemRequest : IComponentData { ItemContainerRef From; int FromSlot; ItemContainerRef To; int ToSlot /* -1 = automatic */; int Count /* 0 = the whole stack */; }`
  - `partial struct ItemCommandSystem : ISystem` — `SimCommandGroup`, after `ManualCommandSystem`; main thread, Temp ECB; requests ordered by (From owner `PersistentId`, From kind, FromSlot, To owner `PersistentId`, To kind, ToSlot, Count). Rules, the first failing one rejects (reason in the event) and leaves every container as it was:
    1. Both containers exist, `FromSlot` is in range and not empty, `1 <= Count <= stack count` after resolving 0.
    2. Different owners → both containers `IsInHub`.
    3. `ToSlot == -1`: Equipment target → the first empty slot the item fits, else the first slot it fits (non-equipment items are rejected); Inventory target → stackables go through `TryAdd` semantics (partial is fine, nothing fitting rejects), equipment goes to the first empty slot.
    4. Same container and slot → nothing happens, no rejection.
    5. Inventory target: it must `Accepts` the item. Empty → move `Count` (a split leaves the rest). Same stackable item, no instances → merge up to `MaxStack`, the rest stays. Otherwise → swap, only when the whole stack moves and the source slot `Accepts` the target's item.
    6. Equipment target (the whole stack always moves): the slot must `Accepts` the item. The items it displaces are the slot's current item, plus the off-hand item when a two-handed weapon goes to the main hand, plus the main-hand item when it is a two-handed weapon and something goes to the off hand. The first displaced item takes the source slot if the source `Accepts` it; the rest go to the source container by automatic placement (step 3). If any displaced item has nowhere to go, the move is rejected.
    7. Instances travel with their stack. A change to an `Equipment` container enables its owner's `EquipmentChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Move_ToEmptySlot() { /* tail ×5 slot 0 → slot 4: slot 4 has 5, slot 0 empty */ }
[Test] public void Move_PartialSplitsStack() { /* tail ×5, count 2 → slot 0 has 3, slot 4 has 2 */ }
[Test] public void Move_MergeRespectsMaxStack() { /* slot 0 tail 98, slot 1 tail 5, move 1 → 0: slot 0 99, slot 1 4 */ }
[Test] public void Move_DifferentItems_Swap() { /* sword slot 0, tail slot 1, move 0 → 1: swapped */ }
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
[Test] public void ToStash_FromCharacterInLocation_Rejected() { /* hero in arena, move tail → stash → rejected; after recall → moved */ }
[Test] public void EquipInLocation_Allowed() { /* hero in arena equips a sword from its own inventory → equipped */ }
[Test] public void Move_KeepsInstance() { /* slot with a marker Instance entity moved to the stash → the stash slot has the same Instance */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.ItemCommandTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests.Items` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item moves between inventory, equipment and stash`

---

### Task 5: Economy rules, free first hire and hiring cost

**Files:**
- Create: `Sim/Economy/EconomyRules.cs`
- Modify: `Sim/Locations/LocationBootstrapSystem.cs` (wallet starts with `StartingGold`; `RequireForUpdate<EconomyRules>`), `Sim/Roster/HireCharacterSystem.cs` (`RequireForUpdate<PlayerWallet>` and `<EconomyRules>`; the wallet exists from the first tick because `LocationBootstrapSystem` runs earlier in the same group)
- Modify: `TestConfig.CreateEconomyRules()`; `SimTestWorld` creates it and gains `void SetSingleton<T>(T value) where T : unmanaged, IComponentData` (replaces a singleton, used before the first tick) and `long Gold { get; set; }` (the wallet)
- Test: `Tests/EditMode/Economy/EconomyTests.cs`

**Interfaces:**
- Produces:
  - `struct EconomyRules : IComponentData { long StartingGold; int HireCost; int FreeHires; int SellPricePercent; int CalculateHireCost(int hiredCount) /* hiredCount < FreeHires ? 0 : HireCost */; long CalculateSellPrice(int price, int count) /* (long)price * count * SellPricePercent / 100 */; }` (singleton)
  - `HireCharacterSystem`: `hiredCount` = characters that exist (characters are never destroyed) plus those hired earlier in this update; wallet gold `< CalculateHireCost(hiredCount)` → `CommandRejectedEvent` ("Not enough gold."); otherwise pay and hire. The tutorial around the first hire is UI (Plan 04).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Wallet_StartsWithStartingGold() { /* SetSingleton(economy with StartingGold 70), Tick → Gold 70 */ }
[Test] public void FirstHire_FreeWithNoGold() { /* StartingGold 0, HireCost 50, FreeHires 1 → first Hire succeeds, Gold 0 */ }
[Test] public void SecondHire_NotEnoughGold_Rejected() { /* then a second Hire → Entity.Null, one rejection, Gold 0 */ }
[Test] public void SecondHire_PaysCost() { /* Gold set to 120 after the first hire → second hire, Gold 70 */ }
[Test] public void SellPrice_PercentOfTotal() => Assert.That(Rules().CalculateSellPrice(40, 3), Is.EqualTo(30));
[Test] public void SellPrice_RoundsDown() => Assert.That(Rules().CalculateSellPrice(3, 1), Is.EqualTo(0));
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Economy` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS (TestConfig hiring is free).
- [ ] **Step 5: Commit** `feat(sim): economy rules, free first hire and hiring cost`

---

### Task 6: Tiered shop: buying and selling

**Files:**
- Create: `Sim/Economy/ShopRequests.cs`, `BuyItemSystem.cs`, `SellItemSystem.cs`; `Authoring/ContentAssets/ShopAsset.cs`
- Modify: content model (definitions, blob, builder), `ItemAsset` (+ `Price`, `Tier`), converter; `TestContent`
- Modify: `SimTestWorld` — `Buy(string shopKey, string itemKey, int count, ItemContainerRef target)`, `Sell(ItemContainerRef source, int slot, int count = 0)`
- Test: `Tests/EditMode/Economy/ShopTests.cs`

**Interfaces:**
- Consumes: `EconomyRules`, `PlayerWallet`, `ItemContainers` (`GetInventory`, `IsInHub`), `InventoryEditor.CalculateCapacity/TryAdd/TryRemove`.
- Produces:
  - `ItemDefinition.Price` / `ItemBlob.Price` (`int >= 0`) and `ItemDefinition.Tier` / `ItemBlob.Tier` (`int >= 0`; the shop groups its goods by it, 0 = no tier). `ShopDefinition { string Key; List<string> Items; }` → `ShopBlob { ContentId Id; BlobArray<ContentId> ItemIds; bool Sells(ContentId itemId); }`, `ContentBlob.Shops` + `FindShop`; unknown item keys throw `KeyNotFoundException`, negative price or tier throws `ArgumentOutOfRangeException`. `ShopAsset { List<ItemAsset> Items; }`.
  - `TestContent`: price / tier — `rat_tail` 4 / 0, `rusty_sword` 40 / 1, `wooden_shield` 30 / 1, `leather_cap` 30 / 1, `iron_sword` 150 / 2, `great_axe` 200 / 2, `copper_ring` 60 / 0; new item `rage_potion` (Consumable, MaxStack 20, price 15, tier 0; its use skill arrives in Task 9); shop `general_store` selling `rusty_sword`, `wooden_shield`, `leather_cap`, `iron_sword`, `great_axe`, `rage_potion`.
  - `struct BuyItemRequest : IComponentData { ContentId ShopId; ContentId ItemId; int Count; ItemContainerRef Target; }`, `struct SellItemRequest : IComponentData { ItemContainerRef Source; int Slot; int Count /* 0 = whole stack */; }`
  - `partial struct SellItemSystem : ISystem` — after `ItemCommandSystem`; source in the hub, slot not empty, valid count → remove, `Gold += CalculateSellPrice(Price, count)`; an equipment source enables `EquipmentChanged`.
  - `partial struct BuyItemSystem : ISystem` — after `SellItemSystem`; known shop that `Sells` the item, `Count >= 1`, target is an `Inventory` container in the hub, `Gold >= Price * Count`, `CalculateCapacity >= Count` (always true for the stash) → subtract gold, `TryAdd`. Any failure rejects with gold and containers untouched.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Buy_IntoStash_TakesGold() { /* Gold 100, buy 2 rage_potion into the stash → Gold 70, stash has 2 */ }
[Test] public void Buy_IntoPoolCharacter() { /* buy rusty_sword into a pool hero's inventory → slot 0 sword, Instance Null */ }
[Test] public void Buy_NotEnoughGold_Rejected() { /* Gold 30, buy rusty_sword → rejected, Gold 30, stash empty */ }
[Test] public void Buy_IntoFullInventory_RejectedGoldKept() { /* hero inventory full of caps, Gold 100, buy sword into it → rejected, Gold 100 */ }
[Test] public void Buy_NotSoldHere_Rejected() { /* copper_ring → rejected */ }
[Test] public void Buy_IntoEquipmentOrLocation_Rejected() { /* target Equipment → rejected; hero in arena as target → rejected */ }
[Test] public void Sell_StackGivesGold() { /* 10 rat_tail in the stash, sell all → 10 gold, stash empty */ }
[Test] public void Sell_Partial() { /* sell 4 of 10 → 4 gold, 6 left */ }
[Test] public void Sell_Equipped_RemovesBonus() { /* sword equipped, sell MainHand → 10 gold, Attack 12 after the tick */ }
[Test] public void Sell_FromCharacterInLocation_Rejected() { }
[Test] public void Build_ShopWithUnknownItem_Throws() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Economy|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): tiered shop with buying and selling`

---

### Task 7: Item instances and scroll enhancement

**Files:**
- Create: `Sim/Content/ScrollCategory.cs`, `ScrollType.cs`; `Sim/Items/ItemInstanceComponents.cs`, `ItemInstanceFactory.cs`, `EnhancementRules.cs`, `EnhanceItemSystem.cs`, `AttachItemInstanceSystem.cs`, `ItemEvents.cs`
- Modify: `Sim/Content/ItemKind.cs` (+ `Scroll = 30`), content model, `ItemAsset`, converter, `TestContent`; `Sim/Items/ItemRequests.cs` (+ `EnhanceItemRequest`), `ApplyEquipmentStatsSystem` (enhancement bonus), `Sim/Economy/SellItemSystem.cs` (destroys the sold instance); `TestConfig.CreateEnhancementRules()` + `SimTestWorld` singleton and helper `Enhance(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot)`
- Test: `Tests/EditMode/Items/EnhancementTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor`, `SimRandom`, `PersistentIdAllocator`, `SharedStash`.
- Produces:
  - `enum ScrollCategory { None = 0, Weapon = 10, Armor = 20 }`, `enum ScrollType { Normal = 0, Stable = 10 }`.
  - Content, items that can be enhanced: `ItemDefinition.MaxEnhancementLevel` (0 = cannot be enhanced), `ScrollCategory EnhanceWith`, `List<StatModifier> EnhancementModifiers` (added once per level, tagged with `SourceItemId`), `string? CrystalItem`, `int CrystalCount`. Scrolls: `ItemKind.Scroll` with `ItemDefinition.ScrollCategory` and `ScrollType`. Blob mirrors them (`CrystalItemId`). Builder: `MaxEnhancementLevel > 0` needs an `Equipment` item, `EnhanceWith != None`, enhancement modifiers and a crystal yield; a crystal yield (any equipment may have one, Task 8 dismantles it) is a `Resource` crystal item with `CrystalCount >= 1`; a `Scroll` needs `ScrollCategory != None`; other kinds have none of these. `ItemAsset` gets all of these (crystal as `ItemAsset`).
  - `TestContent`: `iron_sword` max 10, Weapon, per level Attack +1, crystals `crystal` ×2; `great_axe` max 10, Weapon, per level Attack +2, crystals ×3; `leather_cap` max 5, Armor, per level MaxHp +5, crystals ×1; `rusty_sword` and `wooden_shield` max 0, crystals ×1; `copper_ring` max 0, no crystals. New items: `crystal` (Resource, MaxStack 999, price 1), `weapon_scroll` (Scroll, Weapon, Normal, MaxStack 99, price 20, tier 1), `stable_weapon_scroll` (Scroll, Weapon, Stable, MaxStack 99, price 100, tier 2), `armor_scroll` (Scroll, Armor, Normal, MaxStack 99, price 15, tier 1); `general_store` also sells the three scrolls.
  - `struct ItemInstance : IComponentData { ContentId ItemId; }`, `struct Enhancement : IComponentData { int Level; }`, `struct PendingItemInstance : IComponentData { ItemContainerRef Container; int Slot; }`.
  - `struct ItemInstanceFactory { ItemInstanceFactory(EntityCommandBuffer commands); Entity Create(ContentId itemId, ulong persistentId, int enhancementLevel); }` — `ItemInstance`, `PersistentId`, `Enhancement`.
  - `struct EnhancementRules : IComponentData { int ChanceDropPerLevelPermille; int MinChancePermille; int CalculateSuccessChancePermille(int level) /* max(MinChancePermille, 1000 - level * ChanceDropPerLevelPermille) */; int CalculateCrystalCount(int baseCount, int level) /* baseCount * (level + 1) */; }` — `level` is the current level.
  - `struct EnhanceItemRequest : IComponentData { ItemContainerRef Container; int Slot; ItemContainerRef ScrollContainer; int ScrollSlot; }` (the UI drops a scroll on an item); `enum EnhanceOutcome { Succeeded = 0, Failed = 10, Destroyed = 20 }`; `struct ItemEnhancedEvent : IComponentData { ItemContainerRef Container; int Slot; ContentId ItemId; int Level; EnhanceOutcome Outcome; }` (+ `SimEvent`).
  - `partial struct EnhanceItemSystem : ISystem` — after `BuyItemSystem`. Checks: both containers in the hub; the item has `MaxEnhancementLevel > 0` and its level is below it; the scroll slot holds a `Scroll` whose category equals the item's `EnhanceWith`; no other request this tick already touched this fresh slot (its instance is still pending) → otherwise reject, nothing used. Then remove one scroll and roll `SimRandom.RollPermille(CalculateSuccessChancePermille(level))`:
    - success: an existing instance's `Enhancement.Level++`; a fresh item gets `ItemInstanceFactory.Create(itemId, allocator.Allocate(), 1)` plus `PendingItemInstance { Container, Slot }`.
    - failure with a stable scroll: nothing else changes.
    - failure with a normal scroll: the slot is cleared, its instance (if any) destroyed, `CalculateCrystalCount(CrystalCount, level)` crystals added to the stash.
    - emits `ItemEnhancedEvent`; an equipment container enables `EquipmentChanged`.
  - `partial struct AttachItemInstanceSystem : ISystem` — right after `EnhanceItemSystem`; for each `PendingItemInstance`: if the slot still holds that item with no instance → set `Instance`, else destroy the orphan; remove `PendingItemInstance`. (A command buffer entity is only real after playback, so the slot is filled one system later; guidelines 4.3.)
  - `ApplyEquipmentStatsSystem` adds `EnhancementModifiers` × `Enhancement.Level` (Flat and Percent multiplied; `ComponentLookup<Enhancement>.TryGetComponent` gives 0 for a fresh item).
  - `SellItemSystem` destroys the sold stack's instance.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Rules_ChanceFallsToFloor() { /* 0 → 1000, 1 → 920, 9 → 280, 20 → 200 */ }
[Test] public void Rules_CrystalsGrowWithLevel() => Assert.That(Rules().CalculateCrystalCount(2, 3), Is.EqualTo(8));
[Test] public void Enhance_FreshItem_CreatesInstanceAtLevelOne()
{
    // iron_sword and 2 weapon_scroll in the stash → after the tick: one ItemInstance entity, the stash slot's Instance is it,
    // Enhancement.Level 1, 1 scroll left, one ItemEnhancedEvent { Outcome = Succeeded, Level = 1 }
}
[Test] public void Enhance_Equipped_RaisesAttack() { /* equipped iron_sword enhanced twice → Attack 12 + 6 + 2 = 20 */ }
[Test] public void Enhance_WrongScrollCategory_Rejected() { /* armor_scroll on iron_sword → rejected, scroll kept */ }
[Test] public void Enhance_ItemWithoutEnhancement_Rejected() { /* rusty_sword (low shop tier) and copper_ring → rejected */ }
[Test] public void Enhance_AtItemMax_Rejected() { /* leather_cap at level 5 → rejected, scroll kept */ }
[Test] public void NormalScroll_Failure_DestroysItemGivesCrystals()
{
    // rules: ChanceDropPerLevelPermille 1000, MinChancePermille 0; equipped iron_sword reaches level 1, the next attempt fails
    // → MainHand empty, no ItemInstance entities, stash crystal 2 * (1 + 1) = 4, Attack 12, event Outcome Destroyed
}
[Test] public void StableScroll_Failure_KeepsItemAndLevel() { /* same rules, stable_weapon_scroll → still level 1, scroll used, event Failed */ }
[Test] public void Enhance_CharacterInLocation_Rejected() { }
[Test] public void Enhance_SameFreshItemTwiceInOneTick_OneInstance() { /* two requests → one instance, level 1, the second rejected and its scroll kept */ }
[Test] public void Move_KeepsInstanceAndLevel() { /* iron_sword at level 1 moved stash → hero inventory → equipped: same instance, Attack 19 */ }
[Test] public void Sell_DestroysInstance() { /* iron_sword at level 1 sold → no ItemInstance entities, gold +37 (base price) */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.EnhancementTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item instances and scroll enhancement`

---

### Task 8: Dismantling equipment into crystals

**Files:**
- Create: `Sim/Items/DismantleItemSystem.cs`
- Modify: `Sim/Items/ItemRequests.cs` (+ `DismantleItemRequest`), `ItemEvents.cs` (+ `ItemDismantledEvent`); `SimTestWorld.Dismantle(ItemContainerRef container, int slot)`
- Test: `Tests/EditMode/Items/DismantleTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor`, `EnhancementRules.CalculateCrystalCount`, crystal yield of `ItemBlob` (Task 7).
- Produces:
  - `struct DismantleItemRequest : IComponentData { ItemContainerRef Container; int Slot; }`; `struct ItemDismantledEvent : IComponentData { ContentId ItemId; ContentId CrystalItemId; int CrystalCount; }` (+ `SimEvent`).
  - `partial struct DismantleItemSystem : ISystem` — after `AttachItemInstanceSystem`; rejects a container outside the hub, an empty slot, or an item without a crystal yield; otherwise clears the slot, destroys its instance, adds `CalculateCrystalCount(CrystalCount, level)` crystals to the stash, emits the event; an equipment container enables `EquipmentChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Dismantle_GivesCrystalsToStash() { /* rusty_sword in a pool hero's inventory → slot empty, stash crystal 1, one ItemDismantledEvent */ }
[Test] public void Dismantle_EnhancedItem_GivesMore() { /* iron_sword at level 2 in the stash → crystal 2 * 3 = 6, no ItemInstance entities */ }
[Test] public void Dismantle_Equipped_RemovesBonus() { /* equipped rusty_sword → Attack 12 after the tick */ }
[Test] public void Dismantle_NoCrystalYield_Rejected() { /* copper_ring and rat_tail → rejected, items kept */ }
[Test] public void Dismantle_CharacterInLocation_Rejected() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.DismantleTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests.Items` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): dismantle equipment into crystals`

---

### Task 9: Buff consumables on the skill bar

**Files:**
- Create: `Sim/Roster/SetSkillBarSlotSystem.cs`
- Modify: `Sim/Roster/CharacterComponents.cs` (`SkillBarSlot.ItemId`), `RosterRequests.cs` (+ `SetSkillBarSlotRequest`); `Sim/Units/UnitComponents.cs` (`ActionIntent.ItemId`, `SkillUseResult.NoItem = 50`); `Sim/Combat/SkillExecutionSystem.cs`; `Sim/AI/CharacterDecisionSystem.cs`; content model (`ItemDefinition.UseSkill`), `ItemAsset` (+ `SkillAsset UseSkill`), converter, `TestContent`
- Modify: `SimTestWorld` — `SetSkillBarSlot(Entity character, int slot, string? skillKey, string? itemKey, bool isLooped)`; `OrderSkill` gets an optional `string? itemKey`
- Test: `Tests/EditMode/Items/ConsumableTests.cs`

**Interfaces:**
- Produces:
  - Content: `ItemDefinition.UseSkill` (required for `Consumable`, forbidden for other kinds) → `ItemBlob.UseSkillId`. `TestContent`: skill `drink_rage` (Self, Range 0, Cooldown 300, 0%, effect `rage_fx`), effect `rage_fx` (buff, 200 ticks, Attack +30%), `rage_potion.UseSkill = "drink_rage"`.
  - `SkillBarSlot` gains `ContentId ItemId`; a slot holds a skill or an item, never both.
  - `ActionIntent` gains `ContentId ItemId` (none for plain skills). `SkillExecutionSystem`: after the cooldown check, an intent with an item and a user whose inventory holds none → `NoItem`; when the skill is `Used`, one item is removed with `InventoryEditor.TryRemove`.
  - `CharacterDecisionSystem.TryUseLoopedSkill`: an item slot uses the item's `UseSkillId` and is skipped while the character's inventory has none of it; `Act` passes the item id.
  - `struct SetSkillBarSlotRequest : IComponentData { Entity Character; int Slot; ContentId SkillId; ContentId ItemId; bool IsLooped; }`; `partial struct SetSkillBarSlotSystem : ISystem` — `SimCommandGroup`, after `ItemCommandSystem`. Rejects a slot out of range, both ids set, a skill that is not a non-basic skill of the character's class, an item that is not a consumable. Both ids none clears the slot. The same skill or item in another slot is moved (that slot is cleared). Allowed anywhere, also during combat.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Build_ConsumableWithoutUseSkill_Throws() { }
[Test] public void SetBarSlot_PotionLooped() { /* slot 2 ← rage_potion looped → bar[2] { ItemId = rage_potion, IsLooped = true } */ }
[Test] public void SetBarSlot_ForeignOrBasicSkill_Rejected() { /* "bite" and "slash" → rejected */ }
[Test] public void SetBarSlot_SameSkillMoves() { /* battle_cry from slot 0 to 3 → slot 0 empty */ }
[Test] public void LoopedPotion_UsedOnceWhileEffectLasts()
{
    // hero in arena, 2 potions, bar slot 1 = looped potion (battle_cry in slot 0 goes first) → within 3 ticks rage_fx active, 1 potion left;
    // 100 ticks later still 1 potion (buff active and skill on cooldown)
}
[Test] public void LoopedPotion_NoneLeft_AttacksContinue() { /* field, looped potion, 0 potions → a rat dies within 600 ticks */ }
[Test] public void ItemSkill_NoItem_Result() { /* OrderSkill drink_rage with item rage_potion and an empty inventory → LastSkillResult NoItem, no effect */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Items.ConsumableTests|Pit.Tests.Combat|Pit.Tests.AI"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): buff consumables on the skill bar`

---

### Task 10: Kill quests: content, chains and quest log

**Files:**
- Create: `Sim/Quests/QuestComponents.cs`, `QuestRequests.cs`, `TakeQuestSystem.cs`, `AbandonQuestSystem.cs`; `Authoring/ContentAssets/QuestAsset.cs`, `QuestRewardEntry.cs`
- Modify: content model, converter, `TestContent`; `SimConfig` (+ `MaxActiveQuests`), `TestConfig`; `PlayerStateBootstrapSystem` (creates the quest log); `SimTestWorld` — `TakeQuest(string key)`, `AbandonQuest(string key)`, `ActiveQuest[] ActiveQuests`, `ContentId[] CompletedQuests`
- Test: `Tests/EditMode/Quests/QuestLogTests.cs`

**Interfaces:**
- Produces:
  - `QuestDefinition { string Key; string Enemy; int KillCount; string? Location /* null = any location */; string? Requires /* a quest that must be completed first */; bool IsRepeatable; int RewardGold; List<QuestRewardDefinition> RewardItems; }`, `QuestRewardDefinition { string Item; int Count; }` → `QuestBlob { ContentId Id; ContentId EnemyId; int KillCount; ContentId LocationId; ContentId RequiredQuestId; bool IsRepeatable; int RewardGold; BlobArray<QuestRewardBlob> RewardItems; }`, `QuestRewardBlob { ContentId ItemId; int Count; }`, `ContentBlob.Quests` + `FindQuest`. Builder: unknown enemy/location/item/required quest → `KeyNotFoundException`; `KillCount < 1`, reward `Count < 1` or a chain that loops back to itself → `ArgumentOutOfRangeException`.
  - `TestContent`: `rat_hunt` (rat ×3 in `field`, repeatable, 30 gold, `rage_potion` ×1); `king_slayer` (rat_king ×1, any location, requires `rat_hunt`, one-time, 100 gold, `copper_ring` ×1).
  - `struct QuestLog : IComponentData {}` (singleton tag) with buffers `ActiveQuest : IBufferElementData { ContentId QuestId; int Progress; }` (UI shows `Progress / KillCount` live) and `CompletedQuest : IBufferElementData { ContentId QuestId; }` (every quest completed at least once, repeatable or not; chains and one-time quests read it).
  - `struct TakeQuestRequest : IComponentData { ContentId QuestId; }`, `struct AbandonQuestRequest : IComponentData { ContentId QuestId; }`.
  - `TakeQuestSystem` — after `DismantleItemSystem`; rejects an unknown quest, one already active, a completed one-time quest, a quest whose required quest is not completed, or `MaxActiveQuests` reached; else appends `{ QuestId, 0 }`. `AbandonQuestSystem` — after it; removes the active entry (progress is lost), rejects when not active.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Take_AddsActiveWithZeroProgress() { }
[Test] public void Take_AlreadyActive_Rejected() { }
[Test] public void Take_ChainNotUnlocked_Rejected() { /* king_slayer before rat_hunt is completed → rejected */ }
[Test] public void Take_ChainUnlocked_Allowed() { /* CompletedQuest rat_hunt added by the test → king_slayer taken */ }
[Test] public void Take_CompletedOneTime_Rejected() { /* CompletedQuest rat_hunt and king_slayer → king_slayer rejected, rat_hunt (repeatable) allowed */ }
[Test] public void Take_OverLimit_Rejected() { /* MaxActiveQuests 1 → second quest rejected */ }
[Test] public void Abandon_RemovesQuest() { }
[Test] public void Build_QuestUnknownEnemy_Throws() { }
[Test] public void Build_QuestChainLoop_Throws() { /* rat_hunt.Requires = "king_slayer" → throws */ }
// ContentAssetConverterTests
[Test] public void Convert_QuestReferencesBecomeKeys() { /* QuestAsset with EnemyAsset "rat", LocationAsset "field", Requires QuestAsset, reward ItemAsset "rat_tail" ×2 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Quests|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): kill quest content, chains and quest log`

---

### Task 11: Quest progress and claiming rewards

**Files:**
- Create: `Sim/Quests/QuestProgressSystem.cs`, `TurnInQuestSystem.cs`
- Modify: `QuestRequests.cs` (+ `TurnInQuestRequest`); `SimTestWorld.TurnInQuest(string key)`
- Test: `Tests/EditMode/Quests/QuestProgressTests.cs`

**Interfaces:**
- Consumes: `UnitDiedEvent`, `UnitDiedEventOrder`, `LocationLookup`, `ItemContainers`, `InventoryEditor`, `PlayerWallet`.
- Produces:
  - `partial struct QuestProgressSystem : ISystem` — `SimRewardGroup`, `[UpdateAfter(typeof(KillRewardSystem))]`, `[UpdateBefore(typeof(EnemyDeathSystem))]` (the victim entity still exists); deaths in `UnitDiedEventOrder`; a death counts when the victim is an enemy and the killer is a character in a group (as in `KillRewardSystem`); every active quest whose `EnemyId` matches the victim's definition and whose `LocationId` is none or the death location's definition gets `Progress = min(KillCount, Progress + 1)`.
  - `struct TurnInQuestRequest : IComponentData { ContentId QuestId; }` — sent when the player clicks a finished quest; nothing is claimed automatically. `TurnInQuestSystem` — after `AbandonQuestSystem`; rejects a quest that isn't active or isn't finished; otherwise adds every reward item to the stash (unlimited, so it always fits), `Gold += RewardGold`, removes the active entry and records `CompletedQuest` if it is not there yet.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void KillInQuestLocation_Progresses() { /* rat_hunt; hero group in field; rat with 1 HP killed by a DamageRequest from the hero → progress 1 */ }
[Test] public void KillElsewhere_NotCounted() { /* the same in arena (SpawnEnemy) → progress 0 */ }
[Test] public void AnyLocationQuest_CountsEverywhere() { /* king_slayer unlocked; rat_king spawned in arena and killed → progress 1 */ }
[Test] public void Progress_CapsAtKillCount() { /* 4 rat kills → progress 3, quest still active (not claimed) */ }
[Test] public void KillByCharacterOutsideAGroup_NotCounted() { /* killer is a pool character entity → progress 0 */ }
[Test] public void TurnIn_GivesGoldAndItemsToStash() { /* rat_hunt finished → Gold +30, stash rage_potion 1, quest gone, CompletedQuest has it, may be taken again */ }
[Test] public void TurnIn_UnlocksChain() { /* after claiming rat_hunt, TakeQuest king_slayer succeeds */ }
[Test] public void TurnIn_OneTime_CannotBeTakenAgain() { /* king_slayer claimed → Take rejected */ }
[Test] public void TurnIn_Unfinished_Rejected() { /* progress 2 of 3 → rejected, nothing given */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Quests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): quest progress and claiming rewards`

---

### Task 12: Command senders for items, shop and quests

**Files:**
- Create: `App/SimRequestWriter.cs`, `IItemCommandSender.cs`, `ItemCommandSender.cs`, `IShopCommandSender.cs`, `ShopCommandSender.cs`, `IQuestCommandSender.cs`, `QuestCommandSender.cs`
- Modify: `App/SimInstaller.cs`
- Test: `Tests/EditMode/App/ItemEconomyCommandTests.cs`

**Interfaces:**
- Produces (one small interface per feature area, guidelines 7.1):
  - `sealed class SimRequestWriter { SimRequestWriter(World world); void Write<T>(T request) where T : unmanaged, IComponentData; }` — creates one request entity. `SimCommandSender` stays as it is.
  - `interface IItemCommandSender { void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count); void EnhanceItem(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot); void DismantleItem(ItemContainerRef container, int slot); void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped); }`
  - `interface IShopCommandSender { void Buy(ContentId shopId, ContentId itemId, int count, ItemContainerRef target); void Sell(ItemContainerRef source, int slot, int count); }`
  - `interface IQuestCommandSender { void Take(ContentId questId); void Abandon(ContentId questId); void TurnIn(ContentId questId); }`
  - Implementations take `SimRequestWriter` by constructor; `SimInstaller` registers the writer and the three senders as singletons.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Container_ResolvesFeatureSenders() { /* SimInstaller(world) → IItemCommandSender, IShopCommandSender, IQuestCommandSender resolve */ }
[Test] public void ItemSender_WritesRequests() { /* each method → one request entity with the given fields */ }
[Test] public void ShopSender_WritesRequests() { }
[Test] public void QuestSender_WritesRequests() { }
[Test] public void SentBuy_IsProcessedBySimulation() { /* SimTestWorld + ShopCommandSender, Gold 100 → after Tick the stash has the potion */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.App` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — expected: PASS.
- [ ] **Step 5: Commit** `feat(app): command senders for items, shop and quests`

---

### Task 13: Save model, writer and JSON

**Files:**
- Modify: `Packages/manifest.json` (+ `com.unity.nuget.newtonsoft-json`, latest compatible version)
- Create: `Scripts/Save/Pit.Save.asmdef` (refs `Pit.Sim`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`; `overrideReferences: true`, precompiled `Newtonsoft.Json.dll`) + `csc.rsp` (`-nullable:enable`)
- Create: `Save/Records/SaveGame.cs`, `CharacterRecord.cs`, `GroupRecord.cs`, `ItemSlotRecord.cs`, `EquipmentSlotRecord.cs`, `SkillBarSlotRecord.cs`, `ItemInstanceRecord.cs`, `QuestRecord.cs`; `Save/SaveWriter.cs`, `Save/SaveSerializer.cs`
- Modify: `Sim/Content/ContentId.cs` (+ `ContentId(int value)` for ids read back from saves); test asmdef refs `Pit.Save` and `Newtonsoft.Json.dll`
- Test: `Tests/EditMode/Save/SaveWriterTests.cs`

**Interfaces:**
- Produces (plain `sealed class`es with public fields; lists never null):
  - `SaveGame { int Version = 1; uint Tick; ulong NextPersistentId; uint RandomState; long Gold; List<CharacterRecord> Characters; List<GroupRecord> Groups; List<ItemSlotRecord> Stash; List<ItemInstanceRecord> Instances; List<QuestRecord> ActiveQuests; List<int> CompletedQuests; }`
  - `CharacterRecord { ulong Id; string Name; int ClassId; int Level; long Xp; ControlMode Control; List<ItemSlotRecord> Inventory; List<EquipmentSlotRecord> Equipment; List<SkillBarSlotRecord> SkillBar; }`; `GroupRecord { ulong Id; List<ulong> Members; int LocationId /* 0 = hub */; }`; `ItemSlotRecord { int Slot; int ItemId; int Count; ulong InstanceId /* 0 = none */; }`; `EquipmentSlotRecord { int Slot /* layout index */; int ItemId; ulong InstanceId; }`; `SkillBarSlotRecord { int Slot; int SkillId; int ItemId; bool IsLooped; }`; `ItemInstanceRecord { ulong Id; int ItemId; int EnhancementLevel; }`; `QuestRecord { int QuestId; int Progress; }`.
  - `sealed class SaveWriter { SaveGame Write(World world); }` — completes jobs first; only non-empty slots; characters, groups and instances ordered by `PersistentId`; a group's `LocationId` is its location's `DefinitionId` value.
  - `sealed class SaveSerializer { string Serialize(SaveGame save); SaveGame Deserialize(string json); }` — Newtonsoft, enums as names, indented; `Deserialize` throws `NotSupportedException` for `Version > 1` and `FormatException` for invalid JSON.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Write_CapturesRosterAndItems()
{
    // gold 120; hero "a" level 2 xp 30, inventory tail ×5 in slot 3, iron_sword at level 2 in MainHand, copper_ring in slot 7; hero "b" in a hub group with "a";
    // stash potion ×2 in slot 0 and crystal ×4 in slot 2; rat_hunt active with progress 1; rat_hunt completed before
    // → every field above appears in the SaveGame with PersistentIds and slot indices, and Instances has the sword with level 2
}
[Test] public void Write_SkipsEmptySlots() { /* fresh hero → Inventory and Equipment empty lists, SkillBar has battle_cry only */ }
[Test] public void Write_GroupInLocation_StoresLocationId() { /* group in field → LocationId == ContentId("field").Value */ }
[Test] public void Serializer_RoundTrip() { /* Serialize → Deserialize → Serialize gives the same JSON */ }
[Test] public void Serializer_NewerVersion_Throws() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Save` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — expected: PASS.
- [ ] **Step 5: Commit** `feat(save): save records, writer and JSON serializer`

---

### Task 14: Save loader

**Files:**
- Create: `Save/SaveLoader.cs`, `Save/SaveLoadReport.cs`
- Test: `Tests/EditMode/Save/SaveLoaderTests.cs`

**Interfaces:**
- Consumes: `CharacterFactory` (Task 2), `ItemInstanceFactory` (Task 7), `LevelingRules`, `ContentDatabase`, `SharedStash`, `QuestLog`, `PlayerWallet`.
- Produces:
  - `sealed class SaveLoadReport { IReadOnlyList<string> Warnings; }`
  - `sealed class SaveLoader { SaveLoadReport Load(World world, SaveGame save); }` — preconditions (else `InvalidOperationException`): the bootstrap ran (stash, quest log and wallet exist) and no `Character` exists. One `EntityCommandBuffer` played back at the end; `SetBuffer` for buffers that hold instance entities so deferred entities are remapped (guidelines 4.3). Order: clock tick, random state, gold; instances with their saved `PersistentId` (unknown item → warning, skipped); characters through `CharacterFactory` with saved id, then level, XP, `BaseStats = CalculateBaseStats(class, level)`, control mode, inventory, equipment by layout index, skill bar, `StatsDirty` and `EquipmentChanged` enabled (unknown class → character skipped with a warning; unknown item or skill → that slot left empty with a warning; an item that no longer fits its equipment slot → moved to the stash with a warning; inventory or layout indices past the current size → item moved to the stash with a warning); stash slots at their saved indices; quests (unknown → warning); groups with their saved id and the surviving members (none left → skipped); a group with a location gets a `SendGroupRequest` so it re-enters on the next tick at the entry point with full health; `NextPersistentId = max(saved, highest loaded id + 1)`.
  - Not restored by design: positions, health, effects, cooldowns, enemies, ground items, the observed group (the game resumes in the hub view).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void RoundTrip_HubState_SameRecords()
{
    // world A: the state of Task 13's Write_CapturesRosterAndItems (groups in the hub) → SaveWriter → JSON
    // world B: Tick once (bootstrap), Load(Deserialize(json)) → SaveWriter on B serializes to the same JSON
}
[Test] public void Load_AppliesEquipmentStats() { /* iron_sword level 2 in MainHand → after one tick Attack 12 + 6 + 2 = 20 */ }
[Test] public void Load_GroupInLocation_ReentersNextTick() { /* saved in field → after one tick members are units in field near the entry with full HP */ }
[Test] public void Load_AllocatorContinuesAfterLoadedIds() { /* next hired character gets a PersistentId above every loaded one */ }
[Test] public void Load_UnknownContent_SkippedWithWarnings()
{
    // JSON with a character of class 999 and a known character holding item 999 in slot 0
    // → one character loaded, its slot 0 empty, two warnings, no exception
}
[Test] public void Load_IntoWorldWithCharacters_Throws() { }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Save` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(save): save loader with content checks`

---

### Task 15: Save service and composition

**Files:**
- Create: `Save/ISaveStore.cs`, `FileSaveStore.cs`, `ISaveService.cs`, `SaveService.cs`; `App/SaveInstaller.cs`, `App/SaveSession.cs`
- Modify: `App/PitLifetimeScope.cs` (installs `SaveInstaller` with `Path.Combine(Application.persistentDataPath, "save.json")`), `Pit.App.asmdef` (+ `Pit.Save`)
- Test: `Tests/EditMode/Save/SaveServiceTests.cs`

**Interfaces:**
- Produces:
  - `interface ISaveStore { void Write(string json); bool TryRead(out string json); }`; `sealed class FileSaveStore : ISaveStore { FileSaveStore(string path); }` — writes to `path + ".tmp"` then replaces the file, so a crash never leaves half a save.
  - `interface ISaveService { void Save(); SaveLoadReport? Load(); }` (`null` = no save exists); `sealed class SaveService : ISaveService { SaveService(World world, ISaveStore store, SaveSerializer serializer, SaveWriter writer, SaveLoader loader); }`.
  - `sealed class SaveSession : ITickable, IInitializable, IDisposable { SaveSession(World world, ISaveService saves); }` — loads once, on the first tick where the stash exists (the bootstrap ran), logging the report's warnings through `Debug.LogWarning`; saves on `Application.quitting`. Saving from the hub UI comes with Plan 04.
  - `sealed class SaveInstaller : IInstaller { SaveInstaller(string savePath); }` — registers store, serializer, writer, loader, service and `RegisterEntryPoint<SaveSession>()`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void FileStore_WriteThenRead() { /* temp directory; Write("x") → TryRead gives "x"; no .tmp file left */ }
[Test] public void FileStore_MissingFile_ReadsNothing() { }
[Test] public void Service_SaveThenLoadIntoFreshWorld() { /* in-memory ISaveStore; hire + gold in world A, Save; world B ticked once, Load → same character name and gold */ }
[Test] public void Session_LoadsOnceAfterBootstrap() { /* fake ISaveService counting Load calls: session.Tick() before the simulation's first tick → 0 loads; after sim.Tick() → 1; session.Tick() again → still 1 */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Save` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** — expected: PASS. Enter Play Mode in `Main.unity` and exit: `save.json` appears in `persistentDataPath`; enter again: no errors or warnings in the console.
- [ ] **Step 5: Commit** `feat(app): save service, file store and save session`

---

### Task 16: Config authoring and content assets

**Files:**
- Modify: `Authoring/SimConfigAuthoring.cs` — fields `MaxActiveQuests`, `StartingGold`, `HireCost`, `FreeHires`, `SellPricePercent`, `EnhanceChanceDropPerLevelPermille`, `EnhanceMinChancePermille` (defaults = Global Constraints); `CreateEconomyRules()`, `CreateEnhancementRules()`; the baker adds both
- Create/modify: content assets under `Assets/_Pit/Content/` mirroring `TestContent` (equipment with types, modifiers, prices, tiers and enhancement fields; `crystal`, the three scrolls, `rage_potion`, `drink_rage`, `rage_fx`, shop `general_store`, quests `rat_hunt`, `king_slayer`); the catalog in `SubScenes/Simulation.unity` lists them
- Test: `Tests/EditMode/Authoring/SimConfigAuthoringTests.cs`, `ContentAssetConverterTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Defaults_EconomyAndEnhancement() { /* new GameObject + SimConfigAuthoring → CreateEconomyRules() == { StartingGold 0, HireCost 50, FreeHires 1, SellPricePercent 25 }, CreateEnhancementRules() == { 80, 200 }, CreateSimConfig().MaxActiveQuests 5 */ }
[Test] public void Convert_ThenBuild_FullTestContentMirror() { /* the converter test's asset set extended with the Plan 02 content → Build finds general_store, weapon_scroll and king_slayer */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Authoring` — expected: FAIL.
- [ ] **Step 3: Implement**, then create the assets with a throwaway editor script through `-executeMethod` (guidelines 6) and delete the script.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Authoring` — expected: PASS. Open `Main.unity`: the Entities Hierarchy shows `EconomyRules` and `EnhancementRules` on the config entity.
- [ ] **Step 5: Commit** `feat(authoring): economy, enhancement and quest content`

---

### Task 17: Economy loop, determinism and docs

**Files:**
- Modify: `Tests/EditMode/Support/SimStateHasher.cs` — adds the stash, every character's equipment, item instances (id, item, level), the quest log
- Test: `Tests/EditMode/Integration/EconomyLoopTests.cs`
- Modify: `docs/architecture/dots-guidelines.md`; Roadmap below

- [ ] **Step 1: Write the tests**

```csharp
[Test] public void EconomyLoop_FarmClaimSellBuyEnhance()
{
    // economy: StartingGold 0, HireCost 50, FreeHires 1. Hire (free), take rat_hunt, send to field, 3000 ticks, recall;
    // claim rat_hunt, move every rat_tail to the stash and sell them, Gold += 200 (test top-up, recorded),
    // buy rusty_sword, leather_cap and armor_scroll, equip both, enhance the cap with the scroll (rules with chance 1000)
    // → cap at level 1 in Helmet, Attack 15, MaxHp 110, rage_potion in the stash, gold == every income minus 40 + 30 + 15
}
[Test] public void SameSeedSameRequests_SameHash() { /* the loop above twice with seed 5 → equal StateHash */ }
[Test] public void NoOrphanInstances_AfterLoop() { /* every ItemInstance entity is referenced by exactly one slot of some container */ }
[Test] public void SaveLoad_AfterLoop_SameRecords() { /* save after the loop, load into a fresh world → SaveWriter gives the same JSON */ }
```

- [ ] **Step 2: Run** the full suite `tools/run-editmode-tests.ps1` — all PASS, including Plan 01's integration and performance tests. A failure is fixed in the task that owns the code, never by weakening the test.
- [ ] **Step 3: Update docs** — `dots-guidelines.md`: 4.7 (lazy item instances and `PendingItemInstance`, `ItemContainerRef`, the unlimited stash, the append-only equipment layout, equipment modifiers tagged with `SourceItemId`, item ops split into `ItemCommandSystem` for moves and one system per economy action), 4.3 (`PlayerStateBootstrapSystem`; enhancement rolls share `SimRandom` with combat, so the same requests are needed to reproduce a run), section 2 (`Pit.Save` uses Newtonsoft JSON), anything else this plan decided.
- [ ] **Step 4: Commit** `test(sim): economy loop, determinism and save after play`

---

## Roadmap (after this plan)

- **Plan 03 — presentation:** as in Plan 01's roadmap, plus equipment sprites: `ItemAsset` gets its layered sprites, and the view draws the six visible slots (main hand, off hand, helmet, armor, gloves, boots) from each character's `EquipmentSlot` buffer.
- **Plan 04 — UI and hub:** as in Plan 01's roadmap, using `IItemCommandSender`, `IShopCommandSender`, `IQuestCommandSender` and `ISaveService`; the first-hire tutorial; the shop grouped by tier; the stash with sorting and search (it is unlimited); live quest progress and claiming; dropping a scroll on an item to enhance it; manual one-shot use of skill-bar slots; autosave when the player returns to the hub view.
- **Second layer (spec 6):** item sets and set bonuses, gem sockets (a `Socket` buffer on the instance plus its own system), crafting from stash resources and crystals, special items with their own upgrades, new equipment slots with their own upgrade or synthesis methods (appended to the layout).
