using System.Linq;
using System.Text;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Quests;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Wiki;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Wiki
{
    /// <summary>An item's page: where it comes from and what it is for, and what the page keeps back of what is closed.</summary>
    public sealed class ItemPageTests
    {
        private const string Rat = "rat";
        private const string King = "rat_king";
        private const string Sword = "rusty_sword";
        private const string Closed = "???";
        private const string NoSource = "No known source.";
        private const float LineHeight = 12f;

        private ContentDefinitions _content = null!;
        private WikiWindowStage? _stage;

        [SetUp]
        public void SetUp()
        {
            _content = new TestContent().Create();
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _stage = null;
        }

        /// <summary>The card's words to the letter, the price with them, so the shop's part needs none.</summary>
        [Test]
        public void Head_IsTheItemsCard()
        {
            var page = Show("iron_sword").ItemPage;
            var id = new ContentId("iron_sword");
            var body = new StringBuilder();
            Shown.Panel.Parts.ItemText.WriteBody(body, new ShownItem(id));

            Assert.That((page.Name.text, page.Name.color), Is.EqualTo((ItemName("iron_sword"), Shown.Panel.Ui.Config.ItemNameColor)));
            Assert.That(page.Card.text, Is.EqualTo(body.ToString()).And.Contains("Price "));
            Assert.That((page.Icon.sprite, page.Back.color), Is.EqualTo((Shown.Panel.Parts.Looks.IconOf(default, id), Shown.Panel.Parts.Looks.BackOf(default, id))));
        }

        /// <summary>The slot takes six lines; a longer card, under the name's line, makes the head longer.</summary>
        [TestCase("rat_tail")]
        [TestCase("cloth_armor")]
        public void FirstPart_StandsUnderTheLongerOfSlotAndCard(string item)
        {
            var page = Show(item).ItemPage;

            int lines = Mathf.Max(6, 1 + page.Card.textInfo.lineCount);
            Assert.That(lines, item == "rat_tail" ? Is.EqualTo(6) : Is.GreaterThan(6), "precondition");
            // Only the tail drops; the armor has no source, whose line stands there.
            Assert.That(FirstPartTop(), Is.EqualTo(-lines * LineHeight));
        }

        /// <summary>A set's piece of no one's counts the selected character's: what they put on is drawn on the open page.</summary>
        [Test]
        public void SetPiecePutOn_WhileOpen_RedrawsTheCard()
        {
            _stage = new WikiWindowStage(new ClothSetContent().Create());
            var sim = Shown.Panel.Sim;
            var hero = sim.Hire("hero", "warrior");
            Shown.Player.FindItem("cloth_armor");
            Assert.That(Shown.Panel.Selection.TrySelect(hero), Is.True, "precondition");
            var page = Shown.OpenOnItem("cloth_armor").ItemPage;
            Assert.That(page.Card.text, Does.Contain("(0/4)"));

            sim.Equip(hero, "cloth_hood", default(EquipmentLayout).SlotOf(EquipmentSlotKind.Helmet));
            // As the game's frame does, before the windows.
            Shown.Panel.Parts.SelectedSets.Read();
            Shown.Refresh();

            Assert.That(page.Card.text, Does.Contain("(1/4)"));
        }

        [Test]
        public void KnownRecipe_ListsItsIngredients_WithTheirCounts()
        {
            Show("long_sword");

            Assert.That(Labels(), Is.EqualTo(new[] { "Made at the forge" }));
            Assert.That(Shown.Drops.Select(drop => (drop.Name.Text.text, drop.Value.text)), Is.EqualTo(new[] { (ItemName("long_sword_blade"), "x1"), (ItemName("iron_ore"), "x3"), (ItemName("coal"), "x2"), (ItemName("crystal"), "x10") }));
            Assert.That(Shown.Drops.Select(drop => drop.Name.Target), Is.EqualTo(new[] { new ContentId("long_sword_blade"), new ContentId("iron_ore"), new ContentId("coal"), new ContentId("crystal") }));
        }

        /// <summary>The village is closed, so the known recipe opens none of its ingredients.</summary>
        [Test]
        public void ClosedIngredient_SaysNeitherNameNorCount()
        {
            ShowFrom("arena", "treated_leather");

            var ingredient = Shown.Drops.Single();
            Assert.That((ingredient.Name.Text.text, ingredient.Value.text, ingredient.Slot.Item, ingredient.Name.Target), Is.EqualTo((Closed, "?", default(ContentId), default(ContentId))));
        }

        /// <summary>Neither on the page of what it makes nor on that of what it takes.</summary>
        [Test]
        public void UnknownRecipe_IsNotShown()
        {
            var recipe = _content.Recipes.Single(candidate => candidate.Key == "long_sword");
            recipe.IsKnownFromStart = false;
            recipe.IsKnownToOldSaves = true;
            _stage = new WikiWindowStage(_content);
            Shown.Player.FindItem("long_sword");
            Shown.Player.FindItem("coal");

            Shown.OpenOnItem("long_sword");
            Assert.That(Labels(), Is.Empty);
            Assert.That(Shown.Lines.Select(line => line.Text.text), Is.EqualTo(new[] { NoSource }));

            Shown.OpenController().Open(new ContentId("coal"), WikiTab.Items);
            Assert.That(Labels(), Is.Empty);
        }

        [Test]
        public void SoldInTheShop_NamesIt_WithoutAPrice()
        {
            Show("iron_sword");

            Assert.That(Shown.TextsUnder("Sold at"), Is.EqualTo(new[] { (Shown.Panel.Ui.Config.NameOf(BuildingKind.Shop), "") }));
            Assert.That(Shown.LinesUnder("Sold at")[0].Target, Is.EqualTo(default(ContentId)));
        }

        [Test]
        public void DroppedBy_OpenEnemy_IsALinkWithTheChance()
        {
            _stage = new WikiWindowStage(_content);
            MeetWithDrop(Rat);
            MeetWithDrop(King);
            var view = Shown.OpenOnItem(Sword);

            Assert.That(Shown.Headers.Single(header => header.Label == "Dropped by").Right, Is.EqualTo("Chance per kill"));
            Assert.That(Shown.TextsUnder("Dropped by"), Is.EqualTo(new[] { ("Rat", "10%"), ("Rat king", "10%") }));
            var value = Shown.LinesUnder("Dropped by")[0].GetComponentInParent<WikiLineView>().Value;
            Assert.That((value.color, value.horizontalAlignment), Is.EqualTo((Shown.Panel.Ui.Config.DigitColor, HorizontalAlignmentOptions.Right)));

            Shown.Panel.Click(Shown.LinesUnder("Dropped by")[1]);
            Shown.Refresh();
            Assert.That((view.EnemyPage.gameObject.activeInHierarchy, view.EnemyPage.Name.text), Is.EqualTo((true, "Rat king")));
        }

        /// <summary>One never met, and one met whose drop never fell.</summary>
        [Test]
        public void DroppedBy_ClosedEnemy_IsQuestionMarks()
        {
            _stage = new WikiWindowStage(_content);
            Shown.Player.Meet(Rat);
            Shown.OpenOnItem(Sword);

            Assert.That(Shown.TextsUnder("Dropped by"), Is.EqualTo(new[] { (Closed, "?"), (Closed, "?") }));
            var line = Shown.LinesUnder("Dropped by")[0];
            var disabled = Shown.Panel.Ui.Config.DisabledTextColor;
            Assert.That((line.Target, line.Text.color, line.GetComponentInParent<WikiLineView>().Value.color), Is.EqualTo((default(ContentId), disabled, disabled)));
        }

        /// <summary>In its place by the chance, a closed line would say that its enemy drops the item at least as often as the next one.</summary>
        [Test]
        public void DroppedBy_ClosedLikelierEnemy_StandsAfterTheOpenOne()
        {
            _content.LootTables.Single(table => table.Key == "rat_king_loot").Entries.Single(entry => entry.Item == Sword).ChancePermille = 500;
            _stage = new WikiWindowStage(_content);
            MeetWithDrop(Rat);
            Shown.OpenOnItem(Sword);
            Assert.That(Shown.TextsUnder("Dropped by"), Is.EqualTo(new[] { ("Rat", "10%"), (Closed, "?") }));

            MeetWithDrop(King);
            Shown.Refresh();
            Assert.That(Shown.TextsUnder("Dropped by"), Is.EqualTo(new[] { ("Rat king", "50%"), ("Rat", "10%") }), "both open: the likeliest first");
        }

        /// <summary>The king lives only in the cellar, where nothing leads from the arena.</summary>
        [Test]
        public void DroppedBy_AnEnemyNotListed_IsLeftOut()
        {
            _stage = new WikiWindowStage(_content, "arena");
            MeetWithDrop(Rat);
            Shown.Player.FindItem(Sword);
            Shown.OpenOnItem(Sword);

            Assert.That(Shown.TextsUnder("Dropped by"), Is.EqualTo(new[] { ("Rat", "10%") }));
        }

        /// <summary>A source the page can't name at all goes with its header, and then none is known.</summary>
        [Test]
        public void DroppedBy_OnlyEnemiesNotListed_HasNoHeader()
        {
            ShowFrom("arena", "rat_tail");

            Assert.That(Labels(), Is.Empty);
            Assert.That(Shown.Lines.Select(line => line.Text.text), Is.EqualTo(new[] { NoSource }));
        }

        [Test]
        public void QuestNeverTaken_IsQuestionMarks()
        {
            Show("rage_potion");
            Assert.That(Shown.TextsUnder("Quests"), Is.EqualTo(new[] { (Closed, "") }));

            Shown.Player.Buffer<ActiveQuest>().Add(new ActiveQuest { QuestId = new ContentId("rat_hunt") });
            Shown.Refresh();

            Assert.That(Shown.TextsUnder("Quests"), Is.EqualTo(new[] { (Shown.Panel.Assets.QuestName(new ContentId("rat_hunt")), "") }), "taken");
            Assert.That(Shown.LinesUnder("Quests")[0].Target, Is.EqualTo(default(ContentId)));
        }

        [Test]
        public void Crystal_ComesFromDismantling()
        {
            Show("crystal");

            Assert.That(Labels(), Is.EqualTo(new[] { "Dismantling", "Used in" }));
            Assert.That(Shown.TextsUnder("Dismantling"), Is.EqualTo(new[]
            {
                ("Dismantling equipment of rank 1 or higher gives it.", ""), ("Equipment that breaks while being enhanced gives it too.", ""),
            }));
            Assert.That(Shown.LinesUnder("Dismantling").Select(line => line.Text.preferredWidth - line.Text.rectTransform.rect.width), Is.All.LessThanOrEqualTo(0f), "never cut");
        }

        /// <summary>It says so right under its head, and still says what the item is for.</summary>
        [Test]
        public void ItemWithoutASource_SaysSo()
        {
            Show("coal");

            var line = Shown.Lines[0];
            Assert.That((line.Text.text, line.Text.color), Is.EqualTo((NoSource, Shown.Panel.Ui.Config.DisabledTextColor)));
            Assert.That(line.transform.position.y, Is.GreaterThan(Shown.View.GetComponentsInChildren<WikiHeaderView>().Single().transform.position.y));
            Assert.That(Shown.TextsUnder("Used in"), Is.EqualTo(new[] { (ItemName("long_sword"), "") }));
        }

        [Test]
        public void UsedIn_IsALinkToWhatIsMade()
        {
            var view = Show("coal");

            Shown.Panel.Click(Shown.LinesUnder("Used in").Single());
            Shown.Refresh();

            Assert.That(view.ItemPage.Name.text, Is.EqualTo(ItemName("long_sword")));
        }

        /// <summary>A page after a longer one shows none of that one's parts.</summary>
        [Test]
        public void ShorterPage_AfterALongerOne_KeepsNothingOfIt()
        {
            Show("iron_sword");
            Shown.OpenController().Open(new ContentId("long_sword"), WikiTab.Items);
            Shown.OpenController().Open(new ContentId("iron_helmet"), WikiTab.Items);

            Assert.That(Labels(), Is.EqualTo(new[] { "Sold at" }));
            Assert.That((Shown.Drops.Length, Shown.Lines.Length), Is.EqualTo((0, 1)));
        }

        /// <summary>A set's piece: its card's text follows the selected character's gear, asked each frame. A mark on a text shows it isn't written again.</summary>
        [Test]
        public void SteadyFrame_OnASetsPiece_WritesAndAllocatesNothing()
        {
            const string mark = "as it was";
            _stage = new WikiWindowStage(new ClothSetContent().Create());
            Shown.Player.FindItem("cloth_armor");
            var page = Shown.OpenOnItem("cloth_armor").ItemPage;
            Assert.That(page.Card.text, Does.Contain("(0/4)"), "precondition: it counts the set");
            // Once the discoveries' write is older than the world's version.
            Shown.Panel.Sim.Tick();
            Shown.Refresh();
            Shown.Refresh();
            var window = Shown.OpenController();
            Assert.That(() => window.Refresh(1f), Is.Not.AllocatingGCMemory());

            var texts = Shown.Rows.SelectMany(row => row.GetComponentsInChildren<TMP_Text>()).Concat(Shown.View.Details.GetComponentsInChildren<TMP_Text>()).ToArray();
            foreach (var text in texts)
            {
                text.SetText(mark);
            }

            window.Refresh(1f);
            Assert.That(texts.Select(text => text.text), Is.All.EqualTo(mark));
        }

        private WikiWindowStage Shown => _stage!;

        /// <summary>With every location open, so what the shop sells and the known recipes name is open too.</summary>
        private WikiView Show(string item)
        {
            _stage = new WikiWindowStage(_content);
            Shown.Player.FindItem(item);
            return Shown.OpenOnItem(item);
        }

        /// <summary>In a game that began there, with no other location open.</summary>
        private void ShowFrom(string startLocation, string item)
        {
            _stage = new WikiWindowStage(_content, startLocation);
            Shown.Player.FindItem(item);
            Shown.OpenOnItem(item);
        }

        private void MeetWithDrop(string enemy)
        {
            Shown.Player.Meet(enemy);
            Shown.Player.FindDrop(enemy, Sword);
        }

        private string ItemName(string key) => Shown.Panel.Assets.ItemName(new ContentId(key));

        private string[] Labels() => Shown.Headers.Select(header => header.Label).ToArray();

        /// <summary>How far down the column its first part's line begins: a header's lies 3 under it.</summary>
        private float FirstPartTop()
        {
            var headers = Shown.View.GetComponentsInChildren<WikiHeaderView>().Select(header => ((RectTransform)header.transform).anchoredPosition.y + 3f);
            var lines = Shown.View.Details.GetComponentsInChildren<WikiLineView>().Select(line => ((RectTransform)line.transform).anchoredPosition.y);
            return headers.Concat(lines).Max();
        }
    }
}
