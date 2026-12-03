using Pit.Sim.Content;
using Pit.Sim.Items;
using Unity.Entities;

namespace Pit.App
{
    public sealed class ItemCommandSender : IItemCommandSender
    {
        private readonly SimRequestWriter _writer;

        public ItemCommandSender(SimRequestWriter writer)
        {
            _writer = writer;
        }

        public void MoveItem(ItemContainerRef from, int fromSlot, ItemContainerRef to, int toSlot, int count)
        {
            _writer.Write(new MoveItemRequest { From = from, FromSlot = fromSlot, To = to, ToSlot = toSlot, Count = count });
        }

        public void SetLock(ItemContainerRef container, int slot, bool isLocked)
        {
            _writer.Write(new SetItemLockRequest { Container = container, Slot = slot, IsLocked = isLocked });
        }

        public void Unload(Entity character)
        {
            _writer.Write(new UnloadInventoryRequest { Character = character });
        }

        public void EnhanceItem(ItemContainerRef container, int slot, ItemContainerRef scrollContainer, int scrollSlot)
        {
            _writer.Write(new EnhanceItemRequest { Container = container, Slot = slot, ScrollContainer = scrollContainer, ScrollSlot = scrollSlot });
        }

        public void DismantleItem(int stashSlot, ContentId itemId)
        {
            _writer.Write(new DismantleItemRequest { Slot = stashSlot, ItemId = itemId });
        }
    }
}
