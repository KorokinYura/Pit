using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Village;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;

namespace Pit.Tests.Presentation.Village
{
    /// <summary>The hub's walk spots, read from a drawn map's Zones tilemap and linked by clear straight lines.</summary>
    public sealed class WalkSpotsTests
    {
        private const float LinkCells = 8f;
        private TestMaps _maps = null!;
        private MapTile _spot = null!;

        [SetUp]
        public void CreateMaps()
        {
            _maps = new TestMaps();
            _spot = _maps.CreateZoneTile("walk_spot_tile");
            _spot.IsWalkSpot = true;
        }

        [TearDown]
        public void DisposeMaps()
        {
            _maps.Dispose();
        }

        [Test]
        public void Link_WithinLinkCells_ClearLine()
        {
            var map = _maps.Create(new int2(14, 4));
            _maps.PaintZone(map, _spot, new int2(1, 1), new int2(6, 1), new int2(12, 1));
            var spots = new WalkSpots();

            spots.Build(map.Zones, AllWalkable(new int2(14, 4)), new int2(14, 4), LinkCells);

            Assert.That(spots.Count, Is.EqualTo(3));
            int left = IndexOf(spots, new int2(1, 1));
            int middle = IndexOf(spots, new int2(6, 1));
            int right = IndexOf(spots, new int2(12, 1));
            Assert.That(spots.IsLinked(left, middle), Is.True, "5 cells apart, clear");
            Assert.That(spots.IsLinked(middle, left), Is.True, "links go both ways");
            Assert.That(spots.IsLinked(middle, right), Is.True, "6 cells apart, clear");
            Assert.That(spots.IsLinked(left, right), Is.False, "11 cells apart: past LinkCells");
            Assert.That(spots.LinkCount(middle), Is.EqualTo(2));
            Assert.That(spots.CenterOf(left), Is.EqualTo(new float2(1.5f, 1.5f)), "a spot stands at its cell's center");
        }

        [Test]
        public void NoLink_ThroughBlockedCell()
        {
            var size = new int2(8, 6);
            var map = _maps.Create(size);
            _maps.PaintZone(map, _spot, new int2(1, 1), new int2(5, 1), new int2(1, 4));
            var walkable = AllWalkable(size);
            // A fence cell between the first two spots.
            walkable[1 * size.x + 3] = false;
            var spots = new WalkSpots();

            spots.Build(map.Zones, walkable, size, LinkCells);

            int a = IndexOf(spots, new int2(1, 1));
            int b = IndexOf(spots, new int2(5, 1));
            int c = IndexOf(spots, new int2(1, 4));
            Assert.That(spots.IsLinked(a, b), Is.False, "the line crosses the blocked cell");
            Assert.That(spots.IsLinked(a, c), Is.True, "a clear line");
            Assert.That(spots.Nearest(new float2(4.9f, 1.2f)), Is.EqualTo(b));
        }

        [Test]
        public void NoSpots_WalkersStandAtEntry_WarnsOnce()
        {
            using var stage = new VillageStage();
            stage.Sim.Hire("a", "warrior");
            stage.Sim.Tick();
            // The first frame by hand, with the drawn village's walk spots taken off before the walkers read them.
            stage.Frame.Observe(stage.Now + 1f);
            Assert.That(stage.Watched.IsHub, Is.True, "precondition: the hub view");
            stage.Frame.Map.Instance!.Zones.ClearAllTiles();
            stage.Frame.Sync(stage.Now + 1f);
            stage.Selection.Sync();
            stage.Roster.Read();
            LogAssert.Expect(LogType.Warning, new Regex("no walk spots"));
            stage.Walkers.Sync(stage.Now + 1f);

            stage.Draw();
            stage.Draw();

            LogAssert.NoUnexpectedReceived();
            Assert.That(stage.Walkers.Spots.Count, Is.Zero);
            Assert.That(stage.Walkers.Walkers, Is.Not.Empty);
            Assert.That(stage.Walkers.Walkers.All(walker => walker.Position.Equals(stage.Watched.Entry)), Is.True, "every walker stands at the entry");
        }

        private bool[] AllWalkable(int2 size)
        {
            return Enumerable.Repeat(true, size.x * size.y).ToArray();
        }

        private int IndexOf(WalkSpots spots, int2 cell)
        {
            for (int i = 0; i < spots.Count; i++)
            {
                if (spots.CellOf(i).Equals(cell))
                {
                    return i;
                }
            }

            throw new AssertionException($"no spot at {cell}");
        }
    }
}
