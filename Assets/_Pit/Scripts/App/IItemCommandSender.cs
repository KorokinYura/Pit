using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.App
{
    /// <summary>Item commands from the inventory, equipment and stash windows; invalid ones come back as CommandRejectedEvents.</summary>
    public interface IItemCommandSender
    {
        /// <summary>
        /// Moves or merges a stack, or swaps two inside one container; <paramref name="toSlot"/> -1 picks a slot
        /// automatically, <paramref name="count"/> 0 moves the whole stack.
        /// </summary>
        void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count);

        void SetLock(ItemContainerRef container, int slot, bool isLocked);

        /// <summary>The quick unload button: moves the character's unlocked inventory items to the stash.</summary>
        void Unload(Entity character);

        /// <summary>One enhancement attempt: the scroll in the scroll slot is used on the item.</summary>
        void EnhanceItem(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot);

        /// <summary>Dismantles the stash item into crystals; <paramref name="itemId"/> is the item the player saw there.</summary>
        void DismantleItem(int stashSlot, ContentId itemId);
    }
}
