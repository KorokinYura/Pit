using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Save;
using Pit.Sim.AI;
using Pit.Sim.Combat;
using Pit.Sim.Content;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped fields (Plan 08 M3): the calm young boars at the entry, boars spread over the wheat, dogs in packs on the empty
    /// farms and Marta's farmyard, which none of them reaches. Like <see cref="ShippedFieldTests"/> these check the rules of the
    /// layout, not its cells.
    /// </summary>
    public sealed class ShippedFieldsTests
    {
        private const string FieldsKey = "fields";
        private const string YoungBoar = "young_boar";
        private const string Boar = "boar";
        private const string WildDog = "wild_dog";
        /// <summary>Of a zone, for each of its boars: they stand alone.</summary>
        private const int CellsPerBoar = 25;
        /// <summary>From the entry to the nearest young boar's place: right beside it.</summary>
        private const float BesideTheEntry = 12f;
        /// <summary>In cells, between the zones of different enemies.</summary>
        private const float ZonesApart = 17f;
        /// <summary>The boots of a figure about 50 pixels high.</summary>
        private const int FeetPixels = 10;
        /// <summary>In cells; the tallest tree reaches no farther up the screen.</summary>
        private const int FarthestCover = 12;
        private const string EmptyBuilding = "empty_";
        /// <summary>From a pack's place to a wall of the empty farm it lives on.</summary>
        private const float AtTheFarm = 8f;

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
            _asset = assets.OfType<LocationAsset>().Single(location => location.name == FieldsKey);
        }

        [OneTimeTearDown]
        public void DisposeShippedContent()
        {
            if (_blob.IsCreated)
            {
                _blob.Dispose();
            }
        }

        /// <summary>After every other: Quick start sends to the first, which stays the field.</summary>
        [Test]
        public void LastOfTheLocations()
        {
            var locations = new ShippedContent().LoadCatalog().Assets.OfType<LocationAsset>().Select(location => location.name).ToList();

            Assert.That(locations[^1], Is.EqualTo(FieldsKey));
            Assert.That(locations.First(name => name != "hub"), Is.EqualTo("field"));
        }

        [Test]
        public void Zones_TheBeastsAndTheirNumbers()
        {
            var zones = ZonesByDistance();

            Assert.That(zones[0].Enemy, Is.EqualTo(YoungBoar), "the first a new companion meets");
            Assert.That(CountsOf(zones, YoungBoar), Is.EqualTo(new[] { 10 }));
            Assert.That(CountsOf(zones, Boar), Has.Length.EqualTo(4));
            Assert.That(CountsOf(zones, Boar).Sum(), Is.EqualTo(22));
            Assert.That(CountsOf(zones, WildDog), Is.EqualTo(new[] { 4, 4, 4 }), "packs");
            Assert.That(zones, Has.Count.EqualTo(8), "and no others");
            Assert.That(zones.Select(zone => zone.RespawnTicks), Is.All.InRange(250, 400));
        }

        [Test]
        public void YoungBoars_RightBesideTheEntry()
        {
            var zone = ZonesByDistance()[0];

            Assert.That(zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, Fields().EntryPosition)), Is.LessThan(BesideTheEntry));
        }

        [Test]
        public void Boars_StandAlone()
        {
            foreach (var zone in ZonesByDistance().Where(zone => zone.Enemy == Boar))
            {
                Assert.That(zone.Cells.Count, Is.GreaterThanOrEqualTo(zone.Count * CellsPerBoar), $"at {zone.Cells[0]}");
            }
        }

        /// <summary>Each pack has a small place, at an empty building.</summary>
        [Test]
        public void Dogs_ClosePacksAtTheEmptyFarms()
        {
            var walls = _asset.Map!.Walls;
            var farms = new List<float2>();
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                var tile = walls.GetTile(cell);
                if (tile != null && tile.name.StartsWith(EmptyBuilding))
                {
                    farms.Add(new float2(cell.x, cell.y));
                }
            }

            Assert.That(farms, Is.Not.Empty, "precondition");
            foreach (var zone in ZonesByDistance().Where(zone => zone.Enemy == WildDog))
            {
                Assert.That(zone.Cells.Count, Is.InRange(zone.Count, 2 * CellsPerBoar), $"at {zone.Cells[0]}");
                Assert.That(zone.Cells.Min(cell => farms.Min(wall => math.distance(cell, wall))), Is.LessThan(AtTheFarm), $"at {zone.Cells[0]}");
            }
        }

        /// <summary>Farther apart than a character on autobattle and its group reach from one of them.</summary>
        [Test]
        public void Zones_OfDifferentEnemies_Apart()
        {
            var zones = ZonesByDistance();
            float apart = _rules.DefaultSearchRadius + _rules.RegroupDistance;
            Assert.That(apart, Is.LessThan(ZonesApart), "precondition");
            for (int a = 0; a < zones.Count; a++)
            {
                foreach (var other in zones.Skip(a + 1).Where(zone => zone.Enemy != zones[a].Enemy))
                {
                    float nearest = zones[a].Cells.Min(cell => other.Cells.Min(otherCell => math.distance((float2)cell, otherCell)));
                    Assert.That(nearest, Is.GreaterThanOrEqualTo(ZonesApart), $"{zones[a].Enemy} at {zones[a].Cells[0]} and {other.Enemy} at {other.Cells[0]}");
                }
            }
        }

        /// <summary>From nowhere in its zone does an enemy see anybody at the entry or at Marta's side, not even one that is calm.</summary>
        [Test]
        public void EntryAndMarta_NoEnemyReachesThem()
        {
            ref var content = ref _blob.Value;
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _blob.Value.Classes[i].BodyRadius);
            foreach (var zone in ZonesByDistance())
            {
                ref var enemy = ref content.Enemies[content.FindEnemy(new ContentId(zone.Enemy))];
                float reach = enemy.AggroRange + enemy.BodyRadius + widest;
                foreach (var (what, place) in new[] { ("the entry", Fields().EntryPosition), ("Marta", (float2)Marta().Cell + 0.5f) })
                {
                    Assert.That(zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, place)), Is.GreaterThan(reach), $"{zone.Enemy} at {zone.Cells[0]} and {what}");
                }
            }
        }

        [Test]
        public void ZonesAndMarta_CanBeWalkedTo()
        {
            ref var fields = ref Fields();
            int entry = RegionOf(ref fields, (int2)math.floor(fields.EntryPosition));

            foreach (var zone in ZonesByDistance())
            {
                foreach (var cell in zone.Cells)
                {
                    Assert.That(RegionOf(ref fields, cell), Is.EqualTo(entry), $"{zone.Enemy} at {cell}");
                }
            }

            Assert.That(RegionOf(ref fields, Marta().Cell + (int2)Marta().Faces), Is.EqualTo(entry), "whoever stands before Marta");
        }

        /// <summary>At the far edge of the wheat: farther from the entry than every boar's place.</summary>
        [Test]
        public void Marta_BehindTheWheat_WithNothingToSayYet()
        {
            var marta = Marta();
            var entry = Fields().EntryPosition;

            Assert.That((marta.Npc!.name, marta.Npc.DisplayName), Is.EqualTo(("marta", "Marta")));
            Assert.That(marta.Npc.Remarks, Is.Empty);
            foreach (var zone in ZonesByDistance().Where(zone => zone.Enemy == Boar))
            {
                float middle = zone.Cells.Average(cell => math.distance((float2)cell, entry));
                Assert.That(math.distance(marta.Cell, entry), Is.GreaterThan(middle), $"boars at {zone.Cells[0]}");
            }
        }

        [Test]
        public void NoPassage_NoVillage()
        {
            Assert.That(_asset.Passages, Is.Empty);
            Assert.That((_asset.IsHub, _asset.DisplayName), Is.EqualTo((false, "Fields")));
        }

        /// <summary>As in the outpost: above her feet no painted prop nearer to the viewer covers her, whichever way she looks.</summary>
        [Test]
        public void Marta_NothingHidesHer()
        {
            var walls = _asset.Map!.Walls;
            var opaque = new OpaquePixels();
            var cellOfMarta = new Vector2Int(Marta().Cell.x, Marta().Cell.y);
            var body = opaque.Of(Marta().Npc!.Look.Idle.Frames[0]).Where(pixel => pixel.y > FeetPixels).ToList();
            Assert.That(body, Is.Not.Empty, "precondition");
            int looked = 0;
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                var offset = (Vector2Int)cell - cellOfMarta;
                var sprite = walls.GetSprite(cell);
                if (sprite == null || offset.x + offset.y >= 0 || Mathf.Max(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) > FarthestCover)
                {
                    continue;
                }

                looked++;
                Assert.That(opaque.CoveredBy(sprite, offset, body), Is.Empty, $"{walls.GetTile(cell).name} at {cell} hides her");
            }

            Assert.That(looked, Is.Positive, "precondition: props stand before her");
        }

        [Test]
        public void Group_SavedThere_LoadsBackThere()
        {
            var content = new ShippedContent().Create();
            string json;
            using (var original = new SimTestWorld(content))
            {
                original.SendGroup(original.CreateGroup(original.HireAfterStarter("a", "warrior")), FieldsKey);
                Assert.That(original.EntityManager.GetComponentData<Group>(GroupOf(original)).Location, Is.EqualTo(original.GetLocation(FieldsKey)), "precondition");
                json = new SaveSerializer().Serialize(new SaveWriter().Write(original.World));
            }

            using var sim = new SimTestWorld(content, ticks: 1);
            var report = new SaveLoader().Load(sim.World, new SaveSerializer().Deserialize(json));
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim)).Location, Is.EqualTo(sim.GetLocation(FieldsKey)));
            Assert.That(math.distance(sim.LocalPosition(sim.FindCharacter("a")), _asset.EntryPosition), Is.LessThan(0.5f));
        }

        /// <summary>A shipped boar hit from afar in the wheat charges, and one that nobody hit stays calm.</summary>
        [Test]
        public void Boar_HitFromAfar_Charges()
        {
            using var subscene = new SimulationSubscene();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: subscene.Find<SimConfigAuthoring>());
            var hero = sim.Hire("a", "warrior");
            // Before it arrives: it would walk on toward the zone it chose there.
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.SendGroup(sim.CreateGroup(hero), FieldsKey);
            var place = _asset.EntryPosition;
            var boar = sim.SpawnEnemy(Boar, FieldsKey, place + new float2(4f, 0f));
            sim.Tick(20);
            Assert.That(sim.EntityManager.IsComponentEnabled<Charge>(boar), Is.False, "calm");
            Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(boar).Value, Is.EqualTo(Entity.Null));

            sim.RequestDamage(boar, 1, source: hero);
            bool hasCharged = false;
            for (int tick = 0; tick < 5; tick++)
            {
                sim.Tick();
                hasCharged |= sim.EntityManager.IsComponentEnabled<Charge>(boar);
            }

            Assert.That(hasCharged, Is.True);
        }

        private Entity GroupOf(SimTestWorld sim) => sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("a")).Group;

        private ref LocationBlob Fields() => ref _blob.Value.Locations[_blob.Value.FindLocation(new ContentId(FieldsKey))];

        private int RegionOf(ref LocationBlob location, int2 cell) => location.Regions[cell.y * location.Size.x + cell.x];

        private LocationAsset.NpcPlace Marta() => _asset.Npcs.Single();

        private int[] CountsOf(IEnumerable<Zone> zones, string enemy) => zones.Where(zone => zone.Enemy == enemy).Select(zone => zone.Count).ToArray();

        /// <summary>The zones by the way as the crow flies from the entry to their nearest cell.</summary>
        private List<Zone> ZonesByDistance()
        {
            ref var fields = ref Fields();
            var zones = new List<Zone>();
            for (int i = 0; i < fields.SpawnZones.Length; i++)
            {
                ref var zone = ref fields.SpawnZones[i];
                ref var enemy = ref _blob.Value.Enemies[_blob.Value.FindEnemy(zone.EnemyId)];
                zones.Add(new Zone(enemy.Key.ToString(), zone.Count, zone.RespawnTicks, zone.Cells.ToArray()));
            }

            var entry = fields.EntryPosition;
            return zones.OrderBy(zone => zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, entry))).ToList();
        }

        private sealed class Zone
        {
            public Zone(string enemy, int count, int respawnTicks, int2[] cells)
            {
                Enemy = enemy;
                Count = count;
                RespawnTicks = respawnTicks;
                Cells = cells;
            }

            public string Enemy { get; }

            public int Count { get; }

            public int RespawnTicks { get; }

            public IReadOnlyList<int2> Cells { get; }
        }
    }
}
