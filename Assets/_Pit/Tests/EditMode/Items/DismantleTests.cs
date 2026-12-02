using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Items
{
    public sealed class DismantleTests
    {
        private const int MainHand = 0;

        [Test]
        public void Dismantle_GivesCrystalsToStash()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "iron_sword", 1);

            sim.Dismantle(sim.InventoryOf(hero), 0);

            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
            var dismantled = sim.GetSingleton<ItemDismantledEvent>();
            Assert.That(dismantled.ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(dismantled.CrystalItemId, Is.EqualTo(new ContentId("crystal")));
            Assert.That(dismantled.CrystalCount, Is.EqualTo(3));
        }

        [Test]
        public void Dismantle_EnhancedItem_SameYield()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var instance = sim.EntityManager.CreateEntity();
            sim.EntityManager.AddComponentData(instance, new ItemInstance { ItemId = new ContentId("iron_sword") });
            sim.EntityManager.AddComponentData(instance, new Enhancement { Level = 4 });
            sim.Put(Stash(sim), 0, "iron_sword", 1, instance: instance);

            sim.Dismantle(Stash(sim), 0);

            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        [Test]
        public void Dismantle_StashItem_CrystalsMergeIntoStack()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "crystal", 2);
            sim.Give(sim.Stash, "great_axe", 1);

            sim.Dismantle(Stash(sim), 1);

            AssertSlot(sim, Stash(sim), 0, "crystal", 8);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(1));
        }

        [Test]
        public void Dismantle_Equipped_RemovesBonus()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Tick();
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(18));

            sim.Dismantle(sim.EquipmentOf(hero), MainHand);

            Assert.That(Get(sim, sim.EquipmentOf(hero), MainHand).IsEmpty, Is.True);
            Assert.That(Stats(sim, hero).Attack, Is.EqualTo(12));
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
        }

        [Test]
        public void Dismantle_StartingRankOrNotEquipment_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "rusty_sword", 1);
            sim.Give(sim.Stash, "copper_ring", 1);
            sim.Give(sim.Stash, "rat_tail", 5);

            for (int slot = 0; slot < 3; slot++)
            {
                sim.Dismantle(Stash(sim), slot);
                Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."), $"slot {slot}");
            }

            AssertSlot(sim, Stash(sim), 0, "rusty_sword", 1);
            AssertSlot(sim, Stash(sim), 1, "copper_ring", 1);
            AssertSlot(sim, Stash(sim), 2, "rat_tail", 5);
        }

        [Test]
        public void Dismantle_CheapItem_Rejected()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "iron_sword").Price = 499;
            using var sim = new SimTestWorld(content);
            sim.Tick();
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.Dismantle(Stash(sim), 0);

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."));
            AssertSlot(sim, Stash(sim), 0, "iron_sword", 1);
        }

        [Test]
        public void Dismantle_LockedOrEmpty_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Put(Stash(sim), 0, "iron_sword", 1, isLocked: true);

            sim.Dismantle(Stash(sim), 0);
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a filled, unlocked slot can be dismantled."), "locked");
            sim.Dismantle(Stash(sim), 1);
            Assert.That(RejectionReason(sim), Is.EqualTo("Only a filled, unlocked slot can be dismantled."), "empty");

            AssertSlot(sim, Stash(sim), 0, "iron_sword", 1);
        }

        [Test]
        public void Dismantle_CharacterInLocation_Rejected()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "iron_sword", 1);
            sim.SendGroup(sim.CreateGroup(hero), "arena");

            sim.Dismantle(sim.InventoryOf(hero), 0);

            Assert.That(RejectionReason(sim), Is.EqualTo("Items can only be dismantled in the hub."));
            AssertSlot(sim, sim.InventoryOf(hero), 0, "iron_sword", 1);
        }

        [Test]
        public void Dismantle_SeveralInOneTick_AllCrystals()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "great_axe", 1);

            RequestDismantle(sim, Stash(sim), 1);
            RequestDismantle(sim, Stash(sim), 0);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, Stash(sim), 0, "crystal", 9);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(1));
        }

        [Test]
        public void Dismantle_SameSlotTwiceInOneTick_PaidOnce()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Give(hero, "iron_sword", 1);

            RequestDismantle(sim, sim.InventoryOf(hero), 0);
            RequestDismantle(sim, sim.InventoryOf(hero), 0);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Only a filled, unlocked slot can be dismantled."));
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.EqualTo(1));
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
        }

        [Test]
        public void Dismantle_EnhancedThisTick_NoOrphanInstance()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new EnhanceItemRequest { Container = Stash(sim), Slot = 0, ScrollContainer = Stash(sim), ScrollSlot = 1 });
            RequestDismantle(sim, Stash(sim), 0);
            sim.Tick();

            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().Outcome, Is.EqualTo(EnhanceOutcome.Succeeded));
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.EqualTo(1));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
            AssertSlot(sim, Stash(sim), 0, "crystal", 3);
        }

        [Test]
        public void Dismantle_NoCrystalItem_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            var economy = sim.GetSingleton<EconomyRules>();
            economy.CrystalItemId = new ContentId("missing_crystal");
            sim.SetSingleton(economy);
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.Dismantle(Stash(sim), 0);

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."));
            AssertSlot(sim, Stash(sim), 0, "iron_sword", 1);
        }

        private void RequestDismantle(SimTestWorld sim, ItemContainerRef container, int slot)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DismantleItemRequest { Container = container, Slot = slot });
        }

        private ItemContainerRef Stash(SimTestWorld sim)
        {
            return sim.InventoryOf(sim.Stash);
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

        private StatBlock Stats(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<FinalStats>(unit).Value;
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
    }
}
