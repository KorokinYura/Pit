using System.Collections.Generic;
using NUnit.Framework;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Sim.Physics;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Physics;

namespace Pit.Tests.Navigation
{
    /// <summary>
    /// The search for the nearest place a skill covers its target from, on bare grids without a line to ask for, and on ones in the
    /// physics world with it.
    /// </summary>
    public sealed class StandSearchTests
    {
        private const float Radius = 0.3f;
        private const float Touch = 0.1f;
        private const int NoLimit = int.MaxValue;
        private readonly List<BlobAssetReference<ContentBlob>> _blobs = new List<BlobAssetReference<ContentBlob>>();
        private PathScratch _scratch;

        [SetUp]
        public void CreateScratch()
        {
            _scratch = new PathScratch(0);
        }

        [TearDown]
        public void Dispose()
        {
            _scratch.Dispose();
            foreach (var blob in _blobs)
            {
                blob.Dispose();
            }

            _blobs.Clear();
        }

        /// <summary>
        /// Against a search that looks at everything, on random maps with places taken, a minimum range and a limit: the same answer,
        /// and a stand no farther than the nearest there is. An estimate above the true way left would find a farther one.
        /// </summary>
        [Test]
        public void RandomMaps_AsNearAsAFullSearch()
        {
            const int size = 24;
            var random = new Random(20261225);
            int found = 0, none = 0, limited = 0;
            for (int i = 0; i < 1000; i++)
            {
                var map = RandomMap(ref random, size, random.NextFloat(0f, 0.4f));
                using var taken = RandomBodies(ref random, size, random.NextInt(0, 60));
                var search = new StandSearch
                {
                    User = new UnitBody((float2)random.NextInt2(int2.zero, size) + 0.5f, Radius),
                    Target = new UnitBody(random.NextFloat2(0f, size), random.NextFloat(0f, 0.6f)),
                    Reach = new SkillReach(random.NextFloat(1f, 8f), random.NextBool() ? random.NextFloat(0f, 2f) : 0f, false, false),
                    Taken = taken.AsArray(),
                    TouchDistance = Touch,
                    MaxCost = random.NextBool() ? NoLimit : random.NextInt(1, 200),
                    MaxCells = NoLimit,
                };
                var ways = WaysFrom(map, map.ToCell(search.User.Position));
                int nearest = NearestCovered(map, search, ways);

                var result = search.Find(map, ref _scratch, out var cell);

                if (nearest >= search.MaxCost || nearest == NoLimit)
                {
                    Assert.That(result, Is.EqualTo(PathResult.NotFound), $"map {i}");
                    none += nearest == NoLimit ? 1 : 0;
                    limited += nearest == NoLimit ? 0 : 1;
                    continue;
                }

                found++;
                Assert.That(result, Is.EqualTo(PathResult.Found), $"map {i}");
                Assert.That(IsCovered(map, search, cell), Is.True, $"map {i}: {cell}");
                Assert.That(ways[cell.y * size + cell.x], Is.EqualTo(nearest), $"map {i}: {cell}");
            }

            Assert.That(new[] { found, none, limited }, Is.All.GreaterThan(50), "precondition: every answer was asked for");
        }

