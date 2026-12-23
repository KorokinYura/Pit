using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws a map's short tufts of grass (<see cref="MapTile.IsTuft"/>) together: there are thousands of them, and each would cost
    /// a sprite of its own on Decor. Once per drawn map they leave the drawn Decor for child tilemaps "Tufts &lt;tile&gt;" under
    /// the map's grid, one per tile, so each tilemap has one texture and is drawn in a few chunks. They lie on the ground
    /// layer, over the floor and its blends and under everything that stands or lies on it, ordered by the tiles' names from
    /// <see cref="PresentationConfig.TuftOrder"/> up, one order each. A tilemap's material is the wind's
    /// (<see cref="Wind.CreateMaterial"/>), so the tufts sway as they would on Decor. A tuft keeps its cell and color; a turned
    /// or mirrored one stays on Decor, since a shared material finds the foot only of upright sprites. The prefab stays as painted.
    /// </summary>
    public sealed class TuftLayers
    {
        private readonly PresentationConfig _config;
        private readonly Wind _wind;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.TuftLayers.Draw");
        // The drawn map's tuft tiles, each with how many cells it leaves Decor on.
        private readonly List<(MapTile Tile, int Count)> _tiles = new List<(MapTile, int)>();
        // The cells of one tile whose color is not the tile's own.
        private readonly List<(Vector3Int Cell, Color Color)> _tints = new List<(Vector3Int, Color)>();
        private readonly List<Material> _materials = new List<Material>();
        // The drawn Decor's cells, row by row (x first); only grows.
        private TileBase?[] _decor = Array.Empty<TileBase?>();

        public TuftLayers(PresentationConfig config, Wind wind)
        {
            _config = config;
            _wind = wind;
        }

        /// <summary>
        /// Takes the tufts of <paramref name="map"/>, a drawn instance (never a prefab), off its Decor: call once, before what
        /// darkens Decor's tiles (<see cref="MapSurroundings"/>) and after <see cref="Clear"/> of the map before.
        /// </summary>
        public void Draw(LocationMap map)
        {
            using var scope = _drawMarker.Auto();
            var bounds = map.Decor.cellBounds;
            var block = new BoundsInt(new Vector3Int(bounds.xMin, bounds.yMin, 0), new Vector3Int(bounds.size.x, bounds.size.y, 1));
            int cellCount = block.size.x * block.size.y;
            if (cellCount == 0)
            {
                return;
            }

            FindTufts(map.Decor, block, cellCount);
            for (int i = 0; i < _tiles.Count; i++)
            {
                Move(map, _tiles[i].Tile, _tiles[i].Count, block, _config.TuftOrder + i);
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_decor, 0, cellCount);
            _tiles.Clear();
        }

        /// <summary>Gives the drawn map's materials back; its tilemaps go with it.</summary>
        public void Clear()
        {
            foreach (var material in _materials)
            {
                _wind.Release(material);
            }

            _materials.Clear();
        }

        /// <summary>Reads Decor, keeps only the cells of the tufts that move, and counts them by tile.</summary>
        private void FindTufts(Tilemap decor, BoundsInt block, int cellCount)
        {
            if (_decor.Length < cellCount)
            {
                _decor = new TileBase?[cellCount];
            }

            _tiles.Clear();
            decor.GetTilesBlockNonAlloc(block, _decor);
            for (int i = 0; i < cellCount; i++)
            {
                if (_decor[i] is MapTile { IsTuft: true } tile && decor.GetTransformMatrix(CellAt(block, i)).isIdentity)
                {
                    Count(tile);
                }
                else
                {
                    _decor[i] = null;
                }
            }

            // By name, so the same tuft is on top on every map and every visit.
            _tiles.Sort((a, b) => string.CompareOrdinal(a.Tile.name, b.Tile.name));
        }

        private void Count(MapTile tile)
        {
            for (int i = 0; i < _tiles.Count; i++)
            {
                if (ReferenceEquals(_tiles[i].Tile, tile))
                {
                    _tiles[i] = (tile, _tiles[i].Count + 1);
                    return;
                }
            }

            _tiles.Add((tile, 1));
        }

        /// <summary>Takes one tile's tufts off Decor and puts them on a tilemap of their own, with one SetTiles each.</summary>
        private void Move(LocationMap map, MapTile tile, int count, BoundsInt block, int order)
        {
            var cells = new Vector3Int[count];
            _tints.Clear();
            int found = 0;
            for (int i = 0; found < count; i++)
            {
                if (ReferenceEquals(_decor[i], tile))
                {
                    var cell = CellAt(block, i);
                    cells[found++] = cell;
                    var color = map.Decor.GetColor(cell);
                    if (color != tile.color)
                    {
                        _tints.Add((cell, color));
                    }
                }
            }

            // Still empty: it takes the tufts off. Then it holds them.
            var tiles = new TileBase[count];
            map.Decor.SetTiles(cells, tiles);
            Array.Fill(tiles, tile);
            var layer = CreateLayer(map, tile, order);
            layer.SetTiles(cells, tiles);
            foreach (var (cell, color) in _tints)
            {
                layer.RemoveTileFlags(cell, TileFlags.LockColor);
                layer.SetColor(cell, color);
            }
        }

        private Tilemap CreateLayer(LocationMap map, MapTile tile, int order)
        {
            var layerObject = new GameObject("Tufts " + tile.name);
            layerObject.transform.SetParent(map.transform, false);
            var layer = layerObject.AddComponent<Tilemap>();
            layer.tileAnchor = map.Decor.tileAnchor;
            var material = _wind.CreateMaterial(tile.sprite);
            _materials.Add(material);
            var renderer = layerObject.AddComponent<TilemapRenderer>();
            renderer.mode = TilemapRenderer.Mode.Chunk;
            // A chunk draws its tiles in this order: the farthest first, so a nearer tuft covers it.
            renderer.sortOrder = TilemapRenderer.SortOrder.TopRight;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = order;
            renderer.sharedMaterial = material;
            return layer;
        }

        private Vector3Int CellAt(BoundsInt block, int index)
        {
            return new Vector3Int(block.xMin + index % block.size.x, block.yMin + index / block.size.x, 0);
        }
    }
}
