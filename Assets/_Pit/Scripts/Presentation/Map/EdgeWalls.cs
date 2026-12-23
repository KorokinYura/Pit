using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Tilemaps;

namespace Pit.Presentation.Map
{
    /// <summary>
    /// The walls a hall's map ends with, drawn onto the drawn copy of it: each side's <see cref="MapEdgeAsset.Row"/> on the
    /// first cells past the map and its <see cref="MapEdgeAsset.Corner"/> on the corner cell at its clockwise end. They get a
    /// tilemap of their own beside the drawn Walls, rendered as those are, so a wall sorts against units by the cell it stands
    /// on, but the prop index doesn't read it: a wall never fades and the pointer never finds it.
    /// </summary>
    public sealed class EdgeWalls
    {
        private const string LayerName = "EdgeWalls";

        // Gathered side by side and set at once.
        private readonly List<Vector3Int> _cells = new List<Vector3Int>();
        private readonly List<TileBase> _tiles = new List<TileBase>();

        /// <summary>Draws the walls of a map of this size; no object without any.</summary>
        public void Draw(LocationMap map, LocationEdges edges, int2 size)
        {
            _cells.Clear();
            _tiles.Clear();
            // Each side from its cell 0 along the map's x or y, and the corner its clockwise end meets.
            Gather(edges.TopLeft, new int2(0, size.y), new int2(1, 0), size.x, size);
            Gather(edges.TopRight, new int2(size.x, 0), new int2(0, 1), size.y, new int2(size.x, -1));
            Gather(edges.BottomRight, new int2(0, -1), new int2(1, 0), size.x, -1);
            Gather(edges.BottomLeft, new int2(-1, 0), new int2(0, 1), size.y, new int2(-1, size.y));
            if (_cells.Count > 0)
            {
                CreateLayer(map).SetTiles(_cells.ToArray(), _tiles.ToArray());
            }

            // The tiles are assets; no reason to keep them referenced.
            _tiles.Clear();
        }

        private void Gather(MapEdgeAsset? edge, int2 first, int2 step, int length, int2 corner)
        {
            if (edge == null)
            {
                return;
            }

            for (int i = 0; i < length && edge.Row.Count > 0; i++)
            {
                Add(first + i * step, edge.Row[i % edge.Row.Count]);
            }

            if (edge.Corner != null)
            {
                Add(corner, edge.Corner);
            }
        }

        private void Add(int2 cell, MapTile tile)
        {
            _cells.Add(new Vector3Int(cell.x, cell.y, 0));
            _tiles.Add(tile);
        }

        private Tilemap CreateLayer(LocationMap map)
        {
            var layerObject = new GameObject(LayerName);
            layerObject.transform.SetParent(map.transform, false);
            var layer = layerObject.AddComponent<Tilemap>();
            layer.tileAnchor = map.Walls.tileAnchor;
            var renderer = layerObject.AddComponent<TilemapRenderer>();
            if (map.Walls.TryGetComponent<TilemapRenderer>(out var walls))
            {
                renderer.sharedMaterial = walls.sharedMaterial;
                renderer.sortingLayerID = walls.sortingLayerID;
                renderer.sortingOrder = walls.sortingOrder;
                renderer.mode = walls.mode;
                renderer.sortOrder = walls.sortOrder;
            }

            return layer;
        }
    }
}
