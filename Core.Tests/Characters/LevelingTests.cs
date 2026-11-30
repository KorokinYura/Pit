using NUnit.Framework;
using Pit.Core.Characters;
using Pit.Core.Stats;
using Pit.Core.Units;

namespace Pit.Core.Tests.Characters;

public class LevelingTests
{
    private static Character NewWarrior() => new Character { Id = 1, Name = "T", ClassId = "warrior" };

    [Test] public void XpCurve() { Assert.That(Leveling.XpToNext(1), Is.EqualTo(100)); Assert.That(Leveling.XpToNext(2), Is.EqualTo(300)); }

    [Test] public void AddXp_MultipleLevels()
    {
        var c = NewWarrior();
        Assert.That(Leveling.AddXp(c, 450), Is.EqualTo(2));
        Assert.That(c.Level, Is.EqualTo(3));
        Assert.That(c.Xp, Is.EqualTo(50));
    }

    [Test] public void AddXp_BelowThreshold_NoLevel()
    {
        var c = NewWarrior();
        Assert.That(Leveling.AddXp(c, 99), Is.EqualTo(0));
        Assert.That(c.Level, Is.EqualTo(1));
        Assert.That(c.Xp, Is.EqualTo(99));
    }

    [Test] public void Stats_GrowWithLevel()
    {
        var db = TestContent.Create();
        Assert.That(Leveling.ComputeStats(db.Class("warrior"), 3, Array.Empty<StatModifier>()).Get(StatType.MaxHp), Is.EqualTo(120));
    }

    [Test] public void Defaults()
    {
        var c = NewWarrior();
        Assert.That(c.Level, Is.EqualTo(1));
        Assert.That(c.Mode, Is.EqualTo(ControlMode.Auto));
        Assert.That(c.Inventory.SlotCount, Is.EqualTo(20));
    }
}
