using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Tests.Support;

namespace Pit.Tests.Combat
{
    public sealed class CombatRulesTests
    {
        [Test]
        public void Damage_FloorsAtOne()
        {
            Assert.That(Combat().CalculateDamage(5, 100, 50), Is.EqualTo(1));
        }

        [Test]
        public void Damage_Percent()
        {
            Assert.That(Combat().CalculateDamage(20, 50, 4), Is.EqualTo(6));
        }

        [Test]
        public void Damage_ZeroPercentIsZero()
        {
            Assert.That(Combat().CalculateDamage(20, 0, 0), Is.EqualTo(0));
        }

        [Test]
        public void Damage_HugeAttack_ClampsInsteadOfOverflowing()
        {
            Assert.That(Combat().CalculateDamage(1_000_000, 300, 0), Is.EqualTo(3_000_000));
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, 0), Is.EqualTo(int.MaxValue));
            Assert.That(Combat().CalculateDamage(int.MaxValue, 300, int.MaxValue), Is.EqualTo(int.MaxValue), "defense subtracts from the wide value");
        }

        [Test]
        public void Crit_HugeHit_ClampsInsteadOfOverflowing()
        {
            Assert.That(Combat().ApplyCrit(1_000_000, 3000), Is.EqualTo(30_000_000));
            Assert.That(Combat().ApplyCrit(int.MaxValue, 200), Is.EqualTo(int.MaxValue));
        }

        [Test]
        public void Heal_PercentOfMaxHpAtLeastOne()
        {
            Assert.That(Combat().CalculateHeal(100, 40, 0), Is.EqualTo(40));
            Assert.That(Combat().CalculateHeal(99, 40, 0), Is.EqualTo(39));
            Assert.That(Combat().CalculateHeal(1, 1, 0), Is.EqualTo(1));
            Assert.That(Combat().CalculateHeal(100, 0, 0), Is.EqualTo(0));
            Assert.That(Combat().CalculateHeal(5, 10, 0), Is.EqualTo(1), "a tiny pool still heals 1");
        }

        [Test]
        public void Heal_FlatAmountAddsToPercent()
        {
            Assert.That(Combat().CalculateHeal(100, 0, 30), Is.EqualTo(30));
            Assert.That(Combat().CalculateHeal(100, 10, 30), Is.EqualTo(40));
            Assert.That(Combat().CalculateHeal(0, 0, 1), Is.EqualTo(1));
            Assert.That(Combat().CalculateHeal(1000, 100, int.MaxValue), Is.EqualTo(int.MaxValue), "no overflow");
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

        private CombatRules Combat()
        {
            return new TestConfig().CreateCombatRules();
        }
    }
}
