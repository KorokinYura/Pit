using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Navigation
{
    public sealed class NavGridViewTests
    {
        private BlobAssetReference<ContentBlob> _content;

        [TearDown]
        public void DisposeContent()
        {
            if (_content.IsCreated)
            {
                _content.Dispose();
            }
        }

        [Test]
        public void ToCell_RoundsDownFromOrigin()
        {
            Assert.That(Arena().ToCell(new float2(2003.7f, 4.2f)), Is.EqualTo(new int2(3, 4)));
        }

        [Test]
        public void ToWorld_IsCellCenter()
        {
            Assert.That(Arena().ToWorld(new int2(3, 4)), Is.EqualTo(new float2(2003.5f, 4.5f)));
        }

        [Test]
        public void OutOfBounds_NotWalkable()
        {
            Assert.That(Arena().IsWalkable(new int2(10, 0)), Is.False);
        }

        [Test]
        public void Wall_NotWalkable()
        {
            Assert.That(Arena(wall: new int2(2, 2)).IsWalkable(new int2(2, 2)), Is.False);
        }

        [Test]
        public void FindWalkableNear_SkipsWall()
        {
            Assert.That(Arena(wall: new int2(1, 1)).TryFindWalkableCellNear(new int2(1, 1), out var cell), Is.True);
            Assert.That(cell, Is.EqualTo(new int2(0, 0)));
        }

        /// <summary>The arena (registry index 2, so origin (2000, 0)) with an optional wall cell.</summary>
        [Test]
        public void AreConnected_SplitByFullWall()
        {
            // Wall column x = 5 across the whole arena: the halves are separate regions.
            var map = ArenaWithWalls(Enumerable.Range(0, 10).Select(y => new int2(5, y)));
            Assert.That(map.AreConnected(new int2(0, 0), new int2(4, 9)), Is.True);
            Assert.That(map.AreConnected(new int2(0, 0), new int2(9, 0)), Is.False);
            Assert.That(map.AreConnected(new int2(0, 0), new int2(5, 0)), Is.False, "a wall cell is never connected");
        }

        [Test]
        public void AreConnected_ThroughGap()
        {
            var map = ArenaWithWalls(Enumerable.Range(0, 9).Select(y => new int2(5, y)));
            Assert.That(map.AreConnected(new int2(0, 0), new int2(9, 0)), Is.True);
        }

        [Test]
        public void Low_NotWalkable_ToldFromAWall()
        {
            var map = ArenaWithWalls(new[] { new int2(2, 2) }, water: new int2(3, 2));

            Assert.That((map.IsWalkable(new int2(3, 2)), map.IsLow(new int2(3, 2))), Is.EqualTo((false, true)));
            Assert.That(map.IsLow(new int2(2, 2)), Is.False, "a wall");
            Assert.That(map.IsLow(new int2(4, 2)), Is.False, "open ground");
            Assert.That(map.IsLow(new int2(-1, 2)), Is.False, "outside the map");
            Assert.That(map.IsLow(new int2(10, 2)), Is.False, "outside the map");
        }

        /// <summary>The cell whose center is the nearest to the place itself, not to the middle of the place's cell.</summary>
        [TestCase(3.1f, 4.5f, 2, 4)]
        [TestCase(4.9f, 4.5f, 5, 4)]
        [TestCase(4.0f, 3.1f, 3, 2)]
        public void FindConnectedCellNear_NearestToThePlace(float x, float y, int expectedX, int expectedY)
        {
            var map = ArenaWithWalls(new int2[0], new int2(3, 3), new int2(4, 3), new int2(3, 4), new int2(4, 4), new int2(3, 5), new int2(4, 5));

            Assert.That(map.TryFindConnectedCellNear(int2.zero, map.ToWorld(int2.zero) - 0.5f + new float2(x, y), out var cell), Is.True);
            Assert.That(cell, Is.EqualTo(new int2(expectedX, expectedY)));
        }

        /// <summary>A wall across the arena at x = 5, water beside it: the near bank behind the wall is no way for one from the left.</summary>
        [Test]
        public void FindConnectedCellNear_OtherRegionPassedOver()
        {
            var map = ArenaWithWalls(Enumerable.Range(0, 10).Select(y => new int2(5, y)), new int2(6, 5));
            var place = map.ToWorld(new int2(6, 5));

            Assert.That(map.TryFindConnectedCellNear(new int2(0, 5), place, out var cell), Is.True);
            Assert.That(cell, Is.EqualTo(new int2(4, 5)));
            Assert.That(map.TryFindConnectedCellNear(new int2(5, 5), place, out _), Is.False, "from a blocked cell");
        }

        /// <summary>
        /// A fence one cell thick with a gap at its far end: from wherever one stands, near the place or far along the fence, the cell is on
        /// one's own side, though the place is on the other half of the fence's cell. The same for a fence along the other axis.
        /// </summary>
        [Test]
        public void FindConnectedCellBeside_AFence_KeepsToTheSide([Values(0, 2, 3, 5, 7)] int fromX, [Values(0, 2, 4, 8)] int fromY, [Values(0.1f, 0.9f)] float x, [Values(0.1f, 0.9f)] float y, [Values] bool isTurned)
        {
            var map = ArenaWithWalls(new int2[0], Enumerable.Range(0, 9).Select(i => isTurned ? new int2(i, 4) : new int2(4, i)).ToArray());
            var from = new int2(fromX, fromY);
            var place = new float2(4f + x, 3f + y);
            var corner = map.ToWorld(int2.zero) - 0.5f;

            Assert.That(map.TryFindConnectedCellBeside(isTurned ? from.yx : from, corner + (isTurned ? place.yx : place), out var cell), Is.True);

            Assert.That(isTurned ? cell.yx : cell, Is.EqualTo(new int2(fromX < 4 ? 3 : 5, 3)));
        }

        /// <summary>From the fence's own line, past its end, both sides are equally near: the one of the clicked half.</summary>
        [TestCase(0.1f, 3)]
        [TestCase(0.9f, 5)]
        public void FindConnectedCellBeside_InLineWithTheFence_TheClickedHalf(float x, int expectedX)
        {
            var map = ArenaWithWalls(new int2[0], Enumerable.Range(0, 7).Select(y => new int2(4, y)).ToArray());

            Assert.That(map.TryFindConnectedCellBeside(new int2(4, 8), map.ToWorld(new int2(4, 3)) + new float2(x - 0.5f, 0f), out var cell), Is.True);

            Assert.That(cell, Is.EqualTo(new int2(expectedX, 3)));
        }

        /// <summary>Round the end of a fence there is one side: the nearest cell to the place.</summary>
        [Test]
        public void FindConnectedCellBeside_TheEndOfAFence_NearestToThePlace()
        {
            var map = ArenaWithWalls(new int2[0], new int2(4, 0), new int2(4, 1), new int2(4, 2), new int2(4, 3));

            Assert.That(map.TryFindConnectedCellBeside(new int2(2, 3), map.ToWorld(new int2(4, 3)) + new float2(0.4f, 0f), out var cell), Is.True);

            Assert.That(cell, Is.EqualTo(new int2(5, 3)));
        }

        private NavGridView Arena(int2? wall = null)
        {
            return ArenaWithWalls(wall.HasValue ? new[] { wall.Value } : new int2[0]);
        }

        private NavGridView ArenaWithWalls(IEnumerable<int2> walls, params int2[] water)
        {
            var definitions = new TestContent().Create();
            var arena = definitions.Locations.Find(l => l.Key == "arena");
            arena.BlockedCells.AddRange(walls);
            new TestContent().AddLow(arena, water);
            // The entry must stand on a walkable cell; the far corner is off every wall these tests build.
            arena.EntryPosition = new float2(9.5f, 9.5f);

            _content = new ContentBlobBuilder().Build(definitions);
            var contentIndex = _content.Value.FindLocation(new ContentId("arena"));
            return new NavGridView(_content, contentIndex, new float2(2000f, 0f));
        }
    }
}
