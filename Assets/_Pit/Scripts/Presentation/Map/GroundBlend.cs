using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;
using Object = UnityEngine.Object;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Blends a drawn map's blending ground tiles (the ones with a blend set, see maps.md) into the grass on a dual grid, once per
    /// drawn map. Every distinct blending tile on the drawn Ground (a <see cref="MapTile"/> with 16
    /// <see cref="MapTile.Blend"/> sprites and an <see cref="MapTile.Under"/>), ordered by <see cref="MapTile.BlendOrder"/>
    /// then name, gets a child tilemap "Blend &lt;tile&gt;" under the map's grid, rendered as the Ground tilemap (its sorting
    /// layer and material, Chunk mode) one order above the Ground tilemap and the blend before it. Its tile (i, j) sits on
    /// the corner shared by the cells (i, j), (i + 1, j), (i, j + 1) and (i + 1, j + 1) (tile anchor (1, 1, 0)) and shows the
    /// blend sprite of the corner mask: bit 0 cell (i, j) holds the tile, bit 1 (i + 1, j), bit 2 (i, j + 1), bit 3
    /// (i + 1, j + 1); a cell off the map does not. One pass over the Ground's cells ORs each blending cell's bit into the
    /// four corners around it, in its tile's mask array (corners from one below the Ground's bounds to their last cell);
    /// then every corner with a mask above 0 is set in one SetTiles per blend tilemap, and every Ground cell holding a
    /// blending tile gets its Under (one SetTiles), so only the drawn instance changes. A blend tilemap's tiles are runtime
    /// <see cref="Tile"/>s, one per mask it draws, made for the drawn map and destroyed through <see cref="ViewDestroyer"/>
    /// by <see cref="Clear"/>. A ground tile with a partial blend set (Blend neither empty nor 16 sprites, or Blend without
    /// an Under) is drawn as painted, with one warning naming it. Painting (the prefab) shows the plain tiles.
    /// </summary>
    public sealed class GroundBlend
    {
        private const int MaskCount = 16;

        private readonly ViewDestroyer _destroyer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.GroundBlend.Draw");
        private readonly List<MapTile> _blendTiles = new List<MapTile>();
        // The partially set up blend tiles already warned about: once per tile.
        private readonly HashSet<MapTile> _warned = new HashSet<MapTile>();
        private readonly List<Tile> _runtimeTiles = new List<Tile>();
        private readonly Tile?[] _maskTiles = new Tile?[MaskCount];
        // The drawn Ground's cells, row by row (x first); only grows.
        private TileBase[] _cells = Array.Empty<TileBase>();
        // Each cell's blend layer (its index in _blendTiles), or -1; only grows.
        private int[] _cellLayers = Array.Empty<int>();
        // Each blend layer's corner masks, layer after layer, corner (x, y) of the block at (y + 1) * (width + 1) + x + 1;
        // only grows.
        private byte[] _masks = Array.Empty<byte>();
        // Each blend layer's corners with a mask above 0.
        private int[] _cornerCounts = Array.Empty<int>();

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
            using var scope = _drawMarker.Auto();
            var ground = map.Ground;
            var bounds = ground.cellBounds;
            if (bounds.size.x <= 0 || bounds.size.y <= 0)
            {
                return;
            }

            var block = new BoundsInt(new Vector3Int(bounds.xMin, bounds.yMin, 0), new Vector3Int(bounds.size.x, bounds.size.y, 1));
            int cellCount = block.size.x * block.size.y;
            Grow(ref _cells, cellCount);
            Grow(ref _cellLayers, cellCount);
            ground.GetTilesBlockNonAlloc(block, _cells);
            FindBlendTiles(cellCount);
            if (_blendTiles.Count > 0)
            {
                int blendCells = MarkCorners(block);
                ground.TryGetComponent<TilemapRenderer>(out var groundRenderer);
                for (int i = 0; i < _blendTiles.Count; i++)
                {
                    var layer = CreateLayer(map.transform, _blendTiles[i].name, groundRenderer, i + 1);
                    FillCorners(layer, i, block);
                }

                PutUnder(ground, block, blendCells);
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
                if (cell is MapTile tile && tile.Blend.Length > 0 && !_blendTiles.Contains(tile))
                {
                    if (Blends(tile))
                    {
                        _blendTiles.Add(tile);
                    }
                    else if (_warned.Add(tile))
                    {
                        Debug.LogWarning($"Ground tile '{tile.name}' has a partial blend set ({tile.Blend.Length} Blend sprites of {MaskCount}{(tile.Under == null ? ", no Under" : "")}); it is drawn as painted, without blending.");
                    }
                }
            }

            _blendTiles.Sort((a, b) => a.BlendOrder != b.BlendOrder ? a.BlendOrder.CompareTo(b.BlendOrder) : string.CompareOrdinal(a.name, b.name));
        }

        private bool Blends(MapTile tile)
        {
            return tile.Blend.Length == MaskCount && tile.Under != null;
        }

        /// <summary>
        /// One pass over the block's cells: each cell holding a blending tile ORs its bit into the four corners around it in
        /// its layer's masks (bit 0 of the corner (x, y), bit 1 of (x - 1, y), bit 2 of (x, y - 1), bit 3 of (x - 1, y - 1)),
        /// counting each layer's corners above 0. Returns the number of blending cells.
        /// </summary>
        private int MarkCorners(BoundsInt block)
        {
            int width = block.size.x;
            int cellCount = width * block.size.y;
            int cornerWidth = width + 1;
            int cornerCount = cornerWidth * (block.size.y + 1);
            int layers = _blendTiles.Count;
            Grow(ref _masks, cornerCount * layers);
            Array.Clear(_masks, 0, cornerCount * layers);
            Grow(ref _cornerCounts, layers);
            Array.Clear(_cornerCounts, 0, layers);
            int blendCells = 0;
            TileBase? lastTile = null;
            int lastLayer = -1;
            for (int i = 0; i < cellCount; i++)
            {
                var cell = _cells[i];
                if (!ReferenceEquals(cell, lastTile))
                {
                    lastTile = cell;
                    lastLayer = cell is MapTile tile ? _blendTiles.IndexOf(tile) : -1;
                }

                _cellLayers[i] = lastLayer;
                if (lastLayer < 0)
                {
                    continue;
                }

                blendCells++;
                int x = i % width;
                int y = i / width;
                // The corner (x, y) of the block; (x - 1, y) is one before it, (x, y - 1) a corner row before.
                int corner = lastLayer * cornerCount + (y + 1) * cornerWidth + x + 1;
                Mark(corner, 1, lastLayer);
                Mark(corner - 1, 2, lastLayer);
                Mark(corner - cornerWidth, 4, lastLayer);
                Mark(corner - cornerWidth - 1, 8, lastLayer);
            }

            return blendCells;
        }

        private void Mark(int corner, int bit, int layer)
        {
            if (_masks[corner] == 0)
            {
                _cornerCounts[layer]++;
            }

            _masks[corner] |= (byte)bit;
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

        /// <summary>Sets every corner of the layer's masks above 0 (the block's corners and one row and column below), in one SetTiles.</summary>
        private void FillCorners(Tilemap layer, int layerIndex, BoundsInt block)
        {
            var tile = _blendTiles[layerIndex];
            int cornerWidth = block.size.x + 1;
            int cornerCount = cornerWidth * (block.size.y + 1);
            int first = layerIndex * cornerCount;
            var positions = new Vector3Int[_cornerCounts[layerIndex]];
            var tiles = new TileBase[positions.Length];
            int filled = 0;
            for (int corner = 0; corner < cornerCount; corner++)
            {
                int mask = _masks[first + corner];
                if (mask == 0)
                {
                    continue;
                }

                // Corner index (y + 1) * cornerWidth + x + 1, x and y from -1.
                positions[filled] = new Vector3Int(block.xMin + corner % cornerWidth - 1, block.yMin + corner / cornerWidth - 1, 0);
                var maskTile = _maskTiles[mask];
                if (maskTile == null)
                {
                    // Made only for a mask the layer draws.
                    maskTile = CreateTile(tile.Blend[mask]);
                    _maskTiles[mask] = maskTile;
                }

                tiles[filled] = maskTile;
                filled++;
            }

            layer.SetTiles(positions, tiles);
            Array.Clear(_maskTiles, 0, MaskCount);
        }

        /// <summary>Puts every blending tile's Under in its cells, in one SetTiles.</summary>
        private void PutUnder(Tilemap ground, BoundsInt block, int blendCells)
        {
            int width = block.size.x;
            int cellCount = width * block.size.y;
            var positions = new Vector3Int[blendCells];
            var tiles = new TileBase[blendCells];
            int filled = 0;
            for (int i = 0; i < cellCount; i++)
            {
                int layer = _cellLayers[i];
                if (layer >= 0)
                {
                    positions[filled] = new Vector3Int(block.xMin + i % width, block.yMin + i / width, 0);
                    tiles[filled] = _blendTiles[layer].Under!;
                    filled++;
                }
            }

            ground.SetTiles(positions, tiles);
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

        private void Grow<T>(ref T[] array, int length)
        {
            if (array.Length < length)
            {
                array = new T[length];
            }
        }
    }
}
