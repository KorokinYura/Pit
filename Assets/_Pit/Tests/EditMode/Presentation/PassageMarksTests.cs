using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Map;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The marks over the watched location's passages: a new game in the arena, whose door and road are both closed at first.</summary>
    public sealed class PassageMarksTests
    {
        private readonly PassageContent _passages = new PassageContent();
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private Entity _hero;
        private Entity _group;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(_passages.Create(), startLocation: PassageContent.Arena);
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _hero = _sim.Hire("hero", "warrior");
            _group = _sim.CreateGroup(_hero);
            _sim.SendGroup(_group, PassageContent.Arena);
            _sim.Observe(_group);
            _sim.Tick();
            Frame();
        }

        [TearDown]
        public void DisposeWorld()
        {
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void HiddenPassage_MarkedOnceFound()
        {
            Assert.That(_frame.Passages.Visible, Is.Empty, "a mark would give a hidden door away");
            Assert.That(_frame.Passages.Unfound.Select(unfound => unfound.LocalPosition), Is.EqualTo(new[] { PassageContent.Door }), "the road is no secret");

            FindDoor();

            var door = _frame.Passages.Visible.Single();
            Assert.That((door.Entity, door.Target), Is.EqualTo((_passages.Find(_sim, PassageContent.Cellar), new ContentId(PassageContent.Cellar))));
            Assert.That(door.LocalPosition, Is.EqualTo(PassageContent.Door));
            Assert.That(_frame.Passages.Unfound, Is.Empty);
        }

        /// <summary>Its tip on the passage's place, over everything that stands in the field, walls too.</summary>
        [Test]
        public void Mark_PointsAtThePlace_OverTheField()
        {
            FindDoor();

            var mark = _frame.Passages.Visible.Single().View;
            var place = _frame.Projection.ToView(PassageContent.Door);
            Assert.That(Vector2.Distance(mark.Root.transform.localPosition, place), Is.LessThan(1e-4f));
            Assert.That(mark.Root.activeInHierarchy, Is.True);
            Assert.That(mark.Renderer.sprite, Is.SameAs(_rig.Config.PassageMarkSprite));
            Assert.That((mark.Renderer.sortingLayerName, mark.Renderer.sortingOrder), Is.EqualTo((_rig.Config.OverlayLayer, _rig.Config.PassageMarkOrder)));
        }

        [Test]
        public void AnotherLocation_ShowsItsOwn()
        {
            FindDoor();
            var root = _frame.Passages.Visible.Single().View.Root;

            _sim.Queue(new UsePassageRequest { Group = _group, Passage = _passages.Find(_sim, PassageContent.Cellar) });
            _sim.Tick();
            Frame();

            var stairs = _frame.Passages.Visible.Single();
            Assert.That(stairs.Entity, Is.EqualTo(_passages.Find(_sim, PassageContent.Arena)));
            Assert.That(stairs.View.Root, Is.SameAs(root), "from the pool");
        }

        [Test]
        public void SameLocation_NoAllocation()
        {
            FindDoor();

            Assert.That(() => _frame.Passages.Sync(), Is.Not.AllocatingGCMemory());
        }

        [Test]
        public void Dispose_DestroysEveryMark()
        {
            FindDoor();
            var root = _frame.Passages.Visible.Single().View.Root;

            _frame.Passages.Dispose();

            Assert.That(root == null, Is.True);
        }

        private void FindDoor()
        {
            _sim.Teleport(_hero, PassageContent.Door + new float2(0f, 1f));
            _sim.Tick();
            Frame();
            Assert.That(_sim.OpenOf(PassageContent.Cellar), Is.Not.Empty, "precondition: found");
        }

        private void Frame()
        {
            _now += 0.1f;
            _frame.Observe(_now);
            _frame.Sync(_now);
        }
    }
}
