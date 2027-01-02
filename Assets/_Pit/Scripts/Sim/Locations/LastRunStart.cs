using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// The tick in which a group last went into a boss location (singleton, never saved), written by BossRuns: kept state, not a
    /// one-tick event, so a frame that runs several ticks still finds it. The game is saved as soon as it changes (SaveSession):
    /// the key is spent whatever happens next.
    /// </summary>
    public struct LastRunStart : IComponentData
    {
        /// <summary>0 before the first entry.</summary>
        public uint Tick;
    }
}
