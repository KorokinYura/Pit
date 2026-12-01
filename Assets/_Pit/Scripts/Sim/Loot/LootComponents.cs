using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Loot
{
    /// <summary>
    /// A stack of items lying in a location. The entity also has LocationId, LocalTransform and PersistentId; it has no
    /// collider, so it blocks nobody.
    /// </summary>
    public struct GroundItem : IComponentData
    {
        public ContentId ItemId;
        public int Count;
        public uint DespawnTick;
    }
}
