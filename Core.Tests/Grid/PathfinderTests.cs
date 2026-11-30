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
