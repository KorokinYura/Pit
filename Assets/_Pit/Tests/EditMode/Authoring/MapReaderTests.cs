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

            var cells = new MapReader().Read(map, "field");

            Assert.That(cells.Size, Is.EqualTo(new int2(5, 3)));
            Assert.That(cells.BlockedCells, Is.Empty);
        }

        [Test]
        public void WallTile_Blocked()
        {
            var map = _maps.Create(new int2(6, 4), new int2(3, 2), new int2(1, 2), new int2(5, 0));

            var cells = new MapReader().Read(map, "field");

            Assert.That(cells.Size, Is.EqualTo(new int2(6, 4)));
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(5, 0), new int2(1, 2), new int2(3, 2) }), "row by row, y then x, whatever the paint order");
        }

        [Test]
        public void DecorTile_StaysWalkable()
        {
            var map = _maps.Create(new int2(4, 3), new int2(3, 2));
            _maps.PaintDecor(map, new int2(1, 1));
            _maps.PaintDecor(map, new int2(3, 2));

            var cells = new MapReader().Read(map, "field");

            Assert.That(cells.Size, Is.EqualTo(new int2(4, 3)));
            Assert.That(cells.BlockedCells, Is.EqualTo(new[] { new int2(3, 2) }), "a bush is drawn, never blocks; the wall under decor still blocks");
        }

        [Test]
        public void HoleInGround_Blocked()
        {
            var map = _maps.Create(new int2(4, 4));
            map.Ground.SetTile(new UnityEngine.Vector3Int(2, 1, 0), null);

            var cells = new MapReader().Read(map, "field");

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

            Assert.That(() => new MapReader().Read(groundMap, "field"), Throws.TypeOf<ArgumentException>().With.Message.Contains("field"));
            Assert.That(() => new MapReader().Read(wallMap, "cellar"), Throws.TypeOf<ArgumentException>().With.Message.Contains("cellar"));
        }

        [Test]
        public void NoGround_Throws()
        {
            var map = _maps.CreateEmpty();

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>().With.Message.Contains("'field'"));
        }

        [Test]
        public void UnsetTilemap_Throws()
        {
            var map = _maps.Create(new int2(4, 4));
            map.Walls = null!;

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>().With.Message.Contains("field"));
        }

        [Test]
        public void WallOutsideGround_Throws()
        {
            var map = _maps.Create(new int2(4, 4), new int2(4, 1));

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(4, 1)").And.Message.Contains("wall_tile").And.Message.Contains("Walls"));
        }

        [Test]
        public void DecorOutsideGround_Throws()
        {
            var map = _maps.Create(new int2(4, 3));
            _maps.PaintDecor(map, new int2(6, 5));

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(6, 5)").And.Message.Contains("bush_tile").And.Message.Contains("Decor"));
        }

        [Test]
        public void PropTileOnGround_Throws()
        {
            var map = _maps.Create(new int2(12, 12));
            _maps.Paint(map.Ground, new int2(9, 3), _maps.CreateTile("tree_tile", MapLayer.Walls));

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(9, 3)").And.Message.Contains("tree_tile").And.Message.Contains("Ground"));
        }

        [Test]
        public void FloorTileOnWalls_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            _maps.Paint(map.Walls, new int2(2, 4), _maps.CreateTile("road_tile", MapLayer.Ground));

            Assert.That(() => new MapReader().Read(map, "cellar"), Throws.TypeOf<ArgumentException>()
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

                Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>()
                    .With.Message.Contains("'field'").And.Message.Contains("(1, 2)").And.Message.Contains("sprite_tile"), tilemap(map).name);
            }
        }

        [Test]
        public void WallWithoutGround_Throws()
        {
            var map = _maps.Create(new int2(6, 6), new int2(3, 3));
            map.Ground.SetTile(new UnityEngine.Vector3Int(3, 3, 0), null);

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(3, 3)").And.Message.Contains("wall_tile").And.Message.Contains("Walls"));
        }

        [Test]
        public void DecorWithoutGround_Throws()
        {
            var map = _maps.Create(new int2(6, 6));
            map.Ground.SetTile(new UnityEngine.Vector3Int(2, 1, 0), null);
            _maps.PaintDecor(map, new int2(2, 1));

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>()
                .With.Message.Contains("'field'").And.Message.Contains("(2, 1)").And.Message.Contains("bush_tile").And.Message.Contains("Decor"));
        }
    }
}
