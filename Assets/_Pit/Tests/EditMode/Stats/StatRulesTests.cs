using NUnit.Framework;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Stats
{
    public sealed class StatRulesTests
    {
        [Test]
        public void FlatThenPercent()
        {
            Assert.That(Calc(attack: 10, (StatType.Attack, 10, 0), (StatType.Attack, 0, 50)).Attack, Is.EqualTo(30));
        }

        [Test]
        public void NeverNegative()
        {
            Assert.That(Calc(attack: 5, (StatType.Attack, -50, 0)).Attack, Is.EqualTo(0));
        }

        [Test]
        public void SpeedFloor()
        {
            Assert.That(Calc(attack: 1, (StatType.AttackSpeed, 0, -500)).AttackSpeed, Is.EqualTo(10));
        }

        [Test]
        public void ModifiersOfOtherStats_DoNotLeak()
        {
            var stats = Calc(attack: 10, (StatType.Defense, 5, 100));
            Assert.That(stats.Attack, Is.EqualTo(10));
            Assert.That(stats.Defense, Is.EqualTo(10));
        }

        private StatBlock Calc(int attack, params (StatType stat, int flat, int percent)[] modifiers)
        {
            // CalculateFinalStats reads a DynamicBuffer, so the modifiers live on an entity in a throwaway world.
            using var world = new World("StatRulesTest");
            var entity = world.EntityManager.CreateEntity();
            var buffer = world.EntityManager.AddBuffer<StatModifier>(entity);
            foreach (var (stat, flat, percent) in modifiers)
            {
                buffer.Add(new StatModifier { Stat = stat, Flat = flat, Percent = percent });
            }

            var baseStats = new StatBlock { MaxHp = 100, Attack = attack, AttackSpeed = 100, MoveSpeed = 100 };
            return new TestConfig().CreateStatRules().CalculateFinalStats(baseStats, buffer);
        }
    }
}
