using Unity.Entities;

namespace Pit.Sim.Items
{
    // Each request lives on its own entity and is destroyed by the system that handles it.

    /// <summary>
    /// Moves a stack between slots of any containers (drag and drop, equip, unequip). ToSlot -1 picks a slot
    /// automatically; Count 0 moves the whole stack.
    /// </summary>
    public struct MoveItemRequest : IComponentData
    {
        public ItemContainerRef From;
        public int FromSlot;
        public ItemContainerRef To;
        public int ToSlot;
        public int Count;
    }
}
