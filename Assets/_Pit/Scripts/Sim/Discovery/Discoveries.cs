using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Discovery
{
    /// <summary>
    /// Singleton tag of the entity whose MetEnemy, FoundDrop and FoundItem buffers list what the player has discovered, for
    /// good (docs/design/wiki.md). PlayerStateBootstrapSystem makes them empty.
    /// </summary>
    public struct Discoveries : IComponentData
    {
    }

    /// <summary>An enemy type that fought the player's characters; no order, none twice, never a Dummy.</summary>
    [InternalBufferCapacity(0)]
    public struct MetEnemy : IBufferElementData
    {
        public ContentId EnemyId;
        /// <summary>The kills credited to the player (KillCredit), all characters together.</summary>
        public int Kills;
    }

    /// <summary>An item that dropped from an enemy type by a credited kill, picked up or not; no order, none twice.</summary>
    [InternalBufferCapacity(0)]
    public struct FoundDrop : IBufferElementData
    {
        public ContentId EnemyId;
        public ContentId ItemId;
    }

    /// <summary>An item that a bag, the equipment or the stash has held, or that is a FoundDrop; no order, none twice.</summary>
    [InternalBufferCapacity(0)]
    public struct FoundItem : IBufferElementData
    {
        public ContentId ItemId;
    }
}
