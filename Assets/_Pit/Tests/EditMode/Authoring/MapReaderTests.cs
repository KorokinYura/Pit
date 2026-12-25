using System;
using NUnit.Framework;
using Pit.Authoring;
using Pit.ContentAssets;
using Pit.Tests.Support;
using Unity.Mathematics;

namespace Pit.Tests.Authoring
{
    public sealed class MapReaderTests
    {
        /// <summary>A map whose location names no zone, as the hub.</summary>
        private readonly MapTile[] _noZones = new MapTile[0];

        private TestMaps _maps = null!;

        [SetUp]
        public void CreateMaps()
        {
            _maps = new TestMaps();
        }

        [TearDown]
        public void DestroyMaps()
        {
            _maps.Dispose();
        }

        [Test]
        public void GroundOnly_AllWalkable_SizeFromMaxCell()
        {
            var map = _maps.Create(new int2(5, 3));

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.Size, Is.EqualTo(new int2(5, 3)));
            Assert.That(cells.BlockedCells, Is.Empty);
        }

        [Test]
        public void WallTile_Blocked()
        {
            var map = _maps.Create(new int2(6, 4), new int2(3, 2), new int2(1, 2), new int2(5, 0));

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.Size, Is.EqualTo(new int2(6, 4)));
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(5, 0), new int2(1, 2), new int2(3, 2) }), "row by row, y then x, whatever the paint order");
        }

        [Test]
        public void WideProp_BlocksOnlyItsCell()
        {
            var map = _maps.Create(new int2(6, 4));
            _maps.Paint(map.Walls, new int2(0, 0), _maps.CreateTile("tree_tile", MapLayer.Walls, 144));

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(0, 0) }), "a prop wider than a cell, at the map's edge so its crown hangs outside the map, blocks its own cell only: the bake never reads sprite bounds");
        }

        [Test]
        public void DecorTile_StaysWalkable()
        {
            var map = _maps.Create(new int2(4, 3), new int2(3, 2));
            _maps.PaintDecor(map, new int2(1, 1));
            _maps.PaintDecor(map, new int2(3, 2));

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.Size, Is.EqualTo(new int2(4, 3)));
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(3, 2) }), "a bush is drawn, never blocks; the wall under decor still blocks");
        }

        [Test]
        public void HoleInGround_Blocked()
        {
            var map = _maps.Create(new int2(4, 4));
            map.Ground.SetTile(new UnityEngine.Vector3Int(2, 1, 0), null);

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.Size, Is.EqualTo(new int2(4, 4)));
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(2, 1) }));
        }

        [Test]
        public void NegativeCell_Throws()
        {
            var groundMap = _maps.Create(new int2(4, 4));
            _maps.PaintGround(groundMap, new int2(-1, 2));
            var wallMap = _maps.Create(new int2(4, 4));
            _maps.PaintWall(wallMap, new int2(1, -1));

            Assert.That(() => new MapReader().Read(groundMap, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>().With.Message.Contains("field"));
            Assert.That(() => new MapReader().Read(wallMap, "cellar", _noZones, isHub: false), Throws.TypeOf<ArgumentException>().With.Message.Contains("cellar"));
        }

        [Test]
        public void NoGround_Throws()
        {
            var map = _maps.CreateEmpty();

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>().With.Message.Contains("'field'"));
        }

        [Test]
        public void UnsetTilemap_Throws()
        {
            var wallsUnset = _maps.Create(new int2(4, 4));
            wallsUnset.Walls = null!;
            var zonesUnset = _maps.Create(new int2(4, 4));
            zonesUnset.Zones = null!;

            Assert.That(() => new MapReader().Read(wallsUnset, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>().With.Message.Contains("field"));
            Assert.That(() => new MapReader().Read(zonesUnset, "cellar", _noZones, isHub: false), Throws.TypeOf<ArgumentException>().With.Message.Contains("cellar").And.Message.Contains("Zones"));
        }

        [Test]
        public void WallOutsideGround_Throws()
        {
            var map = _maps.Create(new int2(4, 4), new int2(4, 1));

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(4, 1)").And.Message.Contains("wall_tile").And.Message.Contains("Walls"));
        }

        [Test]
        public void DecorOutsideGround_Throws()
        {
            var map = _maps.Create(new int2(4, 3));
            _maps.PaintDecor(map, new int2(6, 5));

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(6, 5)").And.Message.Contains("bush_tile").And.Message.Contains("Decor"));
        }

        [Test]
        public void PropTileOnGround_Throws()
        {
            var map = _maps.Create(new int2(12, 12));
            _maps.Paint(map.Ground, new int2(9, 3), _maps.CreateTile("tree_tile", MapLayer.Walls));

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(9, 3)").And.Message.Contains("tree_tile").And.Message.Contains("Ground"));
        }

        [Test]
        public void FloorTileOnWalls_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            _maps.Paint(map.Walls, new int2(2, 4), _maps.CreateTile("road_tile", MapLayer.Ground));

            Assert.That(() => new MapReader().Read(map, "cellar", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'cellar'").And.Message.Contains("(2, 4)").And.Message.Contains("road_tile").And.Message.Contains("Walls"));
        }

        [Test]
        public void PlainTile_Throws()
        {
            var plain = _maps.CreatePlainTile("sprite_tile");
            foreach (var tilemap in new Func<LocationMap, UnityEngine.Tilemaps.Tilemap>[] { m => m.Ground, m => m.Walls, m => m.Decor })
            {
                var map = _maps.Create(new int2(6, 6));
                _maps.Paint(tilemap(map), new int2(1, 2), plain);

                Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                    .With.Message.Contains("'field'").And.Message.Contains("(1, 2)").And.Message.Contains("sprite_tile"), tilemap(map).name);
            }
        }

        [Test]
        public void WallWithoutGround_Throws()
        {
            var map = _maps.Create(new int2(6, 6), new int2(3, 3));
            map.Ground.SetTile(new UnityEngine.Vector3Int(3, 3, 0), null);

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 3)").And.Message.Contains("wall_tile").And.Message.Contains("Walls"));
        }

        [Test]
        public void DecorWithoutGround_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            map.Ground.SetTile(new UnityEngine.Vector3Int(2, 1, 0), null);
            _maps.PaintDecor(map, new int2(2, 1));

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(2, 1)").And.Message.Contains("bush_tile").And.Message.Contains("Decor"));
        }

        [Test]
        public void Read_ZoneCellsPerTile()
        {
            var map = _maps.Create(new int2(8, 6));
            var rats = _maps.CreateZoneTile("zone_01_tile");
            var wolves = _maps.CreateZoneTile("zone_02_tile");
            _maps.PaintZone(map, rats, new int2(2, 1), new int2(1, 2), new int2(1, 1));
            _maps.PaintZone(map, wolves, new int2(5, 4));

            var cells = new MapReader().Read(map, "field", new[] { rats, wolves }, isHub: false);

            Assert.That(cells.ZoneCells.Keys, Is.EquivalentTo(new[] { rats, wolves }));
            Assert.That(cells.ZoneCells[rats], Is.EqualTo(new[] { new int2(1, 1), new int2(2, 1), new int2(1, 2) }), "row by row, y then x, whatever the paint order");
            Assert.That(cells.ZoneCells[wolves], Is.EqualTo(new[] { new int2(5, 4) }));
            Assert.That(cells.BlockedCells, Is.Empty, "a zone never blocks");
            Assert.That(cells.Size, Is.EqualTo(new int2(8, 6)), "zones don't size the map");
        }

        [Test]
        public void Read_ZoneUnderWall_Skipped()
        {
            var map = _maps.Create(new int2(6, 6), new int2(2, 2));
            var rats = _maps.CreateZoneTile("zone_01_tile");
            _maps.PaintZone(map, rats, new int2(2, 2), new int2(3, 2));

            var cells = new MapReader().Read(map, "field", new[] { rats }, isHub: false);

            Assert.That(cells.ZoneCells[rats], Is.EqualTo(new[] { new int2(3, 2) }), "a zone painted over a wall keeps only its walkable cells");
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(2, 2) }));
        }

        [Test]
        public void Read_ZoneWithNoWalkableCell_Throws()
        {
            var rats = _maps.CreateZoneTile("zone_01_tile");
            var wolves = _maps.CreateZoneTile("zone_02_tile");
            var unpainted = _maps.CreateZoneTile("zone_03_tile");
            var underWallMap = _maps.Create(new int2(6, 6), new int2(2, 2));
            _maps.PaintZone(underWallMap, rats, new int2(3, 3));
            _maps.PaintZone(underWallMap, wolves, new int2(2, 2));
            var map = _maps.Create(new int2(6, 6));
            _maps.PaintZone(map, rats, new int2(3, 3));

            Assert.That(() => new MapReader().Read(underWallMap, "field", new[] { rats, wolves }, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("zone_02_tile"), "painted only under walls");
            Assert.That(() => new MapReader().Read(map, "field", new[] { rats, unpainted }, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("zone_03_tile"), "not painted at all");
        }

        [Test]
        public void Read_UnknownZoneTile_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            var rats = _maps.CreateZoneTile("zone_01_tile");
            var stray = _maps.CreateZoneTile("zone_07_tile");
            _maps.PaintZone(map, rats, new int2(1, 1));
            _maps.PaintZone(map, stray, new int2(4, 1));

            Assert.That(() => new MapReader().Read(map, "field", new[] { rats }, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(4, 1)").And.Message.Contains("zone_07_tile").And.Message.Contains("Zones"));
        }

        [Test]
        public void Read_ZoneTileOnGround_Throws()
        {
            var rats = _maps.CreateZoneTile("zone_01_tile");
            foreach (var tilemap in new Func<LocationMap, UnityEngine.Tilemaps.Tilemap>[] { m => m.Ground, m => m.Walls, m => m.Decor })
            {
                var map = _maps.Create(new int2(6, 6));
                _maps.Paint(tilemap(map), new int2(2, 3), rats);

                Assert.That(() => new MapReader().Read(map, "field", new[] { rats }, isHub: false), Throws.TypeOf<ArgumentException>()
                    .With.Message.Contains("'field'").And.Message.Contains("(2, 3)").And.Message.Contains("zone_01_tile").And.Message.Contains(tilemap(map).name), tilemap(map).name);
            }
        }

        [Test]
        public void Read_GroundTileOnZones_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            _maps.Paint(map.Zones, new int2(3, 1), _maps.GroundTile);
            var plainMap = _maps.Create(new int2(6, 6));
            _maps.Paint(plainMap.Zones, new int2(3, 1), _maps.CreatePlainTile("sprite_tile"));

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 1)").And.Message.Contains("floor_tile").And.Message.Contains("Zones"));
            Assert.That(() => new MapReader().Read(plainMap, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 1)").And.Message.Contains("sprite_tile"));
        }

        [Test]
        public void Read_ZoneWithoutGround_Throws()
        {
            var rats = _maps.CreateZoneTile("zone_01_tile");
            var holeMap = _maps.Create(new int2(6, 6));
            holeMap.Ground.SetTile(new UnityEngine.Vector3Int(3, 3, 0), null);
            _maps.PaintZone(holeMap, rats, new int2(1, 1), new int2(3, 3));
            var outsideMap = _maps.Create(new int2(6, 6));
            _maps.PaintZone(outsideMap, rats, new int2(1, 1), new int2(7, 2));

            Assert.That(() => new MapReader().Read(holeMap, "field", new[] { rats }, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 3)").And.Message.Contains("zone_01_tile").And.Message.Contains("Zones"));
            Assert.That(() => new MapReader().Read(outsideMap, "field", new[] { rats }, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(7, 2)").And.Message.Contains("zone_01_tile").And.Message.Contains("Zones"));
        }

        [Test]
        public void Read_WalkSpot_NotAZone()
        {
            var map = _maps.Create(new int2(6, 6), new int2(4, 4));
            var spot = WalkSpotTile();
            _maps.Paint(map.Zones, new int2(1, 2), spot);
            _maps.Paint(map.Zones, new int2(3, 3), spot);

            var cells = new MapReader().Read(map, "hub", _noZones, isHub: true);

            Assert.That(cells.ZoneCells, Is.Empty, "a walk spot is no spawn zone, and the hub names none");
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(4, 4) }), "a spot blocks nothing");
        }

        [Test]
        public void Read_WalkSpotOnBlockedCell_Throws()
        {
            var spot = WalkSpotTile();
            var wallMap = _maps.Create(new int2(6, 6), new int2(2, 1));
            _maps.Paint(wallMap.Zones, new int2(2, 1), spot);

            Assert.That(() => new MapReader().Read(wallMap, "hub", _noZones, isHub: true), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'hub'").And.Message.Contains("(2, 1)").And.Message.Contains("walk_spot_tile").And.Message.Contains("blocked"));
        }

        [Test]
        public void Read_WalkSpotOrBuildingTileOutsideHub_Throws()
        {
            var spotMap = _maps.Create(new int2(6, 6));
            _maps.Paint(spotMap.Zones, new int2(3, 2), WalkSpotTile());
            var stripMap = _maps.Create(new int2(6, 6));
            var strip = Strip("tavern_s03_tile", BuildingKind.Tavern);
            _maps.Paint(stripMap.Walls, new int2(4, 1), strip);
            var plainMap = _maps.Create(new int2(6, 6));
            var house = _maps.CreateTile("house_a_s02_tile", MapLayer.Walls, 32);
            _maps.Paint(plainMap.Walls, new int2(4, 1), house);

            Assert.That(() => new MapReader().Read(spotMap, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 2)").And.Message.Contains("walk_spot_tile").And.Message.Contains("only on the hub's map"));
            Assert.That(() => new MapReader().Read(stripMap, "cellar", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'cellar'").And.Message.Contains("(4, 1)").And.Message.Contains("tavern_s03_tile"));
            Assert.That(new MapReader().Read(plainMap, "field", _noZones, isHub: false).BlockedCells, Is.EqualTo(new[] { new int2(4, 1) }), "a plain building may stand anywhere");
            Assert.That(new MapReader().Read(stripMap, "hub", _noZones, isHub: true).BlockedCells, Is.EqualTo(new[] { new int2(4, 1) }), "the hub takes it");
        }

        [Test]
        public void Read_BuildingBlockWithoutSprite_Blocks()
        {
            var map = _maps.Create(new int2(6, 6));
            var block = _maps.CreateTile("building_block_tavern_tile", MapLayer.Walls);
            block.Building = BuildingKind.Tavern;
            _maps.Paint(map.Walls, new int2(2, 3), block);
            _maps.Paint(map.Walls, new int2(3, 3), block);

            var cells = new MapReader().Read(map, "hub", _noZones, isHub: true);

            Assert.That(block.sprite, Is.Null, "precondition: a block has no sprite");
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(2, 3), new int2(3, 3) }));
        }

        [Test]
        public void Read_HubSecondBuildingOfAKind_Throws()
        {
            var map = _maps.Create(new int2(8, 8));
            var strip = Strip("shop_s00_tile", BuildingKind.Shop);
            var block = _maps.CreateTile("building_block_shop_tile", MapLayer.Walls);
            block.Building = BuildingKind.Shop;
            var tavern = Strip("tavern_s00_tile", BuildingKind.Tavern);
            // One shop of a strip and a block, the tavern touching it: one building of each.
            _maps.Paint(map.Walls, new int2(1, 1), strip);
            _maps.Paint(map.Walls, new int2(2, 1), block);
            _maps.Paint(map.Walls, new int2(3, 1), tavern);
            Assert.That(new MapReader().Read(map, "hub", _noZones, isHub: true).BlockedCells, Has.Count.EqualTo(3), "precondition: one of each");

            _maps.Paint(map.Walls, new int2(5, 4), strip);

            Assert.That(() => new MapReader().Read(map, "hub", _noZones, isHub: true), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'hub'").And.Message.Contains("(5, 4)").And.Message.Contains("shop_s00_tile").And.Message.Contains("second Shop"));
        }

        [Test]
        public void Read_HubStripWithKindWithoutHoverSprite_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            var strip = _maps.CreateTile("forge_s01_tile", MapLayer.Walls, 32);
            strip.Building = BuildingKind.Forge;
            _maps.Paint(map.Walls, new int2(2, 2), strip);

            Assert.That(() => new MapReader().Read(map, "hub", _noZones, isHub: true), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'hub'").And.Message.Contains("(2, 2)").And.Message.Contains("forge_s01_tile").And.Message.Contains("HoverSprite"));
        }

        [Test]
        public void Read_HoverSpriteWithoutKind_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            var house = Strip("house_a_s00_tile", BuildingKind.None);
            _maps.Paint(map.Walls, new int2(3, 1), house);

            Assert.That(() => new MapReader().Read(map, "hub", _noZones, isHub: true), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'hub'").And.Message.Contains("(3, 1)").And.Message.Contains("house_a_s00_tile").And.Message.Contains("no Building kind"));
        }

        [Test]
        public void Read_DeepWater_BlocksAndIsLow()
        {
            var map = _maps.Create(new int2(5, 4), new int2(4, 0));
            var deep = _maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep);
            _maps.Paint(map.Ground, new int2(3, 2), deep);
            _maps.Paint(map.Ground, new int2(1, 2), deep);
            _maps.Paint(map.Ground, new int2(2, 1), deep);

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.Size, Is.EqualTo(new int2(5, 4)));
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(4, 0), new int2(2, 1), new int2(1, 2), new int2(3, 2) }), "with the walls, row by row");
            Assert.That(cells.LowCells, Is.EqualTo(new[] { new int2(2, 1), new int2(1, 2), new int2(3, 2) }), "without the wall, row by row");
        }

        [Test]
        public void Read_ShallowAndCovered_Walkable()
        {
            var map = _maps.Create(new int2(5, 4));
            _maps.Paint(map.Ground, new int2(1, 1), _maps.CreateWaterTile("water_shallow_tile", WaterDepth.Shallow));
            _maps.Paint(map.Ground, new int2(2, 1), _maps.CreateWaterTile("water_covered_tile", WaterDepth.Covered));

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.BlockedCells, Is.Empty);
            Assert.That(cells.LowCells, Is.Empty, "only what stops feet is listed");
        }

        [Test]
        public void Read_WaterOnAnotherLayer_Throws(
            [Values(MapLayer.Walls, MapLayer.Decor, MapLayer.Zones)] MapLayer layer,
            [Values(WaterDepth.Deep, WaterDepth.Shallow, WaterDepth.Covered)] WaterDepth depth)
        {
            var map = _maps.Create(new int2(5, 4));
            var tile = _maps.CreateTile("pond_tile", layer);
            tile.Water = depth;
            _maps.Paint(layer == MapLayer.Walls ? map.Walls : layer == MapLayer.Decor ? map.Decor : map.Zones, new int2(3, 2), tile);

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 2)").And.Message.Contains("pond_tile").And.Message.Contains(layer.ToString()).And.Message.Contains("water"));
        }

        [Test]
        public void Read_LowWall_BlocksAndIsLow()
        {
            var map = _maps.Create(new int2(5, 4), new int2(4, 0));
            var fence = LowTile("fence_tile", MapLayer.Walls);
            _maps.Paint(map.Walls, new int2(3, 2), fence);
            _maps.Paint(map.Walls, new int2(1, 2), fence);

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(4, 0), new int2(1, 2), new int2(3, 2) }), "with the wall, row by row");
            Assert.That(cells.LowCells, Is.EqualTo(new[] { new int2(1, 2), new int2(3, 2) }), "without the wall, row by row");
        }

        [Test]
        public void Read_LowWallOnDeepWater_IsLow()
        {
            var map = _maps.Create(new int2(5, 4));
            _maps.Paint(map.Ground, new int2(2, 1), _maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep));
            _maps.Paint(map.Walls, new int2(2, 1), LowTile("fence_tile", MapLayer.Walls));

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.LowCells, Is.EqualTo(new[] { new int2(2, 1) }));
        }

        /// <summary>Only a tile that blocks can be low: on another layer the flag would say nothing.</summary>
        [Test]
        public void Read_LowOnAnotherLayer_Throws([Values(MapLayer.Ground, MapLayer.Decor, MapLayer.Zones)] MapLayer layer)
        {
            var map = _maps.Create(new int2(5, 4));
            _maps.Paint(layer == MapLayer.Ground ? map.Ground : layer == MapLayer.Decor ? map.Decor : map.Zones, new int2(3, 2), LowTile("mat_tile", layer));

            Assert.That(() => new MapReader().Read(map, "field", _noZones, isHub: false), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 2)").And.Message.Contains("mat_tile").And.Message.Contains(layer.ToString()).And.Message.Contains("low"));
        }

        /// <summary>What stands tall in the water stops shots, so the cell is the wall's.</summary>
        [Test]
        public void Read_WallOnDeepWater_IsNotLow()
        {
            var map = _maps.Create(new int2(5, 4), new int2(2, 1));
            var deep = _maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep);
            _maps.Paint(map.Ground, new int2(2, 1), deep);
            _maps.Paint(map.Ground, new int2(3, 1), deep);

            var cells = new MapReader().Read(map, "field", _noZones, isHub: false);

            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(2, 1), new int2(3, 1) }));
            Assert.That(cells.LowCells, Is.EqualTo(new[] { new int2(3, 1) }));
        }

        /// <summary>As under a wall: a zone may be painted over a pond in one stroke. A bush may float on it.</summary>
        [Test]
        public void Read_ZoneOnDeepWater_Skipped()
        {
            var map = _maps.Create(new int2(6, 6));
            var rats = _maps.CreateZoneTile("zone_01_tile");
            _maps.Paint(map.Ground, new int2(2, 2), _maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep));
            _maps.PaintZone(map, rats, new int2(2, 2), new int2(3, 2));
            _maps.PaintDecor(map, new int2(2, 2));

            var cells = new MapReader().Read(map, "field", new[] { rats }, isHub: false);

            Assert.That(cells.ZoneCells[rats], Is.EqualTo(new[] { new int2(3, 2) }));
        }

        [Test]
        public void Read_WalkSpotOnDeepWater_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            _maps.Paint(map.Ground, new int2(2, 1), _maps.CreateWaterTile("water_deep_tile", WaterDepth.Deep));
            _maps.Paint(map.Zones, new int2(2, 1), WalkSpotTile());

            Assert.That(() => new MapReader().Read(map, "hub", _noZones, isHub: true), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'hub'").And.Message.Contains("(2, 1)").And.Message.Contains("walk_spot_tile").And.Message.Contains("blocked"));
        }

        /// <summary>A building strip of this kind with a lit copy (any sprite).</summary>
        private MapTile Strip(string name, BuildingKind kind)
        {
            var strip = _maps.CreateTile(name, MapLayer.Walls, 32);
            strip.Building = kind;
            strip.HoverSprite = _maps.CreateTile(name + "_lit", MapLayer.Walls, 32).sprite;
            return strip;
        }

        private MapTile LowTile(string name, MapLayer layer)
        {
            var tile = _maps.CreateTile(name, layer);
            tile.IsLow = true;
            return tile;
        }

        private MapTile WalkSpotTile()
        {
            var spot = _maps.CreateZoneTile("walk_spot_tile");
            spot.IsWalkSpot = true;
            return spot;
        }
    }
}
