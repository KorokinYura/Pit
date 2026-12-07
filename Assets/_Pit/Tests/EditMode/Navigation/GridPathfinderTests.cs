using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Navigation
{
    public sealed class GridPathfinderTests
    {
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
        public void StartIsGoal_EmptyTrue()
        {
            Assert.That(TryFind(Open(10), (2, 2), (2, 2), out var cells), Is.True);
            Assert.That(cells, Is.Empty);
        }

        [Test]
        public void Wall_NoPath()
        {
            Assert.That(TryFind(WallColumn(10, x: 5), (0, 0), (9, 0), out _), Is.False);
        }

        [Test]
        public void NoCornerCutting()
        {
            Assert.That(TryFind(Blocked(3, (1, 0), (0, 1)), (0, 0), (1, 1), out _), Is.False);
        }

        [Test]
        public void UnwalkableGoal_False()
        {
            Assert.That(TryFind(Blocked(5, (4, 4)), (0, 0), (4, 4), out _), Is.False);
        }

        [Test]
        public void AroundWall_PathEndsAtGoalAndAvoidsWall()
        {
            var map = Blocked(10, (5, 0), (5, 1), (5, 2), (5, 3), (5, 4), (5, 5), (5, 6), (5, 7));
            Assert.That(TryFind(map, (1, 1), (8, 1), out var cells), Is.True);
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

            Assert.That(TryFind(Blocked(size, alongX.ToArray()), (6, 2), (5, 9), out _), Is.False, "fence along x");
            Assert.That(TryFind(Blocked(size, alongY.ToArray()), (2, 6), (9, 5), out _), Is.False, "fence along y");
            Assert.That(TryFind(Blocked(size, diagonal.ToArray()), (2, 2), (9, 9), out _), Is.False, "fence on a map diagonal");
            Assert.That(TryFind(Blocked(size, diagonal.ToArray()), (5, 5), (6, 6), out _), Is.False, "across a diagonal fence's corner");
        }

        private int2[] Find(NavGridView map, (int x, int y) start, (int x, int y) goal)
        {
            Assert.That(TryFind(map, start, goal, out var cells), Is.True);
            return cells;
        }

        private bool TryFind(NavGridView map, (int x, int y) start, (int x, int y) goal, out int2[] cells)
        {
            var path = new NativeList<int2>(Allocator.Temp);
            try
            {
                var found = new GridPathfinder().TryFindPath(map, new int2(start.x, start.y), new int2(goal.x, goal.y), ref path);
                cells = path.AsArray().ToArray();
                return found;
            }
            finally
            {
                path.Dispose();
            }
        }

        private NavGridView Open(int size)
        {
            return Blocked(size);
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

            var definitions = new ContentDefinitions();
            definitions.Locations.Add(location);
            var blob = new ContentBlobBuilder().Build(definitions);
            _blobs.Add(blob);
            return new NavGridView(blob, 0, float2.zero);
        }
    }
}
