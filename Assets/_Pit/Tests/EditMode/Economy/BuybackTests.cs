using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Economy
{
    public sealed class BuybackTests
    {
        [Test]
        public void Sell_AddsBuybackEntry()
        {
            using var sim = StashWith("rat_tail", 10);

            sim.Sell(0, "rat_tail", 4);

            var entry = sim.BuybackList.Single();
            Assert.That(entry.ItemId, Is.EqualTo(new ContentId("rat_tail")));
            Assert.That(entry.Count, Is.EqualTo(4));
            Assert.That(entry.Price, Is.EqualTo(4));
            Assert.That(entry.Instance, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void Buyback_ReturnsItemForSalePrice()
        {
            using var sim = StashWith("iron_sword", 1);
            sim.Sell(0, "iron_sword");
            Assert.That(sim.Gold, Is.EqualTo(375));

            sim.Buyback(0, "iron_sword");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(StashSlot(sim, 0).ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(sim.BuybackList, Is.Empty);
        }

        [Test]
        public void Buyback_EnhancedItem_KeepsLevel()
        {
            using var sim = EnhancedSword(2);
            var instance = StashSlot(sim, 0).Instance;
            sim.Sell(0, "iron_sword");

            sim.Buyback(0, "iron_sword");

            var slot = StashSlot(sim, 0);
            Assert.That(slot.ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(slot.Instance, Is.EqualTo(instance));
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(instance).Level, Is.EqualTo(2));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Buyback_SameIndexTwice_OnlyOneReturned()
        {
            using var sim = StashWith("rat_tail", 10);
            sim.Sell(0, "rat_tail", 4);
            sim.Sell(0, "rat_tail", 2);

            for (int i = 0; i < 2; i++)
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new BuybackItemRequest { Index = 0, ItemId = new ContentId("rat_tail") });
            }

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in the buyback list can be bought back."));
            Assert.That(sim.BuybackList.Single().Count, Is.EqualTo(2), "the newer sale stays");
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(8));
            Assert.That(sim.Gold, Is.EqualTo(2));
        }

        [Test]
        public void Sell_SeveralIntoFullList_DropsOldestInOrder()
        {
            using var sim = EnhancedSword(1);
            sim.Give(sim.Stash, "rat_tail", 10);
            int tails = SlotOf(sim, "rat_tail");
            sim.Sell(0, "iron_sword");
            sim.Sell(tails, "rat_tail", 1);
            SetCapacity(sim, 2);

            foreach (int count in new[] { 2, 3 })
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SellItemRequest { Slot = tails, ItemId = new ContentId("rat_tail"), Count = count });
            }

            sim.Tick();

            Assert.That(sim.BuybackList.Select(entry => entry.Count), Is.EqualTo(new[] { 2, 3 }));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        [Test]
        public void Buyback_PushedOut_DestroysInstance()
        {
            using var sim = EnhancedSword(2);
            SetCapacity(sim, 2);
            sim.Give(sim.Stash, "rat_tail", 10);
            int tails = SlotOf(sim, "rat_tail");
            sim.Sell(0, "iron_sword");

            sim.Sell(tails, "rat_tail", 1);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
            sim.Sell(tails, "rat_tail", 1);

            Assert.That(sim.BuybackList.Select(entry => entry.ItemId), Is.EqualTo(new[] { new ContentId("rat_tail"), new ContentId("rat_tail") }));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
        }

        [Test]
        public void Buyback_NotEnoughGold_Rejected()
        {
            using var sim = StashWith("iron_sword", 1);
            sim.Sell(0, "iron_sword");
            sim.Gold = 374;

            sim.Buyback(0, "iron_sword");

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(374));
            Assert.That(sim.BuybackList.Length, Is.EqualTo(1));
            Assert.That(StashSlot(sim, 0).ItemId.IsNone, Is.True);
        }

        [Test]
        public void Buyback_WrongIndexOrItem_Rejected()
        {
            using var sim = StashWith("iron_sword", 1);
            sim.Sell(0, "iron_sword");

            sim.Buyback(1, "iron_sword");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in the buyback list can be bought back."), "past the end");
            sim.Buyback(-1, "iron_sword");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in the buyback list can be bought back."), "negative");
            sim.Buyback(0, "rat_tail");
            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in the buyback list can be bought back."), "other item");

            Assert.That(sim.Gold, Is.EqualTo(375));
            Assert.That(sim.BuybackList.Length, Is.EqualTo(1));
        }

        [Test]
        public void Buyback_TwoInOneTick_BothReturned()
        {
            using var sim = StashWith("iron_sword", 1);
            sim.Give(sim.Stash, "rat_tail", 8);
            int tails = SlotOf(sim, "rat_tail");
            sim.Sell(0, "iron_sword");
            sim.Sell(tails, "rat_tail");

            foreach (var (index, itemKey) in new[] { (0, "iron_sword"), (1, "rat_tail") })
            {
                sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new BuybackItemRequest { Index = index, ItemId = new ContentId(itemKey) });
            }

            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.BuybackList, Is.Empty);
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(CountInStash(sim, "iron_sword"), Is.EqualTo(1));
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(8));
        }

        [Test]
        public void Buyback_CapacityZero_KeepsNothing()
        {
            using var sim = EnhancedSword(1);
            SetCapacity(sim, 0);

            sim.Sell(0, "iron_sword");

            Assert.That(sim.BuybackList, Is.Empty);
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(375));
        }

        [Test]
        public void Buyback_WhileGroupInLocation_Allowed()
        {
            using var sim = StashWith("rat_tail", 10);
            sim.SendGroup(sim.CreateGroup(sim.Hire("a", "warrior")), "arena");
            sim.Sell(0, "rat_tail");

            sim.Buyback(0, "rat_tail");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(10));
        }

        [Test]
        public void Buyback_ItemRemovedFromContent_Rejected()
        {
            using var sim = StashWith("rat_tail", 10);
            sim.Sell(0, "rat_tail");
            var buyback = sim.EntityManager.GetBuffer<BuybackEntry>(BuybackListEntity(sim));
            buyback[0] = new BuybackEntry { ItemId = new ContentId("removed_item"), Count = 1, Price = 1 };

            sim.Buyback(0, "removed_item");

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be bought back."));
            Assert.That(sim.Gold, Is.EqualTo(10));
            Assert.That(sim.BuybackList.Length, Is.EqualTo(1));
        }

        private SimTestWorld StashWith(string itemKey, int count)
        {
            var sim = new SimTestWorld();
            sim.Tick();
            sim.Give(sim.Stash, itemKey, count);
            return sim;
        }

        /// <summary>A world whose stash slot 0 holds an iron_sword enhanced to <paramref name="level"/> (safe levels) and nothing else.</summary>
        private SimTestWorld EnhancedSword(int level)
        {
            var sim = StashWith("iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", level);
            for (int i = 0; i < level; i++)
            {
                sim.Enhance(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(sim.Stash), 1);
            }

            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(StashSlot(sim, 0).Instance).Level, Is.EqualTo(level));
            return sim;
        }

        private void SetCapacity(SimTestWorld sim, int capacity)
        {
            var rules = sim.GetSingleton<EconomyRules>();
            rules.BuybackCapacity = capacity;
            sim.SetSingleton(rules);
        }

        private Entity BuybackListEntity(SimTestWorld sim)
        {
            using var query = sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<BuybackList>());
            return query.GetSingletonEntity();
        }

        private InventorySlot StashSlot(SimTestWorld sim, int slot)
        {
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash);
            return slot < slots.Length ? slots[slot] : default;
        }

        private int SlotOf(SimTestWorld sim, string itemKey)
        {
            var slots = sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray();
            return System.Array.FindIndex(slots, slot => slot.ItemId == new ContentId(itemKey));
        }

        private int CountInStash(SimTestWorld sim, string itemKey)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).AsNativeArray().ToArray().Where(slot => slot.ItemId == new ContentId(itemKey)).Sum(slot => slot.Count);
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
