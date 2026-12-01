# Plan 02: items and economy — implementation plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Characters wear equipment that changes their stats, items move between inventories, equipment and a shared stash, gold flows through hiring, a shop and kill quests, gear is enhanced with gold and stash resources, buff consumables sit on the skill bar and are used by autobattle, and the whole player state is saved to JSON and loaded back. Everything is covered by EditMode tests and built on Plan 01's code without rewriting it.

**Architecture:** Every item operation is a request entity handled by one system in `SimCommandGroup` (moves by `ItemCommandSystem`, buy/sell/enhance/quests by their own systems); invalid requests become `CommandRejectedEvent`s. A container is addressed by `ItemContainerRef { Owner, Kind }`: a character's or the stash's `InventorySlot` buffer, or a character's `EquipmentSlot` buffer. Item templates live in the content blob; an equipment piece gets its own instance entity (`ItemInstance`, `Enhancement`, `PersistentId`) only when it is first upgraded, until then its slot's `Instance` is `Entity.Null` and it is a fresh copy of its template. Equipment stats are stat modifiers tagged with `SourceItemId`, rebuilt by `ApplyEquipmentStatsSystem` whenever a character's `EquipmentChanged` tag is enabled. Saving is managed code in a new `Pit.Save` assembly: a writer builds DTOs keyed by `PersistentId`, Newtonsoft JSON stores them, a loader recreates the state through the same factories the simulation uses.

**Tech Stack:** Unity 6 LTS, Entities 6.6, Burst, Collections, Mathematics, Unity Physics, Unity Test Framework (EditMode), VContainer, `com.unity.nuget.newtonsoft-json`.

**Spec:** `docs/specs/2026-11-30-iso-rpg-design.md` in the project's shared folder (5.2 hiring and death, 5.3b loot, 5.3c consumables, 5.4 items, 5.5 hub and quests, 5.6 drag & drop, 6 first version, 7 saving). Rules: `CLAUDE.md` and `docs/architecture/dots-guidelines.md`. Built on Plan 01 (`docs/plans/2026-12-01-01-foundation-and-core-sim.md`): its file layout, tick order, `SimTestWorld` and conventions apply unchanged.

**Where it runs:** on Yura's PC (`E:\MyProjects\Pit`) through a Remote Control session, one task at a time: implement, run all EditMode tests, independent reviewer agent, fix, one commit, short report in Russian, wait for Yura's "да/дальше".

## Global Constraints

