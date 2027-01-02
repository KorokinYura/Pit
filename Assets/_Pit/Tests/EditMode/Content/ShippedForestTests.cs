using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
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
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped old forest (Plan 08 M4): wolves in packs, the first not far from the entry, spiders between their webs, looters at
    /// their fires and bears alone; none of them reaches the entry, the woodcutters' clearing or the den's mouth. Like
    /// <see cref="ShippedFieldsTests"/> these check the rules of the layout, not its cells.
    /// </summary>
    public sealed class ShippedForestTests
    {
        private const string ForestKey = "old_forest";
        private const string Wolf = "wolf";
        private const string Spider = "spider";
        private const string Looter = "looter";
        private const string Bear = "bear";
        private const string ClearingTile = "forest_clearing_tile";
        /// <summary>In cells, between the zones of different enemies.</summary>
        private const float ZonesApart = 17f;
        /// <summary>The most cells of a pack's or a camp's zone: they stand together.</summary>
        private const int CellsOfAPack = 50;
        /// <summary>Of a zone, for each of its spiders: each is on its own.</summary>
        private const int CellsPerSpider = 18;
        /// <summary>From a camp's or a web's place to the thing it is known by.</summary>
        private const float Beside = 3f;
        /// <summary>Where the head woodcutter's place is, among the stumps.</summary>
        private readonly int2 _woodcutters = new int2(21, 15);

        private ShippedLocation _forest = null!;

        [OneTimeSetUp]
        public void BuildShippedContent()
        {
            _forest = new ShippedLocation(ForestKey);
        }

        [OneTimeTearDown]
        public void DisposeShippedContent()
        {
            _forest?.Dispose();
        }

        /// <summary>After every other: Quick start sends to the first, which stays the field.</summary>
        [Test]
        public void LastOfTheLocations()
        {
            var locations = new ShippedContent().LoadCatalog().Assets.OfType<LocationAsset>().Select(location => location.name).ToList();

            Assert.That(locations[^1], Is.EqualTo(ForestKey));
            Assert.That(locations.First(name => name != "hub"), Is.EqualTo("field"));
        }

        [Test]
        public void Zones_TheEnemiesAndTheirNumbers()
        {
            var zones = _forest.ZonesByDistance();

            Assert.That(zones[0].Enemy, Is.EqualTo(Wolf), "the first a group meets");
            Assert.That(_forest.CountsOf(Wolf), Is.EqualTo(new[] { 5, 5, 5, 5 }), "packs");
            Assert.That(_forest.CountsOf(Spider), Is.EqualTo(new[] { 6, 6 }));
            Assert.That(_forest.CountsOf(Looter), Is.EqualTo(new[] { 5, 5 }), "camps");
            Assert.That(_forest.CountsOf(Bear), Is.EqualTo(new[] { 1, 1, 1 }), "rare and alone");
            Assert.That(zones, Has.Count.EqualTo(11), "and no others");
            foreach (var zone in zones)
            {
                Assert.That(zone.RespawnTicks, Is.EqualTo(zone.Enemy == Bear ? 1800 : 400), zone.Enemy);
            }
        }

        /// <summary>Of the first pack, wherever its wolves stand, a group on autobattle finds one from the entry.</summary>
        [Test]
        public void Wolves_ClosePacks_TheFirstFoundFromTheEntry()
        {
            var packs = _forest.ZonesByDistance().Where(zone => zone.Enemy == Wolf).ToList();

            Assert.That(packs[0].Cells.Count(cell => math.distance((float2)cell + 0.5f, _forest.Baked.EntryPosition) > _forest.Rules.DefaultSearchRadius), Is.LessThan(packs[0].Count));
            Assert.That(packs.Select(pack => pack.Cells.Count), Is.All.InRange(5, CellsOfAPack));
        }

        /// <summary>Each alone, and every zone shows whose it is by its webs; no web hangs where no spider lives.</summary>
        [Test]
        public void Spiders_ScatteredAmongTheirWebs()
        {
            var webs = CellsOf(_forest.Asset.Map!.Decor, "cobweb_");
            var zones = _forest.ZonesByDistance().Where(zone => zone.Enemy == Spider).ToList();

            foreach (var zone in zones)
            {
                Assert.That(zone.Cells.Count, Is.GreaterThanOrEqualTo(zone.Count * CellsPerSpider), $"at {zone.Cells[0]}");
                Assert.That(webs.Count(web => Nearest(zone.Cells, web) < Beside), Is.GreaterThan(1), $"webs at {zone.Cells[0]}");
            }

            Assert.That(webs.Where(web => zones.All(zone => Nearest(zone.Cells, web) >= Beside)), Is.Empty);
        }

        /// <summary>Each camp is a clearing with a fire of its own.</summary>
        [Test]
        public void Looters_ByTheirFiresOnClearings()
        {
            var fires = CellsOf(_forest.Asset.Map!.Walls, "campfire_");
            var camps = _forest.ZonesByDistance().Where(zone => zone.Enemy == Looter).ToList();

            Assert.That(fires, Has.Count.EqualTo(camps.Count));
            foreach (var camp in camps)
            {
                Assert.That(camp.Cells.Count, Is.InRange(camp.Count, CellsOfAPack), $"at {camp.Cells[0]}");
                Assert.That(fires.Count(fire => Nearest(camp.Cells, fire) < Beside), Is.EqualTo(1), $"a fire at {camp.Cells[0]}");
                Assert.That(camp.Cells.Count(cell => GroundAt(cell) == ClearingTile), Is.GreaterThan(0.9f * camp.Cells.Count), $"a clearing at {camp.Cells[0]}");
            }
        }

        /// <summary>Farther apart than a character on autobattle and its group reach from one of them.</summary>
        [Test]
        public void Zones_OfDifferentEnemies_Apart()
        {
            var zones = _forest.ZonesByDistance();
            float apart = _forest.Rules.DefaultSearchRadius + _forest.Rules.RegroupDistance;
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

        /// <summary>From nowhere in its zone does an enemy see anybody at the entry, among the stumps or at the den's mouth, not even one that is calm.</summary>
        [Test]
        public void EntryClearingAndDen_NoEnemyReachesThem()
        {
            ref var content = ref _forest.Content;
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _forest.Content.Classes[i].BodyRadius);
            foreach (var zone in _forest.ZonesByDistance())
            {
                ref var enemy = ref content.Enemies[content.FindEnemy(new ContentId(zone.Enemy))];
                float reach = enemy.AggroRange + enemy.BodyRadius + widest;
                foreach (var (what, place) in new[] { ("the entry", _forest.Baked.EntryPosition), ("the woodcutters", _woodcutters + new float2(0.5f)), ("the den", DenMouth() + new float2(0.5f)) })
                {
                    Assert.That(zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, place)), Is.GreaterThan(reach), $"{zone.Enemy} at {zone.Cells[0]} and {what}");
                }
            }
        }

        [Test]
        public void ZonesClearingAndDen_CanBeWalkedTo()
        {
            int entry = _forest.EntryRegion;
            Assert.That(entry, Is.GreaterThanOrEqualTo(0), "precondition");

            foreach (var zone in _forest.ZonesByDistance())
            {
                foreach (var cell in zone.Cells)
                {
                    Assert.That(_forest.RegionOf(cell), Is.EqualTo(entry), $"{zone.Enemy} at {cell}");
                }
            }

            Assert.That(_forest.RegionOf(_woodcutters), Is.EqualTo(entry), "the woodcutters' clearing");
            Assert.That(_forest.RegionOf(DenMouth()), Is.EqualTo(entry), "the den's mouth");
        }

        /// <summary>A group starts on the path, which leads past the woodcutters, whose clearing with its stumps lies beside it.</summary>
        [Test]
        public void Path_FromTheEntry_TheClearingOffIt()
        {
            var stumps = CellsOf(_forest.Asset.Map!.Walls, "oak_stump_");

            Assert.That(GroundAt((int2)math.floor(_forest.Baked.EntryPosition)), Is.EqualTo(PlaceholderTiles.ForestPath));
            Assert.That(GroundAt(_woodcutters), Is.EqualTo(ClearingTile));
            Assert.That(stumps.Count(stump => math.distance(stump, _woodcutters) < 8f), Is.GreaterThan(3));
        }

        /// <summary>Deep in the forest: no enemy's place but the farthest bears' is as far from the entry as the den.</summary>
        [Test]
        public void Den_DeepInTheForest()
        {
            var entry = _forest.Baked.EntryPosition;
            float den = math.distance(DenMouth() + new float2(0.5f), entry);

            foreach (var zone in _forest.ZonesByDistance().Where(zone => zone.Enemy != Bear))
            {
                Assert.That(zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, entry)), Is.LessThan(den), $"{zone.Enemy} at {zone.Cells[0]}");
            }
        }

        [Test]
        public void NoVillage_ItsName()
        {
            Assert.That((_forest.Asset.IsHub, _forest.Asset.DisplayName), Is.EqualTo((false, "Old forest")));
        }

        [Test]
        public void Group_SavedThere_LoadsBackThere()
        {
            var content = new ShippedContent().Create();
            string json;
            using (var original = new SimTestWorld(content))
            {
                original.SendGroup(original.CreateGroup(original.HireAfterStarter("a", "warrior")), ForestKey);
                Assert.That(original.EntityManager.GetComponentData<Group>(_forest.GroupOf(original, "a")).Location, Is.EqualTo(original.GetLocation(ForestKey)), "precondition");
                json = new SaveSerializer().Serialize(new SaveWriter().Write(original.World));
            }

            using var sim = new SimTestWorld(content, ticks: 1);
            var report = new SaveLoader().Load(sim.World, new SaveSerializer().Deserialize(json));
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Group>(_forest.GroupOf(sim, "a")).Location, Is.EqualTo(sim.GetLocation(ForestKey)));
            Assert.That(math.distance(sim.LocalPosition(sim.FindCharacter("a")), _forest.Asset.EntryPosition), Is.LessThan(0.5f));
        }

        /// <summary>Sent there and left alone, a group finds a fight, and is fought back.</summary>
        [Test]
        public void GroupOnAutobattle_Fights()
        {
            using var subscene = new SimulationSubscene();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: subscene.Find<SimConfigAuthoring>());
            sim.Tick();
            sim.Gold = 1_000_000;
            var members = new[] { ("a", "warrior"), ("b", "guardian"), ("c", "archer") }.Select(member => sim.Hire(member.Item1, member.Item2)).ToArray();
            Assert.That(members, Has.None.EqualTo(Entity.Null), "precondition");
            foreach (var member in members)
            {
                sim.SetLevel(member, 9);
            }

            sim.SendGroup(sim.CreateGroup(members), ForestKey);
            var struck = new HashSet<Entity>();
            bool isStruckBack = false;
            for (int tick = 0; tick < 900 && !(isStruckBack && struck.Count == members.Length); tick++)
            {
                sim.Tick();
                foreach (var hit in sim.Events<HitEvent>())
                {
                    if (members.Contains(hit.Source))
                    {
                        struck.Add(hit.Source);
                    }

                    isStruckBack |= members.Contains(hit.Target);
                }
            }

            Assert.That(struck, Is.EquivalentTo(members), "each of them hit an enemy");
            Assert.That(isStruckBack, Is.True);
        }

        /// <summary>A bear nobody touched is calm; struck, it swipes at both who stand before it, in one blow.</summary>
        [Test]
        public void Bear_Struck_SwipesAtEveryoneInFront()
        {
            using var subscene = new SimulationSubscene();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: subscene.Find<SimConfigAuthoring>());
            sim.Tick();
            sim.Gold = 1_000_000;
            var heroes = new[] { sim.Hire("a", "warrior"), sim.Hire("b", "warrior") };
            sim.DisableSystem<CharacterDecisionSystem>();
            sim.SendGroup(sim.CreateGroup(heroes), ForestKey);
            var place = _forest.Asset.EntryPosition;
            sim.Teleport(heroes[0], place + new float2(0f, 0.4f));
            sim.Teleport(heroes[1], place - new float2(0f, 0.4f));
            var bear = sim.SpawnEnemy(Bear, ForestKey, place + new float2(1.2f, 0f));
            sim.Tick(20);
            Assert.That(sim.EntityManager.GetComponentData<EnemyTarget>(bear).Value, Is.EqualTo(Entity.Null), "calm");

            sim.RequestDamage(bear, 1, source: heroes[0]);
            int struckAtOnce = 0;
            for (int tick = 0; tick < 20; tick++)
            {
                sim.Tick();
                struckAtOnce = math.max(struckAtOnce, sim.Events<HitEvent>().Where(hit => hit.Source == bear).Select(hit => hit.Target).Distinct().Count());
            }

            Assert.That(struckAtOnce, Is.EqualTo(heroes.Length));
        }

        /// <summary>The cell before the near corner of the den's rocks.</summary>
        private int2 DenMouth() => CellsOf(_forest.Asset.Map!.Walls, "den_s03_tile").Single() - 1;

        private List<int2> CellsOf(Tilemap tilemap, string prefix)
        {
            var cells = new List<int2>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.GetTile(cell) is { } tile && tile.name.StartsWith(prefix))
                {
                    cells.Add(new int2(cell.x, cell.y));
                }
            }

            return cells;
        }

        private string GroundAt(int2 cell) => _forest.Asset.Map!.Ground.GetTile(new Vector3Int(cell.x, cell.y)).name;

        private float Nearest(IEnumerable<int2> cells, int2 place) => cells.Min(cell => math.distance((float2)cell, place));
    }
}
