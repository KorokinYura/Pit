using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped rat cellar, where the training ends: a hall with the stairs up beside its entry, two pairs of big rats, and the king in
    /// the far corner, who fights alone and whom nobody on autobattle goes for from the entry.
    /// </summary>
    public sealed class ShippedCellarTests
    {
        private const string CellarKey = "cellar";
        private const string King = "rat_king";
        private const string BigRat = "big_rat";

        private BlobAssetReference<ContentBlob> _blob;
        private LocationAsset _asset = null!;
        private DecisionRules _rules;

        [OneTimeSetUp]
        public void BuildShippedContent()
        {
            using var subscene = new SimulationSubscene();
            _rules = subscene.Find<SimConfigAuthoring>().CreateDecisionRules();
            var assets = subscene.Catalog.Assets;
            _blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(assets));
            _asset = assets.OfType<LocationAsset>().Single(location => location.name == CellarKey);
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
        public void Hall_SixteenCellsASide_TheKingAndTwoPairs()
        {
            ref var cellar = ref Cellar();

            Assert.That(cellar.Size, Is.EqualTo(new int2(16, 16)));
            Assert.That(Zones().Select(zone => (zone.Enemy, zone.Count)), Is.EquivalentTo(new[] { (King, 1), (BigRat, 2), (BigRat, 2) }));
        }

        /// <summary>One way out, back up to the outpost, at the picture of the stairs in the far right wall, and known from the start.</summary>
        [Test]
        public void Passage_AtTheStairs()
        {
            var stairs = _asset.Passages.Single();

            Assert.That((stairs.Target!.name, stairs.IsFoundByWalking), Is.EqualTo(("outpost", false)));
            var cell = (int2)math.floor(stairs.Position);
            Assert.That(cell.x, Is.EqualTo(Cellar().Size.x - 1), "beside the far right wall");
            Assert.That(_asset.Edges.TopRight!.Row[cell.y].name, Is.EqualTo("hall_stairs_up_tile"));
            Assert.That(_asset.Edges.TopRight.Row.Count(tile => tile.name == "hall_stairs_up_tile"), Is.EqualTo(1), "one picture of them");
            Assert.That(math.distance(stairs.Position, Cellar().EntryPosition), Is.LessThan(3f), "who comes down stands by them");
        }

        /// <summary>A click on the arch drawn in the wall is one on the stairs, but on the hall's floor, a cell from their place, it is the floor's.</summary>
        [Test]
        public void StairsArea_CoversTheDrawnArch()
        {
            var stairs = _asset.Passages.Single();
            var cell = new int2(Cellar().Size.x, (int)math.floor(stairs.Position.y));
            var picture = _asset.Edges.TopRight!.Row[cell.y].sprite;
            // The arch's opening in the picture: its foot on the left, its foot on the right, both its shoulders and its top.
            foreach (var corner in new[] { new int2(5, 94), new int2(27, 104), new int2(5, 62), new int2(26, 73), new int2(14, 56) })
            {
                var ground = new DrawnGround().Of(picture, cell, corner);
                Assert.That(Cellar().Passages[0].Area.Contains(ground), Is.True, $"{corner} is over {ground}");
            }

            Assert.That(Cellar().Passages[0].Area.Min.x, Is.EqualTo(Cellar().Size.x), "none of the floor");
        }

        [Test]
        public void ZonesAndStairs_CanBeWalkedTo()
        {
            int entry = RegionAt(Cellar().EntryPosition);

            Assert.That(RegionAt(_asset.Passages.Single().Position), Is.EqualTo(entry));
            foreach (var zone in Zones())
            {
                foreach (var cell in zone.Cells)
                {
                    Assert.That(RegionAt((float2)cell + 0.5f), Is.EqualTo(entry), $"{zone.Enemy} at {cell}");
                }
            }
        }

        /// <summary>Who comes down is attacked by nobody until it walks on.</summary>
        [Test]
        public void Entry_NothingAttacksFirst()
        {
            ref var content = ref _blob.Value;
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _blob.Value.Classes[i].BodyRadius);
            foreach (var zone in Zones())
            {
                ref var enemy = ref content.Enemies[content.FindEnemy(new ContentId(zone.Enemy))];
                Assert.That(Nearest(zone.Cells, Cellar().EntryPosition), Is.GreaterThan(enemy.AggroRange + enemy.BodyRadius + widest), zone.Enemy);
            }
        }

        /// <summary>A character put on autobattle at the entry goes for the big rats, never straight for the king.</summary>
        [Test]
        public void King_OutOfDefaultSearchFromTheEntry()
        {
            ref var content = ref _blob.Value;
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _blob.Value.Classes[i].BodyRadius);
            float king = content.Enemies[content.FindEnemy(new ContentId(King))].BodyRadius;
            var entry = Cellar().EntryPosition;

            Assert.That(Nearest(KingZone().Cells, entry) - widest - king, Is.GreaterThan(_rules.DefaultSearchRadius));
            Assert.That(Zones().Where(zone => zone.Enemy == BigRat).Min(zone => Nearest(zone.Cells, entry)), Is.LessThan(_rules.DefaultSearchRadius), "the big rats are found");
        }

        /// <summary>The king is fought alone: no rat comes to help him nor he a rat, and none of them notices who stands at him.</summary>
        [Test]
        public void King_FightsAlone()
        {
            ref var content = ref _blob.Value;
            ref var king = ref content.Enemies[content.FindEnemy(new ContentId(King))];
            ref var rat = ref content.Enemies[content.FindEnemy(new ContentId(BigRat))];
            float helps = king.ClanId.IsNone || king.ClanId != rat.ClanId ? 0f : math.max(king.AssistRange, rat.AssistRange);
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _blob.Value.Classes[i].BodyRadius);
            // The farthest from him a melee fighter's middle can be.
            float melee = 2f;

            foreach (var zone in Zones().Where(zone => zone.Enemy == BigRat))
            {
                float apart = KingZone().Cells.Min(cell => Nearest(zone.Cells, (float2)cell + 0.5f));
                Assert.That(apart - king.BodyRadius - rat.BodyRadius, Is.GreaterThan(helps), "help");
                Assert.That(apart - melee, Is.GreaterThan(rat.AggroRange + rat.BodyRadius + widest), "a rat sees who fights him");
            }
        }

        /// <summary>He is wide: every cell around his is floor, so he turns and a group stands around him.</summary>
        [Test]
        public void King_HasRoomAround()
        {
            ref var cellar = ref Cellar();
            var cell = KingZone().Cells.Single();
            for (int y = -1; y <= 1; y++)
            {
                for (int x = -1; x <= 1; x++)
                {
                    var beside = cell + new int2(x, y);
                    Assert.That(math.all(beside >= 0) && math.all(beside < cellar.Size) && cellar.Walkable[IndexOf(beside)], Is.True, $"{beside}");
                }
            }
        }

        private ref LocationBlob Cellar() => ref _blob.Value.Locations[_blob.Value.FindLocation(new ContentId(CellarKey))];

        private int IndexOf(int2 cell) => cell.y * Cellar().Size.x + cell.x;

        private int RegionAt(float2 place) => Cellar().Regions[IndexOf((int2)math.floor(place))];

        private (string Enemy, int Count, List<int2> Cells) KingZone() => Zones().Single(zone => zone.Enemy == King);

        private float Nearest(List<int2> cells, float2 place) => cells.Min(cell => math.distance((float2)cell + 0.5f, place));

        private List<(string Enemy, int Count, List<int2> Cells)> Zones()
        {
            ref var cellar = ref Cellar();
            var zones = new List<(string Enemy, int Count, List<int2> Cells)>();
            for (int i = 0; i < cellar.SpawnZones.Length; i++)
            {
                ref var zone = ref cellar.SpawnZones[i];
                zones.Add((_blob.Value.Enemies[_blob.Value.FindEnemy(zone.EnemyId)].Key.ToString(), zone.Count, zone.Cells.ToArray().ToList()));
            }

            return zones;
        }
    }
}
