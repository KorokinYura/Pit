using System.Linq;
using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Shop;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Shop
{
    /// <summary>The shipped shop window's layout and its frames: a virtualized list that writes only what changed.</summary>
    public sealed class ShopViewTests
    {
        private const int VisibleRows = 8;
        private const int Many = 10000;

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private InventoryStage _stage = null!;
        private float _now;

        private SimTestWorld Sim => _stage.Sim;

        private RectTransform Canvas => (RectTransform)_stage.Panel.Ui.Canvas.transform;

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
        public void Sell_TenThousandItems_OnlyShownRowsHaveViews_ScrollNoAllocation()
        {
            for (int i = 0; i < Many; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }

            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);

            Assert.That(shop.Rows, Has.Count.EqualTo(VisibleRows));
            Assert.That(shop.Scroll.content.GetComponentsInChildren<ShopRowView>(true), Has.Length.EqualTo(VisibleRows + 1), "and the template");
            Assert.That(shop.Rows.Count(row => row.gameObject.activeSelf), Is.EqualTo(VisibleRows));
            Assert.That(shop.Scroll.content.sizeDelta.y, Is.EqualTo(Many * shop.Pitch), "the scroll covers every row");
            ScrollTo(shop, window, 5000);
            Assert.That(shop.FirstRow, Is.EqualTo(5000));
            Assert.That(Enumerable.Range(0, VisibleRows).Select(shop.LineOf), Is.EquivalentTo(Enumerable.Range(5000, VisibleRows)));
            LayOut();
            foreach (var row in shop.Rows)
            {
                Assert.That(Holds(Local(shop.Scroll.viewport), Local(row)), Is.True, $"{row.name} shown whole");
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
            Assert.That(shop.FirstRow, Is.EqualTo(next - 1));
            Assert.That(() => Frames(window, 60), Is.Not.AllocatingGCMemory(), "still");
        }

        /// <summary>A row rebound to an enhanced item writes its name with no new string ("Iron sword +3").</summary>
        [Test]
        public void EnhancedName_WrittenWithoutAllocation()
        {
            var text = new System.Text.StringBuilder(64);
            var item = new Pit.UI.Common.ShownItem(new Pit.Sim.Content.ContentId("iron_sword"), _stage.CreateInstance(3), 3, false, Pit.UI.Common.ItemPlace.Elsewhere);
            var names = _stage.Parts.ItemText;
            names.AppendName(text, item);

            Assert.That(() => { names.AppendName(text.Clear(), item); }, Is.Not.AllocatingGCMemory());
            Assert.That(text.ToString(), Is.EqualTo("Iron sword +3"));
        }

        /// <summary>Review Focus 3: frames over an unchanged shop write no text, on every tab.</summary>
        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 1);
            Sim.Sell(1, "rat_tail");
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell, ShopTab.Buyback })
            {
                _stage.Click(shop.Tabs[(int)tab]);
                Frames(window, 2);
                Settle(shop);

                Assert.That(() => Frames(window, 30), Is.Not.AllocatingGCMemory(), tab.ToString());
                // A hidden text keeps the flag until it is shown, written or not.
                var written = shop.GetComponentsInChildren<TMP_Text>().Where(text => text.havePropertiesChanged).Select(text => text.name);
                Assert.That(written, Is.Empty, tab.ToString());
            }
        }

        /// <summary>The plan's Review Focus 4: at 960×540 the whole window shows, above the bottom bar, every label whole.</summary>
        [Test]
        public void FitsAtSmallestCanvas()
        {
            Sim.Put(_stage.Stash, 0, "stable_weapon_scroll", 99);
            Sim.Sell(0, "stable_weapon_scroll");
            Canvas.sizeDelta = _smallestCanvas;
            var shop = _stage.OpenShop();
            var window = _stage.Panel.Windows.Open(WindowId.Shop);
            LayOut();

            var screen = Local(Canvas);
            var frame = Local(shop.Frame);
            Assert.That(Holds(screen, frame), Is.True, "the shop on the screen");
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), "above the bottom bar");
            var parts = shop.Tabs.Cast<Component>().Concat(new Component[] { shop.Into, shop.Search, shop.Scroll, shop.Scroll.verticalScrollbar, shop.Frame.Title, shop.Frame.CloseButton });
            foreach (var part in parts)
            {
                Assert.That(Holds(frame, Local(part)), Is.True, part.name);
            }

            Assert.That(Local(shop.Into).Overlaps(Local(shop.Tabs.Last())), Is.False);
            Assert.That(Local(shop.Scroll.viewport).Overlaps(Local(shop.Scroll.verticalScrollbar)), Is.False);
            foreach (var label in shop.TabLabels)
            {
                Assert.That(Fits(label), Is.True, label.text);
            }

            shop.Into.Label.SetText("Into: Stash");
            Assert.That(Fits(shop.Into.Label), Is.True, "Into: Stash");
            foreach (var tab in new[] { ShopTab.Buy, ShopTab.Sell, ShopTab.Buyback })
            {
                _stage.Click(shop.Tabs[(int)tab]);
                Frames(window, 1);
                LayOut();
                foreach (var row in shop.Rows.Where(row => row.gameObject.activeSelf))
                {
                    Assert.That(Holds(Local(shop.Scroll.viewport), Local(row)), Is.True, $"{tab} {row.name}");
                    if (row.IsHeader)
                    {
                        continue;
                    }

                    Assert.That(Fits(row.Button.Label), Is.True, $"{tab}: {row.Button.Label.text}");
                    Assert.That(Fits(row.Price), Is.True, $"{tab}: {row.Price.text}");
                    Assert.That(Local(row.Price).Overlaps(Local(row.GoldIcon)), Is.False);
                    Assert.That(Local(row.Name).Overlaps(Local(row.Price)), Is.False);
                }
            }

            Assert.That(shop.Search.gameObject.activeInHierarchy, Is.False, "Buyback: no search");
            _stage.Click(shop.Tabs[(int)ShopTab.Sell]);
            Frames(window, 1);
            Assert.That(shop.Search.gameObject.activeInHierarchy, Is.True);
            Assert.That(shop.Into.gameObject.activeInHierarchy, Is.False, "the search in its place");
            shop.Search.Hint.ForceMeshUpdate();
            Assert.That(shop.Search.Hint.isTextTruncated, Is.False, "the hint shows whole");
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
