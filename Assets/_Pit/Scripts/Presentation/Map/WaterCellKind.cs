namespace Pit.Presentation.Map
{
    /// <summary>What a cell of the drawn map is to the water.</summary>
    internal enum WaterCellKind : byte
    {
        /// <summary>No water touches it: no shore ever reaches into it.</summary>
        Dry = 0,

        /// <summary>Dry ground that touches water, also at a corner: the shore may fray into it, and the bank lies there.</summary>
        Bank = 10,

        /// <summary>Water under a bridge or a jetty: planks are seen there.</summary>
        Covered = 20,

        Deep = 25,

        Shallow = 30,
    }
}
