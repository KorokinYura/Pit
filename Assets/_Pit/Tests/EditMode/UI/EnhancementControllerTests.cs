using System.Collections.Generic;
using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Enhancing;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>
    /// What the player does in the shipped enhancement window, and what it sends for it. The tests' content: an iron sword
    /// gives Attack 6 and 1 more per level, up to 10; an iron helmet Defense 3 and 5 Health per level, up to 5; the first
    /// four levels are sure, the fifth 60%.
    /// </summary>
    public sealed class EnhancementControllerTests
    {
        private const int MainHand = 0;
        private const int Helmet = 2;

        private readonly ContentId _sword = new ContentId("iron_sword");
        private readonly ContentId _scroll = new ContentId("weapon_scroll");
        private readonly ContentId _stable = new ContentId("stable_weapon_scroll");
        private readonly List<Object> _copies = new List<Object>();
        private InventoryStage _stage = null!;

        private SimTestWorld Sim => _stage.Sim;

        private Entity Hero => _stage.Hero;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void RightClickScroll_OpensWithScroll_ItemPlaceEmpty()
        {
            Sim.Put(_stage.Bag, 5, "weapon_scroll", 4);

            var view = OpenFrom(5);

            Assert.That(view.Frame.Title.text, Is.EqualTo("Enhance: Bran"));
            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_scroll));
            Assert.That(view.ScrollSlot.Slot.Count.text, Is.EqualTo("4"));
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
            Assert.That(view.ItemSlot.Slot.Icon.sprite.name, Is.EqualTo("slot_item_place"));
            Assert.That(view.Hint.gameObject.activeSelf, Is.True);
            Assert.That(view.Hint.text, Is.EqualTo("Put an item here."));
            Assert.That(view.Lines.activeSelf, Is.False);
            Assert.That(view.EnhanceButton.interactable, Is.False);
            Assert.That(_stage.Panel.Choice.TryTakeScroll(Hero, out _), Is.False, "the window took it");
            Assert.That(_stage.Sent.Enhancements, Is.Empty);
        }

        /// <summary>
        /// A set piece in a character's window counts that character's pieces, not the selected character's (Plan 06 M2 Task 6
        /// review): the window belongs to its character.
        /// </summary>
        [Test]
        public void SetPiece_CountsWindowCharactersPieces_NotSelected()
        {
            var clothSet = new ContentId(ClothSetContent.Set);
            var catalog = CopyWithEnhanceableClothArmor();
            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, catalog: catalog, content: new ClothSetContent().Create());
            var layout = default(EquipmentLayout);
            Sim.Equip(Hero, "cloth_hood", layout.SlotOf(EquipmentSlotKind.Helmet));
            Sim.Equip(Hero, "cloth_gloves", layout.SlotOf(EquipmentSlotKind.Gloves));
            var other = Sim.Hire("Ann", "warrior");
            Sim.Tick();
            Sim.Put(_stage.Bag, 0, "cloth_armor", 1);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            var view = OpenFrom(1);
            _stage.Drag(Inventory().Bag[0], view.ItemSlot.Slot);
            Assert.That(_stage.Panel.Selection.TrySelect(other), Is.True, "precondition: another character selected");
            _stage.Refresh();

            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(new ContentId("cloth_armor")), "precondition: in the window");
            Assert.That(_stage.Parts.SelectedSets.Sets.Value.CountOf(clothSet), Is.Zero, "precondition: the selected one wears none");
            Assert.That(view.ItemSlot.Item.Sets.CountOf(clothSet), Is.EqualTo(2), "the window's character's hood and gloves");
            var text = new StringBuilder();
            _stage.Parts.ItemText.WriteStats(text, view.ItemSlot.Item);
            Assert.That(text.ToString(), Does.EndWith(" (2/4)"), "the set line counts them too");
        }

        [Test]
        public void DragOwnItemOntoItemPlace_ShowsIt_SendsNothing()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            var view = OpenFrom(1);
            var inventory = Inventory();

            _stage.BeginDrag(inventory.Bag[0]);
            Assert.That(view.ItemSlot.Slot.Lit.enabled, Is.True, "it would take it");
            Assert.That(view.ScrollSlot.Slot.Lit.enabled, Is.False);
            _stage.DropOn(inventory.Bag[0], view.ItemSlot.Slot);

            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(_sword));
            Assert.That(view.ItemName.text, Is.EqualTo("Iron sword"));
            Assert.That(view.EnhanceButton.interactable, Is.True);
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(_stage.Sent.Enhancements, Is.Empty);
            Assert.That(Sim.SeenItem(_stage.Bag, 0), Is.EqualTo(_sword), "it stays where it is");
        }

        [Test]
        public void DragEquippedItemOntoItemPlace_ShowsIt()
        {
            Sim.Equip(Hero, "iron_helmet", Helmet);
            Sim.Put(_stage.Bag, 0, "armor_scroll", 1);
            var view = OpenFrom(0);

            _stage.Drag(Inventory().Equipment[Helmet], view.ItemSlot.Slot);

            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(new ContentId("iron_helmet")));
            Assert.That(Shown(view).Select(row => (row.Now.text, row.Next.text)), Is.EqualTo(new[] { ("Max health +0", "+5") }));
            Assert.That(view.EnhanceButton.interactable, Is.True, "the scroll fits");
        }

        [Test]
        public void DragScrollOntoScrollPlace_ChoosesIt()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            Sim.Put(_stage.Bag, 2, "stable_weapon_scroll", 1);
            var view = OpenFrom(1);
            var inventory = Inventory();
            _stage.Drag(inventory.Bag[0], view.ItemSlot.Slot);

            _stage.BeginDrag(inventory.Bag[2]);
            Assert.That(view.ScrollSlot.Slot.Lit.enabled, Is.True);
            Assert.That(view.ItemSlot.Slot.Lit.enabled, Is.False);
            _stage.DropOn(inventory.Bag[2], view.ScrollSlot.Slot);

            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_stable));
            Assert.That(Offered(view).Where(scroll => scroll.Selected.enabled).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 2 }));
            Assert.That(_stage.Sent.Moves, Is.Empty);
            Assert.That(_stage.Sent.Enhancements, Is.Empty);
        }

        [Test]
        public void DragWrongKindOntoPlace_ShowsWhy()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            Sim.Put(_stage.Bag, 2, "rage_potion", 1);
            Sim.Put(_stage.Bag, 3, "rusty_sword", 1);
            var view = OpenFrom(1);
            var inventory = Inventory();

            _stage.BeginDrag(inventory.Bag[2]);
            Assert.That(view.ItemSlot.Slot.Lit.enabled || view.ScrollSlot.Slot.Lit.enabled, Is.False, "no place takes a potion");
            _stage.DropOn(inventory.Bag[2], view.ItemSlot.Slot);
            Assert.That(view.Result.text, Is.EqualTo("This item can't be enhanced."));
            Assert.That(view.Result.color, Is.EqualTo(_stage.Panel.Ui.Config.WarningColor));
            Assert.That(view.ResultIcon.enabled, Is.False);
            _stage.Drag(inventory.Bag[3], view.ItemSlot.Slot);
            Assert.That(view.Result.text, Is.EqualTo("This item can't be enhanced."), "the starting rank");
            _stage.Drag(inventory.Bag[0], view.ScrollSlot.Slot);
            Assert.That(view.Result.text, Is.EqualTo("Only a scroll goes here."));
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_scroll));

            var other = Sim.Hire("Ann", "warrior");
            Sim.Put(Sim.InventoryOf(other), 0, "iron_sword", 1);
            var theirs = _stage.Open(other);
            _stage.Drag(theirs.Bag[0], view.ItemSlot.Slot);
            Assert.That(view.Result.text, Is.EqualTo("Only this character's own items go here."));

            _stage.Drag(inventory.Bag[0], view.ItemSlot.Slot);
            Assert.That(view.Result.text, Is.Empty, "taken: nothing against it");
            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(_sword));
        }

        [Test]
        public void Confirm_YesAfterItemChanged_SendsNothing()
        {
            var view = OpenWithSword(4);
            _stage.Click(view.EnhanceButton);
            Assert.That(_stage.Parts.Confirm.IsOpen, Is.True, "precondition");

            Sim.MoveItem(_stage.Bag, 0, _stage.Bag, 5);
            _stage.Click(_stage.Parts.Confirm.YesButton);

            Assert.That(_stage.Sent.Enhancements, Is.Empty);
            _stage.Refresh();
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
        }

        [Test]
        public void ConfirmClosesWithCharactersWindow()
        {
            var view = OpenWithSword(4);
            _stage.Click(view.EnhanceButton);
            Assert.That(_stage.Parts.Confirm.IsOpen, Is.True, "precondition");

            _stage.Click(view.Frame.CloseButton);
            _stage.Refresh();

            Assert.That(_stage.Parts.Confirm.IsOpen, Is.False);
            Assert.That(_stage.Panel.Controls.IsModal, Is.False);
            Assert.That(_stage.Sent.Enhancements, Is.Empty);
        }

        [Test]
        public void RiskyAttempt_AsksFirst_SendsOnlyOnYes()
        {
            var instance = _stage.CreateInstance(4);
            var view = OpenWithSword(instance);
            var confirm = _stage.Parts.Confirm;

            _stage.Click(view.EnhanceButton);
            Assert.That(confirm.IsOpen, Is.True);
            Assert.That(confirm.Title.text, Is.EqualTo("Enhance"));
            Assert.That(confirm.Question.text, Is.EqualTo("If it fails, the item breaks. Enhance?"));
            Assert.That(_stage.Sent.Enhancements, Is.Empty, "not before the answer");
            _stage.Click(confirm.NoButton);
            Assert.That(_stage.Sent.Enhancements, Is.Empty);

            _stage.Click(view.EnhanceButton);
            _stage.Click(confirm.YesButton);

            Assert.That(_stage.Sent.Enhancements, Is.EqualTo(new[] { Attempt(0, instance, 1) }));
        }

        [Test]
        public void StableScrollOrSureChance_NoQuestion()
        {
            Sim.Put(_stage.Bag, 2, "stable_weapon_scroll", 1);
            var instance = _stage.CreateInstance(4);
            var view = OpenWithSword(instance);
            _stage.Click(Offered(view).Single(scroll => scroll.BagSlot == 2).Slot.Slot);
            _stage.Click(view.EnhanceButton);
            Assert.That(_stage.Parts.Confirm.IsOpen, Is.False);
            Assert.That(_stage.Sent.Enhancements, Is.EqualTo(new[] { Attempt(0, instance, 2, "stable_weapon_scroll") }));

            using var sure = new InventoryStage(hasEnhancement: true);
            sure.Sim.Put(sure.Bag, 0, "iron_sword", 1);
            sure.Sim.Put(sure.Bag, 1, "weapon_scroll", 1);
            var safe = OpenFrom(sure, 1);
            sure.Drag(Inventory(sure).Bag[0], safe.ItemSlot.Slot);
            sure.Click(safe.EnhanceButton);
            Assert.That(sure.Parts.Confirm.IsOpen, Is.False, "a sure attempt breaks nothing");
            Assert.That(sure.Sent.Enhancements, Has.Count.EqualTo(1));
        }

        [Test]
        public void OpenWindow_TakesNewChoice()
        {
            var view = OpenWithSword(0);
            Sim.Put(_stage.Bag, 2, "stable_weapon_scroll", 1);
            _stage.Refresh();

            _stage.RightClick(Inventory().Bag[2]);
            _stage.Refresh();

            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_stable));
            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(_sword), "the item stays");
            Assert.That(Views().Length, Is.EqualTo(1), "one window per character");
        }

        [Test]
        public void OpensBesideInventory_OtherSideWhenNoRoom()
        {
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            var inventory = Inventory();
            var view = OpenFrom(1);
            var window = Bounds(view.Frame);
            var beside = Bounds(inventory.Frame);
            Assert.That(window.xMin, Is.EqualTo(beside.xMax).Within(0.01f), "right of it");
            Assert.That(window.yMax, Is.EqualTo(beside.yMax).Within(0.01f), "tops in line");
            _stage.Click(view.Frame.CloseButton);

            // At the screen's right edge.
            var frame = inventory.Frame.Rect;
            frame.anchoredPosition = new Vector2((_stage.Panel.Ui.ScreenSize.x - frame.rect.width) / 2f, frame.anchoredPosition.y);
            view = OpenFrom(1);

            Assert.That(Bounds(view.Frame).xMax, Is.EqualTo(Bounds(inventory.Frame).xMin).Within(0.01f), "left of it");
        }

        [Test]
        public void OpensBesideInventory_NoRoomEitherSide_KeptWhole()
        {
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            var inventory = Inventory();
            var canvas = (RectTransform)_stage.Panel.Ui.Canvas.transform;
            canvas.sizeDelta = new Vector2(inventory.Frame.Rect.rect.width + 100f, canvas.sizeDelta.y);
            inventory.Frame.Rect.anchoredPosition = new Vector2(0f, inventory.Frame.Rect.anchoredPosition.y);

            var view = OpenFrom(1);

            var screen = Bounds(canvas);
            var window = Bounds(view.Frame);
            Assert.That(window.xMin >= screen.xMin - 0.01f && window.xMax <= screen.xMax + 0.01f && window.yMin >= screen.yMin - 0.01f && window.yMax <= screen.yMax + 0.01f, Is.True, $"{window} on {screen}");
        }

        [Test]
        public void NotEnhanceable_ShowsWhy_EnhanceDisabled()
        {
            var view = OpenWithSword(_stage.CreateInstance(10));

            Assert.That(view.Result.text, Is.EqualTo("The item is at its maximum level."));
            Assert.That(view.EnhanceButton.interactable, Is.False);
            Assert.That(view.ChanceRow.activeSelf, Is.False);
            Assert.That(view.Level.text, Is.EqualTo("Enhancement 10/10"));
            Assert.That(Shown(view).Single().Arrow.enabled, Is.False, "no level more");

            Sim.Equip(Hero, "iron_helmet", Helmet);
            _stage.Refresh();
            _stage.Drag(Inventory().Equipment[Helmet], view.ItemSlot.Slot);
            Assert.That(view.Result.text, Is.EqualTo("This scroll can't enhance this item."));
            Assert.That(view.EnhanceButton.interactable, Is.False);
            Assert.That(Offered(view), Is.Empty, "no scroll for a helmet");
        }

        [Test]
        public void ShowsChanceNowAndNextBonuses_FailureText_WarningForNormalScroll()
        {
            var config = _stage.Panel.Ui.Config;
            var instance = _stage.CreateInstance(3);
            var view = OpenWithSword(instance);

            Assert.That(view.ItemName.text, Is.EqualTo("+3 Iron sword"));
            Assert.That(view.Chance.text, Is.EqualTo("100%"));
            Assert.That(Shown(view).Select(row => (row.Now.text, row.Arrow.enabled, row.Next.text)), Is.EqualTo(new[] { ("Physical attack +25", true, "+26") }));
            Assert.That(view.Level.text, Is.EqualTo("Enhancement 3/10"));
            Assert.That(view.Failure.text, Is.EqualTo("It can't fail."));

            Sim.EntityManager.SetComponentData(instance, new Enhancement { Level = 4 });
            _stage.Refresh();
            Assert.That(view.Chance.text, Is.EqualTo("60%"));
            Assert.That(view.Failure.text, Is.EqualTo("If it fails, the item breaks; its crystals go to the bag."));
            Assert.That(view.Failure.color, Is.EqualTo(config.WarningColor));

            Sim.Put(_stage.Bag, 2, "stable_weapon_scroll", 1);
            _stage.Refresh();
            _stage.Click(Offered(view).Single(scroll => scroll.BagSlot == 2).Slot.Slot);
            Assert.That(view.Failure.text, Is.EqualTo("If it fails, the item stays."));
            Assert.That(view.Failure.color, Is.EqualTo(config.TextColor));
        }

        [Test]
        public void OpensWithClickedScrollChosen_OtherBagScrollPickable()
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 2);
            Sim.Put(_stage.Bag, 3, "weapon_scroll", 5);
            Sim.Put(_stage.Bag, 4, "stable_weapon_scroll", 1);
            Sim.Put(_stage.Bag, 5, "armor_scroll", 1);
            var view = OpenFrom(3);
            Assert.That(Offered(view).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 1, 3, 4, 5 }), "without an item, all of them");
            Assert.That(Offered(view).Where(scroll => scroll.Selected.enabled).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 3 }));
            Assert.That(Offered(view).Select(scroll => scroll.Slot.Slot.Count.text).ElementAt(1), Is.EqualTo("5"));

            _stage.Drag(Inventory().Bag[0], view.ItemSlot.Slot);
            Assert.That(Offered(view).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 1, 3, 4 }), "those of the sword's rank and category");

            _stage.Click(Offered(view).First().Slot.Slot);
            Assert.That(Offered(view).Where(scroll => scroll.Selected.enabled).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 1 }));
            Assert.That(view.ScrollSlot.Slot.Count.text, Is.EqualTo("2"));
        }

        [Test]
        public void ChosenScrollRanOut_EnhanceDisabled()
        {
            var view = OpenWithSword(0);
            Assert.That(view.EnhanceButton.interactable, Is.True, "precondition");

            Sim.CreateItemContainers().Set(_stage.Bag, 1, default);
            _stage.Refresh();

            Assert.That(view.ScrollSlot.Item.IsNone, Is.True);
            Assert.That(view.ScrollSlot.Slot.Icon.sprite.name, Is.EqualTo("slot_scroll_place"));
            Assert.That(view.EnhanceButton.interactable, Is.False);
            Assert.That(Offered(view), Is.Empty);
        }

        [Test]
        public void ScrollsOffered_OwnBagOnly_HubAndLocation()
        {
            Sim.Put(Sim.InventoryOf(Sim.Stash), 0, "weapon_scroll", 9);
            var other = Sim.Hire("Ann", "warrior");
            Sim.Put(Sim.InventoryOf(other), 0, "weapon_scroll", 9);
            var view = OpenWithSword(0);
            Assert.That(Offered(view).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 1 }));
            Assert.That(Offered(view).Single().Slot.Slot.Count.enabled, Is.False, "one of it");

            Sim.SendGroup(Sim.CreateGroup(Hero), "arena");
            _stage.Refresh();

            Assert.That(Offered(view).Select(scroll => scroll.BagSlot), Is.EqualTo(new[] { 1 }));
            Assert.That(view.EnhanceButton.interactable, Is.True, "out in a location too");
        }

        [Test]
        public void DeadCharacter_EnhanceDisabled()
        {
            var dead = Sim.CreateDeadMember();
            var bag = Sim.InventoryOf(dead);
            Sim.Put(bag, 0, "iron_sword", 1);
            Sim.Put(bag, 1, "weapon_scroll", 1);
            var inventory = _stage.Open(dead);
            _stage.RightClick(inventory.Bag[1]);
            _stage.Refresh();
            var view = Views().Single();

            _stage.Drag(inventory.Bag[0], view.ItemSlot.Slot);

            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(_sword));
            Assert.That(view.Result.text, Is.EqualTo("A dead character takes no item orders."));
            Assert.That(view.EnhanceButton.interactable, Is.False);
        }

        [Test]
        public void Enhance_SendsWithInstance_HeldUntilResultOrTick()
        {
            var instance = _stage.CreateInstance(2);
            var view = OpenWithSword(instance);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 2);
            _stage.Refresh();

            _stage.Click(view.EnhanceButton);
            _stage.Click(view.EnhanceButton);
            Assert.That(_stage.Sent.Enhancements, Is.EqualTo(new[] { Attempt(0, instance, 1) }), "once");
            Assert.That(view.EnhanceButton.interactable, Is.False);
            _stage.Refresh();
            Assert.That(view.EnhanceButton.interactable, Is.False, "until a tick has run");

            Handle(0);
            Assert.That(view.EnhanceButton.interactable, Is.True);
            Assert.That(view.Result.text, Is.EqualTo("Enhanced to +3."));

            // A tick that never got the order ends the wait too, and tells nothing.
            _stage.Click(view.EnhanceButton);
            _stage.Tick();
            Assert.That(view.EnhanceButton.interactable, Is.True);
            Assert.That(view.Result.text, Is.Empty);
        }

        [Test]
        public void DropDuringAttempt_WaitsForResult()
        {
            Sim.Put(_stage.Bag, 2, "iron_sword", 1, instance: _stage.CreateInstance(7));
            var view = OpenWithSword(0);
            _stage.Click(view.EnhanceButton);

            _stage.Drag(Inventory().Bag[2], view.ItemSlot.Slot);
            Assert.That(view.ItemSlot.Slot.Count.enabled, Is.False, "the place is held");

            Handle(0);

            Assert.That(view.ItemSlot.Slot.Level.text, Is.EqualTo("+7"), "then it takes the drop");
            Assert.That(view.Result.text, Is.EqualTo("Enhanced to +1."));
        }

        [Test]
        public void Result_FromEvent_Success_Broken_Kept()
        {
            var config = _stage.Panel.Ui.Config;
            var view = OpenWithSword(0);
            _stage.Click(view.EnhanceButton);
            Handle(0);
            Assert.That(view.Result.text, Is.EqualTo("Enhanced to +1."));
            Assert.That(view.Result.color, Is.EqualTo(config.SuccessColor));
            Assert.That(view.ResultIcon.sprite.name, Is.EqualTo("result_success"));

            SetChance(1);
            Sim.Put(_stage.Bag, 2, "stable_weapon_scroll", 1);
            _stage.Refresh();
            _stage.Click(Offered(view).Single(scroll => scroll.BagSlot == 2).Slot.Slot);
            _stage.Click(view.EnhanceButton);
            Handle(1);
            Assert.That(view.Result.text, Is.EqualTo("Failed; the item stays."));
            Assert.That(view.Result.color, Is.EqualTo(config.TextColor));
            Assert.That(view.ResultIcon.sprite.name, Is.EqualTo("result_kept"));
            Assert.That(view.ItemSlot.Slot.Level.text, Is.EqualTo("+1"));

            Sim.Put(_stage.Bag, 3, "weapon_scroll", 1);
            _stage.Refresh();
            _stage.Click(Offered(view).Single(scroll => scroll.BagSlot == 3).Slot.Slot);
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);
            Handle(2);
            Assert.That(view.Result.text, Is.EqualTo("The item broke: 3 crystals in the bag."));
            Assert.That(view.Result.color, Is.EqualTo(config.WarningColor));
            Assert.That(view.ResultIcon.sprite.name, Is.EqualTo("result_broken"));
        }

        [Test]
        public void Result_MissedEvent_ToldFromItem_FreshItemSuccess()
        {
            var view = OpenWithSword(0);
            _stage.Click(view.EnhanceButton);
            Handle(0, ticks: 2);
            Assert.That(view.Result.text, Is.EqualTo("Enhanced to +1."), "a fresh item that got its instance");
            Assert.That(view.ItemSlot.Slot.Level.text, Is.EqualTo("+1"));

            // It goes on with the item's instance.
            var instance = Sim.SeenStack(_stage.Bag, 0).Instance;
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            SetChance(1);
            _stage.Refresh();
            _stage.Click(Offered(view).Single().Slot.Slot);
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);
            Assert.That(_stage.Sent.Enhancements.Last(), Is.EqualTo(Attempt(0, instance, 1)));
            Handle(1, ticks: 2);
            Assert.That(view.Result.text, Is.EqualTo("The item broke."), "its instance is gone");
        }

        [Test]
        public void Result_ItemMovedNotBroken_ShowsNothing()
        {
            var view = OpenWithSword(_stage.CreateInstance(2));
            _stage.Click(view.EnhanceButton);

            Sim.MoveItem(_stage.Bag, 0, _stage.Bag, 5);
            _stage.Refresh();
            // The attempt's tick passes, so the window ends it.
            _stage.Tick();

            Assert.That(view.Result.text, Is.Empty);
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
        }

        [Test]
        public void ItemChangedUnderWindow_EnhanceSendsNothing()
        {
            var view = OpenWithSword(0);

            Sim.Put(_stage.Bag, 0, "long_sword", 1);
            _stage.Click(view.EnhanceButton);

            Assert.That(_stage.Sent.Enhancements, Is.Empty);
            _stage.Refresh();
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
            Assert.That(view.EnhanceButton.interactable, Is.False);
        }

        [Test]
        public void ItemBroken_ItemPlaceEmptied_ResultShown()
        {
            // A fresh world's first roll is 0, a success even at 1 permille: rolled away.
            var random = Sim.GetSingleton<SimRandom>();
            random.Value.NextInt();
            Sim.SetSingleton(random);
            SetChance(1);
            var view = OpenWithSword(0);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 2);
            _stage.Refresh();
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);

            Handle(0);

            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
            Assert.That(view.Hint.gameObject.activeSelf, Is.True);
            Assert.That(view.Result.text, Is.EqualTo("The item broke: 3 crystals in the bag."));
            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_scroll), "the scroll's stack stays chosen");
            Assert.That(view.ScrollSlot.Slot.Count.enabled, Is.False, "one is left");
            Assert.That(view.EnhanceButton.interactable, Is.False);
        }

        /// <summary>A character's item breaks into its bag; the stash's into the stash (its window comes with Task 18, so its words are checked alone).</summary>
        [Test]
        public void EnhancementWindow_RiskyCharacterItem_WarnsBag_StashItemWarnsStash()
        {
            Sim.Equip(Hero, "iron_sword", MainHand);
            Sim.Put(_stage.Bag, 0, "weapon_scroll", 1);
            SetChance(600);
            var view = OpenFrom(0);
            _stage.Drag(Inventory().Equipment[MainHand], view.ItemSlot.Slot);

            Assert.That(view.Failure.text, Is.EqualTo("If it fails, the item breaks; its crystals go to the bag."), "a worn item");
            Assert.That(view.Failure.color, Is.EqualTo(_stage.Panel.Ui.Config.WarningColor));

            var words = new EnhancementWords();
            Assert.That(words.Risk(false), Is.EqualTo("If it fails, the item breaks; its crystals go to the bag."));
            Assert.That(words.Risk(true), Is.EqualTo("If it fails, the item breaks; its crystals go to the stash."));
        }

        /// <summary>A worn item into a full bag with a crystal stack one short of full, then a bag item into its own freed slot.</summary>
        [Test]
        public void ResultLine_NamesWhereCrystalsWent()
        {
            RollAwayFirst();
            SetChance(1);
            Sim.Equip(Hero, "iron_sword", MainHand);
            Sim.Put(_stage.Bag, 0, "weapon_scroll", 3);
            Sim.Put(_stage.Bag, 1, "crystal", 998);
            for (int slot = 2; slot < 20; slot++)
            {
                Sim.Put(_stage.Bag, slot, "leather_cap", 1);
            }

            var view = OpenFrom(0);
            _stage.Drag(Inventory().Equipment[MainHand], view.ItemSlot.Slot);
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);
            Handle(0);
            Assert.That(view.Result.text, Is.EqualTo("The item broke: 1 in bag, 2 in stash."));
            Assert.That(view.ResultIcon.sprite.name, Is.EqualTo("result_broken"));
            // Neither place gets more than one item's whole yield.
            int most = MostShippedCrystalYield();
            foreach (var (bag, stash) in new[] { (most, most), (most, 0), (0, most) })
            {
                string line = new EnhancementWords().Broken(bag, stash);
                Assert.That(view.Result.GetPreferredValues(line).x, Is.LessThanOrEqualTo(view.Result.rectTransform.rect.width), $"the shipped content's most, {most}, fits the line whole: {line}");
            }

            Sim.Put(_stage.Bag, 2, "iron_sword", 1);
            _stage.Refresh();
            _stage.Drag(Inventory().Bag[2], view.ItemSlot.Slot);
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);
            Handle(1);
            Assert.That(view.Result.text, Is.EqualTo("The item broke: 3 crystals in the bag."));

            var words = new EnhancementWords();
            Assert.That(words.Broken(0, 3), Is.EqualTo("The item broke: 3 crystals in the stash."));
            Assert.That(words.Broken(0, 0), Is.EqualTo("The item broke."), "a cheap item gives none");
        }

        /// <summary>The bag and the stash can't take the crystals of a worn sword: they go over the stash's capacity, nothing is refused.</summary>
        [Test]
        public void RiskyAttempt_BagAndStashFull_BreaksCrystalsInTheStash()
        {
            RollAwayFirst();
            SetChance(1);
            Sim.SetSingleton(new SharedStash { Capacity = 1 });
            Sim.Put(_stage.Stash, 0, "leather_cap", 1);
            Sim.Equip(Hero, "iron_sword", MainHand);
            Sim.Put(_stage.Bag, 0, "weapon_scroll", 2);
            Sim.Give(Hero, "leather_cap", Sim.EntityManager.GetBuffer<InventorySlot>(Hero, true).Length - 1);
            var view = OpenFrom(0);
            _stage.Drag(Inventory().Equipment[MainHand], view.ItemSlot.Slot);
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);

            Handle(0);

            Assert.That(_stage.BarView.Rejection.activeSelf, Is.False);
            Assert.That(view.Result.text, Is.EqualTo("The item broke: 3 crystals in the stash."));
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
            Assert.That(Sim.SeenStack(_stage.Bag, 0).Count, Is.EqualTo(1), "one scroll used");
        }

        /// <summary>A frame that missed the event tells the break from the instance that is gone, without the crystals.</summary>
        [Test]
        public void ResultLine_EventMissed_ItemBroke()
        {
            RollAwayFirst();
            SetChance(1);
            var view = OpenWithSword(1);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 2);
            _stage.Refresh();
            _stage.Click(view.EnhanceButton);
            _stage.Click(_stage.Parts.Confirm.YesButton);

            Handle(0, ticks: 2);

            Assert.That(view.Result.text, Is.EqualTo("The item broke."));
            Assert.That(view.ResultIcon.sprite.name, Is.EqualTo("result_broken"));
        }

        /// <summary>The pooled view of the hero's window, after an attempt, shows another's scroll and nothing of the hero's.</summary>
        [Test]
        public void Reopen_ForAnotherCharacter_ShowsOnlyItsData()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(Sim.InventoryOf(other), 0, "stable_weapon_scroll", 3);
            var hers = OpenWithSword(0);
            _stage.Click(hers.EnhanceButton);
            Handle(0);
            Assert.That(hers.Result.text, Is.EqualTo("Enhanced to +1."), "precondition");
            CloseEnhancement(Hero);

            _stage.RightClick(_stage.Open(other).Bag[0]);
            _stage.Refresh();
            var others = Views().Single();

            Assert.That(others, Is.SameAs(hers), "the pooled view");
            Assert.That(others.Frame.Title.text, Is.EqualTo("Enhance: Mira"));
            Assert.That(others.ScrollSlot.Item.Id, Is.EqualTo(_stable));
            Assert.That(others.ScrollSlot.Slot.Count.text, Is.EqualTo("3"));
            Assert.That(others.ItemSlot.Item.IsNone, Is.True);
            Assert.That(Offered(others).Select(scroll => scroll.Slot.Item.Id), Is.EqualTo(new[] { _stable }));
        }

        /// <summary>Closed grown and after an attempt, it opens again with empty places, no result and the prefab's height.</summary>
        [Test]
        public void Reopen_EnhancementPlacesAndResultLineEmpty_HeightAsPrefab()
        {
            var prefab = _stage.Panel.Ui.Config.WindowPrefabs.Single(window => window.Id == WindowId.Enhancement).Prefab.Rect.sizeDelta;
            var hers = OpenWithSword(0);
            _stage.Click(hers.EnhanceButton);
            Handle(0);
            hers.Frame.Rect.sizeDelta += new Vector2(0f, 40f);
            CloseEnhancement(Hero);

            _stage.Panel.Windows.Open(WindowId.Enhancement, Hero);

            Assert.That(hers.Frame.gameObject.activeSelf, Is.True, "the pooled view");
            Assert.That(hers.Frame.Rect.sizeDelta, Is.EqualTo(prefab));
            Assert.That(hers.ItemSlot.Item.IsNone && hers.ScrollSlot.Item.IsNone, Is.True);
            Assert.That(hers.Result.text, Is.Empty);
            Assert.That(hers.ResultIcon.enabled, Is.False);
            Assert.That(hers.Lines.activeSelf, Is.False);
            Assert.That(hers.Hint.gameObject.activeSelf, Is.True);
        }

        /// <summary>Only the newest opening's controller hears Enhance: one attempt.</summary>
        [Test]
        public void Reopen_ButtonClickSendsOnce()
        {
            OpenWithSword(0);
            CloseEnhancement(Hero);
            var view = OpenFrom(1);
            _stage.Drag(Inventory().Bag[0], view.ItemSlot.Slot);

            _stage.Click(view.EnhanceButton);

            Assert.That(_stage.Sent.Enhancements, Is.EqualTo(new[] { Attempt(0, Entity.Null, 1) }));
        }

        /// <summary>A fresh world's first roll is 0, a success even at 1 permille: rolled away.</summary>
        private void RollAwayFirst()
        {
            var random = Sim.GetSingleton<SimRandom>();
            random.Value.NextInt();
            Sim.SetSingleton(random);
        }

        private void CloseEnhancement(Entity character)
        {
            _stage.Panel.Windows.Open(WindowId.Enhancement, character);
            _stage.Panel.Windows.TryCloseFocused();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, character), Is.False);
        }

        /// <summary>The shipped catalog with a copy of the cloth armor that can be enhanced, as the window takes only such an item.</summary>
        private ContentCatalog CopyWithEnhanceableClothArmor()
        {
            var catalog = Object.Instantiate(new ShippedContent().LoadCatalog());
            int index = catalog.Assets.FindIndex(asset => asset is ItemAsset item && item.name == "cloth_armor");
            var armor = (ItemAsset)Object.Instantiate(catalog.Assets[index]);
            armor.name = "cloth_armor";
            armor.MaxEnhancementLevel = 5;
            catalog.Assets[index] = armor;
            _copies.Add(catalog);
            _copies.Add(armor);
            return catalog;
        }

        /// <summary>An iron sword in the bag's first slot and a weapon scroll in its second; the window opened from the scroll, with the sword dragged in.</summary>
        private EnhancementView OpenWithSword(int level)
        {
            return OpenWithSword(level > 0 ? _stage.CreateInstance(level) : Entity.Null);
        }

        private EnhancementView OpenWithSword(Entity instance)
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: instance);
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 1);
            var view = OpenFrom(1);
            _stage.Drag(Inventory().Bag[0], view.ItemSlot.Slot);
            return view;
        }

        private EnhancementView OpenFrom(int scrollSlot)
        {
            return OpenFrom(_stage, scrollSlot);
        }

        /// <summary>A right click on a scroll of the hero's open inventory, and the frame after it.</summary>
        private EnhancementView OpenFrom(InventoryStage stage, int scrollSlot)
        {
            stage.RightClick(Inventory(stage).Bag[scrollSlot]);
            stage.Refresh();
            return Views(stage).Single();
        }

        private InventoryView Inventory(InventoryStage? stage = null)
        {
            stage ??= _stage;
            var open = stage.Panel.Ui.Canvas.GetComponentsInChildren<InventoryView>();
            return open.Length > 0 ? open[0] : stage.Open();
        }

        private EnhancementView[] Views(InventoryStage? stage = null)
        {
            return (stage ?? _stage).Panel.Ui.Canvas.GetComponentsInChildren<EnhancementView>();
        }

        /// <summary>Decision 12: the stash's own window, keyed by the stash; its item and its scrolls are the stash's.</summary>
        [Test]
        public void Stash_TitleEnhanceStash_ItemFromStashOnly_ScrollsFromStash()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 2);
            Sim.Put(_stage.Stash, 2, "weapon_scroll", 3);
            Sim.Put(_stage.Stash, 3, "armor_scroll", 1);
            Sim.Put(_stage.Bag, 0, "iron_sword", 1);
            Sim.Put(_stage.Bag, 1, "stable_weapon_scroll", 1);
            var inventory = _stage.Open();
            var stash = _stage.OpenStash();

            _stage.RightClick(_stage.StashSlot(stash, 2));
            _stage.Refresh();
            var view = Views(_stage).Single();

            Assert.That(view.Frame.Title.text, Is.EqualTo("Enhance: Stash"));
            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_scroll));
            _stage.BeginDrag(inventory.Bag[0]);
            Assert.That(view.ItemSlot.Slot.Lit.enabled, Is.False, "a character's item");
            _stage.DropOn(inventory.Bag[0], view.ItemSlot.Slot);
            Assert.That(view.Result.text, Is.EqualTo("Only the stash's own items go here."));
            Assert.That(view.ItemSlot.Item.IsNone, Is.True);
            _stage.Drag(inventory.Bag[1], view.ScrollSlot.Slot);
            Assert.That(view.ScrollSlot.Item.Id, Is.EqualTo(_scroll), "a character's scroll stays out too");

            _stage.BeginDrag(_stage.StashSlot(stash, 0));
            Assert.That(view.ItemSlot.Slot.Lit.enabled, Is.True);
            _stage.DropOn(_stage.StashSlot(stash, 0), view.ItemSlot.Slot);
            _stage.Refresh();
            Assert.That(view.ItemSlot.Item.Id, Is.EqualTo(_sword));
            Assert.That(Offered(view).Select(scroll => scroll.Slot.Item.Id), Is.EqualTo(new[] { _scroll }), "the stash's fitting scrolls, not the bag's");
            _stage.Click(view.EnhanceButton);
            Assert.That(_stage.Sent.Enhancements, Is.EqualTo(new[] { new SentEnhancement(_stage.Stash, 0, _sword, Entity.Null, _stage.Stash, 2, _scroll) }));
        }

        private BonusRowView[] Shown(EnhancementView view)
        {
            return view.Bonuses.Where(row => row.gameObject.activeSelf).ToArray();
        }

        private ScrollChoiceView[] Offered(EnhancementView view)
        {
            return view.Scrolls.Where(scroll => scroll.gameObject.activeSelf).ToArray();
        }

        private SentEnhancement Attempt(int slot, Entity instance, int scrollSlot, string scroll = "weapon_scroll")
        {
            return new SentEnhancement(_stage.Bag, slot, _sword, instance, _stage.Bag, scrollSlot, new ContentId(scroll));
        }

        /// <summary>The attempt sent last, as the simulation handles it, and the frame after the ticks.</summary>
        private void Handle(int sentBefore, int ticks = 1)
        {
            Assert.That(_stage.Sent.Enhancements, Has.Count.EqualTo(sentBefore + 1), "precondition: it was sent");
            Sim.Queue(_stage.Sent.Enhancements.Last().Request);
            Sim.Tick(ticks);
            _stage.Refresh();
        }

        /// <summary>The same chance at every level.</summary>
        private void SetChance(int permille)
        {
            var rules = new EnhancementRules();
            for (int level = 0; level < 10; level++)
            {
                rules.SuccessChancePermille.Add(permille);
            }

            Sim.SetSingleton(rules);
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>The crystals the shipped content's dearest enhanceable item breaks into (its price over the crystal's, which the bake holds equal to CrystalValue).</summary>
        private int MostShippedCrystalYield()
        {
            var items = new ShippedContent().LoadCatalog().Assets.OfType<ItemAsset>().ToList();
            int crystalValue = items.Single(item => item.name == "crystal").Price;
            return items.Where(item => item.MaxEnhancementLevel > 0).Max(item => item.Price) / crystalValue;
        }
    }
}
