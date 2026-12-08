using System.Collections.Generic;
using Pit.ContentAssets;
using Unity.Mathematics;

namespace Pit.Authoring
{
    /// <summary>A painted map as the nav grid needs it: its size and its blocked cells, row by row (y, then x).</summary>
    public readonly struct MapCells
    {
        public readonly int2 Size;
        public readonly IReadOnlyList<int2> BlockedCells;
        public readonly Dictionary<MapTile, List<int2>> ZoneCells;

        public MapCells(int2 size, IReadOnlyList<int2> blockedCells, Dictionary<MapTile, List<int2>> zoneCells)
        {
            Size = size;
            BlockedCells = blockedCells;
            ZoneCells = zoneCells;
        }
    }
}
