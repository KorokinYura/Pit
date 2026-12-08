using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Economy
{
    public sealed class ShopTests
    {
        [Test]
        public void Buy_IntoStash_TakesGold()
        {
            using var sim = StartWithGold(250);

            sim.Buy("general_store", "rage_potion", 2, sim.InventoryOf(sim.Stash));

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(150));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rage_potion", 2);
        }

        [Test]
        public void Buy_IntoPoolCharacter()
        {
            using var sim = StartWithGold(300);
            var hero = sim.Hire("a", "warrior");

            sim.Buy("general_store", "rusty_sword", 1, sim.InventoryOf(hero));

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword", 1);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).Instance, Is.EqualTo(Entity.Null));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Buy_SeveralNonStackables_FillSlots()
        {
            using var sim = StartWithGold(600);
            var hero = sim.Hire("a", "warrior");

            sim.Buy("general_store", "rusty_sword", 2, sim.InventoryOf(hero));

            AssertSlot(sim, sim.InventoryOf(hero), 0, "rusty_sword", 1);
            AssertSlot(sim, sim.InventoryOf(hero), 1, "rusty_sword", 1);
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Buy_NotEnoughGold_Rejected()
        {
            using var sim = StartWithGold(299);

            sim.Buy("general_store", "rusty_sword", 1, sim.InventoryOf(sim.Stash));

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(299));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Buy_IntoFullInventory_RejectedGoldKept()
        {
            using var sim = StartWithGold(1000);
            var hero = sim.Hire("a", "warrior");
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(hero).Length;
            sim.Give(hero, "leather_cap", slots);

            sim.Buy("general_store", "rusty_sword", 1, sim.InventoryOf(hero));

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough room."));
            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Buy_NotRoomForAll_RejectedNothingAdded()
        {
            using var sim = StartWithGold(1000);
            var hero = sim.Hire("a", "warrior");
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(hero).Length;
            sim.Give(hero, "leather_cap", slots - 1);

            sim.Buy("general_store", "rusty_sword", 2, sim.InventoryOf(hero));

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough room."));
            Assert.That(Get(sim, sim.InventoryOf(hero), slots - 1).IsEmpty, Is.True);
            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Buy_TwoInOneTick_GoldForOne_SmallerCountFirst()
        {
            using var sim = StartWithGold(300);

            RequestBuy(sim, "rusty_sword", 2);
            RequestBuy(sim, "rusty_sword", 1);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rusty_sword", 1);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void SellThenBuy_InOneTick_SaleFundsPurchase()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "iron_sword", 1);

            RequestBuy(sim, "rusty_sword", 1);
            sim.Sell(0, "iron_sword");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rusty_sword", 1);
            Assert.That(sim.Gold, Is.EqualTo(75));
        }

        [Test]
        public void Buy_NotSoldHere_Rejected()
        {
            using var sim = StartWithGold(10000);

            sim.Buy("general_store", "great_axe", 1, sim.InventoryOf(sim.Stash));
            Assert.That(Rejections(sim), Is.EqualTo(1), "great_axe");
            sim.Buy("general_store", "copper_ring", 1, sim.InventoryOf(sim.Stash));
            Assert.That(Rejections(sim), Is.EqualTo(1), "copper_ring");
            sim.Buy("no_such_shop", "rusty_sword", 1, sim.InventoryOf(sim.Stash));
            Assert.That(Rejections(sim), Is.EqualTo(1), "unknown shop");

            Assert.That(sim.Gold, Is.EqualTo(10000));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Buy_InvalidCount_Rejected()
        {
            using var sim = StartWithGold(1000);

            sim.Buy("general_store", "rage_potion", 0, sim.InventoryOf(sim.Stash));

            Assert.That(RejectionReason(sim), Is.EqualTo("Invalid item count."));
            Assert.That(sim.Gold, Is.EqualTo(1000));
        }

        [Test]
        public void Buy_IntoEquipmentOrLocation_Rejected()
        {
            using var sim = StartWithGold(1000);
            var hero = sim.Hire("a", "warrior");

            sim.Buy("general_store", "rusty_sword", 1, sim.EquipmentOf(hero));
            Assert.That(Rejections(sim), Is.EqualTo(1), "equipment");

            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.Buy("general_store", "rusty_sword", 1, sim.InventoryOf(hero));
            Assert.That(Rejections(sim), Is.EqualTo(1), "location");

            Assert.That(sim.Gold, Is.EqualTo(1000));
            Assert.That(Get(sim, sim.EquipmentOf(hero), 0).IsEmpty, Is.True);
            Assert.That(Get(sim, sim.InventoryOf(hero), 0).IsEmpty, Is.True);
        }

        /// <summary>A dead member is in its group's location, not in the hub: nothing is bought into its inventory.</summary>
        [Test]
        public void Buy_IntoDeadMember_Refused()
        {
            using var sim = StartWithGold(1000);
            var dead = sim.CreateDeadMember();

            sim.Buy("general_store", "rusty_sword", 1, sim.InventoryOf(dead));

            Assert.That(RejectionReason(sim), Is.EqualTo("Items can only be bought into an inventory in the hub."));
            Assert.That(sim.Gold, Is.EqualTo(1000));
            Assert.That(Get(sim, sim.InventoryOf(dead), 0).IsEmpty, Is.True);
        }

        [Test]
        public void Sell_StackGivesGold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Sell(0, "rat_tail");

            Assert.That(sim.Gold, Is.EqualTo(10));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Sell_Partial()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Sell(0, "rat_tail", 4);

            Assert.That(sim.Gold, Is.EqualTo(4));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 6);
        }

        [Test]
        public void Sell_TooMany_Rejected()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Sell(0, "rat_tail", 11);

            Assert.That(RejectionReason(sim), Is.EqualTo("Invalid item count."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Sell_NegativeCount_Rejected()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Sell(0, "rat_tail", -1);

            Assert.That(RejectionReason(sim), Is.EqualTo("Invalid item count."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);
        }

        [Test]
        public void Sell_StashSlots_KeepIndices()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 1);
            sim.Give(sim.Stash, "rage_potion", 1);
            sim.Give(sim.Stash, "leather_cap", 1);

            sim.Sell(1, "rage_potion");
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 2, "leather_cap", 1);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(3));

            sim.Sell(2, "leather_cap");
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 1);
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(1), "trailing empty slots trimmed");
        }

        [Test]
        public void Sell_RankedItem_QuarterOfPrice()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.Sell(0, "iron_sword");

            Assert.That(sim.Gold, Is.EqualTo(375));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Sell_SlotNoLongerHoldsItem_Rejected()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Sell(0, "rage_potion");

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be sold."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Sell_SeveralInOneTick_SlotThenCountOrder()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "leather_cap", 1);

            RequestSell(sim, 2, "leather_cap", 0);
            RequestSell(sim, 0, "rat_tail", 4);
            RequestSell(sim, 0, "rat_tail", 0);
            RequestSell(sim, 1, "iron_sword", 0);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(1), "the partial sale after the whole stack");
            Assert.That(sim.Gold, Is.EqualTo(10 + 375 + 62));
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(sim.Stash).Length, Is.EqualTo(0));
        }

        [Test]
        public void Sell_NotSellable_Rejected()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "copper_ring", 1);

            sim.Sell(0, "copper_ring");

            Assert.That(RejectionReason(sim), Is.EqualTo("This item can't be sold."));
            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "copper_ring", 1);
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Sell_LockedOrEmpty_Rejected()
        {
            using var sim = StartWithGold(0);
            sim.Put(sim.InventoryOf(sim.Stash), 0, "rat_tail", 10, isLocked: true);

            sim.Sell(0, "rat_tail");
            Assert.That(Rejections(sim), Is.EqualTo(1), "locked");
            sim.Sell(1, "rat_tail");
            Assert.That(Rejections(sim), Is.EqualTo(1), "empty");

            AssertSlot(sim, sim.InventoryOf(sim.Stash), 0, "rat_tail", 10);
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void Sell_WhileGroupInLocation_Allowed()
        {
            using var sim = StartWithGold(0);
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            sim.Give(sim.Stash, "rat_tail", 10);

            sim.Sell(0, "rat_tail");

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(10));
        }

        [Test]
        public void Build_PricesAndShop()
        {
            using var blob = new ContentBlobBuilder().Build(new TestContent().Create());
            ref var sword = ref blob.Value.Items[blob.Value.FindItem(new ContentId("iron_sword"))];
            Assert.That(sword.Price, Is.EqualTo(1500));
            Assert.That(sword.IsSellable, Is.True);
            Assert.That(blob.Value.Items[blob.Value.FindItem(new ContentId("copper_ring"))].IsSellable, Is.False);
            ref var shop = ref blob.Value.Shops[blob.Value.FindShop(new ContentId("general_store"))];
            Assert.That(shop.Sells(new ContentId("rage_potion")), Is.True);
            Assert.That(shop.Sells(new ContentId("great_axe")), Is.False);
        }

        [Test]
        public void Build_ShopWithUnknownItem_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Shops.Add(new ShopDefinition { Key = "bad_store", Items = new List<string> { "no_such_item" } });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<KeyNotFoundException>().With.Message.Contains("bad_store"));
        }

        [Test]
        public void Build_ShopListsItemTwice_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Shops.Add(new ShopDefinition { Key = "bad_store", Items = new List<string> { "rat_tail", "rat_tail" } });

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("bad_store"));
        }

        [Test]
        public void Build_ShopSellsFreeItem_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rage_potion").Price = 0;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rage_potion"));
        }

        [Test]
        public void Build_NegativePrice_Throws()
        {
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rat_tail").Price = -1;

            Assert.That(() => new ContentBlobBuilder().Build(definitions), Throws.TypeOf<ArgumentOutOfRangeException>().With.Message.Contains("rat_tail"));
        }

        /// <summary>A world after its first tick (the stash and wallet exist) with this much gold.</summary>
        private SimTestWorld StartWithGold(long gold)
        {
            var sim = new SimTestWorld(ticks: 1);
            try
            {
                sim.Gold = gold;
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void RequestSell(SimTestWorld sim, int slot, string itemKey, int count)
        {
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), new SellItemRequest { Slot = slot, ItemId = new ContentId(itemKey), Count = count });
        }

        private void RequestBuy(SimTestWorld sim, string itemKey, int count)
        {
            var request = new BuyItemRequest { ShopId = new ContentId("general_store"), ItemId = new ContentId(itemKey), Count = count, Target = sim.InventoryOf(sim.Stash) };
            sim.EntityManager.AddComponentData(sim.EntityManager.CreateEntity(), request);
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
