using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Commands
{
    /// <summary>
    /// Item commands from the inventory, equipment and stash windows; invalid ones come back as CommandRejectedEvents. Each
    /// command names the item the player saw in the slot it points at; a slot that holds another item by then is rejected.
    /// </summary>
    public interface IItemCommandSender
    {
        /// <summary>
        /// Moves or merges a stack, or swaps two inside one container; <paramref name="toSlot"/> -1 picks a slot
        /// automatically, <paramref name="count"/> 0 moves the whole stack.
        /// </summary>
        void MoveItem(ItemContainerRef from, int fromSlot, ContentId itemId, ItemContainerRef to, int toSlot, int count);

        void SetLock(ItemContainerRef container, int slot, ContentId itemId, bool isLocked);

        /// <summary>The quick unload button: moves the character's unlocked inventory items to the stash.</summary>
        void Unload(Entity character);

        /// <summary>
        /// One enhancement attempt: the scroll in the scroll slot is used on the item. The two are in one place: both the
        /// character's own (inventory or equipment), anywhere, or both the stash's. The latter names no character, so the
        /// simulation always accepts it: offering it only in the hub is the stash window's job. <paramref name="instance"/>
        /// is the instance of the item the player saw (Entity.Null for a fresh one), since a failed normal scroll
        /// destroys it.
        /// </summary>
        void EnhanceItem(ItemContainerRef container, int slot, ContentId itemId, Entity instance, ItemContainerRef scrollContainer, int scrollSlot, ContentId scrollItemId);

        /// <summary>Dismantles the stash item into crystals; <paramref name="itemId"/> is the item the player saw there.</summary>
        void DismantleItem(int stashSlot, ContentId itemId);
    }
}
