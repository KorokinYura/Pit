using NUnit.Framework;
using Pit.Core.Characters;
using Pit.Core.Units;
using Pit.Core.World;

namespace Pit.Core.Tests.Integration;

public class MultiGroupRunTests
{
    static long TotalXp(Character c)
    {
        long total = c.Xp;
        for (int l = 1; l < c.Level; l++) total += Leveling.XpToNext(l);
        return total;
    }

    static string RunSeed(ulong seed)
    {
        var w = new GameWorld(TestContent.Create(), seed);
        var a = w.Hire("a", "warrior"); var b = w.Hire("b", "warrior"); var c = w.Hire("c", "warrior");
        var g1 = w.CreateGroup(new[] { a.Id }); var g2 = w.CreateGroup(new[] { b.Id, c.Id });
        w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "cellar"); w.ObservedGroupId = g1.Id;
        for (int i = 0; i < 6000; i++) w.Advance();
        return w.StateHash();
    }

    [Test] public void TwoGroupsInTwoLocations_BothProgress()
    {
        var w = new GameWorld(TestContent.Create(), 99);
        var a = w.Hire("a", "warrior"); var b = w.Hire("b", "warrior"); var c = w.Hire("c", "warrior");
        var g1 = w.CreateGroup(new[] { a.Id }); var g2 = w.CreateGroup(new[] { b.Id, c.Id });
        w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "cellar"); w.ObservedGroupId = g1.Id;
        for (int i = 0; i < 6000; i++) w.Advance();   // 10 minutes of game time
        Assert.That(TotalXp(a), Is.GreaterThan(0));
        Assert.That(TotalXp(b) + TotalXp(c), Is.GreaterThan(0));
    }

    [Test] public void ObservedGroup_DoesNotChangeOutcome_WhenAllAuto()
    {
        string Run(int? observeIndex)
        {
            var w = new GameWorld(TestContent.Create(), 2024);
            var g1 = w.CreateGroup(new[] { w.Hire("a", "warrior").Id }); var g2 = w.CreateGroup(new[] { w.Hire("b", "warrior").Id });
            w.SendGroup(g1.Id, "field"); w.SendGroup(g2.Id, "cellar");
            for (int i = 0; i < 3000; i++)
            {
                w.ObservedGroupId = (i / 500 % 2 == 0) ? g1.Id : g2.Id;
                if (observeIndex == null) w.ObservedGroupId = null;
                w.Advance();
            }
            return w.StateHash();
        }
        Assert.That(Run(0), Is.EqualTo(Run(null)));
    }

    [Test] public void UnobservedManual_BehavesAsAuto()
    {
        string Run(ControlMode mode)
        {
            var w = new GameWorld(TestContent.Create(), 7);
            var ch = w.Hire("a", "warrior"); ch.Mode = mode; var g = w.CreateGroup(new[] { ch.Id });
            w.SendGroup(g.Id, "field"); w.ObservedGroupId = null;
            for (int i = 0; i < 2000; i++) w.Advance();
            return w.StateHash();
        }
        Assert.That(Run(ControlMode.Manual), Is.EqualTo(Run(ControlMode.Auto)));
    }

    [Test] public void SameSeed_SameResult() =>
        Assert.That(RunSeed(5), Is.EqualTo(RunSeed(5)));
}
