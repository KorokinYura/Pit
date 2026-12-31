using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Sim.Items;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Stash;
using Pit.UI.Windowing;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI.Stash
{
    /// <summary>The shipped stash window's layout: a virtualized grid, its first place, and an inventory beside it.</summary>
    public sealed class StashViewTests
    {
        private const string ManifestPath = "Assets/_Pit/Art/UI/ui.manifest.json";
        private const int Columns = 9;
        private const int Rows = 9;
        private const int Many = 1000;

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private InventoryStage _stage = null!;
        private float _now;

        private SimTestWorld Sim => _stage.Sim;

        private RectTransform Canvas => (RectTransform)_stage.Panel.Ui.Canvas.transform;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage.Dispose();
        }

        [Test]
        public void ThousandItems_OnlyShownRowsHaveViews()
        {
            Fill(Many);

            var stash = _stage.OpenStash();

            Assert.That(stash.Slots, Has.Count.EqualTo(Columns * Rows));
            Assert.That(stash.Scroll.content.GetComponentsInChildren<ItemSlotView>(true), Has.Length.EqualTo(Columns * Rows + 1), "and the template");
            Assert.That(stash.Slots.Count(slot => slot.gameObject.activeSelf), Is.EqualTo(Columns * Rows));
            Assert.That(stash.Scroll.content.sizeDelta.y, Is.EqualTo((Many + Columns - 1) / Columns * stash.Pitch), "the scroll covers every row");
            Assert.That(stash.Count.text, Is.EqualTo("1000/1000"));

            ScrollRows(stash, 100);
            Assert.That(stash.FirstRow, Is.EqualTo(100));
            Assert.That(Enumerable.Range(0, stash.Slots.Count).Select(stash.SlotOf), Is.EqualTo(Enumerable.Range(100 * Columns, Columns * Rows)), "by kind, all alike: in slot order");
            LayOut();
            for (int i = 0; i < stash.Slots.Count; i++)
            {
                Assert.That(Holds(Bounds(stash.Scroll.viewport), Bounds(stash.Slots[i])), Is.True, $"slot view {i} shown whole");
            }
        }

        /// <summary>Filled slots of the capacity, one or more than it alike; found of filled while searching.</summary>
        [Test]
        public void Count_FilledOfCapacity_SearchingFoundOfFilled()
        {
            Sim.SetSingleton(new SharedStash { Capacity = 3 });
            Sim.Put(_stage.Stash, 0, "iron_sword", 1);
            Sim.Put(_stage.Stash, 1, "rat_tail", 40);
            Sim.CreateItemContainers().Set(_stage.Stash, 0, default);
            var stash = _stage.OpenStash();
            Assert.That(stash.Count.text, Is.EqualTo("1/3"), "a stack is one, an empty slot none");

            for (int slot = 2; slot < 5; slot++)
            {
                Sim.Put(_stage.Stash, slot, "iron_sword", 1);
            }

            Sim.Tick();
            _stage.Refresh();
            Assert.That(stash.Count.text, Is.EqualTo("4/3"), "over the capacity");

            stash.Search.Field.text = "sword";
            _stage.Refresh();
            Assert.That(stash.Count.text, Is.EqualTo("3 of 4"));
        }

        /// <summary>
        /// Review Focus 3. Single items: in the editor TextMeshPro turns every changed text into a string (TMP_Text.SetText's
        /// UNITY_EDITOR branch), so a count drawn anew would allocate here and not in a player.
        /// </summary>
        [Test]
        public void Scroll_ThousandItems_NoAllocation()
        {
            for (int i = 0; i < Many; i++)
            {
                Sim.Put(_stage.Stash, i, i % 3 == 0 ? "iron_sword" : i % 3 == 1 ? "rat_tail" : "weapon_scroll", 1);
            }

            var stash = _stage.OpenStash();
            var window = _stage.Panel.Windows.Open(WindowId.Stash);
            for (int row = 0; row < 20; row++)
            {
                ScrollTo(stash, window, row);
            }

            int next = 20;
            Assert.That(() =>
            {
                for (int i = 0; i < 60; i++)
                {
                    ScrollTo(stash, window, next++);
                }
            }, Is.Not.AllocatingGCMemory(), "scrolled");
            Assert.That(stash.FirstRow, Is.EqualTo(next - 1));
            Assert.That(() => Frames(window, 60), Is.Not.AllocatingGCMemory(), "still");
        }

        /// <summary>The plan's Review Focus 4: at 960×540 the stash, an inventory beside it and the group panel stand side by side.</summary>
        [Test]
        public void FitsAtSmallestCanvas_BesideInventoryAndGroupPanel()
        {
            Fill(200);
            Canvas.sizeDelta = _smallestCanvas;
            var stash = _stage.OpenStash();
            var inventory = _stage.Open();
            LayOut();

            var screen = Local(Canvas);
            var window = Local(stash.Frame);
            var beside = Local(inventory.Frame);
            Assert.That(Holds(screen, window), Is.True, "the stash on the screen");
            Assert.That(Holds(screen, beside), Is.True, "the inventory on the screen");
            Assert.That(window.Overlaps(beside), Is.False);
            Assert.That(window.xMin, Is.GreaterThanOrEqualTo(Local(_stage.Panel.View).xMax), "right of the group panel");
            Assert.That(Mathf.Min(window.yMin, beside.yMin), Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), "above the bottom bar");
            Assert.That(Local(stash.Count).Overlaps(Local(stash.Message)), Is.False, "the count and the line side by side");
            stash.Message.SetText("Select a character in the village");
            stash.Message.ForceMeshUpdate();
            Assert.That(stash.Message.preferredWidth, Is.LessThanOrEqualTo(Local(stash.Message).width), "the longest line fits");
            // A save may hold more stacks than the capacity.
            stash.Count.SetText("10000 of 10000");
            stash.Count.ForceMeshUpdate();
            Assert.That(stash.Count.preferredWidth, Is.LessThanOrEqualTo(Local(stash.Count).width), "the longest count fits");
            var area = Local((RectTransform)stash.Search.Field.textViewport);
            Assert.That(Holds(area, Local(stash.Search.Field.textComponent)), Is.True, "the typed text in its area");
            Assert.That(Holds(area, Local(stash.Search.Hint)), Is.True, "the hint in its area");
            stash.Search.Hint.ForceMeshUpdate();
            Assert.That(stash.Search.Hint.textInfo.characterInfo[0].isVisible && !stash.Search.Hint.isTextTruncated, Is.True, "the hint shows whole");
            var parts = stash.SortButtons.Cast<Component>().Concat(new Component[] { stash.Search, stash.Scroll, stash.Scroll.verticalScrollbar, stash.Count, stash.Message, stash.Frame.Title, stash.Frame.CloseButton });
            foreach (var part in parts)
            {
                Assert.That(Holds(window, Local(part)), Is.True, part.name);
            }

            foreach (var slot in stash.Slots)
            {
                Assert.That(Holds(Local(stash.Scroll.viewport), Local(slot)), Is.True, slot.name);
                Assert.That(slot.Rect.rect.size, Is.EqualTo(new Vector2(36f, 36f)));
            }

            Assert.That(Local(stash.Scroll.viewport).Overlaps(Local(stash.Scroll.verticalScrollbar)), Is.False);
            Assert.That(Local(stash.Search).Overlaps(Local(stash.SortButtons.Last())), Is.False);
            foreach (var label in stash.SortLabels)
            {
                Assert.That(label.preferredWidth, Is.LessThanOrEqualTo(((RectTransform)label.transform.parent).rect.width - 4f), label.text);
            }
        }

        /// <summary>With 1000 items the thumb is still as tall as its sliced border (ui review M1).</summary>
        [Test]
        public void ThousandItems_ThumbNoSmallerThanItsBorder()
        {
            Fill(Many);
            var stash = _stage.OpenStash();
            LayOut();
            _stage.Refresh();
            LayOut();

            var thumb = (RectTransform)stash.Scroll.verticalScrollbar.handleRect;
            var image = thumb.GetComponent<Image>();
            float border = (image.sprite.border.y + image.sprite.border.w) / image.pixelsPerUnit;
            Assert.That(thumb.rect.height, Is.GreaterThanOrEqualTo(border));
            Assert.That(Holds(Local(stash.Scroll.verticalScrollbar), Local(thumb)), Is.True, "inside its bar at the top");
            stash.Scroll.verticalNormalizedPosition = 0f;
            LayOut();
            Assert.That(Holds(Local(stash.Scroll.verticalScrollbar), Local(thumb)), Is.True, "and at the bottom");
        }

        /// <summary>A reopened stash window takes no drop of the last opening's controller (ui review M7).</summary>
        [Test]
        public void Forget_LetsGoOfGridDrop()
        {
            var stash = _stage.OpenStash();
            Assert.That(stash.GridArea.Dropped, Is.Not.Null, "precondition");

            stash.Forget();

            Assert.That(stash.GridArea.Dropped, Is.Null);
        }

        /// <summary>A character window cascades from the newest character window, never from the stash's enhancement window (architecture review M3).</summary>
        [Test]
        public void CharacterWindowCascade_SkipsStashsEnhancementWindow()
        {
            var other = Sim.Hire("Mira", "warrior");
            Sim.Put(_stage.Stash, 0, "weapon_scroll", 1);
            Canvas.sizeDelta = new Vector2(1600f, 900f);
            var stash = _stage.OpenStash();
            var inventory = _stage.Open();
            inventory.Frame.Rect.anchoredPosition += new Vector2(40f, -60f);
            _stage.RightClick(_stage.StashSlot(stash, 0));
            _stage.Refresh();
            Assert.That(_stage.Panel.Windows.IsOpen(WindowId.Enhancement, Sim.Stash), Is.True, "precondition");

            var second = _stage.Open(other);
            LayOut();

            float step = _stage.Panel.Ui.Config.WindowCascade;
            var first = Local(inventory.Frame);
            var cascaded = Local(second.Frame);
            Assert.That(cascaded.xMin, Is.EqualTo(first.xMin + step));
            Assert.That(cascaded.yMax, Is.EqualTo(first.yMax - step));
        }

        [Test]
        public void FirstOpening_AtManifestFirstPlace()
        {
            var place = JObject.Parse(File.ReadAllText(ManifestPath))["stash"]!["firstPlace"]!;
            Canvas.sizeDelta = _smallestCanvas;

            var stash = _stage.OpenStash();
            LayOut();

            var screen = Local(Canvas);
            var window = Local(stash.Frame);
            Assert.That(window.xMin - screen.xMin, Is.EqualTo((float)place["x"]!));
            Assert.That(screen.yMax - window.yMax, Is.EqualTo((float)place["y"]!));
            Assert.That(window.size, Is.EqualTo(new Vector2(376f, 411f)));
        }

        [Test]
        public void InventoryOpenedWhileStashOpen_OpensBesideStash()
        {
            var other = Sim.Hire("Mira", "warrior");
            Canvas.sizeDelta = _smallestCanvas;
            var stash = _stage.OpenStash();

            var inventory = _stage.Open();
            LayOut();
            var window = Local(stash.Frame);
            var beside = Local(inventory.Frame);
            Assert.That(beside.xMin, Is.EqualTo(window.xMax), "right of it");
            Assert.That(beside.yMax, Is.EqualTo(window.yMax), "tops in line");

            // Another character's window is the second: it steps from the first, as before.
            var second = _stage.Open(other);
            LayOut();
            Assert.That(Local(second.Frame).xMin, Is.Not.EqualTo(window.xMax));
        }

        /// <summary>
        /// At 1920×1080 the stash and the hero's windows, opened in this order, stand clear of the tallest quest plate and wholly above the
        /// bar. One too tall to stand under the plate stands left of it, over a part of the stash.
        /// </summary>
        [TestCase(WindowId.Stash, WindowId.Inventory)]
        [TestCase(WindowId.Inventory, WindowId.Stash)]
        [TestCase(WindowId.Stash, WindowId.Skills)]
        [TestCase(WindowId.Stash, WindowId.Stats)]
        [TestCase(WindowId.Stash, WindowId.Inventory, WindowId.Skills)]
        [TestCase(WindowId.Stash, WindowId.Inventory, WindowId.Stats)]
        public void InTraining_StashAndCharacterWindows_ClearOfTheQuestPlate(params WindowId[] order)
        {
            Canvas.sizeDelta = _smallestCanvas;
            _stage.Panel.Ui.Training.HasPlate = true;
            var windows = order.Select(OpenWindow).ToArray();
            var plate = PlaceOfTallestPlate();

            var screen = Local(Canvas);
            foreach (var window in windows)
            {
                var place = Local(window);
                Assert.That(place.Overlaps(plate), Is.False, window.name);
                Assert.That(Holds(screen, place), Is.True, window.name);
                Assert.That(place.yMin, Is.GreaterThanOrEqualTo(screen.yMin + _stage.Panel.BarHeight), window.name);
            }

            // A bag opened first stands in the middle of the screen, under the stash that opens after it.
            if (order[0] == WindowId.Stash && order[1] == WindowId.Inventory)
            {
                Assert.That(Local(windows[1]).Overlaps(Local(windows[0])), Is.False, "the bag beside the stash");
            }
        }

        /// <summary>
        /// On a canvas that ends between two units the bag, put on whole ones, may end up to half a unit above its place under
        /// the plate: it still stands there, beside the stash.
        /// </summary>
        [TestCase(1129f / 2f)]
        [TestCase(1622f / 3f)]
        public void InTraining_BagOnAFractionalCanvas_StaysBesideTheStash(float height)
        {
            Canvas.sizeDelta = new Vector2(_smallestCanvas.x, height);
            _stage.Panel.Ui.Training.HasPlate = true;

            var stash = OpenWindow(WindowId.Stash);
            var bag = Local(OpenWindow(WindowId.Inventory));

            float underPlate = Local(Canvas).yMax - _stage.Panel.Ui.Config.TrainingWindowFirstPlace.y;
            Assert.That(bag.yMax, Is.GreaterThan(underPlate), "precondition: moved up onto whole units");
            Assert.That(bag.yMax, Is.LessThanOrEqualTo(underPlate + 0.51f), "under the plate up to that");
            Assert.That(bag.xMin, Is.EqualTo(Local(stash).xMax).Within(0.01f));
        }

        /// <summary>Between the bar and the plate the cascade has no room for a skills window: each stands a step left of the one before.</summary>
        [Test]
        public void InTraining_SkillsOfSeveralCharacters_NoneHidesAnother()
        {
            Canvas.sizeDelta = _smallestCanvas;
            _stage.Panel.Ui.Training.HasPlate = true;
            OpenWindow(WindowId.Stash);

            var places = new[] { _stage.Hero, Sim.Hire("Second", "warrior"), Sim.Hire("Third", "warrior") }
                .Select(character => Local(_stage.Panel.Open<WindowView>(WindowId.Skills, character))).ToArray();

            float step = _stage.Panel.Ui.Config.WindowCascade;
            Assert.That(places.Select(place => place.xMin), Is.EqualTo(new[] { places[0].xMin, places[0].xMin - step, places[0].xMin - (2f * step) }));
            var plate = PlaceOfTallestPlate();
            Assert.That(places.Any(place => place.Overlaps(plate)), Is.False, "clear of the plate");
        }

        /// <summary>The plate moves no window after the training, nor one the player has put over it.</summary>
        [Test]
        public void Skills_AfterTheTraining_OrPutThere_StandWhereThePlateWas()
        {
            Canvas.sizeDelta = _smallestCanvas;
            var stash = OpenWindow(WindowId.Stash);
            var skills = OpenWindow(WindowId.Skills);
            var plate = PlaceOfTallestPlate();
            Assert.That(Local(skills).xMin, Is.EqualTo(Local(stash).xMax), "beside the stash");
            Assert.That(Local(skills).Overlaps(plate), Is.True, "precondition: the plate would stand there");

            _stage.Panel.Ui.DragTitle(skills, new Vector2(8f, 0f));
            var put = Local(skills);
            _stage.Panel.Windows.Close(WindowId.Skills, _stage.Hero);
            _stage.Panel.Ui.Training.HasPlate = true;

            Assert.That(Local(OpenWindow(WindowId.Skills)), Is.EqualTo(put));
        }

        private WindowView OpenWindow(WindowId id)
        {
            return _stage.Panel.Open<WindowView>(id, id == WindowId.Stash ? default : _stage.Hero);
        }

        private Rect PlaceOfTallestPlate()
        {
            _stage.Panel.Plate.Show("The tallest", 2, 4);
            LayOut();
            var plate = Local(_stage.Panel.Plate);
            Assert.That(plate.height, Is.GreaterThan(100f), "precondition: it is there");
            return plate;
        }

        private void Fill(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Sim.Put(_stage.Stash, i, "iron_sword", 1);
            }
        }

        private void ScrollRows(StashView stash, int rows)
        {
            var content = stash.Scroll.content;
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, rows * stash.Pitch);
            _stage.Refresh();
        }

        private void ScrollTo(StashView stash, IWindow window, int row)
        {
            var content = stash.Scroll.content;
            content.anchoredPosition = new Vector2(0f, row * stash.Pitch);
            Frames(window, 1);
        }

        private void Frames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _now += 0.05f;
                window.Refresh(_now);
                _stage.Parts.Drag.Sync();
                _stage.Parts.Card.Sync();
            }
        }

        private void LayOut()
        {
            UnityEngine.Canvas.ForceUpdateCanvases();
            foreach (var scroll in _stage.Panel.Ui.Canvas.GetComponentsInChildren<ScrollRect>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
            }

            UnityEngine.Canvas.ForceUpdateCanvases();
        }

        private bool Holds(Rect box, Rect part)
        {
            const float Slack = 0.01f;
            return part.xMin >= box.xMin - Slack && part.xMax <= box.xMax + Slack && part.yMin >= box.yMin - Slack && part.yMax <= box.yMax + Slack;
        }

        private Rect Bounds(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }

        /// <summary>A part's rect in the canvas's units.</summary>
        private Rect Local(Component component)
        {
            var corners = new Vector3[4];
            ((RectTransform)component.transform).GetWorldCorners(corners);
            Vector2 min = Canvas.InverseTransformPoint(corners[0]);
            Vector2 max = Canvas.InverseTransformPoint(corners[2]);
            return Rect.MinMaxRect(Mathf.Round(min.x * 100f) / 100f, Mathf.Round(min.y * 100f) / 100f, Mathf.Round(max.x * 100f) / 100f, Mathf.Round(max.y * 100f) / 100f);
        }
    }
}
