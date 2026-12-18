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
    /// <summary>A confirmed shop list is one deal: all its lines or none (decision 17).</summary>
    public sealed class ShopDealTests
    {
        private const string Shop = "general_store";

        [Test]
        public void BuyDeal_AllLinesFit_GoldTakenOnce_AllAdded()
        {
            using var sim = StartWithGold(1000);

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1), ("rage_potion", 3), ("leather_cap", 1));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(1000 - 300 - 150 - 250));
            Assert.That(CountOf(sim, sim.Stash, "rusty_sword"), Is.EqualTo(1));
            Assert.That(CountOf(sim, sim.Stash, "rage_potion"), Is.EqualTo(3));
            Assert.That(CountOf(sim, sim.Stash, "leather_cap"), Is.EqualTo(1));
        }

        [Test]
        public void BuyDeal_TotalAboveGold_NothingBought_GoldKept()
        {
            using var sim = StartWithGold(549);
            var before = new Holdings(sim);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1), ("leather_cap", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "Not enough gold.", before);
        }

        [Test]
        public void BuyDeal_RoomForSomeLinesOnly_NothingBought_InventoryUnchanged()
        {
            using var sim = StartWithGold(10000);
            var hero = sim.Hire("a", "warrior");
            int slots = sim.EntityManager.GetBuffer<InventorySlot>(hero).Length;
            sim.Give(hero, "rage_potion", 5);
            sim.Give(hero, "leather_cap", slots - 2);
            var before = new Holdings(sim, hero);

            // The potions top up the stack and one sword takes the last slot before the second finds no room.
            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(hero), ("rage_potion", 10), ("rusty_sword", 2));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "Not enough room.", before);
        }

        [Test]
        public void BuyDeal_OneLineNotSold_NothingBought()
        {
            using var sim = StartWithGold(10000);
            var before = new Holdings(sim);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 1), ("great_axe", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "The shop doesn't sell this item.", before);
        }

        [Test]
        public void BuyDeal_OneLineCountZero_NothingBought()
        {
            using var sim = StartWithGold(10000);
            var before = new Holdings(sim);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 1), ("rusty_sword", 0));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "Invalid item count.", before);
        }

        [Test]
        public void BuyDeal_IntoCharacterOutOfHub_NothingBought()
        {
            using var sim = StartWithGold(10000);
            var hero = sim.Hire("a", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), "arena");
            var before = new Holdings(sim, hero);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(hero), ("rage_potion", 1), ("rusty_sword", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "Items can only be bought into an inventory in the hub.", before);
        }

        [Test]
        public void BuyDeal_IntoFallenCharacter_NothingBought()
        {
            using var sim = StartWithGold(10000);
            var dead = sim.CreateDeadMember();
            var before = new Holdings(sim, dead);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(dead), ("rage_potion", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "Items can only be bought into an inventory in the hub.", before);
        }

        /// <summary>The window merges a good's clicks into one line; a deal from elsewhere may name it twice.</summary>
        [Test]
        public void BuyDeal_OneGoodInTwoLines_BothAdded()
        {
            using var sim = StartWithGold(10000);

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 15), ("rage_potion", 10));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountOf(sim, sim.Stash, "rage_potion"), Is.EqualTo(25));
            Assert.That(sim.Gold, Is.EqualTo(10000 - 25 * 50));
        }

        [Test]
        public void BuyDeal_Empty_RefusedListEmpty()
        {
            using var sim = StartWithGold(10000);
            var before = new Holdings(sim);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "The list is empty.", before);
        }

        [Test]
        public void BuyDeal_LineAboveStackSize_FillsSlotsAsOneBuy()
        {
            using var sim = StartWithGold(10000);

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 30));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            var stash = Slots(sim, sim.Stash);
            Assert.That(stash.Select(slot => slot.Count), Is.EqualTo(new[] { 20, 10 }));
            Assert.That(sim.Gold, Is.EqualTo(10000 - 30 * 50));
        }

        /// <summary>A list that is the start of another goes first, whichever was written first.</summary>
        [Test]
        public void BuyDeals_TwoInOneTick_ContentOrder_SecondPaysOnlyIfGoldLeft()
        {
            using var sim = StartWithGold(400);

            ulong longer = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1), ("rage_potion", 1));
            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1));
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(sim.Gold, Is.EqualTo(100));
            Assert.That(CountOf(sim, sim.Stash, "rusty_sword"), Is.EqualTo(1));
            Assert.That(CountOf(sim, sim.Stash, "rage_potion"), Is.EqualTo(0));
            Assert.That(sim.Answers.Buy.DealId, Is.EqualTo(longer), "the answer is the last deal's");
            Assert.That(sim.Answers.Buy.IsDone, Is.False);
        }

        /// <summary>Buy deals go first by the target owner's PersistentId (the stash has none, so it comes first), whichever was written first.</summary>
        [Test]
        public void BuyDeals_TwoTargetsInOneTick_OwnerIdOrder_LaterRefused()
        {
            using var sim = StartWithGold(600);
            var first = sim.Hire("a", "warrior");
            var second = sim.Hire("b", "warrior");
            Assert.That(sim.EntityManager.GetComponentData<PersistentId>(first).Value, Is.LessThan(sim.EntityManager.GetComponentData<PersistentId>(second).Value), "setup: hired in id order");

            ulong refused = sim.BuyDeal(Shop, sim.InventoryOf(second), ("rusty_sword", 1));
            sim.BuyDeal(Shop, sim.InventoryOf(first), ("rusty_sword", 1));
            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1));
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(CountOf(sim, sim.Stash, "rusty_sword"), Is.EqualTo(1), "the stash first");
            Assert.That(CountOf(sim, first, "rusty_sword"), Is.EqualTo(1), "then the lower id");
            Assert.That(CountOf(sim, second, "rusty_sword"), Is.EqualTo(0));
            Assert.That((sim.Answers.Buy.DealId, sim.Answers.Buy.IsDone), Is.EqualTo((refused, false)), "the refused deal is the last");
            Assert.That(sim.Gold, Is.EqualTo(0));
        }

        [Test]
        public void BuyDeals_SameContent_EntityCreationOrderSwapped_SameResult()
        {
            using var first = StartWithGold(300);
            using var second = StartWithGold(300);

            first.BuyDeal(Shop, first.InventoryOf(first.Stash), ("rusty_sword", 1));
            first.BuyDeal(Shop, first.InventoryOf(first.Stash), ("leather_cap", 1));
            second.BuyDeal(Shop, second.InventoryOf(second.Stash), ("leather_cap", 1));
            second.BuyDeal(Shop, second.InventoryOf(second.Stash), ("rusty_sword", 1));
            first.Tick();
            second.Tick();

            Assert.That(Rejections(first), Is.EqualTo(1));
            Assert.That(Rejections(second), Is.EqualTo(1));
            Assert.That(second.Gold, Is.EqualTo(first.Gold));
            Assert.That(Slots(second, second.Stash), Is.EqualTo(Slots(first, first.Stash)));
            Assert.That((second.Answers.Buy.IsDone, second.Answers.Buy.Reason), Is.EqualTo((first.Answers.Buy.IsDone, first.Answers.Buy.Reason)));
        }

        /// <summary>The window's total sums the per-line prices (decision 16); the deal takes exactly that.</summary>
        [Test]
        public void BuyDeal_TotalEqualsWindowsSumOfLinePrices()
        {
            using var sim = StartWithGold(100000);
            var lines = new[] { ("iron_sword", 2), ("rage_potion", 7), ("weapon_scroll", 3) };
            var content = sim.GetSingleton<ContentDatabase>().Blob;
            var economy = sim.GetSingleton<EconomyRules>();
            long total = lines.Sum(line => economy.CalculateBuyPrice(content.Value.Items[content.Value.FindItem(new ContentId(line.Item1))].Price, line.Item2));

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), lines);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(100000 - total));
        }

        [Test]
        public void BuyDeal_Done_WritesAnswer()
        {
            using var sim = StartWithGold(1000);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 2));
            sim.Tick();

            Assert.That(sim.Answers.Buy.DealId, Is.EqualTo(deal));
            Assert.That(sim.Answers.Buy.IsDone, Is.True);
            Assert.That(sim.Answers.Buy.Reason.IsEmpty, Is.True);
        }

        [Test]
        public void SellDeal_AllLines_GoldIsSumOfLinePrices_OneBuybackEntryPerLineInListOrder()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "leather_cap", 1);

            sim.SellDeal((2, "leather_cap", 1), (0, "rat_tail", 7), (1, "iron_sword", 1));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(62 + 7 + 375));
            Assert.That(sim.BuybackList.Select(entry => (entry.ItemId, entry.Count, entry.Price)), Is.EqualTo(new[]
            {
                (new ContentId("leather_cap"), 1, 62L),
                (new ContentId("rat_tail"), 7, 7L),
                (new ContentId("iron_sword"), 1, 375L),
            }));
            Assert.That(Slots(sim, sim.Stash).Select(slot => (slot.ItemId, slot.Count)), Is.EqualTo(new[] { (new ContentId("rat_tail"), 3) }));
        }

        /// <summary>Review Focus 1: the item gone from under a listed line between the click and the tick.</summary>
        [Test]
        public void SellDeal_OneLineSlotChanged_NothingSold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);

            ulong deal = sim.SellDeal((0, "rat_tail", 3), (1, "iron_sword", 1));
            sim.Put(sim.InventoryOf(sim.Stash), 1, "leather_cap", 1);
            var before = new Holdings(sim);
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "Only the expected item in an unlocked stash slot can be sold.", before);
        }

        [Test]
        public void SellDeal_OneLineInstanceChanged_NothingSold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);

            ulong deal = sim.SellDeal((0, "rat_tail", 3), (1, "iron_sword", 1));
            sim.Put(sim.InventoryOf(sim.Stash), 1, "iron_sword", 1, instance: sim.EntityManager.CreateEntity());
            var before = new Holdings(sim);
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "Only the expected item in an unlocked stash slot can be sold.", before);
        }

        [Test]
        public void SellDeal_OneLineLocked_NothingSold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Put(sim.InventoryOf(sim.Stash), 1, "iron_sword", 1, isLocked: true);
            var before = new Holdings(sim);

            ulong deal = sim.SellDeal((0, "rat_tail", 3), (1, "iron_sword", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "Only the expected item in an unlocked stash slot can be sold.", before);
        }

        [Test]
        public void SellDeal_OneLineUnsellable_NothingSold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "copper_ring", 1);
            var before = new Holdings(sim);

            ulong deal = sim.SellDeal((0, "rat_tail", 3), (1, "copper_ring", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "This item can't be sold.", before);
        }

        [Test]
        public void SellDeal_OneLineCountAboveStack_NothingSold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);
            var before = new Holdings(sim);

            ulong deal = sim.SellDeal((1, "iron_sword", 1), (0, "rat_tail", 11));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "Invalid item count.", before);
        }

        /// <summary>A line always says how many: count 0 no longer means the whole stack.</summary>
        [Test]
        public void SellDeal_OneLineCountZero_NothingSold()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);
            var before = new Holdings(sim);

            ulong deal = sim.SellDeal((1, "iron_sword", 1), (0, "rat_tail", 0));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "Invalid item count.", before);
        }

        [Test]
        public void SellDeal_SlotListedTwice_Refused()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            var before = new Holdings(sim);

            ulong deal = sim.SellDeal((0, "rat_tail", 3), (0, "rat_tail", 2));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "A stash slot is listed twice.", before);
        }

        [Test]
        public void SellDeal_Empty_RefusedListEmpty()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            var before = new Holdings(sim);

            ulong deal = sim.SellDeal();
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "The list is empty.", before);
        }

        [Test]
        public void SellDeal_PartOfStack_KeepsRest_WholeEnhancedItem_InstanceInBuyback()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "weapon_scroll", 1);
            sim.Enhance(sim.InventoryOf(sim.Stash), 0, sim.InventoryOf(sim.Stash), 1);
            var instance = Slots(sim, sim.Stash)[0].Instance;
            Assert.That(instance, Is.Not.EqualTo(Entity.Null), "setup: the sword is enhanced");
            sim.Give(sim.Stash, "rat_tail", 10);
            int tails = SlotOf(sim, "rat_tail");

            sim.SellDeal((0, "iron_sword", 1), (tails, "rat_tail", 4));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.BuybackList.Select(entry => entry.Instance), Is.EqualTo(new[] { instance, Entity.Null }));
            Assert.That(sim.EntityManager.Exists(instance), Is.True);
            Assert.That(CountOf(sim, sim.Stash, "rat_tail"), Is.EqualTo(6));
            Assert.That(CountOf(sim, sim.Stash, "iron_sword"), Is.EqualTo(0));
        }

        [Test]
        public void SellDeal_Refused_AnswerHasReason()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);

            var before = new Holdings(sim);

            ulong deal = sim.SellDeal((0, "rage_potion", 1));
            sim.Tick();

            AssertRefused(sim, sim.Answers.Sell, deal, "Only the expected item in an unlocked stash slot can be sold.", before);
        }

        /// <summary>Review Focus 2: the deal whose list is the start of the other's goes first and sells the whole stack.</summary>
        [Test]
        public void SellDeals_TwoInOneTick_SameSlot_SecondRefused()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 7);
            sim.Give(sim.Stash, "leather_cap", 1);

            ulong longer = sim.SellDeal((0, "rat_tail", 7), (1, "leather_cap", 1));
            sim.SellDeal((0, "rat_tail", 7));
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be sold."));
            Assert.That((sim.Answers.Sell.DealId, sim.Answers.Sell.IsDone), Is.EqualTo((longer, false)), "the answer is the refused, later deal's");
            Assert.That(sim.Gold, Is.EqualTo(7));
            Assert.That(sim.BuybackList.Length, Is.EqualTo(1));
            Assert.That(CountOf(sim, sim.Stash, "leather_cap"), Is.EqualTo(1));
        }

        [Test]
        public void SellDeals_TwoInOneTick_SameSlot_PartialSalesBothApply()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 7);

            sim.SellDeal((0, "rat_tail", 3));
            sim.SellDeal((0, "rat_tail", 2));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountOf(sim, sim.Stash, "rat_tail"), Is.EqualTo(2));
            Assert.That(sim.BuybackList.Select(entry => entry.Count), Is.EqualTo(new[] { 2, 3 }), "content order: the smaller count first");
            Assert.That(sim.Gold, Is.EqualTo(5));
        }

        [Test]
        public void SellDeal_MoreLinesThanBuybackCapacity_KeepsTheNewestLines()
        {
            using var sim = StartWithGold(0);
            SetCapacity(sim, 2);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "leather_cap", 1);

            sim.SellDeal((0, "rat_tail", 10), (1, "iron_sword", 1), (2, "leather_cap", 1));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(10 + 375 + 62));
            Assert.That(sim.BuybackList.Select(entry => entry.ItemId), Is.EqualTo(new[] { new ContentId("iron_sword"), new ContentId("leather_cap") }));
        }

        /// <summary>M4e decision 29: a deal of the window's 100 lines is bought whole, the gold taken once.</summary>
        [Test]
        public void BuyDeal_HundredLinesIntoStash_AllBought_GoldTakenOnce()
        {
            using var sim = StartWithGold(40000);
            var lines = Enumerable.Repeat(("rusty_sword", 1), 100).ToArray();

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), lines);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Answers.Buy.IsDone, Is.True);
            Assert.That(sim.Gold, Is.EqualTo(40000 - 100 * 300));
            Assert.That(CountOf(sim, sim.Stash, "rusty_sword"), Is.EqualTo(100));
        }

        /// <summary>M4e Review Focus 4: 100 lines into a bag short of room are refused whole.</summary>
        [Test]
        public void BuyDeal_HundredLinesIntoBag_NotEnoughRoom_NothingChanges()
        {
            using var sim = StartWithGold(40000);
            var hero = sim.Hire("a", "warrior");
            Assert.That(sim.EntityManager.GetBuffer<InventorySlot>(hero).Length, Is.LessThan(100), "precondition: a bag smaller than the deal");
            sim.Give(hero, "rage_potion", 1);
            var before = new Holdings(sim, hero);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(hero), Enumerable.Repeat(("rusty_sword", 1), 100).ToArray());
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buy, deal, "Not enough room.", before);
        }

        /// <summary>M4e decision 29 and Review Focus 4: a sale of 100 lines is sold whole; buyback keeps only the newest BuybackCapacity lines.</summary>
        [Test]
        public void SellDeal_HundredLines_AllSold_BuybackKeepsTheNewestCapacity()
        {
            using var sim = StartWithGold(0);
            int capacity = sim.GetSingleton<EconomyRules>().BuybackCapacity;
            var stash = sim.InventoryOf(sim.Stash);
            var lines = new (int Slot, string Item, int Count)[100];
            for (int i = 0; i < lines.Length; i++)
            {
                sim.Put(stash, i, "rat_tail", i + 1);
                lines[i] = (i, "rat_tail", i + 1);
            }

            sim.SellDeal(lines);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Answers.Sell.IsDone, Is.True);
            Assert.That(sim.Gold, Is.EqualTo(Enumerable.Range(1, 100).Sum()), "a rat tail sells for 1");
            Assert.That(CountOf(sim, sim.Stash, "rat_tail"), Is.EqualTo(0));
            Assert.That(sim.BuybackList.Select(entry => entry.Count), Is.EqualTo(Enumerable.Range(101 - capacity, capacity)), "the newest lines, in the list's order");
        }

        [Test]
        public void BuybackDeal_AllSales_GoldTakenOnce_AllInStash_EntriesGone()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Give(sim.Stash, "rat_tail", 8);
            sim.Sell(0, "iron_sword");
            sim.Sell(SlotOf(sim, "rat_tail"), "rat_tail");
            Assert.That(sim.Gold, Is.EqualTo(383), "setup");

            sim.BuybackDeal(0, 1);
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(sim.Gold, Is.EqualTo(0));
            Assert.That(sim.BuybackList, Is.Empty);
            Assert.That(CountOf(sim, sim.Stash, "iron_sword"), Is.EqualTo(1));
            Assert.That(CountOf(sim, sim.Stash, "rat_tail"), Is.EqualTo(8));
        }

        [Test]
        public void BuybackDeal_TotalAboveGold_NothingBack()
        {
            using var sim = TwoSales();
            sim.Gold = 382;
            var before = new Holdings(sim);

            ulong deal = sim.BuybackDeal(0, 1);
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buyback, deal, "Not enough gold.", before);
        }

        [Test]
        public void BuybackDeal_OneSaleGone_NothingBack()
        {
            using var sim = TwoSales();
            ulong deal = sim.BuybackDeal(0, 1);
            sim.EntityManager.GetBuffer<BuybackEntry>(BuybackListEntity(sim)).RemoveAt(0);
            var before = new Holdings(sim);

            sim.Tick();

            AssertRefused(sim, sim.Answers.Buyback, deal, "This sale is no longer in the buyback list.", before);
        }

        [Test]
        public void BuybackDeal_SaleListedTwice_Refused()
        {
            using var sim = TwoSales();
            var before = new Holdings(sim);

            ulong deal = sim.BuybackDeal(1, 0, 1);
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buyback, deal, "A sale is listed twice.", before);
        }

        [Test]
        public void BuybackDeal_Empty_RefusedListEmpty()
        {
            using var sim = TwoSales();
            var before = new Holdings(sim);

            ulong deal = sim.BuybackDeal();
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buyback, deal, "The list is empty.", before);
        }

        [Test]
        public void BuybackDeals_TwoInOneTick_SameSale_SecondRefused()
        {
            using var sim = TwoSales();

            sim.BuybackDeal(0);
            ulong second = sim.BuybackDeal(0);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("This sale is no longer in the buyback list."));
            Assert.That((sim.Answers.Buyback.DealId, sim.Answers.Buyback.IsDone), Is.EqualTo((second, false)), "same lines: the deal id decides");
            Assert.That(CountOf(sim, sim.Stash, "iron_sword"), Is.EqualTo(1));
            Assert.That(sim.BuybackList.Single().ItemId, Is.EqualTo(new ContentId("rat_tail")));
            Assert.That(sim.Gold, Is.EqualTo(8));
        }

        /// <summary>The second line's item is missing from content, so the first isn't placed either.</summary>
        [Test]
        public void BuybackDeal_OneItemRemovedFromContent_NothingBack_StashUnchanged()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 10);
            sim.Give(sim.Stash, "iron_sword", 1);
            sim.Sell(1, "iron_sword");
            sim.Sell(0, "rat_tail", 4);
            var buyback = sim.EntityManager.GetBuffer<BuybackEntry>(BuybackListEntity(sim));
            var later = buyback[1];
            later.ItemId = new ContentId("removed_item");
            buyback[1] = later;
            var before = new Holdings(sim);

            ulong deal = sim.BuybackDeal(0, 1);
            sim.Tick();

            AssertRefused(sim, sim.Answers.Buyback, deal, "This item can't be bought back.", before);
        }

        /// <summary>The second line doesn't fit, so the first isn't bought either.</summary>
        [Test]
        public void BuyDeal_IntoFullStash_NothingBought()
        {
            using var sim = FullStash();
            var before = new Belongings(sim);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 1), ("rusty_sword", 1));
            sim.Tick();

            before.AssertRefused("Not enough room.");
            Assert.That((sim.Answers.Buy.DealId, sim.Answers.Buy.IsDone), Is.EqualTo((deal, false)));
        }

        [Test]
        public void BuyDeal_IntoFullStash_TopsUpStack()
        {
            using var sim = FullStash();

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 3));
            sim.Tick();

            Assert.That(Rejections(sim), Is.Zero);
            Assert.That(CountOf(sim, sim.Stash, "rage_potion"), Is.EqualTo(8));
        }

        /// <summary>Two sales, room for one: the first was already placed, so the restore gives the stash back as it was.</summary>
        [Test]
        public void BuybackDeal_IntoFullStash_NothingBack()
        {
            using var sim = FullStash();
            sim.Put(sim.InventoryOf(sim.Stash), 2, "iron_sword", 1);
            sim.Sell(2, "iron_sword");
            sim.Sell(1, "leather_cap");
            var before = new Belongings(sim);

            ulong deal = sim.BuybackDeal(0, 1);
            sim.Tick();

            before.AssertRefused("Not enough room.");
            Assert.That((sim.Answers.Buyback.DealId, sim.Answers.Buyback.IsDone), Is.EqualTo((deal, false)));
        }

        [Test]
        public void BuybackDeals_TwoInOneTick_SecondFindsStashFull()
        {
            using var sim = FullStash();
            sim.Put(sim.InventoryOf(sim.Stash), 2, "iron_sword", 1);
            sim.Sell(2, "iron_sword");
            sim.Sell(1, "leather_cap");

            sim.BuybackDeal(0);
            sim.BuybackDeal(1);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough room."));
            Assert.That(sim.BuybackList, Has.Length.EqualTo(1));
            Assert.That(Slots(sim, sim.Stash).Count(slot => !slot.IsEmpty), Is.EqualTo(2));
        }

        /// <summary>The answer is kept state: a frame that runs several ticks still finds it.</summary>
        [Test]
        public void DealAnswer_SurvivesSeveralTicksInOneFrame()
        {
            using var sim = StartWithGold(1000);

            ulong deal = sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rage_potion", 1));
            sim.Tick(4);

            Assert.That(sim.Answers.Buy.DealId, Is.EqualTo(deal));
            Assert.That(sim.Answers.Buy.IsDone, Is.True);
        }

        [Test]
        public void SellDealThenBuyDeal_InOneTick_SaleFundsPurchase()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "iron_sword", 1);

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1));
            sim.SellDeal((0, "iron_sword", 1));
            sim.Tick();

            Assert.That(Rejections(sim), Is.EqualTo(0));
            Assert.That(CountOf(sim, sim.Stash, "rusty_sword"), Is.EqualTo(1));
            Assert.That(sim.Gold, Is.EqualTo(75));
        }

        /// <summary>Performance review: a refused deal doesn't write the stash's slots, so their change version stays (the Sell tab doesn't read and order them again).</summary>
        [Test]
        public void SellDeal_Refused_StashChangeVersionKept()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 3);
            SettleStash(sim);

            sim.SellDeal((0, "iron_sword", 1));
            uint version = StashVersion(sim);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Only the expected item in an unlocked stash slot can be sold."));
            Assert.That(StashVersion(sim), Is.EqualTo(version));
        }

        [Test]
        public void BuyDeal_Refused_StashChangeVersionKept()
        {
            using var sim = StartWithGold(0);
            sim.Give(sim.Stash, "rat_tail", 3);
            SettleStash(sim);

            sim.BuyDeal(Shop, sim.InventoryOf(sim.Stash), ("rusty_sword", 1));
            uint version = StashVersion(sim);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(StashVersion(sim), Is.EqualTo(version));
        }

        [Test]
        public void BuybackDeal_Refused_StashChangeVersionKept()
        {
            using var sim = TwoSales();
            sim.Give(sim.Stash, "rat_tail", 3);
            sim.Gold = 0;
            SettleStash(sim);

            sim.BuybackDeal(0);
            uint version = StashVersion(sim);
            sim.Tick();

            Assert.That(RejectionReason(sim), Is.EqualTo("Not enough gold."));
            Assert.That(StashVersion(sim), Is.EqualTo(version));
        }

        /// <summary>Ticks until a tick without deals keeps the stash's slots' change version.</summary>
        private void SettleStash(SimTestWorld sim)
        {
            sim.Tick();
            uint version = StashVersion(sim);
            sim.Tick();
            Assert.That(StashVersion(sim), Is.EqualTo(version), "precondition: a tick without deals doesn't write the stash");
        }

        /// <summary>The stash's slots' change version; read after the deal is queued (the test world's own reads write).</summary>
        private uint StashVersion(SimTestWorld sim)
        {
            var slots = sim.EntityManager.GetBufferTypeHandle<InventorySlot>(true);
            return sim.EntityManager.GetChunk(sim.Stash).GetChangeVersion(ref slots);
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

        /// <summary>1000 gold and a stash of capacity 2 holding 5 rage potions and a cap.</summary>
        private SimTestWorld FullStash()
        {
            var sim = new SimTestWorld(ticks: 1, stashCapacity: 2);
            try
            {
                sim.Gold = 1000;
                sim.Put(sim.InventoryOf(sim.Stash), 0, "rage_potion", 5);
                sim.Put(sim.InventoryOf(sim.Stash), 1, "leather_cap", 1);
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        /// <summary>An iron_sword (375) and 8 rat tails (8) sold, in that order, with the gold they paid.</summary>
        private SimTestWorld TwoSales()
        {
            var sim = StartWithGold(0);
            try
            {
                sim.Give(sim.Stash, "iron_sword", 1);
                sim.Give(sim.Stash, "rat_tail", 8);
                sim.Sell(0, "iron_sword");
                sim.Sell(SlotOf(sim, "rat_tail"), "rat_tail");
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private void AssertRefused(SimTestWorld sim, ShopDealAnswer answer, ulong deal, string reason, Holdings before)
        {
            Assert.That(RejectionReason(sim), Is.EqualTo(reason));
            Assert.That(answer.DealId, Is.EqualTo(deal), "the answer names the deal");
            Assert.That(answer.IsDone, Is.False);
            Assert.That(answer.Reason.ToString(), Is.EqualTo(reason));
            before.AssertUnchanged(sim);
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

        private InventorySlot[] Slots(SimTestWorld sim, Entity owner)
        {
            return sim.EntityManager.GetBuffer<InventorySlot>(owner).AsNativeArray().ToArray();
        }

        private int CountOf(SimTestWorld sim, Entity owner, string itemKey)
        {
            return Slots(sim, owner).Where(slot => slot.ItemId == new ContentId(itemKey)).Sum(slot => slot.Count);
        }

        private int SlotOf(SimTestWorld sim, string itemKey)
        {
            return System.Array.FindIndex(Slots(sim, sim.Stash), slot => slot.ItemId == new ContentId(itemKey));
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

        /// <summary>What a refused deal must leave as it was: the gold, the stash, the buyback list and a target's bag, slot by slot.</summary>
        private sealed class Holdings
        {
            private readonly long _gold;
            private readonly InventorySlot[] _stash;
            private readonly BuybackEntry[] _buyback;
            private readonly Entity _owner;
            private readonly InventorySlot[] _bag;

            public Holdings(SimTestWorld sim, Entity owner = default)
            {
                _gold = sim.Gold;
                _stash = Read(sim, sim.Stash);
                _buyback = sim.BuybackList;
                _owner = owner;
                _bag = owner == Entity.Null ? System.Array.Empty<InventorySlot>() : Read(sim, owner);
            }

            public void AssertUnchanged(SimTestWorld sim)
            {
                Assert.That(sim.Gold, Is.EqualTo(_gold), "gold");
                Assert.That(Read(sim, sim.Stash), Is.EqualTo(_stash), "the stash, slot by slot");
                Assert.That(sim.BuybackList, Is.EqualTo(_buyback), "the buyback list");
                if (_owner != Entity.Null)
                {
                    Assert.That(Read(sim, _owner), Is.EqualTo(_bag), "the target's bag, slot by slot");
                }
            }

            private InventorySlot[] Read(SimTestWorld sim, Entity owner)
            {
                return sim.EntityManager.GetBuffer<InventorySlot>(owner).AsNativeArray().ToArray();
            }
        }
    }
}
