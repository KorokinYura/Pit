using System.Linq;
using NUnit.Framework;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Movement;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.AI
{
    /// <summary>
    /// A calm passive enemy near doesn't keep a character on autobattle from picking up loot; one that is aggressive or angry
    /// does. A lone warrior at the arena entry (1.5, 1.5), a tail 2 tiles above it, enemies that decide nothing and stand
    /// within LootSafeRadius. The search distance is shorter than the way to them, so that
    /// nobody is a target unless a test says so.
    /// </summary>
    public sealed class CalmEnemyLootTests
    {
        private const string Arena = "arena";
        private const float SmallRadius = 3f;
        /// <summary>More than the walk to the tail takes.</summary>
        private const int Ticks = 20;
        /// <summary>3.4 from the hero's edge.</summary>
        private static readonly float2 Near = new float2(5.5f, 1.5f);
        /// <summary>4.4 from the hero's edge.</summary>
        private static readonly float2 Farther = new float2(6.5f, 1.5f);

        [Test]
        public void CalmPassive_LootPickedUp()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(PicksUp(sim, hero), Is.True);
        }

        [Test]
        public void CalmAggressive_LootLeft()
        {
            using var sim = NewSim(Temperament.Aggressive);
            var hero = Send(sim);
            sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(PicksUp(sim, hero), Is.False);
        }

        [Test]
        public void PassiveWithTarget_LootLeft()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            sim.EntityManager.SetComponentData(rat, new EnemyTarget { Value = hero });

            Assert.That(PicksUp(sim, hero), Is.False);
        }

        /// <summary>One that was hit and can't get at anybody has no target, but it is angry until RetaliationTicks have passed.</summary>
        [Test]
        public void PassiveAttackedLately_LootLeftUntilItCalmsDown()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            var rat = sim.SpawnEnemy("rat", Arena, Near);
            int retaliation = sim.GetSingleton<DecisionRules>().RetaliationTicks;
            Assert.That(retaliation, Is.GreaterThan(Ticks), "precondition");
            sim.EntityManager.SetComponentData(rat, new LastAttacker { Unit = hero, Tick = sim.CurrentTick });

            Assert.That(PicksUp(sim, hero), Is.False);

            sim.Tick(retaliation);
            Assert.That(sim.CountOf(hero, "rat_tail"), Is.EqualTo(1));
        }

        /// <summary>The nearest one is calm, the angry one behind it still counts.</summary>
        [Test]
        public void AngryBehindCalm_LootLeft([Values] bool isAngryFirst)
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            var first = sim.SpawnEnemy("rat", Arena, isAngryFirst ? Farther : Near);
            var second = sim.SpawnEnemy("rat", Arena, isAngryFirst ? Near : Farther);
            sim.EntityManager.SetComponentData(isAngryFirst ? first : second, new EnemyTarget { Value = hero });

            Assert.That(PicksUp(sim, hero), Is.False);
        }

        /// <summary>Also when it is a target the hero could go for: the loot comes first, as with nobody near.</summary>
        [Test]
        public void CalmPassiveTarget_LootFirst()
        {
            using var sim = NewSim(Temperament.Passive);
            var hero = Send(sim);
            sim.SetSearchRadius(hero, 12f);
            var rat = sim.SpawnEnemy("rat", Arena, Near);

            Assert.That(PicksUp(sim, hero), Is.True);
            Assert.That(sim.EntityManager.HealthOf(rat), Is.EqualTo(30), "not attacked before");
            sim.Tick(60);
            Assert.That(!sim.EntityManager.Exists(rat) || sim.EntityManager.HealthOf(rat) < 30, Is.True, "attacked after");
        }

        /// <summary>
        /// Two calm rats before the tail in a dead end one cell wide: they can't be pushed out of the way, so the hero, once it gets no
        /// farther, fights them as if nothing lay there.
        /// </summary>
        [Test]
        public void CalmPassiveBlocksTheOnlyWay_FoughtThenPickedUp()
        {
            var content = Content(Temperament.Passive);
            var walls = content.Locations.Find(location => location.Key == Arena).BlockedCells;
            for (int x = 5; x < 9; x++)
            {
                walls.Add(new int2(x, 4));
                walls.Add(new int2(x, 6));
            }

            walls.Add(new int2(9, 5));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = Send(sim);
            sim.SetSearchRadius(hero, 12f);
            sim.Teleport(hero, new float2(3.5f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(6.5f, 5.5f));
            sim.SpawnEnemy("rat", Arena, new float2(7.5f, 5.5f));
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 5.5f));

            for (int tick = 0; tick < 300 && sim.CountOf(hero, "rat_tail") == 0; tick++)
            {
                sim.Tick();
            }

            Assert.That(sim.CountOf(hero, "rat_tail"), Is.GreaterThan(0));
        }

        /// <summary>
        /// An ally that nothing shoves aside fills the only way to the tail, and the calm rat stands out of reach on the hero's side: the hero
        /// goes for it for good, instead of a step to it and back again and again, for one item after another where many lie spread.
        /// </summary>
        [Test]
        public void AllyBlocksTheOnlyWay_CalmPassiveOutOfReach_Hit([Values] bool isSpread)
        {
            var content = Content(Temperament.Passive);
            content.Locations.Find(location => location.Key == Arena).BlockedCells.AddRange(Enumerable.Range(0, 10).Where(y => y != 5).Select(y => new int2(5, y)));
            using var sim = new SimTestWorld(content, enemyDecisions: false);
            var hero = sim.Hire("hero", "warrior");
            var ally = sim.Hire("ally", "warrior");
            sim.SendGroup(sim.CreateGroup(hero, ally), Arena);
            sim.StandForGood(ally, new float2(5.5f, 5.5f));
            sim.Teleport(hero, new float2(3.5f, 5.5f));
            var rat = sim.SpawnEnemy("rat", Arena, new float2(1.5f, 1.5f));
            // Out of the ally's pickup reach.
            sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, 5.5f));
            if (isSpread)
            {
                foreach (float y in new[] { 1.5f, 3.5f, 7.5f, 9.5f })
                {
                    sim.DropItem("rat_tail", 1, Arena, new float2(8.5f, y));
                }
            }

            int searches = 0;
            for (int tick = 0; tick < 100 && sim.EntityManager.HealthInHundredths(rat) == 3000; tick++)
            {
                sim.Tick();
                searches += sim.EntityManager.GetComponentData<PathState>(hero).SearchTick == sim.CurrentTick ? 1 : 0;
            }

            Assert.That(sim.EntityManager.HealthInHundredths(rat), Is.LessThan(3000));
            Assert.That(searches, Is.LessThanOrEqualTo(6), "two or three before the doorway, one to the rat, and the rat may be shoved");
        }

        private SimTestWorld NewSim(Temperament temperament)
        {
            return new SimTestWorld(Content(temperament), enemyDecisions: false);
        }

        private ContentDefinitions Content(Temperament temperament)
        {
            var content = new TestContent().Create();
            content.Enemies.Find(enemy => enemy.Key == "rat").Temperament = temperament;
            return content;
        }

        private Entity Send(SimTestWorld sim)
        {
            var hero = sim.Hire("hero", "warrior");
            sim.SetSearchRadius(hero, SmallRadius);
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            Assert.That(sim.GetSingleton<SimConfig>().LootSafeRadius, Is.GreaterThan(4.4f), "precondition: the enemies are near");
            return hero;
        }

        /// <summary>Drops the tail and tells whether the hero has it soon after.</summary>
        private bool PicksUp(SimTestWorld sim, Entity hero)
        {
            sim.DropItem("rat_tail", 1, Arena, new float2(1.5f, 3.5f));
            sim.Tick(Ticks);
            return sim.CountOf(hero, "rat_tail") == 1;
        }
    }
}
