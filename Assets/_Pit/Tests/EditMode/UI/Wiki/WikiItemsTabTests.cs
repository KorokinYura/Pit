using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Wiki;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>The wiki's items tab beside the enemies': its list and filter, what each tab keeps, and the links from one to the other.</summary>
    public sealed class WikiItemsTabTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Tail = "rat_tail";
        private const string Sword = "rusty_sword";
        private const string Closed = "???";

        private WikiWindowStage _stage = null!;

        private WikiView View => _stage.View;

        private ContentId Chosen => _stage.Rows.Where(row => row.Button.IsChosen).Select(row => row.Entry).SingleOrDefault();

        private ItemCategory Filter => View.Filters.Select((tab, place) => (tab.IsChosen, Category: _stage.Panel.ItemCategories.Row[place])).Single(tab => tab.IsChosen).Category;

        [SetUp]
        public void SetUp()
        {
            // Nothing but the field is open, so the shop's goods and the recipes open no item.
            _stage = new WikiWindowStage(startLocation: "field");
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Items_OpenOnesFirst_ThenWhatANewGameCanGet()
        {
            _stage.Player.FindItem(Sword);
            _stage.Open();
            _stage.ShowTab(WikiTab.Items);

            Assert.That((View.Enemies.gameObject.activeSelf, View.Items.gameObject.activeSelf), Is.EqualTo((false, true)));
            Assert.That(_stage.Names[0], Is.EqualTo(ItemName(Sword)));
            Assert.That(_stage.Names.Skip(1), Is.Not.Empty.And.All.EqualTo(Closed));
            var slots = _stage.Rows.Cast<WikiItemRowView>().Select(row => row.Slot).ToArray();
            Assert.That((slots[0].Item, slots[0].Icon.sprite), Is.EqualTo((new ContentId(Sword), _stage.Panel.Assets.ItemIcon(new ContentId(Sword)))));
            Assert.That((slots[1].Item, slots[1].Unknown.gameObject.activeSelf, slots[1].Back.color), Is.EqualTo((default(ContentId), true, _stage.Panel.Ui.Config.EmptySlotColor)));
            Assert.That(View.Items.Rows, Has.Count.EqualTo(_stage.Panel.Ui.Config.WikiItemRows));
        }

        [Test]
        public void SlotOfARow_Click_ChoosesIt()
        {
            _stage.Player.FindItem(Sword);
            _stage.Open();
            _stage.ShowTab(WikiTab.Items);

            _stage.Panel.Click(((WikiItemRowView)_stage.Rows[0]).Slot);
            _stage.Refresh();
            Assert.That((Chosen, View.ItemPage.Name.text), Is.EqualTo((new ContentId(Sword), ItemName(Sword))));

            _stage.Panel.Click(((WikiItemRowView)_stage.Rows[1]).Slot);
            _stage.Refresh();
            Assert.That(Chosen, Is.EqualTo(new ContentId(Sword)), "a closed one does nothing");
        }

        /// <summary>A category leaves only its own items, the closed ones too; a search in it only the open ones it finds.</summary>
        [Test]
        public void Filter_ShowsItsCategoryAlone()
        {
            _stage.Player.FindItem(Sword);
            _stage.Player.FindItem(Tail);
            _stage.Open();
            _stage.ShowTab(WikiTab.Items);
            int all = _stage.Names.Length;

            ChooseFilter(ItemCategory.Other);
            Assert.That(_stage.Names, Is.EqualTo(new[] { ItemName(Tail) }), "the test content's only trophy");

            ChooseFilter(ItemCategory.Weapons);
            Assert.That(_stage.Rows[0].Entry, Is.EqualTo(new ContentId(Sword)));
            Assert.That(_stage.Rows.Select(row => _stage.Panel.ItemCategories.Of(row.Entry)), Is.All.EqualTo(ItemCategory.Weapons));

            View.Items.Search.Field.text = "tail";
            _stage.Refresh();
            Assert.That((_stage.Names.Length, View.Items.Empty.gameObject.activeSelf), Is.EqualTo((0, true)));

            View.Items.Search.Field.text = "";
            ChooseFilter(ItemCategory.All);
            Assert.That(_stage.Names, Has.Length.EqualTo(all));
        }

        [Test]
        public void NothingFound_SaysSo_BesideTheFilter()
        {
            _stage.Open();
            float enemies = View.Nothing.rectTransform.anchoredPosition.y;

            _stage.ShowTab(WikiTab.Items);

            Assert.That((View.Nothing.gameObject.activeSelf, View.Nothing.text), Is.EqualTo((true, "No items found yet.")));
            Assert.That(View.Nothing.rectTransform.anchoredPosition.y, Is.EqualTo(enemies - View.ItemsDrop));
        }

        /// <summary>The items' page begins lower, beside the filter, and ends where the enemies' does.</summary>
        [Test]
        public void ItemsPage_BeginsLower_EndsTheSame()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.FindItem(Sword);
            _stage.OpenOn(Rat);
            var details = (RectTransform)View.Details.transform;
            var (top, bottom) = (details.offsetMax.y, details.offsetMin.y);

            _stage.ShowTab(WikiTab.Items);
            _stage.Choose(Sword);
            Assert.That((details.offsetMax.y, details.offsetMin.y), Is.EqualTo((top - View.ItemsDrop, bottom)));

            _stage.ShowTab(WikiTab.Enemies);
            Assert.That((details.offsetMax.y, details.offsetMin.y), Is.EqualTo((top, bottom)));
        }

        [Test]
        public void EachTab_KeepsItsChosenEntry()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.FindItem(Sword);
            _stage.OpenOn(Rat);
            _stage.ShowTab(WikiTab.Items);
            Assert.That((Chosen, View.Details.gameObject.activeSelf), Is.EqualTo((default(ContentId), false)), "nothing chosen here yet");
            _stage.Choose(Sword);

            _stage.ShowTab(WikiTab.Enemies);
            Assert.That((Chosen, View.EnemyPage.Name.text, View.EnemyPage.gameObject.activeInHierarchy, View.ItemPage.gameObject.activeSelf), Is.EqualTo((new ContentId(Rat), "Rat", true, false)));

            _stage.ShowTab(WikiTab.Items);
            Assert.That((Chosen, View.ItemPage.Name.text, View.ItemPage.gameObject.activeInHierarchy, View.EnemyPage.gameObject.activeSelf), Is.EqualTo((new ContentId(Sword), ItemName(Sword), true, false)));
        }

        /// <summary>Also the entry of the tab that isn't shown, and it isn't chosen again when it opens again.</summary>
        [Test]
        public void ShowAllOff_DropsAClosedEntry_OfTheOtherTabToo()
        {
            _stage.Panel.Wiki.CanShowAll = true;
            _stage.Panel.Wiki.ShowsAll = true;
            _stage.OpenOn(Rat);
            _stage.ShowTab(WikiTab.Items);

            _stage.Panel.Click(View.ShowAll);
            _stage.Refresh();
            _stage.Panel.Click(View.ShowAll);
            _stage.Refresh();
            _stage.ShowTab(WikiTab.Enemies);

            Assert.That((Chosen, View.Details.gameObject.activeSelf), Is.EqualTo((default(ContentId), false)));
        }

        [Test]
        public void Reopen_IsOnTheEnemies_WithNoFilterAndNothingChosen()
        {
            _stage.Player.FindItem(Sword);
            _stage.OpenOnItem(Sword);
            ChooseFilter(ItemCategory.Weapons);
            View.Items.Search.Field.text = "rus";
            _stage.Refresh();

            _stage.Panel.Windows.Close(WindowId.Wiki);
            _stage.Open();
            Assert.That((View.Enemies.gameObject.activeSelf, View.Items.gameObject.activeSelf), Is.EqualTo((true, false)));

            _stage.ShowTab(WikiTab.Items);
            Assert.That((Filter, View.Items.Search.Text, Chosen, View.Details.gameObject.activeSelf), Is.EqualTo((ItemCategory.All, "", default(ContentId), false)));
        }

        [Test]
        public void Link_FromADrop_OpensTheItemOnTheItemsTab()
        {
            ShowRatWithTail();

            _stage.Panel.Click(_stage.Drops[0].Name);
            _stage.Refresh();

            AssertTailIsShown();
        }

        [Test]
        public void SlotOfADrop_Click_OpensTheItem()
        {
            ShowRatWithTail();

            _stage.Panel.RightClick(_stage.Drops[0].Slot);
            _stage.Refresh();
            Assert.That(View.EnemyPage.gameObject.activeInHierarchy, Is.True, "only a left click opens it");

            _stage.Panel.Click(_stage.Drops[0].Slot);
            _stage.Refresh();
            AssertTailIsShown();
        }

        /// <summary>Everything is open, in the content's order; every link leads through <see cref="WikiController.Open"/>.</summary>
        [Test]
        public void Link_ToARowOutOfView_ScrollsTheListToIt()
        {
            ShowEverything();
            _stage.OpenOn(Rat);
            var far = _stage.Panel.Assets.ItemIds[20];
            Assert.That(_stage.Panel.Ui.Config.WikiItemRows, Is.LessThan(20), "precondition: under the rows shown");

            _stage.OpenController().Open(far, WikiTab.Items);
            _stage.Refresh();
            Assert.That((Chosen, _stage.Rows.Last().Entry), Is.EqualTo((far, far)), "by the fewest rows: the last one shown");
            Assert.That(View.Items.Scroll.content.anchoredPosition.y, Is.EqualTo((21 - _stage.Rows.Length) * View.Items.Pitch));

            var near = _stage.Panel.Assets.ItemIds[2];
            _stage.OpenController().Open(near, WikiTab.Items);
            _stage.Refresh();
            Assert.That((Chosen, _stage.Rows[0].Entry), Is.EqualTo((near, near)), "back up: the first one shown");
        }

        /// <summary>Scrolled on by hand, the list stays: a link to a row in view, a click on a row and a steady frame don't move it.</summary>
        [Test]
        public void RowInView_ChosenAnyWay_LeavesTheListWhereItIs()
        {
            ShowEverything();
            _stage.Open();
            _stage.ShowTab(WikiTab.Items);
            var content = View.Items.Scroll.content;
            content.anchoredPosition = new Vector2(0f, 3 * View.Items.Pitch);
            _stage.Refresh();
            var place = content.anchoredPosition;

            _stage.OpenController().Open(_stage.Rows[5].Entry, WikiTab.Items);
            _stage.Refresh();
            Assert.That((Chosen, content.anchoredPosition), Is.EqualTo((_stage.Rows[5].Entry, place)), "a link");

            _stage.Panel.Click(_stage.Rows[2].Button);
            _stage.Refresh();
            Assert.That((Chosen, content.anchoredPosition), Is.EqualTo((_stage.Rows[2].Entry, place)), "a click");

            content.anchoredPosition = new Vector2(0f, 20 * View.Items.Pitch);
            _stage.Refresh();
            Assert.That((Chosen, content.anchoredPosition.y), Is.EqualTo((default(ContentId), 20 * View.Items.Pitch)), "scrolled away from the chosen one");
        }

        /// <summary>A list of one row, and a link to the second enemy.</summary>
        [Test]
        public void Link_ToAnEnemyOutOfView_ScrollsTheListToIt()
        {
            _stage.Panel.Ui.Config.WikiEnemyRows = 1;
            ShowEverything();
            _stage.Open();
            Assert.That(_stage.Names, Is.EqualTo(new[] { "Rat" }), "precondition");
            _stage.OpenController().Open(new ContentId(Sword), WikiTab.Items);
            _stage.Refresh();

            _stage.Panel.Click(_stage.LinesUnder("Dropped by").Single(line => line.Target == new ContentId(King)));
            _stage.Refresh();

            Assert.That((Chosen, View.EnemyPage.Name.text), Is.EqualTo((new ContentId(King), "Rat king")));
        }

        /// <summary>As in the shop and at the forge; another one shows its list from the top.</summary>
        [Test]
        public void ChosenFilter_ClickedAgain_LeavesTheListWhereItIs()
        {
            ShowEverything();
            _stage.Open();
            _stage.ShowTab(WikiTab.Items);
            ChooseFilter(ItemCategory.Weapons);
            var content = View.Items.Scroll.content;
            content.anchoredPosition = new Vector2(0f, View.Items.Pitch);
            _stage.Refresh();

            ChooseFilter(ItemCategory.Weapons);
            Assert.That(content.anchoredPosition.y, Is.EqualTo(View.Items.Pitch));

            ChooseFilter(ItemCategory.All);
            Assert.That(content.anchoredPosition.y, Is.Zero);
        }

        [Test]
        public void Link_HiddenByTheFilter_ClearsIt()
        {
            _stage.Player.FindItem(Sword);
            ShowRatWithTail();
            _stage.ShowTab(WikiTab.Items);
            ChooseFilter(ItemCategory.Weapons);
            _stage.ShowTab(WikiTab.Enemies);

            _stage.Panel.Click(_stage.Drops[0].Name);
            _stage.Refresh();

            AssertTailIsShown();
            Assert.That(Filter, Is.EqualTo(ItemCategory.All));
        }

        /// <summary>A search of the other tab that hides the entry goes, and a filter that shows it stays.</summary>
        [Test]
        public void Link_HiddenByTheSearch_ClearsItAlone()
        {
            _stage.Player.FindItem(Sword);
            ShowRatWithTail();
            _stage.ShowTab(WikiTab.Items);
            ChooseFilter(ItemCategory.Other);
            View.Items.Search.Field.text = "rusty";
            _stage.ShowTab(WikiTab.Enemies);

            _stage.Panel.Click(_stage.Drops[0].Name);
            _stage.Refresh();

            AssertTailIsShown();
            Assert.That((View.Items.Search.Text, Filter), Is.EqualTo(("", ItemCategory.Other)));
        }

        /// <summary>A closed name leads nowhere, and an entry that is closed isn't opened by any other way.</summary>
        [Test]
        public void Link_ToAClosedEntry_IsNone()
        {
            _stage.Player.Meet(Rat);
            _stage.OpenOn(Rat);
            var drop = _stage.Drops[0];
            Assert.That((drop.Name.Text.text, drop.Name.Target), Is.EqualTo((Closed, default(ContentId))));

            _stage.Panel.Click(drop.Name);
            _stage.Panel.Click(drop.Slot);
            _stage.OpenController().Open(new ContentId(Tail), WikiTab.Items);
            _stage.Refresh();

            Assert.That((View.EnemyPage.gameObject.activeInHierarchy, Chosen), Is.EqualTo((true, new ContentId(Rat))));
        }

        [Test]
        public void SteadyFrame_AllocatesNothing()
        {
            _stage.Player.Meet(King);
            _stage.Player.FindItem(Sword);
            _stage.OpenOnItem(Sword);
            // Once the discoveries' write is older than the world's version.
            _stage.Panel.Sim.Tick();
            _stage.Refresh();
            _stage.Refresh();
            var window = _stage.OpenController();

            Assert.That(() => window.Refresh(1f), Is.Not.AllocatingGCMemory());
        }

        private void ShowEverything()
        {
            _stage.Panel.Wiki.CanShowAll = true;
            _stage.Panel.Wiki.ShowsAll = true;
        }

        private void ShowRatWithTail()
        {
            _stage.Player.Meet(Rat);
            _stage.Player.FindDrop(Rat, Tail);
            _stage.Player.FindItem(Tail);
            _stage.OpenOn(Rat);
        }

        private void AssertTailIsShown()
        {
            Assert.That((View.Items.gameObject.activeSelf, View.ItemPage.gameObject.activeInHierarchy, View.ItemPage.Name.text, Chosen), Is.EqualTo((true, true, ItemName(Tail), new ContentId(Tail))));
        }

        private void ChooseFilter(ItemCategory category)
        {
            _stage.Panel.Click(View.Filters[_stage.Panel.ItemCategories.Row.ToList().IndexOf(category)]);
            _stage.Refresh();
        }

        private string ItemName(string key) => _stage.Panel.Assets.ItemName(new ContentId(key));
    }
}
