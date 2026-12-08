using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Blends a drawn map's road and dirt into the grass on a dual grid, once per drawn map. Every distinct blending tile
    /// on the drawn Ground (a <see cref="MapTile"/> with 16 <see cref="MapTile.Blend"/> sprites and an
    /// <see cref="MapTile.Under"/>), ordered by <see cref="MapTile.BlendOrder"/> then name, gets a child tilemap
    /// "Blend &lt;tile&gt;" under the map's grid, rendered as the Ground tilemap (its sorting layer and material, Chunk mode)
    /// one order above the Ground tilemap and the blend before it. Its tile (i, j) sits on the corner shared by the cells
    /// (i, j), (i + 1, j), (i, j + 1) and (i + 1, j + 1) (tile anchor (1, 1, 0)) and shows the blend sprite of the corner
    /// mask: bit 0 cell (i, j) holds the tile, bit 1 (i + 1, j), bit 2 (i, j + 1), bit 3 (i + 1, j + 1); a cell off the map
    /// does not. Every corner with a mask above 0 is filled, from one below the Ground's bounds to their last cell, in one
    /// SetTiles; then every Ground cell holding a blending tile gets its Under (one SetTiles), so only the drawn instance
    /// changes. A blend tilemap's tiles are 16 runtime <see cref="Tile"/>s per blending tile, made for the drawn map and
    /// destroyed through <see cref="ViewDestroyer"/> by <see cref="Clear"/>. Painting (the prefab) shows the plain tiles.
    /// </summary>
    public sealed class GroundBlend
    {
        private const int MaskCount = 16;

        private readonly ViewDestroyer _destroyer;
        private readonly List<MapTile> _blendTiles = new List<MapTile>();
        private readonly List<Tile> _runtimeTiles = new List<Tile>();
        private readonly Tile[] _maskTiles = new Tile[MaskCount];
        private readonly List<Vector3Int> _positions = new List<Vector3Int>();
        private readonly List<TileBase> _tiles = new List<TileBase>();
        // The drawn Ground's cells, row by row (x first); only grows.
        private TileBase[] _cells = Array.Empty<TileBase>();

        public GroundBlend(ViewDestroyer destroyer)
        {
            _destroyer = destroyer;
        }

        /// <summary>
        /// Blends <paramref name="map"/>, a drawn instance (never a prefab): call once, right after instantiating it, after
        /// <see cref="Clear"/> of the map before.
        /// </summary>
        public void Draw(LocationMap map)
        {
            var ground = map.Ground;
            var bounds = ground.cellBounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0)
            {
                return;
            }

            var block = new BoundsInt(new Vector3Int(bounds.xMin, bounds.yMin, 0), new Vector3Int(bounds.size.x, bounds.size.y, 1));
            int cellCount = block.size.x * block.size.y;
            if (_cells.Length < cellCount)
            {
                _cells = new TileBase[cellCount];
            }

            ground.GetTilesBlockNonAlloc(block, _cells);
            FindBlendTiles(cellCount);
            if (_blendTiles.Count > 0)
            {
                ground.TryGetComponent<TilemapRenderer>(out var groundRenderer);
                for (int i = 0; i < _blendTiles.Count; i++)
                {
                    var layer = CreateLayer(map.transform, _blendTiles[i].name, groundRenderer, i + 1);
                    FillCorners(layer, _blendTiles[i], block);
                }

                PutUnder(ground, block);
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_cells, 0, cellCount);
            _blendTiles.Clear();
        }

        /// <summary>Destroys the runtime tiles of the drawn map; call when the map goes.</summary>
        public void Clear()
        {
            foreach (var tile in _runtimeTiles)
            {
                _destroyer.Destroy(tile);
            }

            _runtimeTiles.Clear();
        }

        private void FindBlendTiles(int cellCount)
        {
            _blendTiles.Clear();
            TileBase? last = null;
            for (int i = 0; i < cellCount; i++)
            {
                var cell = _cells[i];
                if (cell == null || ReferenceEquals(cell, last))
                {
                    continue;
                }

                last = cell;
                if (cell is MapTile tile && Blends(tile) && !_blendTiles.Contains(tile))
                {
                    _blendTiles.Add(tile);
                }
            }

            _blendTiles.Sort((a, b) => a.BlendOrder != b.BlendOrder ? a.BlendOrder.CompareTo(b.BlendOrder) : string.CompareOrdinal(a.name, b.name));
        }

        private bool Blends(MapTile tile)
        {
            return tile.Blend.Length == MaskCount && tile.Under != null;
        }

        /// <summary>A blend tilemap under the grid, drawn as the Ground tilemap, <paramref name="orderAbove"/> orders above it.</summary>
        private Tilemap CreateLayer(Transform grid, string tileName, TilemapRenderer? ground, int orderAbove)
        {
            var layerObject = new GameObject("Blend " + tileName);
            layerObject.transform.SetParent(grid, false);
            var layer = layerObject.AddComponent<Tilemap>();
            // A tile drawn at the far corner of its cell: the corner shared with (i + 1, j + 1).
            layer.tileAnchor = new Vector3(1f, 1f, 0f);
            var renderer = layerObject.AddComponent<TilemapRenderer>();
            renderer.mode = TilemapRenderer.Mode.Chunk;
            if (ground != null)
            {
                renderer.sortingLayerID = ground.sortingLayerID;
                renderer.sortingOrder = ground.sortingOrder + orderAbove;
                renderer.sharedMaterial = ground.sharedMaterial;
            }
            else
            {
                renderer.sortingOrder = orderAbove;
            }

            return layer;
        }

        /// <summary>Fills every corner of <paramref name="block"/>'s cells (and one row and column below) with a mask above 0.</summary>
        private void FillCorners(Tilemap layer, MapTile tile, BoundsInt block)
        {
            for (int mask = 0; mask < MaskCount; mask++)
            {
                _maskTiles[mask] = CreateTile(tile.Blend[mask]);
            }
            _positions.Clear();
            _tiles.Clear();
            int width = block.size.x;
            int height = block.size.y;
            // Corner (x, y) in block cells: x and y from -1 to width - 1 and height - 1.
            for (int y = -1; y < height; y++)
            {
                for (int x = -1; x < width; x++)
                {
                    int mask = Holds(tile, x, y, width, height)
                        | Holds(tile, x + 1, y, width, height) << 1
                        | Holds(tile, x, y + 1, width, height) << 2
                        | Holds(tile, x + 1, y + 1, width, height) << 3;
                    if (mask != 0)
                    {
                        _positions.Add(new Vector3Int(block.xMin + x, block.yMin + y, 0));
                        _tiles.Add(_maskTiles[mask]);
                    }
                }
            }

            layer.SetTiles(_positions.ToArray(), _tiles.ToArray());
            Array.Clear(_maskTiles, 0, MaskCount);
        }

        /// <summary>1 when the block cell (x, y) holds <paramref name="tile"/>, 0 otherwise (off the block too).</summary>
        private int Holds(MapTile tile, int x, int y, int width, int height)
        {
            return x >= 0 && y >= 0 && x < width && y < height && ReferenceEquals(_cells[y * width + x], tile) ? 1 : 0;
        }

        /// <summary>Puts every blending tile's Under in its cells, in one SetTiles.</summary>
        private void PutUnder(Tilemap ground, BoundsInt block)
        {
            _positions.Clear();
            _tiles.Clear();
            int width = block.size.x;
            int cellCount = width * block.size.y;
            for (int i = 0; i < cellCount; i++)
            {
                if (_cells[i] is MapTile tile && Blends(tile))
                {
                    _positions.Add(new Vector3Int(block.xMin + i % width, block.yMin + i / width, 0));
                    _tiles.Add(tile.Under!);
                }
            }

            ground.SetTiles(_positions.ToArray(), _tiles.ToArray());
        }

        private Tile CreateTile(Sprite sprite)
        {
            var tile = ScriptableObject.CreateInstance<Tile>();
            tile.name = sprite.name;
            tile.sprite = sprite;
            tile.colliderType = Tile.ColliderType.None;
            _runtimeTiles.Add(tile);
            return tile;
        }
    }
}
