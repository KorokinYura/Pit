using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine.Tilemaps;

namespace Pit.Authoring
{
    /// <summary>
    /// Reads a painted location map at bake time. Its size is (max x + 1, max y + 1) over the ground tiles; a cell inside
    /// it is blocked when it has no ground tile or has a wall tile. Every painted tile must be a <see cref="MapTile"/> of
    /// its tilemap's layer, and every wall, decor or zone tile must stand on a ground tile; otherwise the map is rejected,
    /// naming the location, the cell, the tile and the tilemap. A zone's cells are the walkable cells painted with its
    /// tile on the Zones tilemap (a zone tile under a wall is skipped); every painted zone tile must be one of the
    /// location's zone tiles, and each of those needs a walkable cell. Tiles are read with GetTile over each tilemap's
    /// cell bounds, without compressing them, so a prefab asset is never modified. A map without ground tiles is rejected.
    /// </summary>
    public sealed class MapReader
    {
        /// <param name="zoneTiles">The tiles of the location's zones, one per zone: not null and distinct (ContentAssetConverter checks both); the result has their cells.</param>
        public MapCells Read(LocationMap map, string locationKey, IReadOnlyCollection<MapTile> zoneTiles)
        {
            if (map.Ground == null || map.Walls == null || map.Decor == null || map.Zones == null)
            {
                throw new ArgumentException($"The map of location '{locationKey}' needs its Ground, Walls, Decor and Zones tilemaps set.", nameof(map));
            }

            var ground = PaintedCells(map.Ground, MapLayer.Ground, locationKey);
            var walls = PaintedCells(map.Walls, MapLayer.Walls, locationKey);
            var decor = PaintedCells(map.Decor, MapLayer.Decor, locationKey);
            var zones = PaintedCells(map.Zones, MapLayer.Zones, locationKey);

            if (ground.Count == 0)
            {
                throw new ArgumentException($"The map of location '{locationKey}' has no ground tiles; paint the walkable area on its Ground tilemap.", nameof(map));
            }

            var size = int2.zero;
            foreach (var (cell, _) in ground)
            {
                size = math.max(size, cell + 1);
            }

            var isWalkable = new bool[size.x * size.y];
            foreach (var (cell, _) in ground)
            {
                isWalkable[cell.y * size.x + cell.x] = true;
            }

            RequireGroundUnder(MapLayer.Decor, decor, isWalkable, size, locationKey);
            RequireGroundUnder(MapLayer.Walls, walls, isWalkable, size, locationKey);
            RequireGroundUnder(MapLayer.Zones, zones, isWalkable, size, locationKey);
            foreach (var (cell, _) in walls)
            {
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

            return new MapCells(size, blocked, ZoneCells(zones, zoneTiles, isWalkable, size, locationKey));
        }

        /// <summary>The walkable cells of each zone tile, in reading order (y, then x).</summary>
        private Dictionary<MapTile, List<int2>> ZoneCells(List<(int2 Cell, MapTile Tile)> zones, IReadOnlyCollection<MapTile> zoneTiles, bool[] isWalkable, int2 size, string locationKey)
        {
            var cellsByTile = new Dictionary<MapTile, List<int2>>();
            foreach (var tile in zoneTiles)
            {
                cellsByTile[tile] = new List<int2>();
            }

            foreach (var (cell, tile) in zones)
            {
                if (!cellsByTile.TryGetValue(tile, out var cells))
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({cell.x}, {cell.y}) of its Zones tilemap, but none of its spawn zones uses that tile; add a zone with it to the location asset or erase it.");
                }

                // A zone tile under a wall is skipped, so a zone can be painted over a grove in one stroke.
                if (isWalkable[cell.y * size.x + cell.x])
                {
                    cells.Add(cell);
                }
            }

            foreach (var (tile, cells) in cellsByTile)
            {
                if (cells.Count == 0)
                {
                    throw new ArgumentException($"Location '{locationKey}' has a spawn zone with '{tile.name}', but no walkable cell of its Zones tilemap has that tile; paint the zone on ground without walls.");
                }
            }

            return cellsByTile;
        }

        private List<(int2 Cell, MapTile Tile)> PaintedCells(Tilemap tilemap, MapLayer layer, string locationKey)
        {
            var cells = new List<(int2 Cell, MapTile Tile)>();
            foreach (var position in tilemap.cellBounds.allPositionsWithin)
            {
                var tile = tilemap.GetTile(position);
                if (tile == null)
                {
                    continue;
                }

                if (position.x < 0 || position.y < 0)
                {
                    throw new ArgumentException($"Location '{locationKey}' has a tile at cell ({position.x}, {position.y}) of '{tilemap.name}'; map cells start at (0, 0).");
                }

                if (tile is not MapTile mapTile)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({position.x}, {position.y}) of its {layer} tilemap, which is not a map tile; paint tiles from the Placeholders or Zones palette (or make the tile a MapTile).");
                }

                if (mapTile.Layer != layer)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({position.x}, {position.y}) of its {layer} tilemap; that tile belongs on {mapTile.Layer}.");
                }

                cells.Add((new int2(position.x, position.y), mapTile));
            }

            return cells;
        }

        private void RequireGroundUnder(MapLayer layer, List<(int2 Cell, MapTile Tile)> cells, bool[] hasGround, int2 size, string locationKey)
        {
            foreach (var (cell, tile) in cells)
            {
                if (cell.x >= size.x || cell.y >= size.y || !hasGround[cell.y * size.x + cell.x])
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({cell.x}, {cell.y}) of its {layer} tilemap with no ground tile under it; paint ground there too.");
                }
            }
        }
    }
}
