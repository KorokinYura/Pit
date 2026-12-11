using Pit.Sim.Content;
using Unity.Entities;

namespace Pit.Sim.Items
{
    // Each request lives on its own entity and is destroyed by the system that handles it.

    // A request that points at a slot also names the item the player saw there (ItemId): commands earlier in the same
    // tick may have refilled that slot, and a slot holding another item is rejected (guidelines 4.7).

    /// <summary>
    /// Moves a stack between slots of any containers (drag and drop, equip, unequip). ToSlot -1 picks a slot
    /// automatically; Count 0 moves the whole stack.
    /// </summary>
    public struct MoveItemRequest : IComponentData
    {
        public ItemContainerRef From;
        public int FromSlot;
        public ContentId ItemId;
        public ItemContainerRef To;
        public int ToSlot;
        public int Count;
    }

    /// <summary>Locks or unlocks a slot of an inventory (a character's or the stash); allowed anywhere.</summary>
    public struct SetItemLockRequest : IComponentData
    {
        public ItemContainerRef Container;
        public int Slot;
        public ContentId ItemId;
        public bool IsLocked;
    }

    /// <summary>The quick unload button: every unlocked inventory item of the character goes to the stash.</summary>
    public struct UnloadInventoryRequest : IComponentData
    {
        public Entity Character;
    }

    /// <summary>
    /// One enhancement attempt with a scroll: both containers the stash, or both one character's. A failed normal scroll
    /// destroys the item, so the request also names the exact copy the player saw: its Instance, Entity.Null for a fresh item.
    /// </summary>
    public struct EnhanceItemRequest : IComponentData
    {
        public ItemContainerRef Container;
        public int Slot;
        public ContentId ItemId;
        public Entity Instance;
        public ItemContainerRef ScrollContainer;
        public int ScrollSlot;
        public ContentId ScrollItemId;
    }

    /// <summary>
    /// Breaks the item in a stash slot into crystals for the stash (only the stash: Yura). ItemId is the item the player
    /// saw there, so a slot refilled earlier in the same tick isn't dismantled by mistake.
    /// </summary>
    public struct DismantleItemRequest : IComponentData
    {
        public int Slot;
        public ContentId ItemId;
    }
}