- Everything in Plan 01's Global Constraints still holds (English only, DI, `static` only when required, naming, SOLID, integer rules math, randomness only through `SimRandom`, determinism by `PersistentId`, tests through `tools/run-editmode-tests.ps1`).
- Equipment slots (spec 5.4, builder's call on the list): `Weapon, Shield, Helmet, Armor, Gloves, Boots` (drawn on the character from Plan 03) and `Ring, Amulet` (stats only). One slot of each kind, 8 in total.
- Items are fixed templates, no random stats (spec 5.4). Upgrades live on the instance entity; a new upgrade kind is a new component plus its own system, never a new field on `InventorySlot`.
- Equipment, level, XP and inventory survive death (spec 5.2): nothing in this plan removes items when a character dies or is recalled.
- Item moves inside one character (inventory ↔ equipment) are allowed anywhere; moves between owners, the stash, the shop, enhancement and quests need every involved character to be in the hub (not in a location).
- Enhancement can fail; a failure costs the gold and materials and keeps the level (builder's call: nothing is lost except resources, matching the "steady progress" goal).
- An enhanced item sells for its base price (enhancement is not refunded).
- Kill quest credit uses the kill reward rule of Plan 01: the killer must be a character in a group at the moment of the kill.
- Values (authoring defaults; `TestConfig` uses them too except where noted): `StashSlotCount = 60`, `MaxActiveQuests = 5`, `StartingGold = 200` (TestConfig: 0), `HireCost = 50` (TestConfig: 0), `SellPricePercent = 25`, `EnhanceMaxLevel = 10`, `EnhanceBaseGoldCost = 50`, `EnhanceChanceDropPerLevelPermille = 80`, `EnhanceMinChancePermille = 200`. TestConfig keeps gold and hiring free so Plan 01 tests, which hire freely and assert exact gold, stay valid; economy tests set their own values with `SimTestWorld.SetSingleton`.
- Item requests are handled in an order derived from their content (owner `PersistentId`, container kind, slot, then the other fields), never by entity index (guidelines 4.2).
- Saves store `ContentId` values and `PersistentId`s, never `Entity`; a save names its format version (`1`).

## Review Focus

1. **Unequipping into a full inventory:** the move is rejected and nothing is lost or duplicated; the item stays equipped and stats are unchanged. → `Unequip_IntoFullInventory_RejectedNothingLost` in Task 4.
2. **An enhanced item changes hands:** moving keeps the same instance and level; selling destroys the instance, so no orphan instance entities remain. → `Move_KeepsInstanceAndLevel`, `Sell_DestroysInstance` in Task 7; `NoOrphanInstances_AfterLoop` in Task 16.
3. **Buying without the gold or the room:** rejected with the gold and every container unchanged. → `Buy_NotEnoughGold_Rejected`, `Buy_NoRoom_RejectedGoldKept` in Task 6.
4. **A save made with content that no longer exists** (a removed class or item): the loader skips those records with warnings and loads everything else without throwing. → `Load_UnknownContent_SkippedWithWarnings` in Task 13.
5. **A looped consumable with none left:** autobattle skips that slot every tick and keeps attacking. → `LoopedPotion_NoneLeft_AttacksContinue` in Task 8.

---

## File structure

```
Packages/manifest.json                     + com.unity.nuget.newtonsoft-json (Task 12)
Assets/_Pit/Scripts/Sim/
  Content/     EquipmentSlotKind.cs; ContentDefinitions.cs, ContentBlob.cs, ContentBlobBuilder.cs (extended per task)
  Core/        PlayerStateBootstrapSystem.cs
  Stats/       StatModifier.cs, StatModifierEditor.cs (extended)
  Items/       EquipmentComponents.cs, ApplyEquipmentStatsSystem.cs, SharedStash.cs, ContainerKind.cs, ItemContainerRef.cs,
               ItemStack.cs, ItemContainers.cs, ItemRequests.cs, ItemCommandSystem.cs, ItemInstanceComponents.cs,
               ItemInstanceFactory.cs, EnhancementRules.cs, EnhanceItemSystem.cs, AttachItemInstanceSystem.cs, ItemEvents.cs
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
                  AttachItemInstanceSystem, TakeQuestSystem, AbandonQuestSystem, TurnInQuestSystem**
SimInputGroup     unchanged
SimActionGroup    unchanged (SkillExecutionSystem consumes items from Task 8)
SimResolveGroup   ApplyEffectSystem, **ApplyEquipmentStatsSystem**, RecalculateStatsSystem, ApplyDamageSystem, DeathSystem
SimRewardGroup    KillRewardSystem, **QuestProgressSystem** (before EnemyDeathSystem), LootDropSystem, EnemyDeathSystem, ...
```

Each new command system is `[UpdateAfter]` the one listed before it.

---

### Task 1: Equipment content

**Files:**
- Create: `Sim/Content/EquipmentSlotKind.cs`
- Modify: `Sim/Content/ContentDefinitions.cs`, `ContentBlob.cs`, `ContentBlobBuilder.cs`; `Sim/Stats/StatModifier.cs`
- Modify: `Authoring/ContentAssets/ItemAsset.cs`, `Authoring/ContentAssetConverter.cs`
- Modify: `Tests/EditMode/Support/TestContent.cs`; `Tests/EditMode/Authoring/ContentAssetConverterTests.cs` (the sword asset gets `Slot = Weapon`)
- Test: `Tests/EditMode/Content/ItemContentTests.cs`

**Interfaces:**
- Produces:
  - `enum EquipmentSlotKind { None = 0, Weapon = 10, Shield = 20, Helmet = 30, Armor = 40, Gloves = 50, Boots = 60, Ring = 70, Amulet = 80 }`
  - `StatModifier` gains `ContentId SourceItemId` (none except on modifiers that come from an item).
  - `ItemDefinition` gains `EquipmentSlotKind Slot; List<StatModifier> Modifiers`. `ItemBlob` gains `EquipmentSlotKind Slot; BlobArray<StatModifier> Modifiers` (built with `SourceItemId` = the item's id, like effect modifiers get `SourceEffectId`).
  - Builder validation (`ArgumentOutOfRangeException`, message contains the key): an `Equipment` item needs `Slot != None` and `MaxStack == 1`; any other kind needs `Slot == None` and no modifiers; `MaxStack >= 1` for all.
  - `ItemAsset` gains `EquipmentSlotKind Slot` and `List<StatModifierEntry> Modifiers` (the existing serializable row from `EffectAsset`); the converter maps them.
  - `TestContent` items (Plan 01 items keep their keys and kinds): `rusty_sword` Weapon, Attack +3 flat; `leather_cap` Equipment, MaxStack 1, Helmet, Defense +1 flat and MaxHp +5 flat; `copper_ring` Equipment, MaxStack 1, Ring, Attack +10 percent.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Build_EquipmentKeepsSlotAndTaggedModifiers()
{
    using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
    ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("rusty_sword"))];
    Assert.That(sword.Slot, Is.EqualTo(EquipmentSlotKind.Weapon));
    Assert.That(sword.Modifiers[0].Stat, Is.EqualTo(StatType.Attack));
    Assert.That(sword.Modifiers[0].Flat, Is.EqualTo(3));
    Assert.That(sword.Modifiers[0].SourceItemId, Is.EqualTo(new ContentId("rusty_sword")));
}
[Test] public void Build_EquipmentWithoutSlot_Throws() { /* rusty_sword.Slot = None → ArgumentOutOfRangeException containing "rusty_sword" */ }
[Test] public void Build_ResourceWithSlot_Throws() { /* rat_tail.Slot = Ring → throws containing "rat_tail" */ }
[Test] public void Build_StackedEquipment_Throws() { /* leather_cap.MaxStack = 2 → throws containing "leather_cap" */ }
// ContentAssetConverterTests
[Test] public void Convert_ItemSlotAndModifiers() { /* ItemAsset "cap" Slot Helmet, one modifier Defense +1 → definition Slot Helmet, Modifiers[0].Flat 1 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL (compile).
- [ ] **Step 3: Implement** the Interfaces.
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS (Plan 01 tests unaffected).
- [ ] **Step 5: Commit** `feat(sim): equipment slots and item stat modifiers in content`

---

### Task 2: Character equipment and equipment stats

**Files:**
- Create: `Sim/Items/EquipmentComponents.cs`, `Sim/Items/ApplyEquipmentStatsSystem.cs`, `Sim/Roster/CharacterFactory.cs`
- Modify: `Sim/Roster/HireCharacterSystem.cs` (creates characters through `CharacterFactory`), `Sim/Stats/StatModifierEditor.cs`
- Modify: `SimTestWorld` — `void Equip(Entity character, string itemKey)` (writes the matching `EquipmentSlot` directly and enables `EquipmentChanged`; a setup shortcut until Task 4) and `int SlotIndexOf(Entity character, EquipmentSlotKind kind)`
- Test: `Tests/EditMode/Items/EquipmentTests.cs`

**Interfaces:**
- Consumes: `ItemBlob.Slot/Modifiers`, `StatModifier.SourceItemId` (Task 1); `StatsDirty`, `RecalculateStatsSystem` (Plan 01).
- Produces:
  - `struct EquipmentSlot : IBufferElementData { EquipmentSlotKind Kind; ContentId ItemId; Entity Instance; bool IsEmpty => ItemId.IsNone; }` — `[InternalBufferCapacity(0)]`; one element per kind in enum order (`Weapon … Amulet`), so element index = position in that order.
  - `struct EquipmentChanged : IComponentData, IEnableableComponent {}` — enabled by anything that changes a character's equipment or an equipped item's upgrades.
  - `struct CharacterFactory { CharacterFactory(EntityCommandBuffer commands); Entity Create(ulong persistentId, in FixedString64Bytes name, ref ClassBlob characterClass, in StatBlock baseStats, in SimConfig config); }` — records exactly what `HireCharacterSystem` created in Plan 01 (level 1, pool, empty inventory, skill bar from class skills) plus the `EquipmentSlot` buffer (8 empty slots) and `EquipmentChanged` (disabled). Reused by the save loader (Task 13).
  - `StatModifierEditor.RemoveItemModifiers()` — drops modifiers with `SourceItemId` set. `RemoveEffectModifiers` is unchanged and keeps item modifiers (their `SourceEffectId` is none), so recall and death keep equipment bonuses.
  - `partial struct ApplyEquipmentStatsSystem : ISystem` — `SimResolveGroup`, `[UpdateAfter(typeof(ApplyEffectSystem))]`, `[UpdateBefore(typeof(RecalculateStatsSystem))]`; `IJobEntity` + `ScheduleParallel` over characters with enabled `EquipmentChanged`: `RemoveItemModifiers`, then append the blob modifiers of every non-empty slot's item (slot order; an item missing from content adds nothing), enable `StatsDirty`, disable `EquipmentChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Hire_HasEightEmptyEquipmentSlotsInKindOrder() { /* kinds == Weapon, Shield, Helmet, Armor, Gloves, Boots, Ring, Amulet; all empty; EquipmentChanged disabled */ }
[Test] public void EquipSword_AddsAttack()
{
    using var sim = new SimTestWorld();
    var hero = sim.Hire("a", "warrior");
    sim.Equip(hero, "rusty_sword");
    sim.Tick();
    Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(15));
    Assert.That(sim.EntityManager.IsComponentEnabled<EquipmentChanged>(hero), Is.False);
}
[Test] public void PercentRing_Applies() { /* copper_ring → Attack 12 * 110 / 100 = 13 */ }
[Test] public void TwoItems_StackModifiers() { /* sword + cap → Attack 15, Defense 5, MaxHp 105 */ }
[Test] public void Unequip_RestoresBaseStats() { /* equip sword, tick, clear the slot + enable EquipmentChanged, tick → Attack 12 */ }
[Test] public void Recall_KeepsEquipmentBonus() { /* equip, send to arena, recall → Attack 15 */ }
[Test] public void EquipmentChange_KeepsActiveEffect() { /* in arena with battle_cry_fx active, equip sword → Attack (12 + 3) * 120 / 100 = 18 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Items|Pit.Tests.Roster"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): character equipment slots and equipment stats`

---

### Task 3: Shared stash and item containers

**Files:**
- Create: `Sim/Items/SharedStash.cs`, `ContainerKind.cs`, `ItemContainerRef.cs`, `ItemStack.cs`, `ItemContainers.cs`; `Sim/Core/PlayerStateBootstrapSystem.cs`
- Modify: `Sim/Items/InventorySlot.cs`, `InventoryEditor.cs`; `Sim/Core/SimConfig.cs` (+ `StashSlotCount`); `TestConfig`
- Modify: `SimTestWorld` — `Entity Stash` (the stash entity), `void Give(Entity owner, string itemKey, int count)` (adds through `InventoryEditor`, asserts all fit), `ItemContainerRef InventoryOf(Entity owner)`, `ItemContainerRef EquipmentOf(Entity character)`, `ItemContainers CreateItemContainers()` (built from lookups of the never-updating `LookupSourceSystem`, like `GetLookup<T>`; add `GetBufferLookup<T>()` next to it)
- Test: `Tests/EditMode/Items/ContainerTests.cs`

**Interfaces:**
- Produces:
  - `InventorySlot` gains `Entity Instance` (`Entity.Null` for stacks and fresh equipment).
  - `struct SharedStash : IComponentData {}` — tag on the stash singleton entity, which has an `InventorySlot` buffer of `StashSlotCount` empty slots.
  - `partial struct PlayerStateBootstrapSystem : ISystem` — `SimCommandGroup`, after `LocationBootstrapSystem`; while no `SharedStash` exists, creates it (Task 9 adds the quest log here).
  - `enum ContainerKind { Inventory = 0, Equipment = 10 }`; `struct ItemContainerRef : IEquatable<ItemContainerRef> { Entity Owner; ContainerKind Kind; }` — `Inventory` is the owner's `InventorySlot` buffer (a character or the stash), `Equipment` is a character's `EquipmentSlot` buffer.
  - `struct ItemStack { ContentId ItemId; int Count; Entity Instance; bool IsEmpty => ItemId.IsNone; }` — what one slot holds, whatever the container; an equipment slot reads as `Count = 1` when filled.
  - `struct ItemContainers { ItemContainers(BufferLookup<InventorySlot> inventories, BufferLookup<EquipmentSlot> equipment, ComponentLookup<SharedStash> stashes, ComponentLookup<GroupMember> groupMembers, ComponentLookup<Group> groups); bool Exists(in ItemContainerRef container); int SlotCount(in ItemContainerRef container); ItemStack Get(in ItemContainerRef container, int slot); void Set(in ItemContainerRef container, int slot, in ItemStack stack); bool Accepts(in ItemContainerRef container, int slot, in ItemStack stack, BlobAssetReference<ContentBlob> content); bool IsInHub(in ItemContainerRef container); }`
    - `Accepts`: an empty stack always; inventory slots take any known item; an equipment slot takes only an `Equipment` item whose `Slot` equals the slot's `Kind`.
    - `IsInHub`: the stash always; a character when `GroupMember.Group` is null or its `Group.Location` is null.
  - `InventoryEditor` gains `int CalculateCapacity(ContentId itemId)` (how many more fit: free space in its stacks plus `MaxStack` per empty slot) and `int TryRemove(ContentId itemId, int count)` (takes from stacks in descending slot order so the first stacks stay full; returns how many were removed; emptied slots are cleared). `TryAdd` is unchanged.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Bootstrap_CreatesEmptyStash() { /* after 1 tick: one SharedStash entity with 60 empty slots */ }
