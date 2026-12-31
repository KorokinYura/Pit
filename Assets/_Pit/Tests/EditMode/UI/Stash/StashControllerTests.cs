using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Enhancing;
using Pit.UI.Inventory;
using Pit.UI.Shop;
using Pit.UI.Stash;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Pit.Tests.UI.Stash
{
    /// <summary>What the player does in the shipped stash window (decisions 11 and 12), and what it sends for it.</summary>
    public sealed class StashControllerTests
    {
        private const int Helmet = 2;
        private const string SelectFirst = "Select a character in the village";

        private readonly ContentId _sword = new ContentId("iron_sword");
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void DropFromInventory_MovesToStashAnySlot()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Bag, 0, "wolf_pelt", 3);
            Sim.Equip(_stage.Hero, "iron_helmet", Helmet);
            var inventory = _stage.Open();
            var stash = _stage.OpenStash();

            _stage.Drag(inventory.Bag[0], stash.GridArea);
            // The same move again waits for a tick (ItemOrders' hold).
            _stage.Tick();
            _stage.Drag(inventory.Bag[0], _stage.StashSlot(stash, 0).Slot);
            _stage.Drag(inventory.Equipment[Helmet], stash.GridArea);

            AssertMoved(
                _stage.Move(_stage.Bag, 0, "wolf_pelt", _stage.Stash, -1),
                _stage.Move(_stage.Bag, 0, "wolf_pelt", _stage.Stash, -1),
                _stage.Move(_stage.Worn, Helmet, "iron_helmet", _stage.Stash, -1));
        }

        /// <summary>The stash's slots don't move: the window's order is its own.</summary>
        [Test]
        public void DropInsideStash_SendsNothing()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Stash, 1, "wolf_pelt", 2);
            var stash = _stage.OpenStash();

            _stage.BeginDrag(_stage.StashSlot(stash, 0));
            Assert.That(_stage.StashSlot(stash, 1).Slot.Lit.enabled, Is.False);
            _stage.DropOn(_stage.StashSlot(stash, 0), _stage.StashSlot(stash, 1).Slot);
            _stage.Drag(_stage.StashSlot(stash, 0), stash.GridArea);

            Assert.That(_stage.Sent.Moves, Is.Empty);
        }

        [Test]
        public void DragToInventoryWindow_SendsMoveFromStashSlot()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Sim.CreateItemContainers().Set(_stage.Stash, 0, default(ItemStack));
            var inventory = _stage.Open();
            var stash = _stage.OpenStash();

            _stage.BeginDrag(_stage.StashSlot(stash, 1));
            _stage.Refresh();
            Assert.That(inventory.Bag[3].Slot.Lit.enabled, Is.True, "a bag in the hub takes it");
            Assert.That(inventory.Equipment[0].Slot.Lit.enabled, Is.False, "only the character's own items are worn");
            _stage.DropOn(_stage.StashSlot(stash, 1), inventory.Bag[3].Slot);
            _stage.Tick();
            _stage.Drag(_stage.StashSlot(stash, 1), inventory.BagArea);

            AssertMoved(_stage.Move(_stage.Stash, 1, "iron_sword", _stage.Bag, 3), _stage.Move(_stage.Stash, 1, "iron_sword", _stage.Bag, -1));
        }

        /// <summary>The grid's slots are pooled: a drag names the stash slot it started from, wherever its view went.</summary>
        [Test]
        public void DragFromStash_ScrolledMeanwhile_StillSendsWhatWasDragged()
        {
            Fill(200, "iron_sword");
            Sim.Put(_stage.Stash, 0, "leather", 4);
            var inventory = _stage.Open();
            var stash = _stage.OpenStash();
            var dragged = _stage.StashSlot(stash, 0);

            _stage.BeginDrag(dragged);
            ScrollRows(stash, 5);
            Assert.That(stash.SlotOf(stash.Slots.ToList().IndexOf(dragged)), Is.Not.EqualTo(0), "precondition: its view shows another slot");
            _stage.DropOn(dragged, inventory.BagArea);

            AssertMoved(_stage.Move(_stage.Stash, 0, "leather", _stage.Bag, -1));
        }

        [Test]
        public void LeftClick_CardWithPadlock_LocksStashSlot()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var stash = _stage.OpenStash();
            var card = _stage.Parts.Card;

            _stage.Click(_stage.StashSlot(stash, 1));

            Assert.That(card.IsOpen, Is.True);
            Assert.That(card.Box.Name.text, Is.EqualTo("Iron sword"));
            Assert.That(card.Lock.gameObject.activeSelf, Is.True);
            card.Lock.Control.onClick.Invoke();
            Assert.That(_stage.Sent.Locks, Is.EqualTo(new[] { (_stage.Stash, 1, _sword, true) }));
            Sim.SetItemLock(_stage.Stash, 1, true);
            _stage.Refresh();
            Assert.That(card.IsOpen, Is.True);
            Assert.That(_stage.StashSlot(stash, 1).Item.IsLocked, Is.True);
        }

        [Test]
        public void Scroll_UnderCard_Closes()
        {
            Fill(200, "iron_sword");
            var stash = _stage.OpenStash();
            var card = _stage.Parts.Card;

            _stage.Click(_stage.StashSlot(stash, 0));
            Assert.That(card.IsOpen, Is.True);
            ScrollRows(stash, 3);
            Assert.That(card.IsOpen, Is.False, "scrolled");

            ScrollRows(stash, 0);
            _stage.Click(_stage.StashSlot(stash, 40));
            Assert.That(card.IsOpen, Is.True);
            _stage.Click(stash.SortButtons[(int)StashSort.Rarity]);
            _stage.Refresh();
            Assert.That(card.IsOpen, Is.True, "the same order: the same slot under it");
            Sim.Put(_stage.Stash, 199, "leather", 1);
            _stage.Tick();
            Assert.That(card.IsOpen, Is.False, "sorted again: its view shows another slot");
        }

        /// <summary>A new sort or search shows the grid from its top (ui review M2).</summary>
        [Test]
        public void SortOrSearch_RewindsGrid()
        {
            Fill(200, "iron_sword");
            var stash = _stage.OpenStash();
            ScrollRows(stash, 10);
            Assert.That(stash.Scroll.content.anchoredPosition.y, Is.EqualTo(10 * stash.Pitch), "precondition");

            _stage.Click(stash.SortButtons[(int)StashSort.Rank]);
            _stage.Refresh();
            Assert.That(stash.Scroll.content.anchoredPosition.y, Is.EqualTo(0f), "sorted");
            Assert.That(stash.FirstRow, Is.EqualTo(0));

            ScrollRows(stash, 10);
            stash.Search.Field.text = "sword";
            _stage.Refresh();
            Assert.That(stash.Scroll.content.anchoredPosition.y, Is.EqualTo(0f), "searched");
            Assert.That(stash.FirstRow, Is.EqualTo(0));
        }

        /// <summary>An open card's Shift+click line follows the character selected meanwhile (review M5/M6).</summary>
        [Test]
        public void CardShiftLine_FollowsSelection()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            var stash = _stage.OpenStash();
            var card = _stage.Parts.Card;
            Select(_stage.Hero);
            _stage.Click(_stage.StashSlot(stash, 0));
            Assert.That(default(DrawnText).Of(card.Box.Description), Does.Contain("Shift+click: to Bran's bag"));

            Select(other);

            Assert.That(card.IsOpen, Is.True);
            Assert.That(default(DrawnText).Of(card.Box.Description), Does.Contain("Shift+click: to Mira's bag"));
        }

        [Test]
        public void RightClickScroll_OpensStashEnhancement_BesideStash_StashStaysOpen()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Stash, 1, "weapon_scroll", 3);
            var stash = _stage.OpenStash();

            _stage.RightClick(_stage.StashSlot(stash, 1));
            _stage.Refresh();

            var enhancement = _stage.Panel.Ui.Canvas.GetComponentsInChildren<EnhancementView>().Single();
            Assert.That(enhancement.Frame.Title.text, Is.EqualTo("Enhance: Stash"));
            Assert.That(enhancement.ScrollSlot.Item.Id, Is.EqualTo(new ContentId("weapon_scroll")));
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Stash), Is.True);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.True, "keyed by the stash");
            var stashRect = stash.Frame.Rect;
            var enhancementRect = enhancement.Frame.Rect;
            Assert.That(Left(enhancementRect), Is.EqualTo(Left(stashRect) + stashRect.rect.width).Within(0.01f), "right of it");
            Assert.That(Top(enhancementRect), Is.EqualTo(Top(stashRect)).Within(0.01f), "tops in line");
            Assert.That(_stage.Sent.Moves, Is.Empty);
        }

        [Test]
        public void RightClickNonScroll_SendsNothing()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 2);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var stash = _stage.OpenStash();

            _stage.RightClick(_stage.StashSlot(stash, 0));
            _stage.RightClick(_stage.StashSlot(stash, 1));
            _stage.Refresh();

            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.False);
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
        }

        [Test]
        public void ShiftClick_StashItem_ToSelectedHubCharactersBag_WholeStack_NoCard()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var stash = _stage.OpenStash();
            Select(_stage.Hero);

            input.Press(Key.LeftShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();
            _stage.Tick();
            input.Press(Key.RightShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();

            var move = _stage.Move(_stage.Stash, 0, "rat_tail", _stage.Bag, -1);
            AssertMoved(move, move);
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);
            _stage.Sent.Moves.RemoveAt(1);
            _stage.Handle(move);
            Assert.That(Slot(_stage.Bag, 0).Count, Is.EqualTo(7), "the whole stack");
        }

        [Test]
        public void ShiftClick_StashItem_NoneSelectedOrNotInHub_SendsNothing_LineSaysSelect()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var stash = _stage.OpenStash();
            Assert.That(_stage.Panel.Selection.Selected, Is.EqualTo(Entity.Null), "precondition");

            input.Press(Key.LeftShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(stash.Message.text, Is.EqualTo(SelectFirst));

            // A selected character that went out is no longer in the hub.
            Select(_stage.Hero);
            Sim.SendGroup(Sim.CreateGroup(_stage.Hero), "arena");
            _stage.Refresh();
            input.Press(Key.LeftShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(stash.Message.text, Is.EqualTo(SelectFirst));
            Assert.That(_stage.Parts.Card.IsOpen, Is.False);

            // The line goes after a while.
            for (int i = 0; i < 10; i++)
            {
                _stage.Refresh();
            }

            Assert.That(stash.Message.text, Is.Empty);
        }

        /// <summary>A loaded group's dead member can be selected in the village, but gets nothing.</summary>
        [Test]
        public void ShiftClick_StashItem_DeadSelected_SendsNothing_LineSaysSelect()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            Sim.CreateGroup(_stage.Hero);
            Sim.EntityManager.SetComponentEnabled<Fallen>(_stage.Hero, true);
            var stash = _stage.OpenStash();
            Select(_stage.Hero);

            input.Press(Key.LeftShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();

            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(stash.Message.text, Is.EqualTo(SelectFirst));
        }

        [Test]
        public void ShiftClick_LockedStashItem_MovesKeepingLock()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            Sim.Put(_stage.Stash, 0, "iron_sword", 1, isLocked: true);
            var stash = _stage.OpenStash();
            Select(_stage.Hero);

            input.Press(Key.LeftShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();

            var move = _stage.Move(_stage.Stash, 0, "iron_sword", _stage.Bag, -1);
            AssertMoved(move);
            _stage.Handle(move);
            Assert.That(Slot(_stage.Bag, 0).ItemId, Is.EqualTo(_sword));
            Assert.That(Slot(_stage.Bag, 0).IsLocked, Is.True);
        }

        [Test]
        public void CardHintLines_ShiftClickNamesBag_RightClickEnhanceOnScroll()
        {
            Sim.Put(_stage.Stash, 0, "weapon_scroll", 2);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var stash = _stage.OpenStash();
            var card = _stage.Parts.Card;

            _stage.Click(_stage.StashSlot(stash, 1));
            Assert.That(default(DrawnText).Of(card.Box.Description), Does.Not.Contain("Shift+click").And.Not.Contain("Right click"), "no one selected; a stash item isn't worn");
            _stage.Click(_stage.StashSlot(stash, 1));

            Select(_stage.Hero);
            _stage.Click(_stage.StashSlot(stash, 0));
            Assert.That(default(DrawnText).Of(card.Box.Description), Does.Contain("Right click: enhance an item").And.Contain("Shift+click: to Bran's bag"));
            _stage.Click(_stage.StashSlot(stash, 0));
            _stage.Click(_stage.StashSlot(stash, 1));
            Assert.That(default(DrawnText).Of(card.Box.Description), Does.Contain("Shift+click: to Bran's bag").And.Not.Contain("Right click"));
        }

        /// <summary>Review Focus 1: a click sends what the slot showed; the simulation refuses it when that is gone, and the refusal shows.</summary>
        [Test]
        public void ItemGoneUnderClick_SendsWhatWasSeen_RefusalShown()
        {
            using var input = new EditModeInput();
            _stage.Panel.Controls.Start();
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Stash, 0, "rat_tail", 7);
            var stash = _stage.OpenStash();
            Select(_stage.Hero);

            input.Press(Key.LeftShift);
            _stage.Click(_stage.StashSlot(stash, 0));
            input.Release();

            var move = _stage.Move(_stage.Stash, 0, "rat_tail", _stage.Bag, -1);
            AssertMoved(move);
            // Taken elsewhere before the simulation handles the click.
            Sim.Queue(new MoveItemRequest { From = _stage.Stash, FromSlot = 0, ItemId = new ContentId("rat_tail"), To = Sim.InventoryOf(other), ToSlot = -1 });
            Sim.Tick();
            _stage.Handle(move);
            Assert.That(Slot(Sim.InventoryOf(other), 0).Count, Is.EqualTo(7));
            Assert.That(Slot(_stage.Bag, 0).ItemId.IsNone, Is.True);
            Assert.That(_stage.Rejections.Reasons, Has.Count.EqualTo(1));
        }

        /// <summary>The stash and inventory windows have no line of their own for a refusal: it shows over the bottom bar, as their others.</summary>
        [Test]
        public void FullStash_MoveAndUnloadRefused_ReasonOverBottomBar([Values(false, true)] bool isUnload)
        {
            Sim.SetSingleton(new SharedStash { Capacity = 1 });
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 0, "rat_tail", 7);
            var stash = _stage.OpenStash();
            Assert.That(stash.Count.text, Is.EqualTo("1/1"));

            if (isUnload)
            {
                Sim.Unload(_stage.Hero);
                _stage.Refresh();
            }
            else
            {
                _stage.Handle(_stage.Move(_stage.Bag, 0, "rat_tail", _stage.Stash, -1));
            }

            Assert.That(_stage.BarView.Rejection.activeSelf, Is.True);
            Assert.That(_stage.BarView.RejectionText.text, Is.EqualTo(ItemRefusals.StashFull));
            Assert.That(Slot(_stage.Bag, 0).Count, Is.EqualTo(7));
        }

        [Test]
        public void SearchFocused_GameKeysOff()
        {
            using var input = new EditModeInput();
            var controls = _stage.Panel.Controls;
            controls.Start();
            var stash = _stage.OpenStash();
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions!.Ui.OpenGroups), Is.True, "precondition");
            input.Release();

            input.Focus(stash.Search.Field);
            Assert.That(stash.Search.Field.isFocused, Is.True, "precondition: typing");
            input.Press(Key.G);
            Assert.That(controls.IsPressed(controls.Actions.Ui.OpenGroups), Is.False);
            input.Release();
            Assert.That(stash.Search.Field.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None));
        }

        [Test]
        public void Reopen_ShowsNothingOfLastOpening()
        {
            Fill(200, "iron_sword");
            Sim.Put(_stage.Stash, 0, "leather", 1);
            var stash = _stage.OpenStash();
            stash.Search.Field.text = "LEATHER";
            _stage.Refresh();
            Assert.That(stash.Count.text, Is.EqualTo("1 of 200"));
            stash.Search.Field.text = "";
            _stage.Click(stash.SortButtons[(int)StashSort.Name]);
            ScrollRows(stash, 4);
            stash.Search.Field.text = "sword";
            _stage.Refresh();
            _stage.Panel.Windows.TryCloseFocused();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Stash), Is.False);

            stash = _stage.OpenStash();

            Assert.That(stash.Search.Text, Is.Empty);
            Assert.That(stash.Count.text, Is.EqualTo("200/1000"));
            Assert.That(stash.SortButtons[(int)StashSort.Kind].IsChosen, Is.True);
            Assert.That(stash.SortButtons[(int)StashSort.Name].IsChosen, Is.False);
            Assert.That(stash.FirstRow, Is.EqualTo(0));
            Assert.That(stash.Scroll.content.anchoredPosition.y, Is.EqualTo(0f));
            Assert.That(_stage.StashSlot(stash, 0).Item.Id, Is.EqualTo(new ContentId("leather")), "by kind: the resource first");
        }

        /// <summary>
        /// The other way of the shop's StashSortedAndSearched test: the order the Sell tab shares with the stash window, left
        /// sorted and searched there, starts afresh when the stash window opens.
        /// </summary>
        [Test]
        public void SellSortedAndSearched_ThenStash_ShowsKindOrderUnfiltered()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 3);
            Sim.Put(_stage.Stash, 2, "weapon_scroll", 1);
            var shop = _stage.OpenShop();
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            _stage.Panel.StashOrder.SortBy(StashSort.Name);
            shop.Search.Field.text = "sword";
            _stage.Refresh();
            Assert.That(_stage.Panel.StashOrder.Count, Is.EqualTo(1), "precondition: the Sell tab searched");

            new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets).Open(BuildingKind.Storehouse);
            _stage.Refresh();
            var stash = _stage.Panel.Ui.Canvas.GetComponentsInChildren<StashView>().Single();

            Assert.That(_stage.Panel.StashOrder.Sort, Is.EqualTo(StashSort.Kind));
            Assert.That(_stage.Panel.StashOrder.Search, Is.Empty);
            Assert.That(stash.Search.Text, Is.Empty);
            Assert.That(stash.SortButtons[(int)StashSort.Kind].IsChosen, Is.True);
            Assert.That(stash.Count.text, Is.EqualTo("3/1000"));
            Assert.That(Enumerable.Range(0, 3).Select(i => _stage.StashSlot(stash, _stage.Panel.StashOrder.IndexAt(i)).Item.Id),
                Is.EqualTo(new[] { _sword, new ContentId("weapon_scroll"), new ContentId("rat_tail") }), "every item, in the Kind order");
        }

        [Test]
        public void StorehouseClickedWhileOpen_ComesToFront()
        {
            var buildings = new BuildingWindows(_stage.Panel.Windows, _stage.Panel.Assets);
            buildings.Open(BuildingKind.Storehouse);
            _stage.Refresh();
            var stash = _stage.Panel.Ui.Canvas.GetComponentsInChildren<StashView>().Single();
            _stage.Open();
            Assert.That(IsInFront(stash), Is.False, "precondition");

            buildings.Open(BuildingKind.Storehouse);
            _stage.Refresh();

            Assert.That(_stage.Panel.Ui.Canvas.GetComponentsInChildren<StashView>(), Has.Length.EqualTo(1));
            Assert.That(IsInFront(stash), Is.True);
        }

        /// <summary>Review Focus 4: the village's windows belong to the hub view.</summary>
        [Test]
        public void LeavingHubView_ClosesStashAndItsEnhancementWindow()
        {
            Sim.Put(_stage.Stash, 0, "weapon_scroll", 3);
            var stash = _stage.OpenStash();
            _stage.RightClick(_stage.StashSlot(stash, 0));
            _stage.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.True, "precondition");
            var other = Sim.Hire("Mira", "warrior");
            var group = Sim.CreateGroup(other);
            Sim.SendGroup(group, "arena");

            Sim.Observe(group);
            _stage.Tick();
            _stage.Refresh();

            Assert.That(_stage.Panel.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Stash), Is.False);
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.False);
        }

        [Test]
        public void EscOrClose_ClosesStashEnhancementWindowToo()
        {
            Sim.Put(_stage.Stash, 0, "weapon_scroll", 3);
            Sim.Put(_stage.Bag, 0, "weapon_scroll", 1);
            var windows = _stage.Panel.Windows;

            // The close button.
            var stash = OpenWithEnhancement();
            var inventory = _stage.Open();
            _stage.RightClick(inventory.Bag[0]);
            _stage.Refresh();
            Assert.That(windows.IsOpen(WindowId.Enhancement, _stage.Hero), Is.True, "precondition: the hero's own");
            stash.Frame.CloseButton.onClick.Invoke();
            Assert.That(windows.IsOpen(WindowId.Stash), Is.False);
            Assert.That(windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.False);
            Assert.That(windows.IsOpen(WindowId.Enhancement, _stage.Hero), Is.True, "a character's stays");

            // Esc on the stash window.
            stash = OpenWithEnhancement();
            windows.Focus(stash.Frame);
            windows.TryCloseFocused();
            Assert.That(windows.IsOpen(WindowId.Stash), Is.False);
            Assert.That(windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.False);

            // Esc on the enhancement window closes it alone.
            stash = OpenWithEnhancement();
            windows.TryCloseFocused();
            Assert.That(windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.False);
            Assert.That(windows.IsOpen(WindowId.Stash), Is.True);
        }

        private StashView OpenWithEnhancement()
        {
            var stash = _stage.OpenStash();
            _stage.RightClick(_stage.StashSlot(stash, 0));
            _stage.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.True, "precondition");
            return stash;
        }

        private void Fill(int count, string itemKey)
        {
            for (int i = 0; i < count; i++)
            {
                Sim.Put(_stage.Stash, i, itemKey, 1);
            }
        }

        /// <summary>The grid scrolled down by whole rows, and the frame after it.</summary>
        private void ScrollRows(StashView stash, int rows)
        {
            var content = stash.Scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, rows * stash.Pitch);
            _stage.Refresh();
        }

        private void Select(Entity character)
        {
            _stage.Panel.Refresh();
            Assert.That(_stage.Panel.Selection.TrySelect(character), Is.True, "precondition: selectable");
            _stage.Refresh();
        }

        private InventorySlot Slot(ItemContainerRef container, int slot)
        {
            return Sim.EntityManager.GetBuffer<InventorySlot>(container.Owner)[slot];
        }

        private bool IsInFront(StashView stash)
        {
            var window = stash.transform;
            return window.GetSiblingIndex() == window.parent.childCount - 1;
        }

        private float Left(RectTransform window)
        {
            return window.localPosition.x + window.rect.xMin;
        }

        private float Top(RectTransform window)
        {
            return window.localPosition.y + window.rect.yMax;
        }

        private void AssertMoved(params SentItemMove[] moves)
        {
            Assert.That(_stage.Sent.Moves, Is.EqualTo(moves));
        }
    }
}
