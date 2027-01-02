using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Locations
{
    /// <summary>A live location. Its content positions are local; world = <see cref="Origin"/> + local.</summary>
    public struct Location : IComponentData
    {
        public ContentId DefinitionId;
        /// <summary>Registry index, also the <see cref="LocationId"/> of everything in this location.</summary>
        public int Index;
        /// <summary>Index into ContentBlob.Locations.</summary>
        public int ContentIndex;
        public float2 Origin;
    }

    /// <summary>Which location an entity belongs to. Shared, so chunks are split by location.</summary>
    public struct LocationId : ISharedComponentData
    {
        public int Index;
    }

    /// <summary>
    /// Runtime state of one enemy of a spawn zone: one slot per enemy of every zone of the location, zones in
    /// LocationBlob.SpawnZones order, a zone's slots side by side.
    /// </summary>
    public struct SpawnSlotState : IBufferElementData
    {
        /// <summary>The <see cref="RespawnTick"/> of a slot that waits for ever: a boss location's, but for the entry of a run.</summary>
        public const uint Never = uint.MaxValue;

        /// <summary>Index into LocationBlob.SpawnZones.</summary>
        public int Zone;
        /// <summary>The slot's living enemy; a slot whose enemy no longer exists is free.</summary>
        public Entity AliveEnemy;
        /// <summary>The zone cell its enemy spawned on (its home); held only while that enemy lives.</summary>
        public int2 Cell;
        /// <summary>A free slot spawns from this tick on.</summary>
        public uint RespawnTick;
    }
}
