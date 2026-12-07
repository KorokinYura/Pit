using System.Collections.Generic;
using Unity.Mathematics;

namespace Pit.Authoring
{
    /// <summary>A painted map as the nav grid needs it: its size and its blocked cells, row by row (y, then x).</summary>
    public readonly struct MapCells
    {
        public readonly int2 Size;
        public readonly IReadOnlyList<int2> BlockedCells;

        public MapCells(int2 size, IReadOnlyList<int2> blockedCells)
        {
            Size = size;
            BlockedCells = blockedCells;
        }
    }
}
