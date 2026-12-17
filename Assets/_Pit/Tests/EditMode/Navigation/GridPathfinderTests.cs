using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Navigation
{
    public sealed class GridPathfinderTests
    {
        /// <summary>More closed cells than any test map has: the search is never cut short.</summary>
        private const int LargeBudget = 1_000_000;

        private readonly List<BlobAssetReference<ContentBlob>> _blobs = new List<BlobAssetReference<ContentBlob>>();

        [TearDown]
        public void DisposeBlobs()
        {
            foreach (var blob in _blobs)
            {
                blob.Dispose();
            }

            _blobs.Clear();
        }

        [Test]
        public void StraightPath()
        {
            Assert.That(Find(Open(10), (0, 0), (3, 0)), Is.EqualTo(new[] { new int2(1, 0), new int2(2, 0), new int2(3, 0) }));
        }

        [Test]
        public void DiagonalPath_UsesDiagonals()
        {
            Assert.That(Find(Open(10), (0, 0), (4, 4)).Length, Is.EqualTo(4));
        }

        [Test]
        public void StartIsGoal_EmptyFound()
        {
            Assert.That(Search(Open(10), (2, 2), (2, 2), LargeBudget, out var cells), Is.EqualTo(PathResult.Found));
            Assert.That(cells, Is.Empty);
        }

        [Test]
        public void Wall_NoPath()
        {
            Assert.That(Search(WallColumn(10, x: 5), (0, 0), (9, 0), LargeBudget, out _), Is.EqualTo(PathResult.NotFound));
        }

        [Test]
        public void NoCornerCutting()
        {
            Assert.That(Search(Blocked(3, (1, 0), (0, 1)), (0, 0), (1, 1), LargeBudget, out _), Is.EqualTo(PathResult.NotFound));
        }

        [Test]
        public void UnwalkableGoal_NotFound()
        {
            Assert.That(Search(Blocked(5, (4, 4)), (0, 0), (4, 4), LargeBudget, out _), Is.EqualTo(PathResult.NotFound));
        }

        [Test]
        public void AroundWall_PathEndsAtGoalAndAvoidsWall()
        {
            var map = Blocked(10, (5, 0), (5, 1), (5, 2), (5, 3), (5, 4), (5, 5), (5, 6), (5, 7));
            var cells = Find(map, (1, 1), (8, 1));
            Assert.That(cells[cells.Length - 1], Is.EqualTo(new int2(8, 1)));
            foreach (var cell in cells)
            {
                Assert.That(map.IsWalkable(cell), Is.True, $"cell {cell}");
            }
        }

        [Test]
        public void FenceLine_StraightAndDiagonal_CannotBeCrossed()
        {
            const int size = 12;
            var alongX = new List<(int x, int y)>();
            var alongY = new List<(int x, int y)>();
            var diagonal = new List<(int x, int y)>();
            for (int i = 0; i < size; i++)
            {
                alongX.Add((i, 6));
                alongY.Add((6, i));
                // A map-diagonal line touches its neighbors only at corners; units never squeeze between them.
                diagonal.Add((i, size - 1 - i));
            }

            Assert.That(Search(Blocked(size, alongX.ToArray()), (6, 2), (5, 9), LargeBudget, out _), Is.EqualTo(PathResult.NotFound), "fence along x");
            Assert.That(Search(Blocked(size, alongY.ToArray()), (2, 6), (9, 5), LargeBudget, out _), Is.EqualTo(PathResult.NotFound), "fence along y");
            Assert.That(Search(Blocked(size, diagonal.ToArray()), (2, 2), (9, 9), LargeBudget, out _), Is.EqualTo(PathResult.NotFound), "fence on a map diagonal");
            Assert.That(Search(Blocked(size, diagonal.ToArray()), (5, 5), (6, 6), LargeBudget, out _), Is.EqualTo(PathResult.NotFound), "across a diagonal fence's corner");
        }

        /// <summary>
        /// Paths recorded from the unbounded search before the budget and the reused scratch existed (ties then went to the
        /// node inserted first). Since ties go toward the goal (Review fixes Task 3) the cells may differ, but every path is
        /// as short: the same number of cells and the same cost.
        /// </summary>
        [Test]
        public void UnderBudget_SameLengthAsBefore()
        {
            AssertSameLength(Open(10), (0, 0), (7, 3), Cells((1, 0), (2, 0), (3, 0), (4, 0), (5, 1), (6, 2), (7, 3)), "open 10");
            AssertSameLength(AroundWallMap(), (1, 1), (8, 1), Cells(
                (2, 2), (3, 3), (4, 4), (4, 5), (4, 6), (4, 7), (4, 8), (5, 8), (6, 8), (6, 7), (6, 6), (6, 5), (6, 4), (6, 3), (7, 2), (8, 1)), "around a wall");
            AssertSameLength(MazeMap(), (0, 0), (11, 11), Cells(
                (1, 1), (1, 2), (1, 3), (1, 4), (1, 5), (1, 6), (1, 7), (1, 8), (1, 9), (2, 9), (3, 9), (4, 8), (4, 7), (4, 6), (4, 5), (4, 4),
                (4, 3), (4, 2), (5, 2), (6, 2), (6, 3), (6, 4), (6, 5), (6, 6), (7, 7), (7, 8), (7, 9), (8, 9), (9, 9), (10, 10), (11, 11)), "maze");
            AssertSameLength(Open(20), (19, 0), (0, 13), Cells(
                (18, 0), (17, 0), (16, 0), (15, 0), (14, 0), (13, 0), (12, 1), (11, 2), (10, 3), (9, 4), (8, 5), (7, 6), (6, 7), (5, 8), (4, 9),
                (3, 10), (2, 11), (1, 12), (0, 13)), "open 20");
            AssertSameLength(BoxMap(), (12, 7), (2, 7), Cells(
                (11, 8), (10, 9), (10, 10), (9, 10), (8, 10), (7, 10), (6, 10), (5, 10), (4, 9), (3, 8), (2, 7)), "around an open box");
        }

        /// <summary>
        /// On open ground every cell of the band between start and goal has the same score; ties toward the goal walk
        /// straight down it instead of closing the band (about 10 000 cells with the old first-inserted tie order).
        /// </summary>
        [Test]
        public void OpenGround_LongDiagonal_ClosesFewCells()
        {
            var start = new int2(0, 0);
            var goal = new int2(199, 100);

            var result = SearchCounting(Open(200), start, goal, out var cells, out int closedCount);

            Assert.That(result, Is.EqualTo(PathResult.Found));
            Assert.That(cells.Length, Is.EqualTo(199), "one cell per step of the longer axis");
            Assert.That(PathCost(start, cells), Is.EqualTo(OctileCost(start, goal)), "a shortest path");
            Assert.That(closedCount, Is.LessThan(1000));
        }

        /// <summary>
        /// A 31 × 31 map with a fence of 30 cells across y = 15 and its gap at x = 22: the path must go through the gap.
        /// The cell count was recorded from the search before ties went toward the goal (first inserted first); the cost is
        /// the derived optimum (that run stopped at the count), which the old A* returned too, its heuristic being consistent.
        /// </summary>
        [Test]
        public void FenceAcross_PathStillShortest()
        {
            var fence = new List<(int x, int y)>();
            for (int x = 0; x < 31; x++)
            {
                if (x != 22)
                {
                    fence.Add((x, 15));
                }
            }

            var map = Blocked(31, fence.ToArray());
            var start = new int2(5, 3);
            var cells = Find(map, (start.x, start.y), (8, 28));

            Assert.That(cells, Does.Contain(new int2(22, 15)), "through the gap");
            Assert.That(cells.Length, Is.EqualTo(33), "same number of cells as the old search");
            // 17 steps to (22, 14), straight through the gap (no corner cutting) to (22, 16), 14 steps to the goal.
            Assert.That(PathCost(start, cells), Is.EqualTo(422), "same cost as the old search");
        }

        [Test]
        public void BudgetExceeded_ReturnsPartialTowardGoal()
        {
            var start = new int2(10, 10);
            var goal = new int2(190, 150);

            Assert.That(Search(Open(200), (start.x, start.y), (goal.x, goal.y), 50, out var cells), Is.EqualTo(PathResult.Partial));

            Assert.That(cells, Is.Not.Empty);
            var end = cells[cells.Length - 1];
            Assert.That(math.distance(end, goal), Is.LessThan(math.distance(start, goal)), "ends nearer the goal than the start");
            var previous = start;
            foreach (var cell in cells)
            {
                Assert.That(math.cmax(math.abs(cell - previous)), Is.EqualTo(1), $"{cell} follows {previous}");
                previous = cell;
            }
        }

        /// <summary>
        /// The start's region has far more cells than the budget; without the region check the search would run out of
        /// budget and give Partial, and the unit would replan a full-budget search for a goal it can never reach.
        /// </summary>
        [Test]
        public void GoalInOtherRegion_OverBudget_NotFound()
        {
            Assert.That(Search(WallColumn(200, x: 100), (20, 100), (180, 100), 50, out var cells), Is.EqualTo(PathResult.NotFound));
            Assert.That(cells, Is.Empty);
        }

        [Test]
        public void BudgetExceeded_Deterministic()
        {
            var map = BigWallMap();

            Assert.That(Search(map, (20, 100), (180, 100), 300, out var first), Is.EqualTo(PathResult.Partial));
            Assert.That(Search(map, (20, 100), (180, 100), 300, out var second), Is.EqualTo(PathResult.Partial));

            Assert.That(second, Is.EqualTo(first));
        }

        [Test]
        public void ReusedScratch_ManySearches_SameAsFresh()
        {
            var maps = new[] { Open(20), MazeMap(), BoxMap(), BigWallMap(), WallColumn(10, x: 5) };
            var random = new Random(7);
            var scratch = new PathScratch(0);
            var cells = new NativeList<int2>(Allocator.Temp);
            try
            {
                for (int search = 0; search < 500; search++)
                {
                    var map = maps[search % maps.Length];
                    var start = random.NextInt2(int2.zero, map.Size);
                    var goal = random.NextInt2(int2.zero, map.Size);
                    int budget = search % 3 == 0 ? 40 : LargeBudget;

                    var reused = new GridPathfinder().FindPath(map, start, goal, budget, ref scratch, ref cells);
                    var fresh = Search(map, (start.x, start.y), (goal.x, goal.y), budget, out var freshCells);

                    Assert.That(reused, Is.EqualTo(fresh), $"search {search}: {start} -> {goal}");
                    Assert.That(cells.AsArray().ToArray(), Is.EqualTo(freshCells), $"search {search}: {start} -> {goal}");
                }
            }
            finally
            {
                cells.Dispose();
                scratch.Dispose();
            }
        }

        /// <summary>
        /// Early searches leave small stamps (1, 2, 3) in the cells they reached. Once the counter wraps, the new searches
        /// get those same numbers again, so without clearing they would take the old costs and closed cells as their own.
        /// </summary>
        [Test]
        public void StampWrap_ClearsAndStaysCorrect()
        {
            var open = Open(15);
            var box = BoxMap();
            var scratch = new PathScratch(15 * 15);
            var cells = new NativeList<int2>(Allocator.Temp);
            try
            {
                new GridPathfinder().FindPath(open, new int2(0, 0), new int2(14, 14), LargeBudget, ref scratch, ref cells);
                new GridPathfinder().FindPath(open, new int2(14, 0), new int2(0, 14), LargeBudget, ref scratch, ref cells);
                new GridPathfinder().FindPath(open, new int2(12, 7), new int2(2, 7), LargeBudget, ref scratch, ref cells);
                scratch.LastStamp = uint.MaxValue - 1;

                var searches = new[]
                {
                    (start: new int2(12, 7), goal: new int2(2, 7)),
                    (start: new int2(0, 0), goal: new int2(14, 14)),
                    (start: new int2(14, 0), goal: new int2(0, 14)),
                    (start: new int2(12, 7), goal: new int2(2, 7)),
                };
                for (int search = 0; search < searches.Length; search++)
                {
                    var (start, goal) = searches[search];
                    var reused = new GridPathfinder().FindPath(box, start, goal, LargeBudget, ref scratch, ref cells);
                    var fresh = Search(box, (start.x, start.y), (goal.x, goal.y), LargeBudget, out var freshCells);

                    Assert.That(reused, Is.EqualTo(fresh), $"search {search}: {start} -> {goal}");
                    Assert.That(cells.AsArray().ToArray(), Is.EqualTo(freshCells), $"search {search}: {start} -> {goal}");
                }

                Assert.That(scratch.LastStamp, Is.EqualTo(3u), "the counter wrapped past uint.MaxValue and restarted at 1");
                for (int i = 0; i < scratch.Capacity; i++)
                {
                    Assert.That(scratch.Stamps[i], Is.LessThanOrEqualTo(scratch.LastStamp), $"stamp of cell {i}");
                    Assert.That(scratch.ClosedStamps[i], Is.LessThanOrEqualTo(scratch.LastStamp), $"closed stamp of cell {i}");
                }
            }
            finally
            {
                cells.Dispose();
                scratch.Dispose();
            }
        }

        /// <summary>
        /// Start (2, 2), goal (12, 12), (3, 3) blocked: (3, 2) and (2, 3) share the lowest estimate. +x comes first in
        /// the direction order, so (3, 2) is closed first, and a budget of 3 (start, (3, 2), (2, 3)) ends the path there.
        /// </summary>
        [Test]
        public void BudgetExceeded_TieGoesToCellClosedFirst()
        {
            Assert.That(Search(Blocked(15, (3, 3)), (2, 2), (12, 12), 3, out var cells), Is.EqualTo(PathResult.Partial));

            Assert.That(cells, Is.EqualTo(Cells((3, 2))));
        }

        /// <summary>Start, (1, 0) and (2, 0) are closed; the goal is reached when it comes off the open heap, not closed.</summary>
        [Test]
        public void ClosedCount_StraightPath_CountsClosedCells()
        {
            Assert.That(ClosedCount(Open(10), (0, 0), (3, 0), LargeBudget), Is.EqualTo(3));
        }

        [Test]
        public void ClosedCount_BudgetExceeded_IsTheBudget()
        {
            Assert.That(ClosedCount(Open(200), (10, 10), (190, 150), 50), Is.EqualTo(50));
        }

        [Test]
        public void ClosedCount_NoSearch_IsZero()
        {
            Assert.That(ClosedCount(WallColumn(200, x: 100), (20, 100), (180, 100), 50), Is.Zero, "another region: answered before any search");
        }

        [Test]
        public void ScratchGrows_ForLargerMap()
        {
            var scratch = new PathScratch(10 * 10);
            try
            {
                var small = scratch.Costs;
                scratch.EnsureCapacity(5 * 5);
                Assert.That(scratch.Costs.Equals(small), Is.True, "a smaller map keeps the memory");
                Assert.That(scratch.Capacity, Is.EqualTo(100));

                scratch.EnsureCapacity(200 * 200);
                Assert.That(scratch.Capacity, Is.EqualTo(40_000));

                var cells = new NativeList<int2>(Allocator.Temp);
                var result = new GridPathfinder().FindPath(Open(200), new int2(0, 0), new int2(199, 199), LargeBudget, ref scratch, ref cells);
                Assert.That(result, Is.EqualTo(PathResult.Found));
                Assert.That(cells[cells.Length - 1], Is.EqualTo(new int2(199, 199)));
                cells.Dispose();
            }
            finally
            {
                scratch.Dispose();
            }
        }

        private int2[] Find(NavGridView map, (int x, int y) start, (int x, int y) goal)
        {
            Assert.That(Search(map, start, goal, LargeBudget, out var cells), Is.EqualTo(PathResult.Found));
            return cells;
        }

        /// <summary>One search with its own fresh scratch memory.</summary>
        private PathResult Search(NavGridView map, (int x, int y) start, (int x, int y) goal, int budget, out int2[] cells)
        {
            var scratch = new PathScratch(map.Size.x * map.Size.y);
            var path = new NativeList<int2>(Allocator.Temp);
            try
            {
                var result = new GridPathfinder().FindPath(map, new int2(start.x, start.y), new int2(goal.x, goal.y), budget, ref scratch, ref path);
                cells = path.AsArray().ToArray();
                return result;
            }
            finally
            {
                path.Dispose();
                scratch.Dispose();
            }
        }

        /// <summary>How many cells one search closed, by the scratch's diagnostics; the scratch first holds a stale count.</summary>
        private int ClosedCount(NavGridView map, (int x, int y) start, (int x, int y) goal, int budget)
        {
            var scratch = new PathScratch(map.Size.x * map.Size.y) { LastClosedCount = -1 };
            var path = new NativeList<int2>(Allocator.Temp);
            try
            {
                new GridPathfinder().FindPath(map, new int2(start.x, start.y), new int2(goal.x, goal.y), budget, ref scratch, ref path);
                return scratch.LastClosedCount;
            }
            finally
            {
                path.Dispose();
                scratch.Dispose();
            }
        }

        private void AssertSameLength(NavGridView map, (int x, int y) start, (int x, int y) goal, int2[] before, string label)
        {
            var cells = Find(map, start, goal);
            var from = new int2(start.x, start.y);
            Assert.That(cells.Length, Is.EqualTo(before.Length), $"{label}: cells");
            Assert.That(PathCost(from, cells), Is.EqualTo(PathCost(from, before)), $"{label}: cost");
            Assert.That(cells[cells.Length - 1], Is.EqualTo(new int2(goal.x, goal.y)), $"{label}: ends at the goal");
            foreach (var cell in cells)
            {
                Assert.That(map.IsWalkable(cell), Is.True, $"{label}: cell {cell}");
            }
        }

        /// <summary>One unbounded search with its own fresh scratch memory, also giving how many cells it closed.</summary>
        private PathResult SearchCounting(NavGridView map, int2 start, int2 goal, out int2[] cells, out int closedCount)
        {
            var scratch = new PathScratch(map.Size.x * map.Size.y);
            var path = new NativeList<int2>(Allocator.Temp);
            try
            {
                var result = new GridPathfinder().FindPath(map, start, goal, LargeBudget, ref scratch, ref path);
                cells = path.AsArray().ToArray();
                closedCount = scratch.LastClosedCount;
                return result;
            }
            finally
            {
                path.Dispose();
                scratch.Dispose();
            }
        }

        /// <summary>A path's cost in the pathfinder's units: 10 per straight step, 14 per diagonal one.</summary>
        private int PathCost(int2 start, int2[] cells)
        {
            int cost = 0;
            var previous = start;
            foreach (var cell in cells)
            {
                var step = math.abs(cell - previous);
                Assert.That(math.cmax(step), Is.EqualTo(1), $"{cell} follows {previous}");
                cost += step.x + step.y == 2 ? 14 : 10;
                previous = cell;
            }

            return cost;
        }

        private int OctileCost(int2 from, int2 to)
        {
            var delta = math.abs(to - from);
            return 10 * math.cmax(delta) + 4 * math.cmin(delta);
        }

        private int2[] Cells(params (int x, int y)[] cells)
        {
            var result = new int2[cells.Length];
            for (int i = 0; i < cells.Length; i++)
            {
                result[i] = new int2(cells[i].x, cells[i].y);
            }

            return result;
        }

        private NavGridView Open(int size)
        {
            return Blocked(size);
        }

        private NavGridView AroundWallMap()
        {
            return Blocked(10, (5, 0), (5, 1), (5, 2), (5, 3), (5, 4), (5, 5), (5, 6), (5, 7));
        }

        private NavGridView MazeMap()
        {
            return Blocked(12,
                (2, 0), (2, 1), (2, 2), (2, 3), (2, 4), (2, 5), (2, 6), (2, 7), (2, 8),
                (5, 3), (5, 4), (5, 5), (5, 6), (5, 7), (5, 8), (5, 9), (5, 10), (5, 11),
                (8, 0), (8, 1), (8, 2), (8, 3), (8, 4), (8, 5), (8, 6), (8, 7), (8, 8), (9, 8), (10, 8));
        }

        private NavGridView BoxMap()
        {
            return Blocked(15, (6, 5), (7, 5), (8, 5), (9, 5), (6, 6), (6, 7), (6, 8), (6, 9), (7, 9), (8, 9), (9, 9));
        }

        /// <summary>200 × 200 with a wall at x = 100 from y = 20 to y = 179.</summary>
        private NavGridView BigWallMap()
        {
            var cells = new List<(int x, int y)>();
            for (int y = 20; y < 180; y++)
            {
                cells.Add((100, y));
            }

            return Blocked(200, cells.ToArray());
        }

        private NavGridView WallColumn(int size, int x)
        {
            var cells = new (int x, int y)[size];
            for (int y = 0; y < size; y++)
            {
                cells[y] = (x, y);
            }

            return Blocked(size, cells);
        }

        private NavGridView Blocked(int size, params (int x, int y)[] blockedCells)
        {
            var location = new LocationDefinition { Key = "grid", Size = new int2(size, size) };
            foreach (var cell in blockedCells)
            {
                location.BlockedCells.Add(new int2(cell.x, cell.y));
            }

            var definitions = new TestContent().CreateStarterOnly();
            definitions.Locations.Add(location);
            var blob = new ContentBlobBuilder().Build(definitions);
            _blobs.Add(blob);
            return new NavGridView(blob, 0, float2.zero);
        }
    }
}
