using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Roster;
using Pit.Sim.Stats;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy goes round deep water after its target (living world M3). A stream crosses the test field from top to bottom
    /// (column 7), but for a ford in the lowest row. The rat stands at its home (10.5, 10.5) on the right bank, sees 5 tiles and
    /// bites from 0.5; the characters make no decisions. The way round to whoever stands across is about 20 tiles, 80 ticks:
    /// out of the rat's aggro range, and longer than the 50 ticks a hit is answered for.
    /// </summary>
    public sealed class RoundWaterTests
    {
        private const string Field = "field";
        private const float AggroRange = 5f;
        private const int WaterChaseTicks = 120;
        /// <summary>Longer than the way round, and than a chase.</summary>
        private const int LongEnough = 200;
        private const float ReturnHomeDistance = 0.2f;
        private static readonly float2 Home = new float2(10.5f, 10.5f);
        /// <summary>On the left bank, 4.4 tiles from the rat, edge to edge.</summary>
        private static readonly float2 Across = new float2(5.5f, 10.5f);
        /// <summary>On the left bank, 8.4 tiles from the rat.</summary>
        private static readonly float2 FarAcross = new float2(1.5f, 10.5f);

        [Test]
        public void Enemy_AggroAcrossWater_Arrives()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);

            TickUntilBitten(sim, hero, rat);
        }

        [Test]
        public void Enemy_ShotAcrossWater_Arrives()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);

            Hit(sim, rat, hero);

            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>Two streams, the second with its ford half way up: the first one behind it, the rat goes on round the second.</summary>
        [Test]
        public void Enemy_TwoWaters_Arrives()
        {
            var content = WithStream();
            new TestContent().AddDeepWater(FieldOf(content), Column(3, 0, 11).Concat(Column(3, 13, 19)).ToArray());
            FieldOf(content).EntryPosition = new float2(5.5f, 1.5f);
            using var sim = NewSim(content);
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);

            Hit(sim, rat, hero);

            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>
        /// Two ways round, a ford at each end of the stream: when the rat has crossed below, its target is back on the rat's own
        /// bank. The rat turns round and still gets there.
        /// </summary>
        [Test]
        public void Enemy_TargetCrossesBack_StillCloses()
        {
            var content = new TestContent().Create();
            new TestContent().AddDeepWater(FieldOf(content), Column(7, 1, 18));
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            for (int tick = 0; tick < LongEnough && sim.LocalPosition(rat).x > 6.5f; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.LocalPosition(rat).x, Is.LessThan(6.5f), "precondition: it crossed a ford");
            sim.Teleport(hero, Home);
            int full = HealthOf(sim, hero);
            for (int tick = 0; tick < LongEnough && HealthOf(sim, hero) == full; tick++)
            {
                sim.Tick();
            }

            Assert.That(HealthOf(sim, hero), Is.LessThan(full), $"the rat is at {sim.LocalPosition(rat)}, after {TargetOf(sim, rat)}");
        }

        /// <summary>
        /// Shoved back over the stream behind the ford, as by other bodies (no Push): its next waypoint is across the water and its
        /// target stands. It finds the way round again.
        /// </summary>
        [Test]
        public void Enemy_ShovedBackOverTheWater_Arrives()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            for (int tick = 0; tick < LongEnough && sim.LocalPosition(rat).x > 6.5f; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.LocalPosition(rat).x, Is.LessThan(6.5f), "precondition: it crossed the ford");
            sim.Teleport(rat, Home);

            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>Over the ford the line to the hero is clear, and it is far out of the aggro range.</summary>
        [Test]
        public void Enemy_PastTheBridge_StillFollows()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);

            for (int tick = 0; tick < LongEnough && sim.LocalPosition(rat).x > 6.5f; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.LocalPosition(rat).x, Is.LessThan(6.5f), "it crossed the ford");
            Assert.That(EdgeDistance(sim, rat, hero), Is.GreaterThan(AggroRange), "precondition");
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero));
        }

        /// <summary>A taunt lasts 60 ticks and is over on the way; this rat sees nobody by itself.</summary>
        [Test]
        public void Enemy_TauntEndsOnTheWayRound_StillFollows()
        {
            var content = new TauntContent().Add(WithStream());
            content.Enemies.Find(enemy => enemy.Key == "rat").AggroRange = 1f;
            using var sim = NewSim(content);
            var hero = Solo(sim, new float2(6.45f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: it doesn't see the hero");

            sim.OrderSkill(hero, TauntContent.Taunt, rat);

            TickUntilBitten(sim, hero, rat);
        }

        /// <summary>
        /// Whoever walks off is given up on this long after the rat last saw it across the water: the chase alone doesn't renew
        /// that, whether the water is still between them or the line is clear.
        /// </summary>
        [Test]
        public void Enemy_TargetWalksOff_GivesUpAfterWaterChaseTicks([Values] bool isWaterBetween)
        {
            using var sim = NewSim(SlowRats(WithStream()));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition");

            sim.Teleport(hero, isWaterBetween ? new float2(1.5f, 18.5f) : new float2(18.5f, 18.5f));

            AssertChasedFor(sim, rat, hero, WaterChaseTicks);
            AssertWalksHome(sim, rat);
        }

        /// <summary>The target comes round to the rat's own bank and stays in its aggro range for a while: that renews nothing.</summary>
        [Test]
        public void Enemy_TargetInSightOnAClearLine_DoesNotRenew()
        {
            const int inSight = 30;
            using var sim = NewSim(SlowRats(WithStream()));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);

            sim.Teleport(hero, new float2(10.5f, 14.5f));
            sim.Tick(inSight);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sees the hero");
            sim.Teleport(hero, new float2(18.5f, 18.5f));

            AssertChasedFor(sim, rat, hero, WaterChaseTicks - inSight);
        }

        /// <summary>Hit again across the water, by the rules of an answer it holds its attacker anew, and the time starts again.</summary>
        [Test]
        public void Enemy_HitAgainAcrossWater_Renews()
        {
            using var sim = NewSim(SlowRats(WithStream()));
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(100);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: only the water keeps it");

            Hit(sim, rat, hero);

            // The last tick that answers the hit, then the chase.
            AssertChasedFor(sim, rat, hero, 49 + WaterChaseTicks);
        }

        [Test]
        public void Enemy_TargetFellAndCameBack_Forgotten()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            FallAndRejoin(sim, hero);

            for (int tick = 0; tick < 5; tick++)
            {
                Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), $"{tick} ticks after the Rejoin");
                sim.Tick();
            }
        }

        /// <summary>Seen across the water in its new life, the character is kept like any other, though it fell since the chase began.</summary>
        [Test]
        public void Enemy_SeesTheRisenOneAcrossWater_KeepsIt()
        {
            using var sim = NewSim(SlowRats(WithStream()));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            FallAndRejoin(sim, hero);
            sim.Teleport(hero, Across);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sees the hero again");

            sim.Teleport(hero, new float2(1.5f, 18.5f));

            AssertChasedFor(sim, rat, hero, WaterChaseTicks);
        }

        [Test]
        public void Enemy_TargetRecalled_WalksHome()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Recall(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);

            AssertWalksHome(sim, rat);
        }

        /// <summary>The hero gets into a corner that walls close off.</summary>
        [Test]
        public void Enemy_WayGone_WalksHome()
        {
            var content = WithStream();
            FieldOf(content).BlockedCells.AddRange(new[] { new int2(1, 18), new int2(1, 19), new int2(0, 17), new int2(1, 17) });
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Teleport(hero, new float2(0.5f, 18.5f));
            sim.Tick();

            AssertWalksHome(sim, rat);
        }

        /// <summary>Walls where the stream was: out of the aggro range the rat gives up at once, as before there was water.</summary>
        [Test]
        public void Enemy_NoWaterBetween_LosesTargetAsBefore()
        {
            var content = new TestContent().Create();
            FieldOf(content).BlockedCells.AddRange(Column(7, 1, 19));
            using var sim = NewSim(content);
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sets out round the wall");

            for (int tick = 0; tick < 40 && TargetOf(sim, rat) == hero; tick++)
            {
                sim.Tick();
            }

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(EdgeDistance(sim, rat, hero), Is.InRange(AggroRange - 0.3f, AggroRange + 0.3f), "as soon as it is out of sight");
        }

        /// <summary>Once its bite reached the hero the chase is over: it is left alone when it gets away.</summary>
        [Test]
        public void Enemy_Arrived_Forgets()
        {
            using var sim = NewSim(WithStream());
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilBitten(sim, hero, rat);

            sim.Teleport(hero, new float2(18.5f, 18.5f));
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(sim.EntityManager.GetComponentData<RoundWaterTarget>(rat), Is.EqualTo(default(RoundWaterTarget)));
        }

        /// <summary>A character it sees on its way comes first, and the one across is forgotten for it.</summary>
        [Test]
        public void Enemy_SeesAnotherOnTheWay_TakesThatOneAndForgets()
        {
            using var sim = NewSim(WithStream());
            var hero = sim.Hire("hero", "warrior");
            var other = sim.Hire("other", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, other), Field);
            var away = new float2(18.5f, 18.5f);
            sim.Teleport(hero, Across);
            sim.Teleport(other, away);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Teleport(other, sim.LocalPosition(rat) + new float2(4f, 0f));
            // The sensor sees the physics world of the tick before.
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(other));
            sim.Teleport(other, away);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
        }

        /// <summary>A world in which the characters decide nothing, after its first tick.</summary>
        private SimTestWorld NewSim(ContentDefinitions content)
        {
            var sim = new SimTestWorld(content, ticks: 1);
            try
            {
                sim.DisableSystem<CharacterDecisionSystem>();
            }
            catch
            {
                sim.Dispose();
                throw;
            }

            return sim;
        }

        private ContentDefinitions WithStream()
        {
            var content = new TestContent().Create();
            new TestContent().AddDeepWater(FieldOf(content), Column(7, 1, 19));
            return content;
        }

        private LocationDefinition FieldOf(ContentDefinitions content)
        {
            return content.Locations.Find(location => location.Key == Field);
        }

        private int2[] Column(int x, int fromY, int toY)
        {
            return Enumerable.Range(fromY, toY - fromY + 1).Select(y => new int2(x, y)).ToArray();
        }

        /// <summary>Rats at a tenth of the speed: they stay by their home for as long as a test lasts.</summary>
        private ContentDefinitions SlowRats(ContentDefinitions content)
        {
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MoveSpeed = 10;
            return content;
        }

        private Entity Solo(SimTestWorld sim, float2 position)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Field);
            sim.Teleport(hero, position);
            return hero;
        }

        /// <summary>One damage to the target, credited to the source, and the tick it lands in.</summary>
        private void Hit(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1, source: source);
            sim.Tick();
        }

        /// <summary>The hero dies far from the rat and gets up at the entry, before the rat could see it dead.</summary>
        private void FallAndRejoin(SimTestWorld sim, Entity hero)
        {
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            Assert.That(sim.EntityManager.HasComponent<Team>(hero), Is.True, "precondition: alive in the field again");
        }

        private void TickUntilOutOfSight(SimTestWorld sim, Entity hero, Entity rat)
        {
            for (int tick = 0; tick < 40 && EdgeDistance(sim, rat, hero) <= AggroRange + 1f; tick++)
            {
                sim.Tick();
            }

            Assert.That(EdgeDistance(sim, rat, hero), Is.GreaterThan(AggroRange + 1f), "precondition: out of its aggro range");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: on its way round");
        }

        private void TickUntilBitten(SimTestWorld sim, Entity hero, Entity rat)
        {
            int full = HealthOf(sim, hero);
            int ticks = 0;
            for (; ticks < LongEnough && HealthOf(sim, hero) == full; ticks++)
            {
                sim.Tick();
            }

            Assert.That(HealthOf(sim, hero), Is.LessThan(full), $"the rat is at {sim.LocalPosition(rat)}, after {TargetOf(sim, rat)}");
            Assert.That(ticks, Is.GreaterThan(50), "precondition: the way round is long");
        }

        /// <summary>The enemy is after the target for the ticks before this many have passed, and not in that one.</summary>
        private void AssertChasedFor(SimTestWorld sim, Entity enemy, Entity target, int ticks)
        {
            for (int tick = 1; tick < ticks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, enemy), Is.EqualTo(target), $"tick {tick}");
            }

            sim.Tick();
            Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"tick {ticks}");
        }

        private void AssertWalksHome(SimTestWorld sim, Entity enemy)
        {
            for (int tick = 0; tick < LongEnough && math.distance(sim.LocalPosition(enemy), Home) > ReturnHomeDistance; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"tick {tick} of the way home");
            }

            Assert.That(math.distance(sim.LocalPosition(enemy), Home), Is.LessThanOrEqualTo(ReturnHomeDistance));
        }

        private Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        private int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        private float EdgeDistance(SimTestWorld sim, Entity a, Entity b)
        {
            return math.distance(sim.LocalPosition(a), sim.LocalPosition(b)) - sim.EntityManager.GetComponentData<BodyRadius>(a).Value - sim.EntityManager.GetComponentData<BodyRadius>(b).Value;
        }
    }
}
