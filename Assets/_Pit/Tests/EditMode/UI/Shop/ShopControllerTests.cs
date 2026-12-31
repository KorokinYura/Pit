using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Shop;
using Pit.UI.Stash;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Shop
{
    /// <summary>
    /// What the player does in the shipped shop window with lists (decisions 14 to 18), and what it sends for it. The
    /// simulation's shop is the test content's general_store: rank 0 rusty_sword, wooden_shield, leather_cap; rank 1
    /// iron_sword, iron_helmet; then rage_potion, the three scrolls and rare_spellbook. Its rules sell for 25 % and keep 10
    /// sales. The stage's lists hold <see cref="ListSlots"/> lines, the shown slots, so a full list stays fast to fill; the
    /// long-list tests (M4e) take the shipped <see cref="UiConfig.ShopListCapacity"/>.
    /// </summary>
    public sealed class ShopControllerTests
    {
        private const string SelectFirst = "Select a character in the village";
        private const string ListChanged = "A listed item changed; it left the list.";
        // The stage's ShopListCapacity: the shown slots, so these lists never scroll.
        private const int ListSlots = 28;
        // Unstackable goods, each a line, cycled to tell lines apart.
        private static readonly string[] Cycle = { "rusty_sword", "wooden_shield", "leather_cap", "iron_sword", "iron_helmet" };

        private readonly ContentId _shop = new ContentId("general_store");
        private InventoryStage _stage = null!;
        private EditModeInput? _input;
        private int _deliveredBuys;
        private int _deliveredSells;
        private int _deliveredBuybacks;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingShopSender Sent => _stage.Panel.Shops;

        private UiConfig Config => _stage.Panel.Ui.Config;

        private Tooltip Tooltip => _stage.Parts.Tooltip;

        [SetUp]
        public void SetUp()
        {
            _deliveredBuys = 0;
            _deliveredSells = 0;
            _deliveredBuybacks = 0;
            _stage = new InventoryStage(hasEnhancement: true);
            try
            {
                // The wallet, the buyback list and the deals' answers exist from the first tick.
                _stage.Tick();
                Sim.Gold = 100000;
                Config.ShopListCapacity = ListSlots;
            }
            catch
            {
                _stage.Dispose();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _input?.Dispose();
            _input = null;
            _stage.Dispose();
        }

        [Test]
        public void Buy_Grid_GoodsByRankThenOther_NoHeaders_RankInTooltip()
        {
            var shop = _stage.OpenShop();

            Assert.That(shop.Tab, Is.EqualTo(ShopTab.Buy));
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "wooden_shield", "leather_cap", "iron_sword", "iron_helmet", "rage_potion", "weapon_scroll", "stable_weapon_scroll", "armor_scroll", "rare_spellbook")));
            Assert.That(Goods(shop).Select(slot => slot.Slot.Count.enabled), Has.All.False, "no counts");
            Assert.That(shop.Empty.gameObject.activeSelf, Is.False);

            _stage.Hover(GoodOf(shop, "rusty_sword"));
            Assert.That(Tooltip.Name.text, Is.EqualTo("Rusty sword"));
            Assert.That(Lines(), Is.SupersetOf(new[] { "One-handed sword · Rank 0", "Price 300", "Right click: one to the list" }));
            Assert.That(Lines(), Has.None.StartsWith("Shift+right click"), "it doesn't stack");
            _stage.Hover(GoodOf(shop, "rage_potion"));
            Assert.That(Lines(), Is.SupersetOf(new[] { "Consumable", "Price 50", "Right click: one to the list", "Shift+right click: a whole stack (20)" }));
            Assert.That(Lines(), Has.None.Contains("Left click"));
        }

        [Test]
        public void Buy_RightClick_OneToList_ShiftRight_WholeStack_OneForUnstackable()
        {
            var shop = _stage.OpenShop();

            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 1) }));
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            ShiftRightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 20), (Item("rage_potion"), 1), (Item("rusty_sword"), 1) }), "the stack fills its line, then spills");
            Assert.That(ListSlotsShown(shop)[0].Slot.Count.text, Is.EqualTo("20"));
            Assert.That(shop.ListCount.text, Is.EqualTo($"3/{ListSlots}"));
            Assert.That(Ids(Goods(shop)), Has.Length.EqualTo(10), "the goods stay");
            Assert.That(Sent.Buys, Is.Empty);
        }

        /// <summary>[Yura, 2026-12-13]: the Buy list shows the goods as the slots they will take; the deal sends those lines.</summary>
        [Test]
        public void Buy_UnstackableTwice_TwoLines_BoughtIntoTwoSlots()
        {
            var shop = _stage.OpenShop();

            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1), (Item("iron_sword"), 1) }));
            Assert.That(shop.ListCount.text, Is.EqualTo($"2/{ListSlots}"));
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buys.Single().Lines.Select(line => (line.ItemId, line.Count)), Is.EqualTo(new[] { (Item("iron_sword"), 1), (Item("iron_sword"), 1) }));
            Deliver();
            Assert.That(Sim.SeenStack(_stage.Stash, 0).ItemId, Is.EqualTo(Item("iron_sword")));
            Assert.That(Sim.SeenStack(_stage.Stash, 1).ItemId, Is.EqualTo(Item("iron_sword")));
            Assert.That(Listed(shop), Is.Empty);
        }

        [Test]
        public void Buy_RightClickStackableAgain_SameLineGrows()
        {
            var shop = _stage.OpenShop();
            var rules = Sim.GetSingleton<EconomyRules>();

            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 2) }));
            Assert.That(shop.ListCount.text, Is.EqualTo($"1/{ListSlots}"));
            _stage.Hover(ListSlotsShown(shop)[0]);
            Assert.That(Lines(), Is.SupersetOf(new[] { $"2 for {Grouped(rules.CalculateBuyPrice(50, 2))}", "Right click: one back", "Shift+right click: the whole line" }));
        }

        /// <summary>The Buy list's capacity counts its slots: a pick that needs a line past it is refused whole.</summary>
        [Test]
        public void Buy_Full_WhenSlotsRunOut()
        {
            var shop = _stage.OpenShop();
            for (int i = 0; i < ListSlots - 1; i++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo($"{ListSlots}/{ListSlots}"));

            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("The list is full."));
            Assert.That(Listed(shop).Last(), Is.EqualTo((Item("rage_potion"), 1)), "nothing half-added");
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            Assert.That(Listed(shop).Last(), Is.EqualTo((Item("rage_potion"), 2)), "its last line still fills");
        }

        /// <summary>Review Focus 1 for M4c: a good the shop no longer sells (a content re-bake) leaves the list at the next read, said once.</summary>
        [Test]
        public void Buy_LineDropsOut_WhenShopNoLongerSellsIt()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            var definitions = new TestContent().Create();
            definitions.Shops.Single(store => store.Key == "general_store").Items.Remove("rusty_sword");
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                _stage.Refresh();

                Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }));
                Assert.That(Ids(Goods(shop)), Has.No.Member(Item("rusty_sword")));
                Assert.That(shop.Message.text, Is.EqualTo(ListChanged));
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this test.
                Sim.SetSingleton(old);
            }
        }

        /// <summary>Decision 14: a new line on a full list does nothing and says so; a unit added to a listed line still goes. Its count warns while full.</summary>
        [Test]
        public void List_Full_NewLineNotAdded_LineSaysFull_CountNofM()
        {
            for (int i = 0; i <= ListSlots; i++)
            {
                Sim.Put(_stage.Stash, i, "rat_tail", 2);
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            for (int i = 0; i < ListSlots; i++)
            {
                _stage.RightClick(GoodOfSlot(shop, i));
            }

            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo($"{ListSlots}/{ListSlots}"));
            Assert.That(shop.ListCount.color, Is.EqualTo(Config.WarningColor), "full");

            _stage.RightClick(GoodOfSlot(shop, ListSlots));
            _stage.Refresh();
            Assert.That(Listed(shop), Has.Length.EqualTo(ListSlots), "not added");
            Assert.That(shop.Message.text, Is.EqualTo("The list is full."));

            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(Listed(shop)[0].Count, Is.EqualTo(2), "a listed line grows");
            _stage.Click(shop.Reset);
            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{ListSlots}"));
            Assert.That(shop.ListCount.color, Is.EqualTo(Config.TextColor));
        }

        [Test]
        public void List_RightClick_TakesOneBack_ShiftRight_WholeLine()
        {
            var shop = _stage.OpenShop();
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();

            _stage.RightClick(ListSlotsShown(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 19), (Item("iron_sword"), 1) }));
            ShiftRightClick(ListSlotsShown(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }), "the whole line; the next moves up");
            _stage.RightClick(ListSlotsShown(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.Empty);
            _stage.RightClick(shop.List.ViewAt(0));
            Assert.DoesNotThrow(() => _stage.Refresh(), "an empty slot takes nothing back");
        }

        /// <summary>Decision 14 [Yura]: the lists are only the window's; nothing moves before the confirm.</summary>
        [Test]
        public void NothingSent_UntilConfirm()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Sell(0, "rat_tail", 2);
            long gold = Sim.Gold;
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            ShowTab(shop, ShopTab.Sell);
            ShiftRightClick(GoodOfSlot(shop, 0));
            ShowTab(shop, ShopTab.Buyback);
            _stage.RightClick(Goods(shop)[0]);
            for (int i = 0; i < 5; i++)
            {
                _stage.Tick();
            }

            Assert.That((Sent.Buys.Count, Sent.Sells.Count, Sent.Buybacks.Count), Is.EqualTo((0, 0, 0)));
            Assert.That(Sim.Gold, Is.EqualTo(gold));
            Assert.That(Sim.BuybackList, Has.Length.EqualTo(1));

            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buybacks, Has.Count.EqualTo(1));
        }

        /// <summary>Decisions 15 and 16: the total is the lines' prices; above the gold it warns and the button is off, saying why.</summary>
        [Test]
        public void Buy_Total_SumOfLinePrices_WarningAndConfirmOff_WhenGoldShort()
        {
            Sim.Gold = 1000;
            var shop = _stage.OpenShop();
            var rules = Sim.GetSingleton<EconomyRules>();
            for (int i = 0; i < 3; i++)
            {
                _stage.RightClick(GoodOf(shop, "rage_potion"));
            }

            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();

            Assert.That(shop.Total.text, Is.EqualTo(Grouped(rules.CalculateBuyPrice(50, 3) + rules.CalculateBuyPrice(300, 1))));
            Assert.That(shop.Total.color, Is.EqualTo(Config.DigitColor));
            Assert.That(shop.Gold.text, Is.EqualTo("1,000"));
            Assert.That(shop.Confirm.interactable, Is.True);

            Sim.Gold = 400;
            _stage.Refresh();
            Assert.That(shop.Total.color, Is.EqualTo(Config.WarningColor));
            Assert.That(shop.Confirm.interactable, Is.False);
            _stage.Panel.Hover(shop.ConfirmTip);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Not enough gold."));
            _stage.Panel.Leave(shop.ConfirmTip);
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buys, Is.Empty);
        }

        /// <summary>A re-bake changes a price under a list: the total, the line's tooltip and the charge follow it, on Buy and on Sell.</summary>
        [Test]
        public void Total_AfterPriceChange_UsesCurrentPrice()
        {
            var rules = Sim.GetSingleton<EconomyRules>();
            Sim.Put(_stage.Stash, 0, "rusty_sword", 1);
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(shop.Total.text, Is.EqualTo(Grouped(rules.CalculateSellPrice(300, 1))), "precondition: the old price");
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rusty_sword").Price = 777;
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                _stage.Refresh();

                long paid = rules.CalculateSellPrice(777, 1);
                Assert.That(shop.Total.text, Is.EqualTo(Grouped(paid)), "Sell");
                _stage.Hover(ListSlotsShown(shop)[0]);
                Assert.That(Lines(), Has.Some.Contains(Grouped(paid)), "the sell line's tooltip");
                long gold = Sim.Gold;
                _stage.Click(shop.Confirm);
                Deliver();
                Assert.That(Sim.Gold - gold, Is.EqualTo(paid), "what the sale paid");

                ShowTab(shop, ShopTab.Buy);
                Assert.That(shop.Total.text, Is.EqualTo("777"), "Buy");
                _stage.Hover(ListSlotsShown(shop)[0]);
                Assert.That(Lines(), Has.Some.Contains("777"), "the buy line's tooltip");
                gold = Sim.Gold;
                _stage.Click(shop.Confirm);
                Deliver();
                Assert.That(gold - Sim.Gold, Is.EqualTo(777), "what the buy cost");
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this test.
                Sim.SetSingleton(old);
            }
        }

        /// <summary>The pointer rests on a slot while a re-bake changes its item's price: the open tooltip follows, as the total does, in both grids.</summary>
        [TestCase(ShopTab.Buy, true)]
        [TestCase(ShopTab.Buy, false)]
        [TestCase(ShopTab.Sell, true)]
        [TestCase(ShopTab.Sell, false)]
        public void HoveredTip_AfterPriceChange_ShowsCurrentPrice(ShopTab tab, bool isListed)
        {
            var rules = Sim.GetSingleton<EconomyRules>();
            Sim.Put(_stage.Stash, 0, "rusty_sword", 1);
            var shop = _stage.OpenShop();
            ShowTab(shop, tab);
            var slot = tab == ShopTab.Buy ? GoodOf(shop, "rusty_sword") : GoodOfSlot(shop, 0);
            if (isListed)
            {
                _stage.RightClick(slot);
                _stage.Refresh();
                slot = ListSlotsShown(shop)[0];
            }

            _stage.Hover(slot);
            Assert.That(Lines(), Has.Some.Contains(PriceAt(300)), "precondition: the old price");
            var definitions = new TestContent().Create();
            definitions.Items.Find(item => item.Key == "rusty_sword").Price = 777;
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                _stage.Refresh();

                Assert.That(Lines(), Has.Some.Contains(PriceAt(777)));
                Assert.That(Lines(), Has.None.Contains(PriceAt(300)));
                // What a write in a frame that changed nothing would put back.
                Tooltip.Description.text = "untouched";
                _stage.Refresh();
                Assert.That(Tooltip.Description.text, Is.EqualTo("untouched"), "written once");
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this test.
                Sim.SetSingleton(old);
            }

            string PriceAt(int price) => Grouped(tab == ShopTab.Buy ? rules.CalculateBuyPrice(price, 1) : rules.CalculateSellPrice(price, 1));
        }

        /// <summary>
        /// A waiting list is frozen, so it may hold an item the shop no longer sells or buys: such a line has no price. The
        /// simulation refuses the deal, the line leaves the list, and the total is what the rest costs.
        /// </summary>
        [TestCase(ShopTab.Buy)]
        [TestCase(ShopTab.Sell)]
        public void Total_ListedLineNoLongerPriced_NotCounted(ShopTab tab)
        {
            var rules = Sim.GetSingleton<EconomyRules>();
            Sim.Put(_stage.Stash, 0, "rusty_sword", 1);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var shop = _stage.OpenShop();
            ShowTab(shop, tab);
            _stage.RightClick(tab == ShopTab.Buy ? GoodOf(shop, "rusty_sword") : GoodOfSlot(shop, 0));
            _stage.Refresh();
            _stage.RightClick(tab == ShopTab.Buy ? GoodOf(shop, "iron_sword") : GoodOfSlot(shop, 1));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            var definitions = new TestContent().Create();
            definitions.Shops.Single(store => store.Key == "general_store").Items.Remove("rusty_sword");
            definitions.Items.Find(item => item.Key == "rusty_sword").IsSellable = false;
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                _stage.Refresh();

                string rest = Grouped(tab == ShopTab.Buy ? rules.CalculateBuyPrice(1500, 1) : rules.CalculateSellPrice(1500, 1));
                Assert.That(Listed(shop), Has.Length.EqualTo(2), "precondition: frozen while it waits");
                Assert.That(shop.Total.text, Is.EqualTo(rest), "while it waits");
                long gold = Sim.Gold;
                Deliver();
                Assert.That(Sim.Gold, Is.EqualTo(gold), "refused whole");
                Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }));
                Assert.That(shop.Total.text, Is.EqualTo(rest), "the line gone");
            }
            finally
            {
                // The test blob is disposed before the world; nothing may read it after this test.
                Sim.SetSingleton(old);
            }
        }

        [Test]
        public void Buy_Confirm_OneDealIntoStash()
        {
            var shop = _stage.OpenShop();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"));
            Assert.That(shop.Confirm.Label.text, Is.EqualTo("Buy"));
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();

            _stage.Click(shop.Confirm);

            var buy = Sent.Buys.Single();
            Assert.That((buy.ShopId, buy.Target), Is.EqualTo((_shop, _stage.Stash)));
            Assert.That(buy.Lines.Select(line => (line.ItemId, line.Count)), Is.EqualTo(new[] { (Item("rage_potion"), 20), (Item("rusty_sword"), 1) }));
            Deliver();
            Assert.That((Sim.SeenStack(_stage.Stash, 0).ItemId, Sim.SeenStack(_stage.Stash, 0).Count), Is.EqualTo((Item("rage_potion"), 20)));
        }

        /// <summary>A loaded group's dead member can be selected in the village, but gets nothing.</summary>
        [Test]
        public void Into_DeadSelected_Off_SaysWhy()
        {
            Sim.CreateGroup(_stage.Hero);
            Sim.EntityManager.SetComponentEnabled<Fallen>(_stage.Hero, true);
            var shop = _stage.OpenShop();

            Select(_stage.Hero);

            Assert.That(shop.Into.interactable, Is.False);
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"));
            _stage.Panel.Hover(shop.IntoTip);
            Assert.That(Tooltip.Name.text, Is.EqualTo(SelectFirst));
        }

        [Test]
        public void Buy_Confirm_IntoSelectedHubCharacter_TargetIsThatBag()
        {
            var shop = _stage.OpenShop();
            Assert.That(shop.Into.interactable, Is.False, "nobody selected");
            _stage.Panel.Hover(shop.IntoTip);
            Assert.That(Tooltip.Name.text, Is.EqualTo(SelectFirst), "its tooltip says why");
            _stage.Panel.Leave(shop.IntoTip);

            Select(_stage.Hero);
            _stage.Click(shop.Into);
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Bran"));
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);

            Assert.That(Sent.Buys.Single().Target, Is.EqualTo(_stage.Bag));
        }

        [Test]
        public void Into_SelectionChangedOrLeftHub_BackToStash()
        {
            var other = Sim.Hire("Mira", "warrior");
            var shop = _stage.OpenShop();
            Select(_stage.Hero);
            _stage.Click(shop.Into);
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Bran"), "precondition");

            Select(other);
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"), "another selected");

            _stage.Click(shop.Into);
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Mira"), "precondition");
            Sim.SendGroup(Sim.CreateGroup(other), "arena");
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"), "left the hub");
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);

            Assert.That(Sent.Buys.Single().Target, Is.EqualTo(_stage.Stash));
        }

        [Test]
        public void Confirm_EmptyList_Off_TooltipSaysWhy()
        {
            var shop = _stage.OpenShop();

            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell, ShopTab.Buyback })
            {
                ShowTab(shop, tab);
                Assert.That(shop.Confirm.interactable, Is.False, tab.ToString());
                Assert.That(shop.Total.text, Is.EqualTo("0"), tab.ToString());
                _stage.Panel.Hover(shop.ConfirmTip);
                Assert.That(Tooltip.Name.text, Is.EqualTo("The list is empty."), tab.ToString());
                _stage.Panel.Leave(shop.ConfirmTip);
                _stage.Click(shop.Confirm);
            }

            Assert.That((Sent.Buys.Count, Sent.Sells.Count, Sent.Buybacks.Count), Is.EqualTo((0, 0, 0)));
        }

        /// <summary>Decision 15: a waiting list is frozen; a left click still shows the card.</summary>
        [Test]
        public void Confirm_Pending_ConfirmAndResetOff()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            _stage.Refresh();

            Assert.That(shop.Confirm.interactable, Is.False);
            Assert.That(shop.Reset.interactable, Is.False);
            _stage.Panel.Hover(shop.ConfirmTip);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Waiting for the shop's answer."));
            _stage.Panel.Leave(shop.ConfirmTip);
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            _stage.RightClick(ListSlotsShown(shop)[0]);
            ShiftRightClick(ListSlotsShown(shop)[0]);
            _stage.Click(shop.Reset);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }), "frozen");
            _stage.Click(GoodOf(shop, "rusty_sword"));
            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "the card still shows");
            Assert.That(Sent.Buys, Has.Count.EqualTo(1));
        }

        /// <summary>Review Focus 2 for M4c: a second click in the frame sends nothing.</summary>
        [Test]
        public void Confirm_TwiceSameFrame_OneDeal()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();

            _stage.Click(shop.Confirm);
            _stage.Click(shop.Confirm);

            Assert.That(Sent.Buys, Has.Count.EqualTo(1));
        }

        [Test]
        public void Confirm_Done_ListCleared()
        {
            Sim.Gold = 2000;
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);

            Deliver();

            Assert.That(Listed(shop), Is.Empty);
            Assert.That(Sim.Gold, Is.EqualTo(500));
            Assert.That(shop.Total.text, Is.EqualTo("0"));
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{ListSlots}"));
            Assert.That(shop.Message.text, Is.Empty);
            _stage.Panel.Hover(shop.ConfirmTip);
            Assert.That(Tooltip.Name.text, Is.EqualTo("The list is empty."), "no longer waiting");
        }

        /// <summary>Decision 15: a refused deal keeps its list as it was, its reason beside the button.</summary>
        [Test]
        public void Confirm_Refused_ListKept_ReasonShown()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            Sim.Gold = 100;

            Deliver();

            Assert.That(Sim.Answers.Buy.IsDone, Is.False, "precondition: refused");
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1), (Item("rage_potion"), 20) }));
            Assert.That(shop.Message.text, Is.EqualTo("Not enough gold."));
            Sim.Gold = 100000;
            _stage.Refresh();
            Assert.That(shop.Confirm.interactable, Is.True, "to be confirmed again");
            Assert.That(shop.Reset.interactable, Is.True);
        }

        /// <summary>
        /// A refused deal's reason comes back the next frame as a rejection in the same words; the village windows' one rule
        /// for the same words said again (milestone review, M5: <see cref="WindowLine"/>) counts its time from the read-back.
        /// </summary>
        [Test]
        public void Confirm_Refused_ReasonReadBackAsRejection_TimedFromTheReadBack()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            Sim.Gold = 0;

            Deliver();
            Assert.That(shop.Message.text, Is.EqualTo("Not enough gold."), "precondition: the answer's reason");
            for (int i = 0; i < Mathf.CeilToInt(Config.RejectionSeconds); i++)
            {
                _stage.Refresh();
            }

            Assert.That(shop.Message.text, Is.EqualTo("Not enough gold."), "the read-back a frame later said it again");
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.Empty, "gone RejectionSeconds after the read-back");
        }

        /// <summary>Review Focus 2 for M4c: the answer is kept state, so a frame that ran several ticks still settles it.</summary>
        [Test]
        public void Confirm_AnswerAfterSeveralTicksInOneFrame_Settled()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            var buy = Sent.Buys.Single();
            Sim.Queue(new BuyRequest { DealId = buy.DealId, ShopId = buy.ShopId, Target = buy.Target }, buy.Lines);

            Sim.Tick();
            Sim.Tick();
            Sim.Tick();
            _stage.Refresh();

            Assert.That(Listed(shop), Is.Empty);
            Assert.That(Sim.SeenStack(_stage.Stash, 0).ItemId, Is.EqualTo(Item("iron_sword")));
        }

        [Test]
        public void Confirm_OtherTabWaiting_SettledWhileNotShown()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            ShowTab(shop, ShopTab.Sell);

            Deliver();
            ShiftRightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            ShowTab(shop, ShopTab.Buy);

            Assert.That(Listed(shop), Is.Empty, "settled while Sell was shown");
            _stage.Panel.Hover(shop.ConfirmTip);
            Assert.That(Tooltip.Name.text, Is.EqualTo("The list is empty."));
        }

        /// <summary>Decision 18, for Yura (e): Reset clears the shown tab's list only.</summary>
        [Test]
        public void Reset_ClearsShownTabsListOnly()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(shop.Reset.interactable, Is.True);

            _stage.Click(shop.Reset);
            _stage.Refresh();

            Assert.That(Listed(shop), Is.Empty);
            Assert.That(GoodOfSlot(shop, 0).Slot.Count.text, Is.EqualTo("7"), "back on the grid");
            ShowTab(shop, ShopTab.Buy);
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }));
        }

        [Test]
        public void Reset_Off_WhileListEmptyOrWaiting()
        {
            var shop = _stage.OpenShop();
            Assert.That(shop.Reset.interactable, Is.False, "empty");
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            Assert.That(shop.Reset.interactable, Is.True);

            _stage.Click(shop.Confirm);
            _stage.Refresh();
            Assert.That(shop.Reset.interactable, Is.False, "waiting");
            _stage.Click(shop.Reset);
            _stage.Refresh();
            Assert.That(Listed(shop), Has.Length.EqualTo(1));
        }

        [Test]
        public void Tabs_KeepTheirOwnLists()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_ore", 2);
            Sim.Sell(1, "iron_ore");
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            ShowTab(shop, ShopTab.Buyback);
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_ore"), 2) }));
            Assert.That(shop.Confirm.Label.text, Is.EqualTo("Buy back"));
            ShowTab(shop, ShopTab.Sell);
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 1) }));
            Assert.That(shop.Confirm.Label.text, Is.EqualTo("Sell"));
            ShowTab(shop, ShopTab.Buy);
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }));
        }

        [Test]
        public void Sell_Grid_LockedOrUnsellableDimmed_LockedKeepsPadlock_RightClickListsNothing_LineSaysWhy()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1, isLocked: true);
            Sim.Put(_stage.Stash, 2, "copper_ring", 1);
            var shop = _stage.OpenShop();

            ShowTab(shop, ShopTab.Sell);

            Assert.That(Ids(Goods(shop)), Is.EquivalentTo(Items("rat_tail", "iron_sword", "copper_ring")));
            Assert.That(GoodOfSlot(shop, 0).Slot.Dim.enabled, Is.False);
            var sword = GoodOfSlot(shop, 1);
            Assert.That(sword.Slot.Dim.enabled, Is.True);
            Assert.That(sword.Slot.Lock.enabled, Is.True, "its padlock");
            var ring = GoodOfSlot(shop, 2);
            Assert.That(ring.Slot.Dim.enabled, Is.True);
            Assert.That(ring.Slot.Lock.enabled, Is.False);
            _stage.Hover(sword);
            Assert.That(Lines(), Has.Member("Locked.").And.None.StartsWith("Right click"));
            _stage.Hover(ring);
            Assert.That(Lines(), Has.Member("The shop doesn't buy this.").And.None.StartsWith("Right click"));

            _stage.RightClick(sword);
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("Locked."));
            ShiftRightClick(ring);
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("The shop doesn't buy this."));
            Assert.That(Listed(shop), Is.Empty);
        }

        [Test]
        public void Sell_RightClick_One_ShiftRight_RestOfStack_CountsHideListed_WholeStackLeavesGrid()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.Hover(GoodOfSlot(shop, 0));
            Assert.That(Lines(), Is.SupersetOf(new[] { "Trophy", "Sells for 1", "Right click: one to the list", "Shift+right click: all of it (7)" }));

            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 1) }));
            Assert.That(GoodOfSlot(shop, 0).Slot.Count.text, Is.EqualTo("6"), "what is left of the stack");
            Assert.That(Lines(), Has.Member("Shift+right click: all of it (6)"), "the hovered slot's lines follow");

            ShiftRightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 7) }));
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")), "the whole stack left the grid");
            Assert.That(Sent.Sells, Is.Empty);
        }

        /// <summary>Design review: a stash item's card on the Sell tab says the Shift+right click as its tooltip does.</summary>
        [Test]
        public void Sell_Card_ShiftHintAsTooltip_AllOfIt()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);

            _stage.Click(GoodOfSlot(shop, 0));

            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "precondition");
            Assert.That(default(DrawnText).Of(_stage.Parts.Card.Box.Description), Does.Contain("Shift+right click: all of it").And.Not.Contain("a whole stack"));
        }

        /// <summary>
        /// Decisions 25 and 28 (coordinator ruling on question (b)): Buy and Sell count of ShopListCapacity, whatever
        /// BuybackCapacity is; Buyback of BuybackCapacity, its real limit, drawing only those slots; the warning color at the limit.
        /// </summary>
        [Test]
        public void Count_BuyAndSell_ShopListCapacity_Buyback_BuybackCapacity_WarningAtTheLimit()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 3);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Put(_stage.Stash, 2, "iron_ore", 2);
            Sim.Sell(0, "rat_tail");
            Sim.Sell(1, "iron_sword");
            Sim.Sell(2, "iron_ore");
            var shop = _stage.OpenShop();
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{ListSlots}"), "Buy");
            Assert.That(DrawnListSlots(shop), Is.EqualTo(ListSlots));

            ShowTab(shop, ShopTab.Sell);
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{ListSlots}"));
            SetBuybackCapacity(3);
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{ListSlots}"), "Sell holds ShopListCapacity, not the buyback capacity");
            Assert.That(DrawnListSlots(shop), Is.EqualTo(ListSlots));

            ShowTab(shop, ShopTab.Buyback);
            Assert.That(shop.ListCount.text, Is.EqualTo("0/3"), "Buyback: BuybackCapacity");
            Assert.That(DrawnListSlots(shop), Is.EqualTo(3), "only its slots");
            Assert.That(shop.ListCount.color, Is.EqualTo(Config.TextColor));
            for (int i = 0; i < 3; i++)
            {
                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
            }

            Assert.That(shop.ListCount.text, Is.EqualTo("3/3"));
            Assert.That(shop.ListCount.color, Is.EqualTo(Config.WarningColor), "at the limit");
        }

        /// <summary>Decision 25 (question (b)): Buyback's list holds BuybackCapacity lines even when ShopListCapacity is smaller.</summary>
        [Test]
        public void Buyback_CapacityAboveShopListCapacity_ListHoldsBuybackCapacity()
        {
            Config.ShopListCapacity = 5;
            int capacity = Sim.GetSingleton<EconomyRules>().BuybackCapacity;
            Assert.That(capacity, Is.GreaterThan(7), "precondition: the rules keep more sales than the test lists");
            for (int i = 0; i < 7; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            for (int i = 0; i < 7; i++)
            {
                Sim.Sell(i, "iron_sword");
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Buyback);
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{capacity}"));
            for (int i = 0; i < 7; i++)
            {
                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
            }

            Assert.That(shop.ListCount.text, Is.EqualTo($"7/{capacity}"), "more lines than ShopListCapacity");
            Assert.That(shop.Message.text, Is.Empty, "never said full");
        }

        /// <summary>BuybackCapacity 0 turns buyback off: the Buyback tab says "0/0" in the plain color and draws no list slot.</summary>
        [Test]
        public void Buyback_CapacityZero_CountPlain_NoSlots()
        {
            SetBuybackCapacity(0);
            var shop = _stage.OpenShop();

            ShowTab(shop, ShopTab.Buyback);

            Assert.That(shop.ListCount.text, Is.EqualTo("0/0"));
            Assert.That(shop.ListCount.color, Is.EqualTo(Config.TextColor), "nothing to warn of");
            Assert.That(DrawnListSlots(shop), Is.EqualTo(0));
            Assert.That(shop.Empty.text, Is.EqualTo("Nothing sold yet."));
        }

        /// <summary>A smaller BuybackCapacity cuts the list's last lines and says so on the window's line.</summary>
        [Test]
        public void Buyback_CapacityShrinks_LinesCut_ReasonShown()
        {
            ListThreeSales(out var shop);

            SetBuybackCapacity(2);

            Assert.That(Listed(shop), Has.Length.EqualTo(2));
            Assert.That(shop.ListCount.text, Is.EqualTo("2/2"));
            Assert.That(shop.Message.text, Is.EqualTo(ListChanged));
        }

        /// <summary>Decision 15: a waiting list is frozen, so a smaller BuybackCapacity cuts nothing while it waits.</summary>
        [Test]
        public void Buyback_CapacityShrinks_WhileWaiting_NothingCut()
        {
            ListThreeSales(out var shop);
            _stage.Click(shop.Confirm);
            _stage.Refresh();
            Assert.That(Sent.Buybacks, Has.Count.EqualTo(1), "precondition: waiting");

            SetBuybackCapacity(2);

            Assert.That(Listed(shop), Has.Length.EqualTo(3), "frozen");
            Assert.That(shop.Message.text, Is.Not.EqualTo(ListChanged));
        }

        /// <summary>Decision 25: the Sell list holds more lines than its shown slots, up to ShopListCapacity, then says full.</summary>
        [Test]
        public void Sell_ListsMoreThanShownSlots_UpToCapacity_ThenFull_LineSaysFull()
        {
            int capacity = UseShippedCapacity();
            for (int i = 0; i <= capacity; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            for (int i = 0; i < capacity; i++)
            {
                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
            }

            Assert.That(shop.ListCount.text, Is.EqualTo($"{capacity}/{capacity}"));
            Assert.That(shop.ListCount.color, Is.EqualTo(Config.WarningColor), "full");
            Assert.That(shop.List.FirstRow, Is.EqualTo(capacity / Config.ShopListColumns - Config.ShopListRows), "scrolled to the last line");
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("The list is full."));
            Assert.That(shop.ListCount.text, Is.EqualTo($"{capacity}/{capacity}"), "not added");
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Sells.Single().Lines, Has.Length.EqualTo(capacity), "one deal of every line");
        }

        /// <summary>
        /// Decision 14 [Yura, 2026-12-13]: a confirmed Sell of more lines than BuybackCapacity leaves the newest BuybackCapacity
        /// sales in Buyback, newest first: the list's last lines; the earlier ones can't be bought back.
        /// </summary>
        [Test]
        public void Sell_MoreLinesThanBuybackCapacity_BuybackShowsTheLastLines_NewestFirst()
        {
            int capacity = Sim.GetSingleton<EconomyRules>().BuybackCapacity;
            int lines = UseShippedCapacity();
            for (int i = 0; i < lines; i++)
            {
                Sim.Put(_stage.Stash, i, "rat_tail", i + 2);
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            for (int i = 0; i < lines; i++)
            {
                ShiftRightClick(Goods(shop)[0]);
                _stage.Refresh();
            }

            Assert.That(shop.ListCount.text, Is.EqualTo($"{lines}/{lines}"), "precondition: all listed");
            _stage.Click(shop.Confirm);
            var sold = Sent.Sells.Single().Lines.Select(line => line.Count).ToArray();
            Assert.That(sold, Has.Length.EqualTo(lines), "one deal of every line");
            Deliver();
            ShowTab(shop, ShopTab.Buyback);

            var counts = Goods(shop).Select(slot => int.Parse(slot.Slot.Count.text)).ToArray();
            Assert.That(counts, Is.EqualTo(sold.Reverse().Take(capacity)), "the list's last lines, the last one first");
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{capacity}"));
        }

        /// <summary>A sale names the slot, the item and the upgraded instance the line saw (decision 17).</summary>
        [Test]
        public void Sell_Confirm_LinesNameSlotItemInstanceCount()
        {
            var instance = _stage.CreateInstance(3);
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1, instance: instance);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 1));
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();

            _stage.Click(shop.Confirm);

            var lines = Sent.Sells.Single().Lines;
            Assert.That(lines.Select(line => (line.Slot, line.ItemId, line.Instance, line.Count)), Is.EqualTo(new[] { (1, Item("iron_sword"), instance, 1), (0, Item("rat_tail"), Entity.Null, 2) }));
            long gold = Sim.Gold;
            var rules = Sim.GetSingleton<EconomyRules>();
            Deliver();
            Assert.That(Sim.Gold, Is.EqualTo(gold + rules.CalculateSellPrice(1500, 1) + rules.CalculateSellPrice(4, 2)), "the total the window showed");
            Assert.That(Listed(shop), Is.Empty);
        }

        /// <summary>Review Focus 1 for M4c: a line whose slot changed leaves the list at the next read; a stack that only grew keeps it.</summary>
        [Test]
        public void Sell_LineDropsOut_WhenSoldMovedLockedOrFewer_GrownStackKeepsIt()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_ore", 4);
            Sim.Put(_stage.Stash, 2, "iron_sword", 1);
            Sim.Put(_stage.Stash, 3, "weapon_scroll", 3);
            Sim.Put(_stage.Stash, 4, "rage_potion", 2);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            ShiftRightClick(GoodOfSlot(shop, 1));
            _stage.RightClick(GoodOfSlot(shop, 2));
            _stage.RightClick(GoodOfSlot(shop, 3));
            ShiftRightClick(GoodOfSlot(shop, 4));
            _stage.Refresh();

            Sim.Put(_stage.Stash, 0, "rat_tail", 10);
            _stage.Tick();
            Assert.That(Listed(shop), Has.Length.EqualTo(5), "grown: kept");
            Assert.That(shop.Message.text, Is.Empty);

            Sim.Put(_stage.Stash, 1, "iron_ore", 3);
            Sim.SetItemLock(_stage.Stash, 2, true);
            Sim.Sell(3, "weapon_scroll");
            Sim.Queue(new MoveItemRequest { From = _stage.Stash, FromSlot = 4, ItemId = Item("rage_potion"), To = Sim.InventoryOf(other), ToSlot = -1 });
            Assert.DoesNotThrow(() => _stage.Tick());

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 1) }), "fewer, locked, sold and moved: gone");
            Assert.That(shop.Message.text, Is.EqualTo(ListChanged));
        }

        [Test]
        public void LineDropsOut_SaidOnlyOnWindowLine()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_ore", 2);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.RightClick(GoodOfSlot(shop, 1));
            _stage.Refresh();

            Sim.Put(_stage.Stash, 0, "iron_ore", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 1);
            _stage.Tick();
            _stage.Refresh();

            Assert.That(Listed(shop), Is.Empty);
            Assert.That(shop.Message.text, Is.EqualTo(ListChanged));
            Assert.That(_stage.Rejections.Reasons, Has.No.Member(ListChanged), "the window's own: not on the shared line");
        }

        /// <summary>Decision 16: a sale is priced by its base price, so +N changes nothing.</summary>
        [Test]
        public void Sell_EnhancedItem_BasePrice()
        {
            var rules = Sim.GetSingleton<EconomyRules>();
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, instance: _stage.CreateInstance(3));
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);

            _stage.Hover(GoodOfSlot(shop, 0));
            Assert.That(default(DrawnText).Of(Tooltip.Name), Is.EqualTo("+3 Iron sword"));
            Assert.That(Lines(), Has.Member($"Sells for {Grouped(rules.CalculateSellPrice(1500, 1))}"));
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();

            Assert.That(shop.Total.text, Is.EqualTo(Grouped(rules.CalculateSellPrice(1500, 1))));
            Assert.That(ListSlotsShown(shop)[0].Slot.Level.text, Is.EqualTo("+3"));
        }

        /// <summary>Review Focus 3: the Sell tab reads the stash only while it is shown.</summary>
        [Test]
        public void Sell_NotShown_StashNotRead()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var shop = _stage.OpenShop();
            uint version = _stage.Panel.Stash.Snapshot.Version;

            Sim.Put(_stage.Stash, 1, "iron_ore", 2);
            _stage.Tick();
            _stage.Refresh();
            Assert.That(_stage.Panel.Stash.Snapshot.Version, Is.EqualTo(version), "Buy shown");

            ShowTab(shop, ShopTab.Sell);
            Assert.That(_stage.Panel.Stash.Snapshot.Version, Is.Not.EqualTo(version), "Sell shown");
            Assert.That(Goods(shop), Has.Length.EqualTo(2));

            ShowTab(shop, ShopTab.Buyback);
            version = _stage.Panel.Stash.Snapshot.Version;
            Sim.Put(_stage.Stash, 2, "rat_tail", 2);
            _stage.Tick();
            _stage.Refresh();
            Assert.That(_stage.Panel.Stash.Snapshot.Version, Is.EqualTo(version), "Buyback shown");
        }

        [Test]
        public void Grid_EmptiedOnlyByListing_SaysEverythingIsInTheList()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_ore", 2);
            Sim.Sell(1, "iron_ore");
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            Assert.That(shop.Empty.gameObject.activeSelf, Is.False);

            ShiftRightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(Goods(shop), Is.Empty);
            Assert.That(shop.Empty.text, Is.EqualTo("Everything is in the list."));
            Assert.That(shop.Empty.gameObject.activeSelf, Is.True);
            shop.Search.Field.text = "ore";
            _stage.Refresh();
            Assert.That(shop.Empty.text, Is.EqualTo("Nothing found."));

            ShowTab(shop, ShopTab.Buyback);
            Assert.That(shop.Empty.gameObject.activeSelf, Is.False);
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(shop.Empty.text, Is.EqualTo("Everything is in the list."));
            _stage.Click(shop.Reset);
            _stage.Refresh();
            Assert.That(shop.Empty.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Buyback_Grid_NewestFirst_RightClickListsWholeSale_ListedSaleLeavesGrid()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Sell(0, "rat_tail");
            Sim.Sell(1, "iron_sword");
            var sales = Sim.BuybackList;
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Buyback);

            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword", "rat_tail")), "newest first");
            Assert.That(Goods(shop)[1].Slot.Count.text, Is.EqualTo("7"));
            _stage.Hover(Goods(shop)[1]);
            Assert.That(Lines(), Is.SupersetOf(new[] { "Trophy", $"Buy back for {Grouped(sales[0].Price)}", "Right click: to the list" }));

            _stage.RightClick(Goods(shop)[1]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 7) }), "the whole sale");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")), "it left the grid");
            _stage.Hover(ListSlotsShown(shop)[0]);
            Assert.That(Lines(), Has.Member("Right click: back").And.None.StartsWith("Shift+right"));
            ShiftRightClick(ListSlotsShown(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.Empty, "a sale's line goes whole");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword", "rat_tail")));
        }

        [Test]
        public void Buyback_LineDropsOut_WhenSaleLeftList()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Sell(0, "rat_tail");
            Sim.Sell(1, "iron_sword");
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Buyback);
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Has.Length.EqualTo(2), "precondition");

            Sim.Buyback(0);
            _stage.Refresh();

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }));
            Assert.That(shop.Message.text, Is.EqualTo(ListChanged));
        }

        [Test]
        public void Buyback_Confirm_SaleIds_WarningAndOff_WhenGoldShort()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Sell(0, "rat_tail");
            Sim.Sell(1, "iron_sword");
            var sales = Sim.BuybackList;
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Buyback);
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            _stage.RightClick(Goods(shop)[0]);
            Sim.Gold = sales[0].Price + sales[1].Price - 1;
            _stage.Refresh();

            Assert.That(shop.Total.text, Is.EqualTo(Grouped(sales[0].Price + sales[1].Price)));
            Assert.That(shop.Total.color, Is.EqualTo(Config.WarningColor));
            Assert.That(shop.Confirm.interactable, Is.False);
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buybacks, Is.Empty);

            Sim.Gold += 1;
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buybacks.Single().Lines.Select(line => line.SaleId), Is.EqualTo(new[] { sales[1].SaleId, sales[0].SaleId }));
            Deliver();
            Assert.That(Sim.Gold, Is.Zero);
            Assert.That(Listed(shop), Is.Empty);
        }

        /// <summary>The window's line says the newest reason read since this opening, an unrelated one too; none from before it.</summary>
        [Test]
        public void WindowLine_ShowsOnlyReasonsReadSinceOpening()
        {
            Sim.SellDeal((0, "rat_tail", 1));
            _stage.Tick();
            Assert.That(_stage.Rejections.Reasons, Is.Not.Empty, "precondition: a refusal before the opening");

            var shop = _stage.OpenShop();
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.Empty);

            Sim.SellDeal((5, "rat_tail", 1));
            _stage.Tick();
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo(_stage.Rejections.Reasons.Last()));
            Assert.That(shop.Message.text, Is.Not.Empty);
            for (int i = 0; i < 1 + (int)Config.RejectionSeconds; i++)
            {
                _stage.Refresh();
            }

            Assert.That(shop.Message.text, Is.Empty, "gone after its time");
        }

        /// <summary>
        /// Decision 18 (coordinator, 2026-12-13, Yura's question 4): the window's own reasons stay on its line and never go
        /// to the shared line above the bottom bar, which would cover the window's lower band.
        /// </summary>
        [Test]
        public void WindowOwnReason_NotOnSharedLine()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, isLocked: true);
            for (int i = 1; i <= ListSlots + 1; i++)
            {
                Sim.Put(_stage.Stash, i, "rat_tail", 2);
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.Refresh();
            uint version = _stage.Rejections.Version;

            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("Locked."));
            Assert.That(_stage.Rejections.Version, Is.EqualTo(version), "a locked item: not on the shared line");

            for (int i = 1; i <= ListSlots; i++)
            {
                _stage.RightClick(GoodOfSlot(shop, i));
            }

            _stage.RightClick(GoodOfSlot(shop, ListSlots + 1));
            _stage.Refresh();
            Assert.That(Listed(shop), Has.Length.EqualTo(ListSlots), "precondition: full");
            Assert.That(shop.Message.text, Is.EqualTo("The list is full."));
            Assert.That(_stage.Rejections.Version, Is.EqualTo(version), "a full list: not on the shared line");
        }

        /// <summary>Another source's reason read since the opening is shown on the window's line, in the window's own words too.</summary>
        [Test]
        public void WindowLine_SameWordsFromAnotherSource_Shown()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, isLocked: true);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("Locked."), "precondition: the window's own");
            for (int i = 0; i < 1 + (int)Config.RejectionSeconds; i++)
            {
                _stage.Refresh();
            }

            Assert.That(shop.Message.text, Is.Empty, "precondition: gone after its time");

            _stage.Rejections.Say("Locked.");
            // Read at this frame's sync, after the window's refresh; the window shows it in the next frame.
            _stage.Refresh();
            _stage.Refresh();

            Assert.That(shop.Message.text, Is.EqualTo("Locked."));
        }

        /// <summary>
        /// Performance review: a list edit that leaves every stack partly listed doesn't order the stash again (only the
        /// counts change); one that lists a whole stack does, and the stack leaves the grid.
        /// </summary>
        [Test]
        public void Sell_PartialListEdit_KeepsOrder_WholeStackOrdersAgain()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_ore", 3);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            var order = _stage.Panel.StashOrder;
            uint version = order.Version;

            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(order.Version, Is.EqualTo(version), "one of seven listed: the same order");
            Assert.That(GoodOfSlot(shop, 0).Slot.Count.text, Is.EqualTo("6"), "its count drawn all the same");
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(order.Version, Is.EqualTo(version), "two of seven");

            ShiftRightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(order.Version, Is.Not.EqualTo(version), "the whole stack listed: ordered again");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_ore")));
        }

        /// <summary>Decision 18 [Yura]: a left click shows the card, with Shift held too, on every tab and both grids, no padlock, and lists nothing; a right click shows none.</summary>
        [Test]
        public void LeftClick_ShowsCard_NoPadlock_ListsNothing_OnEveryTabAndBothGrids()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_ore", 2);
            Sim.Sell(1, "iron_ore");
            var card = _stage.Parts.Card;
            var shop = _stage.OpenShop();
            var input = Input();

            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell, ShopTab.Buyback })
            {
                ShowTab(shop, tab);
                _stage.Click(Goods(shop)[0]);
                Assert.That(card.IsOpen, Is.True, $"{tab}: the goods");
                Assert.That(card.Lock.gameObject.activeSelf, Is.False, $"{tab}: no padlock");
                Assert.That(default(DrawnText).Of(card.Box.Description), Does.Contain("Right click: "));
                card.TryClose();
                input.Press(Key.LeftShift);
                _stage.Click(Goods(shop)[0]);
                input.Release();
                Assert.That(card.IsOpen, Is.True, $"{tab}: Shift held");
                card.TryClose();
                Assert.That(Listed(shop), Is.Empty, $"{tab}: nothing listed");

                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
                Assert.That(card.IsOpen, Is.False, $"{tab}: a right click shows no card");
                _stage.Click(ListSlotsShown(shop)[0]);
                Assert.That(card.IsOpen, Is.True, $"{tab}: the list");
                Assert.That(card.Lock.gameObject.activeSelf, Is.False);
                Assert.That(Listed(shop), Has.Length.EqualTo(1), $"{tab}: the click took nothing back");
                card.TryClose();
            }
        }

        /// <summary>One global window at a time: the shop closes the stash and the stash's own enhancement window.</summary>
        [Test]
        public void OpeningShop_ClosesStashAndItsEnhancementWindow()
        {
            Sim.Put(_stage.Stash, 0, "weapon_scroll", 3);
            var stash = _stage.OpenStash();
            _stage.RightClick(_stage.StashSlot(stash, 0));
            _stage.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.True, "precondition");

            new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets).Open(BuildingKind.Shop);
            _stage.Refresh();

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Shop), Is.True);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Stash), Is.False);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.False);
        }

        /// <summary>
        /// The stash window's order is shared with the Sell tab: opening the shop starts it afresh (Kind, no search), whatever
        /// the stash window left, and the stash window's close doesn't undo that.
        /// </summary>
        [Test]
        public void StashSortedAndSearched_ThenShop_SellShowsKindOrderUnfiltered()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 3);
            Sim.Put(_stage.Stash, 2, "weapon_scroll", 1);
            var stash = _stage.OpenStash();
            _stage.Click(stash.SortButtons[(int)StashSort.Name]);
            stash.Search.Field.text = "sword";
            _stage.Refresh();

            new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets).Open(BuildingKind.Shop);
            _stage.Refresh();
            var shop = _stage.Panel.Ui.Canvas.GetComponentsInChildren<ShopView>().Single();
            ShowTab(shop, ShopTab.Sell);

            Assert.That(_stage.Panel.StashOrder.Sort, Is.EqualTo(StashSort.Kind));
            Assert.That(_stage.Panel.StashOrder.Search, Is.Empty);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword", "weapon_scroll", "rat_tail")), "every item, in the Kind order");
        }

        /// <summary>Review Focus 4: the shop belongs to the hub view; leaving it closes the window and clears its lists.</summary>
        [Test]
        public void LeavingHubView_ClosesShop_ListsCleared()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            var other = Sim.Hire("Mira", "warrior");
            var group = Sim.CreateGroup(other);
            Sim.SendGroup(group, "arena");

            Sim.Observe(group);
            _stage.Tick();
            _stage.Refresh();

            Assert.That(_stage.Panel.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Shop), Is.False);
            Sim.Observe(Entity.Null);
            _stage.Tick();
            shop = _stage.OpenShop();
            Assert.That(Listed(shop), Is.Empty);
            Assert.That(Sent.Buys, Is.Empty);
        }

        /// <summary>Review Focus 4: a reopening shows nothing of the last.</summary>
        [Test]
        public void Reopen_BuyTab_IntoStash_ListsEmpty_SearchEmpty_GridsAtTop()
        {
            int capacity = UseShippedCapacity();
            for (int i = 0; i < 60; i++)
            {
                Sim.Put(_stage.Stash, i, i == 0 ? "rat_tail" : "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            for (int i = 0; i < 32; i++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.GreaterThan(0), "precondition: the list scrolled");
            Select(_stage.Hero);
            _stage.Click(shop.Into);
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            Filter(shop, ItemCategory.Weapons);
            Find(shop, "iron");
            ShowTab(shop, ShopTab.Sell);
            Filter(shop, ItemCategory.Weapons);
            shop.Search.Field.text = "sword";
            _stage.Refresh();
            _stage.RightClick(Goods(shop)[0]);
            ScrollRows(shop, 3);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(3), "precondition");
            _stage.Click(shop.Confirm);
            _stage.Click(Goods(shop)[0]);
            _stage.Panel.Windows.TryCloseFocused();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Shop), Is.False);

            shop = _stage.OpenShop();

            Assert.That(shop.Tab, Is.EqualTo(ShopTab.Buy));
            Assert.That(shop.Tabs[(int)ShopTab.Buy].IsChosen, Is.True);
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"));
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(0));
            Assert.That(shop.List.FirstRow, Is.EqualTo(0), "the list at its top");
            Assert.That(shop.ListContent.anchoredPosition.y, Is.EqualTo(0f));
            Assert.That(Listed(shop), Is.Empty);
            Assert.That(shop.Message.text, Is.Empty);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False, "no card");
            Assert.That(shop.Confirm.interactable, Is.False);
            Assert.That(shop.Total.text, Is.EqualTo("0"));
            Assert.That(shop.ListCount.text, Is.EqualTo($"0/{capacity}"));
            Assert.That(FilterTab(shop, ItemCategory.All).IsChosen, Is.True, "Buy on All");
            Assert.That(shop.FilterLabel.text, Is.EqualTo("All"));
            Assert.That(shop.Search.Text, Is.Empty, "Buy's search empty");
            Assert.That(Goods(shop), Has.Length.EqualTo(10), "every good");
            ShowTab(shop, ShopTab.Sell);
            Assert.That(FilterTab(shop, ItemCategory.All).IsChosen, Is.True, "Sell on All");
            Assert.That(FilterTab(shop, ItemCategory.Weapons).IsChosen, Is.False);
            Assert.That(shop.FilterLabel.text, Is.EqualTo("All"));
            Assert.That(shop.Search.Text, Is.Empty);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(0));
            Assert.That(Listed(shop), Is.Empty, "the Sell list too, and none waits");
            Assert.That(shop.Reset.interactable, Is.False);
            Assert.That(Goods(shop), Has.Length.EqualTo(Config.ShopGridColumns * Config.ShopGridRows), "every item, from the top");
            ShowTab(shop, ShopTab.Buyback);
            Assert.That(Listed(shop), Is.Empty);
        }

        [Test]
        public void HubWithoutShop_OpensNothing_WarnsOnce()
        {
            var shipped = new ShippedContent().LoadCatalog();
            var catalog = ScriptableObject.CreateInstance<ContentCatalog>();
            var hub = Object.Instantiate(shipped.Assets.OfType<LocationAsset>().Single(location => location.IsHub));
            try
            {
                hub.name = "hub";
                hub.Shop = null;
                catalog.Assets = shipped.Assets.Select(asset => asset is LocationAsset { IsHub: true } ? hub : asset).ToList();
                var buildings = new BuildingWindows(_stage.Panel.Windows, new ContentAssetIndex(catalog));
                LogAssert.Expect(LogType.Warning, new Regex("no shop"));

                buildings.Open(BuildingKind.Shop);
                buildings.Open(BuildingKind.Shop);
                _stage.Refresh();

                Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Shop), Is.False);
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                Object.DestroyImmediate(hub);
                Object.DestroyImmediate(catalog);
            }
        }

        /// <summary>Decision 21: only the chosen category's goods, in the goods' order, from the top; the list, its count and the total stay.</summary>
        [Test]
        public void Filter_Buy_ShowsOnlyTheCategory_InOrder_FromTheTop_ListCountAndTotalUntouched()
        {
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            string total = shop.Total.text;
            string count = shop.ListCount.text;

            Filter(shop, ItemCategory.Weapons);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "iron_sword")));
            Filter(shop, ItemCategory.Armor);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("wooden_shield", "leather_cap", "iron_helmet")));
            Filter(shop, ItemCategory.ScrollsAndBooks);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("weapon_scroll", "stable_weapon_scroll", "armor_scroll", "rare_spellbook")));
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(0));

            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 1) }), "the consumable stays listed");
            Assert.That((shop.Total.text, shop.ListCount.text), Is.EqualTo((total, count)));
            Assert.That(Sent.Buys, Is.Empty);
            Filter(shop, ItemCategory.All);
            Assert.That(Goods(shop), Has.Length.EqualTo(10));
        }

        /// <summary>M4d Review Focus 1: a right click under a filter or a search lists the good drawn under the pointer.</summary>
        [Test]
        public void Filter_Buy_RightClickListsTheGoodUnderThePointer()
        {
            var shop = _stage.OpenShop();
            Filter(shop, ItemCategory.Armor);

            _stage.RightClick(Goods(shop)[1]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("leather_cap"), 1) }));

            Find(shop, "helm");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_helmet")));
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("leather_cap"), 1), (Item("iron_helmet"), 1) }));
        }

        /// <summary>M4d Review Focus 1: through StashOrder.IndexAt, a right click lists the stash item drawn under the pointer; a new filter starts at the top.</summary>
        [Test]
        public void Filter_Sell_RightClickListsTheItemUnderThePointer()
        {
            for (int i = 0; i < 80; i++)
            {
                Sim.Put(_stage.Stash, i, i % 2 == 0 ? "rat_tail" : "iron_sword", 1);
            }

            Sim.Put(_stage.Stash, 80, "rusty_sword", 1);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            ScrollRows(shop, 3);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(3), "precondition");

            Filter(shop, ItemCategory.Weapons);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(0), "from its top");
            Assert.That(Ids(Goods(shop)).Distinct(), Is.EquivalentTo(Items("rusty_sword", "iron_sword")), "weapons only");
            Assert.That(Goods(shop)[0].Item.Id, Is.EqualTo(Item("rusty_sword")), "rank 0 first");
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rusty_sword"), 1) }));

            _stage.Click(shop.Confirm);
            Assert.That(Sent.Sells.Single().Lines.Select(line => line.Slot), Is.EqualTo(new[] { 80 }));
        }

        /// <summary>Decision 21: only a new category shows the grid from its top; the chosen one clicked again keeps the scroll.</summary>
        [Test]
        public void Filter_SameCategoryAgain_KeepsTheScroll()
        {
            for (int i = 0; i < 80; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            Filter(shop, ItemCategory.Weapons);
            ScrollRows(shop, 3);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(3), "precondition");

            Filter(shop, ItemCategory.Weapons);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(3), "the same category again");
            Filter(shop, ItemCategory.All);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(0), "a new one from the top");
        }

        /// <summary>M4d Review Focus 1: the goods' tooltip names the item under the pointer, on Buy and on Sell.</summary>
        [Test]
        public void Filter_GoodsTooltip_NamesTheItemUnderThePointer_BuyAndSell()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 3);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Put(_stage.Stash, 2, "iron_ore", 2);
            var shop = _stage.OpenShop();

            Filter(shop, ItemCategory.Armor);
            _stage.Hover(Goods(shop)[0]);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Wooden shield"));
            Find(shop, "cap");
            _stage.Hover(Goods(shop)[0]);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Leather cap"));

            ShowTab(shop, ShopTab.Sell);
            Filter(shop, ItemCategory.Other);
            _stage.Hover(Goods(shop)[0]);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Rat tail"));
            Filter(shop, ItemCategory.Materials);
            _stage.Hover(Goods(shop)[0]);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Iron ore"));
        }

        /// <summary>M4d Review Focus 1: a goods change under a filter makes the shown goods again.</summary>
        [Test]
        public void Filter_Buy_GoodsChanged_ShownListMadeAgain()
        {
            var shop = _stage.OpenShop();
            Filter(shop, ItemCategory.Weapons);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "iron_sword")), "precondition");
            var definitions = new TestContent().Create();
            definitions.Shops.Single(store => store.Key == "general_store").Items.Remove("rusty_sword");
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                _stage.Refresh();

                Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")));
                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
                Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }));
            }
            finally
            {
                Sim.SetSingleton(old);
            }
        }

        [Test]
        public void Filter_Sell_AndSearch_BothApply()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rusty_sword", 1);
            Sim.Put(_stage.Stash, 2, "rat_tail", 2);
            Sim.Put(_stage.Stash, 3, "iron_ore", 2);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);

            Find(shop, "iron");
            Assert.That(Ids(Goods(shop)), Is.EquivalentTo(Items("iron_sword", "iron_ore")));
            Filter(shop, ItemCategory.Weapons);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")));
            Filter(shop, ItemCategory.Materials);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_ore")));
            Filter(shop, ItemCategory.Other);
            Assert.That(Goods(shop), Is.Empty);
            Find(shop, "");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rat_tail")));
        }

        /// <summary>Decision 24: on Buy too, an item shows when it is in the category and its name contains the text.</summary>
        [Test]
        public void Filter_Buy_AndSearch_BothApply()
        {
            var shop = _stage.OpenShop();

            Filter(shop, ItemCategory.Weapons);
            Find(shop, "iron");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")));
            Filter(shop, ItemCategory.Armor);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_helmet")));
            Filter(shop, ItemCategory.All);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword", "iron_helmet")));
        }

        /// <summary>Decision 24: the shop's goods searched by name, case ignored, a substring, in the goods' order, from the top; the list untouched.</summary>
        [Test]
        public void Search_Buy_FiltersGoodsByName()
        {
            var shop = _stage.OpenShop();
            Assert.That(shop.Search.gameObject.activeInHierarchy, Is.True, "Buy has the field");
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            string total = shop.Total.text;

            Find(shop, "SWORD");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "iron_sword")));
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(0));
            Find(shop, "sword");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "iron_sword")), "case ignored");
            Find(shop, "ust");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword")), "a substring");
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 1) }));
            Assert.That((shop.Total.text, shop.ListCount.text), Is.EqualTo((total, $"1/{ListSlots}")));

            Find(shop, "");
            Assert.That(Goods(shop), Has.Length.EqualTo(10), "cleared: every good");
        }

        /// <summary>Decision 24: each tab keeps its own search text; a switch shows it in the field and runs no search.</summary>
        [Test]
        public void Search_PerTab_KeepsOwnText()
        {
            Sim.Put(_stage.Stash, 0, "iron_ore", 2);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Put(_stage.Stash, 2, "rat_tail", 2);
            Sim.Sell(2, "rat_tail");
            var shop = _stage.OpenShop();
            var order = _stage.Panel.StashOrder;

            Find(shop, "sword");
            ShowTab(shop, ShopTab.Sell);
            Assert.That(shop.Search.Text, Is.Empty, "Sell's own, empty");
            Assert.That(Goods(shop), Has.Length.EqualTo(2));
            Find(shop, "ore");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_ore")));

            ShowTab(shop, ShopTab.Buy);
            Assert.That(shop.Search.Text, Is.EqualTo("sword"));
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "iron_sword")));
            Assert.That(order.Search, Is.EqualTo("ore"), "Sell's search untouched");
            uint version = order.Version;
            ShowTab(shop, ShopTab.Sell);
            Assert.That(shop.Search.Text, Is.EqualTo("ore"));
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_ore")));
            Assert.That(order.Version, Is.EqualTo(version), "the switch ran no search");

            ShowTab(shop, ShopTab.Buyback);
            Assert.That(shop.Search.gameObject.activeInHierarchy, Is.False, "Buyback has none");
            Assert.That(Goods(shop), Has.Length.EqualTo(1));
        }

        /// <summary>
        /// Decision 24's cost: a text change remakes the shown goods once; steady frames redraw nothing (a view emptied by
        /// hand stays empty) and allocate nothing once warm.
        /// </summary>
        [Test]
        public void Search_Buy_SteadyFrames_RemakeNothing_NoAllocation()
        {
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            float now = 1000f;
            TestDelegate type = () =>
            {
                shop.Search.Changed!("sword");
                window.Refresh(now += 0.05f);
                shop.Search.Changed!("iron");
                window.Refresh(now += 0.05f);
            };
            type();
            type();

            Assert.That(type, Is.Not.AllocatingGCMemory(), "a search change, warm");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword", "iron_helmet")));
            Assert.That(() =>
            {
                for (int i = 0; i < 30; i++)
                {
                    window.Refresh(now += 0.05f);
                }
            }, Is.Not.AllocatingGCMemory(), "steady");
            shop.Goods.ViewAt(0).Forget();
            window.Refresh(now += 0.05f);
            Assert.That(shop.Goods.ViewAt(0).Item.IsNone, Is.True, "a steady frame draws nothing again");
            shop.Search.Changed!("helm");
            window.Refresh(now += 0.05f);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_helmet")), "a change draws");
        }

        /// <summary>M4d Review Focus 2: a listed item the filter or the search hides stays listed and goes with the deal.</summary>
        [Test]
        public void Filter_ListedItemOutsideCategory_StaysListed_SentWithTheDeal()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 3);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            Filter(shop, ItemCategory.Weapons);
            _stage.RightClick(Goods(shop)[0]);
            Find(shop, "iron");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")), "the rusty sword hidden by the search");
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rage_potion"), 1), (Item("rusty_sword"), 1) }));
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buys.Single().Lines.Select(line => line.ItemId), Is.EqualTo(Items("rage_potion", "rusty_sword")));

            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            Filter(shop, ItemCategory.Weapons);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")));
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 1) }));
            _stage.Click(shop.Confirm);
            Assert.That(Sent.Sells.Single().Lines.Select(line => line.Slot), Is.EqualTo(new[] { 0 }));
        }

        /// <summary>M4d Review Focus 2: a listed item the filter hides still drops out when its slot changes, said once on the window's line.</summary>
        [Test]
        public void Filter_ListedItemOutsideCategory_SlotChanged_LineDrops_SaidOnce()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            Filter(shop, ItemCategory.Weapons);

            Sim.Put(_stage.Stash, 0, "iron_ore", 1);
            _stage.Tick();

            Assert.That(Listed(shop), Is.Empty);
            Assert.That(shop.Message.text, Is.EqualTo(ListChanged));
            Assert.That(_stage.Rejections.Reasons, Has.No.Member(ListChanged), "the window's own");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")));
        }

        /// <summary>M4d Review Focus 4: each tab keeps its own filter; a switch redraws the shared grid with it.</summary>
        [Test]
        public void Filter_SwitchTabAndBack_KeepsOwnFilter_GridRedrawn()
        {
            Sim.Put(_stage.Stash, 0, "copper_ring", 1);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Put(_stage.Stash, 2, "rat_tail", 2);
            var shop = _stage.OpenShop();

            Filter(shop, ItemCategory.Weapons);
            ShowTab(shop, ShopTab.Sell);
            Assert.That(FilterTab(shop, ItemCategory.All).IsChosen, Is.True, "Sell on All");
            Assert.That(shop.FilterLabel.text, Is.EqualTo("All"));
            Assert.That(Goods(shop), Has.Length.EqualTo(3));
            Filter(shop, ItemCategory.Jewelry);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("copper_ring")));

            ShowTab(shop, ShopTab.Buy);
            Assert.That(FilterTab(shop, ItemCategory.Weapons).IsChosen, Is.True);
            Assert.That(FilterTab(shop, ItemCategory.Jewelry).IsChosen, Is.False);
            Assert.That(shop.FilterLabel.text, Is.EqualTo("Weapons"));
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("rusty_sword", "iron_sword")));
            ShowTab(shop, ShopTab.Sell);
            Assert.That(FilterTab(shop, ItemCategory.Jewelry).IsChosen, Is.True);
            Assert.That(shop.FilterLabel.text, Is.EqualTo("Jewelry"));
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("copper_ring")));
        }

        [Test]
        public void Filter_Buyback_RowHidden_NoTabTakesAClick()
        {
            Sim.Put(_stage.Stash, 0, "iron_ore", 2);
            Sim.Sell(0, "iron_ore");
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Buyback);

            Assert.That(shop.FilterRow.gameObject.activeInHierarchy, Is.False);
            Filter(shop, ItemCategory.Weapons);
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_ore")));
            ShowTab(shop, ShopTab.Buy);
            Assert.That(FilterTab(shop, ItemCategory.All).IsChosen, Is.True, "Buy's filter untouched");
            Assert.That(Goods(shop), Has.Length.EqualTo(10));
        }

        /// <summary>Decision 21: the filter and the search work while a tab waits; its list stays frozen.</summary>
        [Test]
        public void Filter_WhileWaiting_Changes_ListStaysFrozen()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 3);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "iron_sword"));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            _stage.Refresh();

            Filter(shop, ItemCategory.Armor);
            Find(shop, "cap");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("leather_cap")));
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("iron_sword"), 1) }), "Buy frozen");
            Assert.That(shop.Confirm.interactable, Is.False);

            ShowTab(shop, ShopTab.Sell);
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            _stage.Click(shop.Confirm);
            _stage.Refresh();
            Filter(shop, ItemCategory.Weapons);
            Find(shop, "iron");
            Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")));
            _stage.RightClick(Goods(shop)[0]);
            _stage.Refresh();
            Assert.That(Listed(shop), Is.EqualTo(new[] { (Item("rat_tail"), 1) }), "Sell frozen");
            Assert.That((Sent.Buys.Count, Sent.Sells.Count), Is.EqualTo((1, 1)));
        }

        /// <summary>Decision 20: a filter click while the search is typed in releases the field, its text kept, on Buy and Sell.</summary>
        [Test]
        public void Filter_ClickWhileSearchFocused_ReleasesTheField_KeepsItsText()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            var shop = _stage.OpenShop();
            var input = Input();
            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell })
            {
                ShowTab(shop, tab);
                input.Focus(shop.Search.Field);
                shop.Search.Field.text = "s";
                Assert.That(EventSystem.current.currentSelectedGameObject, Is.SameAs(shop.Search.Field.gameObject), $"{tab}: precondition");

                Filter(shop, ItemCategory.Weapons);

                Assert.That(EventSystem.current.currentSelectedGameObject == shop.Search.Field.gameObject, Is.False, $"{tab}: released");
                Assert.That(shop.Search.Text, Is.EqualTo("s"), tab.ToString());
                Assert.That(FilterTab(shop, ItemCategory.Weapons).IsChosen, Is.True, tab.ToString());
            }
        }

        /// <summary>Decision 21's order of the empty texts, the first that holds, on Buy and Sell.</summary>
        [Test]
        public void Filter_EmptyTexts_FirstThatHolds()
        {
            var shop = _stage.OpenShop();
            Filter(shop, ItemCategory.Jewelry);
            Assert.That(Shown(shop), Is.EqualTo("Nothing in this category."));
            Find(shop, "zzz");
            Assert.That(Shown(shop), Is.EqualTo("Nothing found."), "the category empty too");
            Filter(shop, ItemCategory.All);
            Assert.That(Shown(shop), Is.EqualTo("Nothing found."));
            Find(shop, "");
            Assert.That(Shown(shop), Is.Empty);

            ShowTab(shop, ShopTab.Sell);
            Filter(shop, ItemCategory.Weapons);
            Assert.That(Shown(shop), Is.EqualTo("The stash is empty."));
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            _stage.Tick();
            ShiftRightClick(GoodOfSlot(shop, 1));
            _stage.Refresh();
            Assert.That(Shown(shop), Is.EqualTo("Everything is in the list."));
            Filter(shop, ItemCategory.Jewelry);
            Assert.That(Shown(shop), Is.EqualTo("Nothing in this category."), "the sword listed is no jewel");
            Find(shop, "zzz");
            Assert.That(Shown(shop), Is.EqualTo("Nothing found."));
            Filter(shop, ItemCategory.Weapons);
            Assert.That(Shown(shop), Is.EqualTo("Nothing found."), "a search first");

            ShowTab(shop, ShopTab.Buy);
            var definitions = new TestContent().Create();
            definitions.Shops.Single(store => store.Key == "general_store").Items.Clear();
            var old = Sim.GetSingleton<ContentDatabase>();
            using var blob = new ContentBlobBuilder().Build(definitions);
            Sim.SetSingleton(new ContentDatabase { Blob = blob });
            try
            {
                Find(shop, "zzz");
                Filter(shop, ItemCategory.Jewelry);
                Assert.That(Shown(shop), Is.EqualTo("Nothing for sale."), "no goods at all first");
            }
            finally
            {
                Sim.SetSingleton(old);
            }
        }

        /// <summary>Decision 21: a card open on the left grid closes when its slot then shows another item.</summary>
        [Test]
        public void Filter_CardClosesWhenItsSlotShowsAnotherItem()
        {
            var shop = _stage.OpenShop();
            _stage.Click(Goods(shop)[0]);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "precondition");

            Filter(shop, ItemCategory.Armor);

            Assert.That(Goods(shop)[0].Item.Id, Is.EqualTo(Item("wooden_shield")));
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
        }

        /// <summary>Decision 21: Reset clears only the list; the filter and the search stay, on Buy and Sell.</summary>
        [Test]
        public void Reset_KeepsFilterAndSearch()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 2);
            var shop = _stage.OpenShop();
            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell })
            {
                ShowTab(shop, tab);
                Filter(shop, ItemCategory.Weapons);
                Find(shop, "iron");
                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
                Assert.That(Listed(shop), Has.Length.EqualTo(1), $"{tab}: precondition");

                _stage.Click(shop.Reset);
                _stage.Refresh();

                Assert.That(Listed(shop), Is.Empty, tab.ToString());
                Assert.That(FilterTab(shop, ItemCategory.Weapons).IsChosen, Is.True, tab.ToString());
                Assert.That(shop.Search.Text, Is.EqualTo("iron"), tab.ToString());
                Assert.That(Ids(Goods(shop)), Is.EqualTo(Items("iron_sword")), tab.ToString());
            }
        }

        /// <summary>Decision 27: a new line below the shown rows scrolls the list by the fewest rows; a Buy stack's spill shows its last new line.</summary>
        [Test]
        public void Pick_NewLineBelowShownRows_ListScrollsToShowIt()
        {
            UseShippedCapacity();
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            for (int line = 1; line < 28; line++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(0), "28 lines fit the shown rows");
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(1), "the 29th line's row brought in");
            Assert.That(LineView(shop, 28).Item.Id, Is.EqualTo(Item("rusty_sword")));
            for (int line = 29; line < 35; line++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(2));
            ScrollList(shop, 0);
            Assert.That(shop.List.FirstRow, Is.EqualTo(0), "precondition: back at the top");

            // 19 potions fill the first line, the 20th spills into a new last line.
            ShiftRightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "the spill's last new line shown");
            Assert.That((LineView(shop, 35).Item.Id, LineView(shop, 35).Slot.Count.enabled), Is.EqualTo((Item("rage_potion"), false)), "one potion there");
        }

        /// <summary>Decision 27: a unit joining a listed line above the shown rows scrolls up to it.</summary>
        [Test]
        public void Pick_UnitOntoListedLineAboveShownRows_ScrollsUpToIt()
        {
            UseShippedCapacity();
            var shop = _stage.OpenShop();
            _stage.RightClick(GoodOf(shop, "rage_potion"));
            for (int line = 1; line < 35; line++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "precondition: scrolled to the last line");

            _stage.RightClick(GoodOf(shop, "rage_potion"));
            _stage.Refresh();

            Assert.That(shop.List.FirstRow, Is.EqualTo(0));
            Assert.That(LineView(shop, 0).Slot.Count.text, Is.EqualTo("2"));
        }

        /// <summary>Review Focus 5 for M4e: a pick that changed nothing ("The list is full.", a dimmed item) and a return don't move the list.</summary>
        [Test]
        public void Pick_Refused_OrReturn_DoesNotScroll()
        {
            Config.ShopListCapacity = 40;
            Sim.Put(_stage.Stash, 0, "rat_tail", 2, isLocked: true);
            for (int i = 1; i <= 33; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            for (int line = 0; line < 40; line++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(3), "precondition: full, scrolled to its end");
            ScrollList(shop, 0);
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();
            Assert.That(shop.Message.text, Is.EqualTo("The list is full."));
            Assert.That((shop.List.FirstRow, shop.ListContent.anchoredPosition.y), Is.EqualTo((0, 0f)), "full: not moved");
            _stage.RightClick(LineView(shop, 1));
            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo("39/40"), "precondition: one taken back");
            Assert.That(shop.List.FirstRow, Is.EqualTo(0), "a return: not moved");

            ShowTab(shop, ShopTab.Sell);
            for (int i = 1; i <= 33; i++)
            {
                _stage.RightClick(GoodOfSlot(shop, i));
                _stage.Refresh();
            }

            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "precondition: scrolled to the last line");
            ScrollList(shop, 0);
            _stage.RightClick(GoodOfSlot(shop, 0));
            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo("33/40"), "the locked tail listed nothing");
            Assert.That(shop.List.FirstRow, Is.EqualTo(0), "a dimmed item: not moved");
        }

        /// <summary>Review Focus 1 for M4e: on a scrolled list a right click returns the line under the pointer, Shift the whole line.</summary>
        [Test]
        public void List_Scrolled_RightClickReturnsTheLineUnderThePointer_ShiftRightWholeLine()
        {
            UseShippedCapacity();
            var shop = _stage.OpenShop();
            ListCycle(shop, 34);
            for (int i = 0; i < 5; i++)
            {
                _stage.RightClick(GoodOf(shop, "rage_potion"));
            }

            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "precondition: scrolled");

            _stage.RightClick(LineView(shop, 34));
            _stage.Refresh();
            ShiftRightClick(LineView(shop, 30));
            _stage.Refresh();
            _stage.Click(shop.Confirm);

            var expected = Enumerable.Range(0, 34).Where(line => line != 30).Select(line => (Item(Cycle[line % Cycle.Length]), 1)).Append((Item("rage_potion"), 4));
            Assert.That(Sent.Buys.Single().Lines.Select(line => (line.ItemId, line.Count)), Is.EqualTo(expected));
        }

        /// <summary>
        /// Review Focus 1 for M4e: the tooltip and the card of a scrolled list's slot are its line's; the wheel under a still
        /// pointer rebinds the tooltip to the new line, and the card closes when its slot shows another line.
        /// </summary>
        [Test]
        public void List_Scrolled_TooltipAndCardAreTheLineUnderThePointer_CardClosesWhenItsSlotShowsAnotherLine()
        {
            UseShippedCapacity();
            var shop = _stage.OpenShop();
            ListCycle(shop, 35);
            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "precondition: scrolled");
            var view = LineView(shop, 31);

            _stage.Hover(view);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Wooden shield"), "line 31");
            TurnList(shop, 1);
            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(1), "precondition: a row up");
            Assert.That(Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(Tooltip.Name.text, Is.EqualTo("Leather cap"), "line 27, now under the pointer");

            _stage.Click(view);
            Assert.That(_stage.Parts.Card.IsOpen, Is.True, "precondition");
            Assert.That(_stage.Parts.Card.Box.Name.text, Is.EqualTo("Leather cap"));
            TurnList(shop, -1);
            _stage.Refresh();
            Assert.That(shop.List.PlaceOf(shop.List.Views.ToList().IndexOf(view)), Is.EqualTo(31), "precondition: the slot shows line 31 again");
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
        }

        /// <summary>Decisions 15 and 27: while the tab waits for its deal's answer the wheel and the thumb still scroll; right clicks and the buttons stay frozen.</summary>
        [Test]
        public void List_WaitingForTheAnswer_WheelAndThumbStillScroll_RightClicksAndButtonsFrozen()
        {
            UseShippedCapacity();
            var shop = _stage.OpenShop();
            ListCycle(shop, 35);
            _stage.Click(shop.Confirm);
            _stage.Refresh();
            Assert.That(Sent.Buys, Has.Count.EqualTo(1), "precondition: waiting");
            Assert.That(shop.List.FirstRow, Is.EqualTo(2));

            TurnList(shop, 1);
            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(1), "the wheel");
            var bar = shop.ListScroll.verticalScrollbar;
            bar.value = 0.5f;
            bar.value = 1f;
            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(0), "the thumb to the top");
            bar.value = 0f;
            _stage.Refresh();
            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "and to the end");

            _stage.RightClick(LineView(shop, 30));
            ShiftRightClick(LineView(shop, 31));
            _stage.RightClick(GoodOf(shop, "rusty_sword"));
            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo("35/100"), "frozen");
            Assert.That((shop.Confirm.interactable, shop.Reset.interactable), Is.EqualTo((false, false)));
        }

        /// <summary>Review Focus 2 for M4e: a list that shrinks while scrolled (a dropped line, a return, Reset, a done deal) shows its last full screen.</summary>
        [Test]
        public void List_ShrinksWhileScrolled_LastFullScreen()
        {
            UseShippedCapacity();
            for (int i = 0; i < 40; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            for (int i = 0; i < 40; i++)
            {
                _stage.RightClick(GoodOfSlot(shop, i));
                _stage.Refresh();
            }

            // 40 lines and the next one's row: 44 places, 11 rows, the last screen from row 4.
            ScrollList(shop, 20);
            Assert.That(shop.List.FirstRow, Is.EqualTo(4), "precondition: the last screen");
            for (int i = 36; i < 40; i++)
            {
                Sim.Put(_stage.Stash, i, "rat_tail", 1);
            }

            _stage.Tick();
            Assert.That(shop.ListCount.text, Is.EqualTo("36/100"), "precondition: four dropped");
            AssertLastFullScreen(shop, 40, "dropped");
            _stage.Click(shop.Reset);
            _stage.Refresh();
            AssertLastFullScreen(shop, 28, "Reset");

            ShowTab(shop, ShopTab.Buy);
            for (int line = 0; line < 40; line++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            ScrollList(shop, 20);
            Assert.That(shop.List.FirstRow, Is.EqualTo(4), "precondition: the last screen");
            _stage.RightClick(LineView(shop, 39));
            _stage.Refresh();
            AssertLastFullScreen(shop, 40, "a return");
            _stage.Click(shop.Confirm);
            Deliver();
            AssertLastFullScreen(shop, 28, "a done deal");
            Assert.That(shop.ListContent.anchoredPosition.y, Is.EqualTo(0f));
        }

        /// <summary>Decision 27 (question (d)): a tab switch shows the list from its top; the tab keeps its lines.</summary>
        [Test]
        public void TabSwitch_ListFromItsTop_KeepsItsLines()
        {
            UseShippedCapacity();
            var shop = _stage.OpenShop();
            ListCycle(shop, 35);
            Assert.That(shop.List.FirstRow, Is.EqualTo(2), "precondition: scrolled");

            ShowTab(shop, ShopTab.Sell);
            Assert.That((shop.List.FirstRow, shop.ListContent.anchoredPosition.y), Is.EqualTo((0, 0f)), "Sell from its top");
            ShowTab(shop, ShopTab.Buy);

            Assert.That((shop.List.FirstRow, shop.ListContent.anchoredPosition.y), Is.EqualTo((0, 0f)), "Buy from its top");
            Assert.That(shop.ListCount.text, Is.EqualTo("35/100"), "its lines kept");
            Assert.That(LineView(shop, 0).Item.Id, Is.EqualTo(Item(Cycle[0])));
        }

        /// <summary>Decisions 25 and 29: a list of ShopListCapacity lines confirmed is one deal with every line.</summary>
        [Test]
        public void Buy_HundredLines_Confirm_OneDealWithEveryLine()
        {
            int capacity = UseShippedCapacity();
            var shop = _stage.OpenShop();
            for (int line = 0; line < capacity; line++)
            {
                _stage.RightClick(GoodOf(shop, "rusty_sword"));
            }

            _stage.Refresh();
            Assert.That(shop.ListCount.text, Is.EqualTo($"{capacity}/{capacity}"));

            _stage.Click(shop.Confirm);
            Assert.That(Sent.Buys.Single().Lines.Select(line => (line.ItemId, line.Count)), Is.EqualTo(Enumerable.Repeat((Item("rusty_sword"), 1), capacity)));
            Deliver();
            Assert.That(Listed(shop), Is.Empty, "done: cleared");
            Assert.That(Enumerable.Range(0, capacity).Count(slot => Sim.SeenStack(_stage.Stash, slot).ItemId == Item("rusty_sword")), Is.EqualTo(capacity));
        }

        /// <summary>The shipped list capacity for a long-list test, from the asset; the stage's is ListSlots.</summary>
        private int UseShippedCapacity()
        {
            Config.ShopListCapacity = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath).ShopListCapacity;
            return Config.ShopListCapacity;
        }

        /// <summary>Lines of the Buy tab, one good each, in <see cref="Cycle"/>'s order, and a frame.</summary>
        private void ListCycle(ShopView shop, int lines)
        {
            for (int line = 0; line < lines; line++)
            {
                _stage.RightClick(GoodOf(shop, Cycle[line % Cycle.Length]));
            }

            _stage.Refresh();
        }

        /// <summary>The list's slot showing a line now.</summary>
        private ItemSlotView LineView(ShopView shop, int line)
        {
            for (int view = 0; view < shop.List.ViewCount; view++)
            {
                if (shop.List.PlaceOf(view) == line)
                {
                    return shop.List.ViewAt(view);
                }
            }

            throw new AssertionException($"No slot shows line {line}.");
        }

        private void ScrollList(ShopView shop, int rows)
        {
            shop.ListContent.anchoredPosition = new Vector2(0f, rows * shop.Pitch);
            _stage.Refresh();
        }

        /// <summary>The wheel turned over the list by whole rows; up for a positive count.</summary>
        private void TurnList(ShopView shop, int rows)
        {
            float turn = rows * shop.Pitch / shop.ListScroll.scrollSensitivity;
            ExecuteEvents.Execute(shop.ListScroll.gameObject, new PointerEventData(null) { scrollDelta = new Vector2(0f, turn) }, ExecuteEvents.scrollHandler);
        }

        /// <summary>The list's last full screen for its places: no empty row under its last, every shown slot a place.</summary>
        private void AssertLastFullScreen(ShopView shop, int places, string message)
        {
            int rows = places / Config.ShopListColumns;
            int first = System.Math.Max(rows - Config.ShopListRows, 0);
            Assert.That(shop.List.FirstRow, Is.EqualTo(first), message);
            Assert.That(shop.ListContent.anchoredPosition.y, Is.EqualTo(first * shop.Pitch), $"{message}: the content there");
            var shown = Enumerable.Range(0, shop.List.ViewCount).Select(shop.List.PlaceOf).Where(place => place >= 0).ToList();
            Assert.That(shown, Is.EquivalentTo(Enumerable.Range(first * Config.ShopListColumns, System.Math.Min(places, shop.List.ViewCount))), $"{message}: every slot a place");
        }

        private ContentId Item(string key)
        {
            return new ContentId(key);
        }

        private ContentId[] Items(params string[] keys)
        {
            return keys.Select(Item).ToArray();
        }

        private string Grouped(long value)
        {
            return value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>The tooltip's lines under the name.</summary>
        private string[] Lines()
        {
            return default(DrawnText).Of(Tooltip.Description).Split('\n');
        }

        private ContentId[] Ids(IEnumerable<ItemSlotView> slots)
        {
            return slots.Select(slot => slot.Item.Id).ToArray();
        }

        /// <summary>The left grid's slots shown now, in their places' order.</summary>
        private ItemSlotView[] Goods(ShopView shop)
        {
            return Enumerable.Range(0, shop.Goods.ViewCount).Where(view => shop.Goods.PlaceOf(view) >= 0).OrderBy(shop.Goods.PlaceOf).Select(shop.Goods.ViewAt).ToArray();
        }

        /// <summary>The list's slots holding a line, in the lines' order.</summary>
        private ItemSlotView[] ListSlotsShown(ShopView shop)
        {
            return Enumerable.Range(0, shop.List.ViewCount).Where(view => shop.List.PlaceOf(view) >= 0 && !shop.List.ViewAt(view).Item.IsNone).OrderBy(shop.List.PlaceOf).Select(shop.List.ViewAt).ToArray();
        }

        /// <summary>The list's lines as drawn: item and count.</summary>
        private (ContentId Item, int Count)[] Listed(ShopView shop)
        {
            return ListSlotsShown(shop).Select(slot => (slot.Item.Id, slot.Slot.Count.enabled ? int.Parse(slot.Slot.Count.text) : 1)).ToArray();
        }

        private int DrawnListSlots(ShopView shop)
        {
            return shop.List.Views.Count(view => view.gameObject.activeSelf);
        }

        /// <summary>The good's slot, scrolled to it if it is not shown.</summary>
        private ItemSlotView GoodOf(ShopView shop, string itemKey)
        {
            for (int first = 0; first < 200; first++)
            {
                var slot = Goods(shop).FirstOrDefault(shown => shown.Item.Id == Item(itemKey));
                if (slot != null)
                {
                    return slot;
                }

                ScrollRows(shop, first + 1);
            }

            throw new AssertionException($"No slot shows {itemKey}.");
        }

        /// <summary>The Sell tab's slot showing a stash slot now.</summary>
        private ItemSlotView GoodOfSlot(ShopView shop, int stashSlot)
        {
            var stash = _stage.Panel.Stash.Snapshot.Value;
            var order = _stage.Panel.StashOrder;
            for (int view = 0; view < shop.Goods.ViewCount; view++)
            {
                int place = shop.Goods.PlaceOf(view);
                if (place >= 0 && stash.Slots[order.IndexAt(place)] == stashSlot)
                {
                    return shop.Goods.ViewAt(view);
                }
            }

            throw new AssertionException($"No slot shows stash slot {stashSlot}.");
        }

        private EditModeInput Input()
        {
            if (_input == null)
            {
                _input = new EditModeInput();
                _stage.Panel.Controls.Start();
            }

            return _input;
        }

        /// <summary>A right click with Shift held, as the input system sees it.</summary>
        private void ShiftRightClick(ItemSlotView slot)
        {
            var input = Input();
            input.Press(Key.LeftShift);
            _stage.RightClick(slot);
            input.Release();
        }

        private void ShowTab(ShopView shop, ShopTab tab)
        {
            _stage.Click(shop.Tabs[(int)tab]);
            _stage.Refresh();
        }

        /// <summary>A click on the category's filter tab, and a frame.</summary>
        private void Filter(ShopView shop, ItemCategory category)
        {
            _stage.Click(FilterTab(shop, category));
            _stage.Refresh();
        }

        private ChoiceButton FilterTab(ShopView shop, ItemCategory category)
        {
            var row = _stage.Panel.ItemCategories.Row;
            for (int i = 0; i < row.Count; i++)
            {
                if (row[i] == category)
                {
                    return shop.Filters[i];
                }
            }

            throw new AssertionException($"No tab for {category}.");
        }

        /// <summary>Typed into the shown tab's search field, and a frame.</summary>
        private void Find(ShopView shop, string text)
        {
            shop.Search.Field.text = text;
            _stage.Refresh();
        }

        /// <summary>The left grid's empty text while shown; empty while hidden.</summary>
        private string Shown(ShopView shop)
        {
            return shop.Empty.gameObject.activeSelf ? shop.Empty.text : "";
        }

        private void ScrollRows(ShopView shop, int rows)
        {
            var content = shop.Scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, rows * shop.Pitch);
            _stage.Refresh();
        }

        /// <summary>Three sales sold and all three listed on the Buyback tab.</summary>
        private void ListThreeSales(out ShopView shop)
        {
            for (int i = 0; i < 3; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            for (int i = 0; i < 3; i++)
            {
                Sim.Sell(i, "iron_sword");
            }

            shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Buyback);
            for (int i = 0; i < 3; i++)
            {
                _stage.RightClick(Goods(shop)[0]);
                _stage.Refresh();
            }

            Assert.That(Listed(shop), Has.Length.EqualTo(3), "precondition");
        }

        private void SetBuybackCapacity(int capacity)
        {
            var rules = Sim.GetSingleton<EconomyRules>();
            rules.BuybackCapacity = capacity;
            Sim.SetSingleton(rules);
            _stage.Refresh();
        }

        /// <summary>The deals sent since the last delivery, as the simulation's tick handles them, then a frame.</summary>
        private void Deliver()
        {
            foreach (var buy in Sent.Buys.Skip(_deliveredBuys))
            {
                Sim.Queue(new BuyRequest { DealId = buy.DealId, ShopId = buy.ShopId, Target = buy.Target }, buy.Lines);
            }

            foreach (var sell in Sent.Sells.Skip(_deliveredSells))
            {
                Sim.Queue(new SellRequest { DealId = sell.DealId }, sell.Lines);
            }

            foreach (var buyback in Sent.Buybacks.Skip(_deliveredBuybacks))
            {
                Sim.Queue(new BuybackRequest { DealId = buyback.DealId }, buyback.Lines);
            }

            _deliveredBuys = Sent.Buys.Count;
            _deliveredSells = Sent.Sells.Count;
            _deliveredBuybacks = Sent.Buybacks.Count;
            Sim.Tick();
            _stage.Refresh();
        }

        private void Select(Entity character)
        {
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Selection.TrySelect(character), Is.True, "precondition: selectable");
            _stage.Refresh();
        }
    }
}
