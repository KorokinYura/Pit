using System.Diagnostics;
using NUnit.Framework;
using Pit.Core.Content;
using Pit.Core.Grid;
using Pit.Core.World;

namespace Pit.Core.Tests.Integration;

public class PerformanceTests
{
    /// <summary>64x64 location, 12 rats each walled into a 3x3 ring (unreachable), 4 auto characters at the entry.</summary>
    public static GameWorld WalledWarren(ulong seed)
    {
        var db = TestContent.Create();
        var blocked = new List<GridPos>();
        var spawns = new List<SpawnPointDef>();
        for (int i = 0; i < 12; i++)
        {
            var c = new GridPos(6 + (i % 4) * 15, 6 + (i / 4) * 20);
            spawns.Add(new SpawnPointDef { Pos = c, EnemyId = "rat", RespawnTicks = 100 });
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                    if (dx != 0 || dy != 0) blocked.Add(new GridPos(c.X + dx, c.Y + dy));
        }
        db.Add(new LocationDef { Id = "warren", Width = 64, Height = 64, Blocked = blocked, Spawns = spawns, Entry = new GridPos(1, 1) });
        var w = new GameWorld(db, seed);
        var ids = Enumerable.Range(0, 4).Select(i => w.Hire("c" + i, "warrior").Id).ToList();
        w.SendGroup(w.CreateGroup(ids).Id, "warren");
        return w;
    }

    [Test] public void WalledInRats_FourAutoCharacters_AverageTickUnder25ms()
    {
        var w = WalledWarren(42);
        for (int i = 0; i < 10; i++) w.Advance(); // JIT warm-up
        Assert.That(w.GetLocation("warren")!.Units.Count(u => u.Enemy != null), Is.EqualTo(12));
        const int ticks = 200;
        var sw = Stopwatch.StartNew();
        for (int i = 0; i < ticks; i++) w.Advance();
        sw.Stop();
        double avgMs = sw.Elapsed.TotalMilliseconds / ticks;
        TestContext.Out.WriteLine("avg tick: " + avgMs.ToString("0.000") + " ms");
        Assert.That(avgMs, Is.LessThan(25.0));
    }
}
