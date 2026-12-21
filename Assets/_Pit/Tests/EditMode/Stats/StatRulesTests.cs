using NUnit.Framework;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Stats
{
    public sealed class StatRulesTests
    {
        [Test]
        public void Blocks_DifferInAnyStat([Values] StatType stat)
        {
            var block = default(StatBlock);
            block.Set(stat, 1);

            Assert.That(block.Equals(default), Is.False);
            var same = default(StatBlock);
            same.Set(stat, 1);
            Assert.That(block.Equals(same), Is.True);
            Assert.That(block.GetHashCode(), Is.EqualTo(same.GetHashCode()));
        }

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
        public void MaxHp_NeverBelowOne()
        {
            var stats = Calc(new StatBlock { MaxHp = 100, AttackSpeed = 100, MoveSpeed = 100 }, (StatType.MaxHp, 0, -100));
            Assert.That(stats.MaxHp, Is.EqualTo(1), "modifiers alone never kill a unit");
        }

        [Test]
        public void SpeedFloor()
        {
            Assert.That(Calc(attack: 1, (StatType.AttackSpeed, 0, -500)).AttackSpeed, Is.EqualTo(10));
        }

        [Test]
        public void FinalStats_CastSpeed_FlooredAtMinSpeed()
        {
            var stats = Calc(new StatBlock { MaxHp = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 }, (StatType.CastSpeed, -500, 0));
            Assert.That(stats.CastSpeed, Is.EqualTo(10));
        }

        [Test]
        public void FinalStats_CastSpeed_ModifiedLikeAttackSpeed()
        {
            var baseStats = new StatBlock { MaxHp = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100 };
            var modifiers = new[] { (StatType.CastSpeed, 20, 0), (StatType.CastSpeed, 0, 10) };
            var asAttack = new[] { (StatType.AttackSpeed, 20, 0), (StatType.AttackSpeed, 0, 10) };

            Assert.That(Calc(baseStats, modifiers).CastSpeed, Is.EqualTo(132), "(100 + 20) * 110 / 100");
            Assert.That(Calc(baseStats, modifiers).CastSpeed, Is.EqualTo(Calc(baseStats, asAttack).AttackSpeed));
        }

        [Test]
        public void ModifiersOfOtherStats_DoNotLeak()
        {
            var stats = Calc(attack: 10, (StatType.Defense, 5, 100));
            Assert.That(stats.Attack, Is.EqualTo(10));
            Assert.That(stats.Defense, Is.EqualTo(10));
        }

        [Test]
        public void CritStats_FlatPercentAndBounds()
        {
            var baseStats = new StatBlock { MaxHp = 100, AttackSpeed = 100, MoveSpeed = 100, PhysicalCritChance = 50, MagicCritChance = 990, BasicCritPower = 200, MagicCritPower = 200 };

            var stats = Calc(baseStats, (StatType.PhysicalCritChance, 30, 0), (StatType.MagicCritChance, 50, 0), (StatType.BasicCritPower, -150, 0), (StatType.MagicCritPower, 0, 25));

            Assert.That(stats.PhysicalCritChance, Is.EqualTo(80));
            Assert.That(stats.MagicCritChance, Is.EqualTo(1000), "chances stop at 1000 permille");
            Assert.That(stats.BasicCritPower, Is.EqualTo(100), "a crit never hits weaker than a normal hit");
            Assert.That(stats.PhysicalCritPower, Is.EqualTo(100), "a power left at 0 is raised to 100 as well");
            Assert.That(stats.MagicCritPower, Is.EqualTo(250), "200 + 25%");
        }

        [Test]
        public void MagicStats_SumModifiers()
        {
            var baseStats = new StatBlock { MaxHp = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100, Attack = 10, Defense = 4, MagicAttack = 10, MagicDefense = 2 };

            var stats = Calc(baseStats, (StatType.MagicAttack, 10, 0), (StatType.MagicAttack, 0, 50), (StatType.MagicDefense, 3, 0), (StatType.MagicDefense, -20, 0));

            Assert.That(stats.MagicAttack, Is.EqualTo(30), "(10 + 10) * 150 / 100");
            Assert.That(stats.MagicDefense, Is.EqualTo(0), "never negative");
            Assert.That((stats.Attack, stats.Defense), Is.EqualTo((10, 4)), "the physical stats untouched");
        }

        private StatBlock Calc(int attack, params (StatType stat, int flat, int percent)[] modifiers)
        {
            return Calc(new StatBlock { MaxHp = 100, Attack = attack, AttackSpeed = 100, MoveSpeed = 100 }, modifiers);
        }

        private StatBlock Calc(StatBlock baseStats, params (StatType stat, int flat, int percent)[] modifiers)
        {
            // CalculateFinalStats reads a DynamicBuffer, so the modifiers live on an entity in a throwaway world.
            using var world = new World("StatRulesTest");
            var entity = world.EntityManager.CreateEntity();
            var buffer = world.EntityManager.AddBuffer<StatModifier>(entity);
            foreach (var (stat, flat, percent) in modifiers)
            {
                buffer.Add(new StatModifier { Stat = stat, Flat = flat, Percent = percent });
            }

            return new TestConfig().CreateStatRules().CalculateFinalStats(baseStats, buffer);
        }
    }
}
