using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Shop;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Shop
{
    /// <summary>The shipped shop window's layout and its frames: virtualized grids and a list that write only what changed.</summary>
    public sealed class ShopViewTests
    {
        private const int Many = 10000;

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private readonly PointerEventData _rightClick = new PointerEventData(null) { button = PointerEventData.InputButton.Right };
        private InventoryStage _stage = null!;
        private float _now;

        private SimTestWorld Sim => _stage.Sim;

        private RectTransform Canvas => (RectTransform)_stage.Panel.Ui.Canvas.transform;

        private int Columns => _stage.Panel.Ui.Config.ShopGridColumns;

        private int Rows => _stage.Panel.Ui.Config.ShopGridRows;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
            try
            {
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

        /// <summary>
        /// Review Focus 3. Single items alike: in the editor TextMeshPro turns every changed text into a string, so a text
        /// drawn anew would allocate here and not in a player.
        /// </summary>
        [Test]
        public void SellGrid_TenThousandItems_OnlyShownSlotsHaveViews_ScrollNoAllocation()
        {
            for (int i = 0; i < Many; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);

            int shown = Columns * Rows;
            Assert.That(shop.Goods.ViewCount, Is.EqualTo(shown));
            Assert.That(shop.Scroll.content.GetComponentsInChildren<ItemSlotView>(true), Has.Length.EqualTo(shown + 1), "and the template");
            Assert.That(shop.Goods.Views.Count(view => view.gameObject.activeSelf), Is.EqualTo(shown));
            Assert.That(shop.Scroll.content.sizeDelta.y, Is.EqualTo((Many + Columns - 1) / Columns * shop.Pitch), "the scroll covers every row");
            ScrollTo(shop, window, 1000);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(1000));
            Assert.That(Enumerable.Range(0, shown).Select(shop.Goods.PlaceOf), Is.EquivalentTo(Enumerable.Range(1000 * Columns, shown)));
            LayOut();
            foreach (var view in shop.Goods.Views)
            {
                Assert.That(Holds(Local(shop.Scroll.viewport), Local(view)), Is.True, $"{view.name} shown whole");
            }

            for (int row = 0; row < 20; row++)
            {
                ScrollTo(shop, window, row);
            }

            int next = 20;
            Assert.That(() =>
            {
                for (int i = 0; i < 60; i++)
                {
                    ScrollTo(shop, window, next++);
                }
            }, Is.Not.AllocatingGCMemory(), "scrolled");
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(next - 1));
            Assert.That(() => Frames(window, 60), Is.Not.AllocatingGCMemory(), "still");
        }

        /// <summary>
        /// Review Focus 3: listing and taking back allocate nothing once warm: the list, the Sell tab's order and both grids.
        /// Each frame takes one sword back and lists another, so no text changes (TextMeshPro allocates for a changed text in
        /// the editor only).
        /// </summary>
        [Test]
        public void ListEdits_AfterWarmUp_NoAllocation()
        {
            for (int i = 0; i < 300; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);
            RightClick(shop.Goods.ViewAt(0));
            Frames(window, 1);
            for (int i = 0; i < 3; i++)
            {
                Swap(shop, window);
            }

            Assert.That(() =>
            {
                for (int i = 0; i < 20; i++)
                {
                    Swap(shop, window);
                }
            }, Is.Not.AllocatingGCMemory());
            Assert.That(shop.ListCount.text, Is.EqualTo($"1/{_stage.Panel.Ui.Config.ShopListCapacity}"), "one line all along");
            Assert.That(shop.Goods.Views.Count(view => view.gameObject.activeSelf), Is.EqualTo(Columns * Rows));
        }

        /// <summary>Review Focus 3: frames over an unchanged shop write no text, on every tab, with lines listed.</summary>
        [Test]
        public void Unchanged_WritesNothing()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 5);
            Sim.Put(_stage.Stash, 2, "iron_ore", 3);
            Sim.Sell(2, "iron_ore");
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell, ShopTab.Buyback })
            {
                _stage.Click(shop.Tabs[(int)tab]);
                Frames(window, 1);
                if (tab != ShopTab.Buyback)
                {
                    _stage.Click(FilterTab(shop, ItemCategory.Weapons));
                    Frames(window, 1);
                }

                RightClick(shop.Goods.ViewAt(0));
                Frames(window, 2);
                Settle(shop);

                Assert.That(() => Frames(window, 30), Is.Not.AllocatingGCMemory(), tab.ToString());
                // A hidden text keeps the flag until it is shown, written or not.
                var written = shop.GetComponentsInChildren<TMP_Text>().Where(text => text.havePropertiesChanged).Select(text => text.name);
                Assert.That(written, Is.Empty, tab.ToString());
            }
        }

        /// <summary>A pooled view forgotten with its buttons off draws them on again for the next opening.</summary>
        [Test]
        public void Forget_ButtonsOff_NextDrawTurnsThemOn()
        {
            var shop = _stage.OpenShop();
            shop.DrawConfirm("Buy", "The list is empty.");
            shop.DrawReset(false);
            Assert.That((shop.Confirm.interactable, shop.Reset.interactable), Is.EqualTo((false, false)), "precondition");

            shop.Forget();
            shop.DrawConfirm("Buy", "");
            shop.DrawReset(true);

            Assert.That((shop.Confirm.interactable, shop.Reset.interactable), Is.EqualTo((true, true)));
        }

        /// <summary>Decision 18: the confirm button and Reset stand at the same places on every tab; Into's absence moves nothing.</summary>
        [Test]
        public void ConfirmAndReset_SamePlacesOnEveryTab()
        {
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            LayOut();
            var confirm = Local(shop.Confirm);
            var reset = Local(shop.Reset);
            var grid = Local(shop.Scroll);
            var list = Local(shop.ListScroll);
            Assert.That(shop.Into.gameObject.activeInHierarchy, Is.True, "Buy");

            foreach (var tab in new[] { ShopTab.Sell, ShopTab.Buyback, ShopTab.Buy })
            {
                _stage.Click(shop.Tabs[(int)tab]);
                Frames(window, 1);
                LayOut();
                Assert.That((Local(shop.Confirm), Local(shop.Reset)), Is.EqualTo((confirm, reset)), tab.ToString());
                Assert.That((Local(shop.Scroll), Local(shop.ListScroll)), Is.EqualTo((grid, list)), $"{tab}: the grids don't move");
                Assert.That(shop.Into.gameObject.activeInHierarchy, Is.EqualTo(tab == ShopTab.Buy), tab.ToString());
                Assert.That(shop.Search.gameObject.activeInHierarchy, Is.EqualTo(tab != ShopTab.Buyback), $"{tab}: Buy and Sell (decision 24)");
            }
        }

        /// <summary>
        /// Decision 26: a list draws its lines, then empty slots to the end of the row holding the next line's place, at least
        /// the slots shown at once, at most its capacity; the content covers those places' rows. Replaces M4c's "every tab
        /// draws all its slots".
        /// </summary>
        [Test]
        public void List_DrawsLinesPlusRoomForTheNext_AtLeastShownSlots_AtMostCapacity()
        {
            var shop = _stage.OpenShop();
            int shown = shop.List.ViewCount;
            int columns = _stage.Panel.Ui.Config.ShopListColumns;
            Assert.That(shown, Is.EqualTo(columns * _stage.Panel.Ui.Config.ShopListRows));

            foreach (var (lines, places) in new[] { (0, 28), (27, 28), (28, 32), (31, 32), (96, 100), (100, 100) })
            {
                var list = ListOf(100, lines);
                shop.DrawList(list, ItemPlace.ShopLine);
                Assert.That(shop.ListContent.sizeDelta.y, Is.EqualTo(places / columns * shop.Pitch), $"{lines} lines: {places} places");
                var drawn = shop.List.Views.Where(view => view.gameObject.activeSelf).ToList();
                Assert.That(drawn, Has.Count.EqualTo(shown), $"{lines} lines: a screenful of views");
                Assert.That(drawn.Count(view => !view.Item.IsNone), Is.EqualTo(Mathf.Min(lines, shown)), $"{lines} lines: from the first slot");
            }

            var small = ListOf(3, 2);
            shop.DrawList(small, ItemPlace.ShopLine);
            Assert.That(shop.List.Views.Count(view => view.gameObject.activeSelf), Is.EqualTo(3), "a capacity below the shown slots draws only its slots");
            Assert.That(shop.ListContent.sizeDelta.y, Is.EqualTo(shop.Pitch), "one row: nothing to scroll");
        }

        /// <summary>Review Focus 3 for M4e: 100 lines cost a screenful; scrolling the list and editing it allocate nothing once warm.</summary>
        [Test]
        public void List_HundredLines_OnlyShownSlotsHaveViews_ScrollAndEdits_NoAllocation()
        {
            int capacity = _stage.Panel.Ui.Config.ShopListCapacity;
            Assert.That(capacity, Is.EqualTo(100), "the shipped capacity");
            for (int i = 0; i < 300; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);
            for (int i = 0; i < capacity; i++)
            {
                RightClick(shop.Goods.ViewAt(0));
                Frames(window, 1);
            }

            Assert.That(shop.ListCount.text, Is.EqualTo($"{capacity}/{capacity}"), "precondition: full");
            int shown = shop.List.ViewCount;
            Assert.That(shown, Is.EqualTo(_stage.Panel.Ui.Config.ShopListColumns * _stage.Panel.Ui.Config.ShopListRows));
            Assert.That(shop.ListContent.GetComponentsInChildren<ItemSlotView>(true), Has.Length.EqualTo(shown + 1), "and the template");
            Assert.That(shop.ListContent.sizeDelta.y, Is.EqualTo(capacity / _stage.Panel.Ui.Config.ShopListColumns * shop.Pitch), "the scroll covers every line");
            Assert.That(shop.List.Views.Where(view => view.gameObject.activeSelf).Select(view => view.Item.IsNone), Has.All.False, "a full list shows lines only");
            for (int row = 0; row < 18; row++)
            {
                ScrollListTo(shop, window, row);
            }

            Assert.That(() =>
            {
                for (int row = 0; row < 40; row++)
                {
                    ScrollListTo(shop, window, row % 19);
                }
            }, Is.Not.AllocatingGCMemory(), "scrolled");
            for (int i = 0; i < 3; i++)
            {
                Swap(shop, window);
            }

            Assert.That(() =>
            {
                for (int i = 0; i < 20; i++)
                {
                    Swap(shop, window);
                }
            }, Is.Not.AllocatingGCMemory(), "edited");
            Assert.That(() => Frames(window, 30), Is.Not.AllocatingGCMemory(), "still");
            Assert.That(shop.ListCount.text, Is.EqualTo($"{capacity}/{capacity}"));
            Assert.That(shop.List.Views.Count(view => view.gameObject.activeSelf), Is.EqualTo(shown));
        }

        /// <summary>Decision 26: the list's bar is the left grid's: a pixel scroll by whole rows, vertical only, its wheel a row a step.</summary>
        [Test]
        public void List_ScrollBar_StepIsPitch_WheelScrollsWholeRows()
        {
            var shop = _stage.OpenShop();
            Assert.That(shop.ListScroll.Step, Is.EqualTo(shop.Pitch));
            Assert.That((shop.ListScroll.vertical, shop.ListScroll.horizontal), Is.EqualTo((true, false)));
            Assert.That(shop.ListScroll.content, Is.SameAs(shop.ListContent));
            Assert.That(shop.ListScroll.verticalScrollbar, Is.Not.Null);
            Assert.That(shop.ListScroll.verticalScrollbarVisibility, Is.EqualTo(shop.Scroll.verticalScrollbarVisibility), "the track's place kept as the left grid's");
            Assert.That(shop.ListScroll.scrollSensitivity, Is.EqualTo(shop.Scroll.scrollSensitivity));
            var list = ListOf(100, 60);
            shop.DrawList(list, ItemPlace.ShopLine);
            LayOut();

            float row = shop.Pitch / shop.ListScroll.scrollSensitivity;
            Turn(shop, -row);
            Turn(shop, -row);
            Turn(shop, -row * 0.4f);
            shop.DrawList(list, ItemPlace.ShopLine);
            Assert.That(shop.ListContent.anchoredPosition.y % shop.Pitch, Is.EqualTo(0f), "whole rows");
            Assert.That(shop.List.FirstRow, Is.EqualTo(2));
            Turn(shop, row);
            shop.DrawList(list, ItemPlace.ShopLine);
            Assert.That(shop.List.FirstRow, Is.EqualTo(1), "and back up");
        }

        /// <summary>Decision 26: the bar takes no selection (navigation None), so Space and Enter never go to it.</summary>
        [Test]
        public void List_ClickOnThumbOrTrack_LeavesNothingSelected()
        {
            using var input = new EditModeInput();
            var shop = _stage.OpenShop();
            shop.DrawList(ListOf(100, 60), ItemPlace.ShopLine);
            LayOut();
            var events = EventSystem.current;
            var bar = shop.ListScroll.verticalScrollbar;
            Assert.That(bar.navigation.mode, Is.EqualTo(UnityEngine.UI.Navigation.Mode.None));
            events.SetSelectedGameObject(null);

            foreach (var target in new[] { bar.gameObject, bar.handleRect.gameObject })
            {
                var pointer = new PointerEventData(events) { button = PointerEventData.InputButton.Left, position = RectTransformUtility.WorldToScreenPoint(null, target.transform.position) };
                ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerDownHandler);
                ExecuteEvents.ExecuteHierarchy(target, pointer, ExecuteEvents.pointerUpHandler);
                Assert.That(events.currentSelectedGameObject == null, Is.True, target.name);
            }
        }

        /// <summary>The plan's Review Focus 4 and decision 18: at 960×540 the whole window shows clear of the bars and the panel, its widest texts whole.</summary>
        [Test]
        public void FitsAtSmallestCanvas()
        {
            Sim.Gold = 99_999_999;
            Canvas.sizeDelta = _smallestCanvas;
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            Frames(window, 1);
            LayOut();

            var screen = Local(Canvas);
            var frame = Local(shop.Frame);
            Assert.That(Holds(screen, frame), Is.True, "the shop on the screen");
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), "above the bottom bar");
            Assert.That(frame.yMax, Is.LessThanOrEqualTo(Local(_stage.Panel.TopBar).yMin), "under the top bar");
            Assert.That(frame.xMin, Is.GreaterThanOrEqualTo(Local(_stage.Panel.View).xMax), "right of the group panel");
            var parts = shop.Tabs.Cast<Component>().Concat(new Component[]
            {
                shop.Into, shop.Search, shop.Scroll, shop.Scroll.verticalScrollbar, shop.ListContent, shop.Arrow, shop.ListCount, shop.Gold, shop.Total,
                shop.Message, shop.Confirm, shop.Reset, shop.Frame.Title, shop.Frame.CloseButton, shop.FilterRow, shop.FilterLabel, shop.ListScroll,
                shop.ListScroll.verticalScrollbar,
            }).Concat(shop.Filters);
            foreach (var part in parts)
            {
                Assert.That(Holds(frame, Local(part)), Is.True, part.name);
            }

            foreach (var view in shop.List.Views)
            {
                Assert.That(Holds(Local(shop.ListScroll.viewport), Local(view)), Is.True, view.name);
            }

            Assert.That(Local(shop.Scroll.viewport).Overlaps(Local(shop.Scroll.verticalScrollbar)), Is.False);
            var listBar = Local(shop.ListScroll.verticalScrollbar);
            Assert.That(Holds(Local(shop.ListScroll), listBar), Is.True, "the list's bar in its scroll");
            Assert.That(Holds(Local(shop.ListScroll), Local(shop.ListScroll.viewport)), Is.True);
            Assert.That(Local(shop.ListScroll.viewport).Overlaps(listBar), Is.False, "the list's bar clear of its slots");
            Assert.That(listBar.xMax, Is.LessThanOrEqualTo(Local(shop.Frame).xMax), "the list's bar in the body");
            Assert.That(Local(shop.ListCount).xMax, Is.EqualTo(listBar.xMax).Within(0.01f), "the count's right edge on the bar's");
            Assert.That(frame.width, Is.EqualTo(460f), "the window 460 wide (manifest v15)");
            Assert.That((frame.center.x - screen.center.x), Is.EqualTo(0f).Within(0.5f), "centered");
            Assert.That(Local(shop.Arrow).Overlaps(Local(shop.Scroll)), Is.False);
            Assert.That(Local(shop.Arrow).Overlaps(Local(shop.ListContent)), Is.False);
            Assert.That(Local(shop.Into).Overlaps(Local(shop.Confirm)), Is.False);
            Assert.That(Local(shop.Confirm).Overlaps(Local(shop.Reset)), Is.False);
            Assert.That(Local(shop.Search).Overlaps(Local(shop.ListCount)), Is.False);
            var row = Local(shop.FilterRow);
            var nameBand = Local(shop.FilterLabel);
            Assert.That(row.yMax, Is.LessThanOrEqualTo(shop.Tabs.Min(tab => Local(tab).yMin)), "the row under the tabs");
            Assert.That(Local(shop.Search).yMax, Is.LessThanOrEqualTo(row.yMin), "the search under the row");
            Assert.That(Local(shop.ListCount).yMax, Is.LessThanOrEqualTo(nameBand.yMin + 0.01f), "the count under the label");
            Assert.That(row.yMin - Local(shop.Search).yMax, Is.LessThanOrEqualTo(4f), "right under it");
            foreach (var other in new Component[] { shop.Search, shop.ListCount, shop.Scroll.viewport, shop.ListContent }.Concat(shop.Tabs))
            {
                Assert.That(row.Overlaps(Local(other)), Is.False, $"the row clear of {other.name}");
                Assert.That(nameBand.Overlaps(Local(other)), Is.False, $"the label clear of {other.name}");
            }

            Assert.That(nameBand.xMax, Is.LessThanOrEqualTo(Local(shop.ListContent).xMin), "the label ends before the list's column");
            for (int i = 0; i < shop.Filters.Length; i++)
            {
                var filter = Local(shop.Filters[i]);
                Assert.That(Holds(row, filter), Is.True, shop.Filters[i].name);
                Assert.That(Holds(filter, Local(shop.FilterGlyphs[i])), Is.True, $"{shop.Filters[i].name}: its glyph");
                Assert.That(filter.xMax, Is.LessThanOrEqualTo(Local(shop.Scroll).xMax), $"{shop.Filters[i].name}: within the left grid");
                Assert.That(filter.Overlaps(nameBand), Is.False, shop.Filters[i].name);
                if (i > 0)
                {
                    Assert.That(filter.Overlaps(Local(shop.Filters[i - 1])), Is.False, shop.Filters[i].name);
                }
            }

            foreach (string name in shop.FilterNames)
            {
                shop.FilterLabel.SetText(name);
                Assert.That(Fits(shop.FilterLabel), Is.True, name);
            }

            shop.FilterLabel.SetText("Scrolls, books");
            Assert.That(Fits(shop.FilterLabel), Is.True, "the widest name");
            shop.Empty.gameObject.SetActive(true);
            shop.Empty.SetText("Nothing in this category.");
            Assert.That(Fits(shop.Empty), Is.True, "the filter's empty text");
            Assert.That(Local(shop.Gold.transform.parent).Overlaps(Local(shop.Total.transform.parent)), Is.False);
            foreach (var label in shop.TabLabels)
            {
                Assert.That(Fits(label), Is.True, label.text);
            }

            Assert.That(shop.Gold.text, Is.EqualTo("99,999,999"));
            Assert.That(Fits(shop.Gold), Is.True, shop.Gold.text);
            shop.Total.SetText("99,999,999");
            Assert.That(Fits(shop.Total), Is.True, "the widest total");
            shop.Message.SetText("Only the expected item in an unlocked stash slot can be sold.");
            Assert.That(Fits(shop.Message), Is.True, "the longest reason");
            foreach (string countText in new[] { "28/28", "100/100", "999/999" })
            {
                shop.ListCount.SetText(countText);
                Assert.That(Fits(shop.ListCount), Is.True, $"the count at {countText}");
            }
            foreach (string label in new[] { "Buy", "Sell", "Buy back" })
            {
                shop.Confirm.Label.SetText(label);
                Assert.That(Fits(shop.Confirm.Label), Is.True, label);
            }

            Assert.That(Fits(shop.Reset.Label), Is.True, shop.Reset.Label.text);
            shop.Into.Label.SetText("Into: " + new string('W', _stage.Panel.Ui.Config.GroupNameMaxLength));
            Assert.That(Fits(shop.Into.Label), Is.True, "the longest Into: <name>");
            var count = shop.List.ViewAt(0).Slot.Count;
            count.enabled = true;
            count.SetText("9999");
            count.ForceMeshUpdate();
            Assert.That(count.preferredWidth, Is.LessThanOrEqualTo(((RectTransform)count.transform.parent).rect.width - 4f), "a 4-digit count on a list slot");

            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);
            Assert.That(shop.Search.gameObject.activeInHierarchy, Is.True);
            shop.Search.Hint.ForceMeshUpdate();
            Assert.That(shop.Search.Hint.isTextTruncated, Is.False, "the hint shows whole");
        }

        /// <summary>Review Focus 3 for M4d: a filter on 10 000 items keeps the grid virtualized; switching filters allocates nothing once warm.</summary>
        [Test]
        public void SellGrid_TenThousandItems_FilterOn_OnlyShownSlotsHaveViews_FilterSwitchNoAllocation()
        {
            for (int i = 0; i < Many; i++)
            {
                Sim.Put(_stage.Stash, i, i % 2 == 0 ? "iron_sword" : "rat_tail", 1);
            }

            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);
            _stage.Click(FilterTab(shop, ItemCategory.Weapons));
            Frames(window, 1);

            int shown = Columns * Rows;
            Assert.That(shop.Goods.ViewCount, Is.EqualTo(shown));
            Assert.That(shop.Scroll.content.GetComponentsInChildren<ItemSlotView>(true), Has.Length.EqualTo(shown + 1), "and the template");
            Assert.That(shop.Scroll.content.sizeDelta.y, Is.EqualTo((Many / 2 + Columns - 1) / Columns * shop.Pitch), "the scroll covers the weapons' rows");
            Assert.That(shop.Goods.Views.Select(view => view.Item.Id).Distinct(), Is.EqualTo(new[] { new Pit.Sim.Content.ContentId("iron_sword") }));
            ScrollTo(shop, window, 300);
            Assert.That(shop.Goods.FirstRow, Is.EqualTo(300));

            TestDelegate switchFilter = () =>
            {
                shop.FilterClicked!(ItemCategory.Other);
                Frames(window, 1);
                shop.FilterClicked!(ItemCategory.Weapons);
                Frames(window, 1);
            };
            switchFilter();
            switchFilter();
            Assert.That(switchFilter, Is.Not.AllocatingGCMemory(), "filters switched");
            Assert.That(() => Frames(window, 30), Is.Not.AllocatingGCMemory(), "still");
            Assert.That(shop.Goods.Views.Count(view => view.gameObject.activeSelf), Is.EqualTo(shown));
        }

        /// <summary>Decisions 20 and 24: the filter row and the search field on Buy and Sell, hidden on Buyback; the grids never move.</summary>
        [Test]
        public void Filters_ShownOnBuyAndSell_HiddenOnBuyback_GridsStayPut()
        {
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            LayOut();
            var grid = Local(shop.Scroll);
            var list = Local(shop.ListScroll);
            var count = Local(shop.ListCount);

            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell, ShopTab.Buyback, ShopTab.Buy })
            {
                _stage.Click(shop.Tabs[(int)tab]);
                Frames(window, 1);
                LayOut();
                bool isShown = tab != ShopTab.Buyback;
                Assert.That(shop.FilterRow.gameObject.activeInHierarchy, Is.EqualTo(isShown), tab.ToString());
                Assert.That(shop.FilterLabel.gameObject.activeInHierarchy, Is.EqualTo(isShown), tab.ToString());
                Assert.That(shop.Search.gameObject.activeInHierarchy, Is.EqualTo(isShown), tab.ToString());
                Assert.That(shop.ListCount.gameObject.activeInHierarchy, Is.True, $"{tab}: the count stays");
                Assert.That((Local(shop.Scroll), Local(shop.ListScroll), Local(shop.ListCount)), Is.EqualTo((grid, list, count)), $"{tab}: nothing moves");
            }
        }

        /// <summary>Decision 20: the chosen tab's look, its glyph lit, the others plain; the label names the chosen category.</summary>
        [Test]
        public void DrawFilter_ChosenLookGlyphTintAndLabel()
        {
            var shop = _stage.OpenShop();
            var config = _stage.Panel.Ui.Config;
            var row = _stage.Panel.ItemCategories.Row;
            Assert.That(shop.FilterLabel.text, Is.EqualTo("All"), "All at the opening");

            shop.DrawFilter(true, ItemCategory.Armor);

            for (int i = 0; i < row.Count; i++)
            {
                bool isChosen = row[i] == ItemCategory.Armor;
                Assert.That(shop.Filters[i].IsChosen, Is.EqualTo(isChosen), row[i].ToString());
                Assert.That(shop.Filters[i].image.sprite, Is.SameAs(isChosen ? shop.Filters[i].Chosen : shop.Filters[i].Plain), row[i].ToString());
                Assert.That(shop.FilterGlyphs[i].color, Is.EqualTo(isChosen ? config.DigitColor : config.TextColor), row[i].ToString());
            }

            Assert.That(shop.FilterLabel.text, Is.EqualTo("Armor"));
            Assert.That(shop.FilterLabel.color, Is.EqualTo(config.TitleColor));
            shop.DrawFilter(false, ItemCategory.Armor);
            Assert.That(shop.FilterRow.gameObject.activeSelf, Is.False);
        }

        /// <summary>Decision 20: each tab's tooltip is its category's name, hung below the tab and whole on the 960x540 canvas.</summary>
        [Test]
        public void FilterTip_NamesTheCategory_BelowItsTab_WholeOnTheCanvas()
        {
            Canvas.sizeDelta = _smallestCanvas;
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            Frames(window, 1);
            LayOut();
            var tooltip = _stage.Parts.Tooltip;

            foreach (int index in new[] { 0, shop.Filters.Length - 1 })
            {
                _stage.Panel.Hover(shop.FilterTips[index]);
                LayOut();
                Assert.That(tooltip.gameObject.activeSelf, Is.True, shop.FilterNames[index]);
                Assert.That(tooltip.Name.text, Is.EqualTo(shop.FilterNames[index]));
                Assert.That(tooltip.Description.text, Is.Empty, "the name alone");
                var tip = Local(tooltip);
                Assert.That(tip.yMax, Is.LessThanOrEqualTo(Local(shop.Filters[index]).yMin), $"{shop.FilterNames[index]}: below its tab");
                Assert.That(Holds(Local(Canvas), tip), Is.True, $"{shop.FilterNames[index]}: whole on the canvas");
                _stage.Panel.Leave(shop.FilterTips[index]);
            }

            Assert.That(shop.FilterNames, Is.EqualTo(new[] { "All", "Weapons", "Armor", "Jewelry", "Consumables", "Scrolls, books", "Materials", "Other" }));
        }

        /// <summary>A row rebound to an enhanced item writes its name with no new string ("Iron sword +3").</summary>
        [Test]
        public void EnhancedName_WrittenWithoutAllocation()
        {
            var text = new System.Text.StringBuilder(64);
            var item = new ShownItem(new Pit.Sim.Content.ContentId("iron_sword"), _stage.CreateInstance(3), 3, false, ItemPlace.Elsewhere);
            var names = _stage.Parts.ItemText;
            names.AppendName(text, item);

            Assert.That(() => { names.AppendName(text.Clear(), item); }, Is.Not.AllocatingGCMemory());
            Assert.That(text.ToString(), Is.EqualTo("Iron sword +3"));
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

        /// <summary>A list of this capacity holding lines of single swords, each its own key.</summary>
        private ShopList ListOf(int capacity, int lines)
        {
            var list = new ShopList(capacity);
            var sword = new SlotItem(new Pit.Sim.Content.ContentId("iron_sword"), 1, Unity.Entities.Entity.Null, 0, false);
            for (int i = 0; i < lines; i++)
            {
                list.Add((ulong)i + 1, sword, 1, 1500);
            }

            return list;
        }

        private void ScrollListTo(ShopView shop, IWindow window, int row)
        {
            shop.ListContent.anchoredPosition = new Vector2(0f, row * shop.Pitch);
            Frames(window, 1);
        }

        /// <summary>The wheel turned over the list.</summary>
        private void Turn(ShopView shop, float turn)
        {
            ExecuteEvents.Execute(shop.ListScroll.gameObject, new PointerEventData(null) { scrollDelta = new Vector2(0f, turn) }, ExecuteEvents.scrollHandler);
        }

        /// <summary>One frame of list edits: the line taken back, the grid's first sword listed.</summary>
        private void Swap(ShopView shop, IWindow window)
        {
            RightClick(shop.List.ViewAt(0));
            RightClick(shop.Goods.ViewAt(0));
            Frames(window, 1);
        }

        /// <summary>A right click straight into the slot, as the event system delivers it.</summary>
        private void RightClick(ItemSlotView slot)
        {
            slot.Slot.OnPointerClick(_rightClick);
        }

        private bool Fits(TMP_Text label)
        {
            label.ForceMeshUpdate();
            return label.preferredWidth <= label.rectTransform.rect.width + 0.01f && !label.isTextTruncated;
        }

        /// <summary>Every text as if drawn: a frame that writes one marks it changed again.</summary>
        private void Settle(ShopView shop)
        {
            foreach (var text in shop.GetComponentsInChildren<TMP_Text>(true))
            {
                text.ForceMeshUpdate(true);
            }
        }

        private void ScrollTo(ShopView shop, IWindow window, int row)
        {
            var content = shop.Scroll.content;
            content.anchoredPosition = new Vector2(0f, row * shop.Pitch);
            Frames(window, 1);
        }

        private void Frames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _now += 0.05f;
                window.Refresh(_now);
                _stage.Parts.Drag.Sync();
                _stage.Parts.Card.Sync();
            }
        }

        private void LayOut()
        {
            UnityEngine.Canvas.ForceUpdateCanvases();
            foreach (var scroll in _stage.Panel.Ui.Canvas.GetComponentsInChildren<ScrollRect>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            }

            UnityEngine.Canvas.ForceUpdateCanvases();
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }

        /// <summary>A part's rect in the canvas's units.</summary>
        private Rect Local(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            Vector2 min = Canvas.InverseTransformPoint(corners[0]);
            Vector2 max = Canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Round(min.x * 100f) / 100f, Mathf.Round(min.y * 100f) / 100f, Mathf.Round(max.x * 100f) / 100f, Mathf.Round(max.y * 100f) / 100f);
        }
    }
}
