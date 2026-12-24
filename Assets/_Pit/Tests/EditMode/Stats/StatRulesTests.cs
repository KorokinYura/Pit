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

        [Test]
        public void MaxMana_LikeOtherStats_NeverNegative()
        {
            var baseStats = new StatBlock { MaxHp = 100, MaxMana = 100 };

            Assert.That(Calc(baseStats, (StatType.MaxMana, 20, 0), (StatType.MaxMana, 0, 50)).MaxMana, Is.EqualTo(180), "(100 + 20) * 150 / 100");
            Assert.That(Calc(baseStats, (StatType.MaxMana, -500, 0)).MaxMana, Is.EqualTo(0));
        }

        [Test]
        public void ShotRange_FlatAdds()
        {
            var baseStats = new StatBlock { MaxHp = 100 };

            Assert.That(Calc(baseStats).ShotRange, Is.EqualTo(0));
            Assert.That(Calc(baseStats, (StatType.ShotRange, 10, 0), (StatType.ShotRange, 5, 0)).ShotRange, Is.EqualTo(15));
            Assert.That(Calc(baseStats, (StatType.ShotRange, 10, 0), (StatType.ShotRange, 0, 50)).ShotRange, Is.EqualTo(15));
            Assert.That(Calc(baseStats, (StatType.ShotRange, -10, 0)).ShotRange, Is.EqualTo(0), "never below 0");
        }

        [Test]
        public void ShotMagic_FlatAdds_NeverBelowZero()
        {
            var baseStats = new StatBlock { MaxHp = 100 };

            Assert.That(Calc(baseStats).ShotMagic, Is.EqualTo(0));
            Assert.That(Calc(baseStats, (StatType.ShotMagic, 60, 0), (StatType.ShotMagic, 20, 0)).ShotMagic, Is.EqualTo(80));
            Assert.That(Calc(baseStats, (StatType.ShotMagic, 60, 0), (StatType.ShotMagic, -100, 0)).ShotMagic, Is.EqualTo(0));
        }

        [Test]
        public void DamageDealt_FlatAdds_NeverBelowMinusHundred()
        {
            var baseStats = new StatBlock { MaxHp = 100 };

            Assert.That(Calc(baseStats).DamageDealt, Is.EqualTo(0), "as it is without modifiers");
            Assert.That(Calc(baseStats, (StatType.DamageDealt, -50, 0), (StatType.DamageDealt, 20, 0)).DamageDealt, Is.EqualTo(-30));
            Assert.That(Calc(baseStats, (StatType.DamageDealt, -50, 0), (StatType.DamageDealt, 0, 50)).DamageDealt, Is.EqualTo(-75));
            Assert.That(Calc(baseStats, (StatType.DamageDealt, -80, 0), (StatType.DamageDealt, -80, 0)).DamageDealt, Is.EqualTo(-100), "no damage at all is the least");
        }

        [Test]
        public void Resistance_SumsModifiers_WithinZeroAndHundred()
        {
            var baseStats = new StatBlock { MaxHp = 100, Resistance = 20 };

            Assert.That(Calc(baseStats).Resistance, Is.EqualTo(20));
            Assert.That(Calc(baseStats, (StatType.Resistance, 20, 0), (StatType.Resistance, 0, 50)).Resistance, Is.EqualTo(60), "(20 + 20) * 150 / 100");
            Assert.That(Calc(baseStats, (StatType.Resistance, 90, 0)).Resistance, Is.EqualTo(100));
            Assert.That(Calc(baseStats, (StatType.Resistance, -30, 0)).Resistance, Is.Zero);
        }

        /// <summary>A stat left out of any part of the block would be lost on its way or unseen by a comparison.</summary>
        [Test]
        public void StatBlock_EveryStat_SetGetAndEquals()
        {
            foreach (StatType stat in System.Enum.GetValues(typeof(StatType)))
            {
                var block = default(StatBlock);
                block.Set(stat, 7);

                Assert.That(block.Get(stat), Is.EqualTo(7), stat.ToString());
                Assert.That(block.Equals(default), Is.False, stat.ToString());
            }
        }

        /// <summary>1% of a maximum of 105 is 1.05 points: no part of it is lost.</summary>
        [Test]
        public void Regen_OnePercentOfMax_InHundredths()
        {
            var stats = Calc(Regenerating(hpPermille: 10, manaPermille: 20), new StatBlock { MaxHp = 105, MaxMana = 100 }, (StatType.MaxMana, 5, 0));

            Assert.That((stats.HpRegen, stats.ManaRegen), Is.EqualTo((105, 210)), "1% of 105, 2% of the final 105");
        }

        [Test]
        public void Regen_FlatAndPercent()
        {
            var baseStats = new StatBlock { MaxHp = 100, MaxMana = 100 };

            var stats = Calc(Regenerating(10, 10), baseStats, (StatType.HpRegen, 2, 0), (StatType.HpRegen, 0, 50), (StatType.ManaRegen, 1, 0), (StatType.ManaRegen, 0, -50));

            Assert.That((stats.HpRegen, stats.ManaRegen), Is.EqualTo((450, 100)), "(1 + 2 points) * 150%, (1 + 1 points) * 50%");
        }

        [Test]
        public void Regen_NeverNegative_HugeMaximumDoesNotOverflow()
        {
            var rules = Regenerating(1000, 10);

            Assert.That(Calc(rules, new StatBlock { MaxHp = 100, MaxMana = 100 }, (StatType.ManaRegen, -50, 0)).ManaRegen, Is.EqualTo(0));
            Assert.That(Calc(rules, new StatBlock { MaxHp = 20_000_000, MaxMana = 100 }, (StatType.HpRegen, 0, 100)).HpRegen, Is.EqualTo(int.MaxValue));
        }

        private StatRules Regenerating(int hpPermille, int manaPermille)
        {
            var rules = new TestConfig().CreateStatRules();
            rules.HpRegenPermille = hpPermille;
            rules.ManaRegenPermille = manaPermille;
            return rules;
        }

        private StatBlock Calc(int attack, params (StatType stat, int flat, int percent)[] modifiers)
        {
            return Calc(new StatBlock { MaxHp = 100, Attack = attack, AttackSpeed = 100, MoveSpeed = 100 }, modifiers);
        }

        private StatBlock Calc(StatBlock baseStats, params (StatType stat, int flat, int percent)[] modifiers)
        {
            return Calc(new TestConfig().CreateStatRules(), baseStats, modifiers);
        }

        private StatBlock Calc(StatRules rules, StatBlock baseStats, params (StatType stat, int flat, int percent)[] modifiers)
        {
            // CalculateFinalStats reads a DynamicBuffer, so the modifiers live on an entity in a throwaway world.
            using var world = new World("StatRulesTest");
            var entity = world.EntityManager.CreateEntity();
            var buffer = world.EntityManager.AddBuffer<StatModifier>(entity);
            foreach (var (stat, flat, percent) in modifiers)
            {
                buffer.Add(new StatModifier { Stat = stat, Flat = flat, Percent = percent });
            }

            return rules.CalculateFinalStats(baseStats, buffer);
        }
    }
}
