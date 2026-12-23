using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Tests.Support;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Tilemaps;

namespace Pit.Tests.Presentation
{
    /// <summary>
    /// A drawn map's short tufts leave Decor for one mesh, a submesh per tuft tile. The shipped maps: MapViewTests;
    /// that the picture stays the same: TuftPictureTests (PlayMode).
    /// </summary>
    public sealed class TuftMeshTests
    {
        private readonly int2 _size = new int2(6, 6);

        private TestMaps _maps = null!;
        private PresentationConfig _config = null!;
        private Wind _wind = null!;
        private TuftMesh _tufts = null!;
        private MapTile _tuftA = null!;
        private MapTile _tuftB = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _config.TuftOrder = 6;
            _wind = new Wind(_config, new WindLevel(_config, TestSettings.Make(), 1), new ViewDestroyer());
            _tufts = new TuftMesh(_config, _wind, new ViewDestroyer());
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
        public void Draw_TuftsLeaveDecor_OneMesh()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));
            _maps.Paint(map.Decor, new int2(2, 1), _tuftA);
            _maps.Paint(map.Decor, new int2(4, 5), _tuftA);
            _maps.Paint(map.Decor, new int2(0, 3), _tuftB);

            _tufts.Draw(map);

            Assert.That(CellsOf(map.Decor), Is.EqualTo(new[] { new Vector3Int(1, 1, 0) }), "only the bush stays");
            Assert.That(map.GetComponentsInChildren<MeshRenderer>(), Has.Length.EqualTo(1));
            var drawn = new DrawnTufts(map);
            Assert.That(drawn.Kinds, Has.Count.EqualTo(2));
            Assert.That(KindOf(drawn, _tuftA).Cells, Is.EquivalentTo(new[] { new Vector3Int(2, 1, 0), new Vector3Int(4, 5, 0) }));
            Assert.That(KindOf(drawn, _tuftB).Cells, Is.EqualTo(new[] { new Vector3Int(0, 3, 0) }));
        }

        [Test]
        public void Draw_MeshLiesOnTheGround()
        {
            var map = _maps.Create(_size);
            map.transform.position = new Vector3(3f, -2f, 0f);
            map.Decor.tileAnchor = new Vector3(0.25f, 0.75f, 0f);
            _maps.Paint(map.Decor, new int2(3, 2), _tuftA);

            _tufts.Draw(map);

            var drawn = new DrawnTufts(map);
            Assert.That(KindOf(drawn, _tuftA).Cells, Is.EqualTo(new[] { new Vector3Int(3, 2, 0) }));
            var renderer = drawn.Renderer!;
            Assert.That(renderer.transform.localToWorldMatrix, Is.EqualTo(map.Decor.transform.localToWorldMatrix));
            Assert.That(renderer.sortingLayerName, Is.EqualTo(_config.GroundLayer));
            Assert.That(renderer.sortingOrder, Is.EqualTo(_config.TuftOrder));
            Assert.That(renderer.shadowCastingMode, Is.EqualTo(ShadowCastingMode.Off));
            Assert.That(renderer.receiveShadows, Is.False);
            Assert.That(renderer.lightProbeUsage, Is.EqualTo(LightProbeUsage.Off));
            Assert.That(drawn.Mesh!.isReadable, Is.False, "no second copy in memory");
        }

        /// <summary>Within a tile's tufts a later triangle covers an earlier one, so the nearer tuft must come later.</summary>
        [Test]
        public void Draw_TheFarthestFirst()
        {
            var map = _maps.Create(_size);
            foreach (var cell in new[] { new int2(2, 2), new int2(1, 2), new int2(2, 1), new int2(1, 1), new int2(3, 3) })
            {
                _maps.Paint(map.Decor, cell, _tuftA);
            }

            _tufts.Draw(map);

            var cells = KindOf(new DrawnTufts(map), _tuftA).Cells;
            Assert.That(cells, Has.Count.EqualTo(5));
            foreach (var (far, near) in new[] { ((3, 3), (2, 2)), ((2, 2), (1, 2)), ((2, 2), (2, 1)), ((1, 2), (1, 1)), ((2, 1), (1, 1)) })
            {
                Assert.That(cells.IndexOf(new Vector3Int(far.Item1, far.Item2, 0)), Is.LessThan(cells.IndexOf(new Vector3Int(near.Item1, near.Item2, 0))), $"{far} before {near}");
            }
        }

        /// <summary>A fixed order of the tiles, or which of two is on top would change from map to map.</summary>
        [Test]
        public void Draw_OrdersByName_WhateverIsMetFirst()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(0, 0), _tuftB);
            _maps.Paint(map.Decor, new int2(5, 5), _tuftB);
            _maps.Paint(map.Decor, new int2(0, 3), _tuftA);

            _tufts.Draw(map);

            Assert.That(new DrawnTufts(map).Kinds.Select(kind => kind.Material.mainTexture), Is.EqualTo(new[] { _tuftA.sprite.texture, _tuftB.sprite.texture }));
        }

        /// <summary>The texture, the sway mask and the foot are the sprite's own, so each tile has a material, which the wind moves.</summary>
        [Test]
        public void Draw_EachTileHasItsOwnMaterial()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(2, 1), _tuftA);
            _maps.Paint(map.Decor, new int2(0, 3), _tuftB);

            _tufts.Draw(map);
            _wind.Sync(0.05f);

            var materials = new DrawnTufts(map).Kinds.Select(kind => kind.Material).ToList();
            Assert.That(materials, Has.Count.EqualTo(2).And.Unique);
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
            _maps.Paint(map.Decor, new int2(3, 1), _tuftA);

            _tufts.Draw(map);

            var kind = KindOf(new DrawnTufts(map), _tuftA);
            var drawn = kind.Colors[kind.Cells.IndexOf(cell)];
            Assert.That(drawn.r, Is.EqualTo(dark.linear.r).Within(1e-5f));
            Assert.That(drawn.g, Is.EqualTo(dark.linear.g).Within(1e-5f));
            Assert.That(drawn.b, Is.EqualTo(dark.linear.b).Within(1e-5f));
            Assert.That(kind.Colors[kind.Cells.IndexOf(new Vector3Int(3, 1, 0))], Is.EqualTo(Color.white));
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
            Assert.That(new DrawnTufts(map).Renderer, Is.Null);
        }

        [Test]
        public void NoTuft_NoMesh()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));

            _tufts.Draw(map);

            Assert.That(new DrawnTufts(map).Renderer, Is.Null);
            Assert.That(CellsOf(map.Decor), Has.Count.EqualTo(1));
        }

        [Test]
        public void DrawAgain_WithoutClear_TheFirstGoes()
        {
            var first = _maps.Create(_size);
            _maps.Paint(first.Decor, new int2(2, 1), _tuftA);
            var second = _maps.Create(_size);
            _maps.Paint(second.Decor, new int2(4, 5), _tuftB);
            _tufts.Draw(first);
            var before = new DrawnTufts(first);

            _tufts.Draw(second);

            Assert.That(before.Mesh == null, Is.True);
            Assert.That(before.Kinds[0].Material == null, Is.True);
            var drawn = new DrawnTufts(second);
            Assert.That(drawn.Renderer!.sharedMaterials, Has.Length.EqualTo(1));
            Assert.That(KindOf(drawn, _tuftB).Cells, Is.EqualTo(new[] { new Vector3Int(4, 5, 0) }));
        }

        [Test]
        public void Clear_DestroysMeshAndMaterials_WindGoesOn()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(2, 1), _tuftA);
            _tufts.Draw(map);
            var drawn = new DrawnTufts(map);

            _tufts.Clear();

            Assert.That(drawn.Mesh == null, Is.True);
            Assert.That(drawn.Kinds[0].Material == null, Is.True);
            Assert.DoesNotThrow(() => _wind.Sync(0.05f), "it no longer writes to it");
            Assert.That(_wind.PlantMaterial != null, Is.True);
        }

        private MapTile CreateTuft(string name)
        {
            var tile = _maps.CreateTile(name, MapLayer.Decor, 64);
            tile.IsTuft = true;
            return tile;
        }

        private DrawnTufts.Kind KindOf(DrawnTufts drawn, MapTile tile)
        {
            return drawn.Kinds.Single(kind => kind.Material.mainTexture == tile.sprite.texture);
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
