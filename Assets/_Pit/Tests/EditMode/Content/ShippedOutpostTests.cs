using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.PixelFont;
using Pit.Save;
using Pit.Sim.AI;
using Pit.Sim.Content;
using Pit.Sim.Locations;
using Pit.Sim.Navigation;
using Pit.Sim.Roster;
using Pit.Sim.Units;
using Pit.Tests.Support;
using Unity.Entities;
using Unity.Mathematics;
using UnityEditor;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Tests.Content
{
    /// <summary>
    /// The shipped outpost (Plan 08 M2): a camp where nothing attacks first, the beasts in the order of the training's quests, and the
    /// ruins the way leads to at last. Like <see cref="ShippedFieldTests"/> these check the rules of the layout, not its cells.
    /// </summary>
    public sealed class ShippedOutpostTests
    {
        private const string OutpostKey = "outpost";
        private const string Dummy = "training_dummy";
        /// <summary>The boots of a figure about 50 pixels high.</summary>
        private const int FeetPixels = 10;
        /// <summary>From the end of the road to the soldiers who bar it, in cells.</summary>
        private const int RoadEndLength = 5;
        /// <summary>Of a soldier across the road, one pixel in so many may be covered: the tip of a lowered sword, less than one of its boots.</summary>
        private const int CoveredShare = 30;
        /// <summary>In cells; the tallest tree reaches no farther up the screen.</summary>
        private const int FarthestCover = 12;
        private readonly string[] _beasts = { "rat", "viper", "fox", "big_rat" };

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
            _asset = assets.OfType<LocationAsset>().Single(location => location.name == OutpostKey);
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

            Assert.That(locations[^1], Is.EqualTo(OutpostKey));
            Assert.That(locations.First(name => name != "hub"), Is.EqualTo("field"));
        }

        /// <summary>One zone a beast, each farther from the entry than the one before it, and one dummy, in the camp.</summary>
        [Test]
        public void Zones_InTheOrderOfTheQuests()
        {
            ref var outpost = ref Outpost();
            var zones = ZonesByDistance(ref outpost);

            Assert.That(zones.Where(zone => zone.Enemy != Dummy).Select(zone => zone.Enemy), Is.EqualTo(_beasts));
            var dummy = zones.Single(zone => zone.Enemy == Dummy);
            Assert.That(dummy.Count, Is.EqualTo(1));
            Assert.That(dummy.Cells.Select(cell => IsInCamp(cell)), Is.Not.Empty.And.All.True);
        }

        [Test]
        public void Zones_AtLeastAsLargeAsTheirCount()
        {
            foreach (var zone in ZonesByDistance(ref Outpost()))
            {
                Assert.That(zone.Cells.Count, Is.GreaterThanOrEqualTo(zone.Count), zone.Enemy);
            }
        }

        /// <summary>As in the field (<see cref="ShippedFieldTests"/>): farther apart than a character on autobattle and its group reach from one of them.</summary>
        [Test]
        public void Zones_OfDifferentEnemies_ApartByMoreThanDefaultSearch()
        {
            var zones = ZonesByDistance(ref Outpost()).Where(zone => zone.Enemy != Dummy).ToList();
            float apart = _rules.DefaultSearchRadius + _rules.RegroupDistance;
            for (int a = 0; a < zones.Count; a++)
            {
                for (int b = a + 1; b < zones.Count; b++)
                {
                    float nearest = zones[a].Cells.Min(cell => zones[b].Cells.Min(other => math.distance((float2)cell, other)));
                    Assert.That(nearest, Is.GreaterThan(apart), $"{zones[a].Enemy} and {zones[b].Enemy}");
                }
            }
        }

        /// <summary>A way leads from the entry to every zone's cells and to the ruins' door.</summary>
        [Test]
        public void ZonesAndDoor_CanBeWalkedTo()
        {
            ref var outpost = ref Outpost();
            int entry = outpost.Regions[IndexOf(ref outpost, (int2)math.floor(outpost.EntryPosition))];

            foreach (var zone in ZonesByDistance(ref outpost))
            {
                foreach (var cell in zone.Cells)
                {
                    Assert.That(outpost.Regions[IndexOf(ref outpost, cell)], Is.EqualTo(entry), $"{zone.Enemy} at {cell}");
                }
            }

            foreach (var door in DoorCells())
            {
                Assert.That(outpost.Regions[IndexOf(ref outpost, door)], Is.EqualTo(entry), $"the door at {door}");
            }
        }

        /// <summary>
        /// The door in the ruins leads to the cellar and has to be found, which nobody does from the entry; the road leads to the village
        /// and lies on the camp's side of the soldiers who bar it.
        /// </summary>
        [Test]
        public void Passages_TheDoorIsFound_TheRoadIsKnown()
        {
            ref var outpost = ref Outpost();
            var passages = _asset.Passages;
            Assert.That(passages.Select(passage => (passage.Target!.name, passage.IsFoundByWalking)), Is.EqualTo(new[] { ("cellar", true), ("hub", false) }));

            Assert.That(DoorCells(), Has.Member((int2)math.floor(passages[0].Position)));
            Assert.That(math.distance(passages[0].Position, outpost.EntryPosition), Is.GreaterThan(_rules.DefaultSearchRadius * 2f), "far from the entry");
            var guards = _asset.Npcs.Where(place => place.Npc!.AlwaysRemarks).Select(place => (float2)place.Cell + 0.5f).ToList();
            Assert.That(guards, Has.Count.EqualTo(2), "precondition: two bar the road");
            foreach (var guard in guards)
            {
                Assert.That(math.distance(guard, passages[1].Position), Is.LessThan(RoadEndLength), "at the soldiers");
                Assert.That(math.distance(passages[1].Position, outpost.EntryPosition), Is.LessThan(math.distance(guard, outpost.EntryPosition)), "on the camp's side of them");
            }

            int entry = outpost.Regions[IndexOf(ref outpost, (int2)math.floor(outpost.EntryPosition))];
            foreach (var passage in passages)
            {
                Assert.That(outpost.Regions[IndexOf(ref outpost, (int2)math.floor(passage.Position))], Is.EqualTo(entry), $"to {passage.Target!.name}");
            }
        }

        /// <summary>A click on the stairs drawn in the ruins' floor is one on the door.</summary>
        [Test]
        public void DoorsArea_CoversTheDrawnStairs()
        {
            var decor = _asset.Map!.Decor;
            var floor = CellsOf(decor).Single(cell => decor.GetTile(cell) != null && decor.GetTile(cell).name == "ruins_floor_tile");
            var picture = decor.GetSprite(floor);
            // The pit's corners in the picture: left, near, right, far.
            foreach (var corner in new[] { new int2(66, 42), new int2(108, 62), new int2(171, 30), new int2(131, 10) })
            {
                var ground = new DrawnGround().Of(picture, new int2(floor.x, floor.y), corner);
                Assert.That(Outpost().Passages[0].Area.Contains(ground), Is.True, $"{corner} is over {ground}");
            }
        }

        /// <summary>From nowhere in its zone does an enemy that attacks first see anybody inside the palisade.</summary>
        [Test]
        public void Camp_NothingAttacksFirst()
        {
            ref var content = ref _blob.Value;
            ref var outpost = ref Outpost();
            float widest = Enumerable.Range(0, content.Classes.Length).Max(i => _blob.Value.Classes[i].BodyRadius);
            var camp = CampBounds();
            Assert.That(camp.Contains(new Vector2(outpost.EntryPosition.x, outpost.EntryPosition.y)), Is.True, "precondition: the entry is in the camp");
            int angry = 0;

            foreach (var zone in ZonesByDistance(ref outpost))
            {
                ref var enemy = ref content.Enemies[content.FindEnemy(new ContentId(zone.Enemy))];
                if (enemy.Temperament != Temperament.Aggressive)
                {
                    continue;
                }

                angry++;
                foreach (var cell in zone.Cells)
                {
                    var from = (float2)cell + 0.5f;
                    var nearest = math.clamp(from, (Vector2)camp.min, (Vector2)camp.max);
                    Assert.That(math.distance(from, nearest), Is.GreaterThan(enemy.AggroRange + enemy.BodyRadius + widest), $"{zone.Enemy} at {cell}");
                }
            }

            Assert.That(angry, Is.Positive, "the big rats attack first");
        }

        /// <summary>The sergeant in the camp, two soldiers at the gate and two across the road: every NPC a soldier of the duke's.</summary>
        [Test]
        public void Npcs_TheSoldiersInTheirPlaces()
        {
            var inside = _asset.Npcs.Where(place => IsInCamp(place.Cell)).Select(place => place.Npc!.name).ToList();

            Assert.That(_asset.Npcs, Has.Count.EqualTo(7));
            Assert.That(inside, Is.EquivalentTo(new[] { "sergeant_bruna", "soldier_knight", "soldier_archer" }));
        }

        /// <summary>The soldiers talk to who passes by, and the two across the road to everyone; the sergeant gives quests instead.</summary>
        [Test]
        public void Npcs_WhoRemarks()
        {
            foreach (var place in _asset.Npcs)
            {
                var npc = place.Npc!;
                bool barsTheRoad = _asset.Edges.Roads.Exists(road => math.cmax(math.abs(road.Cell - place.Cell)) < RoadEndLength);

                Assert.That(npc.Remarks.Count > 1, Is.EqualTo(npc.name != "sergeant_bruna"), $"{npc.name}: more than one, so that none is said twice in a row");
                Assert.That(npc.AlwaysRemarks, Is.EqualTo(barsTheRoad), npc.name);
                Assert.That(npc.Bars != null ? npc.Bars.name : "", Is.EqualTo(barsTheRoad ? "hub" : ""), $"{npc.name}: silent once the road is open");
            }
        }

        /// <summary>Two lines at most, neither wider than the config has it: over the head of one who has neighbours.</summary>
        [Test]
        public void Npcs_EveryRemark_InTwoLinesAtMost()
        {
            var config = new ShippedPresentation().LoadConfig();
            var holder = new GameObject("Remark");
            try
            {
                var text = new PixelTextFactory(config).Create(holder, holder, 0);
                text.Mesh.richText = false;
                var remarks = _asset.Npcs.SelectMany(place => place.Npc!.Remarks).Distinct().ToList();
                Assert.That(remarks, Is.Not.Empty, "precondition");
                foreach (string remark in remarks)
                {
                    text.Write(remark, config.RemarkWidth);

                    Assert.That(text.Mesh.textInfo.lineCount, Is.LessThanOrEqualTo(2), remark);
                    Assert.That(text.Mesh.textBounds.size.x * config.FieldFont.faceInfo.pointSize, Is.LessThanOrEqualTo(config.RemarkWidth + 0.01f), remark);
                }
            }
            finally
            {
                Object.DestroyImmediate(holder);
            }
        }

        /// <summary>
        /// Props don't turn see-through for them, so none may stand over one: above its feet no pixel of a painted prop nearer to the
        /// viewer covers a pixel of its first idle frame, whichever way it looks. The soldiers across the road are seen down to the feet,
        /// in every idle frame, so that they read as barring it.
        /// </summary>
        [Test]
        public void Npcs_NothingHidesThem()
        {
            var walls = _asset.Map!.Walls;
            var opaque = new Dictionary<Sprite, HashSet<Vector2Int>>();
            int looked = 0;
            int bars = 0;
            foreach (var place in _asset.Npcs)
            {
                bool barsTheRoad = _asset.Edges.Roads.Exists(road => math.cmax(math.abs(road.Cell - place.Cell)) < RoadEndLength);
                bars += barsTheRoad ? 1 : 0;
                var idle = place.Npc!.Look.Idle.Frames;
                var bodies = (barsTheRoad ? idle : idle.Take(1)).Select(frame => OpaqueOf(frame, opaque).Where(pixel => barsTheRoad || pixel.y > FeetPixels).ToList()).ToList();
                var covered = bodies.Select(_ => new HashSet<Vector2Int>()).ToList();
                Assert.That(bodies.Select(body => body.Count), Is.Not.Empty.And.All.Positive, place.Npc.name);
                foreach (var cell in walls.cellBounds.allPositionsWithin)
                {
                    var offset = new int2(cell.x, cell.y) - place.Cell;
                    var sprite = walls.GetSprite(cell);
                    if (sprite == null || offset.x + offset.y >= 0 || math.cmax(math.abs(offset)) > FarthestCover)
                    {
                        continue;
                    }

                    looked++;
                    // A cell is 64 pixels wide and 32 high.
                    var shift = new Vector2Int((offset.x - offset.y) * 32, (offset.x + offset.y) * 16);
                    var prop = OpaqueOf(sprite, opaque);
                    for (int i = 0; i < bodies.Count; i++)
                    {
                        covered[i].UnionWith(bodies[i].Where(pixel => prop.Contains(pixel - shift) || prop.Contains(new Vector2Int(-pixel.x, pixel.y) - shift)));
                        Assert.That(covered[i].Count, Is.LessThanOrEqualTo(barsTheRoad ? bodies[i].Count / CoveredShare : 0), $"{walls.GetTile(cell).name} at {cell} hides {place.Npc.name} at {place.Cell}");
                    }
                }
            }

            Assert.That(looked, Is.Positive, "precondition: props stand before them");
            Assert.That(bars, Is.EqualTo(2), "precondition: two bar the road");
        }

        /// <summary>The ruins' floor is one picture over many cells: as decor it would sort at its corner, over the near walls and the beam.</summary>
        [Test]
        public void Ruins_FloorUnderEveryPiece()
        {
            var map = Object.Instantiate(_asset.Map!);
            var config = new ShippedPresentation().LoadConfig();
            var flats = new FlatDecor(config, new ViewDestroyer());
            try
            {
                var floor = CellsOf(map.Decor).Single(cell => map.Decor.GetTile(cell) != null && map.Decor.GetTile(cell).name == "ruins_floor_tile");

                flats.Draw(map);

                Assert.That(map.Decor.HasTile(floor), Is.False, "it stands among nothing");
                var ground = map.GetComponentsInChildren<Tilemap>().Single(tilemap => tilemap != map.Walls && tilemap != map.Decor && tilemap != map.Ground && tilemap != map.Zones && tilemap.HasTile(floor));
                int below = SortingLayer.GetLayerValueFromID(ground.GetComponent<TilemapRenderer>().sortingLayerID);
                Assert.That(below, Is.LessThan(SortingLayer.GetLayerValueFromID(map.Walls.GetComponent<TilemapRenderer>().sortingLayerID)));
                Assert.That(CellsOf(map.Walls).Count(cell => map.Walls.GetTile(cell) != null && map.Walls.GetTile(cell).name.StartsWith("ruins_")), Is.Positive, "precondition: the walls stand");
            }
            finally
            {
                flats.Clear();
                Object.DestroyImmediate(map.gameObject);
            }
        }

        /// <summary>The road leaves the map behind the soldiers, and with the wood on both sides nobody walks past them.</summary>
        [Test]
        public void Road_ClosedByTheSoldiers()
        {
            ref var outpost = ref Outpost();
            int entry = outpost.Regions[IndexOf(ref outpost, (int2)math.floor(outpost.EntryPosition))];

            Assert.That(_asset.Edges.Roads, Is.Not.Empty);
            foreach (var road in _asset.Edges.Roads)
            {
                int cell = IndexOf(ref outpost, road.Cell);
                Assert.That(outpost.Walkable[cell], Is.True, $"{road.Cell} is road");
                Assert.That(outpost.Regions[cell], Is.Not.EqualTo(entry), $"{road.Cell} can't be reached");
            }
        }

        [Test]
        public void Group_SavedThere_LoadsBackThere()
        {
            var content = new ShippedContent().Create();
            string json;
            using (var original = new SimTestWorld(content))
            {
                original.SendGroup(original.CreateGroup(original.HireAfterStarter("a", "warrior")), OutpostKey);
                Assert.That(original.EntityManager.GetComponentData<Group>(GroupOf(original)).Location, Is.EqualTo(original.GetLocation(OutpostKey)), "precondition");
                json = new SaveSerializer().Serialize(new SaveWriter().Write(original.World));
            }

            using var sim = new SimTestWorld(content, ticks: 1);
            var report = new SaveLoader().Load(sim.World, new SaveSerializer().Deserialize(json));
            sim.Tick(2);

            Assert.That(report.Warnings, Is.Empty);
            Assert.That(sim.EntityManager.GetComponentData<Group>(GroupOf(sim)).Location, Is.EqualTo(sim.GetLocation(OutpostKey)));
            Assert.That(math.distance(sim.LocalPosition(sim.FindCharacter("a")), _asset.EntryPosition), Is.LessThan(0.5f));
        }

        /// <summary>A character on autobattle at the entry goes out to the rats, past the dummy, and nobody walks it into a fight before.</summary>
        [Test]
        public void Autobattle_FromTheEntry_FightsARat()
        {
            using var subscene = new SimulationSubscene();
            using var sim = new SimTestWorld(new ShippedContent().Create(), settings: subscene.Find<SimConfigAuthoring>());
            var hero = sim.Hire("a", "warrior");
            Assert.That(hero, Is.Not.EqualTo(Entity.Null), "precondition: the first hire is free");
            sim.SendGroup(sim.CreateGroup(hero), OutpostKey);
            sim.SetSearchRadius(hero, sim.GetSingleton<DecisionRules>().DefaultSearchRadius * 2f);

            for (int i = 0; i < 600; i++)
            {
                sim.Tick();
                foreach (var hit in sim.Events<Pit.Sim.Combat.HitEvent>())
                {
                    if (hit.Source == hero)
                    {
                        Assert.That(sim.EntityManager.Exists(hit.Target) && sim.EntityManager.HasComponent<Dummy>(hit.Target), Is.False);
                        return;
                    }
                }
            }

            Assert.Fail($"it hit nobody in a minute, now at {sim.LocalPosition(hero)}");
        }

        private List<Vector3Int> CellsOf(Tilemap tilemap)
        {
            var cells = new List<Vector3Int>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                cells.Add(cell);
            }

            return cells;
        }

        /// <summary>The pixels of a sprite that show, from its pivot.</summary>
        private HashSet<Vector2Int> OpaqueOf(Sprite sprite, Dictionary<Sprite, HashSet<Vector2Int>> known)
        {
            if (known.TryGetValue(sprite, out var pixels))
            {
                return pixels;
            }

            Assert.That(sprite.pixelsPerUnit, Is.EqualTo(64f), sprite.name);
            pixels = new HashSet<Vector2Int>();
            var picture = new Texture2D(2, 2);
            try
            {
                Assert.That(picture.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(sprite))), Is.True, sprite.name);
                var rect = sprite.rect;
                var colors = picture.GetPixels((int)rect.x, (int)rect.y, (int)rect.width, (int)rect.height);
                for (int i = 0; i < colors.Length; i++)
                {
                    if (colors[i].a > 0.5f)
                    {
                        pixels.Add(new Vector2Int(i % (int)rect.width, i / (int)rect.width) - Vector2Int.RoundToInt(sprite.pivot));
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(picture);
            }

            known.Add(sprite, pixels);
            return pixels;
        }

        private Entity GroupOf(SimTestWorld sim) => sim.EntityManager.GetComponentData<GroupMember>(sim.FindCharacter("a")).Group;

        private ref LocationBlob Outpost() => ref _blob.Value.Locations[_blob.Value.FindLocation(new ContentId(OutpostKey))];

        private int IndexOf(ref LocationBlob location, int2 cell) => cell.y * location.Size.x + cell.x;

        private bool IsInCamp(int2 cell) => CampBounds().Contains(new Vector2(cell.x + 0.5f, cell.y + 0.5f));

        /// <summary>The cells of the door in the ruins the cellar lies behind: the art says how far they are from the house's near corner.</summary>
        private List<int2> DoorCells()
        {
            var walls = _asset.Map!.Walls;
            var corner = CellsOf(walls).Single(cell => walls.GetTile(cell) != null && walls.GetTile(cell).name == "ruins_00_tile");
            var door = JObject.Parse(File.ReadAllText("Assets/_Pit/Art/Outpost/outpost.manifest.json"))["ruins"]!["door"]!;
            var cells = door.Select(cell => new int2(corner.x + (int)cell[0]!, corner.y + (int)cell[1]!)).ToList();
            Assert.That(cells, Is.Not.Empty, "precondition");
            return cells;
        }

        /// <summary>The square of cells inside the palisade.</summary>
        private Rect CampBounds()
        {
            var walls = _asset.Map!.Walls;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var cell in walls.cellBounds.allPositionsWithin)
            {
                var tile = walls.GetTile(cell);
                if (tile != null && tile.name.StartsWith("palisade_"))
                {
                    min = Vector2.Min(min, new Vector2(cell.x, cell.y));
                    max = Vector2.Max(max, new Vector2(cell.x + 1, cell.y + 1));
                }
            }

            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        /// <summary>The zones by the way as the crow flies from the entry to their nearest cell.</summary>
        private List<(string Enemy, int Count, List<int2> Cells)> ZonesByDistance(ref LocationBlob location)
        {
            var zones = new List<(string Enemy, int Count, List<int2> Cells)>();
            for (int i = 0; i < location.SpawnZones.Length; i++)
            {
                ref var zone = ref location.SpawnZones[i];
                ref var enemy = ref _blob.Value.Enemies[_blob.Value.FindEnemy(zone.EnemyId)];
                zones.Add((enemy.Key.ToString(), zone.Count, zone.Cells.ToArray().ToList()));
            }

            var entry = location.EntryPosition;
            return zones.OrderBy(zone => zone.Cells.Min(cell => math.distance((float2)cell + 0.5f, entry))).ToList();
        }
    }
}