        /// <summary>The same for a skill that needs a clear line, among walls and water in the physics world.</summary>
        [Test]
        public void RandomMaps_WithALine_AsNearAsAFullSearch()
        {
            const int size = 20;
            var random = new Random(20261226);
            int found = 0, none = 0, turnedByLine = 0;
            for (int i = 0; i < 12; i++)
            {
                var content = new TestContent().Create();
                var field = content.Locations.Find(definition => definition.Key == "field");
                field.Size = new int2(size, size);
                field.SpawnZones.Clear();
                var entry = (int2)math.floor(field.EntryPosition);
                for (int index = 0; index < size * size; index++)
                {
                    var cell = new int2(index % size, index / size);
                    float share = random.NextFloat();
                    if (share < 0.25f && !cell.Equals(entry))
                    {
                        field.BlockedCells.Add(cell);
                        if (share < 0.1f)
                        {
                            field.DeepWaterCells.Add(cell);
                        }
                    }
                }

                using var sim = new SimTestWorld(content);
                sim.Tick(3);
                var blob = sim.GetSingleton<ContentDatabase>().Blob;
                var map = new NavGridView(blob, blob.Value.FindLocation(new ContentId("field")), sim.ToWorld("field", float2.zero));
                var line = new ShotLine(sim.GetSingleton<PhysicsWorldSingleton>().CollisionWorld);
                for (int question = 0; question < 60; question++)
                {
                    var search = new StandSearch
                    {
                        User = new UnitBody(map.ToWorld(random.NextInt2(int2.zero, size)), Radius),
                        Target = new UnitBody(sim.ToWorld("field", random.NextFloat2(0f, size)), Radius),
                        Reach = new SkillReach(random.NextFloat(2f, 6f), 0f, true, false),
                        Line = line,
                        TouchDistance = Touch,
                        MaxCost = NoLimit,
                        MaxCells = NoLimit,
                    };
                    var ways = WaysFrom(map, map.ToCell(search.User.Position));
                    int nearest = NearestCovered(map, search, ways);

                    var result = search.Find(map, ref _scratch, out var cell);

                    string which = $"map {i}, question {question}";
                    Assert.That(result, Is.EqualTo(nearest == NoLimit ? PathResult.NotFound : PathResult.Found), which);
                    if (nearest == NoLimit)
                    {
                        none++;
                        continue;
                    }

                    found++;
                    turnedByLine += search.Rays > 1 ? 1 : 0;
                    Assert.That(IsCovered(map, search, cell), Is.True, $"{which}: {cell}");
                    Assert.That(ways[cell.y * size + cell.x], Is.EqualTo(nearest), $"{which}: {cell}");
                }
            }

            Assert.That(new[] { found, none, turnedByLine }, Is.All.GreaterThan(50), "precondition: every answer was asked for");
        }

        /// <summary>
        /// Straight over the wall a cell in range is 2 tiles away and 17 to walk; the one taken is 4 tiles down the own side.
        /// </summary>
        [Test]
        public void NearestByWayWalked_NotAcrossTheWall()
        {
            var map = Blocked(12, Column(5, 1, 11));
            var search = NewSearch(from: new float2(4.5f, 9.5f), target: new float2(6.5f, 6.5f), range: 1.9f);

            Assert.That(search.Find(map, ref _scratch, out var cell), Is.EqualTo(PathResult.Found));

            Assert.That(cell, Is.EqualTo(new int2(4, 7)));
        }

        [Test]
        public void NobodyCanReachIt_AnsweredWithoutASearch()
        {
            var map = Blocked(30, Column(12, 0, 29));
            var search = NewSearch(from: new float2(2.5f, 10.5f), target: new float2(25.5f, 10.5f), range: 6f);

            Assert.That(search.Find(map, ref _scratch, out _), Is.EqualTo(PathResult.NotFound));

            Assert.That(_scratch.LastClosedCount, Is.Zero);
        }

        /// <summary>The two cells in range are taken: once both are refused the rest of the map isn't looked at.</summary>
        [Test]
        public void EveryPlaceTaken_EndsEarly()
        {
            var map = Blocked(60, Column(12, 0, 59));
            var search = NewSearch(from: new float2(2.5f, 10.5f), target: new float2(14.5f, 10f), range: 2.6f);
            using var taken = new NativeList<UnitBody>(Allocator.Temp);
            taken.Add(new UnitBody(new float2(11.5f, 9.5f), Radius));
            taken.Add(new UnitBody(new float2(11.5f, 10.5f), Radius));
            search.Taken = taken.AsArray();

            Assert.That(search.Find(map, ref _scratch, out _), Is.EqualTo(PathResult.NotFound));
            Assert.That(_scratch.LastClosedCount, Is.LessThan(60));

            search.MayTakeHeld = true;
            Assert.That((search.Find(map, ref _scratch, out var cell), cell, search.IsHeld), Is.EqualTo((PathResult.Found, new int2(11, 10), true)), "the nearest of them");

            search.Taken = taken.AsArray().GetSubArray(1, 1);
            Assert.That((search.Find(map, ref _scratch, out cell), cell, search.IsHeld), Is.EqualTo((PathResult.Found, new int2(11, 9), false)), "a free one before a nearer held one");

            search.HasFailedCell = true;
            search.FailedCell = new int2(11, 9);
            search.MayTakeHeld = false;
            Assert.That(search.Find(map, ref _scratch, out _), Is.EqualTo(PathResult.NotFound), "the one that failed is out");
        }

