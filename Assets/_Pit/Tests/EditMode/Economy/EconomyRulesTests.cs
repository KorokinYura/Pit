using NUnit.Framework;
using Pit.Sim.Economy;

namespace Pit.Tests.Economy
{
    /// <summary>The economy's formulas, as methods of its rules singleton.</summary>
    public sealed class EconomyRulesTests
    {
        [Test]
        public void CalculateBuyPrice_PriceTimesCount()
        {
            var rules = new EconomyRules { SellPricePercent = 25 };

            Assert.That(rules.CalculateBuyPrice(300, 1), Is.EqualTo(300));
            Assert.That(rules.CalculateBuyPrice(50, 20), Is.EqualTo(1000));
            Assert.That(rules.CalculateBuyPrice(int.MaxValue, 99), Is.EqualTo((long)int.MaxValue * 99), "no overflow");
        }
    }
}
