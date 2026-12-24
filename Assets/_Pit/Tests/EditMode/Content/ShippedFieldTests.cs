using System.Collections.Generic;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped field as built (Large maps Task 10; Yura repaints it freely, so these check the rules of its layout,
    /// not its cells): a 200×200 map in one walkable region, about a seventh of it blocked, rats by the entry, wolves
    /// farther, bandits with their archers farthest, and zones of different enemies far enough apart that autobattle doesn't
    /// wander over.
    /// </summary>
    public sealed class ShippedFieldTests
    {
        private const string FieldKey = "field";
        private const int FieldSize = 200;
        // Rat zones lie within this many cells of the entry, wolf zones between the wolf distances (cell centers).
        private const float RatReach = 40f;
        private const float WolfNearest = 60f;
        private const float WolfFarthest = 120f;
        // The total of every zone's count is checked to lie in [FewestEnemies, MostEnemies]: the plan aimed at about 150
        // enemies when every slot is filled. The exact number is not checked: it changes with the zones.
        private const int FewestEnemies = 120;
        private const int MostEnemies = 180;
        private const int ArchersPerBanditZone = 2;
        // An archer's cell is at most this far from the nearest cell of its camp's bandits.
        private const float CampReach = 3f;
        private const float LeastBlockedShare = 0.05f;
        private const float MostBlockedShare = 0.15f;
        // A group arriving at the entry doesn't land among the enemies.
        private const float EntryClearance = 5f;
        // Decor (Field art Task 4, aimed at 10–12%) covers this share of the walkable cells.
        private const float LeastDecorShare = 0.08f;
        private const float MostDecorShare = 0.15f;
        // The cells of all meadows together (Living world M2, planned at about 1,400): each one costs time to draw.
        private const int FewestMeadowCells = 1200;
        private const int MostMeadowCells = 1600;
        // Fewer than any of the eight has.
        private const int FewestCellsOfAMeadow = 60;
        private const int FewestHighMeadows = 5;
        private const string RoadTile = "road_tile";

        // The middle of each of the eight meadows and half its size, in cells: one moved on purpose moves here too. A road runs through
        // the third, so the game sees more than eight.
        private readonly (int2 Middle, int2 Half)[] _meadows =
        {
            (new int2(35, 48), new int2(8, 7)),
            (new int2(51, 37), new int2(8, 6)),
            (new int2(105, 102), new int2(12, 11)),
            (new int2(119, 128), new int2(9, 8)),
            (new int2(82, 60), new int2(6, 6)),
            (new int2(27, 96), new int2(6, 6)),
            (new int2(155, 76), new int2(10, 8)),
            (new int2(63, 145), new int2(9, 8)),
        };

        private readonly ContentId _rat = new ContentId("rat");
        private readonly ContentId _wolf = new ContentId("wolf");
        private readonly ContentId _bandit = new ContentId("bandit");
        private readonly ContentId _banditArcher = new ContentId("bandit_archer");
        private readonly PlaceholderTiles _placeholders = new PlaceholderTiles();

        private BlobAssetReference<ContentBlob> _blob;
        private DecisionRules _rules;
        private LocationAsset _fieldAsset = null!;

        [OneTimeSetUp]
        public void BuildShippedContent()
        {
            using var subscene = new SimulationSubscene();
            _rules = subscene.Find<SimConfigAuthoring>().CreateDecisionRules();
            _blob = new ContentBlobBuilder().Build(new ContentAssetConverter(new MapReader()).Convert(subscene.Catalog.Assets));
            _fieldAsset = FieldAsset(subscene.Catalog);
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
        public void ShippedField_Is200x200()
        {
            ref var field = ref Field();

            Assert.That(field.Size, Is.EqualTo(new int2(FieldSize, FieldSize)));
        }

        [Test]
        public void ShippedField_OneWalkableRegion()
        {
            ref var field = ref Field();
            var entryCell = (int2)math.floor(field.EntryPosition);
            int entryRegion = field.Regions[entryCell.y * field.Size.x + entryCell.x];

            for (int cell = 0; cell < field.Walkable.Length; cell++)
            {
                if (field.Walkable[cell])
                {
                    Assert.That(field.Regions[cell], Is.EqualTo(entryRegion), $"cell ({cell % field.Size.x}, {cell / field.Size.x}) is cut off");
                }
            }
        }

        /// <summary>A group sent to the field sees a rat from its entry, or it would stand there forever (rats stay home).</summary>
        [Test]
        public void ShippedField_EntryWithinSearchRadiusOfAZone()
        {
            ref var field = ref Field();

            float nearest = float.MaxValue;
            var nearestEnemy = default(ContentId);
            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                ref var zone = ref field.SpawnZones[z];
                float distance = NearestCell(ref zone, field.EntryPosition);
                if (distance < nearest)
                {
                    nearest = distance;
                    nearestEnemy = zone.EnemyId;
                }
            }

            // Center distance: stricter than the edge distance the search uses.
            Assert.That(nearest, Is.LessThanOrEqualTo(_rules.DefaultSearchRadius));
            Assert.That(nearestEnemy, Is.EqualTo(_rat), "rats by the entry");
        }

        /// <summary>
        /// Whatever the spawn rolls: each enemy of a zone spawns on its own cell, so when the nearest rat zone has fewer
        /// cells beyond DefaultSearchRadius of the entry than rats, a full zone always has a rat in reach.
        /// </summary>
        [Test]
        public void ShippedField_NearestRatZone_AlwaysARatInSearchRadius()
        {
            ref var field = ref Field();

            int nearestZone = -1;
            float nearest = float.MaxValue;
            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                float distance = NearestCell(ref field.SpawnZones[z], field.EntryPosition);
                if (field.SpawnZones[z].EnemyId == _rat && distance < nearest)
                {
                    nearest = distance;
                    nearestZone = z;
                }
            }

            Assert.That(nearestZone, Is.GreaterThanOrEqualTo(0), "the field has a rat zone");
            ref var zone = ref field.SpawnZones[nearestZone];
            int beyond = 0;
            for (int c = 0; c < zone.Cells.Length; c++)
            {
                // Center distance, as above: stricter than the edge distance the search uses.
                beyond += math.distance((float2)zone.Cells[c] + 0.5f, field.EntryPosition) > _rules.DefaultSearchRadius ? 1 : 0;
            }

            Assert.That(zone.Cells.Length, Is.GreaterThanOrEqualTo(zone.Count), "a cell per rat");
            Assert.That(beyond, Is.LessThan(zone.Count), $"zone {nearestZone}: cells beyond the search radius");
        }

        [Test]
        public void ShippedField_NoZoneCellAtTheEntry()
        {
            ref var field = ref Field();

            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                Assert.That(NearestCell(ref field.SpawnZones[z], field.EntryPosition), Is.GreaterThanOrEqualTo(EntryClearance), $"zone {z}");
            }
        }

        /// <summary>
        /// A character on autobattle searches DefaultSearchRadius around itself and its group regroups within
        /// RegroupDistance, so the nearest cells of zones with different enemies lie farther apart than both together. The
        /// bandits and their archers are one camp and stand together.
        /// </summary>
        [Test]
        public void ShippedField_ZonesOfDifferentEnemiesApartByMoreThanDefaultSearch()
        {
            ref var field = ref Field();
            float apart = _rules.DefaultSearchRadius + _rules.RegroupDistance;

            for (int a = 0; a < field.SpawnZones.Length; a++)
            {
                for (int b = a + 1; b < field.SpawnZones.Length; b++)
                {
                    ref var first = ref field.SpawnZones[a];
                    ref var second = ref field.SpawnZones[b];
                    if (first.EnemyId == second.EnemyId || (IsOfTheCamps(first.EnemyId) && IsOfTheCamps(second.EnemyId)))
                    {
                        continue;
                    }

                    float nearest = float.MaxValue;
                    for (int c = 0; c < second.Cells.Length; c++)
                    {
                        nearest = math.min(nearest, NearestCell(ref first, (float2)second.Cells[c] + 0.5f));
                    }

                    Assert.That(nearest, Is.GreaterThan(apart), $"zones {a} and {b}");
                }
            }
        }

        [Test]
        public void ShippedField_ZonesByDistance_RatsNearWolvesMidBanditsFar()
        {
            ref var field = ref Field();
            var zonesOf = new Dictionary<ContentId, int>();
            float farthestWolf = 0f;
            float nearestBandit = float.MaxValue;

            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                ref var zone = ref field.SpawnZones[z];
                zonesOf[zone.EnemyId] = zonesOf.TryGetValue(zone.EnemyId, out int count) ? count + 1 : 1;
                float nearest = NearestCell(ref zone, field.EntryPosition);
                float farthest = FarthestCell(ref zone, field.EntryPosition);
                if (zone.EnemyId == _rat)
                {
                    Assert.That(farthest, Is.LessThanOrEqualTo(RatReach), $"rat zone {z}");
                }
                else if (zone.EnemyId == _wolf)
                {
                    Assert.That(nearest, Is.GreaterThanOrEqualTo(WolfNearest), $"wolf zone {z}");
                    Assert.That(farthest, Is.LessThanOrEqualTo(WolfFarthest), $"wolf zone {z}");
                    farthestWolf = math.max(farthestWolf, farthest);
                }
                else
                {
                    Assert.That(IsOfTheCamps(zone.EnemyId), Is.True, $"zone {z}: the field holds rats, wolves, bandits and their archers");
                    nearestBandit = math.min(nearestBandit, nearest);
                }
            }

            Assert.That(zonesOf.Keys, Is.EquivalentTo(new[] { _rat, _wolf, _bandit, _banditArcher }));
            Assert.That(nearestBandit, Is.GreaterThan(farthestWolf), "bandits farthest");
        }

        [Test]
        public void ShippedField_AboutAHundredFiftyEnemies()
        {
            ref var field = ref Field();

            int enemies = 0;
            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                enemies += field.SpawnZones[z].Count;
            }

            Assert.That(enemies, Is.InRange(FewestEnemies, MostEnemies));
        }

        /// <summary>
        /// Every bandit zone has a zone of two archers (Yura, 2026-12-22) that touches it and lies within its camp, a cell for
        /// each, on the same respawn time.
        /// </summary>
        [Test]
        public void ShippedField_TwoArchersInEachBanditZone()
        {
            ref var field = ref Field();
            int camps = 0;
            int archerZones = 0;

            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                archerZones += field.SpawnZones[z].EnemyId == _banditArcher ? 1 : 0;
                if (field.SpawnZones[z].EnemyId != _bandit)
                {
                    continue;
                }

                camps++;
                ref var bandits = ref field.SpawnZones[z];
                int zonesInCamp = 0;
                for (int a = 0; a < field.SpawnZones.Length; a++)
                {
                    ref var archers = ref field.SpawnZones[a];
                    if (archers.EnemyId != _banditArcher || !LiesWithin(ref archers, ref bandits))
                    {
                        continue;
                    }

                    zonesInCamp++;
                    Assert.That(archers.Count, Is.EqualTo(ArchersPerBanditZone), $"zone {a}");
                    Assert.That(archers.Cells.Length, Is.GreaterThanOrEqualTo(archers.Count), $"zone {a}: a cell per archer");
                    Assert.That(archers.RespawnTicks, Is.EqualTo(bandits.RespawnTicks), $"zone {a}");
                }

                Assert.That(zonesInCamp, Is.EqualTo(1), $"archer zones in the camp of bandit zone {z}");
            }

            Assert.That(camps, Is.GreaterThan(0), "the field has bandits");
            Assert.That(archerZones, Is.EqualTo(camps), "no archers outside a camp");
        }

        [Test]
        public void ShippedField_BlockedShareInRange()
        {
            ref var field = ref Field();

            int blocked = 0;
            for (int cell = 0; cell < field.Walkable.Length; cell++)
            {
                blocked += field.Walkable[cell] ? 0 : 1;
            }

            Assert.That((float)blocked / field.Walkable.Length, Is.InRange(LeastBlockedShare, MostBlockedShare));
        }

        /// <summary>Yura, 2026-12-08: the big field looks varied, so every placeholder of the outdoors is painted on it.</summary>
        [Test]
        public void ShippedField_PaintsEveryOutdoorTile()
        {
            var map = _fieldAsset.Map!;
            var painted = new HashSet<string>();
            foreach (var tilemap in new[] { map.Ground, map.Walls, map.Decor })
            {
                foreach (var cell in tilemap.cellBounds.allPositionsWithin)
                {
                    var tile = tilemap.GetTile(cell);
                    if (tile != null)
                    {
                        painted.Add(tile.name);
                    }
                }
            }

            Assert.That(painted, Is.SupersetOf(_placeholders.Outdoor()));
        }

        /// <summary>
        /// Yura, 2026-12-08: the field looks less flat, so decor stands on a good share of its walkable cells, about an eighth.
        /// The short tufts of grass have their own share (<see cref="ShippedField_TuftsOnTheFlatGrass"/>); the meadows' cells count neither as decor nor as ground for it.
        /// </summary>
        [Test]
        public void ShippedField_DecorShareInRange()
        {
            ref var field = ref Field();
            var decor = _fieldAsset.Map!.Decor;

            int walkable = 0;
            int decorated = 0;
            for (int cell = 0; cell < field.Walkable.Length; cell++)
            {
                var tile = decor.GetTile(new Vector3Int(cell % field.Size.x, cell / field.Size.x, 0));
                if (field.Walkable[cell] && !_placeholders.IsMeadow(tile))
                {
                    walkable++;
                    decorated += tile != null && !_placeholders.IsTuft(tile) ? 1 : 0;
                }
            }

            Assert.That((float)decorated / walkable, Is.InRange(LeastDecorShare, MostDecorShare));
        }

        /// <summary>
        /// Yura, 2026-12-22: the wind shows on the flat grass by short tufts that sway. The builder's part: they are sparse, a share
        /// of its cells, and stand on plain grass only, neither beside bare ground nor where a group arrives.
        /// </summary>
        [Test]
        public void ShippedField_TuftsOnTheFlatGrass()
        {
            var (tufts, misplaced, plainCells) = _placeholders.TuftsOn(_fieldAsset.Map!);
            var entry = (int2)math.floor(_fieldAsset.EntryPosition);

            Assert.That((float)tufts.Count / plainCells, Is.InRange(PlaceholderTiles.LeastTuftShare, PlaceholderTiles.MostTuftShare), "tufts per cell of walkable plain grass");
            Assert.That(misplaced, Is.Empty, "tufts on other ground, beside bare ground or under a wall");
            Assert.That(tufts, Has.No.Member(new Vector3Int(entry.x, entry.y, 0)), "a tuft on the entry");
        }

        /// <summary>
        /// Yura, 2026-12-23: tall grass grows in eight meadows, waist-high here and there. The builder's part: they stand on grass that
        /// nothing blocks, a cell off roads and dirt, and where wolves live the grass is only knee-high, so a fight with them is
        /// easy to read.
        /// </summary>
        [Test]
        public void ShippedField_MeadowsOnGrass()
        {
            ref var field = ref Field();
            var decor = _fieldAsset.Map!.Decor;
            var (cells, misplaced) = _placeholders.MeadowsOn(_fieldAsset.Map!);
            var high = cells.FindAll(cell => decor.GetTile(cell).name == PlaceholderTiles.HighMeadow);

            Assert.That(cells.Count, Is.InRange(FewestMeadowCells, MostMeadowCells));
            Assert.That(misplaced, Is.Empty, "meadow on other ground, beside a road or dirt or under a wall");
            foreach (var (middle, half) in _meadows)
            {
                int inIt = cells.FindAll(cell => math.all(math.abs(new int2(cell.x, cell.y) - middle) <= half)).Count;
                Assert.That(inIt, Is.GreaterThanOrEqualTo(FewestCellsOfAMeadow), $"cells of the meadow around {middle}");
            }

            Assert.That(FindMeadows().FindAll(meadow => meadow.High != null).Count, Is.GreaterThanOrEqualTo(FewestHighMeadows), "places with waist-high grass");
            for (int z = 0; z < field.SpawnZones.Length; z++)
            {
                ref var zone = ref field.SpawnZones[z];
                for (int c = 0; zone.EnemyId == _wolf && c < zone.Cells.Length; c++)
                {
                    Assert.That(high, Has.No.Member(new Vector3Int(zone.Cells[c].x, zone.Cells[c].y, 0)), $"waist-high grass in wolf zone {z}");
                }
            }
        }

        /// <summary>The field's meadows as the game groups their cells.</summary>
        private List<Meadow> FindMeadows()
        {
            using var rig = new PresentationRig();
            var meadows = new List<Meadow>();
            new MeadowFinder(rig.Config, rig.Scene).Find(_fieldAsset.Map!, meadows, new List<Vector3Int>(), new List<Vector3Int>(), new List<TileBase>());
            return meadows;
        }

        /// <summary>
        /// The field's roads are at least two cells wide: every road cell lies in a 2×2 block of road cells, so the road's
        /// blend (drawn on the corners between cells) never thins to a line where it turns or runs diagonally.
        /// </summary>
        [Test]
        public void ShippedField_RoadsAtLeastTwoCellsWide()
        {
            var ground = _fieldAsset.Map!.Ground;
            var narrow = new List<Vector3Int>();
            int roads = 0;
            foreach (var cell in ground.cellBounds.allPositionsWithin)
            {
                if (!IsRoad(ground, cell))
                {
                    continue;
                }

                roads++;
                bool inBlock = false;
                for (int dx = -1; dx <= 0 && !inBlock; dx++)
                {
                    for (int dy = -1; dy <= 0 && !inBlock; dy++)
                    {
                        var corner = cell + new Vector3Int(dx, dy, 0);
                        inBlock = IsRoad(ground, corner) && IsRoad(ground, corner + Vector3Int.right)
                            && IsRoad(ground, corner + Vector3Int.up) && IsRoad(ground, corner + new Vector3Int(1, 1, 0));
                    }
                }

                if (!inBlock)
                {
                    narrow.Add(cell);
                }
            }

            Assert.That(roads, Is.GreaterThan(0), "the field has a road");
            Assert.That(narrow, Is.Empty, "road cells in no 2x2 block of road");
        }

        private bool IsOfTheCamps(ContentId enemy)
        {
            return enemy == _bandit || enemy == _banditArcher;
        }

        private bool LiesWithin(ref SpawnZoneBlob archers, ref SpawnZoneBlob bandits)
        {
            float nearest = float.MaxValue;
            float farthest = 0f;
            for (int c = 0; c < archers.Cells.Length; c++)
            {
                float distance = NearestCell(ref bandits, (float2)archers.Cells[c] + 0.5f);
                nearest = math.min(nearest, distance);
                farthest = math.max(farthest, distance);
            }

            return nearest <= 1f && farthest <= CampReach;
        }

        private bool IsRoad(Tilemap ground, Vector3Int cell)
        {
            var tile = ground.GetTile(cell);
            return tile != null && tile.name == RoadTile;
        }

        private ref LocationBlob Field()
        {
            return ref _blob.Value.Locations[_blob.Value.FindLocation(new ContentId(FieldKey))];
        }

        private LocationAsset FieldAsset(ContentCatalog catalog)
        {
            foreach (var asset in catalog.Assets)
            {
                if (asset is LocationAsset location && location.name == FieldKey)
                {
                    return location;
                }
            }

            Assert.Fail("the field ships");
            return null!;
        }

        private float NearestCell(ref SpawnZoneBlob zone, float2 position)
        {
            float nearest = float.MaxValue;
            for (int c = 0; c < zone.Cells.Length; c++)
            {
                nearest = math.min(nearest, math.distance((float2)zone.Cells[c] + 0.5f, position));
            }

            return nearest;
        }

        private float FarthestCell(ref SpawnZoneBlob zone, float2 position)
        {
            float farthest = 0f;
            for (int c = 0; c < zone.Cells.Length; c++)
            {
                farthest = math.max(farthest, math.distance((float2)zone.Cells[c] + 0.5f, position));
            }

            return farthest;
        }
    }
}
