using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.Commands
{
    public sealed class ItemCommandSender : IItemCommandSender
    {
        private readonly SimRequestWriter _writer;

        public ItemCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void MoveItem(ItemContainerRef from, int fromSlot, ContentId itemId, ItemContainerRef to, int toSlot, int count)
        {
            _writer.Write(new MoveItemRequest { From = from, FromSlot = fromSlot, ItemId = itemId, To = to, ToSlot = toSlot, Count = count });
        }

        public void SetLock(ItemContainerRef container, int slot, ContentId itemId, bool isLocked)
        {
            _writer.Write(new SetItemLockRequest { Container = container, Slot = slot, ItemId = itemId, IsLocked = isLocked });
        }

        public void Unload(Entity character)
        {
            _writer.Write(new UnloadInventoryRequest { Character = character });
        }

        public void EnhanceItem(ItemContainerRef container, int slot, ContentId itemId, Entity instance, ItemContainerRef scrollContainer, int scrollSlot, ContentId scrollItemId)
        {
            _writer.Write(new EnhanceItemRequest { Container = container, Slot = slot, ItemId = itemId, Instance = instance, ScrollContainer = scrollContainer, ScrollSlot = scrollSlot, ScrollItemId = scrollItemId });
        }

        public void DismantleItem(int stashSlot, ContentId itemId)
        {
            _writer.Write(new DismantleItemRequest { Slot = stashSlot, ItemId = itemId });
        }
    }
}
