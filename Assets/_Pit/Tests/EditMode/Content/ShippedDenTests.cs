using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped den of the pack leader (Plan 08 M4): a cave with one enemy, which the group sees from the entry before it is seen. Like
    /// <see cref="ShippedForestTests"/> these check the rules of the layout, not its cells, but for the rock, which is one drawing.
    /// </summary>
    public sealed class ShippedDenTests
    {
        private const string Leader = "pack_leader";
        private const string Dark = "cave_dark_tile";
        private const string Block = "cave_block_tile";
        private const string Rock = "cave_wall_";
        private const string ManifestPath = "Assets/_Pit/Art/Cave/cave.manifest.json";

        private ShippedLocation _den = null!;

        [OneTimeSetUp]
        public void BuildShippedContent()
        {
            _den = new ShippedLocation("pack_leader_den");
        }

        [OneTimeTearDown]
        public void DisposeShippedContent()
        {
            _den?.Dispose();
        }

        [Test]
        public void ItsNameAndKey_NothingButTheLeader()
        {
            var zone = _den.ZonesByDistance().Single();

            Assert.That((_den.Asset.DisplayName, _den.Asset.KeyItem!.name), Is.EqualTo(("Pack leader's den", "wolf_lure")));
            Assert.That((zone.Enemy, zone.Count, zone.RespawnTicks), Is.EqualTo((Leader, 1, 0)));
            Assert.That(zone.Cells.Count(), Is.EqualTo(1), "always on the same place");
            Assert.That((_den.Asset.IsHub, _den.Asset.Npcs.Count, _den.Asset.Passages.Count), Is.EqualTo((false, 0, 0)));
        }

        /// <summary>A group gathers at the entry unseen, and on autobattle finds the leader from there.</summary>
        [Test]
        public void Leader_SeesNobodyAtTheEntry_IsFoundFromIt()
        {
            ref var content = ref _den.Content;
            ref var leader = ref content.Enemies[content.FindEnemy(new ContentId(Leader))];
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _den.Content.Classes[i].BodyRadius);

            float way = math.distance(LeadersPlace(), _den.Baked.EntryPosition);

            Assert.That(way, Is.InRange(9f, 11f));
            Assert.That(way, Is.GreaterThan(leader.AggroRange + leader.BodyRadius + widest));
            Assert.That(way, Is.LessThan(_den.Rules.DefaultSearchRadius));
        }

        /// <summary>Every floor cell lies in a free square of two by two cells, and such squares lead from the entry to each: no way is narrower.</summary>
        [Test]
        public void EveryWay_AtLeastTwoCellsWide()
        {
            var floor = Floor();
            var squares = floor.Where(cell => Square(cell).All(floor.Contains)).ToHashSet();
            var entry = (int2)math.floor(_den.Baked.EntryPosition);
            Assert.That(squares, Has.Member(entry), "precondition: a square at the entry");
            var reached = new List<int2> { entry };
            for (int i = 0; i < reached.Count; i++)
            {
                foreach (var step in new[] { new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1) })
                {
                    if (squares.Contains(reached[i] + step) && !reached.Contains(reached[i] + step))
                    {
                        reached.Add(reached[i] + step);
                    }
                }
            }

            Assert.That(floor.Except(reached.SelectMany(Square)), Is.Empty);
        }

        /// <summary>The howl's wolves come on free cells of their own, as far from the leader's place as the howl says.</summary>
        [Test]
        public void RoundTheLeadersPlace_RoomForTwoCalls()
        {
            ref var content = ref _den.Content;
            ref var howl = ref content.Skills[content.FindSkill(new ContentId("pack_howl"))];
            var (least, most, count) = (howl.SummonMinDistance, howl.SummonMaxDistance, howl.SummonCount * howl.HealthTriggers.Length);

            int room = Floor().Count(cell => math.distance(cell + new float2(0.5f), LeadersPlace()) is var way && way >= least && way <= most);

            Assert.That(room, Is.GreaterThan(4 * count));
        }

        /// <summary>The rock is one drawing cut a piece a cell: a piece on another cell would break it. None lies on the floor.</summary>
        [Test]
        public void EachPieceOfTheRock_OnItsCell()
        {
            var pieces = JObject.Parse(File.ReadAllText(ManifestPath))["walls"]!["pieces"]!.Select(piece => ((string)piece["name"]! + "_tile", new int2((int)piece["cell"]![0]!, (int)piece["cell"]![1]!))).ToList();

            var painted = CellsOf(_den.Asset.Map!.Decor).Where(cell => cell.Name.StartsWith(Rock)).ToList();

            Assert.That(pieces, Is.Not.Empty);
            Assert.That(painted, Is.EquivalentTo(pieces));
            Assert.That(painted.Select(piece => piece.Cell).Intersect(Floor()), Is.Empty);
        }

        /// <summary>Past the floor all is black and blocked, and the black goes on past the map: no edge is drawn there.</summary>
        [Test]
        public void PastTheFloor_BlackAndBlocked()
        {
            var map = _den.Asset.Map!;
            var size = _den.Baked.Size;
            var dark = CellsOf(map.Ground).Where(cell => cell.Name == Dark).Select(cell => cell.Cell).ToHashSet();

            Assert.That(dark, Is.EquivalentTo(CellsOf(map.Walls).Where(cell => cell.Name == Block).Select(cell => cell.Cell)));
            Assert.That(CellsOf(map.Ground).Where(cell => cell.Cell.x == 0 || cell.Cell.y == 0 || cell.Cell.x == size.x - 1 || cell.Cell.y == size.y - 1).Select(cell => cell.Name), Is.All.EqualTo(Dark));
            var edges = _den.Asset.Edges;
            Assert.That(new[] { edges.TopLeft, edges.TopRight, edges.BottomRight, edges.BottomLeft }, Is.All.Null);
            Assert.That((edges.SideRadius, edges.EndRadius, edges.Roads.Count), Is.EqualTo((0f, 0f, 0)));
        }

        private float2 LeadersPlace() => _den.ZonesByDistance().Single().Cells[0] + new float2(0.5f);

        /// <summary>The cells that can be walked on.</summary>
        private HashSet<int2> Floor()
        {
            var map = _den.Asset.Map!;
            return CellsOf(map.Ground).Select(cell => cell.Cell).Except(CellsOf(map.Walls).Select(cell => cell.Cell)).ToHashSet();
        }

        private IEnumerable<int2> Square(int2 cell) => new[] { cell, cell + new int2(1, 0), cell + new int2(0, 1), cell + 1 };

        private List<(string Name, int2 Cell)> CellsOf(Tilemap tilemap)
        {
            var cells = new List<(string, int2)>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.GetTile(cell) is { } tile)
                {
                    cells.Add((tile.name, new int2(cell.x, cell.y)));
                }
            }

            return cells;
        }
    }
}
