using System.Linq;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Physics;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;

namespace Pit.Tests.Combat
{
    /// <summary>
    /// Cone hits (Plan 06 M6): sweep hits every enemy in a cone of 90 degrees toward its target, 45 to each side, that
    /// reaches 2 tiles from its user's edge (AreaContent), so centers straight ahead up to 2.6 away.
    /// </summary>
    public sealed class ConeTests : AreaHitFixture
    {
        private const string Sweep = AreaContent.Sweep;
        private static readonly float2 Right = new float2(1f, 0f);

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(225f)]
        public void HitsInFront_NotBehind(float facing)
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var front = Rats(sim, At(facing, 1.5f), At(facing + 40f, 1.6f), At(facing - 40f, 1.5f));
            var others = Rats(sim, At(facing + 180f, 1.5f), At(facing + 100f, 1.5f));

            Use(sim, hero, Sweep, front[0]);

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(front.Select(rat => Lost(sim, rat)), Is.All.EqualTo(Damage));
            Assert.That(others.Select(rat => Lost(sim, rat)), Is.All.Zero);
            AssertArea(sim, hero, Sweep, hero, At(facing, 1f) - Center);
        }

        [Test]
        public void BodyEdgeOverSide_Hit()
        {
            Assert.That(LostBesideSide(0.25f), Is.EqualTo(Damage));
        }

        [Test]
        public void BodyJustOutsideSide_Missed()
        {
            Assert.That(LostBesideSide(0.35f), Is.Zero);
        }

        /// <summary>A big body behind the user is hit only once it lies over the cone's tip, the user's center.</summary>
        [Test]
        public void BodyOverApex_Hit()
        {
            var cone = new ConeArea(Center, Right, 2.3f, math.radians(45f));
            var behind = Center - new float2(0.8f, 0f);

            Assert.That(cone.Overlaps(new UnitBody(behind, 0.9f)), Is.True);
            Assert.That(cone.Overlaps(new UnitBody(behind, 0.7f)), Is.False);
            Assert.That(cone.Overlaps(new UnitBody(Center, 0f)), Is.True, "on the tip");
        }

        [Test]
        public void ArcIsEdgeToEdge()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 2.55f), At(30f, 2.65f), At(-30f, 2.75f));
            sim.EntityManager.SetComponentData(rats[2], new BodyRadius { Value = 0.5f });

            Use(sim, hero, Sweep, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, 0, Damage }));
        }

        /// <summary>The widest cone: everything ahead of the line through the user, and what stands over that line.</summary>
        [Test]
        public void HalfCircle_180()
        {
            var content = AreaSkills();
            Skill(content, Sweep).ConeAngle = 180;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.5f), Center + new float2(0.1f, 1.5f), Center + new float2(-0.25f, -1.5f), Center + new float2(-0.35f, 2.2f));

            Use(sim, hero, Sweep, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { Damage, Damage, Damage, 0 }));
        }

        [Test]
        public void TargetWalksBehind_ConeStays()
        {
            using var sim = NewSim(SlowSweep());
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.5f), At(35f, 1.5f));

            Use(sim, hero, Sweep, rats[0]);
            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.True, "precondition: it swings");
            sim.Teleport(rats[0], At(180f, 1.5f));
            sim.Tick(3);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage }));
            AssertArea(sim, hero, Sweep, hero, Right);
        }

        [Test]
        public void TargetDies_OthersStillHit()
        {
            using var sim = NewSim(SlowSweep());
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 1.5f), At(35f, 1.5f));

            Use(sim, hero, Sweep, rats[0]);
            sim.RequestDamage(rats[0], sim.EntityManager.GetComponentData<Health>(rats[0]).Current);
            sim.Tick(3);

            Assert.That(sim.EntityManager.Exists(rats[0]), Is.False, "precondition: gone before the impact");
            Assert.That(Lost(sim, rats[1]), Is.EqualTo(Damage));
        }

        /// <summary>No way leads from a point to itself: the cone points along the x axis.</summary>
        [Test]
        public void SameSpot_NoNaN()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var rat = Rats(sim, At(90f, 1f))[0];
            sim.Tick();
            // No tick between, or the physics step would push the two apart.
            sim.Teleport(hero, Center);
            sim.Teleport(rat, Center);
            sim.OrderSkill(hero, Sweep, rat);
            sim.Tick();

            Assert.That(sim.EntityManager.GetComponentData<Swing>(hero).Direction, Is.EqualTo(Right));
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        [Test]
        public void NobodyLeft_Wasted()
        {
            using var sim = NewSim(SlowSweep());
            var hero = Hero(sim);
            var rat = Rats(sim, At(0f, 1.5f))[0];

            Use(sim, hero, Sweep, rat);
            sim.Teleport(rat, At(0f, 4f));
            sim.Tick(3);

            Assert.That(sim.EntityManager.IsComponentEnabled<Swing>(hero), Is.False, "landed");
            Assert.That(Lost(sim, rat), Is.Zero);
            Assert.That(IsCoolingDown(sim, hero, Sweep), Is.True, "the cooldown stays spent");
            AssertArea(sim, hero, Sweep, hero, Right);
        }

        /// <summary>Without a living enemy to point at there is no way to swing.</summary>
        [Test]
        public void NoTarget_Refused_NothingSpent()
        {
            var content = AreaSkills();
            Skill(content, Sweep).ManaCost = 8;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            Rats(sim, At(0f, 1.5f));
            int mana = sim.EntityManager.GetComponentData<Mana>(hero).Current;

            foreach (var target in new[] { Entity.Null, hero })
            {
                Use(sim, hero, Sweep, target);

                Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.InvalidTarget));
                Assert.That(IsCoolingDown(sim, hero, Sweep), Is.False);
                Assert.That(sim.EntityManager.GetComponentData<Mana>(hero).Current, Is.EqualTo(mana));
                Assert.That(Areas(sim), Is.Empty);
            }
        }

        /// <summary>
        /// A target the reach check says is in range is never refused by the cone. At this very distance the two sums of the
        /// same numbers round to different sides of the range (CombatRules.ReachRounding).
        /// </summary>
        [Test]
        public void TargetAtTheEdgeOfRange_NotRefused()
        {
            var content = AreaSkills();
            Skill(content, Sweep).Range = 1f;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rat = Rats(sim, new float2(5.5f, 3.5f))[0];
            sim.EntityManager.SetComponentData(rat, new BodyRadius { Value = 0.5f });
            sim.Tick();
            sim.Teleport(hero, new float2(5.5f, 1.4499999284744263f));
            sim.Teleport(rat, new float2(5.5f, 3.25f));
            Assert.That(new SkillReach(1f, minRange: 0f, needsLine: false, isBodyWide: false).IsInRange(BodyOf(sim, hero), BodyOf(sim, rat)), Is.True, "precondition: in range");

            sim.OrderSkill(hero, Sweep, rat);
            sim.Tick();

            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>The target gives the way only: the swing starts when the cone toward it covers anybody.</summary>
        [Test]
        public void TargetOutOfReach_UsedOnlyWithSomebodyInTheCone()
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 4f), At(180f, 1.5f));

            Use(sim, hero, Sweep, rats[0]);
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.OutOfRange), "the other one is behind");

            sim.Teleport(rats[1], At(30f, 1.5f));
            Use(sim, hero, Sweep, rats[0]);
            Assert.That(Result(sim, hero), Is.EqualTo(SkillUseResult.Used));
            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage }));
        }

        [Test]
        public void NeverOwnSide()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            var friend = sim.Hire("friend", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, friend), Arena);
            sim.Teleport(hero, Center);
            sim.Teleport(friend, At(-30f, 1.2f));
            var rat = Rats(sim, At(0f, 1.5f))[0];

            Use(sim, hero, Sweep, rat);

            Assert.That((Lost(sim, rat), Lost(sim, friend), Lost(sim, hero)), Is.EqualTo((Damage, 0, 0)));
        }

        [Test]
        public void AcrossWall_Hits()
        {
            var content = AreaSkills();
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(new[] { new int2(6, 4), new int2(6, 5), new int2(6, 6) });
            using var sim = NewSim(content);
            var hero = Hero(sim);
            sim.Teleport(hero, new float2(5.6f, 5.5f));
            var rat = Rats(sim, new float2(7.4f, 5.5f))[0];

            Use(sim, hero, Sweep, rat);

            Assert.That(Lost(sim, rat), Is.EqualTo(Damage));
        }

        /// <summary>The nearest to the user stay, even when the enemy it points at is not one of them.</summary>
        [Test]
        public void Cap_KeepsNearest()
        {
            var content = AreaSkills();
            Skill(content, Sweep).MaxTargets = 2;
            using var sim = NewSim(content);
            var hero = Hero(sim);
            var rats = Rats(sim, At(0f, 2f), At(30f, 1f), At(-30f, 1.4f));

            Use(sim, hero, Sweep, rats[0]);

            Assert.That(rats.Select(rat => Lost(sim, rat)), Is.EqualTo(new[] { 0, Damage, Damage }));
        }

        /// <summary>Of the eight rats around, the cone covers the one ahead and its two neighbours, 45 degrees off.</summary>
        [Test]
        public void SameSeed_SameResult()
        {
            Assert.That(Fight(Sweep, hits: 9), Is.EqualTo(Fight(Sweep, hits: 9)));
        }

        /// <summary>What a sweep to the right takes from a rat whose center is this far outside the cone's side.</summary>
        private int LostBesideSide(float distance)
        {
            using var sim = NewSim();
            var hero = Hero(sim);
            var outward = At(135f, 1f) - Center;
            var rats = Rats(sim, At(0f, 1.5f), At(45f, 1.5f) + distance * outward);

            Use(sim, hero, Sweep, rats[0]);

            Assert.That(Lost(sim, rats[0]), Is.EqualTo(Damage), "precondition: it landed");
            return Lost(sim, rats[1]);
        }

        private UnitBody BodyOf(SimTestWorld sim, Entity unit)
        {
            return new UnitBody(sim.EntityManager.GetComponentData<LocalTransform>(unit).Position.xy, sim.EntityManager.GetComponentData<BodyRadius>(unit).Value);
        }

        /// <summary>The area skills with a sweep that lands three ticks after its start.</summary>
        private ContentDefinitions SlowSweep()
        {
            var content = AreaSkills();
            Skill(content, Sweep).ImpactTicks = 3;
            return content;
        }
    }
}
