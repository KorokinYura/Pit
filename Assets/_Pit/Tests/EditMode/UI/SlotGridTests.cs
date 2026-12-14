using System.Linq;
using NUnit.Framework;
using Pit.UI.Common;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The shared virtualized grid over a scroll (decision 27): a place brought into view by the fewest whole rows, and a
    /// count that shrank while scrolled to the end shows the last full screen.
    /// </summary>
    public sealed class SlotGridTests
    {
        private const int Columns = 4;
        private const int Rows = 7;
        private const float Pitch = 38f;

        private GameObject _root = null!;
        private PixelScroll _scroll = null!;
        private ItemSlotView _template = null!;

        private float ContentY => _scroll.content.anchoredPosition.y;

        [SetUp]
        public void SetUp()
        {
            _root = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var scrollObject = new GameObject("Scroll", typeof(RectTransform));
                scrollObject.transform.SetParent(_root.transform, false);
                var viewport = Rect("Viewport", scrollObject.transform);
                viewport.sizeDelta = new Vector2(Columns, Rows) * Pitch;
                var content = Rect("Content", viewport);
                content.anchorMin = new Vector2(0f, 1f);
                content.anchorMax = Vector2.one;
                content.sizeDelta = Vector2.zero;
                _scroll = scrollObject.AddComponent<PixelScroll>();
                _scroll.viewport = viewport;
                _scroll.content = content;
                _scroll.horizontal = false;
                _scroll.vertical = true;
                _scroll.Step = Pitch;
                var slot = Rect("Slot", content).gameObject;
                _template = slot.AddComponent<ItemSlotView>();
                _template.Slot = slot.AddComponent<SlotView>();
            }
            catch
            {
                Object.DestroyImmediate(_root);
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_root);
        }

        [Test]
        public void Reveal_RowBelowShown_ScrollsByFewestRows_RowAbove_ScrollsUp_RowShown_Stays()
        {
            var grid = Grid(_scroll);
            grid.Place(28, 1);
            Assert.That(grid.FirstRow, Is.EqualTo(0), "precondition");

            // Place 40 is row 10: the fewest rows that show it put it on the last shown row, so the first is row 4.
            grid.Reveal(40, 44);
            Assert.That(ContentY, Is.EqualTo(4 * Pitch));
            Assert.That(_scroll.content.sizeDelta.y, Is.EqualTo(11 * Pitch), "the content covers the count's rows");
            grid.Place(44, 2);
            Assert.That(grid.FirstRow, Is.EqualTo(4));
            Assert.That(Enumerable.Range(0, grid.ViewCount).Select(grid.PlaceOf), Has.Member(40));

            grid.Reveal(41, 44);
            Assert.That(ContentY, Is.EqualTo(4 * Pitch), "a place shown stays");
            grid.Reveal(17, 44);
            Assert.That(ContentY, Is.EqualTo(4 * Pitch), "row 4, the first shown, stays");
            grid.Reveal(5, 44);
            Assert.That(ContentY, Is.EqualTo(1 * Pitch), "row 1 above: it becomes the first shown");
            grid.Place(44, 3);
            Assert.That(grid.FirstRow, Is.EqualTo(1));
        }

        [Test]
        public void Reveal_WithoutScroll_DoesNothing()
        {
            var grid = Grid(null);
            grid.Place(28, 1);
            var before = _scroll.content.anchoredPosition;

            grid.Reveal(99, 100);

            Assert.That(_scroll.content.anchoredPosition, Is.EqualTo(before));
            grid.Place(28, 2);
            Assert.That(grid.FirstRow, Is.EqualTo(0));
        }

        /// <summary>Review Focus 2 for M4e: no empty gap under the last row, no stale place.</summary>
        [Test]
        public void Place_CountShrinksWhileScrolledToEnd_ShowsLastFullScreen_NoEmptyGap()
        {
            var grid = Grid(_scroll);
            grid.Place(100, 1);
            _scroll.content.anchoredPosition = new Vector2(0f, 18 * Pitch);
            grid.Place(100, 1);
            Assert.That(grid.FirstRow, Is.EqualTo(18), "precondition: the last screen of 25 rows");

            grid.Place(80, 2);

            Assert.That(grid.FirstRow, Is.EqualTo(13), "20 rows: the last full screen starts at row 13");
            Assert.That(ContentY, Is.EqualTo(13 * Pitch), "the content put back there");
            Assert.That(Enumerable.Range(0, grid.ViewCount).Select(grid.PlaceOf), Is.EquivalentTo(Enumerable.Range(52, 28)), "every view a place, none past the count");
            grid.Place(20, 3);
            Assert.That((grid.FirstRow, ContentY), Is.EqualTo((0, 0f)), "less than a screen: from the top");
            Assert.That(Enumerable.Range(0, grid.ViewCount).Count(view => grid.PlaceOf(view) >= 0), Is.EqualTo(20));
            _scroll.content.anchoredPosition = new Vector2(0f, 5 * Pitch);
            grid.Place(20, 3);
            Assert.That((grid.FirstRow, ContentY), Is.EqualTo((0, 0f)), "a scroll past the end goes back");
        }

        private SlotGrid Grid(PixelScroll? scroll)
        {
            var grid = new SlotGrid(_scroll.content, _template, Pitch, scroll);
            grid.Attach(Columns, Rows, (slot, view) => { });
            return grid;
        }

        private RectTransform Rect(string name, Transform parent)
        {
            var node = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)node.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            return rect;
        }
    }
}
