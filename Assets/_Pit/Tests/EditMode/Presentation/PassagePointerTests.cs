using System.Linq;
using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>Which passage of the arena a screen point shows, both open: where it is drawn and within a cell of its place, where its mark is.</summary>
    public sealed class PassagePointerTests
    {
        private readonly PassageContent _passages = new PassageContent();
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private PassagePointer _pointer = null!;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld(_passages.Create());
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _pointer = _rig.CreatePassagePointer(_sim, _frame.Watched, _frame.Projection, _frame.Passages);
            var group = _sim.CreateGroup(_sim.Hire("hero", "warrior"));
            _sim.SendGroup(group, PassageContent.Arena);
            _sim.Observe(group);
            _sim.Tick();
            _rig.Scene.Camera.transform.position = new Vector3(0f, 0f, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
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

        [TestCase(0f, 0f, true)]
        [TestCase(0f, 0.9f, true)]
        [TestCase(0f, 1.1f, false)]
        [TestCase(-1.1f, 0f, false)]
        public void Ground_WithinACell(float x, float y, bool isHit)
        {
            var point = _rig.ToScreen(_frame.Projection.ToView(PassageContent.Door + new float2(x, y)));

            Assert.That(_pointer.TryPick(point, out var passage), Is.EqualTo(isHit));
            Assert.That(passage.Entity, Is.EqualTo(isHit ? _passages.Find(_sim, PassageContent.Cellar) : Entity.Null));
        }

        [Test]
        public void Mark_HitUpToItsTopCorners([Values] bool isRight)
        {
            var road = _frame.Passages.Visible.Single(candidate => candidate.Entity == _passages.Find(_sim, PassageContent.Hub));
            var drawn = road.View.Renderer.bounds;
            var corner = new Vector3(isRight ? drawn.max.x : drawn.min.x, drawn.max.y);

            Assert.That(_pointer.TryPick(_rig.Scene.Camera.WorldToScreenPoint(corner), out var passage), Is.True);
            Assert.That(passage.Entity, Is.EqualTo(road.Entity));
        }

        /// <summary>The door is drawn more than a cell from its place.</summary>
        [TestCase(0.1f, 0.1f, true)]
        [TestCase(1.9f, 1.9f, true)]
        [TestCase(-0.1f, 1f, false)]
        [TestCase(1f, 2.1f, false)]
        public void Entrance_HitWhereItIsDrawn(float x, float y, bool isHit)
        {
            var point = _rig.ToScreen(_frame.Projection.ToView(PassageContent.DoorArea.Min + new float2(x, y)));

            Assert.That(_pointer.TryPick(point, out var passage), Is.EqualTo(isHit));
            Assert.That(passage.Entity, Is.EqualTo(isHit ? _passages.Find(_sim, PassageContent.Cellar) : Entity.Null));
            Assert.That(_pointer.TryPickUnfound(point, out _), Is.False, "it is found");
        }

        [Test]
        public void Unfound_OnlyWhereItIsDrawn()
        {
            _sim.CloseLocation(PassageContent.Cellar);
            Frame();
            var entrance = _rig.ToScreen(_frame.Projection.ToView(PassageContent.DoorArea.Min + 1f));

            Assert.That(_pointer.TryPick(entrance, out _), Is.False, "nothing names it");
            Assert.That(_pointer.TryPickUnfound(entrance, out var place), Is.True);
            Assert.That(place, Is.EqualTo(PassageContent.Door));
            Assert.That(_pointer.TryPickUnfound(_rig.ToScreen(_frame.Projection.ToView(PassageContent.Door + new float2(0f, 0.5f))), out _), Is.False, "beside its place the ground is ground");
        }

        /// <summary>Only a quest opens the road: a click on it is the ground's.</summary>
        [Test]
        public void ClosedRoad_IsNotUnfound()
        {
            _sim.CloseLocation(PassageContent.Hub);
            Frame();
            var road = _rig.ToScreen(_frame.Projection.ToView(PassageContent.Road));

            Assert.That((_pointer.TryPick(road, out _), _pointer.TryPickUnfound(road, out _)), Is.EqualTo((false, false)));
        }

        [Test]
        public void HubView_None()
        {
            var point = _rig.ToScreen(_frame.Projection.ToView(PassageContent.Door));
            Assert.That(_pointer.TryPick(point, out _), Is.True, "precondition");

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Frame();

            Assert.That(_frame.Passages.Visible, Is.Empty);
            Assert.That(_pointer.TryPick(point, out _), Is.False);
        }

        private void Frame()
        {
            _frame.Observe(100f);
            _frame.Sync(100f);
        }
    }
}
