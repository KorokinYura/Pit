using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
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
    /// What the tests of an enemy that goes round something after its target share. The rat stands at its home (10.5, 10.5) of the
    /// field, sees 5 tiles, bites from 0.5 and walks a quarter of a tile a tick; the characters make no decisions. What it goes round
    /// fills column 7 but for the lowest row, so its way to whoever stands across is about 20 tiles, 80 ticks: out of its aggro range,
    /// and longer than the 50 ticks a hit is answered for. <see cref="ChaseAutobattleTests"/> turns it round on the same field: there the
    /// characters decide and the rat stands.
    /// </summary>
    public abstract class ChaseFixture
    {
        protected const string Field = "field";
        protected const float AggroRange = 5f;
        /// <summary>Longer than the way round, and than a chase.</summary>
        protected const int LongEnough = 300;
        /// <summary>The side of a field with room for a target to run away for good, or to be too far off to meet again.</summary>
        protected const int BigField = 40;
        /// <summary>What the rat walks in a tick.</summary>
        protected const float Step = 0.25f;
        private const float ReturnHomeDistance = 0.2f;
        private const int FieldSize = 20;
        protected static readonly float2 Home = new float2(10.5f, 10.5f);
        /// <summary>On the left side, 4.4 tiles from the rat, edge to edge.</summary>
        protected static readonly float2 Across = new float2(5.5f, 10.5f);
        /// <summary>On the left side, 8.4 tiles from the rat.</summary>
        protected static readonly float2 FarAcross = new float2(1.5f, 10.5f);

        /// <summary>A world in which the characters decide nothing, after its first tick.</summary>
        protected SimTestWorld NewSim(ContentDefinitions content)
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

        /// <summary>The test content with a square field and the stream across it.</summary>
        protected ContentDefinitions WithStream(int size = FieldSize)
        {
            var content = WithField(size);
            new TestContent().AddDeepWater(FieldOf(content), Column(7, 1, size - 1));
            return content;
        }

        /// <summary>The same with a wall in place of the stream.</summary>
        protected ContentDefinitions WithWall(int size = FieldSize)
        {
            var content = WithField(size);
            FieldOf(content).BlockedCells.AddRange(Column(7, 1, size - 1));
            return content;
        }

        protected ContentDefinitions WithField(int size)
        {
            var content = new TestContent().Create();
            FieldOf(content).Size = new int2(size, size);
            return content;
        }

        protected LocationDefinition FieldOf(ContentDefinitions content)
        {
            return content.Locations.Find(location => location.Key == Field);
        }

        protected int2[] Column(int x, int fromY, int toY)
        {
            return Enumerable.Range(fromY, toY - fromY + 1).Select(y => new int2(x, y)).ToArray();
        }

        /// <summary>Rats at a tenth of the speed: they stay by their home for a hundred ticks and more.</summary>
        protected ContentDefinitions SlowRats(ContentDefinitions content)
        {
            content.Enemies.Find(enemy => enemy.Key == "rat").Stats.MoveSpeed = 10;
            return content;
        }

        protected Entity Solo(SimTestWorld sim, float2 position)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Field);
            sim.Teleport(hero, position);
            return hero;
        }

        /// <summary>One damage to the target, credited to the source, and the tick it lands in.</summary>
        protected void Hit(SimTestWorld sim, Entity target, Entity source)
        {
            sim.RequestDamage(target, 1, source: source);
            sim.Tick();
        }

        /// <summary>The hero dies far from the rat and gets up at the entry, before the rat could see it dead.</summary>
        protected void FallAndRejoin(SimTestWorld sim, Entity hero)
        {
            sim.RequestDamage(hero, 100000);
            sim.Tick();
            Assert.That(sim.EntityManager.IsComponentEnabled<Fallen>(hero), Is.True, "precondition: fell");
            sim.Rejoin(sim.EntityManager.GetComponentData<GroupMember>(hero).Group);
            Assert.That(sim.EntityManager.HasComponent<Team>(hero), Is.True, "precondition: alive in the field again");
        }

        protected void TickUntilOutOfSight(SimTestWorld sim, Entity hero, Entity rat)
        {
            for (int tick = 0; tick < 40 && EdgeDistance(sim, rat, hero) <= AggroRange + 1f; tick++)
            {
                sim.Tick();
            }

            Assert.That(EdgeDistance(sim, rat, hero), Is.GreaterThan(AggroRange + 1f), "precondition: out of its aggro range");
            Assert.That(TargetOf(sim, rat), Is.EqualTo(hero), "precondition: on its way round");
        }

        protected void TickUntilBitten(SimTestWorld sim, Entity hero, Entity rat, int atLeast = 50)
        {
            int full = HealthOf(sim, hero);
            int ticks = 0;
            for (; ticks < LongEnough && HealthOf(sim, hero) == full; ticks++)
            {
                sim.Tick();
            }

            Assert.That(HealthOf(sim, hero), Is.LessThan(full), $"the rat is at {sim.LocalPosition(rat)}, after {TargetOf(sim, rat)}");
            Assert.That(ticks, Is.GreaterThan(atLeast), "precondition: the way there is long");
        }

        /// <summary>The enemy is after the target for the ticks before this many have passed, and not in that one.</summary>
        protected void AssertChasedFor(SimTestWorld sim, Entity enemy, Entity target, int ticks)
        {
            for (int tick = 1; tick < ticks; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, enemy), Is.EqualTo(target), $"tick {tick}");
            }

            sim.Tick();
            Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"tick {ticks}");
        }

        protected void AssertWalksHome(SimTestWorld sim, Entity enemy)
        {
            for (int tick = 0; tick < LongEnough && math.distance(sim.LocalPosition(enemy), Home) > ReturnHomeDistance; tick++)
            {
                sim.Tick();
                Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"tick {tick} of the way home");
            }

            Assert.That(math.distance(sim.LocalPosition(enemy), Home), Is.LessThanOrEqualTo(ReturnHomeDistance));
        }

        /// <summary>
        /// How far the enemy walks after its target from here until it has none. The step of the tick this is called after isn't in
        /// it, nor is the first one of its way home.
        /// </summary>
        protected float WalkUntilGivenUp(SimTestWorld sim, Entity enemy, Entity target)
        {
            float walked = 0f;
            for (int tick = 0; tick < LongEnough; tick++)
            {
                var before = sim.LocalPosition(enemy);
                sim.Tick();
                if (TargetOf(sim, enemy) != target)
                {
                    break;
                }

                walked += math.distance(before, sim.LocalPosition(enemy));
            }

            Assert.That(TargetOf(sim, enemy), Is.EqualTo(Entity.Null), $"it gives up; it is at {sim.LocalPosition(enemy)}");
            return walked;
        }

        protected ChasedTarget ChaseOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<ChasedTarget>(unit);
        }

        /// <summary>
        /// How many ticks after this one the enemy, at its usual speed, has no target any more when nothing but its memory holds it.
        /// </summary>
        protected int TicksToGiveUp(SimTestWorld sim, Entity enemy)
        {
            return (int)math.ceil(ChaseOf(sim, enemy).WalkLeft / Step) + 1;
        }

        protected Entity TargetOf(SimTestWorld sim, Entity enemy)
        {
            return sim.EntityManager.GetComponentData<EnemyTarget>(enemy).Value;
        }

        protected int HealthOf(SimTestWorld sim, Entity unit)
        {
            return sim.EntityManager.GetComponentData<Health>(unit).Current;
        }

        protected float EdgeDistance(SimTestWorld sim, Entity a, Entity b)
        {
            return math.distance(sim.LocalPosition(a), sim.LocalPosition(b)) - sim.EntityManager.GetComponentData<BodyRadius>(a).Value - sim.EntityManager.GetComponentData<BodyRadius>(b).Value;
        }
    }
}
