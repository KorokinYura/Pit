using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine.Tilemaps;

namespace Pit.Authoring
{
    /// <summary>
    /// Reads a painted location map at bake time. Its size is (max x + 1, max y + 1) over the ground tiles; a cell inside
    /// it is blocked when it has no ground tile or has a wall tile. Tiles are read with HasTile over each tilemap's
    /// cell bounds, without compressing them, so a prefab asset is never modified. A map without ground tiles is rejected.
    /// </summary>
    public sealed class MapReader
    {
        public MapCells Read(LocationMap map, string locationKey)
        {
            if (map.Ground == null || map.Walls == null)
            {
                throw new ArgumentException($"The map of location '{locationKey}' needs both its Ground and Walls tilemaps set.", nameof(map));
            }

            var ground = PaintedCells(map.Ground, locationKey);
            var walls = PaintedCells(map.Walls, locationKey);

            var size = int2.zero;
            foreach (var cell in ground)
            {
                size = math.max(size, cell + 1);
            }

            if (ground.Count == 0)
            {
                throw new ArgumentException($"The map of location '{locationKey}' has no ground tiles; paint the walkable area on its Ground tilemap.", nameof(map));
            }

            var isWalkable = new bool[size.x * size.y];
            foreach (var cell in ground)
            {
                isWalkable[cell.y * size.x + cell.x] = true;
            }

            foreach (var cell in walls)
            {
                if (cell.x >= size.x || cell.y >= size.y)
                {
                    throw new ArgumentException($"Location '{locationKey}' has a wall at {cell}, outside its ground of size {size}.", nameof(map));
                }

                isWalkable[cell.y * size.x + cell.x] = false;
            }

            var blocked = new List<int2>();
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    if (!isWalkable[y * size.x + x])
                    {
                        blocked.Add(new int2(x, y));
                    }
                }
            }

            return new MapCells(size, blocked);
        }

        private List<int2> PaintedCells(Tilemap tilemap, string locationKey)
        {
            var cells = new List<int2>();
            foreach (var position in tilemap.cellBounds.allPositionsWithin)
            {
                if (!tilemap.HasTile(position))
                {
                    continue;
                }

                if (position.x < 0 || position.y < 0)
                {
                    throw new ArgumentException($"Location '{locationKey}' has a tile at cell ({position.x}, {position.y}) of '{tilemap.name}'; map cells start at (0, 0).");
                }

                cells.Add(new int2(position.x, position.y));
            }

            return cells;
        }
    }
}