        [Test]
        public void RunsOut_GivesTheCellNearestTheRange()
        {
            var search = NewSearch(from: new float2(2.5f, 10.5f), target: new float2(25.5f, 10.5f), range: 6f);
            search.MaxCells = 5;

            Assert.That(search.Find(Blocked(30), ref _scratch, out var cell), Is.EqualTo(PathResult.Partial));

            Assert.That((cell, _scratch.LastClosedCount), Is.EqualTo((new int2(6, 10), 5)));
        }

        private StandSearch NewSearch(float2 from, float2 target, float range)
        {
            return new StandSearch
            {
                User = new UnitBody(from, Radius),
                Target = new UnitBody(target, Radius),
                Reach = new SkillReach(range, 0f, false, false),
                TouchDistance = Touch,
                MaxCost = NoLimit,
                MaxCells = NoLimit,
            };
        }

        private int NearestCovered(in NavGridView map, in StandSearch search, int[] ways)
        {
            int nearest = NoLimit;
            for (int i = 0; i < ways.Length; i++)
            {
                if (ways[i] < nearest && IsCovered(map, search, new int2(i % map.Size.x, i / map.Size.x)))
                {
                    nearest = ways[i];
                }
            }

            return nearest;
        }

        private bool IsCovered(in NavGridView map, in StandSearch search, int2 cell)
        {
            var there = new UnitBody(map.ToWorld(cell), search.User.Radius);
            foreach (var other in search.Taken)
            {
                if (math.distance(other.Position, there.Position) < other.Radius + there.Radius - Touch)
                {
                    return false;
                }
            }

            return map.IsWalkable(cell) && search.Reach.Covers(there, search.Target, search.Line);
        }

        /// <summary>The cost of the shortest way to every cell, a blocked one to start on included, by going over the whole map until nothing gets shorter.</summary>
        private int[] WaysFrom(in NavGridView map, int2 start)
        {
            var size = map.Size;
            var ways = new int[size.x * size.y];
            System.Array.Fill(ways, NoLimit);
            ways[start.y * size.x + start.x] = 0;
            for (bool isShorter = true; isShorter;)
            {
                isShorter = false;
                for (int i = 0; i < ways.Length; i++)
                {
                    var cell = new int2(i % size.x, i / size.x);
                    for (int y = -1; y <= 1 && ways[i] != NoLimit; y++)
                    {
                        for (int x = -1; x <= 1; x++)
                        {
                            var next = cell + new int2(x, y);
                            bool isDiagonal = x != 0 && y != 0;
                            bool isPastCorner = isDiagonal && !(map.IsWalkable(new int2(next.x, cell.y)) && map.IsWalkable(new int2(cell.x, next.y)));
                            int way = ways[i] + (isDiagonal ? 14 : 10);
                            if (map.IsWalkable(next) && !isPastCorner && way < ways[next.y * size.x + next.x])
                            {
                                ways[next.y * size.x + next.x] = way;
                                isShorter = true;
                            }
                        }
                    }
                }
            }

            return ways;
        }

        private NavGridView RandomMap(ref Random random, int size, float share)
        {
            var blocked = new List<int2>();
            // The first cell is the map's entry, which has to be walkable.
            for (int i = 1; i < size * size; i++)
            {
                if (random.NextFloat() < share)
                {
                    blocked.Add(new int2(i % size, i / size));
                }
            }

            return Blocked(size, blocked.ToArray());
        }

        private NativeList<UnitBody> RandomBodies(ref Random random, int size, int count)
        {
            var bodies = new NativeList<UnitBody>(Allocator.Temp);
            for (int i = 0; i < count; i++)
            {
                bodies.Add(new UnitBody(random.NextFloat2(0f, size), Radius));
            }

            return bodies;
        }

        private int2[] Column(int x, int fromY, int toY)
        {
            var cells = new int2[toY - fromY + 1];
            for (int i = 0; i < cells.Length; i++)
            {
                cells[i] = new int2(x, fromY + i);
            }

            return cells;
        }

        private NavGridView Blocked(int size, params int2[] cells)
        {
            var location = new LocationDefinition { Key = "grid", Size = new int2(size, size) };
            location.BlockedCells.AddRange(cells);
            var definitions = new TestContent().CreateStarterOnly();
            definitions.Locations.Add(location);
            var blob = new ContentBlobBuilder().Build(definitions);
            _blobs.Add(blob);
            return new NavGridView(blob, 0, float2.zero);
        }
    }
}
