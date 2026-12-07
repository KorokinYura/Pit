using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    public sealed class WorldPointerTests
    {
        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private WatchedLocation _watched = null!;
        private TickClock _clock = null!;
        private IsoProjection _projection = null!;
        private UnitViews _units = null!;
        private WorldPointer _pointer = null!;
        private Entity _hero;
        private float _now = 100f;

        [SetUp]
        public void CreateWorld()
        {
            _sim = new SimTestWorld();
            _sim.DisableDecisions();
            _rig = new PresentationRig();
            // Off identity, so view space, world space and the grid's space all differ.
            _rig.Scene.ViewRoot.position = new Vector3(3f, -2f, 0f);
            _rig.Scene.ViewRoot.localScale = new Vector3(2f, 2f, 1f);
            _watched = new WatchedLocation(_sim.World);
            _clock = new TickClock(_sim.World);
            _projection = new IsoProjection(_rig.Scene);
            _units = new UnitViews(_sim.World, _watched, _projection, _clock, new UnitViewFactory(_rig.Scene, _rig.Config), _rig.Looks, _rig.Layers, _rig.Animator, new Corpses(_sim.World, _watched, _projection, _clock, _rig.Animator, _rig.Layers, _rig.Config), _rig.Config, _rig.Destroyer);
            _pointer = new WorldPointer(_rig.Scene, _projection, _watched, _units);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            // The camera looks at the middle of the field (20 × 20 tiles).
            var middle = _rig.Scene.ViewRoot.TransformPoint(_projection.ToView(new float2(10f, 10f)));
            _rig.Scene.Camera.transform.position = new Vector3(middle.x, middle.y, -10f);
            _rig.Scene.Camera.orthographicSize = 12f;
            Assert.That(_rig.Scene.Camera.pixelHeight, Is.EqualTo(720), "precondition: the camera renders 1280×720 pixels");
        }

        [TearDown]
        public void DisposeWorld()
        {
            _rig.Dispose();
            _sim.Dispose();
        }

        [Test]
        public void Pick_OnEnemyBody_Enemy()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            _sim.Tick();
            Draw();

            var hit = _pointer.Pick(BodyCenterOnScreen(rat));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Enemy));
            Assert.That(hit.Unit, Is.EqualTo(rat));
        }

        [Test]
        public void Pick_AboveTheFeet_HitsTheBodyNotTheGround()
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            _sim.Tick();
            Draw();
            var unit = FindVisible(rat);
            float width = _projection.ToViewWidth(2f * unit.Radius);
            // Near the top of the drawn body: well outside the unit's ground circle.
            var top = _projection.ToView(unit.LocalPosition) + new Vector3(0f, 0.9f * width, 0f);

            var hit = _pointer.Pick(_rig.ToScreen(top));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Enemy));
            Assert.That(hit.Unit, Is.EqualTo(rat));
        }

        [Test]
        public void Pick_OverlappingBodies_NearestCenter()
        {
            var first = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            var second = _sim.SpawnEnemy("rat", "field", new float2(5.7f, 12.5f));
            // No tick: physics would push the bodies apart.
            Draw();
            Assert.That(math.distance(_sim.LocalPosition(first), _sim.LocalPosition(second)), Is.LessThan(2f * FindVisible(first).Radius), "precondition: the bodies overlap");

            Assert.That(_pointer.Pick(BodyCenterOnScreen(second)).Unit, Is.EqualTo(second));
            Assert.That(_pointer.Pick(BodyCenterOnScreen(first)).Unit, Is.EqualTo(first));
        }

        [Test]
        public void Pick_OnOwnCharacter_OwnCharacter()
        {
            Draw();

            var hit = _pointer.Pick(BodyCenterOnScreen(_hero));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.OwnCharacter));
            Assert.That(hit.Unit, Is.EqualTo(_hero));
        }

        [Test]
        public void Pick_OnOtherGroupsCharacter_Ground()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            _sim.Teleport(stranger, new float2(6.5f, 6.5f));
            _sim.Tick();
            Draw();
            var screen = BodyCenterOnScreen(stranger);

            var hit = _pointer.Pick(screen);

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Ground));
            Assert.That(hit.Unit, Is.EqualTo(Entity.Null));
            var view = _rig.Scene.ViewRoot.InverseTransformPoint(_rig.Scene.Camera.ScreenToWorldPoint(screen));
            var expected = _projection.ToLocal(new Vector3(view.x, view.y, 0f));
            Assert.That(math.distance(hit.LocalPosition, expected), Is.LessThan(1e-3f), "the ground under the pointer");
        }

        [Test]
        public void Pick_OtherGroupsCharacterOverEnemy_Enemy()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            _sim.Teleport(stranger, new float2(5.5f, 12.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(5.6f, 12.5f));
            // No tick: physics would push the bodies apart.
            Draw();
            Assert.That(math.distance(FindVisible(stranger).LocalPosition, FindVisible(rat).LocalPosition), Is.LessThan(0.2f), "precondition: the bodies overlap");

            // The stranger's body center is nearer than the rat's, but a stranger is never a target.
            var hit = _pointer.Pick(BodyCenterOnScreen(stranger));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Enemy));
            Assert.That(hit.Unit, Is.EqualTo(rat));
        }

        [Test]
        public void Pick_OnFloor_GroundWithLocalPosition()
        {
            Draw();

            var hit = _pointer.Pick(_rig.ToScreen(_projection.ToView(new float2(5.5f, 6.5f))));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Ground));
            Assert.That(hit.Unit, Is.EqualTo(Entity.Null));
            Assert.That(math.distance(hit.LocalPosition, new float2(5.5f, 6.5f)), Is.LessThan(1e-3f), $"picked {hit.LocalPosition}");
        }

        [Test]
        public void Pick_OutsideMapOrHubView_None()
        {
            Draw();

            Assert.That(_pointer.Pick(_rig.ToScreen(_projection.ToView(new float2(-0.5f, 6.5f)))).Kind, Is.EqualTo(PointerHitKind.None), "left of the map");
            Assert.That(_pointer.Pick(_rig.ToScreen(_projection.ToView(new float2(6.5f, 20.5f)))).Kind, Is.EqualTo(PointerHitKind.None), "past the map's far edge");

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw();

            Assert.That(_pointer.Pick(_rig.ToScreen(_projection.ToView(new float2(5.5f, 6.5f)))).Kind, Is.EqualTo(PointerHitKind.None), "the hub view");
        }

        /// <summary>One frame of the loop's order, up to the unit views.</summary>
        private void Draw()
        {
            _now += 1f;
            _watched.Refresh();
            _clock.Observe(_now);
            _units.Sync(_now);
        }

        /// <summary>The screen point of the middle of a unit's drawn body: a body-wide circle standing on its feet.</summary>
        private Vector2 BodyCenterOnScreen(Entity unit)
        {
            var visible = FindVisible(unit);
            float width = _projection.ToViewWidth(2f * visible.Radius);
            return _rig.ToScreen(_projection.ToView(visible.LocalPosition) + new Vector3(0f, 0.5f * width, 0f));
        }

        private VisibleUnit FindVisible(Entity unit)
        {
            foreach (var visible in _units.Visible)
            {
                if (visible.Entity == unit)
                {
                    return visible;
                }
            }

            throw new AssertionException($"{unit} is not visible.");
        }
    }
}
