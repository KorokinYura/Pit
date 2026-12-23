using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Core;
using Pit.Sim.Stats;
using Pit.Tests.Support;
using Unity.Mathematics;
using Random = Unity.Mathematics.Random;

namespace Pit.Tests.Combat
{
    public sealed class CombatRulesTests
    {
        [Test]
        public void Damage_FloorsAtOne()
        {
            Assert.That(Combat().CalculateDamage(5, 100, 50, 0, 0, 0), Is.EqualTo(1));
        }

        [Test]
        public void Damage_Percent()
        {
            Assert.That(Combat().CalculateDamage(20, 50, 4, 0, 0, 0), Is.EqualTo(6));
        }

        [Test]
        public void Damage_TwoParts_EachCutByItsDefense()
        {
            Assert.That(Combat().CalculateDamage(20, 100, 5, 10, 50, 2), Is.EqualTo(18), "20 * 100% - 5 = 15, plus 10 * 50% - 2 = 3");
            Assert.That(Combat().CalculateDamage(20, 100, 8, 10, 50, 1), Is.EqualTo(16), "20 - 8 = 12, plus 5 - 1 = 4; with the defenses swapped 19 + 0 = 19");
        }

        [Test]
        public void Damage_PartBelowItsDefense_AddsZero()
        {
            Assert.That(Combat().CalculateDamage(20, 100, 5, 10, 50, 40), Is.EqualTo(15), "the magic part 5 - 40 adds 0 and takes nothing from the physical 15");
            Assert.That(Combat().CalculateDamage(20, 100, 50, 10, 100, 2), Is.EqualTo(8), "the physical part 20 - 50 adds 0 and takes nothing from the magic 8");
        }

        [Test]
        public void Damage_OnlyMagic_FlooredAtMinDamage()
        {
            var rules = Combat();
            rules.MinDamage = 3;

            Assert.That(rules.CalculateDamage(100, 0, 0, 5, 100, 50), Is.EqualTo(3), "physical attack without a physical percent adds nothing");
            Assert.That(rules.CalculateDamage(100, 0, 0, 20, 100, 2), Is.EqualTo(18));
        }

        [Test]
        public void Damage_NoPercents_Zero()
        {
            Assert.That(Combat().CalculateDamage(20, 0, 0, 20, 0, 0), Is.EqualTo(0));
        }

