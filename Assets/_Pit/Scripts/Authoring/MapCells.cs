using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;

namespace Pit.Authoring
{
    /// <summary>
    /// A painted map as the nav grid and the spawn zones need it: its size, its blocked cells row by row (y, then x), those of
    /// them that shots fly over (deep water, a fence), in the same order, and each zone tile's walkable cells (sorted by y, then x).
    /// </summary>
    public readonly struct MapCells
    {
        public readonly int2 Size;
        public readonly IReadOnlyList<int2> BlockedCells;
        public readonly IReadOnlyList<int2> LowCells;
        public readonly Dictionary<MapTile, List<int2>> ZoneCells;

        public MapCells(int2 size, IReadOnlyList<int2> blockedCells, IReadOnlyList<int2> lowCells, Dictionary<MapTile, List<int2>> zoneCells)
        {
            Size = size;
            BlockedCells = blockedCells;
            LowCells = lowCells;
            ZoneCells = zoneCells;
        }
    }
}
