using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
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
            using var sim = StashWith("iron_sword");

            sim.Dismantle(0, "iron_sword");

            AssertSlot(sim, 0, "crystal", 3);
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

            sim.Dismantle(0, "iron_sword");

            AssertSlot(sim, 0, "crystal", 3);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        [Test]
        public void Dismantle_CrystalsMergeIntoStack()
        {
            using var sim = StashWith("crystal");
            sim.Give(sim.Stash, "crystal", 1);
            sim.Give(sim.Stash, "great_axe", 1);

            sim.Dismantle(1, "great_axe");

            AssertSlot(sim, 0, "crystal", 8);
            Assert.That(StashLength(sim), Is.EqualTo(1));
        }

        [Test]
        public void Dismantle_FromCharacter_Impossible()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.Equip(hero, "iron_sword", MainHand);
            sim.Give(hero, "iron_sword", 1);

            sim.Dismantle(0, "iron_sword");

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be dismantled."));
            AssertItem(sim, sim.InventoryOf(hero), 0, "iron_sword", 1);
            AssertItem(sim, sim.EquipmentOf(hero), MainHand, "iron_sword", 1);
            Assert.That(StashLength(sim), Is.EqualTo(0));
        }

        [Test]
        public void Dismantle_StartingRankOrNotEquipment_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, "rusty_sword", 1);
            sim.Give(sim.Stash, "copper_ring", 1);
            sim.Give(sim.Stash, "rat_tail", 5);

            string[] items = { "rusty_sword", "copper_ring", "rat_tail" };
            for (int slot = 0; slot < items.Length; slot++)
            {
                sim.Dismantle(slot, items[slot]);
                Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."), items[slot]);
            }

            AssertSlot(sim, 0, "rusty_sword", 1);
            AssertSlot(sim, 1, "copper_ring", 1);
            AssertSlot(sim, 2, "rat_tail", 5);
        }

        /// <summary>
        /// A trophy priced above a crystal's worth is still refused: it has no MaxEnhancementLevel, so it yields nothing
        /// (no kind check needed).
        /// </summary>
        [Test]
        public void Dismantle_Trophy_Refused()
        {
            var content = new TestContent().Create();
            var tail = content.Items.Find(item => item.Key == "rat_tail");
            Assert.That(tail.Kind, Is.EqualTo(ItemKind.Trophy));
            tail.Price = 5000;
            using var sim = new SimTestWorld(content);
            sim.Tick();
            Assert.That(tail.Price, Is.GreaterThanOrEqualTo(sim.GetSingleton<EconomyRules>().CrystalValue), "priced at a crystal's worth or more");
            sim.Give(sim.Stash, "rat_tail", 5);

            sim.Dismantle(0, "rat_tail");

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."));
            AssertSlot(sim, 0, "rat_tail", 5);
            Assert.That(StashLength(sim), Is.EqualTo(1), "no crystal");
        }

        [Test]
        public void Dismantle_CheapItem_Rejected()
        {
            var content = new TestContent().Create();
            content.Items.Find(item => item.Key == "iron_sword").Price = 499;
            using var sim = new SimTestWorld(content);
            sim.Tick();
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.Dismantle(0, "iron_sword");

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."));
            AssertSlot(sim, 0, "iron_sword", 1);
        }

        [Test]
        public void Dismantle_NoCrystalItem_Rejected()
        {
            using var sim = StashWith("iron_sword");
            var economy = sim.GetSingleton<EconomyRules>();
            economy.CrystalItemId = new ContentId("missing_crystal");
            sim.SetSingleton(economy);

            sim.Dismantle(0, "iron_sword");

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be dismantled."));
            AssertSlot(sim, 0, "iron_sword", 1);
        }

        [Test]
        public void Dismantle_WhileGroupInLocation_Allowed()
        {
            using var sim = new SimTestWorld();
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.Dismantle(0, "iron_sword");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, 0, "crystal", 3);
        }

        [Test]
        public void Dismantle_LockedEmptyOrOtherItem_Rejected()
        {
            using var sim = new SimTestWorld();
            sim.Tick();
            sim.Put(Stash(sim), 0, "iron_sword", 1, isLocked: true);
            sim.Put(Stash(sim), 1, "great_axe", 1);

            sim.Dismantle(0, "iron_sword");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be dismantled."), "locked");
            sim.Dismantle(2, "iron_sword");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be dismantled."), "empty");
            sim.Dismantle(1, "iron_sword");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be dismantled."), "other item");

            AssertSlot(sim, 0, "iron_sword", 1);
            AssertSlot(sim, 1, "great_axe", 1);
        }

        [Test]
        public void Dismantle_SeveralInOneTick_AllCrystals()
        {
            using var sim = StashWith("iron_sword");
            sim.Give(sim.Stash, "great_axe", 1);

            RequestDismantle(sim, 1, "great_axe");
            RequestDismantle(sim, 0, "iron_sword");
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, 0, "crystal", 9);
            Assert.That(StashLength(sim), Is.EqualTo(1));
        }

        [Test]
        public void Dismantle_SameSlotTwiceInOneTick_PaidOnce()
        {
            using var sim = StashWith("iron_sword");

            RequestDismantle(sim, 0, "iron_sword");
            RequestDismantle(sim, 0, "iron_sword");
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be dismantled."));
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.EqualTo(1));
            AssertSlot(sim, 0, "crystal", 3);
        }

        [Test]
        public void Dismantle_EnhancedThisTick_NoOrphanInstance()
        {
            using var sim = StashWith("iron_sword");
            sim.Give(sim.Stash, "weapon_scroll", 1);

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new EnhanceItemRequest { Container = Stash(sim), Slot = 0, ItemId = new ContentId("iron_sword"), ScrollContainer = Stash(sim), ScrollSlot = 1, ScrollItemId = new ContentId("weapon_scroll") });
            RequestDismantle(sim, 0, "iron_sword");
            sim.Tick();

            Assert.That(sim.GetSingleton<ItemEnhancedEvent>().Outcome, Is.EqualTo(EnhanceOutcome.Succeeded));
            Assert.That(sim.CountEntitiesWith<ItemDismantledEvent>(), Is.EqualTo(1));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
            AssertSlot(sim, 0, "crystal", 3);
        }

        /// <summary>A world after its first tick with one item in stash slot 0.</summary>
        private SimTestWorld StashWith(string itemKey)
        {
            var sim = new SimTestWorld(ticks: 1);
            try
            {
                sim.Give(sim.Stash, itemKey, 1);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void RequestDismantle(SimTestWorld sim, int slot, string itemKey)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new DismantleItemRequest { Slot = slot, ItemId = new ContentId(itemKey) });
        }

        private ItemContainerRef Stash(SimTestWorld sim)
        {
            return sim.InventoryOf(sim.Stash);
        }

        private int StashLength(SimTestWorld sim)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length;
        }

        private void AssertSlot(SimTestWorld sim, int slot, string itemKey, int count)
        {
            AssertItem(sim, Stash(sim), slot, itemKey, count);
        }

        private void AssertItem(SimTestWorld sim, ItemContainerRef container, int slot, string itemKey, int count)
        {
            var stack = sim.CreateItemContainers().Get(container, slot);
            Assert.That(stack.ItemId, Is.EqualTo(new ContentId(itemKey)), $"item in slot {slot}");
            Assert.That(stack.Count, Is.EqualTo(count), $"count in slot {slot}");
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
