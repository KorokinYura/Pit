using System;
using NUnit.Framework;
using Pit.Presentation.Units;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>The spell that grows in front of its caster, with the shipped Fireball's and Spark's clips on skills the hero casts at a rat below it.</summary>
    public sealed class UnitCastsTests
    {
        /// <summary>What ends a cast.</summary>
        public enum End
        {
            Thrown,
            Stunned,
            Pushed,
            Ordered,
            Dead,
            OffTheScreen,
        }

        // TestConfig runs 10 ticks per second.
        private const float TickSeconds = 0.1f;
        private const uint CastTicks = 10;

        private readonly ContentId _fireball = new ContentId(MageContent.Fireball);
        private readonly ContentId _spark = new ContentId(MageContent.Spark);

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
            content.Skills.Add(new SkillDefinition { Key = MageContent.Fireball, Target = SkillTarget.Enemy, Range = 6f, CooldownTicks = 20, DamagePercent = 100, Kind = SkillKind.Magic });
            _sim = new SimTestWorld(content);
            _sim.DisableDecisions();
            _sim.DisableSystem<EnemySpawnSystem>();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            _rat = _sim.SpawnEnemy("rat", "field", new float2(8.5f, 6.5f));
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

        /// <summary>The frame goes by the share of the cast that has passed, however long the cast speed makes it.</summary>
        [Test]
        public void Frame_ByTheShareOfTheCast([Values(CastTicks, 2 * CastTicks)] uint castTicks)
        {
            var clip = _rig.Assets.CastClip(_fireball)!;
            StartCast(_fireball, castTicks);
            Draw(1f);
            Assert.That(Shown(), Is.SameAs(clip[0]), "the start");

            // A hair past the tick, off the frames' edges.
            _sim.Tick((int)castTicks / 2);
            Draw(castTicks / 2f * TickSeconds + 0.001f);
            Assert.That(Shown(), Is.SameAs(clip[clip.Length / 2]), "the middle");

            _sim.Tick((int)castTicks / 2 - 1);
            Draw(castTicks / 2f * TickSeconds - 0.002f);
            Assert.That(Shown(), Is.SameAs(clip[clip.Length - 1]), "the end");
        }

        [Test]
        public void Placed_InFrontOfTheCaster_OverItsLayers_Mirrored([Values] bool isLeft)
        {
            if (isLeft)
            {
                _sim.Teleport(_rat, new float2(4.5f, 6.5f));
            }

            StartCast(_spark, CastTicks);
            Draw(1f);

            var view = ViewOf(_hero);
            var spell = view.CastRenderer!;
            var offset = _rig.Config.CastOffset;
            var fromFeet = (Vector2)(spell.transform.position - view.Root.transform.position);
            Assert.That(Vector2.Distance(fromFeet, new Vector2(isLeft ? -offset.x : offset.x, offset.y)), Is.LessThan(1e-4f));
            Assert.That(spell.transform.lossyScale.x, Is.EqualTo(isLeft ? -1f : 1f), "drawn facing as its caster");
            foreach (var layer in view.Renderers)
            {
                Assert.That(spell.sortingLayerID, Is.EqualTo(layer.sortingLayerID));
                Assert.That(spell.sortingOrder, Is.GreaterThan(layer.sortingOrder));
            }

            Assert.That(spell.sharedMaterial, Is.SameAs(_rig.SortedSpriteMaterial.Material));
            _rig.Assets.TryGetSkill(_spark, out var skill);
            Assert.That(Shown(), Is.SameAs(skill!.CastClip[0]));
        }

        [Test]
        public void Ended_Gone([Values] End end)
        {
            StartCast(_fireball, CastTicks);
            Draw(1f);
            var view = ViewOf(_hero);
            var spell = view.CastRenderer!;
            Assert.That(spell.enabled, Is.True, "precondition");

            Finish(end);
            Draw(0.01f);

            Assert.That(spell.enabled, Is.False);
            Assert.That(view.CastClip, Is.Null);
        }

        /// <summary>Whoever takes the view of a caster that died in a tick no frame saw shows nothing of its spell.</summary>
        [Test]
        public void PooledView_NothingLeft()
        {
            StartCast(_fireball, CastTicks, _rat, _hero);
            Draw(1f);
            var pooled = ViewOf(_rat);
            Assert.That(pooled.CastRenderer!.enabled, Is.True, "precondition");
            _sim.RequestDamage(_rat, 1000);
            _sim.Tick(2);
            Draw(1f);

            var other = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 4.5f));
            _sim.Tick();
            Draw(1f);

            Assert.That(ViewOf(other), Is.SameAs(pooled), "precondition: the newcomer took the pooled view");
            Assert.That(pooled.CastRenderer!.enabled, Is.False);
        }

        /// <summary>A target that falls leaves the swing without one; the spell goes on to where it was.</summary>
        [Test]
        public void TargetGone_CastGoesOn()
        {
            var clip = _rig.Assets.CastClip(_fireball)!;
            StartCast(_fireball, CastTicks);
            Draw(1f);

            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            swing.Target = Entity.Null;
            _sim.EntityManager.SetComponentData(_hero, swing);
            _sim.Tick((int)CastTicks / 2);
            Assert.That(_sim.EntityManager.IsComponentEnabled<Swing>(_hero), Is.True, "precondition: it still casts");
            Draw(CastTicks / 2f * TickSeconds + 0.001f);

            Assert.That(Shown(), Is.SameAs(clip[clip.Length / 2]));
        }

        /// <summary>A caster first drawn in the middle of its cast holds the spell as far as it has grown.</summary>
        [Test]
        public void FirstDrawnInTheMiddle_AsFarAsItHasGrown()
        {
            var clip = _rig.Assets.CastClip(_fireball)!;
            StartCast(_fireball, CastTicks);
            _sim.Tick((int)CastTicks / 2);
            Draw(1f);

            Assert.That(Shown(), Is.SameAs(clip[clip.Length / 2]));
        }

        /// <summary>A blow has no spell; nor has a use's later hit, whose spell has already left.</summary>
        [Test]
        public void NoClipOrALaterHit_None([Values] bool isLaterHit)
        {
            StartCast(_fireball, CastTicks);
            Draw(1f);
            Assert.That(ViewOf(_hero).CastRenderer!.enabled, Is.True, "precondition");

            StartCast(isLaterHit ? _fireball : new ContentId("slash"), CastTicks, hitIndex: isLaterHit ? 1 : 0);
            Draw(1f);

            Assert.That(ViewOf(_hero).CastRenderer!.enabled, Is.False);
        }

        [Test]
        public void Paused_Stands_NoAllocation()
        {
            StartCast(_fireball, CastTicks);
            Draw(1f);
            Draw(0.35f);
            var shown = Shown();

            Draw(0f);

            Assert.That(Shown(), Is.SameAs(shown));
            _now += 0.2f;
            _frame.Observe(_now);
            Assert.That(() => _frame.Sync(_now), Is.Not.AllocatingGCMemory());
            Assert.That(Shown(), Is.Not.SameAs(shown), "precondition: it grew");
        }

        private void Finish(End end)
        {
            switch (end)
            {
                case End.Thrown:
                    _sim.Tick((int)CastTicks);
                    break;
                case End.Stunned:
                    _sim.LandEffect(_hero, StunContent.Stunned);
                    break;
                case End.Pushed:
                    _sim.Queue(new PushRequest { Target = _hero, Direction = new float2(0f, -1f), Distance = 2f });
                    _sim.Tick();
                    break;
                case End.Ordered:
                    _sim.OrderManualMove(_hero, _sim.LocalPosition(_hero) + new float2(5f, 0f));
                    _sim.Tick();
                    break;
                case End.Dead:
                    _sim.RequestDamage(_hero, 100000);
                    _sim.Tick();
                    break;
                case End.OffTheScreen:
                    _sim.Observe(Entity.Null);
                    _sim.Tick();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(end), end, null);
            }
        }

        private void StartCast(ContentId skill, uint ticks, int hitIndex = 0) => StartCast(skill, ticks, _hero, _rat, hitIndex);

        /// <summary>A new tick in which a unit started a cast, as SkillExecutionSystem starts one; not drawn yet.</summary>
        private void StartCast(ContentId skill, uint ticks, Entity user, Entity target, int hitIndex = 0)
        {
            if (user == _hero)
            {
                _sim.SetControlMode(_hero, ControlMode.Manual);
            }

            _sim.Tick();
            uint tick = _sim.CurrentTick;
            _sim.EntityManager.SetComponentData(user, new Swing { SkillId = skill, Target = target, Level = 1, StartTick = tick, ImpactTick = tick + ticks, HitIndex = hitIndex });
            _sim.EntityManager.SetComponentEnabled<Swing>(user, true);
        }

        /// <summary>What grows in front of the hero now.</summary>
        private Sprite Shown()
        {
            var spell = ViewOf(_hero).CastRenderer;
            Assert.That(spell != null && spell.enabled, Is.True, "a spell is shown");
            return spell!.sprite;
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