[Test] public void Capacity_CountsStacksAndEmptySlots() { /* 2 slots, rat_tail 98 in slot 0 → capacity(rat_tail) 100, capacity(rusty_sword) 1 */ }
[Test] public void TryRemove_TakesFromLastStackFirst() { /* tail 99 + 4 → remove 10 → slot 1 empty, slot 0 93, returns 10 */ }
[Test] public void TryRemove_MoreThanHeld_RemovesAll() { /* 5 held, remove 8 → returns 5, empty */ }
[Test] public void Equipment_AcceptsOnlyMatchingKind() { /* Weapon slot: sword yes, cap no, rat_tail no; inventory: all */ }
[Test] public void IsInHub_PoolAndStashYes_LocationNo() { /* pool hero true, stash true, hero sent to arena false, after recall true */ }
[Test] public void GetSet_RoundTripsBothKinds() { /* Set sword into Weapon and tail ×3 into inventory slot 2 → Get returns them; equipment Count reads 1 */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): shared stash and item container access`

---

### Task 4: Moving items (drag & drop, equip, unequip)

**Files:**
- Create: `Sim/Items/ItemRequests.cs`, `Sim/Items/ItemCommandSystem.cs`
- Modify: `SimTestWorld` — `void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count = 0)` (request + tick); `Equip` from Task 2 now sends a move from the first inventory slot holding the item, after `Give`
- Test: `Tests/EditMode/Items/ItemCommandTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor` (Task 3), `EquipmentChanged` (Task 2), `CommandRejections` (Plan 01).
- Produces:
  - `struct MoveItemRequest : IComponentData { ItemContainerRef From; int FromSlot; ItemContainerRef To; int ToSlot /* -1 = automatic */; int Count /* 0 = the whole stack */; }`
  - `partial struct ItemCommandSystem : ISystem` — `SimCommandGroup`, after `ManualCommandSystem`; main thread, Temp ECB; requests ordered by (From owner `PersistentId`, From kind, FromSlot, To owner `PersistentId`, To kind, ToSlot, Count). Rules, first failing one rejects (reason in the event):
    1. Both containers exist, `FromSlot` is in range and not empty, `1 <= Count <= stack count` after resolving 0.
    2. Different owners → both containers `IsInHub`.
    3. `ToSlot == -1`: Equipment target → the slot of the item's kind (non-equipment items are rejected); Inventory target → stackables go through `InventoryEditor.TryAdd` semantics (partial is fine, nothing fitting rejects), an item with an instance or equipment goes to the first empty slot.
    4. Same container and slot → nothing happens, no rejection.
    5. Explicit target: it must `Accepts` the moved item. Empty target → move `Count` (a split leaves the rest). Same stackable item, no instances → merge up to `MaxStack`, the rest stays. Otherwise → swap, only when the whole stack moves and the source slot `Accepts` the target's item.
    6. Instances travel with their stack. A change to any `Equipment` container enables its owner's `EquipmentChanged`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Move_ToEmptySlot() { /* tail ×5 slot 0 → slot 4: slot 4 has 5, slot 0 empty */ }
[Test] public void Move_PartialSplitsStack() { /* tail ×5, count 2 → slot 0 has 3, slot 4 has 2 */ }
[Test] public void Move_MergeRespectsMaxStack() { /* slot 0 tail 98, slot 1 tail 5, move 1 → 0: slot 0 99, slot 1 4 */ }
[Test] public void Move_DifferentItems_Swap() { /* sword slot 0, tail slot 1, move 0 → 1: swapped */ }
[Test] public void Equip_AutoSlotFromInventory_AddsAttack() { /* sword in inventory, move to Equipment, ToSlot -1 → Weapon slot holds it, inventory slot empty, Attack 15 after the tick */ }
[Test] public void Equip_WrongKind_Rejected() { /* cap → Weapon slot index → CommandRejectedEvent, cap stays */ }
[Test] public void Equip_SecondSword_SwapsOldIntoSource() { /* sword A equipped, sword B in slot 3 with a marker Instance entity, move 3 → Weapon: A in slot 3, B equipped */ }
[Test] public void Unequip_IntoFullInventory_RejectedNothingLost()
{
    // inventory filled with 20 swords, sword equipped; move Equipment Weapon → Inventory, ToSlot -1
    // → rejected, still 20 swords in inventory and one equipped, Attack 15
}
[Test] public void ToStash_FromCharacterInLocation_Rejected() { /* hero in arena, move tail → stash → rejected; after recall → moved */ }
[Test] public void EquipInLocation_Allowed() { /* hero in arena equips sword from its own inventory → equipped */ }
[Test] public void Move_KeepsInstance() { /* slot with a marker Instance entity moved to the stash → the stash slot has the same Instance */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.ItemCommandTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests.Items` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item moves between inventory, equipment and stash`

---

### Task 5: Economy rules, starting gold and hiring cost

**Files:**
- Create: `Sim/Economy/EconomyRules.cs`
- Modify: `Sim/Locations/LocationBootstrapSystem.cs` (wallet starts with `StartingGold`; `RequireForUpdate<EconomyRules>`), `Sim/Roster/HireCharacterSystem.cs` (`RequireForUpdate<PlayerWallet>` and `<EconomyRules>`; the wallet exists from the first tick because `LocationBootstrapSystem` runs earlier in the same group)
- Modify: `TestConfig.CreateEconomyRules()`; `SimTestWorld` creates it and gains `void SetSingleton<T>(T value) where T : unmanaged, IComponentData` (replaces a singleton, used before the first tick) and `long Gold { get; set; }` (reads/writes the wallet)
- Test: `Tests/EditMode/Economy/EconomyTests.cs`

**Interfaces:**
- Produces:
  - `struct EconomyRules : IComponentData { long StartingGold; int HireCost; int SellPricePercent; long CalculateSellPrice(int price, int count) /* (long)price * count * SellPricePercent / 100 */; }` (singleton)
  - `HireCharacterSystem`: wallet gold `< HireCost` → `CommandRejectedEvent` ("Not enough gold."); otherwise subtract `HireCost` and hire. Several hires in one tick are paid in request order.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Wallet_StartsWithStartingGold() { /* SetSingleton(economy with StartingGold 200), Tick → Gold 200 */ }
[Test] public void Hire_PaysCost() { /* StartingGold 200, HireCost 50 → after one hire Gold 150 */ }
[Test] public void Hire_NotEnoughGold_Rejected() { /* StartingGold 40, HireCost 50 → Hire returns Entity.Null, one rejection, Gold 40 */ }
[Test] public void SellPrice_PercentOfTotal() => Assert.That(Rules().CalculateSellPrice(40, 3), Is.EqualTo(30));
[Test] public void SellPrice_RoundsDown() => Assert.That(Rules().CalculateSellPrice(3, 1), Is.EqualTo(0));
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Economy` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS (TestConfig hiring is free).
- [ ] **Step 5: Commit** `feat(sim): economy rules, starting gold and hiring cost`

