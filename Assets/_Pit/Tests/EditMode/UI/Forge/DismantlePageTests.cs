using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Village;
using Pit.UI.Windowing;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Forge
{
    /// <summary>
    /// What the player does on the shipped forge window's Dismantle tab (decisions 42 to 44) and what it sends. The test
    /// content's crystal is worth 500 gold: of what can be enhanced, iron_sword (1500) gives 3 crystals, great_axe (3000) 6
    /// and long_sword (4000) 8; rusty_sword, rat_tail and the crystal itself can't be dismantled. A frame here syncs the
    /// rejections before the windows, as the presentation loop does.
    /// </summary>
    public sealed class DismantlePageTests
    {
        private const string Dropped = "A listed item changed; it left the list.";
        private const int Many = 1000;
        private InventoryStage _stage = null!;
        private int _delivered;

        private SimTestWorld Sim => _stage.Sim;

        private RecordingItemSender Sent => _stage.Sent;

        private UiConfig Config => _stage.Panel.Ui.Config;

        private WindowStack Windows => _stage.Panel.Windows;

        private Tooltip Tooltip => _stage.Parts.Tooltip;

        private ConfirmDialog Confirm => _stage.Parts.Confirm;

        [SetUp]
        public void SetUp()
        {
            _delivered = 0;
            _stage = new InventoryStage(hasEnhancement: true);
            try
            {
                _stage.Tick();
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
            _stage?.Dispose();
        }

        [Test]
        public void Grid_OnlyDismantlableByKind_LockedDimmed_NotListed_TooltipSaysWhy()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 5);
            Sim.Put(_stage.Stash, 2, "rusty_sword", 1);
            Sim.Put(_stage.Stash, 3, "great_axe", 1, isLocked: true);
            Sim.Put(_stage.Stash, 4, "long_sword", 1);
            Sim.Put(_stage.Stash, 5, "crystal", 9);
            var view = Open();

            Assert.That(Grid(view).Select(slot => slot.Item.Id), Is.EquivalentTo(Ids("iron_sword", "great_axe", "long_sword")), "what can be dismantled by kind, the lock not asked");
            var axe = SlotOf(view, 3);
            Assert.That(axe.Item.Place, Is.EqualTo(ItemPlace.DismantleDimmed), "the locked one dimmed");
            Assert.That(axe.Item.IsLocked, Is.True, "with its padlock");
            Assert.That(SlotOf(view, 0).Item.Place, Is.EqualTo(ItemPlace.DismantleItem));

            _stage.RightClick(axe);
            Frame();
            Assert.That(ListedItems(view), Is.Empty, "a locked item lists nothing");
            Assert.That(view.DismantleMessage.text, Is.EqualTo("Locked items can't be dismantled."), "the window's line says why");

            _stage.Hover(axe);
            Assert.That(Lines(), Does.Contain("Locked items can't be dismantled."));
            Assert.That(Lines(), Has.None.StartsWith("Right click"));
        }

        [Test]
        public void Grid_Empty_NothingToDismantle_NothingFound_EverythingListed()
        {
            Sim.Put(_stage.Stash, 0, "rat_tail", 5);
            var view = Open();
            Assert.That(Shown(view), Is.EqualTo("Nothing to dismantle."), "nothing that can be");

            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            Tick();
            Assert.That(Shown(view), Is.Empty);

            Find(view, "axe");
            Assert.That(Shown(view), Is.EqualTo("Nothing found."));

            Find(view, "");
            _stage.RightClick(Grid(view)[0]);
            Frame();
            Assert.That(Shown(view), Is.EqualTo("Everything is in the list."));
        }

        [Test]
        public void ListedSlot_LeavesGrid()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "iron_sword", 1);
            var view = Open();

            _stage.RightClick(SlotOf(view, 0));
            Frame();

            Assert.That(Grid(view).Select(StashSlot), Is.EqualTo(new[] { 1 }), "the listed slot left the grid");
            Assert.That(ListedItems(view), Is.EqualTo(Ids("iron_sword")));
        }

        [Test]
        public void RightClick_ListsSlot_RightClickLine_ReturnsIt_LeftClickCard_NoPadlock()
        {
            var instance = _stage.CreateInstance(4);
            Sim.Put(_stage.Stash, 0, "long_sword", 1, instance: instance);
            var card = _stage.Parts.Card;
            var view = Open();

            _stage.Click(Grid(view)[0]);
            Assert.That(card.IsOpen, Is.True, "a left click shows the card");
            Assert.That(card.Lock.gameObject.activeSelf, Is.False, "no padlock");
            card.TryClose();
            Assert.That(ListedItems(view), Is.Empty, "and lists nothing");

            _stage.RightClick(Grid(view)[0]);
            Frame();
            var line = ListSlots(view).Single();
            Assert.That((line.Item.Id, line.Item.Instance, line.Item.Level), Is.EqualTo((Id("long_sword"), instance, 4)), "a line is the slot as seen");
            Assert.That(Grid(view), Is.Empty);

            _stage.Click(line);
            Assert.That(card.IsOpen, Is.True, "a left click on a line shows its card");
            Assert.That(card.Lock.gameObject.activeSelf, Is.False);
            card.TryClose();
            Assert.That(ListedItems(view), Has.Length.EqualTo(1), "the click took nothing back");

            _stage.RightClick(line);
            Frame();
            Assert.That(ListedItems(view), Is.Empty, "a right click takes it back");
            Assert.That(Grid(view).Select(StashSlot), Is.EqualTo(new[] { 0 }));
        }

        [Test]
        public void TipsAndCardLines_RightClickHints_CrystalsOfTheItem()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "great_axe", 1);
            var card = _stage.Parts.Card;
            var view = Open();

            _stage.Hover(SlotOf(view, 0));
            Assert.That(Lines(), Does.Contain("Crystals: 3"));
            Assert.That(Lines().Last(), Is.EqualTo("Right click: to the list"));
            AssertLastLineColor(Config.HintColor);
            _stage.Click(SlotOf(view, 0));
            Assert.That(default(DrawnText).Of(card.Box.Description).Split('\n').Last(), Is.EqualTo("Right click: to the list"), "the card's last line");
            card.TryClose();

            _stage.RightClick(SlotOf(view, 1));
            Frame();
            var line = ListSlots(view).Single();
            _stage.Hover(line);
            Assert.That(Lines(), Does.Contain("Crystals: 6"));
            Assert.That(Lines().Last(), Is.EqualTo("Right click: back"));
            AssertLastLineColor(Config.HintColor);
            _stage.Click(line);
            Assert.That(default(DrawnText).Of(card.Box.Description).Split('\n').Last(), Is.EqualTo("Right click: back"));
        }

        [Test]
        public void List_UpToCapacity_ThenFull_CountNofM()
        {
            Config.DismantleListCapacity = 3;
            for (int i = 0; i < 4; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var view = Open();
            Assert.That(view.DismantleCount.text, Is.EqualTo("0/3"));
            Assert.That(view.DismantleCount.color, Is.EqualTo(Config.TextColor));

            for (int i = 0; i < 3; i++)
            {
                _stage.RightClick(SlotOf(view, i));
                Frame();
            }

            Assert.That(view.DismantleCount.text, Is.EqualTo("3/3"));
            Assert.That(view.DismantleCount.color, Is.EqualTo(Config.WarningColor), "full");
            _stage.RightClick(SlotOf(view, 3));
            Frame();
            Assert.That(ListedItems(view), Has.Length.EqualTo(3), "nothing past the capacity");
            Assert.That(view.DismantleMessage.text, Is.EqualTo("The list is full."));
        }

        /// <summary>DismantleItemSystem gives one yield per line, whatever the slot's count: the window shows the same.</summary>
        [Test]
        public void Crystals_OneYieldPerLine_AsTheSimulationGives()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 2);
            var view = Open();
            _stage.RightClick(SlotOf(view, 0));
            Frame();

            var rule = new DismantleRule(Sim.GetSingleton<ContentDatabase>().Blob, Sim.GetSingleton<EconomyRules>());
            Assert.That(view.CrystalsAmount.text, Is.EqualTo(rule.CrystalsOf(Id("iron_sword")).ToString()), "one yield for the line");
        }

        [Test]
        public void Crystals_SumOfYields()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "great_axe", 1);
            Sim.Put(_stage.Stash, 2, "iron_sword", 1, instance: _stage.CreateInstance(4));
            var view = Open();
            Assert.That(view.CrystalsAmount.text, Is.EqualTo("0"));
            Assert.That(view.CrystalsIcon.sprite, Is.SameAs(_stage.Panel.Assets.ItemIcon(Id("crystal"))), "the crystal item's icon");

            for (int slot = 0; slot < 3; slot++)
            {
                _stage.RightClick(SlotOf(view, slot));
                Frame();
            }

            Assert.That(view.CrystalsAmount.text, Is.EqualTo("12"), "3 + 6 + 3: the level adds nothing");
            var rule = new DismantleRule(Sim.GetSingleton<ContentDatabase>().Blob, Sim.GetSingleton<EconomyRules>());
            Assert.That(2 * rule.CrystalsOf(Id("iron_sword")) + rule.CrystalsOf(Id("great_axe")), Is.EqualTo(12), "as the rule gives");
        }

        [Test]
        public void Dismantle_EmptyList_Off_TooltipSaysWhy_WaitingSaysWaiting()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            var view = Open();

            Assert.That(view.Dismantle.interactable, Is.False);
            Assert.That(view.DismantleReset.interactable, Is.False);
            Assert.That(TipOf(view.DismantleTip), Is.EqualTo("The list is empty."));
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.IsOpen, Is.False, "nothing asked");

            _stage.RightClick(SlotOf(view, 0));
            Frame();
            Assert.That(view.Dismantle.interactable, Is.True);
            Assert.That(view.DismantleReset.interactable, Is.True);
            Assert.That(TipOf(view.DismantleTip), Is.Empty);

            AskAndConfirm(view);
            Assert.That(view.Dismantle.interactable, Is.False, "waiting");
            Assert.That(view.DismantleReset.interactable, Is.False);
            Assert.That(TipOf(view.DismantleTip), Is.EqualTo("Waiting for the forge's answer."));
            _stage.RightClick(ListSlots(view)[0]);
            _stage.Click(view.DismantleReset);
            Frame();
            Assert.That(ListedItems(view), Has.Length.EqualTo(1), "frozen while waiting");
        }

        [Test]
        public void Dismantle_AsksFirst_TitledDismantle_NamesCountCrystals_EnhancedLoseLevels()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "great_axe", 1);
            Sim.Put(_stage.Stash, 2, "long_sword", 1);
            Sim.Put(_stage.Stash, 3, "iron_sword", 1, instance: _stage.CreateInstance(2));
            var view = Open();
            _stage.RightClick(SlotOf(view, 0));
            Frame();

            _stage.Click(view.Dismantle);
            Assert.That(Confirm.IsOpen, Is.True);
            Assert.That(Confirm.Title.text, Is.EqualTo("Dismantle"));
            Assert.That(Confirm.Question.text, Is.EqualTo("Dismantle 1 item into 3 crystals?"));
            Assert.That(Sent.Dismantles, Is.Empty, "asked first");
            _stage.Click(Confirm.NoButton);
            Assert.That(Sent.Dismantles, Is.Empty, "No sends nothing");

            _stage.RightClick(SlotOf(view, 1));
            _stage.RightClick(SlotOf(view, 2));
            Frame();
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.Question.text, Is.EqualTo("Dismantle 3 items into 17 crystals?"));
            _stage.Click(Confirm.NoButton);

            _stage.RightClick(SlotOf(view, 3));
            Frame();
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.Question.text, Is.EqualTo("Dismantle 4 items into 20 crystals?\nEnhanced items lose their levels."), "a listed item is enhanced");
            Assert.That(Sent.Dismantles, Is.Empty);
        }

        [Test]
        public void Dismantle_Yes_SendsOneDealWithEveryLine_Waits_EmptiedWhenDone_KeptWhenRefused()
        {
            var instance = _stage.CreateInstance(3);
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "long_sword", 1, instance: instance);
            Sim.Put(_stage.Stash, 2, "great_axe", 1);
            var view = Open();
            _stage.RightClick(SlotOf(view, 1));
            _stage.RightClick(SlotOf(view, 0));
            Frame();

            AskAndConfirm(view);
            var lines = Sent.Dismantles.Single();
            Assert.That(lines.Select(line => (line.Slot, line.ItemId, line.Instance)), Is.EqualTo(new[] { (1, Id("long_sword"), instance), (0, Id("iron_sword"), Entity.Null) }), "every line, in the list's order, naming what was seen");
            Assert.That(ListedItems(view), Has.Length.EqualTo(2), "kept while waiting");

            Deliver();
            Assert.That(Sim.Answers.Dismantle.IsDone, Is.True, "precondition: done");
            Assert.That(ListedItems(view), Is.Empty, "emptied when done");
            Assert.That(Sim.SeenStack(_stage.Stash, 0).ItemId, Is.Not.EqualTo(Id("iron_sword")), "dismantled (the crystals may take its slot)");
            Assert.That(Sim.SeenStack(_stage.Stash, 1).ItemId, Is.Not.EqualTo(Id("long_sword")), "dismantled");
            Assert.That(view.DismantleMessage.text, Is.Empty);
            Assert.That(TipOf(view.DismantleTip), Is.EqualTo("The list is empty."), "no longer waiting");

            _stage.RightClick(SlotOf(view, 2));
            Frame();
            AskAndConfirm(view);
            var answers = Sim.GetSingleton<ShopDealAnswers>();
            answers.Dismantle.Refuse((ulong)Sent.Dismantles.Count, ItemRefusals.NotDismantlable);
            Sim.SetSingleton(answers);
            _delivered = Sent.Dismantles.Count;
            Frame();
            Assert.That(ListedItems(view), Is.EqualTo(Ids("great_axe")), "kept when refused");
            Assert.That(view.DismantleMessage.text, Is.EqualTo("This item can't be dismantled."), "the reason on the window's line");
            Assert.That(view.Dismantle.interactable, Is.True, "to be confirmed again");
        }

        /// <summary>Decision 38's pattern: the window says only the dismantle system's own words, each of them.</summary>
        [Test]
        public void Refusal_EveryDismantleWord_ShownAsOwn_OthersNot()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            var view = Open();
            var words = new[] { ShopRefusals.Empty, ShopRefusals.SlotTwice, ItemRefusals.SlotChanged, ItemRefusals.NotDismantlable, ItemRefusals.Locked, ItemRefusals.StashFull, ShopRefusals.NoGold };
            foreach (string word in words)
            {
                _stage.RightClick(SlotOf(view, 0));
                Frame();
                AskAndConfirm(view);
                var answers = Sim.GetSingleton<ShopDealAnswers>();
                answers.Dismantle.Refuse((ulong)Sent.Dismantles.Count, word);
                Sim.SetSingleton(answers);
                Frame();
                Assert.That(view.DismantleMessage.text, Is.EqualTo(word == ShopRefusals.NoGold ? "" : word), word);
                Assert.That(ListedItems(view), Has.Length.EqualTo(1), $"{word}: kept");
                _stage.Click(view.DismantleReset);
                for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
                {
                    Frame();
                }
            }
        }

        /// <summary>Review Focus 2 for M5: Yes, then Dismantle again before the answer, sends one deal.</summary>
        [Test]
        public void Dismantle_YesTwice_SendsOneDeal()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            var view = Open();
            _stage.RightClick(SlotOf(view, 0));
            Frame();

            _stage.Click(view.Dismantle);
            _stage.Click(Confirm.YesButton);
            _stage.Click(view.Dismantle);
            if (Confirm.IsOpen)
            {
                _stage.Click(Confirm.YesButton);
            }

            Frame();
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.IsOpen, Is.False, "nothing asked while waiting");
            Assert.That(Sent.Dismantles, Has.Count.EqualTo(1));
        }

        /// <summary>Review Focus 1 for M5: a listed slot refilled with another instance before Yes drops its line, said once; Yes then sends nothing.</summary>
        [Test]
        public void Dismantle_SlotChangedBeforeConfirm_LineDrops_SaidOnce()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "great_axe", 1);
            var view = Open();
            _stage.RightClick(SlotOf(view, 0));
            _stage.RightClick(SlotOf(view, 1));
            Frame();
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.IsOpen, Is.True, "precondition");

            Sim.Put(_stage.Stash, 0, "iron_sword", 1, instance: _stage.CreateInstance(5));
            Tick();

            Assert.That(ListedItems(view), Is.EqualTo(Ids("great_axe")), "the refilled slot's line dropped");
            Assert.That(view.DismantleMessage.text, Is.EqualTo(Dropped));
            _stage.Click(Confirm.YesButton);
            Assert.That(Sent.Dismantles, Is.Empty, "the list changed after the question: nothing sent");

            for (int i = 0; i <= Config.RejectionSeconds + 1f; i++)
            {
                Frame();
            }

            Assert.That(view.DismantleMessage.text, Is.Empty, "said once");
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.Question.text, Is.EqualTo("Dismantle 1 item into 6 crystals?"), "asked anew");
        }

        [Test]
        public void Dismantle_LeavingHubWhileAsking_SendsNothing()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            var view = Open();
            _stage.RightClick(SlotOf(view, 0));
            Frame();
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.IsOpen, Is.True, "precondition");

            var other = Sim.Hire("Mira", "warrior");
            var group = Sim.CreateGroup(other);
            Sim.SendGroup(group, "arena");
            Sim.Observe(group);
            Tick();
            Frame();

            Assert.That(_stage.Panel.Watched.IsHub, Is.False, "precondition: a location watched");
            Assert.That(Windows.IsOpen(WindowId.Forge), Is.False);
            Assert.That(Confirm.IsOpen, Is.False, "the question went with the window");
            Confirm.YesButton.onClick.Invoke();
            Assert.That(Sent.Dismantles, Is.Empty);
        }

        [Test]
        public void Search_FiltersGrid_ListUntouched()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "great_axe", 1);
            Sim.Put(_stage.Stash, 2, "long_sword", 1);
            Sim.Put(_stage.Stash, 3, "iron_helmet", 1);
            var view = Open();
            _stage.RightClick(SlotOf(view, 2));
            Frame();

            Find(view, "IRON");

            Assert.That(Grid(view).Select(slot => slot.Item.Id), Is.EquivalentTo(Ids("iron_sword", "iron_helmet")), "the name, case ignored");
            Assert.That(ListedItems(view), Is.EqualTo(Ids("long_sword")), "the list untouched");
            Assert.That(view.DismantleCount.text, Is.EqualTo($"1/{Config.DismantleListCapacity}"));
            _stage.RightClick(SlotOf(view, 3));
            Frame();
            Assert.That(ListedItems(view), Is.EqualTo(Ids("long_sword", "iron_helmet")), "a right click lists the item under the pointer");
        }

        [Test]
        public void SwitchTabAndBack_KeepsList_ReopenEmpty()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "great_axe", 1);
            var view = Open();
            _stage.RightClick(SlotOf(view, 1));
            Find(view, "iron");

            ShowTab(view, ForgeTab.Craft);
            Assert.That(view.DismantlePage.activeSelf, Is.False);
            ShowTab(view, ForgeTab.Dismantle);
            Assert.That(ListedItems(view), Is.EqualTo(Ids("great_axe")), "the list kept");
            Assert.That(view.DismantleSearch.Text, Is.EqualTo("iron"), "the search kept");

            Windows.TryCloseFocused();
            // A reopening takes the pooled view forgotten, on Craft: Dismantle draws nothing until it is shown.
            new BuildingWindows(Windows, _stage.Panel.Assets).Open(BuildingKind.Forge);
            Frame();
            Assert.That(view.CrystalsIcon.enabled, Is.False, "the forgotten view shows no crystal icon");
            Assert.That(view.CrystalsIcon.sprite, Is.Null);
            var again = Open();
            Assert.That(again, Is.SameAs(view), "the pooled view");
            Assert.That(ListedItems(again), Is.Empty, "a reopening's list is empty");
            Assert.That(again.DismantleSearch.Text, Is.Empty);
            Assert.That(Grid(again).Select(StashSlot), Is.EquivalentTo(new[] { 0, 1 }));
            Assert.That(again.DismantleScroll.content.anchoredPosition, Is.EqualTo(Vector2.zero));
            Assert.That(again.DismantleMessage.text, Is.Empty);
        }

        /// <summary>Review Focus 3 for M5: the grid over a 1000-item stash keeps a screenful of views; scrolling it and still frames allocate nothing.</summary>
        [Test]
        public void ThousandItems_OnlyShownSlotsHaveViews_ScrollNoAllocation()
        {
            for (int i = 0; i < Many; i++)
            {
                Sim.Put(_stage.Stash, i, i % 2 == 0 ? "iron_sword" : "rat_tail", 1);
            }

            var view = Open();
            var window = Windows.Open(WindowId.Forge);
            int columns = Config.DismantleGridColumns;
            int shown = columns * Config.DismantleGridRows;
            Assert.That(view.DismantleGrid.ViewCount, Is.EqualTo(shown));
            Assert.That(view.DismantleScroll.content.GetComponentsInChildren<ItemSlotView>(true), Has.Length.EqualTo(shown + 1), "and the template");
            Assert.That(view.DismantleScroll.content.sizeDelta.y, Is.EqualTo((Many / 2 + columns - 1) / columns * view.SlotPitch), "the swords' rows");
            for (int i = 0; i < 3; i++)
            {
                _stage.RightClick(Grid(view)[0]);
                Frame();
            }

            float now = 1000f;
            for (int row = 0; row < 20; row++)
            {
                ScrollTo(view, row);
                window.Refresh(now += 0.05f);
            }

            int next = 20;
            Assert.That(() =>
            {
                for (int i = 0; i < 40; i++)
                {
                    ScrollTo(view, next++);
                    window.Refresh(now += 0.05f);
                }
            }, Is.Not.AllocatingGCMemory(), "scrolled");
            Assert.That(view.DismantleGrid.FirstRow, Is.EqualTo(next - 1));
            Assert.That(() =>
            {
                for (int i = 0; i < 60; i++)
                {
                    window.Refresh(now += 0.05f);
                }
            }, Is.Not.AllocatingGCMemory(), "still");
        }

        /// <summary>Milestone review (M5): the rule is made again when any field of the economy's rules changed, not only the crystal's.</summary>
        [Test]
        public void Rule_AnyEconomyFieldChanged_MadeAgain()
        {
            Open();
            var reader = ((ForgeController)Windows.Open(WindowId.Forge)).Reader;
            foreach (var field in typeof(EconomyRules).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                uint version = reader.DismantleVersion;
                object rules = Sim.GetSingleton<EconomyRules>();
                field.SetValue(rules, Changed(field.GetValue(rules)));
                Sim.SetSingleton((EconomyRules)rules);

                Frame();

                Assert.That(reader.DismantleVersion, Is.Not.EqualTo(version), field.Name);
            }

            uint steady = reader.DismantleVersion;
            Frame();
            Assert.That(reader.DismantleVersion, Is.EqualTo(steady), "unchanged rules: not made again");
        }

        private ForgeView Open()
        {
            Frame();
            new BuildingWindows(Windows, _stage.Panel.Assets).Open(BuildingKind.Forge);
            Frame();
            var view = _stage.Panel.Ui.Canvas.GetComponentsInChildren<ForgeView>().Single();
            ShowTab(view, ForgeTab.Dismantle);
            return view;
        }

        private void ShowTab(ForgeView view, ForgeTab tab)
        {
            _stage.Click(view.Tabs[(int)tab]);
            Frame();
        }

        /// <summary>Asked and answered Yes.</summary>
        private void AskAndConfirm(ForgeView view)
        {
            _stage.Click(view.Dismantle);
            Assert.That(Confirm.IsOpen, Is.True, "precondition: asked");
            _stage.Click(Confirm.YesButton);
            Frame();
        }

        private void Find(ForgeView view, string text)
        {
            view.DismantleSearch.Field.text = text;
            Frame();
        }

        private void ScrollTo(ForgeView view, int row)
        {
            view.DismantleScroll.content.anchoredPosition = new Vector2(0f, row * view.SlotPitch);
        }

        /// <summary>The grid's empty text while shown; empty while hidden.</summary>
        private string Shown(ForgeView view)
        {
            return view.DismantleEmpty.gameObject.activeSelf ? view.DismantleEmpty.text : "";
        }

        /// <summary>The grid's slots shown now, in their places' order.</summary>
        private ItemSlotView[] Grid(ForgeView view)
        {
            var grid = view.DismantleGrid;
            return Enumerable.Range(0, grid.ViewCount).Where(slot => grid.PlaceOf(slot) >= 0).OrderBy(grid.PlaceOf).Select(grid.ViewAt).ToArray();
        }

        /// <summary>The list's slots holding a line, in the lines' order.</summary>
        private ItemSlotView[] ListSlots(ForgeView view)
        {
            var list = view.DismantleList;
            return Enumerable.Range(0, list.ViewCount).Where(slot => list.PlaceOf(slot) >= 0 && !list.ViewAt(slot).Item.IsNone).OrderBy(list.PlaceOf).Select(list.ViewAt).ToArray();
        }

        private ContentId[] ListedItems(ForgeView view)
        {
            return ListSlots(view).Select(slot => slot.Item.Id).ToArray();
        }

        /// <summary>The stash slot a grid slot shows.</summary>
        private int StashSlot(ItemSlotView slot)
        {
            var grid = _stage.Panel.Ui.Canvas.GetComponentsInChildren<ForgeView>().Single().DismantleGrid;
            int view = grid.Views.ToList().IndexOf(slot);
            return _stage.Panel.Stash.Snapshot.Value.Slots[_stage.Panel.StashOrder.IndexAt(grid.PlaceOf(view))];
        }

        /// <summary>The grid's slot showing a stash slot now.</summary>
        private ItemSlotView SlotOf(ForgeView view, int stashSlot)
        {
            return Grid(view).Single(slot => StashSlot(slot) == stashSlot);
        }

        /// <summary>The tooltip's lines under the name.</summary>
        private string[] Lines()
        {
            return default(DrawnText).Of(Tooltip.Description).Split('\n');
        }

        /// <summary>The tooltip's last line, its first and last characters, is in a color.</summary>
        private void AssertLastLineColor(Color color)
        {
            string drawn = default(DrawnText).Of(Tooltip.Description);
            var characters = Tooltip.Description.textInfo.characterInfo;
            int start = drawn.LastIndexOf('\n') + 1;
            Assert.That((characters[start].color, characters[drawn.Length - 1].color), Is.EqualTo(((Color32)color, (Color32)color)), drawn);
        }

        private string TipOf(HoverTip tip)
        {
            _stage.Panel.Hover(tip);
            string text = Tooltip.gameObject.activeSelf ? Tooltip.Name.text : "";
            _stage.Panel.Leave(tip);
            return text;
        }

        /// <summary>The deals sent since the last delivery, as the simulation's tick handles them, then a frame.</summary>
        private void Deliver()
        {
            foreach (var lines in Sent.Dismantles.Skip(_delivered))
            {
                Sim.Queue(new DismantleRequest { DealId = (ulong)(_delivered + 1) }, lines);
                _delivered++;
            }

            Tick();
        }

        private void Frame()
        {
            _stage.Panel.Clock.Observe(0f);
            _stage.Rejections.Sync();
            _stage.Refresh();
        }

        private void Tick()
        {
            Sim.Tick();
            Frame();
        }

        private ContentId Id(string key)
        {
            return new ContentId(key);
        }

        private ContentId[] Ids(params string[] keys)
        {
            return keys.Select(Id).ToArray();
        }

        private object Changed(object value)
        {
            switch (value)
            {
                case int number:
                    return number + 1;
                case long number:
                    return number + 1;
                case ContentId id:
                    return new ContentId(id.Value + 1);
                default:
                    Assert.Fail($"A rules field of type {value.GetType().Name}: teach this test to change it.");
                    return value;
            }
        }
    }
}
