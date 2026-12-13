using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    /// <summary>
    /// One equipment slot of a character. The buffer holds one element per <see cref="EquipmentLayout"/> entry, so the
    /// element index is the slot index; two slots may share a kind (rings, earrings).
    /// </summary>
    [InternalBufferCapacity(0)]
    public struct EquipmentSlot : IBufferElementData
    {
        public EquipmentSlotKind Kind;
        public ContentId ItemId;
        /// <summary>The upgraded item's instance entity; Entity.Null for a fresh copy of its template.</summary>
        public Entity Instance;
        /// <summary>The worn item's lock; it moves with the item between equipment and inventories.</summary>
        public bool IsLocked;

        public bool IsEmpty => ItemId.IsNone;
    }

    /// <summary>
    /// Enabled by anything that changes a character's permanent stat sources (its equipment, an equipped item's
    /// upgrades); ApplyPermanentStatsSystem rebuilds those modifiers and disables it.
    /// </summary>
    public struct PermanentStatsChanged : IComponentData, IEnableableComponent
    {
    }
}
