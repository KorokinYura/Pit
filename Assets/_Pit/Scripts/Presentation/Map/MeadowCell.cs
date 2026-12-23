using UnityEngine;

namespace Pit.Presentation.Map
{
    /// <summary>What a cell in or around a meadow is to its clumps, and the tint of what stands on it.</summary>
    internal struct MeadowCell
    {
        public MeadowCellKind Kind;
        public Color32 Tint;
    }

    internal enum MeadowCellKind : byte
    {
        /// <summary>Not of the meadow, but its frayed edge may stand there.</summary>
        Open = 0,

        /// <summary>Not of the meadow, and no clump stands there: a road, another meadow, off the map.</summary>
        Barred = 10,

        /// <summary>Something that blocks stands there: no clump does, and the grass around it is no lower for it.</summary>
        Blocked = 20,

        /// <summary>Of the meadow: its lower or only kind.</summary>
        Low = 30,

        /// <summary>Of the meadow: its higher kind.</summary>
        High = 40,
    }
}
