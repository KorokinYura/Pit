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

            sim.Buyback(0);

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

            sim.Buyback(0);

            var slot = StashSlot(sim, 0);
            Assert.That(slot.ItemId, Is.EqualTo(new ContentId("iron_sword")));
            Assert.That(slot.Instance, Is.EqualTo(instance));
            Assert.That(sim.EntityManager.GetComponentData<Enhancement>(instance).Level, Is.EqualTo(2));
            Assert.That(sim.CountEntitiesWith<ItemInstance>(), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Sell_GivesEachSaleANewId()
        {
            using var sim = StashWith("rat_tail", 10);

            sim.Sell(0, "rat_tail", 1);
            sim.Sell(0, "rat_tail", 1);
            sim.Buyback(0);
            sim.Sell(0, "rat_tail", 1);

            Assert.That(sim.BuybackList.Select(entry => entry.SaleId), Is.EqualTo(new ulong[] { 2, 3 }));
        }

        [Test]
        public void Buyback_SameSaleTwice_OnlyOneReturned()
        {
            using var sim = StashWith("rat_tail", 10);
            sim.Sell(0, "rat_tail", 4);
            sim.Sell(0, "rat_tail", 2);
            ulong first = sim.BuybackList[0].SaleId;

            for (int i = 0; i < 2; i++)
            {
                RequestBuyback(sim, first);
            }

            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("This sale is no longer in the buyback list."));
            Assert.That(sim.BuybackList.Single().Count, Is.EqualTo(2), "the newer sale stays");
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(8));
            Assert.That(sim.Gold, Is.EqualTo(2));
        }

        /// <summary>
        /// A sale in the same tick pushes the oldest entry out and shifts the list; the buyback still gets the sale the
        /// player picked, not the entry that moved into its index.
        /// </summary>
        [Test]
        public void Buyback_WhileASaleShiftsTheList_GetsThePickedSale()
        {
            using var sim = StashWith("rat_tail", 10);
            SetCapacity(sim, 2);
            sim.Sell(0, "rat_tail", 1);
            sim.Sell(0, "rat_tail", 2);
            ulong picked = sim.BuybackList[1].SaleId;

            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SellItemRequest { Slot = 0, ItemId = new ContentId("rat_tail"), Count = 3 });
            RequestBuyback(sim, picked);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.BuybackList.Single().Count, Is.EqualTo(3), "only the new sale is left");
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(6), "10 - 1 - 2 - 3 sold, 2 bought back");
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

            sim.Buyback(0);

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(374));
            Assert.That(sim.BuybackList.Length, Is.EqualTo(1));
            Assert.That(StashSlot(sim, 0).ItemId.IsNone, Is.True);
        }

        [Test]
        public void Buyback_UnknownSale_Rejected([Values(0UL, 2UL)] ulong saleId)
        {
            using var sim = StashWith("iron_sword", 1);
            sim.Sell(0, "iron_sword");

            RequestBuyback(sim, saleId);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("This sale is no longer in the buyback list."));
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

            foreach (var entry in sim.BuybackList)
            {
                RequestBuyback(sim, entry.SaleId);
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

            sim.Buyback(0);

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountInStash(sim, "rat_tail"), Is.EqualTo(10));
        }

        [Test]
        public void Buyback_ItemRemovedFromContent_Rejected()
        {
            using var sim = StashWith("rat_tail", 10);
            sim.Sell(0, "rat_tail");
            var buyback = sim.EntityManager.GetBuffer<BuybackEntry>(BuybackListEntity(sim));
            buyback[0] = new BuybackEntry { SaleId = buyback[0].SaleId, ItemId = new ContentId("removed_item"), Count = 1, Price = 1 };

            sim.Buyback(0);

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be bought back."));
            Assert.That(sim.Gold, Is.EqualTo(10));
            Assert.That(sim.BuybackList.Length, Is.EqualTo(1));
        }

        private SimTestWorld StashWith(string itemKey, int count)
        {
            var sim = new SimTestWorld(ticks: 1);
            try
            {
                sim.Give(sim.Stash, itemKey, count);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>A world whose stash slot 0 holds an iron_sword enhanced to <paramref name="level"/> (safe levels) and nothing else.</summary>
        private SimTestWorld EnhancedSword(int level)
        {
            var sim = StashWith("iron_sword", 1);
            try
            {
                sim.Give(sim.Stash, "weapon_scroll", level);
                for (int i = 0; i < level; i++)
                {
                    sim.Enhance(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(sim.Stash), 1);
                }

                Assert.That(sim.EntityManager.GetComponentData<Enhancement>(StashSlot(sim, 0).Instance).Level, Is.EqualTo(level));
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>Queues a buyback request without ticking, so several can land in one tick.</summary>
        private void RequestBuyback(SimTestWorld sim, ulong saleId)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new BuybackItemRequest { SaleId = saleId });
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
