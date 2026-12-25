using System;
using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;
using UnityEngine.Tilemaps;

namespace Pit.Authoring
{
    /// <summary>
    /// Reads a painted location map at bake time. Its size is (max x + 1, max y + 1) over the ground tiles; a cell inside
    /// it is blocked when it has no ground tile, has a wall tile or its ground is deep water (<see cref="MapTile.Water"/>, on
    /// ground tiles only). A blocked cell is low, so that shots fly over it, under a low wall tile (<see cref="MapTile.IsLow"/>, on wall
    /// tiles only) and on deep water with nothing on it. Every painted tile must be a <see cref="MapTile"/> of
    /// its tilemap's layer, and every wall, decor or zone tile must stand on a ground tile; otherwise the map is rejected,
    /// naming the location, the cell, the tile and the tilemap. A zone's cells are the walkable cells painted with its
    /// tile on the Zones tilemap (a zone tile under a wall or on deep water is skipped); every painted zone tile must be one of the
    /// location's zone tiles, and each of those needs a walkable cell. A walk spot (a Zones tile with
    /// <see cref="MapTile.IsWalkSpot"/>) is no zone: it is left out of the zones and must stand on a walkable cell. Walk
    /// spots and tiles of a building with a window (<see cref="MapTile.Building"/>) belong only on the hub's map; plain
    /// buildings may stand anywhere. A map holds at most one building of each kind (its tiles touching), each of its strips
    /// (a kind and a sprite) has a lit copy (<see cref="MapTile.HoverSprite"/>), and no tile without a kind has one. Tiles are read with GetTile over each tilemap's
    /// cell bounds, without compressing them, so a prefab asset is never modified. A map without ground tiles is rejected.
    /// </summary>
    public sealed class MapReader
    {
        /// <param name="zoneTiles">The tiles of the location's zones, one per zone: not null and distinct (ContentAssetConverter checks both); the result has their cells.</param>
        /// <param name="isHub">Whether the map is the hub's: only it may hold walk spots and tiles of a building with a window.</param>
        public MapCells Read(LocationMap map, string locationKey, IReadOnlyCollection<MapTile> zoneTiles, bool isHub)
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
            if (!isHub)
            {
                RefuseHubTiles(MapLayer.Walls, walls, locationKey);
                RefuseHubTiles(MapLayer.Decor, decor, locationKey);
                RefuseHubTiles(MapLayer.Zones, zones, locationKey);
            }

            RequireLitCopies(MapLayer.Walls, walls, locationKey);
            RequireLitCopies(MapLayer.Decor, decor, locationKey);
            RequireLitCopies(MapLayer.Zones, zones, locationKey);
            RequireOneBuildingPerKind(walls, locationKey);

            var isLow = new bool[isWalkable.Length];
            foreach (var (cell, tile) in ground)
            {
                if (tile.Water == WaterDepth.Deep)
                {
                    isWalkable[cell.y * size.x + cell.x] = false;
                    isLow[cell.y * size.x + cell.x] = true;
                }
            }

            // After the water: what stands in it says whether shots fly over the cell.
            foreach (var (cell, tile) in walls)
            {
                isWalkable[cell.y * size.x + cell.x] = false;
                isLow[cell.y * size.x + cell.x] = tile.IsLow;
            }

            var spawnZones = new List<(int2 Cell, MapTile Tile)>(zones.Count);
            foreach (var (cell, tile) in zones)
            {
                if (!tile.IsWalkSpot)
                {
                    spawnZones.Add((cell, tile));
                }
                else if (!isWalkable[cell.y * size.x + cell.x])
                {
                    throw new ArgumentException($"Location '{locationKey}' has walk spot '{tile.name}' at cell ({cell.x}, {cell.y}) of its Zones tilemap on a blocked cell; move it onto ground without walls or deep water.");
                }
            }

            var blocked = new List<int2>();
            var low = new List<int2>();
            for (int y = 0; y < size.y; y++)
            {
                for (int x = 0; x < size.x; x++)
                {
                    if (!isWalkable[y * size.x + x])
                    {
                        blocked.Add(new int2(x, y));
                    }

                    if (isLow[y * size.x + x])
                    {
                        low.Add(new int2(x, y));
                    }
                }
            }

