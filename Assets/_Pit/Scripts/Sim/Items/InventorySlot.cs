using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// One inventory slot. A character's buffer holds SimConfig.InventorySlotCount entries plus the InventorySlotBonus of
    /// its known passive skills; the shared stash's buffer grows as needed (see ItemContainers).
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct InventorySlot : IBufferElementData
    {
        public ContentId ItemId;
        public int Count;
        /// <summary>The upgraded item's instance entity; Entity.Null for stacks and fresh equipment.</summary>
        public Entity Instance;
        /// <summary>The player's lock: unloading skips the slot.</summary>
        public bool IsLocked;

        public bool IsEmpty => ItemId.IsNone;
    }
}
