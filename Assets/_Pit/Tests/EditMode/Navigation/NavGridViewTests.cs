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
        public void DeepWater_NotWalkable_ToldFromAWall()
        {
            var map = ArenaWithWalls(new[] { new int2(2, 2) }, water: new int2(3, 2));

            Assert.That((map.IsWalkable(new int2(3, 2)), map.IsDeepWater(new int2(3, 2))), Is.EqualTo((false, true)));
            Assert.That(map.IsDeepWater(new int2(2, 2)), Is.False, "a wall");
            Assert.That(map.IsDeepWater(new int2(4, 2)), Is.False, "open ground");
            Assert.That(map.IsDeepWater(new int2(-1, 2)), Is.False, "outside the map");
            Assert.That(map.IsDeepWater(new int2(10, 2)), Is.False, "outside the map");
        }

        /// <summary>Water on (4, 4) and (5, 4), a wall on (4, 7); the lines are local to the arena.</summary>
        [TestCase(1.5f, 4.5f, 8.5f, 4.5f, true, Description = "straight across")]
        [TestCase(8.5f, 4.5f, 1.5f, 4.5f, true, Description = "and back")]
        [TestCase(4.2f, 1.1f, 4.2f, 9.9f, true, Description = "along the other axis")]
        [TestCase(2.5f, 2.5f, 7.5f, 6.5f, true, Description = "aslant")]
        [TestCase(1.5f, 7.9f, 5.2f, 4.9f, true, Description = "ends in it")]
        [TestCase(4.3f, 4.3f, 4.3f, 4.3f, true, Description = "a point in it")]
        [TestCase(1.5f, 3.9f, 8.5f, 3.9f, false, Description = "beside it")]
        [TestCase(1.5f, 5.5f, 4.5f, 5.1f, false, Description = "along its shore")]
        [TestCase(1.5f, 4.5f, 3.9f, 4.5f, false, Description = "ends before it")]
        [TestCase(1.5f, 7.5f, 8.5f, 7.5f, false, Description = "a wall is no water")]
        [TestCase(2.5f, 2.5f, 2.5f, 2.5f, false, Description = "a point on land")]
        public void IsDeepWaterBetween_CellsOnTheLine(float fromX, float fromY, float toX, float toY, bool isWater)
        {
            var map = ArenaWithWalls(new[] { new int2(4, 7) }, new int2(4, 4), new int2(5, 4));
            var origin = map.ToWorld(int2.zero) - 0.5f;

            Assert.That(map.IsDeepWaterBetween(origin + new float2(fromX, fromY), origin + new float2(toX, toY)), Is.EqualTo(isWater));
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

        private NavGridView Arena(int2? wall = null)
        {
            return ArenaWithWalls(wall.HasValue ? new[] { wall.Value } : new int2[0]);
        }

        private NavGridView ArenaWithWalls(IEnumerable<int2> walls, params int2[] water)
        {
            var definitions = new TestContent().Create();
            var arena = definitions.Locations.Find(l => l.Key == "arena");
            arena.BlockedCells.AddRange(walls);
            new TestContent().AddDeepWater(arena, water);
            // The entry must stand on a walkable cell; the far corner is off every wall these tests build.
            arena.EntryPosition = new float2(9.5f, 9.5f);

            _content = new ContentBlobBuilder().Build(definitions);
            var contentIndex = _content.Value.FindLocation(new ContentId("arena"));
            return new NavGridView(_content, contentIndex, new float2(2000f, 0f));
        }
    }
}
