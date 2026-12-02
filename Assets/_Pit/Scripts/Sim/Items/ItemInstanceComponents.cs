using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// An item with upgrades of its own: a slot's Instance points at it. Created only on the first upgrade, so a fresh
    /// item is just a template id. Each upgrade kind is a component of its own on this entity.
    /// </summary>
    public struct ItemInstance : IComponentData
    {
        public ContentId ItemId;
    }

    /// <summary>The scroll enhancement level of an item instance.</summary>
    public struct Enhancement : IComponentData
    {
        public int Level;
    }

    /// <summary>
    /// On an instance created by a command buffer: the slot that should point at it. AttachItemInstanceSystem links it
    /// once the entity is real, or destroys it when the slot no longer holds that fresh item.
    /// </summary>
    public struct PendingItemInstance : IComponentData
    {
        public ItemContainerRef Container;
        public int Slot;
    }
}