---

### Task 6: Shop: buying and selling

**Files:**
- Create: `Sim/Economy/ShopRequests.cs`, `BuyItemSystem.cs`, `SellItemSystem.cs`; `Authoring/ContentAssets/ShopAsset.cs`
- Modify: content model (definitions, blob, builder), `ItemAsset` (+ `Price`), converter; `TestContent`
- Modify: `SimTestWorld` — `Buy(string shopKey, string itemKey, int count, ItemContainerRef target)`, `Sell(ItemContainerRef source, int slot, int count = 0)`
- Test: `Tests/EditMode/Economy/ShopTests.cs`

**Interfaces:**
- Consumes: `EconomyRules`, `PlayerWallet`, `ItemContainers`, `InventoryEditor.CalculateCapacity/TryAdd/TryRemove`.
- Produces:
  - `ItemDefinition.Price` / `ItemBlob.Price` (`int`, `>= 0`, builder rejects negatives). `ShopDefinition { string Key; List<string> Items; }` → `ShopBlob { ContentId Id; BlobArray<ContentId> ItemIds; bool Sells(ContentId itemId); }`, `ContentBlob.Shops` + `FindShop`; unknown item keys throw `KeyNotFoundException`. `ShopAsset { List<ItemAsset> Items; }`.
  - `TestContent`: prices `rat_tail` 4, `rusty_sword` 40, `leather_cap` 30, `copper_ring` 60; new item `rage_potion` (Consumable, MaxStack 20, Price 15; its use skill arrives in Task 8); shop `general_store` selling `rusty_sword`, `leather_cap`, `rage_potion`.
  - `struct BuyItemRequest : IComponentData { ContentId ShopId; ContentId ItemId; int Count; ItemContainerRef Target; }`, `struct SellItemRequest : IComponentData { ItemContainerRef Source; int Slot; int Count /* 0 = whole stack */; }`
  - `partial struct SellItemSystem : ISystem` — after `ItemCommandSystem`; source in the hub, slot not empty, valid count → remove, `Gold += CalculateSellPrice(Price, count)`; an equipment source enables `EquipmentChanged`.
  - `partial struct BuyItemSystem : ISystem` — after `SellItemSystem`; known shop that `Sells` the item, `Count >= 1`, target is an `Inventory` container in the hub, `Gold >= Price * Count`, `CalculateCapacity >= Count` → subtract gold, `TryAdd`. Any failure rejects with gold and containers untouched.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Buy_IntoStash_TakesGold() { /* Gold 100, buy 2 rage_potion into the stash → Gold 70, stash has 2 */ }
