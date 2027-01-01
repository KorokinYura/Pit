using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Pit.UI.Tavern;
using Pit.UI.Village;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Tavern
{
    /// <summary>The shipped tavern window's tabs, Hire and Appearance, fit the smallest canvas with the widest texts.</summary>
    public sealed class TavernViewTests
    {
        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private readonly List<Object> _copies = new List<Object>();
        private GroupPanelStage _stage = null!;

        private RectTransform Canvas => (RectTransform)_stage.Ui.Canvas.transform;

        [SetUp]
        public void SetUp()
        {
            var (catalog, content) = new TavernContent().Create(_copies);
            _stage = null!;
            try
            {
                _stage = new GroupPanelStage(hasWindows: true, catalog: catalog, content: content);
            }
            catch
            {
                // NUnit runs no TearDown after a SetUp that threw.
                _stage?.Dispose();
                _copies.ForEach(Object.DestroyImmediate);
                _copies.Clear();
                throw;
            }
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        /// <summary>
        /// Review Focus 4: Hire at 960x540, between the bars and right of the group panel, every part inside the window and
        /// the widest texts the content and the manifest have: the class names and headers, the options' names, the price,
        /// the free hires left, "Hired: …" with the longest name and the refusals.
        /// </summary>
        [Test]
        public void FitsAtSmallestCanvas_Hire_WidestContentTexts()
        {
            Canvas.sizeDelta = _smallestCanvas;
            _stage.Refresh();
            new BuildingWindows(_stage.Windows, _stage.Assets).Open(BuildingKind.Tavern);
            _stage.Refresh();
            var view = _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            LayOut();

            var screen = Bounds(Canvas);
            var frame = Bounds(view.Frame);
            Assert.That(Holds(screen, frame), Is.True, "on the screen");
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.BarHeight), "above the bottom bar");
            Assert.That(frame.yMax, Is.LessThanOrEqualTo(Bounds(_stage.TopBar).yMin), "under the top bar");
            Assert.That(frame.xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.View).xMax), "right of the group panel");
            var parts = new Component[]
            {
                view.Frame.Title, view.Frame.CloseButton, view.ClassScroll, view.ClassScroll.verticalScrollbar, view.WearLabel, view.Portrait,
                view.Plate, view.Name, view.Die, view.LookRows.HairLeft, view.LookRows.HairRight, view.LookRows.HairBox, view.LookRows.BeardLeft, view.LookRows.BeardRight, view.LookRows.BeardBox,
                view.LookRows.RandomLook, view.PriceLabel, view.Free, view.GoldIcon, view.Gold, view.FreeLeft, view.Characters, view.Message, view.Hire,
            };
            foreach (var part in parts.Concat(view.Tabs).Append(view.ClassHeader).Append(view.Stats.Title).Concat(view.Stats.Labels).Concat(view.Stats.Values).Concat(view.WearLines)
                .Concat(view.LookRows.Labels).Append(view.NameLabel).Concat(view.LookRows.Bodies).Concat(view.LookRows.Swatches.Where(swatch => swatch.gameObject.activeSelf)))
            {
                Assert.That(Holds(frame, Bounds(part)), Is.True, part.name);
            }

            foreach (var row in view.ClassRows.Where(row => row.gameObject.activeSelf))
            {
                Assert.That(Holds(Bounds(view.ClassScroll.viewport), Bounds(row)), Is.True, row.Name.text);
            }

            Assert.That(view.LookRows.Swatches.Count(swatch => swatch.gameObject.activeSelf), Is.EqualTo(4), "a swatch per skin tone");
            var assets = _stage.Assets;
            string longestClass = assets.ClassIds.Select(assets.ClassName).OrderByDescending(name => name.Length).First();
            AssertFits(view.ClassRows[0].Name, longestClass);
            AssertFits(view.Stats.Title, $"{longestClass}, level 1");
            foreach (var value in view.Stats.Values)
            {
                AssertFits(value, "99,999");
            }

            // A label left and its value right share one line: both fit side by side, for each stat.
            Assert.That(view.Stats.Labels, Has.Length.EqualTo(11));
            for (int i = 0; i < view.Stats.Labels.Length; i++)
            {
                var label = view.Stats.Labels[i];
                string shown = view.Stats.Values[i].text;
                view.Stats.Values[i].SetText("99,999");
                view.Stats.Values[i].ForceMeshUpdate();
                label.ForceMeshUpdate();
                Assert.That(label.text, Is.Not.Empty, label.name);
                Assert.That(label.preferredWidth + view.Stats.Values[i].preferredWidth, Is.LessThan(label.rectTransform.rect.width), label.text);
                view.Stats.Values[i].SetText(shown);
                view.Stats.Values[i].ForceMeshUpdate();
            }

            AssertFits(view.WearLabel, "Starts wearing:");
            foreach (string item in new[] { "rusty_sword", "cloth_armor", "leather_cap", "wooden_shield", "cloth_cloak", "cloth_gloves" })
            {
                AssertFits(view.WearLines[0], assets.ItemName(new Pit.Sim.Content.ContentId(item)));
            }

            string longestName = assets.MaleNames.Concat(assets.FemaleNames).OrderByDescending(name => name.Length).First();
            AssertFits(view.Plate, longestName);
            AssertFits(view.Message, $"Hired: {longestName}.");
            foreach (var check in new[] { HireCheck.TooMany, HireCheck.NoName, HireCheck.UnknownClass, HireCheck.NotStarter, HireCheck.UnknownLook, HireCheck.NoGold })
            {
                AssertFits(view.Message, new HireRule().ReasonOf(check).ToString());
            }

            var appearance = assets.Appearance!;
            AssertFits(view.LookRows.HairBox, WidestHairstyleName());
            AssertFits(view.LookRows.BeardBox, appearance.Beards.Select(option => assets.BeardName(new Pit.Sim.Content.ContentId(option.Key))).Append("None").OrderByDescending(name => name.Length).First());
            AssertFits(view.Free, "Free");
            AssertFits(view.FreeLeft, "Free hires left: 99");
            AssertFits(view.Gold, "99,999,999");
            AssertFits(view.Characters, "Characters: 100 / 100");
            AssertFits(view.PriceLabel, "Price");
            foreach (var label in view.TabLabels.Concat(view.LookRows.BodyLabels).Concat(view.LookRows.Labels).Append(view.NameLabel))
            {
                AssertFits(label, label.text);
            }

            foreach (var button in new[] { view.LookRows.RandomLook, view.Hire })
            {
                AssertFits(button.Label, button.Label.text);
            }
        }

        /// <summary>No class chosen is drawn like any class: written when it changed, not in every frame.</summary>
        [Test]
        public void DrawClass_NullTwice_WritesOnce()
        {
            _stage.Refresh();
            new BuildingWindows(_stage.Windows, _stage.Assets).Open(BuildingKind.Tavern);
            _stage.Refresh();
            var view = _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            Assert.That(view.Stats.Title.text, Is.Not.Empty, "precondition: a class is drawn");

            view.DrawClass(null);
            Assert.That(view.Stats.Title.text, Is.Empty, "the first one blanks it");
            // What a second write would blank again.
            view.Stats.Title.text = "untouched";
            view.DrawClass(null);

            Assert.That(view.Stats.Title.text, Is.EqualTo("untouched"));
        }

        /// <summary>The pooled view's next opening finds nothing of the class the last one drew.</summary>
        [Test]
        public void Forget_DrawnClass_Blanked()
        {
            _stage.Refresh();
            new BuildingWindows(_stage.Windows, _stage.Assets).Open(BuildingKind.Tavern);
            _stage.Refresh();
            var view = _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            Assert.That(view.Stats.Title.text, Is.Not.Empty, "precondition: a class is drawn");

            view.Forget();

            Assert.That(view.Stats.Title.text, Is.Empty);
        }

        /// <summary>
        /// Review Focus 5: Appearance at 960x540 with a full list, every part inside the window, the rows inside the list's
        /// viewport and the widest texts: the tab's label, the longest name, "Look changed: …" with it, the look change's
        /// refusals and the empty list's words. A row's class line may be cut: its level is always seen, the rest is in its
        /// tooltip. Its body row is hidden.
        /// </summary>
        [Test]
        public void FitsAtSmallestCanvas_Looks()
        {
            Canvas.sizeDelta = _smallestCanvas;
            var assets = _stage.Assets;
            string longestName = assets.MaleNames.Concat(assets.FemaleNames).OrderByDescending(name => name.Length).First();
            for (int i = 0; i < _stage.Ui.Config.TavernRows + 1; i++)
            {
                _stage.Sim.Hire(i == 0 ? longestName : $"Hero{i}", TavernContent.Warrior);
            }

            _stage.Refresh();
            new BuildingWindows(_stage.Windows, assets).Open(BuildingKind.Tavern);
            _stage.Refresh();
            var view = _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            view.Tabs[(int)TavernTab.Looks].onClick.Invoke();
            _stage.Refresh();
            LayOut();

            var frame = Bounds(view.Frame);
            Assert.That(Holds(Bounds(Canvas), frame), Is.True, "on the screen");
            var parts = new Component[]
            {
                view.HubHeader, view.HubScroll, view.HubScroll.verticalScrollbar, view.Portrait, view.Plate, view.LookRows.HairLeft, view.LookRows.HairRight,
                view.LookRows.HairBox, view.LookRows.BeardLeft, view.LookRows.BeardRight, view.LookRows.BeardBox, view.LookRows.RandomLook, view.LooksMessage, view.Reset, view.Apply, view.Dismiss,
            };
            Assert.That(view.LookRows.Bodies.Select(body => body.gameObject.activeSelf).Append(view.LookRows.Labels[LookRowsView.BodyRow].gameObject.activeSelf), Has.All.False, "no body row");
            foreach (var part in parts.Concat(view.LookRows.Labels.Skip(LookRowsView.HairRow)).Concat(view.LookRows.Swatches.Where(swatch => swatch.gameObject.activeSelf)))
            {
                Assert.That(Holds(frame, Bounds(part)), Is.True, part.name);
            }

            var rows = view.HubRows.Where(row => row.gameObject.activeSelf).ToArray();
            Assert.That(rows, Has.Length.EqualTo(_stage.Ui.Config.TavernRows), "a full list");
            foreach (var row in rows)
            {
                Assert.That(Holds(Bounds(view.HubScroll.viewport), Bounds(row)), Is.True, row.Name.text);
                Assert.That(Holds(Bounds(row), Bounds(row.Head.transform.parent)), Is.True, "the head's mask in its row");
            }

            Assert.That(Bounds(view.LooksMessage).xMax, Is.LessThanOrEqualTo(Bounds(view.Reset).xMin), "the line left of the buttons");
            AssertFits(rows[0].Name, longestName);
            string longestClass = assets.ClassIds.Select(assets.ClassName).OrderByDescending(name => name.Length).First();
            AssertFits(rows[0].Class, "Level 99, …");
            string classLine = $"Level 99, {longestClass}";
            rows[0].Class.SetText(classLine);
            LayOut();
            Assert.That(rows[0].Class.preferredWidth, Is.GreaterThan(rows[0].Class.rectTransform.rect.width), "precondition: the longest class is cut");
            _stage.Hover(rows[0].ClassTip);
            Assert.That(_stage.Tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_stage.Tooltip.Name.text, Is.EqualTo(classLine));
            _stage.Leave(rows[0].ClassTip);
            AssertFits(view.Plate, longestName);
            AssertFits(view.LooksMessage, $"Look changed: {longestName}.");
            AssertFits(view.LooksMessage, $"Dismissed: {longestName}.");
            foreach (var check in System.Enum.GetValues(typeof(DismissCheck)).Cast<DismissCheck>())
            {
                AssertFits(view.LooksMessage, new DismissRule().ReasonOf(check).ToString());
            }

            foreach (string refusal in new[] { RosterRefusals.UnknownLook, RosterRefusals.LookTwice, RosterRefusals.NotACharacter, RosterRefusals.BodyFixed })
            {
                AssertFits(view.LooksMessage, refusal);
            }

            var tab = view.TabLabels[(int)TavernTab.Looks];
            Assert.That(tab.text, Is.EqualTo("Appearance"));
            AssertFits(tab, tab.text);
            AssertFits(view.HubEmpty, "No one is in the village.");
            AssertFits(view.HubHeader, view.HubHeader.text);
            foreach (var button in new[] { view.Reset, view.Apply, view.Dismiss })
            {
                AssertFits(button.Label, button.Label.text);
            }
        }

        /// <summary>The widest hairstyle name of both bodies' lists fits the hairstyle box on Hire and on Appearance at 960x540.</summary>
        [Test]
        public void FitsAtSmallestCanvas_Hire_Looks()
        {
            Canvas.sizeDelta = _smallestCanvas;
            _stage.Sim.Hire("Ada", TavernContent.Warrior);
            _stage.Refresh();
            new BuildingWindows(_stage.Windows, _stage.Assets).Open(BuildingKind.Tavern);
            _stage.Refresh();
            var view = _stage.Ui.Canvas.GetComponentsInChildren<TavernView>().Single();
            LayOut();
            string widest = WidestHairstyleName();

            Assert.That(widest, Is.Not.Empty);
            AssertFits(view.LookRows.HairBox, widest);
            view.Tabs[(int)TavernTab.Looks].onClick.Invoke();
            _stage.Refresh();
            LayOut();
            AssertFits(view.LookRows.HairBox, widest);
        }

        /// <summary>The longest display name among both bodies' hairstyles.</summary>
        private string WidestHairstyleName()
        {
            var assets = _stage.Assets;
            var appearance = assets.Appearance!;
            return appearance.MaleHairstyles.Concat(appearance.FemaleHairstyles)
                .Select(option => assets.HairstyleName(new Pit.Sim.Content.ContentId(option.Key)))
                .OrderByDescending(name => name.Length).First();
        }

        private void AssertFits(TMP_Text text, string value)
        {
            string shown = text.text;
            text.SetText(value);
            text.ForceMeshUpdate();
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), $"{text.name}: {value}");
            text.SetText(shown);
            text.ForceMeshUpdate();
        }

        private void LayOut()
        {
            new UiLayout(_stage.Ui.Canvas).LayOut();
        }

        private Rect Bounds(Component part)
        {
            return new UiLayout(_stage.Ui.Canvas).BoundsOf(part);
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }
    }
}
