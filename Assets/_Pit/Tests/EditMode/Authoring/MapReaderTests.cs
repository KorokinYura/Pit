using System;
using NUnit.Framework;
using Pit.Authoring;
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
            _maps.PaintDecor(map, new int2(6, 5));

            var cells = new MapReader().Read(map, "field");

            Assert.That(cells.Size, Is.EqualTo(new int2(4, 3)), "decor outside the ground neither grows the map nor throws");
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

            Assert.That(() => new MapReader().Read(map, "field"), Throws.TypeOf<ArgumentException>().With.Message.Contains("field"));
        }
    }
}
