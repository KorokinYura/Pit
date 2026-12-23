using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Tests.Support;
using Pit.UI.Settings;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Settings
{
    /// <summary>The shipped settings window's view: every category's rows made once, and the window whole at the smallest canvas.</summary>
    public sealed class SettingsViewTests
    {
        private GroupPanelStage _stage = null!;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupPanelStage(hasWindows: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        /// <summary>
        /// Review Focus 5: at 960x540 canvas units (1920x1080 at scale 2) the window is whole on the screen, and in every
        /// category every text, the widest labels included, fits its rect: a line's label ends before its controls.
        /// </summary>
        [Test]
        public void SettingsView_FitsAtSmallestCanvas()
        {
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(960f, 540f);
            var view = Open();
            var screen = Bounds((RectTransform)_stage.Ui.Canvas.transform);
            float buttons = Bounds((RectTransform)view.Reset.transform).yMax;
            foreach (var row in view.Categories)
            {
                Assert.That(Bounds((RectTransform)row.transform).yMin, Is.GreaterThanOrEqualTo(buttons), $"{row.name}: above the buttons");
            }

            for (int category = 0; category < view.Categories.Count; category++)
            {
                view.Categories[category].onClick.Invoke();
                _stage.Refresh();
                Canvas.ForceUpdateCanvases();
                var window = Bounds(view.Frame.Rect);
                Assert.That(screen.Contains(window.min) && screen.Contains(window.max), Is.True, $"{category}: on the screen");
                var panel = Bounds((RectTransform)view.Lines.transform);
                foreach (var text in view.GetComponentsInChildren<TMP_Text>())
                {
                    text.ForceMeshUpdate();
                    Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 0.01f), $"{category}: {text.name} '{text.text}'");
                    Assert.That(text.isTextOverflowing, Is.False, $"{category}: {text.name} '{text.text}'");
                }

                foreach (var line in view.LinesOf(category))
                {
                    var label = Bounds(line.Label.rectTransform);
                    var parts = line.Choices.Where(choice => choice.gameObject.activeSelf).Select(choice => Bounds((RectTransform)choice.transform)).ToList();
                    if (line.Left != null)
                    {
                        parts.Add(Bounds((RectTransform)line.Left.transform));
                        parts.Add(Bounds((RectTransform)line.Right!.transform));
                    }

                    foreach (var part in parts)
                    {
                        Assert.That(label.xMax, Is.LessThanOrEqualTo(part.xMin + 0.01f), $"{line.Line.Label}: the label left of its controls");
                        Assert.That(part.xMax, Is.LessThanOrEqualTo(panel.xMax - view.Lines.verticalScrollbar.GetComponent<RectTransform>().rect.width + 0.01f), $"{line.Line.Label}: left of the scroll bar");
                    }
                }
            }
        }

        /// <summary>At the smallest canvas every line's tooltip is whole on the screen, its whole text inside its box.</summary>
        [Test]
        public void LineTooltips_WholeOnTheSmallestCanvas()
        {
            ((RectTransform)_stage.Ui.Canvas.transform).sizeDelta = new Vector2(960f, 540f);
            var view = Open();
            var screen = Bounds((RectTransform)_stage.Ui.Canvas.transform);
            var tooltip = _stage.Tooltip;
            for (int category = 0; category < view.Categories.Count; category++)
            {
                view.Categories[category].onClick.Invoke();
                _stage.Refresh();
                Canvas.ForceUpdateCanvases();
                foreach (var line in view.LinesOf(category))
                {
                    _stage.Hover(line.Tip);
                    tooltip.Description.ForceMeshUpdate();
                    var box = Bounds((RectTransform)tooltip.transform);
                    var text = Bounds(tooltip.Description.rectTransform);
                    Assert.That(screen.Contains(box.min) && screen.Contains(box.max), Is.True, $"{line.Line.Label}: on the screen");
                    Assert.That(box.Contains(text.min) && box.Contains(text.max), Is.True, $"{line.Line.Label}: inside its box");
                    Assert.That(tooltip.Description.isTextOverflowing, Is.False, line.Line.Label);
                    _stage.Leave(line.Tip);
                }
            }
        }

        /// <summary>
        /// The rows of every category are made once, with the view; a category switch only shows and hides them and puts the
        /// panel back at its top. The game's categories fit the panel, a longer one scrolls. The scroll rect hides its bar
        /// while the lines fit, in play only, so the screenshot tour's settings stop checks the bar itself.
        /// </summary>
        [Test]
        public void RowsMadeOnce_CategorySwitchOnlyShowsHides_LongScrolls()
        {
            var view = Open();
            var made = view.GetComponentsInChildren<SettingsLineView>(true).ToList();
            Assert.That(made.Count(line => line.gameObject.activeSelf), Is.EqualTo(7), "Display's lines");
            for (int category = 0; category < view.Categories.Count; category++)
            {
                view.Categories[category].onClick.Invoke();
                _stage.Refresh();
                Assert.That(view.GetComponentsInChildren<SettingsLineView>(true), Is.EquivalentTo(made), "none made");
                Assert.That(made.Where(line => line.gameObject.activeSelf), Is.EquivalentTo(view.LinesOf(category)), "only its own shown");
                Assert.That(view.Lines.content.rect.height, Is.LessThanOrEqualTo(view.Lines.viewport.rect.height), "it fits");
            }

            var categories = new List<SettingsCategory> { Category("Long", 30) };
            var copy = Object.Instantiate(view.Frame, _stage.Ui.Canvas.transform, false);
            try
            {
                var tall = copy.GetComponent<SettingsView>();
                tall.Attach(_stage.Ui.Config, _stage.Tooltip, categories);
                tall.Show(0);
                Canvas.ForceUpdateCanvases();
                Assert.That(tall.Lines.content.rect.height, Is.GreaterThan(tall.Lines.viewport.rect.height), "a category taller than the panel scrolls");
                Assert.That(tall.Lines.Step, Is.EqualTo(tall.LinePitch), "by whole lines");
            }
            finally
            {
                Object.DestroyImmediate(copy.gameObject);
            }

            view.Lines.content.anchoredPosition = new Vector2(0f, 36f);
            view.Categories[1].onClick.Invoke();
            Assert.That(view.Lines.content.anchoredPosition, Is.EqualTo(Vector2.zero), "a switch rewinds the panel");
        }

        /// <summary>
        /// A choice line has at most the template's buttons (the art manifest's choice.max, three): every line of the catalog
        /// fits, and a line with more is refused when the view is made, by name, rather than failing on an index.
        /// </summary>
        [Test]
        public void Choices_AtMostTheTemplatesButtons_MoreRefused()
        {
            var view = Open();
            int most = view.ChoiceTemplate.Choices.Count;
            var choices = _stage.Catalog.Categories.SelectMany(category => category.Sections).SelectMany(section => section.Lines).Where(line => line.Kind == SettingsLineKind.Choice).ToList();
            Assert.That(choices, Is.Not.Empty);
            Assert.That(choices.Select(line => line.Options.Count), Has.All.LessThanOrEqualTo(most));

            int value = 0;
            var tooMany = new SettingsLine(SettingsLineKind.Choice, "Too many", "A line.", Enumerable.Range(0, most + 1).Select(i => $"Option {i}").ToList(), () => value, set => value = set, 0);
            var copy = Object.Instantiate(view.Frame, _stage.Ui.Canvas.transform, false);
            try
            {
                var error = Assert.Throws<System.InvalidOperationException>(() => copy.GetComponent<SettingsView>().Attach(_stage.Ui.Config, _stage.Tooltip, new[] { new SettingsCategory("Many", new[] { new SettingsSection("Many", new[] { tooMany }) }) }));
                Assert.That(error!.Message, Does.Contain("Too many").And.Contain("choice.max"));
            }
            finally
            {
                Object.DestroyImmediate(copy.gameObject);
            }
        }

        /// <summary>A label longer than its row: the switch (its label part of it) and a choice line's label end inside the row, cut with the ellipsis.</summary>
        [Test]
        public void LongLabel_SwitchAndLabelEndInTheRow_Cut()
        {
            var view = Open();
            int value = 0;
            string label = string.Concat(Enumerable.Repeat("A very long label ", 8));
            var lines = new[]
            {
                new SettingsLine(SettingsLineKind.Switch, label, "A line.", new string[0], () => value, set => value = set, 0),
                new SettingsLine(SettingsLineKind.Choice, label, "A line.", new[] { "Off", "On" }, () => value, set => value = set, 0),
            };
            var copy = Object.Instantiate(view.Frame, _stage.Ui.Canvas.transform, false);
            try
            {
                var tall = copy.GetComponent<SettingsView>();
                tall.Attach(_stage.Ui.Config, _stage.Tooltip, new[] { new SettingsCategory("Long", new[] { new SettingsSection("Long", lines) }) });
                tall.Show(0);
                Canvas.ForceUpdateCanvases();
                foreach (var line in tall.LinesOf(0))
                {
                    var row = Bounds((RectTransform)line.transform);
                    var text = Bounds(line.Label.rectTransform);
                    Assert.That(text.xMax, Is.LessThanOrEqualTo(row.xMax + 0.01f), $"{line.Line.Kind}: the label ends in the row");
                    if (line.Switch != null)
                    {
                        Assert.That(Bounds((RectTransform)line.Switch.transform).xMax, Is.LessThanOrEqualTo(row.xMax + 0.01f), "the switch ends in the row");
                    }

                    line.Label.ForceMeshUpdate();
                    Assert.That(line.Label.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis));
                    Assert.That(line.Label.textBounds.size.x, Is.LessThanOrEqualTo(line.Label.rectTransform.rect.width + 0.01f), $"{line.Line.Kind}: cut to its rect");
                }
            }
            finally
            {
                Object.DestroyImmediate(copy.gameObject);
            }
        }

        private SettingsCategory Category(string name, int lines)
        {
            int value = 0;
            var section = new SettingsSection("Many", Enumerable.Range(0, lines).Select(i => new SettingsLine(SettingsLineKind.Switch, $"Line {i}", "A line.", new string[0], () => value, set => value = set, 0)).ToList());
            return new SettingsCategory(name, new[] { section });
        }

        private SettingsView Open()
        {
            _stage.Refresh();
            _stage.Windows.Open(WindowId.Settings);
            _stage.Refresh();
            return _stage.Ui.Canvas.GetComponentsInChildren<SettingsView>().Single();
        }

        private Rect Bounds(RectTransform rect)
        {
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            var canvas = (RectTransform)_stage.Ui.Canvas.transform;
            var min = canvas.InverseTransformPoint(corners[0]);
            var max = canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
