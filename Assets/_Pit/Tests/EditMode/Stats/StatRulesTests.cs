using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Entities;

namespace Pit.Tests.Stats
{
    public sealed class StatRulesTests
    {
        /// <summary>Every stat but the base stats, which have a block of their own.</summary>
        private static IEnumerable<StatType> BlockStats => Enum.GetValues(typeof(StatType)).Cast<StatType>().Where(stat => !default(BaseStatBlock).Holds(stat));

        [Test]
        public void Blocks_DifferInAnyStat([ValueSource(nameof(BlockStats))] StatType stat)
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
            Assert.That(Calc(attack: 10, (StatType.Attack, 10, 0), (StatType.Attack, 0, 50)).Attack, Is.EqualTo(3000), "(10 + 10) * 150%, in hundredths");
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
            Assert.That(stats.MaxHp, Is.EqualTo(StatRules.Point), "modifiers alone never kill a unit");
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
            Assert.That(stats.Attack, Is.EqualTo(1000));
            Assert.That(stats.Defense, Is.EqualTo(1000));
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
            var baseStats = new StatBlock { MaxHp = 100, AttackSpeed = 100, MoveSpeed = 100, CastSpeed = 100, Attack = 10, Defense = 4, MagicAttack = 10, MagicDefense = 20 };

            var stats = Calc(baseStats, (StatType.MagicAttack, 10, 0), (StatType.MagicAttack, 0, 50), (StatType.MagicDefense, 13, 0), (StatType.MagicDefense, 0, -50));

            Assert.That(stats.MagicAttack, Is.EqualTo(3000), "(10 + 10) * 150%");
            Assert.That(stats.MagicDefense, Is.EqualTo(1650), "(20 + 13) * 50%");
            Assert.That((stats.Attack, stats.Defense), Is.EqualTo((1000, 400)), "the physical stats untouched");
        }

        /// <summary>They keep the hundredths a percent leaves; the others stay whole.</summary>
        [Test]
        public void HealthAttacksAndDefenses_InHundredths([Values(StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense)] StatType stat)
        {
            var baseStats = new StatBlock { AttackSpeed = 105, MaxMana = 105 };
            baseStats.Set(stat, 105);

            var stats = Calc(baseStats, (stat, 0, -5), (StatType.AttackSpeed, 0, -5), (StatType.MaxMana, 0, -5));

            Assert.That((stats.Get(stat), stats.AttackSpeed, stats.MaxMana), Is.EqualTo((9975, 99, 99)), "95% of 105");
        }

        /// <summary>A hit is divided by it, so no debuffs take it all away.</summary>
        [Test]
        public void Defenses_NeverBelowAPoint([Values(StatType.Defense, StatType.MagicDefense)] StatType stat)
        {
            var baseStats = new StatBlock { MaxHp = 100, Defense = 60, MagicDefense = 60 };

            Assert.That(Calc(baseStats, (stat, 0, -80), (stat, 0, -80)).Get(stat), Is.EqualTo(StatRules.Point), "several debuffs together");
            Assert.That(Calc(baseStats, (stat, -500, 0)).Get(stat), Is.EqualTo(StatRules.Point));
            Assert.That(Calc(baseStats, (stat, -500, -500)).Get(stat), Is.EqualTo(StatRules.Point), "two debuffs never multiply into a bonus");
            Assert.That(Calc(new StatBlock { MaxHp = 100 }).Get(stat), Is.EqualTo(StatRules.Point), "none of its own");
        }

        /// <summary>A flat and a percent that each take more than there is never multiply into a gain.</summary>
        [TestCase(StatType.MaxHp, StatRules.Point)]
        [TestCase(StatType.Attack, 0)]
        [TestCase(StatType.MagicAttack, 0)]
        [TestCase(StatType.MaxMana, 0)]
        [TestCase(StatType.DebuffResist, 0)]
        [TestCase(StatType.BasicCritChance, 0)]
        [TestCase(StatType.BasicCritPower, StatRules.MinCritPower)]
        [TestCase(StatType.Resistance, 0)]
        [TestCase(StatType.HpRegen, 0)]
        [TestCase(StatType.ManaRegen, 0)]
        public void FlatAndPercentBothBelowNothing_TheFloor(StatType stat, int floor)
        {
            var baseStats = new StatBlock { MaxHp = 100, MaxMana = 100, Attack = 60, MagicAttack = 60, BasicCritPower = 200 };

            Assert.That(Calc(baseStats, (stat, -900, -500)).Get(stat), Is.EqualTo(floor));
        }

