using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>One inventory slot. The buffer always holds exactly SimConfig.InventorySlotCount entries.</summary>
    [InternalBufferCapacity(0)]
    public struct InventorySlot : IBufferElementData
    {
        public ContentId ItemId;
        public int Count;

        public bool IsEmpty => ItemId.IsNone;
    }
}
