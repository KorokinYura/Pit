using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A drawn map's road and dirt blend into the grass on a dual grid: one blend tilemap per blend tile, its tiles on the
    /// corners shared by four ground cells, each picked by which of the four hold the tile; the cells under the blend get
    /// the tile's <see cref="MapTile.Under"/>.
    /// </summary>
    public sealed class GroundBlendTests
    {
        private const int GroundOrder = 5;

        private TestMaps _maps = null!;
        private readonly GroundTiles _ground = new GroundTiles();
        private GroundBlend _blend = null!;
        private MapTile _grass = null!;
        private MapTile _dirtGrass = null!;
        private MapTile _road = null!;
        private MapTile _dirt = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _blend = new GroundBlend(new ViewDestroyer());
            _grass = _maps.CreateTile("grass_a_tile", MapLayer.Ground);
            _dirtGrass = _maps.CreateTile("grass_b_tile", MapLayer.Ground);
            _road = _maps.CreateBlendTile("road_tile", _grass, blendOrder: 30);
            _dirt = _maps.CreateBlendTile("dirt_tile", _dirtGrass, blendOrder: 20);
        }

        [TearDown]
        public void DestroyMaps()
        {
            _blend.Clear();
            _maps.Dispose();
        }

        [Test]
        public void Blend_CornerMask()
        {
            // A 2x2 road block at cells (1, 1) to (2, 2) of a 4x4 grass map.
            var map = GrassMap(4);
            PaintRoad(map, new int2(1, 1), new int2(2, 1), new int2(1, 2), new int2(2, 2));

            Draw(map);

            // Corner (i, j): bit 0 cell (i, j), bit 1 (i + 1, j), bit 2 (i, j + 1), bit 3 (i + 1, j + 1).
            var expected = new Dictionary<Vector3Int, int>
            {
                [new Vector3Int(0, 0, 0)] = 0b1000, [new Vector3Int(1, 0, 0)] = 0b1100, [new Vector3Int(2, 0, 0)] = 0b0100,
                [new Vector3Int(0, 1, 0)] = 0b1010, [new Vector3Int(1, 1, 0)] = 0b1111, [new Vector3Int(2, 1, 0)] = 0b0101,
                [new Vector3Int(0, 2, 0)] = 0b0010, [new Vector3Int(1, 2, 0)] = 0b0011, [new Vector3Int(2, 2, 0)] = 0b0001,
            };
            var layer = Layer(map, _road);
            var drawn = Drawn(layer);
            Assert.That(drawn.Keys, Is.EquivalentTo(expected.Keys), "a blend tile on every corner touching the road, nowhere else");
            foreach (var corner in expected)
            {
                Assert.That(layer.GetSprite(corner.Key), Is.SameAs(_road.Blend[corner.Value]), $"corner {corner.Key}");
            }
        }

        [Test]
        public void Blend_TileSitsOnTheSharedCorner()
        {
            var map = GrassMap(3);
            PaintRoad(map, new int2(1, 1));

            Draw(map);

            var layer = Layer(map, _road);
            var grid = map.GetComponent<Grid>();
            Assert.That(layer.tileAnchor, Is.EqualTo(new Vector3(1f, 1f, 0f)));
            foreach (var corner in Drawn(layer).Keys)
            {
                var sharedCorner = grid.CellToWorld(new Vector3Int(corner.x + 1, corner.y + 1, 0));
                Assert.That(Vector3.Distance(layer.GetCellCenterWorld(corner), sharedCorner), Is.LessThan(1e-5f), $"corner {corner}");
                // The point the four cells of the corner meet at: the middle of their centers.
                var middle = (map.Ground.GetCellCenterWorld(corner) + map.Ground.GetCellCenterWorld(corner + Vector3Int.right)
                    + map.Ground.GetCellCenterWorld(corner + Vector3Int.up) + map.Ground.GetCellCenterWorld(corner + new Vector3Int(1, 1, 0))) / 4f;
                Assert.That(Vector3.Distance(sharedCorner, middle), Is.LessThan(1e-5f), $"corner {corner}");
            }
        }

        [Test]
        public void Blend_CellsUnderGetUnderTile()
        {
            var map = GrassMap(4);
            map.Ground.SetTile(new Vector3Int(3, 3, 0), _dirtGrass);
            PaintRoad(map, new int2(0, 0), new int2(1, 0));
            PaintDirt(map, new int2(2, 2));

            Draw(map);

            Assert.That(map.Ground.GetTile(new Vector3Int(0, 0, 0)), Is.SameAs(_grass), "road over its Under");
            Assert.That(map.Ground.GetTile(new Vector3Int(1, 0, 0)), Is.SameAs(_grass), "road over its Under");
            Assert.That(map.Ground.GetTile(new Vector3Int(2, 2, 0)), Is.SameAs(_dirtGrass), "dirt over its Under");
            Assert.That(map.Ground.GetTile(new Vector3Int(3, 3, 0)), Is.SameAs(_dirtGrass), "a cell without a blend tile is kept");
            Assert.That(map.Ground.GetTile(new Vector3Int(2, 1, 0)), Is.SameAs(_grass), "a cell without a blend tile is kept");
            Assert.That(CountTiles(map.Ground), Is.EqualTo(16), "no cell added or removed");
        }

        [Test]
        public void Blend_LayersByBlendOrder()
        {
            var map = GrassMap(4);
            var mud = _maps.CreateBlendTile("mud_tile", _grass, blendOrder: 20);
            PaintRoad(map, new int2(0, 0));
            PaintDirt(map, new int2(2, 2));
            map.Ground.SetTile(new Vector3Int(3, 0, 0), mud);

            Draw(map);

            var ground = map.Ground.GetComponent<TilemapRenderer>();
            // Low BlendOrder first, then by name: dirt (20), mud (20), road (30).
            var order = new[] { _dirt, mud, _road };
            for (int i = 0; i < order.Length; i++)
            {
                var layer = Layer(map, order[i]);
                Assert.That(layer.transform.parent, Is.EqualTo(map.transform), "under the map's grid");
                Assert.That(layer.transform.localPosition, Is.EqualTo(Vector3.zero));
                var renderer = layer.GetComponent<TilemapRenderer>();
                Assert.That(renderer.sortingLayerID, Is.EqualTo(ground.sortingLayerID), $"{order[i].name}: on the Ground layer");
                Assert.That(renderer.mode, Is.EqualTo(TilemapRenderer.Mode.Chunk), order[i].name);
                Assert.That(renderer.sharedMaterial, Is.SameAs(ground.sharedMaterial), $"{order[i].name}: alpha blended as the floor");
                Assert.That(renderer.sortingOrder, Is.EqualTo(GroundOrder + 1 + i), $"{order[i].name}: above the floor, by BlendOrder");
            }
        }

        [Test]
        public void Blend_OffMapCorners_NotTerrain()
        {
            // Road on the map's corner cell (0, 0) and its far corner (2, 2): the cells beyond the map are not road.
            var map = GrassMap(3);
            PaintRoad(map, new int2(0, 0), new int2(2, 2));

            Assert.DoesNotThrow(() => Draw(map));

            var layer = Layer(map, _road);
            var drawn = Drawn(layer);
            Assert.That(drawn.Keys, Is.EquivalentTo(new[]
            {
                new Vector3Int(-1, -1, 0), new Vector3Int(0, -1, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 0, 0),
                new Vector3Int(1, 1, 0), new Vector3Int(2, 1, 0), new Vector3Int(1, 2, 0), new Vector3Int(2, 2, 0),
            }), "corners from (-1, -1) to (size - 1, size - 1)");
            Assert.That(layer.GetSprite(new Vector3Int(-1, -1, 0)), Is.SameAs(_road.Blend[0b1000]));
            Assert.That(layer.GetSprite(new Vector3Int(0, -1, 0)), Is.SameAs(_road.Blend[0b0100]));
            Assert.That(layer.GetSprite(new Vector3Int(2, 2, 0)), Is.SameAs(_road.Blend[0b0001]));
            Assert.That(layer.GetSprite(new Vector3Int(2, 1, 0)), Is.SameAs(_road.Blend[0b0100]));
            Assert.That(layer.GetSprite(new Vector3Int(1, 2, 0)), Is.SameAs(_road.Blend[0b0010]));
        }

        [Test]
        public void Blend_NoBlendTiles_NoLayers()
        {
            var map = GrassMap(3);
            int children = map.transform.childCount;

            Draw(map);

            Assert.That(map.transform.childCount, Is.EqualTo(children), "no blend tilemap");
            Assert.That(map.GetComponentsInChildren<Tilemap>().Length, Is.EqualTo(4));
            Assert.That(CountTiles(map.Ground), Is.EqualTo(9));
            Assert.That(map.Ground.GetTile(new Vector3Int(1, 1, 0)), Is.SameAs(_grass));
        }

        [Test]
        public void Blend_MapChange_DestroysRuntimeTiles()
        {
            var first = GrassMap(4);
            PaintRoad(first, new int2(1, 1));
            Draw(first);
            var firstTile = Layer(first, _road).GetTile(new Vector3Int(1, 1, 0));
            Assert.That(firstTile != null, Is.True);
            // A smaller map after a bigger one.
            var second = GrassMap(3);
            PaintRoad(second, new int2(1, 1));

            _blend.Clear();
            Draw(second);

            Assert.That(firstTile == null, Is.True, "the first map's runtime tiles are destroyed");
            Assert.That(Layer(second, _road).GetSprite(new Vector3Int(1, 1, 0)), Is.SameAs(_road.Blend[0b0001]), "the second map's are alive");
            Assert.That(Drawn(Layer(second, _road)).Count, Is.EqualTo(4), "only the second map's road is blended");

            _blend.Clear();

            Assert.That(Layer(second, _road).GetTile(new Vector3Int(1, 1, 0)) == null, Is.True, "and go with Clear");
        }

        [Test]
        public void Blend_NeighboringBlendTiles_MasksPerLayer()
        {
            // Road at (1, 1) and dirt at (2, 1): the corners (1, 0) and (1, 1) touch both, each layer counting only its own tile.
            var map = GrassMap(4);
            PaintRoad(map, new int2(1, 1));
            PaintDirt(map, new int2(2, 1));

            Draw(map);

            var expected = new Dictionary<MapTile, Dictionary<Vector3Int, int>>
            {
                [_road] = new Dictionary<Vector3Int, int>
                {
                    [new Vector3Int(0, 0, 0)] = 0b1000, [new Vector3Int(1, 0, 0)] = 0b0100,
                    [new Vector3Int(0, 1, 0)] = 0b0010, [new Vector3Int(1, 1, 0)] = 0b0001,
                },
                [_dirt] = new Dictionary<Vector3Int, int>
                {
                    [new Vector3Int(1, 0, 0)] = 0b1000, [new Vector3Int(2, 0, 0)] = 0b0100,
                    [new Vector3Int(1, 1, 0)] = 0b0010, [new Vector3Int(2, 1, 0)] = 0b0001,
                },
            };
            foreach (var blend in expected)
            {
                var layer = Layer(map, blend.Key);
                Assert.That(Drawn(layer).Keys, Is.EquivalentTo(blend.Value.Keys), blend.Key.name);
                foreach (var corner in blend.Value)
                {
                    Assert.That(layer.GetSprite(corner.Key), Is.SameAs(blend.Key.Blend[corner.Value]), $"{blend.Key.name} corner {corner.Key}");
                }
            }
        }

        [Test]
        public void Blend_PartialBlendSet_DrawsAsPaintedAndWarnsOnce()
        {
            var fewSprites = _maps.CreateBlendTile("few_sprites_tile", _grass, blendOrder: 10);
            Array.Resize(ref fewSprites.Blend, 15);
            var noUnder = _maps.CreateBlendTile("no_under_tile", _grass, blendOrder: 10);
            noUnder.Under = null;
            var warnings = new List<string>();
            void Collect(string message, string stackTrace, LogType type)
            {
                if (type == LogType.Warning)
                {
                    warnings.Add(message);
                }
            }

            Application.logMessageReceived += Collect;
            try
            {
                LocationMap map = null!;
                // Two maps drawn in turn, both with the half-set-up tiles.
                for (int draw = 0; draw < 2; draw++)
                {
                    _blend.Clear();
                    map = GrassMap(3);
                    map.Ground.SetTile(new Vector3Int(0, 0, 0), fewSprites);
                    map.Ground.SetTile(new Vector3Int(2, 2, 0), noUnder);
                    Draw(map);
                }

                Assert.That(map.transform.Find("Blend " + fewSprites.name), Is.Null, "no blend for a partial set");
                Assert.That(map.transform.Find("Blend " + noUnder.name), Is.Null, "no blend without an Under");
                Assert.That(map.Ground.GetTile(new Vector3Int(0, 0, 0)), Is.SameAs(fewSprites), "drawn as painted");
                Assert.That(map.Ground.GetTile(new Vector3Int(2, 2, 0)), Is.SameAs(noUnder), "drawn as painted");
                Assert.That(warnings, Has.Count.EqualTo(2), "logged once per tile");
                Assert.That(warnings.Count(warning => warning.Contains(fewSprites.name)), Is.EqualTo(1), fewSprites.name);
                Assert.That(warnings.Count(warning => warning.Contains(noUnder.name)), Is.EqualTo(1), noUnder.name);
            }
            finally
            {
                Application.logMessageReceived -= Collect;
            }
        }

        /// <summary>As the map view does.</summary>
        private void Draw(LocationMap map)
        {
            _ground.Read(map.Ground);
            _blend.Draw(map, _ground);
            _ground.Write();
        }

        /// <summary>A size × size grass map whose Ground renders on the Ground layer at <see cref="GroundOrder"/>.</summary>
        private LocationMap GrassMap(int size)
        {
            var map = _maps.CreateEmpty();
            var renderer = map.Ground.gameObject.AddComponent<TilemapRenderer>();
            renderer.sortingLayerName = "Ground";
            renderer.sortingOrder = GroundOrder;
            renderer.mode = TilemapRenderer.Mode.Chunk;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    _maps.Paint(map.Ground, new int2(x, y), _grass);
                }
            }

            return map;
        }

        private void PaintRoad(LocationMap map, params int2[] cells)
        {
            foreach (var cell in cells)
            {
                _maps.Paint(map.Ground, cell, _road);
            }
        }

        private void PaintDirt(LocationMap map, params int2[] cells)
        {
            foreach (var cell in cells)
            {
                _maps.Paint(map.Ground, cell, _dirt);
            }
        }

        /// <summary>The blend tilemap of <paramref name="tile"/>: the map's child named after it.</summary>
        private Tilemap Layer(LocationMap map, MapTile tile)
        {
            var child = map.transform.Find("Blend " + tile.name);
            Assert.That(child, Is.Not.Null, $"Blend {tile.name}");
            var layer = child.GetComponent<Tilemap>();
            Assert.That(layer, Is.Not.Null, $"Blend {tile.name}");
            return layer;
        }

        private Dictionary<Vector3Int, TileBase> Drawn(Tilemap tilemap)
        {
            var tiles = new Dictionary<Vector3Int, TileBase>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile(cell);
                if (tile != null)
                {
                    tiles.Add(cell, tile);
                }
            }

            return tiles;
        }

        private int CountTiles(Tilemap tilemap)
        {
            return Drawn(tilemap).Count;
        }
    }
}