[Test] public void Buy_IntoPoolCharacter() { /* buy rusty_sword into a pool hero's inventory → slot 0 sword, Instance Null */ }
[Test] public void Buy_NotEnoughGold_Rejected() { /* Gold 30, buy rusty_sword → rejected, Gold 30, stash empty */ }
[Test] public void Buy_NoRoom_RejectedGoldKept() { /* stash full of 60 caps, Gold 100, buy sword → rejected, Gold 100 */ }
[Test] public void Buy_NotSoldHere_Rejected() { /* copper_ring → rejected */ }
[Test] public void Buy_IntoEquipmentOrLocation_Rejected() { /* target Equipment → rejected; hero in arena as target → rejected */ }
[Test] public void Sell_StackGivesGold() { /* 10 rat_tail in stash, sell all → 10 gold, slot empty */ }
[Test] public void Sell_Partial() { /* sell 4 of 10 → 4 gold, 6 left */ }
[Test] public void Sell_Equipped_RemovesBonus() { /* sword equipped, sell Weapon slot → 10 gold, Attack 12 after the tick */ }
[Test] public void Sell_FromCharacterInLocation_Rejected() { }
[Test] public void Build_ShopWithUnknownItem_Throws() { }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Economy|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): shop with buying and selling`

---

### Task 7: Item instances and enhancement

**Files:**
- Create: `Sim/Items/ItemInstanceComponents.cs`, `ItemInstanceFactory.cs`, `EnhancementRules.cs`, `EnhanceItemSystem.cs`, `AttachItemInstanceSystem.cs`, `ItemEvents.cs`
- Modify: `Sim/Items/ItemRequests.cs` (+ `EnhanceItemRequest`), `ApplyEquipmentStatsSystem` (enhancement bonus), `Sim/Economy/SellItemSystem.cs` (destroys the sold instance); content model, `ItemAsset`, converter, `TestContent`; `TestConfig.CreateEnhancementRules()` + `SimTestWorld` singleton and helper `Enhance(ItemContainerRef container, int slot)`
- Test: `Tests/EditMode/Items/EnhancementTests.cs`

**Interfaces:**
- Consumes: `ItemContainers`, `InventoryEditor`, `PlayerWallet`, `SimRandom`, `PersistentIdAllocator`, `SharedStash`.
- Produces:
  - Content: `ItemDefinition.EnhancementModifiers : List<StatModifier>` (added once per level; empty = the item cannot be enhanced) and `string? EnhancementMaterial` (must be a `Resource` item); blob `BlobArray<StatModifier> EnhancementModifiers` (tagged with `SourceItemId`), `ContentId EnhancementMaterialId`. `ItemAsset` gets `EnhancementModifiers` and `ItemAsset EnhancementMaterial`. `TestContent`: `rusty_sword` per level Attack +1, material `rat_tail`; `leather_cap` per level MaxHp +5, no material; `copper_ring` none.
  - `struct ItemInstance : IComponentData { ContentId ItemId; }`, `struct Enhancement : IComponentData { int Level; }`, `struct PendingItemInstance : IComponentData { ItemContainerRef Container; int Slot; }`.
  - `struct ItemInstanceFactory { ItemInstanceFactory(EntityCommandBuffer commands); Entity Create(ContentId itemId, ulong persistentId, int enhancementLevel); }` — `ItemInstance`, `PersistentId`, `Enhancement`.
  - `struct EnhancementRules : IComponentData { int MaxLevel; int BaseGoldCost; int ChanceDropPerLevelPermille; int MinChancePermille; long CalculateGoldCost(int level) /* BaseGoldCost * (level + 1) */; int CalculateMaterialCount(int level) /* level + 1 */; int CalculateSuccessChancePermille(int level) /* max(MinChancePermille, 1000 - level * ChanceDropPerLevelPermille) */; }` — `level` is the current level.
  - `struct EnhanceItemRequest : IComponentData { ItemContainerRef Container; int Slot; }`; `struct ItemEnhancedEvent : IComponentData { ItemContainerRef Container; int Slot; ContentId ItemId; int Level; bool Succeeded; }` (+ `SimEvent`).
  - `partial struct EnhanceItemSystem : ISystem` — after `BuyItemSystem`. Checks: container in the hub, slot holds an item with enhancement modifiers, level `< MaxLevel`, gold `>= CalculateGoldCost`, stash holds `CalculateMaterialCount` of the material (when the item has one), and no other request this tick already enhanced this fresh slot (its instance is still pending) → otherwise reject. Then pay gold and materials (from the stash), roll `SimRandom.RollPermille(CalculateSuccessChancePermille(level))`, on success raise the level: an existing instance's `Enhancement` is set; a fresh item gets `ItemInstanceFactory.Create(itemId, allocator.Allocate(), 1)` plus `PendingItemInstance { Container, Slot }`. Emits `ItemEnhancedEvent` either way; an equipment container enables `EquipmentChanged`.
  - `partial struct AttachItemInstanceSystem : ISystem` — right after `EnhanceItemSystem`; for each `PendingItemInstance`: if the slot still holds that item with no instance → set `Instance`, else destroy the orphan; remove `PendingItemInstance`. (A command buffer entity is only real after playback, so the slot is filled one system later; guidelines 4.3.)
  - `ApplyEquipmentStatsSystem` adds `EnhancementModifiers` × `Enhancement.Level` (Flat and Percent multiplied; `ComponentLookup<Enhancement>.TryGetComponent` gives 0 for a fresh item).
  - `SellItemSystem` destroys the sold stack's instance.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Rules_GoldCostGrows() { Assert.That(Rules().CalculateGoldCost(0), Is.EqualTo(50)); Assert.That(Rules().CalculateGoldCost(3), Is.EqualTo(200)); }
[Test] public void Rules_ChanceFallsToFloor() { /* 0 → 1000, 1 → 920, 9 → 280, 20 → 200 */ }
[Test] public void Enhance_FreshItem_CreatesInstanceAtLevelOne()
{
    // sword and 5 rat_tail in the stash, Gold 100 → after the tick: one ItemInstance entity, the stash slot's Instance is it,
    // Enhancement.Level 1, Gold 50, rat_tail 4, one ItemEnhancedEvent { Succeeded = true, Level = 1 }
}
[Test] public void Enhance_Equipped_RaisesAttack() { /* equipped sword enhanced twice (rules with chance 1000) → Attack 12 + 3 + 2 = 17 */ }
[Test] public void Enhance_Failure_KeepsLevelPaysCost() { /* rules: ChanceDropPerLevelPermille 1000, MinChancePermille 0; level 0 → 1 succeeds; second attempt fails: level 1, gold and 2 tails spent */ }
[Test] public void Enhance_AtMaxLevel_Rejected() { }
[Test] public void Enhance_NotEnoughMaterialOrGold_Rejected() { /* nothing is taken */ }
[Test] public void Enhance_CharacterInLocation_Rejected() { }
[Test] public void Enhance_ItemWithoutEnhancement_Rejected() { /* copper_ring */ }
[Test] public void Enhance_SameFreshItemTwiceInOneTick_OneInstance() { /* two requests → one instance, level 1, the second rejected and unpaid */ }
[Test] public void Move_KeepsInstanceAndLevel() { /* enhanced sword moved stash → hero inventory → equipped: same instance, Attack 16 */ }
[Test] public void Sell_DestroysInstance() { /* enhanced sword sold → no ItemInstance entities, gold +10 (base price) */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Items.EnhancementTests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): item instances and enhancement`

