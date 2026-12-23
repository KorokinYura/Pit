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
    /// A drawn map's short tufts leave Decor for a tilemap per tuft tile, drawn in chunks. The shipped maps: MapViewTests;
    /// that the picture stays the same: PlantShaderTests (PlayMode).
    /// </summary>
    public sealed class TuftLayersTests
    {
        private readonly int2 _size = new int2(6, 6);

        private TestMaps _maps = null!;
        private PresentationConfig _config = null!;
        private Wind _wind = null!;
        private TuftLayers _tufts = null!;
        private MapTile _tuftA = null!;
        private MapTile _tuftB = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _config.TuftOrder = 6;
            _wind = new Wind(_config, new ViewDestroyer());
            _tufts = new TuftLayers(_config, _wind);
            _tuftA = CreateTuft("tuft_a_tile");
            _tuftB = CreateTuft("tuft_b_tile");
        }

        [TearDown]
        public void DestroyMaps()
        {
            _tufts.Clear();
            _wind.Dispose();
            _maps.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void Draw_TuftsLeaveDecor_OneTilemapPerTile()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));
            _maps.Paint(map.Decor, new int2(2, 1), _tuftA);
            _maps.Paint(map.Decor, new int2(4, 5), _tuftA);
            _maps.Paint(map.Decor, new int2(0, 3), _tuftB);

            _tufts.Draw(map);

            Assert.That(CellsOf(map.Decor), Is.EqualTo(new[] { new Vector3Int(1, 1, 0) }), "only the bush stays");
            Assert.That(Layers(map), Has.Count.EqualTo(2));
            Assert.That(CellsOf(Layer(map, _tuftA)), Is.EquivalentTo(new[] { new Vector3Int(2, 1, 0), new Vector3Int(4, 5, 0) }));
            Assert.That(CellsOf(Layer(map, _tuftB)), Is.EqualTo(new[] { new Vector3Int(0, 3, 0) }));
            Assert.That(Layer(map, _tuftA).GetTile(new Vector3Int(2, 1, 0)), Is.SameAs(_tuftA));
        }

        [Test]
        public void Draw_LayersLieOnTheGround()
        {
            var map = _maps.Create(_size);
            var decor = map.Decor.gameObject.AddComponent<TilemapRenderer>();
            decor.sortOrder = TilemapRenderer.SortOrder.BottomLeft;
            map.Decor.tileAnchor = new Vector3(0.25f, 0.75f, 0f);
            var cell = new int2(3, 2);
            _maps.Paint(map.Decor, cell, _tuftA);
            var place = map.Decor.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));

            _tufts.Draw(map);

            var layer = Layer(map, _tuftA);
            Assert.That(layer.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0)), Is.EqualTo(place));
            Assert.That(layer.tileAnchor, Is.EqualTo(map.Decor.tileAnchor));
            var renderer = layer.GetComponent<TilemapRenderer>();
            Assert.That(renderer.mode, Is.EqualTo(TilemapRenderer.Mode.Chunk));
            Assert.That(renderer.sortOrder, Is.EqualTo(TilemapRenderer.SortOrder.TopRight), "the farthest first, whatever Decor's own");
            Assert.That(renderer.sortingLayerName, Is.EqualTo(_config.GroundLayer));
            Assert.That(renderer.sortingOrder, Is.EqualTo(_config.TuftOrder));
        }

        /// <summary>One order each, or which of two tiles is on top could change from frame to frame.</summary>
        [Test]
        public void Draw_OrdersByName_WhateverIsMetFirst()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(0, 0), _tuftB);
            _maps.Paint(map.Decor, new int2(0, 3), _tuftA);

            _tufts.Draw(map);

            Assert.That(Layer(map, _tuftA).GetComponent<TilemapRenderer>().sortingOrder, Is.EqualTo(_config.TuftOrder));
            Assert.That(Layer(map, _tuftB).GetComponent<TilemapRenderer>().sortingOrder, Is.EqualTo(_config.TuftOrder + 1));
        }

        /// <summary>The sway mask and the foot are the sprite's own, so each tile has a material, which the wind moves.</summary>
        [Test]
        public void Draw_EachLayerHasItsOwnMaterial()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(2, 1), _tuftA);
            _maps.Paint(map.Decor, new int2(0, 3), _tuftB);

            _tufts.Draw(map);
            _wind.Sync(0.05f);

            var materials = Layers(map).Select(MaterialOf).ToList();
            Assert.That(materials, Is.Unique);
            foreach (var material in materials)
            {
                Assert.That(material, Is.Not.SameAs(_wind.PlantMaterial));
                Assert.That(material.shader, Is.SameAs(_config.PlantMaterial.shader));
                Assert.That(material.GetFloat("_WindTime"), Is.EqualTo(0.05f).Within(1e-5f));
            }
        }

        [Test]
        public void Draw_KeepsATuftsColor()
        {
            var map = _maps.Create(_size);
            var cell = new Vector3Int(2, 1, 0);
            var dark = new Color(0.5f, 0.25f, 0f, 1f);
            _tuftA.flags = TileFlags.LockColor;
            map.Decor.SetTile(new TileChangeData(cell, _tuftA, dark, Matrix4x4.identity), true);

            _tufts.Draw(map);

            // A tile's color is a byte per channel.
            var drawn = Layer(map, _tuftA).GetColor(cell);
            Assert.That(drawn.r, Is.EqualTo(dark.r).Within(0.01f));
            Assert.That(drawn.g, Is.EqualTo(dark.g).Within(0.01f));
            Assert.That(drawn.b, Is.EqualTo(dark.b).Within(0.01f));
        }

        [Test]
        public void MirroredTuft_StaysOnDecor()
        {
            var map = _maps.Create(_size);
            var cell = new Vector3Int(2, 1, 0);
            var mirrored = Matrix4x4.Scale(new Vector3(-1f, 1f, 1f));
            map.Decor.SetTile(new TileChangeData(cell, _tuftA, Color.white, mirrored), true);

            _tufts.Draw(map);

            Assert.That(map.Decor.GetTile(cell), Is.SameAs(_tuftA));
            Assert.That(map.Decor.GetTransformMatrix(cell), Is.EqualTo(mirrored));
            Assert.That(Layers(map), Is.Empty);
        }

        [Test]
        public void NoTuft_NoLayer()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));

            _tufts.Draw(map);

            Assert.That(Layers(map), Is.Empty);
            Assert.That(CellsOf(map.Decor), Has.Count.EqualTo(1));
        }

        [Test]
        public void Clear_DestroysTheMaterials_WindGoesOn()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(2, 1), _tuftA);
            _tufts.Draw(map);
            var material = MaterialOf(Layer(map, _tuftA));

            _tufts.Clear();

            Assert.That(material == null, Is.True);
            Assert.DoesNotThrow(() => _wind.Sync(0.05f), "it no longer writes to it");
            Assert.That(_wind.PlantMaterial != null, Is.True);
        }

        private MapTile CreateTuft(string name)
        {
            var tile = _maps.CreateTile(name, MapLayer.Decor, 64);
            tile.IsTuft = true;
            return tile;
        }

        private List<Tilemap> Layers(LocationMap map)
        {
            return map.GetComponentsInChildren<Tilemap>().Except(new[] { map.Ground, map.Walls, map.Decor, map.Zones }).ToList();
        }

        private Tilemap Layer(LocationMap map, MapTile tile)
        {
            return Layers(map).Single(layer => layer.GetUsedTilesCount() == 1 && layer.ContainsTile(tile));
        }

        private Material MaterialOf(Tilemap layer)
        {
            return layer.GetComponent<TilemapRenderer>().sharedMaterial;
        }

        private List<Vector3Int> CellsOf(Tilemap tilemap)
        {
            var cells = new List<Vector3Int>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(cell))
                {
                    cells.Add(cell);
                }
            }

            return cells;
        }
    }
}
