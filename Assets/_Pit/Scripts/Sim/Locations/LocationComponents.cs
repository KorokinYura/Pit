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

    /// <summary>Runtime state of one spawn point; same order as LocationBlob.SpawnPoints.</summary>
    public struct SpawnPointState : IBufferElementData
    {
        public Entity AliveEnemy;
        public uint RespawnTick;
    }
}
