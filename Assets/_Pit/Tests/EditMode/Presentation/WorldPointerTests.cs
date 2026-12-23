using NUnit.Framework;
using Pit.Presentation.Input;
using Pit.Presentation.Map;
using Pit.Presentation.Units;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Units;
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
        private Bodies _bodies = null!;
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
            _units = _rig.CreateUnitViews(_sim, _watched, _clock, _projection, out _bodies);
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
            _bodies.Dispose();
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
        public void ClickOnHead_PicksUnit()
        {
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            _sim.Tick();
            Draw();
            var bounds = FindVisible(_hero).PickBounds;
            // Near the top of the drawn body: well above the old footprint-wide circle on the feet.
            var head = new Vector3(bounds.center.x, bounds.yMax - 0.05f * bounds.height, 0f);
            Assert.That(head.y, Is.GreaterThan(FeetInView(_hero).y + FootprintWidth(_hero)), "precondition: above the footprint-wide circle");

            var hit = _pointer.Pick(_rig.ToScreen(head));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.OwnCharacter));
            Assert.That(hit.Unit, Is.EqualTo(_hero));
        }

        [Test]
        public void ClickBesideSprite_IsGround()
        {
            _sim.Teleport(_hero, new float2(15.5f, 15.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            _sim.Tick();
            Draw();
            var bounds = FindVisible(rat).PickBounds;
            var beside = new Vector3(bounds.xMax + 0.05f * bounds.width, bounds.center.y, 0f);

            var hit = _pointer.Pick(_rig.ToScreen(beside));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Ground));
            Assert.That(hit.Unit, Is.EqualTo(Entity.Null));
        }

        [Test]
        public void RatKing_PickedOverItsWholeDrawnBody()
        {
            var king = _sim.SpawnEnemy("rat_king", "field", new float2(8.5f, 8.5f));
            _sim.Tick();
            Draw();
            var sprite = _rig.Looks.ForEnemy(new ContentId("rat_king")).Idle.Frames[0].bounds;
            var feet = FeetInView(king);
            var bounds = FindVisible(king).PickBounds;
            Assert.That(bounds.xMin, Is.EqualTo(feet.x + sprite.min.x).Within(1e-4f));
            Assert.That(bounds.yMin, Is.EqualTo(feet.y + sprite.min.y).Within(1e-4f));
            Assert.That(bounds.size.x, Is.EqualTo(sprite.size.x).Within(1e-4f));
            Assert.That(bounds.size.y, Is.EqualTo(sprite.size.y).Within(1e-4f));
            // At three quarters of its drawn height: outside the old footprint-wide circle on the feet.
            var point = new Vector3(bounds.center.x, bounds.yMin + 0.75f * bounds.height, 0f);
            float radius = 0.5f * FootprintWidth(king);
            Assert.That(Vector2.Distance(point, new Vector2(feet.x, feet.y + radius)), Is.GreaterThan(radius), "precondition: outside the footprint-wide circle");

            var hit = _pointer.Pick(_rig.ToScreen(point));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Enemy));
            Assert.That(hit.Unit, Is.EqualTo(king));
        }

        [Test]
        public void Overlap_FrontUnitWins()
        {
            // The rat behind is spawned first, so it has the smaller entity index: the lower feet win over the index.
            var back = _sim.SpawnEnemy("rat", "field", new float2(5.7f, 12.5f));
            var front = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            // No tick: physics would push the bodies apart.
            Draw();
            Assert.That(back.Index, Is.LessThan(front.Index), "precondition: the rat behind has the smaller index");
            Assert.That(FeetInView(front).y, Is.LessThan(FeetInView(back).y), "precondition: the front rat's feet are lower on screen");
            var shared = Overlap(FindVisible(back).PickBounds, FindVisible(front).PickBounds);

            Assert.That(_pointer.Pick(_rig.ToScreen(shared)).Unit, Is.EqualTo(front), "the lower feet");

            var first = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            var second = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            Draw();
            var smaller = first.Index < second.Index ? first : second;
            var same = FindVisible(first).PickBounds.center;

            Assert.That(_pointer.Pick(_rig.ToScreen(same)).Unit, Is.EqualTo(smaller), "the same feet: the smaller index");
        }

        [Test]
        public void MirroredUnit_SameArea()
        {
            _sim.Teleport(_hero, new float2(15.5f, 15.5f));
            var rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
            _sim.Tick();
            Draw();
            var unmirrored = Relative(rat);

            // A step left on screen turns the rat to face left: its layers are mirrored.
            _sim.Teleport(rat, new float2(8.2f, 6.8f));
            _sim.Tick();
            Draw();
            Assert.That(_units.TryGetView(rat, out var view), Is.True);
            Assert.That(view!.Layers.localScale.x, Is.LessThan(0f), "precondition: the rat is drawn mirrored");

            var mirrored = Relative(rat);

            Assert.That(mirrored.x, Is.EqualTo(unmirrored.x).Within(1e-4f));
            Assert.That(mirrored.y, Is.EqualTo(unmirrored.y).Within(1e-4f));
            Assert.That(mirrored.width, Is.EqualTo(unmirrored.width).Within(1e-4f));
            Assert.That(mirrored.height, Is.EqualTo(unmirrored.height).Within(1e-4f));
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
        public void OtherGroupCharacter_StillGround()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            var otherGroup = _sim.CreateGroup(stranger);
            _sim.SendGroup(otherGroup, "field");
            _sim.Teleport(stranger, new float2(6.5f, 6.5f));
            _sim.Teleport(_hero, new float2(15.5f, 15.5f));
            _sim.Tick();
            Draw();
            var bounds = FindVisible(stranger).PickBounds;
            // The head: inside the bigger drawn area, outside the old footprint-wide circle.
            var head = new Vector3(bounds.center.x, bounds.yMax - 0.05f * bounds.height, 0f);
            var screen = _rig.ToScreen(head);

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
            var shared = Overlap(FindVisible(stranger).PickBounds, FindVisible(rat).PickBounds);
            Assert.That(FeetInView(stranger).y, Is.LessThan(FeetInView(rat).y), "precondition: the stranger is drawn in front");

            // The stranger is in front of the rat, but a stranger is never a target.
            var hit = _pointer.Pick(_rig.ToScreen(shared));

            Assert.That(hit.Kind, Is.EqualTo(PointerHitKind.Enemy));
            Assert.That(hit.Unit, Is.EqualTo(rat));
        }

        /// <summary>One of the kind asked for, whoever else stands in front of it at the same point.</summary>
        [Test]
        public void TryPickUnit_PassesOverTheOtherKind([Values] TeamKind wanted)
        {
            var rat = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            // Local -x goes down the screen, so to the front.
            _sim.Teleport(_hero, new float2(wanted == TeamKind.Enemies ? 5.4f : 5.6f, 12.5f));
            // No tick: physics would push the bodies apart.
            Draw();
            var (unit, other) = wanted == TeamKind.Enemies ? (rat, _hero) : (_hero, rat);
            var shared = _rig.ToScreen(Overlap(FindVisible(_hero).PickBounds, FindVisible(rat).PickBounds));
            Assert.That(_pointer.Pick(shared).Unit, Is.EqualTo(other), "precondition: the other one is drawn in front");

            Assert.That(_pointer.TryPickUnit(shared, wanted, out var picked), Is.True);

            Assert.That(picked, Is.EqualTo(unit));
        }

        [Test]
        public void TryPickUnit_FrontOneOfAKind()
        {
            var back = _sim.SpawnEnemy("rat", "field", new float2(5.5f, 12.5f));
            var front = _sim.SpawnEnemy("rat", "field", new float2(5.4f, 12.4f));
            Draw();
            var shared = _rig.ToScreen(Overlap(FindVisible(back).PickBounds, FindVisible(front).PickBounds));

            Assert.That(_pointer.TryPickUnit(shared, TeamKind.Enemies, out var picked), Is.True);

            Assert.That(picked, Is.EqualTo(front));
        }

        /// <summary>A character of another group, the ground, and the hub view.</summary>
        [Test]
        public void TryPickUnit_Nobody()
        {
            var stranger = _sim.Hire("stranger", "warrior");
            _sim.SendGroup(_sim.CreateGroup(stranger), "field");
            _sim.Teleport(stranger, new float2(5.5f, 12.5f));
            Draw();
            var point = BodyCenterOnScreen(stranger);
            var hero = BodyCenterOnScreen(_hero);
            Assert.That(_pointer.TryPickUnit(hero, TeamKind.Players, out _), Is.True, "precondition");

            Assert.That(_pointer.TryPickUnit(point, TeamKind.Players, out var picked), Is.False, "a stranger");
            Assert.That(picked, Is.EqualTo(Entity.Null));
            Assert.That(_pointer.TryPickUnit(_rig.ToScreen(_projection.ToView(new float2(9.5f, 3.5f))), TeamKind.Players, out _), Is.False, "the ground");

            _sim.Observe(Entity.Null);
            _sim.Tick();
            Draw();
            Assert.That(_pointer.TryPickUnit(hero, TeamKind.Players, out _), Is.False, "the hub view");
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

        /// <summary>The screen point of the middle of a unit's pick area (its drawn body).</summary>
        private Vector2 BodyCenterOnScreen(Entity unit)
        {
            return _rig.ToScreen(FindVisible(unit).PickBounds.center);
        }

        /// <summary>Where a unit's feet are drawn this frame, in the view root's space.</summary>
        private Vector2 FeetInView(Entity unit)
        {
            return FindVisible(unit).Feet;
        }

        /// <summary>
        /// The width of a unit's footprint on screen, the diameter of the old pick circle: the horizontal extent of its
        /// projected ground circle, the length of the projection's x row times the diameter.
        /// </summary>
        private float FootprintWidth(Entity unit)
        {
            var axes = _projection.Axes();
            float diameter = 2f * _sim.EntityManager.GetComponentData<BodyRadius>(unit).Value;
            return diameter * math.sqrt(axes.AlongX.x * axes.AlongX.x + axes.AlongY.x * axes.AlongY.x);
        }

        /// <summary>A unit's pick area relative to its feet.</summary>
        private Rect Relative(Entity unit)
        {
            var bounds = FindVisible(unit).PickBounds;
            var feet = FeetInView(unit);
            return new Rect(bounds.x - feet.x, bounds.y - feet.y, bounds.width, bounds.height);
        }

        /// <summary>The middle of two overlapping areas.</summary>
        private Vector3 Overlap(Rect first, Rect second)
        {
            float xMin = Mathf.Max(first.xMin, second.xMin);
            float xMax = Mathf.Min(first.xMax, second.xMax);
            float yMin = Mathf.Max(first.yMin, second.yMin);
            float yMax = Mathf.Min(first.yMax, second.yMax);
            Assert.That(xMin < xMax && yMin < yMax, Is.True, "precondition: the areas overlap");
            return new Vector3(0.5f * (xMin + xMax), 0.5f * (yMin + yMax), 0f);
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
