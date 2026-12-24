using System.Linq;
using NUnit.Framework;
using Pit.Sim.Roster;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy goes round deep water after its target (living world M3): the stream of <see cref="ChaseFixture"/>, with a ford in
    /// the lowest row. <see cref="ChaseMemoryTests"/> asks the same and more of a wall.
    /// </summary>
    public sealed class ChaseRoundWaterTests : ChaseFixture
    {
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
        /// Whoever walks off is given up on once the rat has walked what it had left when it last saw it across the water: the chase
        /// alone doesn't renew that, whether the water is still between them or the line is clear.
        /// </summary>
        [Test]
        public void Enemy_TargetWalksOff_GivesUpAfterTheWalkLeft([Values] bool isWaterBetween)
        {
            using var sim = NewSim(WithStream(BigField));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition");
            int ticks = TicksToGiveUp(sim, rat);
            Assert.That(ticks, Is.GreaterThan(80), "precondition: a long way");

            sim.Teleport(hero, isWaterBetween ? new float2(1.5f, 38.5f) : new float2(38.5f, 38.5f));

            AssertChasedFor(sim, rat, hero, ticks);
            AssertWalksHome(sim, rat);
        }

        /// <summary>The target comes round to the rat's own bank and stays in its aggro range for a while: that renews nothing.</summary>
        [Test]
        public void Enemy_TargetInSightOnAClearLine_DoesNotRenew()
        {
            const int inSight = 8;
            using var sim = NewSim(WithStream(BigField));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            var seenAcross = ChaseOf(sim, rat);
            Assert.That(seenAcross.Unit, Is.EqualTo(hero), "precondition: a long way");

            sim.Teleport(hero, new float2(10.5f, 14.5f));
            sim.Tick(inSight);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sees the hero");
            Assert.That(ChaseOf(sim, rat), Is.EqualTo(seenAcross));
            int ticks = TicksToGiveUp(sim, rat);
            sim.Teleport(hero, new float2(38.5f, 38.5f));

            AssertChasedFor(sim, rat, hero, ticks);
        }

        /// <summary>
        /// Hit again across the water, by the rules of an answer it holds its attacker anew, and gets the whole walk again: here one
        /// that others blocked, so that it had almost none left.
        /// </summary>
        [Test]
        public void Enemy_HitAgainAcrossWater_Renews()
        {
            using var sim = NewSim(SlowRats(WithStream()));
            var hero = Solo(sim, FarAcross);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            sim.Tick(100);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: only its memory keeps it");
            var chase = ChaseOf(sim, rat);
            chase.WalkLeft = 1f;
            sim.EntityManager.SetComponentData(rat, chase);

            Hit(sim, rat, hero);
            sim.Tick();

            Assert.That(ChaseOf(sim, rat).WalkLeft, Is.GreaterThan(20f), "the way round and a share more");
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
            using var sim = NewSim(WithStream(BigField));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(4);
            FallAndRejoin(sim, hero);
            sim.Teleport(hero, Across);
            sim.Tick(4);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: it sees the hero again");

            int ticks = TicksToGiveUp(sim, rat);
            sim.Teleport(hero, new float2(1.5f, 38.5f));

            AssertChasedFor(sim, rat, hero, ticks);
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
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(Entity.Null));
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
    }
}
