using Unity.Entities;

namespace Pit.Sim.Locations
{
    /// <summary>
    /// On every boss location and no other, enabled while a group has it for itself. Begun by BossRuns, ended by BossRunSystem, which
    /// empties the location, so that it serves the next entry.
    /// </summary>
    public struct BossRun : IComponentData, IEnableableComponent
    {
        /// <summary>The <see cref="ReturnIndex"/> of a group that came from the hub.</summary>
        public const int FromHub = -1;

        public Entity Group;
        /// <summary>The registry index of the location the group came from, or <see cref="FromHub"/>.</summary>
        public int ReturnIndex;
        /// <summary>The tick the run ends in; 0: nothing has ended it yet.</summary>
        public uint EndTick;
    }
}
