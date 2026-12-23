using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Pit.ContentAssets;
using Pit.Presentation;
using Pit.Presentation.Map;
using Pit.Presentation.Settings;
using Pit.Sim.Content;
using UnityEngine;
using UnityEngine.Tilemaps;
using VContainer;
using Object = UnityEngine.Object;

namespace Pit.Tests.PlayMode
{
    /// <summary>
    /// The field's own tiles side by side on a tilemap like the maps' <c>Walls</c>, alone before an empty background, and their
    /// pictures, read back from the screen's pixels (an EditMode run has no graphics). Pictures are linear floats, so a pixel
    /// is compared as the shader wrote it. Dispose destroys everything it created.
    /// </summary>
    public sealed class TilePhotographs : IDisposable
    {
        public const int TexelsPerUnit = 64;
        /// <summary>A step between two colors that are the same one.</summary>
        public const float Same = 0.0005f;

        // No object of the game is on it.
        private const int EmptyLayer = 31;
        // Cells between two tiles: their pictures never overlap.
        private const int Apart = 3;
        // Texels of the picture around the tiles' feet.
        private const int Aside = 120;
        private const int Below = 40;
        private const int Above = 280;

        private readonly GameScenes _game;
        private readonly List<Object> _created = new List<Object>();
        private readonly List<Vector3Int> _cells = new List<Vector3Int>();
        private LocationMap _field = null!;
        private Tilemap _tilemap = null!;
        private Camera _camera = null!;

        public TilePhotographs(GameScenes game)
        {
            _game = game;
        }

        /// <summary>The row's tilemap.</summary>
        public Tilemap Tilemap => _tilemap;

        /// <summary>The cells of the tiles placed in the row, in its order.</summary>
        public IReadOnlyList<Vector3Int> Cells => _cells;

        /// <summary>The maps' painted material, without wind.</summary>
        public Material SpriteLit { get; private set; } = null!;

        public void Dispose()
        {
            foreach (var created in _created)
            {
                Object.Destroy(created);
            }

            _created.Clear();
            _cells.Clear();
        }

        /// <summary>The field's tiles of these names in a row, on a tilemap set up as the maps' <c>Walls</c>, and a camera for them.</summary>
        public IEnumerator Stand(params string[] tiles)
        {
            if (!_game.UsesScratchSave())
            {
                Assert.Ignore("Run through tools/run-editmode-tests.ps1 -Platform PlayMode, which keeps the real save untouched.");
            }

            yield return _game.Load();
            Assert.That(_game.Container.Resolve<ContentAssetIndex>().TryGetLocation(new ContentId("field"), out var field), Is.True);
            _field = field!.Map!;
            var painted = _field.Walls.GetComponent<TilemapRenderer>();
            SpriteLit = painted.sharedMaterial;
            Assert.That(SpriteLit.shader.name, Is.EqualTo("Universal Render Pipeline/2D/Sprite-Lit-Default"));

            var grid = Track(new GameObject("PlantGrid")).AddComponent<Grid>();
            grid.cellLayout = GridLayout.CellLayout.Isometric;
            grid.cellSize = new Vector3(1f, 0.5f, 1f);
            var walls = new GameObject("Walls") { layer = EmptyLayer };
            walls.transform.SetParent(grid.transform, false);
            _tilemap = walls.AddComponent<Tilemap>();
            _tilemap.tileAnchor = _field.Walls.tileAnchor;
            var renderer = walls.AddComponent<TilemapRenderer>();
            renderer.mode = painted.mode;
            renderer.sortOrder = painted.sortOrder;
            renderer.sortingLayerID = painted.sortingLayerID;

            _camera = Track(new GameObject("PlantCamera")).AddComponent<Camera>();
            _camera.enabled = false;
            _camera.orthographic = true;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = Color.clear;
            _camera.cullingMask = 1 << EmptyLayer;
            foreach (string name in tiles)
            {
                Place(FindTile(name));
            }

            yield return null;
        }

        /// <summary>The tile on the next place of the row, so many cells on each axis from the one before.</summary>
        public void Place(TileBase tile, int apart = Apart)
        {
            // Along the screen's x: one cell forward on one axis and back on the other.
            var cell = _cells.Count == 0 ? Vector3Int.zero : _cells[^1] + new Vector3Int(apart, -apart, 0);
            _cells.Add(cell);
            _tilemap.SetTile(cell, tile);
        }

        /// <summary>A tile of the field by its name.</summary>
        public TileBase FindTile(string name)
        {
            foreach (var tilemap in new[] { _field.Walls, _field.Decor })
            {
                var found = UsedTiles(tilemap).FirstOrDefault(tile => tile.name == name);
                if (found != null)
                {
                    return found;
                }
            }

            Assert.Fail($"no {name} on the field");
            return null!;
        }

        /// <summary>A tile's color, as the fade over a unit and the dark past the map set it.</summary>
        public void Paint(int tile, Color color)
        {
            Paint(_tilemap, tile, color);
        }

        /// <summary>The same on a copy of the row.</summary>
        public void Paint(Tilemap tilemap, int tile, Color color)
        {
            tilemap.RemoveTileFlags(_cells[tile], TileFlags.LockColor);
            tilemap.SetColor(_cells[tile], color);
        }

