using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;

namespace Pit.Tests.Presentation
{
    /// <summary>The drawn Ground, read once for all who change it and written once.</summary>
    public sealed class GroundTilesTests
    {
        private TestMaps _maps = null!;
        private GroundTiles _ground = null!;
        private MapTile _dirt = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _ground = new GroundTiles();
            _dirt = _maps.CreateTile("dirt_tile", MapLayer.Ground);
        }

        [TearDown]
        public void DestroyMaps()
        {
            _maps.Dispose();
        }

        [Test]
        public void Read_RowByRow_EachTileUsedOnce()
        {
            var map = _maps.Create(new int2(4, 3));
            _maps.Paint(map.Ground, new int2(1, 2), _dirt);

            _ground.Read(map.Ground);

            Assert.That(_ground.Start, Is.EqualTo(int2.zero));
            Assert.That(_ground.Size, Is.EqualTo(new int2(4, 3)));
            Assert.That(_ground.Tiles.Length, Is.EqualTo(12));
            for (int i = 0; i < 12; i++)
            {
                Assert.That(_ground.Tiles[i], Is.SameAs(i == 2 * 4 + 1 ? _dirt : _maps.GroundTile), $"cell {i}");
                Assert.That(_ground.CellAt(i), Is.EqualTo(new int2(i % 4, i / 4)), $"cell {i}");
            }

            Assert.That(_ground.Used.ToArray(), Is.EquivalentTo(new[] { _maps.GroundTile, _dirt }));
        }

        /// <summary>The ground past a map's low sides lies on cells below zero.</summary>
        [Test]
        public void ReadAndWrite_CellsBelowZero()
        {
            var map = _maps.Create(new int2(2, 2));
            _maps.Paint(map.Ground, new int2(-3, -1), _dirt);

            _ground.Read(map.Ground);

            Assert.That(_ground.Start, Is.EqualTo(new int2(-3, -1)));
            Assert.That(_ground.Size, Is.EqualTo(new int2(5, 3)));
            Assert.That(_ground.Tiles[0], Is.SameAs(_dirt));
            Assert.That(_ground.Tiles[1], Is.Null);
            Assert.That(_ground.CellAt(8), Is.EqualTo(new int2(0, 0)));
            Assert.That(_ground.Tiles[8], Is.SameAs(_maps.GroundTile));

            _ground.Replace(8, _dirt);
            _ground.Write();

            Assert.That(map.Ground.GetTile(Vector3Int.zero), Is.SameAs(_dirt));
            Assert.That(map.Ground.GetTile(new Vector3Int(-3, -1, 0)), Is.SameAs(_dirt));
            Assert.That(map.Ground.GetTile(new Vector3Int(1, 0, 0)), Is.SameAs(_maps.GroundTile));
            Assert.That(map.Ground.HasTile(new Vector3Int(-2, -1, 0)), Is.False, "an empty cell stays empty");
        }

        [Test]
        public void Read_EmptyGround_NoTiles()
        {
            _ground.Read(_maps.CreateEmpty().Ground);

            Assert.That(_ground.Tiles.Length, Is.Zero);
            Assert.That(_ground.Used.Length, Is.Zero);
            Assert.DoesNotThrow(() => _ground.Write());
        }

        /// <summary>The next to read the tiles sees a change at once; the map gets all of them together.</summary>
        [Test]
        public void Replace_SeenAtOnce_OnTheMapWithWrite()
        {
            var map = _maps.Create(new int2(4, 3));
            _ground.Read(map.Ground);

            _ground.Replace(6, _dirt);

            Assert.That(_ground.Tiles[6], Is.SameAs(_dirt));
            Assert.That(map.Ground.GetTile(new Vector3Int(2, 1, 0)), Is.SameAs(_maps.GroundTile), "not written yet");

            _ground.Write();

            for (int i = 0; i < 12; i++)
            {
                Assert.That(map.Ground.GetTile(new Vector3Int(i % 4, i / 4, 0)), Is.SameAs(i == 6 ? _dirt : _maps.GroundTile), $"cell {i}");
            }
        }

        /// <summary>Between two maps nothing is held, and nothing of one gets onto the next, a smaller one.</summary>
        [Test]
        public void Write_LetsGoOfTheMap()
        {
            _ground.Read(_maps.Create(new int2(6, 6)).Ground);
            _ground.Replace(35, _dirt);
            _ground.Write();
            Assert.That(_ground.Tiles.Length, Is.Zero);
            var next = _maps.Create(new int2(3, 3));

            _ground.Read(next.Ground);
            _ground.Write();

            Assert.That(next.Ground.GetUsedTilesCount(), Is.EqualTo(1), "only the ground's own tile");
            Assert.That(next.Ground.cellBounds.size, Is.EqualTo(new Vector3Int(3, 3, 1)));
        }
    }
}