            return new MapCells(size, blocked, low, ZoneCells(spawnZones, zoneTiles, isWalkable, size, locationKey));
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

                // A zone tile under a wall or on deep water is skipped, so a zone can be painted over a grove or a pond in one stroke.
                if (isWalkable[cell.y * size.x + cell.x])
                {
                    cells.Add(cell);
                }
            }

            foreach (var (tile, cells) in cellsByTile)
            {
                if (cells.Count == 0)
                {
                    throw new ArgumentException($"Location '{locationKey}' has a spawn zone with '{tile.name}', but no walkable cell of its Zones tilemap has that tile; paint the zone on ground without walls or deep water.");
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

                if (mapTile.Water != WaterDepth.None && layer != MapLayer.Ground)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({position.x}, {position.y}) of its {layer} tilemap, which is {mapTile.Water} water; only a ground tile may be water.");
                }

                if (mapTile.IsLow && layer != MapLayer.Walls)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({position.x}, {position.y}) of its {layer} tilemap, which is marked low; only a wall tile blocks, so only one may be low.");
                }

                cells.Add((new int2(position.x, position.y), mapTile));
            }

            return cells;
        }

        /// <summary>Refuses walk spots and tiles of a building with a window: only the hub's map holds them.</summary>
        private void RefuseHubTiles(MapLayer layer, List<(int2 Cell, MapTile Tile)> cells, string locationKey)
        {
            foreach (var (cell, tile) in cells)
            {
                if (tile.IsWalkSpot || tile.Building != BuildingKind.None)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({cell.x}, {cell.y}) of its {layer} tilemap; walk spots and the tiles of a building with a window belong only on the hub's map. Erase it, or use a plain building.");
                }
            }
        }

        /// <summary>
        /// A strip of a building with a window (a tile with a kind and a sprite) has its lit copy, and only such a strip has
        /// one: the hover lights every strip of its building, and a lit copy elsewhere would never be drawn.
        /// </summary>
        private void RequireLitCopies(MapLayer layer, List<(int2 Cell, MapTile Tile)> cells, string locationKey)
        {
            foreach (var (cell, tile) in cells)
            {
                bool hasKind = tile.Building != BuildingKind.None;
                if (hasKind && tile.sprite != null && tile.HoverSprite == null)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({cell.x}, {cell.y}) of its {layer} tilemap, a strip of the {tile.Building} with no HoverSprite; give it its lit copy.");
                }

                if (!hasKind && tile.HoverSprite != null)
                {
                    throw new ArgumentException($"Location '{locationKey}' has '{tile.name}' at cell ({cell.x}, {cell.y}) of its {layer} tilemap with a HoverSprite but no Building kind; only a building with a window lights up.");
                }
            }
        }

        /// <summary>
        /// The tiles of one kind (strips and blocks) touch, side by side, as one building: a second building of a kind would
        /// light up and open with the first.
        /// </summary>
        private void RequireOneBuildingPerKind(List<(int2 Cell, MapTile Tile)> walls, string locationKey)
        {
            var kinds = new Dictionary<int2, BuildingKind>();
            foreach (var (cell, tile) in walls)
            {
                if (tile.Building != BuildingKind.None)
                {
                    kinds[cell] = tile.Building;
                }
            }

            var reached = new HashSet<int2>();
            var built = new HashSet<BuildingKind>();
            var open = new Stack<int2>();
            foreach (var (cell, tile) in walls)
            {
                if (tile.Building == BuildingKind.None || reached.Contains(cell))
                {
                    continue;
                }

                if (!built.Add(tile.Building))
                {
                    throw new ArgumentException($"Location '{locationKey}' has a second {tile.Building} at cell ({cell.x}, {cell.y}) of its Walls tilemap ('{tile.name}'); the hub has one building of each kind with a window. Erase one.");
                }

                reached.Add(cell);
                open.Push(cell);
                while (open.Count > 0)
                {
                    var from = open.Pop();
                    foreach (var step in new[] { new int2(1, 0), new int2(-1, 0), new int2(0, 1), new int2(0, -1) })
                    {
                        var next = from + step;
                        if (kinds.TryGetValue(next, out var kind) && kind == tile.Building && reached.Add(next))
                        {
                            open.Push(next);
                        }
                    }
                }
            }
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
