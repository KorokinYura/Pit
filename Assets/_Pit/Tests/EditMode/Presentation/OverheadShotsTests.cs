using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Projectiles;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The spikes that wait over a mage's head, with the shipped clips: 8 frames at 20 a second, so each grows for 4 ticks.</summary>
    public sealed class OverheadShotsTests
    {
        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        private const string Field = "field";

        private readonly ContentId _spikes = new ContentId(MageContent.IceSpikesEffect);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private Entity _hero;
        private Entity _rat;
        private float _now;

        [SetUp]
        public void CreateWorld()
        {
            _now = 100f;
            var content = new StunContent().Add(new TestContent().Create());
            var shipped = new ShippedContent().Create();
            content.Effects.Add(shipped.Effects.Find(effect => effect.Key == MageContent.IceSpikesEffect));
            content.Skills.Add(shipped.Skills.Find(skill => skill.Key == MageContent.IceSpike));
            _sim = new SimTestWorld(content, decisions: false, enemyDecisions: false);
            _sim.DisableSystem<EnemySpawnSystem>();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, Field);
            _sim.Observe(group);
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            _rat = _sim.SpawnEnemy("rat", Field, new float2(9.5f, 6.5f));
            _sim.EntityManager.SetHealth(_rat, 1_000_000);
            _sim.Tick();
            Draw(1f);
        }

        [TearDown]
        public void DisposeWorld()
        {
            // Only what SetUp got to build before a throw.
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void EffectLands_TheyGrow_ThenStay()
        {
            var shots = _rig.Assets.WaitingShots(_spikes)!;
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            Draw(TickSeconds);
            Assert.That(Shown(), Is.EqualTo(shots.Select(shot => shot.Clip.Frames[0])));

            Draw(0.21f);
            Assert.That(Shown(), Is.EqualTo(shots.Select(shot => shot.Clip.Frames[4])));

            Draw(5f);
            Assert.That(Shown(), Is.EqualTo(shots.Select(shot => shot.Clip.Frames[^1])));
        }

        /// <summary>Over the head where the content says, among what the unit is drawn of, whichever way it looks.</summary>
        [Test]
        public void Placed_OverTheHead_NeverMirrored()
        {
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            _sim.OrderMove(_hero, new float2(4.5f, 8.5f));
            _sim.Tick(3);
            Draw(1f);
            var view = ViewOf(_hero);
            Assert.That(view.Layers.localScale.x, Is.EqualTo(-1f), "precondition: it walks to the left");

            var shots = _rig.Assets.WaitingShots(_spikes)!;
            for (int i = 0; i < shots.Length; i++)
            {
                var renderer = view.OverheadShots[i].Renderer;
                Assert.That(Vector2.Distance(renderer.transform.position - view.Root.transform.position, shots[i].Offset), Is.LessThan(1e-4f));
                Assert.That(renderer.transform.lossyScale.x, Is.EqualTo(1f));
                Assert.That((renderer.sortingLayerID, renderer.sharedMaterial), Is.EqualTo((view.Body.sortingLayerID, _rig.SortedSpriteMaterial.Material)));
                Assert.That(view.Renderers.Select(layer => layer.sortingOrder), Is.All.LessThan(renderer.sortingOrder));
            }
        }

        /// <summary>One that flies is not over the head; it has grown again by the tick it may leave in.</summary>
        [Test]
        public void Launched_Gone_BackAsItGrows()
        {
            var clip = _rig.Assets.WaitingShots(_spikes)![0].Clip;
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            _sim.Tick(5);
            Draw(1f);
            _sim.EntityManager.SetComponentData(_rat, new EnemyTarget { Value = _hero });
            _sim.Tick();
            Draw(TickSeconds);
            Assert.That(_sim.EntityManager.GetBuffer<AwayShot>(_hero).Length, Is.EqualTo(1), "precondition");
            Assert.That(Shown().Select(sprite => sprite != null), Is.EqualTo(new[] { false, true, true }));

            // Nobody to fly at: the spikes stay once they are back.
            _sim.EntityManager.SetComponentData(_rat, default(EnemyTarget));
            for (int tick = 1; tick < 26; tick++)
            {
                _sim.Tick();
                Draw(TickSeconds);
                Assert.That(Shown()[0] == null, Is.True, $"{tick} ticks after it left");
            }

            _sim.Tick(2);
            Draw(2f * TickSeconds + 0.01f);
            Assert.That(Shown()[0], Is.SameAs(clip.Frames[2]));
            _sim.Tick(3);
            Draw(3f * TickSeconds);
            Assert.That(Shown(), Is.EqualTo(_rig.Assets.WaitingShots(_spikes)!.Select(shot => shot.Clip.Frames[^1])));
        }

        /// <summary>The spike in the air is the one that hung there: from its place over the head straight to where any shot arrives.</summary>
        [Test]
        public void Launched_FliesFromWhereItHung()
        {
            using var projectiles = NewProjectiles();
            var resting = _rig.Assets.WaitingShots(_spikes)![0].Offset;
            var hands = new Vector2(0f, _rig.Config.ProjectileHeight);
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            _sim.Tick(5);
            Draw(1f);
            _sim.EntityManager.SetComponentData(_rat, new EnemyTarget { Value = _hero });
            _sim.Tick();
            Draw(TickSeconds);
            projectiles.Sync(_now);
            var flying = OnlyFlying();
            Assert.That(Vector2.Distance(flying.position, (Vector2)ViewOf(_hero).Root.transform.position + resting), Is.LessThan(1e-3f), "its first frame");

            float lift = Vector2.Distance(resting, hands);
            int frames = 0;
            while (AreFlying())
            {
                // The tick's first frame stands where the last one ended.
                Draw(0f);
                Draw(TickSeconds / 2f);
                projectiles.Sync(_now);
                var way = (Vector2)flying.position;
                float left = Vector2.Distance(flying.localPosition, hands);
                Assert.That(left, Is.LessThan(lift), $"frame {++frames}: nearer to its own path");
                Assert.That(frames, Is.LessThan(20), "it arrives");
                lift = left;
                Draw(TickSeconds / 2f);
                projectiles.Sync(_now);
                lift = Vector2.Distance(flying.localPosition, hands);
                Assert.That(Vector2.Angle(flying.right, (Vector2)flying.position - way), Is.LessThan(1f), "it points where it goes");
                // No second one leaves.
                _sim.EntityManager.SetComponentData(_rat, default(EnemyTarget));
                _sim.Tick();
            }

            Assert.That(frames, Is.GreaterThan(1), "precondition: a flight");
            Assert.That(lift, Is.LessThan(0.05f), "it ends on the path of any shot");
        }

        /// <summary>A shot of the mage's own that leaves in the same tick, and any that takes the view after a spike, flies at the hands' height.</summary>
        [Test]
        public void OtherShot_OfTheTickOfASpike_AtTheHands()
        {
            using var projectiles = NewProjectiles();
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            _sim.EntityManager.GetBuffer<AwayShot>(_hero).Add(new AwayShot { EffectId = _spikes, LaunchTick = _sim.CurrentTick, BackTick = _sim.CurrentTick + 30 });
            var spike = Launch(MageContent.IceSpike);
            projectiles.Sync(_now);
            Assert.That(OnlyFlying().localPosition.y, Is.GreaterThan(_rig.Config.ProjectileHeight), "precondition: a spike");
            _sim.EntityManager.DestroyEntity(spike);
            projectiles.Sync(_now);

            Launch(MageContent.Spark);
            projectiles.Sync(_now);

            Assert.That(OnlyFlying().localPosition, Is.EqualTo(new Vector3(0f, _rig.Config.ProjectileHeight, 0f)));
        }

        /// <summary>Cast anew, those that wait don't grow a second time.</summary>
        [Test]
        public void Refreshed_NoneGrowsAnew()
        {
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            Draw(1f);
            Draw(1f);
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            Draw(TickSeconds);

            Assert.That(Shown(), Is.EqualTo(_rig.Assets.WaitingShots(_spikes)!.Select(shot => shot.Clip.Frames[^1])));
        }

        /// <summary>The world may be a tick ahead of the clock the frame saw.</summary>
        [Test]
        public void EffectAheadOfTheClock_WaitsForIt()
        {
            _sim.Tick();
            _now += TickSeconds;
            _frame.Observe(_now);
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            Assert.That(() => _frame.Sync(_now), Throws.Nothing);
            Assert.That(ViewOf(_hero).OverheadShots.All(shot => shot.Sprite == null), Is.True);

            Draw(TickSeconds);
            Assert.That(Shown().All(sprite => sprite != null), Is.True);
        }

        [Test]
        public void EffectOver_OrHolderGone_Gone([Values] bool isDead)
        {
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            Draw(1f);
            var view = ViewOf(_hero);
            Assert.That(view.OverheadShots.All(shot => shot.Renderer.enabled), Is.True, "precondition");

            if (isDead)
            {
                _sim.RequestDamage(_hero, 100_000);
            }
            else
            {
                _sim.EntityManager.GetBuffer<Pit.Sim.Units.ActiveEffect>(_hero).Clear();
            }

            _sim.Tick();
            Draw(TickSeconds);

            Assert.That(view.OverheadShots.Any(shot => shot.Renderer.enabled), Is.False);
            Assert.That(view.WaitingShots, Is.Null);
        }

        [Test]
        public void Growing_NoAllocation()
        {
            _sim.LandEffect(_hero, MageContent.IceSpikesEffect);
            Draw(TickSeconds);
            Draw(0.06f);
            var before = Shown();
            _now += 0.06f;
            _frame.Observe(_now);

            Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());

            Assert.That(Shown()[0], Is.Not.SameAs(before[0]), "precondition: they grew");
        }

        private ProjectileViews NewProjectiles()
        {
            return new ProjectileViews(_sim.World, _frame.Watched, _frame.Projection, _frame.Clock, _rig.Scene, _rig.Config, _rig.Assets, _rig.SortedSpriteMaterial, _rig.Destroyer);
        }

        /// <summary>A shot of the hero's at the rat that left in this tick.</summary>
        private Entity Launch(string skill)
        {
            var entities = _sim.EntityManager;
            var shot = new Projectile { SkillId = new ContentId(skill), Source = _hero, Target = _rat, TargetPlace = entities.GetComponentData<LocalTransform>(_rat).Position.xy, LaunchTick = _sim.CurrentTick };
            return new HandMadeShots(entities).Launch(shot, entities.GetComponentData<LocalTransform>(_hero).Position, entities.GetSharedComponent<LocationId>(_hero));
        }

        private bool AreFlying()
        {
            using var query = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadOnly<Projectile>());
            return !query.IsEmpty;
        }

        /// <summary>The sprite of the one projectile drawn.</summary>
        private Transform OnlyFlying()
        {
            return _rig.Scene.ViewRoot.Cast<Transform>().Single(child => child.name == "Projectile" && child.gameObject.activeSelf).GetComponentInChildren<SpriteRenderer>().transform;
        }

        /// <summary>What each place over the hero's head shows; null for none.</summary>
        private Sprite?[] Shown()
        {
            return ViewOf(_hero).OverheadShots.Select(shot => shot.Renderer.enabled ? shot.Renderer.sprite : null).ToArray();
        }

        private UnitView ViewOf(Entity unit)
        {
            Assert.That(_frame.Units.TryGetView(unit, out var view), Is.True, $"{unit} has a view");
            return view!;
        }

        /// <summary>A frame <paramref name="seconds"/> after the last one.</summary>
        private void Draw(float seconds)
        {
            _now += seconds;
            _frame.Observe(_now);
            _frame.Sync(_now);
        }
    }
}
