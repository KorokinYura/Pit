using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Skills;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    public sealed class ItemCommandTests
    {
        [Test]
        public void Move_ToEmptySlot()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 4);

            AssertSlot(sim, sim.InventoryOf(hero), 4, "rat_tail", 5);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
            Assert.That(Rejections(sim), Is.EqualTo(0));
        }

        [Test]
        public void Move_PartialSplitsStack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5, isLocked: true);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 4, 2);

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 3);
            AssertSlot(sim, sim.InventoryOf(hero), 4, "rat_tail", 2);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsLocked, Is.True);
            Assert.That(Get(sim, sim.InventoryOf(hero), 4).IsLocked, Is.True);
        }

        [Test]
        public void Move_MergeRespectsMaxStack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 998);
            sim.Put(sim.InventoryOf(hero), 1, "rat_tail", 5, isLocked: true);

            sim.MoveItem(sim.InventoryOf(hero), 1, sim.InventoryOf(hero), 0);

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 999);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rat_tail", 4);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsLocked, Is.False, "the target keeps its own lock");
        }

        [Test]
        public void Move_DifferentItems_Swap()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "rat_tail", 7);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 1);

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 7);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword", 1);
        }

        [Test]
        public void Move_PartialOntoOtherItem_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 7);
            sim.Put(sim.InventoryOf(hero), 1, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 1, 3);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 7);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword", 1);
        }

        [Test]
        public void Move_LockTravelsWithStack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5, isLocked: true);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 4);

            Assert.That(Get(sim, sim.InventoryOf(hero), 4).IsLocked, Is.True);
        }

        [Test]
        public void Move_InvalidSlotOrCount_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.InventoryOf(hero), 4);
            Assert.That(Rejections(sim), Is.EqualTo(1), "empty source slot");
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 4, 6);
            Assert.That(Rejections(sim), Is.EqualTo(1), "more than held");
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 20);
            Assert.That(Rejections(sim), Is.EqualTo(1), "target slot out of range");

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 5);
        }

        [Test]
        public void Equip_AutoSlot_AddsAttack()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 3, "rusty_sword", 1, isLocked: true);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.EquipmentOf(hero), -1);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 3).IsEmpty, Is.True);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        /// <summary>A lock moves with its item into equipment and out of it (Yura, 2026-12-12).</summary>
        [Test]
        public void Equip_LockedSword_SlotLocked_Unequip_BagSlotLocked()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 3, "rusty_sword", 1, isLocked: true);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.EquipmentOf(hero), -1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.True, "equipped");

            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(hero), -1);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsLocked, Is.True, "taken off");
            Assert.That(Rejections(sim), Is.EqualTo(0));
        }

        [Test]
        public void Equip_OverWornItem_SwapKeepsEachLock()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 3, "iron_sword", 1, isLocked: true);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.EquipmentOf(hero), 0);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "iron_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 3, "rusty_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 3).IsLocked, Is.False);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.EquipmentOf(hero), 0);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.False);
            AssertSlot(sim, sim.InventoryOf(hero), 3, "iron_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 3).IsLocked, Is.True);
        }

        [Test]
        public void SwapHands_KeepsEachLock()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.EntityManager.GetBuffer<KnownSkill>(hero).Add(new KnownSkill { SkillId = new ContentId("dual_wield") });
            sim.Put(sim.EquipmentOf(hero), 0, "rusty_sword", 1, isLocked: true);
            sim.Put(sim.EquipmentOf(hero), 1, "iron_sword", 1);

            sim.MoveItem(sim.EquipmentOf(hero), 1, sim.EquipmentOf(hero), 0);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "iron_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsLocked, Is.False);
            AssertSlot(sim, sim.EquipmentOf(hero), 1, "rusty_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 1).IsLocked, Is.True);
        }

        [Test]
        public void Equip_SecondRing_GoesToSecondRingSlot()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "copper_ring", 1);
            sim.Put(sim.InventoryOf(hero), 1, "copper_ring", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);
            sim.MoveItem(sim.InventoryOf(hero), 1, sim.EquipmentOf(hero), -1);

            AssertSlot(sim, sim.EquipmentOf(hero), 6, "copper_ring", 1);
            AssertSlot(sim, sim.EquipmentOf(hero), 7, "copper_ring", 1);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(1440), "in hundredths");
        }

        [Test]
        public void Equip_AutoSlotTaken_ReplacesFirstFitting()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "leather_cap", 2);
            sim.Put(sim.InventoryOf(hero), 4, "iron_helmet", 1);

            sim.MoveItem(sim.InventoryOf(hero), 4, sim.EquipmentOf(hero), -1);

            AssertSlot(sim, sim.EquipmentOf(hero), 2, "iron_helmet", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 4, "leather_cap", 1);
        }

        [Test]
        public void Equip_ShieldIntoMainHand_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "wooden_shield", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), 0);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "wooden_shield", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
        }

        [Test]
        public void Equip_Resource_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 3);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 3);
        }

        [Test]
        public void TwoHanded_DisplacesBothHands()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Equip(hero, "wooden_shield", 1);
            sim.Put(sim.InventoryOf(hero), 5, "great_axe", 1);

            sim.MoveItem(sim.InventoryOf(hero), 5, sim.EquipmentOf(hero), 0);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "great_axe", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 1).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 5, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "wooden_shield", 1);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(22));
            Assert.That(Stats(sim, hero).BlockDefense, Is.EqualTo(0));
        }

        [Test]
        public void OffHandItem_DisplacesTwoHanded()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", 0);
            sim.Put(sim.InventoryOf(hero), 7, "wooden_shield", 1);

            sim.MoveItem(sim.InventoryOf(hero), 7, sim.EquipmentOf(hero), 1);

            AssertSlot(sim, sim.EquipmentOf(hero), 1, "wooden_shield", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 7, "great_axe", 1);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
            Assert.That((Stats(sim, hero).Defense, Stats(sim, hero).BlockDefense), Is.EqualTo((300, 2)));
        }

        /// <summary>An automatic slot (a right click) for a one-handed weapon is the main hand while a two-handed one is held.</summary>
        [Test]
        public void EquipAuto_OneHandedWhileTwoHanded_GoesToMainHand()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "great_axe", 0);
            sim.Put(sim.InventoryOf(hero), 7, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 7, sim.EquipmentOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 1).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 7, "great_axe", 1);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        [Test]
        public void TwoHanded_OffHandBusy_FullInventory_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Equip(hero, "wooden_shield", 1);
            sim.Put(sim.InventoryOf(hero), 0, "great_axe", 1);
            sim.Give(hero, "leather_cap", 19);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), 0);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            AssertSlot(sim, sim.EquipmentOf(hero), 1, "wooden_shield", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "great_axe", 1);
            Assert.That(Count(sim, hero, "leather_cap"), Is.EqualTo(19));
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
            Assert.That((Stats(sim, hero).Defense, Stats(sim, hero).BlockDefense), Is.EqualTo((300, 2)));
        }

        [Test]
        public void Unequip_IntoFullInventory_RejectedNothingLost()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "rusty_sword", 20);
            sim.Equip(hero, "rusty_sword", 0);

            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            Assert.That(Count(sim, hero, "rusty_sword"), Is.EqualTo(20));
            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        [Test]
        public void Unequip_IntoInventory_RemovesBonus()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);

            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(hero), -1);

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
        }

        [Test]
        public void Unequip_OntoInventoryItem_JustUnequips()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "rusty_sword", 0);
            sim.Put(sim.InventoryOf(hero), 0, "iron_sword", 1);

            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword", 1);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
        }

        [Test]
        public void SwapHands_KeepsBothWeapons()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.EntityManager.GetBuffer<KnownSkill>(hero).Add(new KnownSkill { SkillId = new ContentId("dual_wield") });
            sim.Equip(hero, "rusty_sword", 0);
            sim.Equip(hero, "iron_sword", 1);

            sim.MoveItem(sim.EquipmentOf(hero), 1, sim.EquipmentOf(hero), 0);

            AssertSlot(sim, sim.EquipmentOf(hero), 0, "iron_sword", 1);
            AssertSlot(sim, sim.EquipmentOf(hero), 1, "rusty_sword", 1);
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(hero).Value.Attack, Is.EqualTo(2625), "(18 + 20% of 15) × 125%, in hundredths, whichever hand holds the stronger");
        }

        [Test]
        public void ToStash_FromCharacterInLocation_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
        }

        [Test]
        public void FromStash_ToCharacterInLocation_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(sim.Stash, "rat_tail", 5);
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "arena");

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), -1);
            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);

            sim.Recall(group);
            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), -1);
            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Count(sim, hero, "rat_tail"), Is.EqualTo(5));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void DropOntoOtherContainersItem_NoSwap_GoesIntoFreeRoom()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Give(sim.Stash, "rat_tail", 5);
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), 0);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True, "nothing comes back to a character in a location");
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rusty_sword", 1);
        }

        [Test]
        public void DropOntoOtherInventoryFull_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "leather_cap", 20);
            sim.Give(sim.Stash, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), 3);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 3, "leather_cap", 1);
        }

        [Test]
        public void EquipInLocation_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
        }

        /// <summary>items-and-enhancement.md, Moving items: stackables move as many as fit, the rest stays in its slot.</summary>
        [Test]
        public void MoveStackIntoOtherInventory_OnlyPartFits_MovesWhatFitsRestStays()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "leather_cap", 19);
            sim.Put(sim.InventoryOf(hero), 19, "rat_tail", 995);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(hero), 19, "rat_tail", 999);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 6);
        }

        /// <summary>items-and-enhancement.md, Moving items: between containers, a move where nothing fits is refused.</summary>
        [Test]
        public void MoveStackIntoOtherInventory_NothingFits_RejectedNothingChanges()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "leather_cap", 19);
            sim.Put(sim.InventoryOf(hero), 19, "rat_tail", 999);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), 19);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(hero), 19, "rat_tail", 999);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);
        }

        [Test]
        public void DropPartOntoOtherContainersItem_GoesIntoFreeRoom()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 7);
            sim.Give(sim.Stash, "rusty_sword", 1);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), 0, 3);

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 4);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rat_tail", 3);
        }

        [Test]
        public void DropOntoOtherContainersSameStack_MergesRestIntoFreeRoom()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);
            sim.Give(sim.Stash, "rat_tail", 995);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), 0);

            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 999);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rat_tail", 6);
        }

        [Test]
        public void Unequip_OntoItemOfFullInventory_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "leather_cap", 20);
            sim.Equip(hero, "rusty_sword", 0);

            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(hero), 4);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.EquipmentOf(hero), 0, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 4, "leather_cap", 1);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(15));
        }

        [Test]
        public void EquipFromStash_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.EquipmentOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(1));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "iron_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
        }

        [Test]
        public void Move_KeepsInstance()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            var marker = sim.EntityManager.CreateEntity();
            sim.Put(sim.InventoryOf(hero), 2, "iron_sword", 1, instance: marker);

            sim.MoveItem(sim.InventoryOf(hero), 2, sim.InventoryOf(sim.Stash), -1);
            Assert.That(Get(sim, sim.InventoryOf(sim.Stash), 0).Instance, Is.EqualTo(marker));

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(hero), -1);
            sim.MoveItem(sim.InventoryOf(hero), 0, sim.EquipmentOf(hero), -1);
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).Instance, Is.EqualTo(marker));
        }

        [Test]
        public void Move_SameSlotOrAutoInSameContainer_NothingHappens()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 3, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(hero), 3, sim.InventoryOf(hero), 3);
            sim.MoveItem(sim.InventoryOf(hero), 3, sim.InventoryOf(hero), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(hero), 3, "rat_tail", 5);
        }

        /// <summary>items-and-enhancement.md, Moving items: inside one container a drop onto a full stack changes nothing, and is not refused.</summary>
        [Test]
        public void Move_OntoFullStack_NothingMoves()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 999);
            sim.Put(sim.InventoryOf(hero), 1, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(hero), 1, sim.InventoryOf(hero), 0);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 999);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rat_tail", 5);
        }

        [Test]
        public void Move_ToStashNextFreeSlot_AppendsAndTrims()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "leather_cap", 3);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 2, sim.InventoryOf(sim.Stash), 3);
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            Assert.That(slots.Length, Is.EqualTo(4));
            Assert.That(slots[2].IsEmpty, Is.True);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 3, sim.InventoryOf(sim.Stash), 2);
            slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            Assert.That(slots.Length, Is.EqualTo(3), "slot 3 is emptied and the empty tail is trimmed");
            Assert.That(slots[2].IsEmpty, Is.False);
            Assert.That(Rejections(sim), Is.EqualTo(0));
        }

        [Test]
        public void EquipFromOtherCharacter_Rejected()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            sim.Equip(a, "rusty_sword", 0);
            sim.Put(sim.InventoryOf(a), 0, "iron_sword", 1);

            sim.MoveItem(sim.EquipmentOf(a), 0, sim.EquipmentOf(b), 0);
            Assert.That(Rejections(sim), Is.EqualTo(1), "from the other character's equipment");
            sim.MoveItem(sim.InventoryOf(a), 0, sim.EquipmentOf(b), -1);
            Assert.That(Rejections(sim), Is.EqualTo(1), "from the other character's inventory");

            AssertSlot(sim, sim.EquipmentOf(a), 0, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(a), 0, "iron_sword", 1);
            Assert.That(Get(sim, sim.EquipmentOf(b), 0).IsEmpty, Is.True);
        }

        [Test]
        public void GiveToOtherCharactersInventory_InHub_Allowed()
        {
            using var sim = new SimTestWorld();
            var a = sim.Hire("a", "warrior");
            var b = sim.Hire("b", "warrior");
            sim.Equip(a, "rusty_sword", 0);

            sim.MoveItem(sim.EquipmentOf(a), 0, sim.InventoryOf(b), -1);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(b), 0, "rusty_sword", 1);
            Assert.That(Stats(sim, a).Attack, Is.EqualTo(12));
        }

        [Test]
        public void CompetingRequests_FirstInContentOrderWins()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 5, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 2, "leather_cap", 1);
            CreateMove(sim, sim.InventoryOf(hero), 5, sim.InventoryOf(hero), 9);
            CreateMove(sim, sim.InventoryOf(hero), 2, sim.InventoryOf(hero), 9);

            sim.Tick();

            AssertSlot(sim, sim.InventoryOf(hero), 9, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 5, "leather_cap", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 2).IsEmpty, Is.True);
        }

        /// <summary>A swap earlier in the tick puts another item into the slot a later move names; that move is rejected.</summary>
        [Test]
        public void Move_SlotRefilledEarlierThisTick_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rusty_sword", 1);
            sim.Put(sim.InventoryOf(hero), 1, "leather_cap", 1);
            CreateMove(sim, sim.InventoryOf(hero), 0, sim.InventoryOf(hero), 1);
            CreateMove(sim, sim.InventoryOf(hero), 1, sim.InventoryOf(sim.Stash), -1);

            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(1));
            Assert.That(sim.GetSingleton<CommandRejectedEvent>().Reason.ToString(), Is.EqualTo("The slot no longer holds that item."));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "leather_cap", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword", 1);
            Assert.That(Count(sim, sim.Stash, "rusty_sword"), Is.EqualTo(0));
        }

        [Test]
        public void Move_ToMissingContainer_Refused()
        {
            using var sim = new SimTestWorld(ticks: 1);
            sim.Give(sim.Stash, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(Entity.Null), 0);

            Assert.That(RejectionReason(sim), Is.EqualTo("Item container does not exist."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
        }

        /// <summary>A dead member is in its group's location, not in the hub: nothing may be given to it, even from the stash.</summary>
        [Test]
        public void Move_FromStashToDeadMember_Refused()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            sim.Give(sim.Stash, "rat_tail", 5);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(dead), -1);

            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 5);
            Assert.That(Count(sim, dead, "rat_tail"), Is.EqualTo(0));
        }

        /// <summary>
        /// A dead character takes no orders: moves between its own containers and out of them (to the stash) are refused
        /// and change nothing; only Unload moves its items (UnloadTests).
        /// </summary>
        [Test]
        public void OwnInventoryToEquipment_DeadMember_Refused()
        {
            using var sim = new SimTestWorld();
            var dead = sim.CreateDeadMember();
            int helmet = default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet);
            sim.Put(sim.InventoryOf(dead), 0, "leather_cap", 1);
            sim.Put(sim.InventoryOf(dead), 1, "rat_tail", 3);
            sim.Equip(dead, "leather_cap", helmet);

            sim.MoveItem(sim.InventoryOf(dead), 0, sim.EquipmentOf(dead), -1);
            Assert.That(RejectionReason(sim), Is.EqualTo("A dead character takes no item orders."), "inventory to equipment");
            sim.MoveItem(sim.EquipmentOf(dead), helmet, sim.InventoryOf(dead), -1);
            Assert.That(Rejections(sim), Is.EqualTo(1), "equipment to inventory");
            sim.MoveItem(sim.InventoryOf(dead), 1, sim.InventoryOf(dead), 7);
            Assert.That(Rejections(sim), Is.EqualTo(1), "inside the inventory");
            sim.MoveItem(sim.InventoryOf(dead), 1, sim.InventoryOf(sim.Stash), -1);
            Assert.That(Rejections(sim), Is.EqualTo(1), "to the stash");

            AssertSlot(sim, sim.InventoryOf(dead), 0, "leather_cap", 1);
            AssertSlot(sim, sim.InventoryOf(dead), 1, "rat_tail", 3);
            AssertSlot(sim, sim.EquipmentOf(dead), helmet, "leather_cap", 1);
            Assert.That(Get(sim, sim.InventoryOf(dead), 7).IsEmpty, Is.True);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        /// <summary>Only a part fits a full stash's stack: it goes, the rest stays.</summary>
        [Test]
        public void ToFullStash_PartFits_RestStays([Values(-1, 1)] int toSlot)
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "rat_tail", 995);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), toSlot);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rat_tail", 999);
            AssertSlot(sim, sim.InventoryOf(hero), 0, "rat_tail", 6);
        }

        /// <summary>Anywhere, onto another item and onto the slot after the last one.</summary>
        [Test]
        public void ToFullStash_NothingFits_Refused([Values(-1, 0, 2)] int toSlot)
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);
            var before = new Belongings(sim);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), toSlot);

            before.AssertRefused("The stash is full.");
        }

        [Test]
        public void OntoFullStackOfFullStash_Refused()
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "rat_tail", 999);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);
            var before = new Belongings(sim);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), 1);

            before.AssertRefused("The stash is full.");
        }

        [Test]
        public void WornItemToFullStash_Refused()
        {
            using var sim = FullStash(out var hero);
            sim.Equip(hero, "rusty_sword", 0);
            var before = new Belongings(sim);

            sim.MoveItem(sim.EquipmentOf(hero), 0, sim.InventoryOf(sim.Stash), -1);

            before.AssertRefused("The stash is full.");
        }

        [Test]
        public void ToFullStash_OntoEmptySlot_Refused()
        {
            using var sim = FullStashWithHole(out var hero);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);
            var before = new Belongings(sim);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), 1);

            before.AssertRefused("The stash is full.");
        }

        [Test]
        public void SplitInsideFullStash_Refused()
        {
            using var sim = FullStashWithHole(out _);
            var before = new Belongings(sim);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 2, sim.InventoryOf(sim.Stash), 1, 4);

            before.AssertRefused("The stash is full.");
        }

        [Test]
        public void InsideFullStash_WholeStackToEmptySlot_Moves()
        {
            using var sim = FullStashWithHole(out _);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 2, sim.InventoryOf(sim.Stash), 1);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rat_tail", 10);
        }

        [Test]
        public void InsideFullStash_Swap_Works()
        {
            using var sim = FullStash(out _);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(sim.Stash), 1);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "wooden_shield", 1);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "leather_cap", 1);
        }

        [Test]
        public void InsideFullStash_Merge_Works()
        {
            using var sim = FullStash(out _);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 3);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "rat_tail", 4);

            sim.MoveItem(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(sim.Stash), 1);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 1, "rat_tail", 7);
        }

        /// <summary>A save may hold more than the capacity: no new stack goes in, a stack still takes more.</summary>
        [Test]
        public void ToStashOverCapacity_NewStackRefused_TopUpWorks()
        {
            using var sim = FullStash(out var hero);
            sim.Put(sim.InventoryOf(sim.Stash), 2, "rat_tail", 5);
            sim.Put(sim.InventoryOf(hero), 0, "leather", 10);
            sim.Put(sim.InventoryOf(hero), 1, "rat_tail", 10);
            var before = new Belongings(sim);

            sim.MoveItem(sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), -1);
            before.AssertRefused("The stash is full.");
            sim.MoveItem(sim.InventoryOf(hero), 1, sim.InventoryOf(sim.Stash), -1);

            Assert.That(Rejections(sim), Is.Zero);
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 2, "rat_tail", 15);
        }

        [Test]
        public void ToStash_TwoInOneTick_SecondFindsItFull()
        {
            using var sim = FullStash(out var hero, capacity: 3);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);
            sim.Put(sim.InventoryOf(hero), 1, "leather", 10);
            CreateMove(sim, sim.InventoryOf(hero), 0, sim.InventoryOf(sim.Stash), -1);
            CreateMove(sim, sim.InventoryOf(hero), 1, sim.InventoryOf(sim.Stash), -1);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is full."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 2, "rat_tail", 10);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "leather", 10);
        }

        /// <summary>A stash holding a cap and a shield, full at the default capacity, and a character in the hub.</summary>
        private SimTestWorld FullStash(out Entity hero, int capacity = 2)
        {
            var sim = new SimTestWorld(ticks: 1, stashCapacity: capacity);
            try
            {
                hero = sim.Hire("a", "warrior");
                sim.Put(sim.InventoryOf(sim.Stash), 0, "leather_cap", 1);
                sim.Put(sim.InventoryOf(sim.Stash), 1, "wooden_shield", 1);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>A refused move reads its containers read-only, so the windows' change-filtered reads skip the tick.</summary>
        [TestCase(4, 6, "Invalid item count.")]
        [TestCase(-2, 0, "The item does not fit that slot.")]
        [TestCase(20, 0, "The item does not fit that slot.")]
        public void Move_Refused_SourceVersionUnchanged(int toSlot, int count, string reason)
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("rat_tail"), To = sim.InventoryOf(hero), ToSlot = toSlot, Count = count });
            uint version = sim.ChangeVersionOf<InventorySlot>(hero);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo(reason));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(version));
        }

        [Test]
        public void Move_Accepted_SourceVersionMoves()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("rat_tail"), To = sim.InventoryOf(hero), ToSlot = 4 });
            uint version = sim.ChangeVersionOf<InventorySlot>(hero);

            sim.Tick();

            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.Not.EqualTo(version));
        }

        /// <summary>A full stash is seen before anything is written, for a piece of gear, a stack and a stack dropped on a full one.</summary>
        [TestCase("iron_sword", 1, -1)]
        [TestCase("rat_tail", 5, -1)]
        [TestCase("rat_tail", 5, 1)]
        public void Move_IntoFullStash_VersionsUnchanged(string item, int count, int toSlot)
        {
            using var sim = new SimTestWorld(ticks: 1, stashCapacity: 2);
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, item, count);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "leather_cap", 1);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "rat_tail", 999);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId(item), To = sim.InventoryOf(sim.Stash), ToSlot = toSlot });
            uint bag = sim.ChangeVersionOf<InventorySlot>(hero);
            uint stash = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is full."));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bag), "the bag");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stash), "the stash");
        }

        /// <summary>A new stack on a named empty slot of a full stash, from a bag or split inside it, is refused before the first write.</summary>
        [Test]
        public void Move_OntoEmptySlotOfFullStash_VersionsUnchanged([Values] bool isSplit)
        {
            using var sim = FullStashWithHole(out var hero);
            var stash = sim.InventoryOf(sim.Stash);
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 10);
            sim.Queue(new MoveItemRequest { From = isSplit ? stash : sim.InventoryOf(hero), FromSlot = isSplit ? 2 : 0, ItemId = new ContentId("rat_tail"), To = stash, ToSlot = 1, Count = 4 });
            uint bagVersion = sim.ChangeVersionOf<InventorySlot>(hero);
            uint stashVersion = sim.ChangeVersionOf<InventorySlot>(sim.Stash);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("The stash is full."));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bagVersion), "the bag");
            Assert.That(sim.ChangeVersionOf<InventorySlot>(sim.Stash), Is.EqualTo(stashVersion), "the stash");
        }

        /// <summary>An item that fits no equipment slot is refused with the bag and the equipment unwritten.</summary>
        [Test]
        public void Equip_Refused_VersionsUnchanged()
        {
            using var sim = new SimTestWorld(ticks: 1);
            var hero = sim.Hire("a", "warrior");
            sim.Put(sim.InventoryOf(hero), 0, "rat_tail", 5);
            sim.Queue(new MoveItemRequest { From = sim.InventoryOf(hero), FromSlot = 0, ItemId = new ContentId("rat_tail"), To = sim.EquipmentOf(hero), ToSlot = -1 });
            uint bag = sim.ChangeVersionOf<InventorySlot>(hero);
            uint worn = sim.ChangeVersionOf<EquipmentSlot>(hero);

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("No equipment slot fits the item."));
            Assert.That(sim.ChangeVersionOf<InventorySlot>(hero), Is.EqualTo(bag), "the bag");
            Assert.That(sim.ChangeVersionOf<EquipmentSlot>(hero), Is.EqualTo(worn), "the equipment");
        }

        /// <summary>A stash of capacity 2 holding a cap, an empty slot and 10 tails.</summary>
        private SimTestWorld FullStashWithHole(out Entity hero)
        {
            var sim = FullStash(out hero);
            try
            {
                sim.Put(sim.InventoryOf(sim.Stash), 2, "rat_tail", 10);
                sim.CreateItemContainers().Set(sim.InventoryOf(sim.Stash), 1, default);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void CreateMove(SimTestWorld sim, ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot)
        {
            var request = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(request, new MoveItemRequest { From = from, FromSlot = fromSlot, ItemId = sim.SeenItem(from, fromSlot), To = to, ToSlot = toSlot });
        }

        private ItemStack Get(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            return sim.CreateItemContainers().Get(container, slot);
        }

        private void AssertSlot(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey, int count)
        {
            var stack = Get(sim, container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
        }

        private int Count(SimTestWorld sim, Entity owner, string itemKey)
        {
            return new InventoryEditor(sim.EntityManager.GetBuffer<InventorySlot>(owner), sim.GetSingleton<ContentDatabase>().Blob).CountOf(new ContentId(itemKey));
        }

        private int Rejections(SimTestWorld sim)
        {
            return sim.CountEntitiesWith<CommandRejectedEvent>();
        }

        /// <summary>The reason of this tick's only rejection.</summary>
        private string RejectionReason(SimTestWorld sim)
        {
            Assert.That(Rejections(sim), Is.EqualTo(1));
            return sim.GetSingleton<CommandRejectedEvent>().Reason.ToString();
        }

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.StatsInPoints(unit);
        }
    }
}
