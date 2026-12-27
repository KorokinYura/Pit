using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Effects;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// An enemy goes only for a target whose center is within its LeashRange of its home, wherever it stands itself; its taunter it
    /// follows anywhere. The rat of <see cref="ChaseFixture"/> with a leash of 8 tiles, which the hero far across the wall or the stream
    /// is out of, and everybody too sturdy to die.
    /// </summary>
    public sealed class TerritoryTests : ChaseFixture
    {
        private const string Rat = "rat";
        private const float LeashRange = 8f;
        private const int SturdyHp = 100_000;
        private const int RetaliationTicks = 50;
        /// <summary>In the rat's aggro range from its home, and well inside.</summary>
        private static readonly float2 Inside = Home + new float2(5f, 0f);
        /// <summary>In the aggro range of a rat that has walked some tiles this way.</summary>
        private static readonly float2 JustOutside = Home + new float2(LeashRange + 0.1f, 0f);
        private static readonly float2 JustInside = Home + new float2(LeashRange - 0.1f, 0f);

        [Test]
        public void TargetLeaves_DroppedAndWalksHome()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Inside);
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, hero);

            sim.Teleport(hero, JustOutside);
            sim.Tick();

            Assert.That(EdgeDistance(sim, rat, hero), Is.LessThan(AggroRange), "precondition: it still sees the hero");
            AssertWalksHome(sim, rat);
        }

        [Test]
        public void TargetLeaves_GoesOnWithAnotherStillInside()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var heroes = Send(sim, Inside, new float2(1.5f, 1.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, heroes[0]);
            sim.Teleport(heroes[1], Home + new float2(-1.8f, 0f));
            // The sensor sees the physics world of the tick before.
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[0]), "precondition: the nearest");

            sim.Teleport(heroes[0], JustOutside);
            sim.Tick();

            Assert.That(EdgeDistance(sim, rat, heroes[0]), Is.LessThan(EdgeDistance(sim, rat, heroes[1])), "precondition: the one that left is still the nearest");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
        }

        /// <summary>
        /// Whoever stands still at the edge, on either side of it, is chased to the end or not at all, though the rat sees it from where it
        /// turns round.
        /// </summary>
        [Test]
        public void TargetStandsAtTheEdge_NoTurningBackAndForth([Values] bool isInside, [Values] Temperament temperament)
        {
            var content = WithShortLeash(WithField(20));
            RatOf(content).Temperament = temperament;
            using var sim = NewSim(content);
            var hero = Solo(sim, Inside);
            var rat = sim.TickUntilEnemyIn(Field);
            Hit(sim, rat, hero);
            LureOut(sim, rat, hero);

            sim.Teleport(hero, isInside ? JustInside : JustOutside);

            for (int tick = 0; tick < 2 * RetaliationTicks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(isInside ? hero : Entity.Null), $"tick {tick}, the rat at {sim.LocalPosition(rat)}");
            }

            Assert.That(HealthOf(sim, hero) < SturdyHp, Is.EqualTo(isInside), "bitten");
        }

        /// <summary>The way round leads out of the circle, the hero stands in it.</summary>
        [Test]
        public void WayRoundLeadsOutside_TargetInside_Arrives([Values] bool isWall)
        {
            using var sim = NewSim(WithShortLeash(isWall ? WithWall() : WithStream()));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);

            float farthest = 0f;
            for (int tick = 0; tick < LongEnough && HealthOf(sim, hero) == SturdyHp; tick++)
            {
                sim.Tick();
                farthest = math.max(farthest, math.distance(sim.LocalPosition(rat), Home));
            }

            Assert.That(HealthOf(sim, hero), Is.LessThan(SturdyHp), $"the rat is at {sim.LocalPosition(rat)}, after {TargetOf(sim, rat)}");
            Assert.That(farthest, Is.GreaterThan(LeashRange + 1f), "precondition: its way led outside");
        }

        /// <summary>From center to center; the attacker is beyond the aggro range either way.</summary>
        [TestCase(LeashRange - 0.05f, true)]
        [TestCase(LeashRange + 0.05f, false)]
        public void Attacked_AnswersOnlyOneInside(float distance, bool isAnswered)
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var hero = Solo(sim, Home - new float2(distance, 0f));
            var rat = sim.TickUntilEnemyIn(Field);

            Hit(sim, rat, hero);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(isAnswered ? hero : Entity.Null));
            Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(rat), Is.EqualTo(isAnswered));
        }

        /// <summary>Angry all the same, it picks targets as an aggressive one does.</summary>
        [Test]
        public void PassiveAttackedFromOutside_TakesAnotherInsideThatItSees()
        {
            var content = SlowRats(WithShortLeash(WithField(20)));
            RatOf(content).Temperament = Temperament.Passive;
            using var sim = NewSim(content);
            var heroes = Send(sim, FarAcross, Inside);
            var rat = sim.TickUntilEnemyIn(Field);
            sim.Tick(5);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: calm");

            Hit(sim, rat, heroes[0]);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
        }

        [Test]
        public void OnItsWayHome_AttackedFromInside_Answers()
        {
            using var sim = NewSim(WithShortLeash(WithField(20)));
            var heroes = Send(sim, Inside, Home + new float2(0f, 7.5f));
            var rat = sim.TickUntilEnemyIn(Field);
            LureOut(sim, rat, heroes[0]);
            sim.Teleport(heroes[0], JustOutside);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "precondition: the chase is over");
            Assert.That(sim.EntityManager.GetComponentData<MoveIntent>(rat).TargetPosition, Is.EqualTo(sim.ToWorld(Field, Home)), "precondition: on its way home");
            Assert.That(EdgeDistance(sim, rat, heroes[1]), Is.GreaterThan(AggroRange), "precondition: beyond its aggro range");

            Hit(sim, rat, heroes[1]);
            sim.Tick();

            Assert.That(TargetOf(sim, rat), Is.EqualTo(heroes[1]));
        }

        /// <summary>On open ground, and round a wall, where the taunt ends on the way and the memory of the chase would go on.</summary>
        [Test]
        public void TaunterOutside_FollowedWhileItLasts_ThenHome([Values] bool isWall)
        {
            using var sim = NewSim(new TauntContent().Add(WithShortLeash(isWall ? WithWall() : WithField(20))));
            // So far that the rat, which stops a little before it, stops outside too.
            var hero = Solo(sim, new float2(0.5f, 10.5f));
            var rat = sim.TickUntilEnemyIn(Field);

            sim.Queue(new ApplyEffectRequest { Target = rat, Source = hero, EffectId = new ContentId(TauntContent.Taunted), ChancePermille = 1000, Level = 1, PowerPercent = 100 });
            sim.Tick();
            float farthest = 0f;
            for (int tick = 1; tick < TauntContent.DurationTicks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), $"{tick} ticks into the taunt");
                farthest = math.max(farthest, math.distance(sim.LocalPosition(rat), Home));
            }

            Assert.That(farthest, Is.GreaterThan(LeashRange), "precondition: it left the circle");
            sim.Tick();
            Assert.That(sim.EntityManager.GetBuffer<ActiveEffect>(rat).Length, Is.Zero, "precondition: the taunt is over");
            sim.Tick();
            AssertWalksHome(sim, rat);
        }

        /// <summary>In the middle of a way round, held by nothing but the memory; back inside it is a stranger again.</summary>
        [Test]
        public void RememberedTargetLeaves_GivenUp_AlsoWhenItComesBack()
        {
            using var sim = NewSim(WithShortLeash(WithWall()));
            var hero = Solo(sim, Across);
            var rat = sim.TickUntilEnemyIn(Field);
            TickUntilOutOfSight(sim, hero, rat);

            sim.Teleport(hero, FarAcross);
            sim.Tick();
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null));
            Assert.That(ChaseOf(sim, rat).Unit, Is.EqualTo(Entity.Null), "forgotten");

            sim.Teleport(hero, Across);
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(Entity.Null), "back inside, but out of its sight");

            sim.Teleport(hero, sim.LocalPosition(rat) + new float2(2f, 0f));
            sim.Tick(2);
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "seen again");
        }

        /// <summary>The attacker is inside the circle of the one attacked, and outside that of the one it calls.</summary>
        [Test]
        public void CalledAgainstOneOutsideItsOwnCircle_Stays()
        {
            var content = WithShortLeash(WithField(20));
            FieldOf(content).SpawnZones.Clear();
            (RatOf(content).Clan, RatOf(content).AssistRange) = ("pack", 3f);
            using var sim = NewSim(content);
            var hero = Solo(sim, FarAcross);
            var (caller, helper) = (sim.SpawnEnemy(Rat, Field, Home - new float2(2f, 0f)), sim.SpawnEnemy(Rat, Field, Home + new float2(1f, 0f)));

            Hit(sim, caller, hero);
            Assert.That(sim.EntityManager.GetComponentData<LastAttacker>(helper).Unit, Is.EqualTo(hero), "precondition: called");

            for (int tick = 0; tick < 5; tick++)
            {
                sim.Tick();
                Assert.That((TargetOf(sim, caller), TargetOf(sim, helper)), Is.EqualTo((hero, Entity.Null)), $"tick {tick}");
                Assert.That(sim.EntityManager.IsComponentEnabled<MoveIntent>(helper), Is.False, $"tick {tick}");
            }
        }

        private ContentDefinitions WithShortLeash(ContentDefinitions content)
        {
            var rat = RatOf(content);
            (rat.LeashRange, rat.Stats.MaxHp) = (LeashRange, SturdyHp);
            content.Classes.Find(definition => definition.Key == "warrior").BaseStats.MaxHp = SturdyHp;
            return content;
        }

        private EnemyDefinition RatOf(ContentDefinitions content)
        {
            return content.Enemies.Find(enemy => enemy.Key == Rat);
        }

        /// <summary>The rat walks after the hero until it is 3 tiles from its home and more.</summary>
        private void LureOut(SimTestWorld sim, Entity rat, Entity hero)
        {
            for (int tick = 0; tick < 20 && math.distance(sim.LocalPosition(rat), Home) <= 3f; tick++)
            {
                sim.Tick();
            }

            Assert.That(math.distance(sim.LocalPosition(rat), Home), Is.GreaterThan(3f), "precondition: it left its home");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: after the hero");
        }

        /// <summary>Warriors of one group in the field, one at each local position.</summary>
        private Entity[] Send(SimTestWorld sim, params float2[] positions)
        {
            var heroes = positions.Select((_, i) => sim.Hire($"hero{i}", "warrior")).ToArray();
            sim.SendGroup(sim.CreateGroup(heroes), Field);
            for (int i = 0; i < heroes.Length; i++)
            {
                sim.Teleport(heroes[i], positions[i]);
            }

            return heroes;
        }
    }
}
