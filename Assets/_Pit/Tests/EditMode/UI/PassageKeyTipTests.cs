using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Pit.UI.Common;
using Pit.UI.Village;
using Unity.Entities;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.UI
{
    /// <summary>The name at the pointer of a passage into a boss location: under it the key, as the location list says it, for the selected character's group.</summary>
    public sealed class PassageKeyTipTests
    {
        private const string Outside = "field";

        private readonly Vector2 _point = new Vector2(300f, 300f);
        private DenCatalog _catalog = null!;
        private GroupPanelStage _stage = null!;
        private HoveredPassage _passage = null!;
        private BuildingTip _tip = null!;

        private Tooltip Tooltip => _stage.Tooltip;

        [SetUp]
        public void CreateStage()
        {
            _catalog = new DenCatalog();
            _stage = new GroupPanelStage(catalog: _catalog.Catalog, content: new TestContent().CreateWithDen());
            _passage = new HoveredPassage();
            _tip = _stage.CreateBuildingTip(_passage);
        }

        [TearDown]
        public void DisposeStage()
        {
            _stage?.Dispose();
            _stage = null!;
            _catalog.Dispose();
        }

        [Test]
        public void KeyLine_FollowsTheKeysOfTheSelectedOnesGroup()
        {
            var group = WatchGroup();
            var other = _stage.CreateGroup(1);
            _stage.Sim.Give(_stage.Member(other, 0), TestContent.DenKey, 5);

            Hover(TestContent.Den);
            AssertTip("Old den", "Wolf lure: 0");

            _stage.Sim.Give(_stage.Member(group, 1), TestContent.DenKey, 2);
            Hover(TestContent.Den);
            AssertTip("Old den", "Wolf lure: 2");

            _stage.Sim.Give(_stage.Sim.Stash, TestContent.DenKey, 1);
            Hover(TestContent.Den);
            AssertTip("Old den", "Wolf lure: 3");

            _stage.Sim.EntityManager.GetBuffer<Pit.Sim.Items.InventorySlot>(_stage.Member(group, 1)).Clear();
            Hover(TestContent.Den);
            AssertTip("Old den", "Wolf lure: 1");
        }

        /// <summary>Nobody selected, or somebody of the pool: no click would send a group.</summary>
        [Test]
        public void NoGroup_OnlyTheKeysName()
        {
            _stage.Sim.Give(_stage.Sim.Stash, TestContent.DenKey, 1);
            _stage.Refresh();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(Entity.Null), "precondition");
            Hover(TestContent.Den);
            AssertTip("Old den", "Wolf lure");

            var pooled = _stage.Sim.Hire("pooled", "warrior");
            Assert.That(_stage.Selection.TrySelect(pooled), Is.True, "precondition");
            Hover(TestContent.Den);
            AssertTip("Old den", "Wolf lure");
        }

        [Test]
        public void OrdinaryLocation_OnlyItsName()
        {
            WatchGroup();
            Hover(TestContent.Den);

            Hover(Outside);

            Assert.That((Tooltip.gameObject.activeSelf, Tooltip.Description.gameObject.activeSelf), Is.EqualTo((true, false)));
        }

        [Test]
        public void NothingChanged_NoRewrite_NoAllocation()
        {
            WatchGroup();
            Hover(TestContent.Den);
            _stage.Sim.Tick();
            Hover(TestContent.Den);
            Tooltip.Description.SetText("mark");

            _passage.Set(new ContentId(TestContent.Den), _point + new Vector2(8f, -6f));
            Assert.That(() => _tip.Refresh(), Is.Not.AllocatingGCMemory());

            Assert.That((Tooltip.gameObject.activeSelf, Tooltip.Description.text), Is.EqualTo((true, "mark")));
        }

        /// <summary>A group of two out in a location, watched, its first selected.</summary>
        private Entity WatchGroup()
        {
            var group = _stage.CreateGroup(2, Outside);
            _stage.Sim.Observe(group);
            _stage.Sim.Tick();
            _stage.Refresh();
            Assert.That(_stage.Selection.Selected, Is.EqualTo(_stage.Member(group, 0)), "precondition");
            return group;
        }

        private void Hover(string location)
        {
            _passage.Set(new ContentId(location), _point);
            _tip.Refresh();
        }

        private void AssertTip(string name, string key)
        {
            Assert.That((Tooltip.gameObject.activeSelf, Tooltip.Name.text, Tooltip.Description.gameObject.activeSelf, Tooltip.Description.text), Is.EqualTo((true, name, true, key)));
        }
    }
}
