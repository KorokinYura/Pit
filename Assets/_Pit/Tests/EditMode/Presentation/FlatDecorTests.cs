using System.Collections.Generic;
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
    /// <summary>What lies flat on the ground leaves the drawn Decor for a tilemap of its own on the ground layer; a rail stays.</summary>
    public sealed class FlatDecorTests
    {
        private const string Flats = "Flats";
        private readonly int2 _size = new int2(6, 6);

        private TestMaps _maps = null!;
        private PresentationConfig _config = null!;
        private FlatDecor _flats = null!;
        private MapTile _pads = null!;
        private MapTile _rail = null!;

        [SetUp]
        public void CreateTiles()
        {
            _maps = new TestMaps();
            _config = Object.Instantiate(new ShippedPresentation().LoadConfig());
            _config.FlatOrder = 7;
            _flats = new FlatDecor(_config, new ViewDestroyer());
            _pads = _maps.CreateTile("pads_tile", MapLayer.Decor, 64);
            _pads.Flat = _pads.sprite;
            _rail = _maps.CreateTile("rail_tile", MapLayer.Decor, 6);
            _rail.Flat = _maps.CreateTile("deck_tile", MapLayer.Decor, 32).sprite;
        }

        [TearDown]
        public void DestroyMaps()
        {
            _flats.Clear();
            _maps.Dispose();
            Object.DestroyImmediate(_config);
        }

        [Test]
        public void Draw_FlatsLeaveDecor_TheRestStays()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));
            _maps.Paint(map.Decor, new int2(2, 1), _pads);
            _maps.Paint(map.Decor, new int2(4, 5), _pads);

            _flats.Draw(map);

            Assert.That(SpritesOf(map.Decor).Keys, Is.EqualTo(new[] { new Vector3Int(1, 1, 0) }), "only the bush stays");
            var drawn = SpritesOf(DrawnOn(map));
            Assert.That(drawn.Keys, Is.EquivalentTo(new[] { new Vector3Int(2, 1, 0), new Vector3Int(4, 5, 0) }));
            Assert.That(drawn.Values, Has.All.SameAs(_pads.Flat));
        }

        [Test]
        public void Draw_RailStaysOnDecor_ItsDeckUnderIt()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(3, 2), _rail);

            _flats.Draw(map);

            var cell = new Vector3Int(3, 2, 0);
            Assert.That(map.Decor.GetTile(cell), Is.SameAs(_rail));
            Assert.That(map.Decor.GetSprite(cell), Is.SameAs(_rail.sprite));
            Assert.That(DrawnOn(map).GetSprite(cell), Is.SameAs(_rail.Flat));
        }

        /// <summary>Drawn as the ground is, where Decor would draw it, at its own order.</summary>
        [Test]
        public void Draw_LiesOnTheGroundLayer()
        {
            var map = _maps.Create(_size);
            map.Decor.tileAnchor = new Vector3(0.25f, 0.75f, 0f);
            _maps.Paint(map.Decor, new int2(3, 2), _pads);

            _flats.Draw(map);

            var drawn = DrawnOn(map);
            var renderer = drawn.GetComponent<TilemapRenderer>();
            Assert.That(drawn.tileAnchor, Is.EqualTo(map.Decor.tileAnchor));
            Assert.That(drawn.transform.localToWorldMatrix, Is.EqualTo(map.Decor.transform.localToWorldMatrix));
            Assert.That(renderer.sortingLayerName, Is.EqualTo(_config.GroundLayer));
            Assert.That(renderer.sortingOrder, Is.EqualTo(_config.FlatOrder));
            Assert.That(renderer.mode, Is.EqualTo(TilemapRenderer.Mode.Chunk));
        }

        [Test]
        public void NothingFlat_NothingMade()
        {
            var map = _maps.Create(_size);
            _maps.PaintDecor(map, new int2(1, 1));
            int children = map.transform.childCount;

            _flats.Draw(map);
            _flats.Draw(_maps.CreateEmpty());

            Assert.That(map.transform.childCount, Is.EqualTo(children));
            Assert.That(map.Decor.HasTile(new Vector3Int(1, 1, 0)), Is.True);
        }

        /// <summary>A tile is made for each sprite, not for each cell, and goes with the map.</summary>
        [Test]
        public void Clear_DestroysTheTilesItMade()
        {
            var map = _maps.Create(_size);
            _maps.Paint(map.Decor, new int2(1, 1), _pads);
            _maps.Paint(map.Decor, new int2(2, 2), _pads);
            _maps.Paint(map.Decor, new int2(3, 3), _rail);
            int before = Resources.FindObjectsOfTypeAll<Tile>().Length;

            _flats.Draw(map);

            Assert.That(Resources.FindObjectsOfTypeAll<Tile>(), Has.Length.EqualTo(before + 2));
            _flats.Clear();
            Assert.That(Resources.FindObjectsOfTypeAll<Tile>(), Has.Length.EqualTo(before));
        }

        /// <summary>The next, smaller map in place of the last: nothing of that one is left.</summary>
        [Test]
        public void DrawAgain_OnlyTheNewMapsFlats()
        {
            var first = _maps.Create(_size);
            _maps.Paint(first.Decor, new int2(5, 5), _pads);
            _flats.Draw(first);
            _flats.Clear();
            var second = _maps.Create(new int2(3, 3));
            _maps.Paint(second.Decor, new int2(1, 0), _rail);

            _flats.Draw(second);

            Assert.That(SpritesOf(DrawnOn(second)).Keys, Is.EqualTo(new[] { new Vector3Int(1, 0, 0) }));
        }

        private Tilemap DrawnOn(LocationMap map)
        {
            var drawn = map.transform.Find(Flats);
            Assert.That(drawn != null, Is.True, "the flats are drawn");
            return drawn!.GetComponent<Tilemap>();
        }

        private Dictionary<Vector3Int, Sprite> SpritesOf(Tilemap tilemap)
        {
            var sprites = new Dictionary<Vector3Int, Sprite>();
            foreach (var cell in tilemap.cellBounds.allPositionsWithin)
            {
                if (tilemap.HasTile(cell))
                {
                    sprites.Add(cell, tilemap.GetSprite(cell));
                }
            }

            return sprites;
        }
    }
}
