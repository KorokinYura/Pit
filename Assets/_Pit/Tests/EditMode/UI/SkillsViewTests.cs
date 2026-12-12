using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Skills;
using Pit.UI.Windowing;
using UnityEngine;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The shipped skills window.</summary>
    public sealed class SkillsViewTests
    {
        private const int Toughness = 2;
        private const int Whirlwind = 3;
        private const string LongName = "A hero with a name far too long for any title it is in";

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private InventoryStage _stage = null!;
        private UiLayout _layout = null!;

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage();
            _layout = new UiLayout(_stage.Panel.Ui.Canvas);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var view = Open();
            view.Frame.SetTitle("?");
            view.Rows[0].Name.SetText("?");
            view.Rows[0].Slot.Icon.sprite = null;
            view.Rows[Toughness].Level.color = Color.magenta;

            _stage.Refresh();
            // One row's change writes that row; another gold that changes no row, none.
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            Sim.Gold = 12;
            _stage.Refresh();

            Assert.That(view.Rows[Whirlwind].BookCount.text, Is.EqualTo(" 1, stash 0"));
            Assert.That(view.Frame.Title.text, Is.EqualTo("?"));
            Assert.That(view.Rows[0].Name.text, Is.EqualTo("?"));
            Assert.That(view.Rows[0].Slot.Icon.sprite == null, Is.True);
            Assert.That(view.Rows[Toughness].Level.color, Is.EqualTo(Color.magenta));
        }

        [Test]
        public void FitsAtSmallestCanvas()
        {
            Sim.EntityManager.SetComponentData(_stage.Hero, new CharacterName { Value = LongName });
            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = _smallestCanvas;
            var view = Open();
            _layout.LayOut();

            Assert.That(_layout.IsInside(_stage.Panel.Ui.Canvas, view), Is.True, "on the screen");
            Assert.That(_layout.IsInside(view, view.Scroll), Is.True);
            Assert.That(_layout.BoundsOf(view.Frame.Title).xMax, Is.LessThan(_layout.BoundsOf(view.Frame.CloseButton).xMin));
            Assert.That(_layout.BoundsOf(view.Scroll.viewport).Overlaps(_layout.BoundsOf(view.Scroll.verticalScrollbar)), Is.False);
            var rows = view.Rows.Where(row => row.gameObject.activeSelf).ToArray();
            Assert.That(rows, Has.Length.EqualTo(5), "precondition");
            foreach (var row in rows)
            {
                Assert.That(_layout.IsInside(view.Scroll.viewport, row), Is.True, "all of the class's skills at once");
                Assert.That(rows.Count(other => _layout.BoundsOf(other).Overlaps(_layout.BoundsOf(row))), Is.EqualTo(1), "no two overlap");
                foreach (var part in new Component[] { row.Slot, row.Name, row.Description, row.Learn, row.State })
                {
                    Assert.That(_layout.IsInside(row, part), Is.True, part.name);
                }

                Assert.That(row.Description.preferredHeight, Is.LessThanOrEqualTo(row.Description.rectTransform.rect.height), row.Name.text);
                AssertWhole(_layout.BoundsIn(view, row), row.Name.text);
            }
        }

        [TestCase("Strikes one nearby enemy with a powerful blow, and the next one too.", false)]
        [TestCase("Strikes one nearby enemy with a powerful blow, and the next one too, and then everyone else who stands anywhere near, one after another.", true)]
        public void Description_InTwoLines_ThenCut(string description, bool isCut)
        {
            var view = Open();
            var row = view.Rows[Toughness];
            row.Description.SetText(description);
            _layout.LayOut();
            row.Description.ForceMeshUpdate();

            var text = row.Description.textInfo;
            Assert.That(text.lineCount, Is.EqualTo(2));
            Assert.That(text.lineInfo[0].baseline - text.lineInfo[1].baseline, Is.EqualTo(12f).Within(0.01f));
            Assert.That(row.Description.isTextTruncated, Is.EqualTo(isCut));
            Assert.That(text.characterInfo[text.lineInfo[1].lastVisibleCharacterIndex].character, Is.EqualTo(isCut ? '\u2026' : '.'));
            Assert.That(_layout.IsInside(row, row.Description), Is.True);
            Assert.That(_layout.BoundsOf(row.Description).Overlaps(_layout.BoundsOf(row.Learn)), Is.False);
        }

        /// <summary>One after another left of the button, the unmet in the warning color, the book cut when there is no room.</summary>
        [Test]
        public void Needs_InARow_UnmetInWarningColor()
        {
            Sim.SetLevel(_stage.Hero, 2);
            var view = Open();
            var config = _stage.Panel.Ui.Config;
            var gold = view.Rows[Toughness];
            Assert.That(gold.Level.text, Is.EqualTo("Level 2"));
            Assert.That(gold.Level.color, Is.EqualTo(config.DisabledTextColor));
            Assert.That(gold.Gold.text, Is.EqualTo("300"));
            Assert.That(gold.Gold.color, Is.EqualTo(config.WarningColor));
            Assert.That(gold.Book.gameObject.activeSelf, Is.False);
            var book = view.Rows[Whirlwind];
            Assert.That(book.Gold.gameObject.activeSelf || book.GoldIcon.gameObject.activeSelf, Is.False);
            Assert.That(book.Level.color, Is.EqualTo(config.WarningColor));
            Assert.That(book.BookCount.color, Is.EqualTo(config.WarningColor));

            _layout.LayOut();
            foreach (var parts in new[] { new Component[] { gold.Level, gold.GoldIcon, gold.Gold, gold.Learn }, new Component[] { book.Level, book.Book, book.BookCount, book.Learn } })
            {
                for (int i = 0; i < parts.Length; i++)
                {
                    AssertWhole(_layout.BoundsIn(view, parts[i]), parts[i].name);
                    if (i > 0)
                    {
                        Assert.That(_layout.BoundsOf(parts[i - 1]).xMax, Is.LessThanOrEqualTo(_layout.BoundsOf(parts[i]).xMin), parts[i].name);
                    }
                }
            }

            Assert.That(book.Book.rectTransform.rect.width, Is.GreaterThanOrEqualTo(book.Book.preferredWidth), "there is room");
            // In a thin row there isn't.
            ((RectTransform)book.Learn.transform).anchoredPosition -= new Vector2(100f, 0f);
            Sim.Give(Sim.Stash, "rare_spellbook", 1);
            _stage.Refresh();
            _layout.LayOut();
            Assert.That(book.Book.rectTransform.rect.width, Is.LessThan(book.Book.preferredWidth));
            Assert.That(book.Book.overflowMode, Is.EqualTo(TMPro.TextOverflowModes.Ellipsis));
            Assert.That(_layout.BoundsOf(book.BookCount).xMax, Is.LessThan(_layout.BoundsOf(book.Learn).xMin));
        }

        [Test]
        public void RowUnderPointer_TellsTheSkill()
        {
            var view = Open();
            var row = view.Rows[0];
            var tooltip = _stage.Parts.Tooltip;

            _stage.Panel.Hover(row);
            Assert.That(tooltip.gameObject.activeSelf, Is.True);
            Assert.That(tooltip.Name.text, Is.EqualTo("Battle cry"));
            Assert.That(tooltip.Description.text, Does.StartWith(row.Description.text + "\n"));
            _stage.Panel.Leave(row);
            Assert.That(tooltip.gameObject.activeSelf, Is.False);

            // Coming off the button, back to the row it is on.
            var learnable = view.Rows[Toughness];
            _stage.Panel.Hover(learnable);
            _stage.Panel.Hover(learnable.LearnArea);
            Assert.That(tooltip.Name.text, Does.StartWith("Missing"));
            _stage.Panel.Leave(learnable.LearnArea);
            Assert.That(tooltip.Name.text, Is.EqualTo("Toughness"));
        }

        /// <summary>The skill's own words, what it gives from the content, then what learning it needs.</summary>
        [Test]
        public void SkillTooltip_DescriptionThenFactsThenMore()
        {
            var view = Open();
            var tooltip = _stage.Panel.Parts.Tooltip;
            var assets = _stage.Panel.Assets;

            _stage.Panel.Hover(view.Rows[0]);
            Assert.That(tooltip.Description.text, Is.EqualTo($"{assets.SkillDescription(new ContentId("battle_cry"))}\nAttack +20% for 10 s\nRadius 6\nCooldown 15 s"));

            _stage.Panel.Hover(view.Rows[Toughness]);
            Assert.That(tooltip.Description.text, Does.StartWith($"{assets.SkillDescription(new ContentId("toughness"))}\nHealth +10%\nLevel 2"));
        }

        [Test]
        public void SkillsWindow_NoAllocationSteadyState()
        {
            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            var view = Open();
            var window = _stage.Panel.Windows.Open(WindowId.Skills, _stage.Hero);
            RefreshFrames(window, 10);
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            _stage.BeginDrag(view.Rows[0].Slot);
            RefreshFrames(window, 1);
            Assert.That(_stage.Parts.Drag.IsOn, Is.True, "precondition");
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            Sim.Give(_stage.Hero, "rare_spellbook", 1);
            RefreshFrames(window, 1);
            Assert.That(view.Rows[Whirlwind].BookCount.text, Does.StartWith(" 2"), "the frames read");
        }

        private void RefreshFrames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                window.Refresh(i);
                _stage.Parts.Drag.Sync();
            }
        }

        private SkillsView Open()
        {
            return _stage.Panel.Open<SkillsView>(WindowId.Skills, _stage.Hero);
        }

        private void AssertWhole(Rect place, string what)
        {
            Assert.That(place.x, Is.EqualTo(Mathf.Round(place.x)).Within(0.001f), what);
            Assert.That(place.yMax, Is.EqualTo(Mathf.Round(place.yMax)).Within(0.001f), what);
        }
    }
}