        [Test]
        public void Damage_HugeAttack_ClampsInsteadOfOverflowing()
        {
            Assert.That(Combat().CalculateDamage(1_000_000, 300, 0, 0, 0, 0), Is.EqualTo(3_000_000));
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, 0, 0, 0, 0), Is.EqualTo(int.MaxValue));
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, int.MaxValue, 0, 0, 0), Is.EqualTo(int.MaxValue), "defense subtracts from the wide value");
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, 0, int.MaxValue, 300, 0), Is.EqualTo(int.MaxValue), "both parts summed wide");
        }

        [Test]
        public void Crit_HugeHit_ClampsInsteadOfOverflowing()
        {
            Assert.That(Combat().ApplyCrit(1_000_000, 3000), Is.EqualTo(30_000_000));
            Assert.That(Combat().ApplyCrit(int.MaxValue, 200), Is.EqualTo(int.MaxValue));
        }

        [TestCase(10, 0, 10)]
        [TestCase(10, -50, 5)]
        [TestCase(11, -50, 6, Description = "5.5, half up")]
        [TestCase(10, 25, 13, Description = "12.5, half up")]
        [TestCase(1, -50, 1)]
        [TestCase(1, -60, 1, Description = "0.4 rounds to 0, but a hit takes at least MinDamage")]
        [TestCase(1000, -100, 1)]
        [TestCase(int.MaxValue, 100, int.MaxValue)]
        [TestCase(int.MaxValue, 0, int.MaxValue)]
        public void DamageDealt_PercentPoints_HalfUp_NeverBelowMinDamage(int damage, int damageDealt, int expected)
        {
            Assert.That(Combat().ApplyDamageDealt(damage, damageDealt), Is.EqualTo(expected));
        }

        [Test]
        public void Heal_PercentOfMaxHpAtLeastOne()
        {
            Assert.That(Combat().CalculateHeal(100, 40, 0, 0, 0), Is.EqualTo(40));
            Assert.That(Combat().CalculateHeal(99, 40, 0, 0, 0), Is.EqualTo(39));
            Assert.That(Combat().CalculateHeal(1, 1, 0, 0, 0), Is.EqualTo(1));
            Assert.That(Combat().CalculateHeal(100, 0, 0, 0, 0), Is.EqualTo(0));
            Assert.That(Combat().CalculateHeal(5, 10, 0, 0, 0), Is.EqualTo(1), "a tiny pool still heals 1");
        }

        [Test]
        public void Heal_FlatAmountAddsToPercent()
        {
            Assert.That(Combat().CalculateHeal(100, 0, 30, 0, 0), Is.EqualTo(30));
            Assert.That(Combat().CalculateHeal(100, 10, 30, 0, 0), Is.EqualTo(40));
            Assert.That(Combat().CalculateHeal(0, 0, 1, 0, 0), Is.EqualTo(1));
            Assert.That(Combat().CalculateHeal(1000, 100, int.MaxValue, 0, 0), Is.EqualTo(int.MaxValue), "no overflow");
        }

        /// <summary>The flat amount, the share of the target's max health and the share of the healer's magic attack, each rounded down.</summary>
        [Test]
        public void Heal_AllThreePartsAddUp()
        {
            Assert.That(Combat().CalculateHeal(100, 0, 0, 20, 150), Is.EqualTo(30), "magic attack alone");
            Assert.That(Combat().CalculateHeal(100, 10, 5, 20, 150), Is.EqualTo(45), "5 + 10 + 30");
            Assert.That(Combat().CalculateHeal(99, 10, 5, 21, 150), Is.EqualTo(45), "5 + 9.9 + 31.5");
            Assert.That(Combat().CalculateHeal(100, 0, 0, 0, 150), Is.EqualTo(1), "a healer without magic attack still heals 1");
            Assert.That(Combat().CalculateHeal(100, 40, 0, 1000, 0), Is.EqualTo(40), "magic attack counts only by its percent");
            Assert.That(Combat().CalculateHeal(100, 0, 0, int.MaxValue, 200), Is.EqualTo(int.MaxValue), "no overflow");
        }

        [Test]
        public void AttackSpeed_ShortensBasicCooldown()
        {
            Assert.That(Combat().CalculateCooldownTicks(10, true, 200), Is.EqualTo(5));
        }

        [Test]
        public void AttackSpeed_DoesNotChangeOtherSkillCooldowns()
        {
            Assert.That(Combat().CalculateCooldownTicks(150, false, 200), Is.EqualTo(150));
        }

        [TestCase(0, 100, 0)]
        [TestCase(4, 100, 4)]
        [TestCase(4, 200, 2)]
        [TestCase(4, 300, 1)]
        [TestCase(1, 1000, 1)]
        public void ImpactTicks_ScaledBySpeed_AtLeastOneUnlessZero(int baseImpactTicks, int speedPercent, int expected)
        {
            Assert.That(Combat().CalculateImpactTicks(baseImpactTicks, speedPercent), Is.EqualTo(expected));
        }

        /// <summary>As an impact's, but two hits never land in one tick.</summary>
        [TestCase(3, 100, 3)]
        [TestCase(3, 150, 2)]
        [TestCase(3, 50, 6)]
        [TestCase(3, 500, 1)]
        [TestCase(0, 100, 1)]
        public void HitInterval_ScaledBySpeed_AtLeastOne(int baseIntervalTicks, int speedPercent, int expected)
        {
            Assert.That(Combat().CalculateHitInterval(baseIntervalTicks, speedPercent), Is.EqualTo(expected));
        }

        [TestCase(true, SkillKind.Physical, 150)]
        [TestCase(true, SkillKind.Magic, 150)]
        [TestCase(false, SkillKind.Physical, 150)]
        [TestCase(false, SkillKind.Magic, 300)]
        public void SwingSpeed_AttackSpeedForBasicAndPhysical_CastSpeedForMagic(bool isBasicAttack, SkillKind kind, int expected)
        {
            var stats = new StatBlock { AttackSpeed = 150, CastSpeed = 300 };

            Assert.That(Combat().SwingSpeedOf(stats, isBasicAttack, kind), Is.EqualTo(expected));
        }

        [TestCase(true, SkillKind.Magic, 10, 110)]
        [TestCase(false, SkillKind.Physical, 20, 120)]
        [TestCase(false, SkillKind.Magic, 30, 130)]
        public void Crit_PairOfTheAttack(bool isBasicAttack, SkillKind kind, int chance, int power)
        {
            var stats = new StatBlock
            {
                BasicCritChance = 10, BasicCritPower = 110,
                PhysicalCritChance = 20, PhysicalCritPower = 120,
                MagicCritChance = 30, MagicCritPower = 130,
            };

            Assert.That(Combat().CritOf(stats, isBasicAttack, kind), Is.EqualTo(new int2(chance, power)));
        }

        [Test]
        public void ApplySpread_ZeroSpread_DrawsNothing()
        {
            var random = new SimRandom { Value = new Random(7) };
            var before = random.Value.state;

            Assert.That(Combat().ApplySpread(ref random, 100), Is.EqualTo(100));
            Assert.That(random.Value.state, Is.EqualTo(before));
        }

        [Test]
        public void ApplySpread_StaysWithinPercent()
        {
            var rules = Combat(spread: 10);
            var random = new SimRandom { Value = new Random(7) };
            int lowest = int.MaxValue;
            int highest = int.MinValue;

            for (int i = 0; i < 10_000; i++)
            {
                int damage = rules.ApplySpread(ref random, 100);
                lowest = math.min(lowest, damage);
                highest = math.max(highest, damage);
            }

            Assert.That((lowest, highest), Is.EqualTo((90, 110)));
        }

        [Test]
        public void ApplySpread_RoundsHalfUp()
        {
            var rules = Combat(spread: 10);
            var random = new SimRandom { Value = new Random(7) };
            var seen = new System.Collections.Generic.HashSet<int>();

            for (int i = 0; i < 2000; i++)
            {
                seen.Add(rules.ApplySpread(ref random, 12));
            }

            Assert.That(seen, Is.EquivalentTo(new[] { 11, 12, 13 }));
        }

        [Test]
        public void ApplySpread_NeverBelowMinDamage()
        {
            var rules = Combat(spread: 50);
            var random = new SimRandom { Value = new Random(7) };

            for (int i = 0; i < 1000; i++)
            {
                Assert.That(rules.ApplySpread(ref random, 1), Is.GreaterThanOrEqualTo(1));
            }
        }

        [Test]
        public void ApplySpread_LargeDamage_NoOverflow()
        {
            var rules = Combat(spread: 100);
            var random = new SimRandom { Value = new Random(7) };

            for (int i = 0; i < 1000; i++)
            {
                Assert.That(rules.ApplySpread(ref random, int.MaxValue), Is.LessThanOrEqualTo(int.MaxValue).And.GreaterThanOrEqualTo(1));
            }
        }

        private CombatRules Combat(int spread = 0)
        {
            var rules = new TestConfig().CreateCombatRules();
            rules.DamageSpreadPercent = spread;
            return rules;
        }
    }
}