        [Test]
        public void HugeStats_ClampInsteadOfOverflowing([Values(StatType.MaxHp, StatType.Attack, StatType.MagicAttack, StatType.Defense, StatType.MagicDefense)] StatType stat)
        {
            var baseStats = default(StatBlock);
            baseStats.Set(stat, int.MaxValue);

            Assert.That(Calc(baseStats, (stat, 1000, 0), (stat, 0, 300)).Get(stat), Is.EqualTo(int.MaxValue));
        }

        /// <summary>What a unit has until its modifiers are first counted (UnitFactory, CharacterFactory).</summary>
        [Test]
        public void WithoutModifiers_AsWithNone()
        {
            var rules = Regenerating(10, 10);
            var baseStats = new StatBlock { MaxHp = 105, Attack = 7, MagicDefense = 60, AttackSpeed = 100, MaxMana = 50, Resistance = 20 };

            Assert.That(rules.CalculateFinalStats(baseStats), Is.EqualTo(Calc(rules, baseStats)));
            Assert.That(rules.CalculateFinalStats(baseStats).MaxHp, Is.EqualTo(10500));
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
            Assert.That(Calc(baseStats, (StatType.DamageDealt, -80, -500)).DamageDealt, Is.EqualTo(0), "a cut never turns into a bonus");
        }

        [Test]
        public void HealDealt_FlatAdds_NeverBelowMinusHundred()
        {
            var baseStats = new StatBlock { MaxHp = 100 };

            Assert.That(Calc(baseStats).HealDealt, Is.EqualTo(0), "as it is without modifiers");
            Assert.That(Calc(baseStats, (StatType.HealDealt, 20, 0), (StatType.HealDealt, 15, 0)).HealDealt, Is.EqualTo(35));
            Assert.That(Calc(baseStats, (StatType.HealDealt, -80, 0), (StatType.HealDealt, -80, 0)).HealDealt, Is.EqualTo(-100));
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

        /// <summary>A stat left out of any part of its block would be lost on its way or unseen by a comparison.</summary>
        [Test]
        public void EveryStat_SetGetAndEquals_InItsBlock()
        {
            foreach (StatType stat in System.Enum.GetValues(typeof(StatType)))
            {
                if (default(BaseStatBlock).Holds(stat))
                {
                    var six = default(BaseStatBlock);
                    six.Set(stat, 7);
                    Assert.That((six.Get(stat), six.Equals(default)), Is.EqualTo((7, false)), stat.ToString());
                    Assert.That(() => default(StatBlock).Get(stat), Throws.TypeOf<System.ArgumentOutOfRangeException>(), "only modifiers name it");
                    continue;
                }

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

        /// <summary>A shield's, a passive's and a buff's chance add up in points.</summary>
        [Test]
        public void BlockChance_FlatsAddUp()
        {
            var block = new StatBlock { MaxHp = 100 };

            Assert.That(Calc(block, (StatType.BlockChance, 200, 0)).BlockChance, Is.EqualTo(200));
            Assert.That(Calc(block, (StatType.BlockChance, 200, 0), (StatType.BlockChance, 150, 0)).BlockChance, Is.EqualTo(350));
            Assert.That(Calc(block, (StatType.BlockChance, 200, 0), (StatType.BlockChance, 150, 0), (StatType.BlockChance, 200, 0)).BlockChance, Is.EqualTo(550));
        }

        [Test]
        public void BlockChance_BetweenZeroAndTheCap()
        {
            var rules = new TestConfig().CreateStatRules();
            rules.MaxBlockChance = 900;

            Assert.That(Calc(rules, default, (StatType.BlockChance, 200, 0), (StatType.BlockChance, 700, 0)).BlockChance, Is.EqualTo(900));
            Assert.That(Calc(rules, default, (StatType.BlockChance, 200, 0), (StatType.BlockChance, 701, 0)).BlockChance, Is.EqualTo(900));
            Assert.That(Calc(rules, default, (StatType.BlockChance, 200, 0), (StatType.BlockChance, -300, 0)).BlockChance, Is.EqualTo(0));
        }

        /// <summary>The percents of Defense, so that a bonus to it leaves the share a block lets through as it was.</summary>
        [Test]
        public void BlockDefense_GrowsWithDefensesPercents()
        {
            var modifiers = new[] { (StatType.BlockDefense, 90, 0), (StatType.Defense, 90, 30), (StatType.Defense, 0, 15), (StatType.MagicDefense, 0, 50) };

            var stats = Calc(default(StatBlock), modifiers);

            Assert.That(stats.BlockDefense, Is.EqualTo(13050), "90 * 145%");
            Assert.That(stats.BlockDefense, Is.EqualTo(stats.Defense));
        }

        /// <summary>No shield, no block: it has no floor as the defenses do.</summary>
        [Test]
        public void BlockDefense_ZeroStaysZero()
        {
            Assert.That(Calc(new StatBlock { Defense = 100 }, (StatType.Defense, 50, 100)).BlockDefense, Is.EqualTo(0));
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
