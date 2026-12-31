using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>On a location: since when no group is in it. FreezeLocationsSystem alone writes it.</summary>
    public struct LocationRest : IComponentData
    {
        /// <summary>The first tick without a group; 0 while one is there, and before the first one came.</summary>
        public uint LeftTick;
        /// <summary>The tick it froze in, the last time; 0 for one that starts a new world frozen.</summary>
        public uint FrozenTick;
    }

    /// <summary>
    /// On a location, enabled while it stands still: its enemies, ground items and projectiles are Disabled, and no enemy spawns.
    /// Its walls, NPCs and passages stay as they are.
    /// </summary>
    public struct Frozen : IComponentData, IEnableableComponent
    {
    }
}
