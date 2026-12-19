using NUnit.Framework;
using Pit.Presentation.Follow;
using Pit.Presentation.Map;
using Pit.Presentation.Roster;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class CameraRigTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private IsoProjection _projection = null!;
        private UnitViews _units = null!;
        private Bodies _bodies = null!;
        private Selection _selection = null!;
        private CameraRig _camera = null!;
        private Entity _hero;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            // Off identity, so a view position (view root space) and the target position (world space) differ.
            _rig.Scene.ViewRoot.position = new Vector3(3f, -2f, 0f);
            _rig.Scene.ViewRoot.localScale = new Vector3(2f, 2f, 1f);
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _units = _rig.CreateUnitViews(_sim, _watched, _clock, _projection, out _bodies);
            _selection = new Selection(_sim.World, _watched, new CharacterPlace(_sim.World), new CharacterHealth(_sim.World));
            _camera = new CameraRig(_rig.Scene, _rig.Config, _selection, _units, _watched, _projection);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
        }

        [TearDown]
        public void DisposeWorld()
        {
            _bodies.Dispose();
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void Sync_TargetFollowsSelectedView()
        {
            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick();
            Draw(alpha: 1f);
            _sim.Tick();

            Draw(alpha: 0.5f);

            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            Assert.That(_units.TryGetViewPosition(_hero, out var viewPosition), Is.True);
            var expected = _rig.Scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, view at {expected}");
            Assert.That(Vector3.Distance(viewPosition, expected), Is.GreaterThan(0.1f), "precondition: the view root is not at identity");
        }

        [Test]
        public void NoSelection_TargetStays()
        {
            Draw(alpha: 1f);
            var followed = _rig.Scene.CameraTarget.position;
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");

            // The lone hero dies in the field: the watch stays on it, with nobody to select.
            _sim.RequestDamage(_hero, 100000);
            _sim.Tick();
            Draw(alpha: 1f);

            Assert.That(_selection.Selected, Is.EqualTo(Entity.Null));
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(followed));
        }

        [Test]
        public void EnterHubView_CameraAtEntry_NotFollowing()
        {
            _sim.Tick();
            Draw(alpha: 1f);
            Assert.That(_camera.IsFollowing, Is.True, "precondition: following the hero in the field");

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(alpha: 1f);

            Assert.That(_watched.IsHub, Is.True, "precondition: the hub view");
            AssertTargetAtHubEntry();
            Assert.That(_camera.IsFollowing, Is.False, "the camera is free in the village");

            _camera.Follow();
            Draw(alpha: 1f);

            Assert.That(_camera.IsFollowing, Is.False, "Follow does nothing in the village");
            AssertTargetAtHubEntry();
        }

        [Test]
        public void HubView_SelectionChange_DoesNotFollow()
        {
            var resting = _sim.Hire("resting", "warrior");
            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw(alpha: 1f);
            _camera.Pan(new Vector2(40f, -20f));
            var panned = _rig.Scene.CameraTarget.position;

            Assert.That(_selection.TrySelect(resting), Is.True, "precondition: a character in the hub is selected");
            Draw(alpha: 1f);

            Assert.That(_camera.IsFollowing, Is.False);
            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(panned), "the camera stays where the player put it");
        }

        [Test]
        public void Zoom_StartsAtDefault()
        {
            Assert.That(_camera.CurrentZoom, Is.EqualTo(_rig.Config.DefaultZoom));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(_rig.Config.DefaultZoom));
        }

        [Test]
        public void Zoom_ChangesByStep()
        {
            _camera.Zoom(2f);

            float expected = _rig.Config.DefaultZoom + 2f * _rig.Config.ZoomStep;
            Assert.That(_camera.CurrentZoom, Is.EqualTo(expected));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(expected));
        }

        [Test]
        public void Zoom_Clamped()
        {
            _camera.Zoom(100f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(_rig.Config.MaxZoom));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(_rig.Config.MaxZoom));

            _camera.Zoom(-100f);

            Assert.That(_camera.CurrentZoom, Is.EqualTo(_rig.Config.MinZoom));
            Assert.That(_rig.Scene.FollowCamera.Lens.OrthographicSize, Is.EqualTo(_rig.Config.MinZoom));
        }

        [Test]
        public void Pan_DetachesAndMovesTargetAgainstDrag()
        {
            Draw(alpha: 1f);
            Assert.That(_camera.IsFollowing, Is.True, "precondition: following at the start");
            _rig.Config.PanSpeed = 2f;
            _rig.Scene.Camera.orthographicSize = 6f;
            var camera = _rig.Scene.Camera;
            Assert.That(camera.pixelHeight, Is.EqualTo(720), "precondition: the camera renders 720 pixels high");
            var start = _rig.Scene.CameraTarget.position;

            _camera.Pan(new Vector2(90f, 0f));

            // 90 pixels of a 720-pixel-high view that shows 2 × 6 world units, at twice the speed.
            float expectedShift = 90f * 2f * 6f / 720f * 2f;
            var expected = start - new Vector3(expectedShift, 0f, 0f);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, expected {expected}");
            Assert.That(_camera.IsFollowing, Is.False);
        }

        [Test]
        public void Panned_SyncLeavesTargetWhereItIs()
        {
            Draw(alpha: 1f);
            _camera.Pan(new Vector2(40f, -20f));
            var panned = _rig.Scene.CameraTarget.position;

            _sim.OrderMove(_hero, new float2(15.5f, 1.5f));
            _sim.Tick(3);
            Draw(alpha: 1f);

            Assert.That(_rig.Scene.CameraTarget.position, Is.EqualTo(panned));
        }

        [Test]
        public void Follow_SyncReturnsToSelectedView()
        {
            Draw(alpha: 1f);
            _camera.Pan(new Vector2(40f, -20f));

            _camera.Follow();
            Draw(alpha: 1f);

            Assert.That(_camera.IsFollowing, Is.True);
            AssertTargetOnView(_hero);
        }

        [Test]
        public void SelectionChanged_FollowsAgain()
        {
            var other = _sim.Hire("other", "warrior");
            var otherGroup = _sim.CreateGroup(other);
            _sim.SendGroup(otherGroup, "field");
            Draw(alpha: 1f);
            Assert.That(_selection.Selected, Is.EqualTo(_hero), "precondition: the hero is selected");
            _camera.Pan(new Vector2(40f, -20f));

            // Watching another group selects its character.
            _sim.Observe(otherGroup);
            Draw(alpha: 1f);

            Assert.That(_selection.Selected, Is.EqualTo(other));
            Assert.That(_camera.IsFollowing, Is.True);
            AssertTargetOnView(other);
        }

        private void AssertTargetOnView(Entity unit)
        {
            Assert.That(_units.TryGetViewPosition(unit, out var viewPosition), Is.True);
            var expected = _rig.Scene.ViewRoot.TransformPoint(viewPosition);
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, view at {expected}");
        }

        /// <summary>The hub's entry, where a group stands when it comes back, under the camera.</summary>
        private void AssertTargetAtHubEntry()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<ContentDatabase>());
            ref var locations = ref query.GetSingleton<ContentDatabase>().Blob.Value.Locations;
            var entry = float2.zero;
            for (int i = 0; i < locations.Length; i++)
            {
                if (locations[i].IsHub)
                {
                    entry = locations[i].EntryPosition;
                }
            }

            var expected = _rig.Scene.ViewRoot.TransformPoint(_projection.ToView(entry));
            Assert.That(Vector3.Distance(_rig.Scene.CameraTarget.position, expected), Is.LessThan(1e-4f), $"target at {_rig.Scene.CameraTarget.position}, the hub's entry at {expected}");
        }

        /// <summary>One frame in the loop's order, at a fixed alpha of the newest tick.</summary>
        private void Draw(float alpha)
        {
            // TestConfig runs 10 ticks per second.
            _now += 1f;
            _watched.Refresh();
            _clock.Observe(_now);
            _units.Sync(_now + alpha * 0.1f);
            _selection.Sync();
            _camera.Sync();
        }
    }
}
