using NUnit.Framework;
using Pit.Sim.Locations;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Units
{
    public sealed class LivingUnitsTests
    {
        private const string Arena = "arena";

        [Test]
        public void IsAlive_LivingUnit()
        {
            using var sim = NewSim();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));

            Assert.That(Living(sim).IsAlive(rat), Is.True);
            Assert.That(Living(sim).IsAliveIn(rat, ArenaIndex(sim)), Is.True);
        }

        [Test]
        public void IsAlive_DeadEnabled_False()
        {
            using var sim = NewSim();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.EntityManager.SetComponentEnabled<Dead>(rat, true);

            Assert.That(Living(sim).IsAlive(rat), Is.False);
            Assert.That(Living(sim).IsAliveIn(rat, ArenaIndex(sim)), Is.False);
        }

        [Test]
        public void IsAlive_DestroyedEntity_False()
        {
            using var sim = NewSim();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            sim.EntityManager.DestroyEntity(rat);

            Assert.That(Living(sim).IsAlive(rat), Is.False);
            Assert.That(Living(sim).IsAlive(Entity.Null), Is.False);
        }

        [Test]
        public void IsAlive_CharacterInHub_False()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");

            Assert.That(Living(sim).IsAlive(hero), Is.False);
        }

        [Test]
        public void IsAliveIn_AnotherLocation_False()
        {
            using var sim = NewSim();
            var rat = sim.SpawnEnemy("rat", "field", new float2(2.5f, 1.5f));

            Assert.That(Living(sim).IsAlive(rat), Is.True);
            Assert.That(Living(sim).IsAliveIn(rat, ArenaIndex(sim)), Is.False);
        }

        [Test]
        public void IsAliveInLocationOf_ComparesWithTheOtherEntitysLocation()
        {
            using var sim = NewSim();
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            var neighbour = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            var stranger = sim.SpawnEnemy("rat", "field", new float2(2.5f, 1.5f));

            Assert.That(Living(sim).IsAliveInLocationOf(rat, neighbour), Is.True);
            Assert.That(Living(sim).IsAliveInLocationOf(stranger, neighbour), Is.False);
        }

        [Test]
        public void IsAliveInLocationOf_NotAlive_NeverReadsTheOthersLocation()
        {
            using var sim = NewSim();
            var noLocation = sim.CreateStatEntity(100, 100);

            Assert.That(Living(sim).IsAliveInLocationOf(Entity.Null, noLocation), Is.False);
        }

        /// <summary>The credit rule of damage over time, projectiles and the kill tool.</summary>
        [Test]
        public void CreditedSource_OnlyAliveInTheTargetsLocation()
        {
            using var sim = NewSim();
            var target = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            var neighbour = sim.SpawnEnemy("rat", Arena, new float2(4.5f, 1.5f));
            var stranger = sim.SpawnEnemy("rat", "field", new float2(2.5f, 1.5f));
            var dead = sim.SpawnEnemy("rat", Arena, new float2(6.5f, 1.5f));
            sim.EntityManager.SetComponentEnabled<Dead>(dead, true);
            var living = Living(sim);

            Assert.That(living.CreditedSource(neighbour, target), Is.EqualTo(neighbour));
            Assert.That(living.CreditedSource(stranger, target), Is.EqualTo(Entity.Null));
            Assert.That(living.CreditedSource(dead, target), Is.EqualTo(Entity.Null));
            Assert.That(living.CreditedSource(Entity.Null, target), Is.EqualTo(Entity.Null));
        }

        [Test]
        public void IsStillAliveInLocationOf_FallenSince_False()
        {
            using var sim = NewSim();
            var hero = sim.Hire("hero", "warrior");
            sim.SendGroup(sim.CreateGroup(hero), Arena);
            var rat = sim.SpawnEnemy("rat", Arena, new float2(2.5f, 1.5f));
            var stranger = sim.SpawnEnemy("rat", "field", new float2(2.5f, 1.5f));
            var fall = sim.EntityManager.GetComponentData<Fallen>(hero);
            fall.Tick = 10;
            sim.EntityManager.SetComponentData(hero, fall);
            var living = Living(sim);
            var fallen = sim.GetLookup<Fallen>();

            Assert.That(living.IsStillAliveInLocationOf(hero, rat, 11, fallen), Is.True, "it fell before");
            Assert.That(living.IsStillAliveInLocationOf(hero, rat, 10, fallen), Is.False, "in that tick");
            Assert.That(living.IsStillAliveInLocationOf(hero, rat, 9, fallen), Is.False, "later");
            Assert.That(living.IsStillAliveInLocationOf(hero, stranger, 11, fallen), Is.False, "in another location");
            Assert.That(living.IsStillAliveInLocationOf(rat, hero, 0, fallen), Is.True, "an enemy never falls");
        }

        private SimTestWorld NewSim()
        {
            return new SimTestWorld(decisions: false, ticks: 1);
        }

        private LivingUnits Living(SimTestWorld sim)
        {
            return new LivingUnits(sim.GetLookup<Team>(), sim.GetLookup<Dead>(), sim.EntityManager);
        }

        private int ArenaIndex(SimTestWorld sim)
        {
            return sim.EntityManager.GetComponentData<Location>(sim.GetLocation(Arena)).Index;
        }
    }
}
