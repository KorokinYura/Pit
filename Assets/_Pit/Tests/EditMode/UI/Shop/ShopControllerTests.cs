using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Shop;
using Pit.UI.Stash;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Shop
{
    /// <summary>
    /// What the player does in the shipped shop window (decision 13), and what it sends for it. The simulation's shop is the
    /// test content's general_store: rank 0 rusty_sword, wooden_shield, leather_cap; rank 1 iron_sword, iron_helmet; then
    /// rage_potion, the three scrolls and rare_spellbook.
    /// </summary>
    public sealed class ShopControllerTests
    {
        private const string SelectFirst = "Select a character in the village";

        private readonly ContentId _shop = new ContentId("general_store");
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingShopSender Sent => _stage.Panel.Shops;

        /// <summary>The sent buys, each a one-line deal in this task: (shop, item, count, target).</summary>
        private (ContentId ShopId, ContentId ItemId, int Count, ItemContainerRef Target)[] Bought => Sent.Buys.Select(buy => (buy.ShopId, buy.Lines.Single().ItemId, buy.Lines.Single().Count, buy.Target)).ToArray();

        /// <summary>The sent sales, each a one-line deal in this task: (slot, item, count).</summary>
        private (int Slot, ContentId ItemId, int Count)[] Sold => Sent.Sells.Select(sell => (sell.Lines.Single().Slot, sell.Lines.Single().ItemId, sell.Lines.Single().Count)).ToArray();

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
            try
            {
                // The wallet and the buyback list exist from the first tick.
                _stage.Tick();
                Sim.Gold = 100000;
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
            _stage.Dispose();
        }

        [Test]
        public void Buy_MainSlotGearByRankFromStartingRank_ThenOther_PricesFromRules()
        {
            var shop = _stage.OpenShop();

            Assert.That(shop.Tab, Is.EqualTo(ShopTab.Buy));
            Assert.That(Lines(shop).Select(line => line.Text), Is.EqualTo(new[]
            {
                "Rank 0", "Rusty sword", "Wooden shield", "Leather cap",
                "Rank 1", "Iron sword", "Iron helmet",
                "Other", "Rage potion", "Weapon scroll", "Stable weapon scroll", "Armor scroll", "Rare spellbook",
            }));
            var rules = Sim.GetSingleton<EconomyRules>();
            Assert.That(Lines(shop).Single(line => line.Id == Item("stable_weapon_scroll")).Price, Is.EqualTo(Grouped(rules.CalculateBuyPrice(3000, 1))));
            Assert.That(Lines(shop).Single(line => line.Id == Item("rusty_sword")).Price, Is.EqualTo("300"));
            Assert.That(Lines(shop).Single(line => line.Id == Item("rusty_sword")).Kind, Is.EqualTo("One-handed weapon, rank 0"));
        }

        [Test]
        public void Buy_IntoStash_ByDefault()
        {
            var shop = _stage.OpenShop();

            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"));
            _stage.Click(RowOf(shop, "rusty_sword").Button);

            Assert.That(Bought, Is.EqualTo(new[] { (_shop, Item("rusty_sword"), 1, _stage.Stash) }));
        }

        [Test]
        public void Buy_IntoSelectedHubCharacter_LineNamesIt_NoneSelectedOnlyStash()
        {
            var shop = _stage.OpenShop();
            Assert.That(shop.Into.interactable, Is.False, "nobody selected");
            _stage.Panel.Hover(shop.IntoTip);
            Assert.That(_stage.Parts.Tooltip.Name.text, Is.EqualTo(SelectFirst), "its tooltip says why");
            _stage.Panel.Leave(shop.IntoTip);
            _stage.Click(shop.Into);
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"));

            Select(_stage.Hero);
            Assert.That(shop.Into.interactable, Is.True);
            _stage.Click(shop.Into);
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Bran"));
            _stage.Click(RowOf(shop, "rusty_sword").Button);

            _stage.Click(shop.Into);
            _stage.Refresh();
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"), "toggled back");
            _stage.Click(RowOf(shop, "rusty_sword").Button);

            Assert.That(Bought, Is.EqualTo(new[] { (_shop, Item("rusty_sword"), 1, _stage.Bag), (_shop, Item("rusty_sword"), 1, _stage.Stash) }));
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
            _stage.Click(RowOf(shop, "rusty_sword").Button);

            Assert.That(Sent.Buys.Single().Target, Is.EqualTo(_stage.Stash));
        }

        [Test]
        public void Buy_Shift_WholeStack_OneForUnstackable_TooltipSaysSo()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            var shop = _stage.OpenShop();

            input.Press(Key.LeftShift);
            _stage.Click(RowOf(shop, "rage_potion").Button);
            _stage.Click(RowOf(shop, "rusty_sword").Button);
            input.Release();

            Assert.That(Bought.Select(buy => (buy.ItemId, buy.Count)), Is.EqualTo(new[] { (Item("rage_potion"), 20), (Item("rusty_sword"), 1) }));
            Assert.That(RowOf(shop, "rage_potion").ButtonTip, Does.Contain("Shift+click: a whole stack (20)"));
            Assert.That(RowOf(shop, "rusty_sword").ButtonTip, Does.Contain("Shift+click: a whole stack (1)"));
        }

        /// <summary>
        /// A whole stack the gold can't pay: its tooltip is in the warning color, as a short price is, with no markup (the
        /// tooltip's name is not rich text).
        /// </summary>
        [Test]
        public void Buy_ShiftStackGoldShort_TooltipWarns_NoMarkup()
        {
            Sim.Gold = 100;
            var shop = _stage.OpenShop();
            var config = _stage.Panel.Ui.Config;
            var row = RowOf(shop, "rage_potion");
            var name = _stage.Parts.Tooltip.Name;

            _stage.Panel.Hover(row.ButtonArea);
            Assert.That(name.text, Is.EqualTo("Shift+click: a whole stack (20), 1,000 gold"), "20 for 1,000 with 100 gold");
            Assert.That(name.color, Is.EqualTo(config.WarningColor));
            Sim.Gold = 1000;
            _stage.Refresh();
            Assert.That(name.text, Is.EqualTo("Shift+click: a whole stack (20), 1,000 gold"));
            Assert.That(name.color, Is.EqualTo(config.DigitColor), "the gold pays it");
        }

        /// <summary>Review Focus 1 for the shop: the price warns, the click still goes out, and the simulation's refusal shows.</summary>
        [Test]
        public void Buy_GoldShort_PriceWarningColor_SendsAndShowsRefusal()
        {
            Sim.Gold = 100;
            var shop = _stage.OpenShop();
            var config = _stage.Panel.Ui.Config;

            Assert.That(RowOf(shop, "rusty_sword").Price.color, Is.EqualTo(config.WarningColor), "300 for 100 gold");
            Assert.That(RowOf(shop, "rage_potion").Price.color, Is.EqualTo(config.DigitColor), "50 for 100 gold");
            _stage.Click(RowOf(shop, "rusty_sword").Button);
            Assert.That(Sent.Buys, Has.Count.EqualTo(1), "sent all the same");
            Handle(Sent.Buys[0]);

            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "Not enough gold." }));
            Assert.That(Sim.Gold, Is.EqualTo(100));

            Sim.Gold = 1000;
            _stage.Refresh();
            Assert.That(RowOf(shop, "rusty_sword").Price.color, Is.EqualTo(config.DigitColor), "the gold changed");
        }

        /// <summary>Review Focus 2 for M4b: two clicks in one frame are two requests; the simulation refuses what the gold can't pay.</summary>
        [Test]
        public void Buy_TwoClicksSameFrame_TwoRequests()
        {
            Sim.Gold = 400;
            var shop = _stage.OpenShop();

            _stage.Click(RowOf(shop, "rusty_sword").Button);
            _stage.Click(RowOf(shop, "rusty_sword").Button);

            Assert.That(Sent.Buys, Has.Count.EqualTo(2));
            foreach (var buy in Sent.Buys)
            {
                Sim.Queue(new BuyRequest { DealId = buy.DealId, ShopId = buy.ShopId, Target = buy.Target }, buy.Lines);
            }

            Sim.Tick();
            _stage.Refresh();
            Assert.That(Sim.Gold, Is.EqualTo(100), "one bought");
            Assert.That(_stage.Rejections.Reasons, Is.EqualTo(new[] { "Not enough gold." }));
        }

        [Test]
        public void Sell_ListsStashItems_LockedOrUnsellableOff_TooltipSaysWhy()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1, isLocked: true);
            Sim.Put(_stage.Stash, 2, "copper_ring", 1);
            var shop = _stage.OpenShop();

            ShowTab(shop, ShopTab.Sell);

            Assert.That(Shown(shop).Select(row => row.Item.Id), Is.EquivalentTo(new[] { Item("rat_tail"), Item("iron_sword"), Item("copper_ring") }));
            var tail = RowOf(shop, "rat_tail");
            Assert.That(tail.Button.interactable, Is.True);
            Assert.That(tail.Slot.Item.Id, Is.EqualTo(Item("rat_tail")));
            Assert.That(tail.Button.Label.text, Is.EqualTo("Sell"));
            var sword = RowOf(shop, "iron_sword");
            Assert.That(sword.Button.interactable, Is.False);
            Assert.That(sword.ButtonTip, Is.EqualTo("Locked."));
            Assert.That(sword.Slot.Slot.Lock.enabled, Is.True, "its padlock");
            var ring = RowOf(shop, "copper_ring");
            Assert.That(ring.Button.interactable, Is.False);
            Assert.That(ring.ButtonTip, Is.EqualTo("The shop doesn't buy this."));
            _stage.Click(sword.Button);
            _stage.Click(ring.Button);
            Assert.That(Sent.Sells, Is.Empty);
        }

        /// <summary>A sell line names the upgraded item the row showed, so a slot refilled by another one is refused.</summary>
        [Test]
        public void Sell_EnhancedItem_LineNamesItsInstance()
        {
            var instance = _stage.CreateInstance(3);
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, instance: instance);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);

            _stage.Click(RowOf(shop, "iron_sword").Button);

            Assert.That(Sent.Sells.Single().Lines.Single().Instance, Is.EqualTo(instance));
        }

        [Test]
        public void Sell_EnhancedItem_BasePrice()
        {
            var rules = Sim.GetSingleton<EconomyRules>();
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, instance: _stage.CreateInstance(3));
            var shop = _stage.OpenShop();

            ShowTab(shop, ShopTab.Sell);

            var row = RowOf(shop, "iron_sword");
            Assert.That(row.Name.text, Is.EqualTo("Iron sword +3"));
            Assert.That(row.Price.text, Is.EqualTo(Grouped(rules.CalculateSellPrice(1500, 1))));
        }

        [Test]
        public void Sell_Shift_WholeStack()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            // The stash grows slot by slot: rat_tail goes into its second.
            Sim.Put(_stage.Stash, 0, "wolf_pelt", 2);
            Sim.Put(_stage.Stash, 1, "rat_tail", 7);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);

            _stage.Click(RowOf(shop, "rat_tail").Button);
            input.Press(Key.LeftShift);
            _stage.Click(RowOf(shop, "rat_tail").Button);
            input.Release();

            Assert.That(Sold, Is.EqualTo(new[] { (1, Item("rat_tail"), 1), (1, Item("rat_tail"), 7) }), "Shift sends the stack's count");
            Assert.That(RowOf(shop, "rat_tail").ButtonTip, Does.Contain("Shift+click: the whole stack (7)"));
        }

        /// <summary>Review Focus 3: the Sell tab reads the stash only while it is shown.</summary>
        [Test]
        public void Sell_NotShown_StashNotRead()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var shop = _stage.OpenShop();
            uint version = _stage.Panel.Stash.Snapshot.Version;

            Sim.Put(_stage.Stash, 1, "wolf_pelt", 2);
            _stage.Tick();
            _stage.Refresh();
            Assert.That(_stage.Panel.Stash.Snapshot.Version, Is.EqualTo(version), "Buy shown");

            ShowTab(shop, ShopTab.Sell);
            Assert.That(_stage.Panel.Stash.Snapshot.Version, Is.Not.EqualTo(version), "Sell shown");
            Assert.That(Shown(shop), Has.Length.EqualTo(2));

            ShowTab(shop, ShopTab.Buyback);
            version = _stage.Panel.Stash.Snapshot.Version;
            Sim.Put(_stage.Stash, 2, "rat_tail", 2);
            _stage.Tick();
            _stage.Refresh();
            Assert.That(_stage.Panel.Stash.Snapshot.Version, Is.EqualTo(version), "Buyback shown");
        }

        /// <summary>Review Focus 1: a sale names what the row showed; the simulation refuses it when that is gone, and nothing throws.</summary>
        [Test]
        public void Sell_ItemGoneUnderClick_Refused_NoException()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var shop = _stage.OpenShop();
            ShowTab(shop, ShopTab.Sell);
            var row = RowOf(shop, "rat_tail");
            // Taken elsewhere after the frame drew it.
            Sim.Queue(new MoveItemRequest { From = _stage.Stash, FromSlot = 0, ItemId = Item("rat_tail"), To = Sim.InventoryOf(other), ToSlot = -1 });
            Sim.Tick();

            Assert.DoesNotThrow(() => _stage.Click(row.Button));
            Assert.That(Sold, Is.EqualTo(new[] { (0, Item("rat_tail"), 1) }));
            long gold = Sim.Gold;
            Sim.Queue(new SellRequest { DealId = Sent.Sells[0].DealId }, Sent.Sells[0].Lines);
            Sim.Tick();
            Assert.DoesNotThrow(() => _stage.Refresh());

            Assert.That(Sim.Gold, Is.EqualTo(gold));
            Assert.That(_stage.Rejections.Reasons, Has.Count.EqualTo(1));
            Assert.That(Shown(shop), Is.Empty, "the stash is empty now");
            Assert.That(shop.Empty.text, Is.EqualTo("The stash is empty."));
        }

        [Test]
        public void Buyback_NewestFirst_BuysBackBySaleId()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.Sell(0, "rat_tail");
            Sim.Sell(1, "iron_sword");
            var sales = Sim.BuybackList;
            var shop = _stage.OpenShop();

            ShowTab(shop, ShopTab.Buyback);

            var rows = Shown(shop);
            Assert.That(rows.Select(row => row.Item.Id), Is.EqualTo(new[] { Item("iron_sword"), Item("rat_tail") }), "newest first");
            Assert.That(rows[1].Price.text, Is.EqualTo(Grouped(sales[0].Price)), "the whole sale's price");
            Assert.That(rows[1].Slot.Slot.Count.text, Is.EqualTo("7"));
            Assert.That(rows[1].Button.Label.text, Is.EqualTo("Buy back"));
            _stage.Click(rows[1].Button);

            Assert.That(Sent.Buybacks.Select(deal => deal.Lines.Single().SaleId), Is.EqualTo(new[] { sales[0].SaleId }));
        }

        [Test]
        public void Buyback_Empty_SaysSo()
        {
            var shop = _stage.OpenShop();

            ShowTab(shop, ShopTab.Buyback);

            Assert.That(Shown(shop), Is.Empty);
            Assert.That(shop.Empty.text, Is.EqualTo("Nothing sold yet."));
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
            Assert.That(Shown(shop).Select(row => row.Item.Id), Is.EqualTo(new[] { Item("rat_tail"), Item("iron_sword"), Item("weapon_scroll") }), "every item, in the Kind order");
        }

        /// <summary>Review Focus 4 for M4b: the shop belongs to the hub view.</summary>
        [Test]
        public void LeavingHubView_ClosesShop()
        {
            _stage.OpenShop();
            var other = Sim.Hire("Mira", "warrior");
            var group = Sim.CreateGroup(other);
            Sim.SendGroup(group, "arena");

            Sim.Observe(group);
            _stage.Tick();
            _stage.Refresh();

            Assert.That(_stage.Panel.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Shop), Is.False);
        }

        [Test]
        public void Reopen_BuyTab_IntoStash_SellSearchEmpty()
        {
            for (int i = 0; i < 40; i++)
            {
                Sim.Put(_stage.Stash, i, i == 0 ? "rat_tail" : "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            Select(_stage.Hero);
            _stage.Click(shop.Into);
            ShowTab(shop, ShopTab.Sell);
            shop.Search.Field.text = "sword";
            _stage.Refresh();
            ScrollRows(shop, 10);
            Assert.That(shop.FirstRow, Is.EqualTo(10), "precondition");
            _stage.Panel.Windows.CloseFocused();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Shop), Is.False);

            shop = _stage.OpenShop();

            Assert.That(shop.Tab, Is.EqualTo(ShopTab.Buy));
            Assert.That(shop.Tabs[(int)ShopTab.Buy].IsChosen, Is.True);
            Assert.That(shop.Into.Label.text, Is.EqualTo("Into: Stash"));
            Assert.That(shop.FirstRow, Is.EqualTo(0));
            _stage.Click(RowOf(shop, "rusty_sword").Button);
            Assert.That(Sent.Buys.Single().Target, Is.EqualTo(_stage.Stash));
            ShowTab(shop, ShopTab.Sell);
            Assert.That(shop.Search.Text, Is.Empty);
            Assert.That(shop.FirstRow, Is.EqualTo(0));
            Assert.That(Shown(shop), Has.Length.EqualTo(8), "every item, from the top");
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

        [Test]
        public void RowSlot_LeftClick_ShowsCard_NoPadlock()
        {
            var shop = _stage.OpenShop();
            var card = _stage.Parts.Card;

            _stage.Click(RowOf(shop, "iron_sword").Slot);

            Assert.That(card.IsOpen, Is.True);
            Assert.That(card.Box.Name.text, Is.EqualTo("Iron sword"));
            Assert.That(card.Lock.gameObject.activeSelf, Is.False);
            ScrollRows(shop, 3);
            Assert.That(card.IsOpen, Is.False, "its row shows another line");
        }

        private ContentId Item(string key)
        {
            return new ContentId(key);
        }

        private string Grouped(long value)
        {
            return value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Every line of the tab, scrolled through from the top and back.</summary>
        private List<(string Text, ContentId Id, string Price, string Kind)> Lines(ShopView shop)
        {
            var lines = new List<(string Text, ContentId Id, string Price, string Kind)>();
            int seen = 0;
            for (int first = 0; ; first++)
            {
                ScrollRows(shop, first);
                if (shop.FirstRow != first)
                {
                    break;
                }

                foreach (var row in Shown(shop))
                {
                    int line = shop.LineOf(shop.Rows.ToList().IndexOf(row));
                    if (line < seen)
                    {
                        continue;
                    }

                    seen = line + 1;
                    lines.Add(row.IsHeader ? (row.HeaderName.text, default, "", "") : (row.Name.text, row.Item.Id, row.Price.text, row.Kind.text));
                }
            }

            ScrollRows(shop, 0);
            return lines;
        }

        /// <summary>The rows shown now, from the top.</summary>
        private ShopRowView[] Shown(ShopView shop)
        {
            return shop.Rows.Where(row => row.gameObject.activeSelf).OrderBy(row => -row.transform.localPosition.y).ToArray();
        }

        /// <summary>The row of an item, scrolled to it if it is not shown.</summary>
        private ShopRowView RowOf(ShopView shop, string itemKey)
        {
            for (int first = 0; first < 200; first++)
            {
                var row = Shown(shop).FirstOrDefault(shown => !shown.IsHeader && shown.Item.Id == Item(itemKey));
                if (row != null)
                {
                    return row;
                }

                ScrollRows(shop, first + 1);
            }

            throw new AssertionException($"No row shows {itemKey}.");
        }

        private void ShowTab(ShopView shop, ShopTab tab)
        {
            _stage.Click(shop.Tabs[(int)tab]);
            _stage.Refresh();
        }

        private void ScrollRows(ShopView shop, int rows)
        {
            var content = shop.Scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, rows * shop.Pitch);
            _stage.Refresh();
        }

        private void Handle((ulong DealId, ContentId ShopId, ItemContainerRef Target, BuyRequestLine[] Lines) buy)
        {
            Sim.Queue(new BuyRequest { DealId = buy.DealId, ShopId = buy.ShopId, Target = buy.Target }, buy.Lines);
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