        /// <summary>The row of tiles drawn with a material, at so many screen pixels per texel; the picture starts at a texel's corner.</summary>
        public Picture Photograph(Material material, float scale)
        {
            _tilemap.GetComponent<TilemapRenderer>().sharedMaterial = material;
            var corners = new Vector2Int[_cells.Count];
            for (int i = 0; i < corners.Length; i++)
            {
                corners[i] = FootOf(i) - Vector2Int.RoundToInt(_tilemap.GetSprite(_cells[i]).pivot);
            }

            var origin = FootOf(0) - new Vector2Int(Aside, Below);
            // Whole pixels at every scale used: tens of texels.
            int columns = Mathf.CeilToInt((FootOf(_cells.Count - 1).x + Aside - origin.x) / 10f) * 10;
            int rows = Below + Above;
            int width = Mathf.RoundToInt(columns * scale);
            int height = Mathf.RoundToInt(rows * scale);
            _camera.orthographicSize = rows * 0.5f / TexelsPerUnit;
            _camera.aspect = (float)width / height;
            _camera.transform.position = new Vector3((origin.x + columns * 0.5f) / TexelsPerUnit, (origin.y + rows * 0.5f) / TexelsPerUnit, -10f);
            var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            var image = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
            var previous = RenderTexture.active;
            try
            {
                _game.Render(_camera, target);
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                for (int i = 0; i < corners.Length; i++)
                {
                    corners[i] -= origin;
                }

                return new Picture(image.GetPixels(), width, scale, corners);
            }
            finally
            {
                RenderTexture.active = previous;
                target.Release();
                Object.Destroy(target);
                Object.Destroy(image);
            }
        }

        /// <summary>Where a tile's pivot is in the world, in texels.</summary>
        public Vector2Int FootOf(int tile)
        {
            var foot = _tilemap.LocalToWorld(_tilemap.CellToLocalInterpolated(_cells[tile] + _tilemap.tileAnchor)) * TexelsPerUnit;
            return new Vector2Int(Mathf.RoundToInt(foot.x), Mathf.RoundToInt(foot.y));
        }

        /// <summary>A tile's sprite in texels.</summary>
        public Vector2Int SizeOf(int tile)
        {
            return Vector2Int.RoundToInt(_tilemap.GetSprite(_cells[tile]).rect.size);
        }

        /// <summary>For an assert's message.</summary>
        public string NameOf(int tile)
        {
            return $"{_tilemap.GetTile(_cells[tile]).name} ({tile})";
        }

        /// <summary>How many texels of a tile's rows differ between two pictures.</summary>
        public int CountMoved(Picture still, Picture blown, int tile, int fromRow, int toRow)
        {
            int moved = 0;
            int width = SizeOf(tile).x;
            for (int y = fromRow; y < toRow; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    moved += IsNear(still.At(tile, x, y), blown.At(tile, x, y), Same) ? 0 : 1;
                }
            }

            return moved;
        }

        public bool IsNear(Color color, Color wanted, float step)
        {
            return Mathf.Abs(color.r - wanted.r) <= step && Mathf.Abs(color.g - wanted.g) <= step && Mathf.Abs(color.b - wanted.b) <= step && Mathf.Abs(color.a - wanted.a) <= step;
        }

        /// <summary>Has the row's camera see an object too.</summary>
        public void Show(GameObject shown)
        {
            shown.layer = EmptyLayer;
        }

        /// <summary>The game's strong wind, which may go any step at once, over a copy of the config; the caller disposes it.</summary>
        public Wind CreateStrongWind(out PresentationConfig config)
        {
            config = Track(Object.Instantiate(_game.Container.Resolve<PresentationConfig>()));
            config.MaxWindStep = 1000f;
            return new Wind(config, new WindLevel(config, new GameSettings(0, Array.Empty<int>()) { Wind = WindChoice.Strong }, 1), new ViewDestroyer());
        }

        /// <summary>Destroyed with the row.</summary>
        public T Track<T>(T created) where T : Object
        {
            _created.Add(created);
            return created;
        }

        private TileBase[] UsedTiles(Tilemap tilemap)
        {
            var used = new TileBase[tilemap.GetUsedTilesCount()];
            tilemap.GetUsedTilesNonAlloc(used);
            return used;
        }

        /// <summary>A photograph of the row, read by the texels of its tiles.</summary>
        public sealed class Picture
        {
            private readonly float _scale;
            // The lower left texel of each tile's sprite.
            private readonly Vector2Int[] _corners;

            public Picture(Color[] pixels, int width, float scale, Vector2Int[] corners)
            {
                Pixels = pixels;
                Width = width;
                _scale = scale;
                _corners = corners;
            }

            public Color[] Pixels { get; }

            public int Width { get; }

            /// <summary>The texel of the picture a pixel's middle lies in.</summary>
            public Vector2Int TexelOf(int pixel)
            {
                return new Vector2Int(Mathf.FloorToInt((pixel % Width + 0.5f) / _scale), Mathf.FloorToInt((pixel / Width + 0.5f) / _scale));
            }

            /// <summary>A texel of a tile's sprite.</summary>
            public Color At(int tile, int x, int y)
            {
                return AtTexel(_corners[tile].x + x, _corners[tile].y + y);
            }

            /// <summary>The pixel in the middle of a texel of the picture.</summary>
            public Color AtTexel(int x, int y)
            {
                return Pixels[Mathf.FloorToInt((y + 0.5f) * _scale) * Width + Mathf.FloorToInt((x + 0.5f) * _scale)];
            }
        }
    }
}
