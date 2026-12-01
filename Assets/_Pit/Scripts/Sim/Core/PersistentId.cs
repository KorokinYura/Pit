using Unity.Entities;

namespace Pit.Sim.Core
{
    /// <summary>Stable id for saves, UI and deterministic ordering. An Entity is not stable across sessions.</summary>
    public struct PersistentId : IComponentData
    {
        public ulong Value;
    }

    /// <summary>Singleton that hands out PersistentId values. The first value is 1; 0 means "none".</summary>
    public struct PersistentIdAllocator : IComponentData
    {
        public ulong NextValue;

        public ulong Allocate()
        {
            return NextValue++;
        }
    }
}
