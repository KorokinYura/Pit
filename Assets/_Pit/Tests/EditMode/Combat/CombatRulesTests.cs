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
        /// <summary>Attack 200, in hundredths: a defense of CombatRules.DefenseUnit lets all of it through, twice that half of it.</summary>
        [TestCase(5000, 40000)]
        [TestCase(10000, 20000)]
        [TestCase(20000, 10000)]
        [TestCase(40000, 5000)]
        public void Damage_DividedByDefense(int defense, int expected)
        {
            Assert.That(Combat().CalculateDamage(20000, 100, defense, 0, 0, 100), Is.EqualTo(expected), "the physical part");
            Assert.That(Combat().CalculateDamage(0, 0, 100, 20000, 100, defense), Is.EqualTo(expected), "the magic part");
        }

        /// <summary>The defense that halves nothing and doubles nothing is the config's.</summary>
        [Test]
        public void Damage_DefenseUnit()
        {
            var rules = Combat();
            rules.DefenseUnit = 50;

            Assert.That(rules.CalculateDamage(20000, 100, 5000, 0, 0, 100), Is.EqualTo(20000));
            Assert.That(rules.CalculateDamage(20000, 100, 10000, 0, 0, 100), Is.EqualTo(10000));
        }

        [Test]
        public void Damage_KeepsHundredths()
        {
            Assert.That(Combat().CalculateDamage(1200, 100, 7340, 0, 0, 100), Is.EqualTo(1634), "12 against 73.4 is 16.348");
            Assert.That(Combat().CalculateDamage(1250, 150, 10000, 0, 0, 100), Is.EqualTo(1875), "150% of 12.5");
        }

        [Test]
        public void Damage_FloorsAtMinDamage()
        {
            Assert.That(Combat().CalculateDamage(500, 100, 100_000_000, 0, 0, 100), Is.EqualTo(100), "a whole point");
            Assert.That(Combat().CalculateDamage(0, 100, 10000, 0, 0, 100), Is.EqualTo(100), "without attack too");

            var rules = Combat();
            rules.MinDamage = 300;
            Assert.That(rules.CalculateDamage(10000, 0, 100, 200, 100, 10000), Is.EqualTo(300), "physical attack without a physical percent adds nothing");
        }

        [Test]
        public void Damage_TwoParts_EachDividedByItsDefense()
        {
            Assert.That(Combat().CalculateDamage(2000, 100, 5000, 1000, 50, 20000), Is.EqualTo(4250), "20 against 50 is 40, plus 5 against 200 is 2.5");
            Assert.That(Combat().CalculateDamage(2000, 100, 20000, 1000, 50, 5000), Is.EqualTo(2000), "with the defenses swapped 10, plus 10");
        }

        [Test]
        public void Damage_NoPercents_Zero()
        {
            Assert.That(Combat().CalculateDamage(2000, 0, 100, 2000, 0, 100), Is.EqualTo(0));
        }

        /// <summary>StatRules never lets a defense below a point; stats that didn't come through it can't divide by zero either.</summary>
        [Test]
        public void Damage_NoDefense_CountsAsOne([Values(0, -500, 1, 99)] int defense)
        {
            int atOne = Combat().CalculateDamage(2000, 100, StatRules.Point, 0, 0, 100);

            Assert.That(atOne, Is.EqualTo(200_000), "precondition: 20 against 1");
            Assert.That(Combat().CalculateDamage(2000, 100, defense, 0, 0, 100), Is.EqualTo(atOne));
            Assert.That(Combat().CalculateDamage(0, 0, 100, 2000, 100, defense), Is.EqualTo(atOne));
        }

        [Test]
        public void Damage_HugeAttack_ClampsInsteadOfOverflowing()
        {
            Assert.That(Combat().CalculateDamage(100_000_000, 300, 10000, 0, 0, 100), Is.EqualTo(300_000_000));
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, 10000, 0, 0, 100), Is.EqualTo(int.MaxValue));
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, 100, int.MaxValue, 300, 100), Is.EqualTo(int.MaxValue), "both parts summed wide");
            Assert.That(Combat().CalculateDamage(int.MaxValue, int.MaxValue, 0, int.MaxValue, int.MaxValue, 0), Is.EqualTo(int.MaxValue), "the largest percents too");
            Assert.That(Combat().CalculateDamage(int.MaxValue, 100, int.MaxValue, 0, 0, 100), Is.EqualTo(10000), "an attack against as much defense is DefenseUnit");
        }

        [Test]
        public void Crit_HugeHit_ClampsInsteadOfOverflowing()
        {
            Assert.That(Combat().ApplyCrit(1_000_000, 3000), Is.EqualTo(30_000_000));
            Assert.That(Combat().ApplyCrit(int.MaxValue, 200), Is.EqualTo(int.MaxValue));
        }

        [TestCase(1000, 0, 1000)]
        [TestCase(1000, -50, 500)]
        [TestCase(1101, -50, 551, Description = "550.5 hundredths, half up")]
        [TestCase(1050, 25, 1313, Description = "1312.5 hundredths, half up")]
        [TestCase(100, -60, 100, Description = "0.4 of a point, but a hit takes at least MinDamage")]
        [TestCase(1000, -100, 100)]
        [TestCase(int.MaxValue, 100, int.MaxValue)]
        [TestCase(int.MaxValue, 0, int.MaxValue)]
        public void DamageDealt_PercentPoints_HalfUp_NeverBelowMinDamage(int damage, int damageDealt, int expected)
        {
            Assert.That(Combat().ApplyDamageDealt(damage, damageDealt), Is.EqualTo(expected));
        }

        [Test]
        public void Heal_PercentOfMaxHp_AtLeastAPoint()
        {
            Assert.That(Combat().CalculateHeal(10000, 40, 0, 0, 0, 0), Is.EqualTo(4000));
            Assert.That(Combat().CalculateHeal(9900, 40, 0, 0, 0, 0), Is.EqualTo(3960), "39.6 of 99");
            Assert.That(Combat().CalculateHeal(10000, 0, 0, 0, 0, 0), Is.EqualTo(0));
            Assert.That(Combat().CalculateHeal(500, 10, 0, 0, 0, 0), Is.EqualTo(100), "a tiny pool still heals a whole point");
        }

        [Test]
        public void Heal_FlatAmountAddsToPercent()
        {
            Assert.That(Combat().CalculateHeal(10000, 0, 3000, 0, 0, 0), Is.EqualTo(3000));
            Assert.That(Combat().CalculateHeal(10000, 10, 3000, 0, 0, 0), Is.EqualTo(4000));
            Assert.That(Combat().CalculateHeal(0, 0, 100, 0, 0, 0), Is.EqualTo(100));
            Assert.That(Combat().CalculateHeal(100_000, 100, int.MaxValue, 0, 0, 0), Is.EqualTo(int.MaxValue), "no overflow");
        }

        /// <summary>The flat amount, the share of the target's max health and the share of the healer's magic attack.</summary>
        [Test]
        public void Heal_AllThreePartsAddUp()
        {
            Assert.That(Combat().CalculateHeal(10000, 0, 0, 2000, 150, 0), Is.EqualTo(3000), "magic attack alone");
            Assert.That(Combat().CalculateHeal(10000, 10, 500, 2000, 150, 0), Is.EqualTo(4500), "5 + 10 + 30");
            Assert.That(Combat().CalculateHeal(9900, 10, 500, 2100, 150, 0), Is.EqualTo(4640), "5 + 9.9 + 31.5");
            Assert.That(Combat().CalculateHeal(10000, 0, 0, 0, 150, 0), Is.EqualTo(100), "a healer without magic attack still heals 1");
            Assert.That(Combat().CalculateHeal(10000, 40, 0, 100_000, 0, 0), Is.EqualTo(4000), "magic attack counts only by its percent");
            Assert.That(Combat().CalculateHeal(10000, 0, 0, int.MaxValue, 200, 0), Is.EqualTo(int.MaxValue), "no overflow");
        }

        /// <summary>HealDealt raises the healer's own part alone: the share of the target's health and the flat amount stay.</summary>
        [TestCase(0, 0, 2000, 150, 20, 3600)]
        [TestCase(10, 500, 2000, 150, 20, 5100, Description = "5 + 10 + 30 * 1.2")]
        [TestCase(40, 0, 2000, 0, 20, 4000)]
        [TestCase(0, 3000, 2000, 0, 20, 3000)]
        [TestCase(0, 0, 2000, 150, -50, 1500)]
        [TestCase(0, 0, 2000, 150, -100, 100, Description = "a skill that heals gives a point at least")]
        [TestCase(0, 0, 333, 50, 10, 183, Description = "1.8315 rounded down once at the end")]
        public void Heal_HealDealt_RaisesTheMagicPart(int healPercent, int healAmount, int magicAttack, int magicPercent, int healDealt, int expected)
        {
            Assert.That(Combat().CalculateHeal(10000, healPercent, healAmount, magicAttack, magicPercent, healDealt), Is.EqualTo(expected));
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
                int damage = rules.ApplySpread(ref random, 10000);
                lowest = math.min(lowest, damage);
                highest = math.max(highest, damage);
            }

            Assert.That((lowest, highest), Is.EqualTo((9000, 11000)));
        }

        [Test]
        public void ApplySpread_RoundsHalfUp()
        {
            var rules = Combat(spread: 10);
            // Below the numbers of the test.
            rules.MinDamage = 1;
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
                Assert.That(rules.ApplySpread(ref random, 100), Is.GreaterThanOrEqualTo(100));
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
