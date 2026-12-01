using NUnit.Framework;
using Pit.Sim.Stats;
using Pit.Tests.Support;

namespace Pit.Tests.Stats
{
    public sealed class RecalculateStatsSystemTests
    {
        [Test]
        public void System_RecalculatesDirtyAndClampsHealth()
        {
            using var sim = new SimTestWorld();
            var unit = sim.CreateStatEntity(maxHp: 100, currentHp: 100);
            sim.EntityManager.GetBuffer<StatModifier>(unit).Add(new StatModifier { Stat = StatType.MaxHp, Flat = -40 });
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp, Is.EqualTo(60));
            Assert.That(sim.EntityManager.GetComponentData<Health>(unit).Current, Is.EqualTo(60));
            Assert.That(sim.EntityManager.IsComponentEnabled<StatsDirty>(unit), Is.False);
        }

        [Test]
        public void CleanEntity_IsNotRecalculated()
        {
            using var sim = new SimTestWorld();
            var unit = sim.CreateStatEntity(maxHp: 100, currentHp: 100);
            sim.Tick();
            sim.EntityManager.GetBuffer<StatModifier>(unit).Add(new StatModifier { Stat = StatType.MaxHp, Flat = -40 });
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp, Is.EqualTo(100));
        }

        [Test]
        public void HigherMaxHp_DoesNotHeal()
        {
            using var sim = new SimTestWorld();
            var unit = sim.CreateStatEntity(maxHp: 100, currentHp: 50);
            sim.EntityManager.GetBuffer<StatModifier>(unit).Add(new StatModifier { Stat = StatType.MaxHp, Flat = 40 });
            sim.Tick();
            Assert.That(sim.EntityManager.GetComponentData<FinalStats>(unit).Value.MaxHp, Is.EqualTo(140));
            Assert.That(sim.EntityManager.GetComponentData<Health>(unit).Current, Is.EqualTo(50));
        }
    }
}
