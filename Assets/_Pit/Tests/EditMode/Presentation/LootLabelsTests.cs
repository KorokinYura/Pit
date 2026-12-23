using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.Presentation.Loot;
using Pit.Presentation.PixelFont;
using Pit.Sim.Content;
using Pit.Sim.Loot;
using Pit.Tests.Support;
using TMPro;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The names of the ground items on screen while Alt shows the field's details.</summary>
    public sealed class LootLabelsTests
    {
        private const string Tail = "rat_tail";
        private const string Spellbook = "rare_spellbook";

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private EditModeInput _input = null!;
        private LootViews _loot = null!;
        private FieldLabelFactory _factory = null!;
        private LootLabels _labels = null!;
        private Entity _group;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 10f;
            _sim = new SimTestWorld(decisions: false);
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _loot = new LootViews(_sim.World, _frame.Watched, _frame.Projection, new LootViewFactory(_rig.Scene, _rig.Config), _rig.Assets, _rig.Destroyer);
            _factory = new FieldLabelFactory(_rig.Scene, _rig.Config, new PixelTextFactory(_rig.Config), _rig.Destroyer);
            _labels = new LootLabels(_sim.World, _frame.Watched, _frame.Details, _loot, _frame.Projection, _rig.Scene, _rig.Config, _rig.Assets, _rig.NameColors, _factory, _rig.Destroyer);
            _input = new EditModeInput();
            _frame.Controls.Start();
            _group = _sim.CreateGroup(_sim.Hire("hero", "warrior"));
            _sim.SendGroup(_group, "field");
            _sim.Observe(_group);
            _sim.Tick();
            LookAt(new float2(12.5f, 12.5f));
        }

        [TearDown]
        public void DisposeWorld()
        {
            _labels.Dispose();
            _factory.Dispose();
            _loot.Dispose();
            // The generated Dispose destroys its asset as in play mode.
            LogAssert.Expect(LogType.Error, new Regex("^PitControls: Destroy may not be called from edit mode"));
            _frame.Controls.Dispose();
            _input.Dispose();
            _frame.Dispose();
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void Hidden_WithoutDetails()
        {
            Drop(Tail, 1, new float2(12.5f, 12.5f));
            Draw();
            Assert.That(Labels(), Is.Empty);

            _input.Press(Key.LeftAlt);
            Draw();
            Assert.That(Labels(), Has.Count.EqualTo(1));

            _input.Release();
            Draw();
            Assert.That(Labels(), Is.Empty, "gone with the key");
        }

        [Test]
        public void Shown_NameAndCount()
        {
            Drop(Spellbook, 1, new float2(10.5f, 12.5f));
            Drop(Tail, 3, new float2(13.5f, 12.5f));

            DrawDetails();

            var book = LabelWithText(NameOf(Spellbook));
            var tails = LabelWithText($"{NameOf(Tail)} x3");
            Assert.That(book.color, Is.EqualTo(_rig.NameColors.NameColorOf(ItemRarity.Rare)));
            Assert.That(tails.color, Is.EqualTo(_rig.NameColors.NameColorOf(ItemRarity.Common)));
            Assert.That(book.font, Is.SameAs(_rig.Config.FieldFont));
            AssertAboveItem(book, new float2(10.5f, 12.5f));
        }

        [Test]
        public void Label_OnItsPlate_BetweenBarsAndNumbers()
        {
            Drop(Spellbook, 1, new float2(12.5f, 12.5f));

            DrawDetails();

            var name = LabelWithText(NameOf(Spellbook));
            var plate = PlateOf(name);
            Assert.That(plate.color, Is.EqualTo(_rig.Config.LootLabelPlateColor));
            Assert.That((plate.sortingLayerName, name.renderer.sortingLayerName), Is.EqualTo((_rig.Config.OverlayLayer, _rig.Config.OverlayLayer)));
            Assert.That(new[] { 0, _rig.Config.MarkOrder, plate.sortingOrder, name.renderer.sortingOrder, _rig.Config.NumberOrder }, Is.Ordered.Ascending.And.Unique, "bars, signs, plate, name, damage numbers");
            // A letter's quad has a font pixel of margin around its ink.
            var margin = new Vector3(1f, 1f, 0f) * name.transform.lossyScale.x / name.font.faceInfo.pointSize;
            for (int i = 0; i < name.textInfo.characterCount; i++)
            {
                var letter = name.textInfo.characterInfo[i];
                if (!letter.isVisible)
                {
                    continue;
                }

                var low = name.transform.TransformPoint(letter.vertex_BL.position) + margin;
                var high = name.transform.TransformPoint(letter.vertex_TR.position) - margin;
                Assert.That((low.x > plate.bounds.min.x, low.y > plate.bounds.min.y), Is.EqualTo((true, true)), $"letter {i}, lower left");
                Assert.That((high.x < plate.bounds.max.x, high.y < plate.bounds.max.y), Is.EqualTo((true, true)), $"letter {i}, upper right");
            }
        }

        [Test]
        public void UnknownItem_CommonColor()
        {
            LogAssert.Expect(LogType.Warning, new Regex("^No display name for item"));
            Drop("no_such_item", 1, new float2(12.5f, 12.5f));

            DrawDetails();

            Assert.That(Labels().Single().color, Is.EqualTo(_rig.NameColors.NameColorOf(ItemRarity.Common)));
        }

        [Test]
        public void LabelsOverlapping_StackUpward()
        {
            _rig.Config.LootLabelMax = 20;
            for (int i = 0; i < 6; i++)
            {
                Drop(i % 2 == 0 ? Tail : Spellbook, i + 1, new float2(12.5f, 12.5f));
                Drop(Tail, i + 10, new float2(12.7f + i * 0.1f, 12.4f));
            }

            DrawDetails();

            var labels = Labels();
            Assert.That(labels, Has.Count.EqualTo(12));
            AssertApart(labels);
            AssertClearOfIcons(labels);
        }

        /// <summary>The neighbour lies where the name would stand, and has no name itself: its icon counts all the same.</summary>
        [Test]
        public void Label_NeverCoversAnotherItemsIcon()
        {
            _rig.Config.LootLabelMax = 1;
            var place = new float2(12.5f, 12.5f);
            var above = new float2(13f, 13f);
            Drop(Spellbook, 1, place);
            DrawDetails();
            AssertAboveItem(Labels().Single(), place);
            float alone = PlateOf(Labels().Single()).bounds.min.y;

            Drop(Tail, 1, above);
            Draw();

            var label = Labels().Single();
            Assert.That(label.text, Is.EqualTo(NameOf(Spellbook)), "precondition: only the item in the middle is named");
            AssertClearOfIcons(Labels());
            var icon = Icons().Single(candidate => Mathf.Abs(candidate.transform.position.y - _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(above)).y) < 1e-3f);
            float gap = PlateOf(label).bounds.min.y - icon.bounds.max.y;
            Assert.That(PlateOf(label).bounds.min.y, Is.GreaterThan(alone), "it stepped up");
            Assert.That(gap, Is.LessThan(_rig.Config.LootLabelSpacing * label.transform.lossyScale.x / label.font.faceInfo.pointSize + Pixel()), "no higher than it must");
        }

        [Test]
        public void NeighbourGone_NameComesBackDown()
        {
            _rig.Config.LootLabelMax = 1;
            var place = new float2(12.5f, 12.5f);
            Drop(Spellbook, 1, place);
            var neighbour = Drop(Tail, 1, place + 0.5f);
            DrawDetails();
            float lifted = PlateOf(Labels().Single()).bounds.min.y;

            _sim.EntityManager.DestroyEntity(neighbour);
            Draw();

            Assert.That(PlateOf(Labels().Single()).bounds.min.y, Is.LessThan(lifted), "precondition: the neighbour had lifted it");
            AssertAboveItem(Labels().Single(), place);
        }

        /// <summary>While the hub is shown the icons' views are in the pool; back in the field they are drawn for other items, elsewhere.</summary>
        [Test]
        public void HubAndBack_ClearOfTheIconsThereNow()
        {
            _rig.Config.LootLabelMax = 1;
            var place = new float2(12.5f, 12.5f);
            Drop(Spellbook, 1, place);
            var neighbour = Drop(Tail, 1, place + 0.5f);
            DrawDetails();
            float lifted = PlateOf(Labels().Single()).bounds.min.y;

            VisitHub();
            Assert.That(PlateOf(Labels().Single()).bounds.min.y, Is.EqualTo(lifted).Within(1e-4f), "the same loot, the same place");
            AssertClearOfIcons(Labels());

            _sim.Observe(Entity.Null);
            Draw();
            _sim.EntityManager.DestroyEntity(neighbour);
            Drop(Tail, 1, new float2(15.5f, 9.5f));
            _sim.Observe(_group);
            Draw();
            AssertAboveItem(Labels().Single(), place);
            AssertClearOfIcons(Labels());

            _sim.Observe(Entity.Null);
            Draw();
            Drop(Tail, 1, place + 0.5f);
            _sim.Observe(_group);
            Draw();
            Assert.That(PlateOf(Labels().Single()).bounds.min.y, Is.EqualTo(lifted).Within(1e-4f), "lifted by the new neighbour");
            AssertClearOfIcons(Labels());
        }

        /// <summary>The shipped sizes leave room between an item's own icon and its name at every zoom, so nothing lifts a lone one.</summary>
        [Test]
        public void ShippedSizes_LoneItemsNameAtItsOffset()
        {
            var shipped = new ShippedPresentation().LoadConfig();
            _rig.Config.LootSize = shipped.LootSize;
            _rig.Config.LootLabelSize = shipped.LootLabelSize;
            _rig.Config.LootLabelOffset = shipped.LootLabelOffset;
            _rig.Config.LootLabelPadding = shipped.LootLabelPadding;
            _rig.Config.LootLabelSpacing = shipped.LootLabelSpacing;
            var place = new float2(12.5f, 12.5f);
            Drop(Spellbook, 1, place);
            _input.Press(Key.LeftAlt);

            for (float zoom = shipped.MinZoom; zoom <= shipped.MaxZoom; zoom += 0.5f)
            {
                _rig.Scene.Camera.orthographicSize = zoom;
                Draw();

                var label = Labels().Single();
                AssertAboveItem(label, place);
                float offset = shipped.LootLabelOffset * _rig.Scene.Grid.cellSize.x;
                float gap = shipped.LootLabelSpacing * label.transform.lossyScale.x / label.font.faceInfo.pointSize;
                Assert.That(Icons().Single().bounds.extents.y + gap, Is.LessThan(offset), $"room for the gap at zoom {zoom}");
            }
        }

        /// <summary>As a boss leaves them, more items than names.</summary>
        [Test]
        public void DensePile_EveryIconClear()
        {
            _rig.Config.LootLabelMax = 12;
            for (int i = 0; i < 20; i++)
            {
                Drop(i % 3 == 0 ? Spellbook : Tail, i + 1, new float2(12.2f + i % 5 * 0.22f, 12.2f + i / 5 * 0.27f));
            }

            DrawDetails();

            var labels = Labels();
            Assert.That(Icons(), Has.Count.EqualTo(20), "precondition");
            Assert.That(labels, Has.Count.EqualTo(12), "precondition");
            AssertApart(labels);
            AssertClearOfIcons(labels);
        }

        /// <summary>The names of a pile stand from the lowest item's up, and stay so in a new layout.</summary>
        [Test]
        public void Pile_NamesInTheItemsOrder_AndStay()
        {
            for (int i = 0; i < 5; i++)
            {
                // Dropped out of order; the count grows with the height on the screen.
                int count = 2 + (i * 2) % 5;
                Drop(Tail, count, new float2(12f + count * 0.1f, 12f + count * 0.1f));
            }

            DrawDetails();
            var before = Labels().OrderBy(label => PlateOf(label).bounds.min.y).ToList();
            var places = before.Select(label => PlateOf(label).bounds.min).ToList();
            Assert.That(before.Select(label => label.text), Is.EqualTo(Enumerable.Range(2, 5).Select(count => $"{NameOf(Tail)} x{count}")));

            for (int step = 0; step < 10; step++)
            {
                _rig.Scene.Camera.transform.position += new Vector3(0.013f, 0.007f, 0f);
                Draw();

                for (int i = 0; i < before.Count; i++)
                {
                    Assert.That(Vector3.Distance(PlateOf(before[i]).bounds.min, places[i]), Is.LessThan(2f * Pixel()), $"{before[i].text}, step {step}");
                }

                AssertClearOfIcons(Labels());
            }
        }

        /// <summary>The names keep their stack while the camera pans: only the camera moved, not the items.</summary>
        [Test]
        public void CameraMoved_SameStack()
        {
            for (int i = 0; i < 4; i++)
            {
                Drop(Tail, i + 2, new float2(12.5f + i * 0.1f, 12.5f));
            }

            DrawDetails();
            Assert.That(Labels(), Has.Count.EqualTo(4), "precondition");
            var before = Labels().ToDictionary(label => label.text, label => PlateOf(label).bounds.min);

            _rig.Scene.Camera.transform.position += new Vector3(0.377f, 0.211f, 0f);
            Draw();

            var labels = Labels();
            Assert.That(labels.Select(label => label.text), Is.EquivalentTo(before.Keys));
            foreach (var label in labels)
            {
                Assert.That(Vector3.Distance(PlateOf(label).bounds.min, before[label.text]), Is.LessThan(2f * Pixel()), label.text);
            }

            AssertApart(labels);
        }

        [Test]
        public void MoreThanMax_NearestToScreenCenterShown()
        {
            _rig.Config.LootLabelMax = 3;
            // Counts name them: the higher, the farther from the middle.
            foreach (int count in new[] { 7, 3, 6, 2, 5, 4 })
            {
                Drop(Tail, count, new float2(12.5f + (count - 2) * 0.5f, 12.5f));
            }

            DrawDetails();
            Assert.That(Texts(), Is.EquivalentTo(new[] { $"{NameOf(Tail)} x2", $"{NameOf(Tail)} x3", $"{NameOf(Tail)} x4" }));

            LookAt(new float2(15f, 12.5f));
            Draw();
            Assert.That(Texts(), Is.EquivalentTo(new[] { $"{NameOf(Tail)} x5", $"{NameOf(Tail)} x6", $"{NameOf(Tail)} x7" }), "after the camera moved");
        }

        [Test]
        public void OffScreen_NoLabel()
        {
            Drop(Tail, 1, new float2(12.5f, 12.5f));
            DrawDetails();
            Assert.That(Labels(), Has.Count.EqualTo(1), "precondition: on screen");

            _rig.Scene.Camera.transform.position += new Vector3(50f, 0f, 0f);
            Draw();

            Assert.That(Labels(), Is.Empty);
        }

        [Test]
        public void PickedUp_LabelGoes()
        {
            var tail = Drop(Tail, 1, new float2(12.5f, 12.5f));
            Drop(Spellbook, 1, new float2(14.5f, 12.5f));
            DrawDetails();
            Assert.That(Labels(), Has.Count.EqualTo(2), "precondition");

            _sim.EntityManager.DestroyEntity(tail);
            Draw();

            Assert.That(Texts(), Is.EqualTo(new[] { NameOf(Spellbook) }));
        }

        /// <summary>The count changes in place, as a bag without room for all of a stack leaves it: nothing is created or destroyed.</summary>
        [Test]
        public void PartlyPickedUp_CountFollows()
        {
            var tails = Drop(Tail, 5, new float2(12.5f, 12.5f));
            DrawDetails();
            float wide = PlateOf(Labels().Single()).bounds.size.x;

            SetCount(tails, 2);
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { $"{NameOf(Tail)} x2" }));

            SetCount(tails, 1);
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { NameOf(Tail) }));
            Assert.That(PlateOf(Labels().Single()).bounds.size.x, Is.LessThan(wide), "the plate follows its text");
        }

        [Test]
        public void PooledLabel_TakesNewItem()
        {
            var tails = Drop(Tail, 5, new float2(12.5f, 12.5f));
            DrawDetails();
            var pooled = Labels().Single();

            _sim.EntityManager.DestroyEntity(tails);
            Draw();
            Assert.That(Labels(), Is.Empty, "precondition: back in the pool");
            Drop(Spellbook, 1, new float2(14.5f, 12.5f));
            Draw();

            var label = Labels().Single();
            Assert.That(label, Is.SameAs(pooled), "precondition: the pooled label");
            Assert.That(label.text, Is.EqualTo(NameOf(Spellbook)));
            Assert.That(label.color, Is.EqualTo(_rig.NameColors.NameColorOf(ItemRarity.Rare)));
            AssertAboveItem(label, new float2(14.5f, 12.5f));
        }

        [Test]
        public void OtherLocationAndHub_NoLabels()
        {
            Drop(Tail, 1, new float2(12.5f, 12.5f));
            _sim.DropItem(Spellbook, 1, "cellar", new float2(12.5f, 12.5f));
            DrawDetails();
            Assert.That(Texts(), Is.EqualTo(new[] { NameOf(Tail) }));

            _sim.Observe(Entity.Null);
            Draw();
            Assert.That(Labels(), Is.Empty, "the hub view");

            _sim.Observe(_group);
            Draw();
            Assert.That(Texts(), Is.EqualTo(new[] { NameOf(Tail) }), "and back");
        }

        [TestCase(3f)]
        [TestCase(6f)]
        [TestCase(7f)]
        [TestCase(12f)]
        public void EveryZoom_FontPixelIsWholeScreenPixels(float zoom)
        {
            Drop(Tail, 2, new float2(12.5f, 12.5f));
            Drop(Tail, 3, new float2(12.5f, 12.5f));
            DrawDetails();

            _rig.Scene.Camera.orthographicSize = zoom;
            Draw();

            var labels = Labels();
            float pixels = labels[0].transform.lossyScale.x / Pixel() / labels[0].font.faceInfo.pointSize;
            Assert.That(pixels, Is.GreaterThan(0.99f).And.EqualTo(Mathf.Round(pixels)).Within(1e-3f));
            AssertApart(labels);
            AssertClearOfIcons(labels);
        }

        [Test]
        public void SteadyFrame_NoAllocation()
        {
            for (int i = 0; i < 8; i++)
            {
                Drop(i % 2 == 0 ? Tail : Spellbook, i + 1, new float2(12.5f + i * 0.2f, 12.5f));
            }

            DrawDetails();
            _labels.Sync();
            Assert.That(Labels(), Has.Count.EqualTo(_rig.Config.LootLabelMax), "precondition: names shown");

            Assert.That(() => { _labels.Sync(); }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void LaidOut_OnlyOnAChange()
        {
            var tails = Drop(Tail, 5, new float2(12.5f, 12.5f));
            DrawDetails();
            Assert.That(_labels.Layouts, Is.EqualTo(1), "shown");

            Draw();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(1), "steady frames");

            Drop(Spellbook, 1, new float2(14.5f, 12.5f));
            Draw();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(2), "an item dropped");

            SetCount(tails, 2);
            Draw();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(3), "a count changed");

            _rig.Scene.Camera.transform.position += new Vector3(0.5f, 0f, 0f);
            Draw();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(4), "the camera moved");

            _rig.Scene.Camera.orthographicSize += 1f;
            Draw();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(5), "the camera zoomed");

            _input.Release();
            Draw();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(5), "the details off");

            DrawDetails();
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(6), "and on again");
        }

        /// <summary>A drop in another location lays the names out again, each where it already stands.</summary>
        [Test]
        public void NothingMoved_NoPositionWritten()
        {
            Drop(Tail, 1, new float2(12.5f, 12.5f));
            Drop(Spellbook, 1, new float2(12.5f, 12.5f));
            DrawDetails();
            int layouts = _labels.Layouts;
            int writes = _labels.PositionWrites;
            Assert.That(writes, Is.EqualTo(2), "precondition: each name placed once");

            _sim.DropItem(Tail, 1, "cellar", new float2(12.5f, 12.5f));
            Draw();
            Assert.That(_labels.Layouts, Is.EqualTo(layouts + 1), "precondition: laid out again");
            Assert.That(_labels.PositionWrites, Is.EqualTo(writes));

            Drop(Tail, 1, new float2(12.5f, 15.5f));
            Draw();
            Assert.That(_labels.PositionWrites, Is.EqualTo(writes + 1), "only the new name");
        }

        /// <summary>A walk's camera moves every frame, so a new layout of the same names allocates nothing either.</summary>
        [Test]
        public void CameraMoving_NoAllocation()
        {
            for (int i = 0; i < 4; i++)
            {
                Drop(Tail, i + 1, new float2(12.5f + i * 0.2f, 12.5f));
            }

            DrawDetails();
            var step = new Vector3(0.05f, 0.02f, 0f);
            var camera = _rig.Scene.Camera.transform;
            camera.position += step;
            _labels.Sync();
            Assert.That(Labels(), Has.Count.EqualTo(4), "precondition: names shown");

            Assert.That(() =>
            {
                camera.position += step;
                _labels.Sync();
            }, Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Dispose_DestroysLabels()
        {
            Drop(Tail, 1, new float2(12.5f, 12.5f));
            DrawDetails();
            Assert.That(Labels(), Has.Count.EqualTo(1), "precondition");

            _labels.Dispose();

            Assert.That(Labels(), Is.Empty);
        }

        private Entity Drop(string itemKey, int count, float2 position)
        {
            return _sim.DropItem(itemKey, count, "field", position);
        }

        /// <summary>A frame of the hub view, then one of the group's location.</summary>
        private void VisitHub()
        {
            _sim.Observe(Entity.Null);
            Draw();
            Assert.That(Labels(), Is.Empty, "precondition: the hub view");
            _sim.Observe(_group);
            Draw();
        }

        private void SetCount(Entity item, int count)
        {
            var ground = _sim.EntityManager.GetComponentData<GroundItem>(item);
            ground.Count = count;
            _sim.EntityManager.SetComponentData(item, ground);
        }

        private void LookAt(float2 localPosition)
        {
            _rig.Scene.Camera.transform.position = _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(localPosition)) + new Vector3(0f, 0f, -10f);
        }

        /// <summary>A frame with Alt held from now on.</summary>
        private void DrawDetails()
        {
            _input.Press(Key.LeftAlt);
            Draw();
        }

        private void Draw()
        {
            // Longer than a tap, so a release never toggles.
            _now += 1f;
            _frame.Watched.Refresh();
            _frame.Details.Sync(_now);
            _loot.Sync();
            _labels.Sync();
        }

        private string NameOf(string itemKey)
        {
            return _rig.Assets.ItemName(new ContentId(itemKey));
        }

        private List<TextMeshPro> Labels()
        {
            return _rig.Scene.ViewRoot.GetComponentsInChildren<TextMeshPro>(false).ToList();
        }

        private List<string> Texts()
        {
            return Labels().Select(label => label.text).ToList();
        }

        private TextMeshPro LabelWithText(string text)
        {
            var label = Labels().Find(candidate => candidate.text == text);
            Assert.That(label, Is.Not.Null, $"a label \"{text}\"; shown: {string.Join(", ", Texts())}");
            return label!;
        }

        private SpriteRenderer PlateOf(TextMeshPro label)
        {
            return label.transform.parent.GetComponentInChildren<SpriteRenderer>();
        }

        private List<SpriteRenderer> Icons()
        {
            return _rig.Scene.ViewRoot.GetComponentsInChildren<SpriteRenderer>(false).Where(renderer => renderer.name == "Icon").ToList();
        }

        private float Pixel()
        {
            var camera = _rig.Scene.Camera;
            return 2f * camera.orthographicSize / camera.pixelHeight;
        }

        private void AssertAboveItem(TextMeshPro label, float2 localPosition)
        {
            var item = _frame.Projection.ToView(localPosition);
            var plate = PlateOf(label).bounds;
            Assert.That(plate.center.x, Is.EqualTo(item.x).Within(Pixel()));
            Assert.That(plate.min.y, Is.EqualTo(item.y + _rig.Config.LootLabelOffset * _rig.Scene.Grid.cellSize.x).Within(Pixel()));
        }

        private void AssertClearOfIcons(List<TextMeshPro> labels)
        {
            foreach (var label in labels)
            {
                foreach (var icon in Icons())
                {
                    Assert.That(IsApart(PlateOf(label).bounds, icon.bounds), Is.True, $"{label.text} covers the icon at {icon.transform.position}");
                }
            }
        }

        private void AssertApart(List<TextMeshPro> labels)
        {
            var plates = labels.Select(label => PlateOf(label).bounds).ToList();
            for (int i = 0; i < plates.Count; i++)
            {
                for (int k = i + 1; k < plates.Count; k++)
                {
                    Assert.That(IsApart(plates[i], plates[k]), Is.True, $"{labels[i].text} covers {labels[k].text}");
                }
            }
        }

        private bool IsApart(Bounds a, Bounds b)
        {
            float noise = 0.1f * Pixel();
            return a.min.x >= b.max.x - noise || b.min.x >= a.max.x - noise || a.min.y >= b.max.y - noise || b.min.y >= a.max.y - noise;
        }
    }
}
