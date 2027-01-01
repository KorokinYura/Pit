using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Forge;
using Pit.UI.Tavern;
using Pit.UI.Windowing;
using TMPro;
using Unity.Entities;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Pit.Tests.UI
{
    public sealed class ConfirmDialogTests
    {
        private GroupsWindowStage _stage = null!;
        private Entity _group;

        private GroupPanelStage Panel => _stage.Panel;

        private ConfirmDialog Confirm => Panel.Parts.Confirm;

        [SetUp]
        public void SetUp()
        {
            _stage = new GroupsWindowStage();
            _group = Panel.CreateGroup(1);
            _stage.OpenSettings(_group);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void Confirm_YesRuns_NoEscOutsideCancel_BlocksOtherClicks()
        {
            int runs = 0;
            void Ask() => Confirm.Ask(_stage.View, "Title", "Question?", () => runs++);

            Ask();
            Assert.That(Confirm.IsOpen && Confirm.gameObject.activeSelf, Is.True);
            Assert.That((Confirm.Title.text, Confirm.Question.text), Is.EqualTo(("Title", "Question?")));
            Assert.That((Confirm.YesButton.Label.text, Confirm.NoButton.Label.text), Is.EqualTo(("Yes", "No")));
            Confirm.YesButton.onClick.Invoke();
            Assert.That(runs, Is.EqualTo(1));
            Assert.That(Confirm.IsOpen || Confirm.gameObject.activeSelf, Is.False);
            Confirm.YesButton.onClick.Invoke();
            Assert.That(runs, Is.EqualTo(1), "answered already");

            Ask();
            Confirm.NoButton.onClick.Invoke();
            Assert.That(Confirm.IsOpen, Is.False);
            Ask();
            Assert.That(Confirm.TryCancel(), Is.True, "Esc");
            Assert.That(Confirm.TryCancel(), Is.False);
            Ask();
            Panel.Click(Confirm.Shade);
            Assert.That(Confirm.IsOpen, Is.False, "outside");
            Assert.That(runs, Is.EqualTo(1));
        }

        [Test]
        public void Modal_BlocksPointerAndKeys_OutsideClickConsumed()
        {
            using var input = new EditModeInput();
            Panel.Controls.Start();
            Panel.Windows.TryCloseFocused();
            Confirm.Ask(Panel.View, "Title", "Question?", () => Assert.Fail("not asked"));

            // Under the pointer everywhere: over the windows, the bar and the panel, and a click on it goes no further.
            var canvas = (RectTransform)Panel.Ui.Canvas.transform;
            var shade = Confirm.Shade.rectTransform;
            Assert.That(shade.rect.size, Is.EqualTo(canvas.rect.size));
            Assert.That(Confirm.Shade.raycastTarget, Is.True);
            Assert.That(Confirm.transform.GetSiblingIndex(), Is.EqualTo(Confirm.transform.parent.childCount - 1));
            Assert.That(Confirm.Shade.color, Is.EqualTo(Panel.Ui.Config.ModalShadeColor));
            Assert.That(ExecuteEvents.GetEventHandler<IPointerClickHandler>(Confirm.Box.gameObject), Is.Null, "a click on the box is no answer");
            Assert.That(Confirm.Box.GetComponent<Graphic>().raycastTarget, Is.True);

            input.Press(Key.G);
            Panel.Refresh();
            Assert.That(Panel.Windows.IsOpen(WindowId.Groups), Is.False);
            var actions = Panel.Controls.Actions!.World;
            foreach (var (key, action) in new[] { (Key.Space, actions.ToggleAuto), (Key.F, actions.Follow), (Key.Digit1, Panel.Controls.Actions.Ui.Slot1) })
            {
                input.Release();
                input.Press(key);
                Assert.That(Panel.Controls.IsPressed(action), Is.False, key.ToString());
            }

            input.Release();
            Panel.Click(Confirm.Shade);
            input.Press(Key.G);
            Panel.Refresh();
            Assert.That(Panel.Windows.IsOpen(WindowId.Groups), Is.True, "the keys are back");
        }

        [Test]
        public void ModalClosesWhenItsWindowCloses()
        {
            _stage.Click(_stage.View.Settings.DisbandButton);
            Assert.That(Confirm.IsOpen, Is.True);
            _stage.Click(_stage.View.Settings.BackButton);
            Panel.Refresh();
            Assert.That(Confirm.IsOpen, Is.False, "its page was left");

            _stage.OpenSettings(_group);
            _stage.Click(_stage.View.Settings.DisbandButton);
            Panel.Windows.TryCloseFocused();
            Panel.Refresh();

            Assert.That(Confirm.IsOpen, Is.False);
            Assert.That(Panel.Controls.IsModal, Is.False);
            Assert.That(Panel.Orders.Sent, Is.Empty);
        }

        [Test]
        public void Esc_Order_Drag_Confirm_Field_Card_Window()
        {
            using var input = new EditModeInput();
            using var bar = new BottomBarStage();
            var loop = _stage.CreateLoop(bar);
            var parts = Panel.Parts;
            Panel.Controls.Start();
            var field = _stage.View.Settings.Name.Field;
            input.Focus(field);
            parts.Card.Open(new TestCardSlot(_stage.View) { Item = new ShownItem(new ContentId("iron_sword")) });
            Confirm.Ask(_stage.View, "Title", "Question?", () => Assert.Fail("not asked"));
            parts.Drag.Start(new TestDragSource(), _stage.View.gameObject, default, "name");
            int left = 0;
            (bool, bool, bool, bool, bool) State() => (parts.Drag.IsOn, Confirm.IsOpen, parts.Card.IsOpen, field.isFocused, Panel.Windows.IsOpen(WindowId.Groups));

            Assert.That(State(), Is.EqualTo((true, true, true, true, true)), "precondition");
            foreach (var expected in new[] { (false, true, true, true, true), (false, false, true, true, true), (false, false, true, false, true), (false, false, false, false, true), (false, false, false, false, false) })
            {
                input.Press(Key.Escape);
                loop.LateTick();
                input.Release();
                Assert.That(State(), Is.EqualTo(expected), $"after {++left}");
                Panel.Controls.Tick();
            }
        }

        [Test]
        public void Dialog_AsTheManifestSays()
        {
            var place = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["confirm"]!;
            Confirm.Ask(_stage.View, "Disband", $"Disband {new string('n', Panel.Ui.Config.NameMaxLength)}?", () => { });

            Assert.That(Confirm.Box.rect.size, Is.EqualTo(new Vector2((float)place["w"]!, (float)place["h"]!)));
            Assert.That(Confirm.Box.GetComponent<Image>().sprite.name, Is.EqualTo((string)place["sprite"]!));
            foreach (var button in new[] { Confirm.YesButton, Confirm.NoButton })
            {
                Assert.That(((RectTransform)button.transform).rect.size, Is.EqualTo(new Vector2((float)place["buttons"]!["w"]!, (float)place["buttons"]!["h"]!)));
            }

            foreach (var text in new TMP_Text[] { Confirm.Title, Confirm.Question })
            {
                text.ForceMeshUpdate();
                Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(text.rectTransform.rect.height), text.name);
                Assert.That(text.isTextOverflowing, Is.False, text.name);
            }

            var question = place["question"]!;
            Assert.That(Confirm.Question.rectTransform.rect.height, Is.EqualTo((float)question["lines"]! * (float)question["lineH"]! + 4f), "the manifest's lines, 2 px over and under");
            Confirm.Question.SetText(string.Join("\n", Enumerable.Repeat("Dismantle 12 items for 340 crystals?", (int)question["lines"]!)));
            Confirm.Question.ForceMeshUpdate();
            Assert.That(Confirm.Question.textInfo.lineCount, Is.EqualTo((int)question["lines"]!), "precondition: a question of the manifest's lines");
            Assert.That(Confirm.Question.isTextOverflowing, Is.False, "three lines fit");
            Assert.That(Confirm.Question.preferredHeight, Is.LessThanOrEqualTo(Confirm.Question.rectTransform.rect.height));
            Assert.That(Confirm.Question.textInfo.lineInfo[1].baseline - Confirm.Question.textInfo.lineInfo[2].baseline, Is.EqualTo((float)question["lineH"]!).Within(0.5f), "the manifest's line height");
            var box = Confirm.Box.rect;
            foreach (var button in new[] { Confirm.YesButton, Confirm.NoButton })
            {
                var rect = (RectTransform)button.transform;
                Assert.That(rect.anchoredPosition.y, Is.LessThanOrEqualTo(Confirm.Question.rectTransform.anchoredPosition.y - Confirm.Question.rectTransform.rect.height), "under the question");
                Assert.That(rect.anchoredPosition.y - rect.rect.height, Is.EqualTo(-box.height + 7f), "at the content's bottom");
            }

            AssertCentered();
            ((RectTransform)Panel.Ui.Canvas.transform).sizeDelta = new Vector2(683f, 384f);
            Confirm.Sync();
            AssertCentered();
        }

        /// <summary>
        /// Milestone review (M5): the game's widest questions fit the dialog's lines: Dismantle in its own words for a full list
        /// of the content's dearest dismantlable item with an enhanced one among them, and Abandon of the longest shipped quest.
        /// </summary>
        [Test]
        public void WidestShippedQuestions_Fit()
        {
            var catalog = new ShippedContent().LoadCatalog();
            var items = catalog.Assets.OfType<ItemAsset>().ToList();
            int crystalValue = items.Single(item => item.name == "crystal").Price;
            int capacity = Panel.Ui.Config.DismantleListCapacity;
            long crystals = (long)capacity * items.Where(item => item.MaxEnhancementLevel > 0).Max(item => item.Price / crystalValue);
            string dismantle = new DismantleQuestion().Of(capacity, crystals, true);
            string longest = catalog.Assets.OfType<QuestAsset>().Select(quest => quest.DisplayName).OrderByDescending(name => name.Length).First();
            var lines = (int)JObject.Parse(File.ReadAllText("Assets/_Pit/Art/UI/ui.manifest.json"))["confirm"]!["question"]!["lines"]!;
            Assert.That(dismantle, Does.EndWith("\nEnhanced items lose their levels."), "precondition: the enhanced line");

            // As long a name as a hire takes, in wide letters, and the longest class.
            string name = string.Concat(Enumerable.Repeat("Wm", Panel.Ui.Config.NameMaxLength)).Substring(0, Panel.Ui.Config.NameMaxLength);
            string longestClass = catalog.Assets.OfType<ClassAsset>().Select(asset => asset.DisplayName).OrderByDescending(shown => shown.Length).First();
            string dismiss = new DismissQuestion().Of(name, 99, longestClass);

            foreach (var question in new[] { dismantle, $"Abandon {longest}? Its progress is lost.", dismiss })
            {
                Confirm.Ask(_stage.View, "Title", question, () => { });
                Confirm.Question.ForceMeshUpdate();
                Assert.That(Confirm.Question.textInfo.lineCount, Is.LessThanOrEqualTo(lines), question);
                Assert.That(Confirm.Question.isTextOverflowing, Is.False, question);
                Assert.That(Confirm.Question.preferredHeight, Is.LessThanOrEqualTo(Confirm.Question.rectTransform.rect.height), question);
                Confirm.NoButton.onClick.Invoke();
            }
        }

        private void AssertCentered()
        {
            var middle = Confirm.Box.TransformPoint(Confirm.Box.rect.center) - Panel.Ui.Canvas.transform.position;
            Assert.That(middle.magnitude, Is.LessThanOrEqualTo(1f), "in the middle of the screen");
        }
    }
}
