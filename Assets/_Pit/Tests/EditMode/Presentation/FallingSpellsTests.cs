using System.Linq;
using NUnit.Framework;
using Pit.Commands;
using Pit.ContentAssets;
using Pit.Presentation.Spells;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// The circle under a cast whose area falls from above and what falls on it, with the shipped Meteor's clips on a skill the
    /// hero really casts at a rat. A tick lasts 0.1 s; a frame is drawn a given time after the newest tick's start.
    /// </summary>
    public sealed class FallingSpellsTests
    {
        private const float TickSeconds = 0.1f;
        private const int CastTicks = 30;
        /// <summary>Past the edge between two frames of a clip.</summary>
        private const float Hair = 0.001f;
        private const string Jab = "jab";

        private static readonly float2 There = new float2(9.5f, 6.5f);

        private readonly ContentId _meteor = new ContentId(MageContent.Meteor);

        private SimTestWorld _sim = null!;
        private PresentationRig _rig = null!;
        private PresentationFrame _frame = null!;
        private LoadStatus _load = null!;
        private FallingSpells _spells = null!;
        private Entity _hero;
        private Entity _rat;

        private Sprite[] CircleClip => _rig.Assets.CastCircle(_meteor)!;

        private SpriteClip FallClip => _rig.Assets.FallClip(_meteor)!;

        private float FallSeconds => FallClip.Frames.Length / FallClip.FramesPerSecond;

        [SetUp]
        public void CreateWorld()
        {
            var content = new StunContent().Add(new TestContent().Create());
            content.Skills.Add(new SkillDefinition { Key = MageContent.Meteor, Target = SkillTarget.Enemy, Range = 6f, AreaRadius = 2f, ImpactTicks = CastTicks, CooldownTicks = 1, DamagePercent = 100, Kind = SkillKind.Magic });
            content.Skills.Add(new SkillDefinition { Key = Jab, Target = SkillTarget.Enemy, Range = 6f, ImpactTicks = CastTicks, CooldownTicks = 1, DamagePercent = 100 });
            _sim = new SimTestWorld(content);
            _sim.DisableDecisions();
            _sim.DisableSystem<EnemySpawnSystem>();
            _rig = new PresentationRig();
            _frame = new PresentationFrame(_sim, _rig);
            _load = new LoadStatus();
            _spells = new FallingSpells(_sim.World, _frame.Watched, _frame.Projection, _frame.Clock, _rig.Scene, _rig.Config, _rig.Assets, _rig.SortedSpriteMaterial, _load, _rig.Destroyer);
            _hero = _sim.Hire("hero", "warrior");
            var group = _sim.CreateGroup(_hero);
            _sim.SendGroup(group, "field");
            _sim.Observe(group);
            _sim.SetControlMode(_hero, ControlMode.Manual);
            _sim.Teleport(_hero, new float2(6.5f, 6.5f));
            _rat = _sim.SpawnEnemy("rat", "field", There);
            _sim.Tick();
            Draw();
        }

        [TearDown]
        public void DisposeWorld()
        {
            // Only what SetUp got to build before a throw.
            _spells?.Dispose();
            _frame?.Dispose();
            _rig?.Dispose();
            _sim?.Dispose();
            _spells = null!;
            _frame = null!;
            _rig = null!;
            _sim = null!;
        }

        [Test]
        public void Circle_UnderTheTarget_ByTheShareOfTheCast()
        {
            Assert.That(_spells.Count, Is.Zero, "precondition: nobody casts");
            CastAt(_rat);
            Draw();
            var view = Shown();
            Assert.That(view.Circle.sprite, Is.SameAs(CircleClip[0]), "the start");
            AssertAt(view, There);

            _sim.Tick(CastTicks / 2);
            Draw(Hair);
            Assert.That(view.Circle.sprite, Is.SameAs(CircleClip[CircleClip.Length / 2]), "the middle");

            _sim.Tick(CastTicks / 2 - 1);
            Draw(TickSeconds - Hair);
            Assert.That(view.Circle.sprite, Is.SameAs(CircleClip[^1]), "the end");
        }

        /// <summary>It lies on the ground, as a burst's scorch does; what falls stands among the units by the place it falls on.</summary>
        [Test]
        public void Layers_OnTheGround_AndAmongTheUnits()
        {
            CastAt(_rat);
            Draw();

            var view = Shown();
            Assert.That((view.Circle.sortingLayerName, view.Circle.sortingOrder), Is.EqualTo((_rig.Config.GroundLayer, _rig.Config.AimOrder)));
            Assert.That(view.Circle.sharedMaterial, Is.SameAs(_rig.Config.GroundAreaMaterial));
            Assert.That((view.Fall.sortingLayerName, view.Fall.sortingOrder, view.Fall.spriteSortPoint), Is.EqualTo((_rig.Config.UnitLayer, 0, SpriteSortPoint.Pivot)));
            Assert.That(view.Fall.sharedMaterial, Is.SameAs(_rig.SortedSpriteMaterial.Material));
        }

        /// <summary>It glides between two ticks as its target does.</summary>
        [Test]
        public void TargetWalks_CircleFollows()
        {
            CastAt(_rat);
            Draw();
            _sim.Teleport(_rat, There + new float2(1f, 0f));
            // A target's move of a tick may reach the cast a tick later.
            TickUntilAimedAt(There + new float2(1f, 0f));

            Draw();
            AssertAt(Shown(), There);
            Draw(TickSeconds / 2f);
            AssertAt(Shown(), There + new float2(0.5f, 0f));
            Draw(TickSeconds);
            AssertAt(Shown(), There + new float2(1f, 0f));
        }

        [Test]
        public void TargetDies_StaysWhereItWas()
        {
            CastAt(_rat);
            Draw();

            _sim.RequestDamage(_rat, 100000);
            _sim.Tick(2);
            Draw(Hair);

            Assert.That(_sim.EntityManager.Exists(_rat), Is.False, "precondition: dead");
            AssertAt(Shown(), There);
        }

        [Test]
        public void AimedByHand_AtThePlace()
        {
            var place = new float2(8.5f, 8.5f);
            Cast(_meteor, new ActionIntent { SkillId = _meteor, Aim = new SkillAim { Kind = AimKind.Place, Place = _sim.ToWorld("field", place) } });
            Draw();
            AssertAt(Shown(), place);

            _sim.Tick(CastTicks / 2);
            Draw(Hair);

            AssertAt(Shown(), place);
        }

        /// <summary>
        /// Nothing falls before the clip's own time to the impact is left; its last frame is the last one before the hit, and the
        /// frame that first sees the area land sees neither it nor the circle, at the place where both just were.
        /// </summary>
        [Test]
        public void Fall_InTheLastMoments_OverAtTheImpact()
        {
            CastAt(_rat);
            var landing = There + new float2(0.5f, 0.5f);
            _sim.Teleport(_rat, landing);
            Draw();
            var view = Shown();
            float fromLastTick = CastTicks * TickSeconds - FallSeconds;
            int ticks = Mathf.FloorToInt(fromLastTick / TickSeconds);
            _sim.Tick(ticks);
            Draw(fromLastTick - ticks * TickSeconds - 2f * Hair);
            Assert.That(view.Fall.enabled, Is.False, "not yet");
            Draw(fromLastTick - ticks * TickSeconds + 2f * Hair);
            Assert.That((view.Fall.enabled, view.Fall.sprite), Is.EqualTo((true, FallClip.Frames[0])));

            _sim.Tick(CastTicks - 1 - ticks);
            Draw(TickSeconds - Hair);
            Assert.That(view.Fall.sprite, Is.SameAs(FallClip.Frames[^1]));
            AssertAt(view, landing);
            // A frame that comes late shows no more than the last one.
            Draw(2f * TickSeconds);
            Assert.That(view.Fall.sprite, Is.SameAs(FallClip.Frames[^1]));

            _sim.Tick();
            Draw();
            var area = _sim.Events<AreaHitEvent>().Single();
            Assert.That(math.distance(area.Position, _sim.ToWorld("field", landing)), Is.LessThan(0.01f));
            AssertGone(view);
        }

        /// <summary>A cast made shorter than the fall begins in the middle of it, and still ends with it.</summary>
        [Test]
        public void CastShorterThanTheFall_ShowsItsEnd()
        {
            const int shortTicks = 3;
            CastAt(_rat);
            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            swing.ImpactTick = swing.StartTick + shortTicks;
            _sim.EntityManager.SetComponentData(_hero, swing);
            Draw();
            Draw(Hair);
            var view = Shown();
            int missed = Mathf.FloorToInt((FallSeconds - shortTicks * TickSeconds) * FallClip.FramesPerSecond + 0.01f);
            Assert.That(missed, Is.GreaterThan(0), "precondition");
            Assert.That((view.Fall.enabled, view.Fall.sprite), Is.EqualTo((true, FallClip.Frames[missed])));

            _sim.Tick(shortTicks - 1);
            Draw(TickSeconds - Hair);

            Assert.That(view.Fall.sprite, Is.SameAs(FallClip.Frames[^1]));
        }

        /// <summary>Broken off while the rock falls, or over: both go in the first frame after.</summary>
        [Test]
        public void Ended_Gone([Values] CastEnd end)
        {
            CastAt(_rat);
            _sim.Tick(CastTicks - 2);
            Draw(Hair);
            var view = Shown();
            Assert.That(view.Fall.enabled, Is.True, "precondition: it falls");

            new CastEnds(_sim).Finish(_hero, end, ticksLeft: 2);
            Draw();

            AssertGone(view);
        }

        [Test]
        public void MoveOrder_FallsOn()
        {
            CastAt(_rat);
            _sim.Tick(CastTicks - 3);
            _sim.OrderManualMove(_hero, _sim.LocalPosition(_hero) + new float2(-5f, 0f));
            Draw(Hair);
            var view = Shown();
            Assert.That(view.Fall.enabled, Is.True);

            _sim.Tick();
            Draw(TickSeconds - Hair);

            Assert.That((view.Circle.enabled, view.Fall.sprite), Is.EqualTo((true, FallClip.Frames[^1])), "to its end");
        }

        /// <summary>The next cast takes the pooled view, which shows nothing of the last one's fall.</summary>
        [Test]
        public void NextCast_StartsAnew([Values] bool isEndSeen)
        {
            CastAt(_rat);
            _sim.Tick(CastTicks - 2);
            Draw(Hair);
            var view = Shown();
            Assert.That(view.Fall.enabled, Is.True, "precondition: it falls");

            _sim.Tick(3);
            if (isEndSeen)
            {
                Draw();
                AssertGone(view);
            }

            var elsewhere = _sim.SpawnEnemy("rat", "field", new float2(6.5f, 9.5f));
            CastAt(elsewhere);
            Draw();

            Assert.That(Shown(), Is.SameAs(view), "precondition: the same view");
            Assert.That(view.Circle.sprite, Is.SameAs(CircleClip[0]));
            Assert.That(view.Fall.enabled, Is.False);
            AssertAt(view, new float2(6.5f, 9.5f));
        }

        [Test]
        public void FirstDrawnInTheMiddle_AsFarAsItIs()
        {
            CastAt(_rat);
            _sim.Tick(CastTicks - 2);
            Draw(Hair);

            var view = Shown();
            Assert.That(view.Circle.sprite, Is.SameAs(CircleClip[CircleClip.Length * (CastTicks - 2) / CastTicks]));
            Assert.That(view.Fall.enabled, Is.True);
        }

        /// <summary>A swing written ahead of the newest tick isn't drawn before it begins, and then as any other.</summary>
        [Test]
        public void SwingBeginsWithTheNextTick_DrawnFromThere()
        {
            CastAt(_rat);
            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            swing.StartTick++;
            swing.ImpactTick++;
            _sim.EntityManager.SetComponentData(_hero, swing);
            Draw();
            Assert.That(_spells.Count, Is.Zero, "not yet");

            _sim.Tick();
            Draw(Hair);
            Assert.That(Shown().Circle.sprite, Is.SameAs(CircleClip[0]));
            Assert.That(Shown().Fall.enabled, Is.False);

            _sim.Tick(CastTicks - 1);
            Draw(TickSeconds - Hair);
            Assert.That((Shown().Circle.sprite, Shown().Fall.sprite), Is.EqualTo((CircleClip[^1], FallClip.Frames[^1])));
        }

        /// <summary>The swings change only in ticks: the frames between them play what was read, and read nothing.</summary>
        [Test]
        public void BetweenTicks_PlaysOn_ReadsNothing()
        {
            CastAt(_rat);
            _sim.Tick(CastTicks - 4);
            Draw(Hair);
            var fall = Shown().Fall.sprite;

            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, false);
            Draw(TickSeconds - Hair);
            Assert.That(Shown().Fall.sprite, Is.Not.SameAs(fall), "it plays on");

            var view = Shown();
            _sim.Tick();
            Draw();
            AssertGone(view);
        }

        /// <summary>The save's load replaces the world and may leave the tick's number as it was.</summary>
        [Test]
        public void LoadDone_ReadAgainInTheSameTick()
        {
            CastAt(_rat);
            Draw();
            var view = Shown();

            _sim.EntityManager.SetComponentEnabled<Swing>(_hero, false);
            _load.Finish(false, true);
            Draw(Hair);

            AssertGone(view);
        }

        /// <summary>The watched location changes between two ticks too.</summary>
        [Test]
        public void HubWatched_GoneAtOnce()
        {
            CastAt(_rat);
            Draw();
            var view = Shown();

            using var observed = _sim.EntityManager.CreateEntityQuery(ComponentType.ReadWrite<ObservedGroup>());
            observed.SetSingleton(new ObservedGroup());
            Draw(Hair);

            AssertGone(view);
        }

        [Test]
        public void SkillWithoutTheClips_NoView()
        {
            var jab = new ContentId(Jab);
            Cast(jab, new ActionIntent { SkillId = jab, Target = _rat });
            Draw();

            Assert.That(_spells.Count, Is.Zero);
        }

        [Test]
        public void Paused_Stands_NoAllocation()
        {
            CastAt(_rat);
            _sim.Tick(CastTicks - 4);
            Draw(Hair);
            var view = Shown();
            var (circle, fall) = (view.Circle.sprite, view.Fall.sprite);

            Draw(Hair);
            Assert.That((view.Circle.sprite, view.Fall.sprite), Is.EqualTo((circle, fall)));

            _sim.Tick(2);
            float now = Now(Hair);
            _frame.Observe(now);
            Assert.That(() => _spells.Sync(now), Is.Not.AllocatingGCMemory());
            Assert.That(view.Fall.sprite, Is.Not.SameAs(fall), "precondition: it moved on");
        }

        private void CastAt(Entity target) => Cast(_meteor, new ActionIntent { SkillId = _meteor, Target = target });

        /// <summary>The hero starts the use in the next tick; not drawn yet.</summary>
        private void Cast(ContentId skill, ActionIntent intent)
        {
            _sim.EntityManager.SetComponentData(_hero, intent);
            _sim.EntityManager.SetComponentEnabled<ActionIntent>(_hero, true);
            _sim.Tick();
            var swing = _sim.EntityManager.GetComponentData<Swing>(_hero);
            Assert.That((_sim.EntityManager.IsComponentEnabled<Swing>(_hero), swing.SkillId, swing.StartTick, swing.ImpactTick), Is.EqualTo((true, skill, _sim.CurrentTick, _sim.CurrentTick + CastTicks)), "precondition: it casts");
        }

        /// <summary>Ticks, each drawn at its end, until the newest one, not drawn yet, brings the cast's place here.</summary>
        private void TickUntilAimedAt(float2 place)
        {
            for (int i = 0; i < 3; i++)
            {
                _sim.Tick();
                if (math.distance(_sim.EntityManager.GetComponentData<Swing>(_hero).Aim.Place, _sim.ToWorld("field", place)) < 0.01f)
                {
                    return;
                }

                Draw(TickSeconds);
            }

            Assert.Fail("precondition: the cast follows its target");
        }

        private FallingSpellView Shown()
        {
            Assert.That(_spells.TryGetView(_hero, out var view), Is.True, "the hero's cast is drawn");
            Assert.That((view.Root.activeSelf, view.Circle.enabled), Is.EqualTo((true, true)));
            return view;
        }

        private void AssertGone(FallingSpellView view)
        {
            Assert.That(_spells.Count, Is.Zero);
            Assert.That(view.Root.activeSelf, Is.False);
        }

        private void AssertAt(FallingSpellView view, float2 place)
        {
            var expected = _rig.Scene.ViewRoot.TransformPoint(_frame.Projection.ToView(place));
            Assert.That(Vector2.Distance(view.Circle.transform.position, expected), Is.LessThan(0.01f), $"the circle at {view.Circle.transform.position}, not {expected}");
            Assert.That(Vector2.Distance(view.Fall.transform.position, expected), Is.LessThan(0.01f), $"the fall at {view.Fall.transform.position}, not {expected}");
        }

        /// <summary>The scaled time this long after the newest tick began.</summary>
        private float Now(float sinceTick) => 100f + _sim.CurrentTick * TickSeconds + sinceTick;

        private void Draw(float sinceTick = 0f)
        {
            float now = Now(sinceTick);
            _frame.Observe(now);
            _frame.Sync(now);
            _spells.Sync(now);
        }
    }
}
