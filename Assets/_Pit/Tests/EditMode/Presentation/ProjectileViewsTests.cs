using System.Collections.Generic;
using NUnit.Framework;
using Pit.Presentation.Projectiles;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Items;
using Pit.Sim.Locations;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
// Unity's Is is NUnit's with AllocatingGCMemory (Is.Not.AllocatingGCMemory comes from the namespace's extension).
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The drawn arrows: the shipped bow_shot's look on the test content's shot, which here leaves in the tick it is ordered
    /// in and flies 1.2 tiles a tick. A tick lasts 0.1 s, so a frame 0.05 s after a tick's first one is halfway through it.
    /// </summary>
    public sealed class ProjectileViewsTests
    {
        private const string Shot = BowContent.Shot;
        private const string Unknown = "no_such_skill";
        private const float HalfTick = 0.05f;
        private const float StepLength = 1.2f;
        /// <summary>Open ground of the field, far from its rat.</summary>
        private static readonly float2 Shooter = new float2(5.5f, 5.5f);

        private HitNumbersStage _stage = null!;
        private ProjectileViews _arrows = null!;

        [SetUp]
        public void CreateStage()
        {
            _stage = new HitNumbersStage(ShotAtOnce());
            _arrows = NewViews(_stage);
            _stage.Sim.Teleport(_stage.Hero, Shooter);
            Draw(1f);
        }

        [TearDown]
        public void DisposeStage()
        {
            _arrows?.Dispose();
            _arrows = null!;
            _stage?.Dispose();
            _stage = null!;
        }

        [Test]
        public void Launch_ViewAppears()
        {
            var rat = Rat(new float2(6f, 0f));
            Draw(1f);
            Assert.That(Drawn(), Is.Empty, "precondition: nothing in the air");

            Fire(rat);
            Draw(1f);

            var arrow = OnlyArrow();
            AssertOver(arrow, Shooter, "the first frame: at the bow, not where the first step ended and not at the origin");
            Assert.That(arrow.GetComponentsInChildren<Renderer>(), Has.Length.EqualTo(1), "no shadow, bar or name");
            Assert.That(SpriteOf(arrow).sharedMaterial, Is.SameAs(_stage.Rig.SortedSpriteMaterial.Material), "the units', with the tiles' shader");
            Assert.That(SpriteOf(arrow).transform.localPosition, Is.EqualTo(new Vector3(0f, _stage.Rig.Config.ProjectileHeight, 0f)), "a grid cell is one unit wide");
        }

        [Test]
        public void Flight_ViewGlidesBetweenTicks()
        {
            var rat = Rat(new float2(6f, 0f));
            Fire(rat);
            Draw(1f);
            Draw(HalfTick);
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength / 2f, 0f), "half the first step");
            Draw(0f);
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength / 2f, 0f), "a paused game");
            Draw(1f);
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength, 0f), "a late tick: it waits at the step's end");

            _stage.Sim.Tick();
            Draw(1f);
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength, 0f), "the next tick starts where the last one ended");
            Draw(HalfTick);
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength * 1.5f, 0f), "half the second step");
        }

        /// <summary>At speed 3 a slow frame sees several ticks at once: longer than a unit's snap distance, and still no jump.</summary>
        [Test]
        public void SeveralTicksInAFrame_ViewGlidesOverThem()
        {
            Fire(Rat(new float2(6f, 0f)));
            Draw(1f);

            _stage.Sim.Tick(2);
            Draw(1f);

            Assert.That(2f * StepLength, Is.GreaterThan(_stage.Rig.Config.SnapDistance), "precondition: a unit would snap");
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength, 0f), "from where it was");
            Draw(HalfTick);
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength * 2f, 0f), "halfway over both steps");
        }

        /// <summary>The angle is the one on the screen: along the ground's x the way goes right and up by half of that, not level.</summary>
        [TestCase(5f, 0f, 1f, 0.5f)]
        [TestCase(0f, 5f, -1f, 0.5f)]
        [TestCase(-5f, 0f, -1f, -0.5f)]
        [TestCase(3f, 3f, 0f, 1f)]
        [TestCase(3f, -3f, 1f, 0f)]
        public void View_TurnedAlongItsWay(float x, float y, float right, float up)
        {
            Fire(Rat(new float2(x, y)));

            Draw(1f);
            AssertPoints(new Vector2(right, up), "from its first frame on");
            Draw(HalfTick);
            _stage.Sim.Tick();
            Draw(1f);
            AssertPoints(new Vector2(right, up), "all the way");
        }

        [Test]
        public void TargetWalksAside_ViewTurnsAfterIt()
        {
            var rat = Rat(new float2(5f, 0f));
            Fire(rat);
            Draw(1f);
            var first = SpriteOf(OnlyArrow()).transform.right;

            _stage.Sim.Teleport(rat, Shooter + new float2(3f, 4f));
            var before = _stage.Sim.LocalPosition(OnlyProjectile());
            _stage.Sim.Tick();
            Draw(1f);

            var way = _stage.Frame.Projection.Axes().ToView(_stage.Sim.LocalPosition(OnlyProjectile()) - before);
            Assert.That(Vector2.Angle(first, way), Is.GreaterThan(20f), "precondition: another way");
            AssertPoints(way, "the new way");
        }

        [Test]
        public void StandsStill_KeepsItsTurn()
        {
            Fire(Rat(new float2(5f, 0f)));
            Draw(1f);
            var turn = SpriteOf(OnlyArrow()).transform.localRotation;

            _stage.Sim.DisableSystem<ProjectileFlightSystem>();
            _stage.Sim.EntityManager.SetComponentData(OnlyProjectile(), default(PhysicsVelocity));
            _stage.Sim.Tick();
            Draw(1f);
            _stage.Sim.Tick();
            Draw(1f);

            Assert.That(SpriteOf(OnlyArrow()).transform.localRotation, Is.EqualTo(turn));
            AssertOver(OnlyArrow(), Shooter + new float2(StepLength, 0f), "where it stands");
        }

        /// <summary>On the last frame before the number the arrow is over its target; on the number's frame it is gone.</summary>
        [Test]
        public void Arrival_ViewReleasedWithTheNumber([Values(false, true)] bool isWalking)
        {
            // It outlives the hit, so it is still drawn when the number appears.
            var rat = _stage.Sim.SpawnEnemy("rat_king", "field", Shooter + new float2(4f, 0f));
            if (isWalking)
            {
                _stage.Sim.OrderMove(rat, Shooter + new float2(9f, 3f));
            }

            Fire(rat);
            var lastPlace = Vector3.zero;
            int frames = 0;
            while (_stage.Numbers.ActiveCount == 0 && frames < 20)
            {
                Draw(1f);
                if (_stage.Numbers.ActiveCount > 0)
                {
                    break;
                }

                // The tick's last frame.
                Draw(2f * HalfTick);
                lastPlace = OnlyArrow().transform.localPosition;
                _stage.Sim.Tick();
                frames++;
            }

            Assert.That(_stage.Numbers.ActiveCount, Is.EqualTo(1), "the hit's number");
            Assert.That(frames, Is.GreaterThan(2), "precondition: a flight");
            Assert.That(Drawn(), Is.Empty, "released on the number's frame");
            // The unit is drawn a tick behind, so at the number it stands where it was when the arrow came.
            Assert.That(_stage.Frame.Units.TryGetViewPosition(rat, out var feet), Is.True);
            float bodyRadius = _stage.Sim.EntityManager.GetComponentData<BodyRadius>(rat).Value;
            Assert.That(Vector2.Distance(lastPlace, feet), Is.LessThanOrEqualTo(bodyRadius), "it reached the target as the number appeared");
        }

        [Test]
        public void TargetDies_ViewReleased()
        {
            var rat = Rat(new float2(6f, 0f));
            Fire(rat);
            Draw(1f);
            Assert.That(Drawn(), Has.Count.EqualTo(1), "precondition");

            _stage.Sim.RequestDamage(rat, 100000);
            _stage.Sim.Tick(2);
            Draw(1f);

            Assert.That(Drawn(), Is.Empty);
        }

        [Test]
        public void OtherLocation_NotDrawn()
        {
            _stage.Sim.Observe(GroupInCellar());

            Fire(Rat(new float2(6f, 0f)));
            Draw(1f);

            Assert.That(OnlyProjectile(), Is.Not.EqualTo(Entity.Null), "precondition: in the air");
            Assert.That(_stage.Frame.Watched.IsLocation, Is.True, "precondition: the cellar");
            Assert.That(Drawn(), Is.Empty);
        }

        /// <summary>Back in its location the arrow is drawn on its way, not from the origin or its shooter.</summary>
        [Test]
        public void WatchedChanges_Released()
        {
            var cellar = GroupInCellar();
            Fire(Rat(new float2(6f, 0f)));
            Draw(1f);
            Assert.That(Drawn(), Has.Count.EqualTo(1), "precondition");

            _stage.Sim.Observe(cellar);
            Draw(1f);
            Assert.That(Drawn(), Is.Empty);

            _stage.Sim.Observe(_stage.Group);
            Draw(1f);
            var now = _stage.Sim.LocalPosition(OnlyProjectile());
            AssertOver(OnlyArrow(), now - new float2(StepLength, 0f), "a step behind its newest place");
            Draw(1f);
            AssertOver(OnlyArrow(), now, "and there at the step's end");
        }

        [Test]
        public void HubWatched_Released()
        {
            Fire(Rat(new float2(6f, 0f)));
            Draw(1f);
            Assert.That(Drawn(), Has.Count.EqualTo(1), "precondition");

            _stage.Sim.Observe(Entity.Null);
            Draw(1f);

            Assert.That(Drawn(), Is.Empty);
        }

        /// <summary>A pooled view shows nothing of the projectile before.</summary>
        [Test]
        public void SkillSprite_Used()
        {
            var expected = _stage.Rig.Assets.ProjectileClip(new ContentId(Shot))!.Frames[0];
            Fire(Rat(new float2(6f, 0f)));
            Draw(1f);
            var arrow = OnlyArrow();
            Assert.That(SpriteOf(arrow).sprite, Is.SameAs(expected));

            _stage.Sim.EntityManager.DestroyEntity(OnlyProjectile());
            Draw(1f);
            Spawn(Unknown, new float2(8.5f, 8.5f));
            Draw(1f);

            Assert.That(OnlyArrow(), Is.SameAs(arrow), "precondition: the pooled view");
            Assert.That(SpriteOf(arrow).sprite == null, Is.True);
        }

        /// <summary>Lightning changes as it flies: its clip from its first frame, round and round, and a pause holds it.</summary>
        [Test]
        public void Clip_LoopsFromTheLaunch()
        {
            var clip = _stage.Rig.Assets.ProjectileClip(new ContentId("spark"))!;
            Assert.That(clip.Frames, Has.Length.GreaterThan(1), "precondition");
            Spawn("spark", new float2(8.5f, 8.5f));
            Draw(0.013f);
            var sprite = SpriteOf(OnlyArrow());
            Assert.That(sprite.sprite, Is.SameAs(clip.Frames[0]));

            Draw(0.5f / clip.FramesPerSecond);
            for (int i = 1; i <= clip.Frames.Length + 1; i++)
            {
                Draw(1f / clip.FramesPerSecond);
                Assert.That(sprite.sprite, Is.SameAs(clip.Frames[i % clip.Frames.Length]), $"frame {i}");
            }

            var held = sprite.sprite;
            Draw(0f);
            Assert.That(sprite.sprite, Is.SameAs(held));
        }

        /// <summary>As the units do: one point on the ground on their layer, however high it flies.</summary>
        [Test]
        public void SortsAtTheGroundUnderIt()
        {
            Fire(Rat(new float2(6f, 0f)));
            Draw(1f);

            var group = OnlyArrow().GetComponent<SortingGroup>();
            Assert.That(group, Is.Not.Null, "the lifted sprite sorts at the root");
            Assert.That(group.sortingLayerName, Is.EqualTo(_stage.Rig.Config.UnitLayer));
            Assert.That(group.sortingOrder, Is.Zero, "as the units' own group");
        }

        [Test]
        public void Sync_Warm_NoAllocation()
        {
            for (int i = 0; i < 10; i++)
            {
                Spawn(Shot, Shooter + new float2(0.5f * i, 1f));
            }

            _stage.Sim.DisableSystem<ProjectileFlightSystem>();
            Draw(1f);
            Draw(HalfTick);

            for (int i = 0; i < 3; i++)
            {
                _stage.Sim.Tick();
                float now = _stage.DrawUpToNumbers(1f);
                Assert.That(() => _arrows.Sync(now), Is.Not.AllocatingGCMemory(), "a new tick");
                now = _stage.DrawUpToNumbers(HalfTick);
                Assert.That(() => _arrows.Sync(now), Is.Not.AllocatingGCMemory(), "a frame within it");
            }

            Assert.That(Drawn(), Has.Count.EqualTo(10));
        }

        [Test]
        public void Dispose_DestroysDrawnAndPooledViewsWithoutErrors()
        {
            Spawn(Shot, new float2(6.5f, 6.5f));
            var second = Spawn(Shot, new float2(7.5f, 6.5f));
            Draw(1f);
            _stage.Sim.EntityManager.DestroyEntity(second);
            Draw(1f);
            Assert.That(Views(), Has.Count.EqualTo(2), "precondition: one drawn, one in the pool");

            _arrows.Dispose();

            LogAssert.NoUnexpectedReceived();
            Assert.That(Views(), Is.Empty);
        }

        [Test]
        public void ViewSync_DoesNotChangeSimulation()
        {
            Assert.That(RunArcher(withViews: true), Is.EqualTo(RunArcher(withViews: false)));
        }

        /// <summary>A hero with a bow on autobattle in the watched field for 600 ticks; the state hash at the end.</summary>
        private ulong RunArcher(bool withViews)
        {
            using var sim = new SimTestWorld(new BowContent().Create(), seed: 3);
            using var rig = new PresentationRig();
            using var frame = new PresentationFrame(sim, rig);
            using var arrows = new ProjectileViews(sim.World, frame.Watched, frame.Projection, frame.Clock, rig.Scene, rig.Config, rig.Assets, rig.SortedSpriteMaterial, rig.Destroyer);
            var hero = sim.Hire("hero", "warrior");
            sim.Equip(hero, BowContent.ShortBow, default(EquipmentLayout).SlotOf(EquipmentSlotKind.MainHand));
            var group = sim.CreateGroup(hero);
            sim.SendGroup(group, "field");
            sim.Observe(group);
            int mostFlying = 0;
            for (int tick = 0; tick < 600; tick++)
            {
                sim.Tick();
                mostFlying = math.max(mostFlying, sim.CountEntitiesWith<Projectile>());
                if (withViews)
                {
                    frame.Observe(tick * 0.1f);
                    arrows.Sync(tick * 0.1f);
                }
            }

            Assert.That(mostFlying, Is.GreaterThan(0), "precondition: it shot");
            return new SimStateHasher().Hash(sim);
        }

        private ContentDefinitions ShotAtOnce()
        {
            var content = new BowContent().Create();
            content.Skills.Find(skill => skill.Key == Shot).ImpactTicks = 0;
            return content;
        }

        private ProjectileViews NewViews(HitNumbersStage stage)
        {
            return new ProjectileViews(stage.Sim.World, stage.Frame.Watched, stage.Frame.Projection, stage.Frame.Clock, stage.Rig.Scene, stage.Rig.Config, stage.Rig.Assets, stage.Rig.SortedSpriteMaterial, stage.Rig.Destroyer);
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one, in the loop's order.</summary>
        private void Draw(float seconds)
        {
            float now = _stage.DrawUpToNumbers(seconds);
            _arrows.Sync(now);
            _stage.Numbers.Sync(now);
        }

        private Entity Rat(float2 fromShooter)
        {
            return _stage.Sim.SpawnEnemy("rat", "field", Shooter + fromShooter);
        }

        /// <summary>Orders the hero's shot and runs the tick it leaves in.</summary>
        private void Fire(Entity target)
        {
            _stage.Sim.OrderSkill(_stage.Hero, Shot, target);
            _stage.Sim.Tick();
            Assert.That(OnlyProjectile(), Is.Not.EqualTo(Entity.Null));
        }

        /// <summary>A projectile of the watched field that stands in the air until a system moves it.</summary>
        private Entity Spawn(string skillKey, float2 localPosition)
        {
            var entityManager = _stage.Sim.EntityManager;
            var projectile = entityManager.CreateEntity(typeof(Projectile), typeof(LocalTransform), typeof(PhysicsVelocity));
            entityManager.SetComponentData(projectile, new Projectile { SkillId = new ContentId(skillKey), LaunchTick = _stage.Sim.CurrentTick });
            entityManager.SetComponentData(projectile, LocalTransform.FromPosition(new float3(_stage.Sim.ToWorld("field", localPosition), 0f)));
            entityManager.AddSharedComponent(projectile, entityManager.GetSharedComponent<LocationId>(_stage.Hero));
            return projectile;
        }

        private Entity GroupInCellar()
        {
            var group = _stage.Sim.CreateGroup(_stage.Sim.Hire("other", "warrior"));
            _stage.Sim.SendGroup(group, "cellar");
            return group;
        }

        private Entity OnlyProjectile()
        {
            using var query = _stage.Sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
            using var projectiles = query.ToEntityArray(Allocator.Temp);
            Assert.That(projectiles.Length, Is.EqualTo(1), "one projectile in the air");
            return projectiles[0];
        }

        private List<GameObject> Views()
        {
            var views = new List<GameObject>();
            foreach (Transform child in _stage.Rig.Scene.ViewRoot)
            {
                if (child.name == "Projectile")
                {
                    views.Add(child.gameObject);
                }
            }

            return views;
        }

        private List<GameObject> Drawn()
        {
            return Views().FindAll(view => view.activeSelf);
        }

        private GameObject OnlyArrow()
        {
            var drawn = Drawn();
            Assert.That(drawn, Has.Count.EqualTo(1), "one arrow drawn");
            return drawn[0];
        }

        private SpriteRenderer SpriteOf(GameObject arrow)
        {
            return arrow.GetComponentInChildren<SpriteRenderer>();
        }

        private void AssertOver(GameObject arrow, float2 localPosition, string because)
        {
            var expected = _stage.Frame.Projection.ToView(localPosition);
            Assert.That(Vector3.Distance(arrow.transform.localPosition, expected), Is.LessThan(1e-3f), $"{because}: at {arrow.transform.localPosition}, expected {expected}");
        }

        private void AssertPoints(Vector2 way, string because)
        {
            var points = (Vector2)SpriteOf(OnlyArrow()).transform.right;
            Assert.That(Vector2.Angle(points, way), Is.LessThan(0.1f), $"{because}: {points}, expected {way.normalized}");
        }
    }
}
