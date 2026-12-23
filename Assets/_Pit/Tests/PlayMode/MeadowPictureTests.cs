using System.Collections;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.Tilemaps;

namespace Pit.Tests.PlayMode
{
    /// <summary>A meadow in strips among what stands in it, on <see cref="TilePhotographs"/>: what the shader makes of a single clump is in <see cref="PlantShaderTests"/>.</summary>
    public sealed class MeadowPictureTests
    {
        private const float CleanScale = 5f;
        private const int UnitWidth = 20;
        private const int UnitHeight = 60;

        private readonly GameScenes _game = new GameScenes();
        private TilePhotographs _tiles = null!;

        [SetUp]
        public void SetUp()
        {
            _tiles = new TilePhotographs(_game);
        }

        [TearDown]
        public void TearDown()
        {
            _tiles.Dispose();
        }

        /// <summary>Whoever stands in the middle of a cell of waist-high grass is hidden up to the waist by the grass before it and covers the grass behind it.</summary>
        [UnityTest]
        public IEnumerator UnitInAMeadow_StandsBetweenTheStrips([Values(false, true)] bool isWide)
        {
            // Two bushes at the picture's sides, the meadow between them.
            yield return _tiles.Stand("bush_tile");
            _tiles.Place(_tiles.Tilemap.GetTile(_tiles.Cells[0]), 12);
            using var wind = _tiles.CreateStrongWind(out var config);
            var map = CreateMap();
            var middle = new int2(6, -6);
            var painter = new MeadowPainter();
            painter.PaintPatch(map, _tiles.FindTile("meadow_grass_high_tile"), middle, new int2(3, 3));
            var scene = painter.CreateScene(isWide ? config.MaxZoom : config.MinZoom);
            _tiles.Track(scene.gameObject);
            var meadows = painter.CreateStrips(config, scene, wind);
            try
            {
                meadows.Draw(map);
                meadows.Sync();
                foreach (var strip in map.GetComponentsInChildren<MeshRenderer>())
                {
                    _tiles.Show(strip.gameObject);
                    strip.sharedMaterial.SetFloat("_WindStrength", 0f);
                }

                var unit = CreateUnit(config);
                // The foot of the middle cell; in texels from the first tile's.
                var place = new Vector2Int((middle.x - middle.y) * 32, (middle.x + middle.y) * 16);
                unit.transform.position = (Vector3)(Vector2)(_tiles.FootOf(0) + place) / TilePhotographs.TexelsPerUnit;

                var drawn = _tiles.Photograph(_tiles.SpriteLit, CleanScale);

                Assert.That(ShareSeen(drawn, place, 0, 8), Is.LessThan(0.4f), "its feet are in the grass before it");
                // A strip covers whoever stands in its middle: a wide one with what stands up to half of it behind.
                Assert.That(ShareSeen(drawn, place, isWide ? 54 : 38, UnitHeight), Is.EqualTo(1f), "no grass farther behind covers it");
            }
            finally
            {
                meadows.Clear();
            }
        }

        /// <summary>The row's grid as a location's map, with ground under every cell and nothing that blocks.</summary>
        private LocationMap CreateMap()
        {
            var map = _tiles.Tilemap.transform.parent.gameObject.AddComponent<LocationMap>();
            map.Decor = _tiles.Tilemap;
            map.Ground = CreateTilemap("Ground", map.transform);
            map.Walls = CreateTilemap("Blocks", map.transform);
            var floor = _tiles.Track(ScriptableObject.CreateInstance<MapTile>());
            foreach (var cell in new BoundsInt(0, -12, 0, 13, 13, 1).allPositionsWithin)
            {
                map.Ground.SetTile(cell, floor);
            }

            return map;
        }

        private Tilemap CreateTilemap(string name, Transform parent)
        {
            var created = new GameObject(name);
            created.transform.SetParent(parent, false);
            return created.AddComponent<Tilemap>();
        }

        /// <summary>A plain white figure sorted as a unit's body is.</summary>
        private SpriteRenderer CreateUnit(PresentationConfig config)
        {
            var texture = _tiles.Track(new Texture2D(UnitWidth, UnitHeight));
            texture.SetPixels(Enumerable.Repeat(Color.white, UnitWidth * UnitHeight).ToArray());
            texture.Apply();
            var unit = _tiles.Track(new GameObject("Unit")).AddComponent<SpriteRenderer>();
            _tiles.Show(unit.gameObject);
            unit.sprite = _tiles.Track(Sprite.Create(texture, new Rect(0f, 0f, UnitWidth, UnitHeight), new Vector2(0.5f, 0f), TilePhotographs.TexelsPerUnit));
            unit.spriteSortPoint = SpriteSortPoint.Pivot;
            unit.sortingLayerName = config.UnitLayer;
            unit.sharedMaterial = _tiles.SpriteLit;
            return unit;
        }

        /// <summary>How much of the figure between two heights is seen; no grass is as blue as it is red.</summary>
        private float ShareSeen(TilePhotographs.Picture drawn, Vector2Int foot, int from, int to)
        {
            var pivot = Vector2Int.RoundToInt(_tiles.Tilemap.GetSprite(_tiles.Cells[0]).pivot);
            int seen = 0;
            for (int y = from; y < to; y++)
            {
                for (int x = -UnitWidth / 2; x < UnitWidth / 2; x++)
                {
                    var color = drawn.At(0, pivot.x + foot.x + x, pivot.y + foot.y + y);
                    seen += color.a > 0.99f && Mathf.Abs(color.r - color.b) < 0.02f && color.r > 0.3f ? 1 : 0;
                }
            }

            return (float)seen / ((to - from) * UnitWidth);
        }
    }
}
