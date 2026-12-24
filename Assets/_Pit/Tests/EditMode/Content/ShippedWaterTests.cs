using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Presentation.Village;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Movement;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped waters (Living world M3): two ponds and a stream with a bridge and two fords on the field, a pond with a jetty in the
    /// village. Like <see cref="ShippedFieldTests"/> these check the rules of the layout, not its cells, but for a few places
    /// named here: whoever moves a water moves them too.
    /// </summary>
    public sealed class ShippedWaterTests
    {
        private const string FieldKey = "field";
        private const int FewestDeepCells = 430;
        private const int MostDeepCells = 530;
        private const int FewestVillageDeepCells = 50;
        private const int MostVillageDeepCells = 80;
        /// <summary>The bridge is as wide as the road, and the stream under it no wider than this many cells.</summary>
        private const int MostCoveredCells = 12;
        /// <summary>Between the centers of two units at the ends of a bow's reach: the shot's 6 and two radii of 0.3.</summary>
        private const float BowReach = 6.6f;
        private const string Bush = "bush_tile";
        private const string Rail = "bridge_rail";
        /// <summary>The cell of the road in the middle of the bridge.</summary>
        private readonly int2 _onTheBridge = new int2(34, 35);
        private readonly int2 _farSide = new int2(94, 85);
        private readonly int2 _jettyEnd = new int2(15, 54);
        private readonly int2 _jettyShore = new int2(15, 50);
        private readonly int2[] _around =
        {
            new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1), new int2(1, 1), new int2(-1, 1), new int2(1, -1), new int2(-1, -1),
        };

        private readonly PlaceholderTiles _placeholders = new PlaceholderTiles();
        private BlobAssetReference<ContentBlob> _blob;
        private MovementRules _movement;
        private DecisionRules _decisions;
        private int _ticksPerSecond;
        private LocationAsset _field = null!;
        private LocationAsset _hub = null!;

        [OneTimeSetUp]
        public void BuildShippedContent()
        {
            using var subscene = new SimulationSubscene();
            var config = subscene.Find<SimConfigAuthoring>();
            _movement = config.CreateMovementRules();
            _decisions = config.CreateDecisionRules();
            _ticksPerSecond = config.TicksPerSecond;
            var assets = subscene.Catalog.Assets;
            _blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            _field = assets.OfType<LocationAsset>().Single(location => location.name == FieldKey);
            _hub = assets.OfType<LocationAsset>().Single(location => location.IsHub);
        }

        [OneTimeTearDown]
        public void DisposeShippedContent()
        {
            if (_blob.IsCreated)
            {
                _blob.Dispose();
            }
        }

        [Test]
        public void Field_TwoPondsAndAStream()
        {
            var waters = Waters(_field.Map!);

            Assert.That(waters, Has.Count.EqualTo(3));
            Assert.That(CellsOf(_field.Map!, WaterDepth.Deep), Has.Count.InRange(FewestDeepCells, MostDeepCells));
            var stream = waters.Single(water => water.Contains(_onTheBridge));
            Assert.That(LooksOf(_field.Map!, stream), Is.EqualTo(new[] { "lake" }));
            foreach (var pond in waters.Where(water => water != stream))
            {
                Assert.That(LooksOf(_field.Map!, pond), Is.EqualTo(new[] { "marsh" }));
                Assert.That(pond.All(cell => WaterAt(_field.Map!, cell) == WaterDepth.Deep), Is.True, "nobody crosses a pond");
            }
        }

        [Test]
        public void Village_OnePond_WithTheJettyOverIt()
        {
            var map = _hub.Map!;

            Assert.That(Waters(map), Has.Count.EqualTo(1));
            Assert.That(LooksOf(map, Waters(map)[0]), Is.EqualTo(new[] { "lake" }));
            Assert.That(CellsOf(map, WaterDepth.Deep), Has.Count.InRange(FewestVillageDeepCells, MostVillageDeepCells));
            Assert.That(CellsOf(map, WaterDepth.Shallow), Is.Empty);
            Assert.That(CellsOf(map, WaterDepth.Covered), Is.EquivalentTo(DecksOn(map).Where(cell => WaterAt(map, cell) != WaterDepth.None)));
            Assert.That(CellsOf(map, WaterDepth.Covered), Has.Member(_jettyEnd));
            Assert.That(PaintedOn(map.Decor).Values.Select(tile => tile.name).Where(_placeholders.Jetty.Contains), Is.EquivalentTo(_placeholders.Jetty), "each piece once");
        }

        /// <summary>A walker goes out on the jetty: a spot at its end, linked to one on the shore.</summary>
        [Test]
        public void Village_AWalkSpotAtTheJettysEnd_LinkedToTheShore()
        {
            ref var village = ref Location(_hub);
            var links = new WalkSpots();
            links.Build(_hub.Map!.Zones, village.Walkable.ToArray(), village.Size, new ShippedPresentation().LoadConfig().Village.LinkCells);
            var cells = Enumerable.Range(0, links.Count).Select(spot => links.CellOf(spot)).ToList();
            int end = cells.FindIndex(cell => math.all(cell == _jettyEnd));

            Assert.That(end, Is.Not.Negative, "a spot at the jetty's end");
            Assert.That(Enumerable.Range(0, links.LinkCount(end)).Select(link => cells[links.LinkOf(end, link)]), Has.Member(_jettyShore));
        }

        [Test]
        public void Water_NotUnderWallsZonesOrMeadows([Values] bool isHub)
        {
            var map = (isHub ? _hub : _field).Map!;
            foreach (var cell in Waters(map).SelectMany(water => water))
            {
                Assert.That(map.Walls.HasTile(At(cell)), Is.False, $"a wall at {cell}");
                Assert.That(!map.Zones.HasTile(At(cell)) || WaterAt(map, cell) == WaterDepth.Covered, Is.True, $"a zone or a walk spot at {cell}");
                Assert.That(map.Decor.GetTile(At(cell)) is MapTile { Clumps: { Length: > 0 } }, Is.False, $"a meadow at {cell}");
            }
        }

        /// <summary>
        /// Only what grows in water, lies on it or carries a way over it is painted on its cells, and nothing that hangs over them
        /// stands beside them: a bush at the very edge looks as if it stood in the water.
        /// </summary>
        [Test]
        public void Water_HoldsOnlyWhatBelongsThere([Values] bool isHub)
        {
            var map = (isHub ? _hub : _field).Map!;
            var belongs = _placeholders.Reeds.Concat(_placeholders.Lilies).Concat(_placeholders.Bridge).Concat(_placeholders.Jetty).ToHashSet();
            foreach (var cell in Waters(map).SelectMany(water => water))
            {
                var tile = map.Decor.GetTile(At(cell));
                Assert.That(tile == null || belongs.Contains(tile.name), Is.True, $"{(tile != null ? tile.name : "")} on the water at {cell}");
                Assert.That(tile == null || !_placeholders.Reeds.Contains(tile.name) || WaterAt(map, cell) == WaterDepth.Deep, Is.True, $"reeds where one walks, at {cell}");
                foreach (var step in _around)
                {
                    var beside = map.Decor.GetTile(At(cell + step));
                    Assert.That(beside == null || beside.name != Bush, Is.True, $"a bush at {cell + step}, beside the water");
                }
            }

            foreach (var plant in PaintedOn(map.Decor).Where(painted => _placeholders.Reeds.Concat(_placeholders.Lilies).Contains(painted.Value.name)))
            {
                Assert.That(WaterAt(map, plant.Key), Is.EqualTo(WaterDepth.Deep), $"{plant.Value.name} at {plant.Key}");
            }
        }

        /// <summary>
        /// The deck is one tile a cell, and the water under it is walked on: a deck tile without a rail on water lies on a covered cell,
        /// and every covered cell has one. A rail over the water stands beside the way, on a sliver of the deck over deep water.
        /// </summary>
        [Test]
        public void Bridge_EachPieceOnce_CarriesWhoeverWalksOnIt()
        {
            var map = _field.Map!;
            var decks = DecksOn(map).ToList();
            var covered = CellsOf(map, WaterDepth.Covered);

            Assert.That(PaintedOn(map.Decor).Values.Select(tile => tile.name).Where(name => name.StartsWith("bridge_")), Is.EquivalentTo(_placeholders.Bridge), "each piece once");
            Assert.That(covered, Has.Count.InRange(1, MostCoveredCells));
            Assert.That(decks.Where(cell => WaterAt(map, cell) != WaterDepth.None && !HasRail(map, cell)), Is.EquivalentTo(covered));
            foreach (var cell in decks.Where(cell => HasRail(map, cell)))
            {
                Assert.That(WaterAt(map, cell), Is.EqualTo(WaterDepth.Deep).Or.EqualTo(WaterDepth.None), $"the rail at {cell} stands in nobody's way");
            }
        }

        /// <summary>The road and what the bridge covers are one way, walkable all along, from the entry's side to the far one.</summary>
        [Test]
        public void Road_GoesOverTheBridge()
        {
            var map = _field.Map!;
            ref var field = ref Location(_field);
            var road = PaintedOn(map.Ground).Where(painted => _placeholders.IsRoad(painted.Value)).Select(painted => painted.Key).ToHashSet();
            var walkable = WalkableCells(ref field);

            Assert.That(road.Where(cell => !walkable.Contains(cell) && !map.Walls.HasTile(At(cell))), Is.Empty);
            Assert.That(road, Is.SupersetOf(CellsOf(map, WaterDepth.Covered)));
            var way = Flood(road, _onTheBridge);
            var beyond = Flood(road.Where(cell => WaterAt(map, cell) != WaterDepth.Covered).ToHashSet(), way.OrderBy(cell => math.csum(cell)).First());
            Assert.That(way.Count, Is.GreaterThan(beyond.Count + MostCoveredCells), "the bridge joins two pieces of road");
        }

        [Test]
        public void Stream_CrossedOnlyByTheBridgeAndTheFords()
        {
            var map = _field.Map!;
            ref var field = ref Location(_field);
            var walkable = WalkableCells(ref field);
            var fords = CellsOf(map, WaterDepth.Shallow);
            var bridge = CellsOf(map, WaterDepth.Covered);
            var entry = (int2)math.floor(field.EntryPosition);

            Assert.That(Flood(walkable.Except(fords).Except(bridge).ToHashSet(), entry), Has.No.Member(_farSide), "no dry way round");
            Assert.That(Flood(walkable.Except(fords).ToHashSet(), entry), Has.Member(_farSide), "over the bridge");
            foreach (var ford in Pieces(fords))
            {
                var others = fords.Where(cell => !ford.Contains(cell)).Concat(bridge);
                Assert.That(Flood(walkable.Except(others).ToHashSet(), entry), Has.Member(_farSide), $"through the ford at {ford.First()}");
            }

            Assert.That(Pieces(fords), Has.Count.EqualTo(2), "one on each side of the bridge");
        }

        /// <summary>
        /// The rule of LocationContentBuilder for wide enemies, which it asks only where one lives. The village's pond does make tight
        /// cells, by its fence and round the jetty: no enemy ever walks there, so only the field is held to it.
        /// </summary>
        [Test]
        public void Field_WaterMakesNoTightPassage()
        {
            ref var field = ref Location(_field);
            var walkable = WalkableCells(ref field);
            var withoutWater = walkable.Concat(CellsOf(_field.Map!, WaterDepth.Deep)).ToHashSet();

            Assert.That(walkable.Where(cell => IsTight(walkable, cell) && !IsTight(withoutWater, cell)), Is.Empty);
        }

        /// <summary>From the entry's side to the far side, where the ways round are longest, and across the corners of the stream.</summary>
        [Test]
        public void Field_SearchesRoundTheWater_WithinTheBudget()
        {
            var ways = new[]
            {
                (new int2(8, 8), new int2(5, 57)), (new int2(8, 8), new int2(62, 6)), (new int2(2, 51), new int2(62, 6)),
                (new int2(8, 8), new int2(28, 43)), (new int2(3, 52), new int2(5, 57)), (new int2(5, 57), new int2(3, 52)),
            };
            var grid = Grid(_field);
            using var search = new Search(grid.Size);
            foreach (var (from, to) in ways)
            {
                Assert.That(search.Way(grid, from, to, _movement.MaxSearchNodes), Is.Positive, $"{from} to {to}");
                TestContext.WriteLine($"{from} to {to}: {search.ClosedCells} cells closed of {_movement.MaxSearchNodes}");
                Assert.That(search.ClosedCells, Is.LessThan(_movement.MaxSearchNodes / 2), $"{from} to {to}");
            }
        }

        /// <summary>
        /// Whoever is shot over the water from anywhere gets round it before it gives up (WaterChaseTicks of the shipped config): the way
        /// between every two cells a bow's reach apart with deep water between them. Measured along the grid, which is a little longer
        /// than the smoothed way that is walked.
        /// </summary>
        [Test]
        public void Field_LongestWayRound_FitsWaterChaseTicks()
        {
            ref var field = ref Location(_field);
            var grid = Grid(_field);
            using var search = new Search(grid.Size);
            var shores = WalkableCells(ref field).Intersect(CellsOf(_field.Map!, WaterDepth.Deep).SelectMany(Within)).ToHashSet();
            float longest = 0f;
            var ends = default((int2, int2));
            int pairs = 0;
            foreach (var from in shores)
            {
                foreach (var to in Within(from))
                {
                    // Each pair once: the way back is as long.
                    bool isFirst = to.y > from.y || (to.y == from.y && to.x > from.x);
                    if (!isFirst || !shores.Contains(to) || !grid.IsDeepWaterBetween(grid.ToWorld(from), grid.ToWorld(to)))
                    {
                        continue;
                    }

                    pairs++;
                    float way = search.Way(grid, from, to, _movement.MaxSearchNodes);
                    Assert.That(way, Is.Positive, $"no way from {from} to {to}");
                    if (way > longest)
                    {
                        longest = way;
                        ends = (from, to);
                    }
                }
            }

            float ticks = longest / _movement.BaseMoveSpeed * _ticksPerSecond;
            TestContext.WriteLine($"{pairs} pairs, the longest way {longest:F1} cells, {ticks:F0} ticks, from {ends.Item1} to {ends.Item2}");
            Assert.That(pairs, Is.GreaterThan(1000), "precondition: the water lies between");
            Assert.That(ticks, Is.LessThan(_decisions.WaterChaseTicks), $"from {ends.Item1} to {ends.Item2}");
        }

        /// <summary>The nearest zones' rats can be shot from the far shore: deep water between, and nothing that stops a shot.</summary>
        [Test]
        public void Field_ShotOverTheStream_HasNoWallInItsWay()
        {
            var grid = Grid(_field);
            foreach (var (from, to) in new[] { (new int2(24, 38), new int2(28, 43)), (new int2(38, 26), new int2(43, 30)) })
            {
                var start = grid.ToWorld(from);
                var end = grid.ToWorld(to);
                Assert.That(math.distance(start, end), Is.LessThanOrEqualTo(BowReach));
                Assert.That(grid.IsWalkable(from) && grid.IsWalkable(to), Is.True);
                Assert.That(grid.IsDeepWaterBetween(start, end), Is.True);
                for (float along = 0f; along <= 1f; along += 0.01f)
                {
                    var cell = grid.ToCell(math.lerp(start, end, along));
                    Assert.That(grid.IsWalkable(cell) || grid.IsDeepWater(cell), Is.True, $"a wall at {cell}");
                }
            }
        }

        private ref LocationBlob Location(LocationAsset location)
        {
            return ref _blob.Value.Locations[IndexOf(location)];
        }

        private NavGridView Grid(LocationAsset location) => new NavGridView(_blob, IndexOf(location), float2.zero);

        private int IndexOf(LocationAsset location) => _blob.Value.FindLocation(new ContentId(location.name));

        private Vector3Int At(int2 cell) => new Vector3Int(cell.x, cell.y, 0);

        private WaterDepth WaterAt(LocationMap map, int2 cell)
        {
            return map.Ground.GetTile(At(cell)) is MapTile tile ? tile.Water : WaterDepth.None;
        }

        private List<string> LooksOf(LocationMap map, HashSet<int2> water)
        {
            return water.Select(cell => ((MapTile)map.Ground.GetTile(At(cell))).WaterLook!.name).Distinct().ToList();
        }

        private bool HasRail(LocationMap map, int2 cell) => map.Decor.GetSprite(At(cell)).name.StartsWith(Rail);

        /// <summary>The cells with a piece of the bridge or of the jetty.</summary>
        private IEnumerable<int2> DecksOn(LocationMap map)
        {
            var decks = _placeholders.Bridge.Concat(_placeholders.Jetty).ToHashSet();
            return PaintedOn(map.Decor).Where(painted => decks.Contains(painted.Value.name)).Select(painted => painted.Key);
        }

        private Dictionary<int2, TileBase> PaintedOn(Tilemap tilemap)
        {
            var tiles = new Dictionary<int2, TileBase>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile(cell);
                if (tile != null)
                {
                    tiles.Add(new int2(cell.x, cell.y), tile);
                }
            }

            return tiles;
        }

        private HashSet<int2> CellsOf(LocationMap map, WaterDepth depth)
        {
            return PaintedOn(map.Ground).Where(painted => painted.Value is MapTile tile && tile.Water == depth).Select(painted => painted.Key).ToHashSet();
        }

        /// <summary>The map's waters, of any depth, each a piece of its own.</summary>
        private List<HashSet<int2>> Waters(LocationMap map)
        {
            return Pieces(PaintedOn(map.Ground).Where(painted => painted.Value is MapTile { Water: not WaterDepth.None }).Select(painted => painted.Key));
        }

        private HashSet<int2> WalkableCells(ref LocationBlob location)
        {
            var cells = new HashSet<int2>();
            for (int i = 0; i < location.Walkable.Length; i++)
            {
                if (location.Walkable[i])
                {
                    cells.Add(new int2(i % location.Size.x, i / location.Size.x));
                }
            }

            return cells;
        }

        /// <summary>The cells in pieces that touch by a side or a corner.</summary>
        private List<HashSet<int2>> Pieces(IEnumerable<int2> cells)
        {
            var left = cells.ToHashSet();
            var pieces = new List<HashSet<int2>>();
            while (left.Count > 0)
            {
                var piece = Reach(left, left.First(), _around);
                left.ExceptWith(piece);
                pieces.Add(piece);
            }

            return pieces;
        }

        /// <summary>The cells reached from one of them through their sides.</summary>
        private HashSet<int2> Flood(HashSet<int2> cells, int2 start) => Reach(cells, start, _around.Take(4).ToArray());

        private HashSet<int2> Reach(HashSet<int2> cells, int2 start, int2[] steps)
        {
            var reached = new HashSet<int2> { start };
            var open = new Stack<int2>();
            open.Push(start);
            while (open.Count > 0)
            {
                var cell = open.Pop();
                foreach (var step in steps)
                {
                    if (cells.Contains(cell + step) && reached.Add(cell + step))
                    {
                        open.Push(cell + step);
                    }
                }
            }

            return reached;
        }

        private IEnumerable<int2> Within(int2 cell)
        {
            int reach = (int)math.floor(BowReach);
            for (int y = -reach; y <= reach; y++)
            {
                for (int x = -reach; x <= reach; x++)
                {
                    if (math.length(new float2(x, y)) <= BowReach)
                    {
                        yield return cell + new int2(x, y);
                    }
                }
            }
        }

        /// <summary>As LocationContentBuilder.IsTightPassage, along either axis.</summary>
        private bool IsTight(HashSet<int2> walkable, int2 cell)
        {
            return IsTight(walkable, cell, new int2(1, 0)) || IsTight(walkable, cell, new int2(0, 1));
        }

        private bool IsTight(HashSet<int2> walkable, int2 cell, int2 ahead)
        {
            var side = ahead.yx;
            bool isLeftBlocked = !walkable.Contains(cell - side);
            bool isRightBlocked = !walkable.Contains(cell + side);
            var next = cell + ahead;
            return (isLeftBlocked && isRightBlocked)
                || (walkable.Contains(next) && ((isLeftBlocked && !walkable.Contains(next + side)) || (isRightBlocked && !walkable.Contains(next - side))));
        }

        /// <summary>The game's own search, with its memory.</summary>
        private sealed class Search : System.IDisposable
        {
            private PathScratch _scratch;
            private NativeList<int2> _cells;

            public Search(int2 size)
            {
                _scratch = new PathScratch(size.x * size.y);
                _cells = new NativeList<int2>(256, Allocator.Persistent);
            }

            public int ClosedCells => _scratch.LastClosedCount;

            /// <summary>How long the way between two cells is, from center to center; 0 when the search found no whole way.</summary>
            public float Way(in NavGridView grid, int2 from, int2 to, int maxNodes)
            {
                _cells.Clear();
                default(GridPathfinder).FindPath(grid, from, to, maxNodes, ref _scratch, ref _cells);
                if (_cells.Length == 0 || math.any(_cells[_cells.Length - 1] != to))
                {
                    return 0f;
                }

                float way = 0f;
                var last = from;
                foreach (var cell in _cells)
                {
                    way += math.distance(last, cell);
                    last = cell;
                }

                return way;
            }

            public void Dispose()
            {
                _scratch.Dispose();
                _cells.Dispose();
            }
        }
    }
}
