using Pit.Sim.Content;
using Unity.Entities;
using Unity.Mathematics;

namespace Pit.Sim.Items
{
    /// <summary>
    /// Adds, places and removes items in a slot inventory. Stackable items top up existing stacks first (ascending slot
    /// order, up to MaxStack), then fill empty slots in ascending order; a full inventory still tops up stacks. An
    /// unlimited inventory (the shared stash) appends slots when the existing ones are full and trims trailing empty
    /// slots after removing, so filled slots never move.
    /// </summary>
    public struct InventoryEditor : IItemCounts
    {
        private DynamicBuffer<InventorySlot> _slots;
        private readonly BlobAssetReference<ContentBlob> _content;
        private readonly bool _isUnlimited;

        public InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content)
            : this(slots, content, false)
        {
        }

        public InventoryEditor(DynamicBuffer<InventorySlot> slots, BlobAssetReference<ContentBlob> content, bool isUnlimited)
        {
            _slots = slots;
            _content = content;
            _isUnlimited = isUnlimited;
        }

        /// <summary>Adds up to <paramref name="count"/> unlocked items and returns how many were added.</summary>
        public int TryAdd(ContentId itemId, int count)
        {
            return Add(itemId, count, false);
        }

        /// <summary>Like TryAdd; slots it fills from empty take <paramref name="isLocked"/>, topped-up stacks keep their own lock.</summary>
        public int TryAdd(ContentId itemId, int count, bool isLocked)
        {
            return Add(itemId, count, isLocked);
        }

        /// <summary>
        /// Puts a whole stack in, keeping its instance and lock, or changes nothing and returns false. An instanced or
        /// non-stackable stack takes the first empty slot; a stackable one is added like TryAdd, only when all of it fits.
        /// </summary>
        public bool TryPlace(in ItemStack stack)
        {
            int maxStack = MaxStackOf(stack.ItemId);
            if (maxStack <= 0 || stack.Count <= 0)
            {
                return false;
            }

            if (stack.Instance != Entity.Null || maxStack == 1)
            {
                if (stack.Count > maxStack)
                {
                    return false;
                }

                int slot = FindEmptySlot();
                if (slot < 0)
                {
                    return false;
                }

                _slots[slot] = new InventorySlot { ItemId = stack.ItemId, Count = stack.Count, Instance = stack.Instance, IsLocked = stack.IsLocked };
                return true;
            }

            if (CalculateCapacity(stack.ItemId) < stack.Count)
            {
                return false;
            }

            Add(stack.ItemId, stack.Count, stack.IsLocked);
            return true;
        }

        /// <summary>
        /// Removes up to <paramref name="count"/> items, taking from stacks in descending slot order so the first stacks
        /// stay full, and returns how many were removed. Emptied slots are cleared. Instanced slots are never touched:
        /// an upgraded item leaves only through a move of its own slot, so its instance entity is never lost.
        /// </summary>
        public int TryRemove(ContentId itemId, int count)
        {
            if (count <= 0)
            {
                return 0;
            }

            int remaining = count;
            for (int i = _slots.Length - 1; i >= 0 && remaining > 0; i--)
            {
                var slot = _slots[i];
                if (slot.ItemId != itemId || slot.Instance != Entity.Null)
                {
                    continue;
                }

                int removed = math.min(remaining, slot.Count);
                slot.Count -= removed;
                _slots[i] = slot.Count > 0 ? slot : default;
                remaining -= removed;
            }

            if (_isUnlimited)
            {
                TrimEmptyTail();
            }

            return count - remaining;
        }

        /// <summary>Appends empty slots after the existing ones, so filled slots keep their indices.</summary>
        public void AddSlots(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _slots.Add(default);
            }
        }

        /// <summary>
        /// How many more of the item fit: free room in its stacks plus MaxStack per empty slot; int.MaxValue when
        /// unlimited, 0 for an item missing from content.
        /// </summary>
        public int CalculateCapacity(ContentId itemId)
        {
            int maxStack = MaxStackOf(itemId);
            if (maxStack <= 0)
            {
                return 0;
            }

            if (_isUnlimited)
            {
                return int.MaxValue;
            }

            long capacity = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                var slot = _slots[i];
                if (slot.IsEmpty)
                {
                    capacity += maxStack;
                }
                else if (slot.ItemId == itemId && slot.Instance == Entity.Null)
                {
                    capacity += math.max(0, maxStack - slot.Count);
                }
            }

            return (int)math.min(capacity, int.MaxValue);
        }

        public bool CanAcceptAny(ContentId itemId)
        {
            return CalculateCapacity(itemId) > 0;
        }

        /// <summary>How many of the item are held in plain stacks (instanced slots aside), i.e. what TryRemove can take.</summary>
        public int CountOf(ContentId itemId)
        {
            int total = 0;
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].ItemId == itemId && _slots[i].Instance == Entity.Null)
                {
                    total += _slots[i].Count;
                }
            }

            return total;
        }

        private int Add(ContentId itemId, int count, bool isLocked)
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
                if (slot.ItemId != itemId || slot.Instance != Entity.Null || slot.Count >= maxStack)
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
                _slots[i] = new InventorySlot { ItemId = itemId, Count = added, IsLocked = isLocked };
                remaining -= added;
            }

            while (_isUnlimited && remaining > 0)
            {
                int added = math.min(remaining, maxStack);
                _slots.Add(new InventorySlot { ItemId = itemId, Count = added, IsLocked = isLocked });
                remaining -= added;
            }

            return count - remaining;
        }

        /// <summary>The first empty slot, a new one when unlimited and full, or -1.</summary>
        private int FindEmptySlot()
        {
            for (int i = 0; i < _slots.Length; i++)
            {
                if (_slots[i].IsEmpty)
                {
                    return i;
                }
            }

            if (!_isUnlimited)
            {
                return -1;
            }

            _slots.Add(default);
            return _slots.Length - 1;
        }

        private void TrimEmptyTail()
        {
            int length = _slots.Length;
            while (length > 0 && _slots[length - 1].IsEmpty)
            {
                length--;
            }

            _slots.ResizeUninitialized(length);
        }

        /// <summary>The item's stack limit, or 0 for an item missing from content.</summary>
        private int MaxStackOf(ContentId itemId)
        {
            int index = _content.Value.FindItem(itemId);
            return index < 0 ? 0 : _content.Value.Items[index].MaxStack;
        }
    }
}
