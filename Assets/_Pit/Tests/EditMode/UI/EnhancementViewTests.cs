using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Items;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Pit.UI.Enhancing;
using Pit.UI.Inventory;
using Pit.UI.Windowing;
using TMPro;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Object = UnityEngine.Object;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The shipped enhancement window.</summary>
    public sealed class EnhancementViewTests
    {
        private const string LongName = "A hero with a name far too long for any title it is in";
        private const int ScrollCount = 8;

        private readonly Vector2 _smallestCanvas = new Vector2(960f, 540f);
        private InventoryStage _stage = null!;
        private float _now;
        // The test's own copies of shipped content, destroyed after it.
        private readonly System.Collections.Generic.List<Object> _copies = new System.Collections.Generic.List<Object>();

        private SimTestWorld Sim => _stage.Sim;

        [SetUp]
        public void SetUp()
        {
            _stage = new InventoryStage(hasEnhancement: true);
        }

        [TearDown]
        public void TearDown()
        {
            _stage?.Dispose();
            _copies.ForEach(Object.DestroyImmediate);
            _copies.Clear();
        }

        [Test]
        public void UnchangedSnapshot_WritesNothing()
        {
            var view = OpenWithSword(3);
            view.ItemName.SetText("?");
            view.Chance.SetText("?");
            view.Level.SetText("?");
            view.Bonuses[0].Now.SetText("?");
            view.Scrolls[0].Slot.Slot.Icon.sprite = null;
            view.Frame.SetTitle("?");

            _stage.Refresh();
            // Gold that comes in changes nothing it shows.
            Sim.Gold += 100;
            _stage.Refresh();

            Assert.That(new[] { view.ItemName.text, view.Chance.text, view.Level.text, view.Bonuses[0].Now.text, view.Frame.Title.text }, Has.All.EqualTo("?"));
            Assert.That(view.Scrolls[0].Slot.Slot.Icon.sprite == null, Is.True);

            // A change of the scrolls alone writes none of the item's lines.
            view.Failure.SetText("?");
            view.Bonuses[0].Next.SetText("?");
            view.ItemName.color = Color.clear;
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 2);
            _stage.Refresh();
            Assert.That(view.ScrollSlot.Slot.Count.text, Is.EqualTo("2"), "precondition: the scroll was drawn again");
            Assert.That(new[] { view.ItemName.text, view.Chance.text, view.Level.text, view.Bonuses[0].Now.text, view.Bonuses[0].Next.text, view.Failure.text }, Has.All.EqualTo("?"));
            Assert.That(view.ItemName.color, Is.EqualTo(Color.clear));

            // What changes is written.
            Sim.EntityManager.SetComponentData(Sim.SeenStack(_stage.Bag, 0).Instance, new Enhancement { Level = 4 });
            _stage.Refresh();
            Assert.That(view.Level.text, Is.EqualTo("Enhancement 4/10"));
        }

        /// <summary>The longest name, two lines of failure, more scrolls than there is room for, and an item with more bonuses than lines.</summary>
        [Test]
        public void FitsAtSmallestCanvas()
        {
            // The UI shows a copy of the iron sword the test may change; the simulation's sword is the test content's.
            var sword = CopySword(out var catalog);
            _stage.Dispose();
            // A stage that fails to be made leaves nothing for the tear down to dispose again.
            _stage = null!;
            _stage = new InventoryStage(hasEnhancement: true, catalog: catalog);
            Sim.EntityManager.SetComponentData(_stage.Hero, new CharacterName { Value = LongName });
            AddSlots(ScrollCount);
            for (int i = 0; i < ScrollCount; i++)
            {
                Sim.Put(_stage.Bag, 20 + i, "weapon_scroll", 99);
            }

            ((RectTransform)_stage.Panel.Ui.Canvas.transform).sizeDelta = _smallestCanvas;
            var view = OpenWithSword(4);
            LayOut();

            var window = Bounds(view);
            Assert.That(Holds(Bounds(_stage.Panel.Ui.Canvas), window), Is.True, "on the screen");
            var parts = new Component[] { view.Frame.Title, view.ItemSlot, view.ScrollSlot, view.ItemName, view.Chance, view.Level, view.Failure, view.Scroll, view.Scroll.horizontalScrollbar, view.Result, view.ResultIcon, view.EnhanceButton };
            foreach (var part in parts.Concat(view.Bonuses.Select(row => (Component)row)))
            {
                Assert.That(Holds(window, Bounds(part)), Is.True, part.name);
            }

            Assert.That(view.Failure.textInfo.lineCount, Is.EqualTo(2), "the long failure line wraps");
            Assert.That(view.Failure.preferredHeight, Is.LessThanOrEqualTo(view.Failure.rectTransform.rect.height + 0.01f));
            Assert.That(Bounds(view.Failure).yMin, Is.GreaterThanOrEqualTo(Bounds(view.Scroll).yMax - 0.01f), "over the scrolls");
            Assert.That(view.Scroll.horizontalScrollbar.gameObject.activeSelf, Is.True, "more scrolls than fit");
            Assert.That(Bounds(view.Scroll.horizontalScrollbar).Overlaps(Bounds(view.Scroll.viewport)), Is.False);
            Assert.That(Bounds(view.Result).yMin, Is.GreaterThanOrEqualTo(Bounds(view.EnhanceButton).yMax - 0.01f));
            foreach (var text in new TMP_Text[] { view.Frame.Title, view.ItemName, view.Result })
            {
                Assert.That(text.textWrappingMode, Is.EqualTo(TextWrappingModes.NoWrap), text.name);
                Assert.That(text.overflowMode, Is.EqualTo(TextOverflowModes.Ellipsis), text.name);
            }

            // Two more bonuses than there are lines for: the window grows, its title stays.
            float top = Bounds(view.Frame.TitleBand).yMax;
            float height = window.height;
            sword.EnhancementModifiers.AddRange(new[] { new ContentAssets.StatModifierEntry { Stat = StatType.Defense, Flat = 1 }, new ContentAssets.StatModifierEntry { Stat = StatType.MaxHp, Percent = 1 }, new ContentAssets.StatModifierEntry { Stat = StatType.Defense, Percent = 1 } });
            Sim.EntityManager.SetComponentData(Sim.SeenStack(_stage.Bag, 0).Instance, new Enhancement { Level = 3 });
            _stage.Refresh();
            LayOut();
            Assert.That(view.Bonuses.Count(row => row.gameObject.activeSelf), Is.EqualTo(view.BonusRoom + 1));
            Assert.That(Bounds(view.Frame.TitleBand).yMax, Is.EqualTo(top).Within(0.01f));
            Assert.That(Bounds(view).height, Is.GreaterThan(height));
            Assert.That(Bounds(view.Bonuses.Last(row => row.gameObject.activeSelf)).yMin, Is.GreaterThanOrEqualTo(Bounds(view.Level.transform.parent).yMax - 0.01f), "the rows don't overlap");
            Assert.That(Bounds(view.Failure).yMin, Is.GreaterThanOrEqualTo(Bounds(view.Scroll).yMax - 0.01f));
        }

        /// <summary>A copy of the shipped catalog whose iron sword is a copy too, so a test may change it.</summary>
        private ContentAssets.ItemAsset CopySword(out ContentAssets.ContentCatalog catalog)
        {
            catalog = Object.Instantiate(new ShippedContent().LoadCatalog());
            int index = catalog.Assets.FindIndex(asset => asset is ContentAssets.ItemAsset item && item.name == "iron_sword");
            var sword = (ContentAssets.ItemAsset)Object.Instantiate(catalog.Assets[index]);
            sword.name = "iron_sword";
            catalog.Assets[index] = sword;
            _copies.Add(catalog);
            _copies.Add(sword);
            return sword;
        }

        [Test]
        public void EnhancementWindow_NoAllocationSteadyState()
        {
            var view = OpenWithSword(4);
            var window = _stage.Panel.Windows.Open(WindowId.Enhancement, _stage.Hero);
            _stage.Click(view.EnhanceButton);
            Assert.That(_stage.Parts.Confirm.IsOpen, Is.True, "precondition: the question is up");
            RefreshFrames(window, 60);

            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());

            _stage.Click(_stage.Parts.Confirm.YesButton);
            RefreshFrames(window, 1);
            Assert.That(view.EnhanceButton.interactable, Is.False, "precondition: an attempt is under way");
            Assert.That(() => RefreshFrames(window, 60), Is.Not.AllocatingGCMemory());
        }

        /// <summary>An iron sword at a level in the bag's first slot and a weapon scroll in its second; the window opened from the scroll, with the sword dragged in.</summary>
        private EnhancementView OpenWithSword(int level)
        {
            Sim.Put(_stage.Bag, 0, "iron_sword", 1, instance: _stage.CreateInstance(level));
            Sim.Put(_stage.Bag, 1, "weapon_scroll", 3);
            var inventory = _stage.Open();
            _stage.RightClick(inventory.Bag[1]);
            _stage.Refresh();
            var view = _stage.Panel.Ui.Canvas.GetComponentInChildren<EnhancementView>();
            _stage.Drag(inventory.Bag[0], view.ItemSlot.Slot);
            return view;
        }

        private void RefreshFrames(IWindow window, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                _now += 0.05f;
                window.Refresh(_now);
                _stage.Parts.Sync();
            }
        }

        private void AddSlots(int count)
        {
            var bag = Sim.EntityManager.GetBuffer<InventorySlot>(_stage.Hero);
            for (int i = 0; i < count; i++)
            {
                bag.Add(default);
            }
        }

        private void LayOut()
        {
            Canvas.ForceUpdateCanvases();
            foreach (var group in _stage.Panel.Ui.Canvas.GetComponentsInChildren<LayoutGroup>())
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)group.transform);
            }

            Canvas.ForceUpdateCanvases();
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
    }
}
