using NUnit.Framework;
using Pit.Presentation;
using Pit.Sim.Stats;

namespace Pit.Tests.Presentation
{
    public sealed class ShownPointsTests
    {
        /// <summary>A living unit never shows 0.</summary>
        [TestCase(0, 0)]
        [TestCase(1, 1)]
        [TestCase(30, 1)]
        [TestCase(100, 1)]
        [TestCase(101, 2)]
        [TestCase(9970, 100)]
        [TestCase(int.MaxValue, 21474837)]
        public void Health_RoundedUp(int hundredths, int expected)
        {
            Assert.That(default(ShownPoints).Health(hundredths), Is.EqualTo(expected));
        }

        [TestCase(0, 0)]
        [TestCase(49, 0)]
        [TestCase(50, 1)]
        [TestCase(1635, 16)]
        [TestCase(1650, 17)]
        [TestCase(int.MaxValue, 21474836)]
        public void Amount_RoundedToNearest(int hundredths, int expected)
        {
            Assert.That(default(ShownPoints).Amount(hundredths), Is.EqualTo(expected));
        }

        /// <summary>The six that the simulation keeps in hundredths; the maximum of health goes with the health shown beside it.</summary>
        [Test]
        public void Stats_HealthAttacksAndDefenses_OthersAsTheyAre()
        {
            var final = new StatBlock { MaxHp = 10010, Attack = 1249, MagicAttack = 1250, Defense = 6051, MagicDefense = 100, BlockChance = 200, BlockDefense = 9850, AttackSpeed = 110, HpRegen = 105, MaxMana = 90 };

            var shown = default(ShownPoints).Stats(final);

            Assert.That(shown, Is.EqualTo(new StatBlock { MaxHp = 101, Attack = 12, MagicAttack = 13, Defense = 61, MagicDefense = 1, BlockChance = 200, BlockDefense = 99, AttackSpeed = 110, HpRegen = 105, MaxMana = 90 }));
        }
    }
}