---

### Task 8: Buff consumables on the skill bar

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

### Task 9: Kill quests: content and quest log

**Files:**
- Create: `Sim/Quests/QuestComponents.cs`, `QuestRequests.cs`, `TakeQuestSystem.cs`, `AbandonQuestSystem.cs`; `Authoring/ContentAssets/QuestAsset.cs`, `QuestRewardEntry.cs`
- Modify: content model, converter, `TestContent`; `SimConfig` (+ `MaxActiveQuests`), `TestConfig`; `PlayerStateBootstrapSystem` (creates the quest log); `SimTestWorld` — `TakeQuest(string key)`, `AbandonQuest(string key)`, `ActiveQuest[] ActiveQuests`, `ContentId[] CompletedQuests`
- Test: `Tests/EditMode/Quests/QuestLogTests.cs`

**Interfaces:**
- Produces:
  - `QuestDefinition { string Key; string Enemy; int KillCount; string? Location /* null = any location */; bool IsRepeatable; int RewardGold; List<QuestRewardDefinition> RewardItems; }`, `QuestRewardDefinition { string Item; int Count; }` → `QuestBlob { ContentId Id; ContentId EnemyId; int KillCount; ContentId LocationId; bool IsRepeatable; int RewardGold; BlobArray<QuestRewardBlob> RewardItems; }`, `QuestRewardBlob { ContentId ItemId; int Count; }`, `ContentBlob.Quests` + `FindQuest`. Builder: unknown enemy/location/item → `KeyNotFoundException`; `KillCount < 1` or reward `Count < 1` → `ArgumentOutOfRangeException`.
  - `TestContent`: `rat_hunt` (rat ×3 in `field`, repeatable, 30 gold, `rage_potion` ×1); `king_slayer` (rat_king ×1, any location, one-time, 100 gold, `copper_ring` ×1).
  - `struct QuestLog : IComponentData {}` (singleton tag) with buffers `ActiveQuest : IBufferElementData { ContentId QuestId; int Progress; }` and `CompletedQuest : IBufferElementData { ContentId QuestId; }` (one-time quests only).
  - `struct TakeQuestRequest : IComponentData { ContentId QuestId; }`, `struct AbandonQuestRequest : IComponentData { ContentId QuestId; }`.
  - `TakeQuestSystem` — after `AttachItemInstanceSystem`; rejects an unknown quest, one already active, a completed one-time quest, or `MaxActiveQuests` reached; else appends `{ QuestId, 0 }`. `AbandonQuestSystem` — after it; removes the active entry (progress is lost), rejects when not active.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Take_AddsActiveWithZeroProgress() { }
[Test] public void Take_AlreadyActive_Rejected() { }
[Test] public void Take_CompletedOneTime_Rejected() { /* CompletedQuest king_slayer added by the test → rejected */ }
[Test] public void Take_OverLimit_Rejected() { /* MaxActiveQuests 1 → second quest rejected */ }
[Test] public void Abandon_RemovesQuest() { }
[Test] public void Build_QuestUnknownEnemy_Throws() { }
// ContentAssetConverterTests
[Test] public void Convert_QuestReferencesBecomeKeys() { /* QuestAsset with EnemyAsset "rat", LocationAsset "field", reward ItemAsset "rat_tail" ×2 */ }
```

- [ ] **Step 2: Run** `-Filter "Pit.Tests.Quests|Pit.Tests.Content|Pit.Tests.Authoring"` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): kill quest content and quest log`

---

### Task 10: Quest progress and turn-in

**Files:**
- Create: `Sim/Quests/QuestProgressSystem.cs`, `TurnInQuestSystem.cs`
- Modify: `QuestRequests.cs` (+ `TurnInQuestRequest`); `SimTestWorld.TurnInQuest(string key)`
- Test: `Tests/EditMode/Quests/QuestProgressTests.cs`

**Interfaces:**
- Consumes: `UnitDiedEvent`, `UnitDiedEventOrder`, `LocationLookup`, `ItemContainers`, `InventoryEditor`, `PlayerWallet`.
- Produces:
  - `partial struct QuestProgressSystem : ISystem` — `SimRewardGroup`, `[UpdateAfter(typeof(KillRewardSystem))]`, `[UpdateBefore(typeof(EnemyDeathSystem))]` (the victim entity still exists); deaths in `UnitDiedEventOrder`; a death counts when the victim is an enemy and the killer is a character in a group (as in `KillRewardSystem`); every active quest whose `EnemyId` matches the victim's definition and whose `LocationId` is none or the death location's definition gets `Progress = min(KillCount, Progress + 1)`.
  - `struct TurnInQuestRequest : IComponentData { ContentId QuestId; }`; `TurnInQuestSystem` — after `AbandonQuestSystem`; rejects a quest that isn't active or isn't finished; copies the stash slots to a Temp array, `TryAdd`s every reward item into the stash, and when any falls short restores the copy and rejects ("The stash is full."); otherwise `Gold += RewardGold`, removes the active entry and, for a one-time quest, records `CompletedQuest`.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void KillInQuestLocation_Progresses() { /* rat_hunt; hero group in field; rat with 1 HP killed by a DamageRequest from the hero → progress 1 */ }
