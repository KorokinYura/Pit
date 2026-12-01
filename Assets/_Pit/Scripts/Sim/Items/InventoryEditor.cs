using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Adds items to a slot inventory. Existing stacks of the item are topped up first (ascending slot order,
    /// up to MaxStack), then empty slots are filled in ascending order. A full inventory still tops up stacks.
    /// </summary>
    public struct InventoryEditor
    {
        private DynamicBuffer<InventorySlot> _slots;
        private readonly BlobAssetReference<ContentBlob> _content;

        public InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content)
        {
            _slots = slots;
            _content = content;
        }

        /// <summary>Adds up to <paramref name="count"/> items and returns how many were added.</summary>
        public int TryAdd(ContentId itemId, int count)
        {
            int maxStack = MaxStackOf(itemId);
            if (maxStack <= 0 || count <= 0)
            {
                return 0;
            }

            int remaining = count;
            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                var slot = _slots[i];
                if (slot.ItemId != itemId || slot.Count >= maxStack)
                {
                    continue;
                }

                int added = math.min(remaining, maxStack - slot.Count);
                slot.Count += added;
                _slots[i] = slot;
                remaining -= added;
            }

            for (int i = 0; i < _slots.Length && remaining > 0; i++)
            {
                if (!_slots[i].IsEmpty)
                {
                    continue;
                }

                int added = math.min(remaining, maxStack);
                _slots[i] = new InventorySlot { ItemId = itemId, Count = added };
                remaining -= added;
            }

            return count - remaining;
        }

        public bool CanAcceptAny(ContentId itemId)
        {
            int maxStack = MaxStackOf(itemId);
            if (maxStack <= 0)
            {
                return false;
            }

            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.IsEmpty || (slot.ItemId == itemId && slot.Count < maxStack))
                {
                    return true;
                }
            }

            return false;
        }

        public int CountOf(ContentId itemId)
        {
            int total = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].ItemId == itemId)
                {
                    total += _slots[i].Count;
                }
            }

            return total;
        }

        /// <summary>The item's stack limit, or 0 for an item missing from content.</summary>
        private int MaxStackOf(ContentId itemId)
        {
            int index = _content.Value.FindItem(itemId);
            return index < 0 ? 0 : _content.Value.Items[index].MaxStack;
        }
    }
}
