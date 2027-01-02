using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Roster;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI;
using Pit.UI.Common;
using Pit.UI.Village;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>
    /// The hovered building's name at the pointer in the village: the shared tooltip, owned by the tip's own rect, so it
    /// never takes or hides another's tooltip.
    /// </summary>
    public sealed class BuildingTipTests
    {
        private VillageStage _village = null!;
        private UiStage _ui = null!;
        private Tooltip _tooltip = null!;
        private BuildingTip _tip = null!;

        [SetUp]
        public void CreateStage()
        {
            _village = new VillageStage();
            try
            {
                _ui = new UiStage();
                _ui.Config.PointerTipOffset = new Vector2(6f, 10f);
                _tooltip = Object.Instantiate(_ui.Config.TooltipPrefab, _ui.Canvas.transform, false);
                _tooltip.Attach(_ui.Config);
                var owner = new GameObject("BuildingTip", typeof(RectTransform));
                owner.transform.SetParent(_ui.Canvas.transform, false);
                var locations = new SendableLocations(_village.Sim.World, _village.Rig.Assets);
                _tip = new BuildingTip(_village.Sim.World, _village.Hovered, _village.HoveredPassage, _village.Selection, _village.Rig.Assets, locations, new KeyCounts(_village.Sim.World, locations), _tooltip, _ui.Config, (RectTransform)owner.transform);
                _village.ShowHub();
            }
            catch
            {
                DisposeStage();
                throw;
            }
        }

        [TearDown]
        public void DisposeStage()
        {
            _ui?.Dispose();
            _ui = null!;
            _village.Dispose();
        }

        [Test]
        public void Tip_NamesHoveredBuilding_HiddenOffIt_OverUi_LeavingHub()
        {
            var tavern = _village.PointOn(BuildingKind.Tavern);

            Frame(tavern);

            Assert.That(_tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_tooltip.Hovered, Is.SameAs(_tip.Owner));
            Assert.That(_tooltip.Name.text, Is.EqualTo("Tavern"));
            AssertAtPointer(tavern);

            Frame(_village.PointOn(BuildingKind.None));
            Assert.That(_tooltip.gameObject.activeSelf, Is.False, "off it, on a plain house");

            Frame(_village.PointOn(BuildingKind.QuestBoard));
            Assert.That(_tooltip.Name.text, Is.EqualTo("Quest board"));
            _village.Ui.IsOver = true;
            Frame(_village.PointOn(BuildingKind.QuestBoard));
            Assert.That(_tooltip.gameObject.activeSelf, Is.False, "over the UI");

            _village.Ui.IsOver = false;
            Frame(_village.PointOn(BuildingKind.Storehouse));
            Assert.That(_tooltip.Name.text, Is.EqualTo("Storehouse"));
            var group = _village.Sim.CreateGroup(_village.Sim.Hire("a", "warrior"));
            _village.Sim.SendGroup(group, "field");
            _village.Sim.Observe(group);
            _village.Sim.Tick();
            Frame(_village.PointOn(BuildingKind.Storehouse));
            Assert.That(_tooltip.gameObject.activeSelf, Is.False, "leaving the hub view");
        }

        [Test]
        public void Tip_SameBuilding_NoRewrite_NoAllocation()
        {
            var forge = _village.PointOn(BuildingKind.Forge);
            Frame(forge);
            _tooltip.Name.SetText("mark");
            var place = ((RectTransform)_tooltip.transform).anchoredPosition;

            Frame(forge);

            Assert.That(_tooltip.Name.text, Is.EqualTo("mark"), "the same building: its name isn't written again");
            Assert.That(((RectTransform)_tooltip.transform).anchoredPosition, Is.EqualTo(place), "the pointer didn't move: it stays");
            var moved = forge + new Vector2(8f, -6f);
            Assert.That(() =>
            {
                _village.Orders.Hover(moved);
                _tip.Refresh();
            }, Is.Not.AllocatingGCMemory());
            Assert.That(_tooltip.Name.text, Is.EqualTo("mark"));
            AssertAtPointer(moved);
        }

        [Test]
        public void Tip_NamesWhereAPassageLeads()
        {
            var point = new Vector2(300f, 300f);
            var passage = _village.HoveredPassage;
            Assert.That(_village.Rig.Assets.TryGetLocation(new ContentId("outpost"), out var outpost), Is.True, "precondition");

            passage.Set(new ContentId("outpost"), point);
            _tip.Refresh();
            Assert.That((_tooltip.gameObject.activeSelf, _tooltip.Name.text), Is.EqualTo((true, outpost!.DisplayName)));
            AssertAtPointer(point);

            passage.Set(new ContentId("outpost"), point + new Vector2(8f, -6f));
            Assert.That(() => _tip.Refresh(), Is.Not.AllocatingGCMemory());
            AssertAtPointer(point + new Vector2(8f, -6f));

            passage.Set(default, point);
            _tip.Refresh();
            Assert.That(_tooltip.gameObject.activeSelf, Is.False, "off it");
        }

        /// <summary>Near the canvas's right or bottom edge it turns to the pointer's other side instead of covering the pointer.</summary>
        [Test]
        public void Tip_NearRightOrBottomEdge_FlipsToOtherSide()
        {
            var canvas = ((RectTransform)_ui.Canvas.transform).rect.size;
            var offset = _ui.Config.PointerTipOffset;
            var rect = (RectTransform)_tooltip.transform;

            // Right edge, room below: left of the pointer, top still below it.
            var nearRight = new Vector2(canvas.x - 2f, canvas.y / 2f);
            _tooltip.ShowAt(_tip.Owner, nearRight * UiStage.Scale, "Tavern", "");
            Assert.That(rect.anchoredPosition.x + rect.rect.width, Is.EqualTo(nearRight.x - offset.x).Within(1f), "its right edge the offset left of the pointer");
            Assert.That(rect.anchoredPosition.y + rect.rect.height, Is.EqualTo(nearRight.y - offset.y).Within(1f), "its top the offset below the pointer");

            // Bottom edge, room right: above the pointer, left edge still right of it.
            var nearBottom = new Vector2(canvas.x / 2f, 2f);
            _tooltip.MoveTo(_tip.Owner, nearBottom * UiStage.Scale);
            Assert.That(rect.anchoredPosition.x, Is.EqualTo(nearBottom.x + offset.x).Within(1f), "its left edge the offset right of the pointer");
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(nearBottom.y + offset.y).Within(1f), "its bottom the offset above the pointer");

            // The bottom right corner: both.
            var corner = new Vector2(canvas.x - 2f, 2f);
            _tooltip.MoveTo(_tip.Owner, corner * UiStage.Scale);
            Assert.That(rect.anchoredPosition.x + rect.rect.width, Is.EqualTo(corner.x - offset.x).Within(1f), "left of the pointer");
            Assert.That(rect.anchoredPosition.y, Is.EqualTo(corner.y + offset.y).Within(1f), "above the pointer");
        }

        [Test]
        public void Tip_BuildingThenOntoSlot_SlotTipStays()
        {
            var shop = _village.PointOn(BuildingKind.Shop);
            Frame(shop);
            var slot = new GameObject("Slot", typeof(RectTransform)).GetComponent<RectTransform>();
            slot.SetParent(_ui.Canvas.transform, false);

            // The pointer goes onto a slot of the UI drawn over the shop: the slot shows its tooltip, the world sees the UI.
            _tooltip.Show(slot, slot, "Iron sword", "A sword.");
            _village.Ui.IsOver = true;
            Frame(shop);

            Assert.That(_tooltip.gameObject.activeSelf, Is.True);
            Assert.That(_tooltip.Hovered, Is.SameAs(slot));
            Assert.That(_tooltip.Name.text, Is.EqualTo("Iron sword"), "the slot's tooltip stays");
        }

        [Test]
        public void Tip_KindWithoutName_ShowsNothing()
        {
            _ui.Config.BuildingNames = System.Array.FindAll(_ui.Config.BuildingNames, entry => entry.Building != BuildingKind.Forge);

            Frame(_village.PointOn(BuildingKind.Forge));

            Assert.That(_village.Hovered.Kind, Is.EqualTo(BuildingKind.Forge), "precondition: the forge is hovered");
            Assert.That(_tooltip.gameObject.activeSelf, Is.False, "no empty box");

            Frame(_village.PointOn(BuildingKind.Tavern));
            Frame(_village.PointOn(BuildingKind.Forge));

            Assert.That(_tooltip.gameObject.activeSelf, Is.False, "from a named building onto the unnamed one: hidden");
        }

        [Test]
        public void BuildingNames_EveryKindHasOne()
        {
            var config = AssetDatabase.LoadAssetAtPath<UiConfig>(UiStage.ConfigPath);
            var expected = new[] { (BuildingKind.Storehouse, "Storehouse"), (BuildingKind.Shop, "Shop"), (BuildingKind.Tavern, "Tavern"), (BuildingKind.QuestBoard, "Quest board"), (BuildingKind.Forge, "Forge") };

            foreach (BuildingKind kind in System.Enum.GetValues(typeof(BuildingKind)))
            {
                if (kind != BuildingKind.None)
                {
                    Assert.That(config.NameOf(kind), Is.Not.Empty, $"{kind} has a name");
                }
            }

            foreach (var (kind, name) in expected)
            {
                Assert.That(config.NameOf(kind), Is.EqualTo(name));
            }

            Assert.That(config.BuildingNames.Length, Is.EqualTo(expected.Length), "one name per kind");
            Assert.That(config.PointerTipOffset.x, Is.GreaterThan(0f), "the name stands off the pointer");
            Assert.That(config.PointerTipOffset.y, Is.GreaterThan(0f));
        }

        /// <summary>A frame with the pointer resting at a screen point: sampled in Update, the presentation loop, then the UI's.</summary>
        private void Frame(Vector2 pointer)
        {
            _village.Orders.Hover(pointer);
            _village.Draw();
            _tip.Refresh();
        }

        /// <summary>Its top left is the offset right of and below the pointer (in canvas units: screen pixels over the scale).</summary>
        private void AssertAtPointer(Vector2 screenPoint)
        {
            var rect = (RectTransform)_tooltip.transform;
            var topLeft = rect.anchoredPosition + new Vector2(0f, rect.rect.height);
            var expected = screenPoint / UiStage.Scale + new Vector2(_ui.Config.PointerTipOffset.x, -_ui.Config.PointerTipOffset.y);
            Assert.That(topLeft.x, Is.EqualTo(expected.x).Within(1f), "left");
            Assert.That(topLeft.y, Is.EqualTo(expected.y).Within(1f), "top");
        }
    }
}