[Test] public void KillElsewhere_NotCounted() { /* the same in arena (SpawnEnemy) → progress 0 */ }
[Test] public void AnyLocationQuest_CountsEverywhere() { /* king_slayer; rat_king spawned in arena and killed → progress 1 */ }
[Test] public void Progress_CapsAtKillCount() { /* 4 rat kills → progress 3 */ }
[Test] public void KillByCharacterOutsideAGroup_NotCounted() { /* killer is a pool character entity → progress 0 */ }
[Test] public void TurnIn_GivesGoldAndItemsToStash() { /* rat_hunt finished → Gold +30, stash rage_potion 1, quest gone, may be taken again */ }
[Test] public void TurnIn_OneTime_RecordedCompleted() { /* king_slayer → CompletedQuest has it, Take rejected afterwards */ }
[Test] public void TurnIn_Unfinished_Rejected() { }
[Test] public void TurnIn_StashFull_RejectedQuestKept() { /* stash full of caps → rejected, gold unchanged, quest still active with full progress */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Quests` — expected: FAIL.
- [ ] **Step 3: Implement.**
- [ ] **Step 4: Run** `-Filter Pit.Tests` — expected: PASS.
- [ ] **Step 5: Commit** `feat(sim): quest progress and turn-in`

---

### Task 11: Command senders for items, shop and quests

**Files:**
- Create: `App/SimRequestWriter.cs`, `IItemCommandSender.cs`, `ItemCommandSender.cs`, `IShopCommandSender.cs`, `ShopCommandSender.cs`, `IQuestCommandSender.cs`, `QuestCommandSender.cs`
- Modify: `App/SimInstaller.cs`
- Test: `Tests/EditMode/App/ItemEconomyCommandTests.cs`

**Interfaces:**
- Produces (one small interface per feature area, guidelines 7.1):
  - `sealed class SimRequestWriter { SimRequestWriter(World world); void Write<T>(T request) where T : unmanaged, IComponentData; }` — creates one request entity. `SimCommandSender` stays as it is.
  - `interface IItemCommandSender { void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count); void EnhanceItem(ItemContainerRef container, int slot); void SetSkillBarSlot(Entity character, int slot, ContentId skillId, ContentId itemId, bool isLooped); }`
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

### Task 12: Save model, writer and JSON

**Files:**
- Modify: `Packages/manifest.json` (+ `com.unity.nuget.newtonsoft-json`, latest compatible version)
- Create: `Scripts/Save/Pit.Save.asmdef` (refs `Pit.Sim`, `Unity.Entities`, `Unity.Collections`, `Unity.Mathematics`; `overrideReferences: true`, precompiled `Newtonsoft.Json.dll`) + `csc.rsp` (`-nullable:enable`)
- Create: `Save/Records/SaveGame.cs`, `CharacterRecord.cs`, `GroupRecord.cs`, `ItemSlotRecord.cs`, `EquipmentSlotRecord.cs`, `SkillBarSlotRecord.cs`, `ItemInstanceRecord.cs`, `QuestRecord.cs`; `Save/SaveWriter.cs`, `Save/SaveSerializer.cs`
- Modify: `Sim/Content/ContentId.cs` (+ `ContentId(int value)` for ids read back from saves); test asmdef refs `Pit.Save` and `Newtonsoft.Json.dll`
- Test: `Tests/EditMode/Save/SaveWriterTests.cs`

**Interfaces:**
- Produces (plain `sealed class`es with public fields; lists never null):
  - `SaveGame { int Version = 1; uint Tick; ulong NextPersistentId; uint RandomState; long Gold; List<CharacterRecord> Characters; List<GroupRecord> Groups; List<ItemSlotRecord> Stash; List<ItemInstanceRecord> Instances; List<QuestRecord> ActiveQuests; List<int> CompletedQuests; }`
  - `CharacterRecord { ulong Id; string Name; int ClassId; int Level; long Xp; ControlMode Control; List<ItemSlotRecord> Inventory; List<EquipmentSlotRecord> Equipment; List<SkillBarSlotRecord> SkillBar; }`; `GroupRecord { ulong Id; List<ulong> Members; int LocationId /* 0 = hub */; }`; `ItemSlotRecord { int Slot; int ItemId; int Count; ulong InstanceId /* 0 = none */; }`; `EquipmentSlotRecord { EquipmentSlotKind Kind; int ItemId; ulong InstanceId; }`; `SkillBarSlotRecord { int Slot; int SkillId; int ItemId; bool IsLooped; }`; `ItemInstanceRecord { ulong Id; int ItemId; int EnhancementLevel; }`; `QuestRecord { int QuestId; int Progress; }`.
  - `sealed class SaveWriter { SaveGame Write(World world); }` — completes jobs first; only non-empty slots; characters, groups and instances ordered by `PersistentId`; a group's `LocationId` is its location's `DefinitionId` value.
  - `sealed class SaveSerializer { string Serialize(SaveGame save); SaveGame Deserialize(string json); }` — Newtonsoft, enums as names, indented; `Deserialize` throws `NotSupportedException` for `Version > 1` and `FormatException` for invalid JSON.

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Write_CapturesRosterAndItems()
{
    // gold 120; hero "a" level 2 xp 30, inventory tail ×5 in slot 3, enhanced sword equipped (instance level 2); hero "b" in a hub group with "a";
    // stash potion ×2; rat_hunt active with progress 1; king_slayer completed
    // → every field above appears in the SaveGame with PersistentIds, and Instances has the sword with level 2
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

### Task 13: Save loader

**Files:**
- Create: `Save/SaveLoader.cs`, `Save/SaveLoadReport.cs`
- Test: `Tests/EditMode/Save/SaveLoaderTests.cs`

**Interfaces:**
- Consumes: `CharacterFactory` (Task 2), `ItemInstanceFactory` (Task 7), `LevelingRules`, `ContentDatabase`, `SharedStash`, `QuestLog`, `PlayerWallet`.
- Produces:
  - `sealed class SaveLoadReport { IReadOnlyList<string> Warnings; }`
  - `sealed class SaveLoader { SaveLoadReport Load(World world, SaveGame save); }` — preconditions (else `InvalidOperationException`): the bootstrap ran (stash, quest log and wallet exist) and no `Character` exists. One `EntityCommandBuffer` played back at the end; `SetBuffer` for buffers that hold instance entities so deferred entities are remapped (guidelines 4.3). Order: clock tick, random state, gold; instances with their saved `PersistentId` (unknown item → warning, skipped); characters through `CharacterFactory` with saved id, then level, XP, `BaseStats = CalculateBaseStats(class, level)`, control mode, inventory, equipment, skill bar, `StatsDirty` and `EquipmentChanged` enabled (unknown class → character skipped with a warning; unknown item or skill → that slot left empty with a warning; slots past the configured count → dropped with a warning); stash; quests (unknown → warning); groups with their saved id and the surviving members (none left → skipped); a group with a location gets a `SendGroupRequest` so it re-enters on the next tick at the entry point with full health; `NextPersistentId = max(saved, highest loaded id + 1)`.
  - Not restored by design: positions, health, effects, cooldowns, enemies, ground items, the observed group (the game resumes in the hub view).

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void RoundTrip_HubState_SameRecords()
{
    // world A: the state of Task 12's Write_CapturesRosterAndItems (groups in the hub) → SaveWriter → JSON
    // world B: Tick once (bootstrap), Load(Deserialize(json)) → SaveWriter on B serializes to the same JSON
}
[Test] public void Load_AppliesEquipmentStats() { /* enhanced sword level 2 equipped → after one tick Attack 17 */ }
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

### Task 14: Save service and composition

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

### Task 15: Config authoring and content assets

**Files:**
- Modify: `Authoring/SimConfigAuthoring.cs` — fields `StashSlotCount`, `MaxActiveQuests`, `StartingGold`, `HireCost`, `SellPricePercent`, `EnhanceMaxLevel`, `EnhanceBaseGoldCost`, `EnhanceChanceDropPerLevelPermille`, `EnhanceMinChancePermille` (defaults = Global Constraints); `CreateEconomyRules()`, `CreateEnhancementRules()`; the baker adds both
- Create/modify: content assets under `Assets/_Pit/Content/` mirroring `TestContent` (items with slots, modifiers, prices, enhancement, `rage_potion`, `drink_rage`, `rage_fx`, shop `general_store`, quests `rat_hunt`, `king_slayer`); the catalog in `SubScenes/Simulation.unity` lists them
- Test: `Tests/EditMode/Authoring/SimConfigAuthoringTests.cs`, `ContentAssetConverterTests.cs`

- [ ] **Step 1: Write failing tests**

```csharp
[Test] public void Defaults_EconomyAndEnhancement() { /* new GameObject + SimConfigAuthoring → CreateEconomyRules() == { 200, 50, 25 }, CreateEnhancementRules() == { 10, 50, 80, 200 }, CreateSimConfig().StashSlotCount 60, MaxActiveQuests 5 */ }
[Test] public void Convert_ThenBuild_FullTestContentMirror() { /* the converter test's asset set extended with the Plan 02 content → Build finds general_store and rat_hunt */ }
```

- [ ] **Step 2: Run** `-Filter Pit.Tests.Authoring` — expected: FAIL.
- [ ] **Step 3: Implement**, then create the assets with a throwaway editor script through `-executeMethod` (guidelines 6) and delete the script.
- [ ] **Step 4: Run** `-Filter Pit.Tests.Authoring` — expected: PASS. Open `Main.unity`: the Entities Hierarchy shows `EconomyRules` and `EnhancementRules` on the config entity.
- [ ] **Step 5: Commit** `feat(authoring): economy, enhancement and quest content`

---

### Task 16: Economy loop, determinism and docs

**Files:**
- Modify: `Tests/EditMode/Support/SimStateHasher.cs` — adds the stash, every character's equipment, item instances (id, item, level), the quest log
- Test: `Tests/EditMode/Integration/EconomyLoopTests.cs`
- Modify: `docs/architecture/dots-guidelines.md`; Roadmap below

- [ ] **Step 1: Write the tests**

```csharp
[Test] public void EconomyLoop_FarmSellBuyEnhanceQuest()
{
    // StartingGold 200, HireCost 50: hire, take rat_hunt, send to field, 3000 ticks, recall;
    // move tails to the stash, turn in rat_hunt, sell 5 tails, buy and equip rusty_sword, enhance it once;
    // → quest reward received, sword equipped at level 1, Attack 16, gold == 150 + kill gold + 30 + 5 - 40 - 50 (track kill gold from the wallet before recall)
}
[Test] public void SameSeedSameRequests_SameHash() { /* the loop above twice with seed 5 → equal StateHash */ }
[Test] public void NoOrphanInstances_AfterLoop() { /* every ItemInstance entity is referenced by exactly one slot of some container */ }
[Test] public void SaveLoad_AfterLoop_SameRecords() { /* save after the loop, load into a fresh world → SaveWriter gives the same JSON */ }
```

- [ ] **Step 2: Run** the full suite `tools/run-editmode-tests.ps1` — all PASS, including Plan 01's integration and performance tests. A failure is fixed in the task that owns the code, never by weakening the test.
- [ ] **Step 3: Update docs** — `dots-guidelines.md`: 4.7 (lazy item instances and `PendingItemInstance`, `ItemContainerRef`, equipment modifiers tagged with `SourceItemId`; item ops split into `ItemCommandSystem` for moves and one system per economy action), 4.3 (`PlayerStateBootstrapSystem`, enhancement rolls share `SimRandom` with combat, so the same requests are needed to reproduce a run), section 2 (`Pit.Save` uses Newtonsoft JSON), anything else this plan decided.
- [ ] **Step 4: Commit** `test(sim): economy loop, determinism and save after play`

---

## Roadmap (after this plan)

- **Plan 03 — presentation:** as in Plan 01's roadmap, plus equipment sprites: `ItemAsset` gets its layered sprites, and the view draws the six visible slots (Weapon, Shield, Helmet, Armor, Gloves, Boots) from each character's `EquipmentSlot` buffer.
- **Plan 04 — UI and hub:** as in Plan 01's roadmap, using `IItemCommandSender`, `IShopCommandSender`, `IQuestCommandSender` and `ISaveService`; manual one-shot use of skill-bar slots; autosave when the player returns to the hub view.
- **Second layer (spec 6):** item sets and set bonuses, gem sockets (a `Socket` buffer on the instance plus its own system), crafting from stash resources, special items with their own upgrades, the full slot set.
