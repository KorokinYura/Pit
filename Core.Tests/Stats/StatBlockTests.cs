using System;
using System.Collections.Generic;
using NUnit.Framework;
using Pit.Core.Stats;

namespace Pit.Core.Tests.Stats
{
    public class StatBlockTests
    {
        static Dictionary<StatType, int> B(int atk) => new Dictionary<StatType, int> { [StatType.Attack] = atk };

        [Test] public void FlatThenPercent() =>
            Assert.That(StatBlock.Compute(B(10), new[] { new StatModifier(StatType.Attack, 10, 0), new StatModifier(StatType.Attack, 0, 50) }).Get(StatType.Attack), Is.EqualTo(30));
        [Test] public void MissingSpeed_Defaults100() =>
            Assert.That(StatBlock.Compute(B(1), Array.Empty<StatModifier>()).Get(StatType.MoveSpeed), Is.EqualTo(100));
        [Test] public void NeverNegative() =>
            Assert.That(StatBlock.Compute(B(5), new[] { new StatModifier(StatType.Attack, -50, 0) }).Get(StatType.Attack), Is.EqualTo(0));
        [Test] public void SpeedFloor10() =>
            Assert.That(StatBlock.Compute(B(1), new[] { new StatModifier(StatType.AttackSpeed, 0, -500) }).Get(StatType.AttackSpeed), Is.EqualTo(10));
    }
}
