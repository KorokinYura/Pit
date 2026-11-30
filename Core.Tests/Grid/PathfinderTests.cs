using NUnit.Framework;
using Pit.Core.Grid;

namespace Pit.Core.Tests.Grid
{
    public class PathfinderTests
    {
        [Test] public void StraightPath()
        {
            var p = Pathfinder.FindPath(new GridMap(10, 10), new GridPos(0, 0), new GridPos(3, 0), 0, _ => false);
            Assert.That(p, Is.EqualTo(new[] { new GridPos(1, 0), new GridPos(2, 0), new GridPos(3, 0) }));
        }
        [Test] public void DiagonalPath_UsesDiagonals() =>
            Assert.That(Pathfinder.FindPath(new GridMap(10, 10), new GridPos(0, 0), new GridPos(4, 4), 0, _ => false)!.Count, Is.EqualTo(4));
        [Test] public void Range_StopsAdjacent()
        {
            var p = Pathfinder.FindPath(new GridMap(10, 10), new GridPos(0, 0), new GridPos(5, 0), 1, _ => false)!;
            Assert.That(p.Last(), Is.EqualTo(new GridPos(4, 0)));
        }
        [Test] public void AlreadyInRange_EmptyPath() =>
            Assert.That(Pathfinder.FindPath(new GridMap(10, 10), new GridPos(0, 0), new GridPos(1, 1), 1, _ => false), Is.Empty);
        [Test] public void WalledOff_ReturnsNull()
        {
            var m = new GridMap(10, 10);
            for (int y = 0; y < 10; y++) m.SetBlocked(new GridPos(5, y), true);
            Assert.That(Pathfinder.FindPath(m, new GridPos(0, 0), new GridPos(9, 0), 0, _ => false), Is.Null);
        }
        [Test] public void NoCornerCutting()
        {
            var m = new GridMap(3, 3); m.SetBlocked(new GridPos(1, 0), true); m.SetBlocked(new GridPos(0, 1), true);
            Assert.That(Pathfinder.FindPath(m, new GridPos(0, 0), new GridPos(1, 1), 0, _ => false), Is.Null);
        }
        [Test] public void OccupiedTiles_AreAvoided()
        {
            var occ = new HashSet<GridPos> { new GridPos(1, 0) };
            var p = Pathfinder.FindPath(new GridMap(3, 3), new GridPos(0, 0), new GridPos(2, 0), 0, occ.Contains)!;
            Assert.That(p, Does.Not.Contain(new GridPos(1, 0)));
        }
        [Test] public void OccupiedGoal_ReachableWhenRangeZero()
        {
            var goal = new GridPos(2, 0);
            var p = Pathfinder.FindPath(new GridMap(5, 5), new GridPos(0, 0), goal, 0, g => g == goal)!;
            Assert.That(p.Last(), Is.EqualTo(goal));
        }
        [Test] public void CornerCutting_AllowedWhenOnlyOneSideBlocked()
        {
            var m = new GridMap(3, 3); m.SetBlocked(new GridPos(1, 0), true);
            var p = Pathfinder.FindPath(m, new GridPos(0, 0), new GridPos(1, 1), 0, _ => false)!;
            Assert.That(p, Is.EqualTo(new[] { new GridPos(1, 1) }));
        }
        [Test] public void Deterministic_SameInputSamePath()
        {
            var a = Pathfinder.FindPath(new GridMap(12, 12), new GridPos(0, 0), new GridPos(9, 7), 0, _ => false);
            var b = Pathfinder.FindPath(new GridMap(12, 12), new GridPos(0, 0), new GridPos(9, 7), 0, _ => false);
            Assert.That(a, Is.EqualTo(b));
        }
    }
}

namespace Pit.Core.Tests.Grid
{
    public class PathfinderFloodTests
    {
        static (GridMap map, HashSet<GridPos> occ) RandomGrid(Pit.Core.Sim.SimRandom r, int w, int h)
        {
            var m = new GridMap(w, h); var occ = new HashSet<GridPos>();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    int roll = r.NextInt(0, 100);
                    if (roll < 30) m.SetBlocked(new GridPos(x, y), true);
                    else if (roll < 36) occ.Add(new GridPos(x, y));
                }
            return (m, occ);
        }

        [Test] public void CanReach_AgreesWithFindPath_OnRandomMaps()
        {
            var r = new Pit.Core.Sim.SimRandom(11);
            int reachable = 0, unreachable = 0;
            for (int map = 0; map < 40; map++)
            {
                var (m, occ) = RandomGrid(r, 12, 10);
                var pf = new Pathfinder(m);
                for (int s = 0; s < 5; s++)
                {
                    var from = new GridPos(r.NextInt(0, 12), r.NextInt(0, 10));
                    pf.Flood(from, occ.Contains);
                    for (int gy = 0; gy < 10; gy++)
                        for (int gx = 0; gx < 12; gx++)
                            for (int range = 0; range <= 2; range++)
                            {
                                var goal = new GridPos(gx, gy);
                                bool expected = Pathfinder.FindPath(m, from, goal, range, occ.Contains) != null;
                                Assert.That(pf.CanReach(goal, range), Is.EqualTo(expected), $"map {map} from {from} goal {goal} range {range}");
                                if (expected) reachable++; else unreachable++;
                            }
                }
            }
            Assert.That(reachable, Is.GreaterThan(1000)); Assert.That(unreachable, Is.GreaterThan(1000));
        }

        [Test] public void ReusedInstance_ReturnsSamePathsAsFreshSearches()
        {
            var r = new Pit.Core.Sim.SimRandom(3);
            var (m, occ) = RandomGrid(r, 16, 16);
            var pf = new Pathfinder(m);
            for (int i = 0; i < 300; i++)
            {
                var from = new GridPos(r.NextInt(0, 16), r.NextInt(0, 16)); var goal = new GridPos(r.NextInt(0, 16), r.NextInt(0, 16));
                int range = r.NextInt(0, 3);
                if (i % 7 == 0) pf.Flood(from, occ.Contains); // floods must not disturb path searches
                Assert.That(pf.FindPath(from, goal, range, occ.Contains), Is.EqualTo(Pathfinder.FindPath(m, from, goal, range, occ.Contains)));
            }
        }
    }
}
