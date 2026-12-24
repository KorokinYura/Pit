using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Crafting;
using Pit.Sim.Economy;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Pit.Tests.UI.Forge
{
    /// <summary>The shipped forge window's Craft tab: it fits the smallest canvas with the widest texts, and its list scrolls by whole rows.</summary>
    public sealed class ForgeViewTests
    {
        private const int LongList = 30;
        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private readonly List<Object> _copies = new List<Object>();
        private InventoryStage _stage = null!;

        private RectTransform Canvas => (RectTransform)_stage.Panel.Ui.Canvas.transform;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
            _stage.Tick();
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        /// <summary>Review Focus 4: a row given another recipe under a still pointer says that one's name, and nothing once emptied.</summary>
        [Test]
        public void Row_AnotherRecipeUnderStillPointer_TooltipFollows()
        {
            string longName = new string('W', 60);
            var row = _stage.OpenForge().Rows[0];
            row.Show(new ContentId("one"), null, longName + "1", false, false);
            _stage.Panel.Hover(row.NameTip);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(longName + "1"), "precondition: cut, whole in its tooltip");

            row.Show(new ContentId("two"), null, longName + "2", false, false);
            Assert.That(_stage.Panel.Tooltip.Name.text, Is.EqualTo(longName + "2"));

            row.Forget();
            Assert.That(_stage.Panel.Tooltip.gameObject.activeSelf, Is.False, "an emptied row says nothing");
        }

        /// <summary>
        /// Review Focus 4: Craft at 960x540, between the bars and right of the group panel, every part inside the window and
        /// the widest texts the content and the manifest have: an ingredient line at the cap, "Can make", "Made: …", the
        /// refusals and the empty texts.
        /// </summary>
        [Test]
        public void FitsAtSmallestCanvas_Craft_WidestContentTexts()
        {
            var stash = _stage.Stash;
            _stage.Sim.Put(stash, 0, "long_sword_blade", 1);
            _stage.Sim.Put(stash, 1, "iron_ore", 3);
            Canvas.sizeDelta = _smallestCanvas;
            var view = _stage.OpenForge();
            _stage.Click(view.Rows.First(row => row.Recipe == new ContentId("long_sword")).Button);
            _stage.Refresh();
            LayOut();

            var screen = Bounds(Canvas);
            var frame = Bounds(view.Frame);
            Assert.That(Holds(screen, frame), Is.True, "on the screen");
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), "above the bottom bar");
            Assert.That(frame.yMax, Is.LessThanOrEqualTo(Bounds(_stage.Panel.TopBar).yMin), "under the top bar");
            Assert.That(frame.xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.Panel.View).xMax), "right of the group panel");
            var parts = new Component[]
            {
                view.Frame.Title, view.Frame.CloseButton, view.Search, view.ListScroll, view.ListScroll.verticalScrollbar, view.Result, view.ResultName,
                view.CanMake, view.Count, view.Down, view.Up, view.Max, view.Reset, view.Message, view.Make,
            };
            foreach (var part in parts.Concat(view.Tabs).Concat(view.Filters).Concat(view.Boxes))
            {
                Assert.That(Holds(frame, Bounds(part)), Is.True, part.name);
            }

            foreach (var row in view.Rows.Where(row => row.gameObject.activeSelf))
            {
                Assert.That(Holds(Bounds(view.ListScroll.viewport), Bounds(row)), Is.True, row.Name.text);
            }

            foreach (var box in view.Boxes)
            {
                Assert.That(Holds(Bounds(box), Bounds(box.Slot)), Is.True, $"{box.name}: its slot");
                Assert.That(Holds(Bounds(box), Bounds(box.Name)), Is.True, $"{box.name}: its name");
                Assert.That(Holds(Bounds(box), Bounds(box.Amounts)), Is.True, $"{box.name}: its amounts");
            }

            // The widest texts: an ingredient's need at the cap with the stash's widest count, never cut.
            var assets = _stage.Panel.Assets;
            int cap = _stage.Panel.Ui.Config.CraftCountMax;
            using var blob = new Pit.Sim.Content.ContentBlobBuilder().Build(new TestContent().Create());
            long most = 0;
            for (int r = 0; r < blob.Value.Recipes.Length; r++)
            {
                for (int n = 0; n < blob.Value.Recipes[r].Ingredients.Length; n++)
                {
                    most = System.Math.Max(most, (long)blob.Value.Recipes[r].Ingredients[n].Count * cap);
                }
            }

            var number = default(NumberText);
            string need = number.AppendAmount(new System.Text.StringBuilder(), most).ToString();
            string widestHave = number.AppendAmount(new System.Text.StringBuilder(), 99_999_999).ToString();
            AssertFits(view.Boxes[0].Amounts, $"x{need} ({widestHave})");
            AssertFits(view.Boxes[0].Amounts, "x99,900 (99,999,999)");
            AssertFits(view.CanMake, $"Can make: {widestHave}");
            string longest = assets.ItemIds.Select(assets.ItemName).OrderByDescending(name => name.Length).First();
            AssertFits(view.Message, $"Made: {cap} x {longest}.");
            AssertFits(view.Message, "Made: 999 x Stable weapon enhancement scroll.");
            foreach (string refusal in new[] { CraftRefusals.Unknown, CraftRefusals.InvalidCount, CraftRefusals.NotEnough, CraftRefusals.StashFull })
            {
                AssertFits(view.Message, refusal);
            }

            foreach (string empty in new[] { ListTexts.NothingFound, ListTexts.NoneInCategory })
            {
                AssertFits(view.Empty, empty);
            }

            string longestResult = assets.RecipeIds.Select(assets.ItemName).OrderByDescending(name => name.Length).First();
            AssertFits(view.ResultName, $"{longestResult}  x99");
            AssertFits(view.Count.Field.textComponent, new string('9', cap.ToString().Length));
            foreach (var label in view.TabLabels)
            {
                AssertFits(label, label.text);
            }

            foreach (var button in new[] { view.Max, view.Reset, view.Make })
            {
                AssertFits(button.Label, button.Label.text);
            }
        }

        /// <summary>
        /// Review Focus 4: Dismantle at 960x540, every part inside the window and the widest texts: a full list's count at
        /// the capacity's widest, the crystals' widest amount, the widest reason the window says and the empty texts.
        /// </summary>
        [Test]
        public void FitsAtSmallestCanvas_Dismantle_WidestTexts()
        {
            _stage.Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            _stage.Sim.Put(_stage.Stash, 1, "great_axe", 1);
            Canvas.sizeDelta = _smallestCanvas;
            var view = _stage.OpenForge();
            _stage.Click(view.Tabs[(int)ForgeTab.Dismantle]);
            _stage.Refresh();
            _stage.RightClick(view.DismantleGrid.Views.First(slot => slot.gameObject.activeSelf));
            _stage.Refresh();
            LayOut();

            var screen = Bounds(Canvas);
            var frame = Bounds(view.Frame);
            Assert.That(Holds(screen, frame), Is.True, "on the screen");
            Assert.That(frame.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), "above the bottom bar");
            Assert.That(frame.yMax, Is.LessThanOrEqualTo(Bounds(_stage.Panel.TopBar).yMin), "under the top bar");
            Assert.That(frame.xMin, Is.GreaterThanOrEqualTo(Bounds(_stage.Panel.View).xMax), "right of the group panel");
            var parts = new Component[]
            {
                view.DismantleSearch, view.DismantleScroll, view.DismantleScroll.verticalScrollbar, view.DismantleListScroll,
                view.DismantleListScroll.verticalScrollbar, view.DismantleCount, view.CrystalsLabel, view.CrystalsAmount, view.CrystalsIcon,
                view.DismantleMessage, view.Dismantle, view.DismantleReset,
            };
            foreach (var part in parts.Concat(view.Tabs))
            {
                Assert.That(Holds(frame, Bounds(part)), Is.True, part.name);
            }

            foreach (var slot in view.DismantleGrid.Views.Concat(view.DismantleList.Views).Where(slot => slot.gameObject.activeSelf))
            {
                var viewport = view.DismantleGrid.Views.Contains(slot) ? view.DismantleScroll.viewport : view.DismantleListScroll.viewport;
                Assert.That(Holds(Bounds(viewport), Bounds(slot)), Is.True, $"{slot.name} shown whole");
            }

            int capacity = _stage.Panel.Ui.Config.DismantleListCapacity;
            int widest = (int)System.Math.Pow(10, capacity.ToString().Length) - 1;
            AssertFits(view.DismantleCount, $"{capacity}/{capacity}");
            AssertFits(view.DismantleCount, $"{widest}/{widest}");
            AssertFits(view.CrystalsAmount, "99,999,999");
            AssertFits(view.CrystalsLabel, "Crystals");
            foreach (string reason in new[] { ItemRefusals.SlotChanged, ItemRefusals.Locked, ItemRefusals.NotDismantlable, ItemRefusals.StashFull, ShopRefusals.SlotTwice, ListTexts.Dropped, ListTexts.Full, ListTexts.Empty })
            {
                AssertFits(view.DismantleMessage, reason);
            }

            foreach (string empty in new[] { "Nothing to dismantle.", ListTexts.NothingFound, ListTexts.Listed })
            {
                AssertFits(view.DismantleEmpty, empty);
            }

            foreach (var button in new[] { view.Dismantle, view.DismantleReset })
            {
                AssertFits(button.Label, button.Label.text);
            }

            // The question: its widest, the list at the capacity's widest with an enhanced item, fits the dialog's lines.
            var confirm = _stage.Parts.Confirm;
            _stage.Click(view.Dismantle);
            Assert.That(confirm.IsOpen, Is.True, "precondition: asked");
            confirm.Question.SetText($"Dismantle {widest} items into 99,999,999 crystals?\nEnhanced items lose their levels.");
            confirm.Question.ForceMeshUpdate();
            Assert.That(confirm.Question.preferredHeight, Is.LessThanOrEqualTo(confirm.Question.rectTransform.rect.height + 0.01f), "the question's three lines");
            Assert.That(confirm.Question.textInfo.lineCount, Is.LessThanOrEqualTo(3));
        }

        [Test]
        public void LongRecipeList_ScrollsByWholeRows_OnlyShownRowsHaveViews()
        {
            var (catalog, content) = new ManyRecipes().Create(LongList, _copies);
            _stage.Dispose();
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, catalog: catalog, content: content);
            _stage.Tick();
            var view = _stage.OpenForge();
            int rows = _stage.Panel.Ui.Config.RecipeRows;
            var ids = _stage.Panel.Assets.RecipeIds;
            int count = ids.Count;
            Assert.That(count, Is.EqualTo(LongList + 2), "precondition: a long list");

            Assert.That(view.Rows, Has.Count.EqualTo(rows), "only the shown rows have views");
            Assert.That(view.ListScroll.content.GetComponentsInChildren<RecipeRowView>(true), Has.Length.EqualTo(rows + 1), "and the template");
            Assert.That(view.Rows.Count(row => row.gameObject.activeSelf), Is.EqualTo(rows));
            Assert.That(view.ListScroll.Step, Is.EqualTo(view.Pitch));
            Assert.That(view.ListScroll.content.sizeDelta.y, Is.EqualTo(count * view.Pitch), "the scroll covers every row");

            view.ListScroll.content.anchoredPosition = new Vector2(0f, 5 * view.Pitch);
            _stage.Refresh();
            Assert.That(view.Rows.Select(row => row.Recipe), Is.EqualTo(ids.Skip(5).Take(rows)), "by whole rows");
            LayOut();
            foreach (var row in view.Rows)
            {
                Assert.That(Holds(Bounds(view.ListScroll.viewport), Bounds(row)), Is.True, $"{row.Name.text} shown whole");
            }

            view.ListScroll.content.anchoredPosition = new Vector2(0f, count * view.Pitch);
            _stage.Refresh();
            Assert.That(view.ListScroll.content.anchoredPosition.y, Is.EqualTo((count - rows) * view.Pitch), "no empty row under the last");
            Assert.That(view.Rows.Last().Recipe, Is.EqualTo(ids[count - 1]));
        }

        private void AssertFits(TMP_Text text, string value)
        {
            string shown = text.text;
            text.SetText(value);
            text.ForceMeshUpdate();
            Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.rect.width), value);
            text.SetText(shown);
            text.ForceMeshUpdate();
        }

        private void LayOut()
        {
            new UiLayout(_stage.Panel.Ui.Canvas).LayOut();
        }

        private Rect Bounds(Component part)
        {
            return new UiLayout(_stage.Panel.Ui.Canvas).BoundsOf(part);
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }
    }
}
