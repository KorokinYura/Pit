using NUnit.Framework;
using Pit.Sim.Locations;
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
