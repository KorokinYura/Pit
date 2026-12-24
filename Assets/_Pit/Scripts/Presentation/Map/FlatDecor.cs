using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// Draws what lies flat on a map (<see cref="MapTile.Flat"/>: a bridge's deck, a jetty, lily pads) under everything that stands or
    /// lies on the ground. Once per drawn map these pictures get a tilemap of their own, "Flats", under the map, on the ground layer at
    /// <see cref="PresentationConfig.FlatOrder"/>, over the waters. A tile that shows its Flat for painting only leaves the drawn
    /// Decor; one with another sprite, a rail, stays there and stands among the units. The prefab stays as painted.
    /// </summary>
    public sealed class FlatDecor
    {
        private const string ObjectName = "Flats";

        private readonly PresentationConfig _config;
        private readonly ViewDestroyer _destroyer;
        // An instance field (static is kept for const); a profiler recorder finds the marker by its name.
        private readonly ProfilerMarker _drawMarker = new ProfilerMarker("Pit.FlatDecor.Draw");
        // One runtime tile for each different picture of the drawn map.
        private readonly Dictionary<Sprite, Tile> _tiles = new Dictionary<Sprite, Tile>();
        private readonly List<Vector3Int> _cells = new List<Vector3Int>();
        private readonly List<TileBase> _flats = new List<TileBase>();
        private readonly List<Vector3Int> _lying = new List<Vector3Int>();
        // The drawn Decor's cells, row by row (x first); only grows.
        private TileBase?[] _decor = Array.Empty<TileBase?>();

        public FlatDecor(PresentationConfig config, ViewDestroyer destroyer)
        {
            _config = config;
            _destroyer = destroyer;
        }

        /// <summary>
        /// Takes the flats of <paramref name="map"/>, a drawn instance (never a prefab), off its Decor: call once, before
        /// <see cref="MapSurroundings"/>, which takes Decor's tiles in full darkness off the map; a flat stays, as the ground does,
        /// under the shade past the outline. The tiles made for the map before go.
        /// </summary>
        public void Draw(LocationMap map)
        {
            using var scope = _drawMarker.Auto();
            Clear();
            FindFlats(map.Decor);
            if (_cells.Count > 0)
            {
                CreateLayer(map).SetTiles(_cells.ToArray(), _flats.ToArray());
                map.Decor.SetTiles(_lying.ToArray(), new TileBase[_lying.Count]);
            }

            _cells.Clear();
            _flats.Clear();
            _lying.Clear();
        }

        /// <summary>Destroys the runtime tiles of the drawn map; its tilemap goes with the map.</summary>
        public void Clear()
        {
            foreach (var tile in _tiles.Values)
            {
                _destroyer.Destroy(tile);
            }

            _tiles.Clear();
        }

        private void FindFlats(Tilemap decor)
        {
            var bounds = decor.cellBounds;
            var block = new BoundsInt(new Vector3Int(bounds.xMin, bounds.yMin, 0), new Vector3Int(bounds.size.x, bounds.size.y, 1));
            int cellCount = block.size.x * block.size.y;
            if (cellCount == 0)
            {
                return;
            }

            if (_decor.Length < cellCount)
            {
                _decor = new TileBase?[cellCount];
            }

            decor.GetTilesBlockNonAlloc(block, _decor);
            for (int i = 0; i < cellCount; i++)
            {
                // The field is unset on most tiles: Unity's null check only where it isn't.
                if (_decor[i] is MapTile { Flat: not null } tile && tile.Flat != null)
                {
                    var cell = new Vector3Int(block.xMin + i % block.size.x, block.yMin + i / block.size.x, 0);
                    _cells.Add(cell);
                    _flats.Add(TileOf(tile.Flat));
                    if (tile.sprite == tile.Flat)
                    {
                        _lying.Add(cell);
                    }
                }
            }

            // The tiles are assets; no reason to keep them referenced.
            Array.Clear(_decor, 0, cellCount);
        }

        private Tile TileOf(Sprite flat)
        {
            if (!_tiles.TryGetValue(flat, out var tile))
            {
                tile = ScriptableObject.CreateInstance<Tile>();
                tile.name = flat.name;
                tile.sprite = flat;
                tile.colliderType = Tile.ColliderType.None;
                _tiles.Add(flat, tile);
            }

            return tile;
        }

        private Tilemap CreateLayer(LocationMap map)
        {
            var layerObject = new GameObject(ObjectName);
            layerObject.transform.SetParent(map.Decor.transform.parent, false);
            var layer = layerObject.AddComponent<Tilemap>();
            layer.tileAnchor = map.Decor.tileAnchor;
            var renderer = layerObject.AddComponent<TilemapRenderer>();
            renderer.mode = TilemapRenderer.Mode.Chunk;
            renderer.sortingLayerName = _config.GroundLayer;
            renderer.sortingOrder = _config.FlatOrder;
            if (map.Ground.TryGetComponent<TilemapRenderer>(out var ground))
            {
                renderer.sharedMaterial = ground.sharedMaterial;
            }

            return layer;
        }
    }
}
