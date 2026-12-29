using System.Text;
using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Common;
using UnityEngine;

namespace Pit.Tests.UI
{
    /// <summary>Where the shared tooltip stands over what it is about.</summary>
    public sealed class TooltipTests
    {
        private const float IconSize = 20f;

        private UiStage _ui = null!;
        private Tooltip _tooltip = null!;

        [SetUp]
        public void CreateStage()
        {
            _ui = new UiStage();
            try
            {
                _tooltip = Object.Instantiate(_ui.Config.TooltipPrefab, _ui.Canvas.transform, false);
                _tooltip.Attach(_ui.Config);
            }
            catch
            {
                DisposeStage();
                throw;
            }
        }

        [TearDown]
        public void DisposeStage()
        {
            _ui?.Dispose();
            _ui = null!;
        }

        /// <summary>
        /// A tall tooltip over a rect near the canvas's top, with no room above it, hangs below the rect instead of covering
        /// it (a skill's tooltip in the skills window covered its own icon, tour picture 14); with room, it stands above.
        /// </summary>
        [Test]
        public void Show_NoRoomAbove_BelowTheRect()
        {
            var canvas = ((RectTransform)_ui.Canvas.transform).rect.size;
            float gap = _ui.Config.TooltipGap;
            var rect = (RectTransform)_tooltip.transform;
            var body = TallBody();

            var nearTop = Icon(new Vector2(100f, canvas.y - IconSize - 20f));
            _tooltip.Show(nearTop, nearTop, "Whirlwind", body);
            Assert.That(rect.rect.height, Is.GreaterThan(20f + gap), "precondition: no room above");
            Assert.That(rect.anchoredPosition.y + rect.rect.height, Is.LessThanOrEqualTo(nearTop.anchoredPosition.y - gap + 1f), "its top below the icon's bottom");

            var nearBottom = Icon(new Vector2(100f, 20f));
            _tooltip.Show(nearBottom, nearBottom, "Whirlwind", body);
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(nearBottom.anchoredPosition.y + IconSize + gap).Within(1f), "above the icon");
        }

        /// <summary>
        /// Higher than what is free above and below an icon, it hangs from the icon's top beside it: right of it or, without room
        /// there, left of it.
        /// </summary>
        [Test]
        public void Show_NoRoomAboveOrBelow_BesideTheIcon([Values] bool isAtTheRight)
        {
            var canvas = ((RectTransform)_ui.Canvas.transform).rect.size;
            float gap = _ui.Config.TooltipGap;
            var rect = (RectTransform)_tooltip.transform;
            var icon = Icon(new Vector2(isAtTheRight ? canvas.x - IconSize - 10f : 100f, canvas.y / 2f));

            _tooltip.Show(icon, icon, "Ice spikes", TallBody());

            Assert.That(rect.rect.height, Is.GreaterThan(canvas.y / 2f).And.LessThan(canvas.y), "precondition: no room above or below, but on the canvas");
            float left = isAtTheRight ? icon.anchoredPosition.x - gap - rect.rect.width : icon.anchoredPosition.x + IconSize + gap;
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(left).Within(1f));
            // Its top at the icon's, or as near as it is whole on the canvas.
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(Mathf.Max(0f, icon.anchoredPosition.y + IconSize - rect.rect.height)).Within(1f));
            Assert.That(rect.anchoredPosition.y + rect.rect.height, Is.LessThanOrEqualTo(canvas.y));
            Assert.That((rect.anchoredPosition.x >= 0f, rect.anchoredPosition.x + rect.rect.width <= canvas.x), Is.EqualTo((true, true)), "whole on the canvas");
        }

        /// <summary>A rect of the canvas, its bottom left at a place from the canvas's bottom left.</summary>
        private RectTransform Icon(Vector2 place)
        {
            var icon = (RectTransform)new GameObject("Icon", typeof(RectTransform)).transform;
            icon.SetParent(_ui.Canvas.transform, false);
            icon.anchorMin = Vector2.zero;
            icon.anchorMax = Vector2.zero;
            icon.pivot = Vector2.zero;
            icon.sizeDelta = new Vector2(IconSize, IconSize);
            icon.anchoredPosition = place;
            return icon;
        }

        private StringBuilder TallBody()
        {
            var body = new StringBuilder();
            for (int i = 0; i < 20; i++)
            {
                body.Append("Line ").Append(i).Append('\n');
            }

            return body.Append("Cooldown 15 s");
        }
    }
}
