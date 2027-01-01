using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>The shipped wiki window: its list, its search, what is chosen and what an opening starts with.</summary>
    public sealed class WikiWindowTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Closed = "???";

        private WikiWindowStage _stage = null!;

        private ContentId Chosen => _stage.Rows.Where(row => row.Button.IsChosen).Select(row => row.Entry).SingleOrDefault();

        [SetUp]
        public void SetUp()
        {
            _stage = new WikiWindowStage();
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void ClosedEnemies_StandLast_AndCantBeChosen()
        {
            // The catalog has the rat first.
            _stage.Player.Meet(King);
            var view = _stage.Open();

            Assert.That(_stage.Names, Is.EqualTo(new[] { "Rat king", Closed }));
            Assert.That(_stage.Rows[1].Name.color, Is.EqualTo(_stage.Panel.Ui.Config.DisabledTextColor));

            _stage.Panel.Click(_stage.Rows[1].Button);
            _stage.Refresh();

            Assert.That((Chosen, view.Details.gameObject.activeSelf), Is.EqualTo((default(ContentId), false)));
        }

        [Test]
        public void Choosing_ShowsItsPage_InTheChosenColor()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.Meet(King);
            var view = _stage.OpenOn(King);

            Assert.That((Chosen, view.EnemyPage.Name.text), Is.EqualTo((new ContentId(King), "Rat king")));
            Assert.That(_stage.Rows.Single(row => row.Entry == Chosen).Name.color, Is.EqualTo(_stage.Panel.Ui.Config.ChosenColor));
            Assert.That(view.Nothing.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Search_FindsOnlyOpenOnes()
        {
            _stage.Player.Meet(King);
            var view = _stage.Open();

            view.Enemies.Search.Field.text = "RAT";
            _stage.Refresh();
            Assert.That(_stage.Names, Is.EqualTo(new[] { "Rat king" }), "the rat isn't met");

            view.Enemies.Search.Field.text = "wolf";
            _stage.Refresh();
            Assert.That(_stage.Names, Is.Empty);
            Assert.That((view.Enemies.Empty.gameObject.activeSelf, view.Enemies.Empty.text), Is.EqualTo((true, "Nothing found.")));

            view.Enemies.Search.Field.text = "";
            _stage.Refresh();
            Assert.That(_stage.Names, Is.EqualTo(new[] { "Rat king", Closed }));
            Assert.That(view.Enemies.Empty.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void Search_KeepsTheChosenOne()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.Meet(King);
            var view = _stage.OpenOn(Rat);

            view.Enemies.Search.Field.text = "king";
            _stage.Refresh();
            Assert.That((Chosen, view.EnemyPage.Name.text, view.Details.gameObject.activeSelf), Is.EqualTo((default(ContentId), "Rat", true)));

            view.Enemies.Search.Field.text = "";
            _stage.Refresh();
            Assert.That(Chosen, Is.EqualTo(new ContentId(Rat)));
        }

        /// <summary>Nothing is chosen at first; only a tab with nothing open says why.</summary>
        [Test]
        public void NothingChosen_SaysSo_OnlyWhileNoneIsMet()
        {
            var view = _stage.Open();
            Assert.That((view.Nothing.gameObject.activeSelf, view.Nothing.text, view.Details.gameObject.activeSelf), Is.EqualTo((true, "No enemies met yet.", false)));

            _stage.Player.Meet(Rat);
            _stage.Refresh();
            Assert.That((view.Nothing.gameObject.activeSelf, view.Details.gameObject.activeSelf), Is.EqualTo((false, false)));
        }

        [Test]
        public void Met_WhileOpen_OpensItsRow()
        {
            _stage.Open();

            _stage.Player.Meet(Rat);
            _stage.Refresh();

            Assert.That(_stage.Names, Is.EqualTo(new[] { "Rat", Closed }));
        }

        /// <summary>A kill moves only the count: what else is drawn stays as it was, as a mark on it shows.</summary>
        [Test]
        public void Kill_WhileOpen_RedrawsTheCount()
        {
            const string mark = "as it was";
            _stage.Player.Meet(Rat, 2);
            var view = _stage.OpenOn(Rat);
            Assert.That((view.EnemyPage.Killed.text, view.EnemyPage.Killed.color), Is.EqualTo(("Killed: 2", _stage.Panel.Ui.Config.SuccessColor)));
            view.EnemyPage.Behavior.SetText(mark);
            _stage.Rows[0].Name.SetText(mark);

            _stage.Player.SetKills(Rat, 12345);
            _stage.Refresh();

            Assert.That((view.EnemyPage.Killed.text, view.EnemyPage.Behavior.text, _stage.Rows[0].Name.text), Is.EqualTo(("Killed: 12,345", mark, mark)));
        }

        [Test]
        public void ShowAll_WithoutTheDevTools_IsNotThere()
        {
            Assert.That(_stage.Open().ShowAll.gameObject.activeSelf, Is.False);
        }

        [Test]
        public void ShowAll_OpensEverything_ShowAllOff_WithAClosedEnemyChosen_ChoosesNothing()
        {
            _stage.Panel.Wiki.CanShowAll = true;
            _stage.Player.Meet(Rat);
            var view = _stage.Open();
            Assert.That((view.ShowAll.gameObject.activeSelf, view.ShowAll.IsOn), Is.EqualTo((true, false)));

            _stage.Panel.Click(view.ShowAll);
            _stage.Refresh();
            Assert.That((view.ShowAll.IsOn, string.Join(", ", _stage.Names)), Is.EqualTo((true, "Rat, Rat king")));

            _stage.Choose(King);
            Assert.That(view.EnemyPage.Name.text, Is.EqualTo("Rat king"), "precondition");
            _stage.Panel.Click(view.ShowAll);
            _stage.Refresh();
            Assert.That((view.ShowAll.IsOn, Chosen, view.Details.gameObject.activeSelf), Is.EqualTo((false, default(ContentId), false)));

            _stage.Panel.Click(view.ShowAll);
            _stage.Refresh();
            Assert.That((Chosen, view.Details.gameObject.activeSelf), Is.EqualTo((default(ContentId), false)), "not chosen again by itself");
        }

        [Test]
        public void Reopen_ShowsNothingOfTheLastOpening()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.Meet(King);
            var view = _stage.OpenOn(Rat);
            view.Enemies.Search.Field.text = "rat k";
            _stage.Refresh();
            view.Details.Scroll.content.anchoredPosition = new Vector2(0f, 24f);

            _stage.Panel.Windows.Close(WindowId.Wiki);
            _stage.Panel.Windows.Open(WindowId.Wiki);

            // As drawn by the opening itself, before its first frame.
            Assert.That(_stage.View, Is.SameAs(view), "the same view");
            Assert.That((view.Enemies.Search.Text, string.Join(", ", _stage.Names)), Is.EqualTo(("", "Rat, Rat king")));
            Assert.That((Chosen, view.Details.gameObject.activeSelf), Is.EqualTo((default(ContentId), false)));

            _stage.Choose(Rat);
            Assert.That((view.EnemyPage.Name.text, view.Details.Scroll.content.anchoredPosition), Is.EqualTo(("Rat", Vector2.zero)));
        }

        [Test]
        public void Open_AnEntryTheSearchHides_ClearsTheSearch()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.Meet(King);
            var view = _stage.Open();
            view.Enemies.Search.Field.text = "king";
            _stage.Refresh();

            _stage.OpenController().Open(new ContentId(King), WikiTab.Enemies);
            Assert.That((view.Enemies.Search.Text, view.EnemyPage.Name.text), Is.EqualTo(("king", "Rat king")), "the search shows it");

            _stage.OpenController().Open(new ContentId(Rat), WikiTab.Enemies);
            Assert.That((view.Enemies.Search.Text, view.EnemyPage.Name.text, Chosen), Is.EqualTo(("", "Rat", new ContentId(Rat))));
        }

        [Test]
        public void Open_AClosedEntry_ChangesNothing()
        {
            _stage.Player.Meet(Rat);
            var view = _stage.OpenOn(Rat);

            _stage.OpenController().Open(new ContentId(King), WikiTab.Enemies);

            Assert.That((Chosen, view.EnemyPage.Name.text), Is.EqualTo((new ContentId(Rat), "Rat")));
        }

        [Test]
        public void SteadyFrame_AllocatesNothing()
        {
            _stage.Player.Meet(Rat, 5);
            _stage.OpenOn(Rat);
            // Once the discoveries' write is older than the world's version.
            _stage.Panel.Sim.Tick();
            _stage.Refresh();
            _stage.Refresh();
            var window = _stage.OpenController();

            Assert.That(() => window.Refresh(1f), Is.Not.AllocatingGCMemory());
        }

        /// <summary>The smallest canvas: on the screen, between the bars, with everything inside the frame.</summary>
        [Test]
        public void FitsAtSmallestCanvas()
        {
            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = new Vector2(960f, 540f);
            _stage.Player.Meet(Rat);
            var view = _stage.OpenOn(Rat);
            Canvas.ForceUpdateCanvases();

            var frame = Bounds(view.Frame);
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(-270f + _stage.Panel.BarHeight), "above the bottom bar");
            Assert.That(frame.yMax, Is.LessThanOrEqualTo(Bounds(_stage.Panel.TopBar).yMin), "under the top bar");
            Assert.That(frame.center.x, Is.EqualTo(0f).Within(0.5f), "in the middle");
            foreach (var part in new Component[] { view.Enemies.Search, view.Enemies.Scroll, view.Enemies.Scroll.verticalScrollbar, view.Details, view.Details.Scroll.verticalScrollbar, view.ShowAllLabel })
            {
                var bounds = Bounds(part);
                Assert.That(bounds.xMin >= frame.xMin && bounds.xMax <= frame.xMax && bounds.yMin >= frame.yMin && bounds.yMax <= frame.yMax, Is.True, part.name);
            }
        }

        private Rect Bounds(Component part)
        {
            var rect = (RectTransform)part.transform;
            var canvas = _stage.Panel.Ui.Canvas.transform;
            Vector2 min = canvas.InverseTransformPoint(rect.TransformPoint(rect.rect.min));
            Vector2 max = canvas.InverseTransformPoint(rect.TransformPoint(rect.rect.max));
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }
    }
}
